import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import * as squad from '../../build/Game/Combat/Squadron.js';
import { createSim, spawn } from '../combat-sim.mjs';

const drone = 0, scout = 1, commander = 4, blocker = 5;

function encounter(role = scout) {
  const sim = createSim(), { world, brains } = sim;
  const group = squad.create(brains.length), loot = [];
  const ship = spawn(sim, 0, role, new Vec3(0, 0, -300));
  ship.Shield = 0;
  ship.Hull = ship.MaxHull * 0.42;
  brains[0].Morale.Broken = true;
  const decide = (pirates = true, reserve = false) =>
    squad.decide(group, world, brains, loot, pirates, reserve);
  return { sim, group, loot, ship, decide };
}

test('a broken pirate at 42% yields once as the escort reaches 400 m', () => {
  const { sim, group, loot, ship, decide } = encounter();
  const guard = spawn(sim, 1, blocker, new Vec3(399.9, 0, -300));
  decide();
  assert.ok(ship.Alive);
  assert.equal(group.Cover, 1);
  assert.ok(sim.brains[1].EscortPost);

  guard.Position = new Vec3(400, 0, -300);
  assert.match(decide()[1], /ergibt sich/);
  assert.equal(ship.Alive, false);
  assert.ok(guard.Alive);
  assert.equal(group.Wounded, -1);
  assert.equal(group.Cover, -1);
  assert.equal(sim.brains[1].EscortPost, undefined);
  assert.deepEqual(decide(), [false, '']);
  assert.equal(loot.length, 1);
  assert.equal(sim.world.Events.length, 0);
});

test('early surrender needs broken morale, no shield, damaged hull and no reserve', () => {
  const { sim, ship, decide } = encounter();
  ship.Hull = ship.MaxHull * 0.4201;
  decide();
  assert.ok(ship.Alive);
  ship.Hull = ship.MaxHull * 0.2001;
  ship.Shield = 1;
  decide();
  assert.ok(ship.Alive);
  ship.Shield = 0;
  decide(true, true);
  assert.ok(ship.Alive);
  sim.brains[0].Morale.Broken = false;
  decide();
  assert.ok(ship.Alive);

  ship.Hull = ship.MaxHull * 0.20;
  decide(true, true);
  assert.equal(ship.Alive, false);
});

test('broken morale never removes mission targets, drones or commanders', () => {
  for (const [role, pirates] of [[scout, false], [drone, true], [commander, true]]) {
    const { ship, loot, decide } = encounter(role);
    for (const hull of [0.35, 0.20]) {
      ship.Hull = ship.MaxHull * hull;
      decide(pirates);
      assert.ok(ship.Alive, `role ${role}, hull ${hull}`);
      assert.equal(loot.length, 0);
    }
  }
});
