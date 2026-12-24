// Eingebackenes Licht der Alien-Rümpfe: Verdeckung und Streulicht der Plasmaadern.
import test from "node:test";
import assert from "node:assert/strict";
import { bake } from "../../build/Ships/Models/XenoLight.js";
import { encode, surface, emissive } from "../../build/Engine/Rendering/Materials.js";
import { PlayerMeshes_models as models } from "../../build/Ships/Models/PlayerMeshes.js";
import { ShipCatalog_hulls as catalog } from "../../build/Ships/ShipCatalog.js";

const PAINT = 0, METAL = 1, GLASS = 2, RUBBER = 3, CHITIN = 4, PLASMA = 5;

/** Waagrechte Platte auf Höhe y aus kleinen Dreiecken, Normale nach oben oder unten. */
function plate(out, y, half, up, color, channel, steps = 12) {
  const at = k => -half + (2 * half * k) / steps;
  for (let i = 0; i < steps; i++) for (let j = 0; j < steps; j++) {
    const a = [at(i), at(j)], b = [at(i + 1), at(j)], c = [at(i + 1), at(j + 1)], d = [at(i), at(j + 1)];
    for (const [x, z] of [a, b, c, a, c, d]) out.push(x, y, z, 0, up, 0, ...color, channel);
  }
}
const mesh = list => ({ Vertices: Float32Array.from(list), Indices: Uint16Array.from({ length: list.length / 10 }, (_, i) => i) });
const corners = m => Array.from({ length: m.Vertices.length / 10 }, (_, i) => Array.from(m.Vertices.slice(i * 10, i * 10 + 10)));
const nearest = (m, x, y, z) => corners(m).reduce((best, v) => {
  const d = Math.hypot(v[0] - x, v[1] - y, v[2] - z);
  return d < best.d ? { d, v } : best;
}, { d: Infinity }).v;

test("covered skin turns dark, open skin keeps its colour", () => {
  const list = [], tone = [0.2, 0.1, 0.05];
  plate(list, 0, 2, 1, tone, encode(CHITIN, 0));
  plate(list, 0.15, 0.7, -1, tone, encode(CHITIN, 0));
  const baked = bake(mesh(list));
  const open = nearest(baked, 1.67, 0, 1.67), covered = nearest(baked, 0, 0, 0);
  assert.ok(open[6] > 0.2 * 0.80, `open skin ${open[6]}`);
  assert.ok(covered[6] < open[6] * 0.55, `covered ${covered[6]} against ${open[6]}`);
  // Ohne Leuchtquelle bleibt der Farbton gleich und nichts glimmt.
  assert.ok(Math.abs(covered[7] / covered[6] - 0.5) < 1e-3);
  assert.ok(emissive(covered[9]) < 1e-6);
});

test("a plasma vein tints the skin beside it and fades with distance", () => {
  const list = [];
  plate(list, 0, 2, 1, [0.05, 0.05, 0.05], encode(CHITIN, 0), 32);
  plate(list, 0.02, 0.12, 1, [0.1, 1.2, 0.5], encode(PLASMA, 0.4), 2);
  const baked = bake(mesh(list));
  const [near, beside, far] = [0.125, 0.25, 1.75].map(x => nearest(baked, x, 0, 0));
  assert.ok(near[7] > 2 * near[6], `green light on grey skin ${near.slice(6, 9)}`);
  assert.ok(emissive(near[9]) > 0.02 && emissive(near[9]) < 0.7, `glow ${emissive(near[9])}`);
  assert.ok(near[7] > beside[7] && beside[7] > far[7], `falloff ${near[7]} ${beside[7]} ${far[7]}`);
  assert.ok(emissive(far[9]) < 1e-4 && Math.abs(far[7] - 0.05) < 1e-3, `far skin ${far.slice(6, 10)}`);
});

test("paint, glass and plasma keep their colours, every class stays what it was", () => {
  const list = [];
  for (const [i, cls] of [PAINT, GLASS, PLASMA, METAL, RUBBER].entries()) plate(list, i * 0.2, 1, 1, [0.4, 0.3, 0.2], encode(cls, cls === PAINT ? 0 : 0.2), 3);
  const before = corners(mesh(list)), after = corners(bake(mesh(list)));
  assert.equal(after.length, before.length);
  after.forEach((v, i) => {
    assert.equal(surface(v[9]), surface(before[i][9]));
    assert.deepEqual(v.slice(0, 6), before[i].slice(0, 6), "shape untouched");
    if ([PAINT, GLASS, PLASMA].includes(surface(v[9]))) assert.deepEqual(v, before[i]);
  });
});

test("the five alien hulls carry finite light, mirrored on both sides", () => {
  for (const name of ["khar-vulkath", "zhir-ikath", "mhor-ghalath", "skir-uzath", "nesh-arakath", "vrak-ghulath"]) {
    const v = models[catalog.findIndex(hull => hull.Art === name)]().Vertices;
    const peaks = [];
    let lit = 0, port = 0, starboard = 0;
    for (let i = 0; i < v.length; i += 10) {
      assert.ok([6, 7, 8, 9].every(k => Number.isFinite(v[i + k])) && Math.min(v[i + 6], v[i + 7], v[i + 8]) >= 0, `${name} vertex ${i / 10}`);
      if (surface(v[i + 9]) !== CHITIN) continue;
      const peak = Math.max(v[i + 6], v[i + 7], v[i + 8]);
      peaks.push(peak);
      if (emissive(v[i + 9]) > 0.05) lit++;
      if (v[i] < -0.05) port += peak; else if (v[i] > 0.05) starboard += peak;
    }
    // Ein Zehntel der Ecken liegt im Schatten: nicht halb so hell wie die mittlere Haut.
    peaks.sort((a, b) => a - b);
    const [shade, middle] = [0.1, 0.5].map(share => peaks[Math.floor(share * peaks.length)]);
    assert.ok(shade < middle * 0.5, `${name}: shade ${shade}, middle ${middle}`);
    assert.ok(lit > peaks.length * 0.01, `${name}: ${lit} of ${peaks.length} corners catch the glow`);
    assert.ok(Math.abs(port / starboard - 1) < 0.08, `${name}: port ${port} starboard ${starboard}`);
  }
});
