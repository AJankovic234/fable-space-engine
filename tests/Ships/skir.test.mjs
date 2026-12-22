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
import { Mission_applyLoadout as loadout, Mission_resetPlayer as resetPlayer } from '../../build/Game/Missions/Mission.js';
import {
  RefitOrder, ShipCatalog_hulls as catalog, ShipCatalog_quote as quote, ShipCatalog_served as served,
  ShipCatalog_shotSound as shotSound, ShipCatalog_startBrief as startBrief, ShipCatalog_startFleet as startFleet, ShipCatalog_valid as valid,
} from '../../build/Ships/ShipCatalog.js';
import { ShipHardpoints_skirGunLeft as leftClaw, ShipHardpoints_skirGunRight as rightClaw } from '../../build/Engine/Rendering/ProceduralMeshes.js';
import { CapitalFlight_create as cruiser, CapitalFlight_gunOffsets as guns, CapitalFlight_position as center } from '../../build/Game/Flight/CapitalFlight.js';
import {
  feed, holdTime, reach, rest, rip, ripFloor, ripFull, shortest, snapLength, stabDamage, tow, venomTime,
} from '../../build/Ships/Equipment/SkirSystems.js';
import { createLoadout, gunFor, start as startDuel } from '../../build/Game/Training/Duel.js';
import { step as labStep, create as createLab } from '../../build/Game/Training/CombatLab.js';
import { TradeSystem_createCargo as hold } from '../../build/Game/Economy/TradeSystem.js';
import { Vec3, QuatModule_forward as forward, QuatModule_identity as identity, QuatModule_right as right } from '../../build/Engine/Math/Math3D.js';

const SKIR = 9, BARB = 25, READY = 0, FLYING = 1, HOOKED = 2, REELING = 3, SHIP = 0, ROCK = 1, HULK = 2, dt = 1 / 120;
const near = (a, b, eps = 1e-6) => assert.ok(Math.abs(a - b) < eps, `${a} statt ${b}`);
const length = v => Math.hypot(v.X, v.Y, v.Z);
const between = (a, b) => length(new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z));
const count = (w, name) => w.Events.filter(e => e.cases()[e.tag] === name).length;
const names = ['LaserFired', 'Stung', 'Drained', 'Ripped', 'Snapped', 'Sheathed'];

/// Freier Raum weit über dem Sektor. `spots` sind Ziele relativ zum Jäger, der nach -Z schaut:
/// stehend, praktisch unzerstörbar und auf Wunsch mit Schild.
function range(spots = [], { shield = 0, kit = 0 } = {}) {
  const w = createWorld(3);
  resetPlayer(w.Player);
  resetWorld(w, 0);
  loadout(w.Player, [0, 0, 0], w.Pilot, { Active: SKIR, Owned: 1 << SKIR, Kit: kit, Kits: 1 | (1 << kit) });
  resetShip(w.Player, new Vec3(0, 9000, 0), identity);
  w.Player.Controls.Throttle = 0;
  spots.forEach(([x, y, z], i) => {
    const e = w.Enemies[i];
    resetShip(e, new Vec3(x, 9000 + y, z), identity);
    e.MaxHull = e.Hull = 1e6;
    e.MaxShield = e.Shield = shield;
    e.ShieldDelay = 1e9;
    e.Controls.Throttle = 0;
    e.CruiseSpeed = 0;
  });
  return w;
}

/// Fliegt `seconds` lang, zählt die Ereignisse und ruft je Schritt `look(Zeit, Ereignisse des Schritts)`.
function fly(w, seconds, trigger, look = () => {}) {
  const seen = Object.fromEntries(names.map(name => [name, 0]));
  for (let i = 0; i < Math.round(seconds / dt); i++) {
    w.Player.Controls.Fire = trigger(i * dt);
    w.Events.length = 0;
    step(w, dt);
    const now = Object.fromEntries(names.map(name => [name, count(w, name)]));
    for (const name of names) seen[name] += now[name];
    look(i * dt, now);
  }
  return seen;
}

test('the barb stings, drains the shield into its own and the auto release rips it out', () => {
  const w = range([[0, 0, -180]], { shield: 200 }), p = w.Player, e = w.Enemies[0], s = p.Skir;
  p.Shield = 10;
  p.ShieldDelay = 1e9;
  let stung, before = 200, sipped = 0, torn;
  const seen = fly(w, 7, t => torn === undefined, (t, now) => {
    if (now.Stung) {
      stung = t;
      near(200 - e.Shield, p.LaserDamage * stabDamage, 1e-6);
      sipped = 0;
    } else if (now.Drained) sipped += before - e.Shield;
    if (now.Ripped) torn = t;
    before = e.Shield;
  });
  assert.equal(w.Lasers.Count, 0, 'kein gewöhnlicher Bolzen');
  assert.deepEqual([seen.LaserFired, seen.Stung, seen.Ripped, seen.Snapped, seen.Sheathed], [1, 1, 1, 0, 1]);
  assert.ok(stung > 0.3 && stung < 0.6, `Treffer nach ${stung} s`);
  near(torn - stung, holdTime, 0.05);
  assert.ok(sipped > 50 && e.Hull < 1e6, 'erst der Schild, dann die Hülle');
  near(p.Shield, Math.min(p.MaxShield, 10 + feed * sipped), 1e-3);
  assert.equal(s.Stage, READY);
});

test('ripping hurts more the longer the venom flows, and a tap only recalls the barb', () => {
  near(rip(0), ripFloor);
  near(rip(1), ripFull);
  const wound = seconds => {
    const w = range([[0, 0, -120]]), e = w.Enemies[0];
    let damage, before = 1e6, stung = 1e9;
    fly(w, seconds + 1.5, t => t < stung + seconds, (t, now) => {
      if (now.Stung) stung = t;
      if (now.Ripped) damage = before - e.Hull;
      before = e.Hull;
    });
    return damage / w.Player.LaserDamage;
  };
  const early = wound(0.5), late = wound(venomTime + 0.2);
  assert.ok(early >= ripFloor && early < 1.6, `${early} Schuss`);
  assert.ok(late >= ripFull - 1e-6 && late < ripFull + 0.6, `${late} Schuss`);

  const w = range(), s = w.Player.Skir;
  let far = 0;
  const seen = fly(w, 3, t => t < 0.05, () => { if (s.Stage !== READY) far = Math.max(far, between(s.Position, w.Player.Position)); });
  assert.deepEqual([seen.LaserFired, seen.Stung, seen.Ripped, seen.Sheathed], [1, 0, 0, 1]);
  assert.ok(far > 20 && far < reach / 2, `${far} m`);
});

test('a miss flies to full reach, comes home and rests before the next shot', () => {
  const w = range(), s = w.Player.Skir;
  let far = 0, home, again;
  const stages = new Set();
  fly(w, 5, () => true, (t, now) => {
    stages.add(s.Stage);
    if (s.Stage !== READY) far = Math.max(far, between(s.Position, w.Player.Position));
    if (now.Sheathed) home ??= t;
    else if (now.LaserFired && home !== undefined) again ??= t;
  });
  assert.ok(Math.abs(far - reach) < 12, `${far} m`);
  assert.deepEqual([...stages].sort(), [READY, FLYING, REELING].sort());
  near(again - home, rest, 0.05);
});

test('the sinew reels the fighter in, stops it before the hull and hardly moves heavy prey', () => {
  const w = range([[0, 0, -200]]), p = w.Player, e = w.Enemies[0], hull = p.Hull;
  let closest = 1e9, fastest = 0;
  fly(w, 5, () => true, t => {
    p.Controls.Boost = t > 0.8;
    p.Controls.Throttle = t > 0.8 ? 1 : 0;
    closest = Math.min(closest, between(p.Position, e.Position));
    fastest = Math.max(fastest, length(p.Velocity));
  });
  assert.ok(fastest > 60, `${fastest} m/s`);
  assert.ok(closest > shortest * 0.8 && closest < 75, `${closest} m`);
  assert.equal(p.Hull, hull, 'kein Zusammenstoß');
  assert.ok(e.Position.Z > -200, 'die Beute gibt etwas nach');
  assert.ok(tow(4, 16) < tow(4, 4) / 10);
});

test('the fighter swings around a rock on its sinew and is flung out faster', () => {
  const w = range(), p = w.Player, s = p.Skir;
  addRock(w.Asteroids, 0, 9000, -160, 0, 0, 0, 24, 0, 1, 0, 0, 0, 1, 1, 1, 0);
  let turned = 0, last = null, fastest = 0, caught = -1;
  const seen = fly(w, 6, t => t < 4.5, t => {
    p.Controls.Throttle = 1;
    p.Controls.Boost = t > 3.5 && t < 4.5;
    p.Controls.Yaw = 0;
    fastest = Math.max(fastest, length(p.Velocity));
    if (s.Stage !== HOOKED) return;
    caught = s.Catch;
    const x = s.Position.X - p.Position.X, z = s.Position.Z - p.Position.Z, d = Math.hypot(x, z), angle = Math.atan2(x, z);
    if (last !== null) turned += Math.atan2(Math.sin(angle - last), Math.cos(angle - last));
    last = angle;
    // Nase quer zur Sehne halten.
    const side = right(p.Rotation);
    p.Controls.Yaw = Math.max(-1, Math.min(1, -3 * (-z / d * side.X + x / d * side.Z)));
  });
  assert.equal(caught, ROCK);
  assert.ok(Math.abs(turned) > Math.PI, `${turned * 180 / Math.PI} Grad`);
  assert.ok(fastest > p.CruiseSpeed * 1.2, `${fastest} m/s`);
  assert.deepEqual([seen.Drained, seen.Snapped], [0, 0], 'Fels gibt nichts her und hält beliebig lange');
});

test('a rock on the line cuts the sinew, and so does too much distance', () => {
  const w = range([[0, 0, -200]]);
  let stung = false, placed = false;
  const seen = fly(w, 2, () => !placed || w.Player.Skir.Stage === HOOKED, (t, now) => {
    stung ||= now.Stung > 0;
    if (stung && !placed) {
      addRock(w.Asteroids, 0, 9000, -100, 0, 0, 0, 20, 0, 1, 0, 0, 0, 1, 1, 1, 0);
      placed = true;
    }
  });
  assert.deepEqual([seen.Stung, seen.Snapped, seen.Ripped], [1, 1, 0]);

  const far = range([[0, 0, -250]]), e = far.Enemies[0];
  const torn = fly(far, 2, () => far.Player.Skir.Stage !== REELING, (t, now) => {
    if (now.Stung) e.Position = new Vec3(0, 9000, -snapLength - 40);
  });
  assert.deepEqual([torn.Stung, torn.Snapped, torn.Ripped], [1, 1, 0]);
});

test('the barb drains a cruiser gun and lets go when the cruiser leaves', () => {
  const w = range(), p = w.Player, state = w.Customs = cruiser(), full = state.Guns[0];
  const gun = new Vec3(center.X + guns[0].X, center.Y + guns[0].Y, center.Z + guns[0].Z);
  resetShip(p, new Vec3(gun.X, gun.Y, gun.Z + 150), identity);
  p.MaxShield = p.Shield = 1e6;
  let caught = -1;
  const seen = fly(w, 2, () => true, () => { if (p.Skir.Stage === HOOKED) caught = p.Skir.Catch; });
  assert.equal(caught, HULK);
  assert.ok(seen.Drained > 3 && state.Guns[0] < full, `${state.Guns[0]} von ${full}`);
  w.Customs = undefined;
  assert.doesNotThrow(() => fly(w, 0.1, () => true));
  assert.equal(p.Skir.Stage, REELING);
});

test('resetting the ship sheathes the barb, and other hulls have none', () => {
  const w = range([[0, 0, -120]]), p = w.Player;
  fly(w, 1, () => true);
  assert.equal(p.Skir.Stage, HOOKED);
  assert.equal(p.Skir.Catch, SHIP);
  resetShip(p, p.Position, identity);
  assert.deepEqual([p.Skir.Stage, p.Skir.Venom, p.Skir.Prey], [READY, 0, -1]);
  configureHull(p, false, false, false, false);
  assert.equal(p.Skir, undefined);
});

test('a fitted gun kit replaces the stinger with two barrels in the claws', () => {
  const w = range([], { kit: 5 }), p = w.Player;
  p.Controls.Fire = true;
  step(w, dt);
  assert.equal(w.Lasers.Count, 2);
  near(w.Lasers.Data[0], leftClaw.X, 0.05);
  near(w.Lasers.Data[12], rightClaw.X, 0.05);
  assert.equal(p.Skir.Stage, READY);
  assert.deepEqual([shotSound(SKIR, 0), shotSound(SKIR, 5)], [BARB, 5]);
  assert.equal(gunFor(SKIR, 0), 'Sehnenstachel');
});

test('only the black market in Drift-9 sells the hull, the battle modes hand it out', () => {
  const ships = startFleet(0, ''), order = new RefitOrder(0, [SKIR]);
  assert.equal(catalog[SKIR].Name, 'Skir-Uzath');
  assert.deepEqual([served(ships, true, false, order), served(ships, false, true, order)], [false, true]);
  assert.equal(quote(ships, hold(16), 1e9, false, order).fields[0], 'Nur auf dem Schwarzmarkt in Drift-9');
  assert.ok(valid(startFleet(SKIR, '')));
  assert.match(startBrief(SKIR, false), /Stachel/);
});

test('training and lab give the fighter its stinger, and the lab pilot knows how to hang on', () => {
  const s = createLoadout(SKIR, 0, 0, 1, true, false, 0, false), p = s.World.Player;
  startDuel(s);
  assert.ok(p.Skir && p.Alive);
  assert.deepEqual([p.MaxHull, p.ShotEffect], [catalog[SKIR].BaseHull, BARB]);

  const side = Hull => ({ Hull, Kit: 0, Skill: 2, Count: 1 });
  const lab = createLab({ Blue: side(SKIR), Red: side(1), Seed: 2608 });
  const seen = { Stung: 0, Drained: 0, Ripped: 0 };
  for (let i = 0; i < 120 * 40 && !lab.Outcome; i++) {
    labStep(lab);
    for (const name of Object.keys(seen)) seen[name] += count(lab.World, name);
  }
  assert.ok(seen.Stung > 0 && seen.Drained > 5 && seen.Ripped > 0, JSON.stringify(seen));
  assert.ok(length(forward(p.Rotation)) > 0.99);
});
