import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3, QuatModule_rotateVec3 as rotate} from '../build/Math3D.js';
import {Universe_sectors as sectors, Universe_reach as reach} from '../build/Universe.js';
import {JumpFlight_arrival as arrival} from '../build/JumpFlight.js';
import {pose} from '../build/CivilStations.js';
import {inSector} from '../build/Habitats.js';
import {forSector, moveAt, laserHitAt} from '../build/StationCollision.js';
import {models, manifests, shipPose} from '../build/Traffic.js';
import {EchoLayout_ring as ring, EchoLayout_rig as rig, EchoLayout_lippemund as homes,
  EchoLayout_muschel as horn, EchoLayout_hole as hole, EchoLayout_passage as channel,
  EchoLayout_ferry as ferry, EchoLayout_quay as quay, EchoCycle_courier as courier,
  EchoCycle_fragment as call, EchoCycle_dropout as outage, EchoCycle_openBand as free,
  EchoCycle_pulse as pulse, EchoCycle_period as period} from '../build/EchoLayout.js';
import {reset, update, lamp, matchBills} from '../build/EchoRules.js';
import {SectorSights_forSector as sights, SectorSights_intensity as intensity} from '../build/SectorSights.js';
import {Discovery_forSector as places, Discovery_extent as extent, Discovery_restore as restore,
  Discovery_restoreEcho as restoreOld, Discovery_updateEcho as survey, Discovery_saved as saved,
  Discovery_stage as stage, Discovery_examined as done, Discovery_valid as valid,
  Discovery_mark as mark, Discovery_progress as progress, Discovery_signalNamed as named,
  Discovery_forIndex as index} from '../build/Discovery.js';
import {empty, Log} from '../build/SectorPoi.js';
import {SectorOps_plan as offer} from '../build/SectorOps.js';
import {AsteroidFieldModule_create as field} from '../build/PhysicsAndPool.js';
import {SectorFields_generate as generate} from '../build/SectorFields.js';
import {Rng_$ctor_Z524259A4 as Rng} from '../build/ProceduralMeshes.js';
import {NestRules_reset as resetNests, NestRules_update as renew, NestRules_nests as nests,
  NestRules_census as census, NestRules_rocks as rocks} from '../build/NestRules.js';

const v = (x=0,y=0,z=0) => new Vec3(x,y,z);
const xyz = p => [p.X,p.Y,p.Z];
const add = (a,b) => v(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
const dist = (a,b) => Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const sector = sectors[2], port = sector.Outpost.Position, hull = forSector(2);
const fresh = (log=[]) => {reset(); restore(log)};
const step = (p,{t=1,dt=0.1,vel=v(),rt=false,g=false,poi=empty,outer=0,mika=false}={}) => {
  const effects = update(p,vel,t,dt,rt,g);
  const events = Array.from(survey(p,v(0,0,-1),t,dt,effects.Survey,poi,outer,mika));
  return {...effects,examined:events.filter(e=>e.tag===2).map(e=>e.fields[0].Key)};
};

test('Drift-9 and all four inbound headings see near, medium and distant lures with an open route to port', () => {
  assert.equal(sector.Id,'frontier-drift');
  assert.equal(sector.Gates.length,4);
  for (const gate of [null,...sector.Gates]) {
    fresh();
    const [eye,dir] = gate ? arrival(sector,gate,4,false) : [port,null];
    if (gate) {
      const d = dist(eye,port);
      assert.ok(d>3000 && d<reach(2));
      const end = v(...xyz(port).map((x,i)=>x+(xyz(eye)[i]-x)*300/d));
      assert.equal(moveAt(hull,0,4,eye,end,v()),undefined,gate.Label);
    }
    const here = step(eye);
    assert.deepEqual(here.examined,[]);
    const ranges = places(2).flatMap(p=>{
      const [c] = extent(p,courier(1)), r=dist(c,eye);
      const facing = !dir || ((c.X-eye.X)*dir.X+(c.Y-eye.Y)*dir.Y+(c.Z-eye.Z)*dir.Z)/r>0.76;
      return facing && stage(p)>0 && p.Key!=='ew-niemand' ? [r] : [];
    });
    for(const [lo,hi] of [[0,1600],[1600,3800],[3800,9000]])
      assert.ok(ranges.some(d=>d>=lo&&d<hi),[gate?.Label,lo,ranges].join(' '));
  }
  assert.equal(named(offer(2,2,7,port)),false);
  assert.deepEqual(progress(2),[0,13]);
});

test('housing, freight decks and antennae have finite meshes, and their solid walls leave flyable passages',()=>{
  const sites=inSector(2);
  assert.equal(sites.length,6);
  for(const s of sites){
    assert.ok(dist(s.Position,port)+s.Radius<reach(2));
    assert.ok(s.Lamps.length);
    for(const part of s.Parts){
      const {Vertices:a,Indices:idx}=part.Mesh();
      assert.ok(a.length>0&&a.length/10<65536&&a.every(Number.isFinite));
      assert.ok(idx.length>0&&idx.every(i=>i<a.length/10));
      for(const copy of part.Copies){
        const [p,q]=pose(s,copy,part.Motion,0);
        for(let i=0;i<a.length;i+=10){
          const pt=add(p,rotate(q,v(a[i],a[i+1],a[i+2])));
          assert.ok(dist(pt,s.Position)<=s.Radius,s.Name);
        }
      }
    }
  }
  for(const [point,a,b,hit] of [
    [homes,v(0,0,-330),v(0,0,330),false], [homes,v(),v(160,0,0),true],
    [channel,v(0,0,-300),v(0,0,300),false], [channel,v(),v(0,140,0),true],
    [hole,v(0,330,0),v(),false], [hole,v(),v(0,0,300),true],
    [quay,v(0,0,220),v(),false], [quay,v(),v(0,-95,0),true],
    [horn,v(0,0,330),v(),false], [horn,v(),v(0,0,-230),true],
    [ferry,v(108,150,0),v(108,30,0),false],[ferry,v(108,30,0),v(108,-60,0),true]
  ]){
    const from=add(point,a),to=add(point,b);
    assert.equal(!!moveAt(hull,0,4,from,to,v()),hit,xyz(point).join());
    assert.equal(laserHitAt(hull,0,...xyz(from),...xyz(to))<1,hit,xyz(point).join());
  }
});

test('Ohne Fragen stops at Lippemund and the moving transmitter keeps its circuit',()=>{
  const f=manifests[2].find(x=>x.Callsign.includes('Ohne Fragen'));
  const pier=add(homes,v(-46,-34,-262));
  let held=0;
  for(let t=0;t<f.Lane.Period;t+=0.5){
    const [a]=shipPose(f,t),[b]=shipPose(f,t+0.5);
    if(dist(a,pier)<0.01)held+=0.5;
    assert.equal(moveAt(hull,t,models[f.Class].Radius,a,b,v()),undefined);
  }
  assert.ok(held>=9.5&&held<=10.5);
  for(let t=0;t<period;t+=0.5){
    assert.ok(dist(courier(t),courier(t+period))<1e-6);
    assert.equal(moveAt(hull,t,22,courier(t),courier(t+0.5),v()),undefined);
  }
  fresh();
  assert.ok(step(courier(1)).Shield>0);
  assert.ok(done('ew-niemand'));
});

test('twelve different calls, their lights, warning, pulse and silence use one clock',()=>{
  fresh();
  const lights=sights(2).find(s=>s.Name==='Die zwölf Stimmen').Beacons;
  assert.equal(lights.length,12);
  const lines=new Set();
  for(let i=0;i<12;i++){
    const t=i*6;
    lines.add(call(t));
    assert.equal(free(t+2.99),true);
    assert.equal(free(t+3),false);
    assert.equal(pulse(t+4.49),false);
    assert.equal(pulse(t+4.5),true);
    assert.equal(lights.filter(b=>intensity(b,t+5)>.9).length,1);
    assert.equal(intensity(lights[i],t+5),1);
  }
  assert.equal(lines.size,12);
  for (let t=72;t<84;t+=0.25) assert.ok(free(t)&&!pulse(t)&&!call(t));
  assert.equal(step(ring,{t:5}).Survey,undefined);
  assert.deepEqual(step(ring,{t:72}).examined,['ew-ring']);
  assert.equal(step(rig,{vel:v(19)}).Hull,0);
  assert.equal(step(rig,{t:4}).Hull,0);
  assert.ok(step(rig).Hull>0);
});

test('a passage needs both mouths, no side entry, timed bonus only once',()=>{
  const south=add(channel,v(0,0,215)),north=add(channel,v(0,0,-215));
  fresh();
  step(channel); step(north); step(add(channel,v(70))); step(south);
  assert.equal(done('ew-winkel'),false);
  assert.equal(step(channel,{vel:v(0,0,-20)}).CarryZ,-46);
  assert.equal(step(north).Extra,65);
  assert.equal(step(south).Extra,0);
  fresh();
  step(north);
  assert.equal(step(channel,{t:5,vel:v(0,0,20)}).CarryZ,0);
  assert.equal(step(south,{t:5}).Extra,0);
  assert.ok(done('ew-winkel'));
});

test('Echoloch warns before draining shields, pays once per cycle and has repeatable rare silent cycles',()=>{
  fresh();
  assert.ok(step(add(hole,v(450)),{t:4}).Warning);
  assert.equal(step(hole,{t:4}).Shield,0);
  const hit=step(hole,{t:5,g:true});
  assert.ok(hit.Shield<0&&hit.Consumed&&!hit.NavData);
  assert.equal(step(hole,{t:7,g:true}).NavData,2);
  fresh(saved());
  assert.equal(step(hole,{t:11,g:true}).NavData,0);
  assert.equal(step(hole,{t:12,g:true}).NavData,0);
  const silent=Array.from({length:100},(_,i)=>i*period+5).filter(outage);
  assert.ok(silent.length>4&&silent.length<26);
  const t=silent[0], e=step(hole,{t,g:true});
  assert.ok(e.Outlier&&e.NavData===3&&!e.Shield);
  fresh(saved());
  assert.equal(step(hole,{t,g:true}).NavData,0);
});

test('selling and protecting the list are exclusive and change the quay lamps and residential charge',()=>{
  fresh();
  const normal=step(homes).Shield;
  assert.equal(step(quay,{dt:6,vel:v(11)}).Survey,undefined);
  step(quay,{dt:5}); step(port); step(quay,{dt:1});
  assert.ok(!done('ew-kai'));
  const sold=step(quay,{g:true});
  assert.ok(sold.Consumed&&sold.Extra===220);
  fresh(saved());
  const amber=lamp('ew-kai',true,1,0);
  assert.equal(step(homes).Shield,normal);
  assert.equal(step(quay,{dt:7,g:true}).Extra,0);
  assert.equal(mark('ew-liste'),2);
  fresh();
  step(quay,{dt:6});
  fresh(saved());
  assert.equal(mark('ew-liste'),1);
  assert.ok(lamp('ew-kai',true,1,0).Z>amber.Z);
  assert.equal(step(homes).Shield,normal*2);
});

test('RT-9 can recover a second signal on a return visit, the two manifests work in either order',()=>{
  fresh();
  step(horn,{dt:1}); step(horn,{vel:v(20)}); step(horn,{dt:1});
  assert.ok(!done('ew-muschel'));
  assert.ok(step(horn,{dt:1}).examined.includes('ew-muschel'));
  fresh(saved());
  assert.equal(step(horn,{dt:2,rt:true}).Extra,115);
  assert.equal(step(horn,{dt:2,rt:true}).Extra,0);
  for(const first of [-1,1]){
    fresh(first===1 ? ['of-pfandlager:3'] : []);
    const deck=side=>add(ferry,v(side*108,35,0));
    step(deck(first),{g:true});
    fresh(saved());
    step(deck(first),{g:true});
    assert.ok(!done('ew-faehre'));
    step(deck(-first),{g:true});
    assert.ok(done('ew-faehre'));
    if(first===-1)fresh([...saved(),'of-pfandlager:3']);
    assert.ok(matchBills(first===1?'ew-faehre':'of-pfandlager'));
    fresh(saved());
    assert.equal(matchBills('ew-faehre'),false);
  }
});

test('port jobs are not complete on approach and old save bits restore them without new fees',()=>{
  fresh();
  const [p]=extent(index(4));
  step(p);
  assert.equal(stage(index(4)),2);
  assert.deepEqual(step(p,{poi:new Log(16,0,undefined)}).examined,['ew-schwestern']);
  fresh();
  restoreOld(new Log(48,0,undefined),4,true);
  for(const k of ['ew-mika','ew-boje','ew-schwestern','ew-edda'])assert.ok(done(k));
  assert.equal(progress(2)[0],4);
  assert.ok(valid(saved()));
  assert.equal(step(port,{poi:new Log(48,0,undefined),outer:4,mika:true}).examined.length,0);
});

test('only the distant ore nest replenishes at the end of the echo cycle',()=>{
  resetNests();
  const f=field(4096),rng=new Rng(53);
  generate(f,rng,2);
  const sites=nests(2);
  for(const n of sites)for(const i of rocks(f,n)) f.Ore[i]=0;
  for(const t of [83,84])renew(2,f,rng,sites[0].Center,t,0.1);
  const [near,far]=census(2,f);
  assert.equal(near,0);
  assert.ok(far>0);
});
