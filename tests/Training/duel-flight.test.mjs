import test from 'node:test';
import assert from 'node:assert/strict';
import { configure, step as fly, burnSeconds } from '../../build/Game/Training/DuelFlight.js';
import { step as normalFlight } from '../../build/Engine/Physics/Flight.js';
import { ShipModule_createPlayer as player, ShipModule_reset as reset } from '../../build/Engine/Physics/ShipState.js';
import { WorldModule_create as world } from '../../build/Engine/Physics/SimulationWorld.js';
import { stepWithPilot } from '../../build/Engine/Physics/Physics.js';
import { StealthWingMeshes_wraith as mesh } from '../../build/Ships/Models/StealthWingMeshes.js';
import { Vec3, QuatModule_forward as forward, QuatModule_identity as identity,
  QuatModule_fromAxisAngle as axisAngle } from '../../build/Engine/Math/Math3D.js';

const dt = 1 / 120, cutter = 0, hawk = 2, wraith = -1;
const hulls = [cutter, hawk, wraith];
const speed = ({ X, Y, Z }) => Math.hypot(X, Y, Z);
const close = (a, b) => assert.ok(Math.abs(a - b) < 1e-8, `${a} vs ${b}`);
function craft(hull, controls = {}) {
  const ship = player();
  configure(ship, hull);
  Object.assign(ship.Controls, controls);
  return ship;
}
function run(ship, hull, ticks, { experimental = true, drift = false, x = 0, y = 0 } = {}) {
  for (let i = 0; i < ticks; i++) fly(ship, hull, experimental, drift, x, y, dt);
  return ship;
}

test('comparison mode retains normal controls and ignores drift and strafe', () => {
  const controls = { Throttle: 0.4, Pitch: 0.08, Yaw: -0.5, Roll: 0.2, Boost: true };
  for (const hull of hulls) {
    const ship = craft(hull, controls);
    const reference = craft(hull === wraith ? hawk : hull, controls);
    if (hull === wraith) {
      // The stock Wraith handles like a Sperber with a fixed 245 m/s boost ceiling.
      reference.CruiseSpeed = 120;
      reference.BoostSpeed = 245 - controls.Throttle * 120;
    }
    for (let i = 0; i < 90; i++) {
      normalFlight(reference, dt);
      fly(ship, hull, false, true, 1, -1, dt);
    }
    for (const key of ['Rotation', 'Velocity', 'Position', 'Boost']) assert.deepEqual(ship[key], reference[key]);
  }
});

test('turns peak at 33% throttle, with distinct agility, acceleration and burn times', () => {
  const rows = hulls.map(hull => {
    const yaw = Throttle => run(craft(hull, { Throttle, Yaw: 1 }), hull, 120).YawRate;
    const peak = yaw(0.33);
    assert.ok(peak > yaw(0.25) && peak > yaw(0.41));
    assert.ok(peak > 1.3 * yaw(0) && peak > 1.5 * yaw(1));
    const forwardSpeed = -run(craft(hull, { Throttle: 1 }), hull, 30).Velocity.Z;
    const lateral = run(craft(hull), hull, 120, { x: 1 }).Velocity.X;
    return [peak, forwardSpeed, lateral, burnSeconds(hull)];
  });
  for (const k of [0, 1, 2]) assert.ok(rows[0][k] < rows[1][k] && rows[1][k] < rows[2][k]);
  assert.ok(rows[0][3] > rows[1][3] && rows[1][3] > rows[2][3]);
});

test('drift keeps the world velocity through a half turn and assist catches the new heading', () => {
  const ship = craft(hawk, { Throttle: 0.33, Yaw: 1 });
  const course = ship.Velocity = new Vec3(0, 0, -60);
  run(ship, hawk, 228, { drift: true });
  assert.ok(forward(ship.Rotation).Z > 0.99);
  assert.deepEqual(ship.Velocity, course);
  close(ship.Position.Z, -114);
  ship.Controls.Yaw = 0;
  run(ship, hawk, 1);
  assert.ok(ship.Velocity.Z > -60 && ship.Velocity.Z < -55);
  run(ship, hawk, 119);
  assert.ok(ship.Velocity.Z > 22);
});

test('strafe follows the ship axes and diagonals share the available thrust', () => {
  const rolled = craft(hawk);
  rolled.Rotation = axisAngle(new Vec3(0, 0, 1), Math.PI / 2);
  run(rolled, hawk, 120, { x: 1 });
  const diagonal = run(craft(hawk), hawk, 120, { x: 1, y: -1 });
  assert.ok(rolled.Velocity.Y > 26 && diagonal.Velocity.X > 0);
  close(diagonal.Velocity.X, -diagonal.Velocity.Y);
  close(speed(diagonal.Velocity), rolled.Velocity.Y);
  assert.deepEqual(diagonal.Rotation, identity);
});

test('boost overrides drift, brakes cancel boost and all commanded thrust', () => {
  for (const hull of hulls) {
    const ship = craft(hull, { Throttle: 1, Boost: true });
    run(ship, hull, 360, { drift: true });
    const limit = ship.CruiseSpeed + ship.BoostSpeed;
    assert.ok(-ship.Velocity.Z > limit - 0.3 && speed(ship.Velocity) <= limit);
    ship.Controls.Brake = true;
    run(ship, hull, 120, { drift: true, x: 1, y: 1 });
    assert.equal(ship.Controls.Throttle, 0);
    assert.equal(ship.Boost, 0);
    assert.ok(speed(ship.Velocity) < 0.3);
  }
});

test('Wraith hardpoints and collision bounds fit the mesh and clear when changing hull', () => {
  const ship = craft(wraith);
  assert.deepEqual([ship.Shield, ship.Hull], [120, 140]);
  assert.deepEqual(ship.GunLeft, new Vec3(-3.15, -0.34, 0.12));
  assert.deepEqual(ship.GunRight, new Vec3(3.15, -0.34, 0.12));
  const vertices = mesh().Vertices;
  for (const [i, axis] of ['X', 'Y', 'Z'].entries()) {
    const values = vertices.filter((_, n) => n % 10 === i);
    assert.ok(Math.max(...values) <= ship.ObbCenter[axis] + ship.ObbHalf[axis]);
    assert.ok(Math.min(...values) >= ship.ObbCenter[axis] - ship.ObbHalf[axis]);
  }
  configure(ship, cutter);
  assert.deepEqual(ship, craft(cutter));
});

test('pilot hook integrates the player once while the opponent retains normal physics', () => {
  const w = world(1), enemy = w.Enemies[0];
  reset(w.Player, new Vec3(1000, 0, 0), identity);
  reset(enemy, new Vec3(1000, 500, 0), identity);
  const reference = world(1).Enemies[0];
  reset(reference, enemy.Position, identity);
  normalFlight(reference, dt);
  let calls = 0;
  stepWithPilot(w, dt, (ship, elapsed) => {
    assert.equal(ship, w.Player);
    calls++;
    fly(ship, cutter, true, false, 1, 0, elapsed);
  });
  assert.equal(calls, 1);
  assert.ok(w.Player.Velocity.X > 0);
  assert.deepEqual(enemy.Position, reference.Position);
  assert.deepEqual(enemy.Velocity, reference.Velocity);
});
