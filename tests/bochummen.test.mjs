import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3, QuatModule_rotateVec3 as rotate} from '../build/Math3D.js';
import {Universe_sectors as sectors, Universe_reach as reach, Universe_haze as haze} from '../build/Universe.js';
import {JumpFlight_arrival as arrival} from '../build/JumpFlight.js';
import {forSector, moveAt, laserHitAt} from '../build/StationCollision.js';
import {inSector} from '../build/Habitats.js';
import {pose} from '../build/CivilStations.js';
import {manifests, shipPose} from '../build/Traffic.js';
import {ThetaLayout_array as grove, ThetaLayout_bermuda as buoys, ThetaLayout_mirror as mirror,
  ThetaLayout_dish as dish, ThetaLayout_homes as homes, ThetaLayout_pod as pod, ThetaLayout_delay as delay,
  ThetaLayout_lens as lens, ThetaLayout_tine as tine, ThetaLayout_clinic as clinic,
  ThetaCycle_listening as listen, ThetaCycle_surge as surge, ThetaCycle_freeRun as free,
  ThetaCycle_period as period, ThetaCycle_probe as probe, ThetaCycle_warning as warning} from '../build/ThetaLayout.js';
import {lamp, update, reset} from '../build/ThetaRules.js';
import {Discovery_restore as restore, Discovery_restoreTheta as restoreOld, Discovery_saved as saved,
  Discovery_valid as valid, Discovery_forSector as list, Discovery_signalNamed as named,
  Discovery_extent as extent, Discovery_stage as stage, Discovery_progress as progress,
  Discovery_examined as done, Discovery_updateTheta as survey, Discovery_forIndex as index,
  Discovery_name as name, Discovery_byKey as site, Discovery_leadCall as call} from '../build/Discovery.js';
import {SectorSights_forSector as sights, SectorSights_intensity as intensity} from '../build/SectorSights.js';
import {SectorOps_plan as offer} from '../build/SectorOps.js';
import {empty, Log} from '../build/SectorPoi.js';

const sector = sectors[4], port = sector.Outpost.Position, hull = forSector(4);
const v = (x=0,y=0,z=0)=>new Vec3(x,y,z);
const xyz = p=>[p.X,p.Y,p.Z];
const add = (a,b)=>v(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
const dist = (a,b)=>Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const fresh = (log=[])=>{ reset(); restore(log); };
function step(p,{t=1,dt=.1,vel=v(),rt=false,g=false,poi=empty,outer=0,ear=false}={}) {
  const fx=update(p,vel,t,dt,rt,g);
  const events=[...survey(p,v(0,0,-1),t,dt,fx.Survey,poi,outer,ear)];
  return {...fx,awards:events.filter(e=>e.tag===2).map(e=>e.fields[0].Key)};
}

test('Theta and each arrival have three visible depth bands and a clear course toward port',()=>{
  assert.equal(sector.Id,'aether-relay');
  const sites=list(4);
  assert.equal(new Set(sites.map(s=>s.Key)).size,14);
  for(const s of sites){
    assert.ok(s.Hint && s.Report && name(s) !== s.Unknown,s.Key);
    assert.ok(call(s,undefined,0)[0].includes('THETA'));
    const [centre,r]=extent(s,probe(0));
    assert.ok(dist(centre,port)+r<reach(4),s.Key);
  }
  for(const gate of [null,...sector.Gates]){
    fresh();
    const [eye,dir]=gate?arrival(sector,gate,4,false):[port,null];
    if(gate){
      const d=dist(eye,port);
      assert.ok(d>3500 && d<reach(4));
      const end=v(...xyz(port).map((x,i)=>x+(xyz(eye)[i]-x)*300/d));
      assert.equal(moveAt(hull,0,4,eye,end,v()),undefined,gate.Label);
    }
    assert.deepEqual(step(eye).awards,[]);
    const ranges=sites.flatMap(s=>{
      if(s.Key==='th-stift'||stage(s)===0) return [];
      const [c]=extent(s,probe(0)),r=dist(eye,c);
      const facing=!dir||((c.X-eye.X)*dir.X+(c.Y-eye.Y)*dir.Y+(c.Z-eye.Z)*dir.Z)/r>.76;
      return facing && r<haze(4)[1] ? [r] : [];
    });
    for(const [a,b] of [[0,1600],[1600,3800],[3800,9000]])
      assert.ok(ranges.some(d=>d>=a&&d<b),[gate?.Label,a,ranges].join(' '));
  }
  assert.equal(named(offer(4,3,7,port)),false);
  assert.deepEqual(progress(4),[0,14]);
});

test('all six new structures have bounded meshes, solid walls and clear measurement paths',()=>{
  const sites=inSector(4).slice(1);
  assert.equal(sites.length,6);
  for(const s of sites){
    assert.ok(s.Lamps.length);
    for(const part of s.Parts){
      const {Vertices:a,Indices:idx}=part.Mesh();
      assert.ok(a.length>0&&a.length/10<65536&&a.every(Number.isFinite));
      assert.ok(idx.length>0&&idx.every(i=>i<a.length/10));
      for(const copy of part.Copies){
        const [p,q]=pose(s,copy,part.Motion,0);
        for(let i=0;i<a.length;i+=10){
          const pt=add(p,rotate(q,v(a[i],a[i+1],a[i+2])));
          assert.ok(dist(pt,s.Position)<=s.Radius,s.Name+' / '+dist(pt,s.Position));
        }
      }
    }
  }
  for(const [c,a,b,solid] of [
    [mirror,v(0,25,-300),v(0,25,300),false],[mirror,v(-149,26,-300),v(-149,26,60),true],
    [dish,v(0,420,0),v(),false],[dish,v(),v(0,-200,0),true],
    [pod,v(0,0,-140),v(),true],[homes,v(0,0,-220),v(0,0,220),false],
    [homes,v(),v(90,0,0),true],[delay,v(0,0,-330),v(0,0,330),false],
    [delay,v(),v(0,145,0),true],[add(lens,tine(0)),v(0,130,0),v(),false],
    [add(lens,tine(0)),v(),v(90,0,0),true]
  ]){
    const from=add(c,a),to=add(c,b);
    assert.equal(!!moveAt(hull,0,5,from,to,v()),solid,xyz(c).join());
    assert.equal(laserHitAt(hull,0,...xyz(from),...xyz(to))<1,solid,xyz(c).join());
  }
});

test('spools have equal tape speed and rotating clocks leave the flight corridor clear',()=>{
  const [spools,clocks]=[mirror,delay].map(p=>inSector(4).find(s=>s.Position===p));
  const spin=(part,site)=>{
    const [frame]=part.Copies;
    const [p,q]=pose(site,frame,part.Motion,0);
    const [p2,q2]=pose(site,frame,part.Motion,1);
    assert.deepEqual(p,p2);
    const a=rotate(q,v(1)),b=rotate(q2,v(1));
    return Math.atan2(a.X*b.Y-a.Y*b.X,a.X*b.X+a.Y*b.Y);
  };
  const a=spin(spools.Parts[1],spools)*66,b=spin(spools.Parts[2],spools)*44;
  assert.ok(a>0 && Math.abs(a-b)<1e-5);
  assert.ok(spin(clocks.Parts[0],clocks)*spin(clocks.Parts[1],clocks)<0);
  for(const t of [3,11,26,57])
    assert.equal(moveAt(hull,t,5,add(delay,v(0,60,-300)),add(delay,v(0,60,300)),v()),undefined);
});

test('the night bus serves two stops, the recorder follows a closed orbit and must be shadowed',()=>{
  fresh();
  const bus=manifests[4].find(f=>f.Callsign.includes('Pausenzeichen'));
  assert.equal(bus.Lane.Stops.filter(s=>s>0).length,2);
  assert.ok(dist(bus.Lane.Platform.Hatch,homes)<180);
  assert.ok(dist(shipPose(bus,0)[0],shipPose(bus,bus.Lane.Period)[0])<.001);
  assert.ok(dist(probe(0),probe(period))<.001);
  step(probe(1));
  assert.equal(done('th-stift'),false);
  for(let i=1;i<=21;i++) step(probe(1+i/10),{t:1+i/10});
  assert.ok(done('th-stift'));
  assert.ok(step(probe(4),{t:4}).Shield>0);
});

test('warning precedes the blackout, quiet lamps match the sampling window and no duplicate cargo on reload',()=>{
  fresh();
  const [array,ring]=sights(4);
  assert.ok(warning(13)&&!surge(13)&&surge(16)&&!listen(19)&&listen(20));
  assert.ok(array.Beacons.every(b=>intensity(b,21)===1));
  assert.ok(ring.Beacons.every(b=>intensity(b,17)>intensity(b,22)));
  assert.equal(step(buoys,{t:14,g:true}).Blackout,false);
  const f=step(buoys,{t:17,g:true});
  assert.ok(f.Shield<0 && f.Blackout && !f.Consumed);
  assert.equal(step(add(buoys,v(0,145,0)),{t:17}).Shield,0);
  assert.equal(step(buoys,{t:23,g:true}).NavData,1);
  fresh(saved());
  assert.equal(step(buoys,{t:57,g:true}).NavData,0);
  const rare=Array.from({length:100},(_,i)=>i*period).filter(free);
  assert.ok(rare.length>=1&&rare.length<25);
  assert.equal(step(buoys,{t:rare[0]+17,g:true}).NavData,3);
  assert.ok(!surge(rare[0]+17));
});

test('the analog archive offers exclusive rewards and RT-9 opens a persistent return visit',()=>{
  for (const keep of [false,true]){
    fresh();
    const side=add(mirror,v(0,keep?25:-25,0));
    assert.equal(step(side).Survey,undefined);
    const result=step(side,{g:true});
    assert.deepEqual(result.awards,['th-spiegel']);
    assert.equal(result.NavData,keep?3:0);
    assert.equal(result.Extra,keep?0:260);
    fresh(saved());
    const retry=step(mirror,{g:true});
    assert.equal(retry.NavData+retry.Extra,0);
    assert.equal(step(homes).Shield,keep?12:4);
    assert.equal(lamp('th-spiegel',true,1,0).Y>.2,keep);
    const near=add(pod,v(0,0,-130));
    for(let i=0;i<27;i++) step(near);
    assert.ok(done('th-sera'));
    assert.equal(step(near,{g:true}).NavData,0);
    assert.equal(step(near,{g:true,rt:true}).NavData,keep?3:2);
    fresh(saved());
    assert.equal(step(near,{g:true,rt:true}).NavData,0);
  }
});

test('focus, array, sleeping decks and repair ring require an uninterrupted observation',()=>{
  fresh();
  for(let i=0;i<34;i++)step(dish,{t:2});
  assert.ok(!done('th-ohr'));
  for(let i=0;i<24;i++)step(dish,{t:21});
  step(dish,{t:21,vel:v(24)});
  let nav=0;
  for(let i=0;i<42;i++)nav+=step(dish,{t:21+i/10}).NavData;
  assert.equal(nav,2);
  assert.deepEqual(step(grove,{t:24,dt:1.6}).awards,['th-wald']);
  assert.ok(!step(homes,{dt:3,vel:v(40)}).Shield);
  assert.deepEqual(step(homes,{dt:2.1}).awards,['th-nacht']);
  assert.equal(stage(site('th-klinik')),2);
  assert.ok(step(add(clinic,v(0,515,0)),{dt:3.1}).Hull>0);
  assert.ok(done('th-klinik'));
});

test('calibration works in both directions and rejects uneven halves and lateral shortcuts',()=>{
  for(const [sign,rate,miss] of [[1,1,false],[-1,1,false],[1,1.4,false],[1,1,true]]){
    fresh();
    for(let i=0;i<64;i++){
      const z=sign*(i-31)*8;
      step(add(delay,v(miss&&i===22?80:0,0,z)),{t:i<=31?i/10:3.1+(i-31)*rate/10,dt:i<=31?.1:rate/10});
      if(i===20) step(add(delay,v(0,0,z)),{t:2,dt:0});
    }
    assert.equal(done('th-lauf'),rate===1&&!miss);
  }
});

test('the gravity lens remembers each fork, damps its pull and fits beside fifteen existing marks',()=>{
  fresh(Array.from({length:15},(_,i)=>'merk:m'+i+':1'));
  const a=add(lens,tine(0)),b=add(lens,tine(1)),c=add(lens,tine(2));
  assert.ok(step(a).Pull.Z < -9);
  assert.ok(step(a,{t:23}).Pull.Z > -4);
  assert.ok(lamp('th-linse',false,2,0).X<lamp('th-linse',false,2,1).X);
  step(c);
  step(mirror,{g:true});
  step(buoys,{t:2999*period+23,g:true});
  assert.ok(valid(saved()));
  fresh(saved());
  assert.equal(step(b).NavData,2);
  assert.equal(step(b).NavData,0);
  assert.ok(step(a).Pull.Z > -4);
  assert.equal(step(homes).Shield,12);
  assert.equal(step(buoys,{t:2999*period+23,g:true}).NavData,0);
  assert.equal(saved().filter(x=>x.startsWith('merk:')).length,16);
});

test('old index, wreck and outer route records count exactly once and only after success',()=>{
  fresh();
  const [p]=extent(index(8));
  step(p);
  assert.equal(stage(index(8)),2);
  assert.deepEqual(step(p,{poi:new Log(256,0,undefined)}).awards,['th-uhr']);
  const poi=new Log(768,0,undefined);
  fresh();
  restoreOld(poi,16,true);
  for(const k of ['th-vier','th-uhr','th-auge','th-ring'])assert.ok(done(k));
  assert.deepEqual(progress(4),[4,14]);
  assert.ok(valid(saved()));
  assert.deepEqual(step(port,{poi,outer:16,ear:true}).awards,[]);
});
