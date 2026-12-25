import test from 'node:test';
import assert from 'node:assert/strict';
import { readdirSync } from 'node:fs';
import * as Industry from '../../build/Ships/Models/IndustryMeshes.js';
import * as Rescue from '../../build/Story/RescueModels.js';
import { create as traffic } from '../../build/Universe/Shared/Traffic.js';
import { create as landmarks } from '../../build/Universe/Shared/LandmarkMeshes.js';
import { create as outerSites } from '../../build/Universe/Shared/OuterSiteMeshes.js';
import { create as pois } from '../../build/Universe/Shared/PoiMeshes.js';
import { SectorSights_create as sights } from '../../build/Universe/Shared/SectorSights.js';
import { forSector } from '../../build/Universe/Shared/CivilStations.js';
import * as Meshes from '../../build/Engine/Rendering/ProceduralMeshes.js';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';

const { MeshBuilder_$ctor: builder, MeshBuilder__Build: finish, MeshColorModule_rgb: rgb } = Meshes;
// Fable hängt an überladene Methoden eine Prüfsumme, darum die Suche nach dem Anfang des Namens.
const box = Meshes[Object.keys(Meshes).find(name => name.startsWith('MeshBuilder__Box_'))];

// Das Rote Kreuz ist geschützt (§ 125 OWiG), ein weißes Kreuz auf Rot sieht dem Schweizer Wappen
// zu ähnlich. Im Spiel steht dafür das weiße Kreuz auf Grün aus IndustryMeshes.
const red = (r, g, b) => r > 0.3 && g < 0.3 * r && b < 0.3 * r;

/// Formen einer Farbe, die flach in einer Ebene liegen und wie ein Pluszeichen aussehen.
/// Zweimal gezählt, weil eine Ebene genau auf der Grenze zwischen zwei Rasterstufen liegen kann.
const crosses = (mesh, wanted) => Math.max(count(mesh, wanted, 0), count(mesh, wanted, 0.5));
function count({ Vertices: v }, wanted, shift) {
  const planes = new Map();
  let size = 0;
  for (let i = 0; i < v.length; i += 10) size = Math.max(size, Math.abs(v[i]), Math.abs(v[i + 1]), Math.abs(v[i + 2]));
  for (let i = 0; i < v.length; i += 30) {
    if (!wanted(v[i + 6], v[i + 7], v[i + 8])) continue;
    const n = [v[i + 3], v[i + 4], v[i + 5]], t = [0, 10, 20].map(o => [v[i + o], v[i + o + 1], v[i + o + 2]]);
    const d = n[0] * t[0][0] + n[1] * t[0][1] + n[2] * t[0][2];
    const key = [...n.map(c => Math.floor(c * 50 + 0.25 + shift)), Math.floor(d / size * 1500 + 0.25 + shift)].join();
    if (!planes.has(key)) planes.set(key, { n, list: [] });
    planes.get(key).list.push(t);
  }
  let found = 0;
  for (const { n, list } of planes.values()) {
    if (list.length < 4 || list.length > 4000) continue;
    // Zusammenhängende Dreiecke: Ihre Quader berühren sich.
    const ext = list.map(t => [0, 1, 2].map(k => [Math.min(t[0][k], t[1][k], t[2][k]), Math.max(t[0][k], t[1][k], t[2][k])]));
    const seen = new Uint8Array(list.length);
    for (let s = 0; s < list.length; s++) {
      if (seen[s]) continue;
      const group = [s]; seen[s] = 1;
      for (let g = 0; g < group.length; g++) for (let o = 0; o < list.length; o++) {
        if (seen[o]) continue;
        const a = ext[group[g]], b = ext[o], slack = 0.02 * Math.max(...a.map(([x, y]) => y - x));
        if ([0, 1, 2].every(k => a[k][0] <= b[k][1] + slack && b[k][0] <= a[k][1] + slack)) { seen[o] = 1; group.push(o); }
      }
      if (group.length < 4) continue;
      const tris = group.map(g => list[g]);
      // Achsen des Schilds aus einer Kante, dann ein Raster von 15 × 15 Feldern.
      const p = tris[0], edges = [[0, 1], [1, 2], [2, 0]].map(([a, b]) => [0, 1, 2].map(k => p[b][k] - p[a][k])).sort((a, b) => Math.hypot(...a) - Math.hypot(...b));
      const l = Math.hypot(...edges[0]); if (l < 1e-6) continue;
      const x = edges[0].map(c => c / l), y = [n[1] * x[2] - n[2] * x[1], n[2] * x[0] - n[0] * x[2], n[0] * x[1] - n[1] * x[0]];
      const flat = tris.map(t => t.map(q => [q[0] * x[0] + q[1] * x[1] + q[2] * x[2], q[0] * y[0] + q[1] * y[1] + q[2] * y[2]]));
      const us = flat.flat().map(q => q[0]), vs = flat.flat().map(q => q[1]);
      const u0 = Math.min(...us), v0 = Math.min(...vs), w = Math.max(...us) - u0, h = Math.max(...vs) - v0;
      if (w < 1e-6 || h < 1e-6 || w / h > 2.2 || h / w > 2.2) continue;
      const N = 15, on = (i, j) => {
        const a = u0 + (i + 0.5) / N * w, b = v0 + (j + 0.5) / N * h;
        return flat.some(([p, q, r]) => {
          const side = (p, q) => (q[0] - p[0]) * (b - p[1]) - (q[1] - p[1]) * (a - p[0]);
          const s1 = side(p, q), s2 = side(q, r), s3 = side(r, p);
          return s1 >= 0 && s2 >= 0 && s3 >= 0 || s1 <= 0 && s2 <= 0 && s3 <= 0;
        });
      };
      // Bei Scheiben und Achtecken ist das Feld auf halbem Weg zur Ecke gefüllt, beim Kreuz leer.
      const mid = 7, corners = [0, 1, 3, 11, 13, 14], arms = [0, 2, 4, 7, 10, 12, 14];
      if (arms.every(k => on(k, mid) && on(mid, k)) && corners.every(i => corners.every(j => !on(i, j)))) found++;
    }
  }
  return found;
}

/// Alles, was der Aufbau eines Modells in Grafikpuffer schreibt, ohne echte Grafikkarte.
function uploads(build) {
  const meshes = [];
  const gl = new Proxy({}, { get: (_, name) => name === 'bufferData'
    ? (target, data) => { if (data instanceof Float32Array && data.length % 30 === 0) meshes.push({ Vertices: data }); }
    : /^[A-Z]/.test(String(name)) ? 1 : () => ({}) });
  const made = build({ Gl: gl, Lights: {}, Post: {} });
  const force = (o, depth) => {
    if (!o || typeof o !== 'object' || depth > 5 || ArrayBuffer.isView(o)) return;
    if (typeof o.factory === 'function' || 'createdValue' in o || 'isValueCreated' in o) { force(o.Value, depth + 1); return; }
    for (const k of Object.keys(o)) force(o[k], depth + 1);
  };
  force(made, 0);
  return meshes;
}

async function sites() {
  const found = new Map(), root = new URL('../../build/Universe/', import.meta.url);
  const keep = o => { if (o?.Parts && o.Name && Array.isArray(o.Parts)) found.set(o.Name, o); };
  for (const dir of readdirSync(root, { withFileTypes: true })) {
    if (!dir.isDirectory()) continue;
    for (const file of readdirSync(new URL(dir.name + '/', root))) {
      if (!file.endsWith('.js')) continue;
      for (const value of Object.values(await import(new URL(`${dir.name}/${file}`, root))))
        if (Array.isArray(value)) value.forEach(keep); else keep(value);
    }
  }
  for (let i = 0; i < 12; i++) keep(forSector(i));
  return [...found.values()];
}

test('the search recognises a red cross made of boxes and one made of polygons', () => {
  const paint = rgb(0.5, 0.04, 0.03), b = builder();
  box(b, new Vec3(0, 0, 0), new Vec3(5, 14, 1), paint); box(b, new Vec3(0, 0, 0), new Vec3(15, 5, 1), paint);
  assert.ok(crosses(finish(b), red) >= 1);
  const sign = builder();
  Industry.aidSign(sign, new Vec3(3, 2, 1), new Vec3(0.6, 0.8, 0), new Vec3(-0.8, 0.6, 0), new Vec3(0, 0, 1), 4);
  const mesh = finish(sign);
  assert.equal(crosses(mesh, red), 0);
  const { R, G, B } = Industry.aidWhite;
  assert.equal(crosses(mesh, (r, g, b) => Math.abs(r - R) + Math.abs(g - G) + Math.abs(b - B) < 1e-3), 1);
});

test('no ship, station or prop in the game carries a red cross', async () => {
  const all = await sites();
  assert.ok(all.length > 60, `nur ${all.length} Orte gefunden`);
  const models = all.flatMap(site => site.Parts.map(part => [site.Name, part.Mesh()]));
  for (const [name, make] of Object.entries({ Verkehr: traffic, Wahrzeichen: landmarks, Außenorte: outerSites, Fundstellen: pois, Sehenswürdigkeiten: sights }))
    models.push(...uploads(make).map((mesh, i) => [`${name} ${i}`, mesh]));
  models.push(['Transport 07', Rescue.transport()], ['Martha', Rescue.clinic()], ['Druckmodul', Rescue.cabin()]);
  assert.deepEqual(models.filter(([, mesh]) => crosses(mesh, red)).map(([name]) => name), []);
});

test('hospitals and rescue craft show the white cross on green', () => {
  const { R, G, B } = Industry.aidWhite, white = (r, g, b) => Math.abs(r - R) + Math.abs(g - G) + Math.abs(b - B) < 1e-3;
  const signs = site => site.Parts.reduce((sum, part) => sum + crosses(part.Mesh(), white) * part.Copies.length, 0);
  assert.ok(crosses(Rescue.clinic(), white) >= 4, 'Martha');
  assert.ok(signs(forSector(4)) >= 13, 'Klinikzentrum Aesculap');
  assert.ok(signs(forSector(0)) >= 4, 'Rettungsstation Arkona');
});
