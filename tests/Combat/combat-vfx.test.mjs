import test from "node:test";
import assert from "node:assert/strict";
import {
  tier, recipe, budget, secondaryTime, finaleParticles, blastPoints, throttle, trailsAllowed, scaled,
  hitScale, hitSparks, boltStyles, boltStyleId, shake, shakeReach,
  weaponStyles, weaponLooks, weapon, styleOf, lookOf, boltLook, recoil, muzzleLight, trailLength,
} from "../../build/Game/Combat/CombatVfx.js";
import { ShipCatalog_shotEffect as shotEffect } from "../../build/Ships/ShipCatalog.js";
import { push as pushBolt } from "../../build/Game/Combat/Visuals/BoltVisuals.js";
import {
  WorldModule_create as createWorld,
  WorldModule_reset as resetWorld
} from '../../build/Engine/Physics/SimulationWorld.js';
import { ShipModule_reset as resetShip } from '../../build/Engine/Physics/ShipState.js';
import {
  LaserPoolModule_spawn as spawnBolt,
  LaserPoolModule_kill as killBolt
} from '../../build/Engine/Physics/LaserPool.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { hitShip } from '../../build/Game/Combat/Damage.js';
import { shipDestruction as destroy, cruiserBreakup, sparks } from '../../build/Engine/Physics/ImpactEffects.js';
import { ParticlePoolModule_spawn as spawnParticle } from '../../build/Engine/Physics/ParticlePool.js';
import { EnemyProfiles_configure as configure } from "../../build/Game/Combat/EnemyProfiles.js";
import { EnemyMeshes_hull as enemyHull } from "../../build/Ships/Models/EnemyMeshes.js";
import { Vec3, QuatModule_identity as identity } from "../../build/Engine/Math/Math3D.js";
import { Missiles_create as rack, Missiles_tryLaunch as launch, Missiles_update as advance } from "../../build/Game/Combat/Turret.js";
import { start as startBreakup, push as pushBreakups } from "../../build/Ships/Equipment/ShipBreakup.js";
import { LightsModule_create as lights } from "../../build/Engine/Rendering/WebGLRenderer.js";

const STEP = 1 / 120;
const [GLOW, DEBRIS, STREAK, RING, SMOKE, FUSE] = [0, 1, 2, 3, 4, 5];
const [LIGHT, HEAVY, CAPITAL, CRUISER] = [0, 1, 2, 3];
const FLASH_STRIDE = 8;

function emptyWorld() {
  const world = createWorld(16);
  resetWorld(world, 0);
  world.Player.Position = new Vec3(0, 0, 5000);
  world.Player.PrevPosition = world.Player.Position;
  return world;
}

function kinds(world) {
  const counts = [0, 0, 0, 0, 0, 0];
  for (let i = 0; i < world.Particles.Count; i++) counts[world.Particles.Kind[i]]++;
  return counts;
}

function enemy(world, slot, role, position) {
  const ship = world.Enemies[slot];
  configure(ship, role, 1);
  resetShip(ship, position, identity);
  return ship;
}

/** Runs the destruction of one enemy role to its end; returns what happened on the way. */
function watchDestruction(role) {
  const world = emptyWorld();
  const ship = enemy(world, 0, role, new Vec3(0, 0, 0));
  hitShip(world, ship, 1e6, false);
  const first = world.Particles.Count;
  const brightest = () => {
    let intensity = 0;
    for (let slot = 0; slot * FLASH_STRIDE < world.Flashes.length; slot++) intensity = Math.max(intensity, world.Flashes[slot * FLASH_STRIDE + 7]);
    return intensity;
  };
  let spawned = first, previous = first, lastBlast = 0, blasts = 0, flashes = 0, peak = first, lastIntensity = brightest();
  for (let i = 1; i <= 8 / STEP; i++) {
    step(world, STEP);
    const count = world.Particles.Count;
    if (count > previous) { spawned += count - previous; lastBlast = i * STEP; blasts++; }
    previous = count;
    peak = Math.max(peak, count);
    const intensity = brightest();
    if (intensity > lastIntensity + 0.5) flashes++;
    lastIntensity = intensity;
  }
  return { first, spawned, lastBlast, blasts, flashes, peak, left: world.Particles.Count };
}

test("destruction tiers follow the hull radius of the fleet", () => {
  const tiers = [0, 1, 2, 3, 4].map(role => tier(enemyHull(role).Radius));
  assert.deepEqual(tiers, [LIGHT, LIGHT, HEAVY, HEAVY, CAPITAL], "drone and scout pop, gunship and bomber break up, the corvette is capital");
  assert.equal(tier(3.4), LIGHT);
  assert.equal(tier(60), CRUISER);
  for (let t = LIGHT; t < CRUISER; t++) {
    assert.ok(budget(t + 1) > budget(t) * 1.5, `tier ${t + 1} is clearly bigger than tier ${t}`);
    assert.ok(recipe(t + 1).Duration > recipe(t).Duration);
    assert.ok(recipe(t + 1).Secondaries > recipe(t).Secondaries);
  }
});

test("large ships die in stages over two to four seconds", () => {
  assert.equal(recipe(LIGHT).Secondaries, 0);
  assert.equal(recipe(LIGHT).Finale, 0);
  assert.ok(recipe(HEAVY).Finale > 0.3 && recipe(HEAVY).Finale < 1.0, "heavy ships blow shortly after breaking up");
  for (const t of [CAPITAL, CRUISER]) {
    const r = recipe(t);
    assert.ok(r.Finale >= 2.0 && r.Finale <= 3.5, "core breach between 2 and 3.5 s");
    assert.ok(r.Duration >= 2.0 && r.Duration <= 4.0 && r.Duration > r.Finale);
    for (let i = 0; i < r.Secondaries; i++) {
      const time = secondaryTime(t, i);
      assert.ok(time > 0 && time < r.Finale, "secondaries lead up to the finale");
      if (i > 0) assert.ok(time > secondaryTime(t, i - 1));
    }
  }
});

test("each role's destruction stays inside its particle budget and plays its timeline", () => {
  const results = [0, 1, 2, 3, 4].map(watchDestruction);
  const tiers = [LIGHT, LIGHT, HEAVY, HEAVY, CAPITAL];
  results.forEach((result, role) => {
    const t = tiers[role];
    assert.ok(result.spawned <= budget(t), `role ${role}: ${result.spawned} particles within budget ${budget(t)}`);
    assert.ok(result.spawned >= budget(t) * 0.85, `role ${role}: the recipe is actually used (${result.spawned}/${budget(t)})`);
    assert.equal(result.left, 0, "everything burns out");
    assert.equal(result.blasts, recipe(t).Secondaries + (recipe(t).Finale > 0 ? 1 : 0), "every fuse fires exactly once");
    assert.ok(Math.abs(result.lastBlast - recipe(t).Finale) < 0.05, `role ${role}: finale at ${result.lastBlast}s`);
  });
  assert.ok(results[0].spawned < results[2].spawned && results[2].spawned < results[4].spawned, "bigger hulls, bigger explosions");
  assert.ok(results[4].flashes >= 6, `the corvette throws light flashes through its break-up (${results[4].flashes})`);
  assert.equal(results[0].flashes, 0, "a drone is one flash, set on the kill itself");
});

test("a small ship explodes at once with fire, sparks, debris and two rings", () => {
  const world = emptyWorld();
  hitShip(world, enemy(world, 0, 0, new Vec3(0, 0, 0)), 1e6, false);
  const [glow, debris, streak, ring, smoke, fuse] = kinds(world);
  const r = recipe(LIGHT);
  assert.equal(glow, r.Fire + r.Core + 1);
  assert.equal(streak, r.Sparks + r.Shards);
  assert.equal(debris, r.Debris);
  assert.deepEqual([ring, smoke, fuse], [2, 0, 0]);
});

test("the killing weapon determines the breakup, including after a nonlethal hit", () => {
  const world = emptyWorld();
  resetShip(world.Player, new Vec3(0, 0, 0), identity);
  const ship = enemy(world, 0, 1, new Vec3(0, 0, -100));
  ship.Velocity = new Vec3(0, 0, 0);
  ship.Shield = 0;
  ship.ShieldDelay = 10;
  ship.Hull = 2;
  const shoot = () => {
    spawnBolt(world.Lasers, 0, 0, -60, 0, 0, -520, 0, 0, 0, 1, 1, 0);
    for (let i = 0; i < 30 && world.Lasers.Count; i++) step(world, STEP);
  };
  shoot();
  assert.equal(ship.Hull, 1);
  assert.equal(world.Breakups.length, 0);
  const missiles = rack();
  launch(world, missiles, 0);
  for (let i = 0; i < 200 && ship.Alive; i++) advance(world, missiles, STEP);
  assert.deepEqual(world.Breakups.map(b => b.Cause), [3], "warhead");
  const first = world.Breakups[0];
  const impactZ = ship.Position.Z;
  resetShip(ship, new Vec3(0, 0, -90), identity);
  ship.Shield = 0;
  ship.ShieldDelay = 10;
  ship.Hull = 1;
  shoot();
  assert.deepEqual(world.Breakups.map(b => b.Cause), [3, 1], "second kill by laser");
  assert.equal(first.Origin.Z, impactZ, "reusing the enemy slot leaves fragments in place");
  assert.ok(first.Jets.length > world.Breakups[1].Jets.length);
  resetWorld(world, 0);
  assert.equal(world.Breakups.length, 0);
});

test("hull breakup grows with ship class, moves with the wreck and expires", () => {
  const world = emptyWorld();
  for (const role of [0, 1, 2, 4]) {
    const ship = enemy(world, role, role, new Vec3(0, 0, -100));
    ship.Velocity = new Vec3(10, -2, 0);
    hitShip(world, ship, 1e5, false);
  }
  assert.deepEqual(world.Breakups.map(b => b.Hull), [0, 1, 2, 3]);
  world.Breakups.forEach((b, i, all) => {
    assert.equal(b.Drift.X, 5);
    if (i) {
      assert.ok(b.Duration > all[i - 1].Duration);
      assert.ok(b.Pieces.length > all[i - 1].Pieces.length);
    }
    assert.equal(b.Pieces.some(p => p.Delay > 0), i >= 2);
  });
  for (let i = 0; i < 5 / STEP; i++) step(world, STEP);
  assert.equal(world.Breakups.length, 0);
});

test("breakup rendering stays bounded without GPU particles, even for simultaneous arc kills", () => {
  const bursts = [], zero = new Vec3(0, 0, 0);
  for (let i = 0; i < 30; i++) startBreakup(bursts, 0, new Vec3(i, 0, 0), zero, identity, 9, 1, 2, zero);
  assert.equal(bursts.length, 18);
  assert.equal(bursts.at(-1).Origin.X, 29);
  const batch = n => ({ Count: 0, Capacity: n, Data: new Float32Array(20 * n) });
  const plates = batch(252), streaks = batch(6144), glow = batch(6144), rings = batch(128);
  pushBreakups(bursts, 0.21, identity, plates, streaks, glow, rings, lights());
  assert.ok(plates.Count > 0 && glow.Count > 0 && rings.Count === 0);
  assert.ok(streaks.Count > bursts.reduce((n, b) => n + b.Jets.length, 0), "arcs connect the pieces");
  for (const b of [plates, streaks, glow]) {
    assert.ok(b.Count < b.Capacity);
    assert.ok(b.Data.every(Number.isFinite));
  }
});

test("the main blast of a heavy ship reports a blast wave, a small ship does not", () => {
  const waves = role => {
    const world = emptyWorld();
    hitShip(world, enemy(world, 0, role, new Vec3(0, 0, 0)), 1e6, false);
    const found = [];
    for (let i = 1; i <= 4 / STEP; i++) {
      step(world, STEP);
      for (const event of world.Events) if (event.cases()[event.tag] === "BlastWave") found.push({ at: i * STEP, tier: event.fields[2], size: event.fields[1] });
      world.Events.length = 0;
    }
    return found;
  };
  assert.deepEqual(waves(0), [], "a drone is a single pop");
  const gunship = waves(2);
  assert.equal(gunship.length, 1);
  assert.equal(gunship[0].tier, HEAVY);
  assert.ok(Math.abs(gunship[0].at - recipe(HEAVY).Finale) < 0.05, `the wave comes with the finale (${gunship[0].at}s)`);
  assert.ok(gunship[0].size > 6.5);
  assert.equal(waves(4).length, 1, "the corvette's core breach is one wave");
});

test("explosions shake the camera by size and distance", () => {
  assert.ok(shake(3.6, 0) >= 0.9 && shake(3.6, 0) <= 1.2, "a drone at point blank is a firm kick");
  assert.ok(shake(3.6, 60) > 0.6, "a kill at gun range is still felt");
  assert.equal(shake(3.6, shakeReach(3.6)), 0);
  assert.equal(shake(3.6, 5000), 0);
  for (const distance of [0, 50, 150]) assert.ok(shake(20, distance) > shake(8, distance) && shake(8, distance) > shake(3.6, distance), "bigger ships shake harder");
  assert.ok(shakeReach(20) > shakeReach(8) && shakeReach(8) > shakeReach(3.6), "and from further away");
  assert.ok(shake(200, 0) <= 2.2 && shakeReach(200) <= 900, "capped for the cruiser");
  for (let d = 0; d < 300; d += 10) assert.ok(shake(8, d) >= shake(8, d + 10), "falls off with distance");
});

test("heavy and capital ships add chunks, afterglow and fuses along the hull", () => {
  const world = emptyWorld();
  const ship = enemy(world, 0, 4, new Vec3(100, 0, 0));
  hitShip(world, ship, 1e6, false);
  const [, debris, , , smoke, fuse] = kinds(world);
  const r = recipe(CAPITAL);
  assert.equal(fuse, r.Secondaries + 1);
  assert.ok(smoke >= r.Smoke - blastPoints(CAPITAL) && smoke > 0);
  assert.ok(debris > r.Debris, "hull chunks on top of small debris");
  // Fuses sit along the hull axis (Z of the unrotated ship), not in a ball around the centre.
  let alongZ = 0, alongX = 0;
  for (let i = 0; i < world.Particles.Count; i++) {
    if (world.Particles.Kind[i] !== FUSE) continue;
    alongZ = Math.max(alongZ, Math.abs(world.Particles.Data[i * 15 + 2]));
    alongX = Math.max(alongX, Math.abs(world.Particles.Data[i * 15] - 100));
  }
  assert.ok(alongZ > alongX, "the chain runs bow to stern");
});

test("worst case stays inside the particle pool: cruiser plus a full wave dying together", () => {
  const world = emptyWorld();
  const roles = [4, 3, 3, 2, 2, 2, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0];
  cruiserBreakup(world, new Vec3(0, 0, -900), new Vec3(1, 0, 0), -170, 205, 37);
  roles.forEach((role, slot) => hitShip(world, enemy(world, slot, role, new Vec3(slot * 40, 0, 0)), 1e6, false));
  const planned = budget(CRUISER) + roles.reduce((sum, role) => sum + budget(tier(enemyHull(role).Radius)), 0);
  assert.ok(planned <= world.Particles.Capacity, `sum of budgets ${planned} fits the pool of ${world.Particles.Capacity}`);
  let peak = world.Particles.Count;
  for (let i = 0; i < 5 / STEP; i++) { step(world, STEP); peak = Math.max(peak, world.Particles.Count); }
  assert.ok(peak <= planned && peak < world.Particles.Capacity * 0.75, `peak ${peak} leaves headroom`);
  assert.ok(budget(CRUISER) < world.Particles.Capacity / 2);
});

test("a full pool drops effects instead of growing or failing", () => {
  const world = emptyWorld();
  for (let i = 0; i < world.Particles.Capacity; i++) spawnParticle(world.Particles, GLOW, 0, 0, 0, 0, 0, 0, 60, 1, 1, 1, 1);
  assert.equal(world.Particles.Count, world.Particles.Capacity);
  destroy(world, enemy(world, 0, 4, new Vec3(0, 0, 0)));
  sparks(world, 0, 0, 0, 20, 1, 1, 1);
  step(world, STEP);
  assert.equal(world.Particles.Count, world.Particles.Capacity);
});

test("cosmetic particles throttle as the pool fills", () => {
  assert.equal(throttle(0, 4000), 1);
  assert.equal(throttle(2400, 4000), 1);
  assert.ok(throttle(3200, 4000) < 0.7);
  assert.equal(throttle(4000, 4000), 0.25);
  assert.equal(trailsAllowed(2999, 4000), true);
  assert.equal(trailsAllowed(3000, 4000), false);
  assert.equal(scaled(20, 0.25), 5);
  assert.equal(scaled(2, 0.25), 1, "never less than one");

  const count = (fill) => {
    const world = emptyWorld();
    for (let i = 0; i < fill; i++) spawnParticle(world.Particles, GLOW, 0, 0, 0, 0, 0, 0, 60, 1, 1, 1, 1);
    sparks(world, 0, 0, 0, 20, 1, 1, 1);
    return world.Particles.Count - fill;
  };
  const capacity = emptyWorld().Particles.Capacity;
  assert.equal(count(0), 20);
  assert.equal(count(Math.floor(capacity * 0.6)), 20, "no throttling up to 60 % fill");
  assert.equal(count(capacity - 100), scaled(20, throttle(capacity - 100, capacity)));
  assert.ok(count(capacity - 100) <= 6);
});

test("hit effects grow with the target", () => {
  const radii = [0, 1, 2, 3, 4].map(role => enemyHull(role).Radius);
  for (let i = 1; i < radii.length; i++) {
    assert.ok(hitScale(radii[i]) > hitScale(radii[i - 1]));
    assert.ok(hitSparks(radii[i], 6) >= hitSparks(radii[i - 1], 6));
  }
  assert.ok(hitScale(radii[4]) > 2 * hitScale(radii[0]), "corvette hits read twice as large as drone hits");
  assert.ok(hitSparks(3, 1) >= 6 && hitSparks(200, 200) <= 22, "bounded per hit");
  assert.ok(hitSparks(7, 12) > hitSparks(7, 4), "heavier bolts throw more sparks");
});

function hitEffect(shield) {
  const world = emptyWorld();
  const ship = enemy(world, 0, 2, new Vec3(0, 0, -100));
  ship.Shield = shield ? ship.MaxShield : 0;
  ship.ShieldDelay = 10;
  spawnBolt(world.Lasers, 0, 0, -60, 0, 0, -520, 0, 0, 0, 1, 1, 0);
  for (let i = 0; i < 20 && world.Lasers.Count > 0; i++) step(world, STEP);
  assert.equal(world.Lasers.Count, 0, "the bolt hit");
  return { world, ship, counts: kinds(world) };
}

test("shield hits ripple on the bubble, hull hits throw sparks and shards", () => {
  const shield = hitEffect(true);
  assert.equal(shield.counts[RING], 2, "two rings on the shield surface");
  assert.equal(shield.counts[DEBRIS], 0);
  // The ring lies on the surface facing the shooter (+Z) and sits on the hull side that was hit.
  const p = shield.world.Particles;
  for (let i = 0; i < p.Count; i++) {
    if (p.Kind[i] !== RING) continue;
    assert.ok(p.Data[i * 15 + 14] > 0.5, "ring normal points back at the shooter");
    assert.ok(p.Data[i * 15 + 2] > -100, "ring sits on the near side of the ship");
  }

  const hull = hitEffect(false);
  assert.equal(hull.counts[RING], 0);
  assert.equal(hull.counts[DEBRIS], 1);
  assert.ok(hull.counts[STREAK] >= hitSparks(hull.ship.Radius, 1), "sparks plus glowing shards");
  let towardsShooter = 0, streaks = 0;
  for (let i = 0; i < hull.world.Particles.Count; i++) {
    if (hull.world.Particles.Kind[i] !== STREAK) continue;
    streaks++;
    if (hull.world.Particles.Data[i * 15 + 5] > 0) towardsShooter++;
  }
  assert.ok(towardsShooter > streaks * 0.6, "sparks spray off the surface, not through the ship");
});

test("bolt styles separate every source", () => {
  assert.equal(boltStyles.length, 14);
  const ids = {
    player: boltStyleId(1, true, false, false, 0),
    overdrive: boltStyleId(1, true, true, false, 0),
    focus: boltStyleId(1, true, false, true, 0),
    turret: boltStyleId(0, true, true, true, 0),
    battery: boltStyleId(2, false, false, false, 0),
    drone: boltStyleId(3, false, false, false, 0),
    scout: boltStyleId(4, false, false, false, 1),
    gunship: boltStyleId(5, false, false, false, 2),
    bomber: boltStyleId(6, false, false, false, 3),
    commander: boltStyleId(7, false, false, false, 4),
    blocker: boltStyleId(8, false, false, false, 5),
    splinter: boltStyleId(9, false, false, false, 6),
    mule: boltStyleId(10, false, false, false, 7),
    clamp: boltStyleId(11, false, false, false, 8),
  };
  assert.equal(new Set(Object.values(ids)).size, 14, "each source has a style");
  assert.equal(boltStyleId(0, false, false, false, 0), ids.drone, "a loaded enemy bolt falls back to the plain hostile style");
  assert.equal(boltStyleId(3, false, false, false, 99), ids.clamp, "roles are clamped");

  const style = (name) => boltStyles[ids[name]];
  const hue = (s) => [s.R, s.G, s.B];
  for (const name of Object.keys(ids)) {
    const s = style(name);
    assert.ok(s.CoreR >= s.R * 0.5 && s.CoreR + s.CoreG + s.CoreB > s.R + s.G + s.B, `${name}: the core is brighter than the fringe`);
    assert.ok(s.Thickness > 0.3 && s.Length > 8 && s.Halo > 1 && s.Muzzle > 1);
  }
  for (const a of Object.keys(ids)) for (const b of Object.keys(ids)) {
    if (a >= b) continue;
    const [x, y] = [style(a), style(b)];
    const colour = Math.hypot(...hue(x).map((v, i) => v - hue(y)[i]));
    const shape = Math.abs(x.Thickness - y.Thickness) / Math.max(x.Thickness, y.Thickness);
    assert.ok(colour > 0.3 || shape > 0.3, `${a} and ${b} differ in colour or weight`);
  }
  // Friend and foe never share a hue family: player weapons are cool, hostile fire is warm.
  for (const name of ["player", "overdrive", "focus", "turret"]) assert.ok(style(name).R < 1 && Math.max(style(name).G, style(name).B) > 1.5, name);
  for (const name of ["battery", "drone", "scout", "gunship", "bomber", "commander", "blocker"]) assert.ok(style(name).R > 1.8, name);
  assert.ok(style("focus").B > style("focus").G * 3 && style("focus").R > 0.8, "the pulse-focus kit is violet");
  assert.ok(style("battery").Thickness > 2 * style("commander").Thickness, "the cruiser battery dwarfs ship guns");
});

test("every training weapon has its own bolt, look and muzzle flash", () => {
  const kits = [2, 4, 5, 6, 10, 11]; // Impulsfokus, Repetierer, Plasma, Streulaser, Kryo, Railgun
  assert.deepEqual(kits.map(kit => weapon(shotEffect(kit))), [0, 1, 2, 3, 4, 5]);
  assert.equal(weapon(shotEffect(0)), -1, "the cannon keeps the player style");
  assert.equal(new Set(weaponLooks).size, kits.length);
  const cannon = boltStyles[boltStyleId(1, true, false, false, 0)];
  const all = [cannon, ...weaponStyles];
  for (const s of all) {
    assert.ok(s.R < 1 && Math.max(s.G, s.B) > 1.5, "player weapons stay cool");
    assert.ok(s.CoreR + s.CoreG + s.CoreB > s.R + s.G + s.B && s.Flash > 0.02 && s.Muzzle > 1);
  }
  const ratio = (a, b) => Math.abs(a - b) / Math.max(a, b);
  for (let i = 0; i < all.length; i++) for (let j = i + 1; j < all.length; j++) {
    const [a, b] = [all[i], all[j]];
    const colour = Math.hypot(a.R - b.R, a.G - b.G, a.B - b.B);
    assert.ok(colour > 0.3 || ratio(a.Thickness, b.Thickness) > 0.3 || ratio(a.Length, b.Length) > 0.3, `weapons ${i} and ${j} differ`);
  }
  assert.ok(weaponStyles[5].Length > 2.5 * cannon.Length, "the railgun needle is the longest bolt");
  assert.ok(weaponStyles[2].Thickness > 2 * cannon.Thickness && weaponStyles[2].Halo > 3 * cannon.Halo, "plasma is a fat, glowing orb");
  assert.ok(weaponStyles[1].Flash < cannon.Flash && weaponStyles[5].Flash > 2 * cannon.Flash);

  // Only the player's own bolts show the weapon. Hostile cryo and the wingman keep their look.
  assert.equal(styleOf(1, true, false, false, 0, shotEffect(11)), weaponStyles[5]);
  assert.equal(styleOf(3, false, false, false, 2, shotEffect(10)), boltStyles[boltStyleId(3, false, false, false, 2)]);
  assert.equal(styleOf(1, true, true, false, 0, shotEffect(0)), boltStyles[boltStyleId(1, true, true, false, 0)]);
  assert.equal(lookOf(1, false, false, false, shotEffect(5)), weaponLooks[2]);
  assert.equal(lookOf(2, true, false, false, shotEffect(5)), boltLook(true, false, false));
  assert.equal(lookOf(3, false, true, false, shotEffect(10)), boltLook(false, true, false));

  // Heavy guns kick the camera, light ones do not.
  const kick = kit => recoil(shotEffect(kit));
  assert.ok(kick(11) > kick(5) && kick(5) > kick(6) && kick(6) > 0);
  assert.equal(kick(0) + kick(2) + kick(4) + kick(10), 0);

  // Each look draws its own arrangement of pieces (number, widest and longest piece) and lights its halo.
  const signature = look => {
    const batch = { Count: 0, Capacity: 64, Data: new Float32Array(64 * 20), NeedsUpload: false };
    const s = weaponStyles[weaponLooks.indexOf(look)];
    const lit = pushBolt(batch, look, 0.3, 1.7, 0, 0, 0, 0, 0, 0, 1, s.Length, s.Thickness, s.R, s.G, s.B, s.CoreR, s.CoreG, s.CoreB);
    assert.ok(lit > 0 && batch.Count >= 2, `look ${look}`);
    let wide = 0, long = 0;
    for (let k = 0; k < batch.Count; k++) {
      const d = batch.Data.subarray(k * 20, k * 20 + 16);
      assert.ok(Math.abs(d[14]) <= s.Length, "pieces stay near the bolt");
      wide = Math.max(wide, Math.hypot(d[0], d[1], d[2]) / s.Thickness);
      long = Math.max(long, Math.hypot(d[8], d[9], d[10]) / s.Length);
    }
    return `${batch.Count}:${wide.toFixed(1)}:${long.toFixed(1)}`;
  };
  const signatures = [...weaponLooks].map(signature);
  assert.equal(new Set(signatures).size, signatures.length, `signatures ${signatures}`);
});

test("muzzle flashes track actual barrels, including spread, damaged banks and a full pool", () => {
  const world = emptyWorld(), p = world.Player;
  p.Controls.Fire = true;
  p.ScatterShots = true;
  p.IsDaaFrigate = true;
  p.Systems.Faults[2] = 2;
  step(world, STEP);
  assert.equal(world.Lasers.Count, 4, "two projectiles per working barrel");
  assert.equal(p.LastLaserGuns, 0b1010, "starboard primary and secondary");
  const fired = p.LastLaserAt;
  p.FireCooldown = 0;
  p.Systems.Faults[3] = 2;
  step(world, STEP);
  assert.equal(p.LastLaserAt, fired, "no flash if both banks are disabled");
  p.Systems.Faults.fill(0);
  world.Lasers.Capacity = world.Lasers.Count + 1;
  p.FireCooldown = 0;
  step(world, STEP);
  assert.equal(p.LastLaserGuns, 1, "only the port barrel got a slot");
  resetShip(p, p.Position, identity);
  assert.equal(p.LastLaserGuns, 0);
});

test("each muzzle cools in its own time and even the longest trails grow from the gun", () => {
  for (const style of [...weaponStyles, ...boltStyles.slice(-3)]) {
    assert.equal(muzzleLight(style, 0), 1);
    assert.ok(muzzleLight(style, style.Flash*0.25) > muzzleLight(style, style.Flash*0.75));
    assert.equal(muzzleLight(style, style.Flash), 0);
  }
  const marauders = boltStyles.slice(-3);
  assert.ok(marauders[0].Flash < marauders[1].Flash && marauders[1].Flash < marauders[2].Flash);
  for (const [i, look] of [...weaponLooks, 10].entries()) {
    const s = weaponStyles[i] ?? marauders[2];
    const batch = {Count:0, Capacity:6, Data:new Float32Array(6*20)};
    const travel = 2;
    const length = trailLength(look,s.Length,travel);
    assert.equal(trailLength(look,s.Length,200), s.Length);
    pushBolt(batch, look, 0.1, 0.5, 0,0,-travel+length/2, 0,0,0,1, length,s.Thickness,s.R,s.G,s.B,s.CoreR,s.CoreG,s.CoreB);
    assert.ok(batch.Count >= 2 && batch.Count <= 6);
    for (let j=0;j<batch.Count;j++) {
      const z=batch.Data[j*20+14], half=Math.abs(batch.Data[j*20+10])*0.5;
      assert.ok(z+half <= 1e-5 && z-half >= -travel-1e-5, "no piece runs beyond the muzzle or hit point");
    }
  }
});

test("bolts remember who fired them and keep that through pool compaction", () => {
  const world = emptyWorld();
  world.Player.Controls.Fire = true;
  const foe = enemy(world, 5, 2, new Vec3(0, 0, 2000));
  foe.Controls.Fire = true;
  step(world, STEP);
  assert.equal(world.Lasers.Count, 4);
  const owners = Array.from(world.Lasers.Owner.slice(0, 4));
  assert.deepEqual(owners, [1, 1, 3 + 5, 3 + 5], "player ship, then enemy slot 5");
  killBolt(world.Lasers, 0);
  assert.deepEqual(Array.from(world.Lasers.Owner.slice(0, 3)), [8, 1, 8], "swap-remove moves the owner along");
  spawnBolt(world.Lasers, 0, 0, 0, 0, 0, -520, 0, 0, 0, 1, 10, 0);
  assert.equal(world.Lasers.Owner[3], 0, "a plain spawn (turret, loaded save) has no owner");
  // Firing lights the muzzle: one flash slot carries the shot.
  let lit = 0;
  for (let slot = 0; slot * FLASH_STRIDE < world.Flashes.length; slot++) if (world.Flashes[slot * FLASH_STRIDE + 7] > 0) lit++;
  assert.equal(lit, 2);
  assert.ok(world.Flashes.length / FLASH_STRIDE <= 6, "flashes leave point lights for shields and engines");
});

test("boost and fast enemies leave engine trails, slow ones do not", () => {
  const trail = (setup) => {
    const world = emptyWorld();
    setup(world);
    for (let i = 0; i < 30; i++) step(world, STEP);
    return world.Particles.Count;
  };
  assert.equal(trail(() => {}), 0, "idle: nothing");
  assert.ok(trail(world => { world.Player.Boost = 1; world.Player.Controls.Boost = true; world.Player.Controls.Throttle = 1; }) >= 8, "player boost");
  const fast = trail(world => { const e = enemy(world, 0, 1, new Vec3(0, 0, 0)); e.Velocity = new Vec3(0, 0, -60); e.Controls.Throttle = 1; e.Controls.Boost = true; e.Boost = 1; });
  const slow = trail(world => { const e = enemy(world, 0, 3, new Vec3(0, 0, 0)); e.Velocity = new Vec3(0, 0, -10); });
  assert.ok(fast >= 3, `fast scout trails (${fast})`);
  assert.equal(slow, 0);
  let filled = 0;
  const crowded = trail(world => {
    filled = Math.ceil(world.Particles.Capacity * 0.8);
    for (let i = 0; i < filled; i++) spawnParticle(world.Particles, GLOW, 0, 0, 0, 0, 0, 0, 60, 1, 1, 1, 1);
    world.Player.Boost = 1; world.Player.Controls.Boost = true; world.Player.Controls.Throttle = 1;
  });
  assert.equal(crowded, filled, "no trails once the pool is three quarters full");
  assert.ok(finaleParticles(CAPITAL) > finaleParticles(HEAVY) && finaleParticles(LIGHT) === 0);
});
