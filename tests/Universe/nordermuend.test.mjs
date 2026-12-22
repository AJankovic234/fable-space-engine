// Nordermünd (Sektor 9 · AETHER-Stammsystem): Geographie, Architektur, Gezeiten,
// Flaggenrecht, Konzessionen, Tiden-Aufträge und Zeichensprache.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import { NordermuendLayout_sector as sector,
  NordermuendLayout_port as port,
  NordermuendLayout_gateMorgenlicht as gate,
  NordermuendLayout_kronwerkArkaden as kronwerkArkaden,
  NordermuendLayout_kaispitze as kaispitze,
  NordermuendLayout_binnenbecken as binnenbecken,
  NordermuendLayout_kontorEins as kontorEins,
  NordermuendLayout_kontorRings as kontorRings,
  NordermuendLayout_speicherIV as speicherIV,
  NordermuendLayout_reiherstieg as reiherstieg,
  NordermuendLayout_fruehkai as fruehkai,
  NordermuendLayout_fruehkaiLighter as fruehkaiLighter,
  NordermuendLayout_schleuse as schleuse,
  NordermuendLayout_sperrwerk as sperrwerk,
  NordermuendLayout_sperrwerkPier as sperrwerkPier,
  NordermuendLayout_suedtunnel as suedtunnel,
  NordermuendLayout_seilerbahn as seilerbahn,
  NordermuendLayout_altona as altona,
  NordermuendLayout_altonaBuoy as altonaBuoy,
  NordermuendLayout_ruhefeld as ruhefeld,
  NordermuendLayout_ruhefeldStele as ruhefeldStele,
  NordermuendLayout_lotshaus as lotshaus,
  NordermuendLayout_lotshausStake as lotshausStake,
  NordermuendLayout_nordergrund as nordergrund,
  NordermuendLayout_nordmark as nordmark,
  NordermuendLayout_stromspanne as stromspanne,
  NordermuendLayout_craneX as craneX,
  NordermuendCycle_Period as period,
  NordermuendCycle_phase as phase,
  NordermuendCycle_outlier as outlier,
  NordermuendCycle_floodDoorOpen as floodDoorOpen,
  NordermuendCycle_floodDoorFactor as floodDoorFactor,
  NordermuendCycle_barrierAngle as barrierAngle,
  NordermuendCycle_craneBay as craneBay,
  NordermuendCycle_fruehkaiLot as fruehkaiLot,
  NordermuendCycle_surgeWave as surgeWave,
  NordermuendCycle_inPierLee as inPierLee,
  NordermuendCycle_tidalDrift as tidalDrift,
  NordermuendCycle_convoyPose as convoyPose,
  NordermuendCycle_dunklesLotActive as dunklesLotActive,
  NordermuendCycle_dunklesLotPos as dunklesLotPos,
  NordermuendCycle_lamp as cycleLamp,
} from '../../build/Universe/Nordermuend/NordermuendLayout.js';
import { all as habitats } from '../../build/Universe/Nordermuend/NordermuendHabitats.js';
import { pose } from '../../build/Universe/Shared/CivilStations.js';
import { harbour, station, worksCenter, worksRadius } from '../../build/Universe/Shared/StationMeshes.js';
import { QuatModule_rotateVec3 as rotate } from '../../build/Engine/Math/Math3D.js';
import { all as sites,
  floodDoorMesh,
  gantryCraneMesh,
  containerMesh,
  barrierGateMesh,
  surgeWaveMesh,
  lockLeafMesh,
  pilotLeadMesh,
  convoyBargeMesh,
  dunklesLotMesh,
  clockHandMesh,
} from '../../build/Universe/Nordermuend/NordermuendSites.js';
import {
  NordermuendRules_reset as reset,
  NordermuendRules_update as update,
  NordermuendRules_customsShare as customsShare,
  NordermuendRules_hasConcession as hasConcession,
  NordermuendRules_noteOreHarvested as noteOreHarvested,
  NordermuendRules_applyCustoms as applyCustoms,
  NordermuendRules_hasFlag as hasFlag,
  NordermuendRules_lamp as ruleLamp,
  NordermuendRules_grantAccredited as grantAccredited,
} from '../../build/Universe/Nordermuend/NordermuendRules.js';
import { Discovery_valid as validDiscovery,
  Discovery_restore as restoreDiscovery,
  Discovery_places as places,
} from '../../build/Game/Exploration/Discovery.js';

const dist = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const zero = new Vec3(0, 0, 0);
const slow = new Vec3(0, 0, -8);

test('sector 9 is Nordermünd with reciprocal gate to Morgenlicht and clean three-tier layout', () => {
  assert.equal(sector, 9);
  const s = sectors[sector];
  assert.equal(s.Id, 'nordermuend');
  assert.equal(s.Outpost.Id, 'station-nordermuend');
  assert.equal(s.DangerLevel, 4);
  assert.ok(s.Gates.some(g => g.TargetSectorId === 'morgenlicht-bastion'));
  const morgen = sectors.find(x => x.Id === 'morgenlicht-bastion');
  assert.ok(morgen.Gates.some(g => g.TargetSectorId === 'nordermuend'));
  assert.ok(dist(port, s.Outpost.Position) < 1e-6);
  assert.ok(dist(gate, s.Gates[0].Position) < 1e-6);
  // Three distinct height strata: Oberstrom (> 900), Hauptstrom (-400..450), Stromsohle (< -600).
  assert.ok(binnenbecken.Y > 900 && kontorEins.Y > 900);
  assert.ok(suedtunnel.Y < -600 && ruhefeld.Y < -600 && lotshaus.Y < -600);
  // Arrival corridor stays clear of major habitats.
  for (let i = 0; i <= 20; i++) {
    const t = i / 20;
    const p = new Vec3(gate.X + (port.X - gate.X) * t, gate.Y + (port.Y - gate.Y) * t, gate.Z + (port.Z - gate.Z) * t);
    for (const h of [kronwerkArkaden, kaispitze, binnenbecken, kontorEins, speicherIV, reiherstieg, sperrwerk]) {
      assert.ok(dist(p, h) > 360, `arrival corridor passes too close to ${h.X},${h.Y},${h.Z}`);
    }
  }
});

test('all Nordermünd habitats, sites and dynamic meshes build cleanly within Uint16 budgets', () => {
  assert.ok(habitats.length >= 5);
  assert.ok(sites.length >= 12);
  let totalInstTris = 0;
  for (const s of [...habitats, ...sites]) {
    assert.ok(s.Name.length > 2, 'unnamed site');
    assert.ok(s.Parts.length >= 1, `${s.Name} has no parts`);
    let instTris = 0;
    for (const p of s.Parts) {
      const { Vertices: v, Indices: idx } = p.Mesh();
      assert.ok(v.length > 0 && idx.length > 0, s.Name);
      assert.ok(v.length % 10 === 0, `${s.Name} stride mismatch`);
      assert.ok(v.length / 10 < 65535, `${s.Name} exceeds Uint16`);
      assert.ok(v.every(Number.isFinite), `${s.Name} has NaN`);
      assert.ok(idx.length % 3 === 0 && idx.every(k => k < v.length / 10), `${s.Name} bad indices`);
      for (let i = 0; i < v.length; i += 10) {
        const nLen = Math.hypot(v[i + 3], v[i + 4], v[i + 5]);
        assert.ok(Math.abs(nLen - 1) < 0.002, `${s.Name} non-unit normal ${nLen}`);
      }
      instTris += (idx.length / 3) * p.Copies.length;
      for (const copy of p.Copies) {
        const [pos, q] = pose(s, copy, p.Motion, 0);
        const bx = pos.X - s.Position.X, by = pos.Y - s.Position.Y, bz = pos.Z - s.Position.Z;
        for (let i = 0; i < v.length; i += 10) {
          const rv = rotate(q, new Vec3(v[i], v[i + 1], v[i + 2]));
          const r = Math.hypot(bx + rv.X, by + rv.Y, bz + rv.Z);
          assert.ok(r <= s.Radius + 25, `${s.Name} posed vertex ${r.toFixed(1)} exceeds radius ${s.Radius}`);
        }
      }
    }
    totalInstTris += instTris;
    assert.ok(instTris >= 1000, `${s.Name} too few instanced tris: ${instTris}`);
  }
  assert.ok(totalInstTris >= 220000, `Nordermünd total instanced tris ${totalInstTris} < 220000`);
  // Bespoke Hauptkai »Kronwerk« main station differs from Bastion Morgenlicht and fits FleetDock bounds.
  const h9 = harbour(9);
  const h5 = harbour(5);
  assert.ok(h9.Vertices.length / 10 < 65535 && h9.Indices.length % 3 === 0);
  assert.notEqual(h9.Vertices.length, h5.Vertices.length, 'Kronwerk must be bespoke, not a clone of Morgenlicht');
  let hullR = 0;
  for (let i = 0; i < h9.Vertices.length; i += 10) {
    const x = h9.Vertices[i], y = h9.Vertices[i + 1], z = h9.Vertices[i + 2];
    if (Math.hypot(x, y) < 220 && z > -240 && z < 80) {
      hullR = Math.max(hullR, Math.hypot(x - worksCenter.X, y - worksCenter.Y, z - worksCenter.Z));
    }
  }
  assert.ok(hullR <= worksRadius(sectors[9].Outpost.Kind), `Kronwerk hull radius ${hullR.toFixed(1)} exceeds FleetDock limit`);
  for (const make of [floodDoorMesh, gantryCraneMesh, containerMesh, barrierGateMesh, surgeWaveMesh,
    lockLeafMesh, pilotLeadMesh, convoyBargeMesh, dunklesLotMesh, clockHandMesh]) {
    const { Vertices: v, Indices: idx } = make();
    assert.ok(v.length > 0 && idx.length > 0);
    assert.ok(v.every(Number.isFinite));
  }
});

test('Discovery registers 21 Nordermünd places within MaxMarks = 24', () => {
  assert.equal(validDiscovery(Array.from({ length: 24 }, (_, i) => `merk:m${i}:1`)), true);
  assert.equal(validDiscovery(Array.from({ length: 25 }, (_, i) => `merk:m${i}:1`)), false);
  const nmPlaces = places.filter(p => p.Sector === sector);
  assert.equal(nmPlaces.length, 21);
  assert.equal(new Set(nmPlaces.map(p => p.Key)).size, 21);
});

test('tide cycle spans four phases, deterministic outliers, pier lee and convoy loop', () => {
  assert.equal(period, 240);
  assert.equal(phase(10), 0);   // Ebbe
  assert.equal(phase(90), 1);   // Stauwasser
  assert.equal(phase(150), 2);  // Flut
  assert.equal(phase(220), 3);  // Hochwasser
  assert.equal(floodDoorOpen(10), true);
  assert.equal(floodDoorOpen(150), false);
  assert.ok(floodDoorFactor(10) > 0.99 && floodDoorFactor(150) < 0.01);
  assert.ok(barrierAngle(220) > barrierAngle(10));
  assert.equal(fruehkaiLot(10) >= 0, true);
  assert.equal(fruehkaiLot(150), -1);
  assert.equal(craneBay(0), 0);
  assert.equal(craneBay(45), 1);
  // Tidal drift rests at Stauwasser and pushes during Ebbe/Flut/Hochwasser.
  const openPos = new Vec3(0, 0, 800);
  assert.equal(Math.hypot(tidalDrift(openPos, 90).X, tidalDrift(openPos, 90).Z), 0);
  assert.ok(Math.hypot(tidalDrift(openPos, 150).X, tidalDrift(openPos, 150).Z) > 5);
  // Sheltered inside port and behind sperrwerk piers.
  assert.equal(tidalDrift(port, 150).X, 0);
  assert.equal(inPierLee(new Vec3(sperrwerkPier(0).X, sperrwerkPier(0).Y, sperrwerkPier(0).Z + 20)), true);
  // Deterministic outliers appear across cycles.
  const seen = new Set();
  for (let c = 0; c < 60; c++) seen.add(outlier(c * period + 10));
  assert.ok(seen.has(1) && seen.has(2) && seen.has(3));
  // Convoy moves smoothly along a closed loop.
  const [p0, , f0] = convoyPose(0);
  const [pEnd] = convoyPose(period - 0.001);
  assert.ok(dist(p0, pEnd) < 25);
  assert.ok(Math.abs(Math.hypot(f0.X, f0.Y, f0.Z) - 1) < 1e-4);
  // Surge wave is active during flood cycles.
  const [, hit, wp] = surgeWave(159);
  assert.equal(hit, true);
  assert.ok(Number.isFinite(wp.Z));
  assert.ok(cycleLamp(500, 10) >= 0 && cycleLamp(525, 90) === 1);
});

test('Nordermünd rules enforce Flaggenrecht, customs, concession, Vault 4B, crane, lock, tunnel and Handlot', () => {
  restoreDiscovery([]);
  reset();
  // Default Flaggenrecht: Offen (20 % customs).
  assert.equal(customsShare(0), 0.20);
  assert.equal(applyCustoms(0, 100), 80);
  assert.equal(hasConcession(0), false);
  // Grant Akkreditiert -> 5 % customs and valid concession.
  grantAccredited(10, 120);
  assert.equal(customsShare(20), 0.05);
  assert.equal(applyCustoms(20, 100), 95);
  assert.equal(hasConcession(20), true);

  // Wildschurf detected if mining Nordergrund without concession.
  reset();
  noteOreHarvested(nordergrund, 10, 3);
  const wild = update(new Vec3(nordergrund.X + 480, nordergrund.Y, nordergrund.Z), slow, 10, 0.1, false, false, false, false);
  assert.equal(wild.Warning, true);
  assert.equal(customsShare(10), 0.0);

  // Pressure tunnel clears Verwiesen and pays once.
  const tun = update(new Vec3(suedtunnel.X, -1120, suedtunnel.Z), slow, 12, 0.1, false, false, false, false);
  assert.equal(tun.Credits, 125);
  assert.equal(customsShare(12), 0.20);

  // Speicher IV Vault 4B: clean document grants 450 CR and Akkreditiert.
  reset();
  restoreDiscovery([]);
  let vfx;
  for (let i = 0; i < 32; i++) {
    vfx = update(new Vec3(speicherIV.X, speicherIV.Y - 20, speicherIV.Z), slow, 10 + i * 0.1, 0.1, false, false, false, false);
    if (vfx.Credits > 0) break;
  }
  assert.equal(vfx.Credits, 450);
  assert.equal(hasFlag(0), true);

  // Reiherstieg crane transfer applies customs.
  reset();
  restoreDiscovery([]);
  let cfx;
  for (let i = 0; i < 30; i++) {
    cfx = update(new Vec3(reiherstieg.X + craneX(0), reiherstieg.Y - 24, reiherstieg.Z + 118), new Vec3(0, 0, -5), 5 + i * 0.1, 0.1, false, false, false, false);
    if (cfx.Credits > 0) break;
  }
  assert.ok(cfx.Credits > 0 && cfx.Credits < 140);

  // Frühkai lot pickup during Ebbe.
  reset();
  restoreDiscovery([]);
  const l0 = fruehkaiLighter(0);
  let ffx;
  for (let i = 0; i < 35; i++) {
    ffx = update(new Vec3(l0.X, l0.Y + 16, l0.Z), slow, 10 + i * 0.1, 0.1, false, false, false, false);
    if (ffx.Credits > 0) break;
  }
  assert.equal(ffx.Credits, 65);

  // Lock chamber 3-stage passage.
  reset();
  restoreDiscovery([]);
  let lfx;
  for (let i = 0; i < 35; i++) {
    lfx = update(schleuse, slow, 15 + i * 0.1, 0.1, false, false, false, false);
    if (lfx.Credits > 0) break;
  }
  assert.equal(lfx.Credits, 110);

  // Kontor Eins 3 salute rings.
  reset();
  restoreDiscovery([]);
  let kfx;
  for (const r of kontorRings) kfx = update(r, slow, 20, 0.1, false, false, false, false);
  assert.equal(kfx.Credits, 380);
  assert.equal(kfx.Electronics, 1);

  // Altona relight across 3 buoys.
  reset();
  restoreDiscovery([]);
  let afx;
  for (let i = 0; i < 3; i++) afx = update(altonaBuoy(i), slow, 20, 0.1, false, false, false, false);
  assert.equal(afx.Credits, 170);

  // Ruhefeld silent pass across 5 steles.
  reset();
  restoreDiscovery([]);
  let rfx;
  for (let i = 0; i < 5; i++) rfx = update(ruhefeldStele(i), slow, 20, 0.1, false, false, false, false);
  assert.equal(rfx.Credits, 220);
  assert.equal(rfx.NavData, 1);

  // Lotshaus 4 stakes at Ebbe unlock Handlot.
  reset();
  restoreDiscovery([]);
  let hfx;
  for (let i = 0; i < 4; i++) hfx = update(lotshausStake(i), slow, 20, 0.1, false, false, false, false);
  assert.equal(hfx.Credits, 150);
  assert.equal(hfx.HandlotActive, true);

  // Convoy wake tow grants impulse & accreditation.
  reset();
  const [cp, , cf] = convoyPose(30);
  const wfx = update(new Vec3(cp.X - cf.X * 115, cp.Y - cf.Y * 115, cp.Z - cf.Z * 115), slow, 30, 0.1, false, false, false, false);
  assert.ok(Math.hypot(wfx.Impulse.X, wfx.Impulse.Z) > 10);

  // Dunkles Lot buoy scan on outlier cycle.
  let dlCycle = -1;
  for (let c = 1; c < 60; c++) {
    if (dunklesLotActive(c * period + 25)) { dlCycle = c; break; }
  }
  assert.ok(dlCycle > 0);
  const dlT = dlCycle * period + 25;
  const dlPos = dunklesLotPos(dlT);
  const dfx = update(dlPos, slow, dlT, 0.1, false, false, true, false);
  assert.equal(dfx.Credits, 260);
  assert.equal(dfx.NavData, 2);

  // Lamp helper returns finite HDR RGB vectors.
  for (const key of ['nm-nordmark', 'nm-kaispitze', 'nm-binnenbecken', 'nm-speicher-iv', 'nm-kranallee',
    'nm-fruehkai', 'nm-schleuse', 'nm-sperrwerk', 'nm-kontor-eins', 'nm-altona', 'nm-ruhefeld', 'nm-lotshaus', 'nm-nordergrund']) {
    const c = ruleLamp(key, false, 90, 0);
    assert.ok(Number.isFinite(c.X) && Number.isFinite(c.Y) && Number.isFinite(c.Z), key);
  }
  // Ensure nordmark & stromspanne are imported cleanly.
  assert.ok(dist(nordmark, stromspanne) > 500);
});
