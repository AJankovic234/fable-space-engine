import test from 'node:test';
import assert from 'node:assert/strict';
import { step as fly } from '../../build/Engine/Physics/Flight.js';
import {
  ShipModule_createPlayer as createPlayer,
  ShipModule_createInterceptor as createEnemy,
  ShipModule_configureHull as configureHull,
  ShipModule_reset as resetShip
} from '../../build/Engine/Physics/ShipState.js';
import { WorldModule_create as world } from '../../build/Engine/Physics/SimulationWorld.js';
import { Mission_applyLoadout as loadout, Mission_resetPlayer as resetPlayer } from '../../build/Game/Missions/Mission.js';
import { ShipCatalog_hulls as hulls } from '../../build/Ships/ShipCatalog.js';
import { Vec3, Vec3Module_zero as zero, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';

const dt = 1 / 120;
const [CUTTER, BARGE, HAWK, KINGFISHER, STORM, CATERPILLAR] = [0, 1, 2, 3, 4, 5];
const close = (actual, expected, label) =>
  assert.ok(Math.abs(actual - expected) < 1e-10, `${label}: ${actual} != ${expected}`);

function fit(w, hull) {
  loadout(w.Player, [0, 0, 0], w.Pilot, { Active: hull, Owned: 63, Kit: 0, Kits: 1 });
  return w.Player;
}

function rest(ship) {
  resetShip(ship, zero, identity);
  return ship;
}

function yawTime(ship) {
  rest(ship).Controls.Yaw = 1;
  let ticks = 0;
  while (ship.YawRate < 0.9 * ship.MaxYawRate && ticks < 1000) { fly(ship, dt); ticks++; }
  return ticks * dt;
}

function sideDrift(ship) {
  rest(ship).Velocity = new Vec3(12, 0, 0);
  for (let i = 0; i < 1200; i++) fly(ship, dt);
  return ship.Position.X;
}

function brakingDistance(ship) {
  rest(ship).Velocity = new Vec3(0, 0, -ship.CruiseSpeed);
  ship.Controls.Brake = true;
  let ticks = 0;
  while (-ship.Velocity.Z >= 0.5 && ticks < 2000) { fly(ship, dt); ticks++; }
  return -ship.Position.Z;
}

const measure = ship => [yawTime(ship), sideDrift(ship), brakingDistance(ship)];
const profile = ship => [ship.TurnResponse, ship.TurnRelease, ship.DriftDamping, ship.BrakeDamping, ship.RollAgility];
const rates = ship => [ship.MaxPitchRate, ship.MaxYawRate, ship.MaxRollRate];
const cutterValues = [7, 11.5, 2.5, 6.25, 1];

test('every hull has a measurable flight character; Sperber and Lastkahn are far apart', () => {
  const w = world(1);
  const results = hulls.map((hull, i) => {
    const values = measure(fit(w, i));
    console.log(`${hull.Name}: 90 % Drehrate ${values[0].toFixed(3)} s, Nachdrift ${values[1].toFixed(2)} m, Bremsweg ${values[2].toFixed(2)} m`);
    return values;
  });
  ['turn response', 'drift', 'braking distance'].forEach((label, k) =>
    assert.ok(results[BARGE][k] >= 1.5 * results[HAWK][k], `${label}: ${results[BARGE][k]} / ${results[HAWK][k]}`));
  for (let k = 0; k < 3; k++) {
    assert.ok(results[KINGFISHER][k] > results[HAWK][k] && results[KINGFISHER][k] < results[BARGE][k], 'Eisvogel lies in between');
  }
});

test('the Sperber rolls harder and the Lastkahn softer than their handling alone', () => {
  const w = world(1);
  for (const [hull, factor] of [[CUTTER, 1], [BARGE, 0.75], [HAWK, 1.3], [KINGFISHER, 1]]) {
    const ship = rest(fit(w, hull));
    ship.Controls.Roll = 1;
    for (let i = 0; i < 600; i++) fly(ship, dt);
    close(ship.RollRate, 1.65 * hulls[hull].Handling * factor, `${hulls[hull].Name} roll`);
  }
});

test('the cutter is exactly the reference flight model', () => {
  const w = world(1);
  const reference = createPlayer();
  const ship = fit(w, CUTTER);
  assert.deepEqual(profile(ship), cutterValues);
  assert.deepEqual(rates(ship), [1.12, 1.08, 1.65]);
  assert.deepEqual(measure(ship), measure(reference));
});

test('Sturmfalke and Sozialraupe fly exactly as before', () => {
  const w = world(1);
  for (const [hull, handling, drift, braking] of [[STORM, 1.6, 2.5, 6.25 * 1.6], [CATERPILLAR, 0.62, 1.4, 6.25]]) {
    const ship = rest(fit(w, hull));
    assert.deepEqual(rates(ship), [1.12 * handling, 1.08 * handling, 1.65 * handling]);
    assert.equal(ship.RollAgility, 1);
    ship.Controls.Yaw = ship.Controls.Roll = 1;
    ship.PitchRate = 0.6;
    ship.Velocity = new Vec3(12, 0, 0);
    fly(ship, 0.1);
    close(ship.YawRate, 1.08 * handling * (1 - Math.exp(-0.7)), 'response');
    close(ship.RollRate, 1.65 * handling * (1 - Math.exp(-0.7)), 'roll response');
    close(ship.PitchRate, 0.6 * Math.exp(-1.15), 'release');
    close(ship.Velocity.X, 12 * Math.exp(-drift * 0.1), 'drift');
    rest(ship).Velocity = new Vec3(12, 0, 0);
    ship.Controls.Brake = true;
    fly(ship, 0.1);
    close(ship.Velocity.X, 12 * Math.exp(-braking * 0.1), 'brake');
  }
});

// Spiegelt Main.configureBomber (privat, Main.js laeuft nur im Browser).
function configureBomber(ship) {
  configureHull(ship, false, false);
  ship.BoostSpeed = 75;
  ship.BrakeAssist = 1;
  ship.CruiseSpeed = 46;
  ship.MaxYawRate = 0.87;
  ship.MaxPitchRate = 0.94;
  return ship;
}

// Referenz mit den bisherigen Bomberwerten; die Rollrate bleibt beim Handling des eigenen Rumpfs.
function bomberReference(handling) {
  return Object.assign(createPlayer(), {
    CruiseSpeed: 46, MaxYawRate: 0.87, MaxPitchRate: 0.94, MaxRollRate: 1.65 * handling,
  });
}

function rollRun(ship) {
  rest(ship).Controls.Roll = 1;
  for (let i = 0; i < 30; i++) fly(ship, dt);
  const spinUp = ship.RollRate;
  ship.Controls.Roll = 0;
  for (let i = 0; i < 30; i++) fly(ship, dt);
  return [spinUp, ship.RollRate];
}

test('Lastkahn to bomber configuration to cutter restores the cutter values, roll rate and drift', () => {
  for (const hull of [BARGE, HAWK]) {
    const w = world(1);
    const reference = fit(world(1), CUTTER);
    const ship = fit(w, hull);
    const handling = hulls[hull].Handling;
    configureBomber(ship);
    assert.deepEqual(profile(ship), cutterValues);
    // Die Bomber-Konfiguration setzt keine Rollrate: Sie bleibt wie bisher beim Handling des Rumpfs.
    assert.deepEqual(rates(ship), [0.94, 0.87, 1.65 * handling]);

    const bomber = bomberReference(handling);
    const values = measure(ship);
    console.log(`Kepler-Bomber (nach ${hulls[hull].Name}): 90 % Drehrate ${values[0].toFixed(3)} s, Nachdrift ${values[1].toFixed(2)} m, Bremsweg ${values[2].toFixed(2)} m`);
    assert.deepEqual(values, measure(bomber));
    assert.equal(Math.round(values[2]), 7, 'braking distance named in GAMEPLAY.md');
    assert.deepEqual(rollRun(ship), rollRun(bomber));
    // Gegen die bisherigen festen Werte 7,0 / 11,5 / 2,5 / 6,25, unabhängig von den Schiffsfeldern.
    Object.assign(rest(ship).Controls, { Yaw: 1, Roll: 1 });
    ship.PitchRate = 0.6;
    ship.Velocity = new Vec3(12, 0, 0);
    fly(ship, 0.1);
    close(ship.YawRate, 0.87 * (1 - Math.exp(-0.7)), 'bomber yaw response');
    close(ship.RollRate, 1.65 * handling * (1 - Math.exp(-0.7)), 'bomber roll response');
    close(ship.PitchRate, 0.6 * Math.exp(-1.15), 'bomber release');
    close(ship.Velocity.X, 12 * Math.exp(-0.25), 'bomber drift');
    rest(ship).Velocity = new Vec3(12, 0, 0);
    ship.Controls.Brake = true;
    fly(ship, 0.1);
    close(ship.Velocity.X, 12 * Math.exp(-0.625), 'bomber brake');

    fit(w, CUTTER);
    assert.deepEqual(profile(ship), cutterValues);
    assert.deepEqual(rates(ship), rates(reference));
    assert.deepEqual(measure(ship), measure(reference));
    fit(w, hull);
    resetPlayer(ship);
    assert.deepEqual(profile(ship), cutterValues);
    assert.deepEqual(rates(ship), [1.12, 1.08, 1.65]);
  }
});

test('enemies never read the player flight profile', () => {
  const run = change => {
    const ship = rest(createEnemy());
    change(ship);
    Object.assign(ship.Controls, { Pitch: 1, Yaw: 0.5, Roll: 1, Throttle: 1 });
    for (let i = 0; i < 90; i++) fly(ship, dt);
    ship.Controls.Brake = true;
    ship.Controls.Yaw = 0;
    for (let i = 0; i < 30; i++) fly(ship, dt);
    return [ship.Position, ship.Velocity, ship.PitchRate, ship.YawRate, ship.RollRate];
  };
  const untouched = run(() => {});
  const altered = run(ship => {
    ship.TurnResponse = ship.TurnRelease = ship.DriftDamping = ship.BrakeDamping = 99;
    ship.RollAgility = 9;
  });
  assert.deepEqual(altered, untouched);
});
