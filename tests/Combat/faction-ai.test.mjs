import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, stateName, vec } from '../combat-sim.mjs';
import { AI_raid as raid, AI_update as advance, AI_prizeValue as prize } from '../../build/Game/Combat/AI.js';
import { TradeSystem_createCargo as cargo } from '../../build/Game/Economy/TradeSystem.js';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { LaserPoolModule_spawn as shoot } from '../../build/Engine/Physics/LaserPool.js';
import { manifests, models, isFta, isStealth, shipPose } from '../../build/Universe/Shared/Traffic.js';
import { create as defense, update as defend } from '../../build/Game/Combat/FleetDefense.js';
import { targetPanel } from '../../build/UI/Hud/HudContacts.js';

const DRONE = 0, GUNSHIP = 2, BOMBER = 3;
const point = (z, x = 0) => new Vec3(x, 0, z);

function readout(sim, slot) {
  const text = [];
  const ctx = { save() {}, restore() {}, fillRect() {}, fillText(value) { text.push(value); } };
  targetPanel(ctx, {X: 0, Y: 0, W: 250, H: 104}, sim.world.Enemies[slot], sim.brains[slot], 250, 0, false);
  return text.at(-1);
}

test('AETHER holds a second line, fills gaps and responds to a breakthrough', () => {
  for (const situation of ['gap', 'breach', 'hit', 'timeout']) {
    const sim = createSim({ aether: true });
    const { world, brains } = sim;
    for (let i = 0; i < 3; i++) spawn(sim, i, DRONE, point(-140, (i - 1) * 55));
    const rear = spawn(sim, 3, GUNSHIP, point(-280));
    advance(world, brains, 0.04);
    assert.deepEqual(brains.slice(0, 4).map(stateName), ['Attack', 'Attack', 'Attack', 'Chase']);
    assert.equal(rear.Controls.Brake, true);
    assert.equal(readout(sim, 3), 'RESERVE');
    assert.equal(rear.Beam.Trigger, false);
    if (situation === 'gap') world.Enemies[0].Alive = false;
    if (situation === 'breach') world.Player.Position = point(-115);
    if (situation === 'hit') rear.Shield -= 1;
    if (situation === 'timeout') brains[3].StateTime = 8;
    advance(world, brains, 0.04);
    assert.equal(stateName(brains[3]), 'Attack', situation);
    assert.equal(rear.Beam.Trigger, true);
  }
});

test('an attacking corvette and one escort fill the first line until a gap opens', () => {
  const sim = createSim({ aether: true });
  const { world, brains } = sim;
  spawn(sim, 0, 4, point(-170, -60));
  const escort = spawn(sim, 1, DRONE, point(-140, 60));
  const rear = spawn(sim, 2, GUNSHIP, point(-280));
  advance(world, brains, 0.04);
  assert.deepEqual(brains.slice(0, 3).map(stateName), ['Attack', 'Attack', 'Chase']);
  assert.equal(readout(sim, 2), 'RESERVE');
  assert.ok(!rear.Controls.Fire);
  escort.Alive = false;
  advance(world, brains, 0.04);
  assert.equal(stateName(brains[2]), 'Attack');
  assert.equal(rear.Controls.Brake, false);
});

test('AETHER escorts dress on the heavy ship and gunships join on a full volley', () => {
  const sim = createSim({ aether: true });
  const { world, brains } = sim;
  const lead = spawn(sim, 0, BOMBER, point(-480));
  const wing = spawn(sim, 1, DRONE, point(-315));
  advance(world, brains, 0.04);
  assert.ok(wing.Controls.Throttle < lead.Controls.Throttle);
  assert.equal(readout(sim, 1), 'FEUERLINIE');
  assert.ok(Math.abs(wing.Controls.Yaw) > 0.2);
  lead.Alive = false;
  advance(world, brains, 0.04);
  assert.equal(wing.Controls.Throttle, 1);
  const first = spawn(sim, 0, GUNSHIP, point(-290, -75));
  spawn(sim, 1, GUNSHIP, point(-290, 75));
  world.Time = 1.2;
  advance(world, brains, 0.04);
  assert.ok(!brains[0].FiringBurst && !first.Controls.Fire, 'never join a burst in progress');
  world.Time = 5.2;
  advance(world, brains, 4);
  assert.ok(brains[0].WeaponCharge > 0.4);
  assert.match(readout(sim, 0), /LÄDT AUF/);
  assert.equal(brains[0].WeaponCharge, brains[1].WeaponCharge);
});

test('Nox weighs goods and contracts against personal risk, then breaks off without despawning', () => {
  const empty = cargo(24), loaded = cargo(24), contract = cargo(24);
  loaded.Quantities[2] = 8;
  contract.Freight = { Fee: 210, Tonnes: 10 };
  assert.equal(prize(empty), 0);
  assert.equal(prize(loaded), 1);
  assert.equal(prize(contract), 0.5);
  function attempt(hold, overdrive = 0) {
    const sim = createSim();
    const { world, brains } = sim;
    world.Player.Overdrive = overdrive;
    const raider = spawn(sim, 0, GUNSHIP, point(-420));
    raid(world, brains, hold, 0.04);
    const sprint = raider.Controls.Boost;
    raider.Position = point(-260);
    raid(world, brains, hold, 0.04);
    raider.Shield -= 36;
    raid(world, brains, hold, 0.04);
    return { world, brains, raider, sprint };
  }
  const poor = attempt(empty), rich = attempt(loaded);
  assert.equal(poor.sprint, false);
  assert.equal(rich.sprint, true);
  assert.equal(stateName(rich.brains[0]), 'Attack');
  assert.equal(stateName(attempt(loaded, 5).brains[0]), 'Evade');
  const { world, brains, raider } = poor;
  assert.equal(stateName(brains[0]), 'Evade');
  assert.equal(readout(poor, 0), 'RÜCKZUG');
  assert.equal(raider.Controls.Fire, false);
  assert.ok(raider.Controls.Boost && brains[0].EvadeDirection.Z < 0 && raider.Alive);
  raid(world, brains, empty, 6);
  assert.equal(stateName(brains[0]), 'Chase');
  raid(world, brains, empty, 0.04);
  assert.equal(stateName(brains[0]), 'Attack', 'old damage cannot trigger endless retreats');
});

test('Nox drones charge independently of the fleet clock and split on approach', () => {
  const sim = createSim();
  const { world, brains } = sim;
  const a = spawn(sim, 0, DRONE, point(-360, -70));
  const b = spawn(sim, 1, DRONE, point(-360, 70));
  const hold = cargo(12);
  raid(world, brains, hold, 0.04);
  assert.ok(a.Controls.Yaw * b.Controls.Yaw < 0);
  assert.equal(readout(sim, 0), 'ZANGE');
  a.Position = point(-150, -60);
  raid(world, brains, hold, 0.04);
  b.Position = point(-150, 60);
  raid(world, brains, hold, 0.3);
  assert.ok(brains[0].WeaponCharge > 0.4 && brains[1].WeaponCharge === 0);
});

function nearPatrol(sector, faction, distance = 220) {
  const sim = createSim();
  const { world } = sim;
  world.SectorIndex = sector;
  const flight = manifests[sector].find(f => faction(models[f.Class]));
  world.Player.Position = vec.add(shipPose(flight, 0)[0], point(distance));
  return sim;
}

function bolt(world, x = 0, team = 1) {
  const p = world.Player.Position;
  assert.ok(shoot(world.Lasers, p.X + x, p.Y, p.Z - 65, 0, 0, 520, 0, 0, 0, 1, 10, team));
}

test('FTA intercepts actual hit trajectories and spends its emergency reserve only after shield loss', () => {
  const { world, brains } = nearPatrol(2, isFta);
  const state = defense();
  bolt(world, 40);
  bolt(world, 0, 0);
  bolt(world);
  defend(world, brains, state);
  assert.equal(world.Lasers.Count, 2);
  assert.ok(state.FlashUntil > 0 && state.Timers.CoverReady > 0);
  assert.equal(state.Timers.ReserveReady, 0);
  bolt(world);
  world.Time = 0.1;
  defend(world, brains, state);
  assert.equal(world.Lasers.Count, 3);
  world.Player.Shield = 0;
  world.Time = 0.2;
  defend(world, brains, state);
  assert.equal(world.Lasers.Count, 2);
  assert.ok(state.Timers.ReserveReady > state.Timers.CoverReady);
  bolt(world);
  world.Time = 0.3;
  defend(world, brains, defense(state.Timers));
  assert.equal(world.Lasers.Count, 3, 'a reload does not restore the exhausted reserve');
});

test('FTA stays out of distant engagements and lets misses pass', () => {
  const { world, brains } = nearPatrol(2, isFta);
  const state = defense();
  bolt(world, 35);
  defend(world, brains, state);
  assert.equal(world.Lasers.Count, 1);
  world.Player.Position = point(20000);
  world.Time = 0.1;
  bolt(world);
  defend(world, brains, state);
  assert.equal(world.Lasers.Count, 2);
  assert.equal(state.FlashUntil, 0);
});

test('a nearby hidden observer interrupts only the worst imminent pass at critical hull, silently', () => {
  for (const distance of [210, 5000]) {
    const sim = nearPatrol(4, isStealth, distance);
    const { world, brains } = sim;
    const state = defense();
    const p = world.Player;
    spawn(sim, 0, DRONE, vec.add(p.Position, point(-160, -45)));
    spawn(sim, 1, GUNSHIP, vec.add(p.Position, point(-210, 45)));
    raid(world, brains, cargo(16), 0.04);
    brains[0].WeaponCharge = 0.6;
    brains[1].WeaponCharge = 0.95;
    p.Shield = 0;
    defend(world, brains, state);
    assert.equal(state.Timers.VeilReady, 0);
    p.Hull = p.MaxHull * 0.25;
    p.Shield = 1;
    world.Time = 0.1;
    defend(world, brains, state);
    assert.equal(state.Timers.VeilReady, 0);
    p.Shield = 0;
    world.Time = 0.2;
    defend(world, brains, state);
    assert.equal(stateName(brains[0]), 'Attack');
    assert.equal(stateName(brains[1]), distance < 1000 ? 'Evade' : 'Attack');
    if (distance < 1000) {
      assert.equal(brains[1].WeaponCharge, 0);
      assert.ok(state.Timers.VeilReady > 40);
    }
    world.Time = 1;
    defend(world, brains, state);
    assert.equal(stateName(brains[0]), 'Attack');
    assert.equal(world.Lasers.Count + world.Events.length + state.FlashUntil, 0);
  }
});
