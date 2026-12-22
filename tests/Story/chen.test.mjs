import test from 'node:test';
import assert from 'node:assert/strict';
import {kineticHit} from '../../build/Game/Combat/CombatCore.js';
import {create as fields} from '../../build/Ships/Equipment/WraithShield.js';
import {sockets} from '../../build/Game/Combat/PointDefense.js';
import {createLoadout} from '../../build/Game/Training/Duel.js';
import {defense} from '../../build/Game/Training/DuelWeapons.js';
import {Inbound_launch as launch} from '../../build/Game/Combat/Turret.js';
import {MissileProfiles_torpedo as torpedo} from '../../build/Game/Combat/MissileProfiles.js';
import { ShipModule_reset as resetShip } from '../../build/Engine/Physics/ShipState.js';
import { AsteroidFieldModule_add as rock } from '../../build/Engine/Physics/AsteroidField.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import {Vec3,QuatModule_identity as I,QuatModule_lookRotation as look} from '../../build/Engine/Math/Math3D.js';
function setup(hull,heavy,x=15,y=4){
  const s=createLoadout(hull,12,0,1,true,false,0,false),w=s.World,a=w.Player, e=w.Enemies[0], shot=s.Weapons.Launchers[0].Shot;
  resetShip(a,new Vec3(0,8000,0),I);resetShip(e,new Vec3(x,8000+y,-190),look(new Vec3(-x,-y,190),new Vec3(0,1,0)));
  if(heavy) shot.Profile=torpedo;
  launch(shot,e,a);s.Weapons.Launchers[0].ReadyAt=100;
  return {s,w,a,shot,e}
}
const dt = 1/120;
function fly({s,w,shot},ticks=350){
  for(let i=0;i<ticks && shot.Body.Alive;i++){
    w.Time+=dt;
    defense(s.Weapons,w,s.Brains,dt);
  }
  return s.Weapons.Intercepts;
}

test('Chen fires steel rounds every nine ticks and spends four damage per shield point in the affected sector',()=>{
  const {w,a}=setup(2,false);
  assert.equal(a.ShotEffect,20);
  assert.equal(a.FireInterval,0.075);
  assert.equal(a.BoltSpeedScale,1.35);
  const stock=createLoadout(2,0,0,1,true,false,0,false).World.Player;
  const ratio=(a.LaserDamage/a.FireInterval)/(stock.LaserDamage/stock.FireInterval);
  assert.ok(ratio>=2 && ratio<2.1);
  a.Controls.Fire=true;
  const shots=[];
  for(let tick=0;tick<28;tick++){
    step(w,dt);
    if(w.Time===a.LastLaserAt) shots.push(tick);
  }
  assert.deepEqual(shots,[0,9,18,27]);
  assert.equal(w.Lasers.ShotEffect[0],20);
  const sectors=fields();
  assert.deepEqual(kineticHit(sectors,80,80,0,96),[20,16]);
  assert.deepEqual(kineticHit(sectors,60,80,0,20),[0,20]);
  assert.deepEqual(kineticHit(sectors,60,80,1,20),[5,0]);
});

test('both heavy hulls keep two local guns and independently intercept incoming rockets and heavy torpedoes',()=>{
  for(const hull of [4,5]) for(const heavy of [false,true]) {
    const f=setup(hull,heavy,heavy?45:-45);
    assert.equal(sockets(f.a).length,2);
    assert.equal(fly(f),1);
    assert.equal(f.shot.Body.Alive,false);
    assert.equal(f.shot.Body.DefenseHits,heavy?4:2);
    assert.equal(f.a.Shield,f.a.MaxShield);
    assert.equal(f.s.Weapons.Defense[heavy?0:1].LastShot,-1);
    assert.equal(f.w.Lasers.Count,0);
    assert.equal(f.s.Weapons.Fired,0);
  }
});

test('the ventral blind spot, disabled starboard gun and light hulls leave a torpedo free to strike',()=>{
  for(const [h,y,disabled] of [[4,-65,false],[5,4,true],[2,4,false]]){
    const f=setup(h,true,45,y);
    if(disabled){ f.a.Systems.Enabled=true; f.a.Systems.Faults[3]=3; }
    assert.equal(fly(f),0);
    assert.equal(f.shot.Body.DefenseHits,0);
    assert.equal(f.a.Shield,Math.max(0,f.a.MaxShield-torpedo.Damage));
    assert.equal(f.a.Hull,f.a.MaxHull-Math.max(0,torpedo.Damage-f.a.MaxShield));
    assert.ok(f.s.Weapons.Defense.every(g=>g.LastShot===-1));
  }
});

test('decks respect cover and decoys, and old rounds cannot damage a reused missile slot',()=>{
  const covered=setup(4,true,45);
  rock(covered.w.Asteroids,22.5,8002,-95,0,0,0,17,0,1,0,0,0,1,1,1,0);
  assert.equal(fly(covered),0);
  assert.ok(covered.s.Weapons.Defense.every(g=>g.LastShot===-1));
  const decoy=setup(4,true,45);
  decoy.s.Weapons.Defend=true;
  fly(decoy,75);
  assert.ok(decoy.shot.Diverted);
  assert.ok(decoy.s.Weapons.Defense.every(g=>g.LastShot===-1));
  const f=setup(5,true,45);
  fly(f,80);
  const g=f.s.Weapons.Defense[1];
  assert.ok(g.Rounds.length>0);
  const id=f.shot.Body.LaunchId;
  f.shot.Body.DefenseHits=3;
  launch(f.shot,f.e,f.a);
  assert.notEqual(f.shot.Body.LaunchId,id);
  fly(f,1);
  assert.equal(g.Rounds.length,0);
  assert.equal(f.shot.Body.DefenseHits,0);
});
