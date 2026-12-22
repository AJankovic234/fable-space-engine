import test from 'node:test';
import assert from 'node:assert/strict';
import { createMatch, createExercise, start, capture, step, pause } from '../../build/Game/Training/Duel.js';
import { cycle, resolve, update } from '../../build/Game/Combat/SubsystemTarget.js';
import { subsystemRow } from '../../build/UI/Hud/HudContacts.js';
import { AsteroidFieldModule_add as rock } from '../../build/Engine/Physics/AsteroidField.js';
import { ShipModule_reset as reset } from '../../build/Engine/Physics/ShipState.js';
import { step as fly } from '../../build/Engine/Physics/Physics.js';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';

const dt=1/120;
const name=v=>v.cases()[v.tag];
const keys=()=>({HeldCodes:new Set(),ShieldOrders:[],Down:new Uint8Array(50),Pressed:new Uint8Array(50),
  StickX:0,StickY:0,WheelThrottle:0,HoldStick:false});
function press(s,key){
  const input=keys();
  input.Pressed[key]=1;
  capture(s,input);
}
function setup(){
  const s=createMatch(-1,1,true,true), w=s.World, p=w.Player, e=w.Enemies[0];
  e.Position=e.PrevPosition=new Vec3(0,8000,-150);
  e.Rotation=identity;
  e.Velocity=p.Velocity=new Vec3(0,0,0);
  e.Controls.Throttle=p.Controls.Throttle=0;
  start(s);
  return {s,w,p,e};
}

test('one press per system, then normal aim, with no inheritance on target switch, pause, reset or exercises',()=>{
  const {s,w,p}=setup();
  for(const part of [0,2,3,5,4,1,6,undefined]){
    press(s,49);
    assert.equal(resolve(w,0)?.[0],part);
  }
  press(s,49);
  press(s,15);
  assert.equal(s.Target,1);
  assert.equal(p.Systems.Focus,undefined);
  pause(s);
  press(s,49);
  assert.equal(p.Systems.Focus,undefined);
  assert.ok(cycle(w,1));
  reset(p,p.Position,p.Rotation);
  assert.equal(p.Systems.Focus,undefined);
  const drill=createExercise(-1,0);
  assert.equal(cycle(drill.World,0),false);
});

test('the free dogfight converges on the exposed surface and falls back when a rock masks the ship',()=>{
  const {s,w,p}=setup();
  press(s,49);
  const input=keys();
  for(let i=0;i<360;i++) step(s,input,1,dt);
  const solution=resolve(w,0)[1].fields[0];
  step(s,input,1,dt);
  assert.ok(Math.abs(p.Convergence-solution.Depth)<0.001);
  assert.ok(p.Convergence<150);
  s.Arena.Hidden[0]=true;
  step(s,input,1,dt);
  assert.equal(p.Convergence,0);
  assert.equal(p.Systems.Focus,undefined);
});

test('cover, range and sensor damage remove the firing solution, destruction frees the slot',()=>{
  const {w,p,e}=setup();
  const status=()=>name(resolve(w,0)[1]);
  cycle(w,0);
  assert.equal(status(),'Exposed');
  e.Position=new Vec3(0,8000,-650);
  assert.equal(status(),'Distant');
  e.Position=new Vec3(0,8000,-400);
  p.Systems.Faults[5]=2;
  assert.equal(status(),'Distant');
  p.Systems.Faults[5]=0;
  assert.equal(status(),'Exposed');
  rock(w.Asteroids,0,8000,-220,0,0,0,15,0,1,0,0,0,0.5,0.5,0.5,0);
  assert.equal(status(),'Blocked');
  update(w,0,0);
  assert.equal(p.Convergence,0);
  w.Asteroids.Count=0;
  e.Alive=false;
  update(w,0,0);
  e.Alive=true;
  assert.equal(resolve(w,0),undefined);
});

test('the requested system cannot redirect a miss, penetrate a shield or disable a different zone',()=>{
  for(const variant of ['miss','shield','wrong side','engine']){
    const {w,p,e}=setup();
    e.Shield=variant==='shield'?50:0;
    e.ShieldDelay=5;
    if(variant==='miss') e.Position=new Vec3(20,8000,-150);
    cycle(w,0);
    if(variant==='wrong side') for(let i=0;i<3;i++) cycle(w,0); // sensors on the far face
    update(w,0,150); // Default duel convergence for the widely spaced barrels.
    if(variant==='wrong side') assert.equal(name(resolve(w,0)[1]),'NoAngle');
    const rotation=p.Rotation;
    p.Controls.Fire=true;
    fly(w,dt);
    p.Controls.Fire=false;
    for(let i=0;i<175 && w.Lasers.Count;i++) fly(w,dt);
    assert.deepEqual(p.Rotation,rotation);
    assert.equal(e.Systems.Faults[5],0);
    assert.equal(e.Systems.Faults[0]>0,variant==='engine' || variant==='wrong side',variant);
    if(variant==='miss') assert.equal(w.PlayerLaserHits,0);
    if(variant==='shield') assert.ok(e.Shield<50 && e.Hull===e.MaxHull);
  }
});

test('subsystem row separates angle, protection, actual downtime, recovery and range',()=>{
  const {w,e}=setup();
  cycle(w,0);
  function row(piercing=false){
    const text=[];
    subsystemRow({save(){},restore(){},fillRect(){},fillText(t){text.push(t);}},
      {X:0,Y:0,W:220,H:128},e,piercing,...resolve(w,0));
    return text;
  }
  assert.deepEqual(row(),['[Z] ANTRIEB','SCHILD']);
  assert.equal(row(true)[1],'ANGREIFBAR');
  e.Shield=0;
  e.ShieldDelay=1;
  e.Systems.Faults[0]=0.005;
  assert.equal(row()[1],'AUS 1 s');
  fly(w,dt);
  assert.equal(row()[1],'ANGREIFBAR');
  cycle(w,0);
  assert.equal(row()[1],'LINKE FLANKE');
  e.Systems.Faults[3]=2;
  assert.equal(row()[1],'GESICHERT');
  e.Position=new Vec3(0,8000,-750);
  assert.equal(row()[1],'ZU WEIT');
});
