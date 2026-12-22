// Nach dem Fable-Build: node tools/combat-balance.mjs [Startwert] [Schiffe je Seite] [--styles|--skills|--audit|--m2 [Datei]]
import { writeFileSync } from 'node:fs';
import { ShipCatalog_hulls as hulls, ShipCatalog_kits as kits } from '../build/Ships/ShipCatalog.js';
import { accuracy, seedAt, simulate, styles, summarize } from '../src/UI/lab-run.js';
import { auditSeries, baselineSeries } from './balance-audit.mjs';

const compareStyles = process.argv.includes('--styles');
const compareSkills = process.argv.includes('--skills');
const audit = process.argv.includes('--audit');
const m2 = process.argv.includes('--m2');
if ([compareStyles,compareSkills,audit,m2].filter(Boolean).length>1) throw new Error('Nur einen Vergleichsmodus wählen.');
const args = process.argv.slice(2).filter(arg=>!['--styles','--skills','--audit','--m2'].includes(arg));
const start = Number(args[0] ?? 2602);
const count = Number(args[1] ?? 1);
const weapons = [0,2,4,5,6,10,11];
if (!Number.isInteger(start) || start < 0 || start > 9999999 || ![1,2].includes(count)) {
  throw new Error('Startwert 0 bis 9999999 und 1 oder 2 Schiffe je Seite angeben.');
}
const seeds = Array.from({length:100}, (_,i) => seedAt(start,i));
const side = (Hull, Kit=0, Skill=1, Style=0) => ({ Hull, Kit, Skill, Count:count, Style });
const pilots = ['Rekrut','Pilot','Ass'];
const label = s => [hulls[s.Hull].Name,kits[s.Kit].Name,pilots[s.Skill],
  ...(compareStyles || compareSkills ? [styles[s.Style]] : [])].join(' / ');
const decimal = x => x.toFixed(1).replace('.',',');

const series = [];
if (!audit && !m2) console.log(['Startwert','Schiffe je Seite','Blau','Rot','Siege Blau','Siege Rot','Remis',
  'Ø Sekunden','Treffer % Blau','Treffer % Rot','Ø Schaden Blau','Ø Schaden Rot'].join(';'));
function compare(group,Blue,Red) {
  if (audit || m2) {
    const stats = m2 ? baselineSeries(Blue,Red,seeds) : auditSeries(Blue,Red,seeds,group==='control');
    series.push({ group, config:{ Blue, Red }, ...stats });
    return;
  }
  const rows = seeds.map(Seed => simulate({Blue,Red,Seed}));
  const {blue,red,draws,mean} = summarize(rows);
  console.log([start,count,label(Blue),label(Red),blue.wins,red.wins,draws,
    ...[mean,accuracy(blue),accuracy(red),blue.Damage/rows.length,red.Damage/rows.length].map(decimal)].join(';'));
}

// Pro Vergleich nur ein Merkmal wechseln. Kit 0 auf beiden Seiten prüft die Symmetrie.
for (const h of [0,1,2]) {
  if (m2) {
    compare('control',side(h),side(h));
    if (count === 1) {
      for (const style of [2,3]) compare('style',side(h,0,1,style),side(h));
      // Dieselben Könnens- und Waffenvergleiche wie im Laborversuch zur Bewegung.
      if (h === 0) {
        compare('skill',side(h,0,2),side(h,0,0));
        for (const skill of [2,1]) compare('skill-weapon',side(h,0,skill),side(h,4,skill-1));
        for (const kit of [4,5,11]) compare('weapon',side(h,kit),side(h));
      }
    }
    continue;
  }
  if (compareStyles || audit) {
    for (let a=1; a<styles.length; a++)
      for (let b=0; b<a; b++) compare('style',side(h,0,1,a),side(h,0,1,b));
    if (compareStyles) continue;
  }
  if (!compareSkills) {
    compare('control',side(h),side(h));
    for (let a=1; a<weapons.length; a++)
      for (let b=0; b<(audit ? a : 1); b++) compare('weapon',side(h,weapons[a]),side(h,weapons[b]));
  }
  for (const style of compareSkills || audit ? [0,3] : [0]) {
    for (const [a,b] of [[1,0],[2,1],[2,0]]) compare('skill',side(h,0,a,style),side(h,0,b,style));
  }
}
if (!m2 && !compareStyles && !compareSkills) for (const [a,b] of [[0,1],[2,0],[2,1]]) compare('hull',side(a),side(b));
if (audit || m2) {
  const json = JSON.stringify({ start, count, series }, null, 2) + '\n';
  if (args[2]) writeFileSync(args[2], json);
  else process.stdout.write(json);
}
