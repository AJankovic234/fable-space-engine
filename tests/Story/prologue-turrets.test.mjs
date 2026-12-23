import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';
import { create, skipOpening, step, emptyInput, clearLine, disabled } from '../../build/Story/Prologue/PrologueSimulation.js';
import { update } from '../../build/Story/Prologue/PrologueTurrets.js';

const zero = new Vec3(0, 0, 0);
const brake = { ...emptyInput, Brake: true };

// Keep a single stationary contact outside the flight AI. The integration tests
// still use the normal ship transforms, bolt pool, collision and damage pipeline.
function encounter() {
  const s = create();
  skipOpening(s);
  s.Enemies.length = 1;
  s.Bolts.length = 0;
  s.VeilReady = s.CoverReady = s.ReserveReady = Infinity;
  s.Wraith.Velocity = zero;
  s.Wraith.Throttle = 0;
  for (const a of s.Allies.slice(1)) a.Alive = false;
  const e = s.Enemies[0];
  Object.assign(e, { Flight: -1, Position: new Vec3(0, 55, -615), Rotation: identity, Velocity: zero });
  return { s, e };
}

function run(s, team) {
  const shots = new Map();
  // Both bursts have landed at 1.36 s, before Wraith shield regeneration.
  for (let i = 0; i < 68; i++) {
    step(s, brake, 0.02);
    for (const b of s.Bolts) {
      if (b.Team === team && !shots.has(b)) shots.set(b, b.PrevPosition);
    }
  }
  return shots;
}

test('Merian fires a three-shot burst from alternate barrels and damages a fighter without crediting the player', () => {
  const { s, e } = encounter();
  const shots = run(s, 1);
  const [p, q, r] = shots.values();
  assert.equal(shots.size, 3);
  assert.ok(p.X < 0 && q.X > 0 && r.X === p.X);
  assert.ok(Math.abs(p.Y - 22.06) < 0.01 && Math.abs(p.Z + 354.39) < 0.02);
  assert.equal(e.MaxHull - e.Hull, [...shots.keys()].reduce((sum, bolt) => sum + bolt.Damage, 0));
  assert.equal(s.ShotsFired, 0);
  assert.equal(s.Kills, 0);
});

test('AETHER close defence hits the Wraith with ordinary interceptable bolts', () => {
  const { s, e } = encounter();
  e.Kind = 4; // Gepard
  e.Position = new Vec3(0, 35, 285);
  const shield = s.Wraith.Shield;
  const shots = run(s, 2);
  assert.equal(shots.size, 3);
  assert.ok([...shots.keys()].every(b => !b.Heavy && b.Damage > 0));
  assert.ok(s.Wraith.Shield < shield);
});

// Exercise the gunner separately for moving contacts, cover and no-fire orders.
function scan(s, duel = false) {
  const shots = [];
  s.BattleTime = 0.51;
  update(s, 0, duel, (_, team, muzzle, aim, speed) => shots.push({ team, muzzle, aim, speed }),
    () => {}, clearLine, disabled);
  return shots;
}

test('FTA leads a crossing fighter, respects hull cover and leaves protected targets alone', () => {
  const { s, e } = encounter();
  e.Velocity = new Vec3(80, 0, 0);
  const [{ muzzle, aim, speed }] = scan(s);
  const flight = Math.hypot(aim.X, aim.Y, aim.Z) / speed;
  assert.ok(Math.abs(muzzle.X + aim.X - e.Position.X - 80 * flight) < 1e-6);
  const cover = s.Allies[1];
  Object.assign(cover, { Alive: true, Position: new Vec3(20, 38, -485), Rotation: identity });
  assert.equal(scan(s).length, 0);
  cover.Alive = false;
  e.Velocity = zero;
  for (const role of [4, 6]) { // Claire's pursuer, VOLLZUG-01
    e.Role = role;
    assert.equal(scan(s).length, 0);
  }
  e.Role = 7; // bomber
  assert.equal(scan(s).length, 1);
  e.Position = new Vec3(0, 55, -900);
  assert.equal(scan(s).length, 0);
});

test('AETHER respects the duel and veil, leads FTA reinforcements, and loses the battery when guns fail', () => {
  const { s, e } = encounter();
  Object.assign(e, { Kind: 5, IsCapital: true, Systems: [{}, { Integrity: 48 }], Position: new Vec3(0, 0, 450) });
  assert.ok(scan(s).some(b => b.team === 2));
  assert.equal(scan(s, true).length, 0);
  s.VeilUntil = 2;
  assert.equal(scan(s).length, 0);
  Object.assign(s.Allies[6], { Alive: true, Position: new Vec3(20, 120, 110) });
  s.WingPairs[0].Velocity = new Vec3(90, 0, 0);
  assert.ok(scan(s).some(b => b.team === 2 && b.aim.X > 40));
  e.Systems[1].Integrity = 0;
  assert.equal(scan(s).length, 0);
});
