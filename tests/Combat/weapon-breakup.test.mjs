import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';
import { ShipCatalog_create as fleet } from '../../build/Ships/ShipCatalog.js';
import { Mission_applyLoadout as equip } from '../../build/Game/Missions/Mission.js';
import { EnemyProfiles_configure as configure } from '../../build/Game/Combat/EnemyProfiles.js';
import { WorldModule_create as create } from '../../build/Engine/Physics/SimulationWorld.js';
import { ShipModule_reset as reset } from '../../build/Engine/Physics/ShipState.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { LaserPoolModule_kill as removeBolt } from '../../build/Engine/Physics/LaserPool.js';
import { hitShipFrom as hit } from '../../build/Game/Combat/Damage.js';
import {
  GpuParticles_attach as attach, GpuParticles_detach as detach, GpuParticles_createCpu as particles,
} from '../../build/Engine/Rendering/GpuParticles.js';
import { start, push } from '../../build/Ships/Equipment/ShipBreakup.js';
import { LightsModule_create as lights } from '../../build/Engine/Rendering/WebGLRenderer.js';

const dt = 1 / 120, zero = new Vec3(0, 0, 0), direction = new Vec3(0, 0, -1);
const laser = 1, focus = 4, repeater = 5, plasma = 6, scatter = 7, cryo = 8, rail = 9, overdrive = 16;

function encounter() {
  const w = create(1), enemy = w.Enemies[0];
  reset(w.Player, zero, identity);
  configure(enemy, 2, 1);
  reset(enemy, new Vec3(0, 0, -80), identity);
  enemy.Hull = 1;
  enemy.Shield = 0;
  enemy.ShieldDelay = 5;
  return w;
}

test('a lethal bolt keeps its launch kit through pool compaction and a refit', () => {
  for (const [kit, effect] of [[0, laser], [2, focus], [4, repeater], [5, plasma], [6, scatter],
                              [10, cryo], [11, rail], [0, overdrive]]) {
    const w = encounter(), f = fleet(), p = w.Player;
    f.Kit = kit;
    equip(p, [0,0,0], w.Pilot, f);
    if (effect === overdrive) p.Overdrive = 0.02;
    p.Controls.Fire = true;
    step(w, dt);
    p.Controls.Fire = false;
    const pool = w.Lasers;
    assert.ok(pool.Count >= 2 && pool.ShotEffect.slice(0, pool.Count).every(v => v === effect));
    pool.ShotEffect[0] = 0;
    removeBolt(pool, 0);
    assert.equal(pool.ShotEffect[0], effect);
    f.Kit = kit === 0 ? 5 : 0;
    equip(p, [0,0,0], w.Pilot, f);
    for (let i = 0; i < 50 && w.Enemies[0].Alive; i++) step(w, dt);
    assert.deepEqual(w.Breakups.map(b => b.Cause), [effect], 'kit ' + kit);
  }
});

test('cold fragments and hot plasma keep separate colours through delayed detonations', () => {
  const gpu = particles(128, 128);
  attach(gpu);
  try {
    for (const cause of [plasma, cryo]) {
      const w = encounter();
      hit(w, w.Enemies[0], 10, false, cause, direction);
      const before = gpu.Spawned;
      for (let i = 0; i < 75; i++) step(w, dt);
      assert.ok(gpu.Spawned > before + gpu.Capacity, 'secondary particles wrapped the GPU ring');
      const cold = cause === cryo;
      for (let i = 0; i < gpu.Count; i++) {
        const o = 24 * i;
        assert.equal(gpu.Data[o+14] > gpu.Data[o+12], cold);
        assert.equal(gpu.Data[o+18] > gpu.Data[o+16], cold);
      }
      const pool = w.Particles;
      const glows = Array.from({length:pool.Count}, (_,i) => i).filter(i => pool.Kind[i] === 0);
      assert.ok(glows.length > 0);
      for (const i of glows) assert.equal(pool.Data[i*15+11] > pool.Data[i*15+9], cold);
    }
  } finally { detach(); }
});

test('all weapon effects render from a fixed snapshot and repeated kills use different break patterns', () => {
  const make = (time, cause) => start([], time, zero, zero, identity, 6, 1, cause, direction);
  const variants = new Set(Array.from({length:20}, (_,i) => make(i, laser).Variant));
  assert.equal(variants.size, 3);
  assert.deepEqual(make(7, laser), make(7, laser));
  const batch = () => ({Count:0, Capacity:256, Data:new Float32Array(20 * 256)});
  const images = new Set();
  for (let cause = 0; cause <= 19; cause++) {
    const burst = make(2, cause);
    const signature = [];
    for (const age of [0, 0.26, 0.55, 1.3]) {
      const batches = [batch(), batch(), batch(), batch()];
      push([burst], 2 + age, identity, ...batches, lights());
      for (const b of batches) {
        assert.ok(b.Count < b.Capacity && b.Data.every(Number.isFinite));
        signature.push(b.Count, ...b.Data.slice(16, 19));
      }
    }
    images.add(signature.join(','));
  }
  assert.equal(images.size, 20);
});
