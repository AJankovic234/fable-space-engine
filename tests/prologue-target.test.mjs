import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../build/Math3D.js';
import {
  Prologue_create as create, Prologue_skipOpening as skip, Prologue_step as step,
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

test('Claire’s pursuer is distinct from hunters and VOLLZUG-01', () => {
  const s = battle(57);
  assert.equal(objective(s, s.Enemies[s.PursuerIdx]), 'SILEX');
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
