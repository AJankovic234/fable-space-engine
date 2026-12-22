import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3, QuatModule_identity as upright, QuatModule_rotateVec3 as rotate} from '../../build/Engine/Math/Math3D.js';
import {Universe_sectors as sectors, Universe_reach as reach, Universe_haze as haze} from '../../build/Universe/Shared/Universe.js';
import {JumpFlight_arrival as arrival} from '../../build/Game/Flight/JumpFlight.js';
import {forSector, moveAt, laserHitAt} from '../../build/Universe/Shared/StationCollision.js';
import {inSector} from '../../build/Universe/Shared/Habitats.js';
import {pose} from '../../build/Universe/Shared/CivilStations.js';
import {manifests, shipPose} from '../../build/Universe/Shared/Traffic.js';
import {ThetaLayout_array as grove, ThetaLayout_bermuda as buoys, ThetaLayout_mirror as mirror,
  ThetaLayout_dish as dish, ThetaLayout_homes as homes, ThetaLayout_pod as pod, ThetaLayout_delay as delay,
  ThetaLayout_lens as lens, ThetaLayout_tine as tine, ThetaLayout_clinic as clinic,
  ThetaCycle_listening as listen, ThetaCycle_surge as surge, ThetaCycle_freeRun as free,
  ThetaCycle_period as period, ThetaCycle_probe as probe, ThetaCycle_warning as warning} from '../../build/Universe/Bochummen/ThetaLayout.js';
import {lamp, update, reset, projection, marker} from '../../build/Universe/Bochummen/ThetaRules.js';
import {magnet, cage, fan, gap} from '../../build/Universe/Bochummen/ThetaFields.js';
import {recorder, reflector, horizon, district, contact, bank} from '../../build/Universe/Bochummen/ThetaSignals.js';
import {Discovery_restore as restore, Discovery_restoreTheta as restoreOld, Discovery_saved as saved,
  Discovery_valid as valid, Discovery_forSector as list, Discovery_signalNamed as named,
  Discovery_extent as extent, Discovery_stage as stage, Discovery_progress as progress,
  Discovery_examined as done, Discovery_updateTheta as survey, Discovery_forIndex as index,
  Discovery_name as name, Discovery_byKey as site, Discovery_leadCall as call} from '../../build/Game/Exploration/Discovery.js';
import {SectorSights_forSector as sights, SectorSights_intensity as intensity} from '../../build/Universe/Shared/SectorSights.js';
import {SectorOps_plan as offer} from '../../build/Game/Missions/SectorOps.js';
import {empty, Log} from '../../build/Game/Exploration/SectorPoi.js';

const sector = sectors[4], port = sector.Outpost.Position, hull = forSector(4);
const v = (x=0,y=0,z=0)=>new Vec3(x,y,z);
const xyz = p=>[p.X,p.Y,p.Z];
const add = (a,b)=>v(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
const dist = (a,b)=>Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const fresh = (log=[])=>{ reset(); restore(log); };
function step(p,{t=1,dt=.1,vel=v(),rt=false,g=false,poi=empty,outer=0,ear=false,
                 from=p,q=upright,brake=false,charge=100}={}) {
  const fx=update(p,vel,t,dt,rt,g,from,q,brake,charge);
  const events=[...survey(p,v(0,0,-1),t,dt,fx.Survey,poi,outer,ear)];
  return {...fx,awards:events.filter(e=>e.tag===2).map(e=>e.fields[0].Key)};
}

test('Theta and each arrival have three visible depth bands and a clear course toward port',()=>{
  assert.equal(sector.Id,'aether-relay');
  const sites=list(4);
  assert.equal(new Set(sites.map(s=>s.Key)).size,21);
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
  assert.deepEqual(progress(4),[0,21]);
});

test('all thirteen Theta structures have bounded meshes, solid walls and clear measurement paths',()=>{
  const sites=inSector(4).slice(1);
  assert.equal(sites.length,13);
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
    [add(lens,tine(0)),v(),v(90,0,0),true],
    [magnet.Position,v(0,0,-280),v(0,0,280),false],[magnet.Position,v(),v(210),true],
    [cage.Position,v(0,420),v(0,135),false],[cage.Position,v(0,135),v(0,-95),true],
    [recorder.Position,v(0,0,-370),v(0,0,370),false],
    [reflector.Position,v(0,0,380),v(0,0,90),false],
    [horizon.Position,v(0,0,-200),v(0,0,200),false],
    [district.Position,v(0,-410),v(0,-255),false],[district.Position,v(0,-255),v(),true]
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
  assert.deepEqual(progress(4),[4,21]);
  assert.ok(valid(saved()));
  assert.deepEqual(step(port,{poi,outer:16,ear:true}).awards,[]);
});

const through=(p,options={})=>step(add(p,v(0,0,-6)),{from:add(p,v(0,0,6)),...options});

test('the lit pole reverses at the listening window, braking releases the ship, only the centre counts',()=>{
  fresh();
  const c=magnet.Position;
  for(const [t,i,x] of [[19.9,1,38],[20,0,-38]]) {
    assert.ok(lamp('th-pol',false,t,i).X>lamp('th-pol',false,t,1-i).X);
    assert.equal(step(c,{t}).Pull.X,x);
    assert.equal(step(c,{t,brake:true}).Pull.X,0);
  }
  assert.deepEqual(through(add(c,v(60))).awards,[]);
  assert.deepEqual(through(c).awards,['th-pol']);
  assert.equal(through(c).Pull.X,38);
});

test('the cage needs two uninterrupted quiet seconds and charges even during a rewind',()=>{
  fresh();
  const [p]=marker('th-garten',17);
  step(p,{dt:1.9});
  step(p,{vel:v(9)});
  assert.deepEqual(step(p,{dt:1}).awards,[]);
  assert.deepEqual(step(p,{dt:1}).awards,['th-garten']);
  assert.equal(step(p,{t:17}).Shield,9);
  assert.equal(step(add(p,v(50)),{t:17}).Shield,0);
});

test('the fan gap tracks its solid blades, cools on either crossing and never pays twice',()=>{
  fresh();
  for(const t of [0,5,21,89]) {
    const p=gap(t);
    assert.ok(Math.abs(dist(p,fan.Position)-240)<1e-6);
    for(const [pt,hit] of [[p,false],[gap(t+2*Math.PI/9/.14),true]]) {
      const a=add(pt,v(0,0,125)),b=add(pt,v(0,0,-125));
      assert.equal(!!moveAt(hull,t,5,a,b,v()),hit);
      assert.equal(laserHitAt(hull,t,...xyz(a),...xyz(b))<1,hit);
    }
    assert.equal(step(p,{t}).Cool,false);
    assert.equal(through(fan.Position,{t}).Cool,false);
    const fx=through(p,{t:t+.05});
    assert.equal(fx.Cool,true);
    assert.deepEqual(fx.awards,t===0?['th-faecher']:[]);
    assert.equal(step(add(p,v(0,0,5)),{t:t+.05,from:add(p,v(0,0,-5))}).Cool,true);
  }
  // The target moves by over 60 m between the intersection and the frame end.
  assert.equal(through(gap(10),{t:12,dt:4}).Cool,true);
});

test('a genuine six second recording interpolates position and attitude and clears outside the combs',()=>{
  fresh();
  const c=recorder.Position;
  for(let i=0;i<60;i++)step(add(c,v(0,0,7*i)),{t:i/10,q:i?bank:upright});
  assert.equal(projection(),undefined);
  const p=add(c,v(0,0,424));
  assert.equal(step(p,{t:6.05,g:true}).Consumed,false);
  const [point,q]=projection();
  assert.ok(dist(point,add(c,v(0,0,3.5)))<1e-6);
  assert.ok(Math.abs(q.Z-Math.sin(Math.PI/16))<1e-6);
  assert.deepEqual(step(p,{t:6.05,rt:true,g:true}).awards,['th-nachlauf']);
  step(port,{t:6.1});
  assert.equal(projection(),undefined);
  for(let i=0;i<=60;i++)step(c,{t:10+i/10});
  assert.ok(projection());
  reset();
  assert.equal(projection(),undefined);
});

test('reflection conserves speed and lateral drift, requires approach and stays usable',()=>{
  fresh();
  for(const s of [-1,1]) {
    const p=add(reflector.Position,v(0,0,120*s)),vel=v(5,7,-80*s);
    assert.equal(step(p,{vel}).Consumed,false);
    const fx=step(p,{vel,g:true});
    const reflected=add(vel,fx.Impulse);
    assert.deepEqual(xyz(reflected),[5,7,80*s]);
    assert.deepEqual(fx.awards,s===-1?['th-umkehr']:[]);
    assert.equal(step(p,{vel:reflected,g:true}).Consumed,false);
  }
});

test('the horizon needs a banked crossing and deck 13 draws a single, voluntary shield charge',()=>{
  fresh();
  assert.deepEqual(through(horizon.Position).awards,[]);
  assert.deepEqual(step(horizon.Position,{q:bank}).awards,[]);
  assert.deepEqual(through(horizon.Position,{q:bank}).awards,['th-horizont']);
  for(const options of [{g:false},{g:true,vel:v(10)},{g:true,charge:25}])
    assert.equal(step(contact,options).ShieldCost,0);
  const fx=step(contact,{g:true,charge:26});
  assert.equal(fx.ShieldCost,25);
  assert.deepEqual(fx.awards,['th-deck']);
  fresh(saved());
  assert.ok(done('th-deck'));
  assert.equal(step(contact,{g:true}).ShieldCost,0);
});
