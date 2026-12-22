// Ausreißer in Gütsel (Outliers): Mutterader, schweigendes Totfeld, fremdes Signal.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { AsteroidFieldModule_create as createField } from '../../build/Engine/Physics/AsteroidField.js';
import { SectorFields_generate as generate, SectorFields_planFor as planFor } from '../../build/Universe/Shared/SectorFields.js';
import { Rng_$ctor_Z524259A4 as Rng } from '../../build/Engine/Rendering/ProceduralMeshes.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import { ShiftClock_Foreign as foreign, ShiftClock_foreignFlash as flash } from '../../build/Universe/Guetsel/ShiftClock.js';
import {
  DeadField_centre as centre, DeadField_giants as giants, DeadField_active as active, DeadField_charging as charging,
  DeadField_silent as silent, DeadField_Calm as calm,
} from '../../build/Universe/Guetsel/DeadField.js';
import { Discovery_restore as restore, Discovery_saved as saved } from '../../build/Game/Exploration/Discovery.js';
import { NestRules_rocks as rocksOf } from '../../build/Universe/Guetsel/NestRules.js';
import {
  Outliers_roll as roll, Outliers_update as update, Outliers_reset as reset, Outliers_foreignPosition as foreignPosition,
  Outliers_beginCall as beginCall, Outliers_near as near, Outliers_current as current,
} from '../../build/Universe/Guetsel/Outliers.js';

const Kind = { MotherLode: 0, Calm: 1, Foreign: 2 };
const Ev = { Begins: 0, CalmVisited: 1, Found: 2 };
const dist = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const field = () => { const f = createField(4096); generate(f, new Rng(11), 0); return f; };
const nests = Array.from(planFor(0).Nests);
const port = sectors[0].Outpost.Position;
const far = new Vec3(port.X, port.Y, port.Z);
const cycles = Array.from({ length: 600 }, (_, c) => c + 1);
const firstOf = (tag, ok = () => true) => cycles.find(c => roll(0, c)?.tag === tag && ok(c));
const at = cycle => cycle * 240 + 1;
const enterShift = (f, cycle, player = far) => {
  restore([]); reset();
  update(0, f, player, at(cycle - 1));
  return Array.from(update(0, f, player, at(cycle)));
};

test('about a quarter of the shifts bring an outlier, of all three kinds, the same on every reload', () => {
  const rolled = cycles.map(c => roll(0, c));
  const share = rolled.filter(Boolean).length / cycles.length;
  assert.ok(share > 0.17 && share < 0.33, `share ${share}`);
  for (const tag of [0, 1, 2]) assert.ok(rolled.some(r => r?.tag === tag), `kind ${tag} occurs`);
  assert.deepEqual(cycles.map(c => roll(0, c)?.tag), cycles.map(c => roll(0, c)?.tag));
  assert.equal(roll(3, firstOf(Kind.Calm)), undefined, 'only in Gütsel');
});

test('the foreign signal lies between the places, never in the Totfeld or a nest', () => {
  for (const c of cycles.slice(0, 120)) {
    const p = foreignPosition(c);
    const d = dist(p, port);
    assert.ok(d >= 1500 && d <= 3900, `distance ${d}`);
    assert.ok(dist(p, centre) > 1200);
    for (const n of nests) assert.ok(dist(p, n.Center) > 450);
  }
  // Der Doppelblitz: zwei kurze Blitze, dann lange dunkel.
  const lit = Array.from({ length: 240 }, (_, i) => flash(i * 0.01) > 0.5).filter(Boolean).length;
  assert.ok(lit > 10 && lit < 40);
});

test('a mother lode turns every ore rock of its nest amber', () => {
  const f = field();
  const cycle = firstOf(Kind.MotherLode);
  const nest = roll(0, cycle).fields[0];
  const events = enterShift(f, cycle);
  assert.equal(events.filter(e => e.tag === Ev.Begins).length, 1);
  const ore = Array.from(rocksOf(f, nests[nest])).filter(i => f.Ore[i] > 0);
  assert.ok(ore.length > 3);
  assert.ok(ore.every(i => f.Ore[i] === 2));
  const [callsign, text] = beginCall(roll(0, cycle));
  assert.ok(callsign.length > 0 && text.includes(nests[nest].Name));
});

test('a calm Totfeld has no lightning and no radio silence for one shift, and loose cores', () => {
  const f = field();
  const rocks = giants(f);
  const cycle = firstOf(Kind.Calm, c => roll(0, c + 1)?.tag !== Kind.Calm);
  enterShift(f, cycle);
  assert.equal(calm(), true);
  assert.equal(current()?.tag, Kind.Calm);
  const busy = Array.from({ length: 200 }, (_, i) => Array.from(active(rocks, at(cycle) + i * 0.1)).length + Array.from(charging(rocks, at(cycle) + i * 0.1)).length);
  assert.ok(busy.every(n => n === 0), 'no strikes while calm');
  assert.equal(silent(0, centre), false);
  const inside = Array.from(update(0, f, centre, at(cycle) + 5));
  assert.equal(inside.filter(e => e.tag === Ev.CalmVisited).length, 1);
  assert.equal(Array.from(update(0, f, centre, at(cycle) + 6)).filter(e => e.tag === Ev.CalmVisited).length, 0);
  // Nächste Schicht: Das Feld wetterleuchtet wieder.
  update(0, f, centre, at(cycle + 1));
  assert.equal(calm(), false);
  assert.equal(silent(0, centre), true);
});

test('the foreign signal pays once when reached and stays gone after loading', () => {
  const f = field();
  const cycle = firstOf(Kind.Foreign);
  const p = roll(0, cycle).fields[0];
  enterShift(f, cycle);
  assert.ok(foreign() && dist(foreign(), p) < 1e-6);
  const [, text] = beginCall(roll(0, cycle));
  assert.ok(text.includes(near(p).Name.split(' · ')[0]), 'the radio names the area, not the spot');
  const events = Array.from(update(0, f, p, at(cycle) + 30));
  assert.equal(events.filter(e => e.tag === Ev.Found).length, 1);
  assert.equal(foreign(), undefined);
  const save = saved();
  assert.ok(save.some(e => e === `merk:fremdes-signal:${cycle + 1}`));
  // Neu laden in derselben Schicht: Die Boje kommt nicht wieder.
  restore(save); reset();
  update(0, f, far, at(cycle - 1));
  update(0, f, far, at(cycle));
  assert.equal(foreign(), undefined);
});

test('outliers end with the shift and stay out of other sectors', () => {
  const f = field();
  const cycle = firstOf(Kind.Foreign, c => roll(0, c + 1) === undefined);
  enterShift(f, cycle);
  assert.ok(foreign());
  update(0, f, far, at(cycle + 1));
  assert.equal(foreign(), undefined);
  assert.equal(current(), undefined);
  assert.equal(Array.from(update(2, f, far, at(cycle + 2))).length, 0);
});
