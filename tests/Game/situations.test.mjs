// Lagen der Wirtschaft (WIRTSCHAFT_2601AE.md §7, Stufe 3). Kurse stehen als [Kauf, Verkauf] in CR;
// die Szenarien folgen tools/wirtschaft/entwurf-sim.mjs.
import test from "node:test";
import assert from "node:assert/strict";
import { Universe_sectors as sectors } from "../../build/Universe/Shared/Universe.js";
import { sites } from "../../build/Game/Missions/Marauders.js";
import {
  TradeSystem_createUniverseMarkets as createMarkets,
  TradeSystem_buyPrice as ask,
  TradeSystem_sellPrice as bid,
  TradeSystem_sellGood as sellGood,
  TradeSystem_buyGood as buyGood,
  TradeSystem_createCargo as createCargo,
  TradeSystem_loadSalvage as loadSalvage,
  TradeSystem_restoreStocks as restoreStocks,
} from "../../build/Game/Economy/TradeSystem.js";
import {

  SupplyChains_lines as lines,
  SupplyChains_setStock as setStock,
  SupplyChains_stock as stock,
  SupplyChains_freighterSix as freighterSix,
} from "../../build/Game/Economy/SupplyChains.js";
import {
  Situations_catalog as catalog,
  Situations_create as create,
  Situations_prepare as prepare,
  Situations_step as step,
  Situations_turnover as turnover,
  Situations_delivered as delivered,
  Situations_hideoutCleared as hideoutCleared,
  Situations_isTarget as isTarget,
  Situations_report as report,
  Situations_radio as radio,
  Situations_raidLines as raidLines,
  Situations_offensiveSectors as offensiveSectors,
  Situations_valid as valid,
  Situations_upgrade as upgrade,
} from "../../build/Game/Missions/Situations.js";

const at = id => sectors.findIndex(s => s.Id === id);
const KES = at("outer-belt"), HEL = at("slag-refinery"), DRI = at("frontier-drift"), MOR = at("morgenlicht-bastion");
const RAU = at("kaltstrom"), LL = at("wracksaum");
const [KRY, PLS, MED, RAT, KON] = [1, 2, 5, 6, 7];
const [BARBARATAG, FEVER, SMELTER, RAID, OFFENSIVE, , , , , TARIFF] = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];
const REGIONAL = 0;

function world(seed = 1) {
  const markets = createMarkets();
  return { markets, economy: create(markets.length, seed) };
}
const quote = (w, m, g) => [ask(w.markets[m], g), bid(w.markets[m], g)];
const names = events => [...events].map(e => e.name);
/** Kündigt eine Lage an; `patch` setzt die Variante. */
function schedule(w, kind, patch = () => {}) {
  const s = prepare(w.economy, kind);
  patch(s);
  w.economy.Situations = [...w.economy.Situations, s];
  return s;
}
/** n Umschläge ohne spontane Gerüchte; liefert die Ereignisse je Umschlag. */
function play(w, n, { blockaded = false, after = () => {} } = {}) {
  const all = [];
  for (let u = 1; u <= n; u++) {
    all.push([...step(w.economy, blockaded, w.markets, false)]);
    after(u);
  }
  return all;
}
function sell(w, m, g, q) {
  const hold = createCargo(64);
  loadSalvage(hold, g, q);
  const result = sellGood(w.markets[m], hold, g, q);
  assert.ok(result.Ok, result.Message);
  return [...delivered(w.economy, false, w.markets, m, g, q)];
}
const serialise = value => JSON.parse(JSON.stringify(value, (_, v) => (ArrayBuffer.isView(v) ? Array.from(v) : v)));

test("the catalog holds ten situations, eight regional and two global", () => {
  assert.equal(catalog.length, 10, "SupplyChains.SituationKinds");
  assert.equal(new Set(catalog.map(k => k.Key)).size, catalog.length);
  assert.equal(catalog.filter(k => k.Scope === REGIONAL).length, 8);
  assert.ok(raidLines.length > 0 && raidLines.every(i => lines[i].Name !== freighterSix), "Frachter Sechs belongs to the story");
  assert.ok(offensiveSectors.every(i => sectors[i].DangerLevel >= 3 && sectors[i].Id !== "morgenlicht-bastion"));
  assert.ok(offensiveSectors.every(i => sites(i).length > 0));
});

test("every rumour comes before its situation, the first one runs no earlier than turnover six", () => {
  for (const seed of [1, 7, 4242, 99991, 123456789]) {
    const w = world(seed), rumoured = new Map(), lastEnd = new Map();
    let firstRunning = Infinity;
    for (let u = 1; u <= 3000; u++) {
      for (const e of turnover(w.economy, false, w.markets)) {
        const s = e.fields[0], kind = catalog[s?.Kind];
        if (e.name === "Rumoured") {
          rumoured.set(s.Kind, u);
          assert.ok(u >= 4);
          if (lastEnd.has(s.Kind)) assert.ok(u - lastEnd.get(s.Kind) >= 12, `cooldown of ${kind.Key}`);
        }
        if (e.name === "Began") {
          assert.equal(u - rumoured.get(s.Kind), kind.Rumour, `rumour lead of ${kind.Key}`);
          firstRunning = Math.min(firstRunning, u + 1);
        }
        if (e.name === "Ended") lastEnd.set(s.Kind, u);
      }
      const scopes = w.economy.Situations.map(s => catalog[s.Kind].Scope);
      assert.ok(scopes.filter(x => x === REGIONAL).length <= 1 && scopes.filter(x => x !== REGIONAL).length <= 1);
    }
    assert.ok(firstRunning >= 6, `seed ${seed}: first situation runs in turnover ${firstRunning}`);
    assert.ok(valid(w.economy));
  }
});

test("a situation saved and loaded midway continues with the same turnovers and situations", () => {
  const a = world(2026);
  while (!a.economy.Situations.some(s => s.Rumour === 0 && s.Elapsed >= 1)) turnover(a.economy, false, a.markets);
  const saved = serialise(a.economy), stocks = a.markets.map(m => m.Entries.map(e => e.Stock));
  assert.ok(valid(upgrade(saved)));
  const b = { markets: createMarkets(), economy: upgrade(saved) };
  b.markets.forEach((m, i) => restoreStocks(m, stocks[i]));
  for (let u = 0; u < 60; u++) {
    assert.deepEqual(names(turnover(b.economy, false, b.markets)), names(turnover(a.economy, false, a.markets)));
  }
  assert.deepEqual(b.markets.map(m => m.Entries.map(e => e.Stock)), a.markets.map(m => m.Entries.map(e => e.Stock)));
  assert.equal(b.economy.Seed, a.economy.Seed);
  assert.deepEqual(serialise(b.economy.Situations), serialise(a.economy.Situations));
});

test("mine fever: without help Kestrel strikes, ten med modules in Kestrel prevent it and pay once", () => {
  const w = world(), strikes = [];
  schedule(w, FEVER);
  assert.deepEqual(names(play(w, 1)[0]), ["Began"]);
  play(w, 5, { after: u => { strikes.push(w.economy.Strike[KES]); if (u === 2) assert.deepEqual(quote(w, KES, MED), [102, 80]); } });
  assert.deepEqual(strikes, [false, false, true, true, false]);

  const h = world(), quiet = [];
  schedule(h, FEVER);
  play(h, 2);
  const help = sell(h, KES, MED, 10);
  assert.deepEqual(names(help), ["Thanked"]);
  assert.equal(help[0].fields[0], KES);
  assert.equal(help[0].fields[1], 80);
  assert.deepEqual(names(sell(h, KES, MED, 5)), [], "Kestrel pays at most once");
  assert.equal(report(h.economy, false, h.markets, KES).Notes[1], "Hilfsziel · Med-Module liefern: 10/10 nach Kestrel, 0/10 nach Raureif · je Hafen 80 CR Dankprämie");
  play(h, 8, { after: () => quiet.push(h.economy.Strike[KES]) });
  assert.ok(quiet.every(s => !s));
});

test("helping both fever ports ends the situation early", () => {
  const w = world();
  schedule(w, FEVER);
  play(w, 2);
  assert.deepEqual(names(sell(w, KES, MED, 4)), [], "four modules lift Kestrel out of need, but the open goal pays only for ten");
  assert.deepEqual(names(sell(w, KES, MED, 6)), ["Thanked"]);
  const events = sell(w, RAU, MED, 10);
  assert.deepEqual(names(events), ["Thanked", "Ended"]);
  assert.equal(events[1].fields[1], true);
  assert.equal(w.economy.Situations.length, 0);
  assert.equal(radio(events[1])[1], "Das Fieber ist eingedämmt. Danke für die Medizin.");
});

test("buying back does not count as delivery", () => {
  const w = world();
  schedule(w, SMELTER);
  play(w, 2);
  const hold = createCargo(64);
  loadSalvage(hold, RAT, 11);
  sellGood(w.markets[HEL], hold, RAT, 11);
  delivered(w.economy, false, w.markets, HEL, RAT, 11);
  buyGood(w.markets[HEL], hold, 5000, RAT, 11);
  delivered(w.economy, false, w.markets, HEL, RAT, -11);
  assert.equal(w.economy.Situations[0].Progress[0], 0);
  assert.deepEqual(names(sell(w, HEL, RAT, 12)), ["Thanked", "Ended"], "twelve rations to Helios end the smelter strike");
  play(w, 1);
  const plant = report(w.economy, false, w.markets, HEL).Plants.find(([name]) => name === "Treibstoffwerk");
  assert.ok(plant[1] > 0, "the smelter works again");
});

test("a raid names the raided line at the market and ends when its hideout is cleared", () => {
  const w = world(), erz = lines.findIndex(l => l.Name === "Erzlinie");
  schedule(w, RAID, s => { s.Target = erz; s.Sector = HEL; s.Hideout = 0; });
  assert.equal(radio(play(w, 1)[0][0])[0], "Orlov · Helios");
  play(w, 2);
  assert.deepEqual(quote(w, HEL, KRY), [73, 57]);
  assert.equal(report(w.economy, false, w.markets, HEL).Reasons[KRY], "▲ Erzlinie überfallen");
  assert.equal(report(w.economy, false, w.markets, KES).Reasons[KRY], "▼ Erzlinie überfallen");
  assert.ok(isTarget(w.economy, HEL, 0) && !isTarget(w.economy, HEL, 1));
  assert.deepEqual([...hideoutCleared(w.economy, HEL, 1)], []);
  const events = [...hideoutCleared(w.economy, HEL, 0)];
  assert.deepEqual(names(events), ["Thanked", "Ended"]);
  assert.equal(events[0].fields[0], HEL);
  assert.ok(!isTarget(w.economy, HEL, 0));
  play(w, 1);
  assert.deepEqual(quote(w, HEL, KRY), [47, 39], "the ore line catches up within one turnover");
});

test("a pirate offensive in Dortmond piles plasma up there and empties Morgenlicht", () => {
  const w = world();
  schedule(w, OFFENSIVE, s => { s.Target = LL; });
  play(w, 1);
  play(w, 4, { after: u => {
    if (u === 3) {
      assert.deepEqual(quote(w, LL, PLS), [31, 0]);
      assert.equal(report(w.economy, false, w.markets, MOR).Reasons[PLS], "▲ Piratenoffensive");
    }
  } });
  assert.deepEqual(quote(w, MOR, PLS), [0, 131]);
  assert.equal(w.economy.Situations.length, 0, "four turnovers later the offensive is over");
});

test("clearing every hideout in the sector ends the offensive early", () => {
  const w = world();
  schedule(w, OFFENSIVE, s => { s.Target = LL; });
  play(w, 2);
  assert.ok(isTarget(w.economy, LL, 0));
  const events = [];
  for (let i = 0; i < sites(LL).length; i++) events.push(...hideoutCleared(w.economy, LL, i));
  assert.deepEqual(names(events).slice(-2), ["Thanked", "Ended"]);
});

test("the barbaratag halves the shops in Kestrel and the market names it", () => {
  const w = world();
  schedule(w, BARBARATAG);
  const first = play(w, 2);
  assert.deepEqual(names(first[0]), [], "two turnovers of rumour");
  assert.deepEqual(names(first[1]), ["Began"]);
  const notes = report(w.economy, false, w.markets, KES).Notes;
  assert.equal(notes[0], "Lage · Barbaratag in Kestrel, Helios und Raureif · noch 2 Umschläge");
  play(w, 1);
  assert.equal(report(w.economy, false, w.markets, KES).Reasons[KON], "▲ Barbaratag");
  assert.equal(report(w.economy, false, w.markets, KES).Plants[0][1], 0.75, "the mine rests only in the first festive turnover; short supply slows it");
});

test("lifting a port out of shortage pays once per situation, but only where a situation is felt", () => {
  const w = world();
  schedule(w, BARBARATAG);
  play(w, 3);
  assert.ok(w.economy.SupplyLevels[KES] >= 1, "Kestrel runs short of rations on the barbaratag");
  const relief = sell(w, KES, RAT, 8);
  assert.deepEqual(names(relief), ["Thanked"]);
  assert.match(relief[0].fields[2], /^Kestrel aus der (Not|Knappheit) geholt$/);
  assert.deepEqual(names(sell(w, KES, RAT, 4)), []);

  const calm = world();
  setStock(calm.economy, calm.markets, KES, RAT, 0);
  play(calm, 1);
  assert.ok(calm.economy.SupplyLevels[KES] >= 1);
  assert.deepEqual(names(sell(calm, KES, RAT, 8)), [], "no situation, no thanks");
});

test("while the blockade stands no situation touches the medicine in Helios", () => {
  const w = world();
  setStock(w.economy, w.markets, HEL, MED, 2);
  schedule(w, TARIFF);
  const before = stock(w.economy, w.markets, KES, MED);
  play(w, 1, { blockaded: true });
  assert.equal(w.markets[HEL].Entries[MED].Stock, 2);
  assert.ok(stock(w.economy, w.markets, KES, MED) < before * 0.7, "elsewhere the hoarding takes a third");
  assert.equal(report(w.economy, true, w.markets, HEL).Reasons[MED], "");
  assert.equal(report(w.economy, true, w.markets, DRI).Reasons[KON], "▲ Fernlinie gesperrt");
});

test("saved situation states are validated and stage-two states load without a situation", () => {
  const w = world(5);
  schedule(w, RAID, s => { s.Target = 0; s.Sector = HEL; s.Hideout = 1; });
  schedule(w, TARIFF);
  play(w, 2);
  const saved = serialise(w.economy);
  assert.ok(valid(saved));
  const old = serialise(world().economy);
  for (const key of ["Seed", "Situations", "LastEnded", "SupplyLevels", "Chronicle"]) delete old[key];
  assert.equal(valid(old), false);
  assert.ok(valid(upgrade(old)));
  assert.equal(upgrade(old).Situations.length, 0);
  for (const patch of [
    s => (s.Seed = 0), s => (s.Situations[0].Kind = 99), s => (s.Situations[0].Target = 2),
    s => (s.Situations[0].Hideout = 5), s => (s.Situations[0].Elapsed = 5), s => (s.Situations[0].Rumour = 3),
    s => (s.Situations[1].Kind = 1), s => (s.Situations[0].Paid = -1), s => (s.Situations[0].Cleared = 2),
    s => s.Situations.push(s.Situations[0]), s => (s.SupplyLevels[0] = 3), s => (s.Chronicle = [1]),
    s => (s.LastEnded[0] = 99999), s => s.LastEnded.pop(),
  ]) {
    const bad = JSON.parse(JSON.stringify(saved));
    patch(bad);
    assert.equal(valid(bad), false, String(patch));
  }
});

test("after a thousand turnovers with situations every store returns to rest once they stop", () => {
  const w = world(31337), rest = w.markets.map(m => m.Entries.map(e => e.Stock));
  for (let u = 0; u < 1000; u++) turnover(w.economy, false, w.markets);
  while (w.economy.Situations.length) step(w.economy, false, w.markets, false);
  play(w, 20);
  w.markets.forEach((m, i) => m.Entries.forEach((e, g) =>
    assert.ok(Math.abs(e.Stock - rest[i][g]) <= 1, `${sectors[i].Id} ${g}: ${e.Stock} vs ${rest[i][g]}`)));
});
