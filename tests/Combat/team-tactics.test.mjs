import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, DT } from '../combat-sim.mjs';
import { AI_update as ai, AI_resync as resync, AI_opponent as opponent, AI_requestCover as cover, AI_jinkTime as jinkTime } from '../../build/Game/Combat/AI.js';
import { Vec3, QuatModule_lookRotation as look } from '../../build/Engine/Math/Math3D.js';
import { AsteroidFieldModule_add as rock } from '../../build/Engine/Physics/AsteroidField.js';
import { targetPanel } from '../../build/UI/Hud/HudContacts.js';
import { createMatch } from '../../build/Game/Training/Duel.js';
import { update as tactics } from '../../build/Game/Training/DuelTactics.js';
import { create, step } from '../../build/Game/Training/CombatLab.js';
import { targetCost } from '../../build/Game/Combat/TeamTactics.js';

const move = b => b.Pair.Move.cases()[b.Pair.Move.tag];
function label(ship,brain) {
  const text=[];
  targetPanel({save(){},restore(){},fillRect(){},fillText(t){text.push(t);}},
    {X:0,Y:0,W:250,H:104},ship,brain,220,0,false);
  return text.at(-1);
}

// Hold the geometry steady to isolate timing from the ship's turning rate.
function flight(first=218,second=350,prepare) {
  const sim=createSim(), {world:w,brains}=sim;
  const left=spawn(sim,0,1,new Vec3(-32,0,-first));
  const right=spawn(sim,2,1,new Vec3(32,0,-second));
  prepare?.(brains[0],brains[2],left,right);
  function think(n=6) {
    for(let i=0;i<n;i++) {
      ai(w,brains,DT);
      w.Time+=DT;
    }
  }
  think();
  return {sim,w,brains,left,right,a:brains[0],b:brains[2],think};
}

test('two scouts with the same preferred side fly opposite flanks and keep them when the target rolls',()=>{
  const {w,a,b,left,right,think}=flight(350);
  assert.equal(a.Side,b.Side);
  assert.deepEqual([move(a),move(b)],['Flank','Flank']);
  assert.deepEqual([a.Pair.Partner,b.Pair.Partner],[2,0]);
  assert.ok(a.Pair.Axis.X < -0.99 && b.Pair.Axis.X > 0.99);
  assert.ok(left.Controls.Yaw * right.Controls.Yaw < 0);
  assert.equal(label(left,a),'ZANGE');
  w.Player.Rotation=look(new Vec3(0,0,-1),new Vec3(0,-1,0));
  think();
  assert.ok(a.Pair.Axis.X < -0.99 && b.Pair.Axis.X > 0.99);
});

test('the first scout slows down, both start charging within one decision, neither skips the warning',()=>{
  const {a,b,left,right,think}=flight();
  assert.equal(label(left,a),'WARTET AUF PARTNER');
  assert.equal(left.Controls.Throttle,0.45);
  think(36);
  assert.equal(a.WeaponCharge,0);
  assert.equal(left.Controls.Fire,false);
  right.Position=new Vec3(32,0,-215);
  think(18);
  assert.deepEqual([move(a),move(b)],['Strike','Strike']);
  assert.ok(a.WeaponCharge>0 && b.WeaponCharge>0);
  assert.ok(Math.abs(a.StateTime-b.StateTime)<=1/30+1e-8);
  assert.equal(label(left,a),'!  LÄDT AUF');
  assert.ok(!a.FiringBurst && !b.FiringBurst);
  think(48);
  assert.ok(a.FiringBurst && b.FiringBurst);
});

test('waiting is bounded even when the second scout never gets into range',()=>{
  const {a,b,think}=flight();
  assert.equal(a.Pair.Until,0.65);
  think(84);
  assert.ok(a.WeaponCharge>0);
  assert.equal(b.WeaponCharge,0);
});

test('the first pilot sets the wait in a mixed pair, regardless of slot order',()=>{
  for(const first of [true,false]){
    for(const [skill,deadline] of [[0.08,0.30],[0.5,0.65]]){
      // Keep the trailing ace outside the player's sight warning range.
      const {a,b,think}=flight(first?218:350,first?350:218,(a,b)=>{
        a.Skill=first?skill:0.97;
        b.Skill=first?0.97:skill;
      });
      const waiting=first?a:b;
      assert.equal(move(waiting),'Wait');
      assert.equal(waiting.Pair.Until,deadline);
      think(42);
      assert.equal(move(waiting),skill===0.08?'Strike':'Wait');
    }
  }
});

test('an ace waits for a closing partner and releases the attack when the relative course no longer reaches range',()=>{
  for(const first of [true,false]){
    const {a,b,left,right,w,think}=flight(first?218:262,first?262:218,(a,b,l,r)=>{
      (first?a:b).Skill=0.97;
      (first?r:l).Velocity=new Vec3(0,0,50);
    });
    const waiting=first?a:b, mate=first?right:left;
    assert.equal(move(waiting),'Wait');
    // Same speed, moving across the target instead of closing.
    mate.Velocity=new Vec3(first?-50:50,0,0);
    think();
    assert.equal(move(waiting),'Strike');
    assert.ok(w.Time < 0.3);
    assert.equal(mate.Controls.Fire,false);
    assert.equal((first?left:right).Controls.Fire,false);
  }
});

test('loss, blocked sight, a sensor failure and loading all release the waiting scout',()=>{
  for(const reason of ['loss','rock','load','distance','sensors']){
    const {w,brains,a,b,right,think}=flight();
    assert.equal(move(a),'Wait');
    if(reason==='loss') right.Alive=false;
    if(reason==='rock') rock(w.Asteroids,16,0,-175,0,0,0,10,0,1,0,0,0,0.5,0.5,0.5,0);
    if(reason==='distance') right.Position=new Vec3(32,0,-480);
    if(reason==='sensors') right.Systems.Faults[5]=2;
    if(reason==='load') resync(w,brains);
    else think();
    assert.deepEqual([move(a),move(b)],['Free','Free'],reason);
    assert.equal(a.Pair.Target,undefined);
    assert.equal(a.Pair.Partner,-1);
  }
});

test('a dodging scout keeps its escape course and the partner pressures its pursuer',()=>{
  const {a,b,left,right,think}=flight(350);
  b.Jink=jinkTime(b);
  b.DodgeAxis=new Vec3(0,1,0);
  think();
  assert.equal(label(left,a),'GIBT DECKUNG');
  assert.equal(left.Controls.Boost,true);
  assert.equal(move(b),'Free');
  assert.equal(right.Controls.Fire,false);
  assert.ok(Math.abs(right.Controls.Pitch)>0.5);
  think(Math.ceil(jinkTime(b)/DT)+6);
  assert.notEqual(move(a),'Support');
});

test('the free simulator keeps split targets and gives a shield rescue priority over the flank',()=>{
  const s=createMatch(-1,1,true,true), {World:w,Brains:b}=s;
  for(let i=0;i<2;i++){
    const ship=w.Enemies[i], target=opponent(w,i);
    ship.Position=new Vec3(target.Position.X+(i ? 70 : -70),target.Position.Y,target.Position.Z-360);
    ship.Rotation=look(new Vec3(i ? -70 : 70,0,360),new Vec3(0,1,0));
    b[i].ThinkTimer=0;
  }
  ai(w,b,DT);
  assert.deepEqual(b.map(move),['Flank','Flank']);
  assert.equal(b[0].Pair.Target,w.Player);
  assert.equal(b[1].Pair.Target,w.Wingman);
  const yaw=w.Enemies.map(e=>e.Controls.Yaw);
  for(const brain of b) brain.ThinkTimer=0;
  tactics(s.Tactics,w,b,s.Weapons.Rack,DT);
  assert.deepEqual(w.Enemies.map(e=>e.Controls.Yaw),yaw);
  cover(w,b,0,w.Player.Team,5);
  assert.deepEqual(b.map(move),['Free','Free']);
  assert.equal(opponent(w,1),w.Player);
});

test('lab partners make a coordinated pass, break to help, then fight alone after a loss',()=>{
  const side={Hull:0,Kit:0,Count:2,Skill:1,Style:3};
  const s=create({Blue:side,Red:side,Seed:2602});
  const seen=new Set();
  for(let i=0;i<260;i++){
    step(s);
    seen.add(s.Blue.map(move).join('/'));
  }
  assert.ok(seen.has('Flank/Flank') && seen.has('Strike/Strike'));
  const [a,b]=s.Blue;
  a.Ship.Shield=0;
  a.Ship.ShieldDelay=2;
  a.Ship.Hull=a.Ship.MaxHull*0.4;
  for(let i=0;i<8;i++) step(s);
  assert.equal(move(b),'Support');
  a.Ship.Alive=false;
  for(let i=0;i<8;i++) step(s);
  assert.equal(move(b),'Free');
  assert.equal(b.Pair.Partner,-1);
});

test('a lab pilot cannot cover a wounded partner against a target outside sensor range',()=>{
  const side={Hull:0,Kit:0,Count:2,Skill:1,Style:3};
  for(const damaged of [false,true]){
    const s=create({Blue:side,Red:side,Seed:2602});
    const [hurt,helper]=s.Blue.map(p=>p.Ship);
    hurt.Position=new Vec3(-150,8000,0);
    helper.Position=new Vec3(150,8000,0);
    s.Red[0].Ship.Position=new Vec3(-150,8000,-150);
    s.Red[1].Ship.Position=new Vec3(150,8000,-150);
    hurt.Shield=0;
    hurt.Hull=hurt.MaxHull*0.4;
    if(damaged) helper.Systems.Faults[5]=2;
    step(s);
    assert.equal(move(s.Blue[1]),damaged ? 'Free' : 'Support');
    assert.equal(s.Blue[1].Pair.Target,damaged ? undefined : s.Red[0].Ship);
  }
});

test('a visible shield break can justify a detour, but not a U-turn or unavailable sensor data',()=>{
  const side={Hull:1,Kit:0,Count:2,Skill:1,Style:0};
  const s=create({Blue:side,Red:side,Seed:2602});
  const ship=s.Blue[0].Ship, [near,far]=s.Red.map(p=>p.Ship);
  ship.Position=new Vec3(0,8000,0);
  ship.Rotation=look(new Vec3(0,0,-1),new Vec3(0,1,0));
  near.Position=new Vec3(0,8000,-180);
  far.Position=new Vec3(0,8000,-265);
  const preferFar=()=>targetCost(s.World,ship,far)<targetCost(s.World,ship,near);
  assert.equal(preferFar(),false);
  far.Shield=0;
  assert.equal(preferFar(),true);
  ship.Systems.Faults[5]=2;
  assert.equal(preferFar(),false);
  ship.Systems.Faults[5]=0;
  far.Position=new Vec3(0,8000,265);
  assert.equal(preferFar(),false);
});
