import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, DT, vec } from '../combat-sim.mjs';
import { AI_update as fleet, AI_raid as raid, AI_avoidShips as avoid } from '../../build/Game/Combat/AI.js';
import { step as physics } from '../../build/Engine/Physics/Physics.js';
import { TradeSystem_createCargo as cargo } from '../../build/Game/Economy/TradeSystem.js';
import { create as lab, step as labStep } from '../../build/Game/Training/CombatLab.js';
import { create as tactics, update as maneuver } from '../../build/Game/Training/DuelTactics.js';
import { createEscort, create as wing, update as flyWing } from '../../build/Game/Combat/Wingman.js';
import { Vec3, QuatModule_lookRotation as look } from '../../build/Engine/Math/Math3D.js';

const drone = 0, scout = 1, gunship = 2, bomber = 3, commander = 4, blocker = 5;
const along = z => new Vec3(0, 0, z);

function approach(role, { pirate = false, range = 40, speed = 0, shield = 0, hull = 1 } = {}) {
  const sim = createSim({ passive: true, aether: !pirate });
  const { world, brains } = sim, player = world.Player, hold = cargo();
  const ship = spawn(sim, 0, role, along(-range));
  ship.Velocity = along(ship.CruiseSpeed);
  ship.Hull *= hull;
  brains[0].ThinkTimer = 0;
  player.Shield = shield;
  player.ShieldDelay = 20;
  player.Velocity = along(-speed);
  player.Controls.Throttle = speed / player.CruiseSpeed;
  const think = () => pirate ? raid(world, brains, hold, DT) : fleet(world, brains, DT);
  function fly() {
    let avoided = false;
    for (let i = 0; i < 4 / DT; i++) {
      world.Events.length = 0;
      think();
      avoided ||= brains[0].AvoidingShip;
      physics(world, DT);
      if (world.Events.some(e => e.cases()[e.tag] === 'CollisionImpact')) return 'impact';
    }
    return avoided ? 'avoided' : 'clear';
  }
  return { world, brains, ship, think, fly };
}

test('only heavy pirates can commit to an impact, and only if the expected damage is sustainable', () => {
  for (const role of [drone, scout, gunship, bomber, commander, blocker]) {
    assert.equal(approach(role).fly(), 'avoided', 'AETHER role ' + role);
    const run = approach(role, { pirate: true });
    if (role === gunship || role === bomber) {
      const before = run.ship.Shield;
      assert.equal(run.fly(), 'impact');
      assert.ok(run.ship.Shield < before && run.world.Player.Hull < run.world.Player.MaxHull);
      assert.equal(approach(role, { pirate: true, shield: 40 }).fly(), 'avoided');
      assert.equal(approach(role, { pirate: true, hull: 0.51 }).fly(), 'avoided');
    } else assert.equal(run.fly(), 'avoided', 'pirate role ' + role);
  }
});

test('incoming pilots turn before contact on a fast reciprocal course, including a risky pirate run', () => {
  for (const role of [scout, gunship, bomber, commander]) {
    assert.equal(approach(role, { range: 230, speed: 60 }).fly(), 'avoided');
  }
  assert.equal(approach(gunship, { pirate: true, range: 230, speed: 60 }).fly(), 'avoided');
});

test('the duel attack style cannot override avoidance, and a receding ship releases it', () => {
  const { world, brains, ship, think } = approach(scout);
  think();
  assert.equal(brains[0].AvoidingShip, true);
  brains[0].ThinkTimer = 0;
  maneuver(tactics(2, brains.length), world, brains, undefined, DT);
  assert.equal(ship.Controls.Brake, true);
  assert.equal(ship.Controls.Boost, false);
  assert.equal(ship.Controls.Fire, false);
  assert.ok(Math.abs(ship.Controls.Pitch) > 0.9);
  ship.Velocity = along(-ship.CruiseSpeed);
  brains[0].ThinkTimer = 0;
  think();
  assert.equal(brains[0].AvoidingShip, false);
  assert.equal(ship.Controls.Brake, false);
});

test('a pirate still avoids a crossing escort and a wingman brakes for its own leader', () => {
  const { world, brains, think } = approach(gunship, { pirate: true });
  const mate = world.Wingman = createEscort(world.Player);
  mate.Position = new Vec3(-30, 0, -17);
  mate.Velocity = new Vec3(30, 0, 0);
  think();
  assert.equal(brains[0].AvoidingShip, true);
  world.Enemies[0].Alive = false;
  mate.Position = along(32);
  mate.Velocity = along(-50);
  flyWing(world, wing(mate, 'Test'), -1, DT);
  assert.equal(mate.Controls.Brake, true);
  assert.ok(Math.abs(mate.Controls.Pitch) > 0.9);
});

test('lab partners on an exact head-on course pass on opposite sides while targeting enemies elsewhere', () => {
  const side = { Hull: 0, Kit: 0, Skill: 1, Count: 2, Style: 1 };
  const s = lab({ Blue: side, Red: side, Seed: 6 });
  const [a, b] = s.Blue.map(p => p.Ship);
  for (const [ship, sign] of [[a, 1], [b, -1]]) {
    ship.Position = new Vec3(0, 8000, sign * 48);
    ship.Rotation = look(along(-sign), new Vec3(0, 1, 0));
    ship.Velocity = along(-sign * 60);
  }
  labStep(s);
  assert.ok(a.Controls.Pitch * b.Controls.Pitch < -0.9);
  for (let i = 0; i < 1.5 / DT; i++) {
    labStep(s);
    assert.ok(vec.len(vec.sub(a.Position, b.Position)) > a.Radius + b.Radius);
  }
  assert.ok(a.Position.Z < b.Position.Z);
});

test('only the trailing cutter brakes when boosted partners cross, on either team', () => {
  const side = { Hull:0, Kit:0, Skill:1, Count:2, Style:0 };
  for (const team of ['Blue','Red']) {
    const s = lab({ Blue:side, Red:side, Seed:2698 });
    const [a,b] = s[team].map(p => p.Ship);
    a.Position = new Vec3(-20,8000,0);
    b.Position = new Vec3(20,8000,-3);
    a.Velocity = new Vec3(50,0,-100);
    b.Velocity = new Vec3(-50,0,-100);
    for (const ship of [a,b]) {
      ship.Rotation = look(ship.Velocity,new Vec3(0,1,0));
      ship.Controls.Boost = true;
      avoid(s.World,ship);
    }
    assert.ok(a.Controls.Brake && !a.Controls.Boost);
    assert.ok(!b.Controls.Brake && b.Controls.Boost);
  }
});

test('a Wraith approaching a long transport brakes inside the clearance margin even at low closing speed', () => {
  const side = Hull => ({ Hull, Kit:0, Count:1, Skill:1, Style:0 });
  const s = lab({ Blue:side(-1), Red:side(5), Seed:2602 });
  const a = s.Blue[0].Ship, b = s.Red[0].Ship;
  a.Position = along(a.Radius + b.Radius + 4);
  b.Position = along(0);
  a.Rotation = b.Rotation = look(along(-1),new Vec3(0,1,0));
  a.Velocity = along(-41);
  b.Velocity = along(-36);
  a.Controls.Fire = a.Controls.Boost = true;
  avoid(s.World, a);
  assert.ok(a.Controls.Brake && !a.Controls.Fire && !a.Controls.Boost);
  b.Velocity = along(-46);
  a.Controls.Brake = false;
  a.Controls.Fire = true;
  avoid(s.World, a);
  assert.ok(!a.Controls.Brake && a.Controls.Fire);
});

test('mixed squadrons pass without damaging the large hulls on the former collision courses', () => {
  const side = Hull => ({ Hull, Kit:0, Count:2, Skill:1, Style:0 });
  for (const [blue, red, Seed] of [[0,4,2604], [3,4,2605], [5,-1,2610], [5,-1,2611]]) {
    const s = lab({ Blue:side(blue), Red:side(red), Seed });
    while (!s.Outcome) {
      labStep(s);
      assert.ok(!s.World.Events.some(e => e.cases()[e.tag] === 'CollisionImpact'), 'seed '+Seed);
    }
  }
});

test('the opening passes that previously collided stay separated on both mirrored starts', () => {
  const side = { Hull:0, Kit:0, Skill:1, Count:2, Style:0 };
  for (const Seed of [2698,2699]) {
    const s = lab({ Blue:side, Red:side, Seed });
    const pair = Seed === 2698 ? s.Blue : s.Red;
    for (let i = 0; i < 5 / DT; i++) {
      labStep(s);
      const [a,b] = pair.map(p => p.Ship);
      assert.ok(vec.len(vec.sub(a.Position,b.Position)) > a.Radius + b.Radius);
    }
  }
});

test('only the faster boosted pilot brakes for an imminent impact, leaving a clear flyby alone', () => {
  const side = { Hull:0, Kit:0, Skill:1, Count:1, Style:0 };
  for (const offset of [0,10]) {
    const s = lab({ Blue:side, Red:side, Seed:57490 });
    const a = s.Blue[0].Ship, b = s.Red[0].Ship;
    a.Position = new Vec3(0,8000,40);
    b.Position = new Vec3(offset,8000,-40);
    a.Velocity = along(-130);
    b.Velocity = along(90);
    for (const ship of [a,b]) {
      ship.Controls.Boost = true;
      avoid(s.World,ship);
    }
    assert.equal(a.Controls.Brake,offset===0);
    assert.equal(a.Controls.Boost,offset!==0);
    assert.equal(b.Controls.Brake,false);
  }
});

test('late turns at boost speed clear the opposing ships in solo and mirrored team flights', () => {
  for (const Seed of [57490,57492,57493]) {
    const solo = Seed === 57490;
    const Blue = {Hull:solo?0:1,Kit:0,Skill:1,Count:solo?1:2,Style:0};
    const Red = solo ? {...Blue,Kit:4,Skill:0} : Blue;
    const s = lab({ Blue,Red,Seed });
    while (!s.Outcome) {
      labStep(s);
      assert.ok(!s.World.Events.some(e => e.cases()[e.tag] === 'CollisionImpact'));
    }
  }
});
