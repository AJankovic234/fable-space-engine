import test from 'node:test';
import assert from 'node:assert/strict';
import { AsteroidFieldModule_add as asteroid } from '../../build/Engine/Physics/AsteroidField.js';
import { step as fly } from '../../build/Engine/Physics/Flight.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { ShipModule_gateRadius as gateRadius } from '../../build/Engine/Physics/ShipState.js';
import { WorldModule_create as world } from '../../build/Engine/Physics/SimulationWorld.js';
import { Mission_applyLoadout as loadout, Mission_resetPlayer as reset } from '../../build/Game/Missions/Mission.js';
import { Vec3, QuatModule_forward as forward } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors, Universe_gateRotation as frame } from '../../build/Universe/Shared/Universe.js';
import { JumpFlight_trace as trace } from '../../build/Game/Flight/JumpFlight.js';
import {
  ShipHardpoints_raupeGunLeft as left, ShipHardpoints_raupeGunRight as right,
  ShipHardpoints_raupeEngineLeft as port, ShipHardpoints_raupeEngineRight as starboard,
  ShipHardpoints_raupeObbCenter as center, ShipHardpoints_raupeObbHalf as half,
  ShipHardpoints_raupeRadius as radius,
} from '../../build/Engine/Rendering/ProceduralMeshes.js';

const dt = 1 / 60;
function fit(w, hull = 5, kit = 0) {
  loadout(w.Player, [0, 0, 0], w.Pilot, { Active: hull, Owned: 49, Kit: kit, Kits: 1 | (1 << kit) });
}

test('Sozialraupe builds speed slowly, boosts to 60 m/s and retains active braking', () => {
  const w = world(1), ship = w.Player;
  const yaw = ship.MaxYawRate;
  fit(w);
  assert.equal(ship.MaxYawRate, yaw * 0.62);
  assert.deepEqual([ship.CruiseSpeed, ship.BoostSpeed], [36, 24]);
  ship.Controls.Throttle = 1;
  for (let i = 0; i < 60; i++) fly(ship, dt);
  assert.ok(-ship.Velocity.Z > 26 && -ship.Velocity.Z < 28);
  ship.Controls.Boost = true;
  for (let i = 0; i < 360; i++) fly(ship, dt);
  assert.ok(Math.abs(ship.Velocity.Z + 60) < 0.02);
  ship.Controls.Brake = true;
  for (let i = 0; i < 42; i++) fly(ship, dt);
  assert.ok(Math.abs(ship.Velocity.Z) < 1);
  fit(w, 5, 8);
  assert.equal(ship.BoostSpeed, 42);
});

test('switching from the frigate leaves one working pair at the hauler muzzles', () => {
  const w = world(1), ship = w.Player;
  fit(w, 4);
  fit(w);
  assert.equal(ship.IsDaaFrigate, false);
  assert.equal(ship.IsRaupe, true);
  ship.Alive = ship.Controls.Fire = true;
  step(w, dt);
  const { Count, Data } = w.Lasers;
  assert.equal(Count, 2);
  for (const [i, gun] of [left, right].entries()) {
    const [x, y, z, vx, vy, vz] = Data.subarray(i * 12, i * 12 + 6);
    assert.ok(Math.hypot(x - vx * dt - gun.X, y - vy * dt - gun.Y, z - vz * dt - gun.Z) < 1e-4);
    assert.equal(Data[i * 12 + 11], 12);
  }
});

test('boost trails leave the two side engines', () => {
  const w = world(1), ship = w.Player;
  fit(w);
  ship.Alive = ship.Controls.Boost = true;
  ship.Boost = 1;
  step(w, dt);
  assert.equal(w.Particles.Count, 4);
  for (let i = 0; i < 4; i++) {
    const nozzle = i < 2 ? port : starboard;
    const [x, y, z] = w.Particles.Data.subarray(i * 15, i * 15 + 3);
    assert.ok(Math.hypot(x - nozzle.X, y - nozzle.Y, z - ship.Position.Z - nozzle.Z) < 0.25);
  }
});

test('Sozialraupe uses full cargo hull bounds but its cross-section fits the jump gates', () => {
  const w = world(1), ship = w.Player;
  fit(w);
  assert.deepEqual([ship.ObbCenter, ship.ObbHalf, ship.Radius], [center, half, radius]);
  const clearance = gateRadius(ship);
  assert.ok(Math.abs(clearance - Math.hypot(half.X, half.Y + Math.abs(center.Y))) < 1e-6);
  for (const sector of sectors) for (const gate of sector.Gates) {
    const p = gate.Position, d = forward(frame(sector, gate));
    const at = n => new Vec3(p.X + n * d.X, p.Y + n * d.Y, p.Z + n * d.Z);
    assert.equal(trace(sector, gate, 0, clearance, at(-24), at(24))[0].tag, 0);
  }
});

test('Sozialraupe dampers cut asteroid impact damage by 40% without softening the hit on the rock', () => {
  function impact(hull) {
    const w = world(1), ship = w.Player;
    fit(w, hull);
    ship.Alive = true;
    ship.Shield = 0;
    ship.ShieldDelay = 1;
    ship.Velocity = new Vec3(0, 0, -36);
    ship.Controls.Throttle = 36 / ship.CruiseSpeed;
    const bow = ship.ObbCenter.Z - ship.ObbHalf.Z;
    asteroid(w.Asteroids, 0, 0, bow - 10.1, 0, 0, 0, 10, 0, 1, 0, 0, 0, 0.5, 0.5, 0.5, 0);
    step(w, dt);
    return { lost: ship.MaxHull - ship.Hull, rock: w.Asteroids.Data[15] };
  }
  const cutter = impact(0), hauler = impact(5);
  assert.ok(Math.abs(cutter.lost - 27) < 1e-5);
  assert.ok(Math.abs(hauler.lost - 0.6 * cutter.lost) < 1e-5);
  assert.equal(hauler.rock, cutter.rock);
  assert.equal(hauler.rock, 8);
});

test('refits and mission reset remove the hauler geometry and flight profile', () => {
  const w = world(1), ship = w.Player;
  const stats = () => [ship.IsRaupe, ship.IsDaaFrigate, ship.CruiseSpeed, ship.BoostSpeed, ship.MaxYawRate,
    ship.Radius, ship.ObbCenter, ship.ObbHalf, ship.GunLeft, ship.GunRight];
  const standard = stats();
  fit(w);
  fit(w, 4);
  assert.deepEqual([ship.IsRaupe, ship.IsDaaFrigate], [false, true]);
  fit(w);
  fit(w, 0);
  assert.deepEqual(stats(), standard);
  fit(w);
  reset(ship);
  assert.deepEqual(stats(), standard);
});
