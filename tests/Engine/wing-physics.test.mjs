import test from 'node:test';
import assert from 'node:assert/strict';
import {
  WorldModule_create as create,
  WorldModule_reset as reset
} from '../../build/Engine/Physics/SimulationWorld.js';
import {
  ShipModule_createInterceptor as interceptor,
  ShipModule_reset as resetShip
} from '../../build/Engine/Physics/ShipState.js';
import { LaserPoolModule_spawn as bolt } from '../../build/Engine/Physics/LaserPool.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';

const dt = 1 / 120;
const [player, enemy, wingman] = [0, 1, 2];
const events = (w, name) => w.Events.filter(e => e.cases()[e.tag] === name);
function park(ship, z) {
  resetShip(ship, new Vec3(600, 500, z), identity);
  ship.Velocity = new Vec3(0, 0, 0);
  ship.Controls.Throttle = 0;
}
function formation() {
  const w = create(1);
  w.Wingman = interceptor();
  w.Wingman.Team = wingman;
  park(w.Wingman, 40);
  park(w.Player, 0);
  park(w.Enemies[0], -60);
  return w;
}

// Cross the whole formation in one step to force a swept, nearest-hit decision.
function shoot(w, team, start, end, damage = 3) {
  assert.ok(bolt(w.Lasers, 600, 500, start, 0, 0, (end - start) / dt, 0, 0, 0, 1, damage, team));
  step(w, dt);
}

test('wingman fires from slot -2 through the player, counting only bolts that hit an enemy', () => {
  const w = formation(), wing = w.Wingman, target = w.Enemies[0];
  wing.Convergence = 100;
  wing.Controls.Fire = true;
  step(w, dt);
  wing.Controls.Fire = false;
  const shot = events(w, 'LaserFired')[0];
  assert.deepEqual([shot.fields[0], shot.fields[2]], [wingman, -2]);
  assert.equal(w.Lasers.Count, 2);
  assert.deepEqual([...w.Lasers.Team.slice(0, 2)], [wingman, wingman]);
  assert.deepEqual([...w.Lasers.Owner.slice(0, 2)], [2, 2]); // OwnerBattery
  assert.equal(w.WingmanHits, 0);
  for (let i = 0; i < 60 && w.Lasers.Count; i++) step(w, dt);
  assert.equal(w.WingmanHits, 2);
  assert.equal(target.Shield, target.MaxShield - 2 * wing.LaserDamage);
  assert.equal(w.Player.Shield, w.Player.MaxShield);
  shoot(w, player, 60, -80);
  assert.equal(wing.Shield, wing.MaxShield);
  assert.equal(target.Shield, target.MaxShield - 2 * wing.LaserDamage - 3);
  assert.equal(w.WingmanHits, 2);
  reset(w, 0);
  assert.equal(w.Wingman, undefined);
  assert.equal(w.WingmanHits, 0);
});

test('an enemy bolt hits the first live ally and a wingman loss is distinct from a player loss', () => {
  const w = formation();
  shoot(w, enemy, 60, -80, 1000);
  const loss = events(w, 'ShipDestroyed')[0];
  assert.deepEqual([loss.fields[0], loss.fields[2]], [wingman, -2]);
  assert.ok(!w.Wingman.Alive && w.Player.Alive);
  assert.equal(w.Player.Shield, w.Player.MaxShield);
  assert.equal(events(w, 'PlayerHitFrom').length, 0);
  shoot(w, enemy, 60, -80);
  assert.equal(w.Player.Shield, w.Player.MaxShield - 3);
  assert.equal(events(w, 'PlayerHitFrom').length, 1);

  const reverse = formation();
  shoot(reverse, enemy, -80, 60);
  assert.equal(reverse.Enemies[0].Shield, reverse.Enemies[0].MaxShield);
  assert.equal(reverse.Player.Shield, reverse.Player.MaxShield - 3);
  assert.equal(reverse.Wingman.Shield, reverse.Wingman.MaxShield);
});

test('wingman flies, recharges during the friendly pulse and collides without earning laser hits', () => {
  const w = formation(), wing = w.Wingman, target = w.Enemies[0];
  w.Pilot.PulseTime = 1;
  wing.Shield = target.Shield = 10;
  wing.Controls.Throttle = 1;
  step(w, dt);
  assert.ok(wing.Position.Z < 40 && wing.Shield > 10);
  assert.equal(target.Shield, 10);
  park(wing, -58);
  wing.Velocity = new Vec3(0, 0, -12);
  step(w, dt);
  assert.ok(wing.Shield < wing.MaxShield && target.Shield < 10);
  assert.equal(events(w, 'CollisionImpact')[0].fields[2], false);
  assert.equal(w.WingmanHits, 0);
});
