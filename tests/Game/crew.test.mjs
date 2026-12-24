import test from 'node:test';
import assert from 'node:assert/strict';
import { Action, act, active, basePrice, buyBase, contact, create, departure, eject, escort, fliesOcelot, formation, hasOcelot, jump, level, meetingPort, ocelotAtBase, pilots, victory } from '../../build/Game/Progression/Crew.js';
import { ShipModule_createPlayer as player } from '../../build/Engine/Physics/ShipState.js';
import {AetherWingMeshes_ocelot as ocelot} from '../../build/Ships/Models/AetherWingMeshes.js';

function request(c, id, type, value, port=0, origin, log={}, credits=999) {
  const tag=new Action(0,[]).cases().indexOf(type);
  assert.notEqual(tag,-1);
  return act(c,origin,log,port,credits,id,new Action(tag,value===undefined?[]:[value]));
}
function hire(c,id) {
  // Only legacy saves can have another pilot on the roster.
  if(id!==0){c.Members[id].XP=0;return;}
  return request(c,id,'Hire',undefined,meetingPort(c,id));
}
function based(port=0) {
  const c=create();
  assert.equal(buyBase(c,port,basePrice)[0],-basePrice);
  return c;
}
test('only a paid base opens crew actions and sets the meeting point for Claire and personal conversations',()=>{
  const c=create();
  assert.equal(request(c,0,'Hire',undefined,0,'SILEX ENTWISCHT'),undefined);
  assert.equal(buyBase(c,1,basePrice-1),undefined);
  assert.equal(buyBase(c,-1,basePrice),undefined);
  assert.equal(buyBase(c,999,basePrice),undefined);
  assert.equal(c.Home,undefined);
  assert.equal(buyBase(c,1,basePrice)[0],-basePrice);
  assert.equal(buyBase(c,0,basePrice),undefined);
  assert.equal(c.Home,'slag-refinery');
  assert.equal(request(c,0,'Hire'),undefined);
  assert.ok(hire(c,0));
  assert.ok(request(c,0,'Fly'));
  jump(c,2);jump(c,0);
  request(c,0,'Rest');
  assert.equal(request(c,0,'Answer',1),undefined);
  assert.ok(request(c,0,'Answer',1,1));
});

test('Silex keeps Ocelot 02 when grounded, away on duty or replaced at the wing',()=>{
  const c=based();
  hire(c,0);
  request(c,0,'Fly');
  assert.equal(hasOcelot(c),false);
  c.Rescued=true;
  assert.ok(fliesOcelot(c));
  assert.ok(ocelotAtBase(c,0));
  assert.equal(ocelotAtBase(c,1),false);
  const ship=escort(c,player());
  assert.equal(ship.GunLeft.X,-4.32);
  assert.equal(ship.GunRight.X,4.32);
  const v=ocelot().Vertices;
  for (const [i,k] of ['X','Y','Z'].entries()) {
    for(let n=i;n<v.length;n+=10) assert.ok(Math.abs(v[n]-ship.ObbCenter[k])<=ship.ObbHalf[k]);
  }
  hire(c,1);
  request(c,1,'Fly');
  assert.ok(ocelotAtBase(c,1));
  assert.equal(fliesOcelot(c),false);
  assert.notEqual(escort(c,player()).GunLeft.X,ship.GunLeft.X);
  assert.ok(request(c,0,'Send',1));
  assert.equal(ocelotAtBase(c,0),false);
  while (c.Members[0].Left>0) jump(c,0);
  assert.ok(ocelotAtBase(c,0));
  assert.ok(request(c,0,'Collect'));
  assert.ok(request(c,0,'Fly'));
  assert.ok(fliesOcelot(c));
  eject(c);
  assert.equal(ocelotAtBase(c,0),false);
  jump(c,1); jump(c,0);
  assert.ok(ocelotAtBase(c,0));
});

test('old crew progress waits for a base and never launches a free wingman',()=>{
  const c=create();
  c.Wing=1;
  c.Members[1].XP=35;
  Object.assign(c.Members[0],{XP:55,Job:1,Left:1});
  assert.equal(active(c),undefined);
  jump(c,5);victory(c);
  assert.equal(c.Members[1].XP,35);
  assert.equal(c.Members[0].Left,1);
  assert.equal(request(c,1,'Rest'),undefined);
  buyBase(c,2,basePrice);
  assert.equal(c.Wing,-1);
  jump(c,0);
  assert.ok(request(c,0,'Collect'));
  assert.ok(request(c,1,'Fly'));
});

test('recruitment respects money, port, missing pilot and the actual prologue outcome',()=>{
  const c=based();
  assert.equal(request(c,0,'Hire',undefined,0,'',{},89),undefined);
  assert.equal(request(c,1,'Hire'),undefined);
  assert.equal(request(c,0,'Hire',undefined,0,'SILEX VERMISST'),undefined);
  assert.equal(request(c,0,'Hire',undefined,0,'SILEX VERMISST',{Endings:[7]})[0],-90);
  assert.equal(hire(c,0),undefined);
  assert.equal(request(based(),0,'Hire',undefined,0,'KRANICH GERETTET · SILEX ENTWISCHT',{},0)[0],0);
  assert.equal(request(based(),0,'Hire',undefined,0,'',{},0),undefined);
});

test('only Silex is offered, the ferry recording requires the right job and a return home',()=>{
  const c=based();
  for (const id of [1,2]) {
    assert.equal(contact(c,id),false);
    assert.equal(request(c,id,'Hire',undefined,id),undefined);
  }
  hire(c,0);request(c,0,'Fly');jump(c,2);request(c,0,'Rest');
  request(c,0,'Answer',1);
  assert.equal(formation(c,4),undefined);
  assert.equal(request(c,0,'Share',true),undefined);
  request(c,0,'Send',1);jump(c,1);request(c,0,'Collect');
  assert.equal(c.Signal,undefined);
  request(c,0,'Send',2);jump(c,1);jump(c,0);
  assert.equal(c.Signal,undefined);
  assert.match(request(c,0,'Collect')[1],/Fähre/);
  assert.equal(c.Signal,1);
  assert.equal(request(c,0,'Share',true,1),undefined);
  const xp=c.Members[0].XP;
  assert.ok(request(c,0,'Share',true));
  assert.equal(c.Members[0].XP,xp+20);
  assert.equal(request(c,0,'Share',false),undefined);
  request(c,0,'Fly');
  assert.match(departure(c),/Familie/);
});

test('Theta needs the personal visit and formation with Silex, keeps the private ending',()=>{
  const c=based(1);hire(c,0);request(c,0,'Fly');jump(c,2);request(c,0,'Rest');
  request(c,0,'Answer',2,1);
  assert.equal(formation(c,4),undefined);
  request(c,0,'Fly');
  assert.equal(formation(c,3),undefined);
  assert.match(formation(c,4),/links/);
  assert.equal(formation(c,4),undefined);
  assert.equal(request(c,0,'Share',false,1),undefined);
  request(c,0,'Rest');
  assert.ok(request(c,0,'Share',false,1));
  assert.equal(c.Signal,3);
  request(c,0,'Fly');
  assert.match(departure(c),/zwischen uns/);
});

test('one live wing and simultaneous off-screen contracts only advance on completed jumps',()=>{
  const c=based();
  pilots.forEach((_,i)=>hire(c,i));
  request(c,0,'Fly');
  assert.equal(request(c,0,'Send',1),undefined);
  request(c,1,'Send',1);
  request(c,2,'Send',2);
  assert.equal(request(c,2,'Fly'),undefined);
  assert.equal(request(c,1,'Collect'),undefined);
  jump(c,2);
  assert.equal(c.Members[0].Visited,true);
  assert.equal(c.Members[0].XP,10);
  assert.equal(request(c,1,'Collect')[0],55);
  assert.equal(request(c,1,'Collect'),undefined);
  assert.equal(request(c,2,'Collect'),undefined);
  jump(c,1);jump(c,0);
  assert.equal(request(c,2,'Collect')[0],150);
  assert.equal(c.Members[2].XP,30);
  request(c,2,'Fly');
  assert.equal(c.Wing,2);
  assert.ok(request(c,0,'Send',2));
  assert.equal(request(c,0,'Rest'),undefined);
});

test('each pilot has a personal destination, two exclusive outcomes and a real combat talent',()=>{
  for(const [id,p] of pilots.entries()){
    const c=based();
    hire(c,id);request(c,id,'Fly');
    let ship=escort(c,player());
    if(id===0)assert.equal(ship.FireInterval,.2);
    if(id===1)assert.equal(ship.MaxShield,70);
    if(id===2)assert.equal(ship.BoltSpeedScale,1.25);
    assert.equal(request(c,id,'Learn',1),undefined);
    jump(c,p.Destination);
    assert.equal(request(c,id,'Answer',1),undefined);
    request(c,id,'Rest');
    assert.equal(request(c,id,'Answer',2,1),undefined);
    const other=JSON.parse(JSON.stringify(c));
    assert.ok(request(c,id,'Answer',1));
    assert.equal(request(c,id,'Answer',2),undefined);
    assert.ok(request(other,id,'Answer',2));
    request(other,id,'Send',1);jump(other,0);
    assert.equal(request(other,id,'Collect')[0],90);
    request(c,id,'Learn',2);
    assert.equal(request(c,id,'Learn',1),undefined);
    request(c,id,'Fly');
    const trained=escort(c,player());
    assert.ok(trained.MaxHull >= ship.MaxHull+15 && trained.MaxShield >= ship.MaxShield+15);
    assert.equal(trained.Hull,trained.MaxHull);
    assert.equal(trained.Shield,trained.MaxShield);
  }
});

test('combat experience increases actual weapon damage and ejection keeps progress',()=>{
  const c=based();hire(c,0);request(c,0,'Fly');
  for(let n=0;n<3;n++)victory(c);
  assert.equal(level(c.Members[0]),2);
  request(c,0,'Learn',1);
  assert.equal(escort(c,player()).LaserDamage,10.5);
  eject(c);
  assert.equal(c.Wing,-1);
  jump(c,0);
  assert.equal(request(c,0,'Fly'),undefined);
  assert.equal(request(c,0,'Send',1),undefined);
  jump(c,1);
  assert.ok(request(c,0,'Fly'));
  assert.equal(c.Members[0].XP,24);
  for(let i=0;i<30;i++)victory(c);
  assert.equal(level(c.Members[0]),5);
  assert.equal(c.Members[0].XP,140);
});
