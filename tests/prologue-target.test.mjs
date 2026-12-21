import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../build/Math3D.js';
import { CameraModule_create as camera, CameraModule_updateMatrices as updateMatrices } from '../build/Camera.js';
import {
  Prologue_create as create, Prologue_skipOpening as skip, Prologue_step as step,
  Prologue_stepControlled as controlled, Prologue_updateCameraWithLook as look,
  Prologue_emptyInput as idle, Prologue_enemyObjective as objective,
  Prologue_pickAttacker as attacker, Prologue_BeatBowCut as bowCut,
} from '../build/Prologue.js';

const tick = s => step(s, idle, 1 / 120);
function battle(time = 0) {
  const s = create();
  skip(s);
  s.BattleTime = time;
  tick(s);
  return s;
}

function contacts() {
  const s = battle(), { X, Y, Z } = s.Wraith.Position;
  s.ReinforceAt = Infinity; // Keep the five contacts fixed while cycling.
  const offsets = [[0, 100], [120, -260], [200, -100], [0, -600], [-70, -500]];
  s.Enemies.forEach((e, i) => {
    e.Alive = i < offsets.length;
    if (e.Alive) e.Position = new Vec3(X + offsets[i][0], Y, Z + offsets[i][1]);
  });
  s.TargetIdx = 0;
  return s;
}

test('T starts at the sight and cycles only through the visible flight, independent of spawn order', () => {
  const s = contacts();
  tick(s);
  assert.equal(s.TargetIdx, 0); // Keep a live lock behind the pilot until asked.
  for (const index of [3, 4, 1, 3]) {
    step(s, { ...idle, CycleTarget: true }, 1 / 120);
    assert.equal(s.TargetIdx, index);
  }
  s.Enemies[3].Alive = false;
  step(s, { ...idle, CycleTarget: true }, 1 / 120);
  assert.equal(s.TargetIdx, 4);
});

test('N and automatic replacement prefer the nearest visible ship, then fall back to range', () => {
  const s = contacts();
  step(s, { ...idle, TargetNearest: true }, 1 / 120);
  assert.equal(s.TargetIdx, 1);
  s.Enemies[1].Alive = false;
  tick(s);
  assert.equal(s.TargetIdx, 4);
  s.Enemies[3].Alive = s.Enemies[4].Alive = false;
  tick(s);
  assert.equal(s.TargetIdx, 0);
  step(s, { ...idle, CycleTarget: true }, 1 / 120);
  assert.equal(s.TargetIdx, 2);
});

test('zoom excludes a closer contact outside the rendered frame', () => {
  const s = contacts(), cam = camera();
  const input = { Down: new Uint8Array(64), HeldCodes: new Set(), ShieldArrows: new Set(), StickX: 0, StickY: 0 };
  look(s, cam, 1 / 60, false, 0, 0);
  for (const [fov, target] of [[1.05, 1], [0.30, 4]]) {
    cam.Fov = fov;
    updateMatrices(cam, 16 / 9);
    s.PendingInput = { ...idle, TargetNearest: true };
    controlled(s, input, cam, 1 / 120);
    assert.equal(s.TargetIdx, target);
  }
});

test('target selection follows the rendered rear view instead of the flight direction', () => {
  const s = contacts(), cam = camera();
  const input = { Down: new Uint8Array(64), HeldCodes: new Set(), ShieldArrows: new Set(), StickX: 0, StickY: 0 };
  look(s, cam, 1 / 60, true, 0, 0);
  updateMatrices(cam, 16 / 9);
  s.TargetIdx = 3;
  s.PendingInput = { ...idle, CycleTarget: true };
  controlled(s, input, cam, 1 / 120);
  assert.equal(s.TargetIdx, 0);
});

test('a flight changes objective with its attack run and drops out on disengagement', () => {
  const s = battle(), f = s.Flights[0];
  const wing = s.Enemies.filter(e => e.Flight === f.Id);
  assert.equal(objective(s, wing[0]), 'MERIAN');
  assert.equal(objective(s, s.Enemies.find(e => e.Flight === s.Flights.find(g => g.Held).Id)), '—');
  assert.equal(attacker(s), -1);
  f.OnWing = true;
  tick(s);
  assert.equal(objective(s, wing[0]), 'SILEX');
  f.OnWing = false;
  f.OnWraith = true;
  tick(s);
  assert.equal(objective(s, wing[0]), 'WRAITH');
  const previous = s.TargetIdx;
  wing[1].Position = new Vec3(0, 80, -30);
  assert.equal(attacker(s), s.Enemies.indexOf(wing[1]));
  assert.equal(s.TargetIdx, previous);
  wing[1].Alive = false;
  assert.equal(objective(s, wing[1]), '—');
  assert.notEqual(attacker(s), s.Enemies.indexOf(wing[1]));
  f.Leg = 1;
  f.Waypoint = new Vec3(0, 0, -5000);
  tick(s);
  assert.equal(attacker(s), -1);
});

test('Claire picks the active shooter, then redirects to protect an exposed shield quadrant', () => {
  const s = battle(), w = s.Wraith, claire = s.Allies[4];
  const [near, far] = s.Enemies.filter(e => e.Alive && e.Role === 0);
  for (const [e, range] of [[near, 270], [far, 580]]) {
    e.Position = new Vec3(w.Position.X - 108, w.Position.Y + 24, w.Position.Z - range);
    e.Velocity = new Vec3(0, 0, 100);
  }
  const lock = s.TargetIdx;
  far.WraithVolleyUntil = s.BattleTime + 1;
  claire.FireCooldown = 0;
  tick(s);
  assert.equal(s.CoverTarget, s.Enemies.indexOf(far));
  assert.equal(s.ClaireIntent, 1); // Aggressive
  assert.equal(s.TargetIdx, lock);
  assert.ok(s.Bolts.some(b => b.Team === 1 && b.PrevPosition === claire.Position));
  const deadline = s.BreakUntil;
  w.Shields[1] = 0;
  w.ShieldDelay = 1;
  near.WraithVolleyUntil = s.BattleTime + 1;
  far.WraithVolleyUntil = 0;
  tick(s);
  assert.equal(s.ClaireIntent, 3); // Loyal
  assert.equal(s.CoverTarget, s.Enemies.indexOf(near));
  assert.equal(s.BreakUntil, deadline);
  near.Alive = false;
  tick(s);
  assert.equal(s.CoverTarget, -1);
  assert.equal(s.ClaireIntent, 0);
});

test('Claire splits two attackers by actual player fire, leaving the player’s lock and story radio alone', () => {
  for (const fire of [false, true]) {
    const s = battle(), w = s.Wraith, { X, Y, Z } = w.Position;
    const [front, flank] = s.Enemies.filter(e => e.Alive && e.Role === 0);
    front.Position = new Vec3(X, Y, Z - 270);
    flank.Position = new Vec3(X + 180, Y, Z - 350);
    front.Velocity = flank.Velocity = new Vec3(0, 0, 0);
    front.WraithVolleyUntil = flank.WraithVolleyUntil = s.BattleTime + 1;
    s.TargetIdx = s.Enemies.indexOf(flank);
    const radio = s.ActiveRadio, waiting = [...s.RadioQueue];
    step(s, { ...idle, Fire: fire }, 1 / 120);
    assert.equal(s.Enemies[s.TargetIdx], flank);
    assert.equal(s.Enemies[s.CoverTarget], fire ? flank : front);
    assert.equal(s.ClaireCall.includes('Zweiten'), fire);
    assert.equal(s.ActiveRadio, radio);
    assert.deepEqual(s.RadioQueue, waiting);
  }
});

test('Claire gives an exposed side priority over a closer shooter, even when both are firing', () => {
  const s = battle(), w = s.Wraith, { X, Y, Z } = w.Position;
  const [front, right] = s.Enemies.filter(e => e.Alive && e.Role === 0);
  front.Position = new Vec3(X, Y, Z - 230);
  right.Position = new Vec3(X + 420, Y, Z - 40);
  front.WraithVolleyUntil = right.WraithVolleyUntil = s.BattleTime + 1;
  w.Shields[1] = 0;
  w.ShieldDelay = 1;
  tick(s);
  assert.equal(s.Enemies[s.CoverTarget], right);
  assert.equal(s.ClaireIntent, 3);
  assert.match(s.ClaireCall, /Rechts offen/);
});

test('Claire turns on a new tail during a pass without refreshing the pass or flooding the cockpit', () => {
  const s = battle(), w = s.Wraith, { X, Y, Z } = w.Position;
  const [front, rear] = s.Enemies.filter(e => e.Alive && e.Role === 0);
  front.Position = new Vec3(X, Y, Z - 300);
  rear.Position = new Vec3(X, Y, Z + 380);
  front.WraithVolleyUntil = s.BattleTime + 1;
  tick(s);
  assert.equal(s.Enemies[s.CoverTarget], front);
  const deadline = s.BreakUntil, callUntil = s.ClaireCallUntil;
  rear.WraithVolleyUntil = s.BattleTime + 1;
  tick(s);
  assert.equal(s.Enemies[s.CoverTarget], front);
  for (let i = 0; i < 44; i++) tick(s);
  assert.equal(s.Enemies[s.CoverTarget], rear);
  assert.equal(s.BreakUntil, deadline);
  assert.equal(s.ClaireCallUntil, callUntil);
});

test('Claire’s pursuer is distinct from hunters and VOLLZUG-01', () => {
  const s = battle(57);
  assert.equal(objective(s, s.Enemies[s.PursuerIdx]), 'SILEX');
  assert.equal(s.CoverTarget, -1);
  assert.equal(attacker(s), -1);
  s.Marked = true;
  tick(s);
  assert.equal(s.Enemies[attacker(s)].Role, 3); // Hunter
  s.VeilUntil = s.BattleTime + 3;
  assert.equal(attacker(s), -1);
  const duel = battle();
  duel.TriggeredRadio.add('prolog_12_aether_audit_writeoff');
  tick(duel);
  assert.ok(duel.AceIdx >= 0);
  assert.equal(attacker(duel), duel.AceIdx);
});

test('the line switches from tug to flagship and a live defensive turret takes priority', () => {
  const s = battle(84);
  const gun = s.Enemies.find(e => e.Role === 1);
  assert.equal(objective(s, gun), 'KRANICH');
  s.Allies[2].Hull = 1;
  tick(s);
  assert.equal(objective(s, gun), 'MERIAN');
  gun.Position = new Vec3(0, 80, -180);
  tick(s);
  assert.ok(gun.BeamMount[1].Charge > 0);
  assert.equal(objective(s, gun), 'WRAITH');
  assert.equal(attacker(s), s.Enemies.indexOf(gun));
  gun.Position = new Vec3(0, 80, -2000);
  tick(s);
  assert.equal(objective(s, gun), 'MERIAN');
  assert.equal(attacker(s), -1);
});

test('an actual heavy volley beats a closer inbound fighter, but idle line ships do not', () => {
  const s = battle(84);
  const [gun, other] = s.Enemies.filter(e => e.Role === 1);
  gun.Position = new Vec3(-650, 96, -1760);
  gun.FireCooldown = 0;
  s.Flights[0].OnWraith = true;
  s.Enemies[0].Position = new Vec3(0, 80, -80);
  s.Marked = true;
  s.BattleTime = 89.999; // Fourth line volley.
  tick(s);
  assert.ok(s.Bolts.some(b => b.Heavy && b.Team === 2));
  assert.equal(objective(s, other), 'KRANICH');
  assert.equal(attacker(s), s.Enemies.indexOf(gun));
  gun.Alive = false;
  assert.equal(attacker(s), 0);
});

test('Panther batteries target Wolfram first and escorts leave guard on a breakthrough', () => {
  const s = battle(145);
  const cruiser = s.Enemies.find(e => e.Kind === 5);
  const escort = s.Enemies.find(e => e.Role === 2 && e.Flight === s.Enemies.indexOf(cruiser));
  assert.equal(objective(s, escort), '—');
  s.FireFree = true;
  tick(s);
  assert.equal(objective(s, cruiser), 'BOLLWERK');
  s.Beats |= bowCut;
  const p = cruiser.Position;
  s.Wraith.Position = new Vec3(p.X + 450, p.Y, p.Z);
  tick(s);
  assert.equal(objective(s, cruiser), 'MERIAN');
  assert.equal(objective(s, escort), 'WRAITH');
});
