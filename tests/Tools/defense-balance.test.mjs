import test from 'node:test';
import assert from 'node:assert/strict';
import { WorldModule_create as world } from '../../build/Engine/Physics/SimulationWorld.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { ship as hit } from '../../build/Game/Combat/Damage.js';
import { ShipCatalog_hulls as fleet, ShipCatalog_startFleet as start } from '../../build/Ships/ShipCatalog.js';
import { Research_applyLoadout as fit, Research_siphonPoints as siphon } from '../../build/Game/Progression/Research.js';
import { Turret_interval as turretPace } from '../../build/Game/Combat/Turret.js';
import { Mission_applyUpgrade as upgrade, Mission_configureBomber as bomber } from '../../build/Game/Missions/Mission.js';
import { defense, measure, stages, targets, volley } from '../../tools/defense-balance.mjs';
import { studies as light } from '../../build/Ships/Studies/FighterStudies.js';
import { studies as heavy } from '../../build/Ships/Studies/HeavyFighterStudies.js';
import { studies as freighter } from '../../build/Ships/Studies/FreighterStudies.js';
import { studies as corvette } from '../../build/Ships/Studies/CorvetteStudies.js';

const health = s => [s.Hull, s.Shield, s.MaxHull, s.MaxShield];

test('a 5.5 second break rewards each generator independently of modules and research', () => {
  const rates = [14,16,12,20,18,15];
  for (const [i, rate] of rates.entries()) for (const stage of [stages[0], stages.at(-1)]) {
    const w = world(1), ship = w.Player;
    fit(stage.research, ship, Array(3).fill(stage.modules), w.Pilot, start(i, 'DAAone'));
    ship.Alive = true;
    hit(w, ship, ship.MaxShield);
    for (let t = 0; t < 420; t++) step(w,1/120);
    assert.equal(ship.Shield,0);
    for (let t = 0; t < 240; t++) step(w,1/120);
    assert.ok(Math.abs(ship.Shield - 2*rate) < rate/120 + 1e-8, fleet[i].Name);
    assert.equal(w.Enemies[0].ShieldRate,14);
  }
});

test('shield priority scales the installed generator and a loan bomber uses its own rate', () => {
  const w = world(1), ship = w.Player;
  const selection = start(3,'');
  selection.Kit = 3;
  fit(stages[0].research, ship, [0,0,0], w.Pilot, selection);
  ship.Alive = ship.Systems.Enabled = true;
  ship.Systems.Power = 3;
  hit(w,ship,ship.MaxShield);
  assert.equal(ship.ShieldDelay,2);
  for (let t = 0; t < 360; t++) step(w,1/120);
  assert.ok(Math.abs(ship.Shield - 30) < 0.26);
  bomber(ship);
  assert.equal(ship.ShieldRate,14);
});

test('all seven hulls keep their own protection at launch and across researched refits', () => {
  const expected = [[100,100],[170,90],[65,85],[90,120],[180,180],[260,120],[fleet[6].BaseHull,fleet[6].BaseShield]];
  const { Player: ship, Pilot: pilot } = world(1);
  for (const [i, [h,s]] of expected.entries()) {
    const selection = start(i, 'DAAone');
    fit(stages[0].research, ship, [0,0,0], pilot, selection);
    assert.deepEqual(health(ship), [h,s,h,s]);
    const battery = i === 4 || i === 5;
    assert.equal(turretPace(ship), battery ? .36 : .72);
    fit(stages.at(-1).research, ship, [3,3,3], pilot, selection);
    // Drei Stufen Rumpf und Verbundpanzer geben 90 % der Schutzsumme, Schildmodul und Spulen 75 %.
    const hull = h + .9*(h+s), shield = s + .75*(h+s);
    assert.ok([hull,shield,hull,shield].every((value, k) => Math.abs(health(ship)[k] - value) < 1e-9), fleet[i].Name);
    assert.ok(Math.abs(ship.Systems.Downtime - .25) < 1e-9);
    // Rümpfe mit Turmbatterie treffen ständig, deshalb kühlt und lädt die Forschung dort schwächer.
    assert.ok(Math.abs(turretPace(ship) - (battery ? .3294 : .5976)) < 1e-9, fleet[i].Name);
    assert.equal(siphon(stages.at(-1).research, selection), i > 3 ? 1 : 3);
  }
  ship.Hull /= 2;
  ship.Shield /= 4;
  for (const i of [2,0,4,5,5]) {
    fit(stages.at(-1).research, ship, [3,3,3], pilot, start(i, 'DAAone'));
    assert.equal(ship.Hull, ship.MaxHull / 2);
    assert.equal(ship.Shield, ship.MaxShield / 4);
  }
});

test('new modules keep RT-9 armor, optics and kit damage and repair only the promised amount', () => {
  const { Player: ship, Pilot: pilot } = world(1);
  const selection = start(1, ''), levels = [0,0,0], tech = stages.at(-1).research;
  selection.Kit = 5;
  fit(tech, ship, levels, pilot, selection);
  ship.Hull = 12;
  ship.Shield = 4;
  upgrade(ship, levels, 2);
  assert.deepEqual(health(ship), [112,129,274,129]);
  upgrade(ship, levels, 1);
  upgrade(ship, levels, 0);
  assert.deepEqual(health(ship), [182,181,274,181]);
  // Modul und Optik zählen beide vom Laser mit Kit, sie verstärken sich nicht gegenseitig.
  const damage = 12 * 1.75 * (1 + .15 + .15), { LaserDamage: installed } = ship;
  assert.ok(Math.abs(installed - damage) < 1e-8);
  fit(tech, ship, levels, pilot, selection);
  assert.deepEqual(health(ship), [182,181,274,181]);
  assert.ok(Math.abs(ship.LaserDamage - installed) < 1e-8);
});

test('series, piercing and kinetic salvos keep distinct shield breaks, including lethal bypass', () => {
  const cutter = defense(fleet[0]);
  assert.deepEqual(measure(cutter, volley(0)), { broken:5, lethal:9 });
  assert.deepEqual(measure(cutter, volley(5)), { broken:4, lethal:5 });
  assert.deepEqual(measure(cutter, volley(12)), { broken:14, lethal:18 });
  assert.deepEqual(measure({hull:4,shield:100}, volley(11)), {broken:null, lethal:1});
  assert.deepEqual(measure({hull:5,shield:2}, {damage:13,kinetic:true}), {broken:1,lethal:1});
  // Mehr Hülle hilft dem Lastkahn gegen Laser, der Eisvogel hält mit mehr Schild länger gegen Chen.
  const lasts = (i, kit) => measure(defense(fleet[i]), volley(kit)).lethal;
  assert.ok(lasts(1,0) > lasts(3,0) && lasts(1,12) < lasts(3,12));
});

test('each study has exactly one profile, independent of shared codes, and stays outside saved ownership', () => {
  assert.equal(fleet.length, 12);
  for (const [family, entries] of Object.entries({ light, heavy, freighter, corvette })) {
    const designs = targets.filter(t => t.family === family);
    assert.deepEqual(designs.map(t => t.code), entries.map(e => (e.Model ?? e).Code));
  }
  for (const spec of targets) {
    const base = defense(spec), full = defense(spec, stages.at(-1));
    assert.ok(base.hull > 0 && base.shield > 0 && spec.ShieldRate > 0);
    const frame = base.hull + base.shield;
    assert.ok(Math.abs(full.hull - base.hull - .9*frame) < 1e-9 && Math.abs(full.shield - base.shield - .75*frame) < 1e-9);
    assert.ok(measure(base, { damage:108 }).lethal >= 2, spec.Name);
  }
  assert.deepEqual(stages.map(s => measure(defense(fleet[0], s), volley(0,s)).lethal), [9,10,12,13]);
});
