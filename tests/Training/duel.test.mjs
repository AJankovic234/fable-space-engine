import test from 'node:test';
import assert from 'node:assert/strict';
import { create, createMatch, createScenario, createExercise, activePilot, attacker, remaining, result, start, pause, resume, capture, step } from '../../build/Game/Training/Duel.js';
import { AI_opponent as opponent } from '../../build/Game/Combat/AI.js';
import { Missiles_setProfile as setProfile } from '../../build/Game/Combat/Turret.js';
import { PlayerMeshes_hulls as hulls } from '../../build/Ships/Models/PlayerMeshes.js';
import { Input_endFrame as endFrame } from '../../build/Engine/Input/Input.js';
import { Vec3, QuatModule_lookRotation as look, QuatModule_forward as forward, QuatModule_right as right, QuatModule_up as up } from '../../build/Engine/Math/Math3D.js';
import { Ballistics_interceptTime as intercept } from '../../build/Engine/Physics/Collisions.js';
import { hitShip as hit } from '../../build/Game/Combat/Damage.js';
import { LaserPoolModule_spawn as bolt } from '../../build/Engine/Physics/LaserPool.js';

const dt = 1 / 120;
const input = () => ({
  HeldCodes: new Set(), ShieldOrders: [], Down: new Uint8Array(45), Pressed: new Uint8Array(45),
  StickX: 0, StickY: 0, WheelThrottle: 0, HoldStick: false,
});
const phase = s => s.Phase.cases()[s.Phase.tag];
const frame = (s, keys, ticks = 2) => {
  capture(s, keys);
  for (let j = 0; j < ticks; j++) step(s, keys, 1, dt);
  endFrame(keys);
};
function launch(hull = -1, skill = 1, experimental = true) {
  const s = create(hull, skill, experimental);
  start(s);
  frame(s, input(), 360);
  assert.equal(phase(s), 'Flying');
  return s;
}

test('countdown, pause and rematch never advance another session or change the initial pass', () => {
  const s = create(-1, 1, true), keys = input();
  const before = s.World.Enemies[0].Position;
  start(s);
  frame(s, keys, 120);
  pause(s);
  frame(s, keys, 480);
  assert.equal(s.World.Time, 0);
  assert.ok(Math.abs(s.CountdownLeft - 2) < 1e-8);
  resume(s);
  frame(s, keys, 240);
  assert.equal(phase(s), 'Flying');
  assert.deepEqual(s.World.Enemies[0].Position, before);
  frame(s, keys, 600);
  pause(s);
  const position = s.World.Player.Position;
  frame(s, keys, 120);
  assert.deepEqual(s.World.Player.Position, position);
  const retry = launch();
  assert.notEqual(s.World, retry.World);
  assert.deepEqual(retry.World.Enemies[0].Position, before);
  frame(retry, keys, 600);
  assert.deepEqual(retry.World.Enemies[0].Position, s.World.Enemies[0].Position);
  assert.deepEqual(retry.World.Player.Position, position);
});

test('target speed, maneuvering jets, drift, manual override and boost lock work during a duel', () => {
  const s = launch(), keys = input(), p = s.World.Player;
  keys.Pressed[35] = 1; // L
  frame(s, keys, 1);
  assert.equal(s.MatchSpeed, true);
  assert.ok(Math.abs(p.Controls.Throttle - 42 / p.CruiseSpeed) < 1e-8);
  keys.HeldCodes.add('ArrowLeft');
  keys.Pressed[31] = 1;
  keys.Down[25] = 1; // V
  frame(s, keys, 12);
  assert.ok(s.MatchSpeed && s.Drift && p.Velocity.X < -1);
  keys.HeldCodes.clear();
  keys.Down[25] = 0;
  keys.WheelThrottle = 0.1;
  frame(s, keys);
  assert.ok(!s.MatchSpeed && !s.Drift);
  keys.Pressed[17] = 1; // 2
  frame(s, keys);
  assert.equal(p.Controls.Throttle, 0.33);
  keys.Down[6] = 1; // Shift
  frame(s, keys, 430);
  assert.ok(s.BoostLocked && !p.Controls.Boost && p.Boost === 0);
  keys.Down[6] = 0;
  frame(s, keys, 340);
  assert.ok(!s.BoostLocked && s.BoostReserve >= 0.3);
});

test('scout skill changes tactics, not equipment, and a passive pilot can lose', () => {
  const rounds = [0, 1, 2].map(skill => launch(-1, skill));
  assert.deepEqual(rounds.map(s => s.Brains[0].Skill), [0.08, 0.5, 0.97]);
  for (const other of rounds.slice(1)) assert.deepEqual(other.World.Enemies[0], rounds[0].World.Enemies[0]);
  const s = rounds[2], keys = input();
  frame(s, keys, 120 * 70);
  assert.equal(phase(s), 'Debrief');
  assert.ok(!s.World.Player.Alive && s.World.Enemies[0].Alive && s.FinishTime > 5);
  assert.equal(s.FinishDelay, 0);
  const time = s.World.Time;
  frame(s, keys, 600);
  assert.equal(s.World.Time, time);
});

// A pilot who leads the moving scout with the same relative velocity used by the HUD.
const dot = (a,b) => a.X*b.X + a.Y*b.Y + a.Z*b.Z;
const delta = (a,b) => ({ X:a.X-b.X, Y:a.Y-b.Y, Z:a.Z-b.Z });
function chase(s, keys) {
  const p = s.World.Player, e = s.World.Enemies[s.Target];
  const d = delta(e.Position,p.Position), v = delta(e.Velocity,p.Velocity);
  const t = Math.max(0,intercept(d.X,d.Y,d.Z,v.X,v.Y,v.Z,520));
  const lead = { X:d.X+t*v.X, Y:d.Y+t*v.Y, Z:d.Z+t*v.Z };
  const f = dot(lead,forward(p.Rotation)), x = dot(lead,right(p.Rotation)), y = dot(lead,up(p.Rotation));
  const steering = (offset,rate) => Math.max(-1,Math.min(1,Math.atan2(offset,f)*6+rate*0.65));
  keys.StickX = steering(x,p.YawRate);
  keys.StickY = steering(-y,p.PitchRate);
  keys.MouseFire = f > 0 && f < 450 && Math.hypot(x,y) < 5;
  if (!s.MatchSpeed) p.Controls.Throttle = f > 220 ? 0.75 : 0.33;
  frame(s,keys);
}

test('opening engagement leaves room for counterplay against a precise laser pilot', t => {
  let early = 0, missiles = 0, wins = 0;
  for (const hull of [0,2,-1]) for (const skill of [1,2]) for (let style=1;style<=6;style++) {
    const s=createScenario(hull,skill,true,false,style,false), keys=input();
    const p=s.World.Player,e=s.World.Enemies[0];
    start(s);
    frame(s,keys,360);
    let close=false, passed=false, stalled=0;
    for(let i=0;i<60*60 && phase(s)==='Flying';i++){
      const d=delta(e.Position,p.Position);
      close ||= dot(d,d)<450**2;
      // The Sperber and strategist once circled each other at 39 m indefinitely.
      stalled = dot(d,d)<80**2 && !p.Controls.Fire && !e.Controls.Fire ? stalled+1 : 0;
      assert.ok(stalled<60*15,`prolonged circle, hull ${hull} skill ${skill} style ${style}`);
      passed ||= close && dot(d,delta(e.Velocity,p.Velocity))>0;
      chase(s,keys);
    }
    if(!e.Alive && !passed)early++;
    if(!e.Alive && p.Alive)wins++;
    if(s.Weapons.Launchers[0].ReadyAt>0)missiles++;
  }
  t.diagnostic(`36 engagements, ${early} kills before first pass, ${missiles} with hostile missiles, ${wins} wins`);
  // At least a quarter of these approaches must get beyond the first pass.
  assert.ok(early<=27 && missiles>2);
});

test('all three hulls can win the same one-on-one engagement with ordinary laser fire', () => {
  for (const hull of [0,2,-1]) {
    const s = launch(hull), keys = input();
    for (let i=0; i<60*90 && phase(s)==='Flying'; i++) chase(s,keys);
    assert.ok(s.World.Player.Alive && !s.World.Enemies[0].Alive, `hull ${hull}, hits ${s.Hits}, time ${s.World.Time}`);
    assert.equal(phase(s),'Debrief');
    assert.ok(s.Shots > 0 && s.Hits > 0 && s.FinishTime > 0);
  }
});

function pair() {
  const s = createMatch(-1,1,true,true);
  start(s);
  frame(s,input(),360);
  return s;
}

function issue(s, key) {
  const keys = input();
  keys.Pressed[key] = 1;
  frame(s,keys);
}

function exercise(lesson, hull = -1) {
  const s = createExercise(hull, lesson);
  start(s);
  frame(s,input(),360);
  assert.equal(phase(s),'Flying');
  assert.equal(s.Exercise.Index,0);
  return s;
}

test('maneuvers require actual turns at 33% throttle and in drift on all three hulls', () => {
  for (const hull of [-1,0,2]) {
    const s = exercise(0,hull), keys = input();
    assert.equal(s.Target,-1);
    keys.Down[6] = 1;
    frame(s,keys,72);
    assert.equal(s.Exercise.Index,1);
    keys.Down[6] = 0;
    issue(s,17); // 2
    frame(s,keys,120);
    assert.equal(s.Exercise.Index,1);
    keys.Down[0] = 1; // W
    frame(s,keys,180);
    assert.equal(s.Exercise.Index,2);
    keys.Down[0] = 0;
    keys.HeldCodes.add('ArrowUp');
    frame(s,keys,72);
    keys.HeldCodes.clear();
    keys.Down[25] = 1; // V
    frame(s,keys,120);
    assert.equal(s.Exercise.Index,3);
    keys.Down[0] = 1;
    frame(s,keys,180);
    assert.equal(phase(s),'Debrief');
    assert.equal(s.Exercise.Index,4);
    assert.equal(s.FinishDelay,0);
  }
});

test('gunnery requires matching speed then landing three real hits on a moving, passive target', () => {
  for (const hull of [-1,0,2]) {
    const s = exercise(1,hull), keys = input(), target = s.World.Enemies[0];
    frame(s,keys,240);
    assert.ok(Math.abs(target.Velocity.X) > 1 && !target.Controls.Fire);
    assert.equal(s.Exercise.Index,0);
    issue(s,35); // L
    assert.equal(s.Exercise.Index,1);
    for (let i=0; i<60*30 && phase(s)==='Flying'; i++) chase(s,keys);
    assert.equal(phase(s),'Debrief');
    assert.ok(s.MatchSpeed && s.Hits >= 3 && s.Shots > 0);
    assert.equal(target.Shield,target.MaxShield);
    assert.equal(target.Hull,target.MaxHull);
  }
});

test('wing exercise ignores wrong orders, pauses, survives the team deadline and ends on recall', () => {
  const s = exercise(2);
  s.World.Time = 180;
  issue(s,22); // attack before switching
  assert.equal(s.Exercise.Index,0);
  issue(s,15); // T
  assert.equal(s.Exercise.Index,1);
  issue(s,34); // intercept too early
  assert.equal(s.Exercise.Index,1);
  pause(s);
  issue(s,22);
  assert.equal(s.Exercise.Index,1);
  resume(s);
  for (const [i,key] of [22,34,39,38].entries()) {
    issue(s,key);
    assert.equal(s.Exercise.Index,i+2);
  }
  assert.equal(phase(s),'Debrief');
  assert.equal(s.Wing.Target,-1);
  assert.equal(exercise(2).Target,0);
});

test('exercise damage protection is local to the training world', () => {
  const training = exercise(2).World;
  for (const ship of [training.Player,training.Wingman,...training.Enemies]) {
    hit(training,ship,1000,false);
    assert.ok(ship.Alive && ship.Hull === ship.MaxHull && ship.Shield === ship.MaxShield && ship.HitFlash > 0);
  }
  const free = pair().World;
  hit(free,free.Player,1000,false);
  assert.equal(free.Player.Alive,false);
});

function flyUntil(s, condition, seconds = 5) {
  const keys = input();
  for (let k=0; k<120*seconds && !condition(); k++) frame(s,keys,1);
  assert.ok(condition(), 'condition not reached in ' + seconds + ' seconds');
}

// Restflugzeit wie in der Warnanzeige: Abstand durch Annäherung.
function eta(s, shot) {
  const p = s.World.Player, m = shot.Body;
  const d = delta(m.Position,p.Position);
  const distance = Math.hypot(d.X,d.Y,d.Z);
  const closing = -(d.X*(m.Velocity.X-p.Velocity.X) + d.Y*(m.Velocity.Y-p.Velocity.Y) + d.Z*(m.Velocity.Z-p.Velocity.Z)) / distance;
  return closing > 1 ? distance/closing : Infinity;
}

function lineUp(s) {
  const p = s.World.Player;
  const d = delta(s.World.Enemies[0].Position,p.Position);
  p.Rotation = look(new Vec3(d.X,d.Y,d.Z),new Vec3(0,1,0));
}

test('all fighters have distinct launcher positions and switching seekers restarts acquisition', () => {
  for (let hull = -1; hull < hulls.length; hull++) {
    const mounts = create(hull, 0, false).Weapons.Rack.Mounts;
    // Der Khar-Vulkath trägt seine Sporentorpedos in vier Hülsen, alle anderen haben zwei Werfer.
    assert.equal(mounts.length, hull === 6 ? 4 : 2);
    assert.equal(new Set(mounts.map(({X,Y,Z}) => `${X} ${Y} ${Z}`)).size, mounts.length);
  }
  const s = pair(), w = s.Weapons;
  lineUp(s);
  flyUntil(s, () => w.Lock > 0.45, 15);
  setProfile(w.Rack, { ...w.Rack.Profile, Id: 'slow', LockSeconds: 2 });
  frame(s, input(), 1);
  assert.equal(w.Lock, dt / 2);
  setProfile(w.Rack, { ...w.Rack.Profile, Id: 'short', Range: 1 });
  frame(s, input(), 1);
  assert.equal(w.Lock, 0);
});

test('J needs one uninterrupted second on a valid target and consumes a single round', () => {
  const s = pair(), w = s.Weapons;
  lineUp(s);
  issue(s,26);
  assert.equal(w.Rack.Ammo,4); // outside 440m
  flyUntil(s,()=>w.Lock > 0.45,15);
  issue(s,26);
  assert.equal(w.Fired,0);
  issue(s,15); // new target invalidates the first lock
  assert.ok(w.Lock < 0.02);
  issue(s,15);
  flyUntil(s,()=>w.Lock === 1);
  assert.deepEqual(w.Cues.map(c=>c.cases()[c.tag]),['Locked']);
  const keys = input();
  keys.Pressed[26] = 1;
  frame(s,keys,12);
  assert.equal(w.Fired,1);
  assert.equal(w.Rack.Ammo,3);
  assert.equal(w.Rack.Missiles.filter(m=>m.Alive).length,1);
  issue(s,15);
  assert.equal(w.Rack.Missiles.find(m=>m.Alive).Target,0);
  const fresh = pair().Weapons;
  assert.equal(fresh.Rack.Ammo,4);
  assert.ok(fresh.Rack.Missiles.every(m=>!m.Alive));
});

test('a live missile freezes on pause, 1 deflects it once and flares recharge', () => {
  const s = launch(), w = s.Weapons, launcher = w.Launchers[0];
  // Isolate the diverted warhead from the laser burst during the crossing.
  s.World.Enemies[0].FireCooldown = 30;
  flyUntil(s,()=>launcher.Lock > 0,15);
  issue(s,20); // yellow is too early
  assert.equal(w.Flares,3);
  flyUntil(s,()=>launcher.Shot.Body.Alive);
  assert.ok(w.Cues.some(c=>c.cases()[c.tag]==='Warning'));
  const position = launcher.Shot.Body.Position;
  pause(s);
  issue(s,20);
  frame(s,input(),360);
  assert.equal(launcher.Shot.Body.Position,position);
  assert.equal(launcher.Shot.Diverted,false);
  resume(s);
  flyUntil(s,()=>eta(s,launcher.Shot) <= 0.6);
  issue(s,20);
  issue(s,20);
  assert.equal(w.Notice,'WERFER LÄDT');
  assert.equal(w.Flares,2);
  assert.equal(launcher.Shot.Diverted,true);
  flyUntil(s,()=>w.Deflected === 1);
  assert.equal(s.World.Player.Shield,s.World.Player.MaxShield);
  flyUntil(s,()=>w.Flares === 3,9);
});

test('a flare thrown far out burns out, the warning returns and the dispenser needs its cycle', () => {
  const s = launch(), w = s.Weapons, launcher = w.Launchers[0], shot = launcher.Shot;
  s.World.Enemies[0].FireCooldown = 30;
  flyUntil(s,()=>shot.Body.Alive,15);
  flyUntil(s,()=>eta(s,shot) <= 1.9);
  assert.ok(eta(s,shot) > 1.5);
  issue(s,20);
  assert.equal(shot.Diverted,true);
  assert.equal(w.Flares,2);
  w.Cues.length = 0;
  flyUntil(s,()=>!shot.Diverted,1);
  assert.equal(shot.Body.Alive,true);
  assert.equal(w.Notice,'FACKEL VERBRANNT · RAKETE ERFASST DICH WIEDER');
  assert.ok(w.Cues.some(c=>c.cases()[c.tag]==='Warning'));
  if (s.World.Time < w.FlareReadyAt) {
    issue(s,20);
    assert.equal(w.Notice,'WERFER LÄDT');
    assert.equal(w.Flares,2);
  }
});

test('the missile drill requires a hit and real diversion, repeats after a missed warning and leaves older lessons quiet', () => {
  for (const hull of [-1,0,2]) {
    const s = exercise(4,hull), w = s.Weapons, shot = w.Launchers[0].Shot;
    frame(s,input(),150);
    assert.equal(s.Exercise.Index,0);
    assert.equal(w.Lock,0);
    const turn = input();
    turn.Down[5] = 1; // D
    for (let i=0; i<120 && w.Lock===0; i++) frame(s,turn,1);
    assert.ok(w.Lock > 0);
    frame(s,input(),118);
    assert.equal(s.Exercise.Index,0);
    frame(s,input(),1);
    assert.equal(s.Exercise.Index,1);
    issue(s,26);
    assert.equal(s.Exercise.Index,1);
    flyUntil(s,()=>w.Hits===1);
    assert.equal(s.Exercise.Index,2);
    flyUntil(s,()=>shot.Body.Alive);
    flyUntil(s,()=>!shot.Body.Alive);
    assert.equal(s.World.Player.Shield,s.World.Player.MaxShield);
    assert.equal(phase(s),'Flying');
    flyUntil(s,()=>shot.Body.Alive);
    flyUntil(s,()=>eta(s,shot) <= 0.6);
    issue(s,20);
    flyUntil(s,()=>phase(s)==='Debrief');
    assert.equal(w.Deflected,1);
    assert.equal(s.Exercise.Index,3);
  }
  for (let n=0;n<4;n++) {
    const s = exercise(n);
    frame(s,input(),360);
    issue(s,26);
    assert.equal(s.Weapons.Lock,0);
    assert.equal(s.Weapons.Fired,0);
    assert.ok(s.Weapons.Launchers.every(l=>!l.Shot.Body.Alive));
  }
});

function strikeScout(s, index, team, damage) {
  const { X, Y, Z } = s.World.Enemies[index].Position;
  assert.ok(bolt(s.World.Lasers, X,Y,Z+24, 0,0,-48/dt, 0,0,0, 1,damage,team));
  frame(s,input(),1);
}

test('the shield-breaking pilot draws the second scout, which relinquishes cover after five flying seconds', () => {
  const s = pair(), w = s.World;
  strikeScout(s,0,2,45);
  assert.equal(w.Counterattack,undefined);
  strikeScout(s,0,0,5);
  assert.equal(s.Brains[0].Maneuver,4); // Withdrawal
  assert.equal(w.Enemies[0].Controls.Fire,false);
  assert.equal(opponent(w,1),w.Player);
  assert.equal(attacker(s),1);
  issue(s,35); // L
  issue(s,21); // B
  assert.equal(s.Target,1);
  assert.equal(s.MatchSpeed,false);
  issue(s,22); // F2
  assert.equal(s.Wing.Target,1);
  const until = w.Counterattack.Until;
  strikeScout(s,0,2,5);
  assert.equal(w.Counterattack.Until,until);
  pause(s);
  frame(s,input(),650);
  assert.equal(opponent(w,1),w.Player);
  resume(s);
  frame(s,input(),601);
  assert.equal(w.Counterattack,undefined);
  assert.equal(opponent(w,1),w.Wingman);
});

test('scouts can counter Falke 2 and a pilot loss immediately ends the cover assignment', () => {
  const s = pair(), w = s.World;
  strikeScout(s,1,2,50);
  assert.equal(opponent(w,0),w.Wingman);
  assert.equal(attacker(s),-1);
  issue(s,21);
  assert.equal(s.Target,0);
  w.Wingman.Alive = false;
  frame(s,input(),1);
  assert.equal(w.Counterattack,undefined);
  assert.equal(opponent(w,0),w.Player);
  const solo = launch();
  strikeScout(solo,0,0,50);
  assert.equal(solo.World.Counterattack,undefined);
});

test('counter drill distinguishes B from nearest and cycle and requires the pilot to face the pursuer', () => {
  for (const hull of [-1,0,2]) {
    const s = exercise(3,hull), keys = input();
    assert.equal(s.Target,0);
    issue(s,15); // T
    assert.equal(s.Target,1);
    assert.equal(s.Exercise.Index,0);
    issue(s,40); // N
    assert.equal(s.Target,0);
    issue(s,21);
    assert.equal(s.Target,1);
    assert.equal(s.Exercise.Index,1);
    issue(s,34); // F3 sends the wingman after the wrong scout
    assert.equal(s.Exercise.Index,1);
    issue(s,22);
    frame(s,keys,1200);
    assert.equal(s.Exercise.Index,2);
    assert.equal(s.Wing.Target,1);
    assert.ok(s.World.Enemies.every(e => e.Alive && !e.Controls.Fire));
    keys.Down[25] = 1; // V
    for(let i=0; i<60*15 && phase(s)==='Flying'; i++) chase(s,keys);
    assert.equal(phase(s),'Debrief');
    assert.equal(s.Exercise.Index,3);
  }
});

test('paired combat splits the approach, locks an order to a target, covers and recalls the wing', () => {
  const s = pair(), w = s.World, mate = s.Wing.Ship;
  assert.equal(remaining(s),2);
  assert.equal(w.Wingman,mate);
  assert.equal(opponent(w,0),w.Player);
  assert.equal(opponent(w,1),mate);
  assert.equal(s.Wing.Order,3);
  issue(s,35); // L
  assert.ok(s.MatchSpeed);
  issue(s,22); // F2
  assert.equal(s.Wing.Target,0);
  issue(s,15); // T
  assert.equal(s.Target,1);
  assert.ok(!s.MatchSpeed);
  assert.equal(s.Wing.Target,0);
  issue(s,22);
  assert.equal(s.Wing.Target,1);
  issue(s,34); // F3
  assert.equal(s.Wing.Target,0);
  issue(s,39); // F1
  assert.equal(s.Wing.Order,0);
  assert.match(s.Wing.Reply,/Heck/);
  frame(s,input(),240);
  assert.equal(s.Wing.Target,-1); // stays in formation while the scouts are still distant
  flyUntil(s,()=>s.Wing.Target>=0,14);
  assert.equal(s.Wing.Target,0);
  issue(s,38); // F4
  assert.equal(s.Wing.Target,-1);
  assert.equal(mate.Controls.Fire,false);
  const before = mate.Position;
  pause(s);
  issue(s,22);
  assert.deepEqual(mate.Position,before);
  assert.equal(s.Wing.Order,3);
  resume(s);
  frame(s,input(),300);
  const deltaP = delta(mate.Position,w.Player.Position);
  assert.ok(deltaP.X < 0 && deltaP.Z > 0 && Math.hypot(deltaP.X,deltaP.Y,deltaP.Z) < 100);
});

test('after a loss the survivors retarget and both teams can finish the round', () => {
  const s = pair(), w = s.World;
  w.Enemies[0].Alive = false;
  frame(s,input());
  assert.equal(s.Target,1);
  assert.equal(phase(s),'Flying');
  assert.equal(opponent(w,1),w.Player);
  w.Player.Alive = false;
  frame(s,input());
  assert.equal(activePilot(s), w.Wingman);
  assert.equal(opponent(w,1),w.Wingman);
  assert.equal(s.Wing.Target,1);
  w.Enemies[1].Alive = false;
  frame(s,input());
  assert.equal(phase(s),'Debrief');
  assert.equal(result(s),1);
  const loss = pair();
  loss.Wing.Ship.Alive = false;
  issue(loss,22);
  assert.equal(loss.Wing.Order,3);
  assert.equal(opponent(loss.World,1),loss.World.Player);
  loss.World.Player.Alive = false;
  frame(loss,input());
  assert.equal(phase(loss),'Debrief');
  assert.equal(result(loss),-1);
});

test('the team clock stops at three minutes and counts survivors before hull percentage', () => {
  const s = pair();
  s.World.Time = 180-dt;
  frame(s,input(),1);
  assert.equal(phase(s),'Debrief');
  assert.equal(result(s),0);
  s.World.Wingman.Hull = 10;
  assert.equal(result(s),-1);
  s.World.Enemies[0].Alive = false;
  assert.equal(result(s),1);
  const solo = launch();
  solo.World.Time = 180;
  frame(solo,input());
  assert.equal(phase(solo),'Flying');
  assert.equal(solo.Wing,undefined);
  assert.equal(solo.World.Wingman,undefined);
});

test('Falke 2 contributes real hits while the pilot pursues both targets with the flight controls', () => {
  const s = pair(), keys = input();
  issue(s,34);
  for(let i=0; i<60*90 && phase(s)==='Flying' && s.World.Player.Alive; i++) chase(s,keys);
  assert.equal(remaining(s),0);
  assert.equal(phase(s),'Debrief');
  assert.ok(s.World.WingmanHits>0 && s.Hits>0 && s.Hits<=2*s.Shots);
  assert.equal(result(s),1);
});
