import test from 'node:test';
import assert from 'node:assert/strict';
import { createScenario } from '../../build/Game/Training/Duel.js';
import { create, aimRack } from '../../build/Game/Training/DuelWeapons.js';
import { Missiles_create as createRack } from '../../build/Game/Combat/Turret.js';
import { Vec3, QuatModule_lookRotation as look } from '../../build/Engine/Math/Math3D.js';

const dt = 1 / 120;
const cue = c => c.cases()[c.tag];

// Kampagnenfall: Aufschaltung im Squadron-Zustand, Start aus dem Bordmagazin.
function setup(offset) {
  const s = createScenario(-1, 1, true, false, 0, false);
  const world = s.World, p = world.Player, e = world.Enemies[0];
  p.Velocity = new Vec3(0, 0, 0);
  e.Velocity = new Vec3(0, 0, 0);
  e.Position = new Vec3(p.Position.X + offset.X, p.Position.Y + offset.Y, p.Position.Z + offset.Z);
  e.Rotation = look(new Vec3(0, 0, 1), new Vec3(0, 1, 0));
  return { world, weapons: create(1), rack: createRack() };
}
const aim = ({ world, weapons, rack }, ticks, fire = false) => {
  for (let i = 0; i < ticks; i++) {
    weapons.Cues.length = 0;
    if (fire && i === ticks - 1) weapons.Fire = true;
    aimRack(weapons, rack, world, 0, dt);
  }
};

test('the campaign rack needs the same uninterrupted lock before J launches', () => {
  const c = setup(new Vec3(0, 0, -300));
  const ammo = c.rack.Ammo;
  aim(c, 30, true);
  assert.deepEqual(c.weapons.Cues.map(cue), ['Denied']);
  assert.equal(c.weapons.Notice, 'ZIEL IM VISIER HALTEN');
  assert.equal(c.rack.Ammo, ammo);
  aim(c, 120 - 30);
  assert.equal(c.weapons.Lock, 1);
  assert.deepEqual(c.weapons.Cues.map(cue), ['Locked']);
  aim(c, 1, true);
  assert.deepEqual(c.weapons.Cues.map(cue), ['Fired']);
  assert.equal(c.rack.Ammo, ammo - 1);
  assert.equal(c.rack.Missiles.filter(m => m.Alive).length, 1);
  assert.equal(c.weapons.Rack.Missiles.filter(m => m.Alive).length, 0);
  assert.equal(c.weapons.Lock, 0);
});

test('a target outside the seeker cone or out of range never locks', () => {
  const side = setup(new Vec3(150, 0, -150));
  aim(side, 240);
  assert.equal(side.weapons.Lock, 0);
  const far = setup(new Vec3(0, 0, -900));
  aim(far, 240, true);
  assert.equal(far.weapons.Lock, 0);
  assert.equal(far.weapons.Notice, 'AUSSER REICHWEITE');
});

test('the reserve from salvage still fires once the magazine is empty', () => {
  const c = setup(new Vec3(0, 0, -300));
  c.rack.Ammo = 0;
  c.rack.Reserve = 2;
  aim(c, 121, true);
  assert.deepEqual(c.weapons.Cues.map(cue), ['Fired']);
  assert.equal(c.rack.Reserve, 1);
});
