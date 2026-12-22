import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3, QuatModule_rotateVec3 as rotate} from '../../build/Engine/Math/Math3D.js';
import {Universe_sectors as sectors, Universe_reach as reach, Universe_haze as haze} from '../../build/Universe/Shared/Universe.js';
import {JumpFlight_arrival as arrival} from '../../build/Game/Flight/JumpFlight.js';
import {forSector, moveAt, laserHitAt} from '../../build/Universe/Shared/StationCollision.js';
import {inShippingLane} from '../../build/Universe/Shared/Traffic.js';
import {inSector} from '../../build/Universe/Shared/Habitats.js';
import {pose} from '../../build/Universe/Shared/CivilStations.js';
import {dortmond, bielefehlt, salvage, pilotage, westwind, fork, laneOffset,
  capsules, coupling, lighthouse, receiver} from '../../build/Universe/Shared/RimSites.js';
import {update, hint, lamp, waiting} from '../../build/Universe/Shared/RimRules.js';
import {all as yard} from '../../build/Universe/Dortmond/DortmondYard.js';
import {all as rescue} from '../../build/Universe/Dortmond/DortmondSites.js';
import {all as transfer} from '../../build/Universe/Dortmond/DortmondTransfer.js';
import {all as refuge} from '../../build/Universe/Dortmond/DortmondRefuge.js';
import {all as harbor} from '../../build/Universe/Bielefehlt/BielefehltHarbor.js';
import {all as beacons} from '../../build/Universe/Bielefehlt/BielefehltSites.js';
import {all as life} from '../../build/Universe/Bielefehlt/VeilLife.js';
import {all as anomalies} from '../../build/Universe/Bielefehlt/VeilSpace.js';
import {Discovery_restore as restore, Discovery_saved as saved, Discovery_valid as valid,
  Discovery_progress as progress, Discovery_updateRim as survey, Discovery_forSight as byName,
  Discovery_leadCall as call, Discovery_stage as stage} from '../../build/Game/Exploration/Discovery.js';

const v = (x=0,y=0,z=0)=>new Vec3(x,y,z);
const xyz = p=>[p.X,p.Y,p.Z];
const offset = (p,x,y,z)=>v(p.X+x,p.Y+y,p.Z+z);
const dist = (a,b)=>Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const nose = v(0,0,-1);

for (const [sector,sites,home] of [[dortmond,salvage,'LETZTE LEINE'],[bielefehlt,pilotage,'GRAUE WACHT']]) {
  const world = sectors[sector], hull = forSector(sector), port = world.Outpost.Position;
  const all=sector===dortmond?[...sites,...yard,...rescue,...transfer,...refuge]:[...sites,...harbor,...beacons,...life,...anomalies];
  test(world.Name+' shows three distinct signals from the port and every gate without blocking traffic',()=>{
    restore([]);
    assert.deepEqual(progress(sector),[0,all.length]);
    assert.ok(haze(sector)[1]>reach(sector));
    for (const site of all) {
      assert.ok(inSector(sector).includes(site));
      assert.ok(dist(site.Position,port)+site.Radius<reach(sector));
      assert.ok(!inShippingLane(sector,site.Position,site.Radius+100),site.Name);
      const place=byName(sector,site.Name);
      assert.equal(stage(place),0);
      assert.equal(call(place,undefined,0)[0],home);
      for (const other of inSector(sector)) if (other!==site)
        assert.ok(dist(site.Position,other.Position)>site.Radius+other.Radius+200);
    }
    const eyes=[72,310,650].map(z=>offset(port,0,0,z));
    for(const gate of world.Gates) {
      const [eye]=arrival(world,gate,5,false);
      eyes.push(eye);
      const end=v(...xyz(port).map((x,i)=>x+(xyz(eye)[i]-x)*300/dist(eye,port)));
      assert.equal(moveAt(hull,0,5,eye,end,v()),undefined,gate.Label);
    }
    for (const eye of eyes) {
      const ranges=sites.map(site=>{
        const d=dist(eye,site.Position);
        assert.ok(d-site.Radius<byName(sector,site.Name).LureRange);
        const hit=laserHitAt(hull,0,...xyz(eye),...xyz(site.Position));
        assert.ok(hit*d>=d-site.Radius,site.Name+' obscured');
        return d;
      });
      assert.ok(ranges[1]-ranges[0]>400 && ranges[2]-ranges[1]>400);
    }
  });

  test(world.Name+' meshes and lights fit their culling bounds',()=>{
    for (const site of all) {
      for (const light of site.Lamps) assert.ok(dist(light,v())<=site.Radius);
      for (const part of site.Parts) {
        const {Vertices:a,Indices:idx}=part.Mesh();
        assert.ok(a.length>0 && a.length/10<65536 && a.every(Number.isFinite));
        assert.ok(idx.length>0 && idx.every(i=>i<a.length/10));
        for (const copy of part.Copies) for (const t of part.Motion.tag===0?[0]:[0,2.4,11]) {
          const [p,q]=pose(site,copy,part.Motion,t);
          let far=0;
          for(let i=0;i<a.length;i+=10) {
            const point=rotate(q,v(a[i],a[i+1],a[i+2]));
            far=Math.max(far,dist(offset(p,...xyz(point)),site.Position));
          }
          assert.ok(far<=site.Radius,site.Name+' '+far);
        }
      }
    }
  });
}

test('Westwind and both beacon lanes allow fast passes in either direction, only the single flash counts',()=>{
  restore([]);
  for(const z of [-500,500]) {
    for(const [sector,site,x,solid,key] of [
      [dortmond,westwind,0,false,'dm-westwind'],[dortmond,westwind,95,false,'dm-westwind'],
      [dortmond,westwind,96,false],[dortmond,westwind,135,true],
      [bielefehlt,fork,-laneOffset,false,'bf-gabel'],[bielefehlt,fork,-laneOffset+68,false,'bf-gabel'],
      [bielefehlt,fork,laneOffset,false],[bielefehlt,fork,laneOffset+111,true],
    ]) {
      const a=offset(site.Position,x,0,z), b=offset(site.Position,x,0,-z);
      const hull=forSector(sector);
      assert.equal(!!moveAt(hull,0,5,a,b,v()),solid);
      assert.equal(laserHitAt(hull,0,...xyz(a),...xyz(b))<1,solid);
      const result=update(sector,a,b,nose,240,0,false,false);
      assert.equal(result[0],key);
      if (x===laneOffset) assert.match(result[2],/Doppelblitz/);
      assert.equal(update(sector,a,a,nose,240,0,false,false)[0],undefined);
    }
  }
  for (const [t,single,double] of [[0,true,true],[.35,false,false],[.52,false,true],[1,false,false],[1.81,true,true]]) {
    for (let i=0;i<4;i++) assert.equal(dist(lamp('bf-gabel',false,t,i),v())>1,i<2?single:double);
  }
  assert.deepEqual(lamp('bf-gabel',true,0,2),v());
});

test('both working windows agree with their countdowns, including extended cycles',()=>{
  for (const [key,t,open,n] of [
    ['dm-schere',29.9,false,1],['dm-schere',30,true,18],['dm-schere',48,false,30],
    ['dm-schere',158,true,34],['dm-schere',192,false,30],
    ['bf-sender',35.9,false,1],['bf-sender',36,true,24],['bf-sender',60,false,36],
    ['bf-sender',258,true,42],['bf-sender',300,false,36],
  ]) {
    assert.equal(waiting(key,t),!open);
    assert.ok(hint(key,t,false).includes(n+' s'));
    const c=lamp(key,false,t,0);
    assert.equal(key==='dm-schere'?c.Y>.2:c.X>0,open);
  }
});

test('scans, automatic surveys and one-time rewards persist across both sectors',()=>{
  restore([]);
  function fly(sector,p,{time=40,speed=0,rt=false,scan=true,prev=p,dir=nose}={}) {
    const [key,used]=update(sector,prev,p,dir,speed,time,rt,scan);
    const events=[...survey(sector,p,dir,.1,key)];
    const result=events.find(e=>e.tag===2)?.fields[0];
    if(result) assert.ok(result.Fee>0);
    return [result?.Key,used];
  }
  const boot=offset(capsules.Position,0,0,330), socket=offset(coupling,0,0,-180);
  const beam=offset(receiver,0,0,590), tower=offset(lighthouse.Position,0,0,390);
  assert.deepEqual(fly(dortmond,boot,{speed:12}),[undefined,true]);
  assert.deepEqual(fly(dortmond,boot,{speed:11}),['dm-kapseln',true]);
  assert.deepEqual(fly(dortmond,socket),[undefined,true]);
  assert.deepEqual(fly(dortmond,socket,{time:29,rt:true}),[undefined,true]);
  assert.deepEqual(fly(dortmond,socket,{rt:true}),['dm-schere',true]);
  const pass=(s,site,x)=>fly(s,offset(site.Position,x,0,30),{prev:offset(site.Position,x,0,-30),scan:false});
  assert.deepEqual(pass(dortmond,westwind,0),['dm-westwind',false]);
  assert.deepEqual(fly(bielefehlt,tower,{scan:false}),['bf-wache',false]);
  assert.deepEqual(fly(bielefehlt,beam),[undefined,true]);
  assert.deepEqual(fly(bielefehlt,beam,{rt:true,dir:v(1)}),[undefined,true]);
  assert.deepEqual(fly(bielefehlt,beam,{rt:true,time:35}),[undefined,true]);
  assert.deepEqual(fly(bielefehlt,beam,{rt:true}),['bf-sender',true]);
  assert.deepEqual(pass(bielefehlt,fork,laneOffset),[undefined,false]);
  assert.deepEqual(pass(bielefehlt,fork,-laneOffset),['bf-gabel',false]);
  const log=saved();
  assert.ok(valid(log));
  restore([]);
  restore(log);
  assert.deepEqual(progress(dortmond),[3,17]);
  assert.deepEqual(progress(bielefehlt),[3,19]);
  assert.deepEqual(fly(dortmond,boot),[undefined,false]);
  assert.deepEqual(fly(bielefehlt,beam,{rt:true}),[undefined,false]);
  assert.deepEqual(pass(dortmond,westwind,0),[undefined,false]);
  assert.deepEqual(pass(bielefehlt,fork,-laneOffset),[undefined,false]);
  restore([]);
});
