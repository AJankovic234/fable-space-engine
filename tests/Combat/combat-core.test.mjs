import test from 'node:test';
import assert from 'node:assert/strict';
import * as core from '../../build/Game/Combat/CombatCore.js';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';
import { WorldModule_create as createWorld } from '../../build/Engine/Physics/SimulationWorld.js';
import { ShipModule_reset as reset } from '../../build/Engine/Physics/ShipState.js';
import { step as tick } from '../../build/Engine/Physics/Physics.js';
import { hitShipAt as hit } from '../../build/Game/Combat/Damage.js';
import { create as duel } from '../../build/Game/Training/Duel.js';
import { ShipCatalog_create as fleet } from '../../build/Ships/ShipCatalog.js';
import { Mission_applyLoadout as equip } from '../../build/Game/Missions/Mission.js';
import { create as intro, skipOpening as skip, emptyInput as idle,
  step as play } from '../../build/Story/Prologue/Prologue.js';

const dt = 1/120;
const close = (x,y) => assert.ok(Math.abs(x-y)<1e-6,`${x} vs ${y}`);
const port = new Vec3(-1,0,0), right = new Vec3(1,0,0);
function campaign(kit=0) {
  const world = createWorld(1), f = fleet();
  f.Kit = kit;
  equip(world.Player,[0,0,0],world.Pilot,f);
  reset(world.Player,new Vec3(0,8000,0),identity);
  world.Player.Systems.Enabled = true;
  return world;
}

test('one flank hit gives identical field and hull losses in prologue, training and campaign',()=>{
  const s=intro();
  skip(s);
  s.CoverReady=s.ReserveReady=Infinity;
  const w=s.Wraith;
  w.Velocity=new Vec3(0,0,0);
  const position=new Vec3(w.Position.X+9,w.Position.Y,w.Position.Z);
  s.Bolts.push({Team:2,Alive:true,Damage:35,Life:1,Position:position,PrevPosition:position,
    Velocity:new Vec3(-200,0,0)});
  play(s,idle,dt);
  assert.deepEqual([...w.Shields],[30,0,30,30]);
  close(w.MaxHull-w.Hull,5);
  for(const world of [campaign(),duel(-1,1,true).World]){
    const p=world.Player;
    p.Shield=p.MaxShield=w.MaxShield;
    p.Systems.Directed=true;
    hit(world,p,35,false,1,port,right);
    assert.deepEqual([...p.Systems.Fields],[...w.Shields]);
    close(p.Shield,w.Shield);
    close(p.MaxHull-p.Hull,w.MaxHull-w.Hull);
  }
});

test('piercing, depleted fields and recharge conserve ship points for different capacities',()=>{
  for(const cap of [80,100,120,190,360]) {
    const fields = [30,30,30,30];
    let shield=cap;
    for (const [amount,piercing] of [[12,true],[120,false],[10,true]]){
      const [absorbed,overflow] = core.resolveHit(fields,shield,cap,1,piercing,amount);
      if(amount===12) close(overflow,3);
      close(absorbed+overflow,amount);
      shield-=absorbed;
      close(shield,fields.reduce((a,b)=>a+b)*cap/120);
    }
    close(shield,0.75*cap);
    close(core.recharge(fields,true,shield,cap,dt,14,dt),shield);
    close(fields[1],0);
    close(core.recharge(fields,true,shield,cap,0,14,0.25),shield+3.5);
    close(fields[1]*cap/120,3.5);
    close(fields[3],30);
  }
});

test('the fire control solution matches a real bolt for the stock kit and phase railgun',()=>{
  for(const [kit,speed] of [[0,520],[11,1040]]){
    const w=campaign(kit),p=w.Player;
    p.Controls.Fire=true;
    tick(w,dt);
    const b=w.Lasers.Data;
    assert.ok(w.Lasers.Count>0);
    const actual=Math.hypot(b[3]-p.Velocity.X,b[4]-p.Velocity.Y,b[5]-p.Velocity.Z);
    assert.ok(Math.abs(actual-speed)<0.001);
    const lead=core.leadTime(core.standardLaser,p.BoltSpeedScale,0,0,-410,70,0,0);
    assert.ok(lead>0 && lead<core.standardLaser.Life);
    assert.ok(Math.abs(Math.hypot(410,70*lead)-actual*lead)<0.001);
    const escaping=core.leadTime(core.standardLaser,p.BoltSpeedScale,0,0,-630,0,0,-120);
    assert.equal(escaping>0,kit===11);
  }
});

test('mode-specific laser intervals share one power budget and do not leak across worlds',()=>{
  const w=campaign(), d=duel(-1,1,true).World, s=intro();
  skip(s);
  s.Wraith.Power=w.Player.Systems.Power=d.Player.Systems.Power=2;
  play(s,{...idle,Fire:true},dt);
  close(s.Wraith.FireCooldown,0.14/1.5);
  for(const world of [w,d]){
    const p=world.Player;
    p.Controls.Fire=true;
    tick(world,dt);
    close(p.FireCooldown,p.FireInterval/1.5);
  }
  core.redirect(d.Player.Systems.Fields,0);
  assert.equal(w.Player.Systems.Fields[0],30);
  assert.equal(s.Wraith.Shields[0],30);
});
