import test from 'node:test';
import assert from 'node:assert/strict';
import {
  WorldModule_create as create,
  WorldModule_reset as reset
} from '../../build/Engine/Physics/SimulationWorld.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { LaserPoolModule_spawn as bolt } from '../../build/Engine/Physics/LaserPool.js';
import { AsteroidFieldModule_add as asteroid } from '../../build/Engine/Physics/AsteroidField.js';
import { Vec3, QuatModule_fromAxisAngle as axisAngle } from '../../build/Engine/Math/Math3D.js';

const dt = 1 / 60;
const passes = w => w.Events.filter(e => e.cases()[e.tag] === 'LaserNearMiss').map(e => e.fields[0]);

function shot({ x = 3.5, y = 0, z = -4, vx = 0, vy = 0, vz = 480, damage = 10, team = 1 } = {}) {
  const w = create(0);
  reset(w, 0);
  assert.ok(bolt(w.Lasers, x, y, z, vx, vy, vz, 0, 0, 0, 1, damage, team));
  return w;
}

test('a close pass at a shared step boundary reports the world offset once and leaves the shot intact', () => {
  const w = shot({ x: -3.5, z: -16 });
  const { Shield, Hull } = w.Player;
  step(w, dt);
  assert.equal(passes(w).length, 0);
  step(w, dt);
  step(w, dt);
  assert.deepEqual(passes(w), [new Vec3(-3.5, 0, 0)]);
  assert.deepEqual([w.Player.Shield, w.Player.Hull], [Shield, Hull]);
  assert.equal(w.Lasers.Count, 1);
  assert.equal(w.Lasers.Data[2], 8);
});

test('the clearance follows the rolled hull and the closest point follows relative motion', () => {
  const w = shot({ x: 0, y: 3.5 });
  w.Player.Rotation = axisAngle(new Vec3(0, 0, 1), Math.PI / 2);
  step(w, dt);
  assert.deepEqual(passes(w), [new Vec3(0, 3.5, 0)]);
  const moving = shot();
  moving.Player.Velocity = new Vec3(60, 0, 0);
  step(moving, dt);
  const [offset] = passes(moving);
  assert.ok(offset.X < 3.5 && offset.Z > 0);
  assert.ok(Math.abs(8 * offset.Z - moving.Player.Position.X * offset.X) < 1e-6);
});

test('an oblique hit after passing the centre produces no premature cue', () => {
  const w = shot({ x: 0.8, y: 2, z: 0, vx: 42, vy: -42, vz: 0 });
  step(w, dt);
  assert.equal(w.Lasers.Count, 1);
  const shield = w.Player.Shield;
  step(w, dt);
  assert.ok(w.Player.Shield < shield);
  assert.equal(passes(w).length, 0);
});

test('only live, unobstructed hostile fire close to the hull counts', () => {
  for (const options of [{ x: 0 }, { x: 0, y: 3.5 }, { z: 1 }, { team: 0 }, { team: 2 }, { damage: 0 },
    { expired: true }, { dead: true }, { disabled: true }, { lab: true }, { cover: true }]) {
    const w = shot(options);
    if (options.expired) w.Lasers.Data[10] = dt / 2;
    if (options.dead) w.Player.Alive = false;
    if (options.disabled) w.DamageEnabled = false;
    if (options.lab) w.LaserTrial = { EnemiesFirst: false };
    if (options.cover) asteroid(w.Asteroids, 3.5, 0, -2.5, 0, 0, 0, 1, 0, 1, 0, 0, 0, 0.5, 0.5, 0.5, 0);
    step(w, dt);
    if (options.cover || options.expired) assert.equal(w.Lasers.Count, 0);
    assert.equal(passes(w).length, 0, JSON.stringify(options));
  }
});
