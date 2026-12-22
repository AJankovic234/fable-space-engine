import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3, QuatModule_forward as forward, QuatModule_rotateVec3 as rotate,
  QuatModule_fromAxisAngle as axisAngle } from '../../build/Engine/Math/Math3D.js';
import { AsteroidFieldModule_add as asteroid } from '../../build/Engine/Physics/AsteroidField.js';
import { ShipModule_configureHull as configure } from '../../build/Engine/Physics/ShipState.js';
import {
  WorldModule_create as createWorld,
  WorldModule_reset as resetWorld
} from '../../build/Engine/Physics/SimulationWorld.js';
import { ShipHardpoints_daaTurrets as mounts, ShipHardpoints_turretGunLeft as left,
  ShipHardpoints_turretGunRight as right } from '../../build/Engine/Rendering/ProceduralMeshes.js';
import { Turret_create as create, Turret_updateBattery as update, Turret_update as optional, Turret_headScale as headScale } from '../../build/Game/Combat/Turret.js';

function encounter(...positions) {
  const w = createWorld(positions.length);
  resetWorld(w, 0);
  configure(w.Player, true, false);
  positions.forEach((p, i) => {
    w.Enemies[i].Alive = true;
    w.Enemies[i].Position = p;
  });
  return [w, Array.from({ length: 4 }, () => create())];
}

test('four stock DAA turrets split targets, alternate real barrels and leave the purchased fifth independent', () => {
  const [w, heads] = encounter(...mounts.map(m => new Vec3(m.X, m.Y, Math.sign(m.Z) * 105)));
  const extra = create();
  optional(w, extra, false, 0.2);
  update(w, heads, 0.2);
  assert.deepEqual(heads.map(h => h.Target), [0, 1, 2, 3]);
  assert.equal(w.Lasers.Count, 4);
  update(w, heads, 0.1);
  assert.equal(w.Lasers.Count, 4);
  update(w, heads, 0.27);
  assert.equal(w.Lasers.Count, 8);
  for (const [i, head] of heads.entries()) {
    assert.equal(head.LastBarrel, 1);
    for (const [j, gun] of [left, right].entries()) {
      const muzzle = rotate(head.Rotation, gun);
      const offset = (j * 4 + i) * 12;
      const [x, y, z] = w.Lasers.Data.subarray(offset, offset + 3);
      const m = mounts[i];
      const k = headScale(w.Player);
      assert.equal(k, 0.88);
      assert.ok(Math.hypot(x - m.X - k*muzzle.X, y - m.Y - k*muzzle.Y, z - m.Z - k*muzzle.Z) < 1e-5);
      assert.equal(w.Lasers.Data[offset + 11], 10);
    }
  }
  optional(w, extra, true, 0.2);
  assert.equal(w.Lasers.Count, 9);
});

test('all four can lead a shared forward target and use the pilot piercing and cooldown bonus', () => {
  const [w, heads] = encounter(new Vec3(mounts[0].X, mounts[0].Y, -105));
  w.Enemies[0].Velocity = new Vec3(110, 0, 0);
  w.Player.Velocity = new Vec3(40, 0, 0);
  w.Pilot.Levels[1] = 3;
  update(w, heads, 0.2);
  assert.equal(w.Lasers.Count, 4);
  assert.ok(Math.abs(w.Lasers.Data[3] - 110) < 1e-4);
  for (const [i, head] of heads.entries()) {
    assert.equal(w.Lasers.Piercing[i], 1);
    assert.equal(w.Lasers.ShotEffect[i], 10, 'piercing turret fire keeps the turret breakup');
    assert.ok(Math.abs(head.Cooldown - 0.36 / 1.4) < 1e-9);
  }
});

test('arcs follow the rotated ship, protecting the bridge and deck, and rocks block sight', () => {
  const [w, heads] = encounter(new Vec3(0, -80, 0), new Vec3(0, 3, -100));
  w.Player.Rotation = axisAngle(new Vec3(0, 1, 0), Math.PI);
  asteroid(w.Asteroids, 0, 3, -50, 0, 0, 0, 8, 0, 1, 0, 0, 0, 0.5, 0.5, 0.5, 0);
  update(w, heads, 0.2);
  assert.ok(heads.every(h => h.Target === -1));
  w.Asteroids.Count = 0;
  update(w, heads, 0.2);
  assert.deepEqual(heads.map(h => h.Target), [-1, -1, 1, 1]);
  assert.equal(w.Lasers.Count, 2);
  configure(w.Player, false, false);
  update(w, heads, 1);
  assert.ok(heads.every(h => h.Target === -1 && h.Flash === 0));
  configure(w.Player, true, false);
  w.Player.Alive = false;
  update(w, heads, 1);
  assert.equal(w.Lasers.Count, 2);
});

test('the Sozialraupe covers bow, broadside and stern without firing along the line of roof turrets', () => {
  const [w, heads] = encounter(new Vec3(0, 3.18, -110), new Vec3(-98, 3.18, 1.6), new Vec3(0, 3.18, 109));
  configure(w.Player, false, true);
  heads.pop();
  for (let i = 0; i < 60; i++) update(w, heads, 1/60);
  assert.deepEqual(heads.map(h => h.Target), [0, 1, 2]);
  assert.ok(heads.every(h => h.LastBarrel >= 0));
  const extra = create();
  optional(w, extra, true, 0.2);
  assert.equal(extra.Target, 1);
  w.Enemies[1].Alive = false;
  update(w, heads, 0.1);
  optional(w, extra, true, 0.1);
  assert.deepEqual(heads.map(h => h.Target), [0, -1, 2]);
  assert.equal(extra.Target, -1);
});

test('out of range the four turrets sweep different sectors slowly without firing', () => {
  const [w, heads] = encounter(new Vec3(0, 0, -320));
  const scan = frames => {
    for (let i = 0; i < frames; i++) {
      w.Time += 1 / 60;
      update(w, heads, 1 / 60);
    }
    return heads.map(h => forward(h.Rotation));
  };
  const a = scan(240), b = scan(60);
  for (const [i, dir] of a.entries()) {
    assert.equal(Math.sign(dir.X), Math.sign(mounts[i].X));
    assert.equal(Math.sign(dir.Z), Math.sign(mounts[i].Z));
    const change = Math.hypot(b[i].X - dir.X, b[i].Y - dir.Y, b[i].Z - dir.Z);
    assert.ok(change > 0.005 && change < 0.4);
  }
  assert.equal(w.Lasers.Count, 0);
});
