// Nach dem Fable-Build: node tools/faction-ai.mjs [Läufe je Aufstellung] [JSON-Datei oder -] [nur diese Fraktion]
// Fliegt die echten Aufstellungen von AETHER, Nox und den Marauder gegen den Skript-Piloten
// aus tests/combat-sim.mjs und misst, wie sich die Verbände im Gefecht verhalten.
import { Worker, isMainThread, parentPort, workerData } from 'node:worker_threads';
import { availableParallelism } from 'node:os';
import { writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

/// Was die Doktrin den Piloten aufträgt, nach AiManeuver.
const duties = { Linie: 1, 'ohne Befehl': 13, Köder: 14, Umgehen: 15, Falle: 16, Deckung: 8, Schleichen: 17, Abtauchen: 18 };
const S = 1, G = 2, B = 3, X = 5, F = 6, M = 7, C = 8;
export const scenarios = [
  ...[1, 2, 3, 4, 5, 6].map(wave => ({ faction: 'AETHER', name: `Mission ${wave}`, wave })),
  ...[[S, S], [S, G], [X, S], [S, S, G], [X, S, B], [S, G, S, G]].flatMap((roles, i) =>
    [0, 1].map(prize => ({ faction: 'Nox', name: `Gruppe ${i + 1}, ${prize ? 'volle' : 'leere'} Fracht`, roles, prize }))),
  ...[[F, M], [C, F], [F, M, F], [F, C, M]].map((roles, i) => ({ faction: 'Marauder', name: `Versteck ${i + 1}`, roles })),
];

async function fly({ scenario, seed }) {
  const sims = await import('../tests/combat-sim.mjs');
  const AI = await import('../build/Game/Combat/AI.js');
  const profiles = await import('../build/Game/Combat/EnemyProfiles.js');
  // Mit eigenen Nox-Rümpfen, sobald der Build sie kennt.
  const configure = profiles.EnemyProfiles_configureEncounter ?? profiles.EnemyProfiles_configureForFaction;
  const { campaign } = await import('../build/Game/Combat/PilotPersonality.js');
  const { decide, create: createSquadron } = await import('../build/Game/Combat/Squadron.js');
  const { Salvage_create } = await import('../build/Game/Economy/Salvage.js');
  const { TradeSystem_createCargo: createCargo } = await import('../build/Game/Economy/TradeSystem.js');
  const { sites } = await import('../build/Game/Missions/Marauders.js');
  const { Vec3, QuatModule_forward: forward, QuatModule_lookRotation: look } = await import('../build/Engine/Math/Math3D.js');
  const { ShipModule_reset: resetShip } = await import('../build/Engine/Physics/ShipState.js');
  const { AsteroidFieldModule_add: rock } = await import('../build/Engine/Physics/AsteroidField.js');
  const { SectorFields_debris: debris } = await import('../build/Universe/Shared/SectorFields.js');
  const { lair } = await import('../build/Game/Combat/CombatDoctrine.js');
  const { Turret_clearShot: clearShot } = await import('../build/Game/Combat/Turret.js');
  const { QuatModule_up: up } = await import('../build/Engine/Math/Math3D.js');
  const { vec, DT, stateName } = sims;

  const cargo = createCargo(24);
  if (scenario.prize) cargo.Quantities[2] = 8;
  const pickups = Salvage_create(64);
  const squadron = createSquadron(16);
  const nox = scenario.faction === 'Nox', marauder = scenario.faction === 'Marauder';
  const advance = nox ? (w, b, dt) => AI.AI_raid(w, b, cargo, dt)
    : marauder ? (w, b, dt) => AI.AI_ambushArmed(w, b, undefined, dt) : AI.AI_update;

  // Messwerte
  const m = { shots: 0, rear: 0, side: 0, front: 0, above: 0, below: 0, openings: 0, under: 0, ships: 0, hidden: 0, unseen: 0, volleys: 0, joint: 0, range: 0, alive: 0, evade: 0, quiet: 0,
    spread: 0, spreadN: 0, retreats: 0, surrendered: 0, pressure: 0, cover: 0, labels: {} };
  const lastShot = Array(16).fill(-9), lastState = Array(16).fill(''), history = [];
  const covered = Array(16).fill(false), opened = Array(16).fill(false);
  function watch(sim) {
    const { world, brains } = sim, p = world.Player;
    const nose = forward(p.Rotation), top = up(p.Rotation);
    const look = Math.round(sim.time / DT) % 12 === 0;
    let living = [];
    if (look && world.Asteroids.Count) {
      // Der Skript-Pilot jagt nur, was er sieht. Ist alles verdeckt, fliegt er geradeaus weiter.
      const seen = world.Enemies.map((e, i) => e.Alive && clearShot(world, p.Position, e.Position) ? vec.len(vec.sub(e.Position, p.Position)) : Infinity);
      const best = seen.indexOf(Math.min(...seen)), blind = seen[best] === Infinity;
      if (!blind && sim.target >= 0 && seen[sim.target] === Infinity) sim.target = best;
      sim.options.passive = blind;
      if (blind) Object.assign(p.Controls, { Pitch: 0, Yaw: 0, Roll: 0, Throttle: 0.8, Boost: false });
    }
    world.Enemies.forEach((e, i) => {
      if (!e.Alive) return;
      const to = vec.sub(e.Position, p.Position), d = vec.len(to);
      const bearing = vec.dot(nose, to) / Math.max(d, 1e-3);
      living.push(to);
      const height = vec.dot(top, to) / Math.max(d, 1e-3);
      if (look && world.Asteroids.Count) covered[i] = !clearShot(world, p.Position, e.Position);
      if (covered[i]) m.hidden += DT;
      m.alive += DT; m.range += d * DT;
      const label = brains[i].Maneuver; m.labels[label] = (m.labels[label] ?? 0) + DT;
      const state = stateName(brains[i]);
      if (state === 'Evade') { m.evade += DT; if (lastState[i] !== 'Evade') m.retreats++; }
      lastState[i] = state;
      const fired = e.FireCooldown > 0 && e.FireCooldown >= e.FireInterval - DT * 1.5;
      if (fired) {
        if (!opened[i]) { opened[i] = true; m.openings++; if (height < -0.35) m.under++; }
        if (height > 0.5) m.above++; if (height < -0.5) m.below++;
        m.shots++; m[bearing < -0.35 ? 'rear' : bearing < 0.5 ? 'side' : 'front']++;
        if (sim.time - lastShot[i] > 1.2) {
          m.volleys++;
          if (history.some(h => h.i !== i && sim.time - h.t < 0.8)) m.joint++;
          history.push({ i, t: sim.time }); if (history.length > 24) history.shift();
        }
        lastShot[i] = sim.time;
      } else if (sim.time - lastShot[i] > 6) m.quiet += DT;
    });
    if (living.length > 1) {
      let sum = 0, n = 0;
      for (let i = 0; i < living.length; i++) for (let j = i + 1; j < living.length; j++) {
        sum += Math.acos(Math.max(-1, Math.min(1, vec.dot(living[i], living[j]) / (vec.len(living[i]) * vec.len(living[j]))))); n++;
      }
      m.spread += sum / n * DT; m.spreadN += DT;
    }
    // Wie Main: Systemschäden und Staffelbefehle gelten in jedem Handels- und Missionsgefecht.
    p.Systems.Enabled = true;
    world.Enemies.forEach(e => { if (e.Alive) e.Systems.Enabled = true; });
    const before = world.Enemies.map(e => e.Alive);
    decide(squadron, world, brains, pickups, nox, false);
    world.Enemies.forEach((e, i) => { if (before[i] && !e.Alive) m.surrendered++; });
  }

  let sim, result;
  if (scenario.wave) {
    result = sims.stage(scenario.wave, { seed, dodge: true, limitSeconds: 240, onStep: s => watch(s) });
    sim = result.sim;
  } else {
    sim = sims.createSim({ seed, dodge: true, advance });
    const { world, brains } = sim;
    world.SectorIndex = seed % 9;
    // Der Überfallpunkt liegt in einem Trümmerfeld.
    if (nox) debris(world.Asteroids, seed % 9, world.Player.Position, world.Player.Rotation, 7000 + seed);
    if (marauder) {
      // Der Spieler löst die Falle in 360 m Abstand aus und kann aus jeder Richtung kommen, auch etwas höher oder tiefer.
      const kind = r => [...r].sort().join(), pool = Array.from({ length: 11 }, (_, k) => sites(k)).flat().filter(h => kind(h.Roster) === kind(scenario.roles));
      const site = pool[seed % pool.length], yaw = seed * 2.39996, tilt = ((seed * 7) % 11 - 5) / 20;
      scenario = { ...scenario, roles: site.Roster, berths: site.Berths.map(b => {
        const o = vec.sub(b, site.Center);
        return new Vec3(o.X * Math.cos(yaw) + o.Z * Math.sin(yaw), o.Y + Math.sin(tilt) * 359, o.Z * Math.cos(yaw) - o.X * Math.sin(yaw) - Math.cos(tilt) * 359);
      }) };
      // Nur etwa jedes dritte echte Versteck liegt im Geröll, die anderen im freien Raum.
      for (let i = 0; i < (seed % 3 ? 0 : 9); i++) {
        const a = i * 2.4 + seed, r = 120 + 34 * i;
        rock(world.Asteroids, Math.sin(a) * r, ((i * 53 + seed * 17) % 120) - 60, -330 + Math.cos(a) * r, 0, 0, 0, 26 + (i * 7) % 18, 0, 1, 0, 0, 0, 0.5, 0.5, 0.5, i % 8);
      }
    }
    scenario.roles.forEach((role, i) => {
      const enemy = world.Enemies[i];
      const angle = i * 2.39996 + seed * 0.7;
      const at = marauder ? vec.add(world.Player.Position, scenario.berths[i])
        : lair?.(world, world.Player, Int32Array.from(scenario.roles), i) ?? vec.add(world.Player.Position, new Vec3(Math.sin(angle) * 0.9, ((seed * 7 + i * 3) % 9 - 4) / 20, -0.7 - Math.abs(Math.cos(angle)) * 0.5), 340);
      configure(enemy, role, seed % 4, false, nox);
      resetShip(enemy, at, look(vec.sub(world.Player.Position, at), new Vec3(0, 1, 0)));
      brains[i].Role = role;
      AI.AI_reset(brains[i], enemy, world.Player.Position);
      campaign(brains[i].Personality, role, world.SectorIndex, i);
    });
    sim.hook = watch;
    sims.run(sim, 150, s => !s.world.Player.Alive || s.world.Enemies.every(e => !e.Alive));
    result = sims.summary(sim);
  }
  m.ships = scenario.wave ? 0 : scenario.roles.length;
  return { ...m, time: result.time, won: result.won, dead: result.playerDead, damage: result.damageTaken, hits: sim.stats.enemyHits, bolts: sim.stats.enemyShots };
}

if (!isMainThread) {
  const out = [];
  for (const job of workerData) out.push({ faction: job.scenario.faction, name: job.scenario.name, ...await fly(job) });
  parentPort.postMessage(out);
} else if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const count = Number(process.argv[2] ?? 12);
  const jobs = scenarios.filter(s => !process.argv[4] || s.faction === process.argv[4]).flatMap(scenario => Array.from({ length: count }, (_, seed) => ({ scenario, seed })));
  const lanes = Math.max(1, Math.min(6, availableParallelism() - 4));
  const parts = Array.from({ length: lanes }, (_, k) => jobs.filter((_, i) => i % lanes === k));
  const rows = (await Promise.all(parts.map(part => new Promise((resolve, reject) => {
    const worker = new Worker(fileURLToPath(import.meta.url), { workerData: part });
    worker.once('message', resolve); worker.once('error', reject);
  })))).flat();
  const sum = (list, key) => list.reduce((a, r) => a + r[key], 0);
  const table = (list) => {
    const alive = sum(list, 'alive'), shots = sum(list, 'shots') || 1, volleys = sum(list, 'volleys') || 1;
    return {
      Läufe: list.length, Siege: Math.round(100 * list.filter(r => r.won).length / list.length) + ' %',
      Dauer: +(sum(list, 'time') / list.length).toFixed(1), Schaden: +(sum(list, 'damage') / list.length).toFixed(0),
      'aus dem Heck': Math.round(100 * sum(list, 'rear') / shots) + ' %', Flanke: Math.round(100 * sum(list, 'side') / shots) + ' %',
      vorn: Math.round(100 * sum(list, 'front') / shots) + ' %',
      oben: Math.round(100 * sum(list, 'above') / shots) + ' %', unten: Math.round(100 * sum(list, 'below') / shots) + ' %',
      'kam zum Schuss': Math.round(100 * sum(list, 'openings') / (sum(list, 'ships') || Infinity)) + ' %',
      'Auftakt unten': Math.round(100 * sum(list, 'under') / (sum(list, 'openings') || 1)) + ' %',
      verdeckt: Math.round(100 * sum(list, 'hidden') / alive) + ' %',
      gemeinsam: Math.round(100 * sum(list, 'joint') / volleys) + ' %', Abstand: Math.round(sum(list, 'range') / alive),
      Streuung: Math.round(sum(list, 'spread') / Math.max(1e-3, sum(list, 'spreadN')) * 57.3) + '°',
      'Salven/min': +(60 * volleys / alive).toFixed(1), Absetzen: Math.round(100 * sum(list, 'evade') / alive) + ' %',
      'Trefferquote': Math.round(100 * sum(list, 'hits') / Math.max(1, sum(list, 'bolts'))) + ' %', still: Math.round(100 * sum(list, 'quiet') / alive) + ' %',
    };
  };
  const by = (key) => Object.fromEntries([...new Set(rows.map(r => r[key]))].map(k => [k, table(rows.filter(r => r[key] === k))]));
  console.table(by('faction'));
  console.table(by('name'));
  // Anteil der Flugzeit in den Verbandsaufgaben.
  console.table(Object.fromEntries([...new Set(rows.map(r => r.faction))].map(f => {
    const list = rows.filter(r => r.faction === f), alive = sum(list, 'alive');
    return [f, Object.fromEntries(Object.entries(duties).map(([name, id]) =>
      [name, (100 * list.reduce((a, r) => a + (r.labels[id] ?? 0), 0) / alive).toFixed(1) + ' %']))];
  })));
  if (process.argv[3] && process.argv[3] !== '-') writeFileSync(process.argv[3], JSON.stringify(rows));
}
