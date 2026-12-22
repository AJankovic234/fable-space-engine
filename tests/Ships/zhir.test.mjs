import test from 'node:test';
import assert from 'node:assert/strict';
import { AsteroidFieldModule_add as addRock } from '../../build/Engine/Physics/AsteroidField.js';
import { LaserPoolModule_blades as airborne } from '../../build/Engine/Physics/LaserPool.js';
import { heldBlades as held, step } from '../../build/Engine/Physics/Physics.js';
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
  RefitOrder, ShipCatalog_equip as equip, ShipCatalog_hulls as catalog, ShipCatalog_quote as quote, ShipCatalog_served as served,
  ShipCatalog_shotSound as shotSound, ShipCatalog_startBrief as startBrief, ShipCatalog_startFleet as startFleet, ShipCatalog_valid as valid,
} from '../../build/Ships/ShipCatalog.js';
import { ShipHardpoints_zhirGunLeft as leftJaw, ShipHardpoints_zhirGunRight as rightJaw } from '../../build/Engine/Rendering/ProceduralMeshes.js';
import {
  bladeDamage, charge, course, createDart, dart, dartRest, dartSpeed, reach, ready, returnGain, shortest, throwInterval,
} from '../../build/Ships/Equipment/ZhirSystems.js';
import { MissileProfiles_interceptor as interceptor } from '../../build/Game/Combat/MissileProfiles.js';
import { createLoadout, gunFor, missileFor, start as startDuel } from '../../build/Game/Training/Duel.js';
import { step as labStep, create as createLab } from '../../build/Game/Training/CombatLab.js';
import { TradeSystem_createCargo as hold } from '../../build/Game/Economy/TradeSystem.js';
import { Vec3, Vec3Module_zero as zero, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';

const ZHIR = 7, KHAR = 6, SICKLE = 24, Blades = 6, OUTBOUND = 1, HOMEWARD = 2, dt = 1 / 120;
const near = (a, b, eps = 1e-6) => assert.ok(Math.abs(a - b) < eps, `${a} statt ${b}`);
const hull = i => new RefitOrder(0, [i]);
const count = (w, name) => w.Events.filter(e => e.cases()[e.tag] === name).length;

/// Freier Raum weit über dem Sektor. Gegner stehen als unzerstörbare Ziele auf der Schusslinie.
function range(distances = [], kit = 0) {
  const w = createWorld(3);
  resetPlayer(w.Player);
  resetWorld(w, 0);
  loadout(w.Player, [0, 0, 0], w.Pilot, { Active: ZHIR, Owned: 1 << ZHIR, Kit: kit, Kits: 1 | (1 << kit) });
  resetShip(w.Player, new Vec3(0, 9000, 0), identity);
  w.Player.Controls.Throttle = 0;
  distances.forEach((z, i) => {
    const e = w.Enemies[i];
    resetShip(e, new Vec3(0, 9000, -z), identity);
    e.MaxHull = e.Hull = 1e6;
    e.Shield = 0;
    e.ShieldDelay = 1e9;
    e.Controls.Throttle = 0;
    e.CruiseSpeed = 0;
  });
  return w;
}

/// Fliegt `seconds` lang und ruft je Schritt `look`. Liefert die Schäden der Ziele in Trefferreihenfolge.
function fly(w, seconds, trigger, look = () => {}) {
  const wounds = [], hulls = w.Enemies.map(e => e.Hull);
  for (let i = 0; i < Math.round(seconds / dt); i++) {
    w.Player.Controls.Fire = trigger(i * dt);
    w.Events.length = 0;
    step(w, dt);
    w.Enemies.forEach((e, k) => {
      if (e.Hull < hulls[k] - 1e-6) wounds.push({ target: k, damage: hulls[k] - e.Hull, time: i * dt });
      hulls[k] = e.Hull;
    });
    look(i * dt);
  }
  return wounds;
}

test('six blades leave the jaws in turn, then the thrower waits until one comes home', () => {
  const w = range(), p = w.Player, sides = [], starts = [];
  assert.ok(p.IsZhir && !p.IsKhar && !p.IsRaupe && !p.IsDaaFrigate);
  assert.equal(held(w, p, 0), Blades);
  let before = 0, most = 0, caught = 0;
  fly(w, 3, () => true, t => {
    const now = airborne(w.Lasers, 1), home = count(w, 'BladeCaught');
    if (now + home > before) {
      sides.push(Math.sign(w.Lasers.Data[(w.Lasers.Count - 1) * 12]));
      starts.push(t);
    }
    before = now;
    most = Math.max(most, now);
    caught += home;
    assert.equal(held(w, p, 0), Blades - now);
  });
  assert.equal(most, Blades, 'nie mehr als sechs Klingen in der Luft');
  assert.deepEqual(sides.slice(0, Blades), [-1, 1, -1, 1, -1, 1]);
  for (let i = 1; i < Blades; i++) near(starts[i] - starts[i - 1], throwInterval, dt + 1e-9);
  assert.ok(starts[Blades] - starts[Blades - 1] > 3 * throwInterval, 'leere Kiefer machen eine Pause');
  assert.ok(caught >= Blades, 'gefangene Klingen fliegen wieder');
});

test('one blade cuts on the way out and harder on the way back through the same ship', () => {
  for (const distance of [100, 300]) {
    const w = range([distance]), p = w.Player;
    const wounds = fly(w, 3, t => t < 5 * throwInterval + reach + 0.05);
    assert.equal(wounds.length, 2 * Blades, `${distance} m`);
    const out = p.LaserDamage * bladeDamage;
    // Auf kurze Entfernung schneidet die erste schon auf dem Rückweg, während die letzte noch hinausfliegt.
    const sorted = wounds.map(hit => hit.damage).sort((a, b) => a - b);
    sorted.slice(0, Blades).forEach(damage => near(damage, out, 1e-3));
    sorted.slice(Blades).forEach(damage => near(damage, out * returnGain, 1e-3));
    assert.equal(held(w, p, 0), Blades, 'alle Klingen sind zurück');
  }
});

test('a recall right behind the target brings home cuts that the full flight misses', () => {
  // Die Witterung hält nur kurz. Wer die Klingen weit fliegen lässt, verliert sie auf mittlere Entfernung.
  const cuts = hold => fly(range([150]), 3, t => t < hold).length;
  const full = cuts(5 * throwInterval + reach + 0.05), timed = cuts(5 * throwInterval + 0.37);
  assert.equal(full, Blades);
  assert.ok(timed > full + 2, `${timed} gegen ${full} Schnitte`);
});

test('blades pass through a whole line of ships instead of stopping at the first', () => {
  const w = range([120, 180, 240]);
  w.Player.FireInterval = 10;
  const wounds = fly(w, 0.7, () => true);
  assert.deepEqual(wounds.map(hit => hit.target), [0, 1, 2]);
});

test('releasing the trigger recalls every blade early, but none before its shortest flight', () => {
  const farthest = seconds => {
    const w = range();
    let far = 0, turned = null;
    fly(w, 3, t => t < seconds, t => {
      const { Data: d, Count, Leg } = w.Lasers;
      for (let i = 0; i < Count; i++) far = Math.max(far, -d[i * 12 + 2]);
      if (turned === null && Leg.slice(0, Count).includes(HOMEWARD)) turned = t;
    });
    return { far, turned };
  };
  const tap = farthest(0.01), full = farthest(1);
  near(tap.turned, shortest, 2 * dt);
  near(full.turned, reach, 2 * dt);
  assert.ok(tap.far < full.far / 3, `${tap.far} m gegen ${full.far} m`);
});

test('a rock turns a blade back, and on its way home nothing holds it up', () => {
  const w = range(), rocks = w.Asteroids;
  addRock(rocks, 0, 9000, -90, 0, 0, 0, 20, 0, 1, 0, 0, 0, 1, 1, 1, 0);
  const rock = (rocks.Count - 1) * 16, solid = rocks.Data[rock + 15];
  const legs = [];
  let caught = 0;
  fly(w, 2, t => t < reach, () => {
    if (w.Lasers.Count) legs.push(w.Lasers.Leg[0]);
    caught += count(w, 'BladeCaught');
  });
  assert.equal(legs[0], OUTBOUND);
  assert.ok(legs.indexOf(HOMEWARD) * dt < reach / 2, 'der Fels lenkt sie sofort um');
  assert.ok(caught >= Blades);
  assert.equal(held(w, w.Player, 0), Blades);
  assert.ok(rocks.Data[rock + 15] < solid, 'der Fels spürt den Schnitt');
});

test('a lost jaw leaves all blades to the other one, and a dead thrower drops his blades', () => {
  const w = range(), p = w.Player;
  p.Systems.Faults[2] = 5;
  fly(w, 0.6, () => true, () => {
    const { Data: d, Count, Leg } = w.Lasers;
    for (let i = 0; i < Count; i++) if (Leg[i] === OUTBOUND) assert.ok(d[i * 12] > 0, 'Backbord ist ausgefallen');
  });
  assert.ok(airborne(w.Lasers, 1) >= 5);
  p.Alive = false;
  step(w, dt);
  assert.equal(airborne(w.Lasers, 1), 0);
});

test('a fitted gun kit replaces the thrower with two ordinary barrels', () => {
  const w = range([], 5), p = w.Player;
  p.Controls.Fire = true;
  step(w, dt);
  assert.equal(w.Lasers.Count, 2);
  assert.deepEqual([...w.Lasers.Leg.slice(0, 2)], [0, 0]);
  near(w.Lasers.Data[0], leftJaw.X, 0.05);
  near(w.Lasers.Data[12], rightJaw.X, 0.05);
  assert.deepEqual([shotSound(ZHIR, 0), shotSound(ZHIR, 5), shotSound(0, 0)], [SICKLE, 5, 0]);
  assert.deepEqual([gunFor(ZHIR, 0), missileFor(ZHIR, 0)], ['Sichelwerfer', interceptor.Name]);
});

test('the leap follows the strafe keys, then the stick, then the throttle', () => {
  const at = v => [v.X, v.Y, v.Z].map(x => Math.round(x * 1000) / 1000 + 0);
  assert.deepEqual(at(course(new Vec3(1, 0, 0), 1, 1, 1)), [1, 0, 0]);
  assert.deepEqual(at(course(zero, 0, 1, 1)), [-1, 0, 0], 'Gieren nach links springt nach links');
  assert.deepEqual(at(course(zero, 1, 0, 1)), [0, 1, 0]);
  assert.deepEqual(at(course(zero, 0.1, 0.1, 1)), [0, 0, -1], 'ruhiges Steuer springt voraus');
  assert.deepEqual(at(course(zero, 0, 0, 0)), [0, 0, 1], 'ohne Schub springt er zurück');
});

test('every new press of the boost key leaps once and then has to recharge', () => {
  const state = createDart();
  const press = (on, seconds) => {
    let speed = 0;
    for (let i = 0; i < Math.round(seconds / dt); i++) speed += -dart(state, on, 0, 0, 1, identity, dt).Z;
    return speed;
  };
  near(press(true, 0.5), dartSpeed, 1e-6);
  assert.ok(!ready(state) && charge(state) < 0.5);
  near(press(true, dartRest), 0, 1e-9);
  press(false, dt);
  assert.ok(ready(state));
  near(press(true, 0.2), dartSpeed, 1e-6);
  press(false, 0.2);
  near(press(true, 0.2), 0, 1e-9);
});

test('a leap moves the fighter sideways within a quarter second, other hulls only boost', () => {
  const sideways = index => {
    const w = range(), p = w.Player;
    loadout(p, [0, 0, 0], w.Pilot, { Active: index, Owned: 1 << index, Kit: 0, Kits: 1 });
    resetShip(p, new Vec3(0, 9000, 0), identity);
    p.Controls.Throttle = 1;
    p.Controls.Yaw = 1;
    p.Controls.Boost = true;
    let leaps = 0;
    for (let i = 0; i < 30; i++) {
      w.Events.length = 0;
      step(w, dt);
      leaps += count(w, 'Darted');
    }
    return { x: p.Position.X, leaps };
  };
  const zhir = sideways(ZHIR), cutter = sideways(0);
  assert.deepEqual([zhir.leaps, cutter.leaps], [1, 0]);
  assert.ok(zhir.x < cutter.x - 10, `${zhir.x} m gegen ${cutter.x} m`);
});

test('the simulator and the lab hand the fighter its own blades and hull', () => {
  const s = createLoadout(ZHIR, 0, 0, 1, true, false, 0, false), p = s.World.Player;
  startDuel(s);
  assert.ok(p.IsZhir && p.Alive);
  assert.deepEqual([p.MaxHull, p.ShotEffect], [catalog[ZHIR].BaseHull, SICKLE]);
  assert.equal(s.Weapons.Rack.Profile.Id, interceptor.Id);
  configureHull(p, false, false, false, false);
  assert.ok(!p.IsZhir && p.ObbHalf.X < 2.4);

  const side = Hull => ({ Hull, Kit: 0, Skill: 2, Count: 1 });
  const lab = createLab({ Blue: side(ZHIR), Red: side(1), Seed: 2608 });
  let cuts = 0;
  for (let i = 0; i < 120 * 30 && !lab.Finished; i++) {
    labStep(lab);
    cuts = Math.max(cuts, airborne(lab.World.Lasers, 1));
  }
  assert.ok(cuts > 0 && cuts <= Blades, `${cuts} Klingen des Laborpiloten`);
});

test('the black market sells the light fighter for less than its heavy cousin', () => {
  const ships = startFleet(0, ''), cargo = hold(16), price = catalog[ZHIR].Price;
  assert.ok(price < catalog[KHAR].Price);
  assert.deepEqual([served(ships, true, false, hull(ZHIR)), served(ships, false, true, hull(ZHIR))], [false, true]);
  assert.equal(quote(ships, cargo, 1e9, false, hull(ZHIR)).fields[0], 'Nur auf dem Schwarzmarkt in Drift-9');
  assert.equal(equip(ships, cargo, price - 1, true, hull(ZHIR)).fields[0], '1 CR fehlen');
  assert.equal(equip(ships, cargo, price, true, hull(ZHIR)).fields[0], price);
  assert.ok(valid(ships) && ships.Active === ZHIR);
  assert.equal(cargo.Capacity, catalog[ZHIR].Hold);
  assert.equal(equip(ships, cargo, 0, true, hull(0)).tag, 0);
  assert.equal(served(ships, true, false, hull(ZHIR)), true, 'einmal bezahlt, rüstet ihn jede Werft');
});

test('battle modes offer it for free and explain blades and leap', () => {
  const ships = startFleet(ZHIR, '');
  assert.ok(valid(ships) && ships.Owned === 1 << ZHIR);
  assert.match(startBrief(ZHIR, false), /Klingen.*Haken.*Bremsweg aus Reisetempo 8 m\.$/);
  assert.equal(startBrief(ZHIR, false), startBrief(ZHIR, true));
});
