import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3, QuatModule_rotateVec3 as rotate } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import { district, seepark, inSector, worldPoint, busStop, taxiStop } from '../../build/Universe/Shared/Habitats.js';
import { pose } from '../../build/Universe/Shared/CivilStations.js';
import { forSector, laserHit, move } from '../../build/Universe/Shared/StationCollision.js';
import { models, manifests, shipPose, push, capacity, gearCapacity, holdings } from '../../build/Universe/Shared/Traffic.js';
import { taxiDoor, sozialraupeDoor } from '../../build/Universe/Shared/NeighbourhoodMeshes.js';

const v = (x,y,z) => new Vec3(x,y,z);
const xyz = p => [p.X,p.Y,p.Z];
const add = (a,b) => v(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
const dist = (a,b) => Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const rides = manifests[0].filter(f => f.Class >= 61);

test('residential districts and their local bus and taxi services match each sector', () => {
  for (const [i,sector] of sectors.entries()) {
    const local = sector.Id === 'outer-belt';
    assert.equal(inSector(i).includes(district),local);
    assert.equal(inSector(i).includes(seepark),local);
    const expectedCommuters =
      sector.Id === 'outer-belt' ? [61,61,62,61]
      : sector.Id === 'frontier-drift' ? [62,61]
      : sector.Id === 'kepler-yard' ? [62,61,61]
      : sector.Id === 'aether-relay' ? [62]
      : sector.Id === 'wracksaum' ? [62]
      : [];
    assert.deepEqual(manifests[i].filter(f => f.Class >= 61).map(f => f.Class), expectedCommuters);
  }
  assert.equal(district.Parts.filter(p => p.Glazed).reduce((n,p) => n+p.Copies.length,0),5);
  assert.equal(seepark.Parts.filter(p => p.Glazed).reduce((n,p) => n+p.Copies.length,0),1);
  assert.ok(dist(district.Position,seepark.Position)>district.Radius+seepark.Radius);
  assert.ok(dist(seepark.Position,sectors[0].Outpost.Position)>seepark.Radius+sectors[0].Outpost.ApproachRadius);
  for (const flight of rides) {
    const m = models[flight.Class];
    assert.ok(!m.Aether && !m.Corsair && !m.Stealth && !m.FleetRole);
    assert.ok(flight.Callsign && flight.Duty.includes('Kestrel'));
  }
});

test('roofs and plants fit their draw bounds, domes stop ships and fire while the courtyard stays open', () => {
  for (const site of [district, seepark]) for (const part of site.Parts) {
    const {Vertices:a,Indices:idx} = part.Mesh();
    assert.ok(a.length > 0 && a.length/10 < 65536 && a.every(Number.isFinite));
    assert.ok(idx.length > 0 && idx.every(i => i<a.length/10));
    for (const copy of part.Copies) {
      const [p,q] = pose(site,copy,part.Motion,0);
      for (let j=0;j<a.length;j+=10) {
        const pos = add(p,rotate(q,v(a[j],a[j+1],a[j+2])));
        assert.ok(dist(pos,site.Position) < site.Radius);
        assert.ok(Math.abs(Math.hypot(a[j+3],a[j+4],a[j+5])-1) < 0.001);
      }
    }
  }
  const h = forSector(0);
  for (const [x,z,solid] of [[0,56,true],[63,-21,true],[101,-21,true],[-82,-14.7,true],[-82,-42,true],[33,14,false]]) {
    const a=worldPoint(v(x,47,z)), b=worldPoint(v(x,-42,z));
    assert.equal(laserHit(h,...xyz(a),...xyz(b))<1,solid);
    assert.equal(!!move(h,3,a,b,v(0,0,0)),solid);
  }
});

test('Seepark stops flight at the dome and the apartments, leaving room below the keel', () => {
  const place = (x,y,z) => add(seepark.Position,rotate(seepark.Rotation,v(x,y,z)));
  const h=forSector(0);
  for (const [a,b,solid] of [
    [place(0,43,0),place(0,12,0),true],
    [place(0,22,60),place(0,22,34),true],
    [place(-55,-31,0),place(55,-31,0),false]
  ]) {
    assert.equal(laserHit(h,...xyz(a),...xyz(b))<1,solid);
    assert.equal(!!move(h,3,a,b,v(0,0,0)),solid);
  }
});

test('passenger services wait at both stops and taxi paths stay separated through the full cycle', () => {
  for (const f of rides) {
    const lane = f.Lane;
    assert.equal(lane.Stops.filter(s => s>0).length,2);
    assert.ok(dist(lane.Points[6],sectors[0].Outpost.Position)<140);
    for(const i of [0,6]) {
      const start = (i===0 ? 0 : lane.Ends[i-1])-lane.Offset+lane.Period;
      const end = start+lane.Stops[i];
      const parked = shipPose(f,start+0.25);
      assert.deepEqual(parked,shipPose(f,end-0.25));
      assert.ok(dist(parked[0],lane.Points[i]) < 0.001);
      assert.ok(dist(parked[0],shipPose(f,end+1)[0]) > 1);
    }
  }
  const [a,b,bus,falter]=rides;
  assert.ok(falter.Duty.includes('Seepark'));
  assert.ok(dist(falter.Lane.Points[0],seepark.Position)<seepark.Radius);
  const path = f => Array.from({length:500},(_,j) => shipPose(f,j*f.Lane.Period/500)[0]);
  const taxiPath=path(a), other=path(b), busPath=path(bus);
  const lakePath=path(falter);
  for (const [i,p] of taxiPath.entries()) {
    assert.ok(dist(p,other[i])>2*models[61].Radius);
    assert.ok(busPath.every(q => dist(p,q)>models[61].Radius+models[62].Radius));
    assert.ok(lakePath.every(q => dist(p,q)>2*models[61].Radius && dist(busPath[i],q)>models[61].Radius+models[62].Radius));
  }
});

test('all three passenger bridges meet the doors at rest and retract before departure', () => {
  const batch = Capacity => ({Capacity,Count:0,Data:new Float32Array(Capacity*20)});
  const fleet = { Hulls:models.map(()=>batch(capacity)), Gear:Array.from(gearCapacity,batch), Contacts:Array(capacity),
    Bridge:batch(3), Optic:batch(1), Scan:batch(1), Holds:holdings() };
  function render(t) {
    push(fleet,0,23,t,district.Position,district.Position,()=>{},()=>{});
    return fleet.Bridge.Count;
  }
  assert.equal(render(3),3);
  for (const [i,id,stop,door] of [[0,61,worldPoint(taxiStop),taxiDoor],[1,62,worldPoint(busStop),sozialraupeDoor],
                                 [2,61,rides[3].Lane.Points[0],taxiDoor]]) {
    const ride=fleet.Contacts.find(c=>c?.Class===id && dist(c.Position,stop)<0.01);
    assert.equal(ride.Thrust,0);
    const m=fleet.Bridge.Data.subarray(i*20);
    const end=v(m[12]+m[8],m[13]+m[9],m[14]+m[10]);
    assert.ok(dist(end,add(ride.Position,rotate(ride.Rotation,door)))<0.001);
  }
  assert.equal(render(6.5),1);
  assert.equal(render(13),0);
  assert.ok(fleet.Contacts.filter(c=>c?.Class>=61).every(c=>c.Thrust>0));
});
