// Nach dem Fable-Build: node tools/personality-balance.mjs [Startwert] [Seeds] [JSON-Datei]
import { writeFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
import { AI_createBrain, AI_reset, AI_update } from '../build/Game/Combat/AI.js';
import { create, dt } from '../build/Game/Training/CombatLab.js';
import { step as Physics_step } from '../build/Engine/Physics/Physics.js';
import { name, set$ as setPersonality } from '../build/Game/Combat/PilotPersonality.js';
import { proficiency } from '../build/Game/Progression/PilotSkill.js';
import { Rng } from '../build/Engine/Rendering/ProceduralMeshes.js';
import { maxTicks, seedAt } from '../src/UI/lab-run.js';

const blue = 0, red = 1, scout = 1;
const kinds = [0, 1, 2, 3, 4];
const alive = ship => ship.Alive;
const hp = ship => ship.Hull + ship.Shield;

// AI.update steuert jeweils world.Enemies. Beide Ansichten lesen dieselben Schiffe
// und Geschosse. Ein gemeinsamer KI-Zufall entkoppelt die Manöver von VFX-Ziehungen.
function controller(world, rng, pilots, targets, exposed) {
  const ships = pilots.map(p => p.Ship);
  const view = { ...world, Rng:rng, Enemies:ships, Player:targets[0].Ship, Wingman:targets[1]?.Ship };
  const brains = pilots.map(({ Ship:ship, Skill, Style, Phase }, i) => {
    if (i === 1) ship.Hull = 0.65 * ship.MaxHull;
    if (i === 1 || exposed) {
      ship.Shield = 0;
      ship.ShieldDelay = ship.ShieldRechargeDelay;
    }
    const brain = AI_createBrain(i);
    brain.Role = scout;
    brain.Skill = proficiency(Skill);
    brain.Style = Style;
    brain.Phase = Phase;
    AI_reset(brain, ship, view.Player.Position);
    return brain;
  });
  return {
    ships, personality:brains[0].Personality,
    fly() {
      view.Time = world.Time;
      AI_update(view, brains, dt);
    }
  };
}

function fight(side, Seed, exposed, color, kind) {
  const { World:world, Blue, Red, BlueStats, RedStats } = create({ Blue:side, Red:side, Seed });
  const rng = new Rng(Math.imul(Seed >>> 1, -1640531535) ^ 0x93d75411);
  const teams = [controller(world,rng,Blue,Red,exposed), controller(world,rng,Red,Blue,exposed)];
  const first = world.LaserTrial.EnemiesFirst ? red : blue;
  const pilot = teams[color];
  setPersonality(pilot.personality, kind);
  const ships = [...teams[blue].ships, ...teams[red].ships];
  const previous = ships.map(hp), damage = ships.map(() => 0);
  let ticks = 0, moves = 0, active = 0, moving = false;
  while (ticks < maxTicks && teams.every(t => t.ships.some(alive))) {
    world.Events.length = 0;
    teams[first].fly();
    teams[1-first].fly();
    const now = pilot.ships[0].Alive && pilot.personality.Move !== 0;
    if (now && !moving) moves++;
    if (now) active++;
    moving = now;
    Physics_step(world, dt);
    ticks++;
    // Effektiver Verlust je Schiff inkl. Kollisionen, ohne Startschaden.
    // Schildregeneration in späteren Ticks hebt alte Treffer nicht auf.
    for (let i=0; i<ships.length; i++) {
      const current = hp(ships[i]);
      damage[i] += Math.max(0, previous[i] - current);
      previous[i] = current;
    }
  }
  const stats = [BlueStats, RedStats];
  function perspective(team) {
    const own = teams[team].ships, other = teams[1-team].ships;
    const offset = team * side.Count;
    const win = own.some(alive), loss = other.some(alive);
    return {
      wins:+(win && !loss), losses:+(!win && loss), draws:+(win === loss), timeouts:+(win && loss),
      activated:+(active > 0), activatedFull:+(active > 0 && !exposed), moves,
      activeSeconds:active * dt, duration:ticks * dt,
      shots:stats[team].Shots, hits:stats[team].Hits,
      laserDamage:stats[team].Damage, laserTaken:stats[1-team].Damage,
      pilotDamage:damage[offset], mateDamage:own[1] ? damage[offset+1] : null,
      mateSurvived:own[1] ? +own[1].Alive : null
    };
  }
  // Nur Standard wird aus beiden Blickwinkeln gewertet.
  return kind === 0 ? [perspective(blue),perspective(red)] : perspective(color);
}

const counts = new Set(['wins','losses','draws','timeouts','activated','activatedFull','moves','mateSurvived']);
function summarize(rows) {
  const result = { fights:rows.length };
  for (const key of Object.keys(rows[0])) {
    if (rows[0][key] === null) result[key] = null;
    else {
      const total = rows.reduce((sum,row) => sum + row[key], 0);
      result[key] = counts.has(key) ? total : total / rows.length;
    }
  }
  return result;
}

// Jede Startlage hat eine Kontrolle und vier Typen auf je zwei Farben.
// Damit kann keine feste Farb- oder Reihenfolgepräferenz einen Typ bevorzugen.
export function comparePersonalities(side, seeds) {
  const rows = kinds.map(() => []);
  const control = [[],[]];
  const label = { hull:side.Hull, kit:side.Kit, scenario:side.Count === 1 ? 'solo' : 'wing' };
  for (const [i,seed] of seeds.entries()) {
    const exposed = (i & 2) !== 0;
    const standard = fight(side,seed,exposed,blue,0);
    for (const color of [blue,red]) {
      control[color].push(standard[color]);
      rows[0].push(standard[color]);
      for (const kind of kinds.slice(1)) rows[kind].push(fight(side,seed,exposed,color,kind));
    }
  }
  return {
    groups:kinds.map(kind => ({ ...label, kind, name:name(kind), ...summarize(rows[kind]) })),
    control:{ ...label, blue:summarize(control[blue]), red:summarize(control[red]) }
  };
}

export function runPersonalities({ start=2602, pairs=20 }={}) {
  if (!Number.isInteger(start) || start < 0 || start > 9999999 ||
      !Number.isInteger(pairs) || pairs < 4 || pairs > 10000000 || pairs % 4) {
    throw new Error('Startwert 0 bis 9999999 und positive, durch vier teilbare Seed-Anzahl angeben.');
  }
  const seeds = Array.from({length:pairs}, (_,i) => seedAt(start,i));
  const result = { start, seeds, simulations:0, groups:[], controls:[] };
  for (const [Hull,Kit] of [[0,0],[5,5]]) for (const Count of [1,2]) {
    const side = { Hull, Kit, Count, Skill:1, Style:0 };
    const { groups, control } = comparePersonalities(side,seeds);
    result.simulations += seeds.length * (1 + 2 * (kinds.length - 1));
    result.groups.push(...groups);
    result.controls.push(control);
  }
  return result;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const [start=2602, pairs=20, out] = process.argv.slice(2);
  const json = JSON.stringify(runPersonalities({ start:Number(start), pairs:Number(pairs) }),null,2) + '\n';
  if (out) writeFileSync(out,json);
  else process.stdout.write(json);
}
