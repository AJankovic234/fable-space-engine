// Nach dem Fable-Build: node tools/level-balance.mjs [--heute | --ausbau[=Sektoren]] [--md]
// Balancing-Modell für Pilotenrang und EP (Konzept: LEVELSYSTEM_2601AE.md).
// Fertige Inhalte liest das Modell aus dem Spiel. Was noch fehlt, steht als Platzhalter im Katalog.
// Ohne Schalter rechnet es den Zielausbau, mit --heute nur die heute vorhandenen Inhalte.
// --ausbau ergänzt gedachte Sektoren der Gefahrenstufe 5 (Standard 4), ohne eine Regel zu ändern.
import { Universe_sectors as spielSektoren } from '../build/Universe/Shared/Universe.js';
import { Discovery_places as places } from '../build/Game/Exploration/Discovery.js';
import { RelicArchive_entries as relics } from '../build/Game/Progression/PilotSkills.js';

import { regeln, wiederholbar, einmal, bedarf, ep } from '../src/Game/Progression/experience.js';
export { regeln, wiederholbar, ep };

// Platzhalter für Inhalte, die es noch nicht gibt.
export const platzhalter = { fundorte: 15, questKlein: 2, questMittel: 2, questGross: 1, story: 1 };
// Einzelinhalte mit fester Stufe (vorhanden).
const sonder = [
  { name: 'Flugschule', sektor: 0, band: [1, 1], min: 6, em: 6 },
  { name: 'Kreuzer vor Helios', sektor: 1, min: 15, em: 20 },
];

// ---- Spielertypen ----------------------------------------------------------------------
// neben: Anteil von Fundorten und Mini-Quests, den der Typ mitnimmt. Story und Erstbesuch immer.
export const typen = {
  Komplettist: { neben: 1.0, mix: { handelsfahrt: .2, auftrag24: .2, welle: .2, kopfgeld: .15, bergung: .1, notruf: .05, rettung: .05, treibgut: .05 } },
  Händler:     { neben: 0.3, mix: { auftrag24: .35, handelsfahrt: .35, bergung: .1, welle: .1, notruf: .05, rettung: .05 } },
  Kämpfer:     { neben: 0.3, mix: { welle: .4, kopfgeld: .3, notruf: .1, rettung: .1, handelsfahrt: .1 } },
  Eilig:       { neben: 0.0, mix: { auftrag24: .3, welle: .3, kopfgeld: .2, handelsfahrt: .2 } },
};

// ---- Ableitungen -----------------------------------------------------------------------
const heute = process.argv.includes('--heute');
const ausbauArg = process.argv.find(a => a.startsWith('--ausbau'));
const ausbau = ausbauArg ? Number(ausbauArg.split('=')[1] ?? 4) : 0;
const sectors = [...spielSektoren, ...Array.from({ length: ausbau }, (_, i) => ({ Name: `AUSBAU ${i + 1}`, DangerLevel: 5 }))];
const md = process.argv.includes('--md');
const band = g => regeln.band(Math.max(1, g));
const baender = sectors.map(sec => band(sec.DangerLevel));
const hoechstesBand = Math.max(...baender.map(b => b[1]));
export const hoechstrang = hoechstesBand + regeln.hoechstrangAbstand;
const emJeMinute = mix => {
  let em = 0, min = 0;
  for (const [id, anteil] of Object.entries(mix)) { em += anteil * wiederholbar[id].em / wiederholbar[id].min; min += anteil; }
  return em / min;
};

function inhalte(neben) {
  const liste = [];
  sectors.forEach((sec, i) => {
    const b = band(sec.DangerLevel);
    const fund = places.filter(p => p.Sector === i).length || (heute ? 0 : platzhalter.fundorte);
    const add = (art, n, a = einmal[art]) => { for (let k = 0; k < n; k++) liste.push({ sektor: i, band: b, art, ...a }); };
    add('erstbesuch', i === 0 ? 0 : 1);
    if (i < relics.length || i >= spielSektoren.length) add('relikt', 1);
    add('fundort', Math.round(fund * neben));
    if (!heute) {
      add('questKlein', Math.round(platzhalter.questKlein * neben));
      add('questMittel', Math.round(platzhalter.questMittel * neben));
      add('questGross', Math.round(platzhalter.questGross * neben));
      add('story', platzhalter.story);
    }
  });
  for (const x of sonder) liste.push({ art: x.name, sektor: x.sektor, band: x.band ?? baender[x.sektor], min: x.min, em: x.em });
  return liste.sort((a, b) => a.band[0] - b.band[0]);
}

function spiele(typ) {
  const offen = inhalte(typ.neben);
  const rate = emJeMinute(typ.mix);
  let rang = 1, punkte = 0, minuten = 0, epEinmal = 0, epGesamt = 0, fertigBei = null, funde = 0;
  const zeit = {}, tp = {};
  const gutschrift = x => {
    epGesamt += x; punkte += x;
    while (rang < hoechstrang && punkte >= bedarf(rang)) { punkte -= bedarf(rang); rang++; zeit[rang] = minuten; tp[rang] = rang + funde; }
  };
  while (rang < hoechstrang && minuten < 60 * 200) {
    const i = offen.findIndex(x => x.band[0] <= rang + regeln.zugang);
    if (i >= 0) {
      const x = offen.splice(i, 1)[0];
      minuten += x.min;
      funde += x.tp ?? 0;
      const e = ep(x.em, x.band, rang); epEinmal += e; gutschrift(e);
      if (!offen.length) fertigBei = rang;
    } else {
      // Wiederholbares im gefährlichsten Sektor, dessen Band schon begonnen hat.
      const b = baender.filter(([u]) => u <= rang).sort((p, q) => q[1] - p[1])[0];
      minuten += 1;
      gutschrift(ep(rate, b, rang));
    }
  }
  return { zeit, fertigBei, anteil: epEinmal / epGesamt, rate, tp };
}

// ---- Ausgabe ---------------------------------------------------------------------------
const h = m => m === undefined ? '–' : (m / 60).toFixed(1).replace('.', ',') + ' h';
const zahl = n => Math.round(n).toLocaleString('de-DE');
const tabelle = (kopf, zeilen) => md
  ? [`| ${kopf.join(' | ')} |`, `| ${kopf.map(() => '---').join(' | ')} |`, ...zeilen.map(z => `| ${z.join(' | ')} |`)].join('\n')
  : (() => {
      const alle = [kopf, ...zeilen].map(z => z.map(String));
      const breite = kopf.map((_, i) => Math.max(...alle.map(z => z[i].length)) + 2);
      return alle.map(z => z.map((t, i) => t.padEnd(breite[i])).join('').trimEnd()).join('\n');
    })();

console.log(`${heute ? 'Heutiger Inhalt' : ausbau ? `Zielausbau plus ${ausbau} Sektoren der Gefahrenstufe 5` : 'Zielausbau mit Platzhaltern'} · Höchstrang ${hoechstrang} (höchstes Band endet bei ${hoechstesBand}, + ${regeln.hoechstrangAbstand})\n`);

const marken = [...new Set([2, 5, 10, 20, 30, 40, hoechstrang])].filter(r => r <= hoechstrang);
let summe = 0, summeEp = 0;
const kurve = [];
for (let r = 1; r < hoechstrang; r++) {
  summe += regeln.minutenJeRang(r); summeEp += bedarf(r);
  if (marken.includes(r + 1)) kurve.push([r + 1, zahl(bedarf(r)), zahl(summeEp), zahl(regeln.stufenwert(r + 1)), h(summe)]);
}
console.log(tabelle(['Rang', 'EP Schritt', 'EP gesamt', 'Stufenwert', 'Zeit bei passendem Inhalt'], kurve), '\n');

const ergebnisse = Object.entries(typen).map(([name, typ]) => [name, spiele(typ)]);
const tpZeile = ([name, e]) => [name, ...marken.slice(1).map(r => e.tp[r] ?? '–')];
console.log(tabelle(['Spielertyp', 'EM/min', ...marken.slice(1).map(r => `Rang ${r}`), 'Inhalt fertig bei', 'Anteil einmalig'],
  ergebnisse.map(([name, e]) => [name, e.rate.toFixed(2).replace('.', ','), ...marken.slice(1).map(r => h(e.zeit[r])),
    e.fertigBei ? `Rang ${e.fertigBei}` : 'nicht fertig', `${Math.round(e.anteil * 100)} %`])), '\n');
console.log(tabelle(['Talentpunkte', ...marken.slice(1).map(r => `Rang ${r}`)], ergebnisse.map(tpZeile)), '\n');

// ---- Prüfungen -------------------------------------------------------------------------
const pruef = [];
const ok = (bed, text) => pruef.push(`${bed ? 'OK    ' : 'PRÜFEN'} ${text}`);
const raten = ergebnisse.map(([, e]) => e.rate);
ok(Math.max(...raten) / Math.min(...raten) <= 1.15, 'EM je Minute aller Spielertypen liegen höchstens 15 % auseinander');
const bis30 = ergebnisse.map(([, e]) => e.zeit[30]).filter(Boolean);
ok(Math.max(...bis30) / Math.min(...bis30) <= 1.2, 'Rang 30 erreichen alle Typen innerhalb von ±20 % derselben Spielzeit');
const k = ergebnisse[0][1];
ok(k.fertigBei && k.fertigBei >= hoechstesBand - 4 && k.fertigBei <= hoechstrang,
  `Der Komplettist beendet alle Inhalte zwischen Rang ${hoechstesBand - 4} und ${hoechstrang} (hier bei Rang ${k.fertigBei ?? '–'})`);
ok(k.anteil >= 0.3 && k.anteil <= 0.65, 'Einmalige Inhalte bringen dem Komplettisten 30–65 % seiner EP');
ok((k.zeit[2] ?? 0) <= 10 && (k.zeit[5] ?? 1e9) <= 45, 'Rang 2 nach höchstens 10 und Rang 5 nach höchstens 45 Minuten');
console.log(pruef.join('\n'));
