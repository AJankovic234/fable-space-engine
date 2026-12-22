import test from 'node:test';
import assert from 'node:assert/strict';
import { createLoadout, createScenario, createExercise, kits, kitName, shipName, missileName, inSights, partNames, start, capture, step } from '../../build/Game/Training/Duel.js';
import { debrief } from '../../build/UI/DuelUi.js';
import { MissileProfiles_interceptor as interceptor, MissileProfiles_enhanced as enhanced, MissileProfiles_scout as scout } from '../../build/Game/Combat/MissileProfiles.js';
import { Input_endFrame as endFrame } from '../../build/Engine/Input/Input.js';
import { Vec3, QuatModule_lookRotation as look } from '../../build/Engine/Math/Math3D.js';

const dt = 1 / 120;
const input = () => ({
  HeldCodes: new Set(), ShieldOrders: [], Down: new Uint8Array(45), Pressed: new Uint8Array(45),
  StickX: 0, StickY: 0, WheelThrottle: 0, HoldStick: false,
});
const fly = (s, ticks) => {
  const keys = input();
  for (let j = 0; j < ticks; j++) {
    capture(s, keys);
    step(s, keys, 1, dt);
    endFrame(keys);
  }
};
const free = (hull, kit, missile) => createLoadout(hull, kit, missile, 1, true, false, 0, false);
const hulls = [-1, 0, 1, 2, 3, 4, 5, 6];

test('every simulator hull flies with every selectable gun and gets its own name', () => {
  assert.equal(new Set(hulls.map(shipName)).size, hulls.length);
  assert.deepEqual(Array.from(kits), [0, 2, 4, 5, 6, 10, 11, 12]);
  for (const kit of kits) assert.ok(kitName(kit).length > 0 && !kitName(kit).includes('Forschung'), kitName(kit));
  for (const hull of hulls) {
    const s = free(hull, 0, 0);
    assert.equal(s.Hull, hull);
    assert.ok(s.World.Player.Alive && s.World.Player.Hull === s.World.Player.MaxHull);
    assert.ok(s.World.Player.CruiseSpeed > 0);
  }
});

test('the chosen gun changes the player laser like the hangar kit', () => {
  const base = free(-1, 0, 0).World.Player;
  const plasma = free(-1, 5, 0);
  assert.equal(plasma.Kit, 5);
  assert.ok(plasma.World.Player.LaserDamage > base.LaserDamage * 1.5);
  const repeater = free(-1, 4, 0).World.Player;
  assert.ok(repeater.FireInterval < base.FireInterval);
  const scatter = free(2, 6, 0).World.Player;
  assert.ok(scatter.ScatterShots);
  // Die Rundenregeln bleiben gleich: gleicher Anflug, gleiches Schildintervall.
  assert.equal(plasma.World.Player.ShieldRechargeDelay, base.ShieldRechargeDelay);
  assert.deepEqual(plasma.World.Enemies[0].Position, free(-1, 0, 0).World.Enemies[0].Position);
});

test('the missile choice sets the rack profile and a full magazine', () => {
  const standard = free(-1, 0, 0).Weapons.Rack;
  assert.equal(standard.Profile.Id, interceptor.Id);
  assert.equal(standard.Ammo, standard.Capacity);
  const mk2 = free(-1, 0, 1).Weapons.Rack;
  assert.equal(mk2.Profile.Id, enhanced.Id);
  assert.equal(mk2.Damage, enhanced.Damage);
  assert.equal(mk2.Capacity, standard.Capacity + 2);
  assert.equal(mk2.Ammo, mk2.Capacity);
  assert.ok(mk2.ReloadInterval < standard.ReloadInterval);
  const wide = free(-1, 0, 2).Weapons.Rack;
  assert.equal(wide.Profile.Id, scout.Id);
  assert.equal(wide.Damage, scout.Damage);
  assert.deepEqual([0, 1, 2].map(missileName), [interceptor.Name, enhanced.Name, scout.Name]);
});

test('older entry points keep the standard loadout', () => {
  const s = createScenario(0, 1, true, true, 0, false);
  assert.equal(s.Kit, 0);
  assert.equal(s.Missile, 0);
  assert.equal(s.Weapons.Rack.Profile.Id, interceptor.Id);
  const lesson = createExercise(-1, 4);
  assert.equal(lesson.Kit, 0);
  assert.equal(lesson.Weapons.Rack.Profile.Id, interceptor.Id);
});

test('sight time counts only a nose on the player within sight range or a running lock', () => {
  const s = free(-1, 0, 0);
  const p = s.World.Player, e = s.World.Enemies[0];
  const place = (offset, aim) => {
    e.Position = new Vec3(p.Position.X + offset.X, p.Position.Y + offset.Y, p.Position.Z + offset.Z);
    e.Rotation = look(aim(e.Position), new Vec3(0, 1, 0));
  };
  const toward = from => new Vec3(p.Position.X - from.X, p.Position.Y - from.Y, p.Position.Z - from.Z);
  place(new Vec3(0, 0, -250), toward);
  assert.equal(inSights(s), true);
  place(new Vec3(0, 0, -250), () => new Vec3(1, 0, 0));
  assert.equal(inSights(s), false);
  place(new Vec3(0, 0, -900), toward);
  assert.equal(inSights(s), false);
  s.Weapons.Launchers[0].Lock = 0.4;
  assert.equal(inSights(s), true);
  s.Weapons.Launchers[0].Lock = 0;
  s.Arena.Hidden[0] = true;
  place(new Vec3(0, 0, -250), toward);
  assert.equal(inSights(s), false);
});

test('the debrief counts fresh system failures once and lists the parts', () => {
  const s = free(-1, 0, 0);
  start(s);
  fly(s, 361);
  const faults = s.World.Enemies[0].Systems.Faults;
  faults[0] = 4; // Antrieb
  faults[2] = 4; // Kanone L
  fly(s, 2);
  assert.equal(s.Report.SystemsHit, 2);
  // Ein laufender Ausfall zählt nicht erneut.
  faults[0] = 6;
  fly(s, 2);
  assert.equal(s.Report.SystemsHit, 2);
  assert.deepEqual(Array.from(partNames(s.Report.HitParts)), ['ANTRIEB', 'KANONE L']);
  s.World.Player.Systems.Faults[5] = 3;
  fly(s, 1);
  assert.equal(s.Report.SystemsLost, 1);
  const text = debrief(s, 10);
  assert.match(text, /Systeme {2}2 getroffen \(ANTRIEB, KANONE L\)/);
  assert.match(text, /Eigene Ausfälle {2}1 \(SENSOREN\)/);
  assert.match(text, /im Visier \d+,\d s/);
});

test('exposure accumulates while a scout holds the player in its sights', () => {
  const s = free(-1, 0, 0);
  start(s);
  fly(s, 361);
  const before = s.Report.Exposed;
  let expected = 0;
  for (let i = 0; i < 600; i++) {
    if (inSights(s)) expected += dt;
    fly(s, 1);
  }
  // inSights wird nach dem Schritt geprüft, die Summe weicht höchstens um wenige Ticks ab.
  assert.ok(Math.abs(s.Report.Exposed - before - expected) <= 4 * dt, `${s.Report.Exposed - before} vs ${expected}`);
  assert.ok(s.Report.Exposed <= s.World.Time + 1e-9);
});
