import test from 'node:test';
import assert from 'node:assert/strict';
import { models, manifests, shipPose, inShippingLane, capacity, driveCapacity, lampCapacity, isFta, isNox, isStealth } from '../../build/Universe/Shared/Traffic.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import { forSector, move } from '../../build/Universe/Shared/StationCollision.js';
import { CapitalFlight_position as cruiser, CapitalFlight_plates as armour } from '../../build/Game/Flight/CapitalFlight.js';
import { Vec3, Quat, QuatModule_forward as forward } from '../../build/Engine/Math/Math3D.js';
import { gearCapacity, gearMeshes, pushEquipment } from '../../build/Universe/Shared/Traffic.js';
import { sites, roles, actor, clock, phase, period, bridgeExtension, linerScale, transmission } from '../../build/Universe/Shared/Seizure.js';

const distance = (a, b) => Math.hypot(a.X-b.X, a.Y-b.Y, a.Z-b.Z);
const meshes = models.map(m => m.Mesh());
const hullRadii = meshes.map(({Vertices: v}) => {
  let radius = 0;
  for (let i=0; i<v.length; i+=10) radius = Math.max(radius, Math.hypot(v[i],v[i+1],v[i+2]));
  return radius;
});

test('traffic models have lit geometry, with lamps and exhausts on the modelled hull', () => {
  for (const [i,model] of models.entries()) {
    assert.ok(hullRadii[i] <= model.Radius && hullRadii[i]+1 > model.Radius, model.Name);
    const {Vertices: v, Indices: indices} = meshes[i];
    assert.ok(indices instanceof Uint16Array && indices.every(i => i < v.length/10));
    assert.ok(v.every(Number.isFinite));
    let emissive = 0;
    for (let i=0; i<v.length; i+=10) {
      assert.ok(Math.abs(Math.hypot(v[i+3], v[i+4], v[i+5])-1) < 0.0001, model.Name);
      if (v[i+9] > 0) emissive++;
    }
    assert.ok(emissive > 0);
    function nearest(point) {
      let gap = Infinity;
      for (let i=0; i<v.length; i+=10)
        gap = Math.min(gap, Math.hypot(v[i]-point.X,v[i+1]-point.Y,v[i+2]-point.Z));
      return gap;
    }
    assert.equal(model.Lamps.length, 2);
    assert.ok(model.Lamps[0].X < 0 && model.Lamps[1].X > 0);
    for (const lamp of model.Lamps) assert.ok(nearest(lamp) < 1, model.Name);
    for (const [socket,radius] of model.Drives)
      assert.ok(socket.Z > 0 && nearest(socket) <= radius + 0.05, model.Name);
  }
});

function extent(v, axis) {
  let lo = Infinity, hi = -Infinity;
  for (let i=axis; i<v.length; i+=10) {
    lo = Math.min(lo,v[i]);
    hi = Math.max(hi,v[i]);
  }
  return hi-lo;
}

test('civil industry ships are civilian, sized against the FTA conversions and spread across the sectors', () => {
  const lengths = { Hephaistos:260, Vulcanus:300, Bergmesser:170, 'Titan-Gas':200, 'Scrav-8':132,
                    Fabrica:146, Kraken:84, 'Mantis-IV':7 };
  const industry = models.flatMap((m,i) => i >= 45 && i <= 52 ? [[m.Name.match(/»(.+)«/)[1], i]] : []);
  assert.deepEqual(industry.map(([name]) => name), Object.keys(lengths));
  const length = name => extent(meshes[models.findIndex(m => m.Name.includes('»'+name+'«'))].Vertices, 2);
  for (const [name, i] of industry) {
    const m = models[i];
    assert.ok(!m.Aether && !m.Corsair && !m.Stealth && m.FleetRole === '' && !isFta(m), name);
    assert.equal(Math.round(length(name)), lengths[name], name);
    assert.ok(meshes[i].Vertices.length/10 < 65535, name);
  }
  // The refinery stays below the FTA flagship, the ore freighter below the converted Palladium,
  // the pusher tug below the converted Iridium; the maintenance drone sits between Tantal and Beryllium.
  assert.ok(length('Vulcanus') < length('Osmium') && length('Hephaistos') < length('Palladium'));
  assert.ok(length('Kraken') < length('Iridium') && length('Kraken') > length('Rhodium'));
  assert.ok(length('Mantis-IV') > length('Tantal') && length('Mantis-IV') < length('Beryllium'));
  // Not every class in every sector, but each one somewhere, always with a name and a job.
  const seen = new Set();
  for (const flights of manifests) {
    const local = flights.filter(f => f.Class >= 45 && f.Class <= 52);
    assert.ok(local.length <= 3);
    for (const f of local) {
      seen.add(f.Class);
      assert.ok(f.Callsign && f.Duty.startsWith(models[f.Class].Name.match(/»(.+)«/)[1]), f.Callsign);
    }
  }
  assert.equal(seen.size, industry.length);
  assert.ok(manifests.some(flights => !flights.some(f => f.Class === 46)), 'the refinery is not everywhere');
});

test('civic rescue, medical, utility and inspection ships follow fleet scale and stay civilian', () => {
  const lengths = { Aesculap:218, 'Orbital-San':192, Justitia:138, Arkona:112,
                    Aquapura:96, Nothelfer:46, 'Ignis-IV':38, 'Rescue-3':6 };
  const civic = models.flatMap((m,i) => i >= 53 && i <= 60 ? [[m.Name.match(/»(.+)«/)[1], i]] : []);
  assert.deepEqual(civic.map(([name]) => name), Object.keys(lengths));
  const length = name => extent(meshes[models.findIndex(m => m.Name.includes('»'+name+'«'))].Vertices, 2);
  for (const [name, i] of civic) {
    const m = models[i];
    assert.ok(!m.Aether && !m.Corsair && !m.Stealth && m.FleetRole === '' && !isFta(m), name);
    assert.equal(Math.round(length(name)), lengths[name], name);
    assert.ok(meshes[i].Vertices.length/10 < 65535, name);
  }
  assert.ok(length('Aesculap') < length('Cougar') && length('Aesculap') > length('Wolfram'));
  assert.ok(length('Orbital-San') < length('Titan-Gas') && length('Justitia') > length('Iridium'));
  assert.ok(length('Arkona') > length('Gepard') && length('Aquapura') > length('Kraken'));
  assert.ok(length('Nothelfer') > length('Serval') && length('Ignis-IV') < length('Serval'));
  assert.ok(length('Rescue-3') > length('Caracal') && length('Rescue-3') < length('Mantis-IV'));
  const seen = new Set();
  for (const flights of manifests) {
    const local = flights.filter(f => f.Class >= 53 && f.Class <= 60);
    assert.ok(local.length <= 3);
    for (const f of local) {
      seen.add(f.Class);
      assert.ok(f.Callsign && f.Duty.startsWith(models[f.Class].Name.match(/»(.+)«/)[1]), f.Callsign);
    }
  }
  assert.equal(seen.size, civic.length);
  assert.ok(manifests.some(flights => !flights.some(f => f.Class === 53)), 'the hospital ship is not everywhere');
});

function equipmentFrame(name, time) {
  const Class = models.findIndex(m => m.Name.includes('»'+name+'«'));
  const Gear = Array.from(gearCapacity, Capacity => ({ Capacity, Count:0, Data:new Float32Array(Capacity*20) }));
  const signals = [];
  const ship = { Class, Position:new Vec3(0,0,0), Rotation:new Quat(0,0,0,1), Scale:1 };
  pushEquipment({ Gear }, ship, time, (_p,_q,point,size,r,g,b) => signals.push({point,size,r,g,b}));
  const parts = Gear.flatMap(({Count,Data},head) =>
    Array.from({length:Count}, (_,i) => ({head, matrix:Data.slice(i*20,i*20+16)})));
  return { parts, signals, radius:models[Class].Radius };
}

test('industrial and civic machinery turns around fixed bearings inside the traffic clearance envelope', () => {
  const tools = gearMeshes.map(make => make().Vertices);
  for (const [name,n] of Object.entries({Bergmesser:2, 'Scrav-8':1, Fabrica:1, Kraken:2,
                                        Aesculap:1, 'Orbital-San':2, Justitia:1, Arkona:2,
                                        Nothelfer:1, 'Ignis-IV':1, 'Rescue-3':1})) {
    const {parts,radius} = equipmentFrame(name,0);
    assert.equal(parts.length,n,name);
    const later = equipmentFrame(name,1).parts;
    for (const [i,{head,matrix}] of parts.entries()) {
      const m = later[i].matrix;
      assert.deepEqual(m.slice(12,15),matrix.slice(12,15),name);
      assert.notDeepEqual(m.slice(0,12),matrix.slice(0,12),name);
      // The pivot plus the furthest rotating vertex bounds every intermediate angle.
      const v = tools[head];
      let reach = 0;
      for (let j=0; j<v.length; j+=10) reach = Math.max(reach,Math.hypot(v[j],v[j+1],v[j+2]));
      assert.ok(Math.hypot(m[12],m[13],m[14])+reach*Math.hypot(m[0],m[1],m[2]) < radius,name);
    }
    if (name==='Orbital-San' || name==='Bergmesser') {
      // The opposing faces of both rollers feed material aft (+Z).
      for (const {matrix:m} of later) assert.ok(m[13]*m[6] < 0);
    }
  }
});

test('emergency bars alternate port and starboard, water treatment follows the filter bank', () => {
  for (const name of ['Aesculap','Arkona','Nothelfer','Ignis-IV','Rescue-3']) {
    const [red] = equipmentFrame(name,0.04).signals;
    const [blue] = equipmentFrame(name,0.64).signals;
    assert.ok(red.point.X<0 && red.r>red.b && blue.point.X>0 && blue.b>blue.r,name);
    assert.equal(equipmentFrame(name,0.4).signals.length,0,name);
  }
  const light = t => equipmentFrame('Aquapura',t).signals[0].point.Z;
  assert.ok(light(0) < light(0.5));
  assert.equal(light(0),light(2));
  assert.equal(equipmentFrame('Justitia',0.04).signals.length,0);
});

test('Hephaistos moves its gantry between the end stops, clear of the cargo', () => {
  const mesh = gearMeshes[equipmentFrame('Hephaistos',0).parts[0].head]().Vertices;
  let minZ = Infinity, maxZ = -Infinity;
  for (let t=0; t<70; t+=0.5) {
    const {parts} = equipmentFrame('Hephaistos',t);
    assert.equal(parts.length,1);
    const m = parts[0].matrix;
    minZ = Math.min(minZ,m[14]);
    maxZ = Math.max(maxZ,m[14]);
    for (let i=0; i<mesh.length; i+=10) {
      const z = mesh[i+2]+m[14];
      assert.ok(z > -93 && z < 53);
      if (Math.abs(mesh[i]) < 13.5) assert.ok(mesh[i+1] > 14.6);
    }
  }
  assert.ok(minZ < -80 && maxZ > 40);
});

test('refinery, gas transfer, welding and probe signals follow the sector clock', () => {
  const lights = (name,time) => equipmentFrame(name,time).signals;
  const furnaces = lights('Vulcanus',0);
  assert.equal(furnaces.length,2);
  assert.ok(furnaces[0].point.X*furnaces[1].point.X < 0);
  assert.notEqual(furnaces[0].size,lights('Vulcanus',1)[0].size);
  assert.ok(lights('Titan-Gas',0)[0].point.Z < lights('Titan-Gas',0.5)[0].point.Z);
  assert.equal(lights('Fabrica',1).length,0);
  assert.notDeepEqual(lights('Fabrica',0)[0].point,lights('Fabrica',1.25)[0].point);
  assert.notEqual(lights('Mantis-IV',0)[0].size,lights('Mantis-IV',0.5)[0].size);
});

test('FTA lengths match the recognition chart and the Osmium keel stays above the engine pods', () => {
  const fleet = new Map(models.flatMap((m,i) =>
    isFta(m) ? [[m.Name.match(/»(.+)«/)[1],meshes[i].Vertices]] : []));
  const lengths = { Palladium:287, Osmium:310, Wolfram:197, Iridium:135,
                    Rhodium:46, Niob:15, Beryllium:12, Tantal:4 };
  for (const [name, length] of Object.entries(lengths))
    assert.equal(Math.round(extent(fleet.get(name),2)),length,name);

  // The retired solar wings projected 20 m below the lowest engine housing.
  const hull = fleet.get('Osmium');
  let keel = Infinity, pods = Infinity;
  for (let i=0; i<hull.length; i+=10) {
    if (hull[i+2] < 90) keel = Math.min(keel,hull[i+1]);
    else pods = Math.min(pods,hull[i+1]);
  }
  assert.ok(keel > pods, 'an appendage extends below the engines');
});

test('AETHER lengths in metres match the recognition chart and all six Jaguar bays clear a Margay', () => {
  const fleet = new Map(models.flatMap((m,i) =>
    m.Aether && m.FleetRole ? [[m.Name.match(/»(.+)«/)[1],meshes[i].Vertices]] : []));
  const lengths = { Smilodon:636, Jaguar:465, Panther:310, Cougar:222, Luchs:148,
                    Gepard:90, Serval:44, Margay:16, Ocelot:12, Caracal:5 };
  for (const [name, length] of Object.entries(lengths))
    assert.equal(Math.round(extent(fleet.get(name),2)),length,name);

  // Sweep a fighter-sized box outwards from just behind the lip. Each triangle
  // must be entirely outside it along at least one of the three axes.
  const carrier = fleet.get('Jaguar'), fighter = fleet.get('Margay');
  // The reserve fighters occupy the raised aprons, outboard of the central runway.
  const interceptor = fleet.get('Ocelot');
  for (const side of [-1,1]) {
    const apron = [];
    for (let i=0; i<carrier.length; i+=10) {
      const x = carrier[i]*side, y = carrier[i+1], z = carrier[i+2];
      // The deck surface is at 14.95 m. Exclude both painted edge rails.
      if (x>23 && x<33 && z>-66 && z<-48 && y>14.95) apron.push(...carrier.subarray(i,i+10));
    }
    for (const axis of [0,1,2])
      assert.ok(Math.abs(extent(apron,axis)-extent(interceptor,axis))<0.01,'reserve Ocelot scale');
  }
  const width = extent(fighter,0)/2+1, height = extent(fighter,1)/2+1;
  const back = 62-extent(fighter,2)-2;
  for (const side of [-1,1]) for (const z of [-38,0,38]) {
    for (let i=0; i<carrier.length; i+=30) {
      if (Math.max(carrier[i]*side,carrier[i+10]*side,carrier[i+20]*side) < back) continue;
      const y0=carrier[i+1], y1=carrier[i+11], y2=carrier[i+21];
      if (Math.max(y0,y1,y2) < -height || Math.min(y0,y1,y2) > height) continue;
      const z0=carrier[i+2], z1=carrier[i+12], z2=carrier[i+22];
      assert.ok(Math.max(z0,z1,z2) < z-width || Math.min(z0,z1,z2) > z+width,
        `blocked launch bay at side ${side}, z=${z}`);
    }
  }
});

test('Nox lengths in metres match the class scale relation and Libelle deck & bays fit 1:1 fighters', () => {
  const nox = new Map(models.flatMap((m,i) =>
    isNox(m) ? [[m.Name.match(/»(.+)«/)[1], meshes[i].Vertices]] : []));
  const lengths = { Mantis:210, Libelle:172, Heuschrecke:126, Bremse:42, Skarabäus:34,
                    Hornisse:13, Wespe:12, Zikade:11, Moskito:9, Termite:5, Mücke:4 };
  for (const [name, length] of Object.entries(lengths))
    assert.equal(Math.round(extent(nox.get(name),2)), length, name);

  const carrier = nox.get('Libelle'), wespe = nox.get('Wespe'), moskito = nox.get('Moskito');
  const filterApron = (x0, x1, z0, z1) => {
    const out = [];
    for (let i=0; i<carrier.length; i+=10) {
      const x = carrier[i], y = carrier[i+1], z = carrier[i+2];
      if (x>x0 && x<x1 && z>z0 && z<z1 && y>7.96) out.push(...carrier.subarray(i,i+10));
    }
    return out;
  };
  const wespeApron = filterApron(-8.5, 2.5, -31, -17);
  const moskitoApron = filterApron(-2.0, 6.2, 12.5, 23.5);
  // Both reserve craft sit just above the 7.95 m repair deck, even when
  // details on the underside of the corresponding free-flying mesh change.
  for (const fighter of [wespeApron, moskitoApron]) {
    let belly = Infinity;
    for (let i=1; i<fighter.length; i+=10) belly = Math.min(belly,fighter[i]);
    assert.ok(belly - 7.95 < 0.05, 'reserve fighter floats above the Libelle deck');
  }
  for (const axis of [0,1,2]) {
    assert.ok(Math.abs(extent(wespeApron,axis) - extent(wespe,axis)) < 0.01, 'reserve Wespe scale');
    assert.ok(Math.abs(extent(moskitoApron,axis) - extent(moskito,axis)) < 0.01, 'reserve Moskito scale');
  }
  const width = extent(wespe,0)/2 + 1, height = extent(wespe,1)/2 + 1;
  const back = 29.5 - extent(wespe,2) - 2;
  for (const z of [-46, -18, 10, 38]) {
    for (let i=0; i<carrier.length; i+=30) {
      if (Math.max(-carrier[i], -carrier[i+10], -carrier[i+20]) < back) continue;
      const y0=carrier[i+1], y1=carrier[i+11], y2=carrier[i+21];
      if (Math.max(y0,y1,y2) < -height || Math.min(y0,y1,y2) > height) continue;
      const z0=carrier[i+2], z1=carrier[i+12], z2=carrier[i+22];
      assert.ok(Math.max(z0,z1,z2) < z-width || Math.min(z0,z1,z2) > z+width,
        `blocked Libelle launch bay at z=${z}`);
    }
  }
});

test('Unknowns stealth fleet lengths match class scale relation and fit Uint16 vertex budget', () => {
  const stealth = new Map(models.flatMap((m,i) =>
    isStealth(m) ? [[m.Name.match(/»(.+)«/)[1], meshes[i].Vertices]] : []));
  assert.equal(stealth.size, 10);
  const lengths = { Phantom:340, Mirage:220, Spectre:190, Nightshade:128, Revenant:96,
                    Void:46, Wraith:16, Ghost:14, Eclipse:12, Nexus:5 };
  for (const [name, length] of Object.entries(lengths)) {
    const v = stealth.get(name);
    assert.ok(v, name);
    assert.equal(Math.round(extent(v,2)), length, name);
    assert.ok(v.length / 10 < 65535, `${name} exceeds Uint16 vertex budget`);
  }
});

test('Mirage carries a full-size Eclipse at port and has two clear launch paths', () => {
  const mesh = name => meshes[models.findIndex(m => isStealth(m) && m.Name.includes('»'+name+'«'))];
  const carrier = mesh('Mirage').Vertices, fighter = mesh('Eclipse');
  const width = extent(fighter.Vertices,0)/2 + 0.4;
  const floor = 14.56, ceiling = floor + extent(fighter.Vertices,1) + 0.55;
  const back = -47.5 + extent(fighter.Vertices,2)/2 + 0.75;
  const parked = [];
  for (const x of [-17.5,17.5]) {
    for (let i=0; i<carrier.length; i+=30) {
      const a = i, b = i+10, c = i+20;
      if (Math.min(carrier[a+2],carrier[b+2],carrier[c+2]) > back ||
          Math.max(carrier[a],carrier[b],carrier[c]) < x-width ||
          Math.min(carrier[a],carrier[b],carrier[c]) > x+width ||
          Math.max(carrier[a+1],carrier[b+1],carrier[c+1]) < floor-0.005 ||
          Math.min(carrier[a+1],carrier[b+1],carrier[c+1]) > ceiling) continue;
      assert.ok(x<0, 'starboard launch path obstructed');
      parked.push(...carrier.subarray(i,i+30));
    }
  }
  assert.equal(parked.length, fighter.Indices.length*10);
  for (const axis of [0,1,2])
    assert.ok(Math.abs(extent(parked,axis)-extent(fighter.Vertices,axis)) < 0.001);
});

test('sector services fit their draw and exhaust batches and the Bastion retains an escort on each wing', () => {
  const classes = new Set();
  for (const flights of manifests) {
    const drives = flights.reduce((sum, f) => sum + models[f.Class].Drives.length, 0);
    assert.ok(flights.length <= capacity && drives <= driveCapacity && drives+2*flights.length <= lampCapacity);
    for (const flight of flights) classes.add(flight.Class);
  }
  // Doppel-A uses a single intersector duty roster; the remaining classes fly local timetables.
  assert.deepEqual([...classes].sort((a,b) => a-b), models.map((_,i) => i).filter(i => i !== 5));
  assert.equal(models[5].Name, 'D/AA · Doppel-A');
  const bastion = manifests[sectors.findIndex(s => s.Id === 'morgenlicht-bastion')];
  const [lead, port, starboard] = bastion.filter(f => models[f.Class].Aether);
  assert.ok(port.WingOffset.X < 0 && starboard.WingOffset.X > 0);
  for (let i=0; i<=72; i++) {
    const clock = lead.Lane.Period*i/72;
    const [p, q] = shipPose(lead, clock);
    for (const wing of [port, starboard]) {
      const [w,r] = shipPose(wing, clock);
      assert.deepEqual(r,q);
      assert.ok(Math.abs(distance(w,p) - Math.hypot(wing.WingOffset.X,wing.WingOffset.Y,wing.WingOffset.Z)) < 1e-6);
      assert.ok(distance(w,p) > hullRadii[lead.Class]+hullRadii[wing.Class]);
    }
  }
});

test('all ten AETHER, eight FTA, eleven Nox and ten Unknowns stealth designs fly with their assigned squadron and maintain hull separation', () => {
  const groups = {
    'outer-belt': ['Serval', 'Ocelot', 'Ocelot'],
    'slag-refinery': ['Panther', 'Luchs', 'Luchs'],
    'kepler-yard': ['Jaguar', 'Margay', 'Ocelot', 'Caracal', 'Caracal', 'Margay', 'Ocelot', 'Caracal', 'Caracal'],
    'aether-relay': ['Gepard', 'Caracal', 'Caracal', 'Serval'],
    'morgenlicht-bastion': ['Smilodon', 'Panther', 'Cougar', 'Margay', 'Margay'],
    'nordermuend': ['Smilodon', 'Jaguar', 'Panther', 'Cougar', 'Luchs', 'Gepard', 'Ocelot', 'Ocelot'],
  };
  const alliance = {
    'frontier-drift': ['Osmium','Iridium','Rhodium','Niob','Niob'],
    'kaltstrom': ['Wolfram','Iridium','Tantal','Tantal'],
    'wracksaum': ['Palladium','Niob','Beryllium','Tantal','Niob','Beryllium','Tantal'],
    'schleierpass': ['Rhodium','Beryllium','Beryllium','Tantal'],
  };
  const corsairs = {
    'frontier-drift': ['Heuschrecke','Bremse','Skarabäus','Zikade','Zikade','Termite','Mücke','Mücke'],
    'wracksaum': ['Libelle','Wespe','Moskito','Termite','Mücke','Wespe','Moskito','Termite','Mücke'],
    'schleierpass': ['Mantis','Heuschrecke','Bremse','Skarabäus','Hornisse','Hornisse'],
  };
  const shadows = {
    'kaltstrom': ['Phantom','Spectre','Nightshade','Wraith','Wraith','Ghost','Ghost'],
    'aether-relay': ['Mirage','Revenant','Void','Eclipse','Eclipse','Nexus','Nexus'],
    'schleierpass': ['Spectre','Nightshade','Revenant','Void','Wraith','Eclipse','Ghost','Nexus','Nexus'],
  };
  const designs = new Set(), conversions = new Set(), raiders = new Set(), stealthShips = new Set();
  for (const [s, flights] of manifests.entries()) {
    const id = sectors[s].Id;
    const checks = [
      ['AETHER ', f => models[f.Class].Aether && models[f.Class].FleetRole, groups[id] ?? [], designs],
      ['FTA ', f => isFta(models[f.Class]), alliance[id] ?? [], conversions],
      ['NOX ', f => isNox(models[f.Class]), corsairs[id] ?? [], raiders],
      ['TARN ', f => isStealth(models[f.Class]), shadows[id] ?? [], stealthShips],
    ];
    for (const [prefix, pred, expected, bucket] of checks) {
      const wing = flights.filter(pred);
      assert.deepEqual(wing.map(f => models[f.Class].Name.match(/»(.+)«/)[1]), expected, `${id} ${prefix}`);
      for (const [i,f] of wing.entries()) {
        const m = models[f.Class];
        assert.ok(f.Callsign.startsWith(prefix), f.Callsign);
        assert.ok(m.FleetRole === f.Duty && m.Drives.length <= 8, m.Name);
        bucket.add(m.Mesh);
        assert.equal(f.Lane, wing[0].Lane);
        for (const other of wing.slice(0,i))
          assert.ok(distance(f.WingOffset, other.WingOffset) > m.Radius + models[other.Class].Radius, m.Name);
      }
    }
  }
  assert.equal(designs.size, 10);
  assert.equal(conversions.size, 8);
  assert.equal(raiders.size, 11);
  assert.equal(stealthShips.size, 10);
  assert.equal(new Set([...designs,...conversions,...raiders,...stealthShips]).size, 39);
});

test('AETHER, FTA and Nox wings move forward in turns and clear independent traffic at any sampled phase', () => {
  for (const flights of manifests) {
    const sample = f => Array.from({length:240}, (_,i) => shipPose(f,f.Lane.Period*i/240));
    const sampled = flights.map(f => [f, sample(f)]);
    for (const [ship, path] of sampled.filter(([f]) => models[f.Class].FleetRole)) {
      for (const [i,[p,q]] of path.entries()) {
        const [next] = path[(i+1)%path.length], axis = forward(q);
        assert.ok((next.X-p.X)*axis.X+(next.Y-p.Y)*axis.Y+(next.Z-p.Z)*axis.Z > 0,ship.Callsign);
        for (const [other,route] of sampled) {
          if (other.Lane === ship.Lane) continue;
          const gap = models[ship.Class].Radius + models[other.Class].Radius;
          assert.ok(route.every(([r]) => distance(p,r) > gap),`${ship.Callsign} / ${other.Callsign}`);
        }
      }
    }
  }
});

test('new flight paths loop clear of ports, gate apertures, wrecks and the Helios blockade cruiser', () => {
  for (const [s,flights] of manifests.entries()) {
    const hull = forSector(s), sector = sectors[s];
    assert.equal(inShippingLane(s,new Vec3(0,5000,0),90),false);
    for (const flight of flights.filter(f => f.Class !== 0)) {
      const radius = hullRadii[flight.Class], name = sector.Name+' / '+models[flight.Class].Name;
      const [initial] = shipPose(flight,0);
      let prev = initial;
      for (let i=1; i<=240; i++) {
        const [p] = shipPose(flight,flight.Lane.Period*i/240);
        const edge = new Vec3(p.X+radius+5,p.Y,p.Z);
        assert.ok(inShippingLane(s,edge,5),name);
        assert.equal(move(hull,radius,prev,p,new Vec3(0,0,-1)),undefined,name);
        for (const gate of sector.Gates) assert.ok(distance(p,gate.Position) > gate.TriggerRadius+radius,name);
        if (p.Z >= sector.Outpost.Position.Z)
          assert.ok(Math.hypot(p.X-sector.Outpost.Position.X,p.Y-sector.Outpost.Position.Y) > radius+35,name);
        if (sector.Id === 'slag-refinery') {
          for (const [c,h] of armour) {
            const gap = axis => Math.max(0, Math.abs(p[axis]-cruiser[axis]-c[axis])-h[axis]);
            assert.ok(Math.hypot(gap('X'),gap('Y'),gap('Z')) > radius,name);
          }
        }
        prev = p;
      }
      assert.ok(distance(initial,prev) < 1e-6,name);
    }
  }
});

test('all ten AETHER and eleven Nox fleet hulls have predominantly dark armour with red markings', () => {
  for (const [id, model] of models.entries()) {
    if ((!model.Aether && !isNox(model)) || !model.FleetRole) continue;
    const {Vertices: v, Indices: triangles} = meshes[id];
    let paint = 0, dark = 0, red = 0;
    // Weight the painted area so small, highly detailed fittings do not dominate the result.
    for (let t=0; t<triangles.length; t+=3) {
      const a=triangles[t]*10, b=triangles[t+1]*10, c=triangles[t+2]*10;
      if (v[a+9] !== 0) continue;
      const x=v[b]-v[a], y=v[b+1]-v[a+1], z=v[b+2]-v[a+2];
      const u=v[c]-v[a], w=v[c+1]-v[a+1], h=v[c+2]-v[a+2];
      const area = 0.5*Math.hypot(y*h-z*w,z*u-x*h,x*w-y*u);
      const r=v[a+6], g=v[a+7], blue=v[a+8];
      paint += area;
      if (Math.max(r,g,blue) < 0.17) dark += area;
      if (r>0.25 && g<0.05 && blue<0.05) red += area;
    }
    const threshold = isNox(model) ? 0.75 : 0.80;
    assert.ok(dark > paint*threshold && red > 0, model.Name);
  }
});

test('all ten Unknowns stealth hulls have predominantly dark slate armour with glowing cyan accents', () => {
  for (const [id, model] of models.entries()) {
    if (!isStealth(model)) continue;
    const {Vertices: v, Indices: triangles} = meshes[id];
    let paint = 0, dark = 0, cyan = 0;
    for (let t=0; t<triangles.length; t+=3) {
      const a=triangles[t]*10, b=triangles[t+1]*10, c=triangles[t+2]*10;
      if (v[a+9] !== 0) {
        if (v[a+9] > 0.5 && v[a+8] > 0.65 && v[a+7] > 0.45) cyan++;
        continue;
      }
      const x=v[b]-v[a], y=v[b+1]-v[a+1], z=v[b+2]-v[a+2];
      const u=v[c]-v[a], w=v[c+1]-v[a+1], h=v[c+2]-v[a+2];
      const area = 0.5*Math.hypot(y*h-z*w,z*u-x*h,x*w-y*u);
      paint += area;
      if (Math.max(v[a+6],v[a+7],v[a+8]) < 0.22) dark += area;
    }
    assert.ok(dark > paint*0.80 && cyan > 0, model.Name);
  }
});

test('no traffic hull wears showroom paint: belt ships are grimy and AETHER is cold', () => {
  for (const [index,model] of models.entries()) {
    const v = meshes[index].Vertices;
    let paint = 0, luminance = 0, peak = 0;
    for (let i=0; i<v.length; i+=10) {
      if (v[i+9] !== 0) continue;
      paint++;
      luminance += 0.2126*v[i+6] + 0.7152*v[i+7] + 0.0722*v[i+8];
      peak = Math.max(peak, v[i+6], v[i+7], v[i+8]);
    }
    assert.ok(paint > 0 && luminance/paint < 0.32, `${model.Name}: mean paint luminance ${luminance/paint}`);
    assert.ok(peak <= 0.6, `${model.Name}: brightest paint channel ${peak}`);
  }
});

test('requisition stops the ferry, attaches the corvette and hands over its registry before departure', () => {
  const active = sectors.map((s,i) => sites[i] && s.Id).filter(Boolean);
  assert.deepEqual(active, ['slag-refinery', 'kepler-yard']);
  for (const site of sites.filter(Boolean)) {
    const before = actor(site, 37, roles[0]);
    assert.equal(before.Thrust, 0);
    assert.deepEqual(actor(site, 53, roles[0]), before);
    assert.deepEqual(actor(site, 53, roles[2]), actor(site, 37, roles[2]));
    assert.equal(bridgeExtension(32), 0);
    assert.equal(bridgeExtension(35), 0.5);
    assert.equal(bridgeExtension(49), 1);
    assert.equal(bridgeExtension(57), 0);
    assert.equal(phase(48.9).tag, 2);
    assert.equal(phase(49).tag, 3);
    const scale = site.Period / period;
    const t = site.Period * 30 - site.Offset + 50.1 * scale;
    assert.ok(Math.abs(clock(site, t) - clock(site, t + site.Period)) < 1e-6);
    assert.equal(transmission(site, t, 0.2 * scale, before.Position)[2], 0);
    assert.equal(transmission(site, t + 0.2 * scale, 0.2 * scale, before.Position), undefined);
    assert.equal(transmission(site, t, 0.2 * scale, new Vec3(0, 5000, 0)), undefined);
    for (const role of roles) {
      assert.ok(actor(site, 74, role).Thrust > 0);
      assert.equal(actor(site, 100, role), undefined);
    }
  }
});

test('both gate crossings reserve the scaled hulls and clear the station works and blockade cruiser', () => {
  const radii = [models[2].Radius*linerScale, models[3].Radius, models[4].Radius];
  for (const [sector,site] of sites.entries()) {
    if (!site) continue;
    const hull = forSector(sector);
    for (const [index,role] of roles.entries()) {
      const radius = radii[index];
      for (let t=0; t<93; t+=0.5) {
        const first = actor(site,t,role), next = actor(site,t+0.5,role);
        if (!first || !next) continue;
        const p = first.Position;
        assert.ok(inShippingLane(sector,new Vec3(p.X+radius,p.Y,p.Z),0));
        assert.equal(move(hull,radius,p,next.Position,new Vec3(0,0,-1)),undefined);
        if (sectors[sector].Id === 'slag-refinery') {
          for (const [c,h] of armour) {
            const gap = axis => Math.max(0, Math.abs(p[axis]-cruiser[axis]-c[axis])-h[axis]);
            assert.ok(Math.hypot(gap('X'),gap('Y'),gap('Z')) > radius);
          }
        }
      }
    }
  }
});

const crews = [
  ['outer-belt', 'Erzschlepper', [new Vec3(-2040, 724, 380), new Vec3(1960, -876, 1380), new Vec3(560, 2424, -1020)]],
  ['slag-refinery', /^(Schlackezug|Erzzug)/, [new Vec3(-800, -40, 260), new Vec3(1660, 105, 1540)]],
  ['frontier-drift', /^(Bojenwart|Schürfkutter)/, [new Vec3(-1860, -410, -1060), new Vec3(650, -690, 1180)]],
  ['kepler-yard', /^(Schleppverband|Montageschlepper)/, [new Vec3(0, -40, 60), new Vec3(-650, 30, -650)]],
  ['aether-relay', /^(Messfähre|Bandkurier)/, [new Vec3(100, -30, -100), new Vec3(-750, 40, -500)]],
  ['morgenlicht-bastion', /^(Erzzug|Munitionsleichter)/, [new Vec3(-760, 0, -560), new Vec3(500, -30, -1000)]],
  ['kaltstrom', 'Eisernter', [new Vec3(-520, 0, -420), new Vec3(-150, -40, 120)]],
  ['wracksaum', /^(Bergungsschlepper|Erzschlepper)/, [new Vec3(-300, -20, 80), new Vec3(-620, -30, -850)]],
  ['schleierpass', /^(Bakenwart|Erzschlepper)/, [new Vec3(-600, -20, -700), new Vec3(350, -80, -950)]],
  ['nordermuend', 'Kontorschlepper', [new Vec3(3380, 140, -720), new Vec3(1920, -360, 2580)]],
  ['muensterwall', 'Kalkschlepper', [new Vec3(-4150, 80, -2150), new Vec3(-3420, -120, -3480)]],
];

for (const [id, prefix, nests] of crews) {
  test(`${id}: every ship carries its own callsign and the ore trains reach their nests`, () => {
    const s = sectors.findIndex(sector => sector.Id === id);
    const flights = manifests[s];
    const names = flights.map(f => f.Callsign);
    assert.ok(names.every(n => n.length > 3), names.join());
    assert.equal(new Set(names).size, names.length);
    assert.ok(flights.every(f => f.Duty.length > 3));
    const ore = flights.filter(f => typeof prefix === 'string' ? f.Callsign.startsWith(prefix) : prefix.test(f.Callsign));
    assert.equal(ore.length, nests.length);
    for (const [k, flight] of ore.entries()) {
      let nearest = Infinity;
      for (let i = 0; i < 240; i++) nearest = Math.min(nearest, distance(shipPose(flight, flight.Lane.Period*i/240)[0], nests[k]));
      assert.ok(nearest > 150 && nearest < 230, `${flight.Callsign}: ${nearest.toFixed(0)} m from its nest`);
    }
  });
}

test('every sector has its own named crew', () => {
  const crewed = new Set(crews.map(([id]) => id));
  assert.deepEqual(sectors.filter(sector => !crewed.has(sector.Id)).map(sector => sector.Id), []);
});
