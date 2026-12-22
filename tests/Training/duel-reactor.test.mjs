import test from 'node:test';
import assert from 'node:assert/strict';
import { createScenario, createExercise, start, step } from '../../build/Game/Training/Duel.js';
import { AI_reactionTime as reactionTime } from '../../build/Game/Combat/AI.js';
import { hitShip as hit } from '../../build/Game/Combat/Damage.js';
import { Vec3, QuatModule_lookRotation as look } from '../../build/Engine/Math/Math3D.js';

const dt = 1 / 120;
function launch(s) {
  const keys = { HeldCodes: new Set(), Down: new Uint8Array(48), Pressed: new Uint8Array(48),
    StickX: 0, StickY: 0, WheelThrottle: 0, HoldStick: false };
  const fly = ticks => {
    for (let i = 0; i < ticks; i++) step(s, keys, 1, dt);
  };
  start(s);
  fly(360);
  return { fly, scout: s.World.Enemies[0], player: s.World.Player };
}

test('a half-shield break overrides the strategist’s climbing approach in free training', () => {
  const s = createScenario(-1, 1, true, false, 3, false);
  const { fly, scout, player } = launch(s);
  // Head-on in the strategist’s 420–660 m climb band, with no initial lateral motion.
  scout.Position = new Vec3(0, player.Position.Y, -610);
  scout.Rotation = look(new Vec3(0, 0, 1), new Vec3(0, 1, 0));
  scout.Velocity = new Vec3(0, 0, 42);
  player.Systems.Power = 2;
  hit(s.World, scout, scout.MaxShield / 2, false);
  fly(Math.ceil(reactionTime(s.Brains[0]) / dt) - 1);
  assert.equal(scout.Systems.Power, 0);
  assert.equal(scout.Controls.Boost, false);
  assert.ok(scout.Velocity.Y > 0);

  // The pilot makes its next decision on the 30 Hz AI clock.
  fly(1 + Math.ceil((1/30) / dt));
  assert.equal(scout.Systems.Power, 1);
  assert.equal(scout.Controls.Boost, true);
  assert.equal(scout.Controls.Fire, false);
  fly(120);
  assert.ok(Math.abs(scout.Position.X) > 1);
  assert.equal(scout.Systems.Power, 1);
  fly(120);
  assert.ok(scout.ShieldDelay > 0);
  assert.equal(scout.Systems.Power, 0);
  assert.equal(player.Systems.Power, 2);
});

test('the free scout prioritizes shields only while recharging and gains charge faster than the pilot', () => {
  const s = createScenario(-1, 1, true, false, 0, false);
  const { fly, scout, player } = launch(s);
  for (const ship of [scout, player]) hit(s.World, ship, 20, false);
  const initial = scout.Shield, baseline = player.Shield;
  fly(Math.floor(scout.ShieldRechargeDelay / dt));
  assert.equal(scout.Systems.Power, 0);
  assert.equal(scout.Shield, initial);
  fly(60);
  assert.equal(scout.Systems.Power, 3);
  assert.ok(player.Shield > baseline);
  assert.ok(scout.Shield - initial > player.Shield - baseline);
  fly(120);
  assert.equal(scout.Shield, scout.MaxShield);
  assert.equal(scout.Systems.Power, 0);
});

test('the guided counter drill keeps its scripted shieldless lead and passive pursuer', () => {
  const s = createExercise(-1, 3);
  const { fly, scout } = launch(s);
  fly(120);
  assert.equal(scout.Shield, 0);
  assert.equal(scout.Controls.Boost, false);
  assert.equal(scout.Controls.Throttle, 1);
  assert.ok(s.World.Counterattack);
  assert.ok(s.World.Enemies.every(e => e.Systems.Power === 0 && !e.Controls.Fire));
});
