import test from 'node:test';
import assert from 'node:assert/strict';
import {
  Inbound_create as incoming, Inbound_launch as launch, Inbound_update as update, Inbound_divert as divert,
  Missiles_create as rack, Missiles_tryLaunch as fire, Missiles_update as advance,
} from '../build/Turret.js';
import {
  WorldModule_create as create, ShipModule_createInterceptor as interceptor, ShipModule_reset as reset,
} from '../build/PhysicsAndPool.js';
import { Vec3, QuatModule_identity as identity } from '../build/Math3D.js';

const dt = 1 / 120;
const pos = z => new Vec3(0, 0, z);
const distance = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const events = (w, name) => w.Events.filter(e => e.cases()[e.tag] === name);
function scene() {
  const w = create(1), source = w.Enemies[0], s = incoming();
  w.Wingman = interceptor();
  w.Wingman.Team = 2;
  for (const [ship, z] of [[source, 0], [w.Wingman, -120], [w.Player, -260]]) {
    reset(ship, pos(z), identity);
    ship.Velocity = pos(0);
  }
  return { w, s, source };
}
function finish(w, s) {
  for (let i = 0; i < 600; i++) {
    const result = update(w, s, dt);
    if (result !== 0) return result;
  }
  assert.fail('missile failed to terminate');
}

test('a missile passes the other ally and deals 28 damage once, retaining the impact point', () => {
  const { w, s, source } = scene();
  launch(s, source, w.Player);
  divert(s, w.Wingman);
  assert.equal(s.Diverted, false);
  assert.equal(finish(w, s), 1);
  assert.equal(w.Wingman.Shield, w.Wingman.MaxShield);
  assert.equal(w.Player.Shield, w.Player.MaxShield - 28);
  assert.equal(events(w, 'PlayerHitFrom').length, 1);
  assert.equal(s.Body.Alive, false);
  const impact = s.Body.Position;
  assert.ok(Math.abs(distance(impact, w.Player.Position) - (w.Player.Radius + 1.8)) < 1e-6);
  assert.equal(update(w, s, dt), 0);
  assert.deepEqual(s.Body.Position, impact);
  assert.equal(events(w, 'ShipHit').length, 1);
});

test('a fast crossing hits between ticks even when neither endpoint overlaps', () => {
  const { w, s, source } = scene();
  launch(s, source, w.Wingman);
  const z = s.Body.Position.Z + s.Body.Velocity.Z * 0.05;
  w.Wingman.PrevPosition = new Vec3(-10, 0, z);
  w.Wingman.Position = new Vec3(10, 0, z);
  w.Wingman.Velocity = new Vec3(200, 0, 0);
  assert.equal(update(w, s, 0.1), 1);
  assert.ok(s.Body.Position.Z > z && s.Body.Position.Z < s.Body.PrevPosition.Z);
  assert.equal(w.Wingman.Shield, 0);
  assert.equal(w.Wingman.Hull, w.Wingman.MaxHull - 3);
  assert.equal(events(w, 'PlayerHitFrom').length, 0);
});

test('the seeker follows a moving decoy and loses its diversion on the next launch', () => {
  const { w, s, source } = scene();
  launch(s, source, w.Player);
  for (let i = 0; i < 36; i++) update(w, s, dt);
  divert(s, w.Player);
  const ejected = s.Decoy;
  assert.ok(s.Diverted);
  for (let i = 0; i < 36; i++) update(w, s, dt);
  assert.ok(s.Decoy.Y > ejected.Y && s.Decoy.X > ejected.X);
  assert.ok(s.Body.Position.X > 1 && s.Body.Position.Y > 1);
  assert.equal(finish(w, s), 2);
  assert.ok(distance(s.Body.Position, s.Decoy) <= 3.00001);
  assert.equal(events(w, 'ShipHit').length, 0);
  launch(s, source, w.Wingman);
  assert.equal(s.Diverted, false);
  w.DamageEnabled = false;
  assert.equal(finish(w, s), 1);
  assert.equal(w.Wingman.Shield, w.Wingman.MaxShield);
  assert.equal(w.Wingman.Hull, w.Wingman.MaxHull);
});

test('losing a target never redirects to the player and expiry stops at the remaining flight time', () => {
  const { w, s, source } = scene();
  launch(s, source, w.Wingman);
  w.Wingman.Alive = false;
  assert.equal(update(w, s, dt), 3);
  assert.equal(update(w, s, dt), 0);
  launch(s, source, w.Player);
  const from = s.Body.Position;
  s.Body.Life = 0.03;
  assert.equal(update(w, s, 2), 3);
  assert.ok(Math.abs(distance(from, s.Body.Position) - 0.03 * 185) < 1e-6);
  launch(s, source, w.Player);
  divert(s, w.Player);
  s.Body.Life = 0.03;
  assert.equal(update(w, s, 2), 2);
  assert.equal(events(w, 'ShipHit').length, 0);
});

test('only a surviving enemy losing its shield in wing training emits EnemyShieldLost', () => {
  for (const [wing, shield, hull, expected] of [
    [true, 25, 45, 1], [false, 25, 45, 0], [true, 0, 45, 0], [true, 25, 5, 0],
  ]) {
    const { w, source } = scene();
    if (!wing) w.Wingman = undefined;
    reset(w.Player, pos(0), identity);
    reset(source, pos(-100), identity);
    source.Velocity = pos(0);
    source.Shield = shield;
    source.Hull = hull;
    const r = rack();
    fire(w, r, 0);
    const hits = advance(w, r, 0.6);
    assert.ok(hits[0].HitEnemy);
    const losses = events(w, 'EnemyShieldLost');
    assert.equal(losses.length, expected);
    if (expected) assert.deepEqual(losses[0].fields, [0, 0]);
  }
});
