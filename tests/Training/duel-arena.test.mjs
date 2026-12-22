import test from 'node:test';
import assert from 'node:assert/strict';
import { createScenario, createExercise, start, step, pause, attacker } from '../../build/Game/Training/Duel.js';
import { navigate, sense } from '../../build/Game/Training/DuelArena.js';
import { update as weapons } from '../../build/Game/Training/DuelWeapons.js';
import { update as feedback, cameraOffset, shieldWave } from '../../build/Game/Training/DuelFeedback.js';
import { Turret_clearShot as clear, Inbound_launch as launch, Inbound_update as inbound,
  Missiles_tryLaunch as fire, Missiles_update as advance } from '../../build/Game/Combat/Turret.js';
import { AsteroidFieldModule_add as add } from '../../build/Engine/Physics/AsteroidField.js';
import { LaserPoolModule_spawn as bolt } from '../../build/Engine/Physics/LaserPool.js';
import { step as physics } from '../../build/Engine/Physics/Physics.js';
import { ShipModule_reset as reset } from '../../build/Engine/Physics/ShipState.js';
import { hitShipFrom as hit } from '../../build/Game/Combat/Damage.js';
import { Vec3, QuatModule_identity as identity, QuatModule_lookRotation as look } from '../../build/Engine/Math/Math3D.js';
import { CameraModule_create as camera } from '../../build/Engine/Rendering/Camera.js';

const dt = 1 / 120;
const keys = { HeldCodes: new Set(), Down: new Uint8Array(48), Pressed: new Uint8Array(48),
  StickX: 0, StickY: 0, WheelThrottle: 0, HoldStick: false };
const point = (z, x = 0) => new Vec3(x, 8000, z);
const rock = (w, z, r = 32, x = 0) => add(w.Asteroids, x, 8000, z, 0, 0, 0, r, 0, 1, 0, 0, 0, 1, 1, 1, 0);
const duel = (team = false) => createScenario(-1, 1, true, team, 3, true);
function approach() {
  const s = duel(), w = s.World;
  w.Asteroids.Count = 0;
  reset(w.Player, point(0), identity);
  reset(w.Enemies[0], point(-240), look(new Vec3(0,0,1),new Vec3(0,1,0)));
  return s;
}

test('arena is repeatable with clear opening shots, classic and exercise worlds stay empty', () => {
  const s = duel(true), w = s.World;
  assert.ok(w.Asteroids.Count > 30);
  assert.deepEqual(duel(true).World.Asteroids.Data, w.Asteroids.Data);
  for (const p of [w.Player, w.Wingman]) for (const e of w.Enemies)
    assert.ok(clear(w, p.Position, e.Position));
  assert.equal(createScenario(-1,1,true,true,6,false).World.Asteroids.Count,0);
  assert.equal(createExercise(-1,4).World.Asteroids.Count,0);
  assert.deepEqual(s.Tactics.Pilots.map(p=>p.Style),[3,5]);
});

test('both formations open outside weapons range with time to turn before the merge', () => {
  const distance = (a,b) => Math.hypot(a.Position.X-b.Position.X,a.Position.Y-b.Position.Y,a.Position.Z-b.Position.Z);
  for (const team of [false,true]) for (const belt of [false,true]) for (const style of [0,2,3,5]) {
    const s = createScenario(-1,1,true,team,style,belt), w = s.World;
    const pilots = team ? [w.Player,w.Wingman] : [w.Player];
    const nearest = () => Math.min(...w.Enemies.map(e=>distance(w.Player,e)));
    for (const p of pilots) for (const e of w.Enemies) {
      assert.ok(distance(p,e) >= 1500);
      assert.ok(Math.abs(e.Position.X-p.Position.X) > 250);
    }
    start(s);
    const firing = { ...keys, MouseFire:true };
    for (let i=0;i<360+8*120;i++) {
      step(s,firing,1,dt);
      assert.ok(nearest()>650);
      assert.equal(s.Weapons.Lock,0);
      assert.ok(s.Weapons.Launchers.every(l=>l.Lock===0 && !l.Shot.Body.Alive));
    }
    assert.ok(s.Shots>0 && s.Hits===0);
    for (const ship of [...w.Enemies,...pilots]) assert.equal(ship.Shield,ship.MaxShield);
    for (let i=0;i<3*120;i++) step(s,firing,1,dt);
    assert.ok(nearest()<650);
    assert.equal(s.Hits,0);
  }
});

test('cover breaks both locks, suppresses shooting and matching speed without ending the duel', () => {
  const s = approach(), w = s.World, rack = s.Weapons;
  start(s);
  for (let i=0;i<360;i++) step(s,keys,1,dt);
  const tick = () => weapons(rack,w,s.Brains,0,dt);
  for (let i=0;i<70;i++) tick();
  assert.ok(rack.Lock > 0.5 && rack.Launchers[0].Lock > 0);
  rock(w,-120);
  s.MatchSpeed = true;
  rack.Fire = true;
  step(s,keys,1,dt);
  assert.equal(s.Arena.Hidden[0],true);
  assert.equal(rack.Fired,0);
  assert.equal(rack.Lock,0);
  assert.equal(rack.Launchers[0].Lock,0);
  assert.equal(s.MatchSpeed,false);
  assert.equal(attacker(s),-1);
  assert.equal(w.Enemies[0].Controls.Fire,false);
  assert.equal(s.Phase.cases()[s.Phase.tag],'Flying');
  w.Asteroids.Count = 0;
  step(s,keys,1,dt);
  assert.equal(s.Arena.Hidden[0],false);
  assert.ok(rack.Lock > 0 && rack.Lock < 0.02);
});

test('an interposed asteroid intercepts both missiles and a laser, not a ship in front of it', () => {
  const s = approach(), w = s.World, shot = s.Weapons.Launchers[0].Shot;
  fire(w,s.Weapons.Rack,0);
  launch(shot,w.Enemies[0],w.Player);
  rock(w,-120);
  bolt(w.Lasers,0,8000,-1,0,0,-520,0,0,0,1,10,0);
  let result = 0, impact;
  for (let i=0;i<240;i++) {
    result ||= inbound(w,shot,dt);
    impact ||= advance(w,s.Weapons.Rack,dt)[0];
    physics(w,dt);
  }
  assert.equal(result,4);
  assert.equal(impact.HitEnemy,false);
  assert.ok(shot.Body.Position.Z < -150 && impact.Position.Z > -90);
  assert.equal(w.Player.Shield,w.Player.MaxShield);
  assert.equal(w.Enemies[0].Shield,w.Enemies[0].MaxShield);
  assert.ok(w.Asteroids.Data[15] < 32*2.6 - 9);
  w.Asteroids.Count = 0;
  rock(w,50);
  launch(shot,w.Enemies[0],w.Player);
  assert.equal(inbound(w,shot,3.0),1);
});

test('wounded scout seeks cover and navigation protects the wingman from a head-on rock', () => {
  const s = duel(true), w = s.World, e = w.Enemies[0];
  w.Asteroids.Count = 0;
  reset(e,point(-480,36),look(new Vec3(-36,0,480),new Vec3(0,1,0)));
  e.Shield = 0;
  e.Controls.Fire = true;
  rock(w,-395,40,120);
  rock(w,-34,22,-38);
  w.Wingman.Controls.Boost = true;
  navigate(s.Arena,w,s.Wing,s.Brains);
  assert.ok(s.Arena.ShelterUntil[0]>w.Time);
  assert.ok(Math.abs(e.Controls.Yaw)+Math.abs(e.Controls.Pitch)>0.1);
  assert.equal(e.Controls.Fire,false);
  assert.equal(w.Wingman.Controls.Boost,false);
  assert.ok(Math.abs(w.Wingman.Controls.Yaw)+Math.abs(w.Wingman.Controls.Pitch)>0.1);
  sense(s.Arena,w,w.Wingman);
  assert.equal(s.Arena.Hidden[0],true);
});

test('a scout searches the last observed course instead of tracking a hidden turn', () => {
  const s = approach(), w = s.World;
  w.Player.Velocity = new Vec3(20,0,0);
  navigate(s.Arena,w,s.Wing,s.Brains);
  assert.equal(s.Arena.LastSeen[0].X,15);
  rock(w,-120);
  w.Player.Position = point(0,-18);
  w.Player.Velocity = new Vec3(-30,0,0);
  navigate(s.Arena,w,s.Wing,s.Brains);
  assert.equal(s.Arena.LastSeen[0].X,15);
  w.Asteroids.Count = 0;
  navigate(s.Arena,w,s.Wing,s.Brains);
  assert.ok(s.Arena.LastSeen[0].X < -18);
});

test('shield wave starts on the hit side, travels over the ellipsoid and clears on reset', () => {
  const s = approach(), w = s.World, p = w.Player;
  hit(w,p,5,false,1,new Vec3(-520,0,0));
  const cap = () => {
    const points = [];
    shieldWave(p,new Vec3(3,1,2),(v,power)=>{
      const {X,Y,Z} = p.ObbCenter;
      assert.ok(Math.abs(Math.hypot((v.X-X)/3,v.Y-Y,(v.Z-Z)/2)-1) < 1e-6);
      assert.ok(power > 0);
      points.push(v.X-X);
    });
    return points;
  };
  assert.ok(cap().length > 8 && cap().every(x => x > 2.9));
  p.ShieldFlash = 0.3;
  assert.ok(cap().every(x => x > 0 && x < 2));
  reset(p,point(0),identity);
  assert.equal(cap().length,0);
});

test('a fast close pass fires once, music lingers, camera offset is bounded and optics are stable', () => {
  const s = approach(), w = s.World, p = w.Player, e = w.Enemies[0], f = s.Feedback;
  e.Position = point(-24,10);
  e.Velocity = new Vec3(0,0,90);
  p.Velocity = new Vec3(0,0,-80);
  const tick = () => feedback(f,w,p,s.Arena.Hidden,s.Weapons,dt);
  tick();
  assert.ok(f.Pass.Pan > 0 && f.Pass.Speed === 170 && f.CombatUntil > 4);
  const c = camera();
  assert.ok(cameraOffset(f,c).Z > 0 && cameraOffset(f,c).Z < 1);
  c.OpticsActive = true;
  assert.equal(cameraOffset(f,c).Z,0);
  tick();
  assert.equal(f.Pass,undefined);
  s.Arena.Hidden[0] = true;
  w.Time = 6;
  tick();
  assert.equal(f.Pass,undefined);
  assert.ok(f.CombatUntil < w.Time);
  start(s); pause(s);
  const lag = f.Lag;
  step(s,keys,1,dt);
  assert.equal(f.Lag,lag);
});
