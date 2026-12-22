import test from 'node:test';
import assert from 'node:assert/strict';
import { createScenario, createExercise } from '../../build/Game/Training/Duel.js';
import { update as tactics } from '../../build/Game/Training/DuelTactics.js';
import { defense } from '../../build/Game/Training/DuelWeapons.js';
import { Missiles_tryLaunch as shoot, Missiles_update as advance } from '../../build/Game/Combat/Turret.js';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';
import { ShipModule_reset as reset } from '../../build/Engine/Physics/ShipState.js';
import { hitShipAt as hit } from '../../build/Game/Combat/Damage.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { AsteroidFieldModule_add as asteroid } from '../../build/Engine/Physics/AsteroidField.js';
import { AI_breakContact as withdraw, AI_update as update } from '../../build/Game/Combat/AI.js';
import { createSim, spawn } from '../combat-sim.mjs';
import * as sys from '../../build/Game/Flight/FlightSystems.js';
import * as squad from '../../build/Game/Combat/Squadron.js';

const dt = 1/120;
const duel = (skill=1,team=false) => createScenario(-1,skill,true,team,4,false);
const rear = new Vec3(0,0,1), front = new Vec3(0,0,-1);
function strike(w,contact,amount=10) {
  hit(w,w.Player,amount,false,1,new Vec3(0,0,520),contact);
}

test('a veteran feints once on approach and the ace spots danger earlier than a recruit',()=>{
  const s=duel(), e=s.World.Enemies[0];
  assert.ok(duel(2).Brains[0].AlertRange > duel(0).Brains[0].AlertRange);
  e.Position=new Vec3(0,8000,-600);
  const decide=()=>{
    s.Brains[0].ThinkTimer=0;
    tactics(s.Tactics,s.World,s.Brains,s.Weapons.Rack,dt);
  };
  decide();
  const pilot=s.Tactics.Pilots[0], move=()=>pilot.Move.cases()[pilot.Move.tag];
  assert.equal(move(),'Feint');
  s.World.Time=0.9;
  decide();
  assert.equal(e.Controls.Boost,true);
  s.World.Time=8;
  decide();
  assert.equal(move(),'Free');
});

test('scout draws the first interceptor to a moving decoy but the follow-up hits during cooldown',()=>{
  const s=duel(2),w=s.World,e=w.Enemies[0],a=s.Weapons,r=a.Rack;
  reset(e,new Vec3(0,8000,-320),identity);
  e.Velocity=w.Player.Velocity=new Vec3(0,0,0);
  function salvo(){
    assert.equal(shoot(w,r,0).tag,0);
    const m=r.Missiles.find(x=>x.Alive);
    assert.equal(m.Decoy,undefined);
    let diverted=false;
    for(let i=0;i<650 && m.Alive;i++){
      w.Time+=dt;
      defense(a,w,s.Brains,dt);
      advance(w,r,dt);
      diverted ||= !!m.Decoy;
    }
    assert.equal(m.Alive,false);
    return diverted;
  }
  assert.equal(salvo(),true);
  assert.equal(e.Shield,e.MaxShield);
  assert.equal(salvo(),false);
  assert.ok(e.Shield<e.MaxShield);
  assert.ok(w.Time < a.Launchers[0].DecoyReadyAt);
});

test('local damage requires hull penetration, affects actual thrust and expires without changing loadout',()=>{
  const w=duel().World,p=w.Player, speed=p.CruiseSpeed;
  strike(w,rear);
  assert.equal(sys.status(p.Systems),'');
  p.Shield=0;
  strike(w,rear);
  assert.ok(sys.thrust(p.Systems)<0.7);
  p.Controls.Throttle=1;
  for(let i=0;i<360;i++)step(w,dt);
  assert.ok(Math.abs(p.Velocity.Z)<speed*0.7);
  for(let i=0;i<360;i++)step(w,dt);
  assert.equal(sys.status(p.Systems),'');
  assert.equal(p.CruiseSpeed,speed);
  assert.ok(Math.abs(p.Velocity.Z)>speed*0.9);
  const exercise=createExercise(-1,0).World;
  exercise.Player.Shield=0;
  strike(exercise,rear);
  assert.equal(sys.status(exercise.Player.Systems),'');
});

test('wing damage leaves one working cannon, other zones affect jets, sensors, generator and reactor',()=>{
  const w=duel().World,p=w.Player,s=p.Systems;
  p.Shield=0;
  strike(w,new Vec3(-1,0,0));
  strike(w,new Vec3(1,0,0));
  p.Controls.Fire=true;
  step(w,dt);
  assert.equal(w.Lasers.Count,1);
  strike(w,new Vec3(1,0,0.2));
  strike(w,front);
  strike(w,new Vec3(0,1,0));
  strike(w,new Vec3(0,-1,0));
  assert.ok(sys.turn(s)<1 && sys.range(s)<1 && sys.regen(s)<1 && sys.rate(s,2)<1);
  reset(p,p.Position,identity);
  assert.ok(p.Systems.Faults.every(v=>v===0));
});

test('directed shields conserve energy and only absorb from the struck quadrant',()=>{
  const w=duel().World,p=w.Player,s=p.Systems;
  sys.redirect(s,p.Shield,p.MaxShield,0);
  assert.ok(s.Fields[0]>s.Fields[2]);
  strike(w,rear,35);
  assert.ok(p.Shield>90 && p.Hull<p.MaxHull);
  const hull=p.Hull;
  strike(w,front,35);
  assert.equal(p.Hull,hull);
  sys.redirect(s,p.Shield,p.MaxShield,-1);
  assert.ok(s.Fields.every(x=>Math.abs(x-p.Shield/4)<1e-6));
});

test('power diversion shortens weapon interval, sustained fire locks out and cools down',()=>{
  const w=duel().World,p=w.Player,s=p.Systems;
  s.Power=2;p.Controls.Fire=true;
  step(w,dt);
  assert.ok(p.FireCooldown<p.FireInterval && sys.regen(s)<1);
  for(let i=0;i<600&&!s.Hot;i++)step(w,dt);
  assert.ok(s.Hot);
  for(let i=0;i<60;i++)step(w,dt);
  assert.equal(p.FireCooldown,0);
  p.Controls.Fire=false;
  for(let i=0;i<360;i++)step(w,dt);
  assert.ok(!s.Hot && s.Heat===0);
});

test('a wounded pirate dumps cargo once, gets cover and calls reserves, an isolated one yields without a kill',()=>{
  const s=duel(1,true),w=s.World,group=squad.create(2),loot=[],[e,mate]=w.Enemies;
  mate.Position=new Vec3(e.Position.X+120,e.Position.Y,e.Position.Z);
  const decide=()=>squad.decide(group,w,s.Brains,loot,true,true);
  e.Shield=0;e.Hull=38;
  assert.equal(decide()[0],true);
  assert.equal(group.Cover,1);
  assert.equal(decide()[0],false);
  assert.equal(loot.length,1);
  mate.Alive=false;e.Hull=19;
  assert.match(decide()[1],/ergibt sich/);
  assert.equal(e.Alive,false);
  assert.equal(w.Events.length,0);
  assert.equal(loot.length,1);
  assert.equal(s.Brains[1].EscortPost,undefined);
  assert.equal(group.Wounded,-1);
});

function retreat(){
  const sim=createSim(),{world:w,brains}=sim,group=squad.create(brains.length),loot=[];
  const hurt=spawn(sim,0,2,new Vec3(200,0,-300)); // gunship, leader
  const guard=spawn(sim,1,5,new Vec3(0,0,-300)); // blocker
  hurt.Shield=0;
  hurt.Hull=hurt.MaxHull*0.35;
  const decide=()=>squad.decide(group,w,brains,loot,true,true);
  return {sim,w,brains,group,loot,hurt,guard,decide};
}

test('relief after loss, damage or withdrawal keeps the original deadline and one distress call',()=>{
  for(const reason of ['lost','damaged','withdrawing']){
    const {sim,w,brains,group,loot,guard,decide}=retreat();
    spawn(sim,2,1,new Vec3(510,0,-300));
    spawn(sim,3,1,new Vec3(460,0,-300));
    spawn(sim,4,0,new Vec3(210,0,-300)); // a closer drone cannot take over
    assert.equal(decide()[0],true);
    assert.equal(group.Cover,1);
    assert.equal(brains[1].ThinkTimer,0);
    assert.ok(brains[1].EscortPost);
    if(reason==='lost') guard.Alive=false;
    if(reason==='damaged') guard.Hull=guard.MaxHull*0.48;
    if(reason==='withdrawing') withdraw(brains[1],guard,w.Player,5);
    w.Time=1.5;
    assert.deepEqual(decide(),[false,'']);
    assert.equal(group.Cover,3);
    assert.equal(brains[1].EscortPost,undefined);
    assert.ok(brains[3].EscortPost);
    assert.equal(group.Until,4);
    w.Time=4;
    assert.deepEqual(decide(),[false,'']);
    assert.equal(group.Cover,-1);
    assert.equal(group.Wounded,-1);
    assert.equal(brains[3].EscortPost,undefined);
    assert.equal(loot.length,1);
  }
});

test('a late scout can finish the same retreat, then releases the post on casualty or reset',()=>{
  for(const resetWave of [false,true]){
    const {sim,w,brains,group,hurt,guard,decide}=retreat();
    const scout=spawn(sim,2,1,new Vec3(800,0,-300));
    decide();
    guard.Alive=false;
    w.Time=1;
    decide();
    assert.equal(group.Cover,-1);
    scout.Position=new Vec3(300,0,-300);
    w.Time=3;
    assert.deepEqual(decide(),[false,'']);
    assert.equal(group.Cover,2);
    assert.equal(group.Until,4);
    if(resetWave) squad.reset(group,w);
    else { hurt.Alive=false; decide(); }
    assert.equal(brains[2].EscortPost,undefined);
    assert.equal(group.Wounded,-1);
  }
});

test('an escort turns to screen the retreat unless a rock or an incoming shot blocks the turn',()=>{
  for(const danger of ['clear','rock','shot']){
    const {w,brains,guard,decide}=retreat();
    decide();
    // The guard faces +Z. Halfway to its post the rock is off its present course.
    if(danger==='rock') asteroid(w.Asteroids,62,0,-243,0,0,0,10,0,1,0,0,0,0.5,0.5,0.5,0);
    if(danger==='shot'){
      brains[1].Jink=0.5;
      brains[1].DodgeAxis=new Vec3(0,1,0);
    }
    guard.Controls.Brake=true;
    update(w,brains,dt);
    const c=guard.Controls;
    assert.equal(c.Brake,false);
    assert.equal(c.Fire,false);
    if(danger==='clear') assert.ok(Math.abs(c.Yaw)>0.8 && c.Throttle>0);
    if(danger==='rock') assert.ok(Math.abs(c.Yaw)<0.1);
    if(danger==='shot') assert.ok(Math.abs(c.Pitch)>0.5);
  }
});

test('a blocker finishes its announced salvo before steering to the escort post',()=>{
  const {w,brains,guard,decide}=retreat();
  guard.Position=new Vec3(0,0,-80);
  for(let i=0;i<90;i++){
    update(w,brains,dt);
    w.Time+=dt;
  }
  assert.ok(brains[1].WeaponCharge>0.5);
  decide();
  update(w,brains,dt);
  assert.ok(brains[1].EscortPost);
  assert.ok(Math.abs(guard.Controls.Yaw)<0.1);
  assert.equal(guard.Controls.Brake,true);
  for(let i=0;i<60;i++){
    w.Time+=dt;
    update(w,brains,dt);
  }
  assert.ok(brains[1].FiringBurst && w.Lasers.Count>0);
});

test('mission targets stay in play and surviving scouts disengage when the leader falls',()=>{
  const s=duel(1,true),w=s.World,group=squad.create(2),loot=[];
  w.Enemies[0].Shield=0;w.Enemies[0].Hull=10;
  squad.decide(group,w,s.Brains,loot,false,false);
  assert.ok(w.Enemies[0].Alive);
  w.Enemies[0].Alive=false;
  squad.decide(group,w,s.Brains,loot,false,false);
  assert.equal(s.Brains[1].EvadeDuration,2.8);
  assert.equal(group.Leader,-2);
  assert.equal(group.Wounded,-1);
  assert.equal(loot.length,0);
});

test('mission wing responds to orders, cannot be respawned mid-wave, resets on completion',()=>{
  const w=duel().World,group=squad.create(1);
  squad.command(group,w,1,0);
  assert.equal(group.Wing.Target,0);
  squad.command(group,w,3,0);
  assert.equal(group.Wing.Target,-1);
  w.Wingman.Alive=false;
  assert.match(squad.command(group,w,0,0),/ausgefallen/);
  assert.equal(w.Wingman.Alive,false);
  squad.reset(group,w);
  assert.equal(w.Wingman,undefined);
});
