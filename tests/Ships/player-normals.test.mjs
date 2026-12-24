import test from "node:test";
import assert from "node:assert/strict";
import {
  PlayerMeshes_sparrow as sparrow, PlayerMeshes_sparrowHull as sparrowHull,
  PlayerMeshes_cutter as cutter, PlayerMeshes_cutterHull as cutterHull,
  PlayerMeshes_hauler as hauler, PlayerMeshes_haulerHull as haulerHull,
  PlayerMeshes_kingfisher as kingfisher, PlayerMeshes_kingfisherHull as kingfisherHull,
  PlayerMeshes_stormFalcon as stormFalcon, PlayerMeshes_stormHull as stormHull,
  PlayerMeshes_sozialraupe as sozialraupe, PlayerMeshes_raupeHull as raupeHull,
  PlayerMeshes_bomber as bomber, PlayerMeshes_bomberHull as bomberHull,
  PlayerMeshes_daaVertexCounts as daaVertexCounts,
} from "../../build/Ships/Models/PlayerMeshes.js";
import { model as khar } from "../../build/Ships/Models/KharMesh.js";
import { model as zhir } from "../../build/Ships/Models/ZhirMesh.js";
import { model as mhor } from "../../build/Ships/Models/MhorMesh.js";
import { model as skir } from "../../build/Ships/Models/SkirMesh.js";
import { model as nesh } from "../../build/Ships/Models/NeshMesh.js";
import { model as vrak } from "../../build/Ships/Models/VrakMesh.js";
import {
  PlayerNormals_smoothRange as smoothRange, PlayerNormals_hardEdgeDegrees as hardEdgeDegrees,
  PlayerNormals_roundedSection as roundedSection, PlayerNormals_wideSection as wideSection,
} from "../../build/Ships/Models/PlayerNormals.js";
import {
  ShipHardpoints_playerGunLeft as gunLeft, ShipHardpoints_playerGunRight as gunRight,
  ShipHardpoints_daaMainLeft as daaMainLeft, ShipHardpoints_daaMainRight as daaMainRight,
  ShipHardpoints_daaGunLeft as daaGunLeft, ShipHardpoints_daaGunRight as daaGunRight,
  ShipHardpoints_raupeGunLeft as raupeGunLeft, ShipHardpoints_raupeGunRight as raupeGunRight,
} from "../../build/Engine/Rendering/ProceduralMeshes.js";
import { surface } from "../../build/Engine/Rendering/Materials.js";

/** Surface class of bare steel (Materials.Metal). */
const metal = 1;

const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const unit = (a) => { const l = Math.hypot(...a); return l > 0 ? a.map((x) => x / l) : a; };
const degrees = (a, b) => Math.acos(Math.max(-1, Math.min(1, dot(unit(a), unit(b))))) * 180 / Math.PI;

/** Every vertex with position, stored normal, the normal and centre of its triangle. */
const vertices = (mesh) => {
  const v = mesh.Vertices, list = [];
  for (let i = 0; i < v.length / 10; i += 3) {
    const p = [0, 1, 2].map((k) => [v[(i + k) * 10], v[(i + k) * 10 + 1], v[(i + k) * 10 + 2]]);
    const face = unit(cross(sub(p[1], p[0]), sub(p[2], p[0])));
    const c = [0, 1, 2].map((k) => (p[0][k] + p[1][k] + p[2][k]) / 3);
    for (let k = 0; k < 3; k++) {
      const at = (i + k) * 10;
      list.push({ p: p[k], n: [v[at + 3], v[at + 4], v[at + 5]], face, c, tri: i / 3, key: p[k].join("|") });
    }
  }
  return list;
};

/** Flat-shaded mesh data in the MeshBuilder layout from triangles wound counter-clockwise. */
const meshOf = (tris) => {
  const data = new Float32Array(tris.length * 30);
  tris.forEach((tri, t) => {
    const n = unit(cross(sub(tri[1], tri[0]), sub(tri[2], tri[0])));
    tri.forEach((p, k) => data.set([...p, ...n, 0.3, 0.3, 0.3, 0], (t * 3 + k) * 10));
  });
  return { Vertices: data, Indices: Uint16Array.from({ length: tris.length * 3 }, (_, i) => i) };
};

/** Axis-aligned box as twelve outward triangles. */
const boxTriangles = ([cx, cy, cz], [hx, hy, hz]) => {
  const corner = (sx, sy, sz) => [cx + sx * hx, cy + sy * hy, cz + sz * hz];
  const quads = [
    [corner(-1, -1, 1), corner(1, -1, 1), corner(1, 1, 1), corner(-1, 1, 1)],
    [corner(1, -1, -1), corner(-1, -1, -1), corner(-1, 1, -1), corner(1, 1, -1)],
    [corner(1, -1, 1), corner(1, -1, -1), corner(1, 1, -1), corner(1, 1, 1)],
    [corner(-1, -1, -1), corner(-1, -1, 1), corner(-1, 1, 1), corner(-1, 1, -1)],
    [corner(-1, 1, 1), corner(1, 1, 1), corner(1, 1, -1), corner(-1, 1, -1)],
    [corner(-1, -1, -1), corner(1, -1, -1), corner(1, -1, 1), corner(-1, -1, 1)],
  ];
  return quads.flatMap(([a, b, c, d]) => [[a, b, c], [a, c, d]]);
};

const mesh = sparrow();
const all = vertices(mesh);
/** Region test on the triangle centre, mirrored to both sides. */
const inBox = ([x, y, z], [x0, x1], [y0, y1], [z0, z1]) => Math.abs(x) >= x0 && Math.abs(x) <= x1 && y >= y0 && y <= y1 && z >= z0 && z <= z1;
/** Smoothed vertices carry a normal that differs from their own facet. */
const smoothed = (v) => degrees(v.n, v.face) > 0.5;

/** Pairs of vertices that share a position, with the angle between their faces. */
const sharedPairs = (list) => {
  const groups = new Map();
  for (const vertex of list) (groups.get(vertex.key) ?? groups.set(vertex.key, []).get(vertex.key)).push(vertex);
  const pairs = [];
  for (const group of groups.values()) {
    for (let i = 0; i < group.length; i++) for (let j = i + 1; j < group.length; j++) {
      if (group[i].tri !== group[j].tri) pairs.push([group[i], group[j], degrees(group[i].face, group[j].face)]);
    }
  }
  return pairs;
};

test("the Sparrow stays one 16-bit mesh", (t) => {
  const count = mesh.Vertices.length / 10;
  t.diagnostic(`Sperber: ${count} Vertices`);
  assert.ok(count < 65535, `${count} vertices`);
  assert.equal(mesh.Indices.length, count);
});

test("deck plates of the Sparrow keep exactly their plane normal", () => {
  // Aft deck on the keel and the deck of both nacelles between saddle and shield sockets.
  const decks = all.filter((v) => v.face[1] > 0.94 &&
    (inBox(v.c, [0, 0.2], [0.28, 0.32], [1.42, 1.74]) || inBox(v.c, [0.45, 0.80], [0.25, 0.275], [1.0, 1.55])));
  assert.ok(decks.length >= 24, `${decks.length} deck vertices`);
  for (const v of decks) assert.ok(Math.hypot(...sub(v.n, v.face)) < 1e-5, `deck normal at ${v.p} leans ${degrees(v.n, v.face)}°`);
});

test("normals run on across the shoulder strips without a facet step", () => {
  // Upper shoulders of the keel aft of the saddle and the outer shoulders of both nacelles.
  const shoulders = all.filter((v) => inBox(v.c, [0.20, 0.33], [0.15, 0.32], [1.35, 1.70]) ||
    inBox(v.c, [0.83, 0.94], [0.10, 0.27], [1.00, 1.50]));
  // Curved plate tops carry profile normals instead of their facet normal.
  const curved = shoulders.filter(smoothed);
  assert.ok(curved.length >= 40, `${curved.length} vertices with profile normals`);
  for (const v of curved) assert.ok(degrees(v.n, v.face) < 30, `profile normal ${degrees(v.n, v.face)}° off its strip`);
  const seams = sharedPairs(curved).filter(([, , angle]) => angle > 3 && angle < 40);
  assert.ok(seams.length >= 8, `${seams.length} strip seams`);
  for (const [a, b] of seams) assert.ok(Math.hypot(...sub(a.n, b.n)) < 1e-5, `step of ${degrees(a.n, b.n)}° at ${a.p}`);
});

/** Round parts: smooth within a part, hard across edges of 45° and more. */
const checkRound = (label, list) => {
  const pairs = sharedPairs(list);
  const soft = pairs.filter(([a, b, angle]) => angle > 3 && angle < 30 && smoothed(a) && smoothed(b));
  assert.ok(soft.length >= 24, `${label}: ${soft.length} smooth seams`);
  for (const [a, b] of soft) assert.ok(Math.hypot(...sub(a.n, b.n)) < 1e-4, `${label}: step of ${degrees(a.n, b.n)}° at ${a.p}`);
  const hard = pairs.filter(([, , angle]) => angle >= hardEdgeDegrees + 5);
  assert.ok(hard.length >= 12, `${label}: ${hard.length} hard edges`);
  for (const [a, b, angle] of hard) assert.ok(degrees(a.n, b.n) > 30, `${label}: ${angle}° edge softened to ${degrees(a.n, b.n)}°`);
};

test("the nozzles are smooth and keep a hard lip", () => {
  for (const [engine, radius] of sparrowHull.Engines) {
    const radial = (p) => Math.hypot(p[0] - engine.X, p[1] - engine.Y);
    checkRound("nozzle", all.filter((v) => v.c[2] > engine.Z - radius * 0.9 && v.c[2] <= engine.Z + 1e-6 &&
      radial(v.c) > radius * 0.85 && radial(v.c) < radius * 1.02));
  }
});

test("the laser mounts are smooth around their barrel", () => {
  for (const gun of [gunLeft, gunRight]) {
    const radial = (p) => Math.hypot(p[0] - gun.X, p[1] - gun.Y);
    // Muzzle crown, barrel and the front of the jacket, ahead of the cradle under the wing.
    checkRound("laser", all.filter((v) => v.c[2] >= gun.Z - 1e-6 && v.c[2] < gun.Z + 0.70 && radial(v.c) < 0.0805));
  }
});

// ---------------------------------------------------------------------------------------
//  The other three series hulls of the kit: same checks as the Sparrow, with regions on
//  their own decks, shoulders and drums. Regions test the triangle centre, mirrored.
// ---------------------------------------------------------------------------------------

const series = [
  {
    name: "Kutter", build: cutter, hull: cutterHull,
    // Aft keel deck behind the saddle and the decks of both engine cowls. `tris` is the least
    // number of deck triangles on each side; `normal` is the design normal of the deck.
    decks: [
      { label: "aft keel deck", region: [[0, 0.18], [0.24, 0.28], [1.35, 1.75]], tris: 1, normal: [0, 1, 0] },
      { label: "cowl deck", region: [[0.40, 0.85], [0.355, 0.372], [0.32, 1.00]], tris: 4, normal: [0, 1, 0] },
    ],
    // Upper shoulders of the aft keel and the outer shoulders of both cowls.
    shoulders: [[[0.20, 0.33], [0.12, 0.28], [1.35, 1.70]], [[0.86, 0.96], [0.19, 0.38], [0.35, 1.00]]],
    // Per shoulder region: which way the strips face (1 outboard, -1 inboard), the least number of
    // strip triangles and of seams between neighbouring strips on each side.
    strips: [{ label: "aft keel shoulder", facing: 1, tris: 6, seams: 8 },
      { label: "cowl shoulder", facing: 1, tris: 12, seams: 16 }],
    // Winch drum and the elbow joint of the salvage crane, both along X.
    drums: [{ label: "winch", centre: [1.64, 0.28, 0.98], radius: 0.105, half: 0.17 },
      { label: "crane elbow", centre: [1.64, 0.85, 0.37], radius: 0.084, half: 0.19 }],
  },
  {
    name: "Lastkahn", build: hauler, hull: haulerHull,
    // Narrow flat deck of both outer rails ahead of the heat exchangers.
    decks: [{ label: "rail deck", region: [[1.63, 1.81], [0.19, 0.22], [-2.10, 0.65]], tris: 6, normal: [0, 1, 0] }],
    // Wide outer shoulders of the rails.
    shoulders: [[[1.80, 1.945], [-0.03, 0.22], [-1.80, 0.65]]],
    // Four of the five strips lie inside the region on three plates; the flank strip ends just outside.
    strips: [{ label: "rail shoulder", facing: 1, tris: 24, seams: 36 }],
    // Hoist drums of both portal trolleys.
    drums: [{ label: "port trolley", centre: [-0.84, 0.681, -1.005], radius: 0.083, half: 0.13 },
      { label: "starboard trolley", centre: [0.84, 0.681, -0.175], radius: 0.083, half: 0.13 }],
  },
  {
    name: "Eisvogel", build: kingfisher, hull: kingfisherHull,
    // Freight deck of both skids.
    decks: [{ label: "freight deck", region: [[1.20, 1.52], [0.39, 0.43], [-0.70, 0.85]], tris: 4, normal: [0, 1, 0] }],
    // Wide outer and inner shoulders of the skids along the freight deck.
    shoulders: [[[1.57, 1.815], [0.11, 0.42], [-0.70, 0.85]], [[0.90, 1.15], [0.11, 0.42], [-0.70, 0.85]]],
    // Outboard four strips on two full plates; inboard all five.
    strips: [{ label: "outer skid shoulder", facing: 1, tris: 16, seams: 24 },
      { label: "inner skid shoulder", facing: -1, tris: 20, seams: 32 }],
    drums: [],
  },
];

/** Colours of seams, the bare hull core under the plates and of rust and soot runs (PlayerMeshes). */
const unpainted = [[0.030, 0.036, 0.042], [0.042, 0.038, 0.034], [0.20, 0.080, 0.038]];

/** Every triangle with its corners, stored normals, face normal, centre and colour. */
const triangleList = (mesh) => {
  const v = mesh.Vertices, list = [];
  for (let i = 0; i < v.length / 10; i += 3) {
    const corners = [0, 1, 2].map((k) => {
      const at = (i + k) * 10;
      return { p: [v[at], v[at + 1], v[at + 2]], n: [v[at + 3], v[at + 4], v[at + 5]] };
    });
    const p = corners.map((corner) => corner.p);
    const face = unit(cross(sub(p[1], p[0]), sub(p[2], p[0])));
    const c = [0, 1, 2].map((k) => (p[0][k] + p[1][k] + p[2][k]) / 3);
    const colour = [v[i * 10 + 6], v[i * 10 + 7], v[i * 10 + 8], v[i * 10 + 9]];
    list.push({ corners, face, c, colour, tri: i / 3 });
  }
  return list;
};
// The four series ships have bare metal bevels around their plates; those keep their facet normal.
const isUnpainted = ({ colour }) => surface(colour[3]) === metal || colour[3] === 0 &&
  unpainted.some((rgb) => rgb.every((x, k) => Math.abs(colour[k] - x) < 1e-6));
/** Side of the hull a triangle lies on (-1 port, 1 starboard). */
const sideOf = (c) => (c[0] < 0 ? -1 : 1);

for (const { name, build, hull, decks, shoulders, strips, drums } of series) {
  const own = build();
  const list = vertices(own);
  const tris = triangleList(own);

  test(`the ${name} stays one 16-bit mesh`, (t) => {
    const count = own.Vertices.length / 10;
    t.diagnostic(`${name}: ${count} Vertices`);
    assert.ok(count < 65535, `${count} vertices`);
    assert.equal(own.Indices.length, count);
  });

  test(`every deck region of the ${name} is flat on both sides with its design normal`, () => {
    let total = 0;
    for (const { label, region, tris: least, normal } of decks) {
      for (const side of [-1, 1]) {
        const flat = tris.filter((t) => t.face[1] > 0.94 && sideOf(t.c) === side && inBox(t.c, ...region));
        const where = `${name} ${label} ${side < 0 ? "port" : "starboard"}`;
        assert.ok(flat.length >= least, `${where}: ${flat.length} deck triangles, at least ${least}`);
        for (const t of flat) {
          assert.ok(degrees(t.face, normal) < 0.5, `${where}: deck at ${t.c} tilts ${degrees(t.face, normal)}° off its design normal`);
          for (const { p, n } of t.corners) {
            assert.ok(Math.hypot(...sub(n, t.face)) < 1e-5, `${where}: deck normal at ${p} leans ${degrees(n, t.face)}°`);
          }
        }
        total += flat.length * 3;
      }
    }
    assert.ok(total >= 24, `${total} deck vertices`);
  });

  test(`the shoulder strips of the ${name} carry profile normals on every region and side`, () => {
    // The strips are found by their slope alone: painted triangles in the region that face
    // between deck and flank, outboard or inboard as the region says. Seams, the bare core
    // under the plates and rust runs are not strips. No filter on the stored normals.
    shoulders.forEach((region, r) => {
      const { label, facing, tris: least, seams: leastSeams } = strips[r];
      for (const side of [-1, 1]) {
        const where = `${name} ${label} ${side < 0 ? "port" : "starboard"}`;
        const strip = tris.filter((t) => {
          if (sideOf(t.c) !== side || !inBox(t.c, ...region) || isUnpainted(t)) return false;
          const slope = degrees(t.face, [0, 1, 0]);
          return slope > 4 && slope < 88 && Math.abs(t.face[2]) < 0.3 && Math.sign(t.face[0]) === facing * side;
        });
        assert.ok(strip.length >= least, `${where}: ${strip.length} strip triangles, at least ${least}`);
        const corners = strip.flatMap((t) => t.corners.map(({ p, n }) => ({ p, n, face: t.face, tri: t.tri, key: p.join("|") })));
        for (const v of corners) {
          const off = degrees(v.n, v.face);
          assert.ok(off > 0.5, `${where}: flat facet normal at ${v.p}, the strip has no profile normal`);
          assert.ok(off < 30, `${where}: profile normal ${off}° off its strip at ${v.p}`);
        }
        const seams = sharedPairs(corners).filter(([, , angle]) => angle > 3 && angle < 40);
        assert.ok(seams.length >= leastSeams, `${where}: ${seams.length} strip seams, at least ${leastSeams}`);
        for (const [a, b] of seams) assert.ok(Math.hypot(...sub(a.n, b.n)) < 1e-5, `${where}: step of ${degrees(a.n, b.n)}° at ${a.p}`);
      }
    });
  });

  test(`normals run on across the shoulder strips of the ${name}`, () => {
    const curved = list.filter((v) => shoulders.some((region) => inBox(v.c, ...region))).filter(smoothed);
    assert.ok(curved.length >= 40, `${curved.length} vertices with profile normals`);
    for (const v of curved) assert.ok(degrees(v.n, v.face) < 30, `profile normal ${degrees(v.n, v.face)}° off its strip`);
    const seams = sharedPairs(curved).filter(([, , angle]) => angle > 3 && angle < 40);
    assert.ok(seams.length >= 8, `${seams.length} strip seams`);
    for (const [a, b] of seams) assert.ok(Math.hypot(...sub(a.n, b.n)) < 1e-5, `step of ${degrees(a.n, b.n)}° at ${a.p}`);
  });

  test(`the nozzles and laser mounts of the ${name} are smooth with hard lips`, () => {
    for (const [engine, radius] of hull.Engines) {
      const radial = (p) => Math.hypot(p[0] - engine.X, p[1] - engine.Y);
      checkRound(`${name} nozzle`, list.filter((v) => v.c[2] > engine.Z - radius * 0.9 && v.c[2] <= engine.Z + 1e-6 &&
        radial(v.c) > radius * 0.85 && radial(v.c) < radius * 1.02));
    }
    for (const gun of [gunLeft, gunRight]) {
      const radial = (p) => Math.hypot(p[0] - gun.X, p[1] - gun.Y);
      checkRound(`${name} laser`, list.filter((v) => v.c[2] >= gun.Z - 1e-6 && v.c[2] < gun.Z + 0.70 && radial(v.c) < 0.0805));
    }
  });

  if (drums.length > 0) {
    test(`the drums of the ${name} are smooth around and hard at their rims`, () => {
      for (const { label, centre, radius, half } of drums) {
        // Every vertex on the drum skin or on the rim of its end discs (positions, not centres).
        const onDrum = list.filter((v) => Math.abs(Math.hypot(v.p[1] - centre[1], v.p[2] - centre[2]) - radius) < 1e-3 &&
          Math.abs(v.p[0] - centre[0]) <= half + 1e-4);
        checkRound(`${name} ${label}`, onDrum);
      }
    });
  }
}

// ---------------------------------------------------------------------------------------
//  The two DAA hulls (kit class II) and the Kepler bomber (kit class I): ring drives, round
//  nozzles and gun jackets are smoothed by the post-pass and keep their hard steps.
// ---------------------------------------------------------------------------------------

const fleet = [["Kutter", cutter], ["Lastkahn", hauler], ["Sperber", sparrow], ["Eisvogel", kingfisher],
  ["Sturmfalke", stormFalcon], ["Sozialraupe", sozialraupe], ["Khar-Vulkath", khar], ["Zhir-Ikath", zhir], ["Mhor-Ghalath", mhor], ["Skir-Uzath", skir], ["Nesh-Arakath", nesh], ["Vrak-Ghulath", vrak], ["Kepler-Bomber", bomber]];

test("all player hulls stay single 16-bit meshes", (t) => {
  // The two DAA hulls report their count before Build, which refuses more than 16-bit indices.
  const [storm, raupe] = daaVertexCounts();
  t.diagnostic(`vor dem Bauen: Sturmfalke ${storm}, Sozialraupe ${raupe} Vertices`);
  assert.ok(storm < 65535 && raupe < 65535, `Sturmfalke ${storm}, Sozialraupe ${raupe} vertices`);
  for (const [name, build] of fleet) {
    const own = build();
    const count = own.Vertices.length / 10;
    t.diagnostic(`${name}: ${count} Vertices`);
    assert.ok(count < 65535, `${name}: ${count} vertices`);
    assert.equal(own.Indices.length, count, `${name}: one index per vertex`);
  }
});

/** Lip, light ring and wall of a ring drive exit (PlayerKit.ringNozzle), without the rear turbine. */
const ringDrive = (list, engine, radius) => {
  const radial = (p) => Math.hypot(p[0] - engine.X, p[1] - engine.Y);
  return list.filter((v) => v.c[2] >= engine.Z - radius * 0.25 && v.c[2] <= engine.Z + 1e-6 &&
    radial(v.c) > radius * 0.69 && radial(v.c) < radius * 0.96);
};
/** Jacket and clamp collars behind an octagonal muzzle bore (PlayerKit.gunBore). */
const gunJacket = (list, gun) => list.filter((v) => v.c[2] >= gun.Z + 0.40 && v.c[2] <= gun.Z + 1.20 &&
  Math.hypot(v.c[0] - gun.X, v.c[1] - gun.Y) < 0.36);
/** Shell and lip of a round kit nozzle, as on the series hulls. */
const roundNozzle = (list, engine, radius) => {
  const radial = (p) => Math.hypot(p[0] - engine.X, p[1] - engine.Y);
  return list.filter((v) => v.c[2] > engine.Z - radius * 0.9 && v.c[2] <= engine.Z + 1e-6 &&
    radial(v.c) > radius * 0.85 && radial(v.c) < radius * 1.02);
};

test("the Sturmfalke ring drives, stern nozzles and gun jackets are smooth with hard steps", () => {
  const list = vertices(stormFalcon());
  stormHull.Engines.forEach(([engine, radius], i) => {
    if (i < 2) checkRound(`Sturmfalke ring drive ${i}`, ringDrive(list, engine, radius));
    else checkRound(`Sturmfalke stern nozzle ${i}`, roundNozzle(list, engine, radius));
  });
  for (const gun of [daaMainLeft, daaMainRight, daaGunLeft, daaGunRight]) checkRound("Sturmfalke gun jacket", gunJacket(list, gun));
});

test("the Sozialraupe ring drives and gun jackets are smooth with hard steps", () => {
  const list = vertices(sozialraupe());
  raupeHull.Engines.forEach(([engine, radius], i) => checkRound(`Sozialraupe ring drive ${i}`, ringDrive(list, engine, radius)));
  for (const gun of [raupeGunLeft, raupeGunRight]) checkRound("Sozialraupe gun jacket", gunJacket(list, gun));
});

test("the Kepler bomber carries the round kit nozzles and laser mounts", () => {
  const list = vertices(bomber());
  for (const [engine, radius] of bomberHull.Engines) checkRound("bomber nozzle", roundNozzle(list, engine, radius));
  for (const gun of [gunLeft, gunRight]) {
    const radial = (p) => Math.hypot(p[0] - gun.X, p[1] - gun.Y);
    checkRound("bomber laser", list.filter((v) => v.c[2] >= gun.Z - 1e-6 && v.c[2] < gun.Z + 0.70 && radial(v.c) < 0.0805));
  }
});

// ---------------------------------------------------------------------------------------
//  Shoulder plates of the DAA hulls and the bomber: curved plate tops carry profile normals
//  that turn across the plate, decks stay flat. Regions test the triangle centre, mirrored.
// ---------------------------------------------------------------------------------------

/** Curved plate tops in a region on both sides: profile normals within 30° of their facet,
 *  at least `turning` triangles per side whose corner normals spread by more than 5°. */
const checkShoulder = (label, list, region, turning) => {
  for (const side of [-1, 1]) {
    const where = `${label} ${side < 0 ? "port" : "starboard"}`;
    const curved = list.filter((v) => Math.sign(v.c[0]) === side && inBox(v.c, ...region) && smoothed(v));
    assert.ok(curved.length >= 3 * turning, `${where}: ${curved.length} vertices with profile normals`);
    for (const v of curved) assert.ok(degrees(v.n, v.face) < 30, `${where}: profile normal ${degrees(v.n, v.face)}° off its plate`);
    const byTriangle = new Map();
    for (const v of curved) (byTriangle.get(v.tri) ?? byTriangle.set(v.tri, []).get(v.tri)).push(v);
    const turned = [...byTriangle.values()].filter((corners) => corners.length === 3 &&
      Math.max(...corners.map((a) => Math.max(...corners.map((b) => degrees(a.n, b.n))))) > 5);
    assert.ok(turned.length >= turning, `${where}: ${turned.length} plate triangles whose normals turn across the plate`);
  }
};

test("the Sturmfalke shoulders, belt and nacelle crown carry profile normals, its deck stays flat", () => {
  const list = vertices(stormFalcon());
  // Belt and bilge plates of the twin keel shells between bridge and gun housing.
  checkShoulder("Sturmfalke keel shell", list, [[2.9, 3.5], [-1.2, 0.15], [-3.2, -2.2]], 2);
  // Plate crown of the thrust chamber on both ring drives.
  const [engine] = stormHull.Engines[1];
  checkShoulder("Sturmfalke thrust chamber", list, [[engine.X - 1.6, engine.X + 1.6], [engine.Y - 1.6, engine.Y + 1.6],
    [engine.Z - 1.25, engine.Z - 0.74]], 8);
  // Upper deck plates of the keel shells keep exactly their plane normal.
  const tris = triangleList(stormFalcon());
  for (const side of [-1, 1]) {
    const deck = tris.filter((t) => t.face[1] > 0.94 && sideOf(t.c) === side && inBox(t.c, [1.0, 1.85], [1.0, 1.3], [1.5, 2.7]));
    assert.ok(deck.length >= 2, `${deck.length} deck triangles`);
    for (const t of deck) for (const { p, n } of t.corners) {
      assert.ok(Math.hypot(...sub(n, t.face)) < 1e-5, `Sturmfalke deck normal at ${p} leans ${degrees(n, t.face)}°`);
    }
  }
});

test("the Sozialraupe module band carries radial profile normals", () => {
  // Middle cargo module, upper flank between window row and roof.
  checkShoulder("Sozialraupe module", vertices(sozialraupe()), [[1.2, 2.6], [0.3, 2.2], [0.6, 2.6]], 4);
});

test("the Kepler bomber sponson nose and shoulders carry profile normals", () => {
  const list = vertices(bomber());
  // Yellow nose cap of the rim sponsons, upper outer shoulder.
  checkShoulder("bomber sponson nose", list, [[2.24, 2.40], [-0.05, 0.25], [-0.94, -0.58]], 4);
  const curved = list.filter((v) => inBox(v.c, [2.24, 2.40], [-0.05, 0.25], [-0.94, -0.58]) && smoothed(v));
  const seams = sharedPairs(curved).filter(([, , angle]) => angle > 3 && angle < 40);
  assert.ok(seams.length >= 8, `${seams.length} strip seams on the sponson nose`);
  for (const [a, b] of seams) assert.ok(Math.hypot(...sub(a.n, b.n)) < 1e-5, `step of ${degrees(a.n, b.n)}° at ${a.p}`);
});

test("the wide shoulder keeps deck height, width and keel and only widens the rounding", () => {
  const [x, z, width, bottom, top] = [1.72, -0.5, 0.22, -0.32, 0.20];
  const wide = wideSection(x, z, width, bottom, top), plain = roundedSection(x, z, width, bottom, top);
  for (const profile of [wide, plain]) {
    assert.equal(profile.Zones.length, 8, "eight logical zones");
    const xs = profile.Points.map((p) => p.X), ys = profile.Points.map((p) => p.Y);
    assert.ok(Math.abs(Math.max(...ys) - top) < 1e-9 && Math.abs(Math.min(...ys) - bottom) < 1e-9, "deck and keel height");
    assert.ok(Math.abs(Math.max(...xs) - (x + width)) < 1e-9 && Math.abs(Math.min(...xs) - (x - width)) < 1e-9, "full width");
    for (const p of profile.Points) assert.equal(p.Z, z);
  }
  // The flat deck is narrower, so the shoulder takes more of the width and has more strips.
  const deckHalf = (profile) => profile.Points[profile.Zones[0][1]].X - x;
  assert.ok(deckHalf(wide) < 0.7 * deckHalf(plain), `wide deck ${deckHalf(wide)} m against ${deckHalf(plain)} m`);
  assert.ok(wide.Zones[1].length > plain.Zones[1].length, "more shoulder strips");
  // Normals turn steadily from the deck to the flank across the shoulder.
  // Zones are typed integer arrays; Array.from keeps the angles as floats.
  const turn = Array.from(wide.Zones[1], (i) => Math.atan2(wide.Normals[i].X, wide.Normals[i].Y));
  for (let k = 1; k < turn.length; k++) assert.ok(turn[k] > turn[k - 1], "shoulder normals turn outward");
  assert.ok(Math.abs(turn[0]) < 1e-9 && Math.abs(turn[turn.length - 1] - Math.PI / 2) < 1e-9);
});

test("the smoothing pass keeps a box flat and only rounds gentle bends", () => {
  const flat = meshOf(boxTriangles([0.2, -0.1, 0.4], [1.0, 0.5, 0.25]));
  const before = Array.from(flat.Vertices);
  smoothRange(flat, 0, before.length / 10);
  assert.equal(flat.Vertices.length, before.length, "vertex count unchanged");
  for (const v of vertices(flat)) assert.ok(Math.hypot(...sub(v.n, v.face)) < 1e-6, `box normal bent at ${v.p}`);
  for (let i = 0; i < before.length; i += 10) {
    for (const k of [0, 1, 2, 6, 7, 8, 9]) assert.equal(flat.Vertices[i + k], before[i + k]);
  }
  // Two strips folded by 30° become one soft surface; a 60° fold stays a hard edge.
  for (const [fold, smooth] of [[30, true], [60, false]]) {
    const a = fold * Math.PI / 180;
    const [e0, e1, f0, f1] = [[0, 0, 0], [0, 0, 1], [1, 0, 0], [1, 0, 1]];
    const [b0, b1] = [[-Math.cos(a), Math.sin(a), 0], [-Math.cos(a), Math.sin(a), 1]];
    const strip = meshOf([[e0, e1, f1], [e0, f1, f0], [b0, b1, e1], [b0, e1, e0]]);
    smoothRange(strip, 0, strip.Vertices.length / 10);
    for (const z of [0, 1]) {
      const corner = vertices(strip).filter((v) => Math.abs(v.p[0]) < 1e-9 && Math.abs(v.p[1]) < 1e-9 && v.p[2] === z);
      assert.ok(corner.length >= 2, `${fold}° fold: both strips meet at z=${z}`);
      const spread = Math.max(...corner.map((v) => degrees(v.n, corner[0].n)));
      if (smooth) assert.ok(spread < 1e-3, `${fold}° fold: normals differ by ${spread}°`);
      else assert.ok(spread > fold - 1, `${fold}° fold was softened to ${spread}°`);
    }
  }
});

test("an edge of exactly 45° stays hard", () => {
  // Integer corners: the raw face normals are (-3, 0, 0) and (-3, -3, 0).
  const [e0, e1] = [[0, 0, 0], [0, 0, 1]];
  const fold = meshOf([[e0, e1, [0, 3, 0]], [e1, e0, [3, -3, 0]]]);
  const faces = vertices(fold).map((v) => v.face);
  assert.ok(Math.abs(degrees(faces[0], faces[3]) - hardEdgeDegrees) < 1e-9, "the fold is exactly 45°");
  smoothRange(fold, 0, fold.Vertices.length / 10);
  for (const v of vertices(fold)) assert.ok(Math.hypot(...sub(v.n, v.face)) < 1e-6, `45° edge softened at ${v.p}`);
});

test("soft bends around a corner share one normal", () => {
  // Three faces meet at the origin with normals at 0°, 40° and 80°. The 0°/40° and 40°/80°
  // pairs share edges under 45°, so all three form one smoothing group; 0° and 80° only touch.
  const n = (deg) => [Math.cos(deg * Math.PI / 180), Math.sin(deg * Math.PI / 180), 0];
  const d = (deg) => [-Math.sin(deg * Math.PI / 180), Math.cos(deg * Math.PI / 180), 0];
  const [o, up, down] = [[0, 0, 0], [0, 0, 1], [0, 0, -1]];
  const fan = meshOf([[o, d(0), up], [o, d(40), up], [o, down, d(40)], [o, down, d(80)]]);
  const before = vertices(fan);
  [0, 40, 40, 80].forEach((deg, t) => assert.ok(degrees(before[t * 3].face, n(deg)) < 1e-4, `face ${t} at ${deg}°`));
  smoothRange(fan, 0, fan.Vertices.length / 10);
  const corner = vertices(fan).filter((v) => v.p.every((x) => x === 0));
  assert.equal(corner.length, 4);
  for (const v of corner) assert.ok(degrees(v.n, n(40)) < 1e-3, `corner normal ${degrees(v.n, n(40))}° off the group mean`);
});

test("two soft bends cannot weld the ends of a hard edge together", () => {
  // A closed fan with 35°, 30° and 45° between neighbouring face normals.
  const cos = (a) => Math.cos(a * Math.PI / 180);
  const x = (cos(30) - cos(35) * cos(45)) / cos(45);
  const a = [0, 0, 1], b = [x, Math.sqrt(cos(55) ** 2 - x * x), cos(35)], c = [cos(45), 0, cos(45)];
  const o = [0, 0, 0], ab = unit(cross(a, b)), bc = unit(cross(b, c)), ca = unit(cross(c, a));
  const fan = meshOf([[o, ca, ab], [o, ab, bc], [o, bc, ca]]);
  const faces = vertices(fan).filter((_, j) => j % 3 === 0).map((v) => v.face);
  for (const [j, angle] of [35, 30, 45].entries()) {
    assert.ok(Math.abs(degrees(faces[j], faces[(j + 1) % 3]) - angle) < 1e-5);
  }
  smoothRange(fan, 0, 9);
  const v = vertices(fan);
  for (const [i, j] of [[0, 6], [1, 8]]) {
    assert.ok(degrees(v[i].n, v[j].n) > 44.99, "hard edge softened by a path of soft bends");
  }
});
