// Ofenhausen (Raffinerie Helios-IV, slag-refinery): Ofengang, Hitzehaushalt, Ruß-Blindheit,
// Tiegel-Konvoi »Glutfluss«, Ausreißer, Druckablass-Dilemma und Erkundung (WELT_REGELN.md).
import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors, Universe_reach as reach } from '../../build/Universe/Shared/Universe.js';
import {
  SlagOutlier,
  SlagCycle_phase as phase, SlagCycle_wavePoint as wavePoint, SlagCycle_rollOutlier as rollOutlier,
  SlagCycle_lamp as lamp, SlagCycle_reset as resetCycle,
  SlagCycle_ActiveOutlier as activeOutlier, SlagCycle_FilterStage as filterStageAtom,
  SlagCycle_PumpRunning as pumpRunningAtom,
} from '../../build/Universe/Ofenhausen/SlagCycle.js';
const feedEnd = 90, highEnd = 130, tapEnd = 160;
const lampWaveBase = 110, lampFilterBase = 120, lampFilterClean = 124, lampZunge = 130, lampPump = 131;
const setOutlier = v => activeOutlier(v);
const setFilterStage = v => filterStageAtom(v);
const setPumpRunning = v => pumpRunningAtom(v);
import {
  HeatRules_alteKrone as alteKrone, HeatRules_kupferblock as kupferblock, HeatRules_dritteLunge as dritteLunge,
  HeatRules_brennkammer as brennkammer, HeatRules_hephaistos as hephaistos, HeatRules_abstichFeld as abstichFeld,
  HeatRules_glueckAuf as glueckAuf, HeatRules_schlackenZunge as schlackenZunge, HeatRules_pumpwerk as pumpwerk,
  HeatRules_heatRate as heatRate, HeatRules_smokeBlindness as smokeBlindness, HeatRules_kroneUpdraft as kroneUpdraft,
  HeatRules_crucibles as crucibles, HeatRules_crucibleShadow as crucibleShadow, HeatRules_leadCrucible as leadCrucible,
  HeatRules_activeGeysers as activeGeysers, HeatRules_chargingGeysers as chargingGeysers,
  HeatRules_sectorHaze as sectorHaze, HeatRules_filterStageFor as filterStageFor,
  HeatRules_blastValve as blastValve, HeatRules_valveOpen as valveOpen,
  HeatRules_reset as resetHeat, HeatRules_update as updateOfen,
} from '../../build/Universe/Ofenhausen/HeatRules.js';
import {
  Discovery_forSector as forSector, Discovery_extent as extent, Discovery_stage as stage,
  Discovery_restore as restore, Discovery_update as updateDiscovery, Discovery_byKey as byKey,
  Discovery_leadCall as leadCall,
} from '../../build/Game/Exploration/Discovery.js';
import { inShippingLane } from '../../build/Universe/Shared/Traffic.js';

const helios = sectors[1];
const port = helios.Outpost.Position;
const dist = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const zero = new Vec3(0, 0, 0);
const away = new Vec3(0, 0, 1);

test('SlagCycle walks through all four phases and drives a moving tap wave', () => {
  resetCycle();
  assert.equal(phase(10), 0); // Feeding
  assert.equal(phase(feedEnd + 5), 1); // HighBurn
  assert.equal(phase(highEnd + 5), 2); // Tap
  assert.equal(phase(tapEnd + 5), 3); // Cool
  assert.equal(wavePoint(10), undefined);
  const w1 = wavePoint(highEnd + 2);
  const w2 = wavePoint(highEnd + 25);
  assert.ok(w1 && w2 && dist(w1, w2) > 400, 'tap wave travels across the smelter');
  assert.ok(lamp(lampWaveBase, highEnd + 1) > 0.8);
  assert.ok(lamp(lampWaveBase + 5, tapEnd - 2) > 0.8);
  assert.ok(lamp(lampZunge, tapEnd + 10) > 0.1);
  // Deterministic outliers cover all three kinds across cycles.
  const kinds = new Set();
  for (let c = 0; c < 120; c++) {
    const o = rollOutlier(c);
    if (o) kinds.add(o.tag);
  }
  assert.deepEqual([...kinds].sort(), [0, 1, 2]);
});

test('Ofenhausen vertical reach, landmarks and convoy stay clear of port, gates and Hephaistos core', () => {
  assert.ok(reach(1) >= 5000);
  for (const [name, p, clearR] of [
    ['Alte Krone', alteKrone, 300],
    ['Kupferblock', kupferblock, 300],
    ['Dritte Lunge', dritteLunge, 300],
    ['Brennkammer', brennkammer, 300],
  ]) {
    assert.ok(dist(p, port) > 900, `${name} too close to port`);
    for (const g of helios.Gates) assert.ok(dist(p, g.Position) > clearR, `${name} too close to gate`);
    assert.equal(inShippingLane(1, p, 40), false, `${name} inside shipping lane`);
  }
  const cList = crucibles(0);
  assert.equal(cList.length, 7);
  for (const [pos] of cList) {
    assert.ok(dist(pos, port) > 250, 'crucible crowds port');
    assert.ok(dist(pos, hephaistos) > 240, 'crucible clips Hephaistos core');
  }
});

test('heat gradient, cooling sail, updraft, Null-Takt-Kühlung and Brennkammer soot work as designed', () => {
  resetHeat();
  const coldHigh = heatRate(new Vec3(0, 950, 0), 10, port, false);
  const hotLow = heatRate(new Vec3(0, -1000, 0), 10, port, false);
  assert.ok(coldHigh < -10 && hotLow > 5, `high=${coldHigh}, low=${hotLow}`);
  assert.ok(heatRate(port, 10, port, false) <= -35, 'port cools rapidly');
  // Null-Takt-Kühlung reduces positive heat rate by 35 %.
  assert.ok(Math.abs(heatRate(new Vec3(0, -1000, 0), 10, port, true) - hotLow * 0.65) < 0.01);
  // Alte Krone shadow cools hard; updraft pushes upward.
  const sun = helios.Atmosphere.SunDir;
  const shadow = new Vec3(alteKrone.X - sun.X * 150, alteKrone.Y - sun.Y * 150, alteKrone.Z - sun.Z * 150);
  assert.ok(heatRate(shadow, 10, port, false) < -40, 'cooling sail shadow');
  assert.ok(kroneUpdraft(new Vec3(alteKrone.X, alteKrone.Y - 260, alteKrone.Z)).Y > 40, 'vent updraft lifts upward');
  // Brennkammer induces smoke blindness while keeping radar clear.
  assert.ok(smokeBlindness(1, brennkammer) > 0.75);
  assert.equal(smokeBlindness(0, brennkammer), 0);
  // Geysers exist during normal cycles and go quiet during ColdTap.
  let sawGeyser = false;
  for (let t = 0; t < 40; t += 0.5) {
    if (Array.from(activeGeysers(t)).length > 0 || Array.from(chargingGeysers(t)).length > 0) sawGeyser = true;
  }
  assert.ok(sawGeyser, 'geysers fire in Brennkammer');
  setOutlier(new SlagOutlier(0, [])); // ColdTap
  assert.equal(Array.from(activeGeysers(5)).length, 0);
  assert.ok(heatRate(new Vec3(0, -1000, 0), 10, port, false) < 0, 'ColdTap cools the smelter floor');
  resetHeat();
});

test('Glutfluss crucible shadow cools and carries, Filterbank clears haze, Pumpwerk adds cooling plume', () => {
  resetHeat();
  const [pos, dir] = crucibles(50)[3];
  const behind = new Vec3(pos.X - dir.X * 58, pos.Y - dir.Y * 58, pos.Z - dir.Z * 58);
  assert.ok(crucibleShadow(50, behind), 'shadow right behind crucible');
  assert.equal(filterStageFor(0), 0);
  assert.equal(filterStageFor(8), 1);
  assert.equal(filterStageFor(20), 2);
  assert.equal(filterStageFor(36), 3);
  const [n0, f0] = sectorHaze(0, -600);
  const [n3, f3] = sectorHaze(3, -600);
  assert.ok(n3 > n0 && f3 > f0, 'filter bank clears sector haze');
  setFilterStage(3);
  assert.ok(lamp(lampFilterBase + 3, 1) > 0.8);
  assert.ok(lamp(lampFilterClean, 1) < 0.2, 'warning lamp turns quiet at stage 3');
  setPumpRunning(true);
  assert.ok(lamp(lampPump, 1) > 0.4);
  assert.ok(heatRate(pumpwerk, 10, port, false) < -25, 'repaired pump emits cooling plume');
  resetHeat();
});

test('pressure valve dilemma supports both blasting and safe diversion, and RT-9 detects Schacht-9 echo', () => {
  resetHeat();
  restore([]);
  assert.equal(valveOpen(10), false);
  assert.equal(valveOpen(feedEnd + 5), true);
  assert.equal(blastValve(feedEnd + 5), true);
  assert.ok(smokeBlindness(1, abstichFeld) > 0.5, 'blasted valve creates soot cloud');
  assert.equal(valveOpen(feedEnd + 6), false);

  resetHeat();
  restore([]);
  let diverted = false;
  for (let i = 0; i < 65; i++) {
    const [, ev] = updateOfen(1, abstichFeld, zero, feedEnd + 5, 0.1, 0, 0, false, false, false, false);
    if (Array.from(ev).some(e => e.cases()[e.tag] === 'ValveDiverted')) diverted = true;
  }
  assert.ok(diverted, 'hovering safely diverts pressure');

  // RT-9 demodulator unlocks hidden Schacht-9 echo in Brennkammer.
  resetHeat();
  restore([]);
  const [, without] = updateOfen(1, brennkammer, zero, 10, 0.1, 0, 0, false, false, false, true);
  assert.equal(Array.from(without).some(e => e.cases()[e.tag] === 'SchachtEchoFound'), false);
  const [, withRt9] = updateOfen(1, brennkammer, zero, 10, 0.1, 0, 0, false, true, false, true);
  assert.equal(Array.from(withRt9).some(e => e.cases()[e.tag] === 'SchachtEchoFound'), true);
});

test('R1 & discovery lifecycle hold for Ofenhausen from Helios-IV and all three gates', () => {
  const ofen = forSector(1);
  assert.ok(ofen.length >= 9);
  const lead = leadCrucible(0);
  for (const from of [port, ...helios.Gates.map(g => g.Position)]) {
    restore([]);
    updateDiscovery(1, from, away, lead, 0.016);
    const noticed = ofen.filter(p => stage(p) === 1);
    assert.ok(noticed.length >= 3, `only ${noticed.length} lures from ${from.X},${from.Y},${from.Z}`);
  }
  const chamber = byKey('of-brennkammer');
  const [cPos, cRad] = extent(chamber, lead);
  assert.equal(cRad, 680);
  restore([]);
  updateDiscovery(1, new Vec3(cPos.X, cPos.Y + cRad - 10, cPos.Z), away, lead, 0.016);
  assert.equal(stage(chamber), 3, 'entering Brennkammer examines it');
  const [speaker, line] = leadCall(byKey('of-alte-krone'), chamber, 0);
  assert.ok(['HÜTTENLEITSTAND', 'WERKSBARKASSE HENKELMANN', 'SCHMELZER KALLE BRUNS', 'PENDEL RUSSKEHLE'].includes(speaker));
  assert.ok(line.includes('Kühlsegeln'));
});

test('all new Ofenhausen interaction points stay inside the expanded sector reach', () => {
  for (const p of [alteKrone, kupferblock, dritteLunge, brennkammer, schlackenZunge, glueckAuf, abstichFeld, pumpwerk]) {
    assert.ok(dist(p, port) < reach(1), `point outside reach(1): ${p.X},${p.Y},${p.Z}`);
  }
});
