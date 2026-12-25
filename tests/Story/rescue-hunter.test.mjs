import test from 'node:test';
import assert from 'node:assert/strict';
import * as R from '../../build/Story/SilexRescue.js';
import * as Hunter from '../../build/Story/RescueHunter.js';
import * as Radio from '../../build/Story/RescueRadio.js';
import {create as createCrew, escort} from '../../build/Game/Progression/Crew.js';
import {create as createWing, update as flyWing} from '../../build/Game/Combat/Wingman.js';
import {step} from '../../build/Engine/Physics/Physics.js';
import {ShipModule_reset as reset, ShipModule_createPlayer as player} from '../../build/Engine/Physics/ShipState.js';
import {Ballistics_interceptTime as intercept} from '../../build/Engine/Physics/Collisions.js';
import {Vec3, QuatModule_identity as level, QuatModule_forward as forward, QuatModule_rotateVec3 as rotate} from '../../build/Engine/Math/Math3D.js';
import {Mission_applyLoadout as applyLoadout} from '../../build/Game/Missions/Mission.js';
import {PilotSkills_create as skills} from '../../build/Game/Progression/PilotSkills.js';
import {ShipCatalog_create as catalog} from '../../build/Ships/ShipCatalog.js';
import {createSim, pilots, vec, DT} from '../combat-sim.mjs';

const {add,sub,dot,len}=vec;
const unit=v=>{const l=len(v)||1;return new Vec3(v.X/l,v.Y/l,v.Z/l);};
const phase=name=>new R.Phase(R.create().Phase.cases().indexOf(name),[]);
const center=R.clinicHull[0];

function encounter(){
  const {world}=createSim({seed:1}),s=R.create(),bug=world.Enemies[0];
  Hunter.arm(bug);
  reset(bug,R.bugAt(125),R.bugRotation(125));
  Hunter.engage(s);
  R.enter(s,phase('Defend'));
  return {world,s,bug};
}

test('the beetle breaks off twice behind the Martha and flees after the third attack',()=>{
  const {s,bug}=encounter();
  for(const [round,gate] of Hunter.gates.entries()){
    assert.equal(s.Hunt.Round,round);
    assert.equal(Hunter.beaten(s),false);
    bug.Hull=1;                       // ein Treffer, der ihn sonst zerlegen würde
    Hunter.settle(s,bug);
    assert.equal(bug.Hull,gate*bug.MaxHull,'the hull holds at the gate');
    assert.equal(s.Hunt.Round,round+1);
    assert.equal(s.Hunt.Hide>0,round<2);
    s.Hunt.Hide=0;
  }
  assert.ok(Hunter.beaten(s) && bug.Alive);
  bug.Hull=1;
  Hunter.settle(s,bug);
  assert.ok(bug.Hull>1 && s.Hunt.Round===3,'he gets away alive');
});

test('on the way into cover his shield eats the hits, the hull waits for the next attack',()=>{
  const {s,bug}=encounter(),[first]=Hunter.gates;
  bug.Shield=0; bug.Hull=1;
  Hunter.settle(s,bug);
  assert.ok(s.Hunt.Hide>0 && bug.Shield>.3*bug.MaxShield);
  bug.Hull=1;
  Hunter.settle(s,bug);
  assert.equal(bug.Hull,first*bug.MaxHull);
  assert.equal(s.Hunt.Round,1,'one break-off per attack');
  s.Hunt.Hide=0; bug.Hull=1;
  Hunter.settle(s,bug);
  assert.equal(s.Hunt.Round,2);
});

test('he turns away after one good bite instead of finishing Four off in a single pass',()=>{
  const {world,s,bug}=encounter(),four=world.Player;
  s.Hunt.Prey=new s.Hunt.Prey.constructor(s.Hunt.Prey.cases().indexOf('Pilot'),[]);
  s.Hunt.Patience=20;
  reset(four,new Vec3(R.clinic.X+400,R.clinic.Y,R.clinic.Z),level);
  reset(bug,new Vec3(R.clinic.X+400,R.clinic.Y,R.clinic.Z+200),level);
  Hunter.steer(s,world,DT);
  assert.equal(s.Hunt.BreakAway,0);
  four.Shield-=(Hunter.bite+.01)*(four.MaxHull+four.MaxShield);
  Hunter.steer(s,world,DT);
  assert.ok(s.Hunt.BreakAway>2);
  assert.equal(bug.Controls.Fire,false);
});

test('behind the hull he recharges, then he comes back for Four and for Silex',()=>{
  const {world,s,bug}=encounter(),mate=escort(Object.assign(createCrew(),{Rescued:true,Wing:0}),world.Player);
  reset(world.Player,new Vec3(R.clinic.X+120,R.clinic.Y,R.clinic.Z),level);
  world.Wingman=mate;
  const prey=[];
  for(const round of [0,1]){
    bug.Shield=0; bug.Hull=1;
    Hunter.settle(s,bug);
    for(let t=0;t<Hunter.hideTime+.1;t+=DT) Hunter.steer(s,world,DT);
    assert.ok(bug.Shield>.8*bug.MaxShield,'shield is back');
    assert.equal(s.Hunt.Hide<=0,true);
    prey.push(s.Hunt.Prey.cases()[s.Hunt.Prey.tag]);
  }
  assert.deepEqual(prey,['Pilot','Mate']);
});

test('Silex lures him away once when Four is smoking, and he lets go of a wounded Silex',()=>{
  const {world,s,bug}=encounter(),four=world.Player,mate=escort(Object.assign(createCrew(),{Rescued:true,Wing:0}),four);
  const target=()=>s.Hunt.Prey.cases()[s.Hunt.Prey.tag],hunt=name=>{s.Hunt.Prey=new s.Hunt.Prey.constructor(s.Hunt.Prey.cases().indexOf(name),[]); s.Hunt.Patience=10;};
  world.Wingman=mate;
  hunt('Pilot');
  Hunter.steer(s,world,DT);
  assert.equal(target(),'Pilot');
  four.Shield=0; four.Hull=.4*four.MaxHull;
  Hunter.steer(s,world,DT);
  assert.equal(target(),'Mate');
  assert.ok(s.Hunt.Decoyed);
  Radio.advance(s,world,DT);
  assert.match(Radio.line(s)[1],/ich zieh ihn auf mich/);
  hunt('Pilot');
  Hunter.steer(s,world,DT);
  assert.equal(target(),'Pilot','only once');
  hunt('Mate');
  mate.Hull=.5*mate.MaxHull;
  Hunter.steer(s,world,DT);
  assert.equal(target(),'Pilot');
});

test('Silex’ cold guns warm up later and end with exactly the power they started with',()=>{
  const {world,s,bug}=encounter(),mate=escort(Object.assign(createCrew(),{Rescued:true,Wing:0}),world.Player);
  const [damage,interval]=[mate.LaserDamage,mate.FireInterval];
  world.Wingman=mate;
  Hunter.coldStart(s,mate);
  assert.ok(mate.LaserDamage<damage && mate.FireInterval>interval);
  Hunter.steer(s,world,DT);
  assert.ok(mate.LaserDamage<damage);
  R.advance(s,80);
  for(let i=0;i<3;i++) Hunter.steer(s,world,DT);
  assert.ok(Math.abs(mate.LaserDamage-damage)<1e-9 && Math.abs(mate.FireInterval-interval)<1e-9);
});

/** Führt die Linie durch die Martha, fliegt der Pilot außen herum. */
function around(from,to){
  let best=34,way=null;
  for(let i=1;i<14;i++){
    const p=add(from,sub(to,from),i/14),z=Math.max(-50,Math.min(50,p.Z-center.Z));
    const out=new Vec3(p.X-center.X,p.Y-center.Y,p.Z-center.Z-z),d=len(out);
    if(d<best){best=d; way=add(new Vec3(center.X,center.Y,center.Z+z),d>.5?unit(out):new Vec3(0,1,0),58);}
  }
  return way;
}
function steerTo(ship,d,gain){
  const q=ship.Rotation,l=rotate({X:-q.X,Y:-q.Y,Z:-q.Z,W:q.W},d),c=ship.Controls,clamp=v=>Math.max(-1,Math.min(1,v));
  c.Yaw=clamp(Math.atan2(-l.X,-l.Z)*gain);
  c.Pitch=l.Z>0?(l.Y>=0?1:-1):clamp(Math.atan2(l.Y,Math.hypot(l.X,l.Z))*gain);
}

/** Ein ganzes Gefecht mit normaler Physik, Silex am Flügel und einem mittelguten Piloten. */
function fight(hull,seed){
  const {world}=createSim({seed}),four=world.Player,o=pilots.average,s=R.create(),clock=124+seed*1.37%9;
  applyLoadout(four,new Int32Array(3),skills(),Object.assign(catalog(),{Active:hull}));
  reset(four,R.berth(four.ObbHalf.X,R.clinic),level);
  Object.assign(four,{Hull:four.MaxHull,Shield:four.MaxShield,Velocity:new Vec3(5,8,-9)});
  const mate=escort(Object.assign(createCrew(),{Rescued:true,Wing:0}),four),bug=world.Enemies[0];
  world.Wingman=mate;
  reset(mate,R.wingAt(clock),R.wingRotation(clock));
  mate.Systems.Enabled=true;
  Hunter.coldStart(s,mate);
  Hunter.arm(bug);
  reset(bug,R.bugAt(clock),R.bugRotation(clock));
  Hunter.engage(s);
  R.enter(s,phase('Defend'));
  const wing=Object.assign(createWing(mate,'SILEX'),{Order:0}),half=four.ObbHalf.X;
  let hurt=0,time=0,reaction=o.reaction;
  for(;time<300&&!Hunter.beaten(s)&&four.Alive&&mate.Alive;time+=DT){
    const c=four.Controls,to=sub(bug.Position,four.Position),d=len(to),rel=sub(bug.Velocity,four.Velocity),t=intercept(to.X,to.Y,to.Z,rel.X,rel.Y,rel.Z,520);
    const lead=t>0?add(to,rel,t):to,err=d*o.aimError,w=(time+seed)*1.1;
    const aim=unit(new Vec3(lead.X+Math.sin(w)*err,lead.Y+Math.cos(w*1.3)*err,lead.Z+Math.sin(w*.7+2)*err)),way=around(four.Position,bug.Position);
    reaction=way?o.reaction:reaction-DT;
    c.Throttle=way?.8:d>230?1:d>130?.55:.25;
    steerTo(four,way?unit(sub(way,four.Position)):aim,o.gain);
    c.Fire=!way&&reaction<=0&&d<o.range&&dot(forward(four.Rotation),aim)>o.cone;
    Hunter.steer(s,world,DT);
    flyWing(world,wing,0,DT);
    step(world,DT);
    R.advance(s,DT);
    for(const ship of [four,mate,bug]) if(ship.Alive) R.separate(s,half,ship);
    Hunter.settle(s,bug);
    Hunter.absorb(world);
    for(const ship of [four,mate,bug]) assert.equal(R.solid(ship.Position),false,'nobody flies through a hull');
    for(const e of world.Events) if(e.cases()[e.tag]==='ShipHit'&&e.fields[0]===0) hurt+=e.fields[1];
    world.Events.length=0;
  }
  return {won:Hunter.beaten(s)&&four.Alive&&mate.Alive,time,hurt};
}

test('an average pilot wins with every starter ship, but it takes a real fight',()=>{
  for(const hull of [0,1,2,3]){
    const runs=Array.from({length:10},(_,seed)=>fight(hull,seed)),times=runs.map(r=>r.time).sort((a,b)=>a-b);
    assert.ok(runs.filter(r=>r.won).length>=9,`ship ${hull}: ${runs.filter(r=>r.won).length}/10 won`);
    assert.ok(times[5]>35&&times[5]<130,`ship ${hull}: ${times[5].toFixed(0)} s`);
    assert.ok(runs.reduce((sum,r)=>sum+r.hurt,0)/runs.length>20,'the beetle hits back');
  }
});
