import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3, QuatModule_identity as neutral, QuatModule_fromAxisAngle as axis,
  QuatModule_rotateVec3 as rotate } from '../../build/Engine/Math/Math3D.js';
import { bounds, orientation, fit, bearing, aspect } from '../../build/UI/Hud/TargetMonitor.js';
import { monitorBox, rect, around } from '../../build/UI/Hud/HudLayout.js';
import { AetherWingMeshes_margay as margay, AetherWingMeshes_ocelot as ocelot,
  AetherWingMeshes_caracal as caracal } from '../../build/Ships/Models/AetherWingMeshes.js';
import { serval, gepard, panther, smilodon } from '../../build/Ships/Models/AetherFleetMeshes.js';
import { create, skipOpening as skip, incomingFire as incoming } from '../../build/Story/Prologue/Prologue.js';

const yaw = angle => axis(new Vec3(0, 1, 0), angle);

test('all seven AETHER hulls fit the monitor through a head-on pass, turn and roll', () => {
  for (const createMesh of [margay, ocelot, caracal, serval, gepard, panther, smilodon]) {
    const mesh = createMesh();
    const { Half: h } = bounds(mesh);
    for (const pose of [neutral, yaw(Math.PI), yaw(Math.PI/2), axis(new Vec3(0,0,1), 0.8)]) {
      const q = orientation(neutral, pose);
      const k = fit(h, q, 198, 105);
      let size = 0;
      for (const x of [-h.X,h.X]) for (const y of [-h.Y,h.Y]) for (const z of [-h.Z,h.Z]) {
        const p = rotate(q, new Vec3(x,y,z));
        size = Math.max(size, Math.abs(p.X*k.X), Math.abs(p.Y*k.Y));
        assert.ok(Math.abs(p.Z*k.Z) < 1);
      }
      assert.ok(size > 0.85 && size < 1);
    }
  }
});

test('attacker bearing follows pilot rotation while the aspect follows the selected ship', () => {
  const ahead = new Vec3(0,0,-100);
  assert.equal(aspect(neutral, ahead), 'HECK');
  assert.equal(aspect(yaw(Math.PI), ahead), 'BUG');
  assert.equal(aspect(yaw(Math.PI/2), ahead), 'QUER');
  assert.equal(bearing(neutral, ahead), 'VORN');
  assert.equal(bearing(yaw(Math.PI), ahead), 'HECK');
  assert.equal(bearing(yaw(Math.PI/2), ahead), 'RECHTS');
  assert.equal(bearing(neutral, new Vec3(1,-5,2)), 'UNTEN');
});

test('the 3D panel yields to the sight or weapons panel on tight displays', () => {
  const center = around(640, 360, 68);
  assert.equal(monitorBox(1280,720,center,[]).H, 240);
  assert.equal(monitorBox(1280,720,around(1130,233,38),[]).H, 104);
  assert.equal(monitorBox(720,405,around(360,200,38),[rect(472,231,236,164)]).H, 104);
});

test('only the earliest live enemy shot on an intercept course gives a time and bearing', () => {
  const s = create();
  skip(s);
  const w = s.Wraith;
  w.Position = new Vec3(0,0,0);
  w.Velocity = new Vec3(0,0,-50);
  const bolt = { Team:2, Damage:12, Alive:true, Position:new Vec3(0,0,-108.5), Velocity:new Vec3(0,0,50), Life:2 };
  s.Bolts.push({ ...bolt, Team:1 }, { ...bolt, Alive:false }, { ...bolt, Life:0.9 },
    { ...bolt, Velocity:new Vec3(0,0,-110) }, { ...bolt, Position:new Vec3(9,0,-108.5) });
  assert.deepEqual(incoming(s), [Infinity,'']);
  s.Bolts.push(bolt);
  assert.deepEqual(incoming(s), [1,'VORN']);
  const fromRear = { ...bolt, Position:new Vec3(0,0,58.5), Velocity:new Vec3(0,0,-150) };
  s.Bolts.push(fromRear);
  assert.deepEqual(incoming(s), [0.5,'HECK']);
  fromRear.Alive = false;
  assert.deepEqual(incoming(s), [1,'VORN']);
  s.VeilUntil = 1;
  assert.deepEqual(incoming(s), [Infinity,'']);
  s.VeilUntil = 0;
  w.Velocity = new Vec3(-50,0,-50);
  assert.deepEqual(incoming(s), [Infinity,'']);
});
