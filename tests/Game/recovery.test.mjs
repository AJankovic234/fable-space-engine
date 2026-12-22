import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import {
  PilotSkills_create as create, PilotSkills_learn as learn, PilotSkills_visit as visit,
  PilotSkills_points as points, RelicArchive_position as archivePosition
} from '../../build/Game/Progression/PilotSkills.js';
import { Recovery_scan as scan } from '../../build/Game/Flight/Recovery.js';

test('every sector archive answers a manual scan at the spherical boundary and pays once', () => {
  const pilot = create();
  for (const [sector, { Outpost }] of sectors.entries()) {
    visit(pilot, sector);
    const source = archivePosition(Outpost.Position, sector);
    const scanner = new Vec3(source.X - 210, source.Y, source.Z - 280);
    const before = points(pilot);
    const outside = new Vec3(scanner.X, scanner.Y + 1, scanner.Z);
    assert.equal(scan(pilot, sector, 0, outside, source).tag, 0, 'outside the sphere');
    assert.equal(points(pilot), before);
    const hit = scan(pilot, sector, 0, scanner, source);
    assert.equal(hit.tag, 2, 'new recording');
    assert.equal(hit.fields[0], 350);
    assert.equal(points(pilot), before + 1);
    assert.equal(scan(pilot, sector, 0, source, source).tag, 1, 'already on file at zero distance');
    assert.equal(points(pilot), before + 1);
  }
  assert.equal(pilot.Relics, (1 << sectors.length) - 1);
});

test('RT-9 doubles the active scan range even directly above or behind the ship', () => {
  const pilot = create();
  const ship = new Vec3(-30, 20, 80);
  const above = new Vec3(ship.X, ship.Y + 700, ship.Z);
  assert.equal(scan(pilot, 0, 0, ship, above).tag, 0);
  assert.equal(learn(pilot, 0, 1), true);
  assert.equal(scan(pilot, 0, 0, ship, new Vec3(ship.X, ship.Y, ship.Z + 700.001)).tag, 0);
  assert.equal(scan(pilot, 0, 0, ship, above).tag, 2);
  assert.equal(scan(pilot, 0, 0, ship, new Vec3(ship.X, ship.Y, ship.Z + 700)).tag, 1);
  assert.equal(scan(pilot, 1, 0, ship, ship).tag, 0, 'unvisited sector');
  assert.equal(pilot.Relics, 1);
});

test('deep sensors research widens the archive scan sphere by its bonus', () => {
  const pilot = create();
  const ship = new Vec3(40, -15, 60);
  const at = d => new Vec3(ship.X + d, ship.Y, ship.Z);
  assert.equal(scan(pilot, 0, 150, ship, at(500.001)).tag, 0, 'beyond 350 + 150');
  assert.equal(scan(pilot, 0, 0, ship, at(500)).tag, 0, 'no research, no bonus');
  const hit = scan(pilot, 0, 150, ship, at(500));
  assert.equal(hit.tag, 2, 'new recording at the widened boundary');
  assert.equal(hit.fields[0], 500);
  assert.equal(learn(pilot, 0, 1), true);
  assert.equal(scan(pilot, 0, 150, ship, at(850)).tag, 1, 'RT-9 and deep sensors add up');
  assert.equal(scan(pilot, 0, 150, ship, at(850.001)).tag, 0);
});
