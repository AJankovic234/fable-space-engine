import test from 'node:test';
import assert from 'node:assert/strict';
import { createScenario, setPersonality } from '../../build/Game/Training/Duel.js';
import { AI_update as update, AI_requestCover as cover } from '../../build/Game/Combat/AI.js';
import { AsteroidFieldModule_add as rock } from '../../build/Engine/Physics/AsteroidField.js';
import { hitShipAt as hit } from '../../build/Game/Combat/Damage.js';
import { Turret_clearShot as clearShot } from '../../build/Game/Combat/Turret.js';
import { Vec3, QuatModule_lookRotation as look } from '../../build/Engine/Math/Math3D.js';

const dt = 1 / 120;
function approach(paired = false) {
  const s = createScenario(-1, 1, true, paired, 0, false);
  setPersonality(s, 1);
  const w = s.World, scout = w.Enemies[0], brain = s.Brains[0];
  scout.Position = new Vec3(0, w.Player.Position.Y, -300);
  scout.Rotation = look(new Vec3(0, 0, 1), new Vec3(0, 1, 0));
  scout.Velocity = new Vec3(0, 0, 42);
  // Hold the approach geometry fixed while the AI's decision timers advance.
  function think(ticks) {
    for (let i = 0; i < ticks; i++) {
      update(w, s.Brains, dt);
      w.Time += dt;
    }
  }
  for (let i = 0; i < 78 && !brain.Personality.Move; i++) think(1);
  assert.equal(brain.Personality.Move, 1, 'aggressive approach must already be active');
  return { w, brains: s.Brains, scout, brain, think };
}

test('a joint counterattack sends the aggressive caller into withdrawal', () => {
  const { w, brains, scout, brain, think } = approach(true);
  cover(w, brains, 0, w.Player.Team, 5);
  think(4);
  assert.equal(w.Counterattack.Responder, 1);
  assert.equal(brain.Maneuver, 4); // Withdrawal
  assert.equal(brain.Personality.Move, 0);
  assert.equal(scout.Controls.Boost, true);
  assert.equal(scout.Controls.Fire, false);
});

test('the first weapon charge interrupts aggression and the burst fires on target', () => {
  const { w, scout, brain, think } = approach();
  scout.Position = new Vec3(0, w.Player.Position.Y, -120);
  think(12);
  assert.ok(brain.WeaponCharge > 0);
  assert.equal(brain.Personality.Move, 0);
  assert.equal(scout.Controls.Fire, false);
  think(48);
  assert.equal(brain.FiringBurst, true);
  assert.equal(brain.Personality.Move, 0);
  assert.equal(scout.Controls.Fire, true);
});

test('a penetrating side hit gives the defensive roll priority even with shields up', () => {
  const { w, scout, brain, think } = approach();
  hit(w, scout, 12, true, 0, new Vec3(-520, 0, 42), new Vec3(1, 0, 0));
  assert.ok(scout.Shield > 0);
  think(54);
  assert.equal(brain.Maneuver, 7); // Guard
  assert.equal(brain.Personality.Move, 0);
  assert.ok(Math.abs(scout.Controls.Roll) > 0.9);
  assert.equal(scout.Controls.Fire, false);
});

test('an asteroid blocking sight cancels the approach by the next decision', () => {
  const { w, scout, brain, think } = approach();
  rock(w.Asteroids, 0, w.Player.Position.Y, -150, 0, 0, 0, 16, 0, 1, 0, 0, 0, 1, 1, 1, 0);
  assert.equal(clearShot(w, scout.Position, w.Player.Position), false);
  think(4);
  assert.equal(brain.Personality.Move, 0);
  assert.equal(scout.Controls.Fire, false);
});
