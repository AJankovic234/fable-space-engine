import test from 'node:test';
import assert from 'node:assert/strict';
import { solve } from '../../build/Game/Combat/SubsystemAim.js';
import { standardLaser } from '../../build/Game/Combat/CombatCore.js';
import { EnemyProfiles_configure as configure } from '../../build/Game/Combat/EnemyProfiles.js';
import { WorldModule_create as create } from '../../build/Engine/Physics/SimulationWorld.js';
import { ShipModule_reset as reset } from '../../build/Engine/Physics/ShipState.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { Collision_segmentObb as intersect } from '../../build/Engine/Physics/Collisions.js';
import {
  Vec3, QuatModule_identity as identity, QuatModule_rotateVec3 as rotate,
  QuatModule_fromAxisAngle as axisAngle, QuatModule_lookRotation as look,
} from '../../build/Engine/Math/Math3D.js';

const engine = 0, jets = 1, port = 2, starboard = 3, generator = 4, sensors = 5, reactor = 6;
const dt = 1/120, bank = axisAngle(new Vec3(1,2,-3), 1.17);
const offset = (a,b,t=1) => new Vec3(a.X+b.X*t, a.Y+b.Y*t, a.Z+b.Z*t);
const distance = (a,b) => Math.hypot(a.X-b.X, a.Y-b.Y, a.Z-b.Z);

function setup(world, role, rotation, view) {
  const p = world.Player, e = world.Enemies[0];
  configure(e, role, 1);
  reset(e, new Vec3(70,8000,-50), rotation);
  e.Velocity = new Vec3(0,0,0);
  e.Controls.Throttle = e.Shield = 0;
  e.ShieldDelay = 2;
  e.Systems.Enabled = true;
  reset(p, offset(e.Position, rotate(rotation, view)), identity);
  return [p,e];
}

function fire(world, aim) {
  const p = world.Player;
  p.Rotation = look(offset(aim.Lead,p.Position,-1), new Vec3(0,1,0));
  p.Convergence = aim.Depth;
  p.Controls.Fire = true;
  step(world,dt);
  p.Controls.Fire = false;
  for (let i=0; i<160 && world.Lasers.Count; i++) step(world,dt);
}

test('both converging bolts strike the indicated first surface on all six hulls, including rolled targets', () => {
  const world = create(1);
  const views = [
    [engine,0,0,100], [jets,-90,0,30], [port,-100,0,0], [starboard,100,0,0],
    [generator,0,100,0], [sensors,0,0,-100], [reactor,0,-100,0],
  ];
  for (let role=0; role<6; role++) for (const q of [identity,bank]) {
    for (const [part,x,y,z] of views) {
      const [p,e] = setup(world,role,q,new Vec3(x,y,z));
      const a = solve(p,e,part), label = `role ${role}, part ${part}`;
      assert.ok(a,label);
      const start = p.Position, end = offset(a.Spot,offset(a.Spot,start,-1));
      const t = intersect(e,start.X,start.Y,start.Z,end.X,end.Y,end.Z,0.15);
      assert.ok(Math.abs(t-0.5)<1e-6,label);
      const before = world.PlayerLaserHits;
      fire(world,a);
      assert.equal(world.PlayerLaserHits-before,2,label);
      assert.deepEqual(e.Systems.Faults.map(v => v>0), e.Systems.Faults.map((_,i) => i===part),label);
    }
  }
});

test('rear and oblique views expose only zones on the near faces, including wide aft corners', () => {
  const world = create(1);
  const visible = (role,view) => {
    const [p,e] = setup(world,role,bank,view);
    return [engine,jets,port,starboard,generator,sensors,reactor].filter(i => solve(p,e,i));
  };
  assert.deepEqual(visible(0,new Vec3(0,0,110)), [engine,jets]);
  assert.deepEqual(visible(1,new Vec3(0,0,110)), [engine]);
  assert.deepEqual(visible(0,new Vec3(-60,0,90)), [engine,jets,port]);
  assert.deepEqual(visible(0,new Vec3(60,0,-90)), [jets,port,starboard,sensors]);
  assert.deepEqual(visible(0,new Vec3(0,0,0)), []);
});

test('lead accounts for inherited velocity and bolt speed while impact follows the moving hull', () => {
  const world = create(1);
  const [p,e] = setup(world,2,identity,new Vec3(170,0,0));
  p.BoltSpeedScale = 1.35;
  p.Velocity = new Vec3(-20,12,8);
  e.Controls.Throttle = 0.5;
  e.Velocity = new Vec3(0,0,-e.CruiseSpeed*0.5);
  const a = solve(p,e,starboard);
  const time = a.Depth / (standardLaser.Speed*p.BoltSpeedScale);
  assert.ok(Math.abs(distance(p.Position,a.Lead)-a.Depth)<1e-8);
  assert.ok(distance(offset(a.Lead,p.Velocity,time),a.Impact)<1e-8);
  assert.ok(distance(offset(a.Spot,e.Velocity,time),a.Impact)<1e-8);
  fire(world,a);
  assert.ok(e.Systems.Faults[starboard]>0);
});

test('no marker for impossible intercepts or shots beyond bolt lifetime', () => {
  const [p,e] = setup(create(1),0,identity,new Vec3(0,0,100));
  e.Velocity = new Vec3(0,0,-700);
  assert.equal(solve(p,e,engine),undefined);
  e.Velocity = new Vec3(0,0,0);
  p.BoltSpeedScale = 0.1;
  assert.equal(solve(p,e,engine),undefined);
});
