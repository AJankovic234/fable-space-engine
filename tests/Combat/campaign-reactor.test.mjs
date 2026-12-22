import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, DT } from '../combat-sim.mjs';
import { AI_updateArmed as patrol, AI_raidArmed as raid, AI_reactionTime as reaction } from '../../build/Game/Combat/AI.js';
import { hitShip as hit } from '../../build/Game/Combat/Damage.js';
import { step as physics } from '../../build/Engine/Physics/Physics.js';
import { TradeSystem_createCargo as cargo } from '../../build/Game/Economy/TradeSystem.js';
import { Missiles_create as rack } from '../../build/Game/Combat/Turret.js';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { targetPanel } from '../../build/UI/Hud/HudContacts.js';

const scout=1, blocker=5, breakaway=11;
function flight(role, pirates=false, distance=500) {
  const sim=createSim({aether:!pirates}), {world:w,brains}=sim, b=brains[0];
  const ship=spawn(sim,0,role,new Vec3(0,0,-distance));
  const weapons=rack(), goods=cargo(16);
  ship.Systems.Enabled=true;
  b.Skill=0.5;
  function fly(ticks) {
    for(let i=0;i<ticks;i++){
      w.Events.length=0;
      if(pirates) raid(w,brains,goods,weapons,DT);
      else patrol(w,brains,weapons,DT);
      physics(w,DT);
    }
  }
  function label(){
    const text=[];
    targetPanel({save(){},restore(){},fillRect(){},fillText(t){text.push(t);}},
      {X:0,Y:0,W:250,H:104},ship,b,distance,0,false);
    return text.at(-1);
  }
  return {sim,w,b,ship,fly,label};
}

test('isolated AETHER and NOX fighters break after a real hit and recharge on the standard clock',()=>{
  for(const role of [scout,blocker]) for(const pirates of [false,true]){
    const {w,b,ship,fly,label}=flight(role,pirates);
    const half=ship.MaxShield/2;
    hit(w,ship,half,false);
    fly(Math.floor(reaction(b)/DT));
    assert.notEqual(b.Maneuver,breakaway);
    fly(5);
    assert.equal(b.Maneuver,breakaway);
    assert.equal(label(),'BRICHT AUS');
    assert.equal(ship.Systems.Power,1);
    assert.equal(ship.Controls.Boost,true);
    assert.equal(ship.Controls.Fire,false);
    assert.equal(b.EvadeDuration,1.75);
    fly(180);
    assert.equal(b.Maneuver,breakaway);
    assert.ok(Math.abs(ship.Velocity.X)>5);
    fly(60);
    assert.notEqual(b.Maneuver,breakaway);
    assert.equal(ship.Shield,half);
    assert.equal(ship.Systems.Power,0);
    fly(150);
    assert.ok(ship.Shield>half && ship.Shield<ship.MaxShield);
    assert.equal(ship.Systems.Power,3);
    assert.equal(label(),'SCHILD LÄDT');
    fly(100);
    assert.equal(ship.Systems.Power,0);
    assert.equal(ship.Shield,ship.MaxShield);
    hit(w,ship,half,false);
    fly(96);
    assert.notEqual(b.Maneuver,breakaway);
  }
});

test('nearby cover consumes the opportunity, a distant ship does not',()=>{
  for (const gap of [350,750]) {
    const {w,sim,b,ship,fly}=flight(scout);
    const mate=spawn(sim,1,scout,new Vec3(gap,0,-500));
    hit(w,ship,ship.MaxShield/2,false);
    fly(72);
    assert.equal(b.Maneuver===breakaway,gap>550);
    mate.Alive=false;
    fly(72);
    assert.equal(b.Maneuver===breakaway,gap>550);
  }
});

test('a committed blocker keeps its salvo and a raiding scout keeps its retreat',()=>{
  const gun=flight(blocker,false,80);
  hit(gun.w,gun.ship,gun.ship.MaxShield/2,false);
  gun.fly(80);
  assert.ok(gun.b.WeaponCharge>0);
  gun.fly(70);
  assert.ok(gun.b.FiringBurst && gun.w.Lasers.Count>0);
  assert.equal(gun.ship.Systems.Power,0);
  const pirate=flight(scout,true);
  hit(pirate.w,pirate.ship,pirate.ship.MaxShield,false);
  pirate.fly(80);
  assert.equal(pirate.b.Maneuver,4);
  assert.equal(pirate.label(),'RÜCKZUG');
});

test('heavy ships, drones and inactive combat systems keep their usual reactor and course decisions',()=>{
  for(const role of [0,1,2,3,4]){
    const {w,b,ship,fly}=flight(role,false,1400);
    if(role===scout) ship.Systems.Enabled=false;
    hit(w,ship,ship.MaxShield/2,false);
    fly(96);
    assert.notEqual(b.Maneuver,breakaway);
    assert.equal(ship.Systems.Power,0);
    fly(340);
    assert.equal(ship.Systems.Power,0);
  }
});
