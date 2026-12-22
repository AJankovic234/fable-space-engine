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
  ShipHardpoints_neshGunLeft as leftGun, ShipHardpoints_neshGunRight as rightGun, ShipHardpoints_neshThorns as knees,
} from '../../build/Engine/Rendering/ProceduralMeshes.js';
import {
  boundSpeed, burst, clearWeb, createWeb, ensnare, hold, netHold, nets, nextLeg, podSpin, provision, reach, shared, slick, spinTime,
  stitch, tearRoll, thornHold, thornInterval, tick, trapGap, trapLife, waiting,
} from '../../build/Ships/Equipment/NeshSystems.js';
import { createLoadout, gunFor, start as startDuel } from '../../build/Game/Training/Duel.js';
import { step as labStep, create as createLab } from '../../build/Game/Training/CombatLab.js';
import { TradeSystem_createCargo as cargo } from '../../build/Game/Economy/TradeSystem.js';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';

const NESH = 10, THORN = 26, FOLDED = 0, FLYING = 1, TRAP = 2, dt = 1 / 120;
const near = (a, b, eps = 1e-6) => assert.ok(Math.abs(a - b) < eps, `${a} statt ${b}`);
const length = v => Math.hypot(v.X, v.Y, v.Z);
const count = (w, name) => w.Events.filter(e => e.cases()[e.tag] === name).length;
const names = ['LaserFired', 'NetThrown', 'Netted', 'Unwebbed', 'VenomBurst'];

/// Freier Raum weit über dem Sektor. `spots` sind stehende, praktisch unzerstörbare Ziele
/// relativ zum Jäger, der nach -Z schaut.
function range(spots = [], { shield = 0, kit = 0, foes = 5 } = {}) {
  const w = createWorld(foes);
  resetPlayer(w.Player);
  resetWorld(w, 0);
  loadout(w.Player, [0, 0, 0], w.Pilot, { Active: NESH, Owned: 1 << NESH, Kit: kit, Kits: 1 | (1 << kit) });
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

/// Fliegt `seconds` lang, zählt die Ereignisse und ruft vor jedem Schritt `act(Zeit)`, danach `look(Zeit, Ereignisse)`.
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

const throwOnce = w => t => { w.Player.Nesh.Throw = t === 0; };

test('eight knees shoot in turn, port and starboard alternating, and the thorns end at their reach', () => {
  const w = range(), p = w.Player, legs = [];
  let far = 0;
  fly(w, 3, t => { p.Controls.Fire = t < 1; }, (t, now) => {
    const i = w.Lasers.Count - 1;
    if (now.LaserFired) legs.push(knees.findIndex(k => Math.hypot(k.X - w.Lasers.Data[12 * i], k.Y + 9000 - w.Lasers.Data[12 * i + 1]) < 0.12));
    for (let k = 0; k < w.Lasers.Count; k++) far = Math.max(far, -w.Lasers.Data[12 * k + 2]);
  });
  assert.ok(Math.abs(legs.length - 1 / thornInterval) < 2, `${legs.length} Dornen in einer Sekunde`);
  assert.deepEqual(legs.slice(0, 9), [0, 1, 2, 3, 4, 5, 6, 7, 0]);
  knees.forEach((k, i) => assert.equal(Math.sign(k.X), i % 2 ? 1 : -1));
  assert.ok(Math.abs(far - reach) < 12, `${far} m`);
  // Fällt eine Seite aus, schießt nur noch die andere.
  assert.deepEqual([nextLeg({ Leg: 2 }, false, true), nextLeg({ Leg: 3 }, true, false), nextLeg({ Leg: 0 }, false, false)], [3, 4, -1]);
});

test('thorns stay in the hull, the eighth lets the venom burst, and lone thorns fall off', () => {
  const w = range([[0, 0, -120]]), e = w.Enemies[0], damage = w.Player.LaserDamage;
  let most = 0, atBurst, before = 1e6;
  const seen = fly(w, 2.5, () => { w.Player.Controls.Fire = atBurst === undefined; }, (t, now) => {
    most = Math.max(most, e.Web.Thorns);
    if (now.VenomBurst) atBurst ??= before - e.Hull;
    before = e.Hull;
  });
  assert.ok(seen.VenomBurst >= 1);
  assert.equal(most, 7);
  near(atBurst, damage * (1 + burst), damage * 0.01);
  assert.ok(e.Web.Thorns < 8);

  const lone = range([[0, 0, -120]]), prey = lone.Enemies[0];
  fly(lone, 1, t => { lone.Player.Controls.Fire = t < 0.05; });
  assert.equal(prey.Web.Thorns, 1);
  fly(lone, thornHold, () => { lone.Player.Controls.Fire = false; });
  assert.equal(prey.Web.Thorns, 0);
});

test('a net opens in flight, slows its prey for a while and leaves it slick', () => {
  const w = range([[20, 0, -200]]), p = w.Player, e = w.Enemies[0];
  e.CruiseSpeed = 60;
  e.Velocity = new Vec3(0, 0, -60);
  let caught, loose, speed;
  const seen = fly(w, 9, t => { p.Nesh.Throw = t === 0 || (loose !== undefined && t < loose + slick * 0.8); }, (t, now) => {
    if (now.Netted) { caught ??= t; speed ??= length(e.Velocity); }
    if (now.Unwebbed) loose ??= t;
  });
  assert.ok(caught > 0.6 && caught < 1.6, `Fang nach ${caught} s`);
  assert.ok(speed < 60 * boundSpeed + 3, `${speed} m/s`);
  near(loose - caught, hold(e.Radius), 0.05);
  assert.ok(hold(e.Radius) > 2 && hold(e.Radius) <= netHold && hold(30) < 1.3, 'große Schiffe reißen es schneller auf');
  assert.ok(seen.NetThrown >= 2 && seen.Netted <= 2, JSON.stringify(seen));
});

test('one net sews close ships together, and a hit on one wounds the others', () => {
  const w = range([[0, 0, -150], [0.6 * stitch, 0, -150], [-1.4 * stitch, 0, -150]]), [a, b, c] = w.Enemies;
  let size;
  fly(w, 1.5, throwOnce(w), (t, now) => {
    const event = w.Events.find(e => e.cases()[e.tag] === 'Netted');
    if (event) size = event.fields[2];
  });
  assert.equal(size, 2);
  assert.ok(a.Web.Group !== 0 && a.Web.Group === b.Web.Group);
  assert.deepEqual([c.Web.Group, c.Web.Held], [0, 0]);
  const before = [a, b, c].map(e => e.Hull);
  hitShip(w, a, 40, false);
  assert.deepEqual([a, b, c].map((e, i) => before[i] - e.Hull), [40, 40 * shared, 0]);
  // Reißt sich einer los, ist die Naht für ihn vorbei.
  clearWeb(b.Web);
  hitShip(w, a, 40, false);
  near(before[1] - b.Hull, 40 * shared);
});

test('rolling tears the net early, whichever way', () => {
  const time = roll => {
    const web = createWeb();
    assert.ok(ensnare(web, 4, 0));
    assert.equal(ensnare(web, 4, 0), false, 'ein zweites Netz haftet nicht');
    let t = 0;
    while (!tick(web, roll, dt)) t += dt;
    return t;
  };
  near(time(0), netHold, 0.02);
  near(time(3), tearRoll / 3, 0.02);
  near(time(-3), tearRoll / 3, 0.02);
});

test('with the brake held the net stays behind as a trap and catches a pursuer', () => {
  const w = range([[0, 0, 160]]), p = w.Player, e = w.Enemies[0];
  let caught = false;
  const lay = t => { p.Nesh.Throw = p.Nesh.Lay = t === 0; };
  fly(w, 0.6, lay);
  const net = p.Nesh.Nets.find(n => n.Stage === TRAP);
  near(net.Position.Z, trapGap, 0.01);
  e.CruiseSpeed = 80;
  e.Controls.Throttle = 1;
  fly(w, 4, () => { e.Velocity = new Vec3(0, 0, -80); }, (t, now) => { caught ||= now.Netted > 0; });
  assert.ok(caught, 'der Verfolger hängt');
  assert.equal(net.Stage, FOLDED);

  const empty = range();
  fly(empty, trapLife - 0.2, t => { empty.Player.Nesh.Throw = empty.Player.Nesh.Lay = t === 0; });
  assert.equal(empty.Player.Nesh.Nets.filter(n => n.Stage === TRAP).length, 1);
  fly(empty, 0.5);
  assert.equal(empty.Player.Nesh.Nets.filter(n => n.Stage !== FOLDED).length, 0);
});

test('a net that meets a rock hangs there as a trap, one that misses folds at its range', () => {
  const w = range();
  addRock(w.Asteroids, 0, 9000, -150, 0, 0, 0, 24, 0, 1, 0, 0, 0, 1, 1, 1, 0);
  fly(w, 1, throwOnce(w));
  const net = w.Player.Nesh.Nets[0];
  assert.equal(net.Stage, TRAP);
  assert.ok(net.Position.Z > -150 && net.Position.Z < -115, `${net.Position.Z}`);

  const miss = range();
  fly(miss, 1, throwOnce(miss));
  assert.equal(miss.Player.Nesh.Nets[0].Stage, FLYING);
  fly(miss, 1.2);
  assert.equal(miss.Player.Nesh.Nets[0].Stage, FOLDED);
});

test('the stock runs dry, regrows one by one, and pod and loader stretch it', () => {
  const w = range(), s = w.Player.Nesh;
  const seen = fly(w, 5, () => { s.Throw = true; });
  assert.deepEqual([seen.NetThrown, s.Stock, s.Capacity], [nets, 0, nets]);
  near(waiting(s), spinTime - 5, 0.05);
  fly(w, spinTime - 4.9);
  assert.equal(s.Stock, 1);
  provision(s, true, false);
  assert.deepEqual([s.Capacity, s.SpinTime], [nets + 1, podSpin]);
  provision(s, true, true);
  assert.ok(s.Capacity === nets + 2 && s.SpinTime < podSpin);
});

test('resetting the ship folds nets and clears webs, and other hulls have none', () => {
  const w = range([[0, 0, -120]]), p = w.Player, e = w.Enemies[0];
  fly(w, 1, throwOnce(w));
  assert.ok(e.Web.Held > 0);
  p.Nesh.Throw = true;
  step(w, dt);
  resetShip(p, p.Position, identity);
  resetShip(e, e.Position, identity);
  assert.ok(p.Nesh.Nets.every(n => n.Stage === FOLDED));
  assert.deepEqual([p.Nesh.Stock, p.Nesh.Leg, e.Web.Held, e.Web.Thorns, e.Web.Group], [nets, 0, 0, 0, 0]);
  configureHull(p, false, false, false, false);
  assert.equal(p.Nesh, undefined);
});

test('a fitted gun kit replaces the thorns with two barrels, the nets stay', () => {
  const w = range([[0, 0, -150]], { kit: 5 }), p = w.Player;
  p.Controls.Fire = true;
  step(w, dt);
  assert.equal(w.Lasers.Count, 2);
  near(w.Lasers.Data[0], leftGun.X, 0.05);
  near(w.Lasers.Data[12], rightGun.X, 0.05);
  p.Controls.Fire = false;
  assert.equal(fly(w, 1.5, throwOnce(w)).Netted, 1);
  assert.deepEqual([shotSound(NESH, 0), shotSound(NESH, 5)], [THORN, 5]);
  assert.equal(gunFor(NESH, 0), 'Giftdornen');
});

test('only the black market in Drift-9 sells the hull, the battle modes hand it out', () => {
  const ships = startFleet(0, ''), order = new RefitOrder(0, [NESH]);
  assert.equal(catalog[NESH].Name, 'Nesh-Arakath');
  assert.deepEqual([served(ships, true, false, order), served(ships, false, true, order)], [false, true]);
  assert.equal(quote(ships, cargo(16), 1e9, false, order).fields[0], 'Nur auf dem Schwarzmarkt in Drift-9');
  assert.ok(valid(startFleet(NESH, '')));
  assert.match(startBrief(NESH, false), /Netz/);
});

test('training and lab arm the hull, and the lab pilots throw nets and roll out of them', () => {
  const s = createLoadout(NESH, 0, 0, 1, true, false, 0, false), p = s.World.Player;
  startDuel(s);
  assert.ok(p.Nesh && p.Alive);
  assert.deepEqual([p.MaxHull, p.ShotEffect], [catalog[NESH].BaseHull, THORN]);

  // Auch mit gewählter Rakete wirft sie nur Netze.
  const side = (Hull, Missile) => ({ Hull, Kit: 0, Skill: 2, Count: 1, Style: 0, Missile, Flares: false });
  const lab = createLab({ Blue: side(NESH, 1), Red: side(3, 0), Seed: 2608 });
  const seen = { NetThrown: 0, Netted: 0, VenomBurst: 0 };
  let torn = 0;
  for (let i = 0; i < 120 * 60 && !lab.Outcome; i++) {
    labStep(lab);
    for (const name of Object.keys(seen)) seen[name] += count(lab.World, name);
    torn += lab.World.Events.filter(e => e.cases()[e.tag] === 'Unwebbed' && e.fields[2]).length;
  }
  assert.ok(seen.NetThrown > 1 && seen.Netted > 0 && seen.VenomBurst > 0 && torn > 0, JSON.stringify({ ...seen, torn }));
  assert.equal(lab.BlueStats.Missiles, 0);
});
