// Totfeld »Stummer Hund« (DeadField): Entladungen mit Vorwarnung, Funkstille, Ladungsknoten.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { AsteroidFieldModule_create as createField } from '../../build/Engine/Physics/AsteroidField.js';
import { SectorFields_generate as generate } from '../../build/Universe/Shared/SectorFields.js';
import { Rng_$ctor_Z524259A4 as Rng } from '../../build/Engine/Rendering/ProceduralMeshes.js';
import {
  DeadField_centre as centre, DeadField_giants as giants, DeadField_active as active, DeadField_charging as charging,
  DeadField_hits as hits, DeadField_midpoint as midpoint, DeadField_silent as silent, DeadField_WarnTime as warnTime,
  DeadField_SilenceRadius as silenceRadius, DeadField_NodeChance as nodeChance, DeadField_strike as strike,
} from '../../build/Universe/Guetsel/DeadField.js';

const field = () => { const f = createField(1024); generate(f, new Rng(7), 0); return f; };
const rocks = giants(field());
const list = l => Array.from(l);

test('the Totfeld has giants to arc between, all close to its centre', () => {
  assert.ok(rocks.length >= 4, `only ${rocks.length} giants`);
  for (const [p, r] of rocks) {
    assert.ok(r >= 40);
    assert.ok(Math.hypot(p.X - centre.X, p.Y - centre.Y, p.Z - centre.Z) < 1400);
  }
});

test('every strike glows as a warning for the full warning time before it lands', () => {
  let strikes = 0;
  for (let t = 100; t < 400; t += 0.05) {
    for (const s of list(active(rocks, t))) {
      if (Math.abs(t - s.Start) > 0.026) continue;
      strikes++;
      // Kurz vor dem Einschlag lädt genau dieser Blitz auf.
      for (const before of [warnTime - 0.05, warnTime * 0.5, 0.05]) {
        const charge = list(charging(rocks, s.Start - before)).find(([c]) => c.Seed === s.Seed);
        assert.ok(charge, `strike ${s.Seed} not charging ${before}s before`);
        assert.ok(Math.abs(charge[1] - (1 - before / warnTime)) < 1e-6);
      }
      assert.ok(!list(charging(rocks, s.Start - warnTime - 0.05)).some(([c]) => c.Seed === s.Seed), 'no warning earlier than the warning time');
    }
  }
  assert.ok(strikes > 60, `only ${strikes} strikes in five minutes`);
});

test('a strike hits what stands in its path and nothing beside it', () => {
  let s;
  for (let t = 0; !s; t += 0.05) s = list(active(rocks, t))[0];
  const mid = midpoint(s);
  assert.ok(hits(s, mid));
  const dir = new Vec3(s.B.X - s.A.X, s.B.Y - s.A.Y, s.B.Z - s.A.Z);
  const len = Math.hypot(dir.X, dir.Y, dir.Z);
  // Senkrecht zur Bahn: 200 m daneben ist sicher.
  const side = Math.abs(dir.Y / len) > 0.9 ? new Vec3(1, 0, 0) : new Vec3(dir.Z / len, 0, -dir.X / len);
  const sideLen = Math.hypot(side.X, side.Y, side.Z);
  const away = new Vec3(mid.X + side.X / sideLen * 200, mid.Y + side.Y / sideLen * 200, mid.Z + side.Z / sideLen * 200);
  assert.ok(!hits(s, away));
});

test('strikes are a pure function of time: the same slot always gives the same arc', () => {
  for (let slot = 10; slot < 40; slot++) {
    const a = strike(rocks, 0, slot), b = strike(rocks, 0, slot);
    assert.deepEqual(a && [a.A, a.B, a.Start, a.Node], b && [b.A, b.B, b.Start, b.Node]);
  }
  let nodes = 0, total = 0;
  for (let slot = 0; slot < 2000; slot++) for (const ch of [0, 1]) {
    const s = strike(rocks, ch, slot);
    if (s) { total++; if (s.Node) nodes++; }
  }
  assert.ok(Math.abs(nodes / total - nodeChance) < 0.05, `node share ${nodes / total}`);
});

test('radio silence holds in the middle of the field and only in Gütsel', () => {
  assert.equal(silent(0, centre), true);
  assert.equal(silent(0, new Vec3(centre.X + silenceRadius - 10, centre.Y, centre.Z)), true);
  assert.equal(silent(0, new Vec3(centre.X + silenceRadius + 10, centre.Y, centre.Z)), false);
  assert.equal(silent(1, centre), false);
});
