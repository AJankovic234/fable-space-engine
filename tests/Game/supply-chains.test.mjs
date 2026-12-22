// Lieferketten (WIRTSCHAFT_2601AE.md, Stufe 2). Die erwarteten Zahlen stammen aus
// tools/wirtschaft/entwurf-sim.mjs; Kurse stehen als [Kauf, Verkauf] in CR.
import test from "node:test";
import assert from "node:assert/strict";
import { Universe_sectors as sectors } from "../../build/Universe/Shared/Universe.js";
import {
  TradeSystem_createUniverseMarkets as createMarkets,
  TradeSystem_buyPrice as ask,
  TradeSystem_sellPrice as bid,
  TradeSystem_sellGood as sellGood,
  TradeSystem_createCargo as createCargo,
  TradeSystem_loadSalvage as loadSalvage,
} from "../../build/Game/Economy/TradeSystem.js";
import {
  SupplyChains_create as create,
  SupplyChains_turnover as turnover,
  SupplyChains_advance as advance,
  SupplyChains_report as report,
  SupplyChains_conditions as conditions,
  SupplyChains_calm as calm,
  SupplyChains_blockLine as blockLine,
  SupplyChains_blockSector as blockSector,
  SupplyChains_scalePlantKind as scalePlantKind,
  SupplyChains_scaleDemand as scaleDemand,
  SupplyChains_scaleStock as scaleStock,
  SupplyChains_setStock as setStock,
  SupplyChains_stock as stock,
  SupplyChains_lines as lines,
  SupplyChains_plants as plants,
  SupplyChains_demand as demand,
  SupplyChains_valid as valid,
} from "../../build/Game/Economy/SupplyChains.js";

const at = id => sectors.findIndex(s => s.Id === id);
const KES = at("outer-belt"), HEL = at("slag-refinery"), KEP = at("kepler-yard"), MOR = at("morgenlicht-bastion");
const RAU = at("kaltstrom"), LL = at("wracksaum");
const [TIT, KRY, PLS, , TRB, MED, , KON, STA] = [0, 1, 2, 3, 4, 5, 6, 7, 8];
const HUT = 1;

function world() {
  const markets = createMarkets();
  return { markets, economy: create(markets.length) };
}
const quote = (w, m, g) => [ask(w.markets[m], g), bid(w.markets[m], g)];
/** Spielt Umschläge 1..n; `during(u)` liefert die Bedingungen, `hook(u)` greift vor dem Umschlag ein. */
function play(w, n, during = () => calm, hook = () => {}, after = () => {}) {
  for (let u = 1; u <= n; u++) {
    hook(u);
    turnover(w.economy, during(u), w.markets);
    after(u);
  }
}

test("twenty turnovers without intervention change no stock and no quote", () => {
  const w = world(), before = w.markets.map(m => m.Entries.map(e => [e.Stock, e.Price]));
  play(w, 20);
  assert.deepEqual(w.markets.map(m => m.Entries.map(e => [e.Stock, e.Price])), before);
  for (const row of w.economy.Fractions) for (const f of row) assert.ok(f < 1e-6);
  assert.equal(w.economy.Turnovers, 20);
  assert.ok(valid(w.economy));
});

test("every freight line follows real jump gates and every port exists", () => {
  const ids = new Set(sectors.map(s => s.Id));
  const linked = (a, b) => sectors.find(s => s.Id === a).Gates.some(g => g.TargetSectorId === b);
  assert.equal(lines.length, 14);
  for (const line of lines) {
    for (let i = 1; i < line.Path.length; i++)
      assert.ok(linked(line.Path[i - 1], line.Path[i]) && linked(line.Path[i], line.Path[i - 1]), `${line.Name}: ${line.Path[i - 1]} -> ${line.Path[i]}`);
    for (const item of line.Items) {
      assert.ok(line.Path.includes(item.From) && line.Path.includes(item.To) && item.From !== item.To, line.Name);
      assert.ok(item.Amount > 0);
    }
  }
  for (const plant of plants) assert.ok(ids.has(plant.Port), plant.Name);
  for (const [port] of demand) assert.ok(ids.has(port), port);
});

test("a raided ore line empties Helios in two turnovers, names the line and recovers when it runs again", () => {
  const w = world(), raided = u => (u <= 5 ? blockLine("Erzlinie", calm) : calm);
  play(w, 2, raided);
  assert.ok(stock(w.economy, w.markets, HEL, KRY) < 2);
  assert.deepEqual(quote(w, HEL, KRY), [73, 57]);
  assert.deepEqual(quote(w, KES, KRY), [12, 0], "Kestrel's ore store is full and buys nothing");
  assert.equal(report(w.economy, raided(2), w.markets, HEL).Reasons[KRY], "▲ Erzlinie gesperrt");
  assert.equal(report(w.economy, raided(2), w.markets, KES).Reasons[KRY], "▼ Erzlinie gesperrt");
  assert.deepEqual(report(w.economy, raided(2), w.markets, KES).Lines.find(([name]) => name === "Erzlinie"), ["Erzlinie", false]);
  const late = world();
  play(late, 6, raided);
  assert.deepEqual(quote(late, HEL, KRY), [47, 39]);
  assert.deepEqual(quote(late, KES, TRB), [63, 48], "the smelter lacked ore, so Kestrel is short of fuel");
});

test("selling twenty ore in Helios pays 717 CR and is absorbed within seven turnovers", () => {
  const w = world(), hold = createCargo(32);
  loadSalvage(hold, KRY, 20);
  assert.equal(sellGood(w.markets[HEL], hold, KRY, 20).CreditsDelta, 717);
  const bids = [];
  play(w, 7, undefined, undefined, () => bids.push(bid(w.markets[HEL], KRY)));
  assert.deepEqual(bids, [34, 35, 35, 36, 37, 37, 38]);
  assert.ok(bids[6] >= 39 - 1);
});

test("mine fever without help strikes Kestrel and starves Helios of ore; ten med modules prevent it", () => {
  const fever = u => (u <= 4 ? scaleDemand("outer-belt", MED, 3, scaleDemand("kaltstrom", MED, 3, calm)) : calm);
  const start = w => u => { if (u === 1) { scaleStock(w.economy, w.markets, KES, MED, 0.4); scaleStock(w.economy, w.markets, RAU, MED, 0.4); } };
  const w = world(), strikes = [];
  play(w, 5, fever, start(w), u => {
    strikes.push(w.economy.Strike[KES]);
    if (u === 2) assert.deepEqual(quote(w, KES, MED), [102, 80]);
    if (u === 4) {
      assert.deepEqual(quote(w, HEL, KRY), [73, 57]);
      assert.equal(report(w.economy, fever(u), w.markets, HEL).Reasons[KRY], "▲ Streik in Kestrel");
      assert.deepEqual(report(w.economy, fever(u), w.markets, KES).Plants[0], ["Förderung", 0]);
    }
  });
  assert.deepEqual(strikes, [false, false, true, true, false]);
  const helped = world(), help = start(helped), quiet = [];
  play(helped, 9, fever, u => {
    help(u);
    if (u === 2) setStock(helped.economy, helped.markets, KES, MED, stock(helped.economy, helped.markets, KES, MED) + 10);
  }, () => quiet.push(helped.economy.Strike[KES]));
  assert.ok(quiet.every(s => !s));
  assert.deepEqual(quote(helped, HEL, KRY), [48, 40]);
});

test("a strike at the smelter starves Kepler of plasma and steel", () => {
  const w = world(), strike = u => (u <= 3 ? scalePlantKind("slag-refinery", HUT, 0, calm) : calm);
  play(w, 3, strike, undefined, u => {
    if (u === 2) assert.deepEqual(quote(w, KEP, PLS), [139, 99]);
  });
  assert.deepEqual(quote(w, KEP, STA), [106, 80]);
  assert.deepEqual(quote(w, HEL, KRY), [44, 36]);
  assert.equal(report(w.economy, strike(3), w.markets, KEP).Reasons[STA], "▲ Stahlwerk Helios bei 0 %");
});

test("a pirate offensive in Dortmond stops every line through it until plasma piles up there", () => {
  const w = world(), offensive = u => (u <= 4 ? blockSector("wracksaum", calm) : calm);
  play(w, 4, offensive, undefined, u => {
    if (u === 3) assert.deepEqual(quote(w, LL, PLS), [31, 0]);
  });
  assert.deepEqual(quote(w, MOR, PLS), [0, 131], "sold out in Morgenlicht");
  assert.equal(report(w.economy, offensive(4), w.markets, MOR).Reasons[PLS], "▲ Flottenlinie gesperrt");
});

test("the Helios blockade holds Frachter Sechs, freezes Helios medicine and still causes no strike", () => {
  const w = world(), blockade = conditions(true);
  setStock(w.economy, w.markets, HEL, MED, 2);
  play(w, 30, () => blockade);
  assert.equal(w.markets[HEL].Entries[MED].Stock, 2);
  assert.equal(w.economy.Strike[HEL], false);
  const r = report(w.economy, blockade, w.markets, HEL);
  assert.equal(r.Supply, 0);
  assert.equal(r.Reasons[MED], "");
  assert.equal(r.Reasons[KON], "▲ Frachter Sechs festgesetzt");
  assert.deepEqual(r.Lines.find(([name]) => name === "Frachter Sechs"), ["Frachter Sechs", false]);
  play(w, 1, () => conditions(false));
  assert.ok(stock(w.economy, w.markets, HEL, MED) > 2, "after the breakthrough the freighter and the background trade restock Helios");
});

test("a port without consumer goods runs short and its plants slow to three quarters", () => {
  const w = world();
  setStock(w.economy, w.markets, KES, KON, 0);
  const r = report(w.economy, calm, w.markets, KES);
  assert.equal(r.Supply, 1);
  assert.deepEqual(r.Plants.map(([name, usage]) => [name, usage]), [["Förderung", 0.75], ["Sonnengärten", 0.75]]);
});

test("flight time triggers a turnover every 240 seconds", () => {
  const w = world();
  advance(w.economy, calm, w.markets, 239.9);
  assert.equal(w.economy.Turnovers, 0);
  assert.ok(Math.abs(report(w.economy, calm, w.markets, KES).SecondsToTurnover - 0.1) < 1e-9);
  advance(w.economy, calm, w.markets, 0.2);
  assert.equal(w.economy.Turnovers, 1);
  assert.equal(w.economy.Clock, 0);
});

test("saved economy states are validated", () => {
  const w = world();
  play(w, 3, () => blockLine("Erzlinie", calm));
  const saved = JSON.parse(JSON.stringify(w.economy, (_, v) => (ArrayBuffer.isView(v) ? Array.from(v) : v)));
  assert.ok(valid(saved));
  for (const patch of [
    s => (s.Clock = 240), s => (s.Turnovers = -1), s => (s.Fractions[0][1] = 1), s => s.Fractions.pop(),
    s => s.Fractions[2].pop(), s => (s.NotCount[0] = 0.5), s => (s.Strike[1] = 1), s => s.Strike.pop(),
  ]) {
    const bad = JSON.parse(JSON.stringify(saved));
    patch(bad);
    assert.equal(valid(bad), false, String(patch));
  }
});

test("Kestrel without spare parts mines half as much", () => {
  const w = world();
  setStock(w.economy, w.markets, KES, 9, 0);
  assert.equal(report(w.economy, calm, w.markets, KES).Plants[0][1], 0.5);
  void TIT;
});
