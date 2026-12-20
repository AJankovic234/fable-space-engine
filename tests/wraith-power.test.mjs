import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../build/Math3D.js';
import { Prologue_create as create, Prologue_skipOpening as skip, Prologue_emptyInput as idle,
  Prologue_step as step } from '../build/Prologue.js';
import { units } from '../build/WraithPower.js';

const dt = 1/120;
const close = (a,b) => assert.ok(Math.abs(a-b) < 1e-8, `${a} vs ${b}`);
function battle() {
  const s = create();
  skip(s);
  s.CoverReady = s.ReserveReady = Infinity;
  s.Wraith.Velocity = new Vec3(0,0,0);
  return s;
}

function hit(s, side, damage) {
  const { X,Y,Z } = s.Wraith.Position;
  const position = new Vec3(X+side*9, Y, Z);
  s.Bolts.push({ Team:2, Alive:true, Damage:damage, Life:1, Position:position, PrevPosition:position,
    Velocity:new Vec3(-side*200,0,0) });
  step(s, idle, dt);
}

test('a breached flank exposes the hull while the opposite side still absorbs shots', () => {
  const s = battle(), w = s.Wraith;
  hit(s, 1, 35);
  assert.deepEqual([...w.Shields], [30,0,30,30]);
  assert.equal(w.Shield, 90);
  assert.equal(w.Hull, w.MaxHull-5);
  hit(s, 1, 9);
  hit(s, -1, 10);
  assert.deepEqual([...w.Shields], [30,0,30,20]);
  assert.equal(w.Hull, w.MaxHull-14);
  for (let i=0; i<72; i++) step(s,idle,dt);
  assert.ok(w.Shields[1]>0 && w.Shields[1]<5);
  assert.equal(w.Shields[3], 20);
});

test('FTA emergency point defence protects a breached side even with three intact sectors', () => {
  const s = battle();
  hit(s, -1, 30);
  s.ReserveReady = 0;
  hit(s, 1, 5);
  assert.equal(s.CoverSaves, 0);
  hit(s, -1, 5);
  assert.equal(s.CoverSaves, 1);
  assert.equal(s.Wraith.Hull, s.Wraith.MaxHull);
});

test('twelve power units govern boost recovery, lasers, lance capacitor and shield recharge', () => {
  for (const [mode, engine, weapons, shields] of [
    [0,1,1,1], [1,1.5,0.75,0.75], [2,0.75,1.5,0.75], [3,0.75,0.75,1.5],
  ]) {
    assert.equal(units(mode,1)+units(mode,2)+units(mode,3),12);
    const s = battle(), w = s.Wraith;
    w.Power = mode;
    w.Shield = 60;
    w.BoostReserve = w.Arc.Energy = 0;
    step(s,{ ...idle, Fire:true },dt);
    close(w.FireCooldown,0.14/weapons);
    for (let i=1; i<120; i++) step(s,idle,dt);
    close(w.Shield,60+24*shields);
    close(w.BoostReserve,0.32*engine);
    close(w.Arc.Energy,18*weapons);
    assert.equal(w.Shields[0], w.Shields[3]);
  }
});
