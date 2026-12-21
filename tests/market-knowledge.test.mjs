// Marktwissen (WIRTSCHAFT_2601AE.md §10): Fremde Kurse kennt der Spieler nur von seinem letzten Andocken.
// Nie besuchte Häfen zeigen Richtpreise aus den Ruhebeständen; laufende Lagen seit dem Besuch stehen dabei.
import test from "node:test";
import assert from "node:assert/strict";
import { Universe_sectors as sectors } from "../build/Universe.js";
import {
  TradeSystem_createUniverseMarkets as createMarkets,
  TradeSystem_restStock as restStock,
  TradeSystem_sellPrice as bid,
  TradeSystem_buyPrice as ask,
  TradeSystem_setStock as setStock,
} from "../build/TradeSystem.js";
import {
  SupplyChains_lines as lines,
  MarketKnowledge_note as note,
  MarketKnowledge_age as age,
  MarketKnowledge_noted as noted,
  MarketKnowledge_view as view,
  MarketKnowledge_label as label,
} from "../build/SupplyChains.js";
import {
  Situations_create as create,
  Situations_prepare as prepare,
  Situations_step as step,
  Situations_chart as chart,
  Situations_newsAt as newsAt,
  Situations_upgrade as upgrade,
  Situations_valid as valid,
} from "../build/Situations.js";

const at = id => sectors.findIndex(s => s.Id === id);
const KES = at("outer-belt"), HEL = at("slag-refinery"), DRI = at("frontier-drift"), THE = at("aether-relay");
const KRY = 1;
const [RAID, ION] = [3, 8];

function world() {
  const markets = createMarkets();
  return { markets, economy: create(markets.length, 1) };
}
const turn = (w, n = 1) => { for (let i = 0; i < n; i++) step(w.economy, false, w.markets, false); };
function begin(w, kind, patch = () => {}) {
  const s = prepare(w.economy, kind);
  patch(s);
  w.economy.Situations = [...w.economy.Situations, s];
  turn(w, s.Rumour);
  return s;
}
const raidOnOreLine = w => begin(w, RAID, s => Object.assign(s, { Target: lines.findIndex(l => l.Name === "Erzlinie"), Sector: HEL, Hideout: 0 }));
const stocks = m => m.Entries.map(e => e.Stock);
/** Wie GameSave: typisierte Felder als gewöhnliche Listen. */
const copy = state => JSON.parse(JSON.stringify(state, (_, v) => ArrayBuffer.isView(v) ? Array.from(v) : v));

test("a new pilot knows only list prices from the rest stocks; the own port is live", () => {
  const w = world();
  setStock(w.markets[HEL], KRY, 2);
  const known = view(w.economy, w.markets, KES);
  assert.equal(known[KES], w.markets[KES], "the port the pilot is at is the real market");
  for (let p = 0; p < sectors.length; p++) {
    assert.equal(age(w.economy, p), undefined);
    assert.equal(noted(w.economy, p), -1);
    assert.equal(label(w.economy, p), "Richtpreise · noch nie angedockt");
    if (p !== KES) assert.deepEqual(stocks(known[p]), w.markets[p].Entries.map((_, g) => restStock(w.markets[p], g)));
  }
  assert.ok(bid(known[HEL], KRY) < bid(w.markets[HEL], KRY), "the list price misses the empty ore store in Helios");
  assert.equal(w.markets[HEL].Entries[KRY].Stock, 2, "the view leaves the real market alone");
});

test("docking notes the stocks; later the pilot sees them as they were, with their age", () => {
  const w = world();
  note(w.economy, w.markets, HEL);
  const seen = stocks(w.markets[HEL]), price = bid(w.markets[HEL], KRY);
  assert.equal(age(w.economy, HEL), 0);
  assert.equal(label(w.economy, HEL), "Kurse von diesem Umschlag");
  turn(w);
  assert.equal(label(w.economy, HEL), "Kurse vom letzten Umschlag");
  setStock(w.markets[HEL], KRY, 1);
  turn(w, 2);
  assert.equal(age(w.economy, HEL), 3);
  assert.equal(label(w.economy, HEL), "Kurse von vor 3 Umschlägen");
  const known = view(w.economy, w.markets, KES);
  assert.deepEqual(stocks(known[HEL]), seen);
  assert.equal(bid(known[HEL], KRY), price);
  assert.notEqual(known[HEL], w.markets[HEL]);
  assert.equal(chart(w.economy).Prices[HEL], "Kurse von vor 3 Umschlägen");
  assert.equal(chart(w.economy).Prices[DRI], "Richtpreise · noch nie angedockt");
  // In Helios selbst gilt der echte Markt, und ein neues Andocken frischt das Wissen auf.
  assert.equal(view(w.economy, w.markets, HEL)[HEL], w.markets[HEL]);
  note(w.economy, w.markets, HEL);
  assert.equal(age(w.economy, HEL), 0);
  assert.deepEqual(stocks(view(w.economy, w.markets, KES)[HEL]), stocks(w.markets[HEL]));
});

test("a raid since the last visit is named at both ends of the line; the old ore price stays in the view", () => {
  const w = world();
  note(w.economy, w.markets, HEL);
  note(w.economy, w.markets, KES);
  const before = bid(w.markets[HEL], KRY);
  raidOnOreLine(w);
  turn(w);
  assert.ok(bid(w.markets[HEL], KRY) > before, "the raid drains the ore store in Helios");
  assert.equal(bid(view(w.economy, w.markets, KES)[HEL], KRY), before, "the pilot in Kestrel still sees the old price");
  assert.deepEqual(newsAt(w.economy, HEL), ["Seit deinem Besuch: Überfall auf die Erzlinie"]);
  assert.deepEqual(newsAt(w.economy, KES), ["Seit deinem Besuch: Überfall auf die Erzlinie"]);
  assert.deepEqual(newsAt(w.economy, DRI), [], "Drift-9 is not on the ore line");
  note(w.economy, w.markets, HEL);
  assert.deepEqual(newsAt(w.economy, HEL), [], "docking during the raid shows its prices");
});

test("a running situation at a port never visited is named; one seen at docking is not", () => {
  const w = world();
  begin(w, ION);
  assert.deepEqual(newsAt(w.economy, THE), ["Lage dort: Ionensturm"], "the storm stops lines into Theta");
  note(w.economy, w.markets, THE);
  turn(w);
  assert.deepEqual(newsAt(w.economy, THE), [], "the pilot docked after the storm began");
});

test("market knowledge survives a save; old states start without it and broken notes are refused", () => {
  const w = world();
  note(w.economy, w.markets, HEL);
  turn(w, 2);
  const saved = upgrade(copy(w.economy));
  assert.equal(valid(saved), true);
  assert.deepEqual(saved.Seen, copy(w.economy).Seen);
  assert.equal(age(saved, HEL), 2);

  const old = copy(w.economy);
  delete old.Seen;
  const upgraded = upgrade(old);
  assert.equal(valid(upgraded), true);
  assert.equal(upgraded.Seen.length, sectors.length);
  assert.ok(upgraded.Seen.every(n => n.Turnover === -1 && n.Stocks.length === 0));

  // Ein Stand von vor dem zehnten Sektor wird mit den anderen Feldern erweitert.
  const nine = copy(w.economy);
  for (const key of ["Fractions", "NotCount", "Strike", "SupplyLevels", "Seen"]) nine[key] = nine[key].slice(0, sectors.length - 1);
  const padded = upgrade(nine);
  assert.equal(valid(padded), true);
  assert.equal(padded.Seen[sectors.length - 1].Turnover, -1);
  assert.equal(age(padded, HEL), 2);

  const goods = w.markets[0].Entries.length;
  for (const broken of [
    { Turnover: -1, Stocks: [1] },
    { Turnover: 99, Stocks: Array(goods).fill(1) },
    { Turnover: 1, Stocks: [1, 2] },
    { Turnover: 1, Stocks: Array(goods).fill(-1) },
    { Turnover: 0.5, Stocks: Array(goods).fill(1) },
    null,
  ]) {
    const bad = copy(w.economy);
    bad.Seen[DRI] = broken;
    assert.equal(valid(upgrade(bad)), false, JSON.stringify(broken));
  }
  const long = copy(w.economy);
  long.Seen.push({ Turnover: -1, Stocks: [] });
  assert.equal(valid(upgrade(long)), false);
});

test("the pilot's own trade at the dock is noted as well", () => {
  const w = world();
  note(w.economy, w.markets, KES);
  const price = ask(w.markets[KES], KRY);
  setStock(w.markets[KES], KRY, 4);
  note(w.economy, w.markets, KES);
  turn(w);
  assert.ok(ask(view(w.economy, w.markets, HEL)[KES], KRY) > price, "buying out the ore shows in the remembered price");
});
