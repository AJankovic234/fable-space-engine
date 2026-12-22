import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, stateName, DT } from '../combat-sim.mjs';
import { AI_update as update, AI_raidArmed as raid, AI_resync as resync } from '../../build/Game/Combat/AI.js';
import { TradeSystem_createCargo as cargo } from '../../build/Game/Economy/TradeSystem.js';
import { Missiles_create as rack } from '../../build/Game/Combat/Turret.js';
import { LaserPoolModule_spawn as shoot } from '../../build/Engine/Physics/LaserPool.js';
import { AsteroidFieldModule_add as asteroid } from '../../build/Engine/Physics/AsteroidField.js';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';

const SCOUT = 1, WING = 2, WITHDRAWAL = 4;

// Hold the ship on a constant course while the AI evaluates a crossing shot.
// The shooter is off axis and the player never presses the trigger.
function crossing({ team=WING, vz=70, life=1.25, shield=12, hull=38, damage=12, pirates=false }={}) {
  const sim = createSim();
  const {world,brains} = sim, brain = brains[0];
  const ship = spawn(sim,0,SCOUT,new Vec3(0,0,-220));
  ship.Velocity = new Vec3(0,0,70);
  ship.Hull = hull;
  ship.Shield = shield;
  brain.HealthAtEntry = hull+shield;
  const lasers = world.Lasers;
  shoot(lasers,-420,0,-220,520,0,vz,0,0,0,1,damage,team);
  lasers.Data[10] = life;
  const hold = cargo(16), missiles = rack();
  function fly(ticks) {
    for (let i=0; i<ticks; i++) {
      if (pirates) raid(world,brains,hold,missiles,DT);
      else update(world,brains,DT);
      world.Time += DT;
      ship.Position = new Vec3(0,0,-220+70*world.Time);
      lasers.Data[0] = -420+520*world.Time;
      lasers.Data[2] = -220+vz*world.Time;
      lasers.Data[10] = life-world.Time;
      if (lasers.Data[10] <= 0) lasers.Count = 0;
    }
  }
  return {ship,world,brains,brain,fly};
}

test('a closing crossfire triggers a delayed dodge on both sides of the campaign', () => {
  for (const pirates of [false,true]) {
    const {ship,brain,fly} = crossing({pirates});
    fly(32);
    assert.equal(brain.Jink,0);
    fly(24);
    assert.ok(brain.Jink>0);
    assert.equal(ship.Controls.Fire,false);
    assert.ok(Math.abs(ship.Controls.Pitch)+Math.abs(ship.Controls.Yaw)>0);
    assert.equal(ship.Shield,12);
  }
});

test('a scout holds its course against misses, friendly fire, expired shots and covered approaches', () => {
  for (const options of [{vz:0},{team:1},{life:0.5},{damage:0},{cover:true},{fault:true}]) {
    const {ship,world,brain,fly} = crossing(options);
    if (options.cover) asteroid(world.Asteroids,-70,0,-200,0,0,0,22,0,1,0,0,0,0.5,0.5,0.5,0);
    if (options.fault) ship.Systems.Faults[5] = 3;
    fly(56);
    assert.equal(brain.Jink,0,JSON.stringify(options));
    assert.notEqual(brain.Maneuver,WITHDRAWAL);
  }
});

test('loading clears observation time without changing the course of the projectile', () => {
  const {world,brains,brain,fly} = crossing();
  fly(32);
  const before = world.Lasers.Data.slice(0,12);
  resync(world,brains);
  assert.deepEqual(world.Lasers.Data.slice(0,12),before);
  fly(24);
  assert.equal(brain.Jink,0);
});

test('an ace anticipates critical hull damage from visible incoming fire, without changing damage or equipment',()=>{
  for(const [skill,damage,shield,retreat] of [
    [0.08,12,0,false],[0.5,12,0,false],[0.97,12,0,true],[0.97,4,0,false],[0.97,12,12,false]
  ]){
    const {brain,ship,fly}=crossing({hull:27,shield,damage});
    brain.Skill=skill;
    fly(70);
    assert.equal(brain.Maneuver===WITHDRAWAL,retreat);
    assert.equal(ship.Hull,27);
    assert.equal(ship.Shield,shield);
  }
});

test('depleted shields and hull turn the same approach into a temporary withdrawal', () => {
  for (const [hull,shield,damage,retreat] of [[38,12,60,false],[18,12,12,false],[27,0,12,false],[27,0,30,true],[18,0,12,true]]) {
    const {ship,brain,fly} = crossing({hull,shield,damage});
    fly(56);
    assert.equal(brain.Maneuver===WITHDRAWAL,retreat);
    if (!retreat) continue;
    assert.equal(stateName(brain),'Evade');
    assert.equal(ship.Controls.Fire,false);
    assert.ok(brain.EvadeDuration>ship.ShieldRechargeDelay);
    fly(120);
    assert.equal(brain.Maneuver,WITHDRAWAL);
    fly(Math.ceil(brain.EvadeDuration/DT));
    assert.notEqual(brain.Maneuver,WITHDRAWAL);
    assert.ok(['Chase','Attack'].includes(stateName(brain)));
  }
});
