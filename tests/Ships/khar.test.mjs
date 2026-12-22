import test from 'node:test';
import assert from 'node:assert/strict';
import { hitShipFrom as hit } from '../../build/Game/Combat/Damage.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import {
  ShipModule_configureHull as configureHull,
  ShipModule_gateRadius as gateRadius,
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
import {
  ShipHardpoints_kharGunLeft as upperLeft, ShipHardpoints_kharGunRight as upperRight,
  ShipHardpoints_kharLowerLeft as lowerLeft, ShipHardpoints_kharLowerRight as lowerRight,
  ShipHardpoints_kharLanceLeft as lanceLeft, ShipHardpoints_kharLanceRight as lanceRight,
} from '../../build/Engine/Rendering/ProceduralMeshes.js';
import { admit, createHide, hardenMemory, hardenPace, hardenStep, lanceDamage, lanceCharge, resistance } from '../../build/Ships/Equipment/KharSystems.js';
import { Missiles_configure as configureRack, Missiles_create as createRack, Missiles_loadSpores as loadSpores } from '../../build/Game/Combat/Turret.js';
import { MissileProfiles_spore as spore, MissileProfiles_interceptor as interceptor, MissileProfiles_enhanced as enhanced } from '../../build/Game/Combat/MissileProfiles.js';
import { mounts as launchers } from '../../build/Game/Combat/Visuals/MissileVisuals.js';
import { createLoadout, gunFor, missileFor, start as startDuel } from '../../build/Game/Training/Duel.js';
import { TradeSystem_createCargo as hold } from '../../build/Game/Economy/TradeSystem.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import { defense, measure, volley } from '../../tools/defense-balance.mjs';
import { Vec3, Vec3Module_zero as zero, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';

const KHAR = 6, dt = 1 / 120;
const LASER = 1, PLASMA = 6, HOSTILE = 18, PARTICLE = 21, LANCE = 22, SPORE = 23;
const near = (a, b, eps = 1e-6) => assert.ok(Math.abs(a - b) < eps, `${a} statt ${b}`);
const hull = i => new RefitOrder(0, [i]);

function fly(index = KHAR, kit = 0) {
  const w = createWorld(1);
  resetPlayer(w.Player);
  resetWorld(w, 0);
  loadout(w.Player, [0, 0, 0], w.Pilot, { Active: index, Owned: 1 << index, Kit: kit, Kits: 1 | (1 << kit) });
  resetShip(w.Player, zero, identity);
  w.Player.Controls.Throttle = 0;
  return w;
}

/// Neue Bolzen der nächsten Salve: Ort quer zur Flugrichtung, Schaden, Wirkung und Durchschlag.
function salvo(w) {
  w.Lasers.Count = 0;
  w.Player.FireCooldown = 0;
  w.Player.Controls.Fire = true;
  step(w, dt);
  w.Player.Controls.Fire = false;
  const { Data: d, Count, ShotEffect, Piercing } = w.Lasers;
  return Array.from({ length: Count }, (_, i) => ({
    x: d[i * 12], y: d[i * 12 + 1], damage: d[i * 12 + 11], effect: ShotEffect[i], piercing: Piercing[i] }));
}

test('four particle throwers fire together and every sixth salvo releases both piercing lances', () => {
  const w = fly(), p = w.Player;
  assert.ok(p.IsKhar && !p.IsDaaFrigate && !p.IsRaupe);
  for (let round = 1; round <= 12; round++) {
    near(lanceCharge(p.LanceSalvos), Math.min(1, ((round - 1) % 6) / 5));
    const bolts = salvo(w), throwers = bolts.slice(0, 4), lances = bolts.slice(4);
    assert.deepEqual(throwers.map(b => b.effect), [PARTICLE, PARTICLE, PARTICLE, PARTICLE]);
    for (const [i, gun] of [upperLeft, upperRight, lowerLeft, lowerRight].entries()) {
      near(throwers[i].x, gun.X, 1e-5);
      near(throwers[i].y, gun.Y, 1e-5);
      near(throwers[i].damage, catalog[KHAR].Laser, 1e-5);
      assert.equal(throwers[i].piercing, 0);
    }
    assert.equal(lances.length, round % 6 ? 0 : 2, `Salve ${round}`);
    assert.equal(p.LastLaserGuns, round % 6 ? 15 : 63);
    for (const [i, bolt] of lances.entries()) {
      near(bolt.x, [lanceLeft, lanceRight][i].X, 1e-5);
      near(bolt.damage, catalog[KHAR].Laser * lanceDamage, 1e-4);
      assert.deepEqual([bolt.effect, bolt.piercing], [LANCE, 1]);
    }
  }
  salvo(w);
  resetShip(p, zero, identity);
  assert.equal(p.LanceSalvos, 0, 'ein neues Schiff startet mit leeren Lanzen');
});

test('a damaged weapon side silences its throwers and its lance, the other side keeps firing', () => {
  const w = fly();
  w.Player.LanceSalvos = 5;
  w.Player.Systems.Faults[2] = 5;
  const bolts = salvo(w);
  assert.deepEqual(bolts.map(b => b.effect), [PARTICLE, PARTICLE, LANCE]);
  assert.ok(bolts.every(b => b.x > 0), 'Backbord ist ausgefallen');
});

test('a fitted gun kit replaces the throwers on all four mounts but leaves the lances alone', () => {
  const w = fly(KHAR, 5);
  w.Player.LanceSalvos = 5;
  const bolts = salvo(w);
  assert.equal(bolts.length, 6);
  assert.ok(bolts.slice(0, 4).every(b => b.effect === bolts[0].effect && b.effect !== PARTICLE && b.piercing === 1));
  assert.deepEqual(bolts.slice(4).map(b => b.effect), [LANCE, LANCE]);
  near(bolts[4].damage / bolts[0].damage, lanceDamage, 1e-4);
  assert.deepEqual([shotSound(KHAR, 0), shotSound(KHAR, 5), shotSound(0, 0)], [PARTICLE, 5, 0]);
});

test('the chitin hide learns one weapon at a time, forgets it and never protects against ramming', () => {
  const hide = createHide();
  let now = 10;
  for (let i = 0; i < 9; i++, now += 0.13) near(admit(hide, now, LASER), 1 - hardenStep * Math.min(i, 6));
  near(resistance(hide, now), 0.36);
  assert.equal(admit(hide, now, 0), 1, 'Rammstoß');
  near(admit(hide, now, LASER), 0.64);
  assert.equal(admit(hide, now, PLASMA), 1, 'eine andere Waffe beginnt von vorn');
  near(admit(hide, now, PLASMA), 1 - hardenStep);
  assert.equal(admit(hide, now + hardenMemory, PLASMA), 1, 'nach der Pause vergessen');
  assert.equal(resistance(hide, now + 20), 0);
});

test('a continuous beam teaches the hide no faster than a gun does', () => {
  const hide = createHide(), steps = Math.round(hardenPace / dt);
  for (let i = 0; i < steps - 1; i++) admit(hide, i * dt, 11);
  assert.equal(hide.Layers, 1);
  for (let i = steps - 1; i < 5 * steps; i++) admit(hide, i * dt, 11);
  assert.ok(hide.Layers >= 4 && hide.Layers <= 5, `${hide.Layers} Schichten nach einer halben Sekunde`);
});

test('the balance table counts salvos on the Khar-Vulkath the way real hits do', () => {
  for (const kit of [0, 5]) {
    const w = fly(), p = w.Player, gun = volley(kit);
    let salvos = 0;
    while (p.Alive && salvos < 200) {
      salvos++;
      for (let i = 0; i < gun.bolts; i++) hit(w, p, gun.damage, gun.pierces, LASER, zero);
      w.Time += gun.interval;
    }
    const { lethal } = measure(defense(catalog[KHAR]), gun);
    assert.equal(lethal, salvos);
    const { hull, shield } = defense(catalog[KHAR]);
    assert.ok(lethal > measure({ hull, shield }, gun).lethal, 'der Chitinpanzer hält länger als blanke Punkte');
  }
});

test('adaptive armour softens hull damage only, and only on the Khar-Vulkath', () => {
  for (const [index, expected] of [[KHAR, 10 * (6 - hardenStep * 15)], [0, 60]]) {
    const w = fly(index), p = w.Player;
    p.MaxHull = p.Hull = 400;
    p.Shield = 0;
    for (let i = 0; i < 6; i++, w.Time += 0.13) hit(w, p, 10, false, HOSTILE, zero);
    near(400 - p.Hull, expected, 1e-9);
  }
  const w = fly(), p = w.Player;
  for (let i = 0; i < 5; i++) hit(w, p, 10, false, HOSTILE, zero);
  near(p.Shield, p.MaxShield - 50, 1e-9);
  assert.equal(p.Hide.Layers, 0, 'Treffer auf den Schild lehren den Panzer nichts');
});

test('the bio reactor shortens every shield pause by a third, also in the simulator', () => {
  const pause = (index, kit) => fly(index, kit).Player.ShieldRechargeDelay;
  for (const kit of [0, 3, 9]) near(pause(KHAR, kit), pause(0, kit) * 2 / 3);
  const duel = index => createLoadout(index, 0, 0, 1, true, false, 0, false).World.Player.ShieldRechargeDelay;
  near(duel(0), 6);
  near(duel(KHAR), 4);
});

test('spore torpedoes replace the interceptor in four sheaths and scale with the Mk II rail', () => {
  const rack = createRack();
  configureRack(rack, false, false);
  loadSpores(rack);
  assert.deepEqual([rack.Profile.Id, rack.Profile.Effect, rack.Damage], ['spore', SPORE, spore.Damage]);
  // Schwerer und träger als die Abfangrakete.
  assert.ok(spore.Damage > interceptor.Damage && spore.TurnRate < interceptor.TurnRate && spore.LockSeconds > interceptor.LockSeconds);
  configureRack(rack, true, false);
  loadSpores(rack);
  near(rack.Damage / spore.Damage, enhanced.Damage / interceptor.Damage);
  assert.equal(rack.Capacity, 6);
  assert.equal(launchers(KHAR).length, 4);
  const profile = (index, missile) => createLoadout(index, 0, missile, 1, true, false, 0, false).Weapons.Rack.Profile.Id;
  assert.deepEqual([0, 1, 2].map(missile => profile(KHAR, missile)), ['spore', enhanced.Id, 'scout']);
  assert.equal(profile(0, 0), interceptor.Id);
  assert.deepEqual([missileFor(KHAR, 0), missileFor(0, 0)], ['Sporentorpedo', interceptor.Name]);
  assert.deepEqual([gunFor(KHAR, 0), gunFor(0, 0)], ['Partikelwerfer', 'Bordkanone']);
});

test('the simulator starts a round in the Khar-Vulkath with its own guns and hull', () => {
  const s = createLoadout(KHAR, 0, 0, 1, true, false, 0, false), p = s.World.Player;
  startDuel(s);
  assert.ok(p.IsKhar && p.Alive);
  assert.equal(p.MaxHull, catalog[KHAR].BaseHull);
  assert.equal(p.ShotEffect, PARTICLE);
  // Ein breites Schiff braucht im Tor mehr Platz als die kleinen Jäger mit ihrem gemeinsamen Maß.
  const wide = gateRadius(p);
  assert.ok(wide < p.Radius);
  configureHull(p, false, false, false, false);
  assert.ok(!p.IsKhar && p.Radius < 4 && wide > gateRadius(p));
});

test('only the black market in Drift-9 sells the Khar-Vulkath, afterwards any shipyard refits it', () => {
  const free = sectors.filter(s => s.Outpost.Kind.cases()[s.Outpost.Kind.tag] === 'FrontierBazaar');
  assert.deepEqual(free.map(s => [s.Outpost.Name, s.Outpost.HasUpgrades]), [['Freihafen Drift-9', false]]);
  const ships = startFleet(0, ''), cargo = hold(16), price = 380000;
  assert.equal(catalog[KHAR].Price, price);
  // Hafen mit Werft, dann der Freihafen ohne.
  assert.deepEqual([served(ships, true, false, hull(KHAR)), served(ships, false, true, hull(KHAR))], [false, true]);
  assert.deepEqual([served(ships, true, false, hull(1)), served(ships, false, true, hull(1))], [true, false]);
  assert.equal(quote(ships, cargo, 1e9, false, hull(KHAR)).fields[0], 'Nur auf dem Schwarzmarkt in Drift-9');
  assert.equal(equip(ships, cargo, price - 1, true, hull(KHAR)).fields[0], '1 CR fehlen');
  assert.equal(equip(ships, cargo, price, true, hull(KHAR)).fields[0], price);
  assert.ok(valid(ships) && ships.Active === KHAR);
  assert.equal(cargo.Capacity, catalog[KHAR].Hold);
  assert.equal(equip(ships, cargo, 0, true, hull(0)).tag, 0);
  assert.deepEqual([served(ships, true, false, hull(KHAR)), served(ships, false, true, hull(KHAR))], [true, false]);
  assert.equal(equip(ships, cargo, 0, true, hull(KHAR)).fields[0], 0);
});

test('battle modes offer the fighter for free and explain its weapons without the cutter hint', () => {
  const ships = startFleet(KHAR, '');
  assert.ok(valid(ships) && ships.Owned === 1 << KHAR);
  assert.match(startBrief(KHAR, false), /Partikelwerfer.*Plasma-Lanzen.*Bremsweg aus Reisetempo 10 m\.$/);
  assert.equal(startBrief(KHAR, false), startBrief(KHAR, true));
});
