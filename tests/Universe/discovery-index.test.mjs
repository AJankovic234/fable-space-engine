// Lebenszyklus für Ortsverzeichnis und Sektorlage in Gütsel (Discovery): Orte aus F7 beginnen
// als Gerücht mit Bake, neue Einsätze als unklares Signal.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import { sites } from '../../build/Game/Exploration/SectorPoi.js';
import { SectorOps_plan as plan } from '../../build/Game/Missions/SectorOps.js';
import {
  Discovery_forIndex as forIndex, Discovery_extent as extent, Discovery_stage as stage, Discovery_update as update,
  Discovery_restore as restore, Discovery_saved as saved, Discovery_know as know, Discovery_name as nameOf,
  Discovery_signalNamed as signalNamed, Discovery_signalProgress as signalProgress, Discovery_updateSignal as updateSignal,
  Discovery_signalSense as signalSense, Discovery_isNamed as isNamed,
} from '../../build/Game/Exploration/Discovery.js';

const Unknown = 0, Noticed = 1, Named = 2, Examined = 3;
const ExaminedEvent = 2;
const sub = (a, b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const len = v => Math.hypot(v.X, v.Y, v.Z);
const unit = v => { const l = len(v) || 1; return new Vec3(v.X / l, v.Y / l, v.Z / l); };
const towards = (from, to) => unit(sub(to, from));
const offset = (p, d, m) => new Vec3(p.X + d.X * m, p.Y + d.Y * m, p.Z + d.Z * m);
const port = sectors[0].Outpost.Position;
const away = new Vec3(0, 1, 0);

test('original rumour sites keep the discovery life cycle and public jobs have no duplicate entry', () => {
  for (const site of sites) {
    const place = forIndex(site.Id);
    if (site.Id < 20 && (site.Sector <= 4 || site.Sector === 9)) {
      assert.ok(place, site.Name);
      const [centre] = extent(place, undefined);
      assert.ok(len(sub(centre, site.Position)) < 1e-6);
      assert.equal(nameOf(place), site.Name);
      assert.equal(place.Fee, 0, 'the task pays, not the survey');
    } else assert.equal(place, undefined);
  }
});

test('an index site is noticed by its beacon, named on approach and examined on arrival', () => {
  restore([]);
  const site = sites.find(s => s.Sector === 0);
  const place = forIndex(site.Id);
  assert.equal(stage(place), Unknown);
  const dir = towards(site.Position, port);
  update(0, offset(site.Position, dir, place.LureRange - 100), away, undefined, 0.1);
  assert.equal(stage(place), Noticed);
  update(0, offset(site.Position, dir, place.NameRange - 10), away, undefined, 0.1);
  assert.equal(stage(place), Named);
  const examined = Array.from(update(0, offset(site.Position, dir, 100), away, undefined, 0.1))
    .filter(e => e.tag === ExaminedEvent && e.fields[0].Key === place.Key);
  assert.equal(examined.length, 1);
  assert.equal(stage(place), Examined);
});

test('a site an older save already knew is named, and knowing never lowers a stage', () => {
  restore([]);
  const place = forIndex(sites.find(s => s.Sector === 0).Id);
  know(place);
  assert.equal(stage(place), Named);
  restore([`${place.Key}:3`]);
  know(place);
  assert.equal(stage(place), Examined);
  assert.equal(isNamed(place), true);
});

test('a new sector op in Gütsel is an unclear signal until it is peiled or close', () => {
  restore([]);
  const player = port;
  const op = plan(0, sectors[0].DangerLevel, 7, player);
  assert.equal(signalNamed(op), false);
  assert.match(signalSense(op), /Rot|Bernstein|Weißes/);
  // Nase daneben: keine Peilung.
  for (let i = 0; i < 40; i++) assert.equal(updateSignal(op, player, towards(op.Position, player), 0.1), false);
  assert.equal(signalProgress(op), 0);
  // Nase drauf: nach 2,5 s ist der Einsatz klar.
  const aim = towards(player, op.Position);
  let named = -1;
  for (let i = 0; i < 40 && named < 0; i++) if (updateSignal(op, player, aim, 0.1)) named = i;
  assert.ok(named >= 23 && named <= 25, `named after ${named} frames`);
  assert.equal(signalNamed(op), true);
  assert.equal(updateSignal(op, player, aim, 0.1), false, 'only once');
  // Bleibt beim Laden klar.
  const save = saved();
  restore(save);
  assert.equal(signalNamed(op), true);
});

test('flying close names a signal without peiling, and other sectors keep the old markers', () => {
  restore([]);
  const op = plan(0, sectors[0].DangerLevel, 12, port);
  const near = offset(op.Position, towards(op.Position, port), 850);
  assert.equal(updateSignal(op, near, away, 0.1), true);
  const elsewhere = plan(5, sectors[5].DangerLevel, 5, sectors[5].Outpost.Position);
  assert.equal(signalNamed(elsewhere), true);
  assert.equal(updateSignal(elsewhere, sectors[3].Outpost.Position, away, 0.1), false);
});
