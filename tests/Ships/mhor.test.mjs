import test from 'node:test';
import assert from 'node:assert/strict';
import { AsteroidFieldModule_add as addRock } from '../../build/Engine/Physics/AsteroidField.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { ShipModule_reset as resetShip } from '../../build/Engine/Physics/ShipState.js';
import {
  WorldModule_create as createWorld,
  WorldModule_reset as resetWorld
} from '../../build/Engine/Physics/SimulationWorld.js';
import { Mission_applyLoadout as loadout, Mission_resetPlayer as resetPlayer } from '../../build/Game/Missions/Mission.js';
import {
  RefitOrder, ShipCatalog_hulls as catalog, ShipCatalog_quote as quote, ShipCatalog_startFleet as startFleet,
} from '../../build/Ships/ShipCatalog.js';
import { CapitalFlight_create as cruiser, CapitalFlight_gunOffsets as guns, CapitalFlight_position as center } from '../../build/Game/Flight/CapitalFlight.js';
import { hatchPause, rest } from '../../build/Ships/Equipment/MhorSystems.js';
import { createExercise, createLoadout, gunFor, start as startDuel } from '../../build/Game/Training/Duel.js';
import { step as labStep, create as createLab, dt as labStepTime } from '../../build/Game/Training/CombatLab.js';
import { TradeSystem_createCargo as hold } from '../../build/Game/Economy/TradeSystem.js';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';

const MHOR = 8, SPERBER = 2, NESTED = 0, Bites = 4, Eyes = 4, Young = 6, dt = 1 / 120;
const count = (w, name) => w.Events.filter(e => e.cases()[e.tag] === name).length;

/// Freier Raum weit über dem Sektor. Die Ziele stehen still und sind praktisch unzerstörbar.
/// `spots` sind Plätze relativ zur Fregatte, die nach -Z schaut.
function range(spots = []) {
  const w = createWorld(3);
  resetPlayer(w.Player);
  resetWorld(w, 0);
  loadout(w.Player, [0, 0, 0], w.Pilot, { Active: MHOR, Owned: 1 << MHOR, Kit: 0, Kits: 1 });
  resetShip(w.Player, new Vec3(0, 9000, 0), identity);
  w.Player.Controls.Throttle = 0;
  spots.forEach(([x, y, z], i) => {
    const e = w.Enemies[i];
    resetShip(e, new Vec3(x, 9000 + y, z), identity);
    e.MaxHull = e.Hull = 1e6;
    e.Shield = 0;
    e.ShieldDelay = 1e9;
    e.Controls.Throttle = 0;
    e.CruiseSpeed = 0;
  });
  return w;
}

/// Legt einzelne Waffen still, damit ein Test nur eine davon misst.
const closeEyes = p => p.Mhor.Eyes.forEach(eye => { eye.Cooldown = 1e9; });
const sealPouches = p => p.Mhor.Brood.forEach(drone => { drone.Clock = 1e9; });

/// Fliegt `seconds` lang und zählt die Ereignisse der Fregatte.
function fly(w, seconds, trigger = () => false, look = () => {}) {
  const seen = { LanceLit: 0, LanceTick: 0, TurretFired: 0, Hatched: 0, Bitten: 0 };
  for (let i = 0; i < Math.round(seconds / dt); i++) {
    w.Player.Controls.Fire = trigger(i * dt);
    w.Events.length = 0;
    step(w, dt);
    for (const name of Object.keys(seen)) seen[name] += count(w, name);
    look(i * dt);
  }
  return seen;
}

test('the frigate is a combat-only hull that no yard sells', () => {
  const entry = catalog[MHOR];
  assert.equal(entry.Name, 'Mhor-Ghalath');
  assert.ok(entry.BaseHull > 3 * catalog[SPERBER].BaseHull);
  const fleet = startFleet(0, 'DAAone');
  const offer = quote(fleet, hold(), 1e9, true, new RefitOrder(0, [MHOR]));
  assert.equal(offer.fields[0], 'Nur in Gefechten');
  assert.equal(startFleet(MHOR, 'DAAone').Active, MHOR);
});

test('the simulator sends four scouts against the frigate and drills still fly the Sperber', () => {
  const s = createLoadout(MHOR, 0, 0, 1, true, false, 0, false);
  startDuel(s);
  assert.equal(s.World.Enemies.length, 4);
  assert.ok(s.World.Player.Mhor && s.World.Player.MaxHull === catalog[MHOR].BaseHull);
  assert.equal(gunFor(MHOR, 0), 'Schlund');
  assert.equal(createLoadout(SPERBER, 0, 0, 1, true, false, 0, false).World.Enemies.length, 1);
  const lesson = createExercise(MHOR, 0);
  assert.equal(lesson.World.Player.Mhor, undefined);
  assert.equal(lesson.World.Player.MaxHull, catalog[SPERBER].BaseHull);
});

test('the Schlund burns through every ship on its line without firing a bolt', () => {
  const w = range([[0, 0, -150], [0, 0, -320]]), p = w.Player;
  closeEyes(p);
  sealPouches(p);
  const seen = fly(w, 2, () => true);
  assert.equal(seen.LanceLit, 1, 'ein Aufglühen für einen Druck auf den Abzug');
  assert.ok(seen.LanceTick >= 6, `${seen.LanceTick} Takte`);
  assert.equal(w.Lasers.Count, 0);
  const [near, far] = w.Enemies.map(e => 1e6 - e.Hull);
  assert.ok(near > 0 && Math.abs(near - far) < 1e-6, `${near} und ${far}`);
});

test('a rock stops the beam, and holding the trigger too long overheats it', () => {
  const w = range([[0, 0, -300]]), p = w.Player, rocks = w.Asteroids;
  closeEyes(p);
  sealPouches(p);
  addRock(rocks, 0, 9000, -120, 0, 0, 0, 30, 0, 1e9, 0, 0, 0, 1, 1, 1, 0);
  fly(w, 1.5, () => true);
  assert.equal(w.Enemies[0].Hull, 1e6);

  const open = range(), q = open.Player;
  let burned = 0, locked = false;
  fly(open, 12, () => true, () => {
    if (q.Mhor.Lance.Firing) burned++;
    locked ||= q.Mhor.Lance.Lockout > 0;
  });
  assert.ok(locked, 'Dauerfeuer führt in die Sperre');
  assert.ok(burned * dt < 10, `${burned * dt} s Strahl in 12 s`);
});

test('the Schlund burns the guns off a cruiser, and its armour stops the beam', () => {
  const w = range(), p = w.Player, state = w.Customs = cruiser(), full = state.Guns[0];
  closeEyes(p);
  sealPouches(p);
  resetShip(p, new Vec3(center.X + guns[0].X, center.Y + guns[0].Y, center.Z + guns[0].Z + 200), identity);
  p.MaxShield = p.Shield = 1e6;
  const behind = w.Enemies[0];
  resetShip(behind, new Vec3(p.Position.X, p.Position.Y, center.Z - 260), identity);
  behind.MaxHull = behind.Hull = 1e6;
  behind.Shield = 0;
  behind.ShieldDelay = 1e9;
  behind.Controls.Throttle = 0;
  behind.CruiseSpeed = 0;
  let struck = 0;
  fly(w, 2, () => true, () => { struck += count(w, 'CapitalHit'); });
  assert.ok(struck >= 6 && state.Guns[0] < full, `${struck} Treffer, Geschütz ${state.Guns[0]} von ${full}`);
  assert.equal(behind.Hull, 1e6);
});

test('the four eyes fire on their own but cannot look through their own belly', () => {
  const above = range([[0, 150, -40]]);
  sealPouches(above.Player);
  const seen = fly(above, 3);
  assert.ok(seen.TurretFired >= 2 * Eyes, `${seen.TurretFired} Schüsse`);
  assert.ok(above.Enemies[0].Hull < 1e6);
  assert.equal(seen.LanceLit, 0);

  const below = range([[0, -150, 0]]);
  sealPouches(below.Player);
  assert.equal(fly(below, 3).TurretFired, 0);
});

test('six young hatch one after another, bite, come home and rest', () => {
  const w = range([[0, 30, -200]]), p = w.Player;
  closeEyes(p);
  const births = [];
  let most = 0, resting = false, born = 0;
  const seen = fly(w, 20, () => false, t => {
    const now = count(w, 'Hatched');
    if (now && born < Young) births.push(t);
    born += now;
    most = Math.max(most, p.Mhor.Brood.filter(d => d.Stage !== NESTED).length);
    resting ||= p.Mhor.Brood.some(d => d.Stage === NESTED && d.Bitten > 0 && d.Clock > rest - 1);
  });
  assert.equal(most, Young);
  for (let i = 1; i < births.length; i++) assert.ok(births[i] - births[i - 1] >= hatchPause - dt);
  assert.ok(seen.Bitten >= Young && seen.Bitten <= seen.Hatched * Bites, `${seen.Bitten} Bisse`);
  assert.ok(resting, 'nach dem Ausflug ruht ein Junges im Beutel');
  assert.ok(w.Enemies[0].Hull < 1e6);
});

test('the pouches stay shut for distant ships and open for the marked one first', () => {
  const far = range([[0, 0, -600]]);
  assert.equal(fly(far, 3).Hatched, 0);

  const w = range([[0, 0, -150], [120, 0, -220]]), p = w.Player;
  p.Mhor.Favored = 1;
  fly(w, 0.1);
  assert.equal(p.Mhor.Brood[0].Prey, 1);

  resetShip(p, p.Position, identity);
  assert.ok(p.Mhor.Brood.every(d => d.Stage === NESTED));
});

test('in the combat lab the frigate beats a single Sperber and no other hull hatches anything', () => {
  const side = (Hull) => ({ Hull, Kit: 0, Skill: 1, Count: 1 });
  const run = (blue, red) => {
    const s = createLab({ Blue: side(blue), Red: side(red), Seed: 2602 });
    const names = new Set();
    for (let i = 0; i < 90 / labStepTime && !s.Outcome; i++) {
      labStep(s);
      for (const e of s.World.Events) names.add(e.cases()[e.tag]);
    }
    return { outcome: s.Outcome, names, time: s.Tick };
  };
  const first = run(MHOR, SPERBER), again = run(MHOR, SPERBER);
  assert.equal(first.outcome, 1);
  assert.equal(first.time, again.time);
  assert.ok(first.names.has('Hatched'));
  const plain = run(SPERBER, SPERBER);
  for (const name of ['LanceLit', 'LanceTick', 'Hatched', 'Bitten']) assert.ok(!plain.names.has(name), name);
});
