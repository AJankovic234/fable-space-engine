// M2.1: Raketen, Täuschkörper, Strahlkanone und Asteroidenfeld im Labor. Je 100 Gefechte pro Zeile.
// Aufruf nach dem Build: node tools/lab-ordnance.mjs [Startwert] [Teil der Paarung, z. B. Strahl]
import { simulate, summarize, seedAt } from '../src/UI/lab-run.js';
const start = Number(process.argv[2] ?? 2602);
const side = (o={}) => ({ Hull:0, Kit:0, Skill:1, Count:1, Style:0, Missile:0, Flares:false, ...o });
const configs = [
  ['Bordkanone gegen Bordkanone', {}, {}, false],
  ['Abfangrakete gegen keine', {Missile:1}, {}, false],
  ['Abfangrakete gegen Täuschkörper', {Missile:1}, {Flares:true}, false],
  ['Späherrakete gegen keine', {Missile:3}, {}, false],
  ['Feld: Bordkanone gegen Bordkanone', {}, {}, true],
  ['Feld: Abfangrakete gegen keine', {Missile:1}, {}, true],
  ['Strahlkanone gegen Bordkanone', {Kit:20}, {}, false],
  ['Strahlkanone gegen Repetierer', {Kit:20}, {Kit:4}, false],
  ['Strahlkanone gegen Plasmakanone', {Kit:20}, {Kit:5}, false],
  ['Feld: Strahlkanone gegen Bordkanone', {Kit:20}, {}, true],
];
console.log('Paarung;Rumpf;Anzahl;Siege Blau;Siege Rot;Zeitlimits;Dauer s;Raketen;Raketentreffer;Abgelenkt;Schüsse Blau;Treffer Blau');
const only = process.argv[3];
for (const count of [1,2]) for (const [label,b,r,Belt] of configs) for (const Hull of [0,1,2]) {
  if (only && !label.includes(only)) continue;
  const Blue = side({Hull,Count:count,...b}), Red = side({Hull,Count:count,...r});
  const rows = Array.from({length:100},(_,i)=>simulate({Blue,Red,Seed:seedAt(start,i),Belt}));
  const t = summarize(rows);
  console.log([label,Hull,count,t.blue.wins,t.red.wins,t.expired,t.mean.toFixed(1),t.blue.Missiles,t.blue.MissileHits,t.red.Diverted,t.blue.Shots,t.blue.Hits].join(';'));
}
