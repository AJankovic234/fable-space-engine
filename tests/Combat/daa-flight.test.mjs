import test from 'node:test';
import assert from 'node:assert/strict';
import { step as fly } from '../../build/Engine/Physics/Flight.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { WorldModule_create as world } from '../../build/Engine/Physics/SimulationWorld.js';
import { LaserPoolModule_spawn as bolt } from '../../build/Engine/Physics/LaserPool.js';
import { ShipModule_gateRadius as gateRadius } from '../../build/Engine/Physics/ShipState.js';
import { Vec3, QuatModule_rotateVec3 as rotate } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors, Universe_gateRotation as frame } from '../../build/Universe/Shared/Universe.js';
import { JumpFlight_trace as trace } from '../../build/Game/Flight/JumpFlight.js';
import { Mission_applyLoadout as loadout, Mission_resetPlayer as reset } from '../../build/Game/Missions/Mission.js';
import {
  ShipHardpoints_daaMainLeft as left, ShipHardpoints_daaMainRight as right,
  ShipHardpoints_daaGunLeft as outerLeft, ShipHardpoints_daaGunRight as outerRight,
  ShipHardpoints_daaEngineLeft as engineLeft, ShipHardpoints_daaEngineRight as engineRight,
} from '../../build/Engine/Rendering/ProceduralMeshes.js';

const dt = 1 / 60;
const close = (a, b) => assert.ok(Math.abs(a - b) < 1e-4, `${a} != ${b}`);
function fit(w, kit = 0, hull = 4) {
  const fleet = { Active: hull, Owned: 17, Kit: kit, Kits: 1 | (1 << kit) };
  loadout(w.Player, [0, 0, 0], w.Pilot, fleet);
}

test('DAA reaches 315 m/s, brakes to a stop and applies flat and percentage boost kits', () => {
  const w = world(1), ship = w.Player;
  fit(w);
  assert.deepEqual([ship.CruiseSpeed, ship.BoostSpeed], [165, 150]);
  ship.Controls.Throttle = 1;
  ship.Controls.Boost = true;
  for (let i = 0; i < 60; i++) fly(ship, dt);
  assert.ok(-ship.Velocity.Z > 260);
  for (let i = 0; i < 180; i++) fly(ship, dt);
  assert.ok(Math.abs(ship.Velocity.Z + 315) < 0.1);
  ship.Controls.Brake = true;
  for (let i = 0; i < 36; i++) fly(ship, dt);
  assert.ok(Math.abs(ship.Velocity.Z) < 1);
  fit(w, 8);
  assert.equal(ship.BoostSpeed, 168);
  fit(w, 9);
  assert.equal(ship.BoostSpeed, 180);
});

test('DAA fires one synchronized salvo from four hardpoints at a common focus', () => {
  const w = world(1), ship = w.Player;
  fit(w);
  ship.Alive = ship.Controls.Fire = true;
  ship.Convergence = 90;
  step(w, dt);
  const { Count, Data, Owner } = w.Lasers;
  assert.equal(Count, 4);
  assert.equal(w.Events.filter(e => e.cases()[e.tag] === 'LaserFired').length, 1);
  [left, right, outerLeft, outerRight].forEach((gun, i) => {
    const [x, y, z, vx, vy, vz] = Data.subarray(i * 12, i * 12 + 6);
    close(x - vx * dt, gun.X);
    close(y - vy * dt, gun.Y);
    close(z - vz * dt, gun.Z);
    const t = (-ship.Convergence - z) / vz;
    close(x + vx * t, 0);
    close(y + vy * t, 0);
    assert.equal(Data[i * 12 + 11], 16);
    assert.equal(Owner[i], 1);
  });
  step(w, dt);
  assert.equal(w.Lasers.Count, 4);
});

test('scatter and piercing railgun kits affect both DAA gun pairs', () => {
  for (const [kit, count, damage, speed, piercing] of [[6, 8, 16 * 0.62, 520, 0], [11, 4, 16 * 2.15, 1040, 1]]) {
    const w = world(1);
    fit(w, kit);
    w.Player.Alive = w.Player.Controls.Fire = true;
    step(w, dt);
    const { Count, Data, Piercing } = w.Lasers;
    assert.equal(Count, count);
    for (let i = 0; i < count; i++) {
      assert.equal(Piercing[i], piercing);
      close(Data[i * 12 + 11], damage);
      close(Math.hypot(...Data.subarray(i * 12 + 3, i * 12 + 6)), speed);
    }
  }
});

test('DAA boost trails originate at the frigate exhausts', () => {
  const w = world(1), ship = w.Player;
  fit(w);
  ship.Alive = ship.Controls.Boost = true;
  ship.Boost = 1;
  step(w, dt);
  const { Count, Data } = w.Particles;
  assert.equal(Count, 4);
  for (let i = 0; i < Count; i++) {
    const nozzle = i < 2 ? engineLeft : engineRight;
    const [x, y, z] = Data.subarray(i * 15, i * 15 + 3);
    assert.ok(Math.hypot(x - nozzle.X, y - nozzle.Y, z - ship.Position.Z - nozzle.Z) < 0.25);
  }
});

test('enemy fire clips the wide frigate bow but misses just beyond its wing', () => {
  const w = world(1), ship = w.Player;
  fit(w);
  ship.Alive = true;
  close(ship.Radius, Math.hypot(6.26, 3.62, 14.86));
  assert.deepEqual(ship.ObbCenter, new Vec3(0, 0.72, -2.10));
  assert.deepEqual(ship.ObbHalf, new Vec3(6.26, 2.90, 12.76));
  for (const x of [6.1, 6.6]) bolt(w.Lasers, x, 2.7, -17, 0, 0, 200, 0, 0, 0, 1, 12, 1);
  step(w, dt);
  assert.equal(ship.Shield, ship.MaxShield - 12);
  assert.equal(w.Lasers.Count, 1);
  close(w.Lasers.Data[0], 6.6);
});

test('the frigate fits centered through jump gates and clips the frame off-center', () => {
  const w = world(1);
  fit(w);
  const radius = gateRadius(w.Player);
  close(radius, Math.hypot(6.26, 3.62));
  for (const sector of sectors) for (const gate of sector.Gates) {
    const p = gate.Position, q = frame(sector, gate);
    function point(x, z) {
      const offset = rotate(q, new Vec3(x, 0, z));
      return new Vec3(p.X + offset.X, p.Y + offset.Y, p.Z + offset.Z);
    }
    const cross = x => trace(sector, gate, 0, radius, point(x, 24), point(x, -24))[0].tag;
    assert.equal(cross(0), 0);
    assert.equal(cross(10), 1);
  }
});

test('refitting a cutter or resetting the mission restores its flight, weapons and collision geometry', () => {
  for (const leave of [w => fit(w, 0, 0), w => reset(w.Player)]) {
    const w = world(1), ship = w.Player;
    const geometry = () => [ship.Radius, ship.ObbCenter, ship.ObbHalf, ship.GunLeft, ship.GunRight, gateRadius(ship)];
    const cutter = geometry();
    fit(w, 6);
    leave(w);
    assert.deepEqual(geometry(), cutter);
    assert.deepEqual([ship.CruiseSpeed, ship.BoostSpeed, ship.BrakeAssist], [60, 75, 1]);
    ship.Alive = ship.Controls.Fire = true;
    step(w, dt);
    assert.equal(w.Lasers.Count, 2);
  }
});
