import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3, QuatModule_rotateVec3 as rotate} from '../../build/Engine/Math/Math3D.js';
import {Universe_sectors as sectors, Universe_reach as reach} from '../../build/Universe/Shared/Universe.js';
import {JumpFlight_arrival as arrival} from '../../build/Game/Flight/JumpFlight.js';
import {pose} from '../../build/Universe/Shared/CivilStations.js';
import {inSector} from '../../build/Universe/Shared/Habitats.js';
import {forSector, moveAt, laserHitAt} from '../../build/Universe/Shared/StationCollision.js';
import {models, manifests, shipPose} from '../../build/Universe/Shared/Traffic.js';
import {EchoLayout_ring as ring, EchoLayout_rig as rig, EchoLayout_lippemund as homes,
  EchoLayout_muschel as horn, EchoLayout_hole as hole, EchoLayout_passage as channel,
  EchoLayout_ferry as ferry, EchoLayout_quay as quay, EchoCycle_courier as courier,
  EchoLayout_gardens as gardens, EchoLayout_shelter as shelter, EchoLayout_oxygen as oxygen,
  EchoLayout_havel as havel, EchoLayout_pier as pier, EchoLayout_watch as watch,
  EchoCycle_fragment as call, EchoCycle_dropout as outage, EchoCycle_openBand as free,
  EchoCycle_pulse as pulse, EchoCycle_period as period} from '../../build/Universe/EchoWesel/EchoLayout.js';
import {reset, update, lamp, matchBills, chartReport} from '../../build/Universe/EchoWesel/EchoRules.js';
import {cavern, colony} from '../../build/Universe/EchoWesel/EchoFrontier.js';
import {locks, mouths, sounding, sail} from '../../build/Universe/EchoWesel/EchoRelics.js';
import {guide} from '../../build/Universe/EchoWesel/EchoExpedition.js';
import {SectorSights_forSector as sights, SectorSights_intensity as intensity} from '../../build/Universe/Shared/SectorSights.js';
import {Discovery_forSector as places, Discovery_extent as extent, Discovery_restore as restore,
  Discovery_restoreEcho as restoreOld, Discovery_updateEcho as survey, Discovery_saved as saved,
  Discovery_stage as stage, Discovery_examined as done, Discovery_valid as valid,
  Discovery_mark as mark, Discovery_progress as progress, Discovery_signalNamed as named,
  Discovery_forIndex as index} from '../../build/Game/Exploration/Discovery.js';
import {empty, Log} from '../../build/Game/Exploration/SectorPoi.js';
import {SectorOps_plan as offer} from '../../build/Game/Missions/SectorOps.js';
import { AsteroidFieldModule_create as field } from '../../build/Engine/Physics/AsteroidField.js';
import {SectorFields_generate as generate} from '../../build/Universe/Shared/SectorFields.js';
import {Rng_$ctor_Z524259A4 as Rng} from '../../build/Engine/Rendering/ProceduralMeshes.js';
import {NestRules_reset as resetNests, NestRules_update as renew, NestRules_nests as nests,
  NestRules_census as census, NestRules_rocks as rocks} from '../../build/Universe/Guetsel/NestRules.js';

const v = (x=0,y=0,z=0) => new Vec3(x,y,z);
const xyz = p => [p.X,p.Y,p.Z];
const add = (a,b) => v(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
const dist = (a,b) => Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const sector = sectors[2], port = sector.Outpost.Position, hull = forSector(2);
const fresh = (log=[]) => {reset(); restore(log)};
const step = (p,{t=1,dt=0.1,vel=v(),rt=false,g=false,poi=empty,outer=0,mika=false,prev=p,dir=v(0,0,-1)}={}) => {
  const effects = update(p,vel,t,dt,rt,g,prev,dir);
  const events = Array.from(survey(p,dir,t,dt,effects.Survey,poi,outer,mika));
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
  assert.deepEqual(progress(2),[0,24]);
});

test('housing, freight decks and antennae have finite meshes, and their solid walls leave flyable passages',()=>{
  const sites=inSector(2);
  assert.equal(sites.length,17);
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
    [ferry,v(108,150,0),v(108,30,0),false],[ferry,v(108,30,0),v(108,-60,0),true],
    [gardens,v(0,0,-350),v(0,0,350),false],[gardens,v(),v(245,0,0),true],
    [shelter,v(0,400),v(0,195),false],[shelter,v(0,195),v(),true],
    [oxygen,v(0,0,-550),v(0,0,-270),false],[oxygen,v(0,0,-270),v(),true],
    [havel,v(0,320),v(0,-320),false],[havel,v(),v(0,0,-70),true],
    [pier,v(0,-300),v(0,-85),false],[pier,v(0,-85),v(),true],
    [watch,v(0,0,650),v(0,0,350),false],[watch,v(0,0,350),v(),true]
  ]){
    const from=add(point,a),to=add(point,b);
    assert.equal(!!moveAt(hull,0,4,from,to,v()),hit,xyz(point).join());
    assert.equal(laserHitAt(hull,0,...xyz(from),...xyz(to))<1,hit,xyz(point).join());
  }
});

test('Lippe stops at Lippemund and the moving transmitter keeps its circuit',()=>{
  const f=manifests[2].find(x=>x.Callsign.includes('»Lippe«'));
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

test('all six outer services stop at their facilities and clear the moving structures and other lanes',()=>{
  const routes = new Map([
    ['Lena',[shelter,homes]], ['Selma',[gardens,oxygen]], ['Aue',[oxygen,shelter]],
    ['Greif',[pier,havel]], ['Vega',[watch,pier]], ['Iris',[homes,gardens]]
  ]);
  const paths=manifests[2].map(f=>[f,Array.from({length:300},(_,j)=>shipPose(f,f.Lane.Period*j/300)[0])]);
  for(const [name,stops] of routes){
    const [ship,points]=paths.find(([f])=>f.Callsign.endsWith('»'+name+'«'));
    const r=models[ship.Class].Radius;
    const halts=ship.Lane.Points.filter((_,i)=>ship.Lane.Stops[i]>=8);
    assert.equal(halts.length,2);
    stops.forEach((site,i)=>assert.ok(dist(halts[i],site)<330+r,name));
    for(const [i,p] of points.entries()){
      assert.equal(moveAt(hull,ship.Lane.Period*i/points.length,r,p,points[(i+1)%points.length],v()),undefined,name);
      assert.ok(dist(p,port)+r<reach(2));
    }
    for(const [other,path] of paths){
      if(other===ship)continue;
      const gap=r+models[other.Class].Radius;
      assert.ok(points.every(p=>path.every(q=>(p.X-q.X)**2+(p.Y-q.Y)**2+(p.Z-q.Z)**2>gap*gap)),
        name+' / '+other.Callsign);
    }
  }
});

test('Havel needs the gap, the keel and a clear bearing, then call two changes even after reload',()=>{
  const seal=add(pier,v(0,-95)),aim=add(watch,v(0,0,420)),far=add(watch,v(0,0,805));
  const report=key=>chartReport(places(2).find(p=>p.Key===key));
  for(const order of [[0,1,2],[2,0,1],[1,2,0]]){
    fresh(['ew-ring:3']);
    assert.equal(step(ring,{t:7}).Note,call(7));
    assert.equal(step(add(havel,v(55)),{g:true}).Survey,undefined);
    assert.equal(step(havel).Survey,undefined);
    assert.equal(step(add(pier,v(0,45)),{g:true}).Survey,undefined);
    assert.equal(step(seal,{g:true,vel:v(13)}).Survey,undefined);
    assert.equal(step(aim,{g:true,t:4}).Survey,undefined);
    assert.equal(step(aim,{g:true,dir:v(1)}).Survey,undefined);
    assert.equal(step(far,{g:true}).Survey,undefined);
    assert.equal(step(add(watch,v(0,0,330)),{g:true,rt:true}).Survey,undefined);
    const scan=[()=>step(havel,{g:true}),()=>step(seal,{g:true}),()=>step(far,{g:true,rt:true})];
    for(const [i,j] of order.entries()){
      const result=scan[j]();
      assert.deepEqual(result.examined,[['ew-havel','ew-steg','ew-warte'][j]]);
      assert.equal(result.Consumed,true);
      assert.equal(result.Message.includes('alle sieben'),i===2);
      assert.ok(valid(saved()));
      fresh(saved());
    }
    assert.match(report('ew-steg'),/Alle sieben gerettet/);
    assert.match(step(ring,{t:7}).Note,/alle sieben/);
    assert.equal(step(ring,{t:13}).Note,call(13));
    assert.match(step(ring,{t:79}).Note,/Funkpause/);
    assert.equal(step(aim,{g:true}).Survey,undefined);
    assert.equal(scan[0]().Message,'');
  }
});

test('the algae corridor needs a continuous end-to-end pass in either direction',()=>{
  const p=(z,x=0)=>add(gardens,v(x,0,z));
  for(const side of [-1,1]){
    fresh();
    const enter=()=>step(p(228*side),{prev:p(240*side)});
    const leave=()=>step(p(-240*side),{prev:p(-228*side)});
    assert.equal(leave().Survey,undefined);
    enter();step(p(0,70));assert.equal(leave().Survey,undefined);
    enter();fresh(saved());assert.equal(leave().Survey,undefined);
    enter();step(p(240*side),{prev:p(228*side)});assert.equal(leave().Survey,undefined);
    enter();step(p(0));assert.deepEqual(leave().examined,['ew-gaerten']);
    enter();assert.equal(leave().Survey,undefined);
  }
});

test('Ufer 3 requires a steady landing and a successful supply check to repair hulls',()=>{
  fresh(['ew-gaerten:3']);
  const pad=add(shelter,v(0,200)), inlet=add(oxygen,v(0,0,-280));
  step(pad,{dt:2});step(pad,{vel:v(9)});step(pad,{dt:2});
  assert.ok(!done('ew-ufer'));
  fresh(saved());
  step(pad,{dt:1.5});step(add(pad,v(65)),{dt:2});
  step(pad,{dt:2});assert.ok(!done('ew-ufer'));
  assert.deepEqual(step(pad,{dt:1}).examined,['ew-ufer']);
  assert.equal(step(pad).Hull,0);
  assert.equal(step(add(oxygen,v(0,0,-170)),{g:true}).Survey,undefined);
  assert.equal(step(inlet,{g:true,t:3.5}).Survey,undefined);
  assert.equal(step(inlet).Survey,undefined);
  const pressure=step(inlet,{g:true,t:1});
  assert.deepEqual(pressure.examined,['ew-speicher']);
  assert.match(pressure.Message,/Ufer 3/);
  fresh(saved());
  assert.equal(step(inlet,{g:true}).Message,'');
  assert.equal(step(pad,{vel:v(9)}).Hull,0);
  assert.equal(step(pad,{vel:v(8)}).Hull,5);
  assert.match(chartReport(places(2).find(p=>p.Key==='ew-ufer')),/repariert/);
  assert.deepEqual(lamp('ew-ufer',true,1,0),lamp('ew-ufer',true,4,0));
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

test('all five distant signals are visible from Drift-9, beyond bearing range and clear of gate traffic',()=>{
  fresh();
  step(port);
  for(const site of [cavern,colony,locks,sounding,sail]){
    const p=places(2).find(p=>p.Source.fields[0]===site.Name);
    const d=dist(site.Position,port);
    assert.ok(d>5000&&d+site.Radius<reach(2));
    assert.ok(d-p.Source.fields[2]>p.PeilRange);
    assert.equal(stage(p),1,site.Name);
    assert.ok(sector.Gates.every(g=>dist(g.Position,site.Position)>site.Radius+1000));
    assert.ok(site.Lamps.some((_,i)=>Math.max(...xyz(lamp(p.Key,false,0.1,i)))>1),site.Name);
    const away=v(...xyz(port).map((x,i)=>(xyz(site.Position)[i]-x)/d));
    const pos=add(site.Position,v(...xyz(away).map(x=>-x*1650)));
    const result=step(pos,{dir:away,dt:3});
    assert.equal(stage(p),2);
    assert.equal(result.Survey,undefined);
  }
});

test('the rock tunnel and courtyard are accessible, but the drill and the floor stop ships',()=>{
  const at=(s,x,y,z)=>add(s.Position,v(x,y,z));
  for(const [a,b,hit] of [
    [at(cavern,0,0,-500),at(cavern,0,0,500),false],
    [cavern.Position,at(cavern,200,0,0),true],
    [at(colony,0,530,0),colony.Position,false],
    [colony.Position,at(colony,0,-200,0),true],
    [at(sounding,240,360,0),at(sounding,240,-360,0),false]
  ])assert.equal(!!moveAt(hull,12,10,a,b,v()),hit);
  fresh();
  assert.equal(step(cavern.Position,{vel:v(16),g:true}).Survey,undefined);
  assert.equal(step(cavern.Position).Survey,undefined);
  assert.equal(step(cavern.Position,{g:true}).Survey,'ew-basalt');
  step(colony.Position,{dt:3});
  step(colony.Position,{vel:v(10)});
  step(colony.Position,{dt:2});
  fresh(saved());
  step(at(colony,70,0,0),{dt:4});
  step(colony.Position,{dt:3});
  assert.ok(!done('ew-reede'));
  assert.equal(step(colony.Position,{dt:1}).Survey,'ew-reede');
});

test('the escape route needs all three offsets in sequence in either direction',()=>{
  const at=(i,dz,dx=0)=>add(add(locks.Position,mouths[i]),v(dx,0,dz));
  for(const dir of [1,-1]){
    fresh();
    const [a,b,c]=dir>0?[0,1,2]:[2,1,0];
    const cross=(i,dx=0)=>step(at(i,7*dir,dx),{prev:at(i,-7*dir,dx)});
    for(const [i,j] of [[a,b],[b,c]])assert.equal(moveAt(hull,1,12,at(i,0),at(j,0),v()),undefined);
    cross(b);assert.equal(cross(c).Survey,undefined);
    cross(a);cross(b,96);assert.equal(cross(c).Survey,undefined);
    cross(a);fresh(saved());cross(b);assert.equal(cross(c).Survey,undefined);
    cross(a);assert.deepEqual(guide('ew-schleuse',at(a,0))[0],at(b,0));
    cross(b);assert.deepEqual(guide('ew-schleuse',at(b,0))[0],at(c,0));
    assert.equal(cross(c).Survey,'ew-schleuse');
  }
});

test('the two clocks and the front of the archive resolve the evacuation once in either order',()=>{
  const pole=y=>add(sounding.Position,v(240,y,0));
  const read=y=>step(pole(y),{g:true});
  const record=(z,x=0,rt=false,dir=v(0,0,1))=>step(add(sail.Position,v(x,0,z)),{dir,rt,g:true});
  for(const first of [-360,360]){
    fresh(['ew-reede:3','ew-basalt:3','ew-schleuse:3']);
    assert.equal(record(600).Survey,undefined);
    assert.equal(record(-550,131).Survey,undefined);
    assert.equal(record(-550,0,true,v(1)).Survey,undefined);
    assert.equal(record(-931).Survey,undefined);
    const ship=()=>record(-931,0,true);
    const pair=()=>{
      read(first);fresh(saved());
      assert.equal(read(-first).Survey,undefined);
      assert.equal(read(-first).Survey,undefined);
      return read(first);
    };
    const [one,two]=first>0?[ship,pair]:[pair,ship];
    assert.equal(one().NavData,0);
    fresh(saved());
    const last=two();
    assert.equal(last.NavData,3);
    assert.match(last.Message,/38 Vermissten/);
    fresh(saved());
    assert.match(chartReport(places(2).find(p=>p.Key==='ew-basalt')),/Lippemund/);
    assert.equal(read(first).NavData,0);
    assert.equal(ship().NavData,0);
  }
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
