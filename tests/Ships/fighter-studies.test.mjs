import test from 'node:test';
import assert from 'node:assert/strict';
import { studies, comparison } from '../../build/Ships/Studies/FighterStudies.js';
import { studies as heavy } from '../../build/Ships/Studies/HeavyFighterStudies.js';
import { ShipHardpoints_turretGunLeft as left, ShipHardpoints_turretGunRight as right } from '../../build/Engine/Rendering/ProceduralMeshes.js';

test('eight independent visual studies can be compared with the Sperber', () => {
  assert.equal(studies.length, 8);
  assert.equal(new Set(studies.map(s => s.Code)).size, 8);
  assert.equal(new Set(studies.map(s => s.Mesh)).size, 8);
  assert.equal(comparison.Name, 'Sperber');
});

test('heavy designs follow the concept sheet and use separate codes and meshes', () => {
  assert.deepEqual(heavy.map(({Model,Credits}) => [Model.Code,Model.Name,Credits]), [
    ['SC-21','Anvil',35000], ['SF-32','Rhino',65000], ['H-14','Mastodon',95000],
    ['HF-40','Titan',135000], ['HB-06','Behemoth',190000], ['HR-08','Black-Dragon',270000],
    ['HK-12','Storm-Forge',380000], ['HX-01','Leviathan',520000]
  ]);
  const all = [...studies, ...heavy.map(h => h.Model)];
  assert.equal(new Set(all.map(s => s.Code)).size, all.length);
  assert.equal(new Set(all.map(s => s.Mesh)).size, all.length);
});

test('heavy fighters have at most two twin turrets and stealth hulls have none', () => {
  assert.deepEqual(heavy.filter(h => h.Stealth).map(h => h.Model.Code), ['HR-08']);
  assert.deepEqual(heavy.map(h => h.Turrets.length), [0,1,0,1,2,0,0,0]);
  for (const {Model,Stealth,Turrets} of heavy) {
    assert.ok(Turrets.length <= (Stealth ? 0 : 2));
    if (!Turrets.length) continue;
    const v = Model.Mesh().Vertices;
    for (const {Deck,Scale,Ventral} of Turrets) {
      const d = Ventral ? -1 : 1;
      assert.ok(d * Deck.Y > 0 && Scale > 0);
      for (const gun of [left,right]) {
        const x=Deck.X+Scale*gun.X, y=Deck.Y+d*Scale*(gun.Y+0.46), z=Deck.Z+d*Scale*gun.Z;
        assert.ok(v.some((_,i) => i%10 === 0 && Math.hypot(v[i]-x,v[i+1]-y,v[i+2]-z)<Scale*0.14),
          Model.Name+' missing muzzle at '+[x,y,z]);
      }
    }
  }
});

for (const study of [...studies, ...heavy.map(h => h.Model)]) {
  test(study.Name + ' has finite mesh data, normals and visible drives', () => {
    const {Vertices:v, Indices:ids} = study.Mesh();
    assert.ok(ids.length > 0 && ids.length <= 65535 && ids.length % 3 === 0);
    assert.equal(v.length, ids.length * 10);
    assert.ok(ids.every((n,i) => n === i));
    assert.ok(v.every(Number.isFinite));
    const materials = new Set();
    for (let i=0; i<v.length; i+=10) {
      assert.ok(Math.abs(Math.hypot(v[i+3], v[i+4], v[i+5])-1) < 0.001, 'normal at ' + i/10);
      materials.add(Math.floor(-v[i+9]));
    }
    assert.ok(materials.has(2) && materials.has(-1), 'glass and emissive surfaces');
    assert.ok(study.Jets.length > 0);
    for (const [p,r] of study.Jets) {
      assert.ok(r > 0 && [p.X,p.Y,p.Z,r].every(Number.isFinite));
      assert.ok(v.some((_,i) => i%10 === 0 && v[i+9] > 0 &&
        Math.hypot(v[i]-p.X, v[i+1]-p.Y, v[i+2]-p.Z) < r*1.6));
    }
  });
}
