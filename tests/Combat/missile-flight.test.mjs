import test from 'node:test';
import assert from 'node:assert/strict';
import {
  Missiles_create as createRack, Missiles_tryLaunch as fire, Missiles_update as advance,
  Missiles_configure as configure, Missiles_setProfile as setProfile,
} from '../../build/Game/Combat/Turret.js';
import { WorldModule_create as createWorld } from '../../build/Engine/Physics/SimulationWorld.js';
import { ShipModule_reset as reset } from '../../build/Engine/Physics/ShipState.js';
import { AsteroidFieldModule_add as asteroid } from '../../build/Engine/Physics/AsteroidField.js';
import { ParticlePoolModule_update as ageParticles } from '../../build/Engine/Physics/ParticlePool.js';
import { record } from '../../build/Game/Combat/Visuals/MissileVisuals.js';
import {
  Vec3, QuatModule_identity as identity, QuatModule_fromAxisAngle as axisAngle,
  QuatModule_forward as forward,
} from '../../build/Engine/Math/Math3D.js';

const dt = 1 / 120;
const point = z => new Vec3(0, -0.9, z);
const close = (a, b) => assert.ok(Math.abs(a - b) < 1e-7, `${a} vs ${b}`);
function setup(position = point(-420)) {
  const w = createWorld(2), r = createRack(), target = w.Enemies[0];
  reset(w.Player, new Vec3(0, 0, 0), identity);
  reset(target, position, identity);
  target.Velocity = new Vec3(0, 0, 0);
  return { w, r, target, m: r.Missiles[0] };
}

test('ejection, powered acceleration and cruise cover the same distance at coarse and fine steps', () => {
  for (const ticks of [1, 60]) {
    const { w, r, m } = setup();
    fire(w, r, 0);
    const p = m.Profile, start = m.Position;
    const ramp = (p.Speed - p.LaunchSpeed) / p.Acceleration;
    const expected = p.LaunchSpeed * p.LaunchDelay + (p.LaunchSpeed + p.Speed) / 2 * ramp
      + p.Speed * (0.5 - p.LaunchDelay - ramp);
    close(m.Velocity.Z, -88);
    for (let i = 0; i < ticks; i++) advance(w, r, 0.5 / ticks);
    close(start.Z - m.Position.Z, expected);
    close(m.Velocity.Z, -185);
    close(m.Age, 0.5);
    close(m.Life, p.Lifetime - m.Age);
  }
});

test('a crossing target is led after ignition, with inherited motion during ejection', () => {
  const { w, r, m, target } = setup(point(-300));
  w.Player.Velocity = new Vec3(24, 0, -40);
  target.Velocity = new Vec3(60, 0, 0);
  fire(w, r, 0);
  close(m.Velocity.X, 24 * r.Profile.Inherit);
  close(m.Velocity.Z, -r.Profile.LaunchSpeed - 40 * r.Profile.Inherit);
  let hits = 0;
  for (let i = 0; i < 300 && m.Alive; i++) {
    target.PrevPosition = target.Position;
    target.Position = new Vec3((i + 1) * dt * 60, -0.9, -300);
    hits += advance(w, r, dt).length;
    if (m.Age <= m.Profile.LaunchDelay) assert.deepEqual(m.Rotation, identity);
    if (i === 40) assert.ok(forward(m.Rotation).X > 0.2);
  }
  assert.equal(hits, 1);
});

test('passing the vertical keeps roll continuous and respects the angular speed limit', () => {
  const { w, r, m } = setup(new Vec3(0, 320, 110));
  w.Player.Rotation = axisAngle(new Vec3(1, 0, 0), 80 * Math.PI / 180);
  fire(w, r, 0);
  assert.ok(forward(m.Rotation).Z < 0);
  for (let i = 0; i < 60; i++) {
    const q = m.Rotation;
    advance(w, r, dt);
    assert.deepEqual(m.PrevRotation, q);
    const b = m.Rotation;
    const angle = 2 * Math.acos(Math.min(1, Math.abs(q.X*b.X + q.Y*b.Y + q.Z*b.Z + q.W*b.W)));
    assert.ok(angle <= m.Profile.TurnRate * dt + 1e-7);
  }
  assert.ok(forward(m.Rotation).Z > 0.2);
});

test('local rails alternate and a missile clears the ship even under boost', () => {
  const { w, r, m } = setup(new Vec3(-410, 0, 0));
  r.Mounts = [new Vec3(-1.5, 0, -1), new Vec3(1.5, 0, -1)];
  w.Player.Rotation = axisAngle(new Vec3(0, 1, 0), Math.PI / 2);
  w.Player.Controls.Boost = true;
  w.Player.Velocity = new Vec3(-245, 0, 0);
  fire(w, r, 0);
  close(m.Position.Z, 1.5);
  for (let i = 1; i <= 60; i++) {
    advance(w, r, dt);
    assert.ok(m.Position.X < -1 - 245 * dt * i);
  }
  fire(w, r, 0);
  close(r.Missiles[1].Position.Z, -1.5);
  assert.equal(r.NextMount, 0);
});

test('interceptor and Mk II retain distinct breakup effects when the launcher changes mid-flight', () => {
  for (const enhanced of [false, true]) {
    const {w, r, target} = setup(point(-140));
    target.Hull = 1;
    target.Shield = 0;
    configure(r, enhanced, false);
    assert.equal(fire(w, r, 0).tag, 0);
    configure(r, !enhanced, false);
    advance(w, r, 1.2);
    assert.deepEqual(w.Breakups.map(b => b.Cause), [enhanced ? 14 : 3]);
  }
});

test('the launch profile survives a rack change and custom range and cooldown apply on release', () => {
  const { w, r, m, target } = setup(point(-180));
  const custom = { ...r.Profile, Range: 150, Damage: 33, Cooldown: 0.9 };
  setProfile(r, custom);
  assert.equal(fire(w, r, 0).tag, 1);
  target.Position = target.PrevPosition = point(-140);
  assert.equal(fire(w, r, 0).tag, 0);
  assert.equal(r.FireCooldown, 0.9);
  configure(r, true, false);
  assert.equal(r.Damage, 52);
  assert.equal(m.Profile, custom);
  const hits = advance(w, r, 1.2);
  assert.equal(hits.length, 1);
  assert.equal(target.Shield + target.Hull, target.MaxHull + target.MaxShield - 33);
  assert.deepEqual(m.Position, hits[0].Position);
});

test('the exhaust follows a turn after ignition, stays in place and fades after impact', () => {
  const { w, r, m } = setup(new Vec3(95, 10, -300));
  fire(w, r, 0);
  const look = m.Profile.Appearance, pool = w.Particles;
  advance(w, r, m.Profile.LaunchDelay);
  record(w, m);
  assert.equal(pool.Count, 0);
  for (let i = 0; i < 2; i++) {
    advance(w, r, dt);
    record(w, m);
  }
  assert.equal(pool.Count, 2);
  const d = pool.Data, stride = d.length / pool.Capacity;
  for (let i = 0; i < 3; i++) {
    const end = d[i] + d[12+i] / 2;
    const start = d[stride+i] - d[stride+12+i] / 2;
    assert.ok(Math.abs(end - start) < 1e-5);
  }
  assert.notEqual(d[12], d[stride+12]);
  const origin = d.slice(0, 3);
  m.Alive = false;
  record(w, m);
  ageParticles(pool, look.TrailSeconds * 0.5);
  assert.equal(pool.Count, 2);
  assert.deepEqual(d.slice(0, 3), origin);
  ageParticles(pool, look.TrailSeconds);
  assert.equal(pool.Count, 0);
});

test('the nearest obstruction wins within a single substep, even with reversed enemy slot order', () => {
  for (const rock of [false, true]) {
    const { w, r, target } = setup(point(-100));
    const closer = w.Enemies[1];
    reset(closer, point(-99.99), identity);
    closer.Radius = target.Radius = 2.7;
    closer.Velocity = new Vec3(0, 0, 0);
    if (rock) asteroid(w.Asteroids, 0, -0.9, -99.98, 0, 0, 0, 4, 0, 1, 0, 0, 0, 0.5, 0.5, 0.5, 0);
    fire(w, r, 0);
    const hits = advance(w, r, 1);
    assert.equal(hits.length, 1);
    assert.equal(hits[0].HitEnemy, !rock);
    assert.equal(target.Shield, target.MaxShield);
    assert.equal(closer.Shield, rock ? closer.MaxShield : 0);
  }
});
