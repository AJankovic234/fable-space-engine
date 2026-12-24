import test from 'node:test';
import assert from 'node:assert/strict';
import { AsteroidFieldModule_add as addRock } from '../../build/Engine/Physics/AsteroidField.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import {
  ShipModule_configureHull as configureHull,
  ShipModule_reset as resetShip
} from '../../build/Engine/Physics/ShipState.js';
import {
  WorldModule_create as createWorld,
  WorldModule_reset as resetWorld
} from '../../build/Engine/Physics/SimulationWorld.js';
import { hitShip } from '../../build/Game/Combat/Damage.js';
import { Mission_applyLoadout as loadout, Mission_resetPlayer as resetPlayer } from '../../build/Game/Missions/Mission.js';
import {
  RefitOrder, ShipCatalog_hulls as catalog, ShipCatalog_quote as quote, ShipCatalog_served as served,
  ShipCatalog_shotSound as shotSound, ShipCatalog_startBrief as startBrief, ShipCatalog_startFleet as startFleet, ShipCatalog_valid as valid,
} from '../../build/Ships/ShipCatalog.js';
import {
  ShipHardpoints_vrakGunLeft as leftGun, ShipHardpoints_vrakGunRight as rightGun, ShipHardpoints_vrakSpout as spout,
  ShipHardpoints_vrakBack as seats,
} from '../../build/Engine/Rendering/ProceduralMeshes.js';
import {
  acid, captives, caught, create, createJuice, driftTime, dryDelay, fatal, flingDamage, husked, leapRange, missed, plunder, provision, pullTime, reach,
  readiness, rescueDelay, rescueRange, release, restore, ripe, ripeShare, shakeRoll, soak, softening, spitInterval, stab, thin, threadReach, throwable, tick, toughness, worn,
  yardHull, yardSkin,
} from '../../build/Ships/Equipment/VrakSystems.js';
import { model as vrakHull } from '../../build/Ships/Models/VrakMesh.js';
import { createLoadout, gunFor, missileFor, start as startDuel } from '../../build/Game/Training/Duel.js';
import { aimRack, create as createWeapons } from '../../build/Game/Training/DuelWeapons.js';
import { step as labStep, create as createLab } from '../../build/Game/Training/CombatLab.js';
import { TradeSystem_createCargo as cargo } from '../../build/Game/Economy/TradeSystem.js';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';

const VRAK = 11, SPIT = 28, READY = 0, LEAPING = 1, PULLING = 2, ADRIFT = 1, WORN = 3, dt = 1 / 120;
const near = (a, b, eps = 1e-6) => assert.ok(Math.abs(a - b) < eps, `${a} statt ${b}`);
const gap = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const names = ['LaserFired', 'Pounced', 'Pierced', 'PodTaken', 'ShakenOff', 'PodSeated', 'PodFreed', 'PodRescued', 'HuskFlung', 'HuskBroken', 'ShipDestroyed'];
const count = (w, name) => w.Events.filter(e => e.cases()[e.tag] === name).length;

/// Freier Raum weit über dem Sektor. `spots` sind stehende Ziele relativ zum Jäger, der nach -Z schaut.
function range(spots = [], { hull = 1e6, shield = 0, kit = 0 } = {}) {
  const w = createWorld(5);
  resetPlayer(w.Player);
  resetWorld(w, 0);
  loadout(w.Player, [0, 0, 0], w.Pilot, { Active: VRAK, Owned: 1 << VRAK, Kit: kit, Kits: 1 | (1 << kit) });
  resetShip(w.Player, new Vec3(0, 9000, 0), identity);
  w.Player.Controls.Throttle = 0;
  spots.forEach(([x, y, z], i) => {
    const e = w.Enemies[i];
    resetShip(e, new Vec3(x, 9000 + y, z), identity);
    e.MaxHull = e.Hull = hull;
    e.MaxShield = e.Shield = shield;
    e.ShieldDelay = 1e9;
    e.Controls.Throttle = 0;
    e.CruiseSpeed = 0;
  });
  return w;
}

/// Fliegt `seconds` lang und zählt die Ereignisse, `act(Zeit)` läuft vor, `look(Zeit, Ereignisse)` nach jedem Schritt.
function fly(w, seconds, act = () => {}, look = () => {}) {
  const seen = Object.fromEntries(names.map(name => [name, 0]));
  for (let i = 0; i < Math.round(seconds / dt); i++) {
    act(i * dt);
    w.Events.length = 0;
    step(w, dt);
    const now = Object.fromEntries(names.map(name => [name, count(w, name)]));
    for (const name of names) seen[name] += now[name];
    look(i * dt, now);
  }
  return seen;
}

const leapOnce = w => t => { w.Player.Vrak.Pounce = t === 0; };
const loose = list => list.filter(x => x.Stage === ADRIFT);
/// Den Piloten vor dem Bug samt Kapsel holen, danach die Pause abwarten.
const grab = w => fly(w, 5.5, leapOnce(w));

test('the rostrum spits one blob at a time from its tip, up to its reach', () => {
  const w = range(), p = w.Player;
  let far = 0, shots = 0;
  fly(w, 3, t => { p.Controls.Fire = t < 1; }, (t, now) => {
    if (now.LaserFired) {
      shots++;
      const i = 12 * (w.Lasers.Count - 1);
      assert.ok(Math.hypot(w.Lasers.Data[i] - spout.X, w.Lasers.Data[i + 1] - 9000 - spout.Y) < 0.05);
    }
    for (let k = 0; k < w.Lasers.Count; k++) far = Math.max(far, -w.Lasers.Data[12 * k + 2]);
  });
  assert.ok(Math.abs(shots - 1 / spitInterval) < 2, `${shots} Klumpen in einer Sekunde`);
  assert.ok(Math.abs(far - reach) < 12, `${far} m`);
});

test('spit sticks and keeps digesting shield and hull, but never kills', () => {
  const w = range([[0, 0, -120]], { shield: 1e6 }), e = w.Enemies[0], damage = w.Player.LaserDamage;
  e.ShieldRate = 0;
  let struck = 0, first;
  fly(w, 1.5, t => { w.Player.Controls.Fire = t < 0.05; }, () => { if (e.Shield < 1e6) first ??= 1e6 - e.Shield; });
  near(first, damage, 0.01);
  fly(w, 14, () => { w.Player.Controls.Fire = false; });
  near(1e6 - e.Shield, damage * (1 + acid), 0.05);
  assert.equal(e.Hull, 1e6);

  // Eine fast leere Hülle bleibt bei wenigen Prozent stehen, den Rest holt der Rüssel.
  const weak = range([[0, 0, -120]], { hull: 100 }), prey = weak.Enemies[0];
  prey.Hull = 12;
  soak(prey.Juice, new Vec3(0, 0, 0), 60);
  struck = fly(weak, 12).ShipDestroyed;
  assert.deepEqual([struck, prey.Alive], [0, true]);
  near(prey.Hull, 100 * husked, 1e-6);
});

test('blobs soften the hull, and it dries again once they stop', () => {
  const juice = createJuice();
  for (let i = 0; i < softening / 2; i++) soak(juice, new Vec3(0, 0, 0), 10);
  near(juice.Soft, 0.5);
  for (let t = 0; t < dryDelay - 0.05; t += dt) tick(juice, dt);
  near(juice.Soft, 0.5);
  for (let t = 0; t < 12; t += dt) tick(juice, dt);
  assert.deepEqual([juice.Soft, Math.max(...juice.Sizes)], [0, 0]);

  // Mürbe heißt: Schild weg und Hülle unter der Schwelle, die mit der Weichheit steigt.
  assert.ok(ripeShare(1) > 2 * ripeShare(0) - 1e-9);
  assert.equal(ripe(juice, 24, 100, 0, 1), true);
  assert.equal(ripe(juice, 24, 100, 1, 1), false);
  assert.equal(ripe(juice, 40, 100, 0, 1), false);
  juice.Soft = 1;
  assert.equal(ripe(juice, 40, 100, 0, 1), true);
  juice.Soft = 0;
  assert.equal(ripe(juice, 40, 100, 0, 40 / thin), true);
});

test('soft prey loses its pod: the pilot lands on the back, the ship stays behind empty and whole', () => {
  const w = range([[0, 0, -120]], { hull: 100 }), p = w.Player, s = p.Vrak, e = w.Enemies[0];
  e.Hull = 20;
  p.Hull = 60;
  let rode = 0, pierced, died, sat;
  const seen = fly(w, 4, leapOnce(w), (t, now) => {
    if (now.Pierced) { pierced ??= t; assert.equal(w.Events.find(x => x.cases()[x.tag] === 'Pierced').fields[2], true); }
    if (s.Stage === PULLING && t > pierced + 0.3) rode = Math.max(rode, gap(p.Position, e.Position));
    if (now.ShipDestroyed) died ??= t;
    if (now.PodSeated) sat ??= t;
  });
  assert.deepEqual([seen.Pounced, seen.Pierced, seen.PodTaken, seen.ShipDestroyed, seen.PodSeated], [1, 1, 1, 1, 1]);
  assert.ok(pierced < 0.8, `${pierced} s im Sprung`);
  near(died - pierced, pullTime(e.Radius), 0.03);
  assert.ok(rode > 1 && rode < 12, `${rode} m über der Beute`);
  assert.ok(e.Juice.Hollow && !e.Alive);
  assert.ok(sat > died);
  assert.deepEqual([s.Stage, worn(s), s.Taken], [READY, 1, 1]);
  // Das leere Schiff treibt dort, wo es war, und verschwindet erst nach langer Zeit.
  const [husk, ...others] = loose(s.Husk);
  assert.deepEqual([others.length, husk.Skin], [0, e.Juice.Skin]);
  assert.ok(gap(husk.Position, e.Position) < 12, `${gap(husk.Position, e.Position)} m abgetrieben`);
  fly(w, 4);
  near(p.Hull, 60 + p.MaxHull * plunder(e.Radius), 0.5);
  fly(w, driftTime);
  assert.deepEqual([loose(s.Husk).length, worn(s)], [0, 1]);
});

test('hard prey only takes the stab, a quarter of it past the shield, and the rostrum needs a long rest', () => {
  const w = range([[0, 0, -120]], { shield: 1000 }), p = w.Player, s = p.Vrak, e = w.Enemies[0];
  let hurt;
  const seen = fly(w, 1, leapOnce(w), (t, now) => { if (now.Pierced) hurt = [1e6 - e.Hull, 1000 - e.Shield]; });
  assert.deepEqual([seen.Pierced, seen.PodTaken, s.Stage], [1, 0, READY]);
  near(hurt[0], p.LaserDamage * stab * 0.25, 0.01);
  near(hurt[0] + hurt[1], p.LaserDamage * stab, 0.01);
  assert.ok(s.Rest > missed - 1 && s.Rest < missed);
  assert.equal(fly(w, 1, () => { s.Pounce = true; }).Pounced, 0);
  assert.ok(e.Juice.Soft > 0.3);
  assert.ok(missed > caught);
});

test('prey that the stab alone would kill is opened instead: the pilot is wanted alive', () => {
  const shot = 60 / stab, juice = createJuice();
  assert.deepEqual([[40, 20], [40, 21], [14, 1e6], [16, 1e6]].map(([hull, shield]) => fatal(juice, hull, shield, shot)), [true, false, true, false]);
  juice.Crewed = false;
  assert.equal(fatal(juice, 40, 0, shot), false, 'eine Drohne zersticht er einfach');

  const w = range([[0, 0, -120]], { shield: 10 }), e = w.Enemies[0], power = w.Player.LaserDamage * stab;
  e.Hull = power - 12;
  e.MaxHull = 2 * power;
  assert.equal(ripe(e.Juice, e.Hull, e.MaxHull, e.Shield, w.Player.LaserDamage), false);
  assert.deepEqual([fly(w, 4, leapOnce(w)).PodTaken, e.Alive, worn(w.Player.Vrak)], [1, false, 1]);
});

test('the leap needs prey ahead, in range and without a rock in between', () => {
  const tries = spot => fly(range([spot]), 0.1).Pounced;
  for (const spot of [[0, 0, -120], [0, 0, 120], [120, 0, -40], [0, 0, -leapRange - 30]]) {
    const w = range([spot]);
    assert.equal(fly(w, 0.1, leapOnce(w)).Pounced, spot[2] === -120 ? 1 : 0, `${spot}`);
  }
  assert.equal(tries([0, 0, -120]), 0, 'ohne Befehl kein Sprung');
  const w = range([[0, 0, -120]]);
  addRock(w.Asteroids, 0, 9000, -60, 0, 0, 0, 12, 0, 1, 0, 0, 0, 1, 1, 1, 0);
  assert.equal(fly(w, 0.5, leapOnce(w)).Pounced, 0);

  // Der Spieler erfährt, ob Beute fehlt oder nur ein Fels im Weg liegt.
  const told = world => {
    const weapons = createWeapons(1);
    weapons.Fire = true;
    aimRack(weapons, undefined, world, 0, 1 / 120);
    return weapons.Notice;
  };
  assert.equal(told(w), 'KEIN FREIER WEG ZUR BEUTE');
  assert.equal(told(range([[0, 0, 120]])), 'KEINE BEUTE VOR DER NASE');
  assert.equal(told(range([[0, 0, -120]])), '');
});

test('the marked target goes first, otherwise the soft one', () => {
  const pick = favored => {
    const w = range([[-20, 0, -90], [25, 0, -120]], { hull: 100 });
    w.Enemies[1].Hull = 10;
    w.Player.Vrak.Favored = favored;
    fly(w, 0.05, leapOnce(w));
    return [w.Player.Vrak.Stage, w.Player.Vrak.Prey];
  };
  assert.deepEqual([pick(-1), pick(0), pick(1)], [[LEAPING, 1], [LEAPING, 0], [LEAPING, 1]]);
});

test('a drone has nobody to take and bursts like any other', () => {
  const kill = crewed => {
    const w = range([[0, 0, -100]], { hull: 30 }), p = w.Player;
    w.Enemies[0].Juice.Crewed = crewed;
    p.Hull = 60;
    let debris = 0;
    const seen = fly(w, 4, leapOnce(w), (t, now) => { if (now.ShipDestroyed) debris = w.Particles.Count; });
    return { seen, debris, hull: p.Hull, worn: worn(p.Vrak), husks: loose(p.Vrak.Husk).length };
  };
  const drone = kill(false), pilot = kill(true);
  assert.deepEqual([drone.seen.ShipDestroyed, drone.seen.PodTaken, drone.worn, drone.husks, drone.hull], [1, 0, 0, 0, 60]);
  assert.deepEqual([pilot.seen.ShipDestroyed, pilot.seen.PodTaken, pilot.worn, pilot.husks], [1, 1, 1, 1]);
  assert.ok(pilot.hull > 60 && drone.debris > pilot.debris + 20, `${drone.debris} gegen ${pilot.debris} Trümmer`);
});

test('the resin around the pods takes hull damage first, then the pod drifts free with its pilot', () => {
  const w = range([[0, 0, -100]], { hull: 100 }), p = w.Player, s = p.Vrak;
  w.Enemies[0].Hull = 10;
  grab(w);
  const strength = toughness(100);
  near(s.Pod.find(x => x.Stage === WORN).Strength, strength);
  p.Shield = 5;
  const before = p.Hull;
  hitShip(w, p, 25, false);
  near(s.Pod.find(x => x.Stage === WORN).Strength, strength - 20);
  assert.deepEqual([p.Shield, p.Hull], [0, before]);
  hitShip(w, p, strength, false);
  near(before - p.Hull, 20);
  assert.equal(fly(w, 0.05).PodFreed, 1);
  assert.deepEqual([worn(s), loose(s.Pod).length], [0, 1]);
  fly(w, 2);
  assert.ok(gap(loose(s.Pod)[0].Position, p.Position) > 5);
});

test('the thread hurls an empty ship for five shots and never a captive, a miss drifts on', () => {
  const w = range([[0, 0, -100], [4, 0, -260]], { hull: 1e6 }), p = w.Player, s = p.Vrak, e = w.Enemies[1];
  w.Enemies[0].MaxHull = 100;
  w.Enemies[0].Hull = 10;
  grab(w);
  p.Position = p.PrevPosition = new Vec3(0, 9000, 0);
  p.Rotation = p.PrevRotation = identity;
  p.Velocity = new Vec3(0, 0, 0);
  assert.ok(throwable(s, p.Position));
  assert.equal(throwable(s, new Vec3(0, 9000 + threadReach + 100, 0)), undefined, 'zu weit weg');
  const seen = fly(w, 2, t => { s.Fling = t === 0; });
  assert.deepEqual([seen.HuskFlung, seen.HuskBroken, worn(s), throwable(s, p.Position)], [1, 1, 1, undefined]);
  near(1e6 - e.Hull, p.LaserDamage * flingDamage, 0.01);

  const miss = range([[0, 0, -100]], { hull: 100 });
  miss.Enemies[0].Hull = 10;
  grab(miss);
  assert.equal(fly(miss, 3, t => { miss.Player.Vrak.Fling = t === 0; }).HuskFlung, 1);
  assert.deepEqual([loose(miss.Player.Vrak.Husk).length, worn(miss.Player.Vrak)], [1, 1]);

  // Ein großes Schiff bewegt der Faden nicht.
  const big = range([[0, 0, -100]], { hull: 100 });
  Object.assign(big.Enemies[0], { Hull: 10, Radius: 14 });
  grab(big);
  assert.deepEqual([loose(big.Player.Vrak.Husk).length, throwable(big.Player.Vrak, big.Player.Position)], [1, undefined]);

  // Ein neuer Anflug lässt draußen alles zurück, die Kapsel bleibt kleben.
  resetShip(p, new Vec3(0, 9000, 0), identity);
  resetShip(miss.Player, new Vec3(0, 9000, 0), identity);
  assert.deepEqual([worn(s), loose(miss.Player.Vrak.Husk).length], [1, 0]);
});

test('three pods fit on the back, the one with the thinnest resin makes room for a fourth', () => {
  const w = range([[0, 0, -100], [0, 0, -101], [0, 0, -102], [0, 0, -103]], { hull: 100 }), s = w.Player.Vrak;
  for (const [i, e] of w.Enemies.slice(0, 4).entries()) {
    e.Hull = 10;
    for (const other of w.Enemies.slice(0, 4)) if (other !== e && other.Alive) other.Position = new Vec3(0, 9000 + 900 * (i + 2), 0);
    resetShip(w.Player, new Vec3(0, 9000, 0), identity);
    e.Position = e.PrevPosition = new Vec3(0, 9000, -100);
    if (i === 3) s.Pod.find(x => x.Seat === 1).Strength = 5;
    grab(w);
  }
  assert.deepEqual([s.Taken, worn(s), loose(s.Pod).length], [4, 3, 0]);
  const back = s.Pod.filter(x => x.Stage === WORN);
  assert.deepEqual(back.map(x => x.Seat).sort(), [0, 1, 2]);
  for (const x of back) near(x.Strength, toughness(100));
});

test('every pod seat hovers just above the skin of back and wings', () => {
  const v = vrakHull().Vertices, at = (i, k) => v[i + k];
  for (const seat of seats) {
    let skin = -Infinity;
    for (let i = 0; i < v.length; i += 30) {
      const [ax, ay, az, bx, by, bz, cx, cy, cz] = [0, 1, 2, 10, 11, 12, 20, 21, 22].map(k => at(i, k));
      const d = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz);
      if (Math.abs(d) < 1e-12) continue;
      const u = ((bz - cz) * (seat.X - cx) + (cx - bx) * (seat.Z - cz)) / d, w = ((cz - az) * (seat.X - cx) + (ax - cx) * (seat.Z - cz)) / d;
      if (u >= 0 && w >= 0 && u + w <= 1) skin = Math.max(skin, u * ay + w * by + (1 - u - w) * cy);
    }
    // Die Kapsel ist gut siebzig Zentimeter hoch, ihre Kufen stecken im Harz.
    assert.ok(seat.Y - skin > 0.24 && seat.Y - skin < 0.38, `Platz bei ${seat.X}, ${seat.Z}: ${seat.Y - skin} m über der Haut`);
  }
});

test('captives survive a refit, come free when the ship dies, and other hulls carry none', () => {
  const w = range([[0, 0, -100]], { hull: 100 }), p = w.Player;
  w.Enemies[0].Hull = 10;
  grab(w);
  const kept = captives(p.Vrak);
  assert.equal(kept.length, 1);
  loadout(p, [1, 1, 1], w.Pilot, { Active: VRAK, Owned: 1 << VRAK, Kit: 0, Kits: 1 });
  assert.deepEqual(captives(p.Vrak), kept);
  p.Alive = false;
  w.Events.length = 0;
  step(w, dt);
  assert.deepEqual([worn(p.Vrak), loose(p.Vrak.Pod).length, count(w, 'PodFreed')], [0, 1, 1]);
  p.Alive = true;
  configureHull(p, false, false, false, false);
  assert.equal(p.Vrak, undefined);
  const state = create();
  restore(state, kept);
  assert.equal(worn(state), 1);
});

test('a pod that drifts free is rescued by whoever fights the bug and flies close, not by the bug itself', () => {
  const w = range([[0, 0, -100], [0, 0, -400]], { hull: 100 }), p = w.Player, friend = w.Enemies[1];
  w.Enemies[0].Hull = 10;
  grab(w);
  p.Alive = false;
  const alone = fly(w, rescueDelay + 1);
  assert.deepEqual([alone.PodFreed, alone.PodRescued], [1, 0], 'zu weit weg');
  const [pod] = loose(p.Vrak.Pod);
  const at = off => { friend.Position = friend.PrevPosition = new Vec3(pod.Position.X, pod.Position.Y + friend.Radius + off, pod.Position.Z); friend.Velocity = pod.Velocity; };
  assert.equal(fly(w, 0.1, () => at(rescueRange + 3)).PodRescued, 0);
  assert.equal(fly(w, 0.1, () => at(rescueRange - 3)).PodRescued, 1);
  assert.equal(loose(p.Vrak.Pod).length, 0);
});

test('missile pod and loader shorten the rest of the rostrum', () => {
  const s = create(), rest = (pod, loader) => { provision(s, pod, loader); release(s, missed); return s.Rest; };
  const plain = rest(false, false), pod = rest(true, false), both = rest(true, true);
  assert.equal(plain, missed);
  assert.ok(both < pod && pod < plain);
  assert.equal(readiness(s), 0);
  s.Rest = 0;
  assert.equal(readiness(s), 1);
});

test('a fitted gun kit replaces the spit with two barrels, the rostrum stays', () => {
  const w = range([[0, 0, -100]], { kit: 5, hull: 30 }), p = w.Player;
  p.Controls.Fire = true;
  step(w, dt);
  assert.equal(w.Lasers.Count, 2);
  near(w.Lasers.Data[0], leftGun.X, 0.05);
  near(w.Lasers.Data[12], rightGun.X, 0.05);
  p.Controls.Fire = false;
  w.Lasers.Count = 0;
  assert.equal(fly(w, 3, leapOnce(w)).PodTaken, 1);
  assert.deepEqual([shotSound(VRAK, 0), shotSound(VRAK, 5)], [SPIT, 5]);
  assert.deepEqual([gunFor(VRAK, 0), missileFor(VRAK, 0)], ['Speichel', 'Rüssel']);
});

test('only the black market in Drift-9 sells the hull, the battle modes hand it out', () => {
  const ships = startFleet(0, ''), order = new RefitOrder(0, [VRAK]);
  assert.equal(catalog[VRAK].Name, 'Vrak-Ghulath');
  assert.deepEqual([served(ships, true, false, order), served(ships, false, true, order)], [false, true]);
  assert.equal(quote(ships, cargo(16), 1e9, false, order).fields[0], 'Nur auf dem Schwarzmarkt in Drift-9');
  assert.ok(valid(startFleet(VRAK, '')));
  assert.match(startBrief(VRAK, false), /Rettungskapsel samt Pilot/);
});

test('training and lab arm the hull, and the lab pilots take each other or roll free', () => {
  const s = createLoadout(VRAK, 0, 0, 1, true, false, 0, false), p = s.World.Player;
  startDuel(s);
  assert.deepEqual([p.Vrak !== undefined, p.Alive, p.MaxHull, p.ShotEffect, s.World.Enemies.length], [true, true, catalog[VRAK].BaseHull, SPIT, 2]);

  const side = (Hull, Missile, Skill = 2) => ({ Hull, Kit: 0, Skill, Count: 1, Style: 0, Missile, Flares: false });
  const seen = { Pounced: 0, Pierced: 0, PodTaken: 0, ShakenOff: 0 };
  let missiles = 0;
  for (const Seed of [2608, 2609, 2610, 2611, 2612, 2613]) {
    const lab = createLab({ Blue: side(VRAK, 1), Red: side(3, 0, Seed % 2 ? 0 : 2), Seed });
    assert.deepEqual([yardHull(lab.World.Enemies[0].Juice.Skin), yardHull(yardSkin(-1))], [3, -1]);
    for (let i = 0; i < 120 * 60 && !lab.Outcome; i++) {
      labStep(lab);
      for (const name of Object.keys(seen)) seen[name] += count(lab.World, name);
    }
    missiles += lab.BlueStats.Missiles;
  }
  assert.ok(seen.Pounced > 3 && seen.Pierced > 2 && seen.PodTaken > 0 && seen.ShakenOff > 0, JSON.stringify(seen));
  assert.equal(missiles, 0);
  assert.ok(shakeRoll > 0);
});
