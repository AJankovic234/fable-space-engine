import test from 'node:test';
import assert from 'node:assert/strict';
import { shelter } from '../../build/Game/Combat/CombatCover.js';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { WorldModule_create as createWorld } from '../../build/Engine/Physics/SimulationWorld.js';
import { AsteroidFieldModule_add as add } from '../../build/Engine/Physics/AsteroidField.js';
import { BeamCombat_clear as clear } from '../../build/Game/Combat/HeavyWeapons.js';
import { Collision_segmentSphere as hit } from '../../build/Engine/Physics/Collisions.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';

const point = (x, z) => new Vec3(x, 8000, z);
const rock = (w, p, r) => add(w.Asteroids, p.X, p.Y, p.Z, 0, 0, 0, r, 0, 1, 0, 0, 0, 1, 1, 1, 0);
const threat = point(0, -300);

function setup(start) {
  const w = createWorld(1), ship = w.Enemies[0];
  ship.Position = start;
  ship.Radius = 4;
  return { w, ship };
}

test('a side approach clears the rock and puts the entire ship in its shadow', () => {
  const a = point(130, -110), { w, ship } = setup(a);
  rock(w, point(0, 0), 40);
  assert.ok(clear(w, threat, a));
  assert.ok(!clear(w, a, point(0, 65)), 'heading for the shadow axis would hit the rock');
  const b = shelter(w, ship, threat, 270);
  assert.ok(b && b.Z > 40 + ship.Radius && b.X > 0);
  assert.equal(hit(a.X, a.Y, a.Z, b.X, b.Y, b.Z, 0, 8000, 0, 40 + ship.Radius), -1);
  for (const dx of [-ship.Radius, 0, ship.Radius])
    assert.ok(!clear(w, threat, point(b.X + dx, b.Z)));
  assert.deepEqual(shelter(w, ship, threat, 270), b);
});

test('the approach accounts for hull width, including small fragments', () => {
  const a = point(0, 200), { w, ship } = setup(a);
  rock(w, point(0, 0), 40);
  const b = shelter(w, ship, threat, 270);
  assert.ok(b);
  rock(w, point(15, 130), 12);
  assert.ok(clear(w, a, b), 'the centreline still passes the fragment');
  assert.equal(shelter(w, ship, threat, 270), undefined);
});

test('only nearby intact cover on a reachable side qualifies', () => {
  const { w, ship } = setup(point(0, 200));
  rock(w, point(0, 0), 20);
  assert.equal(shelter(w, ship, threat, 270), undefined);
  w.Asteroids.Count = 0;
  rock(w, point(0, 0), 40);
  assert.equal(shelter(w, ship, threat, 80), undefined);
  assert.equal(shelter(w, ship, point(0, 300), 300), undefined);
  assert.ok(shelter(w, ship, threat, 270));
  w.Asteroids.Count = 0;
  assert.equal(shelter(w, ship, threat, 270), undefined);
});

test('a route through a mining depot ore bin is rejected', () => {
  const index = sectors.findIndex(({ Outpost: p }) => p.Kind.cases()[p.Kind.tag] === 'MiningDepot');
  const port = sectors[index].Outpost.Position;
  const at = z => new Vec3(port.X + 65, port.Y + 19, port.Z + z);
  const { w, ship } = setup(at(0));
  w.SectorIndex = index;
  rock(w, at(-280), 40);
  assert.ok(!clear(w, ship.Position, at(-215)));
  assert.equal(shelter(w, ship, at(-650), 270), undefined);
});
