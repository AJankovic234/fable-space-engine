import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3, QuatModule_forward as forward, QuatModule_rotateVec3 as rotate} from '../../build/Engine/Math/Math3D.js';
import {Universe_sectors as sectors, Universe_reach as reach} from '../../build/Universe/Shared/Universe.js';
import {all, fire, arch, reef, scrap, world, hotRocks, inChannel, radiation} from '../../build/Universe/Ofenhausen/OfenTerrain.js';
import {memorial, baths, store, radio} from '../../build/Universe/Ofenhausen/OfenSites.js';
import {scenery, inSector} from '../../build/Universe/Shared/Habitats.js';
import {inShippingLane} from '../../build/Universe/Shared/Traffic.js';
import {forSector, laserHit, move} from '../../build/Universe/Shared/StationCollision.js';
import {HeatRules_heatRate as rate, HeatRules_heatNote as note, HeatRules_update as update,
        HeatRules_reset as reset} from '../../build/Universe/Ofenhausen/HeatRules.js';
import {SlagOutlier, SlagCycle_ActiveOutlier as setOutlier} from '../../build/Universe/Ofenhausen/SlagCycle.js';
import { AsteroidFieldModule_create as create } from '../../build/Engine/Physics/AsteroidField.js';
import {SectorFields_generate as seed} from '../../build/Universe/Shared/SectorFields.js';
import {Rng_$ctor_Z524259A4 as Rng} from '../../build/Engine/Rendering/ProceduralMeshes.js';

const v=(x,y,z)=>new Vec3(x,y,z), zero=v(0,0,0), xyz=p=>[p.X,p.Y,p.Z];
const add=(a,b)=>v(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
const dist=(a,b)=>Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const port=sectors[1].Outpost.Position, hull=forSector(1);

test('Ofenhausen terrain stays off the traffic lanes and frames four existing destinations',()=>{
  const targets=new Map([[fire,baths],[arch,memorial],[reef,store],[scrap,radio]]);
  assert.equal(all.length,targets.size);
  for(const s of all){
    assert.deepEqual(scenery.flatMap((sites,i)=>sites.includes(s)?[i]:[]),[1]);
    assert.ok(!inSector(1).includes(s),'no station marker');
    assert.ok(dist(s.Position,port)+s.Radius<reach(1));
    assert.ok(!inShippingLane(1,s.Position,s.Radius+400),s.Name);
    assert.ok(sectors[1].Gates.every(g=>dist(s.Position,g.Position)>s.Radius+800));
    assert.ok(scenery[1].every(b=>b===s||dist(s.Position,b.Position)>s.Radius+b.Radius+400));
    const target=targets.get(s).Site.Position;
    const d=dist(s.Position,target), dir=forward(s.Rotation);
    assert.ok(dist(add(s.Position,v(dir.X*d,dir.Y*d,dir.Z*d)),target)<1e-6);
  }
});

test('the terrain fits its culling volumes and leaves a visible and flyable central passage',()=>{
  for(const s of all){
    const from=world(s,v(0,0,930)), to=world(s,v(0,0,-930));
    assert.equal(move(hull,65,from,to,zero),undefined,s.Name);
    assert.ok(laserHit(hull,...xyz(from),...xyz(to))>1);
    for(const part of s.Parts){
      const {Vertices:buf,Indices:idx}=part.Mesh();
      assert.ok(buf.length>0&&buf.length/10<65536&&buf.every(Number.isFinite));
      assert.ok(idx.length>0&&idx.every(i=>i<buf.length/10));
      for(const copy of part.Copies){
        for(let i=0;i<buf.length;i+=10){
          const p=add(copy.Offset,rotate(copy.Attitude,v(buf[i],buf[i+1],buf[i+2])));
          assert.ok(dist(p,zero)<s.Radius&&Math.hypot(p.X,p.Y)>70,s.Name);
        }
        // A ray to the first solid must be stopped even at very high speed.
        if(part.Solids.length){
          const centre=part.Solids[0].fields[0];
          const hit=world(s,add(copy.Offset,rotate(copy.Attitude,centre)));
          assert.ok(laserHit(hull,...xyz(s.Position),...xyz(hit))<1,s.Name);
          assert.ok(move(hull,4,s.Position,hit,zero),s.Name);
        }
      }
    }
  }
});

test('the loose ejecta can be mined without tunnelling into a solid landmark',()=>{
  const field=create(1024);
  seed(field,new Rng(7),1);
  assert.ok(field.Count<field.Capacity);
  for(const s of [fire,arch,reef]){
    let count=0;
    for(let i=0;i<field.Count;i++){
      const k=i*16, p=v(...field.Data.slice(k,k+3)), r=field.Data[k+6];
      if(dist(p,s.Position)>1000)continue;
      count++;
      assert.ok(!inShippingLane(1,p,r));
      assert.equal(move(hull,r,p,p,zero),undefined,s.Name);
      assert.ok(hotRocks.every(([c,h])=>dist(p,c)>h+r));
    }
    assert.ok(count>=50,s.Name);
  }
});

test('local heat follows the crust, the tap and Null-Takt cooling, with a cold channel through the glass',()=>{
  reset();
  const edge=world(fire,v(-100,-58,92)), centre=fire.Position;
  assert.ok(radiation(edge)>radiation(centre)&&radiation(centre)>0);
  assert.equal(radiation(port),0);
  assert.equal(note(edge,135),'FEUERBRUCH');
  const peak=rate(edge,135,port,false);
  assert.ok(peak>rate(centre,135,port,false)&&peak>rate(edge,20,port,false));
  assert.equal(rate(edge,135,port,true),peak*0.65);
  // An Eisvogel at cruise speed can cross during the tap before the shields drain.
  let heat=0;
  for(let t=0;t*74<2*fire.Radius;t+=0.1){
    const p=world(fire,v(0,0,fire.Radius-74*t));
    heat=Math.max(0,heat+rate(p,130+t,port,false)*0.1);
  }
  assert.ok(heat>20&&heat<80,`central crossing reached ${heat}%`);
  assert.ok(inChannel(reef.Position)&&!inChannel(world(reef,v(155,0,0))));
  assert.equal(note(reef.Position,135),'GLASRIFF');
  assert.equal(rate(reef.Position,135,port,false),-38);
  setOutlier(new SlagOutlier(0,[]));
  assert.ok(rate(edge,135,port,false)<0);
  assert.notEqual(note(edge,135),'FEUERBRUCH');
  reset();
});

test('one place announcement per approach, with no terrain messages in other sectors',()=>{
  reset();
  const enter=(sector,p)=>Array.from(update(sector,p,zero,22,0.01,0,0,false,false,false,false)[1])
    .filter(e=>e.cases()[e.tag]==='OfenZoneChanged');
  for(const s of all){
    assert.equal(enter(0,s.Position).length,0);
    assert.deepEqual(enter(1,s.Position).map(e=>e.fields[0]),[s.Name.toUpperCase()]);
    assert.equal(enter(1,s.Position).length,0);
    enter(1,port);
    assert.equal(enter(1,s.Position).length,1);
  }
  reset();
});
