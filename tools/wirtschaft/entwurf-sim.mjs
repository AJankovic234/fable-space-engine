// Entwurfssimulation für Lieferketten, Versorgung und Lagen (WIRTSCHAFT_2601AE.md).
// Rechnet ohne Spielcode mit derselben Preisformel wie src/Game/Economy/TradeSystem.fs, ergänzt um den
// geplanten Knappheitsknick. Aufruf: node tools/wirtschaft/entwurf-sim.mjs [szenario ...]
// Ohne Argument laufen alle Szenarien. Die Ausgabe ist die Quelle der Zahlen im Entwurf.

// ---------------------------------------------------------------- Häfen und Waren
const PORTS = ["Kestrel", "Helios", "Drift-9", "Kepler", "Theta", "Morgenlicht", "Raureif", "Letzte Leine", "Graue Wacht"];
const [KES, HEL, DRI, KEP, THE, MOR, RAU, LL, GW] = PORTS.keys();
const DANGER = [1, 2, 2, 3, 3, 4, 1, 4, 3];
const SECTOR = ["outer-belt", "slag-refinery", "frontier-drift", "kepler-yard", "aether-relay", "morgenlicht-bastion", "kaltstrom", "wracksaum", "schleierpass"];
const KIND = ["Mining", "Refinery", "Bazaar", "Yard", "Relay", "Fleet", "Mining", "Yard", "Relay"];

//            Kürzel  Grundpreis  Höchstlager  t je Einheit
const GOODS = [["TIT", 18, 30, 1], ["KRY", 28, 30, 1], ["PLS", 64, 14, 2], ["NAV", 52, 18, 1], ["TRB", 34, 30, 1],
               ["MED", 46, 30, 1], ["RAT", 20, 30, 1], ["KON", 36, 24, 1], ["STA", 44, 20, 2], ["ERS", 58, 18, 1],
               ["OXY", 24, 30, 1], ["ELE", 80, 14, 1], ["MUN", 56, 18, 1]];
const [TIT, KRY, PLS, NAV, TRB, MED, RAT, KON, STA, ERS, OXY, ELE, MUN] = GOODS.keys();
const code = g => GOODS[g][0];

// Heutige Faktoren aus TradeSystem.stationFactor/marketFactor; neue Waren je Hafen.
const STATION = {
  Mining: { KRY: 0.65, TIT: 0.75, TRB: 1.30, MED: 1.25 }, Refinery: { KRY: 1.45, TIT: 1.35, TRB: 0.72, PLS: 0.82 },
  Yard: { TIT: 1.25, PLS: 1.32, TRB: 0.85 }, Relay: { NAV: 0.70, PLS: 1.40, KRY: 1.22 },
  Bazaar: { MED: 0.74, NAV: 1.38, PLS: 1.18 }, Fleet: { TRB: 1.45, MED: 1.50, PLS: 1.48, NAV: 1.35 } };
const SECTOR_OVERRIDE = { kaltstrom: { KRY: 0.54, TRB: 1.64 }, wracksaum: { TIT: 0.65, PLS: 0.73, MED: 1.49 }, schleierpass: { NAV: 0.52, MED: 1.72 } };
const NEW_FACTORS = { //  KES   HEL   DRI   KEP   THE   MOR   RAU   LL    GW
  RAT: [1.25, 1.30, 0.80, 1.25, 1.10, 1.40, 0.62, 1.30, 1.35],
  KON: [1.30, 1.30, 0.70, 1.25, 1.05, 1.10, 1.15, 1.25, 1.40],
  STA: [1.00, 0.70, 1.05, 1.40, 1.00, 1.15, 1.00, 1.15, 1.00],
  ERS: [1.35, 1.05, 1.10, 0.72, 1.10, 1.45, 1.15, 1.15, 1.05],
  OXY: [1.35, 1.30, 0.80, 1.15, 1.10, 1.10, 0.65, 1.15, 1.40],
  ELE: [1.10, 1.05, 1.15, 1.35, 0.70, 1.45, 1.05, 1.15, 1.10],
  MUN: [1.00, 1.00, 1.30, 0.72, 1.05, 1.50, 1.00, 1.15, 1.15] };
function factor(p, g) {
  const c = code(g);
  if (NEW_FACTORS[c]) return NEW_FACTORS[c][p];
  const o = SECTOR_OVERRIDE[SECTOR[p]];
  if (o && o[c] !== undefined) return o[c];
  return STATION[KIND[p]][c] ?? 1.0;
}
// Ruhebestand = heutiger Startbestand aus TradeSystem.initialStock.
function rest(p, g) {
  const f = factor(p, g), max = GOODS[g][2];
  return f < 0.85 ? Math.trunc(max * 0.85) : f > 1.20 ? Math.trunc(max * 0.25) : Math.trunc(max * 0.55);
}

// ---------------------------------------------------------------- Preise
// Heute: 1,15 − 0,30 · Füllung. Neu: Knick unter 20 % (bis +0,60) und über 90 % (bis −0,25).
const KNEE = !process.env.OHNE_KNICK;
function stockAdjust(fill) {
  let a = 1.15 - 0.30 * fill;
  if (KNEE && fill < 0.2) a += 0.60 * (0.2 - fill) / 0.2;
  if (KNEE && fill > 0.9) a -= 0.25 * (fill - 0.9) / 0.1;
  return a;
}
const reference = (p, g, s) => Math.max(5, Math.round(GOODS[g][1] * factor(p, g) * stockAdjust(s / GOODS[g][2])));
const ask = (p, g, s) => s <= 0 ? 0 : Math.ceil(reference(p, g, s) * 1.08);
const bid = (p, g, s) => s >= GOODS[g][2] ? 0 : Math.max(1, Math.floor(reference(p, g, s + 1) * 0.92));

// ---------------------------------------------------------------- Betriebe, Bedarf, Linien
// [Hafen, Name, Art, Eingänge, Ausstoß] je Umschlag. Art "farm" arbeitet auch im Streik.
const PLANTS = [
  [KES, "Förderung", "mine", [[ERS, 1]], [[KRY, 5], [TIT, 2]]], // ohne Ersatzteile halbe Förderung
  [KES, "Sonnengärten", "farm", [], [[RAT, 1]]],
  [HEL, "Treibstoffwerk", "hut", [[KRY, 4]], [[TRB, 4]]],
  [HEL, "Stahlwerk", "hut", [[KRY, 1], [TIT, 2]], [[STA, 2]]],
  [HEL, "Plasmaabzug", "hut", [], [[PLS, 3]]],
  [DRI, "Freihafen-Import", "import", [], [[MED, 6], [KON, 5]]],
  [DRI, "Algenfarm", "farm", [], [[RAT, 3], [OXY, 2]]],
  [KEP, "Teilewerk", "yard", [[STA, 1], [PLS, 1]], [[ERS, 2]]],
  [KEP, "Rüstwerk", "yard", [[STA, 1], [TRB, 1]], [[MUN, 2]]],
  [KEP, "Helling", "yard", [[TIT, 2], [ELE, 1]], []],
  [THE, "Relais", "relay", [[PLS, 1], [KRY, 1]], [[NAV, 1]]],
  [THE, "Platinenwerk", "relay", [[PLS, 1], [KRY, 1]], [[ELE, 2]]],
  [RAU, "Förderung", "mine", [], [[KRY, 3]]],
  [RAU, "Eisgärten", "farm", [[KRY, 1], [TRB, 1]], [[RAT, 4], [OXY, 2]]],
  [LL, "Ausschlachtung", "yard", [], [[TIT, 2], [PLS, 2]]],
  [GW, "Vermessung", "relay", [[PLS, 1]], [[NAV, 1]]],
];
const DEMAND = {
  [KES]: [[RAT, 2], [MED, 1], [KON, 1], [TRB, 1], [OXY, 2]], [HEL]: [[RAT, 2], [MED, 1], [KON, 1], [OXY, 1]],
  [DRI]: [[NAV, 1], [MUN, 1]], [KEP]: [[RAT, 1], [KON, 1]],
  [MOR]: [[TRB, 1], [PLS, 1], [NAV, 1], [MED, 1], [RAT, 1], [ERS, 1], [ELE, 1], [MUN, 1]],
  [RAU]: [[MED, 1]], [LL]: [[MED, 1], [RAT, 1], [KON, 1]], [GW]: [[MED, 1], [RAT, 1], [KON, 1], [OXY, 1]] };
// [Name, Weg, Posten [von, nach, Ware, Menge]]. Ein Posten fährt, wenn sein Teilstück frei ist.
const LINES = [
  ["Erzlinie", [KES, HEL], [[KES, HEL, KRY, 5], [KES, HEL, TIT, 2], [HEL, KES, TRB, 1]]],
  ["Kestrel-Versorger", [DRI, KES], [[DRI, KES, MED, 1], [DRI, KES, KON, 1], [DRI, KES, RAT, 1], [DRI, KES, OXY, 2]]],
  ["Frachter Sechs", [DRI, KES, HEL], [[DRI, HEL, MED, 1], [DRI, HEL, KON, 1]]],
  ["Werftlinie", [HEL, KEP, MOR], [[HEL, KEP, STA, 2], [HEL, KEP, PLS, 1], [HEL, KEP, TRB, 1], [HEL, MOR, TRB, 1], [KEP, MOR, ERS, 1], [KEP, MOR, MUN, 1]]],
  ["Kaltstromlinie", [HEL, RAU, THE, MOR], [[HEL, RAU, TRB, 1], [HEL, THE, PLS, 2], [RAU, HEL, RAT, 2], [RAU, HEL, OXY, 1],
                                            [RAU, THE, KRY, 2], [RAU, MOR, RAT, 1], [THE, MOR, ELE, 1]]],
  ["Relaislinie", [KEP, DRI, THE, RAU], [[DRI, RAU, MED, 1], [THE, DRI, NAV, 1], [THE, KEP, ELE, 1]]],
  ["Docklinie", [KES, DRI, KEP], [[DRI, KEP, RAT, 1], [DRI, KEP, KON, 1], [KEP, KES, ERS, 1], [KEP, DRI, MUN, 1]]],
  ["Südlinie", [DRI, LL, GW], [[DRI, LL, MED, 1], [DRI, LL, KON, 1], [DRI, LL, RAT, 1], [DRI, GW, MED, 1], [DRI, GW, KON, 1]]],
  ["Flottenlinie", [DRI, LL, MOR], [[DRI, MOR, MED, 1], [LL, MOR, PLS, 1]]],
  ["Zollpendel Pöhler", [GW, LL, MOR], [[LL, GW, PLS, 1], [GW, MOR, NAV, 1]]],
  ["Schrottlinie", [LL, DRI, KEP], [[LL, KEP, TIT, 2]]],
  ["Nebellinie", [RAU, GW], [[RAU, GW, RAT, 1], [RAU, GW, OXY, 1]]],
];
const BACKGROUND = 0.20; // Hintergrundhandel: Anteil der Lücke zum Ruhebestand je Umschlag

// ---------------------------------------------------------------- Zustand und Umschlag
function newState() {
  return { s: PORTS.map((_, p) => GOODS.map((_, g) => rest(p, g))), lineOff: new Set(), sectorOff: new Set(),
           plantX: {}, demandX: {}, notCount: {}, strike: new Set() };
}
const needs = (p, g) => DEMAND[p]?.some(([d]) => d === g);
/** 0 gut, 1 knapp, 2 Not. Grundbedarf Rationen, Med und Sauerstoff, Konsum Konsumgüter. */
function supply(st, p) {
  const s = st.s[p], basic = [RAT, MED, OXY].filter(g => needs(p, g));
  if (basic.some(g => s[g] < 0.25 * rest(p, g))) return 2;
  if (basic.some(g => s[g] < 0.60 * rest(p, g)) || (needs(p, KON) && s[KON] < 0.5)) return 1;
  return 0;
}
function segmentOpen(st, line, from, to) {
  if (st.lineOff.has(line[0])) return false;
  const path = line[1], i = path.indexOf(from), j = path.indexOf(to), step = i < j ? 1 : -1;
  for (let k = i; ; k += step) { if (st.sectorOff.has(path[k])) return false; if (k === j) return true; }
}
function tick(st) {
  const s = st.s, pool = PORTS.map(() => GOODS.map(() => 0));
  const sup = PORTS.map((_, p) => supply(st, p));
  // 1. Betriebe: Auslastung = knappster Eingang, Ausstoß in den Versandpuffer
  for (const [p, name, kind, inputs, outputs] of PLANTS) {
    let x = st.plantX[`${p}:${name}`] ?? st.plantX[`${p}:${kind}`] ?? 1;
    x *= sup[p] === 2 ? 0.5 : sup[p] === 1 ? 0.75 : 1;
    if (st.strike.has(p) && kind !== "farm") x = 0;
    let u = 1;
    if (p === KES && name === "Förderung") { const e = Math.min(1, s[p][ERS]); s[p][ERS] -= e; u = 0.5 + 0.5 * e; }
    else { for (const [g, n] of inputs) u = Math.min(u, s[p][g] / (n * Math.max(x, 1e-9))); for (const [g, n] of inputs) s[p][g] -= n * u * x; }
    for (const [g, n] of outputs) pool[p][g] += n * u * x;
  }
  // 2. Linien laden den Ausstoß anteilig, dazu Überschuss über dem Ruhebestand bis zur gleichen Menge
  const open = [], want = PORTS.map(() => GOODS.map(() => 0));
  for (const line of LINES) for (const item of line[2]) if (segmentOpen(st, line, item[0], item[1])) { open.push(item); want[item[0]][item[2]] += item[3]; }
  const share = PORTS.map((_, p) => GOODS.map((_, g) => want[p][g] > 0 ? Math.min(1, pool[p][g] / want[p][g]) : 0));
  for (const [a, b, g, n] of open) {
    const extra = Math.min(n, Math.max(0, s[a][g] - rest(a, g)) * n / want[a][g]);
    s[a][g] -= extra; s[b][g] += n * share[a][g] + extra; pool[a][g] -= n * share[a][g];
  }
  // 3. Rest des Puffers ins Lager, 4. Bedarf, 5. Hintergrundhandel und Grenzen
  for (let p = 0; p < PORTS.length; p++) for (let g = 0; g < GOODS.length; g++) s[p][g] += pool[p][g];
  for (const p in DEMAND) for (const [g, n] of DEMAND[p]) s[p][g] = Math.max(0, s[p][g] - n * (st.demandX[`${p}:${g}`] ?? 1));
  for (let p = 0; p < PORTS.length; p++) for (let g = 0; g < GOODS.length; g++)
    s[p][g] = Math.max(0, Math.min(GOODS[g][2], s[p][g] + BACKGROUND * (rest(p, g) - s[p][g])));
  // 6. Zwei Umschläge Not in Schichtbund-Häfen führen zum Streik; er endet, sobald die Not vorbei ist
  for (const p of [KES, HEL]) {
    const now = supply(st, p);
    st.notCount[p] = now === 2 ? (st.notCount[p] ?? 0) + 1 : 0;
    if (st.notCount[p] >= 2) st.strike.add(p);
    if (st.strike.has(p) && now < 2) st.strike.delete(p);
  }
}

// ---------------------------------------------------------------- Lagen
const scaleStock = (st, ports, goods, f) => { for (const p of ports) for (const g of goods) st.s[p][g] *= f; };
const touching = sector => LINES.filter(l => l[1].includes(sector)).map(l => l[0]);
const LAGEN = {
  erzlinie: { name: "Überfall auf die Erzlinie", dauer: 5, jede: st => st.lineOff.add("Erzlinie") },
  barbaratag: { name: "Barbaratag", dauer: 2,
    start: st => { scaleStock(st, [KES, HEL, RAU], [KON, RAT], 0.5); },
    jede: (st, u) => { for (const p of [KES, HEL, RAU]) { st.demandX[`${p}:${KON}`] = 3; st.demandX[`${p}:${RAT}`] = 2; }
                       if (u === 1) { st.plantX[`${KES}:mine`] = 0; st.plantX[`${RAU}:mine`] = 0; } else st.plantX = {}; } },
  grubenfieber: { name: "Grubenfieber", dauer: 4, start: st => scaleStock(st, [KES, RAU], [MED], 0.4),
    jede: st => { for (const p of [KES, RAU]) st.demandX[`${p}:${MED}`] = 3; } },
  streik: { name: "Streik in der Hütte", dauer: 3, jede: st => { st.plantX[`${HEL}:hut`] = 0; } },
  offensive: { name: "Piratenoffensive in Dortmond", dauer: 4, jede: st => st.sectorOff.add(LL) },
  erzrausch: { name: "Erzrausch an der Dicken Berta", dauer: 5,
    jede: st => { st.plantX[`${KES}:mine`] = 2; st.demandX[`${KES}:${RAT}`] = 1.5; st.demandX[`${KES}:${KON}`] = 2; } },
  manoever: { name: "AETHER-Flottenmanöver", dauer: 4, jede: st => { for (const g of [TRB, PLS, RAT, ERS, MED, ELE, MUN]) st.demandX[`${MOR}:${g}`] = 3; } },
  ionensturm: { name: "Ionensturm", dauer: 2, start: st => scaleStock(st, PORTS.map((_, p) => p), [TRB], 0.7),
    jede: st => PORTS.forEach((_, p) => { if (DANGER[p] >= 3) st.sectorOff.add(p); }) },
  fernlinie: { name: "Fernlinie gesperrt", dauer: 4, start: st => scaleStock(st, PORTS.map((_, p) => p), [MED, KON], 0.65),
    jede: st => { st.plantX[`${DRI}:import`] = 0; } },
  ernteausfall: { name: "Ernteausfall in den Eisgärten", dauer: 4, jede: st => { st.plantX[`${RAU}:Eisgärten`] = 0.25; } },
};
const clearLage = st => { st.lineOff.clear(); st.sectorOff.clear(); st.plantX = {}; st.demandX = {}; };
/** Spielt eine oder mehrere Lagen ab Umschlag 1 und liefert die Zustände nach jedem Umschlag. */
function play(keys, umschlaege, hook) {
  const st = newState(), frames = [];
  for (let u = 1; u <= umschlaege; u++) {
    clearLage(st);
    for (const k of keys) { const l = LAGEN[k]; if (u === 1) l.start?.(st); if (u <= l.dauer) l.jede?.(st, u); }
    hook?.(st, u);
    tick(st);
    frames.push({ u, s: st.s.map(r => r.slice()), sup: PORTS.map((_, p) => supply(st, p)), strike: [...st.strike] });
  }
  return frames;
}

// ---------------------------------------------------------------- Ausgabe
const whole = v => Math.floor(v + 1e-9);
const quote = (s, p, g) => `${ask(p, g, whole(s[p][g]))}/${bid(p, g, whole(s[p][g]))}`;
function buy(s, p, g, q) { let st = whole(s[p][g]), cost = 0, n = 0; while (n < q && st > 0) { cost += ask(p, g, st--); n++; } return [cost, n]; }
function sell(s, p, g, q) { let st = whole(s[p][g]), sum = 0, n = 0; while (n < q && st < GOODS[g][2]) { sum += bid(p, g, st++); n++; } return [sum, n]; }
const calm = newState().s;
function trip(label, from, fromS, to, toS, g, q) {
  const [cost, n] = buy(fromS, from, g, q), [gain, m] = sell(toS, to, g, n);
  console.log(`  ${label}: ${n} ${code(g)} für ${cost} CR, Verkauf ${m} für ${gain} CR, Marge ${gain - cost} CR`);
}
function table(title, keys, umschlaege, watch, hook) {
  const frames = play(keys, umschlaege, hook);
  console.log(`\n## ${title}`);
  console.log("U   " + watch.map(([p, g]) => `${PORTS[p]} ${code(g)}`.padEnd(19)).join(""));
  console.log("0   " + watch.map(([p, g]) => `${calm[p][g].toFixed(1)} ${quote(calm, p, g)}`.padEnd(19)).join(""));
  for (const f of frames) console.log(String(f.u).padEnd(4) + watch.map(([p, g]) => `${f.s[p][g].toFixed(1)} ${quote(f.s, p, g)}`.padEnd(19)).join("")
    + (f.strike.length ? "  Streik: " + f.strike.map(p => PORTS[p]).join(", ") : ""));
  return frames;
}
const SZENARIEN = {
  ruhe() {
    const st = newState(); for (let i = 0; i < 20; i++) tick(st);
    const off = []; st.s.forEach((r, p) => r.forEach((v, g) => { if (Math.abs(v - rest(p, g)) > 0.01) off.push(`${PORTS[p]} ${code(g)}`); }));
    console.log("\n## Ruhezustand nach 20 Umschlägen: " + (off.length ? "Abweichung bei " + off.join(", ") : "keine Abweichung"));
    console.log("Ruhekurse Kauf/Verkauf, Bestand/Höchstlager");
    for (let p = 0; p < PORTS.length; p++)
      console.log("  " + PORTS[p].padEnd(13) + GOODS.map((_, g) => `${code(g)} ${quote(calm, p, g)}`.padEnd(13)).join(""));
  },
  fahrten() {
    console.log("\n## Fahrten im Ruhezustand");
    trip("Kestrel → Helios", KES, calm, HEL, calm, KRY, 16);
    trip("Drift-9 → Kestrel", DRI, calm, KES, calm, KON, 16);
    trip("Raureif → Helios", RAU, calm, HEL, calm, RAT, 16);
    trip("Helios → Kepler (16 t)", HEL, calm, KEP, calm, STA, 8);
    trip("Kepler → Morgenlicht", KEP, calm, MOR, calm, ERS, 16);
    trip("Letzte Leine → Morgenlicht (16 t)", LL, calm, MOR, calm, PLS, 8);
    trip("Drift-9 → Kestrel", DRI, calm, KES, calm, MED, 10);
    trip("Drift-9 → Kestrel", DRI, calm, KES, calm, OXY, 16);
    trip("Raureif → Graue Wacht", RAU, calm, GW, calm, OXY, 16);
    trip("Theta → Morgenlicht", THE, calm, MOR, calm, ELE, 12);
    trip("Theta → Drift-9 → Kepler", THE, calm, KEP, calm, ELE, 12);
    trip("Kepler → Morgenlicht", KEP, calm, MOR, calm, MUN, 15);
    trip("Kepler → Drift-9", KEP, calm, DRI, calm, MUN, 15);
  },
  verkauf() {
    const st = newState(), [gain] = sell(st.s, HEL, KRY, 20);
    st.s[HEL][KRY] += 20;
    const steps = [`sofort ${quote(st.s, HEL, KRY)}`];
    let u = 0;
    while (u < 30 && bid(HEL, KRY, whole(st.s[HEL][KRY])) < bid(HEL, KRY, rest(HEL, KRY)) - 1) { tick(st); u++; steps.push(`U${u} ${quote(st.s, HEL, KRY)}`); }
    console.log(`\n## Spieler verkauft 20 KRY in Helios für ${gain} CR (Ruhe ${quote(calm, HEL, KRY)})`);
    console.log(`  ${steps.join(" · ")}  →  nach ${u} Umschlägen höchstens 1 CR unter dem Ruhekurs`);
  },
  erzlinie() {
    const f = table("Überfall auf die Erzlinie (U1–U5)", ["erzlinie"], 9, [[KES, KRY], [HEL, KRY], [KES, TRB], [RAU, TRB]]);
    trip("Kestrel → Helios in U3", KES, f[2].s, HEL, f[2].s, KRY, 16);
  },
  barbaratag() {
    const f = table("Barbaratag (U1–U2)", ["barbaratag"], 6, [[KES, KON], [HEL, KON], [KES, RAT], [HEL, RAT]]);
    const [cost] = buy(calm, DRI, KON, 16), [a] = sell(f[1].s, KES, KON, 8), [b] = sell(f[1].s, HEL, KON, 8);
    console.log(`  Vorher 16 KON in Drift-9 für ${cost} CR, am zweiten Festtag je 8 in Kestrel und Helios für ${a + b} CR, Marge ${a + b - cost} CR`);
  },
  grubenfieber() {
    const watch = [[KES, MED], [RAU, MED], [HEL, KRY]];
    const f = table("Grubenfieber (U1–U4), ohne Hilfe", ["grubenfieber"], 9, watch);
    table("Grubenfieber (U1–U4), 10 Med-Module in Kestrel in U2", ["grubenfieber"], 9, watch, (st, u) => { if (u === 2) st.s[KES][MED] += 10; });
    trip("Drift-9 → Kestrel in U2", DRI, calm, KES, f[1].s, MED, 10);
  },
  streik() { table("Streik in der Hütte (U1–U3)", ["streik"], 7, [[HEL, KRY], [KEP, PLS], [KEP, STA], [KES, TRB], [RAU, TRB]]); },
  offensive() {
    const f = table("Piratenoffensive in Dortmond (U1–U4)", ["offensive"], 8, [[LL, PLS], [MOR, PLS], [GW, PLS], [MOR, NAV], [GW, MED], [KEP, TIT]]);
    trip("Blockadebrecher Letzte Leine U3 → Morgenlicht U4 (16 t)", LL, f[2].s, MOR, f[3].s, PLS, 8);
  },
  erzrausch() { table("Erzrausch an der Dicken Berta (U1–U5)", ["erzrausch"], 8, [[KES, KRY], [HEL, KRY], [KES, RAT], [KES, KON]]); },
  manoever() {
    const f = table("AETHER-Flottenmanöver (U1–U4)", ["manoever"], 7, [[MOR, PLS], [MOR, ERS], [MOR, MED], [MOR, ELE], [MOR, MUN]]);
    trip("Kepler → Morgenlicht in U3", KEP, calm, MOR, f[2].s, ERS, 16);
    trip("Letzte Leine → Morgenlicht in U3 (16 t)", LL, calm, MOR, f[2].s, PLS, 8);
    trip("Theta → Morgenlicht in U3", THE, calm, MOR, f[2].s, ELE, 12);
    trip("Kepler → Morgenlicht in U3", KEP, calm, MOR, f[2].s, MUN, 15);
  },
  ionensturm() { table("Ionensturm (U1–U2)", ["ionensturm"], 5, [[MOR, TRB], [RAU, TRB], [KES, TRB], [MOR, PLS], [DRI, NAV], [KEP, STA]]); },
  fernlinie() { table("Fernlinie gesperrt (U1–U4)", ["fernlinie"], 8, [[KES, MED], [GW, MED], [MOR, MED], [KES, KON], [GW, KON]]); },
  ernteausfall() { table("Ernteausfall in den Eisgärten (U1–U4)", ["ernteausfall"], 7, [[HEL, RAT], [GW, RAT], [MOR, RAT], [HEL, OXY], [GW, OXY]]); },
  belastung() {
    const f = play(["fernlinie", "ernteausfall", "offensive"], 18);
    const last = f[f.length - 1], off = [];
    last.s.forEach((r, p) => r.forEach((v, g) => { if (Math.abs(v - rest(p, g)) > 1) off.push(`${PORTS[p]} ${code(g)} ${v.toFixed(1)}/${rest(p, g)}`); }));
    const worst = Math.min(...f.map(x => x.s[GW][RAT]));
    console.log(`\n## Belastungstest: Fernlinie, Ernteausfall und Offensive zugleich (U1–U4)`);
    const sup = PORTS.map((p, i) => Math.max(...f.map(x => x.sup[i]))), strike = f.some(x => x.strike.length);
    console.log(`  Tiefster Rationenbestand in Graue Wacht ${worst.toFixed(1)}, nach U18 ${off.length ? "noch abweichend: " + off.join(", ") : "alle Lager höchstens 1 vom Ruhebestand"}`);
    console.log(`  Schlechteste Versorgung: ${PORTS.map((p, i) => p + " " + ["gut", "knapp", "Not"][sup[i]]).join(", ")}; Streik: ${strike ? "ja" : "nein"}`);
  },
};
const wanted = process.argv.slice(2);
for (const [key, run] of Object.entries(SZENARIEN)) if (!wanted.length || wanted.includes(key)) run();
