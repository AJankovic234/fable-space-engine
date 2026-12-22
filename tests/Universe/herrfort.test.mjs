import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3, QuatModule_rotateVec3 as rotate} from '../../build/Engine/Math/Math3D.js';
import {Universe_sectors as sectors, Universe_reach as reach, Universe_haze as haze} from '../../build/Universe/Shared/Universe.js';
import {JumpFlight_arrival as arrival} from '../../build/Game/Flight/JumpFlight.js';
import {forSector, moveAt, laserHitAt} from '../../build/Universe/Shared/StationCollision.js';
import {inSector} from '../../build/Universe/Shared/Habitats.js';
import {pose} from '../../build/Universe/Shared/CivilStations.js';
import {sector, meridian, array, quay, reserve, garrison, gate, rescue, relay, clinic, power,
        drop, kitchen, register, recorder, transmitter, counter} from '../../build/Universe/Herrfort/HerrfortSites.js';
import {site, garrison as housing} from '../../build/Universe/Herrfort/HerrfortDiscoveries.js';
import {flyby, openLane, hint, lamp, update, waiting, aim} from '../../build/Universe/Herrfort/HerrfortRules.js';
import {bySector as jobs, kindIndex} from '../../build/Game/Exploration/SectorPoi.js';
import {sites as outer} from '../../build/Game/Exploration/OuterRoutes.js';
import {
  Discovery_restore as restore, Discovery_saved as saved, Discovery_valid as valid,
  Discovery_forSector as list, Discovery_progress as progress, Discovery_updateHerrfort as survey,
  Discovery_forSight as byName, Discovery_leadCall as call
} from '../../build/Game/Exploration/Discovery.js';

const world = sectors[sector], hull = forSector(sector);
const v = (x=0,y=0,z=0)=>new Vec3(x,y,z);
const xyz = p=>[p.X,p.Y,p.Z];
const add = (a,b)=>v(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
const at = (site,x,y,z)=>add(site.Position,v(x,y,z));
const dist = (a,b)=>Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const nose = v(0,0,-1);

test('the Herrfort watch covers all four arrivals and keeps the bastion accessible',()=>{
  assert.equal(world.Id,'morgenlicht-bastion');
  const sites=inSector(sector), port=world.Outpost.Position;
  assert.equal(sites.length,13);
  assert.deepEqual(jobs[sector].map(s=>s.Id),[10,11,32,33,34,35]);
  assert.deepEqual(jobs[sector].slice(2).map(s=>kindIndex(s.Kind)),[0,2,3,1]);
  assert.equal(list(sector).length,sites.length);
  assert.ok(haze(sector)[1]>reach(sector));
  for (const s of sites) {
    assert.ok(dist(s.Position,port)+s.Radius < reach(sector));
    const place=byName(sector,s.Name);
    assert.ok(place.Fee>0);
    const [speaker,line]=call(place,undefined,0);
    assert.equal(speaker,'FLUGLEITUNG MORGENLICHT');
    assert.match(line,/Aufklärung/);
    for(const other of sites) if(other!==s)
      assert.ok(dist(s.Position,other.Position)>s.Radius+other.Radius);
    for (const job of jobs[sector]) assert.ok(dist(s.Position,job.Position)>s.Radius+250,s.Name);
    for (const p of [outer[sector].Origin,outer[sector].Archive])
      assert.ok(dist(s.Position,p)>s.Radius+300,s.Name);
  }
  for(const gate of world.Gates){
    const [eye]=arrival(world,gate,sector,false);
    const end=v(...xyz(port).map((x,i)=>x+(xyz(eye)[i]-x)*300/dist(eye,port)));
    assert.equal(moveAt(hull,0,4,eye,end,v()),undefined,gate.Label);
    const ranges=sites.map(s=>dist(eye,s.Position)-s.Radius);
    assert.ok(ranges.filter((r,i)=>r<byName(sector,sites[i].Name).LureRange).length>=3);
  }
});

test('Herrfort instances, including moving parts, fit the renderer and their culling bounds',()=>{
  for(const site of inSector(sector)){
    for(const part of site.Parts){
      const {Vertices:a,Indices:idx}=part.Mesh();
      assert.ok(a.length>0 && a.length/10<65536 && a.every(Number.isFinite),site.Name);
      assert.ok(idx.length>0 && idx.every(i=>i<a.length/10));
      for(const copy of part.Copies){
        for(const t of part.Motion.tag===0?[0]:[0,8.25,28]){
          const [p,q]=pose(site,copy,part.Motion,t);
          let far=0;
          for(let i=0;i<a.length;i+=10){
            const pt=add(p,rotate(q,v(a[i],a[i+1],a[i+2])));
            far=Math.max(far,dist(pt,site.Position));
          }
          assert.ok(far<=site.Radius,site.Name+' '+far);
        }
      }
    }
  }
});

test('the inspection axis and centre of the quay stay clear between solid structures',()=>{
  for(const [site,x,solid] of [[meridian,0,false],[meridian,170,false],[meridian,300,true],
                               [quay,0,false],[quay,140,true],[reserve,0,true]]){
    const a=at(site,x,0,-300),b=at(site,x,0,300);
    for(const t of [0,8,47,89]){
      assert.equal(!!moveAt(hull,t,5,a,b,v()),solid,site.Name+' '+x);
      assert.equal(laserHitAt(hull,t,...xyz(a),...xyz(b))<1,solid,site.Name+' laser');
    }
  }
});

test('Meridian requires an actual central crossing in the duty window, including the longer fifth watch',()=>{
  restore([]);
  const cross=(x,t)=>update(at(meridian,x,0,-18),at(meridian,x,0,28),nose,50,t,false,false)[0];
  assert.equal(cross(0,31.9),'hf-meridian');
  assert.equal(cross(0,32),undefined);
  assert.equal(cross(180,14),undefined);
  assert.equal(cross(0,90*4+51),'hf-meridian');
  assert.equal(cross(0,90*4+52),undefined);
  assert.equal(update(meridian.Position,meridian.Position,nose,0,10,false,false)[0],undefined);
  assert.equal(openLane(90),true);
  assert.ok(lamp('hf-meridian',false,15,0).Z>lamp('hf-meridian',false,15,0).X);
  assert.ok(lamp('hf-meridian',false,45,0).Z<lamp('hf-meridian',false,45,0).X);
  assert.match(hint('hf-meridian',45,false),/45 s/);
});

test('flight rules, receiver range and saved survey progress prevent duplicate rewards',()=>{
  restore([]);
  function fly(p,t=60,speed=0,enhanced=false,scan=true,prev=p){
    const [key,used]=update(prev,p,nose,speed,t,enhanced,scan);
    const events=[...survey(p,nose,.1,key)];
    return [events.find(e=>e.tag===2)?.fields[0].Key,used];
  }
  assert.deepEqual(fly(at(array,0,0,335),15),[undefined,true]);
  assert.deepEqual(fly(at(array,0,0,570)),[undefined,true]);
  assert.deepEqual(fly(at(array,0,0,570),60,0,true),['hf-west',true]);
  assert.deepEqual(fly(at(quay,0,0,100),45,21),[undefined,true]);
  assert.deepEqual(fly(at(quay,0,0,100)),['hf-kai',true]);
  assert.deepEqual(fly(at(reserve,0,0,-160)),[undefined,true]);
  assert.deepEqual(fly(at(reserve,0,0,205)),['hf-reserve',true]);
  assert.deepEqual(fly(at(garrison,0,0,400),10,10,false,false),['hf-garnison',false]);
  assert.deepEqual(fly(at(meridian,0,0,15),11,40,false,false,at(meridian,0,0,-4)),['hf-meridian',false]);
  assert.deepEqual(progress(sector),[5,13]);
  const entries=saved();
  assert.ok(valid(entries));
  restore([]);
  restore(entries);
  assert.deepEqual(progress(sector),[5,13]);
  assert.deepEqual(fly(at(quay,0,0,100)),[undefined,false]);
  assert.deepEqual(fly(at(reserve,0,0,205)),[undefined,false]);
  assert.deepEqual(fly(at(meridian,0,0,15),11,40,false,false,at(meridian,0,0,-4)),[undefined,false]);
  restore([]);
});

test('new corridors and work positions stay reachable while machinery moves',()=>{
  const check=(time,a,b,solid,label)=>{
    assert.equal(!!moveAt(hull,time,5,a,b,v()),solid,label);
    assert.equal(laserHitAt(hull,time,...xyz(a),...xyz(b))<1,solid,label+' laser');
  };
  for (const t of [0,8.25,22.5,26,45]) {
    for (const [y,z,solid] of [[0,0,false],[70,76,false],[0,160,true]])
      check(t,at(gate,-250,y,z),at(gate,250,y,z),solid,gate.Name);
    for (const [x,solid] of [[0,false],[80,false],[150,true]])
      check(t,at(drop,x,280,0),at(drop,x,-280,0),solid,drop.Name);
    const near=(p,z)=>add(p,v(0,0,z));
    for (const [p,sign,name] of [[recorder(t),-1,rescue.Name],
                               [aim('hf-notstrom',power.Position,t),-1,power.Name],
                               [counter,-1,kitchen.Name],[transmitter,1,relay.Name]]) {
      check(t,near(p,sign*440),near(p,sign*40),false,name);
      check(t,near(p,sign*40),near(p,-sign*105),true,name);
    }
    check(t,at(register,0,0,405),at(register,0,0,230),false,register.Name);
    check(t,at(register,0,0,230),at(register,0,0,-80),true,register.Name);
  }
});

test('the convoy crosses the X plane either way, the cargo chute only from above',()=>{
  restore([]);
  const pass=(a,b)=>update(a,b,nose,200,40,false,false)[0];
  const run=(y,z)=>pass(at(gate,-225,y,z),at(gate,225,y,z));
  assert.equal(run(70,76),'hf-sperre');
  assert.equal(run(71,76),undefined);
  assert.equal(run(70,77),undefined);
  assert.equal(pass(at(gate,100,0,120),at(gate,-100,0,-120)),'hf-sperre');
  assert.equal(pass(gate.Position,at(gate,200,0,0)),undefined);
  const above=at(drop,0,275,0),below=at(drop,0,-275,0);
  assert.equal(pass(above,below),'hf-schacht');
  assert.equal(pass(below,above),undefined);
  assert.equal(pass(at(drop,81,275,0),at(drop,81,-275,0)),undefined);
  assert.equal(pass(above,above),undefined);
});

test('the recorder follows the lifeboat, the current changes sides, the names follow Meridian',()=>{
  restore([]);
  const scan=(p,t=0,speed=0,f=nose)=>update(p,p,f,speed,t,false,true);
  const shift=Math.PI/(2*0.19), logger=add(recorder(shift),v(0,0,-100));
  assert.equal(scan(logger,shift,25)[0],'hf-bergung');
  assert.equal(scan(logger,shift,25.1)[0],undefined);
  assert.equal(scan(logger,0)[0],undefined);
  assert.equal(scan(add(logger,v(0,0,-1)),shift)[0],undefined);
  const [a,b]=power.Lamps.map(p=>add(power.Position,p));
  assert.deepEqual(aim('hf-notstrom',power.Position,22.49),a);
  assert.deepEqual(aim('hf-notstrom',power.Position,22.5),b);
  assert.equal(scan(add(a,v(0,0,-105)),22.49)[0],'hf-notstrom');
  assert.equal(scan(a,22.5)[0],undefined);
  assert.equal(scan(add(b,v(0,0,-106)),22.5)[0],undefined);
  for(const [t,i] of [[22.49,0],[22.5,1],[45,0]]) {
    const on=lamp('hf-notstrom',false,t,i),off=lamp('hf-notstrom',false,t,1-i);
    assert.ok(on.Z>on.X && off.Z<off.X);
  }
  const panel=aim('hf-register',register.Position,0);
  assert.equal(waiting('hf-register',32),true);
  assert.equal(scan(panel,32)[0],undefined);
  assert.equal(scan(at(register,0,0,-200),12)[0],undefined);
  assert.equal(scan(panel,360+51)[0],'hf-register');
  assert.equal(scan(panel,360+52)[0],undefined);
  for (const [z,ok] of [[319,false],[320,true],[560,true],[561,false]]) {
    const p=add(transmitter,v(0,0,z));
    assert.equal(scan(p)[0],ok?'hf-funk':undefined);
    assert.equal(scan(p,0,0,v(1))[0],undefined);
  }
  assert.equal(scan(counter,0,8.1)[0],undefined);
  assert.equal(scan(add(counter,v(80)))[0],undefined);
  for(const [x,y,ok] of [[350,70,true],[350,69,false],[350,151,false],[290,108,false],[470,108,false]])
    assert.equal(scan(at(clinic,x,y,0))[0],ok?'hf-lazarett':undefined);
});

test('all eight relief findings pay once and survive a save alongside the original watch',()=>{
  restore(['hf-meridian:3','hf-kai:3','hf-reserve:3','hf-garnison:3','hf-west:3']);
  const stops=[
    ['hf-sperre',at(gate,180,0,0),at(gate,-180,0,0)],
    ['hf-bergung',add(recorder(0),v(0,0,-52))],
    ['hf-funk',add(transmitter,v(0,0,450))],
    ['hf-lazarett',at(clinic,0,110,-370)],
    ['hf-notstrom',add(aim('hf-notstrom',power.Position,0),v(0,0,-50))],
    ['hf-schacht',at(drop,0,-100,0),at(drop,0,100,0)],
    ['hf-kueche',counter],
    ['hf-register',at(register,0,0,200)]
  ];
  for(const [key,p,from=p] of stops){
    const [found,used]=update(from,p,nose,8,0,false,true);
    assert.equal(found,key);
    assert.equal(used,!['hf-sperre','hf-schacht','hf-lazarett'].includes(key));
    const events=[...survey(p,nose,.1,found)].filter(e=>e.tag===2);
    assert.deepEqual(events.map(e=>e.fields[0].Key),[key]);
  }
  assert.deepEqual(progress(sector),[13,13]);
  const data=saved();
  assert.ok(valid(data));
  restore([]);
  restore(data);
  assert.deepEqual(progress(sector),[13,13]);
  for(const [,p,from=p] of stops) assert.deepEqual(update(from,p,nose,8,0,false,true),[undefined,false,'']);
  restore([]);
});

test('a local flyby site can reuse geometry and rules without entering the live catalogue', () => {
  const probe = site('hf-probe', housing.Class, garrison, 'Licht', 80, 'Anflug', 'Bestätigt');
  assert.equal(probe.Sector, sector);
  assert.equal(flyby(probe, 440, at(garrison, 440, 0, 0)), true);
  assert.equal(flyby(probe, 440, at(garrison, 441, 0, 0)), false);
  assert.ok(!list(sector).some(p => p.Key === probe.Key));
});
