import test from 'node:test';
import assert from 'node:assert/strict';
import { createMatch } from '../../build/Game/Training/Duel.js';
import { create, styleAt, update } from '../../build/Game/Training/DuelTactics.js';
import { AI_update as ai, AI_requestCover as cover } from '../../build/Game/Combat/AI.js';
import { step as physics } from '../../build/Engine/Physics/Physics.js';
import { ShipModule_reset as reset } from '../../build/Engine/Physics/ShipState.js';
import { update as missiles } from '../../build/Game/Training/DuelWeapons.js';
import { Vec3, QuatModule_lookRotation as look, QuatModule_forward as forward } from '../../build/Engine/Math/Math3D.js';

const dt = 1 / 120;
function round(style, paired = false, skill = 1) {
  const { World: w, Brains: brains, Weapons: weapons } = createMatch(-1, skill, true, paired);
  const tactics = create(style, w.Enemies.length);
  const player = w.Player, scout = w.Enemies[0], pilot = tactics.Pilots[0];
  // Isolate close-range manoeuvres from the duration and heading of the initial approach.
  const q = look(new Vec3(-36,-8,480),new Vec3(0,1,0)), f = forward(q);
  reset(scout,new Vec3(36,player.Position.Y+8,-480),q);
  scout.Velocity = new Vec3(f.X*42,f.Y*42,f.Z*42);
  const move = () => pilot.Move.cases()[pilot.Move.tag];
  function fly(ticks) {
    for (let i = 0; i < ticks; i++) {
      w.Events.length = 0;
      update(tactics, w, brains, weapons.Rack, dt);
      physics(w, dt);
      missiles(weapons, w, brains, 0, dt);
    }
  }
  return { w, brains, tactics, weapons, scout, player, move, fly };
}

function pursue(s, speed) {
  s.player.Velocity = new Vec3(0, 0, -speed);
  s.player.Controls.Throttle = speed / s.player.CruiseSpeed;
  s.scout.Position = new Vec3(0, s.player.Position.Y, -90);
  s.scout.Rotation = s.player.Rotation;
  s.scout.Velocity = new Vec3(0, 0, -55);
}

test('classic keeps stock controls and all six styles use the same scout hardware', () => {
  const s = round(0, true);
  ai(s.w, s.brains, dt);
  const before = s.w.Enemies.map(e => ({ ...e.Controls }));
  const stock = round(0, true);
  update(stock.tactics, stock.w, stock.brains, stock.weapons.Rack, dt);
  assert.deepEqual(stock.w.Enemies.map(e => ({ ...e.Controls })), before);
  for (let style = 1; style <= 6; style++) {
    const r = round(style, true);
    assert.equal(styleAt(r.tactics, 0), style);
    assert.notEqual(styleAt(r.tactics, 1), style);
    const hardware = e => [e.CruiseSpeed, e.BoostSpeed, e.LaserDamage, e.FireInterval, e.MaxHull, e.MaxShield];
    assert.deepEqual(hardware(r.scout), hardware(s.scout));
  }
});

test('hunter cuts across the flank while the missile specialist slows to keep launch range', () => {
  const classic = round(0), hunter = round(1), expert = round(5);
  for (const s of [classic, hunter, expert]) s.fly(480);
  assert.ok(Math.abs(hunter.scout.Position.X) < Math.abs(classic.scout.Position.X) - 15);
  assert.ok(expert.player.Position.Z - expert.scout.Position.Z > 175);
  assert.ok(expert.weapons.Launchers[0].ReadyAt > expert.w.Time);
  expert.fly(120);
  assert.equal(expert.move(), 'Extend');
});

test('only an ace under an aimed approach rolls once, withholding fire and leaving a recovery window', () => {
  function approach(skill,offset=0) {
    const s = round(1,false,skill);
    s.scout.Position = new Vec3(offset,s.player.Position.Y,-400);
    s.scout.Controls.Fire = true;
    s.brains[0].ThinkTimer = 0;
    update(s.tactics,s.w,s.brains,s.weapons.Rack,dt);
    return s;
  }
  assert.equal(approach(1).move(),'Free');
  assert.equal(approach(2,100).move(),'Free');
  const ace = approach(2);
  assert.equal(ace.move(),'BarrelRoll');
  assert.equal(ace.scout.Controls.Fire,false);
  assert.equal(ace.scout.Controls.Roll,1);
  const pilot = ace.tactics.Pilots[0];
  assert.ok(pilot.Ready >= pilot.Until+3);
  // Keep the approach geometry fixed to check that the roll cannot retrigger.
  for (const time of [0.61,4]) {
    ace.w.Time = time;
    ace.brains[0].ThinkTimer = 0;
    update(ace.tactics,ace.w,ace.brains,ace.weapons.Rack,dt);
    assert.equal(ace.move(),'Free');
  }
});

test('the opening roll and vertical dive change the actual flight path', () => {
  const daredevil = round(2), strategist = round(3);
  daredevil.fly(600);
  assert.equal(daredevil.move(), 'BarrelRoll');
  assert.ok(daredevil.scout.RollRate > 1.4 && daredevil.scout.PitchRate > 0.7);
  assert.equal(daredevil.scout.Controls.Fire, false);
  strategist.fly(600);
  const peak = strategist.scout.Position.Y;
  assert.ok(peak > strategist.player.Position.Y + 30);
  strategist.fly(360);
  assert.ok(strategist.scout.Position.Y < peak - 25);
});

test('veteran brakes off-axis to force a fast pursuer past and scissors against a matched one', () => {
  const fast = round(4), matched = round(4);
  pursue(fast, 85);
  pursue(matched, 58);
  fast.fly(180);
  assert.ok(fast.scout.Controls.Brake);
  fast.fly(120);
  assert.ok(fast.scout.Position.Z > fast.player.Position.Z);
  assert.equal(fast.scout.Shield, fast.scout.MaxShield);
  matched.fly(90);
  const yaw = matched.scout.Controls.Yaw;
  matched.fly(120);
  assert.equal(matched.move(), 'Scissors');
  assert.ok(matched.scout.Controls.Yaw * yaw < 0);
});

test('a joint counterattack supersedes a lure and keeps both pilots under fleet orders', () => {
  const s = round(3, true);
  pursue(s, 75);
  s.fly(60);
  assert.equal(s.move(), 'Lure');
  cover(s.w, s.brains, 0, s.player.Team, 5);
  s.fly(2);
  assert.equal(s.w.Counterattack.Responder, 1);
  assert.equal(s.move(), 'Free');
  assert.equal(s.brains[0].Maneuver, 4); // Withdrawal
});

test('a badly damaged veteran can recharge, then returns to combat', () => {
  const s = round(4);
  s.scout.Hull = 48;
  s.scout.Shield = 0;
  s.scout.ShieldDelay = s.scout.ShieldRechargeDelay;
  s.fly(480);
  assert.equal(s.move(), 'Recover');
  assert.equal(s.scout.Shield, 0);
  s.fly(480);
  assert.ok(s.scout.Shield >= s.scout.MaxShield * 0.3);
  assert.equal(s.move(), 'Free');
});

test('adaptive ace reacts to two separate turns in the same direction, not one circle or a reversal', () => {
  for (const [middle, second, expected] of [[0, 1, 'Cut'], [0, -1, 'Free'], [1, 1, 'Free']]) {
    const s = round(6);
    s.fly(120);
    s.player.Controls.Yaw = 1;
    s.fly(70);
    assert.equal(s.move(), 'Free');
    s.player.Controls.Yaw = middle;
    s.fly(100);
    s.player.Controls.Yaw = second;
    s.fly(70);
    assert.equal(s.move(), expected);
    s.fly(240);
    assert.equal(s.move(), 'Free');
  }
});
