import test from 'node:test';
import assert from 'node:assert/strict';
import { createScenario, createMatch } from '../../build/Game/Training/Duel.js';
import { create, update, takeTail } from '../../build/Game/Combat/CombatCues.js';

const TailCooldown = 6; // CombatCues.TailCooldown, als Literal eingebettet
import { QuatModule_right as right, QuatModule_up as up, QuatModule_forward as forward } from '../../build/Engine/Math/Math3D.js';

// Enum-Werte aus AI.AiManeuver.
const Maneuver = { Standard: 0, Withdrawal: 4, Jink: 5, Tail: 6, Breakaway: 11, Extend: 12 };
const kinds = { Glow: 0, Streak: 2, Smoke: 4 };

function world() {
  const s = createScenario(-1, 1, true, false, 0, false);
  const w = s.World, e = w.Enemies[0], brain = s.Brains[0];
  e.Shield = e.MaxShield;
  brain.Maneuver = Maneuver.Standard;
  brain.FiringBurst = false;
  brain.WeaponCharge = 0;
  w.Particles.Count = 0;
  return { s, w, e, brain };
}
// Lokale Partikelpositionen im Schiffsraum (Bug zeigt nach -Z).
const particles = ({ w, e }) => {
  const out = [];
  const d = w.Particles.Data;
  for (let i = 0; i < w.Particles.Count; i++) {
    const o = i * 15;
    const p = [d[o] - e.Position.X, d[o + 1] - e.Position.Y, d[o + 2] - e.Position.Z];
    const dot = v => p[0] * v.X + p[1] * v.Y + p[2] * v.Z;
    // Bug zeigt nach -Z, daher Z = -forward.
    out.push({ kind: w.Particles.Kind[i], local: { X: dot(right(e.Rotation)), Y: dot(up(e.Rotation)), Z: -dot(forward(e.Rotation)) } });
  }
  return out;
};
const once = c => { const cues = create(c.w.Enemies.length); update(cues, c.w, c.s.Brains, []); return cues; };

test('an idle scout with full shields emits nothing', () => {
  const c = world();
  once(c);
  assert.equal(c.w.Particles.Count, 0);
});

test('charging and a firing burst light both gun muzzles', () => {
  const c = world();
  c.brain.FiringBurst = true;
  once(c);
  const glow = particles(c).filter(p => p.kind === kinds.Glow);
  assert.equal(glow.length, 2);
  assert.ok(glow.some(p => p.local.X < 0) && glow.some(p => p.local.X > 0), 'left and right gun');
  assert.ok(glow.every(p => p.local.Z < c.e.ObbCenter.Z + c.e.ObbHalf.Z), 'at the guns, not behind the hull');
});

test('withdrawal leaves a bright afterburner trail behind the stern', () => {
  const c = world();
  c.brain.Maneuver = Maneuver.Withdrawal;
  once(c);
  const trail = particles(c);
  assert.ok(trail.some(p => p.kind === kinds.Streak) && trail.some(p => p.kind === kinds.Smoke));
  assert.ok(trail.every(p => p.local.Z > 0), 'aft of the ship');
});

test('jinking fires lateral thrusters and breaking away pulses the drive', () => {
  const jink = world();
  jink.brain.Maneuver = Maneuver.Jink;
  jink.e.YawRate = jink.e.MaxYawRate;
  once(jink);
  const side = particles(jink);
  assert.equal(side.length, 1);
  assert.equal(side[0].kind, kinds.Streak);
  assert.ok(Math.abs(side[0].local.X) > 0.5 * jink.e.ObbHalf.X);
  let pulses = 0;
  const run = world();
  run.brain.Maneuver = Maneuver.Extend;
  const cues = create(1);
  for (let i = 0; i < 120; i++) {
    run.w.Time = i / 120;
    update(cues, run.w, run.s.Brains, []);
  }
  pulses = particles(run).filter(p => p.kind === kinds.Glow).length;
  // Flackern: nicht bei jedem Effekttakt (25 pro Sekunde) ein Stoß.
  assert.ok(pulses > 5 && pulses < 25, `${pulses}`);
});

test('a recharging shield shimmers, a waiting one does not', () => {
  const c = world();
  c.e.Shield = c.e.MaxShield * 0.5;
  c.e.ShieldDelay = 1.5;
  once(c);
  assert.equal(c.w.Particles.Count, 0);
  c.e.ShieldDelay = 0;
  once(c);
  assert.equal(c.w.Particles.Count, 3);
  for (const p of particles(c)) {
    assert.equal(p.kind, kinds.Glow);
    assert.ok(Math.abs(p.local.X - c.e.ObbCenter.X) <= c.e.ObbHalf.X * 1.2 + 1e-6);
  }
});

test('hidden or destroyed enemies show no cues', () => {
  const c = world();
  c.brain.FiringBurst = true;
  const cues = create(1);
  update(cues, c.w, c.s.Brains, [true]);
  assert.equal(c.w.Particles.Count, 0);
  c.e.Alive = false;
  update(cues, c.w, c.s.Brains, []);
  assert.equal(c.w.Particles.Count, 0);
});

test('the tail warning sounds once per new pursuer with a cooldown', () => {
  const c = world();
  const cues = create(1);
  c.brain.Maneuver = Maneuver.Tail;
  update(cues, c.w, c.s.Brains, []);
  assert.equal(takeTail(cues), true);
  assert.equal(takeTail(cues), false);
  c.w.Time += 1;
  update(cues, c.w, c.s.Brains, []);
  assert.equal(takeTail(cues), false, 'still the same pursuit');
  c.brain.Maneuver = Maneuver.Standard;
  c.w.Time += 1;
  update(cues, c.w, c.s.Brains, []);
  c.brain.Maneuver = Maneuver.Tail;
  update(cues, c.w, c.s.Brains, []);
  assert.equal(takeTail(cues), false, 'cooldown');
  c.brain.Maneuver = Maneuver.Standard;
  c.w.Time += TailCooldown;
  update(cues, c.w, c.s.Brains, []);
  c.brain.Maneuver = Maneuver.Tail;
  update(cues, c.w, c.s.Brains, []);
  assert.equal(takeTail(cues), true);
});

test('a pursuer of the wingman does not trigger the player warning', () => {
  const s = createMatch(-1, 1, true, true);
  const w = s.World;
  // Späher 2 jagt im Paar den Flügelmann (AI.opponent).
  s.Brains[1].Maneuver = Maneuver.Tail;
  const cues = create(2);
  update(cues, w, s.Brains, []);
  assert.equal(takeTail(cues), false);
});

test('cues never draw from the world random generator', () => {
  const c = world();
  const before = c.w.Rng.State;
  c.brain.FiringBurst = true;
  c.brain.Maneuver = Maneuver.Jink;
  c.e.Shield = 1;
  const cues = create(1);
  for (let i = 0; i < 60; i++) { c.w.Time = i / 60; update(cues, c.w, c.s.Brains, []); }
  assert.equal(c.w.Rng.State, before);
});
