// Umlauf der Herde als Takt (HerdCycle): Eisschleppe an den Nestern, Kalben am Scheitel, Fahrplan.
import test from 'node:test';
import assert from 'node:assert/strict';
import { AsteroidFieldModule_create as createField } from '../../build/Engine/Physics/AsteroidField.js';
import {
  SectorFields_generate as generate, DriftStream_orbit as orbitOf, DriftStream_point as point, DriftStream_angleOf as angleOf,
  DriftStream_centroid as centroid,
} from '../../build/Universe/Shared/SectorFields.js';
import { Rng_$ctor_Z524259A4 as Rng } from '../../build/Engine/Rendering/ProceduralMeshes.js';
import { NestRules_nests as nestsOf, NestRules_rocks as rocksOf, NestRules_census as census, NestRules_target as target } from '../../build/Universe/Guetsel/NestRules.js';
import {
  HerdCycle_stations as stationsOf, HerdCycle_crossed as crossed, HerdCycle_travel as travel, HerdCycle_period as period,
  HerdCycle_next as next, HerdCycle_update as update, HerdCycle_reset as reset,
} from '../../build/Universe/Guetsel/HerdCycle.js';

const Kind = { Passage: 0, Apex: 1 };
const Ev = { Passed: 0, Calved: 1 };
const tau = 2 * Math.PI;
const o = orbitOf(0);
const stations = Array.from(stationsOf(0));
const nests = Array.from(nestsOf(0));
const field = () => { const f = createField(4096); generate(f, new Rng(11), 0); return f; };
const dist = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
// Die Herde über einen Bahnabschnitt schieben, in kleinen Schritten wie im Spiel.
const sweep = (f, from, to, steps = 40) => {
  const events = [];
  for (let k = 0; k <= steps; k++) events.push(...Array.from(update(0, f, new Rng(9 + k), point(o, from + (to - from) * k / steps))));
  return events;
};

test('the herd orbit has stations at the two nests it passes and at its apex', () => {
  const passages = stations.filter(s => s.Kind.tag === Kind.Passage).map(s => s.Name).sort();
  assert.deepEqual(passages, ['Firstenstock', 'Kestrel-Ader']);
  const apex = stations.find(s => s.Kind.tag === Kind.Apex);
  const top = point(o, apex.Angle).Y;
  for (let a = 0; a < tau; a += 0.05) assert.ok(point(o, a).Y <= top + 1e-6);
  for (const s of stations.filter(s => s.Kind.tag === Kind.Passage)) {
    const nest = nests[s.Kind.fields[0]];
    assert.ok(dist(point(o, s.Angle), nest.Center) < 1300);
  }
  assert.deepEqual(stations.map(s => s.Angle), [...stations.map(s => s.Angle)].sort((a, b) => a - b));
  assert.equal(stationsOf(2).length, 0);
});

test('one lap takes about thirteen minutes and the timetable counts forward', () => {
  const lap = period(o);
  assert.ok(lap > 600 && lap < 1000, `lap ${lap}`);
  assert.ok(Math.abs(travel(o, 0.3, 1.2) + travel(o, 1.2, 2.0) - travel(o, 0.3, 2.0)) < 1);
  const [s, seconds] = next(0, stations[0].Angle - 0.2);
  assert.equal(s.Name, stations[0].Name);
  assert.ok(seconds > 0 && seconds < lap / 4);
  // Direkt nach einer Station kommt die nächste, nicht dieselbe.
  const [after] = next(0, stations[0].Angle + 1e-4);
  assert.equal(after.Name, stations[1].Name);
  assert.equal(next(1, 0), undefined);
});

test('crossing is forward only and wraps around the full circle', () => {
  assert.equal(crossed(1.0, 1.1, 1.05), true);
  assert.equal(crossed(1.1, 1.0, 1.05), false, 'not backwards');
  assert.equal(crossed(6.2, 0.05, 0.01), true, 'across zero');
  assert.equal(crossed(1.0, 1.1, 1.2), false);
  assert.equal(crossed(0.0, 3.0, 1.0), false, 'a jump is no passage');
});

test('passing a nest drags fresh ore in, even with the player there', () => {
  reset();
  const f = field();
  const s = stations.find(x => x.Kind.tag === Kind.Passage);
  const nest = s.Kind.fields[0];
  for (const i of rocksOf(f, nests[nest])) f.Ore[i] = 0;
  const events = sweep(f, s.Angle - 0.03, s.Angle + 0.03);
  const passed = events.filter(e => e.tag === Ev.Passed);
  assert.equal(passed.length, 1);
  assert.equal(passed[0].fields[0], nest);
  assert.equal(passed[0].fields[1], Math.min(8, target(nests[nest])));
  assert.equal(census(0, f)[nest], passed[0].fields[1]);
  // Der nächste Umlauf füllt weiter auf, ein volles Nest bekommt nichts dazu.
  const before = census(0, f)[nest];
  reset();
  const again = sweep(f, s.Angle - 0.03, s.Angle + 0.03).filter(e => e.tag === Ev.Passed);
  assert.equal(again[0].fields[1], Math.min(8, Math.max(0, target(nests[nest]) - before)));
  for (const i of rocksOf(f, nests[nest])) f.Ore[i] = 1;
  reset();
  const full = sweep(f, s.Angle - 0.03, s.Angle + 0.03).filter(e => e.tag === Ev.Passed);
  assert.equal(full[0].fields[1], 0);
});

test('at the apex the herd calves an amber ice floe that lies still outside the current', () => {
  reset();
  const f = field();
  const apex = stations.find(x => x.Kind.tag === Kind.Apex);
  const before = f.Count;
  const events = sweep(f, apex.Angle - 0.03, apex.Angle + 0.03);
  const calved = events.filter(e => e.tag === Ev.Calved);
  assert.equal(calved.length, 1);
  assert.equal(f.Count, before + 3, 'one big floe and two small ones');
  const p = calved[0].fields[0];
  const big = Array.from({ length: f.Count - before }, (_, k) => before + k).find(i => dist({ X: f.Data[i * 16], Y: f.Data[i * 16 + 1], Z: f.Data[i * 16 + 2] }, p) < 1);
  assert.equal(f.Ore[big], 2);
  assert.equal(f.Variant[big] >= 6, true, 'ice floe mesh');
  for (let i = before; i < f.Count; i++) {
    const q = { X: f.Data[i * 16], Y: f.Data[i * 16 + 1], Z: f.Data[i * 16 + 2] };
    const off = dist(q, point(o, angleOf(o, q)));
    assert.ok(off > o.Tube * 1.3 + f.Data[i * 16 + 6], 'outside the reach of the current');
  }
});

test('nothing fires on the first frame, without a herd or outside Gütsel', () => {
  reset();
  const f = field();
  const s = stations[0];
  assert.equal(Array.from(update(0, f, new Rng(1), point(o, s.Angle + 0.001))).length, 0, 'first frame only remembers');
  reset();
  update(0, f, new Rng(1), point(o, s.Angle - 0.01));
  assert.equal(Array.from(update(0, f, new Rng(1), undefined)).length, 0, 'no centre, no herd');
  assert.equal(Array.from(update(0, f, new Rng(1), point(o, s.Angle + 0.01))).length, 0, 'the gap reset the memory');
  assert.equal(Array.from(update(3, f, new Rng(1), point(o, s.Angle + 0.02))).length, 0);
  // Der generierte Pulk startet bei Winkel 0,9 und hat einen Schwerpunkt.
  assert.ok(centroid(o, field()));
});
