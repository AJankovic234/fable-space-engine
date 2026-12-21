// Nach dotnet fable src -o build: node tools/defense-balance.mjs
import { pathToFileURL } from 'node:url';
import { studies as light } from '../build/FighterStudies.js';
import { studies as heavy } from '../build/HeavyFighterStudies.js';
import { studies as freighter } from '../build/FreighterStudies.js';
import { studies as corvette } from '../build/CorvetteStudies.js';
import { studyDefenses } from './study-defenses.mjs';
import { ShipCatalog_hulls as fleet, ShipCatalog_kits as kits, ShipCatalog_laser as laser,
  ShipCatalog_piercing as piercing, ShipCatalog_scatter as scatter, ShipCatalog_fireInterval as interval,
  ShipCatalog_rechargeDelay as delay } from '../build/ShipCatalog.js';
import { Research_hullPoints as hullPoints, Research_shieldPoints as shieldPoints,
  Research_laserMultiplier as optics, Research_fireIntervalMultiplier as cooling,
  Research_valid as valid } from '../build/Research.js';
import { resolveHit, kineticHit } from '../build/CombatCore.js';
import { ShipModule_createInterceptor as interceptor } from '../build/PhysicsAndPool.js';
import { EnemyProfiles_configure as configureEnemy } from '../build/EnemyProfiles.js';
import { Beam_fighter as fighterBeam } from '../build/Beam.js';
import { MissileProfiles_interceptor as missile, MissileProfiles_enhanced as mk2,
  MissileProfiles_torpedo as torpedo } from '../build/MissileProfiles.js';
import { aimedDamage, shieldDelay } from '../src/talents.js';
import { byId, changePlan, preview } from '../src/talent-preview.js';
import { Universe_sectors as sectors } from '../build/Universe.js';
import { bedarf } from '../src/experience.js';
import { simulate, summarize } from '../src/lab-run.js';

// Werftstudien bleiben außerhalb der Besitzmaske und der Spielstände.
const families = { light, heavy, freighter, corvette };
export const targets = [...fleet, ...studyDefenses.map(({family, code, hull, shield, rate}) => {
  const model = families[family].map(s => s.Model ?? s).find(m => m.Code === code);
  if (!model) throw new Error(`Unbekannter Entwurf ${family}/${code}`);
  return { Name: model.Name, BaseHull: hull, BaseShield: shield, ShieldRate: rate, family, code };
})];

// Beispielkäufe und TP-Verteilung. Der Rang selbst gibt keine Kampfpunkte.
function stage(rank, danger, modules, techs, aim, rhythm) {
  const pilot = preview(sectors, 'new');
  for (let i = 1; i < rank; i++) pilot.total += bedarf(i);
  for (const [id, count] of [['p2', aim], ['p5', rhythm]]) {
    for (let i = 0; i < count; i++) {
      if (!changePlan(pilot, byId[id], 1)) throw new Error(`Ungültiger Talentplan auf Rang ${rank}`);
    }
  }
  const research = { LabInstalled: techs.length > 0, Unlocked: techs.reduce((mask, id) => mask | (1 << id), 0) };
  if (!valid(research)) throw new Error(`Unvollständige Forschung auf Rang ${rank}`);
  return { rank, danger, modules, research, aim, rhythm };
}
export const stages = [
  stage(1, 2, 0, [], 0, 0),
  stage(10, 2, 1, [0,5], 3, 2),
  stage(20, 3, 2, [0,1,5,6,7], 5, 3),
  stage(40, 4, 3, [0,1,2,3,5,6,7], 5, 3),
];

export function defense(spec, { modules, research } = stages[0]) {
  return { hull: hullPoints(research, spec, modules), shield: shieldPoints(research, spec, modules) };
}

// Zwei Kutterrohre als feste Referenz. Schützenauge ersetzt die alte Pilotenausbildung.
export function volley(kit, { modules, research, aim } = stages[0]) {
  const raw = laser(fleet[0], kit, modules, false) * optics(research);
  return { damage: Math.fround(aimedDamage(raw, aim)), bolts: scatter(kit) ? 4 : 2,
    kinetic: kit === 12, pierces: piercing(kit), interval: interval(kit) * cooling(research) };
}

// Ungerichteter Schild, volle Treffer, keine Regeneration. Übertrag beim Bruch wie im Flug.
export function measure({ hull, shield }, { damage, bolts = 1, kinetic = false, pierces = false }) {
  const capacity = shield;
  let broken = shield ? null : 0;
  for (let count = 1; count <= 10000; count++) {
    for (let i = 0; i < bolts; i++) {
      const [absorbed, overflow] = kinetic ? kineticHit(null, shield, capacity, -1, damage)
        : resolveHit(null, shield, capacity, -1, pierces, damage);
      shield -= absorbed;
      hull -= overflow;
      if (shield <= 0 && broken === null) broken = count;
      if (hull <= 0) return { broken, lethal: count };
    }
  }
  throw new Error('Ziel mit dieser Waffenwirkung nicht zerstörbar');
}

const series = volley(0);
const pair = (target, gun) => {
  const { broken, lethal } = measure(target, gun);
  return `${broken ?? '–'}/${lethal}`;
};
const points = ({ hull, shield }) => `${hull}/${shield}`;
const number = n => Number(n.toFixed(2)).toLocaleString('de-DE');

export function report() {
  const rows = ['| Schiff | Hülle/Schild | Ladung/s | Serie | Plasma | Chen | Mk I | Mk II | Torpedo | Vollausbau H/S |',
    '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|'];
  for (const spec of targets) {
    const base = defense(spec);
    const hits = [series, volley(5), volley(12), ...[missile, mk2, torpedo].map(m => ({ damage: m.Damage }))];
    rows.push(`| ${spec.Name} | ${points(base)} | ${spec.ShieldRate} | ${hits.map(w => pair(base, w)).join(' | ')} | ${points(defense(spec, stages.at(-1)))} |`);
  }
  rows.push('', '| Rang | Module | Schützenauge/Schildtakt | Kutter H/S | Ladepause Serie/Relais (s) | Schaden/Bolzen | Salven gegen gleich ausgebauten Kutter |',
    '|---:|---:|---:|---:|---:|---:|---:|');
  for (const stage of stages) {
    const target = defense(fleet[0], stage), gun = volley(0, stage);
    const delays = [0, 3].map(kit => number(shieldDelay(delay(kit), stage.rhythm))).join('/');
    rows.push(`| ${stage.rank} | ${stage.modules} | ${stage.aim}/${stage.rhythm} | ${points(target)} | ${delays} | ${number(gun.damage)} | ${pair(target, gun)} |`);
  }
  rows.push('', '| Rang | Gefahr | Kanonenboot H/S | Kutter → Boot | Boot → Kutter | Kutter-Sollabstand (ms) |',
    '|---:|---:|---:|---:|---:|---:|');
  for (const stage of stages) {
    const enemy = interceptor();
    configureEnemy(enemy, 2, stage.danger - 1);
    const boat = { hull: enemy.MaxHull, shield: enemy.MaxShield };
    const gun = volley(0, stage), incoming = { bolts: 2, damage: Math.fround(enemy.LaserDamage) };
    rows.push(`| ${stage.rank} | ${stage.danger} | ${number(boat.hull)}/${number(boat.shield)} | ${pair(boat, gun)} | ${pair(defense(fleet[0], stage), incoming)} | ${number(1000 * gun.interval)} |`);
  }
  rows.push('', '| Kutterwaffe | Bolzen | Sollabstand (ms) | Kutter | Lastkahn | Sperber | Eisvogel | Sturmfalke | Sozialraupe |',
    '|---|---:|---:|---:|---:|---:|---:|---:|---:|');
  for (const kit of [0,2,4,5,6,9,10,11,12]) {
    const gun = volley(kit);
    rows.push(`| ${kit ? kits[kit].Name : 'Serienlaser'} | ${gun.bolts} × ${number(gun.damage)} | ${number(1000 * gun.interval)} | ${fleet.map(h => pair(defense(h), gun)).join(' | ')} |`);
  }
  const beam = fighterBeam(fleet[0].Laser);
  const exposure = fleet.map(h => number(h.BaseShield / beam.ShieldDps + h.BaseHull / beam.HullDps));
  rows.push(`| Laborstrahl · reine Kontaktzeit (s) | – | – | ${exposure.join(' | ')} |`);
  return rows.join('\n');
}

function lab() {
  const side = (Hull, Kit) => ({ Hull, Kit, Skill:1, Style:0, Count:1 });
  const rows = ['| Gegner in Serie | Siege Kutter Serie | Ø Dauer | Siege Kutter Chen | Ø Dauer |',
    '|---|---:|---:|---:|---:|'];
  for (const [index, ship] of fleet.entries()) {
    const columns = [0,12].map(kit => {
      const Blue = side(0,kit), Red = side(index,0);
      const results = summarize(Array.from({length:10}, (_,i) => simulate({Blue,Red,Seed:2602+i})));
      const draws = results.draws ? `, ${results.draws} remis` : '';
      return `${results.blue.wins}/10${draws} | ${number(results.mean)} s`;
    });
    rows.push(`| ${ship.Name} | ${columns.join(' | ')} |`);
  }
  return rows.join('\n');
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  console.log(process.argv.includes('--lab') ? lab() : report());
}
