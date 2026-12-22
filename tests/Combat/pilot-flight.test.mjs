import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, DT } from '../combat-sim.mjs';
import { AI_update as update, AI_resync as resync } from '../../build/Game/Combat/AI.js';
import { createScenario } from '../../build/Game/Training/Duel.js';
import { update as train } from '../../build/Game/Training/DuelTactics.js';
import { update as flyWing, command } from '../../build/Game/Combat/Wingman.js';
import { Vec3, QuatModule_identity as forward, QuatModule_lookRotation as look } from '../../build/Engine/Math/Math3D.js';
import { Combat_LaserSpeed as speed } from '../../build/Engine/Physics/ShipState.js';
import { Ballistics_interceptTime as intercept } from '../../build/Engine/Physics/Collisions.js';
import { driftingLead } from '../../build/Game/Combat/PilotTactics.js';

const v = (x, z) => new Vec3(x, 0, z);
const jink = 5, tail = 6, extend = 12;

// Hold the geometry fixed while the real decision clocks and weapon cycles advance.
function encounter(mode, position, style = 0, skill = 1) {
  const sim = mode === 'campaign' ? createSim() : createScenario(-1, skill, true, false, style, false);
  const w = sim.World ?? sim.world, brains = sim.Brains ?? sim.brains;
  const p = w.Player, b = brains[0];
  p.Position = p.Velocity = v(0, 0);
  p.Rotation = forward;
  const e = sim.World ? w.Enemies[0] : spawn(sim, 0, 1, position);
  e.Position = position;
  e.Velocity = v(0, 0);
  e.Rotation = forward;
  e.Systems.Enabled = true;
  b.ThinkTimer = 0;
  function fly(frames) {
    for (let i = 0; i < frames; i++) {
      if (sim.World) train(sim.Tactics, w, brains, sim.Weapons.Rack, DT);
      else update(w, brains, DT);
      w.Time += DT;
    }
  }
  return { w, brains, p, b, e, fly };
}

for (const mode of ['campaign', 'training']) {
  test(mode + ' scouts keep thrust and aim at the drift-corrected intercept on the tail', () => {
    const { p, b, e, fly } = encounter(mode, v(0, 100));
    p.Velocity = v(30, 0);
    fly(24);
    assert.equal(b.Maneuver, tail);
    assert.equal(e.Controls.Throttle, 0.55);
    const t = intercept(0, 0, -100, 30, 0, 0, speed);
    const expected = driftingLead(p, v(30 * t, -100), t, b.Skill);
    assert.ok(expected.X < 30 * t);
    assert.ok(Math.abs(b.AimPoint.X - expected.X) < 1e-8);
    assert.ok(Math.abs(b.AimPoint.Z - (100 + expected.Z)) < 1e-8);
  });

  test(mode + ' responds to grazing fire, extends from a trap and resumes pursuit', () => {
    // At 8.5 degrees this is inside the hook cone, outside the hard dodge cone.
    const { p, b, e, fly } = encounter(mode, v(15, -100), 1);
    fly(60);
    assert.equal(b.Contact.ExposedFor, 0);
    p.Controls.Fire = true;
    fly(24);
    assert.notEqual(b.Maneuver, jink);
    fly(12);
    assert.equal(b.Maneuver, jink);
    assert.equal(e.Controls.Boost, false);
    assert.equal(e.Controls.Throttle, 1);
    fly(180);
    assert.equal(b.Maneuver, extend);
    assert.equal(e.Controls.Fire, false);
    assert.equal(e.Controls.Boost, true);
    assert.ok(b.EvadeDirection.Z < -0.8);
    p.Controls.Fire = false;
    e.Position = v(0, -400);
    fly(5);
    assert.equal(b.State.cases()[b.State.tag], 'Chase');
    assert.equal(b.Contact.ExposedFor, 0);
  });
}

test('a started turn is not abandoned and a reload clears close-combat memory', () => {
  const { w, brains, b, e, fly } = encounter('campaign', v(0, -70));
  e.Rotation = look(v(0.8, 0.6), new Vec3(0, 1, 0));
  fly(260);
  assert.ok(b.Contact.Circling > 2);
  assert.notEqual(b.Maneuver, extend);
  resync(w, brains);
  assert.equal(b.Contact.Circling, 0);
  assert.equal(b.Contact.Target, undefined);
  e.Rotation = forward;
  fly(220);
  assert.notEqual(b.Maneuver, extend);
  fly(36);
  assert.equal(b.Maneuver, extend);
});

test('missile range control yields to laser charge and burst, then resumes between salvos', () => {
  const { b, e, fly } = encounter('training', v(0, 220), 5);
  fly(25);
  assert.ok(b.WeaponCharge > 0);
  assert.equal(e.Controls.Throttle, 1);
  fly(48);
  assert.ok(b.FiringBurst && e.Controls.Fire);
  assert.equal(e.Controls.Throttle, 1);
  fly(75);
  assert.equal(b.FiringBurst, false);
  assert.equal(e.Controls.Throttle, 0.55);
});

test('dodge cooldown suppresses new hooks without trapping an ace in a tight circle', () => {
  const { p, b, e, fly } = encounter('training', v(9, -60), 0, 2);
  b.Sighted = -2.25;
  p.Controls.Fire = true;
  fly(180);
  assert.equal(b.Contact.ExposedFor, 0);
  assert.notEqual(b.Maneuver, jink);
  fly(75);
  assert.ok(b.Sighted < 0);
  assert.equal(b.Maneuver, extend);
  assert.ok(e.Controls.Boost);
});

test('the wingman keeps pursuit thrust on attack and can still brake in formation', () => {
  const { World: w, Wing: wing } = createScenario(-1, 1, true, true, 0, false);
  const mate = wing.Ship, target = w.Enemies[0];
  target.Rotation = mate.Rotation = forward;
  target.Position = target.Velocity = mate.Velocity = v(0, 0);
  mate.Position = v(0, 100);
  command(w, wing, 1, 0);
  flyWing(w, wing, 0, DT);
  assert.equal(mate.Controls.Throttle, 0.55);
  command(w, wing, 3, 0);
  w.Player.Position = v(0, 72);
  w.Player.Velocity = v(0, 0);
  mate.Velocity = v(0, -50);
  flyWing(w, wing, 0, DT);
  assert.ok(mate.Controls.Brake);
});
