// Docksburg (Orbitalwerft Kepler-07, Sektor 3): Option-B-Tore, Werfttakt, Groß-Wunder,
// 5 Außenbereiche, 8 kreative Sonder-POIs, Merker-Budget und Seizure-Kontinuität.
import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors, Universe_reach as reach, Universe_haze as haze } from '../../build/Universe/Shared/Universe.js';
import { sites as seizureSites, clock as seizureClock } from '../../build/Universe/Shared/Seizure.js';
import {
  KeplerLayout_port as port, KeplerLayout_k0412 as k0412, KeplerLayout_dockB as dockB,
  KeplerLayout_nullBogen as nullBogen, KeplerLayout_klarspueler as klarspueler,
  KeplerLayout_schalter14 as schalter14, KeplerLayout_drehstuhl as drehstuhl,
  KeplerLayout_risspruefung as risspruefung, KeplerLayout_lotUndSchnur as lotUndSchnur,
  KeplerLayout_brueckenkopfRings as brueckenkopfRings, KeplerLayout_morgensternStart as morgensternStart,
  KeplerLayout_marga as marga, KeplerLayout_heimweh as heimweh,
  KeplerLayout_teststand09 as teststand09, KeplerLayout_karussell as karussell,
  KeplerLayout_stilleHelling as stilleHelling, KeplerLayout_zaehlhof as zaehlhof,
  KeplerLayout_eisDrydock as eisDrydock, KeplerLayout_frostKrater as frostKrater,
  KeplerLayout_kabel0Head as kabel0Head, KeplerLayout_kabel0Mid as kabel0Mid,
  KeplerLayout_kabel0Deep as kabel0Deep, KeplerLayout_dock00 as dock00,
  KeplerLayout_eichkursRings as eichkursRings,
  KeplerLayout_waagschale07 as waagschale07, KeplerLayout_druckprobe11 as druckprobe11,
  KeplerLayout_blindgaenger04 as blindgaenger04, KeplerLayout_ruhrmark as ruhrmark,
  KeplerCycle_period as period, KeplerCycle_phase as phase, KeplerCycle_ticketSlot as ticketSlot,
  KeplerCycle_glintIntensity as glintIntensity, KeplerCycle_karussellRings as karussellRings,
  KeplerCycle_zaehlhofScanners as zaehlhofScanners, KeplerCycle_outlier as outlier,
  KeplerCycle_lamp as cycleLamp,
  KeplerCycle_launchHullPos as launchHullPos, KeplerCycle_ReleaseBeacon as releaseBeacon,
  KeplerCycle_waagschaleBalanced as waagschaleBalanced, KeplerCycle_druckprobeState as druckprobeState,
  KeplerCycle_blindgaengerTargets as blindgaengerTargets,
} from '../../build/Universe/Docksburg/KeplerLayout.js';
import {
  all as keplerSites,
  launchHullMesh, hellingZugMesh, morgensternMesh, unit00Mesh, hoopMesh, nullArchMesh, gateFrameMesh,
  drehstuhlRotorMesh, tugEscortMesh, buildRibMesh,
  waagschaleBeamMesh, druckprobeShutterMesh, targetDiscMesh,
} from '../../build/Universe/Docksburg/KeplerSites.js';
import { MeshColorModule_rgb as rgb } from '../../build/Engine/Rendering/ProceduralMeshes.js';
import {
  reset, update, registerShot, syncCycleState, lotBeamSegments, telescopeTargetPos,
  ScanStress as scanStress, LaserIced as laserIced,
  ImmunityLeft as immunityLeft, MorgensternPos as morgensternPos,
  WinchLeft as winchLeft, CatapultCooldown as catapultCooldown,
  buildStage, buildTotal,
  hasFlag, hasWunder,
  bestEichkursTenths as bestTenths, prismAligned,
  frostSealOffsets as frostSeals,
} from '../../build/Universe/Docksburg/KeplerRules.js';
import {
  Discovery_restore as restore, Discovery_saved as saved, Discovery_valid as valid,
  Discovery_forSector as forSector, Discovery_extent as extent, Discovery_mark as mark,
  Discovery_examined as examined, Discovery_name as placeName, Discovery_leadCall as leadCall,
  Discovery_forDrift as forDrift,
} from '../../build/Game/Exploration/Discovery.js';
import { manifests as trafficManifests } from '../../build/Universe/Shared/Traffic.js';

const dist = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const zero = new Vec3(0, 0, 0);
const fresh = () => { restore([]); reset(); };

test('Docksburg uses Option B gate distances, wide reach/haze and stretched Seizure timing', () => {
  const s = sectors[3];
  assert.equal(s.Id, 'kepler-yard');
  assert.equal(reach(3), 6800);
  const [hn, hf] = haze(3);
  assert.equal(hn, 2100);
  assert.equal(hf, 11200);
  const d = s.Gates.map(g => Math.round(dist(g.Position, port)));
  assert.deepEqual(d, [3937, 3954, 3223]);
  // Seizure bleibt mit 240-s-Periode synchronisiert auf das 174-s-Schema.
  const kSeiz = seizureSites[3];
  assert.equal(kSeiz.Period, 240);
  assert.ok(Math.abs(seizureClock(kSeiz, 240 - kSeiz.Offset) - 0) < 1e-6);
  // Alle Bauwerke und Orte passen innerhalb reach(3).
  for (const site of keplerSites) {
    assert.ok(dist(site.Position, port) < reach(3), `${site.Name} inside reach`);
  }
});

test('KeplerCycle phases, lamps (300..339), glint, ticket queue and deterministic outliers', () => {
  assert.deepEqual([10, 100, 170, 220].map(phase), [0, 1, 2, 3]);
  assert.deepEqual([10, 100, 170, 220].map(t => ticketSlot(t)), [1, 2, 3, 0]);
  assert.ok(glintIntensity(175) > 0.9);
  assert.equal(glintIntensity(10), 0);
  assert.ok(launchHullPos(40) !== undefined);
  // Ausreißer sind deterministisch und umfassen alle drei Muster über viele Zyklen.
  const seen = new Set();
  for (let c = 0; c < 120; c++) seen.add(outlier(c * period + 5));
  assert.ok(seen.has(0) && seen.has(1) && seen.has(2) && seen.has(3));
  assert.ok(cycleLamp(301, 20) >= 0);
});

test('Scan-Stress rises in Pruef-Intervall, clears at Null-Bogen/Klarspueler and Schalter-14 pass absorbs 100 %', () => {
  fresh();
  // Im offenen Korridor während Prüf-Intervall (t=100, kein Blackout prüfen)
  let t = 100;
  while (outlier(t) === 1) t += period;
  update(new Vec3(0, 80, -1000), zero, t, 2.0, false, false, 0, 0, false);
  assert.ok(scanStress() > 20, 'scan stress should rise on open null axis');
  // Spiegelkennung halbiert Scan-Tempo
  const before = scanStress();
  update(new Vec3(0, 80, -1000), zero, t, 1.0, true, false, 0, 0, false);
  assert.ok(Math.abs((scanStress() - before) - 7) < 0.5);
  // Null-Bogen löscht Scan und gibt 12 s Immunität
  update(nullBogen, zero, t, 0.1, false, false, 0, 0, false);
  assert.equal(scanStress(), 0);
  assert.ok(immunityLeft() > 11);
  // Pass von Schalter 14 fängt 100 % lautlos ab (Immunität vorher abgelaufen)
  immunityLeft(0);
  update(schalter14, zero, 220, 0.1, false, false, 0, 0, true);
  assert.equal(hasFlag(14), true);
  scanStress(99);
  const fx = update(new Vec3(0, 80, -1000), zero, t, 0.5, false, false, 0, 0, false);
  assert.equal(scanStress(), 0, 'pass absorbs spike');
  assert.equal(hasFlag(14), false);
  assert.equal(fx.SpawnDrone, false);
  // Klarspüler entfernt Vereisung & setzt Scan zurück
  laserIced(true);
  scanStress(50);
  update(klarspueler, new Vec3(0, 0, 10), 10, 0.1, false, false, 0, 0, false);
  assert.equal(laserIced(), false);
  assert.equal(scanStress(), 0);
});

test('all 5 outer zones obey their distinct rules', () => {
  fresh();
  // 1. Teststand 09: Schub-Wind bei t=6, Ruhepause bei t=15
  const wind = update(teststand09, zero, 6, 0.1, false, false, 0, 0, false);
  assert.equal(wind.Impulse.X, 60);
  const calm = update(teststand09, zero, 15, 0.1, false, false, 0, 0, true);
  assert.equal(hasFlag(2), true);
  assert.equal(calm.Credits, 135);
  // 2. Schrott-Karussell: 3 s im wandernden Fangring
  let gotKar = false;
  for (let i = 0; i < 35; i++) {
    const t = 10 + i * 0.1;
    const ring = karussellRings(t)[0];
    const fx = update(ring, zero, t, 0.1, false, false, 0, 0, false);
    if (fx.Credits >= 125) gotKar = true;
  }
  assert.ok(gotKar && hasFlag(3));
  // 3. Stille Helling: Katapult 180 m/s
  const cat = update(stilleHelling, zero, 10, 0.1, false, false, 0, 0, false);
  assert.ok(Math.hypot(cat.Impulse.X, cat.Impulse.Y, cat.Impulse.Z) > 170);
  assert.equal(hasFlag(4), true);
  // 4. Zählhof 412: Stillhalten <=3 m/s unsichtbar, Bewegung >3 m/s lädt Stress
  let zt = 10;
  while (outlier(zt) === 1) zt += period;
  const cone = zaehlhofScanners(zt)[0];
  scanStress(0);
  update(cone, new Vec3(0, 0, 1), zt, 0.5, false, false, 0, 0, false);
  assert.equal(scanStress(), 0, 'holding still stays invisible');
  update(cone, new Vec3(0, 0, 10), zt, 0.5, false, false, 0, 0, false);
  assert.ok(scanStress() > 20, 'moving inside cone triggers scan');
  update(zaehlhof, zero, zt, 0.1, false, false, 0, 0, true);
  assert.equal(hasFlag(5), true);
  // 5. Eis-Drydock: Phasen-Railgun bricht alle 3 Frost-Siegel sofort
  const sealPos = new Vec3(eisDrydock.X + frostSeals[0].X, eisDrydock.Y + frostSeals[0].Y, eisDrydock.Z + frostSeals[0].Z);
  const [smsg, scr] = registerShot(sealPos, true, 10);
  assert.ok(smsg.includes('geöffnet') && scr === 160 && hasFlag(6));
});

test('all novel POIs work: Drehstuhl, Risspruefung, Lot & Schnur, Brueckenkopf, Morgenstern, Heimweh', () => {
  fresh();
  // Drehstuhl Coriolis -> Mittelachse
  const swirl = update(new Vec3(drehstuhl.X + 80, drehstuhl.Y, drehstuhl.Z), zero, 10, 0.1, false, false, 0, 0, false);
  assert.ok(Math.abs(swirl.Impulse.Y) > 20);
  update(drehstuhl, zero, 10, 0.1, false, false, 0, 0, false);
  assert.equal(hasFlag(8), true);
  // Rissprüfung 06: Platte 3 (index 2) ist rissig
  const [rm1] = registerShot(new Vec3(risspruefung.X + (0 - 1.5) * 116, risspruefung.Y, risspruefung.Z), false, 10);
  assert.ok(rm1.includes('klar'));
  const [rm3, rcr] = registerShot(new Vec3(risspruefung.X + (2 - 1.5) * 116, risspruefung.Y, risspruefung.Z), false, 10);
  assert.ok(rm3.includes('Schweißriss') && rcr === 130 && hasFlag(10));
  // Lot & Schnur: Phasen-Railgun richtet alle 3 Prismen aus
  const [lm, lcr] = registerShot(new Vec3(lotUndSchnur.X - 140, lotUndSchnur.Y + 18, lotUndSchnur.Z), true, 10);
  assert.ok(prismAligned() && lm.includes('Linsensatz B') && lcr === 155 && hasFlag(9));
  // Projekt Brückenkopf: 3 Ringe durchfliegen
  for (const r of brueckenkopfRings) update(r, zero, 100, 0.1, false, false, 0, 0, false);
  assert.equal(hasFlag(12), true);
  // Schub-Boje Morgenstern: sanft nach Marga schieben
  morgensternPos(new Vec3(marga.X, marga.Y, marga.Z - 110));
  update(new Vec3(marga.X, marga.Y, marga.Z - 120), new Vec3(0, 0, 12), 10, 0.5, false, false, 0, 0, false);
  assert.equal(hasFlag(11), true);
  // Richt-Linse Heimweh: liefert unbekannten Glanz als Teleskop-Hinweis
  const hfx = update(new Vec3(heimweh.X, heimweh.Y, heimweh.Z + 120), zero, 10, 0.1, false, false, 0, 0, false);
  assert.ok(hfx.TelescopeHint.length > 0 && hasFlag(13));
});

test('Macro wonders, Kiellegung 0412, Trockendock B and Discovery mark budget stay valid', () => {
  fresh();
  // Kabel 0: alle 3 Kabinen -> Express-Winde & Wunder
  for (const c of [kabel0Head, kabel0Mid, kabel0Deep]) {
    update(c, zero, 10, 0.1, false, false, 0, 0, false);
  }
  assert.equal(hasWunder(0), true);
  const lift = update(kabel0Deep, zero, 10, 0.1, false, false, 0, 0, false);
  assert.ok(lift.Impulse.Y > 100);
  // Dock 00 unterm Bauch von Kepler-07
  update(dock00, zero, 10, 0.1, false, false, 0, 0, false);
  assert.equal(hasWunder(2), true);
  // Schlepper-Eichkurs im Schweißfenster -> Eilspur + Bestzeit
  for (let i = 0; i < eichkursRings.length; i++) {
    update(eichkursRings[i], zero, 160 + i * 2, 0.1, false, false, 0, 0, false);
  }
  assert.equal(hasWunder(1), true);
  assert.ok(bestTenths() > 0);
  // Trockendock B: G spiegelt 03-AE-Anfrage
  update(dockB, zero, 10, 0.1, false, false, 0, 0, true);
  assert.equal(hasFlag(1), true);
  // Kiellegung 0412: Kerne = 3 Pt -> Stufe 1 bei >=8
  for (let i = 0; i < 3; i++) update(k0412, zero, 10 + i, 1.0, false, false, 0, 3, false);
  assert.ok(buildTotal() >= 9 && buildStage(buildTotal()) >= 1);
  // Alle gespeicherten Merker bleiben gültig (< MaxMarkValue) und insgesamt <= 16.
  const entries = saved();
  assert.equal(valid(entries), true);
  assert.ok(mark('kb-flags') < 100000 && mark('kb-wunder') < 100000 && mark('kb-bau') <= 32);
  // Alle Docksburg-Orte in Discovery haben gültige Entfernungen und Lure > Peil > Name.
  for (const p of forSector(3)) {
    assert.ok(p.LureRange > p.PeilRange && p.PeilRange > p.NameRange, p.Key);
    const ex = extent(p, new Vec3(0, 0, 0));
    assert.ok(ex !== undefined, p.Key);
  }
  // Reset löscht ReleaseBeacon-Zustand nicht kaputt
  assert.equal(typeof releaseBeacon(), 'boolean');
});

test('new Docksburg 3D meshes are buildable and finite, and logic bugfixes hold', () => {
  for (const m of [
    launchHullMesh(), hellingZugMesh(), morgensternMesh(), unit00Mesh(),
    drehstuhlRotorMesh(), tugEscortMesh(), buildRibMesh(),
    waagschaleBeamMesh(), druckprobeShutterMesh(), targetDiscMesh(),
    hoopMesh(70, 4.2, rgb(0.16, 0.9, 0.56), rgb(0.9, 0.96, 1)),
    nullArchMesh(), gateFrameMesh(rgb(0.8, 0.79, 0.74), rgb(0.9, 0.8, 0.4)),
  ]) {
    assert.ok(m.Vertices.length > 100 && m.Indices.length > 30);
    assert.ok(m.Vertices.every(Number.isFinite));
  }

  fresh();
  // Lot & Schnur startet verstellt (1 Strahl), endet nach Railgun mit 3 Strahlen bis zum Sensor.
  assert.equal(Array.from(lotBeamSegments()).length, 1);
  registerShot(new Vec3(lotUndSchnur.X - 140, lotUndSchnur.Y + 18, lotUndSchnur.Z), true, 10);
  assert.equal(Array.from(lotBeamSegments()).length, 3);
  // Per Schuss gelöster Ort wandert automatisch in Discovery auf Examined.
  update(port, zero, 10, 0.1, false, false, 0, 0, false);
  const ev = update(port, zero, 10, 0.1, false, false, 0, 0, false);
  assert.equal(ev.Survey.fields?.[0] ?? ev.Survey, 'kb-lot');

  // Morgenstern bleibt nach Reload an Margas Bug.
  fresh();
  morgensternPos(new Vec3(marga.X, marga.Y, marga.Z - 110));
  update(new Vec3(marga.X, marga.Y, marga.Z - 120), new Vec3(0, 0, 12), 10, 0.5, false, false, 0, 0, false);
  const save = saved();
  restore(save);
  reset();
  syncCycleState();
  assert.ok(dist(morgensternPos(), new Vec3(marga.X, marga.Y, marga.Z - 80)) < 1);

  // Kabel-0-Express-Winde bremst auf Eiswarte-Höhe (-340 m) sanft ab.
  fresh();
  update(kabel0Deep, zero, 10, 0.1, false, false, 0, 0, false);
  assert.ok(winchLeft() > 11);
  update(new Vec3(kabel0Head.X, -320, kabel0Head.Z), zero, 11, 0.1, false, false, 0, 0, false);
  assert.equal(winchLeft(), 0);

  // Stille Helling Katapult hat 3 s Cooldown (feuert nicht jeden Tick erneut).
  fresh();
  const c1 = update(stilleHelling, zero, 10, 0.1, false, false, 0, 0, false);
  assert.ok(Math.hypot(c1.Impulse.X, c1.Impulse.Y, c1.Impulse.Z) > 170);
  assert.ok(catapultCooldown() > 2.5);
  const c2 = update(stilleHelling, zero, 10.1, 0.1, false, false, 0, 0, false);
  assert.equal(Math.hypot(c2.Impulse.X, c2.Impulse.Y, c2.Impulse.Z), 0);

  // Scan-Stress 100 % ohne Pass meldet WarningFlash und springt auf 35 % zurück.
  fresh();
  let t = 100;
  while (outlier(t) === 1) t += period;
  scanStress(99);
  const warnFx = update(new Vec3(0, 80, -1000), zero, t, 0.5, false, false, 0, 0, false);
  assert.equal(warnFx.WarningFlash, true);
  assert.equal(scanStress(), 35);
  // Reset räumt ReleaseBeacon sauber auf.
  releaseBeacon(true);
  reset();
  assert.equal(releaseBeacon(), false);
  assert.equal(typeof examined, 'function');
});

test('refined POI logic, Discovery speakers, UNIT-00 name and logical Docksburg commuters hold', () => {
  fresh();
  // Discovery: UNIT-00 hat eigenen Namen und Docksburg nutzt eigene Werft-Sprecher.
  const unitPlace = forDrift(3);
  assert.equal(placeName(unitPlace), 'Drohne »UNIT-00«');
  const [speaker, line] = leadCall(unitPlace, undefined, 1);
  assert.match(speaker, /KEPLER-07|NIETENZÄHLER|NIETENLOTTE|STEMPELKARTE/);
  assert.match(line, /Kepler/);

  // Ziviler Nahverkehr in Docksburg: Stempelkarte (Nietstadt), Eisläufer (Eiswarte), Klarlack (Klarspüler).
  const ships = trafficManifests[3];
  const names = ships.map(f => f.Callsign);
  assert.ok(names.includes('Werft-Shuttle »Stempelkarte«'));
  assert.ok(names.includes('Schicht-Taxi »Eisläufer«'));
  assert.ok(names.includes('Werft-Taxi »Klarlack«'));
  assert.ok(ships.find(f => f.Callsign === 'Werft-Shuttle »Stempelkarte«').Lane.Platform !== undefined);

  // Schalter 14: 3 s Warten in der türkisen Bucht gewährt den Pass auch ohne G.
  const bay = new Vec3(schalter14.X, schalter14.Y - 30, schalter14.Z + 28);
  for (let i = 0; i < 32; i++) update(bay, zero, 10 + i * 0.1, 0.1, false, false, 0, 0, false);
  assert.equal(hasFlag(14), true);

  // Kiellegung 0412: fertig (32/32) repariert die Hülle beim Schweben (+5 HP/s).
  fresh();
  for (let i = 0; i < 12; i++) update(k0412, zero, 10 + i, 1.0, false, false, 3, 3, false);
  assert.equal(buildTotal(), 32);
  const rep = update(k0412, zero, 30, 0.1, false, false, 0, 0, false);
  assert.equal(rep.HullRepair, 5);

  // Richt-Linse Heimweh liefert eine konkrete Zielkoordinate für den Teleskop-Sichtstrahl.
  const focus = new Vec3(heimweh.X, heimweh.Y, heimweh.Z + 120);
  update(focus, zero, 10, 0.1, false, false, 0, 0, false);
  assert.ok(telescopeTargetPos(focus) !== undefined);

  // Dock 00 lädt Schild +12/s im stillen Messingfach.
  const d00 = update(dock00, zero, 10, 0.5, false, false, 0, 0, false);
  assert.ok(d00.Shield >= 5.5);

  // Lot & Schnur lässt sich auch sanft mit dem Bug drehen (<=18 m/s).
  fresh();
  const p0 = new Vec3(lotUndSchnur.X - 140, lotUndSchnur.Y + 18, lotUndSchnur.Z);
  update(p0, new Vec3(0, 0, 10), 10, 0.1, false, true, 0, 0, false);
  assert.equal(prismAligned(), true);
});

test('new creative Docksburg POIs work: Waagschale 07, Druckprobe 11, Blindgaenger 04 and Signal-Kran Ruhrmark', () => {
  fresh();
  // 1. Waagschale 07: bei t=0 ist sin(0)=0 -> im Lot! Arretieren setzt Bit 15 (< 65536).
  assert.equal(waagschaleBalanced(false, 0), true);
  const wfx = update(new Vec3(waagschale07.X, waagschale07.Y + 68, waagschale07.Z), zero, 0, 0.1, false, false, 0, 0, true);
  assert.equal(hasFlag(15), true);
  assert.equal(wfx.Credits, 175);

  // 2. Druckprobe 11: t=2 offen -> 125 % Schild-Overcharge & Bit 4; t=16 zu -> Not-Ablass (ohne Tod).
  assert.equal(druckprobeState(false, 2), 0);
  assert.equal(druckprobeState(false, 16), 2);
  const vent = update(druckprobe11, zero, 16, 0.1, false, false, 0, 0, false);
  assert.ok(vent.Impulse.Z > 90 && vent.Shield < 0);
  const ov = update(druckprobe11, zero, 2, 0.1, false, false, 0, 0, true);
  assert.equal(hasWunder(4), true);
  assert.equal(ov.ShieldOvercharge, 35);
  assert.equal(ov.Credits, 185);

  // 3. Schießstand Blindgänger 04: 5 bewegte Scheiben treffen -> Bit 5 & +30 s Overdrive!
  const discs = blindgaengerTargets(10);
  assert.equal(discs.length, 5);
  let lastCr = 0;
  for (let i = 0; i < 5; i++) {
    const [, cr] = registerShot(discs[i], false, 10);
    lastCr = cr;
  }
  assert.equal(lastCr, 195);
  assert.equal(hasWunder(5), true);
  const bfx = update(blindgaenger04, zero, 10.1, 0.1, false, false, 0, 0, false);
  assert.equal(bfx.OverdriveBonus, 30);

  // 4. Signal-Kran Ruhrmark liefert Takt- & Stapellauf-Durchsage.
  const rfx = update(new Vec3(ruhrmark.X, ruhrmark.Y + 115, ruhrmark.Z), zero, 10, 0.1, false, false, 0, 0, false);
  assert.match(rfx.RadioCall, /RUHRMARK/);
  assert.match(rfx.RadioText, /Stapellauf/);

  // Merker-Budget bleibt gültig (alle Werte < MaxMarkValue = 100000, <= 16 Merker).
  assert.equal(valid(saved()), true);
  assert.ok(mark('kb-flags') < 100000 && mark('kb-wunder') < 100000);
});
