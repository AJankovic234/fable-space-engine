// Flugregeln der Bauwerke von Gütsel (StructureRules) und der Schichttakt (ShiftClock).
import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3, QuatModule_rotateVec3 as rotate } from '../../build/Engine/Math/Math3D.js';
import { SectorFields_dickeBerta as berta } from '../../build/Universe/Shared/SectorFields.js';
import { SectorSights_forSector as sightsFor, SectorSights_intensity as intensity } from '../../build/Universe/Shared/SectorSights.js';
import {
  ShiftClock_phase as phase, ShiftClock_remaining as remaining, ShiftClock_venting as venting,
  ShiftClock_lamp as lamp, ShiftClock_BuildStage as buildStage,
} from '../../build/Universe/Guetsel/ShiftClock.js';
import { Discovery_restore as restore, Discovery_saved as saved, Discovery_valid as valid, Discovery_mark as mark } from '../../build/Game/Exploration/Discovery.js';
import {
  StructureRules_update as update, StructureRules_reset as reset, StructureRules_zoneAt as zoneAt,
  StructureRules_crewAt as crewAt, StructureRules_lineCarry as lineCarry, StructureRules_bertaPull as bertaPull,
  StructureRules_stageFor as stageFor, StructureRules_notice as notice,
} from '../../build/Universe/Guetsel/StructureRules.js';

const Green = 0, Yellow = 1, Red = 2;
const Zone = { None: 0, RigCrew: 1, Locker: 2, SignalLine: 3, ShaftRing: 4, IcedTower: 5, Slipway: 6, BertaPull: 7 };
const Ev = { ZoneEntered: 0, LockerOpened: 1, ShaftVented: 2, ShaftHit: 3, CagesSalvaged: 4, Delivered: 5 };
const GREEN_TIME = 10, YELLOW_TIME = 160, RED_TIME = 200, VENT_TIME = 181;
const still = new Vec3(0, 0, 0);
const fast = new Vec3(0, 0, 40);
const len = v => Math.hypot(v.X, v.Y, v.Z);
const sight = name => sightsFor(0).find(s => s.Name.startsWith(name));
const world = (s, x, y, z) => {
  const r = rotate(s.Rotation, new Vec3(x, y, z));
  return new Vec3(s.Position.X + r.X, s.Position.Y + r.Y, s.Position.Z + r.Z);
};
const fresh = (entries = []) => { restore(entries); reset(); };
const run = (p, { velocity = still, time = GREEN_TIME, seconds = 1, dt = 0.1, titanium = 0 } = {}) => {
  const events = []; let effects;
  for (let t = 0; t < seconds - 1e-9; t += dt) {
    const [fx, ev] = update(0, p, velocity, time + t, dt, titanium);
    effects = fx; events.push(...Array.from(ev));
  }
  return { effects, events };
};
const ofKind = (events, tag) => events.filter(e => e.tag === tag);

test('the shift clock runs green, yellow, red and blows the shaft at the start of red', () => {
  assert.deepEqual([0, 149, 150, 179, 180, 239, 240].map(phase), [Green, Green, Yellow, Yellow, Red, Red, Green]);
  assert.equal(remaining(100), 50);
  assert.equal(remaining(170), 10);
  assert.equal(remaining(230), 10);
  assert.equal(venting(179.9), false);
  assert.equal(venting(181), true);
  assert.equal(venting(186.5), false);
  assert.equal(phase(-10), Red, 'the clock is periodic for any time');
});

test('the shift lights at »Letzte Schicht« show the shift clock', () => {
  const masts = sight('Signalmasten »Letzte Schicht«');
  const switched = masts.Beacons.filter(b => b.Period < 0);
  assert.equal(switched.length, 7 * 3 * 2, 'red, yellow and green lamp on both sides of every mast');
  for (const [time, lit] of [[GREEN_TIME, 3], [YELLOW_TIME, 2], [RED_TIME, 1]]) {
    for (const b of switched) {
      const on = intensity(b, time) > 0.5;
      assert.equal(on, -b.Period === lit, `lamp ${-b.Period} at ${time}`);
    }
  }
  // Herrfort bis Bielefehlt haben keine geschalteten Ampeln.
  for (const i of [5,6,7,8]) for (const s of sightsFor(i)) assert.ok(s.Beacons.every(b => b.Period >= 0));
});

test('crews on burning rigs patch the hull while hovering, not at red and not at the shut rig', () => {
  fresh();
  for (const name of ['Bohrturm »Neues Glück«', 'Bohrturm »Bertas Zahn«']) {
    const rig = sight(name);
    const p = world(rig, 40, 30, 0);
    assert.equal(crewAt(0, p)?.Name, rig.Name);
    assert.equal(run(p).effects.Repair, 4);
    assert.equal(run(p, { velocity: fast }).effects.Repair, 0, 'only when holding still');
    assert.equal(run(p, { time: RED_TIME }).effects.Repair, 0, 'crews take cover at red');
    assert.equal(len(run(p).effects.Carry), 0, 'the crew holds the ship against Berta');
  }
  assert.equal(crewAt(0, world(sight('Bohrturm »Alte Hoffnung«'), 0, 30, 0)), undefined);
});

test('the locker at the shut rig opens once per shift', () => {
  fresh();
  const p = world(sight('Bohrturm »Alte Hoffnung«'), 30, 30, 0);
  assert.equal(zoneAt(0, p).tag, Zone.Locker);
  assert.equal(ofKind(run(p, { seconds: 1 }).events, Ev.LockerOpened).length, 0, 'needs two seconds of hovering');
  assert.equal(ofKind(run(p, { seconds: 2.5, time: 20 }).events, Ev.LockerOpened).length, 1);
  assert.equal(ofKind(run(p, { seconds: 3, time: 40 }).events, Ev.LockerOpened).length, 0, 'empty until the next shift');
  assert.equal(ofKind(run(p, { seconds: 2.5, time: 260 }).events, Ev.LockerOpened).length, 1);
});

test('the signal line pulls along the running lights at green only', () => {
  const masts = sight('Signalmasten »Letzte Schicht«');
  const p = world(masts, 0, 18, 0);
  const c = lineCarry(0, p, GREEN_TIME);
  assert.ok(Math.abs(len(c) - 45) < 1e-6);
  const first = world(masts, 0, 0, -270), last = world(masts, 0, 0, 270);
  const along = new Vec3(last.X - first.X, last.Y - first.Y, last.Z - first.Z);
  assert.ok((c.X * along.X + c.Y * along.Y + c.Z * along.Z) / (len(c) * len(along)) > 0.999, 'towards the last mast');
  // Das Lauflicht läuft dieselbe Richtung: Am letzten Mast blitzt es später auf als am ersten.
  const cable = masts.Beacons.filter(b => b.Period === 3.2);
  const peak = b => (1 - b.Phase) * b.Period;
  const byZ = [...cable].sort((x, y) => x.Offset.Z - y.Offset.Z);
  assert.ok(peak(byZ[0]) < peak(byZ.at(-1)), 'the running light reaches the last mast later');
  assert.equal(len(lineCarry(0, p, YELLOW_TIME)), 0);
  assert.equal(len(lineCarry(0, p, RED_TIME)), 0);
  assert.equal(len(lineCarry(0, world(masts, 60, 18, 0), GREEN_TIME)), 0, 'off the line');
  assert.equal(len(lineCarry(0, world(masts, 0, 18, 400), GREEN_TIME)), 0, 'past the last mast');
  assert.equal(zoneAt(0, p).tag, Zone.SignalLine);
});

test('the shaft at »Sohle Dreizehn« blows ore at red and burns whoever stands in the column', () => {
  fresh();
  const ring = sight('Bojenkreis »Sohle Dreizehn«');
  const column = world(ring, 0, 80, 0);
  const rim = world(ring, 100, 0, 0);
  assert.equal(zoneAt(0, rim).tag, Zone.ShaftRing);
  let { events } = run(column, { time: 175, seconds: 10 });
  assert.equal(ofKind(events, Ev.ShaftVented).length, 1);
  assert.equal(ofKind(events, Ev.ShaftHit).length, 1, 'one hit per blow');
  fresh();
  ({ events } = run(rim, { time: 175, seconds: 10 }));
  assert.equal(ofKind(events, Ev.ShaftVented).length, 1, 'the ore flies for anyone nearby');
  assert.equal(ofKind(events, Ev.ShaftHit).length, 0, 'the rim is safe');
  fresh();
  ({ events } = run(world(ring, 3000, 0, 0), { time: 175, seconds: 10 }));
  assert.equal(events.length, 0, 'nothing is thrown for nobody');
  // Der Schachtkopf glimmt bei Gelb und steht bei Rot als Säule.
  const shaft = ring.Beacons.filter(b => -b.Period === 4);
  assert.equal(shaft.length, 9);
  assert.equal(lamp(4, GREEN_TIME), 0);
  assert.equal(lamp(4, VENT_TIME), 1);
  assert.equal(sight('Warnbojen »Stummer Hund«').Beacons.some(b => b.Period < 0), false);
});

test('»Zeche Null« is iced and gives up its cages once, for good', () => {
  fresh();
  const tower = sight('Förderturm »Zeche Null«');
  const cages = world(tower, 0, 120, 0);
  assert.equal(run(world(tower, 200, 150, 0)).effects.Drag, 0.5);
  assert.equal(zoneAt(0, world(tower, 200, 150, 0)).tag, Zone.IcedTower);
  assert.equal(ofKind(run(cages, { seconds: 3.5, velocity: fast }).events, Ev.CagesSalvaged).length, 0, 'only when hovering');
  assert.equal(ofKind(run(cages, { seconds: 3.5 }).events, Ev.CagesSalvaged).length, 1);
  assert.equal(ofKind(run(cages, { seconds: 5 }).events, Ev.CagesSalvaged).length, 0);
  const save = saved();
  assert.ok(save.includes('merk:fund-zeche-null:1'));
  fresh(save);
  assert.equal(ofKind(run(cages, { seconds: 5 }).events, Ev.CagesSalvaged).length, 0, 'still gone after loading');
});

test('titanium delivered to »Kumpel Anton« raises its build stage and lights', () => {
  fresh();
  const p = world(sight('Erzleichter-Gerippe »Kumpel Anton«'), 0, 20, 0);
  assert.equal(zoneAt(0, p).tag, Zone.Slipway);
  assert.deepEqual([0, 9, 10, 24, 25, 44, 45, 90].map(stageFor), [0, 0, 1, 1, 2, 2, 3, 3]);
  assert.equal(ofKind(run(p, { seconds: 3 }).events, Ev.Delivered).length, 0, 'nothing to deliver without titanium');
  let { events } = run(p, { seconds: 5.2, titanium: 99 });
  const delivered = ofKind(events, Ev.Delivered);
  assert.equal(delivered.reduce((n, e) => n + e.fields[0], 0), 10, 'two tonnes per second');
  assert.equal(delivered.filter(e => e.fields[2]).length, 1, 'stage one reached once');
  assert.equal(buildStage(), 1);
  assert.ok(lamp(11, 0) > 0.5 && lamp(12, 0) === 0 && lamp(13, 0) === 0);
  assert.equal(run(p, { titanium: 99 }).effects.Repair, 0, 'no repairs before the ship is finished');
  ({ events } = run(p, { seconds: 20, titanium: 99 }));
  assert.equal(mark('bau-kumpel-anton'), 45, 'stops at the last stage');
  assert.equal(ofKind(events, Ev.Delivered).at(-1).fields[1], 3);
  assert.equal(run(p, { titanium: 99 }).effects.Repair, 4, 'the finished slipway patches like a rig');
  fresh(saved());
  assert.equal(buildStage(), 3, 'the stage survives saving');
  ({ events } = run(p, { seconds: 2, titanium: 1, velocity: fast }));
  assert.equal(ofKind(events, Ev.Delivered).length, 0);
});

test('Berta pulls towards her centre, strongest at the surface', () => {
  const up = new Vec3(berta.X, berta.Y + 210, berta.Z);
  const pull = bertaPull(0, up);
  assert.ok(len(pull) > 17 && len(pull) <= 18);
  assert.ok(pull.Y < 0, 'down to Berta');
  assert.ok(len(bertaPull(0, new Vec3(berta.X, berta.Y + 900, berta.Z))) < len(pull));
  assert.equal(len(bertaPull(0, new Vec3(berta.X, berta.Y + 1600, berta.Z))), 0);
  assert.equal(len(bertaPull(1, up)), 0);
  assert.equal(zoneAt(0, new Vec3(berta.X, berta.Y + 900, berta.Z)).tag, Zone.BertaPull);
});

test('entering a structure zone is announced once and names the rule', () => {
  fresh();
  const p = world(sight('Bojenkreis »Sohle Dreizehn«'), 100, 0, 0);
  const { events } = run(p, { seconds: 2 });
  const entered = ofKind(events, Ev.ZoneEntered);
  assert.equal(entered.length, 1);
  const [title, text] = notice(entered[0].fields[0], GREEN_TIME);
  assert.match(title, /SCHACHTATEM/);
  assert.match(text, /GRÜN · noch 140 s/);
  const [, none] = update(3, p, still, GREEN_TIME, 0.1, 0);
  assert.equal(Array.from(none).length, 0, 'other sectors have no structure rules');
});

test('structure marks are validated with the discovery save', () => {
  assert.equal(valid(['merk:bau-kumpel-anton:12', 'gs-herde:2']), true);
  assert.equal(valid(['merk:Bau:12']), false, 'lower-case keys only');
  assert.equal(valid(['merk:bau-kumpel-anton:0']), false);
  assert.equal(valid(['merk:bau-kumpel-anton:1', 'merk:bau-kumpel-anton:2']), false, 'no duplicates');
  assert.equal(valid(Array.from({ length: 25 }, (_, i) => `merk:m${i}:1`)), false, 'at most twenty-four marks');
});
