// Regeln der Erznester in Gütsel (NestRules): Ergiebigkeit, Nachschub im Schichttakt, reiche Ader.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import {
  AsteroidFieldModule_create as createField,
  AsteroidFieldModule_remove as removeRock
} from '../../build/Engine/Physics/AsteroidField.js';
import { SectorFields_generate as generate } from '../../build/Universe/Shared/SectorFields.js';
import { Rng_$ctor_Z524259A4 as Rng } from '../../build/Engine/Rendering/ProceduralMeshes.js';
import { SectorSights_forSector as sightsFor } from '../../build/Universe/Shared/SectorSights.js';
import { ShiftClock_lamp as lamp, ShiftClock_NestYield as nestYield, ShiftClock_RichNest as richNest } from '../../build/Universe/Guetsel/ShiftClock.js';
import {
  NestRules_nests as nestsOf, NestRules_target as target, NestRules_census as census, NestRules_rocks as rocksOf,
  NestRules_measure as measure, NestRules_renew as renew, NestRules_richVein as richVein, NestRules_update as update,
  NestRules_reset as reset, NestRules_veinCall as veinCall, NestRules_nestAt as nestAt,
} from '../../build/Universe/Guetsel/NestRules.js';

const Ev = { Entered: 0, Renewed: 1, Rich: 2 };
const nests = Array.from(nestsOf(0));
const field = () => { const f = createField(4096); generate(f, new Rng(11), 0); return f; };
const far = new Vec3(0, 0, 0); // am Depot, weit weg von allen Nestern
const radius = (f, i) => f.Data[i * 16 + 6];
const hp = (f, i) => f.Data[i * 16 + 15];
const deplete = (f, n) => { for (const i of rocksOf(f, nests[n])) f.Ore[i] = 0; };
const step = (f, player, time, dt = 0.1) => Array.from(update(0, f, new Rng(3), player, time, dt));
const ofKind = (events, tag) => events.filter(e => e.tag === tag);

test('a fresh nest is close to full and its ore pile glows', () => {
  reset();
  const f = field();
  const ore = Array.from(census(0, f));
  assert.equal(nests.length, 4);
  nests.forEach((n, i) => {
    assert.ok(ore[i] > target(n) * 0.5, `${n.Name} has ${ore[i]} of ${target(n)}`);
  });
  measure(0, f);
  assert.ok(nestYield().every(y => y > 0.5));
  assert.ok(lamp(20, 0) > 0.5);
});

test('a mined-out nest shows it at the camp', () => {
  reset();
  const f = field();
  deplete(f, 0);
  measure(0, f);
  assert.equal(nestYield()[0], 0);
  assert.ok(lamp(20, 0) < 0.2, 'the ore pile at Kestrel-Ader goes dark');
  assert.ok(lamp(21, 0) > 0.5, 'Haldenkamm still glows');
  // Jedes Schürflager hat einen geschalteten Erzhaufen und einen Bernsteinblinker.
  for (let i = 0; i < 4; i++) {
    const camp = sightsFor(0).find(s => s.Name.startsWith('Schürflager') && s.Beacons.some(b => -b.Period === 20 + i));
    assert.ok(camp, `camp ${i}`);
    assert.ok(camp.Beacons.some(b => -b.Period === 30 + i));
  }
});

test('a new shift renews ore where nobody is shooting, with a crust', () => {
  reset();
  const f = field();
  deplete(f, 0);
  deplete(f, 1);
  const atKestrel = nests[0].Center;
  step(f, atKestrel, 10);
  const events = step(f, atKestrel, 250);
  const renewed = ofKind(events, Ev.Renewed);
  assert.equal(renewed.length, 1);
  const added = Array.from(renewed[0].fields[0]);
  assert.equal(added[0], 0, 'no ore grows under the player\'s guns');
  assert.equal(added[1], Math.min(6, Math.ceil(target(nests[1]) / 2)));
  const ore = Array.from(census(0, f));
  assert.equal(ore[1], added[1]);
  for (const i of rocksOf(f, nests[1])) {
    if (f.Ore[i] > 0) assert.ok(hp(f, i) >= radius(f, i) * 2.6 + 110 + radius(f, i) * 7 - 1e-3, 'fresh ore has its crust');
  }
  // In derselben Schicht kommt nichts mehr nach.
  assert.equal(ofKind(step(f, atKestrel, 300), Ev.Renewed).length, 0);
});

test('when the rocks themselves are gone the miners blast fresh ones inside the nest', () => {
  const f = field();
  for (const i of [...rocksOf(f, nests[2])].reverse()) removeRock(f, i);
  assert.equal(rocksOf(f, nests[2]).length, 0);
  const added = renew(0, f, new Rng(5), 2, 4);
  assert.equal(added, 4);
  const fresh = Array.from(rocksOf(f, nests[2]));
  assert.equal(fresh.length, 4);
  assert.ok(fresh.every(i => f.Ore[i] > 0));
});

test('each shift lays a rich vein in a nest chosen by the shift, announced and flashing', () => {
  reset();
  const f = field();
  step(f, far, 10);
  const events = step(f, far, 250);
  const rich = ofKind(events, Ev.Rich);
  assert.equal(rich.length, 1);
  const [nest, p] = rich[0].fields;
  assert.equal(richNest(), nest);
  assert.equal(nestAt(0, p), nest);
  const i = Array.from(rocksOf(f, nests[nest])).find(k => Math.hypot(f.Data[k * 16] - p.X, f.Data[k * 16 + 1] - p.Y, f.Data[k * 16 + 2] - p.Z) < 1);
  assert.equal(f.Ore[i], 2, 'amber ore');
  assert.ok(radius(f, i) >= 7);
  const lit = [0, 0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9, 1.0, 1.1].map(t => lamp(30 + nest, t));
  assert.ok(Math.max(...lit) > 0.9 && Math.min(...lit) < 0.2, 'the amber beacon flashes');
  assert.equal(lamp(30 + ((nest + 1) % 4), 0), 0, 'only at the rich nest');
  // Gleiche Schicht, gleiches Nest: der Ort ist kein Würfelwurf beim Neuladen.
  assert.equal(richVein(0, field(), 1)?.[0], richVein(0, field(), 1)?.[0]);
  const [callsign, text] = veinCall(nests[nest], 1);
  assert.ok(callsign.length > 0);
  assert.ok(text.includes(nests[nest].Name));
  // Ist die Ader gehoben, geht der Blinker aus.
  f.Ore[i] = 0;
  step(f, far, 251, 1.5);
  assert.equal(richNest(), -1);
});

test('entering a nest names its yield once', () => {
  reset();
  const f = field();
  deplete(f, 3);
  step(f, far, 10);
  const inside = nests[3].Center;
  const entered = ofKind(step(f, inside, 11), Ev.Entered);
  assert.equal(entered.length, 1);
  assert.equal(entered[0].fields[0], 3);
  assert.equal(entered[0].fields[1], 0);
  assert.equal(ofKind(step(f, inside, 12), Ev.Entered).length, 0);
  assert.equal(Array.from(update(3, f, new Rng(1), inside, 250, 0.1)).length, 0, 'other sectors have no nest rules');
});
