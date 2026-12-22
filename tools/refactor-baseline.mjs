// Nach dem Fable-Build im Ausgangsstand einmal "record", im Zielstand "check".
// Die gespeicherten Testflüge werden beim Vergleich mit dem neuen Code geladen.
import assert from 'node:assert/strict';
import { readFileSync, writeFileSync } from 'node:fs';
import { Universe_sectors as sectors } from '../build/Universe/Shared/Universe.js';
import { sites } from '../build/Game/Exploration/SectorPoi.js';
import { Discovery_places as places, Discovery_forIndex as overlap,
  Discovery_restore as restoreDiscovery, Discovery_saved as savedDiscovery,
  Discovery_examined as examined } from '../build/Game/Exploration/Discovery.js';
import { GameSave_capture as capture, GameSave_decode as decode,
  GameSave_restore as restore } from '../build/Game/Savegame/GameSave.js';
import {
  WorldModule_create as createWorld,
  WorldModule_reset as resetWorld
} from '../build/Engine/Physics/SimulationWorld.js';
import { LaserPoolModule_spawn as laser } from '../build/Engine/Physics/LaserPool.js';
import { Mission_resetPlayer as resetPlayer } from '../build/Game/Missions/Mission.js';
import { AI_createBrain as brain } from '../build/Game/Combat/AI.js';
import { Economy_create as wallet } from '../build/Game/Economy/Economy.js';
import { TradeSystem_createCargo as cargo, TradeSystem_createUniverseMarkets as markets,
  TradeSystem_buyGood as buy } from '../build/Game/Economy/TradeSystem.js';
import { Turret_create as turret } from '../build/Game/Combat/Turret.js';
import { Salvage_create as pickups } from '../build/Game/Economy/Salvage.js';
import { createEscort } from '../build/Game/Combat/Wingman.js';

const [action, file] = process.argv.slice(2);
if (!file || !['record', 'check'].includes(action)) {
  throw new Error('node tools/refactor-baseline.mjs <record|check> <Datei.json>');
}

// Array-Reihenfolge ist Teil des Vergleichs. Der Index verbindet Spielstand und Karte.
const catalogue = {
  sectors: sectors.map(({ Id }, index) => ({ index, Id })),
  places: places.map(({ Key, Sector, Fee }) => ({ Key, Sector, Fee })),
  jobs: sites.map(({ Id, Name, Sector, Fee }) => ({
    Id, Name, Sector, Fee, survey: overlap(Id)?.Key ?? null
  }))
};

function simulation() {
  const world = createWorld(16);
  resetPlayer(world.Player);
  resetWorld(world, 12);
  const brains = Array.from({ length: 16 }, (_, i) => brain(i));
  const money = wallet(), hold = cargo(24), ports = markets();
  return { world, money, hold, ports,
    args: [world, brains, money, hold, ports, new Int32Array(3), turret(), pickups()] };
}

// Nur synthetische Daten. Derselbe Startzustand wie in game-save.test.mjs.
function sample(kind) {
  const { world, money, hold, ports, args } = simulation();
  const combat = kind === 'combat';
  const run = { Trading: !combat, SectorId: combat ? 'outer-belt' : 'slag-refinery',
    Wave: combat ? 1 : 0, Phase: 1, PhaseTimer: 0, Spawned: 2, SpawnTimer: 8,
    Patrol: combat ? [] : [0, 1], Score: 1200, Kills: 7, Profit: 123.5, Trips: 3,
    Docked: false, Completed: false, Combo: 2, ComboTimer: 3 };
  if (kind === 'trade') {
    money.Credits = 800;
    money.Credits += buy(ports[0], hold, money.Credits, 1, 8).CreditsDelta;
    run.Poi = { Done: 0, WestFix: 0, SurveyPin: 'dm-kran' };
    run.Discovery = ['dm-kran:2'];
  } else if (kind === 'survey') {
    run.SectorId = 'outer-belt';
    run.Discovery = ['gs-zeche-null:3', 'gs-herde:1'];
    money.Credits = 500 + places.find(p => p.Key === 'gs-zeche-null').Fee;
  } else {
    world.Wingman = createEscort(world.Player);
    world.Wingman.Hull = 55;
    world.Player.Systems.Enabled = true;
    world.Player.Systems.Faults[0] = 4;
    laser(world.Lasers, -100, 40, -200, 0, 0, -520, 0, 0, 0, 1, 8, 2);
  }
  const settings = { Camera: 1, Muted: true, InvertPitch: true, Sensitivity: 0.0018 };
  const data = capture(run, settings, 1794940000000, ...args);
  return JSON.stringify(data, (_, v) => ArrayBuffer.isView(v) ? Array.from(v) : v);
}

function verify(kind, json) {
  const result = decode(json);
  assert.equal(result.tag, 0, kind + ' konnte nicht geladen werden');
  const data = result.fields[0], { world, money, hold, args } = simulation();
  restore(data, ...args);
  restoreDiscovery(data.Run.Discovery ?? []);
  assert.equal(money.Credits, JSON.parse(json).Wallet.Credits);
  if (kind === 'trade') {
    assert.equal(hold.Quantities[1], 8);
    assert.equal(data.Run.Poi.SurveyPin, 'dm-kran');
    assert.deepEqual(savedDiscovery(), ['dm-kran:2']);
  } else if (kind === 'survey') {
    assert.ok(examined('gs-zeche-null'));
    assert.deepEqual(savedDiscovery(), ['gs-zeche-null:3', 'gs-herde:1']);
  } else {
    assert.equal(world.Wingman.Hull, 55);
    assert.equal(world.Player.Systems.Faults[0], 4);
    assert.equal(world.Lasers.Team[0], 2);
  }
}

const kinds = ['trade', 'survey', 'combat'];
const baseline = action === 'record'
  ? { catalogue, saves: Object.fromEntries(kinds.map(kind => [kind, sample(kind)])) }
  : JSON.parse(readFileSync(file, 'utf8'));
for (const key of Object.keys(catalogue)) {
  assert.deepEqual(catalogue[key], baseline.catalogue[key]);
}
for (const kind of kinds) verify(kind, baseline.saves[kind]);
if (action === 'record') writeFileSync(file, JSON.stringify(baseline, null, 2) + '\n', { flag: 'wx' });
console.log(action, sectors.length, 'Sektoren,', places.length, 'Orte,', sites.length, 'Hafenaufträge, 3 Spielstände');
