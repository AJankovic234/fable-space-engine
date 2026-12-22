import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, stateName, DT } from '../combat-sim.mjs';
import { AI_update as update, AI_raid as raid, AI_resync as resync, AI_reset as reset } from '../../build/Game/Combat/AI.js';
import { step as physics } from '../../build/Engine/Physics/Physics.js';
import { ship as damage } from '../../build/Game/Combat/Damage.js';
import { AsteroidFieldModule_add as rock } from '../../build/Engine/Physics/AsteroidField.js';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { TradeSystem_createCargo as cargo } from '../../build/Game/Economy/TradeSystem.js';
import { createEscort } from '../../build/Game/Combat/Wingman.js';
import { targetPanel } from '../../build/UI/Hud/HudContacts.js';
import * as squad from '../../build/Game/Combat/Squadron.js';

const point=(x,z)=>new Vec3(x,8000,z);
const scout=1,gunship=2,blocker=5;
function battle(skill=0.5,role=scout,pirates=false){
  const sim=createSim(), {world:w,brains}=sim, p=w.Player,b=brains[0],hold=cargo(16);
  p.Position=p.PrevPosition=point(0,0);
  const add=(slot,x=125,z=-350,kind=blocker)=>{
    const ship=spawn(sim,slot,kind,point(x,z));
    ship.Systems.Enabled=true;
    return ship;
  };
  const e=add(0,0,-350,role);
  b.Skill=skill;
  function fly(seconds,move=false){
    for(let i=0;i<Math.round(seconds/DT);i++){
      if (pirates) raid(w,brains,hold,DT); else update(w,brains,DT);
      if(move) physics(w,DT); else w.Time+=DT;
    }
  }
  function status(){
    const text=[];
    targetPanel({save(){},restore(){},fillRect(){},fillText(t){text.push(t);}},
      {X:0,Y:0,W:220,H:104},e,b,350,0,false);
    return text.at(-1);
  }
  const destroy=other=>damage(w,other,other.MaxHull+other.MaxShield+1);
  return {w,p,e,b,brains,add,fly,status,destroy};
}

test('local superiority tightens a real approach without changing weapons or the flight model',()=>{
  const solo=battle(), group=battle();
  group.add(1,-130);
  for (const scene of [solo,group]) scene.fly(2.5);
  assert.equal(group.status(),'DRÄNGT VOR');
  assert.equal(solo.status(),'ANFLUG');
  assert.ok(group.e.Controls.Boost && !solo.e.Controls.Boost);
  assert.ok(Math.abs(group.e.Controls.Yaw)<Math.abs(solo.e.Controls.Yaw));
  for (const scene of [solo,group]) scene.fly(.7,true);
  assert.ok(group.e.Position.Z>solo.e.Position.Z);
  for(const key of ['CruiseSpeed','BoostSpeed','LaserDamage','FireInterval'])
    assert.equal(solo.e[key],group.e[key]);
  assert.equal(group.e.Controls.Fire,false);
});

test('visible wingman, lost contact, damaged sensors or a wounded ally end the numerical advantage',()=>{
  for (const reason of ['wing','rock','sensor','wounded','distance']){
    const {w,p,e,b,add,fly}=battle();
    const mate=add(1);
    fly(2.5);
    assert.ok(b.Morale.Bold);
    if(reason==='wing') w.Wingman=createEscort(p);
    if(reason==='rock') rock(w.Asteroids,0,8000,-150,0,0,0,30,0,1,0,0,0,1,1,1,0);
    if(reason==='sensor') e.Systems.Faults[5]=2;
    if(reason==='wounded') mate.Hull=mate.MaxHull*.4;
    if(reason==='distance') mate.Position=point(600,-350);
    fly(.1);
    assert.equal(b.Morale.Bold,false,reason);
    assert.equal(b.Morale.Loss,0,reason);
  }
});

test('a witnessed loss rattles a recruit but a veteran holds course, the shock fades without repeat retreats',()=>{
  for(const pirates of [false,true]) for(const skill of [0,1]){
    const {w,b,add,fly,status,destroy}=battle(skill,scout,pirates);
    const mate=add(1);
    fly(.5);
    destroy(mate);
    w.Events.length=0; // the renderer may have consumed the destruction event
    fly(.1);
    assert.ok(b.Morale.Loss>.95);
    assert.equal(b.Morale.Shaken,false);
    fly(.9);
    assert.equal(status()==='RÜCKZUG',skill===0);
    assert.ok(b.Morale.Loss<.9);
    fly(5);
    assert.equal(stateName(b),'Chase');
    fly(3);
    assert.equal(b.Morale.Loss,0);
    assert.equal(b.Morale.Shaken,false);
    assert.equal(b.Morale.Reacted,false);
  }
});

test('a shaken fighter flies towards its surviving partner and losing that partner does not extend the escape',()=>{
  const {w,b,e,fly,add,destroy,status}=battle(0);
  const lost=add(1,-130), mate=add(2,180);
  fly(.35);
  e.Shield=0;
  e.Hull=e.MaxHull*.65;
  destroy(lost);
  fly(1.7,true);
  assert.equal(status(),'SAMMELT SICH');
  assert.equal(b.Morale.Rally,2);
  assert.ok(e.Position.X>10 && !e.Controls.Fire);
  const elapsed=b.StateTime, limit=b.EvadeDuration;
  destroy(mate);
  fly(.1);
  assert.equal(status(),'RÜCKZUG');
  assert.ok(b.StateTime>elapsed && b.Morale.Rally===-1);
  assert.equal(b.EvadeDuration,limit);
  fly(limit-elapsed+.2);
  assert.equal(stateName(b),'Chase');
  assert.ok(w.Enemies[0].Alive);
});

test('fresh pilots ignore stale wrecks, out-of-range deaths and departures, including after load',()=>{
  const {w,e,b,brains,add,fly,destroy}=battle(0);
  const near=add(1), far=add(2,700);
  fly(.3);
  near.Alive=false; // surrendered, hull intact
  destroy(far);
  fly(.5);
  assert.equal(b.Morale.Loss,0);
  const replacement=add(1);
  fly(.1);
  destroy(replacement);
  fly(.1);
  assert.ok(b.Morale.Loss>0);
  resync(w,brains);
  fly(.2);
  assert.equal(b.Morale.Loss,0);
  const last=add(1);
  fly(.1);
  destroy(last);
  fly(.6);
  assert.ok(b.Morale.Shaken);
  reset(b,e,e.Position);
  assert.equal(b.Morale.Shaken,false);
  assert.equal(b.Morale.Loss,0);
  assert.equal(b.Morale.Rally,-1);
});

test('drones, commander and flights without tactical systems retain their own behaviour',()=>{
  for(const role of [0,4,scout]){
    const {e,b,add,fly,destroy}=battle(0,role);
    if(role===scout) e.Systems.Enabled=false;
    const mate=add(1);
    fly(1);
    destroy(mate);
    fly(1);
    assert.equal(b.Morale.Loss,0);
    assert.equal(b.Morale.Shaken,false);
    assert.equal(b.Morale.Bold,false);
  }
});

test('a gunship finishes charging and firing before reacting to losses',()=>{
  const {b,e,add,fly,destroy}=battle(0,gunship);
  e.Position=point(0,-230);
  const one=add(1),two=add(2,-135);
  fly(.25);
  assert.ok(b.WeaponCharge>0);
  destroy(one);
  destroy(two);
  fly(.55);
  assert.ok(b.Morale.Shaken && b.WeaponCharge>0);
  fly(.55);
  assert.ok(b.FiringBurst);
  fly(.85);
  assert.equal(stateName(b),'Evade');
  assert.ok(!b.FiringBurst && !e.Controls.Fire);
});

test('morale alone never ends an encounter, and an isolated free raider can yield after a real casualty',()=>{
  for(const pirates of [false,true]){
    const {w,e,b,brains,add,fly,destroy}=battle(.5,scout,true);
    const state=squad.create(brains.length), loot=[];
    const decide=()=>squad.decide(state,w,brains,loot,pirates,false);
    const other=add(1);
    fly(.5);
    decide();
    e.Shield=0;
    e.Hull=e.MaxHull*.4;
    decide();
    fly(1);
    assert.ok(!b.Morale.Broken && e.Alive);
    destroy(other);
    w.Events.length=0;
    for(let i=0;i<20 && e.Alive;i++){fly(.1);decide();}
    assert.ok(b.Morale.Broken);
    assert.equal(e.Alive,!pirates);
    assert.equal(loot.length,pirates?1:0);
    assert.equal(w.Events.length,0);
  }
});
