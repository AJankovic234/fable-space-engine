import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3, QuatModule_rotateVec3 as rotate, QuatModule_lookRotation as look } from '../../build/Engine/Math/Math3D.js';
import {
  create, step, skipOpening,
  emptyInput as idle, flagshipStrain as strain, supportHint as hint,
  BeatBowCut as bowCut,
} from '../../build/Story/Prologue/Prologue.js';

const dt = 1/120, brake = { ...idle, Brake: true };
const add = (a,b) => new Vec3(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
const sub = (a,b) => new Vec3(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const up = new Vec3(0,1,0), right = new Vec3(1,0,0);
const center = (e, part) => add(e.Position,rotate(e.Rotation,part.Mount));

function encounter(kind = 5) {
  const s = create();
  skipOpening(s);
  s.BattleTime = 145;
  step(s, brake, dt);
  const e = s.Enemies.find(o => o.Kind === kind);
  s.TargetIdx = s.Enemies.indexOf(e);
  // Isolate a stationary capital at its own post, in its actual firing orientation.
  for (const other of s.Enemies) if (other !== e) other.Alive = false;
  e.Position = e.Station;
  e.Velocity = new Vec3(0,0,0);
  e.Rotation = look(sub(s.Allies[0].Position, e.Position), up);
  return { s, e, w:s.Wraith, pod:s.Support };
}

function fly(s, seconds, input = brake) {
  for (let i=0; i<Math.round(seconds/dt); i++) step(s, input, dt);
}

function shoot({s,e,w}, part) {
  const target = center(e,part);
  const approach = part.Part === 3 ? new Vec3(0,0,210) : new Vec3(0, part.Part === 4 ? -210 : 210, 0);
  w.Position = add(target, rotate(e.Rotation, approach));
  // Aim 10 m wide to exercise the shared HUD / gun lead correction.
  w.Rotation = look(add(sub(target,w.Position), rotate(e.Rotation,new Vec3(10,0,0))), right);
  w.Velocity = new Vec3(0,0,0);
  fly(s, 0.8, {...brake, Fire:true});
  fly(s, 0.5);
  assert.equal(part.Integrity, 0, part.Label);
}

test('the hull stops a dorsal laser aimed through it at the keel generator', () => {
  const {s,e,w} = encounter();
  const generator = e.Systems[4];
  const target = center(e,generator);
  w.Position = add(target, rotate(e.Rotation, new Vec3(0,320,0)));
  w.Rotation = look(sub(target,w.Position),right);
  fly(s,1.25,{...brake, Fire:true});
  assert.ok(s.ShotsFired >= 8);
  assert.equal(generator.Integrity, generator.MaxIntegrity);
  assert.ok(e.BeamMount[1].Firing, "the dorsal gun can answer this approach");
  assert.equal(e.Hull, e.MaxHull);
});

test('disabling the Panther before sustained beam exposure saves the bow of the Bollwerk', () => {
  const pilot = encounter(), {s,e} = pilot;
  const [beam, guns] = e.Systems;
  s.FireFree = true;
  fly(s,1.3);
  assert.ok(e.MainBattery.Firing);
  const initial = strain(s);
  shoot(pilot,beam);
  assert.equal(e.MainBattery.Firing, false);
  assert.equal(e.MainBattery.Charge, 0);
  assert.ok(strain(s) < initial);
  const reduced = strain(s), hits = s.BatteryHits;
  shoot(pilot,guns);
  assert.ok(strain(s) < reduced);
  e.FireCooldown = 0;
  fly(s,7);
  assert.ok(e.FireCooldown <= 0);
  assert.equal(s.BatteryHits,hits);
  assert.equal(e.Hull,e.MaxHull);
  fly(s, 4);
  assert.equal(s.Beats & bowCut, 0, 'elapsed time alone cannot cut the bow');
  assert.equal(s.TriggeredRadio.has('prolog_16_niob_wolfram_burning'), false);
});

test('a disabled engine prevents the cruiser from returning to its post', () => {
  const pilot = encounter(), {s,e} = pilot;
  shoot(pilot, e.Systems[3]);
  const offset = add(e.Station, new Vec3(0,0,-200));
  e.Position = offset;
  fly(s,1);
  assert.deepEqual(e.Position,offset);
});

test('Niob checks the shield and turret state on impact and the shield can recover', () => {
  const pilot = encounter(), {s,e,pod} = pilot;
  const generator = e.Systems[4];
  shoot(pilot,generator);
  assert.ok(generator.Repair > 23);
  const impact = () => {
    Object.assign(pod, {InFlight:s.TargetIdx, Position:e.Position, Velocity:new Vec3(0,0,0), Life:1});
    step(s,brake,dt);
    assert.equal(pod.InFlight,-1);
  };
  impact();
  assert.equal(e.Hull, e.MaxHull - 720);
  fly(s, 1);
  assert.equal(e.BeamMount[1].Charge, 0, 'the hull blocks the point defence beam too');
  fly(s, 23);
  assert.equal(generator.Integrity, generator.MaxIntegrity);
  impact();
  assert.equal(s.HeavyKills,1);
  assert.equal(e.Alive,false);
});

for (const [kind,name,shots,relief] of [[5,'Panther',1,8],[6,'Smilodon',2,20]]) {
  test(`Wraith lasers open a real Niob attack window against ${name}`, () => {
    const pilot = encounter(kind), {s,e,w,pod} = pilot;
    for (const part of e.Systems) shoot(pilot,part);
    assert.equal(e.Hull,e.MaxHull);
    assert.equal(s.Kills,0);
    w.Position = add(e.Position,rotate(e.Rotation,new Vec3(0,300,0)));
    w.Rotation = look(sub(e.Position,w.Position),right);
    for(let i=1;i<=shots;i++) {
      fly(s,0.75);
      assert.match(hint(s), /J · Torpedo/); // Sensor loss halves the 1.4 s lock.
      step(s,{...brake,LaunchTorpedo:true},dt);
      assert.equal(pod.InFlight, s.TargetIdx);
      for(let j=0;j<16/dt && pod.InFlight>=0;j++) step(s,brake,dt);
      assert.equal(e.Hull,e.MaxHull - i*1200);
    }
    assert.equal(e.Alive,false);
    assert.equal(pod.Remaining,2-shots);
    assert.equal(s.HeavyKills,1);
    assert.equal(s.Relief,relief);
  });
}
