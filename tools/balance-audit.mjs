// Hauptläufe beobachten, für die Reparaturversuche nur die Timer nach einem Treffer ändern.
import { create, dt, step } from '../build/Game/Training/CombatLab.js';
import { names } from '../build/Game/Flight/FlightSystems.js';
import { maxTicks, result, seconds, summarize } from '../src/UI/lab-run.js';

const all = names.length;
const twoSeconds = Math.round(2 / dt);
// Beide Seiten zusammen. Pro Schiff zählt nur der erste Schildbruch.
function observeTempo(pilots, tick, tempo) {
  for (const p of pilots) {
    const ship = p.ship;
    if (!p.broken && ship.Shield <= 0) {
      p.broken = tick;
      tempo.breaks++;
    }
    if (!p.broken || !ship.Alive) continue;
    if (tick - p.broken === twoSeconds) tempo.survivedTwoSeconds++;
    if (!p.recovered && ship.Shield >= ship.MaxShield * 0.1) {
      p.recovered = true;
      p.lastShot = ship.LastLaserAt;
      tempo.recovered++;
    }
    if (p.recovered && !p.reengaged && ship.LastLaserAt > p.lastShot) {
      tempo.reengaged++;
      p.reengaged = true;
    }
  }
}

function duel(config, { down, repair, tempo, observe }) {
  const state = create(config);
  const pilots = tempo && [...state.Blue,...state.Red].map(p=>({ ship:p.Ship, broken:0, recovered:false }));
  while (!state.Outcome) {
    step(state);
    if (observe) observe(state);
    if (tempo) observeTempo(pilots, state.Tick, tempo);
    // Ein Ausfall im letzten Schritt kann die Steuerung nicht mehr beeinflussen.
    if (state.Outcome || (!down && repair === undefined)) continue;
    for (const { Ship } of state.Blue) {
      if (!Ship.Alive) continue;
      const faults = Ship.Systems.Faults;
      if (down) {
        let any = false;
        for (let i=0; i<faults.length; i++) {
          if (faults[i] > 0) { down[i]++; any = true; }
        }
        if (any) down[all]++;
      } else if (repair === all) faults.fill(0);
      else faults[repair] = 0;
    }
  }
  return { ...result(state), timeout: state.Outcome === 3 && state.Blue.some(p => p.Ship.Alive) };
}

// M2.1: Den Schlussabschnitt aller Zeitlimits im ursprünglichen Flug messen.
// Bei einem Doppelausfall am letzten Tick gibt es keinen überlebenden Piloten.
export function baselineSeries(Blue, Red, seeds) {
  const cutoff = maxTicks - Math.round(10 / dt);
  const runs = seeds.map(Seed => {
    let impacts = 0, shots = 0, hits = 0, hull = 0, finish;
    function observe(s) {
      for (const event of s.World.Events) {
        if (event.cases()[event.tag] === 'CollisionImpact') impacts++;
      }
      if (s.Tick !== cutoff && s.Tick !== maxTicks) return;
      const pilots = [...s.Blue, ...s.Red];
      const totalHull = pilots.reduce((sum, p) => sum + p.Ship.Hull, 0);
      const totalShots = s.BlueStats.Shots + s.RedStats.Shots;
      const totalHits = s.BlueStats.Hits + s.RedStats.Hits;
      if (s.Tick === cutoff) {
        shots = totalShots;
        hits = totalHits;
        hull = totalHull;
      } else {
        const alive = side => side.filter(p => p.Ship.Alive).length;
        finish = { blue:alive(s.Blue), red:alive(s.Red), shots:totalShots-shots,
          hits:totalHits-hits, hullLost:hull-totalHull };
      }
    }
    const row = duel({ Blue, Red, Seed }, { observe });
    return { ...row, impacts, finish:row.timeout ? finish : undefined };
  });
  const expired = runs.filter(r => r.timeout).map(r => r.finish);
  return { fights:runs.length, ...summarize(runs), timeouts:expired.length,
    collisions:runs.filter(r => r.impacts > 0).length,
    finalTenSeconds:closingStats(expired), runs };
}

export function closingStats(finishes) {
  return {
    oneOnOne:finishes.filter(f => f.blue === 1 && f.red === 1).length,
    noShots:finishes.filter(f => !f.shots).length,
    noHits:finishes.filter(f => !f.hits).length,
    noHullLoss:finishes.filter(f => f.hullLost === 0).length
  };
}

export function auditSeries(Blue, Red, seeds, checkSystems = false) {
  const tempo = { breaks:0, survivedTwoSeconds:0, recovered:0, reengaged:0 };
  const systems = checkSystems ? [...names, 'ALLE'].map(name =>
    ({ name, affected:0, shipSeconds:0, gained:0, lost:0 })) : [];
  const rows = seeds.map(Seed => {
    const config = { Blue, Red, Seed };
    const down = checkSystems ? new Array(systems.length).fill(0) : undefined;
    const base = duel(config, {down,tempo});
    // Ohne Ausfall wäre der Lauf identisch. Nur betroffene Gefechte erneut fliegen.
    systems.forEach((system,i) => {
      if (!down[i]) return;
      system.affected++;
      system.shipSeconds += seconds(down[i]);
      const retry = duel(config, {repair:i});
      if (base.outcome !== 1 && retry.outcome === 1) system.gained++;
      if (base.outcome === 1 && retry.outcome !== 1) system.lost++;
    });
    return base;
  });
  tempo.short = rows.filter(r=>seconds(r.ticks) <= 5).length;
  tempo.long = rows.filter(r=>seconds(r.ticks) >= 30).length;
  return { fights: rows.length, ...summarize(rows), timeouts: rows.filter(r=>r.timeout).length, systems, tempo };
}
