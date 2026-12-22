import test from 'node:test';
import assert from 'node:assert/strict';
import {
  Inbound_create as incoming, Inbound_launch as launch, Inbound_update as update, Inbound_divert as divert,
  Missiles_create as rack, Missiles_tryLaunch as fire, Missiles_update as advance,
  Missiles_seduce as seduce, Missiles_expire as expire,
} from '../../build/Game/Combat/Turret.js';
import { WorldModule_create as create } from '../../build/Engine/Physics/SimulationWorld.js';
import {
  ShipModule_createInterceptor as interceptor,
  ShipModule_reset as reset
} from '../../build/Engine/Physics/ShipState.js';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';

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

function closeTo(w, s, range) {
  for (let i = 0; i < 600 && distance(s.Body.Position, w.Player.Position) > range; i++) assert.equal(update(w, s, dt), 0);
}
// Jede Rakete meldet ihre Ergebnisse bis zum Ende: 5 heißt wieder aufgeschaltet.
function outcomes(w, s) {
  const seen = [];
  for (let i = 0; i < 900 && s.Body.Alive; i++) {
    const result = update(w, s, dt);
    if (result !== 0) seen.push(result);
  }
  return seen;
}

test('the seeker follows a decoy dropped close in and loses its diversion on the next launch', () => {
  const { w, s, source } = scene();
  launch(s, source, w.Player);
  closeTo(w, s, 100);
  divert(s, w.Player);
  const ejected = s.Decoy;
  assert.ok(s.Diverted);
  for (let i = 0; i < 24; i++) update(w, s, dt);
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

test('a decoy dropped far out burns out after 0.8 seconds and the seeker reacquires', () => {
  const { w, s, source } = scene();
  launch(s, source, w.Player);
  closeTo(w, s, 230);
  divert(s, w.Player);
  const age = s.Body.Age;
  let steps = 0;
  for (; s.Diverted && steps < 240; steps++) {
    const result = update(w, s, dt);
    if (s.Diverted) assert.equal(result, 0);
    else assert.equal(result, 5);
  }
  assert.ok(Math.abs(steps - 0.8 / dt) <= 1, steps + ' steps');
  assert.ok(s.Body.Age >= age + 0.8 - 1e-9);
  assert.deepEqual(outcomes(w, s), [1]);
  assert.equal(w.Player.Shield, w.Player.MaxShield - 28);
});

test('a burnt-out decoy with its ship outside the seeker cone destroys the missile in flight', () => {
  const { w, s, source } = scene();
  launch(s, source, w.Player);
  closeTo(w, s, 230);
  divert(s, w.Player);
  reset(w.Player, new Vec3(260, 0, -260), identity);
  w.Player.Velocity = pos(0);
  assert.deepEqual(outcomes(w, s), [2]);
  assert.equal(s.Body.Alive, false);
  assert.ok(distance(s.Body.Position, s.Decoy) > 3);
  assert.equal(w.Player.Shield, w.Player.MaxShield);
  assert.equal(events(w, 'ShipHit').length, 0);
});

test('a decoy dropped at the last moment cannot pull the missile off the hull', () => {
  const { w, s, source } = scene();
  launch(s, source, w.Player);
  closeTo(w, s, w.Player.Radius + 9);
  divert(s, w.Player);
  assert.ok(s.Diverted);
  assert.deepEqual(outcomes(w, s), [1]);
  assert.equal(w.Player.Shield, w.Player.MaxShield - 28);
  assert.equal(events(w, 'PlayerHitFrom').length, 1);
});

test('own missiles follow the same decoy rule: reacquire in the cone, otherwise self-destruct', () => {
  const { w } = scene();
  const enemy = w.Enemies[0];
  reset(w.Player, pos(0), identity);
  reset(enemy, pos(-300), identity);
  enemy.Velocity = pos(0);
  const r = rack();
  fire(w, r, 0);
  const m = r.Missiles.find(x => x.Alive);
  advance(w, r, 0.3);
  seduce(m, new Vec3(0, 400, -200), new Vec3(0, 300, 0));
  assert.ok(Math.abs(m.DecoyUntil - (m.Age + 0.8)) < 1e-9);
  assert.equal(expire(w, m, enemy), 0);
  m.Age = m.DecoyUntil;
  assert.equal(expire(w, m, enemy), 1);
  assert.equal(m.Decoy, undefined);
  assert.ok(m.Alive);

  seduce(m, new Vec3(0, 400, -200), new Vec3(0, 300, 0));
  reset(enemy, new Vec3(0, 0, 50), identity);
  let impacts = [];
  for (let i = 0; i < 130 && m.Alive; i++) impacts = impacts.concat(advance(w, r, dt));
  assert.equal(m.Alive, false);
  assert.equal(impacts.length, 1);
  assert.equal(impacts[0].HitEnemy, false);
  assert.equal(enemy.Shield, enemy.MaxShield);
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
  assert.ok(s.Body.Age < s.Body.Profile.LaunchDelay);
  assert.ok(Math.abs(distance(from, s.Body.Position) - 0.03 * s.Body.Profile.LaunchSpeed) < 1e-6);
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
