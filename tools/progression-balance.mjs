// Nach dotnet fable src -o build: node tools/progression-balance.mjs ausbau [Rumpfnummern, z. B. 0,2]
//                                 node tools/progression-balance.mjs schiffe
// Misst, was Module, Forschung, Können, Zusatzgeräte und Rümpfe im Gefecht beitragen. Feste Startwerte,
// daher liefert jeder Lauf dieselben Zahlen. Die Gefechte verteilen sich auf mehrere Kerne.
import { Worker, isMainThread, parentPort } from 'node:worker_threads';
import { availableParallelism, constants, setPriority } from 'node:os';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { create as createDuel, step as stepDuel } from '../build/Game/Training/CombatLab.js';
import { ShipCatalog_startFleet as startFleet, ShipCatalog_turretMounts as turretMounts } from '../build/Ships/ShipCatalog.js';
import { Research_applyLoadout as applyLoadout, Research_siphonPoints as siphonPoints } from '../build/Game/Progression/Research.js';
import { PilotSkills_create as createPilot } from '../build/Game/Progression/PilotSkills.js';
import { Turret_create as createTurret, Turret_update as updateTurret,
  Turret_updateBattery as updateBattery } from '../build/Game/Combat/Turret.js';
import { DT, createSim, spawnAhead, step as stepSim } from '../tests/combat-sim.mjs';

const names = ['Kutter', 'Lastkahn', 'Sperber', 'Eisvogel', 'Sturmfalke', 'Sozialraupe', 'Khar-Vulkath', 'Zhir-Ikath', 'Mhor-Ghalath', 'Skir-Uzath', 'Nesh-Arakath', 'Vrak-Ghulath'];
const overcharge = 9;
const mask = ids => ids.reduce((bits, id) => bits | (1 << id), 0);

/// Beispielausbau wie in KAMPFBALANCE.md. `pilot` und `fixer` sind Ränge im Piloten-Stack.
export const stages = [
  { name: 'Serie', modules: [0, 0, 0], techs: [], pilot: 0 },
  { name: 'Stufe 1', modules: [1, 1, 1], techs: [0, 5], pilot: 1 },
  { name: 'Stufe 2', modules: [2, 2, 2], techs: [0, 1, 5, 6, 7], pilot: 2 },
  { name: 'Voll', modules: [3, 3, 3], techs: [0, 1, 2, 3, 5, 6, 7], pilot: 3 },
];

/// Baut Rumpf, Module, Forschung, Können und Kit ein wie im Spiel.
/// Zurück kommen die Schildpunkte, die der Puffer-Siphon je Treffer nachlädt.
export function equip(ship, { hull = 0, modules = [0, 0, 0], techs = [], fixer = 0, pilot = 0, kit = 0 }, progress = createPilot()) {
  progress.Levels[1] = fixer;
  progress.Levels[2] = pilot;
  const fleet = startFleet(hull, 'DAAone');
  fleet.Kit = kit;
  const research = { LabInstalled: techs.length > 0, Unlocked: mask(techs) };
  applyLoadout(research, ship, Int32Array.from(modules), progress, fleet);
  ship.Hull = ship.MaxHull;
  ship.Shield = ship.MaxShield;
  return siphonPoints(research, fleet);
}

const charge = (ship, points) => { if (ship.Alive) ship.Shield = Math.min(ship.MaxShield, ship.Shield + points); };

/// Ein Laborduell mit ausgebauten Schiffen. Türme gehören zu Blau, das Labor kennt sie sonst nicht.
export function duel(blue, red, seed) {
  const side = ({ hull = 0, kit = 0 }) => ({ Hull: hull, Kit: kit, Skill: 1, Count: 1, Style: 0, Missile: 0, Flares: false });
  const state = createDuel({ Blue: side(blue), Red: side(red), Seed: seed, Belt: false });
  const a = state.Blue[0].Ship, b = state.Red[0].Ship;
  const siphons = [equip(a, blue, state.World.Pilot), equip(b, red)];
  const heads = blue.turrets === false ? [] : turretMounts(blue.hull ?? 0).map(() => createTurret());
  while (!state.Outcome) {
    if (heads.length) updateBattery(state.World, heads, DT);
    stepDuel(state);
    for (const event of state.World.Events) {
      if (event.cases()[event.tag] !== 'ShipHit') continue;
      const [struck] = event.fields;
      charge(struck === 1 ? a : b, siphons[1 - struck]);
    }
  }
  return { win: state.Outcome === 1 ? 1 : state.Outcome === 2 ? 0 : 0.5, time: state.Tick * DT };
}

/// Belastungsprobe gegen Piraten: Alle 15 s kommt eine Welle, die n-te bringt n Schiffe auf Gefahr 4.
/// Wer langsam schießt, hat bald mehrere Wellen zugleich am Hals. Gezählt werden Abschüsse und Sekunden
/// bis zur Zerstörung. Abschussbonus, Overdrive, Siphon, Türme, Addons, Hitze und Systemausfälle laufen wie in Main.
const mix = [1, 2, 0, 1, 3, 2, 1, 5];
export function arena(outfit, seed, { limit = 240, every = 15, ...options } = {}) {
  const sim = createSim({ ...options, seed });
  const { world } = sim, { Player: player, Enemies: enemies } = world;
  const siphon = equip(player, outfit, world.Pilot);
  const heads = turretMounts(outfit.hull ?? 0).map(() => createTurret()), single = createTurret();
  const chain = outfit.techs?.includes(overcharge) ? { kills: 2, time: 11.25 } : { kills: 3, time: 7.5 };
  let combo = 0, comboTimer = 0, wave = 0, sent = 0, timer = 0, time = 0, decoy = 0, calm = 0, shielded = true;
  sim.onKill = () => {
    charge(player, outfit.pilot >= 2 ? 31 : 16);
    combo = comboTimer > 0 ? Math.min(4, combo + 1) : 1;
    comboTimer = 8;
    if (combo >= chain.kills) player.Overdrive = chain.time;
  };
  for (; time < limit && player.Alive; time += DT) {
    timer -= DT;
    if (timer <= 0) {
      wave++;
      timer = every;
      for (let i = 0, free = 0; i < wave; i++) {
        while (free < enemies.length && enemies[free].Alive) free++;
        if (free === enemies.length) break;
        spawnAhead(sim, free, mix[sent++ % mix.length], 3);
      }
    }
    if (heads.length) updateBattery(world, heads, DT);
    updateTurret(world, single, !!outfit.turret, DT);
    player.Systems.Enabled = true;
    for (const enemy of enemies) if (enemy.Alive) enemy.Systems.Enabled = true;
    decoy = Math.max(0, decoy - DT);
    if (outfit.decoys && decoy <= 0 && shielded && player.Shield <= 0) { charge(player, 30); decoy = 22; }
    shielded = player.Shield > 0;
    calm = player.ShieldDelay > 0 ? 6 : Math.max(0, calm - DT);
    if (outfit.nanites && calm <= 0) player.Hull = Math.min(player.MaxHull, player.Hull + 2.5 * DT);
    const { hits } = sim.stats;
    stepSim(sim);
    charge(player, siphon * (sim.stats.hits - hits));
    comboTimer -= DT;
  }
  return { time, kills: sim.stats.kills };
}

const kinds = {
  // Startwert 2n und 2n+1 tauschen die Ausgangslagen.
  duel: (args, i) => duel(args[0], args[1], (2602 + 2 * Math.floor(i / 2)) ^ (i & 1)),
  arena: (args, i) => arena(args[0], i, args[1]),
};

function range({ kind, args, runs, first }) {
  const total = {};
  for (let i = first; i < first + runs; i++) {
    for (const [key, value] of Object.entries(kinds[kind](args, i))) total[key] = (total[key] ?? 0) + value / runs;
  }
  return total;
}

/// Verteilt Messaufträge { kind, args, runs } auf Hintergrundprozesse und lässt dem Rechner Kerne frei.
export async function measure(jobs, workers = Math.max(1, Math.min(6, Math.floor(availableParallelism() / 2)))) {
  // Lange Reihen teilen, damit alle Prozesse bis zum Schluss zu tun haben.
  const parts = jobs.flatMap(({ runs, ...job }, index) => {
    const size = job.kind === 'arena' ? 5 : 20;
    return Array.from({ length: Math.ceil(runs / size) }, (_, part) => {
      const count = Math.min(size, runs - part * size);
      return { index, weight: count / runs, job: { ...job, runs: count, first: part * size } };
    });
  });
  const results = jobs.map(() => ({}));
  let next = 0;
  await Promise.all(Array.from({ length: Math.min(workers, parts.length) }, () => new Promise((resolve, reject) => {
    const worker = new Worker(fileURLToPath(import.meta.url));
    const feed = () => {
      const part = parts[next++];
      if (!part) { worker.terminate(); resolve(); return; }
      worker.once('message', row => {
        const target = results[part.index];
        for (const [key, value] of Object.entries(row)) target[key] = (target[key] ?? 0) + value * part.weight;
        feed();
      });
      worker.postMessage(part.job);
    };
    worker.on('error', reject);
    feed();
  })));
  return results;
}

/// Anfänger, Referenz und Ass. Der Kampfwert wird über alle drei gemittelt.
export const pilots = [
  { aimError: 0.045, cone: 0.998, range: 200, gain: 2.2, reaction: 1.2 }, { pilot: 'average' }, { pilot: 'ace' }];

/// Kampfwert gegenüber der ersten Zeile: geometrisches Mittel aus Abschüssen und Überlebenszeit.
/// Die Bezugszeile fliegt dreimal so oft, weil ihre Streuung in jedem Vergleich steckt.
export async function strength(rows, columns, { runs = 32, options = {} } = {}) {
  const results = await measure(columns.flatMap(column => rows.flatMap((row, r) =>
    pilots.map(pilot => ({ kind: 'arena', args: [{ ...column, ...row }, { ...options, ...pilot }], runs: r ? runs : 3 * runs })))));
  return columns.map((_, c) => rows.map((_, r) => {
    const at = (row, p) => results[(c * rows.length + row) * pilots.length + p];
    const gain = p => Math.log(at(r, p).kills / at(0, p).kills * at(r, p).time / at(0, p).time) / 2;
    return Math.exp(pilots.reduce((sum, _, p) => sum + gain(p) / pilots.length, 0));
  }));
}

const signed = value => `${value >= 1 ? '+' : '−'}${Math.abs(100 * (value - 1)).toFixed(0)} %`;
const percent = value => `${(100 * value).toFixed(0)} %`;
const table = (head, rows) => [head, head.map((_, i) => i ? '---:' : '---'), ...rows]
  .map(cells => `| ${cells.join(' | ')} |`).join('\n');

export const outfits = [
  ['Serie', {}],
  ['Lasermodul Stufe 3', { modules: [3, 0, 0] }],
  ['Schildmodul Stufe 3', { modules: [0, 3, 0] }],
  ['Rumpfmodul Stufe 3', { modules: [0, 0, 3] }],
  ['Alle drei Module Stufe 1', { modules: [1, 1, 1] }],
  ['Alle drei Module Stufe 3', { modules: [3, 3, 3] }],
  ['Waffenforschung (Optik, Kühlung)', { techs: [0, 1, 2] }],
  ['Waffenforschung mit Kryo-Kit', { techs: [0, 1, 2], kit: 10 }],
  ['Schutzforschung (Spulen, Siphon, Panzer)', { techs: [5, 6, 7] }],
  ['Alle Module und beide Forschungen', { modules: [3, 3, 3], techs: [0, 1, 2, 5, 6, 7] }],
  ['Können Rang 1', { pilot: 1 }],
  ['Können Rang 2', { pilot: 2 }],
  ['Können Rang 3', { pilot: 3 }],
  ['Auto-Turret', { turret: true }],
  ['Auto-Turret mit Fixer Rang 3', { turret: true, fixer: 3 }],
  ['Notfall-Täuschkörper', { decoys: true }],
  ['Hüllen-Naniten', { nanites: true }],
  ['Overdrive-Kondensator', { kit: 9 }],
];

/// Was jeder Ausbau dem Serienschiff bringt. Der Sturmfalke hält die Probe schon ab Werk
/// bis zum Zeitlimit durch und lässt sich so nicht messen.
async function progression(columns = [0, 1, 2, 3, 5]) {
  const values = await strength(outfits.map(([, outfit]) => outfit), columns.map(hull => ({ hull })));
  return table(['Ausbau', ...columns.map(hull => names[hull])],
    outfits.slice(1).map(([name], i) => [name, ...values.map(column => signed(column[i + 1]))]));
}

async function ships() {
  const levels = [stages[0], stages[3]], rivals = [0, 1, 2, 3];
  const outfit = (hull, { modules, techs }) => ({ hull, modules, techs });
  const wins = await measure(levels.flatMap(stage => names.flatMap((_, hull) => rivals.map(rival =>
    ({ kind: 'duel', args: [outfit(hull, stage), outfit(rival, stage)], runs: 100 })))));
  // Wellen alle 9 s, damit auch die Flottenschiffe an ihre Grenze kommen.
  const [value] = await strength(names.map((_, hull) => ({ hull })), [{}], { runs: 15, options: { every: 9, limit: 300 } });
  const score = (s, hull, i) => hull === rivals[i] ? '–' : percent(wins[(s * names.length + hull) * rivals.length + i].win);
  return [
    'Serie: Siege der Zeile gegen die Spalte im Laborduell (Türme aktiv) und Kampfwert gegen Piraten',
    table(['Schiff', ...rivals.map(hull => names[hull]), 'Piraten'],
      names.map((name, hull) => [name, ...rivals.map((_, i) => score(0, hull, i)), value[hull].toFixed(2)])),
    'Alle Module und volle Forschung, ohne Können',
    table(['Schiff', ...rivals.map(hull => names[hull])],
      names.map((name, hull) => [name, ...rivals.map((_, i) => score(1, hull, i))])),
  ].join('\n\n');
}

if (!isMainThread) {
  try { setPriority(constants.priority.PRIORITY_BELOW_NORMAL); } catch { /* nur Rücksicht auf andere Programme */ }
  parentPort.on('message', job => parentPort.postMessage(range(job)));
} else if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const [report, list] = process.argv.slice(2);
  console.log(await (report === 'schiffe' ? ships() : progression(list?.split(',').map(Number))));
}
