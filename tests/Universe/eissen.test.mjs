import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3, QuatModule_rotateVec3 as rotate} from '../../build/Engine/Math/Math3D.js';
import {Universe_sectors as sectors, Universe_reach as reach, Universe_haze as haze} from '../../build/Universe/Shared/Universe.js';
import {JumpFlight_arrival as arrival} from '../../build/Game/Flight/JumpFlight.js';
import {forSector, moveAt, laserHitAt} from '../../build/Universe/Shared/StationCollision.js';
import {inSector} from '../../build/Universe/Shared/Habitats.js';
import {pose} from '../../build/Universe/Shared/CivilStations.js';
import {sector, gardens, pump, fissure, winter, collector, receiver} from '../../build/Universe/Eissen/EissenSites.js';
import {venting, hint, lamp, target, update} from '../../build/Universe/Eissen/EissenRules.js';
import {
  Discovery_restore as restore, Discovery_saved as saved, Discovery_valid as valid,
  Discovery_forSector as list, Discovery_progress as progress, Discovery_updateEissen as survey,
  Discovery_forSight as byName, Discovery_leadCall as call
} from '../../build/Game/Exploration/Discovery.js';

const world = sectors[sector], hull = forSector(sector);
const v = (x=0,y=0,z=0)=>new Vec3(x,y,z);
const xyz = p=>[p.X,p.Y,p.Z];
const add = (a,b)=>v(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
const at = (site,x,y,z)=>add(site.Position,v(x,y,z));
const dist = (a,b)=>Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);

test('Eissen leaves the approaches to Raureif open from every jump gate',()=>{
  assert.equal(world.Id,'kaltstrom');
  const sites=inSector(sector), port=world.Outpost.Position;
  assert.equal(sites.length,13);
  assert.equal(list(sector).length,sites.length);
  assert.ok(haze(sector)[1]>reach(sector));
  for (const s of sites) {
    assert.ok(dist(s.Position,port)+s.Radius < reach(sector));
    const place=byName(sector,s.Name);
    assert.ok(place.Fee>0);
    const [speaker,line]=call(place,undefined,0);
    assert.equal(speaker,'KÜHLKREIS RAUREIF');
    assert.match(line,/Raureif/);
    for(const other of sites) if(other!==s)
      assert.ok(dist(s.Position,other.Position)>s.Radius+other.Radius);
  }
  for(const gate of world.Gates){
    const [eye]=arrival(world,gate,sector,false);
    const end=v(...xyz(port).map((x,i)=>x+(xyz(eye)[i]-x)*300/dist(eye,port)));
    assert.equal(moveAt(hull,0,4,eye,end,v()),undefined,gate.Label);
    const ranges=sites.map(s=>dist(eye,s.Position)-s.Radius);
    assert.ok(ranges.filter((r,i)=>r<byName(sector,sites[i].Name).LureRange).length>=3);
  }
});

test('Eissen instances, including moving parts, fit the renderer and their culling bounds',()=>{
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

test('both directions through the fissure are clear and both banks stop ships and beams',()=>{
  restore([]);
  for(const z of [-600,600]){
    for(const x of [-336,-70,0,70,336]){
      const a=at(fissure,x,0,z),b=at(fissure,x,0,-z);
      const solid=Math.abs(x)>70;
      assert.equal(!!moveAt(hull,20,5,a,b,v()),solid);
      assert.equal(laserHitAt(hull,20,...xyz(a),...xyz(b))<1,solid);
      assert.equal(update(a,b,v(0,0,1),250,20,false,false)[0],solid?undefined:'ei-spalt');
    }
  }
  for(const [x,y,z] of [[71,0,-3],[0,91,-3],[0,0,4]]){
    assert.equal(update(at(fissure,x,y,10),at(fissure,x,y,z),v(0,0,-1),100,1,false,false)[0],undefined);
  }
});

test('release lights and countdown agree with the regular and long flushing cycles',()=>{
  for(const [time,open,seconds] of [[0,false,60],[59.7,false,1],[60,true,36],[96,false,60],
                                    [288,false,42],[330,true,54],[383.9,true,1],[384,false,60]]){
    assert.equal(venting(time),open);
    const color=lamp('ei-pumpe',false,time,0);
    assert.equal(color.Y>0.15,open);
    assert.ok(hint('ei-pumpe',time,false).includes(seconds+' s'));
  }
});

test('measuring at Raureif requires the correct speed, pressure, range and bearing, then persists once',()=>{
  restore([]);
  const nose=v(0,0,-1),out=target('ei-pumpe',pump.Position);
  assert.deepEqual(target('ei-sonne',collector.Position),receiver);
  function fly(p,{time=72,speed=0,rt9=false,scan=true,prev=p,dir=nose}={}){
    const [key,used]=update(prev,p,dir,speed,time,rt9,scan);
    const events=[...survey(p,dir,.1,key)];
    return [events.find(e=>e.tag===2)?.fields[0].Key,used];
  }
  assert.deepEqual(fly(world.Outpost.Position),[undefined,false]);
  assert.deepEqual(fly(at(gardens,0,0,390),{speed:14}),[undefined,true]);
  assert.deepEqual(fly(at(gardens,0,0,390),{speed:13}),['ei-gaerten',true]);
  const p=add(out,v(0,0,120));
  assert.deepEqual(fly(p,{time:59}),[undefined,true]);
  assert.deepEqual(fly(add(out,v(0,0,131))),[undefined,true]);
  assert.deepEqual(fly(p),['ei-pumpe',true]);
  const eye=add(receiver,v(0,0,570));
  assert.deepEqual(fly(eye),[undefined,true]);
  assert.deepEqual(fly(eye,{rt9:true,dir:v(1,0,0)}),[undefined,true]);
  assert.deepEqual(fly(eye,{rt9:true}),['ei-sonne',true]);
  assert.deepEqual(fly(at(winter,0,0,400),{scan:false}),['ei-winter',false]);
  assert.deepEqual(fly(at(fissure,0,0,8),{prev:at(fissure,0,0,-8),scan:false}),['ei-spalt',false]);
  const entries=saved();
  assert.ok(valid(entries));
  restore([]);
  restore(entries);
  assert.deepEqual(progress(sector),[5,13]);
  assert.deepEqual(fly(p),[undefined,false]);
  assert.deepEqual(fly(eye,{rt9:true}),[undefined,false]);
  restore([]);
});
