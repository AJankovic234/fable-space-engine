// Flugregeln der Herde und des Kometen in Gütsel (PlaceRules).
import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import { DriftStream_orbit as orbit, DriftStream_point as orbitPoint, DriftStream_tangent as tangent } from '../../build/Universe/Shared/SectorFields.js';
import {
  HerdRules_inside as inside, HerdRules_carry as carry, HerdRules_ColdCooling as coldCooling,
  CometRules_comet as comet, CometRules_zone as zoneOf, CometRules_dustPoint as dustPoint, CometRules_dustRadius as dustRadius,
  CometRules_ShieldCharge as shieldCharge, CometRules_DustAbrasion as dustAbrasion,
} from '../../build/Universe/Guetsel/PlaceRules.js';

const NoTail = 0, GasTail = 1, DustTail = 2;
const len = v => Math.hypot(v.X, v.Y, v.Z);
const add = (a, b, s = 1) => new Vec3(a.X + b.X * s, a.Y + b.Y * s, a.Z + b.Z * s);
const herd = orbit(0);
const zone = (sector, p) => zoneOf(sector, p).tag;

test('inside the herd the current carries the ship at orbit speed along the orbit', () => {
  for (const angle of [0, 1.3, 2.9, 4.4]) {
    const centre = orbitPoint(herd, angle);
    assert.equal(inside(herd, centre, centre), true);
    const c = carry(herd, centre, centre);
    assert.ok(Math.abs(len(c) - herd.Speed) < 1e-6, 'full orbit speed in the middle');
    const t = tangent(herd, angle);
    assert.ok((c.X * t.X + c.Y * t.Y + c.Z * t.Z) / len(c) > 0.999, 'the current flows along the orbit');
    // Zum Rand hin lässt der Strom nach, draußen trägt er nicht mehr.
    const edge = add(centre, new Vec3(0, 1, 0), herd.Tube * 0.9);
    assert.ok(len(carry(herd, centre, edge)) < herd.Speed * 0.5);
    const out = add(centre, new Vec3(0, 1, 0), herd.Tube + 5);
    assert.equal(inside(herd, centre, out), false);
    assert.equal(len(carry(herd, centre, out)), 0);
  }
  assert.ok(coldCooling > 0 && coldCooling <= 1);
});

test('the big comet of Gütsel has a gas tail and a curved dust tail that are told apart', () => {
  const found = comet(0);
  assert.ok(found, 'Gütsel has its comet');
  const [core, dir, length] = found;
  assert.ok(length > 1000);
  // Auf der geraden Achse weit hinten: Gas. Die Staubbahn biegt dort längst zur Seite.
  const gas = add(core, dir, length * 0.8);
  assert.equal(zone(0, gas), GasTail);
  const dust = dustPoint(core, dir, length, 0.85);
  assert.equal(zone(0, dust), DustTail);
  // Weit vor dem Kern und quer daneben ist kein Schweif.
  assert.equal(zone(0, add(core, dir, -600)), NoTail);
  assert.equal(zone(0, sectors[0].Outpost.Position), NoTail);
  // Andere Sektoren haben keinen großen Kometen mit Regeln.
  for (let s = 1; s < sectors.length; s++) assert.equal(zone(s, core), NoTail);
  assert.ok(shieldCharge > 0 && dustAbrasion > 0 && dustAbrasion < shieldCharge);
});

test('both tails are long enough to fly through for several seconds', () => {
  const [core, dir, length] = comet(0);
  let gas = 0, dustSamples = 0;
  for (let s = 0; s <= length * 1.2; s += 20) if (zone(0, add(core, dir, s)) === GasTail) gas += 20;
  for (let t = 0; t <= 1; t += 0.02) if (zone(0, dustPoint(core, dir, length, t)) === DustTail) dustSamples++;
  assert.ok(gas >= 600, `gas tail only ${gas} m along its axis`);
  assert.ok(dustSamples >= 45, 'the whole dust curve counts as dust tail');
});
