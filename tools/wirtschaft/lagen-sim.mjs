// Lagen-Simulation (WIRTSCHAFT_2601AE.md, Stufe 3, Linienfracht und Marktwissen). Treibt den kompilierten Spielcode aus build/
// und prüft die Lagen an den Zahlen des Entwurfs, im Langlauf und mit Händlern.
// Aufruf nach `dotnet fable src -o build`: node tools/wirtschaft/lagen-sim.mjs [teil ...]
// Teile: szenarien, langlauf, haendler. Ohne Argument laufen alle. SEEDS=… ändert die Zahl der Läufe.
import { Universe_sectors as sectors } from "../../build/Universe/Shared/Universe.js";
import { TradeRoutes_neighbors as neighbors, TradeRoutes_nextHop as nextHop } from "../../build/Game/Economy/TradeRoutes.js";
import {
  FreightAction,
  Freight_apply as applyFreight,
  Freight_settle as settleFreight,
  Freight_lineOffers as lineOffers,
  Freight_lineFee as lineFee,
  Freight_hops as hops,
  Freight_units as units,
  Freight_shadowOffers as shadowOffers,
  Freight_shadowFits as shadowFits,
  Freight_shadowFee as shadowFee,
  Freight_shadowRate as gameShadowRate,
  Freight_isShadow as isShadow,
  Freight_confiscate as confiscate,
  Customs_duties as customsDuties,
  Customs_scan as gameScan,
  Customs_audit as customsAudit,
  Customs_roll as customsRoll,
  Customs_isPort as isCustomsPort,
} from "../../build/Game/Economy/Freight.js";
import {
  TradeSystem_createUniverseMarkets as createMarkets,
  TradeSystem_commodities as commodities,
  TradeSystem_buyPrice as ask,
  TradeSystem_sellPrice as bid,
  TradeSystem_buyGood as buyGood,
  TradeSystem_sellGoodFor as sellGoodFor,
  TradeSystem_createCargo as createCargo,
  TradeSystem_setStock as setMarketStock,
  TradeSystem_restStock as restStock,
} from "../../build/Game/Economy/TradeSystem.js";
import {
  SupplyChains_lines as lines,
  SupplyChains_supply as supply,
  SupplyChains_portName as portName,
  MarketKnowledge_note as noteMarket,
  MarketKnowledge_view as knownMarkets,
} from "../../build/Game/Economy/SupplyChains.js";
import {
  Situations_catalog as catalog,
  Situations_create as create,
  Situations_prepare as prepare,
  Situations_step as step,
  Situations_conditions as conditions,
  Situations_delivered as delivered,
  Situations_learn as learn,
} from "../../build/Game/Missions/Situations.js";

// Häfen in der Reihenfolge von Universe.sectors; neue Sektoren erscheinen von selbst.
const PORT = sectors.map(s => portName(s.Id));
const at = id => sectors.findIndex(s => s.Id === id);
const [KES, HEL, DRI, KEP, THE, MOR, RAU, LL, GW] = ["outer-belt", "slag-refinery", "frontier-drift", "kepler-yard", "aether-relay",
  "morgenlicht-bastion", "kaltstrom", "wracksaum", "schleierpass"].map(at);
const code = g => commodities[g].ShortName;
const G = Object.fromEntries(commodities.map((c, g) => [c.ShortName, g]));
const SEEDS = Number(process.env.SEEDS ?? 0);
const pct = (a, b) => (b ? `${((100 * a) / b).toFixed(1)} %` : "–");
const mean = xs => (xs.length ? xs.reduce((a, b) => a + b, 0) / xs.length : 0);
const quantile = (xs, q) => { if (!xs.length) return 0; const s = [...xs].sort((a, b) => a - b); return s[Math.min(s.length - 1, Math.floor(q * s.length))]; };
const list = events => [...events];

function world(seed = 1) {
  const markets = createMarkets();
  return { markets, economy: create(markets.length, seed) };
}
const rest = markets => markets.map(m => m.Entries.map((_, g) => restStock(m, g)));

// ---------------------------------------------------------------- Szenarien gegen den Entwurf
// Je Lage: beobachtete Ware, Richtung und der Kurs aus WIRTSCHAFT_2601AE.md §7 (Verkauf an den Hafen,
// bei "billig" der Einkaufskurs). Gerechnet ohne vorzeitiges Ende, wie im Entwurf.
const SCENARIOS = [
  { kind: 0, name: "Barbaratag", watch: [[KES, "KON", "teuer", 63], [KES, "RAT", "teuer", 34]] },
  { kind: 1, name: "Grubenfieber", watch: [[KES, "MED", "teuer", 80], [HEL, "KRY", "teuer", 57]] },
  { kind: 2, name: "Streik in der Hütte", watch: [[KEP, "PLS", "teuer", 99], [KEP, "STA", "teuer", 80], [HEL, "KRY", "billig", 44]] },
  { kind: 3, name: "Überfall Erzlinie", patch: s => { s.Target = lines.findIndex(l => l.Name === "Erzlinie"); s.Sector = HEL; s.Hideout = 0; },
    watch: [[HEL, "KRY", "teuer", 57], [KES, "KRY", "billig", 12]] },
  { kind: 4, name: "Offensive Dortmond", patch: s => { s.Target = LL; }, watch: [[MOR, "PLS", "teuer", 131], [MOR, "NAV", "teuer", 89], [LL, "PLS", "billig", 31]] },
  { kind: 5, name: "Erzrausch", watch: [[HEL, "KRY", "billig", null], [KES, "KON", "teuer", 51]] },
  { kind: 6, name: "Ernteausfall", watch: [[HEL, "RAT", "teuer", 31]] },
  { kind: 7, name: "Flottenmanöver", watch: [[MOR, "ERS", "teuer", 121], [MOR, "MUN", "teuer", 121], [MOR, "ELE", "teuer", 161], [MOR, "PLS", "teuer", 131]] },
  { kind: 8, name: "Ionensturm", watch: [[MOR, "TRB", "teuer", 54], [MOR, "PLS", "teuer", 111], [DRI, "NAV", "teuer", 79], [KEP, "STA", "teuer", 70]] },
  { kind: 9, name: "Fernlinie gesperrt", watch: [[GW, "MED", "teuer", 95], [KES, "MED", "teuer", 69], [GW, "KON", "teuer", 61]] },
];

function szenarien() {
  console.log("\n## Szenarien: Spielcode gegen die gerechneten Folgen im Entwurf");
  console.log("Lage                 Hafen/Ware            Ruhe     Spitze   Entwurf  Streik");
  let ok = 0, all = 0;
  for (const sc of SCENARIOS) {
    const w = world(), kind = catalog[sc.kind];
    const s = prepare(w.economy, sc.kind);
    sc.patch?.(s);
    w.economy.Situations = [s];
    const calm = sc.watch.map(([p, c]) => [ask(w.markets[p], G[c]), bid(w.markets[p], G[c])]);
    const peak = sc.watch.map(() => null);
    let strike = false;
    for (let u = 1; u <= kind.Rumour + kind.Duration + 6; u++) {
      step(w.economy, false, w.markets, false);
      strike ||= w.economy.Strike.some(Boolean);
      sc.watch.forEach(([p, c, dir], i) => {
        const v = dir === "teuer" ? bid(w.markets[p], G[c]) : ask(w.markets[p], G[c]);
        if (dir === "billig" && v === 0) return;
        peak[i] = peak[i] === null ? v : dir === "teuer" ? Math.max(peak[i], v) : Math.min(peak[i], v);
      });
    }
    sc.watch.forEach(([p, c, dir, expected], i) => {
      const calmValue = dir === "teuer" ? calm[i][1] : calm[i][0];
      const hit = expected === null || peak[i] === expected;
      all++; if (hit) ok++;
      console.log(`${(i ? "" : sc.name).padEnd(21)}${`${PORT[p]} ${c} ${dir}`.padEnd(22)}${String(calmValue).padEnd(9)}${String(peak[i]).padEnd(9)}`
        + `${(expected ?? "–").toString().padEnd(9)}${i ? "" : strike ? "ja" : "nein"}${hit ? "" : "   ← weicht ab"}`);
    });
  }
  console.log(`  ${ok} von ${all} Kursen wie im Entwurf.`);
}

// ---------------------------------------------------------------- Langlauf ohne Spieler
function langlauf() {
  const seeds = SEEDS || 200, turnovers = 2000;
  const starts = catalog.map(() => 0), gaps = { 0: [], 1: [] };
  let running1 = 0, running2 = 0, total = 0, strikes = 0, strikeTurns = 0, violations = 0;
  const strikeCause = {}, supplyCount = PORT.map(() => [0, 0, 0]);
  const extremes = commodities.map(() => ({ empty: 0, full: 0, maxBid: 0, minAsk: Infinity, restBid: Infinity }));
  const recovery = [], drift = [];
  for (let seed = 1; seed <= seeds; seed++) {
    const w = world(seed * 7919), r = rest(w.markets);
    const lastStart = { 0: null, 1: null };
    let lastEnded = null;
    let pending = null;
    for (let u = 1; u <= turnovers; u++) {
      // Ein Streik im letzten Umschlag einer Lage zählt zu ihr: Zustand vor dem Umschlag merken.
      const liveBefore = w.economy.Situations.filter(s => s.Rumour === 0).map(s => catalog[s.Kind].Name);
      const events = list(step(w.economy, false, w.markets, true));
      total++;
      for (const e of events) {
        if (e.name === "Began") {
          const s = e.fields[0], scope = catalog[s.Kind].Scope;
          starts[s.Kind]++;
          if (lastStart[scope] !== null) gaps[scope].push(u - lastStart[scope]);
          lastStart[scope] = u;
        }
        if (e.name === "Labour" && e.fields[0].name === "StrikeBegan") {
          strikes++;
          const cause = liveBefore.join(" + ")
            || (lastEnded && u - lastEnded.u <= 3 ? `${lastEnded.name}, ${u - lastEnded.u} Umschl. nach dem Ende` : "ohne Lage");
          strikeCause[cause] = (strikeCause[cause] ?? 0) + 1;
        }
        if (e.name === "Ended") lastEnded = { u, name: catalog[e.fields[0].Kind].Name };
        if (e.name === "Ended" && w.economy.Situations.every(s => s.Rumour > 0)) pending = { u, done: false };
      }
      const live = w.economy.Situations.filter(s => s.Rumour === 0).length;
      if (live >= 1) running1++;
      if (live >= 2) running2++;
      const scopes = w.economy.Situations.map(s => catalog[s.Kind].Scope);
      if (scopes.filter(x => x === 0).length > 1 || scopes.filter(x => x === 1).length > 1) violations++;
      if (w.economy.Strike.some(Boolean)) strikeTurns++;
      const c = conditions(w.economy, false);
      w.markets.forEach((m, p) => {
        supplyCount[p][supply(w.economy, c, w.markets, p)]++;
        m.Entries.forEach((e, g) => {
          const x = extremes[g];
          if (e.Stock === 0) x.empty++;
          if (e.Stock === e.MaxStock) x.full++;
          x.maxBid = Math.max(x.maxBid, bid(m, g) / Math.max(1, Math.floor(commodities[g].BasePrice)));
        });
      });
      if (pending && !pending.done) {
        if (live) pending = null;
        else if (w.markets.every((m, p) => m.Entries.every((e, g) => Math.abs(e.Stock - r[p][g]) <= 1))) {
          recovery.push(u - pending.u); pending = null;
        } else if (u - pending.u > 40) { recovery.push(41); pending = null; }
      }
    }
    drift.push(mean(w.markets.flatMap((m, p) => m.Entries.map((e, g) => Math.abs(e.Stock - r[p][g])))));
  }
  console.log(`\n## Langlauf: ${seeds} Läufe zu je ${turnovers} Umschlägen ohne Spieler`);
  const perHundred = k => ((100 * k) / total).toFixed(2);
  const regional = starts.filter((_, k) => catalog[k].Scope === 0).reduce((a, b) => a + b, 0);
  const global = starts.filter((_, k) => catalog[k].Scope === 1).reduce((a, b) => a + b, 0);
  console.log(`  Regionale Lagen: ${perHundred(regional)} je 100 Umschläge, im Mittel alle ${mean(gaps[0]).toFixed(1)} Umschläge (bei 15 %: 10,8)`);
  console.log(`  Globale Lagen:   ${perHundred(global)} je 100 Umschläge, im Mittel alle ${mean(gaps[1]).toFixed(1)} Umschläge (bei 6 %: 20,9)`);
  console.log(`  Mindestens eine Lage läuft in ${pct(running1, total)} der Umschläge, zwei zugleich in ${pct(running2, total)}. Regelverstöße: ${violations}`);
  console.log("  Häufigkeit je Lage: " + catalog.map((k, i) => `${k.Name} ${perHundred(starts[i])}`).join(" · "));
  console.log(`  Streiks: ${perHundred(strikes)} je 100 Umschläge, Streik läuft in ${pct(strikeTurns, total)} der Umschläge`);
  for (const [cause, n] of Object.entries(strikeCause).sort((a, b) => b[1] - a[1])) console.log(`    ${n}× bei ${cause}`);
  console.log("  Versorgung je Hafen (gut / knapp / Not):");
  supplyCount.forEach((c, p) => { const n = c[0] + c[1] + c[2]; console.log(`    ${PORT[p].padEnd(13)} ${pct(c[0], n).padStart(7)} ${pct(c[1], n).padStart(7)} ${pct(c[2], n).padStart(7)}`); });
  console.log("  Lager leer / voll (Anteil aller Hafen-Umschläge), höchster Ankauf als Vielfaches des Grundpreises:");
  console.log("    " + commodities.map((_, g) => `${code(g)} ${pct(extremes[g].empty, total * PORT.length)}/${pct(extremes[g].full, total * PORT.length)} ×${extremes[g].maxBid.toFixed(2)}`).join(" · "));
  console.log(`  Erholung nach dem Ende einer Lage bis alle Lager höchstens 1 vom Ruhebestand: Median ${quantile(recovery, 0.5)}, 90 % ${quantile(recovery, 0.9)}, längste ${Math.max(...recovery)} Umschläge (${recovery.length} Fälle)`);
  console.log(`  Abweichung vom Ruhebestand nach ${turnovers} Umschlägen: im Mittel ${mean(drift).toFixed(2)} Einheiten je Lager`);
}

// ---------------------------------------------------------------- Händler
const HOLD = 16;
/** Linienfracht im Händlerlauf: 8 t, der Rest des Laderaums bleibt für eigene Ware. */
const LINE_T = 8;
const DELIVER = new FreightAction(1, []);
// Zum Vergleich: SCAN ersetzt den Scan in Morgenlicht (Prozent), SHIELD den Scan im abgeschirmten Fach,
// FINE die Strafe als Anteil des Honorars. Ohne die Variablen gelten die Werte des Spiels.
const SCAN = process.env.SCAN, SHIELD = process.env.SHIELD, FINE = Number(process.env.FINE ?? 1);
function customsScan(economy, share, fixer, port, tonnes) {
  if (SCAN === undefined && SHIELD === undefined) return gameScan(economy, share, fixer, port, tonnes);
  const basis = SCAN === undefined ? gameScan(economy, share, 0, port, tonnes) / (customsAudit(economy) ? 2 : 1) : (port === MOR ? Number(SCAN) : 0);
  if (customsAudit(economy)) return Math.min(90, 2 * basis);
  if (fixer >= 2 && tonnes <= 8) return SHIELD === undefined ? 0 : Math.min(basis, Number(SHIELD));
  return basis;
}
/** Ohne Zoll: die Konditionen vor dem 21.12.2026. Mit Zoll: Morgenlicht 10 %, Kronwerk offen 20 %. */
const terms = (duty, fixer = 0) => ({ SignalLevel: 0, FixerLevel: fixer, Duties: duty ? [...customsDuties(0.2)] : [] });
/** Wert einer Fahrt: kaufen in p, nach einem Sprung in q verkaufen. Die Lager bleiben unverändert. */
function quoteTrip(markets, p, q, g, cap, t) {
  const src = markets[p], dst = markets[q], s0 = src.Entries[g].Stock, d0 = dst.Entries[g].Stock;
  const hold = createCargo(cap);
  const buy = buyGood(src, hold, 1e9, g, cap);
  if (!buy.Ok) return null;
  const n = hold.Quantities[g];
  const sale = sellGoodFor(t, dst, hold, g, n);
  setMarketStock(src, g, s0);
  setMarketStock(dst, g, d0);
  return sale.Ok ? { n, cost: -buy.CreditsDelta, profit: sale.CreditsDelta + buy.CreditsDelta } : null;
}
/** Beste Fahrt ab p nach dem, was der Händler weiß: seen sind die Märkte, mit denen er rechnet. */
function bestTrip(w, p, helper, only = null, cap = HOLD, seen = w.markets) {
  let best = null;
  for (const q of (only === null ? neighbors(p) : [only])) for (let g = 0; g < commodities.length; g++) {
    const t = quoteTrip(seen, p, q, g, cap, w.terms);
    if (!t) continue;
    let score = t.profit;
    if (helper) for (const s of w.economy.Situations) {
      const help = catalog[s.Kind].Help;
      if (s.Rumour === 0 && help.name === "Deliver" && help.fields[0] === g) {
        const i = help.fields[2].indexOf(sectors[q].Id);
        if (i >= 0 && s.Progress[i] < help.fields[1] && s.Progress[i] + t.n >= help.fields[1]) score += 80;
      }
    }
    if (!best || score > best.score) best = { ...t, q, g, score };
  }
  return best;
}
/** Ein Händler fährt je Umschlag einen Sprung: kaufen, springen (Umschlag), verkaufen. Der Planer
 *  fährt auch leer zu einem Nachbarhafen, wenn das Geschäft dort je Sprung mehr bringt. Mit Marktwissen
 *  rechnet er wie der Spieler nur mit den Kursen vom letzten Andocken oder vom Kursaushang (Richtpreise sonst);
 *  gekauft und verkauft wird zu den echten Kursen. */
function trade(seed, cycles, { situations = true, helper = false, planner = false, lineFreight = false, knowledge = false,
                               duty = true, shadow = false, rate = gameShadowRate, fixer = 0, hold: room = HOLD } = {}) {
  const w = { ...world(seed), terms: terms(duty, fixer) };
  // Schattenfracht zu einem anderen Satz als im Spiel: Honorar und Strafe werden im Lauf umgerechnet.
  const scale = rate / gameShadowRate;
  let p = KES, income = 0, thanks = 0, thanked = 0, strikes = 0, job = null, jobHold = null, lineIncome = 0, lineJobs = 0;
  let shadowJobs = 0, shadowFound = 0, shadowIncome = 0, fines = 0, intoBastion = 0;
  const profits = [], inLage = [], calm = [], routes = {};
  let misjudged = 0, judged = 0, shortfall = 0, empty = 0;
  for (let c = 0; c < cycles; c++) {
    // Andocken: eigener Hafen und Kursaushang der Nachbarn, soweit ihre Torfrachter fahren.
    learn(w.economy, w.markets, p);
    const seen = knowledge ? knownMarkets(w.economy, w.markets, p) : w.markets;
    let trip = job ? bestTrip(w, p, helper, nextHop(p, job.Destination), room - LINE_T, seen) : bestTrip(w, p, helper, null, room, seen);
    let best = trip?.score ?? 0;
    if (planner && !job) {
      let reposition = null;
      for (const a of neighbors(p)) {
        const there = bestTrip(w, a, helper, null, room, seen);
        if (there && there.score / 2 > (trip?.score ?? 0) && there.score / 2 > (reposition?.value ?? 0)) reposition = { a, value: there.score / 2 };
      }
      if (reposition) { trip = { profit: 0, q: reposition.a, empty: true }; best = reposition.value; }
    }
    // Linien- und Schattenfracht: annehmen, wenn der Wert je Sprung und eigene Ware in den übrigen Tonnen mehr bringen.
    // Bei Schattenfracht ist der Wert der Erwartungswert: Honorar, wenn der Scan nichts findet, sonst die Strafe.
    if ((lineFreight || shadow) && !job) {
      let offer = null;
      const consider = (take, destination, value) => {
        const along = bestTrip(w, p, helper, nextHop(p, destination), room - LINE_T, seen);
        const total = value / hops(p, destination) + Math.max(0, along?.score ?? 0);
        if (total > best && total > (offer?.value ?? 0)) offer = { take, value: total, along };
      };
      if (lineFreight) for (const o of list(lineOffers(w.economy, w.markets, p))) {
        if (o.Stock < units(o.Good, LINE_T)) continue;
        consider(new FreightAction(3, [o.Line, o.Good, o.Destination, LINE_T]), o.Destination, lineFee(p, o.Destination, LINE_T));
      }
      // Schattenfracht endet immer in Morgenlicht, das nichts herstellt. Der Planer schaut deshalb einen Sprung weiter:
      // Er vergleicht Auftrag und Weiterfahrt ab Morgenlicht mit der besten Fahrt und der Weiterfahrt ab deren Ziel.
      // Linienfracht geht vor; Schattenfracht prüft er nur, wenn kein Linienauftrag lohnt.
      if (shadow && !offer) {
        const onward = q => Math.max(0, bestTrip(w, q, helper, null, room, seen)?.score ?? 0);
        const plain = (best + onward(trip?.q ?? p)) / 2;
        let dark = null;
        for (const o of list(shadowOffers(w.markets, p))) {
          if (!shadowFits(o, LINE_T)) continue;
          const risk = customsScan(w.economy, 0.2, fixer, o.Destination, LINE_T) / 100;
          const fee = shadowFee(p, o.Destination, LINE_T) * scale;
          const along = bestTrip(w, p, helper, nextHop(p, o.Destination), room - LINE_T, seen);
          const h = hops(p, o.Destination);
          const total = (fee * (1 - risk) - FINE * fee * risk + h * Math.max(0, along?.score ?? 0) + onward(o.Destination)) / (h + 1);
          if (total > plain && total > (dark?.value ?? 0)) dark = { take: new FreightAction(4, [o.Run.Name, LINE_T]), value: total, along };
        }
        offer = dark;
      }
      if (offer) {
        jobHold = createCargo(LINE_T);
        if (applyFreight(jobHold, p, offer.take) === 0) {
          job = jobHold.Freight;
          list(settleFreight(w.economy, false, w.markets, job, offer.take));
          if (isShadow(job)) shadowJobs++; else lineJobs++;
          trip = offer.along;
        }
      }
    }
    const cap = job ? room - LINE_T : room;
    const hold = createCargo(cap);
    let cost = 0, q = job ? nextHop(p, job.Destination) : trip?.empty ? trip.q : neighbors(p)[c % neighbors(p).length];
    if (!job && !(trip && trip.profit > 0)) empty++;
    if (trip && trip.profit > 0) {
      const r = buyGood(w.markets[p], hold, 1e9, trip.g, cap);
      cost = -r.CreditsDelta;
      list(delivered(w.economy, false, w.markets, p, trip.g, -hold.Quantities[trip.g]));
      q = trip.q;
    }
    noteMarket(w.economy, w.markets, p);
    const live = w.economy.Situations.some(s => s.Rumour === 0);
    for (const e of list(step(w.economy, false, w.markets, situations)))
      if (e.name === "Labour" && e.fields[0].name === "StrikeBegan") strikes++;
    p = q;
    let gain = 0;
    // Zoll-Scan beim Andocken in Morgenlicht oder Kronwerk, vor dem Verkauf.
    if (job && isShadow(job) && isCustomsPort(p) && customsRoll(w.economy, p) < customsScan(w.economy, 0.2, fixer, p, job.Tonnes)) {
      const fine = confiscate(w.economy, w.markets, jobHold, p, 1e9) * scale * FINE;
      gain -= fine; fines += fine; shadowFound++;
      job = null;
    }
    if (trip && trip.profit > 0) {
      const n = hold.Quantities[trip.g];
      const sale = sellGoodFor(w.terms, w.markets[p], hold, trip.g, n).CreditsDelta;
      gain += sale;
      if (p === MOR) intoBastion++;
      judged++;
      if (sale - cost < 0) misjudged++;
      shortfall += trip.profit - (sale - cost);
      for (const e of list(delivered(w.economy, false, w.markets, p, trip.g, n)))
        if (e.name === "Thanked") { thanks += e.fields[1]; thanked++; }
    }
    if (job && p === job.Destination) {
      const dark = isShadow(job);
      const fee = applyFreight(jobHold, p, DELIVER) * (dark ? scale : 1);
      for (const e of list(settleFreight(w.economy, false, w.markets, job, DELIVER)))
        if (e.name === "Thanked") { thanks += e.fields[1]; thanked++; }
      gain += fee;
      if (dark) shadowIncome += fee; else lineIncome += fee;
      job = null;
    }
    profits.push(gain - cost);
    if (trip && trip.profit > 0) {
      const key = `→ ${PORT[p]} ${code(trip.g)}`;
      routes[key] = routes[key] ?? { n: 0, sum: 0 };
      routes[key].n++; routes[key].sum += gain - cost;
    }
    (live ? inLage : calm).push(gain - cost);
    income += gain - cost;
  }
  return { income, thanks, thanked, strikes, profits, inLage, calm, routes, lineIncome, lineJobs, misjudged, judged, shortfall, empty,
           shadowJobs, shadowFound, shadowIncome, fines, intoBastion };
}
function haendler() {
  const seeds = SEEDS || 40, cycles = 1500;
  console.log(`\n## Händler: ${seeds} Läufe zu je ${cycles} Sprüngen mit ${HOLD} t, bestes Geschäft zum Nachbarhafen`);
  const runs = {};
  // Stand vor dem Zoll (WIRTSCHAFT_2601AE.md §12, erste Tabellen); Zoll und Schattenfracht rechnet der Teil `zoll`.
  for (const [label, opts] of [["ohne Lagen", { situations: false }], ["mit Lagen", {}], ["mit Lagen, hilft", { helper: true }],
                               ["Planer ohne Lagen", { situations: false, planner: true }], ["Planer mit Lagen", { planner: true, helper: true }],
                               ["Planer, Linienfracht", { planner: true, helper: true, lineFreight: true }],
                               ["Planer, Marktwissen", { planner: true, helper: true, knowledge: true }],
                               ["Planer, Linien und Wissen", { planner: true, helper: true, lineFreight: true, knowledge: true }]]
                               .map(([label, opts]) => [label, { duty: false, ...opts }])) {
    const all = [];
    for (let seed = 1; seed <= seeds; seed++) all.push(trade(seed * 104729, cycles, opts));
    runs[label] = all;
    const perJump = mean(all.map(r => (r.income + r.thanks) / cycles));
    const inLage = all.flatMap(r => r.inLage), calm = all.flatMap(r => r.calm);
    console.log(`  ${label.padEnd(18)} ${perJump.toFixed(1)} CR je Sprung · Dankprämien ${mean(all.map(r => r.thanked)).toFixed(1)} je Lauf (${mean(all.map(r => r.thanks / cycles)).toFixed(1)} CR je Sprung) · Streiks ${mean(all.map(r => r.strikes)).toFixed(1)} je Lauf`);
    if (opts.situations !== false)
      console.log(`  ${"".padEnd(18)} Gewinn je Sprung ruhig ${mean(calm).toFixed(1)} CR (90 %: ${quantile(calm, 0.9)} CR), während einer Lage ${mean(inLage).toFixed(1)} CR (90 %: ${quantile(inLage, 0.9)} CR)`);
    if (opts.planner && opts.situations !== false)
      console.log(`  ${"".padEnd(18)} Leerflüge ${pct(mean(all.map(r => r.empty)), cycles)} · Fahrten mit Verlust ${pct(mean(all.map(r => r.misjudged)), mean(all.map(r => r.judged)))} · ` +
                  `im Mittel ${(mean(all.map(r => r.shortfall)) / Math.max(1, mean(all.map(r => r.judged)))).toFixed(1)} CR je Fahrt unter der eigenen Rechnung`);
    if (opts.lineFreight)
      console.log(`  ${"".padEnd(18)} Linienaufträge ${mean(all.map(r => r.lineJobs)).toFixed(1)} je Lauf, Honorare ${mean(all.map(r => r.lineIncome / cycles)).toFixed(1)} CR je Sprung`);
    if (label === "mit Lagen") {
      const merged = {};
      for (const r of all) for (const [k, v] of Object.entries(r.routes)) { merged[k] = merged[k] ?? { n: 0, sum: 0 }; merged[k].n += v.n; merged[k].sum += v.sum; }
      const top = Object.entries(merged).sort((a, b) => b[1].n - a[1].n).slice(0, 6);
      console.log(`  ${"".padEnd(18)} Häufigste Fahrten (Zielhafen, Ware): ` + top.map(([k, v]) => `${k} ${pct(v.n, all.length * cycles)} à ${(v.sum / v.n).toFixed(0)} CR`).join(" · "));
    }
  }
  const base = mean(runs["ohne Lagen"].map(r => r.income / cycles));
  const lagen = mean(runs["mit Lagen"].map(r => (r.income + r.thanks) / cycles));
  const planBase = mean(runs["Planer ohne Lagen"].map(r => r.income / cycles));
  const plan = mean(runs["Planer mit Lagen"].map(r => (r.income + r.thanks) / cycles));
  const lined = mean(runs["Planer, Linienfracht"].map(r => (r.income + r.thanks) / cycles));
  const seenOnly = mean(runs["Planer, Marktwissen"].map(r => (r.income + r.thanks) / cycles));
  const both = mean(runs["Planer, Linien und Wissen"].map(r => (r.income + r.thanks) / cycles));
  console.log(`  Lagen heben den Ertrag des Händlers ohne Umweg um ${pct(lagen - base, base)}, den des Planers um ${pct(plan - planBase, planBase)}, mit Linienfracht um ${pct(lined - planBase, planBase)}.`);
  console.log(`  Marktwissen kostet den Planer ${pct(plan - seenOnly, plan)} seines Ertrags mit Lagen, mit Linienfracht ${pct(lined - both, lined)}.`);
}

// ---------------------------------------------------------------- Zoll und Schattenfracht
// Der Planer aus dem Spiel (Linienfracht, Marktwissen mit Kursaushang) mit und ohne Zoll, dazu Schattenfracht.
// RATES=2,3,4 rechnet Schattenfracht zu anderen Sätzen. Fixer 2 hat 24 t: Der Doppel-Transponder bringt 8 t.
function zoll() {
  const seeds = SEEDS || 40, cycles = 1500;
  const base = { planner: true, helper: true, lineFreight: true, knowledge: true };
  const rates = (process.env.RATES ?? String(gameShadowRate)).split(",").map(Number);
  const variants = [
    ["ohne Zoll", { ...base, duty: false }],
    ["mit Zoll", base],
    ...rates.map(r => [`Schattenfracht ×${r}`, { ...base, shadow: true, rate: r }]),
    ["Fixer 2 (24 t), ohne Zoll", { ...base, fixer: 2, hold: 24, duty: false }],
    ["Fixer 2 (24 t), mit Zoll", { ...base, fixer: 2, hold: 24 }],
    ...rates.map(r => [`Fixer 2 (24 t), Schatten ×${r}`, { ...base, fixer: 2, hold: 24, shadow: true, rate: r }]),
  ];
  console.log(`\n## Zoll und Schattenfracht: ${seeds} Läufe zu je ${cycles} Sprüngen, Planer mit Linienfracht und Marktwissen`);
  for (const [label, opts] of variants) {
    const all = [];
    for (let seed = 1; seed <= seeds; seed++) all.push(trade(seed * 104729, cycles, opts));
    const perRun = all.map(r => (r.income + r.thanks) / cycles);
    const inLage = all.flatMap(r => r.inLage), calm = all.flatMap(r => r.calm);
    console.log(`  ${label.padEnd(30)} ${mean(perRun).toFixed(1)} CR je Sprung (Läufe ${Math.min(...perRun).toFixed(0)} bis ${Math.max(...perRun).toFixed(0)}) · ` +
                `ruhig ${mean(calm).toFixed(1)}, in Lagen ${mean(inLage).toFixed(1)} · Verkäufe in Morgenlicht ${pct(mean(all.map(r => r.intoBastion)), mean(all.map(r => r.judged)))}`);
    if (opts.shadow) {
      const jobs = mean(all.map(r => r.shadowJobs)), found = mean(all.map(r => r.shadowFound));
      console.log(`  ${"".padEnd(30)} Schattenaufträge ${jobs.toFixed(1)} je Lauf, davon gefunden ${pct(found, jobs)} · Honorare ${mean(all.map(r => r.shadowIncome / cycles)).toFixed(1)}, ` +
                  `Strafen ${mean(all.map(r => r.fines / cycles)).toFixed(1)} CR je Sprung · Linienaufträge ${mean(all.map(r => r.lineJobs)).toFixed(1)} je Lauf`);
    }
  }
}

const PARTS = { szenarien, langlauf, haendler, zoll };
const wanted = process.argv.slice(2);
for (const [key, run] of Object.entries(PARTS)) if (!wanted.length || wanted.includes(key)) run();
