import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3, QuatModule_rotateVec3 as rotate } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors, Universe_reach as reach } from '../../build/Universe/Shared/Universe.js';
import { all, scale, radio, memorial, mould, depot, baths, store, world } from '../../build/Universe/Ofenhausen/OfenSites.js';
import { castReady, inMist, lamp, prompt } from '../../build/Universe/Ofenhausen/OfenSurvey.js';
import { HeatRules_heatRate as rate } from '../../build/Universe/Ofenhausen/HeatRules.js';
import { Discovery_forSector as list, Discovery_forSight as find, Discovery_stage as stage,
         Discovery_examined as examined, Discovery_updateFlight as fly, Discovery_leadCall as call,
         Discovery_saved as saved, Discovery_restore as restore, Discovery_valid as valid,
         Discovery_currentLead as lead, Discovery_progress as progress } from '../../build/Game/Exploration/Discovery.js';
import { inSector } from '../../build/Universe/Shared/Habitats.js';
import { inShippingLane } from '../../build/Universe/Shared/Traffic.js';
import { forSector, move, laserHit } from '../../build/Universe/Shared/StationCollision.js';
import { pose } from '../../build/Universe/Shared/CivilStations.js';

const v = (x,y,z) => new Vec3(x,y,z), zero = v(0,0,0), nose = v(0,0,-1);
const xyz = p => [p.X,p.Y,p.Z];
const dist = (a,b) => Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const port = sectors[1].Outpost.Position;
function visit(w,{p=zero,dir=nose,dt=.1,speed=0,heat=0,time=20,scan=false}={}) {
  const [events,used] = fly(1,world(w,p),rotate(w.Site.Rotation,dir),undefined,dt,speed,heat,time,scan);
  const awards = Array.from(events).filter(e=>e.cases()[e.tag]==='PlaceExamined' && e.fields[0].Key===w.Key);
  return {awards,used};
}

test('seven independent signals sit beyond the trade routes without crowding the port HUD', () => {
  assert.equal(all.length,7);
  assert.equal(list(1).length,18);
  for (const w of all) {
    // Each approach starts fresh. A completed flight can reveal the next site.
    restore([]);
    fly(1,port,nose,undefined,.016,0,0,1,false);
    const s=w.Site, place=find(1,s.Name);
    assert.equal(place.Key,w.Key);
    assert.equal(stage(place),0);
    assert.ok(dist(s.Position,port)>3700 && dist(s.Position,port)+s.Radius<reach(1),w.Key);
    assert.ok(sectors[1].Gates.every(g=>dist(s.Position,g.Position)>s.Radius+1000));
    assert.ok(!inShippingLane(1,s.Position,s.Radius+400),w.Key);
    assert.ok(inSector(1).every(other=>other===s || dist(other.Position,s.Position)>s.Radius+other.Radius+450));
    assert.ok(inSector(1).includes(s) && !inSector(0).includes(s));
    assert.ok(call(place,undefined,0)[1].includes(w.Hint));
    visit(w,{p:v(0,0,1800)});
    assert.equal(stage(place),1);
    visit(w,{p:v(0,0,480)});
    assert.equal(stage(place),2);
    assert.equal(visit(w).awards.length,0,'a flyby is not a survey');
    assert.equal(stage(place),2);
  }
});

test('all copies fit their visibility bounds, and the work points really are open to ships and lasers', () => {
  const hull=forSector(1);
  for (const w of all) {
    const s=w.Site;
    for (const part of s.Parts) {
      const {Vertices:a,Indices:idx}=part.Mesh();
      assert.ok(a.length>0 && a.length/10<65536 && a.every(Number.isFinite),w.Key);
      assert.ok(idx.length>0 && idx.every(i=>i<a.length/10),w.Key);
      for (const copy of part.Copies) {
        const [p,q]=pose(s,copy,part.Motion,0);
        for(let i=0;i<a.length;i+=10) {
          const r=rotate(q,v(a[i],a[i+1],a[i+2]));
          assert.ok(dist(s.Position,v(p.X+r.X,p.Y+r.Y,p.Z+r.Z)) < s.Radius,w.Key);
          assert.ok(Math.abs(Math.hypot(a[i+3],a[i+4],a[i+5])-1)<.001,w.Key);
        }
      }
    }
    const a=world(w,w===mould ? v(0,310,0):v(0,0,310));
    const b=world(w,w===store ? v(0,0,-51):w===scale ? v(0,0,-300):zero);
    assert.equal(move(hull,5,a,b,zero),undefined,w.Key);
    assert.ok(laserHit(hull,...xyz(a),...xyz(b))>=1,w.Key);
  }
  assert.equal(memorial.Site.Parts[1].Copies.length,38);
});

test('the scale requires traversing both portals and rejects a U-turn or a side exit', () => {
  const pass = z => visit(scale,{p:v(0,0,z)});
  restore([]);
  pass(140);pass(30);pass(115);
  assert.equal(examined(scale.Key),false);
  pass(40);visit(scale,{p:v(98,0,0)});pass(-140);
  assert.equal(examined(scale.Key),false);
  pass(-84);pass(0);
  assert.equal(pass(90).awards.length,1);
  restore([]);
  pass(120);pass(30);
  restore(saved());
  assert.equal(pass(-110).awards.length,0);
});

test('turning away from the receiver or moving along the memorial breaks the uninterrupted hold', () => {
  for(const [w,seconds,interrupt] of [[radio,3,{dir:v(1,0,0)}],[memorial,4,{speed:4}]]) {
    restore([]);
    visit(w,{dt:seconds-.5});
    visit(w,interrupt);
    assert.equal(visit(w,{dt:.5}).awards.length,0);
    assert.ok(prompt(w.Key).includes('%'));
    assert.equal(visit(w,{dt:seconds-.5}).awards.length,1);
  }
});

test('cast timing, concealed cargo seal and the heat exchanger require different approaches', () => {
  restore([]);
  assert.equal(castReady(130),false);
  assert.equal(visit(mould,{time:130,scan:true}).awards.length,0);
  assert.match(prompt(mould.Key),/30 s/);
  assert.equal(visit(mould,{time:160,scan:true}).awards.length,1);
  assert.equal(visit(store,{scan:true}).used,false);
  assert.equal(visit(store,{p:v(0,0,-50),scan:true}).awards.length,1);
  assert.equal(visit(baths,{heat:4}).awards.length,0);
  visit(baths,{heat:30});visit(baths,{p:v(0,0,80)});
  assert.equal(visit(baths,{heat:4}).awards.length,0);
  visit(baths,{heat:24});
  assert.ok(rate(baths.Site.Position,10,port,false)<-20);
  assert.equal(visit(baths,{heat:5}).awards.length,1);
});

test('pump restart is persistent, lights change and a second visit never pays twice', () => {
  restore([]);
  const p=depot.Site.Position;
  assert.ok(rate(p,10,port,false)>0);
  assert.equal(visit(depot,{scan:true,speed:13}).awards.length,0);
  const {awards,used}=visit(depot,{scan:true,speed:12});
  assert.ok(used && awards.length===1 && awards[0].fields[0].Fee===depot.Fee);
  assert.ok(inMist(p) && rate(p,10,port,false)<-30);
  const snapshot=saved();
  restore([]);
  assert.ok(!inMist(p));
  restore(snapshot);
  assert.ok(inMist(p));
  assert.equal(visit(depot,{scan:true}).awards.length,0);
  assert.deepEqual(progress(1),[1,18]);
  for(const w of all) {
    assert.notDeepEqual(lamp(w,false,0,0),lamp(w,true,0,0));
    assert.deepEqual(lamp(w,true,0,0),lamp(w,true,.7,0));
  }
});

test('a Gütsel lead survives an Ofenhausen visit without suppressing local radio', () => {
  const entries=['gs-herde:1','spur:gs-herde',...list(1).filter(p=>p.Key!==memorial.Key).map(p=>p.Key+':3')];
  restore(entries);
  fly(1,port,nose,undefined,31,0,0,31,false);
  assert.equal(lead().Key,memorial.Key);
  const snapshot=saved();
  assert.ok(valid(snapshot) && snapshot.includes('spur:gs-herde') && snapshot.includes('spur:'+memorial.Key));
  assert.ok(!valid(['spur:of-waage','spur:of-fingerhut']));
  restore(snapshot);
  const {awards}=visit(memorial,{dt:4});
  assert.equal(awards[0].fields[1],true);
  assert.deepEqual(progress(1),[18,18]);
  fly(0,sectors[0].Outpost.Position,nose,undefined,.1,0,0,31,false);
  assert.equal(lead().Key,'gs-herde');
  restore([]);
});
