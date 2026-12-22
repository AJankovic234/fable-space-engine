import test from 'node:test';
import assert from 'node:assert/strict';
import { create, dt } from '../../build/Game/Training/CombatLab.js';
import { step as physics } from '../../build/Engine/Physics/Physics.js';
import { Vec3, Quat } from '../../build/Engine/Math/Math3D.js';

const side = Kit => ({ Hull: 0, Kit, Skill: 1, Count: 2 });
const cryo = 10, shieldRelay = 3;

function hit(source, kit, damageEnabled = true) {
  const enemy = source === 'enemy';
  const { World: w, RedStats, BlueStats } = create({
    Seed: 0, Blue: side(enemy ? shieldRelay : kit), Red: side(enemy ? kit : shieldRelay)
  });
  w.DamageEnabled = damageEnabled;
  const allies = [w.Player, w.Wingman];
  const shooters = enemy ? w.Enemies : allies;
  const [bystander, target] = enemy ? allies : w.Enemies;
  const shooter = shooters[source === 'wingman' ? 1 : 0];
  const stats = enemy ? RedStats : BlueStats;
  for (const ship of [...allies, ...w.Enemies]) {
    const firingSide = shooters.includes(ship);
    ship.Position = new Vec3(ship === shooter || ship === target ? 40 : -40, 8000, firingSide ? 40 : -40);
    ship.Rotation = firingSide ? new Quat(0, 0, 0, 1) : new Quat(0, 1, 0, 0);
    ship.Velocity = new Vec3(0, 0, firingSide ? 0 : 40);
    ship.Controls.Throttle = 0;
  }
  shooter.Systems.Faults[2] = 4; // Disable the port gun for exactly one bolt.
  shooter.Controls.Fire = true;
  physics(w, dt);
  shooter.Controls.Fire = false;
  assert.equal(stats.Shots, 1);
  for (let i = 0; i < 30 && !stats.Hits; i++) physics(w, dt);
  assert.equal(stats.Hits, 1);
  assert.equal(bystander.ShieldDelay, 0);
  assert.ok(bystander.Velocity.Z > 0);
  return { target, bystander };
}

for (const source of ['player', 'wingman', 'enemy']) {
  test(`one ${source} cryo bolt slows only the ship it hits and delays its shield relay`, () => {
    const { target, bystander } = hit(source, cryo);
    assert.ok(Math.abs(target.Velocity.Z - 0.72 * bystander.Velocity.Z) < 1e-5);
    assert.ok(target.ShieldDelay >= 3.5);
  });
}

test('ordinary lasers and damage-disabled cryo hits do not apply the cryo effect', () => {
  for (const { target, bystander } of [hit('player', 0), hit('player', cryo, false)]) {
    assert.equal(target.Velocity.Z, bystander.Velocity.Z);
    assert.ok(target.ShieldDelay <= target.ShieldRechargeDelay);
  }
});
