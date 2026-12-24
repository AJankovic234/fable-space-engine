import test from 'node:test';
import assert from 'node:assert/strict';
import { create, step, dt, duration } from '../../build/Game/Training/CombatLab.js';
import { hitShip as hit } from '../../build/Game/Combat/Damage.js';
import { step as physics } from '../../build/Engine/Physics/Physics.js';
import { WorldModule_reset as reset } from '../../build/Engine/Physics/SimulationWorld.js';
import { assistedVelocity as velocity } from '../../build/Engine/Physics/Flight.js';
import { driftingLead, trackingCourse } from '../../build/Game/Combat/PilotTactics.js';
import { configure as configureTraining, step as flyTraining } from '../../build/Game/Training/DuelFlight.js';
import { ShipCatalog_hulls as catalogue, ShipCatalog_laser as laser,
  ShipCatalog_fireInterval as interval } from '../../build/Ships/ShipCatalog.js';
import { bladeSpeed, throwInterval } from '../../build/Ships/Equipment/ZhirSystems.js';
import { barbSpeed, rest as barbRest } from '../../build/Ships/Equipment/SkirSystems.js';
import { thornInterval, thornSpeed } from '../../build/Ships/Equipment/NeshSystems.js';
import { spitInterval, spitSpeed } from '../../build/Ships/Equipment/VrakSystems.js';
import { HudModule_create as hudFor } from '../../build/UI/Hud/HUD.js';
import { drawMarkers } from '../../build/UI/CombatLabView.js';
import { Vec3, Quat } from '../../build/Engine/Math/Math3D.js';

const side = (Hull = 0, Kit = 0, Skill = 1, Count = 1) => ({ Hull, Kit, Skill, Count });
const match = (Seed, Blue = side(), Red = side()) => create({ Blue, Red, Seed });
const ships = s => [s.World.Player, s.World.Wingman, ...s.World.Enemies].filter(Boolean);

test('all eleven simulator profiles accept all lab weapons on either team without changing the fleet', () => {
  for (const hull of [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, -1]) {
    const profile = catalogue[hull === -1 ? 2 : hull];
    for (const kit of [0, 2, 4, 5, 6, 10, 11, 12]) {
      const squad = side(hull, kit, 1, 2);
      const s = match(2602, squad, squad);
      for (const ship of ships(s)) {
        assert.equal(ship.CruiseSpeed, hull === -1 ? 120 : profile.Cruise);
        assert.equal(ship.IsDaaFrigate, hull === 4);
        assert.equal(ship.IsRaupe, hull === 5);
        assert.equal(ship.IsKhar, hull === 6);
        assert.equal(ship.IsZhir, hull === 7);
        assert.equal(ship.Mhor !== undefined, hull === 8);
        assert.equal(ship.Skir !== undefined, hull === 9);
        assert.equal(ship.Nesh !== undefined, hull === 10);
        assert.equal(ship.Vrak !== undefined, hull === 11);
        assert.equal(ship.Hull, hull === -1 ? 140 : profile.BaseHull);
        assert.equal(ship.Shield, hull === -1 ? 120 : profile.BaseShield);
        assert.equal(ship.ShieldRate, hull === -1 ? 14 : profile.ShieldRate);
        assert.equal(ship.LaserDamage, laser(profile, kit, 0, false));
        const [pause, own] = kit ? [interval(kit), 1] : hull === 7 ? [throwInterval, bladeSpeed] : hull === 9 ? [barbRest, barbSpeed] :
          hull === 10 ? [thornInterval, thornSpeed] : hull === 11 ? [spitInterval, spitSpeed] : [interval(kit), 1];
        assert.equal(ship.FireInterval, pause);
        assert.equal(ship.BoltSpeedScale, kit === 11 ? 2 : kit === 12 ? 1.35 : own);
        assert.equal(ship.ScatterShots, kit === 6);
      }
    }
  }
  assert.equal(catalogue.length, 12);
});

test('a rolling Sturmfalke can lead a curving seeker and the lab credits the defending side', () => {
  const blue = { ...side(4), Style:0, Missile:0, Flares:false };
  for (const [seed, missile] of [[2602,3], [2608,4]]) {
    const red = { ...blue, Hull:2, Skill:2, Missile:missile };
    const s = match(seed, blue, red);
    for (let i=0; i<35/dt && !s.Outcome && !s.BlueStats.Intercepts; i++) step(s);
    assert.equal(s.RedStats.Missiles, 1);
    assert.equal(s.RedStats.MissileHits, 0);
    assert.equal(s.BlueStats.Intercepts, 1);
    assert.equal(s.RedStats.Intercepts, 0);
  }
});

test('Wraith geometry, partial-throttle boost and turns match training in every flight slot', () => {
  const squad = side(-1, 11, 1, 2);
  for (const seed of [2602, 2603]) {
    const s = match(seed, squad, squad);
    step(s);
    const expected = ships(s).map(ship => {
      Object.assign(ship.Controls, { Throttle: 0.4, Boost: true, Pitch: 0.6, Yaw: -0.5, Brake: false });
      const reference = { ...ship, Controls: { ...ship.Controls } };
      configureTraining(reference, -1);
      for (const key of ['GunLeft','GunRight','Radius','ObbHalf','ObbCenter']) {
        assert.deepEqual(ship[key], reference[key]);
      }
      flyTraining(reference, -1, true, false, 0, 0, dt);
      return reference;
    });
    step(s); // Between decisions, the AI holds the same inputs.
    for (const [i, ship] of ships(s).entries()) {
      for (const key of ['Position','Rotation','Velocity','Boost']) assert.deepEqual(ship[key], expected[i][key]);
    }
  }
});

test('the Sturmfalke fires both bow pairs and the Sozialraupe one pair', () => {
  const s = match(2602, side(4), side(5));
  for (const ship of ships(s)) ship.Controls.Fire = true;
  physics(s.World, dt);
  assert.equal(s.BlueStats.Shots, 4);
  assert.equal(s.RedStats.Shots, 2);
});

function finish(s) {
  while (!s.Outcome && s.Tick < duration / dt) step(s);
  assert.ok(s.Outcome > 0);
  assert.ok(s.BlueStats.Damage + s.RedStats.Damage >= 200);
  for (const stats of [s.BlueStats, s.RedStats]) {
    assert.ok(stats.Shots >= stats.Hits && stats.Shots > 0);
    assert.equal(stats.Damage > 0, stats.Hits > 0);
  }
  return s;
}

test('a seeded replay reproduces flight, live statistics and the terminal tick in isolation', () => {
  const a = match(42), b = match(42), other = match(44);
  assert.notDeepEqual(a.World.Player.Rotation, other.World.Player.Rotation);
  for (let i = 0; i < 240; i++) {
    step(a);
    step(other);
    step(b);
  }
  assert.equal(a.Outcome, 0);
  assert.ok(a.BlueStats.Shots + a.RedStats.Shots > 0);
  assert.deepEqual(ships(a), ships(b));
  assert.deepEqual(a.BlueStats, b.BlueStats);
  finish(a);
  finish(b);
  assert.deepEqual(ships(a), ships(b));
  assert.deepEqual(a.RedStats, b.RedStats);
  assert.equal(a.Outcome, b.Outcome);
  assert.equal(a.Tick, b.Tick);
  assert.ok(Math.abs(a.World.Time - a.Tick * dt) < 1e-9);
  step(a);
  assert.equal(a.Tick, b.Tick);
});

// Out of weapon range so the only pressure is the initial hit.
function salvo(skill=1, count=1) {
  const config = side(0,0,skill,count);
  const s = match(2602,config,config);
  for (const p of s.Red) p.Ship.Position = new Vec3(p.Ship.Position.X,8000,-5000);
  const pilot = s.Blue[0], ship = pilot.Ship;
  hit(s.World,ship,0.6*ship.MaxShield,false);
  const until = t => { while (s.Tick*dt < t && !s.Outcome) step(s); };
  return {s,pilot,ship,until};
}

test('the first heavy salvo allows one delayed break, respecting skill and nearby cover', () => {
  const times = [0,1,2].map(skill=>{
    const {s,pilot,ship,until} = salvo(skill);
    until(0.15);
    assert.equal(pilot.AvoidUntil,0);
    until(0.8);
    const end = pilot.AvoidUntil;
    assert.ok(end > s.World.Time);
    assert.equal(ship.Controls.Fire,false);
    assert.equal(ship.Controls.Boost,true);
    until(8);
    hit(s.World,ship,0.6*ship.MaxShield,false);
    until(9);
    assert.equal(pilot.AvoidUntil,end);
    return end;
  });
  assert.ok(times[2]<times[1] && times[1]<times[0]);
  const pair = salvo(1,2);
  pair.until(0.8);
  assert.equal(pair.pilot.AvoidUntil,0);
  const split = salvo(1,2);
  split.s.Blue[1].Ship.Position = new Vec3(1100,8000,200);
  split.until(0.8);
  assert.ok(split.pilot.AvoidUntil > split.s.World.Time);
});

test('reactor priorities change with the real cooldown, including a new hit during recharge', () => {
  const {s,ship,until} = salvo();
  const labels = [];
  const ctx = { save(){}, restore(){}, setTransform(){}, clearRect(){}, fillRect(){},
    fillText(label){ labels.push(label); } };
  const hud = hudFor({ getContext:()=>ctx });
  hud.Width=1000;
  hud.Height=640;
  const projection = new Float32Array(16);
  projection[15]=1000;
  function check(t, power, marker) {
    until(t);
    assert.equal(ship.Systems.Power,power);
    labels.length=0;
    drawMarkers(hud,projection,s);
    assert.equal(labels[0],marker);
  }
  check(0.8,1,'B1 · SCHUB');
  check(3.4,0,'B1');
  assert.equal(ship.Shield,40);
  check(3.7,3,'B1 · SCHILD');
  const charged = ship.Shield;
  assert.ok(charged > 40);
  hit(s.World,ship,5,false);
  check(3.9,0,'B1');
  assert.equal(ship.Shield,charged-5);
  check(7.5,3,'B1 · SCHILD');
  check(11,0,'B1');
  assert.equal(ship.Shield,ship.MaxShield);
});

test('only a slow defensive ship uses full rudder during the first pass', () => {
  for (const [Hull, Style] of [[1,2],[0,2],[2,2],[1,0],[1,1],[1,3]]) {
    const s = match(2602, { ...side(Hull), Style });
    const p = s.Blue[0], ship = p.Ship;
    ship.Position = new Vec3(0,8000,50);
    ship.Rotation = new Quat(0,0,0,1);
    s.Red[0].Ship.Position = new Vec3(0,8000,-50);
    const maxRate = ship.MaxYawRate;
    step(s);
    assert.ok(p.BreakUntil > s.World.Time);
    const hard = Hull === 1 && Style === 2;
    assert.equal(ship.Controls.Yaw, hard ? 1 : 0.5);
    assert.equal(Math.abs(ship.Controls.Pitch), hard ? 0.9 : 0.45);
    assert.equal(ship.MaxYawRate, maxRate);
    assert.equal(ship.Controls.Fire, false);
  }
});

test('the drift estimate follows assisted flight and does not change the gun sight for a steering correction', () => {
  const ship = match(2602).World.Player;
  const forward = new Vec3(0,0,-1), speed = 60, t = 0.4;
  ship.Rotation = new Quat(0,0,0,1);
  ship.Velocity = new Vec3(speed,0,0);
  const linear = new Vec3(speed*t,0,-200);
  const ace = driftingLead(ship,linear,t,0.97);
  let v = ship.Velocity, x = 0, z = -200;
  for (let i=0; i<Math.round(t/dt); i++) {
    const next = velocity(v,forward,speed,ship.DriftDamping,dt);
    x += (v.X+next.X)*0.5*dt;
    z += (v.Z+next.Z)*0.5*dt;
    v = next;
  }
  assert.ok(Math.hypot(ace.X-x,ace.Z-z) < 0.002);
  const regular = driftingLead(ship,linear,t,0.5);
  assert.ok(ace.X < regular.X && regular.X < linear.X);
  assert.deepEqual(driftingLead(ship,linear,t,0.08),linear);
  assert.deepEqual(driftingLead(ship,linear,-1,0.97),linear);
  assert.ok(trackingCourse(forward,ship.Velocity,200,0.5).X > 0);
  assert.deepEqual(forward,new Vec3(0,0,-1));
});

test('a solo pilot finishes turning into a shot but can escape an orbit without a first pass', () => {
  function approach(x,z,passes,exposed) {
    const s = match(2602), pilot = s.Blue[0], a = pilot.Ship, b = s.Red[0].Ship;
    a.Position = new Vec3(0,8000,0);
    b.Position = new Vec3(x,8000,z);
    a.Rotation = new Quat(0,0,0,1);
    b.Rotation = new Quat(0,Math.SQRT1_2,0,Math.SQRT1_2);
    a.Velocity = b.Velocity = new Vec3(0,0,0);
    pilot.Passes = passes;
    pilot.ExposedFor = exposed;
    step(s);
    return pilot;
  }
  assert.equal(approach(70,-65,1,0).Extends,0);
  assert.equal(approach(90,0,0,0).Extends,0);
  assert.equal(approach(90,0,0,2).Extends,1);
});

test('old timeout cases give pilots a new firing opportunity before the unchanged time limit', () => {
  assert.equal(duration,90);
  for (const [seed,blue,red] of [
    [2602,{...side(),Style:2},side()],
    [2610,{...side(),Style:3},side()],
    [89594,side(0,0,2),side(0,4,1)],
  ]) {
    const s = finish(match(seed,blue,red));
    assert.ok(s.Tick < duration / dt && s.Outcome !== 3);
  }
});

test('lab pilots keep their speed, break away and turn back in instead of trading fire in place', () => {
  const len = v => Math.hypot(v.X, v.Y, v.Z);
  for (const Hull of [0, 1, 2]) {
    let slow = 0, samples = 0, extends_ = 0, closest = Infinity;
    for (let i = 0; i < 6; i++) {
      const s = match(2602 + i, side(Hull), side(Hull));
      const a = s.Blue[0], b = s.Red[0];
      while (!s.Outcome) {
        step(s);
        for (const p of [a, b]) if (p.Ship.Alive) {
          samples++;
          if (len(p.Ship.Velocity) < 25) slow++;
        }
        if (a.Ship.Alive && b.Ship.Alive) {
          const d = a.Ship.Position.X - b.Ship.Position.X, e = a.Ship.Position.Y - b.Ship.Position.Y, f = a.Ship.Position.Z - b.Ship.Position.Z;
          closest = Math.min(closest, Math.hypot(d, e, f) - a.Ship.Radius - b.Ship.Radius);
        }
      }
      extends_ += a.Extends + b.Extends;
    }
    // The heavy freighter is allowed to slow down briefly while turning.
    assert.ok(slow / samples < (Hull === 1 ? 0.1 : 0.02), `hull ${Hull}: ${(100 * slow / samples).toFixed(1)} % below 25 m/s`);
    assert.ok(extends_ >= 6, `hull ${Hull}: ${extends_} extensions`);
    assert.ok(closest > 0, `hull ${Hull}: hulls touched (${closest.toFixed(1)} m)`);
  }
});

test('swapping teams and starting positions mirrors 1v1, 2v1 and 2v2 outcomes', () => {
  for (const [blue, red, seed = 6] of [
    [side(), side()],
    [side(1, 2, 0, 2), side(2, 4, 2)],
    [side(0, 5, 1, 2), side(0, 10, 1, 2)],
    [side(2, 11), side(1, 6)],
    [side(3, 10, 1, 2), side(-1, 11, 1, 2), 2602],
    [side(5, 0, 1, 2), side(-1, 0, 1, 2), 2604],
    [side(4, 0, 1, 2), side(4, 0, 1, 2), 2602],
    [{ ...side(1,0,1,2), Style:2 }, { ...side(1,0,1,2), Style:1 }],
    // Two simultaneous hits exhaust a shield and damage different local systems.
    [side(0, 0, 1, 2), side(0, 0, 1, 2), 2690],
  ]) {
    const a = finish(match(seed, blue, red)), b = finish(match(seed + 1, red, blue));
    assert.ok(a.Tick < duration / dt);
    assert.equal(a.Tick, b.Tick);
    assert.equal(a.Outcome, [0, 2, 1, 3][b.Outcome]);
    assert.deepEqual(a.BlueStats, b.RedStats);
    assert.deepEqual(a.RedStats, b.BlueStats);
  }
});

test('physical volleys count working barrels, shield and hull damage without overkill', () => {
  const s = match(0, side(0, 6, 1, 2), side(0, 0, 1, 2));
  const w = s.World;
  for (const [i, ship] of ships(s).entries()) {
    ship.Position = new Vec3(i % 2 ? 40 : -40, 8000, i < 2 ? 40 : -40);
    ship.Rotation = i < 2 ? new Quat(0, 0, 0, 1) : new Quat(0, 1, 0, 0);
    ship.Velocity = new Vec3(0, 0, 0);
    ship.Controls.Throttle = 0;
    ship.Controls.Fire = true;
  }
  w.Wingman.Systems.Faults[2] = 4;
  w.Enemies[0].Hull = 3;
  w.Enemies[0].Shield = 4;
  w.Enemies[1].Shield = 0;
  for (const ship of w.Enemies) ship.ShieldDelay = 1;
  physics(w, dt);
  for (const ship of ships(s)) {
    ship.Controls.Fire = false;
    assert.ok(ship.Systems.Heat > 0);
  }
  assert.equal(s.BlueStats.Shots, 6);
  assert.equal(s.RedStats.Shots, 4);
  for (let i = 0; i < 25; i++) physics(w, dt);
  assert.equal(w.Enemies[0].Alive, false);
  assert.ok(w.Enemies[1].Systems.Faults.some(t => t > 0));
  // The first bolt destroys the weakened ship. Both bolts from the wingman's
  // one working gun reach the second ship at 80 m.
  assert.equal(s.BlueStats.Hits, 3);
  assert.ok(Math.abs(s.BlueStats.Damage - (7 + 2 * w.Wingman.LaserDamage)) < 1e-5);
  assert.equal(w.Player.Shield, 76);
  assert.equal(w.Wingman.Shield, 76);
  assert.equal(s.RedStats.Hits, 4);
  assert.equal(s.RedStats.Damage, 48);
  reset(w, 0);
  assert.equal(w.LaserTrial, undefined);
  assert.ok(w.Enemies.every(ship => !ship.PilotProfile));
});

test('scatter beats a standard volley up close but loses its outer bolts at range even with a lock', () => {
  function volley(kit, distance, locked) {
    const s = match(0, side(0,kit));
    const shooter = s.World.Player, target = s.World.Enemies[0];
    for (const ship of [shooter, target]) {
      ship.Position = new Vec3(0,8000,ship === shooter ? distance : 0);
      ship.Rotation = new Quat(0,0,0,1);
      ship.Velocity = new Vec3(0,0,0);
      ship.Controls.Throttle = 0;
    }
    shooter.Convergence = locked ? distance : 0;
    shooter.Controls.Fire = true;
    physics(s.World,dt);
    shooter.Controls.Fire = false;
    for (let i=0; i<150 && s.World.Lasers.Count; i++) physics(s.World,dt);
    assert.equal(s.World.Lasers.Count,0);
    assert.equal(shooter.FireInterval,target.FireInterval);
    return s.BlueStats;
  }
  const normal = volley(0,125,false);
  assert.equal(normal.Hits,2);
  for (const locked of [false,true]) {
    const near = volley(6,125,locked), far = volley(6,500,locked);
    assert.equal(near.Shots,4);
    assert.equal(near.Hits,4);
    assert.equal(far.Shots,4);
    assert.equal(far.Hits,2);
    assert.ok(Math.abs(near.Damage / normal.Damage - 1.24) < 1e-5);
    assert.ok(Math.abs(far.Damage / normal.Damage - 0.62) < 1e-5);
  }
});

test('a surviving wingman keeps fighting, and the time limit ends a stalemate', () => {
  const s = match(0, side(0, 0, 1, 2));
  s.World.Player.Alive = false;
  for (let i = 0; i < 240; i++) step(s);
  assert.equal(s.Outcome, 0);
  assert.ok(s.BlueStats.Shots > 0 && s.RedStats.Shots > 0);
  s.Tick = duration / dt - 1;
  step(s);
  assert.equal(s.Outcome, 3);
});
