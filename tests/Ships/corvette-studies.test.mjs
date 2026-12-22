import test from 'node:test';
import assert from 'node:assert/strict';
import { studies } from '../../build/Ships/Studies/CorvetteStudies.js';
import { ShipCatalog_hulls as catalog } from '../../build/Ships/ShipCatalog.js';

test('corvettes are priced designs outside the live shipyard', () => {
  assert.deepEqual(studies.map(s => [
    s.Model.Code, s.Model.Name, s.Credits, s.LengthMeters, s.Turrets.length, s.FixedGuns.length
  ]), [
    ['CRV-01', 'Sulaco-Typ',      420000,  80, 3, 0],
    ['CRV-04', 'Watchdog',        780000,  85, 4, 0],
    ['CRV-08', 'Nightstalker',   1350000,  90, 0, 2],
    ['CRV-X1', 'Aegis-Phoenix', 2200000, 105, 0, 2]
  ]);
  for (const { Model, Armor, Armament } of studies) {
    assert.ok(Armor && Armament);
    assert.ok(!catalog.some(hull => hull.Name.includes(Model.Name) || hull.Name.includes(Model.Code)));
  }
});

for (const { Model, LengthMeters, Turrets, FixedGuns } of studies) {
  test(Model.Name + ' has a centred, metre-scale hull with mounted weapons and drives', () => {
    const { Vertices: v, Indices: ids } = Model.Mesh();
    assert.ok(ids.length > 0 && ids.length <= 65535 && ids.length % 3 === 0);
    assert.equal(v.length, ids.length * 10);
    assert.ok(ids.every((n, i) => n === i));
    assert.ok(v.every(Number.isFinite));
    let bow = Infinity, stern = -Infinity;
    for (let i = 0; i < v.length; i += 10) {
      assert.ok(Math.abs(Math.hypot(v[i+3], v[i+4], v[i+5]) - 1) < .001);
      bow = Math.min(bow, v[i+2]);
      stern = Math.max(stern, v[i+2]);
    }
    assert.equal(bow, -LengthMeters / 2);
    assert.equal(stern, LengthMeters / 2);

    function near(x, y, z, radius, lit = false) {
      for (let i = 0; i < v.length; i += 10) {
        if (lit && v[i+9] <= 0) continue;
        if (Math.hypot(v[i]-x, v[i+1]-y, v[i+2]-z) < radius) return true;
      }
      return false;
    }
    assert.ok(Model.Jets.length >= 2);
    for (const [p, r] of Model.Jets) {
      assert.equal(p.Z, stern);
      assert.ok(r > 0 && near(p.X, p.Y, p.Z, r * .5, true), 'unlit nozzle');
    }
    for (const p of Turrets) {
      for (const side of [-1, 1]) {
        assert.ok(near(p.X + side * .718, p.Y + 1.63, p.Z - 7.51, .21), 'missing twin barrel');
      }
    }
    for (const p of FixedGuns) {
      assert.ok(near(p.X, p.Y, p.Z, .85, true), 'missing emitter');
    }
  });
}
