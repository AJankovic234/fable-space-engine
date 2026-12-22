// Zoll und Schattenfracht (WIRTSCHAFT_2601AE.md §10): AETHER erhebt in Morgenlicht und Kronwerk Einfuhrzoll auf
// Verkäufe. Kipper und Karst schicken Ware ohne Zollsiegel nach Morgenlicht; beim Andocken dort kann der Zoll-Scan
// sie finden.
import test from "node:test";
import assert from "node:assert/strict";
import { Universe_sectors as sectors } from "../../build/Universe/Shared/Universe.js";
import {
  TradeSystem_createUniverseMarkets as createMarkets,
  TradeSystem_createCargo as createCargo,
  TradeSystem_buyGood as buy,
  TradeSystem_sellPrice as bidOf,
  TradeSystem_pilotSellPrice as pilotBid,
  TradeSystem_sellGoodFor as sellFor,
  TradeSystem_sellAllFor as sellAllFor,
} from "../../build/Game/Economy/TradeSystem.js";
import { TradeRoutes_quoteSaleFor as quoteSale } from "../../build/Game/Economy/TradeRoutes.js";
import { Situations_create as create, Situations_prepare as prepare, Situations_step as step } from "../../build/Game/Missions/Situations.js";
import {
  FreightAction,
  Freight_apply as apply,
  Freight_settle as settle,
  Freight_valid as valid,
  Freight_shadowOffers as shadowOffers,
  Freight_shadowFits as fits,
  Freight_shadowFee as shadowFee,
  Freight_shadowRate as shadowRate,
  Freight_isShadow as isShadow,
  Freight_confiscate as confiscate,
  Freight_lineFee as lineFee,
  Customs_duties as duties,
  Customs_scan as scan,
  Customs_roll as roll,
  Customs_isPort as isCustomsPort,
} from "../../build/Game/Economy/Freight.js";

const at = id => sectors.findIndex(s => s.Id === id);
const HEL = at("slag-refinery"), DRI = at("frontier-drift"), THE = at("aether-relay"), MOR = at("morgenlicht-bastion");
const LL = at("wracksaum"), KW = at("nordermuend"), KES = at("outer-belt");
const [PLS, MED, ELE] = [2, 5, 11];
const TARIFF_AUDIT = 9;
const deliver = new FreightAction(1, []), giveBack = new FreightAction(2, []);
const acceptShadow = (run, tonnes) => new FreightAction(4, [run, tonnes]);
const KARST = "Schattenfracht Karst", KIPPER = "Schattenfracht Kipper";

function world() {
  const markets = createMarkets();
  return { markets, economy: create(markets.length, 1) };
}
const marketAt = (w, port) => w.markets.find(m => m.SectorId === sectors[port].Id);
const stock = (w, port, g) => marketAt(w, port).Entries[g].Stock;
const terms = (share = 0.2, fixer = 0) => ({ SignalLevel: 0, FixerLevel: fixer, Duties: [...duties(share)] });
const cut = bid => Math.floor(bid * 10 / 100);
function take(w, cargo, port, action) {
  assert.equal(apply(cargo, port, action), 0);
  assert.deepEqual([...settle(w.economy, false, w.markets, cargo.Freight, action)], []);
  return cargo.Freight;
}
function audit(w) {
  const s = prepare(w.economy, TARIFF_AUDIT);
  w.economy.Situations = [s];
  for (let u = 0; u < s.Rumour; u++) step(w.economy, false, w.markets, false);
  assert.equal(s.Rumour, 0, "the tariff audit is running");
}

test("AETHER levies import duty only in Morgenlicht and Kronwerk, Kronwerk by its flag law", () => {
  const open = [...duties(0.2)];
  assert.equal(open.length, sectors.length);
  open.forEach((d, i) => assert.equal(d, i === MOR ? 10 : i === KW ? 20 : 0, sectors[i].Id));
  assert.equal(duties(0.05)[KW], 5, "accredited");
  assert.equal(duties(0)[KW], 0, "banished traders pay no duty, the patrol hunts them instead");
  assert.ok(isCustomsPort(MOR) && isCustomsPort(KW) && !isCustomsPort(HEL) && !isCustomsPort(DRI));
});

test("the duty comes off each unit's bid, rounded down, and the sale names it; older terms pay none", () => {
  const w = world(), ml = marketAt(w, MOR);
  const hold = createCargo(16);
  buy(marketAt(w, THE), hold, 1e9, ELE, 5);
  const expected = [];
  for (let u = 0, s = ml.Entries[ELE].Stock; u < 5; u++) {
    const probe = { ...ml, Entries: ml.Entries.map((e, g) => (g === ELE ? { ...e, Stock: s + u } : e)) };
    expected.push(bidOf(probe, ELE));
  }
  const gross = expected.reduce((a, b) => a + b, 0), duty = expected.reduce((a, b) => a + cut(b), 0);
  assert.equal(pilotBid(terms(), ml, hold, ELE), expected[0] - cut(expected[0]), "the market shows the price after duty");
  assert.equal(pilotBid({ SignalLevel: 0, FixerLevel: 0 }, ml, hold, ELE), expected[0], "terms without Duties are duty-free");
  const sale = sellFor(terms(), ml, hold, ELE, 5);
  assert.equal(sale.CreditsDelta, gross - duty);
  assert.match(sale.Message, new RegExp(`5x Elektronik für ${gross - duty} CR verkauft\\. AETHER behält ${duty} CR Zoll ein\\.`));
  const helios = createCargo(16);
  buy(marketAt(w, THE), helios, 1e9, ELE, 2);
  const free = sellFor(terms(), marketAt(w, HEL), helios, ELE, 2);
  assert.doesNotMatch(free.Message, /Zoll/, "Helios stays duty-free");
});

test("route previews and the council bonus reckon with the price after duty", () => {
  const w = world(), ml = marketAt(w, MOR);
  const hold = createCargo(16);
  buy(marketAt(w, THE), hold, 1e9, ELE, 4);
  const [preview] = quoteSale(terms(), ml, hold);
  const sale = sellAllFor(terms(), ml, hold);
  assert.equal(preview.CreditsDelta, sale.CreditsDelta, "the preview matches the sale");
  assert.match(sale.Message, /AETHER behält \d+ CR Zoll ein\./);
  const council = createCargo(16);
  buy(marketAt(w, THE), council, 1e9, ELE, 1);
  const bid = bidOf(ml, ELE), net = bid - cut(bid), avg = council.AvgCost[ELE];
  assert.equal(pilotBid(terms(0.2, 3), ml, council, ELE), net + Math.trunc(Math.max(0, net - avg) * 15 / 100));
});

test("Kipper and Karst offer shadow freight for Morgenlicht from their own stores at four times the rate", () => {
  const w = world();
  const karst = [...shadowOffers(w.markets, LL)], kipper = [...shadowOffers(w.markets, DRI)];
  assert.deepEqual(karst.map(o => [o.Run.Name, o.Run.Good, o.Destination]), [[KARST, PLS, MOR]]);
  assert.deepEqual(kipper.map(o => [o.Run.Name, o.Run.Good, o.Destination]), [[KIPPER, MED, MOR]]);
  for (const port of [KES, HEL, THE, MOR, KW]) assert.equal(shadowOffers(w.markets, port).length, 0, sectors[port].Id);
  assert.equal(shadowRate, 4);
  assert.equal(shadowFee(LL, MOR, 8), 472, "4 × (8 t × 6 CR + 70 CR risk premium)");
  assert.equal(shadowFee(DRI, MOR, 8), 664, "two jumps via Letzte Leine");
  assert.equal(shadowFee(LL, MOR, 24), 856);
  assert.equal(karst[0].Stock, stock(w, LL, PLS));
  assert.equal(karst[0].Room, marketAt(w, MOR).Entries[PLS].MaxStock - stock(w, MOR, PLS));
  assert.ok(fits(karst[0], 8), "4 plasma cores fit");
  assert.equal(fits(karst[0], 24), false, "Morgenlicht cannot take 12 plasma cores at rest");
});

test("shadow freight leaves the fixer's store, fills Morgenlicht's on delivery, and goes back on return", () => {
  const w = world();
  const [ll, ml] = [stock(w, LL, PLS), stock(w, MOR, PLS)];
  const cargo = createCargo(16);
  const job = take(w, cargo, LL, acceptShadow(KARST, 8));
  assert.deepEqual([job.Origin, job.Destination, job.Tonnes, job.Fee, job.Load.Line, job.Load.Good], [LL, MOR, 8, 472, KARST, PLS]);
  assert.ok(isShadow(job) && valid(job) && valid(JSON.parse(JSON.stringify(job))));
  assert.equal(stock(w, LL, PLS), ll - 4);
  assert.equal(apply(cargo, LL, deliver), undefined, "only at the destination");
  assert.equal(apply(cargo, MOR, deliver), 472);
  settle(w.economy, false, w.markets, job, deliver);
  assert.equal(stock(w, MOR, PLS), ml + 4);
  const again = createCargo(16), before = stock(w, DRI, MED);
  const kipper = take(w, again, DRI, acceptShadow(KIPPER, 8));
  assert.equal(stock(w, DRI, MED), before - 8);
  assert.equal(apply(again, DRI, giveBack), 0);
  settle(w.economy, false, w.markets, kipper, giveBack);
  assert.equal(stock(w, DRI, MED), before);
  assert.equal(apply(createCargo(16), HEL, acceptShadow(KARST, 8)), undefined, "only at the fixer's port");
  assert.equal(apply(createCargo(16), LL, acceptShadow(KARST, 16)), undefined, "only 8 or 24 t");
  assert.equal(apply(createCargo(16), LL, acceptShadow("Schattenfracht Voss", 8)), undefined, "unknown fixer");
  assert.equal(apply(createCargo(8), LL, acceptShadow(KARST, 24)), undefined, "no room in the hold");
});

test("the customs scan: 20 % in Morgenlicht, Kronwerk by flag law, half in the shielded hold, doubled by the audit", () => {
  const w = world();
  assert.equal(scan(w.economy, 0.2, 0, MOR, 8), 20);
  assert.equal(scan(w.economy, 0.2, 0, KW, 8), 20, "Kronwerk open");
  assert.equal(scan(w.economy, 0.05, 0, KW, 8), 10, "Kronwerk accredited");
  assert.equal(scan(w.economy, 0, 0, KW, 8), 40, "Kronwerk banished");
  assert.equal(scan(w.economy, 0.2, 0, LL, 8), 0, "no scan outside AETHER ports");
  assert.equal(scan(w.economy, 0.2, 2, MOR, 8), 10, "8 t fit the shielded hold of the double transponder");
  assert.equal(scan(w.economy, 0.2, 2, MOR, 24), 20, "24 t do not");
  assert.equal(scan(w.economy, 0.2, 1, MOR, 8), 20, "fixer level 1 has no shielded hold");
  audit(w);
  assert.equal(scan(w.economy, 0.2, 0, MOR, 8), 40, "the tariff audit doubles the scan");
  assert.equal(scan(w.economy, 0.2, 2, MOR, 8), 40, "and x-rays the shielded hold");
});

test("the scan roll is fixed per turnover and port and leaves the situation seed alone", () => {
  const w = world(), seed = w.economy.Seed;
  const first = roll(w.economy, MOR);
  assert.equal(roll(w.economy, MOR), first, "docking again in the same turnover meets the same scan");
  assert.equal(w.economy.Seed, seed);
  let hits = 0, sum = 0;
  for (let u = 0; u < 2000; u++) {
    w.economy.Turnovers = u;
    const r = roll(w.economy, MOR);
    assert.ok(Number.isInteger(r) && r >= 0 && r <= 99);
    if (r < 20) hits++;
    sum += r;
  }
  assert.ok(hits > 340 && hits < 460, `about one scan in five finds the load (${hits} of 2000)`);
  assert.ok(Math.abs(sum / 2000 - 49.5) < 3, `rolls spread evenly (${sum / 2000})`);
});

test("a find confiscates the load into the port's store and fines the fee, at most the credits", () => {
  const w = world(), ml = stock(w, MOR, PLS);
  const cargo = createCargo(16);
  take(w, cargo, LL, acceptShadow(KARST, 8));
  assert.equal(confiscate(w.economy, w.markets, cargo, LL, 1000), undefined, "no customs in Letzte Leine");
  assert.ok(cargo.Freight, "the job stays aboard");
  assert.equal(confiscate(w.economy, w.markets, cargo, MOR, 1000), 472);
  assert.equal(cargo.Freight, undefined, "the job is void");
  assert.equal(stock(w, MOR, PLS), ml + 4, "AETHER keeps the plasma cores");
  const poor = createCargo(16);
  take(w, poor, LL, acceptShadow(KARST, 8));
  assert.equal(confiscate(w.economy, w.markets, poor, MOR, 100), 100, "the fine never exceeds the credits");
  const sealed = createCargo(16);
  assert.equal(apply(sealed, KES, new FreightAction(0, [HEL, 8])), 0);
  assert.equal(confiscate(w.economy, w.markets, sealed, MOR, 1000), undefined, "sealed freight is declared");
});

test("saved shadow freight is checked against the fixer table and the fee", () => {
  const job = { Origin: LL, Destination: MOR, Tonnes: 8, Fee: 472, Load: { Line: KARST, Good: PLS } };
  assert.ok(valid(job));
  assert.ok(valid({ Origin: DRI, Destination: MOR, Tonnes: 24, Fee: shadowFee(DRI, MOR, 24), Load: { Line: KIPPER, Good: MED } }));
  for (const patch of [{ Fee: 473 }, { Fee: lineFee(LL, MOR, 8) }, { Tonnes: 16, Fee: shadowFee(LL, MOR, 16) },
    { Origin: DRI, Fee: shadowFee(DRI, MOR, 8) }, { Destination: KW, Fee: shadowFee(LL, KW, 8) },
    { Load: { Line: KARST, Good: MED } }, { Load: { Line: "Schattenfracht Voss", Good: PLS } }, { Load: { Good: PLS } }]) {
    assert.equal(valid({ ...job, ...patch }), false, JSON.stringify(patch));
  }
});
