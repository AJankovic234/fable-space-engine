import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, stateName, vec, DT } from '../combat-sim.mjs';
import { AI_update as fleet, AI_raid as raid, AI_ambushArmed as ambush } from '../../build/Game/Combat/AI.js';
import { Vec3, QuatModule_lookRotation as look, QuatModule_forward as forward } from '../../build/Engine/Math/Math3D.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { TradeSystem_createCargo as cargo } from '../../build/Game/Economy/TradeSystem.js';
import { AsteroidFieldModule_add as rock } from '../../build/Engine/Physics/AsteroidField.js';
import { targetPanel } from '../../build/UI/Hud/HudContacts.js';

const DRONE = 0, SCOUT = 1, GUNSHIP = 2, SPLINTER = 6, MULE = 7, CLAMP = 8, SHELTER = 8;
const point = (z, x = 0) => new Vec3(x, 0, z);
const empty = cargo(12);
const nox = (world, brains, dt) => raid(world, brains, empty, dt);
const alive = world => world.Enemies.filter(e => e.Alive);

function readout(sim, slot) {
  const text = [];
  const ctx = { save() {}, restore() {}, fillRect() {}, fillText(value) { text.push(value); } };
  targetPanel(ctx, { X: 0, Y: 0, W: 250, H: 104 }, sim.world.Enemies[slot], sim.brains[slot], 250, 0, false);
  return text.at(-1);
}

/// Fliegt mit echter Physik. Der Spieler bleibt stehen, wenn der Test ihn nicht bewegt.
function run(sim, doctrine, seconds, each = () => {}) {
  for (let i = 0; i < Math.round(seconds / DT); i++) {
    doctrine(sim.world, sim.brains, DT);
    step(sim.world, DT);
    if (each(sim.world.Time) === true) return true;
  }
  return false;
}

/// Ohne Physik: nur die Uhr läuft, alle bleiben an ihrem Platz.
function hold(sim, doctrine, seconds, each = () => {}) {
  for (let i = 0; i < Math.round(seconds / 0.04); i++) {
    doctrine(sim.world, sim.brains, 0.04);
    sim.world.Time += 0.04;
    if (each() === true) return true;
  }
  return false;
}

const spring = (world, brains, dt) => ambush(world, brains, undefined, dt);
const destroy = ship => { ship.Alive = false; ship.Hull = 0; };

test('an AETHER line stops firing when its flagship dies, then finds a new order', () => {
  const sim = createSim({ aether: true });
  const { world, brains } = sim;
  const lead = spawn(sim, 0, GUNSHIP, point(-240));
  for (const [slot, x] of [[1, -50], [2, 50]]) spawn(sim, slot, DRONE, point(-150, x));
  hold(sim, fleet, 0.2);
  assert.deepEqual([1, 2].map(i => brains[i].Order.Leader), [0, 0]);
  destroy(lead);
  hold(sim, fleet, 0.12);
  assert.equal(readout(sim, 1), 'WARTET AUF BEFEHL');
  assert.ok(!hold(sim, fleet, 2.2, () => [1, 2].some(i => brains[i].WeaponCharge > 0 || brains[i].FiringBurst)));
  assert.ok(hold(sim, fleet, 6, () => brains[1].FiringBurst), 'the pause ends');
});

test('scouts do not wait for orders and a ship that merely leaves costs none', () => {
  const sim = createSim({ aether: true });
  const { brains } = sim;
  const lead = spawn(sim, 0, GUNSHIP, point(-240));
  spawn(sim, 1, SCOUT, point(-150, -50));
  spawn(sim, 2, DRONE, point(-150, 50));
  hold(sim, fleet, 0.2);
  lead.Alive = false;
  hold(sim, fleet, 0.12);
  assert.notEqual(readout(sim, 2), 'WARTET AUF BEFEHL');
  Object.assign(lead, { Alive: true });
  hold(sim, fleet, 0.12);
  destroy(lead);
  hold(sim, fleet, 0.12);
  assert.equal(readout(sim, 2), 'WARTET AUF BEFEHL');
  assert.notEqual(readout(sim, 1), 'WARTET AUF BEFEHL');
});

test('only one AETHER ship holds the beam, and the next takes over when it falls', () => {
  const sim = createSim({ aether: true });
  const { world, brains } = sim;
  spawn(sim, 0, GUNSHIP, point(-230, -45));
  spawn(sim, 1, GUNSHIP, point(-230, 45));
  brains[1].State = brains[0].State;
  hold(sim, fleet, 10);
  assert.deepEqual([0, 1].map(i => stateName(brains[i])), ['Attack', 'Attack']);
  const triggers = () => [0, 1].map(i => world.Enemies[i].Beam.Trigger);
  assert.deepEqual(triggers(), [true, false]);
  destroy(world.Enemies[0]);
  hold(sim, fleet, 0.12);
  assert.equal(world.Enemies[1].Beam.Trigger, true);
});

test('the hunted Nox pirate plays bait only in a pack and while the shield holds', () => {
  const setup = (count, shield) => {
    const sim = createSim();
    spawn(sim, 0, SCOUT, point(-300));
    if (count > 1) spawn(sim, 1, SCOUT, point(210, 60));
    if (!shield) sim.world.Player.Shield = 0;
    return sim;
  };
  const pack = setup(2, true);
  hold(pack, nox, 0.4);
  assert.notEqual(readout(pack, 0), 'KÖDERT DICH', 'a glance is not a hunt');
  assert.ok(hold(pack, nox, 1, () => readout(pack, 0) === 'KÖDERT DICH'));
  assert.notEqual(readout(pack, 1), 'KÖDERT DICH');
  const bait = pack.world.Enemies[0];
  assert.equal(bait.Controls.Fire, false);
  for (const other of [setup(1, true), setup(2, false)])
    assert.ok(!hold(other, nox, 3, () => readout(other, 0) === 'KÖDERT DICH'));
});

test('a Nox pirate seen head-on goes around the sights before it attacks', () => {
  const sim = createSim();
  const { world, brains } = sim;
  spawn(sim, 0, SCOUT, point(-300));
  const flanker = spawn(sim, 1, SCOUT, point(-330, 190));
  let stalked = false, shotAhead = false;
  run(sim, nox, 5, () => {
    if (readout(sim, 1) !== 'UMGEHT DICH') return;
    stalked = true;
    if (brains[1].FiringBurst || flanker.Controls.Fire) shotAhead = true;
  });
  assert.ok(stalked);
  assert.ok(!shotAhead);
});

test('Marauders hold their fire until the last one is in range, then open together', () => {
  const trap = () => {
    const sim = createSim();
    spawn(sim, 0, CLAMP, point(-250, -40));
    spawn(sim, 1, MULE, point(-230, 40));
    spawn(sim, 2, SPLINTER, point(-420));
    return sim;
  };
  const waiting = trap();
  hold(waiting, spring, 2, () => {
    assert.ok(waiting.brains.slice(0, 3).every(b => b.WeaponCharge === 0 && !b.FiringBurst));
  });
  assert.equal(readout(waiting, 0), 'LAUERT');
  waiting.world.Enemies[2].Position = point(-200);
  hold(waiting, spring, 0.12);
  assert.deepEqual(waiting.brains.slice(0, 3).map(stateName), ['Attack', 'Attack', 'Attack']);

  const hit = trap();
  hold(hit, spring, 0.4);
  hit.world.Enemies[1].Hull -= 5;
  hold(hit, spring, 0.12);
  assert.equal(stateName(hit.brains[0]), 'Attack', 'a hit springs the trap');

  const late = trap();
  hold(late, spring, 5.4);
  assert.equal(stateName(late.brains[0]), 'Attack', 'patience ends');
});

test('no ship announces a salvo that its nose cannot deliver', () => {
  const sim = createSim({ aether: true });
  const { world, brains } = sim;
  const ship = spawn(sim, 0, GUNSHIP, point(-240));
  ship.Rotation = look(new Vec3(-1, 0, 0), new Vec3(0, 1, 0));
  const nose = () => forward(ship.Rotation).Z;
  let first = null, charges = 0, fired = 0, wasCharging = false;
  run(sim, fleet, 14, () => {
    world.Player.Shield = world.Player.MaxShield;
    const charging = brains[0].WeaponCharge > 0;
    if (charging && !wasCharging) { charges++; first ??= nose(); }
    if (ship.Controls.Fire && !fired) fired = charges;
    wasCharging = charging;
  });
  assert.ok(first > 0.5, `started to charge while still turned away: ${first}`);
  assert.equal(fired, 1, 'the first announced salvo is fired');
  assert.ok(alive(world).length === 1);
});

const immortal = world => Object.assign(world.Player, { Hull: world.Player.MaxHull, Position: point(0) });

test('a splinter ducks behind a small rock after its run, or behind the tug in open space', () => {
  for (const stony of [false, true]) {
    const sim = createSim();
    const { world, brains } = sim;
    const tug = stony ? spawn(sim, 0, MULE, point(-230, 120)) : spawn(sim, 0, CLAMP, point(-230));
    const splinter = spawn(sim, 1, SPLINTER, point(-210, 70));
    if (stony) rock(world.Asteroids, -20, 0, -180, 0, 0, 0, 16, 0, 1, 0, 0, 0, 1, 1, 1, 0);
    let hidden = 0;
    run(sim, spring, 16, () => {
      immortal(world);
      const post = brains[1].Order.Post;
      if (brains[1].Maneuver !== SHELTER || !post) return;
      if (vec.len(vec.sub(post, stony ? point(-180, -20) : tug.Position)) < 60) hidden += DT;
      assert.equal(splinter.Controls.Fire, false);
    });
    assert.ok(hidden > 0.8, `${stony ? 'rock' : 'tug'}: ${hidden}`);
  }
});
