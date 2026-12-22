import { bedarf, ep, regeln, wiederholbar } from "../Game/Progression/experience.js";
import { talents, trees } from "../Game/Progression/talents.js";

export const gates = [0, 3, 8, 14, 22];
export const byId = Object.fromEntries(talents.map(node => [node.id, node]));
const points = levels => Object.values(levels).reduce((total, n) => total + n, 0);

// Local example pilots only. Neither progress nor planned levels refer to a live pilot.
export function preview(sectors, profile = "example") {
  const cap = Math.max(...sectors.map(s => regeln.band(s.DangerLevel)[1])) + regeln.hoechstrangAbstand;
  const example = profile === "example", veteran = profile === "veteran";
  const rank = veteran ? cap : example ? 14 : 1;
  let total = example ? 240 : 0;
  for (let i = 1; i < rank; i++) total += bedarf(i);
  return {
    cap, total, relics: veteran ? sectors.length : example ? 3 : 0,
    trials: veteran ? [8000, 40, 15] : example ? [5200, 23, 6] : [0, 0, 0],
    heavy: veteran ? 5 : example ? 2 : 0,
    learned: example ? { h1: 5, h2: 2, h3: 1, p1: 3 } : {},
    pending: {},
  };
}

export function progress(state) {
  let rank = 1, start = 0;
  while (rank < state.cap && state.total >= start + bedarf(rank)) {
    start += bedarf(rank++);
  }
  const passed = [state.trials[0] >= 8000, state.trials[1] >= 40 && state.heavy >= 5, state.trials[2] >= 15];
  const budget = rank + state.relics + passed.filter(Boolean).length;
  const pending = points(state.pending);
  return { rank, xp: state.total - start, need: rank === state.cap ? 0 : bedarf(rank),
    passed, budget, pending, free: budget - points(state.learned) - pending };
}

export function award(state, sector, activity) {
  return ep(wiederholbar[activity].em, regeln.band(sector.DangerLevel), progress(state).rank);
}

export const level = (state, id) => (state.learned[id] ?? 0) + (state.pending[id] ?? 0);
export const invested = (state, tree, tier = Infinity) => talents.reduce((sum, node) =>
  node.tree === tree && node.tier < tier ? sum + level(state, node.id) : sum, 0);

export function blockers(state, node, stats = progress(state)) {
  const reasons = [];
  if (node.requires) reasons.push(`Geplant für ${node.requires}`);
  const missing = gates[node.tier - 1] - invested(state, node.tree, node.tier);
  if (missing > 0) reasons.push(`Noch ${missing} TP in den Ebenen darüber`);
  if (node.prev.length && !node.prev.some(id => level(state, id))) {
    reasons.push(node.prev.map(id => byId[id].name).join(" oder ") + " auf Stufe 1");
  }
  if (node.master) {
    if (!stats.passed[node.tree]) reasons.push(trees[node.tree].trial + " abschließen");
    const other = talents.find(t => t.master && t.tree === node.tree && t !== node);
    if (level(state, other.id)) reasons.push(other.name + " bereits gewählt");
  }
  return reasons;
}

export function canAdd(state, node, stats = progress(state)) {
  return stats.free > 0 && level(state, node.id) < node.max && !blockers(state, node, stats).length;
}

export function changePlan(state, node, delta) {
  if (delta === 1) {
    if (!canAdd(state, node)) return false;
  } else if (delta === -1) {
    if (!state.pending[node.id]) return false;
    const trial = { ...state, pending: { ...state.pending, [node.id]: state.pending[node.id] - 1 } };
    const stats = progress(trial);
    if (talents.some(t => level(trial, t.id) && blockers(trial, t, stats).length)) return false;
  } else return false;
  state.pending[node.id] = (state.pending[node.id] ?? 0) + delta;
  return true;
}

export function finishPlan(state, confirm) {
  if (confirm) {
    for (const id of Object.keys(state.pending)) state.learned[id] = level(state, id);
  }
  state.pending = {};
}
