import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, DT } from '../combat-sim.mjs';
import { AI_updateArmed as update } from '../../build/Game/Combat/AI.js';
import { Missiles_create as createRack, Missiles_tryLaunch as launch } from '../../build/Game/Combat/Turret.js';
import { AsteroidFieldModule_add as asteroid } from '../../build/Engine/Physics/AsteroidField.js';
import { Vec3, QuatModule_fromAxisAngle as axisAngle } from '../../build/Engine/Math/Math3D.js';

const SCOUT = 1;
const point = z => new Vec3(0, 0, z);

function encounter() {
  const sim = createSim();
  const { world, brains } = sim;
  const scout = spawn(sim, 0, SCOUT, point(-220));
  scout.Velocity = point(0);
  const rack = createRack();
  launch(world, rack, 0);
  const missile = rack.Missiles[0];
  assert.ok(missile.Alive);
  missile.Position = point(-40);
  missile.Velocity = point(-200);
  missile.Age = 1;
  missile.Life = missile.Profile.Lifetime - missile.Age;
  world.Player.Rotation = axisAngle(new Vec3(0, 1, 0), Math.PI);

  const empty = createRack();
  for (let i = 0; i < 1 / DT && !scout.Controls.Fire; i++) update(world, brains, empty, DT);
  assert.equal(scout.Controls.Fire, true);
  assert.equal(brains[0].Jink, 0);
  return { world, brains, scout, rack, missile };
}

test('a scout interrupts its burst for an incoming missile even with the shooter turned away', () => {
  const { world, brains, scout, rack } = encounter();
  for (let i = 0; i < 0.1 / DT && !brains[0].Jink; i++) update(world, brains, rack, DT);
  assert.ok(brains[0].Jink > 0);
  assert.equal(scout.Controls.Fire, false);
});

for (const [condition, change] of [
  ['diverted', m => { m.Decoy = new Vec3(50, 0, -180); }],
  ['inactive', m => { m.Alive = false; }],
  ['targeting another ship', m => { m.Target = 1; }],
  ['receding', m => { m.Velocity = point(200); }],
  ['passing wide', m => { m.Velocity = new Vec3(160, 0, -120); }],
  ['expired', m => { m.Life = 0; }],
  ['occluded', (_, w) => asteroid(w.Asteroids, 0, 0, -130, 0, 0, 0, 8, 0, 1, 0, 0, 0, 0.5, 0.5, 0.5, 0)],
  ['harmless', (_, w) => { w.DamageEnabled = false; }],
  ['just launched', m => { m.Age = 0.05; }],
]) {
  test(`a scout ignores a missile that is ${condition}`, () => {
    const { world, brains, rack, missile } = encounter();
    change(missile, world);
    for (let i = 0; i < 0.1 / DT; i++) {
      update(world, brains, rack, DT);
      assert.equal(brains[0].Jink, 0);
    }
  });
}
