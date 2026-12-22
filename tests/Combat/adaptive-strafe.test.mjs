import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn } from '../combat-sim.mjs';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { AsteroidFieldModule_add as rock } from '../../build/Engine/Physics/AsteroidField.js';
import { create, observe, apply } from '../../build/Game/Combat/PilotTactics.js';

const adaptive = 3;
function setup(hz) {
  const sim = createSim(), { world } = sim, target = world.Player;
  target.Position = new Vec3(0,8000,0);
  const ship = spawn(sim,0,1,new Vec3(0,8000,-280));
  const plan = create(), dt = 1/hz;
  const move = () => plan.Move.cases()[plan.Move.tag];
  // Keep the sight line fixed. Detect even a transient intercept during a run.
  function fly(vx,seconds) {
    target.Velocity = new Vec3(vx,0,0);
    let onset;
    for (let i=1; i<=Math.round(seconds*hz); i++) {
      observe(plan,adaptive,world,ship,target,1,dt,0.5);
      world.Time += dt;
      if (move()==='Intercept') onset ??= i*dt;
    }
    return onset;
  }
  return { world, fly, move, steer: () => apply(plan,adaptive,ship,target) };
}

test('adaptive pilots intercept a repeated lateral dodge at the same time at 30 and 120 Hz', () => {
  for (const vx of [-50,50]) {
    const times = [30,120].map(hz => {
      const { fly, move, steer } = setup(hz);
      assert.equal(fly(vx,0.8),undefined);
      assert.equal(fly(0,0.6),undefined);
      const onset = fly(vx,0.8);
      assert.equal(move(),'Intercept');
      assert.ok(steer().X * vx > 0);
      fly(-vx,0.1);
      assert.equal(move(),'Free');
      return onset;
    });
    assert.ok(Math.abs(times[0]-times[1]) <= 1/30 + 1e-9, times.join(' vs '));
  }
});

test('steady drift, opposite dodges, noise and interrupted visibility do not predict a dodge', () => {
  for (const hz of [30,120]) {
    const steady = setup(hz);
    assert.equal(steady.fly(50,3),undefined);
    for (const [reason,vx,duration] of [
      ['opposite',-50,0.8], ['weak',5,0.8], ['brief',50,0.1], ['cover',50,0.8],
    ]) {
      const { world, fly } = setup(hz);
      assert.equal(fly(vx,duration),undefined,reason);
      if (reason==='cover') rock(world.Asteroids,0,8000,-140,0,0,0,10,0,1,0,0,0,0.5,0.5,0.5,0);
      assert.equal(fly(0,0.6),undefined,reason);
      world.Asteroids.Count = 0;
      assert.equal(fly(50,0.8),undefined,reason);
    }
  }
});
