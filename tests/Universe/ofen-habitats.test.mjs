import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3, QuatModule_rotateVec3 as rotate } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors, Universe_reach as reach } from '../../build/Universe/Shared/Universe.js';
import { JumpFlight_arrival as arrival } from '../../build/Game/Flight/JumpFlight.js';
import { inSector } from '../../build/Universe/Shared/Habitats.js';
import { pose } from '../../build/Universe/Shared/CivilStations.js';
import { site as block, bargeStop } from '../../build/Universe/Shared/Kupferblock.js';
import { taukranz as ring, glockengrund as bells } from '../../build/Universe/Ofenhausen/OfenHabitats.js';
import { kuehlHalde, brennkammer } from '../../build/Universe/Ofenhausen/OfenLayout.js';
import { forSector, laserHitAt, moveAt } from '../../build/Universe/Shared/StationCollision.js';
import { manifests, shipPose, models } from '../../build/Universe/Shared/Traffic.js';
import { HeatRules_update as update, HeatRules_heatRate as rate, HeatRules_reset as reset,
         HeatRules_pumpwerk as pump } from '../../build/Universe/Ofenhausen/HeatRules.js';
import { SlagCycle_ghostPosition as bypass } from '../../build/Universe/Ofenhausen/SlagCycle.js';
import { Discovery_forSight as find, Discovery_saved as saved, Discovery_restore as restore,
         Discovery_stage as stage, Discovery_update as survey } from '../../build/Game/Exploration/Discovery.js';

const v = (x,y,z) => new Vec3(x,y,z);
const zero = v(0,0,0);
const xyz = p => [p.X,p.Y,p.Z];
const add = (a,b) => v(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
const dist = (a,b) => Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const local = (site,p) => add(site.Position,rotate(site.Rotation,p));
const helios = sectors[1], port = helios.Outpost.Position, hull = forSector(1);

test('all three arrivals face into the refinery, with sites at different heights and distances', () => {
  for (const gate of helios.Gates) {
    const [exit,dir] = arrival(helios,gate,4,true);
    const alignment = p => ((p.X-exit.X)*dir.X + (p.Y-exit.Y)*dir.Y + (p.Z-exit.Z)*dir.Z) / dist(exit,p);
    assert.ok(dist(exit,port) > 2400 && alignment(port) > 0.9);
    const near = {'outer-belt':kuehlHalde,'kepler-yard':block.Position,kaltstrom:pump}[gate.TargetSectorId];
    assert.ok(dist(exit,near) < 1300 && alignment(near) > 0.84,gate.Label);
    assert.ok([ring,bells].some(s => dist(exit,s.Position) > 4800));
  }
  assert.ok(ring.Position.Y - bells.Position.Y > 3400);
  for (const site of [ring,bells]) {
    assert.ok(dist(site.Position,port) > 4500);
    assert.ok(dist(site.Position,port)+site.Radius < reach(1));
  }
  for (let i=0;i<100;i++) assert.ok(dist(bypass(i),brennkammer)<680);
});

test('housing, tram and condensation vanes have finite meshes inside their moving draw bounds', () => {
  for (const site of [block,ring,bells]) {
    assert.deepEqual(sectors.flatMap((_,i) => inSector(i).includes(site) ? [i] : []),[1]);
    for (const part of site.Parts) {
      const {Vertices:a,Indices:idx} = part.Mesh();
      assert.ok(a.length > 0 && a.length/10 < 65536 && a.every(Number.isFinite));
      assert.ok(idx.length > 0 && idx.every(i => i<a.length/10));
      for (const copy of part.Copies) {
        for (const t of part.Motion.tag === 0 ? [0] : [0,Math.PI/0.34,3*Math.PI/0.34]) {
          const [p,q] = pose(site,copy,part.Motion,t);
          for (let i=0;i<a.length;i+=10) {
            const point=add(p,rotate(q,v(a[i],a[i+1],a[i+2])));
            assert.ok(dist(point,site.Position)<site.Radius,site.Name);
            assert.ok(Math.abs(Math.hypot(a[i+3],a[i+4],a[i+5])-1)<0.001,site.Name);
          }
        }
      }
    }
  }
});

test('ships and fire pass through the cooled corridors, but hit houses, tanks and the moving tram', () => {
  function check(site,from,to,solid,t=0) {
    const a=local(site,v(...from)), b=local(site,v(...to));
    assert.equal(laserHitAt(hull,t,...xyz(a),...xyz(b))<1,solid,site.Name);
    assert.equal(!!moveAt(hull,t,4,a,b,zero),solid,site.Name);
  }
  for (const time of [0,9,47]) {
    check(block,[0,0,-330],[0,0,330],false,time);
    check(ring,[0,370,0],[0,-370,0],false,time);
    check(bells,[-290,0,0],[290,0,0],false,time);
    check(bells,[0,0,-290],[0,0,290],false,time);
  }
  check(block,[0,91,-23],[0,91,23],true);
  check(block,[0,91,-23],[0,91,23],false,Math.PI/0.34);
  check(ring,[22,110,183],[22,0,183],true);
  check(bells,[105,0,0],[105,0,105],true);
  check(bells,[0,0,0],[0,-100,0],true);
});

test('Henkelmann stops at the actual pier and keeps the central lane open', () => {
  const ship=manifests[1].find(f=>f.Callsign.includes('Henkelmann'));
  const stop=local(block,bargeStop);
  let held=0;
  for (let i=0;i<ship.Lane.Period;i+=0.5) {
    const [a]=shipPose(ship,i), [b]=shipPose(ship,i+0.5);
    if (dist(a,stop)<0.01) held+=0.5;
    assert.equal(moveAt(hull,i,models[ship.Class].Radius,a,b,zero),undefined);
  }
  assert.ok(held>=11.5 && held<=12.5);
});

test('the shield protects the low settlement and the axial cold current changes with the furnace', () => {
  reset();
  const heat = p => rate(p,10,port,false);
  assert.ok(heat(bells.Position)<-20 && heat(local(bells,v(0,-120,0)))>5);
  assert.ok(heat(block.Position)<heat(local(block,v(0,0,270))));
  const wind = (p,t) => update(1,p,zero,t,0.1,0,0,false,false,false,false)[0].Carry.Y;
  assert.equal(wind(ring.Position,15),-16);
  assert.equal(wind(ring.Position,100),-48);
  assert.equal(wind(local(ring,v(0,0,104)),100),0);
  assert.equal(wind(ring.Position,175),-16);
  reset();
});

test('the two outlying settlements pay for entering the interior once, even across a reload', () => {
  for (const site of [ring,bells]) {
    restore([]);
    const place = find(1,site.Name);
    const visit = p => Array.from(survey(1,p,v(0,0,1),undefined,0.016))
      .filter(e=>e.cases()[e.tag]==='PlaceExamined' && e.fields[0].Key===place.Key);
    visit(port);
    assert.equal(stage(place),1);
    visit(local(site,v(0,0,430)));
    assert.equal(stage(place),2);
    assert.equal(visit(site.Position).length,1);
    assert.ok(place.Fee>0);
    restore(saved());
    assert.equal(stage(place),3);
    assert.equal(visit(site.Position).length,0);
  }
  restore([]);
});
