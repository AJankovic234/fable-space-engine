import test from 'node:test';
import assert from 'node:assert/strict';
import { targetPanel } from '../../build/UI/Hud/HudContacts.js';
import { createScenario } from '../../build/Game/Training/Duel.js';
import { update as tactics } from '../../build/Game/Training/DuelTactics.js';
import { navigate } from '../../build/Game/Training/DuelArena.js';
import { createSim, spawn, vec, DT } from '../combat-sim.mjs';
import { AI_update as update, AI_raid as raid, AI_resync as resync, AI_reset as reset, AI_reactionTime as delay } from '../../build/Game/Combat/AI.js';
import { hitShipAt as hit } from '../../build/Game/Combat/Damage.js';
import { step as physics } from '../../build/Engine/Physics/Physics.js';
import { AsteroidFieldModule_add as rock } from '../../build/Engine/Physics/AsteroidField.js';
import { BeamCombat_clear as clear } from '../../build/Game/Combat/HeavyWeapons.js';
import { Vec3, QuatModule_identity as identity, QuatModule_rotateVec3 as rotate } from '../../build/Engine/Math/Math3D.js';
import { TradeSystem_createCargo as cargo } from '../../build/Game/Economy/TradeSystem.js';
const v=(x,y,z)=>new Vec3(x,y,z), origin=v(0,8000,0), zero=v(0,0,0);
const scout=1,guard=7,shelter=8;
const normals=[v(0,0,1),v(0.8,0,0.6),v(-1,0,0),v(1,0,0),v(0,1,0),v(0,0,-1),v(0,-1,0)];
function setup(part=0, role=scout, pirates=false) {
  const sim=createSim(), {world:w,brains}=sim, p=w.Player, b=brains[0];
  const normal=normals[part], hold=cargo(16);
  p.Position=p.PrevPosition=vec.add(origin,normal,320);
  const e=spawn(sim,0,role,origin);
  e.Rotation=e.PrevRotation=identity;
  e.Velocity=zero;
  e.Systems.Enabled=true;
  e.Shield=0;
  e.ShieldDelay=10;
  b.HealthAtEntry=e.Hull;
  function strike(n=normal,amount=3) {
    hit(w,e,amount,false,0,vec.add(e.Velocity,n,-520),n);
  }
  function fly(frames) {
    for(let i=0;i<frames;i++) {
      if(pirates) raid(w,brains,hold,DT); else update(w,brains,DT);
      physics(w,DT);
    }
  }
  return {w,p,e,b,brains,normal,fly,strike};
}

function readout({e,b}) {
  const text=[];
  targetPanel({save(){},restore(){},fillRect(){},fillText(t){text.push(t);}},
    {X:0,Y:0,W:220,H:128},e,b,300,0,false);
  return text.at(-1);
}

test('all seven actual hull hits turn the damaged face away with normal flight controls after the pilot delay',()=>{
  for (const pirates of [false,true]) for (let part=0;part<7;part++){
    const s=setup(part,scout,pirates), {w,p,e,b,normal,fly,strike}=s;
    p.Systems.Focus=[0,(part+1)%7]; // the selected part does not identify the hit
    strike();
    assert.ok(e.Systems.Faults[part]>0);
    fly(Math.floor(delay(b)/DT));
    assert.equal(b.Defense,undefined);
    fly(10);
    assert.equal(b.Defense.Hit.Part,part);
    assert.equal(readout(s),'SCHÜTZT SYSTEM');
    assert.equal(e.Controls.Fire,false);
    assert.ok(vec.dot(normal,rotate(e.Rotation,normal))>0.85,'no instantaneous flip');
    fly(217);
    assert.ok(vec.dot(normal,rotate(e.Rotation,normal))<0,'exposure of part '+part);
    assert.equal(w.PlayerLaserHits,0);
  }
});

test('target selection and shield hits do not trigger a response, and repeat hits cannot keep the pilot in a loop',()=>{
  const {p,e,b,fly,strike}=setup(2);
  p.Systems.Focus=[0,2];
  e.Shield=10;
  strike();
  fly(75);
  assert.equal(e.Systems.Breach,undefined);
  assert.equal(b.Defense,undefined);
  e.Shield=0;
  strike(rotate(e.Rotation,normals[2]));
  fly(80);
  assert.equal(b.Maneuver,guard);
  const started=b.StateTime;
  const duration=b.EvadeDuration;
  assert.ok(duration<=2.1);
  // A hit on the dividing plane must stay on the same side after the rotation round trip.
  strike(rotate(e.Rotation,normals[2]));
  assert.equal(e.Systems.Faults[1],0);
  assert.equal(e.Systems.Breach,undefined);
  fly(30);
  assert.ok(b.StateTime>started);
  fly(Math.ceil((duration-started)/DT)-30+6); // allow one AI decision after the original deadline
  assert.ok(e.Systems.Faults[2]>0);
  assert.equal(b.Defense,undefined);
});

function withRock(){
  const s=setup(), {w,p}=s;
  p.Position=v(-58,8000,300);
  rock(w.Asteroids,-58,8000,20,0,0,0,40,0,1,0,0,0,1,1,1,0);
  return s;
}

test('a scout with a damaged engine reaches real cover, slows down and releases the manoeuvre on repair',()=>{
  const s=withRock(), {w,p,e,b,fly,strike}=s;
  assert.ok(clear(w,p.Position,e.Position));
  strike();
  fly(75);
  assert.equal(readout(s),'SUCHT DECKUNG');
  assert.equal(b.Maneuver,shelter);
  const hull=e.Hull;
  fly(320);
  assert.equal(e.Hull,hull);
  assert.ok(!clear(w,p.Position,e.Position));
  assert.equal(e.Controls.Fire,false);
  assert.equal(e.Controls.Boost,false);
  assert.ok(e.Controls.Throttle<0.5);
  fly(45);
  assert.equal(e.Systems.Faults[0],0);
  assert.equal(b.Defense,undefined);
});

test('a destroyed rock releases the route and only the recorded direction is used for the turn',()=>{
  const {w,p,e,b,fly,strike}=withRock();
  strike();
  fly(72);
  assert.equal(b.Maneuver,shelter);
  w.Asteroids.Count=0;
  p.Position=v(200,8000,-400);
  fly(6);
  assert.equal(b.Maneuver,guard);
  assert.deepEqual(b.Defense.Hit.Bearing,normals[0]);
  assert.equal(e.Controls.Fire,false);
});

test('an announced bomber salvo finishes before the defensive turn, drones and commander keep their own pattern',()=>{
  for(const role of [0,3,4]){
    const {p,b,fly,strike}=setup(5,role);
    p.Position=v(0,8000,-180);
    fly(30);
    assert.ok(b.WeaponCharge>0);
    strike();
    let burst=false;
    for(let i=0;i<30;i++){
      fly(10);
      burst ||= b.FiringBurst;
      if (b.Defense) assert.ok(burst && !b.FiringBurst && !b.WeaponCharge);
    }
    assert.ok(burst);
    assert.equal(b.Maneuver===guard, role===3);
  }
});

test('a retreating scout keeps drive power until its damaged generator can use extra power again',()=>{
  const {e,b,fly,strike,normal}=setup(4,scout,true);
  strike(normal,10);
  fly(450);
  assert.equal(b.Maneuver,4); // Withdrawal
  assert.ok(e.Shield>0 && e.Systems.Faults[4]>0);
  assert.equal(e.Systems.Power,1); // Drive
  fly(110);
  assert.ok(e.Systems.Faults[4]>0);
  assert.equal(e.Systems.Power,0); // Balanced after retreat
  fly(35);
  assert.equal(e.Systems.Faults[4],0);
  assert.equal(e.Systems.Power,3); // Shields
});

test('a reset, a load and priority withdrawal discard pending or active defences',()=>{
  for(const stage of [1,70]) {
    const {w,e,b,brains,fly,strike}=setup();
    strike();
    fly(stage);
    resync(w,brains);
    assert.equal(b.Defense,undefined);
    assert.equal(e.Systems.Breach,undefined);
    reset(b,e,e.Position);
    fly(75);
    assert.equal(b.Defense,undefined);
  }
  const {b,e,fly,strike}=setup();
  e.Hull=10;
  strike();
  fly(75);
  assert.equal(b.Maneuver,4);
  assert.equal(b.Defense,undefined);
});

test('simulator tactics and low-shield navigation do not replace the defensive roll',()=>{
  const {World:w,Brains:brains,Arena:arena,Tactics:style}=createScenario(-1,1,true,false,3,true);
  const e=w.Enemies[0],b=brains[0];
  e.Position=origin;
  e.Rotation=identity;
  e.Velocity=zero;
  e.Shield=0;
  b.HealthAtEntry=e.Hull;
  w.Player.Position=v(-320,8000,0);
  w.Asteroids.Count=0;
  rock(w.Asteroids,85,8000,80,0,0,0,35,0,1,0,0,0,1,1,1,0);
  hit(w,e,3,false,0,v(520,0,0),normals[2]);
  w.Time=0.7;
  b.ThinkTimer=0;
  update(w,brains,DT);
  assert.equal(b.Maneuver,guard);
  assert.ok(Math.abs(e.Controls.Roll)>0.9);
  const controls={...e.Controls};
  b.ThinkTimer=0;
  tactics(style,w,brains,undefined,DT);
  navigate(arena,w,undefined,brains);
  assert.deepEqual({...e.Controls},controls);
});
