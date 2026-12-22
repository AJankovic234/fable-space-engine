// Browser, Worker und Tests verwenden dieselben festen Physikschritte.
import { create, step, dt, duration } from '../../build/Game/Training/CombatLab.js';

export const styles = ['Klassisch','Offensiv','Defensiv','Adaptiv'];
export const maxTicks = Math.round(duration / dt);
export const seconds = ticks => ticks * dt;
export const seedAt = (seed, index) => ((seed + 2 * Math.floor(index / 2)) % 10000000) ^ (index & 1);
export const accuracy = stats => stats.Shots ? stats.Hits * 100 / stats.Shots : 0;
export const missiles = ['Keine','Abfangrakete','Abfangrakete Mk II','Späherrakete','Schwerer Torpedo','Sporentorpedo'];
export const statFields = ['Shots','Hits','Damage','Missiles','MissileHits','MissileDamage','Flares','Diverted',
  'ShieldBreaks','Disabled','Intercepts'];
// Was in den letzten zehn Sekunden vor dem Zeitlimit noch geschah.
export const reasons = ['','Kein Schuss in den letzten 10 s','Keine Treffer in den letzten 10 s',
  'Kein Hüllenschaden in den letzten 10 s','Schlagabtausch bis zum Schluss'];
const closing = Math.round(10 / dt);

export function timeoutReason(s) {
  if (s.Outcome !== 3 || s.Tick < maxTicks) return 0;
  const cutoff = s.Tick - closing;
  return s.LastShot <= cutoff ? 1 : s.LastHit <= cutoff ? 2 : s.LastHull <= cutoff ? 3 : 4;
}

export function simulate(config) {
  const state = create(config);
  while (!state.Outcome) step(state);
  return result(state);
}

export function result(s) {
  const copy = stats => Object.fromEntries(statFields.map(key => [key, stats[key]]));
  return { seed: s.Config.Seed, ticks: s.Tick, outcome: s.Outcome, reason: timeoutReason(s),
    blue: copy(s.BlueStats), red: copy(s.RedStats) };
}

export function summarize(rows) {
  function side(key, outcome) {
    const total = { wins: 0, ...Object.fromEntries(statFields.map(field => [field, 0])) };
    for (const row of rows) {
      if (row.outcome === outcome) total.wins++;
      for (const field of statFields) total[field] += row[key][field] || 0;
    }
    return total;
  }
  const blue = side('blue', 1), red = side('red', 2);
  return { blue, red, draws: rows.length - blue.wins - red.wins,
    expired: rows.filter(row => row.reason > 0).length,
    mean: seconds(rows.reduce((sum,row) => sum + row.ticks,0)) / Math.max(1,rows.length) };
}

export class Playback {
  constructor(config) {
    this.state = create(config);
    this.paused = false;
    this.elapsed = 0;
  }

  advance(delta, speed, onStep) {
    if (this.paused || this.state.Outcome) return;
    this.elapsed += Math.min(0.1, Math.max(delta, 0)) * speed;
    while (this.elapsed + 1e-10 >= dt && !this.state.Outcome) {
      this.elapsed -= dt;
      step(this.state);
      onStep();
    }
    if (this.state.Outcome) this.paused = true;
  }

  single(onStep) {
    this.paused = true;
    this.elapsed = 0;
    if (!this.state.Outcome) {
      step(this.state);
      onStep();
    }
  }

  // Keine gespeicherten Posen. Auch nach einem Rücksprung rechnen beide
  // Piloten ab demselben Startwert mit denselben Steuerbefehlen weiter.
  seek(tick) {
    this.paused = true;
    this.elapsed = 0;
    if (tick < this.state.Tick) this.state = create(this.state.Config);
    while (this.state.Tick < tick && !this.state.Outcome) step(this.state);
  }
}
