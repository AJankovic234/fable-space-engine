import test from 'node:test';
import assert from 'node:assert/strict';
import {
  Vec3, QuatModule_rotateVec3 as rotate, Mat4Module_create as matrix,
  Mat4Module_perspective as perspective, Mat4Module_lookAt as lookAt, Mat4Module_multiply as multiply
} from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors, Universe_evaluateDocking as docking } from '../../build/Universe/Shared/Universe.js';
import { forSector, pose } from '../../build/Universe/Shared/CivilStations.js';
import { forSector as hullFor, laserHitAt, moveAt } from '../../build/Universe/Shared/StationCollision.js';
import { HudModule_create as createHud, HudModule_drawSights as drawSights } from '../../build/UI/Hud/HUD.js';
import { inShippingLane } from '../../build/Universe/Shared/Traffic.js';
import {
  AsteroidFieldModule_create as fieldFor,
  AsteroidFieldModule_add as addRock,
  AsteroidFieldModule_clearDockingArea as clearWorks
} from '../../build/Engine/Physics/AsteroidField.js';

const locations = [[0,'Arkona'], [1,'Hephaistos'], [4,'Aesculap'], [7,'Orbital-Redux']];
const xyz = v => [v.X, v.Y, v.Z];
const sub = (a,b) => new Vec3(a.X-b.X, a.Y-b.Y, a.Z-b.Z);
function world(site, local) {
  const d = rotate(site.Rotation, new Vec3(...local)), p = site.Position;
  return new Vec3(p.X+d.X, p.Y+d.Y, p.Z+d.Z);
}

test('civil facilities leave the shipping lanes and port approach clear and have no docking trigger', () => {
  assert.deepEqual(sectors.flatMap((_,i) => forSector(i) ? [i] : []), locations.map(([i]) => i));
  for (const [i,name] of locations) {
    const site = forSector(i), port = sectors[i].Outpost;
    assert.ok(site.Name.includes(name));
    assert.equal(inShippingLane(i, site.Position, site.Radius+200), false, name);
    assert.ok(Math.hypot(...xyz(sub(site.Position,port.Position))) > port.ApproachRadius+site.Radius);
    const state = docking(port,site.Position,false);
    assert.equal(state.cases()[state.tag], 'TooFar');
    const field = fieldFor(2);
    for (const x of [0,site.Radius+30]) {
      addRock(field, ...xyz(world(site,[x,0,0])), 0,0,0,5,0,1,0,0,0,1,1,1,0);
    }
    clearWorks(i,false,field);
    assert.equal(field.Count,0,name);
  }
});

test('aiming from the port reveals the facility, role and docking status', () => {
  for (const [i,name] of locations) {
    const site = forSector(i), eye = sectors[i].Outpost.Position;
    const view = matrix(), proj = matrix(), vp = matrix();
    lookAt(view,eye,site.Position,new Vec3(0,1,0));
    perspective(proj,1,16/9,1,12000);
    multiply(vp,proj,view);
    const hud = createHud({getContext:()=>({})});
    hud.Width = 1280;
    hud.Height = 720;
    drawSights(hud,vp,i,eye);
    const marker = hud.Markers.find(m => m.Title.includes(name));
    assert.ok(marker && !marker.Quiet && marker.Detail.includes(site.Role),name);
    assert.match(marker.Detail,/Kein Andocken/);
  }
});

test('all instanced station meshes have valid indices, normals and conservative visibility bounds', () => {
  for (const [i,name] of locations) {
    const site = forSector(i);
    let farthest = 0;
    for (const part of site.Parts) {
      const {Vertices: data, Indices: indices} = part.Mesh();
      assert.ok(data.length > 0 && data.length % 10 === 0 && data.length/10 < 65536, name);
      assert.ok(indices.length > 0 && indices.length % 3 === 0 && indices.every(j => j < data.length/10));
      assert.ok(data.every(Number.isFinite));
      for (let j=0; j<data.length; j+=10) {
        assert.ok(Math.abs(Math.hypot(data[j+3],data[j+4],data[j+5])-1) < 0.001,name);
      }
      for (const copy of part.Copies) {
        for (const time of part.Motion.tag === 0 ? [0] : [0,10,30]) {
          const [p,q] = pose(site,copy,part.Motion,time);
          const base = sub(p,site.Position);
          for (let j=0; j<data.length; j+=10) {
            const v = rotate(q,new Vec3(data[j],data[j+1],data[j+2]));
            farthest = Math.max(farthest,Math.hypot(base.X+v.X,base.Y+v.Y,base.Z+v.Z));
          }
        }
      }
    }
    assert.ok(farthest > 350 && farthest < site.Radius,name);
  }
});

function probe(i, from, to, blocked, time=0) {
  const site = forSector(i), hull = hullFor(i);
  const a = world(site,from), b = world(site,to);
  const hit = laserHitAt(hull,time,...xyz(a),...xyz(b));
  const result = moveAt(hull,time,3,a,b,sub(b,a));
  const label = site.Name+' '+from+' → '+to+' @ '+time;
  assert.ok(blocked ? hit > 0 && hit < 1 : hit === 2,label);
  assert.equal(!!result,blocked,label);
}

test('real openings for ships and fire between rings, in empty SAR bays and along the full repair lane', () => {
  probe(0,[-310,0,0],[-195,0,0],false);
  probe(0,[-195,0,0],[-140,0,0],true);
  probe(1,[0,0,-450],[0,0,0],true);
  probe(4,[140,100,-140],[140,-100,-140],false);
  probe(4,[0,100,-258],[0,-100,-258],true);
  probe(7,[0,0,-380],[0,0,380],false);
  probe(7,[211,0,-380],[211,0,380],true);
});

test('both crane booms follow the rendered sweep and clear their previous positions', () => {
  const t = Math.PI / (2*0.16);
  for (const sign of [-1,1]) {
    const tip = (angle,blocked,time) => {
      const x = sign*(370+106*Math.sin(angle)), z = sign*106*Math.cos(angle);
      probe(1,[x,110,z],[x,55,z],blocked,time);
    };
    tip(0,true,0);
    tip(0,false,t);
    tip(0.49,true,t);
    tip(0.49,false,0);
  }
});
