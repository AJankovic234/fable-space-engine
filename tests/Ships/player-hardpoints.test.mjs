import test from "node:test";
import assert from "node:assert/strict";
import {
  PlayerMeshes_hulls as hulls, PlayerMeshes_bomberHull as bomberHull, PlayerMeshes_sparrowHull as sparrowHull,
  PlayerMeshes_sparrowMounted as sparrowMounted,
  PlayerMeshes_cutterHull as cutterHull, PlayerMeshes_cutterMounted as cutterMounted,
  PlayerMeshes_haulerHull as haulerHull, PlayerMeshes_haulerMounted as haulerMounted,
  PlayerMeshes_kingfisherHull as kingfisherHull, PlayerMeshes_kingfisherMounted as kingfisherMounted,
  PlayerMeshes_stormHull as stormHull, PlayerMeshes_stormMounted as stormMounted,
  PlayerMeshes_raupeHull as raupeHull, PlayerMeshes_raupeMounted as raupeMounted,
  PlayerMeshes_bomberMounted as bomberMounted,
} from "../../build/Ships/Models/PlayerMeshes.js";
import { mounted as kharMounted } from "../../build/Ships/Models/KharMesh.js";
import { mounted as zhirMounted } from "../../build/Ships/Models/ZhirMesh.js";
import { mounted as mhorMounted } from "../../build/Ships/Models/MhorMesh.js";
import { mounted as skirMounted } from "../../build/Ships/Models/SkirMesh.js";
import { mounted as neshMounted } from "../../build/Ships/Models/NeshMesh.js";
import { mounted as vrakMounted } from "../../build/Ships/Models/VrakMesh.js";
import {
  PlayerKit_mountFrame as mountFrame, PlayerKit_mountCentre as mountCentre, PlayerKit_launchPoint as launchPoint,
  PlayerKit_torpedoCorridor as torpedoCorridor, PlayerKit_flareCorridor as flareCorridor,
  PlayerKit_torpedoBore as torpedoBore, PlayerKit_flareBore as flareBore,
  PlayerKit_torpedoLength as torpedoLength, PlayerKit_flareLength as flareLength,
  PlayerKit_mount as makeMount, PlayerKit_flareSpace as flareSpace, PlayerKit_classI as classI,
  PlayerKit_classIScale as classIScale, PlayerKit_classIIScale as classIIScale,
} from "../../build/Ships/Equipment/PlayerKit.js";
import { Vec3, QuatModule_lookRotation as lookRotation, QuatModule_rotateVec3 as rotate } from "../../build/Engine/Math/Math3D.js";
import {
  ShipHardpoints_playerGunLeft as gunLeft, ShipHardpoints_playerGunRight as gunRight,
  ShipHardpoints_daaMainLeft as daaMainLeft, ShipHardpoints_daaMainRight as daaMainRight,
  ShipHardpoints_daaGunLeft as daaLeft, ShipHardpoints_daaGunRight as daaRight,
  ShipHardpoints_raupeGunLeft as raupeLeft, ShipHardpoints_raupeGunRight as raupeRight,
  ShipHardpoints_daaTurret as daaTurret, ShipHardpoints_daaTurrets as daaTurrets,
  ShipHardpoints_raupeTurret as raupeTurret, ShipHardpoints_raupeTurrets as raupeTurrets,
  ShipHardpoints_kharGunLeft as kharLeft, ShipHardpoints_kharGunRight as kharRight,
  ShipHardpoints_kharLowerLeft as kharLowerLeft, ShipHardpoints_kharLowerRight as kharLowerRight,
  ShipHardpoints_kharLanceLeft as kharLanceLeft, ShipHardpoints_kharLanceRight as kharLanceRight,
  ShipHardpoints_kharTurret as kharTurret, DeckCargo_kharMounts as kharMounts,
  ShipHardpoints_zhirGunLeft as zhirLeft, ShipHardpoints_zhirGunRight as zhirRight,
  ShipHardpoints_zhirTurret as zhirTurret, DeckCargo_zhirMounts as zhirMounts,
  ShipHardpoints_mhorGunLeft as mhorLeft, ShipHardpoints_mhorGunRight as mhorRight,
  ShipHardpoints_mhorTurret as mhorTurret, DeckCargo_mhorMounts as mhorMounts,
  ShipHardpoints_skirGunLeft as skirLeft, ShipHardpoints_skirGunRight as skirRight,
  ShipHardpoints_skirTurret as skirTurret, DeckCargo_skirMounts as skirMounts,
  ShipHardpoints_neshGunLeft as neshLeft, ShipHardpoints_neshGunRight as neshRight,
  ShipHardpoints_neshTurret as neshTurret, ShipHardpoints_neshThorns as neshThorns, DeckCargo_neshMounts as neshMounts,
  ShipHardpoints_vrakGunLeft as vrakLeft, ShipHardpoints_vrakGunRight as vrakRight,
  ShipHardpoints_vrakTurret as vrakTurret, DeckCargo_vrakMounts as vrakMounts,
  ShipHardpoints_turretGunLeft as turretGunLeft, ShipHardpoints_turretGunRight as turretGunRight,
  DeckCargo_bays as bays, DeckCargo_haulerMounts as haulerMounts, DeckCargo_escortMounts as escortMounts,
  DeckCargo_courierMounts as courierMounts, DeckCargo_daaMounts as daaMounts, DeckCargo_raupeMounts as raupeMounts,
  ShipHardpoints_bomberRails as bomberRails,
} from "../../build/Engine/Rendering/ProceduralMeshes.js";
import { Turret_Mount as standardMount } from "../../build/Game/Combat/Turret.js";

const names = ["cutter", "hauler", "sparrow", "kingfisher", "sturmfalke", "sozialraupe", "khar-vulkath", "zhir-ikath", "mhor-ghalath", "skir-uzath", "nesh-arakath", "vrak-ghulath", "kepler-bomber"];
const allHulls = [...hulls, bomberHull];
/** Builders that return the mesh together with the vertex ranges of its launcher plates. */
const mountedBuilders = {
  cutter: cutterMounted, hauler: haulerMounted, sparrow: sparrowMounted, kingfisher: kingfisherMounted,
  sturmfalke: stormMounted, sozialraupe: raupeMounted, "khar-vulkath": kharMounted, "zhir-ikath": zhirMounted, "mhor-ghalath": mhorMounted, "skir-uzath": skirMounted, "nesh-arakath": neshMounted, "vrak-ghulath": vrakMounted, "kepler-bomber": bomberMounted,
};
/** All thirteen hulls of the kit, each with at least two mounts of both kinds. */
const fleet = names.map((name, i) => [name, allHulls[i]]);
/** Kit size of a hull: the DAA ships are built in class II (three times class I). */
const kitScale = (name) => (name === "sturmfalke" || name === "sozialraupe" ? classIIScale : classIScale);

const v3 = (p) => [p.X, p.Y, p.Z];
const add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const mul = (a, s) => [a[0] * s, a[1] * s, a[2] * s];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = (a) => Math.hypot(...a);
const clamp = (x, lo, hi) => Math.max(lo, Math.min(hi, x));

/** Hull triangles as vertex triples with the surface class of their first vertex. */
const triangles = (mesh) => {
  const v = mesh.Vertices, list = [];
  for (let i = 0; i < v.length; i += 30) {
    list.push([0, 10, 20].map((k) => [v[i + k], v[i + k + 1], v[i + k + 2]]));
  }
  return list;
};

/** Separating-axis test between two oriented boxes (centre, three unit axes, half sizes). */
const boxesOverlap = (ca, axesA, ha, cb, axesB, hb) => {
  const d = sub(cb, ca);
  const candidates = [...axesA, ...axesB];
  for (const a of axesA) for (const b of axesB) {
    const c = cross(a, b);
    if (len(c) > 1e-9) candidates.push(mul(c, 1 / len(c)));
  }
  for (const axis of candidates) {
    const ra = axesA.reduce((s, a, k) => s + ha[k] * Math.abs(dot(a, axis)), 0);
    const rb = axesB.reduce((s, b, k) => s + hb[k] * Math.abs(dot(b, axis)), 0);
    if (Math.abs(dot(d, axis)) >= ra + rb - 1e-9) return false;
  }
  return true;
};

/** Separating-axis test between an oriented box and a triangle. */
const boxTriangle = (centre, axes, half, tri) => {
  const local = tri.map((p) => axes.map((a) => dot(sub(p, centre), a)));
  const edges = [sub(local[1], local[0]), sub(local[2], local[1]), sub(local[0], local[2])];
  const unitAxes = [[1, 0, 0], [0, 1, 0], [0, 0, 1]];
  const candidates = [...unitAxes, cross(edges[0], edges[1])];
  for (const e of edges) for (const u of unitAxes) candidates.push(cross(u, e));
  for (const axis of candidates) {
    if (len(axis) < 1e-12) continue;
    const p = local.map((q) => dot(q, axis));
    const r = half[0] * Math.abs(axis[0]) + half[1] * Math.abs(axis[1]) + half[2] * Math.abs(axis[2]);
    if (Math.min(...p) >= r - 1e-9 || Math.max(...p) <= -r + 1e-9) return false;
  }
  return true;
};

const closestOnSegment = (p, a, b) => {
  const ab = sub(b, a);
  const t = clamp(dot(sub(p, a), ab) / Math.max(dot(ab, ab), 1e-18), 0, 1);
  return add(a, mul(ab, t));
};

/** Closest point of a triangle to p (Ericson, Real-Time Collision Detection 5.1.5). */
const closestOnTriangle = (p, [a, b, c]) => {
  const ab = sub(b, a), ac = sub(c, a), ap = sub(p, a);
  const d1 = dot(ab, ap), d2 = dot(ac, ap);
  if (d1 <= 0 && d2 <= 0) return a;
  const bp = sub(p, b), d3 = dot(ab, bp), d4 = dot(ac, bp);
  if (d3 >= 0 && d4 <= d3) return b;
  const vc = d1 * d4 - d3 * d2;
  if (vc <= 0 && d1 >= 0 && d3 <= 0) return add(a, mul(ab, d1 / (d1 - d3)));
  const cp = sub(p, c), d5 = dot(ab, cp), d6 = dot(ac, cp);
  if (d6 >= 0 && d5 <= d6) return c;
  const vb = d5 * d2 - d1 * d6;
  if (vb <= 0 && d2 >= 0 && d6 <= 0) return add(a, mul(ac, d2 / (d2 - d6)));
  const va = d3 * d6 - d5 * d4;
  if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return add(b, mul(sub(c, b), (d4 - d3) / (d4 - d3 + d5 - d6)));
  const denom = 1 / (va + vb + vc);
  return add(a, add(mul(ab, vb * denom), mul(ac, vc * denom)));
};

/** Distance between two segments (Ericson 5.1.9). */
const segmentDistance = (p1, q1, p2, q2) => {
  const d1 = sub(q1, p1), d2 = sub(q2, p2), r = sub(p1, p2);
  const a = dot(d1, d1), e = dot(d2, d2), f = dot(d2, r);
  let s, t;
  if (a <= 1e-18 && e <= 1e-18) return len(r);
  if (a <= 1e-18) { s = 0; t = clamp(f / e, 0, 1); }
  else {
    const c = dot(d1, r);
    if (e <= 1e-18) { t = 0; s = clamp(-c / a, 0, 1); }
    else {
      const b = dot(d1, d2), denom = a * e - b * b;
      s = denom > 1e-18 ? clamp((b * f - c * e) / denom, 0, 1) : 0;
      t = (b * s + f) / e;
      if (t < 0) { t = 0; s = clamp(-c / a, 0, 1); } else if (t > 1) { t = 1; s = clamp((b - c) / a, 0, 1); }
    }
  }
  return len(sub(add(p1, mul(d1, s)), add(p2, mul(d2, t))));
};

/** Distance between a segment and a triangle; 0 if the segment pierces it. */
const segmentTriangle = (p, q, tri) => {
  const [a, b, c] = tri;
  const n = cross(sub(b, a), sub(c, a));
  const dp = dot(sub(p, a), n), dq = dot(sub(q, a), n);
  if (dp * dq <= 0 && Math.abs(dp - dq) > 1e-18) {
    const hit = add(p, mul(sub(q, p), dp / (dp - dq)));
    if (len(sub(closestOnTriangle(hit, tri), hit)) < 1e-9) return 0;
  }
  return Math.min(len(sub(closestOnTriangle(p, tri), p)), len(sub(closestOnTriangle(q, tri), q)),
    segmentDistance(p, q, a, b), segmentDistance(p, q, b, c), segmentDistance(p, q, c, a));
};

/** Distance from a point to an axis-aligned box given by centre and half sizes. */
const pointBox = (p, [c, h]) => len([0, 1, 2].map((k) => Math.max(0, Math.abs(p[k] - c[k]) - h[k])));
/** Distance from a point to a capped cylinder along axis k (0 = X, 1 = Y, 2 = Z) from lo to hi. */
const pointCylinder = (p, { centre, radius, axis, lo, hi }) => {
  const radial = [0, 1, 2].filter((k) => k !== axis).map((k) => p[k] - centre[k]);
  const out = Math.max(0, Math.hypot(...radial) - radius);
  const along = Math.max(0, lo - p[axis], p[axis] - hi);
  return Math.hypot(out, along);
};
const cylinderBox = ({ centre, radius, axis, lo, hi }) => {
  const c = [...centre], h = [radius, radius, radius];
  c[axis] = (lo + hi) / 2;
  h[axis] = (hi - lo) / 2;
  return [c, h];
};

const guns = (name) => name === "sturmfalke" ? [daaMainLeft, daaMainRight, daaLeft, daaRight] :
  name === "sozialraupe" ? [raupeLeft, raupeRight] :
  name === "khar-vulkath" ? [kharLeft, kharRight, kharLowerLeft, kharLowerRight, kharLanceLeft, kharLanceRight] :
  name === "zhir-ikath" ? [zhirLeft, zhirRight] :
  name === "mhor-ghalath" ? [mhorLeft, mhorRight] :
  name === "skir-uzath" ? [skirLeft, skirRight] :
  name === "nesh-arakath" ? [neshLeft, neshRight, ...neshThorns] :
  name === "vrak-ghulath" ? [vrakLeft, vrakRight] : [gunLeft, gunRight];
const turrets = (name) => name === "sturmfalke" ? [daaTurret, ...daaTurrets] :
  name === "sozialraupe" ? [raupeTurret, ...raupeTurrets] : name === "khar-vulkath" ? [kharTurret] :
  name === "zhir-ikath" ? [zhirTurret] : name === "mhor-ghalath" ? [mhorTurret] :
  name === "skir-uzath" ? [skirTurret] : name === "nesh-arakath" ? [neshTurret] : name === "vrak-ghulath" ? [vrakTurret] :
  name === "kepler-bomber" ? [] : [standardMount];
/** Small free heads: their barrels may point anywhere the hull does not block. */
const isLight = (pivot) => pivot === standardMount || pivot === zhirTurret || pivot === mhorTurret || pivot === skirTurret || pivot === neshTurret || pivot === vrakTurret;
const freight = {
  cutter: bays, hauler: haulerMounts, sparrow: escortMounts, kingfisher: courierMounts,
  sturmfalke: daaMounts, sozialraupe: raupeMounts, "khar-vulkath": kharMounts, "zhir-ikath": zhirMounts, "mhor-ghalath": mhorMounts, "skir-uzath": skirMounts, "nesh-arakath": neshMounts, "vrak-ghulath": vrakMounts, "kepler-bomber": [],
};

/** Volumes a launcher must stay out of: freight, upgrade sockets and modules, turret sweep, muzzle lines, exhaust. */
const keepOut = (name, hull) => {
  const boxes = [], cylinders = [];
  const lift = (p, y) => add(v3(p), [0, y, 0]);
  for (const crate of freight[name]) boxes.push(["freight", lift(crate, 0.20), [0.30, 0.20, 0.30]]);
  for (const socket of hull.Shield) boxes.push(["shield socket", lift(socket, 0.17), [0.30, 0.17, 0.32]]);
  for (const socket of hull.Armour) boxes.push(["armour socket", lift(socket, 0.12), [0.26, 0.12, 0.42]]);
  if (hull.Shield.length > 0) boxes.push(["relay socket", lift(hull.Relay, 0.12), [0.21, 0.12, 0.29]]);
  for (const gun of guns(name)) {
    // OutfitVisuals hangs the laser upgrade under the muzzle.
    boxes.push(["laser module", add(v3(gun), [0, 0, 0.23]), [0.23, 0.18, 0.42]]);
    cylinders.push(["line of fire", { centre: v3(gun), radius: 0.09, axis: 2, lo: gun.Z - 30, hi: gun.Z }]);
  }
  for (const pivot of turrets(name)) {
    const flange = pivot.Y - 0.48;
    cylinders.push(["turret base", { centre: v3(pivot), radius: 0.62, axis: 1, lo: flange, hi: pivot.Y + 0.65 }]);
    // The light heads are checked against their real sweep (turretSweepHit); the larger battery heads keep a coarse ring.
    if (!isLight(pivot)) {
      cylinders.push(["turret barrels", { centre: v3(pivot), radius: 1.75, axis: 1, lo: pivot.Y - 0.25, hi: pivot.Y + 0.65 }]);
    }
  }
  for (const [engine, radius] of hull.Engines) {
    cylinders.push(["exhaust", { centre: v3(engine), radius: radius + 0.05, axis: 2, lo: engine.Z, hi: engine.Z + 6 }]);
  }
  return { boxes, cylinders };
};

// ---------------------------------------------------------------------------------------
//  Sweep of the standard turret. Turret.update follows every target without a pitch limit,
//  so the barrels may point anywhere. A stance counts when its barrels stay above the hull
//  skin; the swept space is every barrel of such a stance, as a capsule from the breech to
//  the muzzle at Turret.Mount + rotation * turretGunLeft/Right.
// ---------------------------------------------------------------------------------------

/** Rear end of the breech along the barrel axis (turret head, ProceduralMeshes.autoTurret). */
const breechZ = 0.14;
/** Largest radius of breech and muzzle crown; the capsule keeps it along the whole barrel. */
const barrelRadius = 0.17;
/** Grid of barrel directions in degrees. */
const stanceStep = 3;
const turretUp = new Vec3(0, 1, 0);

/** Both barrel axes of the standard head looking along `dir` (ship frame, ship up as up vector, as in Turret.track). */
const barrels = (dir, pivot = standardMount) => {
  const q = lookRotation(new Vec3(...dir), turretUp);
  const at = (x, y, z) => add(v3(pivot), v3(rotate(q, new Vec3(x, y, z))));
  return [turretGunLeft, turretGunRight].map((gun) => [at(gun.X, gun.Y, breechZ), at(gun.X, gun.Y, gun.Z)]);
};
const stanceDirection = (yaw, pitch) => {
  const [y, p] = [yaw * Math.PI / 180, pitch * Math.PI / 180];
  return [Math.sin(y) * Math.cos(p), Math.sin(p), Math.cos(y) * Math.cos(p)];
};
/** Farthest reach of a barrel capsule from the pivot. */
const turretReach = Math.max(...[turretGunLeft, turretGunRight].flatMap((gun) =>
  [breechZ, gun.Z].map((z) => len([gun.X, gun.Y, z])))) + barrelRadius;

/** Distance from a point to an oriented box. */
const pointObb = (p, centre, axes, half) =>
  len(axes.map((a, k) => Math.max(0, Math.abs(dot(sub(p, centre), a)) - half[k])));

/** True if the segment crosses the triangle. */
const pierces = (p, q, [a, b, c]) => {
  const n = cross(sub(b, a), sub(c, a));
  const dp = dot(sub(p, a), n), dq = dot(sub(q, a), n);
  if (dp * dq > 0 || Math.abs(dp - dq) <= 1e-18) return false;
  const hit = add(p, mul(sub(q, p), dp / (dp - dq)));
  return len(sub(closestOnTriangle(hit, [a, b, c]), hit)) < 1e-9;
};
/** A barrel lies above the skin when its axis passes through no hull triangle. */
const aboveSkin = ([p, q], skin) => {
  const lo = [0, 1, 2].map((k) => Math.min(p[k], q[k])), hi = [0, 1, 2].map((k) => Math.max(p[k], q[k]));
  return skin.every(({ tri, min, max }) =>
    [0, 1, 2].some((k) => max[k] < lo[k] || min[k] > hi[k]) || !pierces(p, q, tri));
};
/** A barrel capsule touching an oriented box. */
const barrelTouches = ([p, q], centre, axes, half) => {
  const steps = Math.ceil(len(sub(q, p)) / 0.02);
  for (let s = 0; s <= steps; s++) {
    if (pointObb(add(p, mul(sub(q, p), s / steps)), centre, axes, half) <= barrelRadius) return true;
  }
  return false;
};
/** First stance with a barrel above the skin that reaches into the box, or null. */
const turretSweepHit = (centre, axes, half, skin, pivot = standardMount) => {
  if (pointObb(v3(pivot), centre, axes, half) > turretReach) return null;
  for (let yaw = 0; yaw < 360; yaw += stanceStep) {
    for (let pitch = -87; pitch <= 87; pitch += stanceStep) {
      for (const barrel of barrels(stanceDirection(yaw, pitch), pivot)) {
        if (barrelTouches(barrel, centre, axes, half) && aboveSkin(barrel, skin)) return { yaw, pitch };
      }
    }
  }
  return null;
};
/** Hull triangles with bounds, without the launcher plates (a plate never shields its own space). */
const skinOf = (tris, plateTris) => tris.filter((_, t) => !plateTris.has(t)).map((tri) => ({
  tri, min: [0, 1, 2].map((k) => Math.min(...tri.map((p) => p[k]))), max: [0, 1, 2].map((k) => Math.max(...tri.map((p) => p[k]))),
}));
/** Triangle indices of a plate from its vertex range [first, count]. */
const plateTriangles = ([first, count]) => {
  assert.equal(first % 3, 0, "plate starts on a whole triangle");
  assert.equal(count % 3, 0, "plate ends on a whole triangle");
  return Array.from({ length: count / 3 }, (_, k) => first / 3 + k);
};

const world = [[1, 0, 0], [0, 1, 0], [0, 0, 1]];

test("every launcher mount carries position, exit, surface normal and reserved space", () => {
  assert.ok(sparrowHull.TorpedoMounts.length >= 2, "two torpedo mounts on the Sparrow");
  assert.ok(sparrowHull.FlareMounts.length >= 2, "two decoy mounts on the Sparrow");
  assert.equal(fleet.length, 13, "all thirteen player hulls");
  for (const [name, hull] of fleet) {
    assert.ok(hull.TorpedoMounts.length >= 2, `two torpedo mounts on the ${name}`);
    assert.ok(hull.FlareMounts.length >= 2, `two decoy mounts on the ${name}`);
    // Mounts come in mirrored pairs: port first, then starboard.
    for (const list of [hull.TorpedoMounts, hull.FlareMounts]) {
      assert.ok(Math.abs(list[0].Position.X + list[1].Position.X) < 1e-9 && list[0].Position.X < 0, `${name} mounts are mirrored`);
    }
  }
  for (const [name, hull] of fleet) {
    const scale = kitScale(name);
    for (const mount of [...hull.TorpedoMounts, ...hull.FlareMounts]) {
      assert.ok(Math.abs(len(v3(mount.Direction)) - 1) < 1e-9 && Math.abs(len(v3(mount.Normal)) - 1) < 1e-9);
      assert.ok(mount.Space.X > 0 && mount.Space.Y > 0 && mount.Space.Z > 0);
      assert.ok(dot(v3(mount.Direction), v3(mount.Normal)) >= -1e-9, "the exit leaves the surface");
    }
    // The reserved space is the store of the hull's kit size.
    for (const mount of hull.TorpedoMounts) assert.ok(Math.abs(2 * mount.Space.Z - torpedoLength * scale) < 1e-9, `${name} torpedo length`);
    for (const mount of hull.FlareMounts) assert.ok(Math.abs(2 * mount.Space.Z - flareLength * scale) < 1e-9, `${name} decoy length`);
  }
});

test("the bomber torpedo mounts are the unchanged outer rails", () => {
  assert.deepEqual(bomberRails.map(v3), [[-1.53, 0.53, 0.10], [1.53, 0.53, 0.10]], "rails unchanged");
  assert.equal(bomberHull.TorpedoMounts.length, bomberRails.length, "one mount per rail");
  bomberHull.TorpedoMounts.forEach((mount, i) => {
    const rail = bomberRails[i];
    assert.equal(mount.Position.X, rail.X, "same side and span as the rail");
    assert.equal(mount.Position.Z, rail.Z, "same station as the rail");
    assert.ok(mount.Position.Y < rail.Y && rail.Y - mount.Position.Y < 0.3, `plate ${rail.Y - mount.Position.Y} m under the rail axis`);
    assert.deepEqual(v3(mount.Direction), [0, 0, -1], "the torpedo leaves along the rail");
  });
});

test("the bomber torpedo plates and their claws stay under the loaded torpedoes", () => {
  // Main.fs draws PlayerMeshes.torpedo unscaled on each rail: hull radius 0.215 m, bands up to
  // 0.223 m around the rail axis along Z. No plate vertex may reach into that cylinder.
  const torpedoRadius = 0.223;
  const [mesh, plates] = bomberMounted();
  const tris = triangles(mesh);
  plates.Torpedo.forEach((range, i) => {
    const rail = v3(bomberRails[i]);
    const corners = plateTriangles(range).flatMap((t) => tris[t]);
    assert.ok(corners.length >= 60, `plate ${i} has its claws`);
    for (const p of corners) {
      const gap = Math.hypot(p[0] - rail[0], p[1] - rail[1]) - torpedoRadius;
      assert.ok(gap > 0, `plate vertex ${p} reaches ${-gap} m into the torpedo on rail ${rail}`);
    }
  });
});

/** Lowest barrel direction (ship frame, dir.Y) a turret may take: the battery heads and the
 *  Raupe's free mount only track targets with dir.Y >= -0.07 (Turret.inArc, Turret.roofArc);
 *  the free mounts of the Sturmfalke and the Khar-Vulkath follow every target (Turret.update). */
const batteryLowestDirY = -0.07;
const lowestDirY = (name, pivot) => (pivot === daaTurret || pivot === kharTurret ? -1 : batteryLowestDirY);

/** Both barrel axes of a turret head at `pivot` looking along `dir`. */
const barrelsAt = (pivot, dir) => {
  const q = lookRotation(new Vec3(...dir), turretUp);
  const at = (x, y, z) => add(v3(pivot), v3(rotate(q, new Vec3(x, y, z))));
  return [turretGunLeft, turretGunRight].map((gun) => [at(gun.X, gun.Y, breechZ), at(gun.X, gun.Y, gun.Z)]);
};

/** Height below the pivot down to which the barrel capsules reach for directions with dir.Y >= lowest. */
const sweepDrop = (lowest) => {
  if (lowest <= -1) return turretReach;
  const pitches = [Math.asin(lowest) * 180 / Math.PI];
  for (let p = Math.ceil(pitches[0] / stanceStep) * stanceStep; p <= 87; p += stanceStep) pitches.push(p);
  let drop = 0;
  for (let yaw = 0; yaw < 360; yaw += stanceStep) {
    for (const pitch of pitches) {
      for (const barrel of barrelsAt(new Vec3(0, 0, 0), stanceDirection(yaw, pitch))) {
        for (const p of barrel) drop = Math.max(drop, -p[1] + barrelRadius);
      }
    }
  }
  return drop;
};

/** Swept space of the battery and free heads of a DAA hull: a sphere of turretReach around
 *  each pivot, cut below at the lowest reach of its barrels (open downward for a free head). */
const headSweeps = (name) => turrets(name).filter((pivot) => !isLight(pivot)).map((pivot) => {
  const centre = v3(pivot);
  return { centre, floor: centre[1] - sweepDrop(lowestDirY(name, pivot)) };
});

/** A box lies in a head sweep if it rises above the floor and comes within turretReach of the pivot. */
const boxInSweep = (centre, axes, half, { centre: pivot, floor }) => {
  const top = centre[1] + axes.reduce((s, a, k) => s + half[k] * Math.abs(a[1]), 0);
  return top > floor && pointObb(pivot, centre, axes, half) <= turretReach;
};
/** A corridor point with its bore lies in a head sweep. */
const boreInSweep = (p, bore, { centre: pivot, floor }) => p[1] + bore > floor && len(sub(p, pivot)) <= turretReach + bore;

for (const [i, hull] of allHulls.entries()) {
  const mounts = [...hull.TorpedoMounts.map((m) => [m, "torpedo"]), ...hull.FlareMounts.map((m) => [m, "decoy"])];
  if (mounts.length === 0) continue;
  test(`${names[i]}: launcher space and exit corridors are free`, () => {
    assert.ok(mountedBuilders[names[i]], `${names[i]} has launcher mounts but no builder that reports its plates`);
    const [mesh, plates] = mountedBuilders[names[i]]();
    assert.equal(plates.Torpedo.length, hull.TorpedoMounts.length, "one plate per torpedo mount");
    assert.equal(plates.Flare.length, hull.FlareMounts.length, "one plate per decoy mount");
    const ranges = [...plates.Torpedo, ...plates.Flare];
    const tris = triangles(mesh);
    const skin = skinOf(tris, new Set(ranges.flatMap(plateTriangles)));
    const { boxes, cylinders } = keepOut(names[i], hull);
    const sweeps = headSweeps(names[i]);
    for (const [index, [mount, kind]] of mounts.entries()) {
      const [across, normal, along] = mountFrame(mount).map(v3);
      const axes = [across, normal, along];
      const half = v3(mount.Space);
      const centre = v3(mountCentre(mount));
      const origin = v3(mount.Position);
      // Only the triangles built as this mount's plate belong to it; hull skin and other parts never do.
      const own = new Set(plateTriangles(ranges[index]));
      assert.ok(own.size >= 20, `${kind} at ${origin}: closed plate on the hull (${own.size} triangles)`);
      const plateHalf = [half[0] + 0.05, 0.12, half[2] + 0.05];
      for (const t of own) {
        for (const p of tris[t]) {
          assert.ok(pointObb(p, origin, axes, plateHalf) < 1e-6, `${kind} at ${origin}: plate vertex ${p} away from its mount`);
        }
      }
      const blocking = tris.filter((tri, t) => !own.has(t) && boxTriangle(centre, axes, half, tri));
      assert.equal(blocking.length, 0, `${kind} at ${origin}: hull triangles inside the space, first ${JSON.stringify(blocking[0])}`);
      for (const [label, c, h] of boxes) {
        assert.ok(!boxesOverlap(centre, axes, half, c, world, h), `${kind} at ${origin} overlaps the ${label}`);
      }
      for (const [label, cylinder] of cylinders) {
        const [c, h] = cylinderBox(cylinder);
        assert.ok(!boxesOverlap(centre, axes, half, c, world, h), `${kind} at ${origin} overlaps the ${label}`);
      }
      const light = turrets(names[i]).find(isLight);
      if (light) {
        const hit = turretSweepHit(centre, axes, half, skin, light);
        assert.equal(hit, null, `${kind} at ${origin} lies in the turret sweep (yaw ${hit?.yaw}°, pitch ${hit?.pitch}°)`);
      }
      // Battery and free heads of the DAA hulls: their sweep is open below the pivot.
      for (const sweep of sweeps) {
        assert.ok(!boxInSweep(centre, axes, half, sweep), `${kind} at ${origin} lies in the sweep of the head at ${sweep.centre}`);
      }
      // The exit corridor runs from the face of the space along the exit direction; bore and
      // reach grow with the kit size of the hull.
      const scale = kitScale(names[i]);
      const [bore, reach] = (kind === "torpedo" ? [torpedoBore, torpedoCorridor] : [flareBore, flareCorridor]).map((x) => x * scale);
      const start = v3(launchPoint(mount));
      const end = add(start, mul(v3(mount.Direction), reach));
      if (light) {
        const exit = v3(mount.Direction);
        const side = len(cross(exit, [0, 1, 0])) > 0.1 ? [0, 1, 0] : [1, 0, 0];
        const u = mul(cross(exit, side), 1 / len(cross(exit, side)));
        const hit = turretSweepHit(add(start, mul(exit, reach / 2)), [u, cross(exit, u), exit], [bore, bore, reach / 2], skin, light);
        assert.equal(hit, null, `${kind} corridor from ${start} crosses the turret sweep (yaw ${hit?.yaw}°, pitch ${hit?.pitch}°)`);
      }
      for (const tri of tris) {
        const gap = segmentTriangle(start, end, tri);
        assert.ok(gap > bore, `${kind} corridor from ${start} touches the hull (${gap} m) at ${JSON.stringify(tri)}`);
      }
      for (let t = 0; t <= 1.0001; t += 0.005) {
        const p = add(start, mul(sub(end, start), t));
        for (const [label, c, h] of boxes) assert.ok(pointBox(p, [c, h]) > bore, `${kind} corridor crosses the ${label}`);
        for (const [label, cylinder] of cylinders) assert.ok(pointCylinder(p, cylinder) > bore, `${kind} corridor crosses the ${label}`);
        for (const sweep of sweeps) assert.ok(!boreInSweep(p, bore, sweep), `${kind} corridor crosses the sweep of the head at ${sweep.centre}`);
      }
    }
  });
}

test("the turret sweep catches a barrel pointing down and aft past the nacelle", () => {
  // Review finding: 32.5° down and 54.1° to starboard of dead astern, a muzzle reached the
  // former decoy space on the starboard nacelle flank at (0.955, 0.16, 1.67).
  const [mesh, plates] = sparrowMounted();
  const tris = triangles(mesh);
  const skin = skinOf(tris, new Set([...plates.Torpedo, ...plates.Flare].flatMap(plateTriangles)));
  const old = makeMount(new Vec3(0.955, 0.16, 1.67), new Vec3(0.50, 0.45, 0.75), new Vec3(1, 0, 0), flareSpace(classI));
  const axes = mountFrame(old).map(v3);
  const centre = v3(mountCentre(old));
  const half = v3(old.Space);
  const reaching = barrels(stanceDirection(54.1, -32.5)).filter((barrel) => barrelTouches(barrel, centre, axes, half));
  assert.ok(reaching.length > 0, "the finding's stance reaches the former decoy space");
  assert.ok(reaching.some((barrel) => aboveSkin(barrel, skin)), "the reaching barrel stays above the hull skin");
  assert.notEqual(turretSweepHit(centre, axes, half, skin), null, "the stance grid finds the former decoy space");
  // The decoy mounts now sit beyond the reach of the barrels.
  for (const mount of sparrowHull.FlareMounts) {
    const box = [v3(mountCentre(mount)), mountFrame(mount).map(v3), v3(mount.Space)];
    assert.ok(pointObb(v3(standardMount), ...box) > turretReach, `decoy space at ${v3(mount.Position)} within ${turretReach} m of the pivot`);
  }
});

test("the DAA head sweep catches a barrel pointing down beside the socket", () => {
  // Review finding: the coarse barrel cylinder starts 0.25 m under the pivot, but the free
  // centre head of the Sturmfalke has no pitch limit. A store below and beside the socket is
  // reached by a barrel aimed steeply down to starboard.
  const [sweep] = headSweeps("sturmfalke").filter(({ centre }) => centre.every((x, k) => x === v3(daaTurret)[k]));
  assert.ok(sweep, "the free centre head has a sweep");
  const store = makeMount(new Vec3(daaTurret.X + 1.0, daaTurret.Y - 1.15, daaTurret.Z), new Vec3(0, 0, -1), new Vec3(0, 1, 0),
    flareSpace(classI));
  const axes = mountFrame(store).map(v3), centre = v3(mountCentre(store)), half = v3(store.Space);
  let reaching = null;
  for (let yaw = 0; yaw < 360 && !reaching; yaw += stanceStep) {
    for (let pitch = -87; pitch <= -30 && !reaching; pitch += stanceStep) {
      if (barrelsAt(daaTurret, stanceDirection(yaw, pitch)).some((barrel) => barrelTouches(barrel, centre, axes, half))) reaching = { yaw, pitch };
    }
  }
  assert.ok(reaching, "a barrel aimed at least 30° down reaches the store");
  // The former keep-out volumes miss it: the store lies under the coarse cylinder and outside the socket.
  const pivot = v3(daaTurret);
  const coarse = { centre: pivot, radius: 1.75, axis: 1, lo: pivot[1] - 0.25, hi: pivot[1] + 0.65 };
  const socket = { centre: pivot, radius: 0.62, axis: 1, lo: pivot[1] - 0.48, hi: pivot[1] + 0.65 };
  for (const cylinder of [coarse, socket]) {
    const [c, h] = cylinderBox(cylinder);
    assert.ok(!boxesOverlap(centre, axes, half, c, world, h), "the cylinders alone would let the store pass");
  }
  assert.ok(boxInSweep(centre, axes, half, sweep), "the head sweep catches the store");
  assert.ok(boreInSweep(centre, flareBore, sweep), "the head sweep catches a corridor through the store");
  // A battery head only tracks targets about level or above; its barrels (breech included)
  // reach only a few decimetres under the pivot, while the free head reaches its full length.
  const [battery] = headSweeps("sturmfalke").filter(({ centre: c }) => c[0] === v3(daaTurrets[0])[0] && c[2] === v3(daaTurrets[0])[2]);
  const drop = battery.centre[1] - battery.floor;
  assert.ok(drop > 0.08 && drop < 0.5, `battery sweep reaches ${drop} m under its pivot`);
  assert.ok(Math.abs(sweep.centre[1] - sweep.floor - turretReach) < 1e-9, "the free head sweep is a full sphere");
});

// A sphere around the pivot encloses both barrel capsules at every rotation, including
// the poles and all directions between sampled stances. Require a gap even without cover.
test("Sperber launcher bays and exit paths clear the entire barrel sweep", () => {
  const pivot = v3(standardMount);
  for (const [mounts, reach, bore] of [[sparrowHull.TorpedoMounts, torpedoCorridor, torpedoBore],
                                      [sparrowHull.FlareMounts, flareCorridor, flareBore]]) {
    for (const m of mounts) {
      const gap = pointObb(pivot, v3(mountCentre(m)), mountFrame(m).map(v3), v3(m.Space)) - turretReach;
      assert.ok(gap > 0, `bay at ${v3(m.Position)} has ${gap} m clearance`);
      const start = v3(launchPoint(m)), axis = v3(m.Direction);
      const near = add(start, mul(axis, Math.max(0, Math.min(reach, dot(sub(pivot, start), axis)))));
      const pathGap = len(sub(near, pivot)) - bore - turretReach;
      assert.ok(pathGap > 0, `corridor from ${start} has ${pathGap} m clearance`);
    }
  }
});

test("Sperber decoys are seated on the wing, inside the rail and above the belly", () => {
  const [mesh, plates] = sparrowMounted();
  const tris = triangles(mesh);
  const omit = new Set([...plates.Torpedo, ...plates.Flare].flatMap(plateTriangles));
  const wing = tris.filter((tri, t) => !omit.has(t) && tri.some(([x]) => Math.abs(x) > 1.7));
  const heights = ([x, , z]) => {
    const ys = [];
    for (const [a, b, c] of wing) {
      const u = sub(b, a), v = sub(c, a);
      const det = u[0] * v[2] - v[0] * u[2];
      if (Math.abs(det) < 1e-10) continue;
      const s = ((x - a[0]) * v[2] - (z - a[2]) * v[0]) / det;
      const t = ((z - a[2]) * u[0] - (x - a[0]) * u[2]) / det;
      if (s >= 0 && t >= 0 && s + t <= 1) ys.push(a[1] + s * u[1] + t * v[1]);
    }
    return ys;
  };
  for (const range of plates.Flare) {
    let seated = false;
    for (const p of plateTriangles(range).flatMap((t) => tris[t])) {
      assert.ok(Math.abs(p[0]) < 2.04 - 0.034, `decoy crosses the light rail at ${p}`);
      const ys = heights(p);
      assert.ok(ys.length && Math.min(...ys) < p[1], `decoy protrudes below the wing at ${p}`);
      if (Math.max(...ys) > p[1]) seated = true;
    }
    assert.ok(seated, "decoy base must contact the wing");
  }
});

// The plate and longitudinal beam are separate solids. Neither can support the swept
// pylon across an air gap, even if they look connected from the chase camera.
test("Kutter pylons intersect their torpedo plates and longitudinal beams on both sides", () => {
  const [mesh, plates] = cutterMounted();
  const tris = triangles(mesh);
  const own = new Set(plates.Torpedo.flatMap(plateTriangles));
  const crosses = (a, b) => a.some((p, i) => pierces(p, a[(i + 1) % 3], b));
  const joined = (part, other) => part.some((a) => other.some((b) => crosses(a, b) || crosses(b, a)));
  for (const [i, mount] of cutterHull.TorpedoMounts.entries()) {
    const side = Math.sign(mount.Position.X);
    const plate = plateTriangles(plates.Torpedo[i]).map((t) => tris[t]);
    const nearby = tris.filter((tri, t) => !own.has(t) && tri.every(([x, y, z]) =>
      x * side > 0.94 && x * side < 1.13 && y < -0.035 && y > mount.Position.Y && z > -1.25 && z < -0.58));
    // Keep triangles belonging to the same loft together using shared vertices.
    const connected = (seed) => {
      const points = new Set([seed.join()]);
      const part = new Set();
      for (let n = -1; n !== part.size;) {
        n = part.size;
        for (const tri of nearby) {
          if (!part.has(tri) && tri.some((p) => points.has(p.join()))) {
            part.add(tri);
            tri.forEach((p) => points.add(p.join()));
          }
        }
      }
      return [...part];
    };
    const vertices = nearby.flat();
    const pylon = connected(vertices.reduce((a, b) => a[1] > b[1] ? a : b));
    const beam = connected(vertices.reduce((a, b) => a[0] * side > b[0] * side ? a : b));
    assert.ok(joined(pylon, plate), `pylon detached from plate on side ${side}`);
    assert.ok(joined(pylon, beam), `pylon detached from longitudinal beam on side ${side}`);
  }
});
