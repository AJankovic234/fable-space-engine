import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, DT } from '../combat-sim.mjs';
import { AI_update as update, AI_resync as resync } from '../../build/Game/Combat/AI.js';
import { createScenario } from '../../build/Game/Training/Duel.js';
import { update as tactics } from '../../build/Game/Training/DuelTactics.js';
import { step as physics } from '../../build/Engine/Physics/Physics.js';
import { AsteroidFieldModule_add as rock } from '../../build/Engine/Physics/AsteroidField.js';
import { Vec3, QuatModule_identity as identity, QuatModule_lookRotation as look } from '../../build/Engine/Math/Math3D.js';
import { targetPanel } from '../../build/UI/Hud/HudContacts.js';
import { create, observe, watch } from '../../build/Game/Combat/PilotTactics.js';
const v=(x,z)=>new Vec3(x,0,z), point=(x,z)=>new Vec3(x,8000,z), zero=v(0,0);
const adaptive=3, move=plan=>plan.Move.cases()[plan.Move.tag];
function setup(duel=false){
  const sim=duel ? createScenario(-1,1,true,false,6,false) : createSim();
  const w=duel?sim.World:sim.world, brains=duel?sim.Brains:sim.brains;
  const p=w.Player, b=brains[0];
  p.Position=p.PrevPosition=point(0,0);
  p.Velocity=zero; p.Rotation=identity;p.Controls.Throttle=0;
  const e=duel?w.Enemies[0]:spawn(sim,0,1,point(0,-350));
  e.Position=e.PrevPosition=point(0,-350);
  e.Rotation=look(v(0,1),new Vec3(0,1,0));
  e.Velocity=zero;
  e.Systems.Enabled=true;
  const fly=(n,moving=false)=>{
    for(let i=0;i<n;i++){
      if(duel) tactics(sim.Tactics,w,brains,sim.Weapons.Rack,DT);
      else update(w,brains,DT);
      if(moving) physics(w,DT); else w.Time+=DT;
    }
  };
  const status=()=>{
    const text=[];
    targetPanel({save(){},restore(){},fillRect(){},fillText(t){text.push(t);}},
      {X:0,Y:0,W:220,H:104},e,b,350,0,false);
    return text.at(-1);
  };
  return {w,p,e,b,brains,plan:b.Tactics,fly,status};
}

test('repeated frontal runs provoke an earlier physical break in campaign and simulator',()=>{
  for(const duel of [false,true]){
    const first=setup(duel), next=setup(duel);
    for(const s of [first,next]){
      if(s===next)s.p.Velocity=v(0,-75);
      s.fly(90);
      assert.equal(move(s.plan),'Free');
      s.p.Velocity=zero;
      s.fly(52);
      s.p.Velocity=v(0,-75);
      s.p.Controls.Throttle=75/s.p.CruiseSpeed;
      s.fly(84,true);
    }
    assert.equal(move(first.plan),'Free');
    assert.equal(move(next.plan),'Cross');
    assert.equal(next.status(),'WEICHT FRÜH AUS');
    assert.ok(next.p.Position.Z-next.e.Position.Z>245);
    assert.ok(next.e.Velocity.X*next.plan.Direction.X>0,'keeps existing lateral momentum');
    assert.ok(next.e.Controls.Boost && !next.e.Controls.Fire);
    first.fly(90,true);
    next.fly(90,true);
    assert.ok(Math.abs(next.e.Position.X)>Math.abs(first.e.Position.X));
    next.p.Velocity=v(0,20);
    next.fly(6);
    assert.equal(move(next.plan),'Free');
  }
});

test('one continuous approach, a brief twitch, stale evidence and a different target do not count as two passes',()=>{
  for(const reason of ['continuous','twitch','timeout','swap','load','sensor','cover','style']){
    const {w,p,e,b,brains,fly,plan}=setup();
    if(reason==='style') b.Style=1;
    p.Velocity=v(0,-70);
    fly(96);
    if(reason!=='continuous') p.Velocity=zero;
    if(reason==='timeout') w.Time+=13;
    if(reason==='load')resync(w,brains);
    if(reason==='swap')observe(plan,adaptive,w,e,{...p},1,1/30,b.Skill);
    if(reason==='sensor')e.Systems.Faults[5]=3;
    if(reason==='cover')rock(w.Asteroids,0,8000,-150,0,0,0,20,0,1,0,0,0,1,1,1,0);
    fly(reason==='twitch'?12:60);
    w.Asteroids.Count=0;
    e.Systems.Faults[5]=0;
    p.Velocity=v(0,-70);
    fly(90);
    assert.equal(move(plan),'Free',reason);
  }
});

test('visible lateral runs are remembered during a defensive manoeuvre without taking the controls',()=>{
  const {w,p,e,b,status}=setup();
  const plan=b.Tactics;
  p.Velocity=v(-55,0);
  for(let i=0;i<24;i++){
    watch(plan,w,e,p,1/30,b.Skill);
    w.Time+=1/30;
  }
  assert.equal(move(plan),'Free');
  function track(x,frames){
    p.Velocity=v(x,0);
    for(let i=0;i<frames;i++){
      observe(plan,adaptive,w,e,p,1,1/30,b.Skill);
      w.Time+=1/30;
    }
  }
  track(0,15);
  track(-55,21);
  assert.equal(status(),'FÄNGT DICH AB');
  track(55,1);
  assert.equal(move(plan),'Free');
  track(-55,21);
  assert.equal(move(plan),'Free');
});

test('observed long-range laser fire prompts a boosted oblique approach, then ends at close range',()=>{
  for(const duel of [false,true]){
    const {p,e,plan,fly,status}=setup(duel);
    // Keep the bolts just off axis so immediate collision avoidance does not take priority.
    e.Position=e.PrevPosition=point(48,-370);
    p.Controls.Fire=true;
    fly(80,true);
    assert.equal(move(plan),'Free');
    fly(85,true);
    assert.equal(status(),'SCHLIESST AUF');
    assert.ok(e.Controls.Boost && !e.Controls.Fire);
    // The pilot may be rolled. The offset must be transverse to the sight line in 3D.
    const axis=plan.Direction;
    const x=p.Position.X-e.Position.X,y=p.Position.Y-e.Position.Y,z=p.Position.Z-e.Position.Z;
    assert.ok(Math.hypot(axis.X,axis.Y,axis.Z)>0.99);
    assert.ok(Math.abs(axis.X*x+axis.Y*y+axis.Z*z)/Math.hypot(x,y,z)<0.1);
    e.Position=point(0,-220);
    fly(8);
    assert.notEqual(move(plan),'CloseGap');
  }
});

test('a scatter salvo counts once and held controls without another shot supply no evidence',()=>{
  const {w,p,e,b}=setup();
  p.ScatterShots=true;
  p.Controls.Fire=true;
  physics(w,DT);
  assert.equal(w.Lasers.Count,4);
  const stamp=p.LastLaserAt;
  const plan=create();
  for(let i=0;i<45;i++){
    observe(plan,adaptive,w,e,p,1,1/30,b.Skill);
    w.Time+=1/30;
  }
  assert.equal(plan.Patterns.FirstShot,stamp);
  assert.equal(plan.Patterns.LastShot,stamp);
  assert.equal(move(plan),'Free');
});

test('distant observations require a clear view of separated volleys, discard old shots and stop after silence',()=>{
  for(const reason of ['visible','occluded','outdated','turned']){
    const {w,p,e,b,plan}=setup();
    function sample(n){
      for(let i=0;i<n;i++){
        observe(plan,adaptive,w,e,p,1,1/30,b.Skill);
        w.Time+=1/30;
      }
    }
    p.LastLaserAt=w.Time;
    sample(8);
    if(reason==='occluded') rock(w.Asteroids,0,8000,-150,0,0,0,20,0,1,0,0,0,1,1,1,0);
    if(reason==='turned')p.Rotation=e.Rotation;
    sample(reason==='outdated'?65:24);
    p.Rotation=identity;
    w.Asteroids.Count=0;
    p.LastLaserAt=w.Time;
    sample(1);
    assert.equal(move(plan)==='CloseGap',reason==='visible',reason);
    sample(46);
    assert.equal(move(plan),'Free');
  }
});
