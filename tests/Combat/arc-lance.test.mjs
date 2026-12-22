import test from "node:test";
import assert from "node:assert/strict";
import { Vec3 } from "../../build/Engine/Math/Math3D.js";
import { ArcLance_create as create, ArcLance_tick as tick, ArcLance_tryFire as shoot } from "../../build/Game/Combat/ArcLance.js";
import { create as Prologue_create, skipOpening as Prologue_skipOpening, step as Prologue_step, emptyInput as Prologue_emptyInput } from "../../build/Story/Prologue/Prologue.js";
import { models, carriesArcLance } from "../../build/Universe/Shared/Traffic.js";

const point = z => new Vec3(0, 0, -z);
const close = (a, b) => assert.ok(Math.abs(a - b) < 1e-6, `${a} vs ${b}`);
const fire = (arc, positions, primary = 0, dead = -1) =>
  shoot(arc, point(0), primary, positions.length, i => i !== dead, i => point(positions[i]));

test("the offensive stealth classes carry the lance, including Wraith", () => {
  const armed = models.filter((_, i) => carriesArcLance(i));
  assert.ok(armed.every(m => m.Stealth));
  assert.deepEqual(armed.map(m => m.Name.match(/»(.+)«/)[1]).sort(),
    ["Nightshade", "Phantom", "Spectre", "Void", "Wraith"]);
});

test("the selected enemy must be alive and within 380 m, with no charge lost on failure", () => {
  const arc = create();
  assert.equal(fire(arc, [10, 381], 1), false);
  assert.equal(fire(arc, [10], -1), false);
  assert.equal(fire(arc, [10], 0, 0), false);
  assert.equal(arc.Energy, 100);
  assert.ok(fire(arc, [10, 380], 1));
  assert.deepEqual(arc.Hits, [1]);
});

test("each jump chooses the nearest unused live target within 70 m of the last hit", () => {
  const arc = create();
  assert.ok(fire(arc, [100, 160, 115, 150, 210, 220], 0, 2));
  assert.deepEqual(arc.Hits, [0, 3, 1, 4]);
  tick(arc, 0.85);
  assert.ok(fire(arc, [380, 450, 520, 590.1]));
  assert.deepEqual(arc.Hits, [0, 1, 2]);
});

test("the Wraith capacitor supports four discharges 850 ms apart, then needs a pause", () => {
  const arc = create();
  for (let i = 0; i < 4; i++) {
    assert.ok(fire(arc, [50]));
    tick(arc, 0.84);
    assert.equal(fire(arc, [50]), false);
    tick(arc, 0.01);
  }
  assert.equal(arc.Energy, 12);
  assert.equal(fire(arc, [50]), false);
  tick(arc, 0.65);
  assert.equal(arc.Energy, 12);
  tick(arc, 0.56);
  assert.ok(fire(arc, [50]));
  tick(arc, 10);
  assert.equal(arc.Energy, 100);
});

test("Wraith deals 18 × 0.55^hop damage through a kill and shares the trigger with lasers", () => {
  const s = Prologue_create();
  Prologue_skipOpening(s);
  const w = s.Wraith;
  assert.equal(w.Arc.Selected, false);
  w.Position = w.Velocity = point(0);
  w.Throttle = 0;
  w.Arc.Selected = true;
  s.TargetIdx = 0;
  for (const a of s.Allies.slice(0, 4)) a.Position = new Vec3(0, 3000, 0);
  s.Enemies.forEach((e, i) => {
    e.Position = point(110 + 60 * i);
    e.Speed = 0;
    e.Hull = i === 0 ? 16 : 100;
    e.FireCooldown = 10;
  });
  const input = { ...Prologue_emptyInput, Fire: true };
  Prologue_step(s, input, 1 / 120);
  assert.equal(s.ShotsFired, 1);
  assert.equal(s.Kills, 1);
  assert.deepEqual(s.Breakups.map(b => b.Cause), [2], "only the lethal hop leaves an electric breakup");
  assert.equal(w.Arc.Energy, 78);
  assert.equal(s.Bolts.filter(b => b.Team === 0).length, 0);
  [0, 90.1, 94.555, 97.00525, 100].forEach((hp, i) => close(s.Enemies[i].Hull, hp));
  assert.deepEqual(w.Arc.Hits, [0, 1, 2, 3]);
  w.Arc.Selected = false;
  for (let i = 0; i < 101; i++) Prologue_step(s, input, 1 / 120);
  assert.equal(s.ShotsFired, 1);
  Prologue_step(s, input, 1 / 120);
  assert.ok(s.Bolts.some(b => b.Team === 0));
});

test("the lance cannot fire backwards, through Osmium, or jump through a frigate", () => {
  const s = Prologue_create();
  Prologue_skipOpening(s);
  const w = s.Wraith;
  w.Arc.Selected = true;
  w.Position = w.Velocity = point(0);
  s.TargetIdx = 0;
  for (const e of s.Enemies) e.Speed = 0;
  const shoot = () => Prologue_step(s, {...Prologue_emptyInput, Fire:true}, 1/120);
  s.Enemies[0].Position = point(-150);
  shoot();
  assert.equal(w.Arc.Energy, 100);
  s.Enemies[0].Position = point(370);
  shoot();
  assert.equal(w.Arc.Energy, 100);
  for (const a of s.Allies.slice(0,4)) a.Position = new Vec3(0,3000,0);
  s.Enemies[0].Position = point(170);
  Object.assign(s.Enemies[1], {Kind:4, Position:point(203)});
  s.Enemies[2].Position = point(238);
  shoot();
  assert.deepEqual(w.Arc.Hits, [0]);
  assert.equal(s.Enemies[0].Hull, s.Enemies[0].MaxHull - 18);
  assert.equal(s.Enemies[1].Hull, s.Enemies[1].MaxHull);
  assert.equal(s.Enemies[2].Hull, s.Enemies[2].MaxHull);
  assert.equal(s.Kills, 0);
});
