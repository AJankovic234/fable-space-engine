// Münsterwall (Sektor 10 · Neutrales Vertrags-, Archiv- & Bildungssystem):
// Geographie, Sandstein-/Glas-Architektur, Biom-Physik (Silikat-Schauer & Regenschutz),
// 210-s-Takt »Schauer & Geläut«, Zweizonen-Recht (Friedensbann & Asyl), 21 Discovery-Orte.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3, QuatModule_rotateVec3 as rotate } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors, Universe_reach as reach } from '../../build/Universe/Shared/Universe.js';
import {
  MuensterwallLayout_sector as sector,
  MuensterwallLayout_port as port,
  MuensterwallLayout_gateKestrel as gate,
  MuensterwallLayout_kernCenter as kernCenter,
  MuensterwallLayout_promenadeRadius as promR,
  MuensterwallLayout_prinzipal as prinzipal,
  MuensterwallLayout_uhrwerk as uhrwerk,
  MuensterwallLayout_friedenshalle as friedenshalle,
  MuensterwallLayout_tuermer as tuermer,
  MuensterwallLayout_akademie as akademie,
  MuensterwallLayout_aasee as aasee,
  MuensterwallLayout_sternwarte as sternwarte,
  MuensterwallLayout_ueberwasser as ueberwasser,
  MuensterwallLayout_zwinger as zwinger,
  MuensterwallLayout_zwingerStele as zwingerStele,
  MuensterwallLayout_budden as budden,
  MuensterwallLayout_schleusenkanal as schleusenkanal,
  MuensterwallLayout_rieselfelder as rieselfelder,
  MuensterwallLayout_baumberg as baumberg,
  MuensterwallLayout_graefteNord as graefteNord,
  MuensterwallLayout_graefteOst as graefteOst,
  MuensterwallLayout_graefteSued as graefteSued,
  MuensterwallLayout_sendfeld as sendfeld,
  MuensterwallLayout_wetterboje as wetterboje,
  MuensterwallLayout_wetterbojeRing as wetterbojeRing,
  MuensterwallCycle_Period as period,
  MuensterwallCycle_phase as phase,
  MuensterwallCycle_outlier as outlier,
  MuensterwallCycle_isSheltered as isSheltered,
  MuensterwallCycle_showerIntensity as showerIntensity,
  MuensterwallCycle_showerDownwash as showerDownwash,
  MuensterwallCycle_promenadeBoost as promenadeBoost,
  MuensterwallCycle_gelaeutRingRadius as gelaeutRingRadius,
  MuensterwallCycle_huelshoffOpen as huelshoffOpen,
  MuensterwallCycle_vischeringHatchOpen as vischeringHatchOpen,
  MuensterwallCycle_silentPodActive as silentPodActive,
  MuensterwallCycle_silentPodPos as silentPodPos,
  MuensterwallCycle_westfaliaPose as westfaliaPose,
  MuensterwallCycle_inPeaceZone as inPeaceZone,
} from '../../build/Universe/Muensterwall/MuensterwallLayout.js';
import { all as habitats, promenade, prinzipal as arcade } from '../../build/Universe/Muensterwall/MuensterwallHabitats.js';
import { cloudCover, light } from '../../build/Universe/Muensterwall/MuensterwallDrawing.js';
import {
  all as sites,
  astrolabeMesh,
  gelaeutRingMesh,
  showerCurtainMesh,
  westfaliaLeadMesh,
  westfaliaFerryMesh,
  sailProbeMesh,
  fairBargeMesh,
  archivePodMesh,
} from '../../build/Universe/Muensterwall/MuensterwallSites.js';
import {
  MuensterwallRules_reset as reset,
  MuensterwallRules_update as update,
  MuensterwallRules_hasFlag as hasFlag,
  MuensterwallRules_lamp as ruleLamp,
  MuensterwallRules_grantGeleit as grantGeleit,
  MuensterwallRules_clearBannbruch as clearBannbruch,
} from '../../build/Universe/Muensterwall/MuensterwallRules.js';
const BitFriedensPublic = 0;
const BitFriedensSold = 1;
const BitZwingerLit = 2;
const BitBuddenGeleit = 3;
const BitWetterForecast = 4;
const BitNottuln = 7;
const BitUhrwerkSync = 11;
import { pose } from '../../build/Universe/Shared/CivilStations.js';
import { harbour, worksCenter, worksRadius } from '../../build/Universe/Shared/StationMeshes.js';
import {
  Discovery_valid as validDiscovery,
  Discovery_restore as restoreDiscovery,
  Discovery_saved as savedDiscovery,
  Discovery_places as places,
} from '../../build/Game/Exploration/Discovery.js';
const maxMarks = 24;

const dist = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const zero = new Vec3(0, 0, 0);
const slow = new Vec3(0, 0, -8);

test('sector 10 is Münsterwall with reciprocal gate to Gütsel and clean ring layout', () => {
  assert.equal(sector, 10);
  const s = sectors[sector];
  assert.equal(s.Id, 'muensterwall');
  assert.equal(s.Outpost.Id, 'station-muensterwall');
  assert.equal(s.DangerLevel, 2);
  assert.ok(s.Gates.some(g => g.TargetSectorId === 'outer-belt'));
  const kestrel = sectors.find(x => x.Id === 'outer-belt');
  assert.ok(kestrel.Gates.some(g => g.TargetSectorId === 'muensterwall'));
  assert.ok(dist(port, s.Outpost.Position) < 1e-6);
  assert.ok(dist(gate, s.Gates[0].Position) < 1e-6);
  // Haupthafen liegt bewusst außerhalb der geschlossenen Promenade.
  assert.ok(dist(port, kernCenter) > promR + 300);
  // Alle 8 Kern-POIs liegen innerhalb der Promenade.
  for (const p of [uhrwerk, prinzipal, friedenshalle, tuermer, akademie, aasee, sternwarte, ueberwasser]) {
    assert.ok(Math.hypot(p.X - kernCenter.X, p.Z - kernCenter.Z) < promR);
  }
  // Umland-POIs liegen innerhalb reach und mit >= 1,1 km Abstand zueinander.
  const outer = [rieselfelder, baumberg, graefteNord, graefteOst, graefteSued, sendfeld, wetterboje];
  for (const p of outer) {
    assert.ok(dist(port, p) < reach(sector) - 300, `POI out of reach: ${p.X},${p.Z}`);
    assert.ok(Math.hypot(p.X - kernCenter.X, p.Z - kernCenter.Z) > promR + 400);
  }
  for (let i = 0; i < outer.length; i++) {
    for (let j = i + 1; j < outer.length; j++) {
      assert.ok(dist(outer[i], outer[j]) >= 1100, `outer POIs too close: ${i},${j}`);
    }
  }
  // Einflugkorridor von Kestrel nach Speicherstiege bleibt frei.
  for (let i = 0; i <= 20; i++) {
    const t = i / 20;
    const p = new Vec3(gate.X + (port.X - gate.X) * t, gate.Y + (port.Y - gate.Y) * t, gate.Z + (port.Z - gate.Z) * t);
    for (const h of [graefteSued, prinzipal, schleusenkanal, wetterboje]) {
      assert.ok(dist(p, h) > 360, `arrival corridor passes too close to ${h.X},${h.Y},${h.Z}`);
    }
  }
});

test('all Münsterwall habitats, sites and dynamic meshes build cleanly within Uint16 budgets', () => {
  assert.equal(habitats.length, 5);
  assert.equal(sites.length, 15);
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
  assert.ok(totalInstTris >= 100000, `Münsterwall total instanced tris ${totalInstTris} < 100000`);
  // Bespoke Kanalhafen »Speicherstiege« differs from Relais Theta and fits ResearchRelay bounds.
  const h10 = harbour(10);
  const h4 = harbour(4);
  assert.ok(h10.Vertices.length / 10 < 65535 && h10.Indices.length % 3 === 0);
  assert.notEqual(h10.Vertices.length, h4.Vertices.length);
  let hullR = 0;
  for (let i = 0; i < h10.Vertices.length; i += 10) {
    const x = h10.Vertices[i], y = h10.Vertices[i + 1], z = h10.Vertices[i + 2];
    if (Math.hypot(x, y) < 250 && z > -240 && z < 80) {
      hullR = Math.max(hullR, Math.hypot(x - worksCenter.X, y - worksCenter.Y, z - worksCenter.Z));
    }
  }
  assert.ok(hullR <= worksRadius(sectors[10].Outpost.Kind), `Speicherstiege hull radius ${hullR.toFixed(1)} exceeds limit`);
  for (const make of [astrolabeMesh, gelaeutRingMesh, showerCurtainMesh, westfaliaLeadMesh,
    westfaliaFerryMesh, sailProbeMesh, fairBargeMesh, archivePodMesh]) {
    const { Vertices: v, Indices: idx } = make();
    assert.ok(v.length > 0 && idx.length > 0);
    assert.ok(v.length / 10 < 65535);
    assert.ok(v.every(Number.isFinite));
  }
});

test('both Promenade rails meet on every seam and the gate and arcade lanes stay open', () => {
  const rail = promenade.Parts.find(p => !p.Glazed && p.Copies.length === 24);
  const { Vertices: v } = rail.Mesh();
  // Four distinct upper corners per running rail, on the two radial end planes.
  const joints = new Map();
  for (const copy of rail.Copies) {
    const [pos, q] = pose(promenade, copy, rail.Motion, 0);
    const seen = new Set();
    for (let i = 0; i < v.length; i += 10) {
      if (v[i+1] !== -14 || Math.abs(v[i+2]) < 190 || ![55, 73].includes(Math.abs(v[i]))) continue;
      const p = rotate(q, new Vec3(v[i], v[i+1], v[i+2]));
      seen.add([pos.X+p.X, pos.Z+p.Z].map(x => Math.round(x*100)).join(','));
    }
    assert.equal(seen.size, 8);
    for (const k of seen) joints.set(k, (joints.get(k) ?? 0) + 1);
  }
  assert.equal(joints.size, 96);
  for (const [k, n] of joints) assert.equal(n, 2, `open seam at ${k}`);

  // Test whole triangles, including lintels whose endpoints lie outside the lane.
  function clear(part, axis, halfWidth, low, high) {
    const { Vertices: v, Indices: idx } = part.Mesh();
    for (let i = 0; i < idx.length; i += 3) {
      const a = idx[i]*10, b = idx[i+1]*10, c = idx[i+2]*10;
      if (Math.max(v[a+1], v[b+1], v[c+1]) <= low || Math.min(v[a+1], v[b+1], v[c+1]) >= high) continue;
      assert.ok(Math.max(v[a+axis], v[b+axis], v[c+axis]) <= -halfWidth ||
        Math.min(v[a+axis], v[b+axis], v[c+axis]) >= halfWidth, `obstruction at triangle ${i/3}`);
    }
  }
  const gatehouse = promenade.Parts.find(p => p.Copies.length === 4);
  clear(gatehouse, 0, 50, -40, 80);
  clear(gatehouse, 2, 22, -9, 60);
  for (const part of arcade.Parts) clear(part, 2, 55, -40, 35);
});

test('Schauer cools the sunlight smoothly and restores the clear palette without frame drift', () => {
  const lights = { SunDirection: new Float32Array(3), SunColor: new Float32Array(3) };
  light(lights, 30);
  const clear = lights.SunColor.slice();
  assert.ok(lights.SunDirection[2] > 0, 'sunlight reaches the port facade');
  assert.equal(cloudCover(65), 0);
  assert.ok(cloudCover(85) > 0 && cloudCover(85) < 1);
  light(lights, 130);
  assert.ok(lights.SunColor[0] < clear[0] && lights.SunColor[0] < lights.SunColor[2]);
  light(lights, 195);
  assert.deepEqual(lights.SunColor, clear);
  for (let c = 1; c < 80; c++) {
    const t = c * period;
    if (outlier(t) === 1) assert.equal(cloudCover(t + 20), 1);
    if (outlier(t) === 2) assert.equal(cloudCover(t + 130), 0);
  }
});

test('210 s Schauer & Geläut cycle, biome shelter physics and deterministic outliers', () => {
  assert.equal(period, 210);
  assert.equal(phase(10), 0); // KlareStunde
  assert.equal(phase(80), 1); // Aufzug
  assert.equal(phase(130), 2); // Schauer
  assert.equal(phase(190), 3); // Gelaeut
  assert.equal(huelshoffOpen(10), true);
  assert.equal(huelshoffOpen(130), false);
  assert.equal(vischeringHatchOpen(130), true);
  assert.equal(vischeringHatchOpen(10), false);
  assert.ok(gelaeutRingRadius(180) > 120 || outlier(180) === 3);
  assert.equal(gelaeutRingRadius(10), -1);

  // Regenschutz unter Arkaden, Kanalbogen und Hafen = 0 Schauer, 0 Abtrieb.
  for (const p of [port, prinzipal, schleusenkanal, akademie, graefteSued]) {
    assert.equal(isSheltered(p), true);
    assert.equal(showerIntensity(p, 130), 0);
    assert.equal(showerDownwash(p, 130).Y, 0);
  }
  // Rieselfelder im Schauer: starker Abtrieb.
  assert.equal(isSheltered(rieselfelder), false);
  assert.ok(showerIntensity(rieselfelder, 130) > 0.5);
  assert.ok(showerDownwash(rieselfelder, 130).Y < -5);

  // Deterministische Ausreißer sind reproduzierbar und alle drei kommen vor.
  const seen = new Set();
  for (let c = 0; c < 80; c++) {
    const t = c * period + 190;
    const o = outlier(t);
    assert.equal(o, outlier(t));
    seen.add(o);
    if (o === 3) {
      assert.equal(silentPodActive(t), true);
      assert.ok(silentPodPos(t).Y > uhrwerk.Y + 150);
    }
  }
  assert.ok(seen.has(1) && seen.has(2) && seen.has(3), `missing outliers: ${[...seen]}`);
});

test('two-zone peace law (Friedensbann), Promenade one-way boost and POI rules', () => {
  restoreDiscovery([]);
  reset();
  // Innenring: Schuss löst Bannbruch aus.
  assert.equal(inPeaceZone(prinzipal, 10), true);
  assert.equal(inPeaceZone(rieselfelder, 10), false);
  const [wp] = westfaliaPose(10);
  assert.equal(inPeaceZone(wp, 10), true);
  const breach = update(prinzipal, slow, 10, 0.5, true, false, false, false, false);
  assert.equal(breach.Warning, true);
  assert.match(breach.StatusText, /BANNBRUCH/);
  clearBannbruch();

  // Promenade Einbahn-Induktionsschub (innen Uhrzeigersinn, außen gegen).
  const innerPos = new Vec3(kernCenter.X, 0, kernCenter.Z + 1540);
  const bIn = promenadeBoost(innerPos, new Vec3(-10, 0, 0), false);
  assert.ok(bIn.X < -10);
  assert.equal(promenadeBoost(innerPos, new Vec3(-10, 0, 0), true).X, 0);

  // Friedenshalle R12 (öffentlich hinterlegen vs. verkaufen) & Buddenturm Geleit.
  reset();
  for (let i = 0; i < 8; i++) update(friedenshalle, slow, 10 + i * 0.5, 0.5, false, false, false, false, false);
  assert.equal(hasFlag(BitFriedensPublic), true);
  assert.equal(hasFlag(BitFriedensSold), false);
  grantGeleit();
  assert.equal(hasFlag(BitBuddenGeleit), true);

  // Uhrwerk Sync im Geläut.
  reset();
  update(uhrwerk, slow, 185, 0.5, false, false, false, false, false);
  assert.equal(hasFlag(BitUhrwerkSync), true);

  // Nottuln Notflickung bei kalten Waffen.
  const nfx = update(graefteSued, slow, 10, 1.0, false, false, false, false, false);
  assert.ok(nfx.HullDelta > 0);
  assert.equal(hasFlag(BitNottuln), true);

  // Zwinger Schweigefahrt über alle 5 Namenstafeln.
  for (let i = 0; i < 5; i++) update(zwingerStele(i), slow, 10, 0.5, false, false, false, false, false);
  assert.equal(hasFlag(BitZwingerLit), true);

  // Wetterscheide Pegelringe im Aufzug schalten Vorhersage frei.
  for (let i = 0; i < 3; i++) update(wetterbojeRing(i), slow, 80, 0.5, false, false, false, false, false);
  assert.equal(hasFlag(BitWetterForecast), true);

  // Zeichensprache-Lampe liefert endliche RGB-Vektoren.
  const c = ruleLamp('mw-friedenshalle', true, 120, 0);
  assert.ok(Number.isFinite(c.X) && Number.isFinite(c.Y) && Number.isFinite(c.Z));
});

test('Discovery registers 21 Münsterwall places and marks stay within MaxMarks = 24', () => {
  assert.equal(validDiscovery(Array.from({ length: maxMarks }, (_, i) => `merk:m${i}:1`)), true);
  assert.equal(validDiscovery(Array.from({ length: maxMarks + 1 }, (_, i) => `merk:m${i}:1`)), false);
  const mw = places.filter(p => p.Sector === sector);
  assert.equal(mw.length, 21);
  assert.equal(new Set(mw.map(p => p.Key)).size, 21);
  const saved = savedDiscovery();
  assert.ok(validDiscovery(saved));
  const marks = saved.filter(e => e.startsWith('merk:'));
  assert.ok(marks.length <= maxMarks, `too many marks: ${marks.length}/${maxMarks}`);
});
