// Linienfracht (WIRTSCHAFT_2601AE.md §10): Steht eine Linie wegen einer Lage, bietet die Frachtbörse
// ihre Posten an. Die Ware kommt aus dem Lager des Starthafens und geht ins Lager des Ziels.
import test from "node:test";
import assert from "node:assert/strict";
import { Universe_sectors as sectors } from "../../build/Universe/Shared/Universe.js";
import {
  TradeSystem_createUniverseMarkets as createMarkets,
  TradeSystem_createCargo as createCargo,
  TradeSystem_freeVolume as freeVolume,
  TradeSystem_buyPrice as ask,
} from "../../build/Game/Economy/TradeSystem.js";
import { SupplyChains_lines as lines, SupplyChains_freighterSix as freighterSix } from "../../build/Game/Economy/SupplyChains.js";
import {
  Situations_create as create,
  Situations_prepare as prepare,
  Situations_step as step,
} from "../../build/Game/Missions/Situations.js";
import {
  FreightAction,
  Freight_apply as apply,
  Freight_valid as valid,
  Freight_lineOffers as offers,
  Freight_lineFee as lineFee,
  Freight_settle as settle,
  Freight_units as units,
} from "../../build/Game/Economy/Freight.js";

const at = id => sectors.findIndex(s => s.Id === id);
const KES = at("outer-belt"), HEL = at("slag-refinery"), DRI = at("frontier-drift"), RAU = at("kaltstrom");
const THE = at("aether-relay");
const [TIT, KRY, PLS, TRB, MED] = [0, 1, 2, 4, 5];
const [FEVER, RAID, ION] = [1, 3, 8];
const deliver = new FreightAction(1, []), giveBack = new FreightAction(2, []);
const acceptLine = (line, good, to, tonnes) => new FreightAction(3, [line, good, to, tonnes]);

function world() {
  const markets = createMarkets();
  return { markets, economy: create(markets.length, 1) };
}
function begin(w, kind, patch = () => {}) {
  const s = prepare(w.economy, kind);
  patch(s);
  w.economy.Situations = [...w.economy.Situations, s];
  for (let u = 0; u < s.Rumour; u++) step(w.economy, false, w.markets, false);
  return s;
}
const raidOnOreLine = w => begin(w, RAID, s => Object.assign(s, { Target: lines.findIndex(l => l.Name === "Erzlinie"), Sector: HEL, Hideout: 0 }));
const stock = (w, m, g) => w.markets[m].Entries[g].Stock;
const listed = list => [...list].map(o => `${o.Line}:${o.Good}→${sectors[o.Destination].Id}`).sort();
/** Nimmt an, führt den Lagerwechsel aus und liefert den Auftrag. */
function take(w, cargo, port, action) {
  assert.equal(apply(cargo, port, action), 0);
  assert.deepEqual([...settle(w.economy, false, w.markets, cargo.Freight, action)], []);
  return cargo.Freight;
}

test("the freight exchange offers line freight only while a situation stops the line, at its origin", () => {
  const w = world();
  assert.equal(offers(w.economy, w.markets, KES).length, 0);
  const s = prepare(w.economy, RAID);
  Object.assign(s, { Target: lines.findIndex(l => l.Name === "Erzlinie"), Sector: HEL, Hideout: 0 });
  w.economy.Situations = [s];
  assert.equal(offers(w.economy, w.markets, KES).length, 0, "a rumour offers nothing yet");
  step(w.economy, false, w.markets, false);
  assert.deepEqual(listed(offers(w.economy, w.markets, KES)), [`Erzlinie:${TIT}→slag-refinery`, `Erzlinie:${KRY}→slag-refinery`]);
  assert.deepEqual(listed(offers(w.economy, w.markets, HEL)), [`Erzlinie:${TRB}→outer-belt`]);
  assert.equal(offers(w.economy, w.markets, DRI).length, 0);
  const ore = [...offers(w.economy, w.markets, KES)].find(o => o.Good === KRY);
  assert.equal(ore.Cause, "Überfall auf die Erzlinie");
  assert.equal(ore.Stock, stock(w, KES, KRY));
});

test("ore carried for the raided line leaves Kestrel's store, refills Helios and pays the triple rate", () => {
  const w = world();
  raidOnOreLine(w);
  for (let u = 0; u < 3; u++) step(w.economy, false, w.markets, false);
  const [kestrel, helios] = [stock(w, KES, KRY), stock(w, HEL, KRY)];
  assert.ok(helios < 5, `Helios runs out of ore (${helios})`);
  const price = ask(w.markets[HEL], KRY);
  const cargo = createCargo(32);
  const job = take(w, cargo, KES, acceptLine("Erzlinie", KRY, HEL, 24));
  assert.deepEqual([job.Load.Line, job.Load.Good, job.Tonnes, job.Fee], ["Erzlinie", KRY, 24, 516]);
  assert.equal(lineFee(KES, HEL, 8), 228, "three times the 76 CR of sealed freight");
  assert.equal(freeVolume(cargo), 8);
  assert.equal(stock(w, KES, KRY), kestrel - 24);
  assert.ok(valid(job) && valid(JSON.parse(JSON.stringify(job))), "the job survives a save");
  assert.equal(apply(cargo, KES, deliver), undefined, "only at the destination");
  assert.equal(apply(cargo, HEL, deliver), 516);
  settle(w.economy, false, w.markets, job, deliver);
  assert.equal(stock(w, HEL, KRY), helios + 24);
  assert.ok(ask(w.markets[HEL], KRY) < price, "the delivery brings the ore price in Helios down");
  assert.equal(cargo.Freight, undefined);
});

test("returning line freight puts it back into the store; wrong size, space, line or story ship means no job", () => {
  const w = world();
  raidOnOreLine(w);
  const cargo = createCargo(32), before = stock(w, KES, TIT);
  const job = take(w, cargo, KES, acceptLine("Erzlinie", TIT, HEL, 8));
  assert.equal(stock(w, KES, TIT), before - 8);
  assert.equal(apply(cargo, KES, giveBack), 0);
  settle(w.economy, false, w.markets, job, giveBack);
  assert.equal(stock(w, KES, TIT), before);
  assert.equal(apply(createCargo(16), KES, acceptLine("Erzlinie", KRY, HEL, 24)), undefined, "16 t hold");
  assert.equal(apply(createCargo(32), KES, acceptLine("Erzlinie", KRY, DRI, 8)), undefined, "the line does not go there");
  assert.equal(apply(createCargo(32), DRI, acceptLine(freighterSix, MED, HEL, 8)), undefined, "Frachter Sechs is story");
  assert.equal(apply(createCargo(32), KES, acceptLine("Erzlinie", KRY, HEL, 16)), undefined, "only 8 or 24 t");
});

test("plasma takes two tonnes a unit and a two-jump line pays for both jumps", () => {
  const w = world();
  begin(w, ION);
  const plasma = [...offers(w.economy, w.markets, HEL)].find(o => o.Good === PLS && o.Destination === THE);
  assert.ok(plasma, "the ion storm stops the cold-stream line into Theta");
  assert.equal(units(PLS, 24), 12);
  const cargo = createCargo(32), before = stock(w, HEL, PLS);
  const job = take(w, cargo, HEL, acceptLine(plasma.Line, PLS, THE, 8));
  assert.equal(stock(w, HEL, PLS), before - 4);
  assert.equal(job.Fee, 3 * (8 * 6 * 2 + 50));
});

test("line freight into a fever port counts for the relief goal", () => {
  const w = world();
  const fever = begin(w, FEVER);
  begin(w, ION);
  const med = [...offers(w.economy, w.markets, DRI)].find(o => o.Good === MED && o.Destination === RAU);
  assert.ok(med, "the relay line from Drift-9 to Raureif runs through the storm");
  const cargo = createCargo(32);
  const job = take(w, cargo, DRI, acceptLine(med.Line, MED, RAU, 8));
  assert.equal(apply(cargo, RAU, deliver), job.Fee);
  settle(w.economy, false, w.markets, job, deliver);
  assert.equal(fever.Progress[1], 8, "eight med modules for Raureif");
});

test("saved line freight is checked against the line table and the fee", () => {
  const job = { Origin: KES, Destination: HEL, Tonnes: 24, Fee: 516, Load: { Line: "Erzlinie", Good: KRY } };
  assert.ok(valid(job));
  assert.ok(valid({ Origin: 0, Destination: 1, Tonnes: 8, Fee: 76 }), "sealed freight from older saves");
  for (const patch of [{ Fee: 517 }, { Tonnes: 16, Fee: lineFee(KES, HEL, 16) }, { Destination: DRI, Fee: lineFee(KES, DRI, 24) },
    { Load: { Line: freighterSix, Good: KRY } }, { Load: { Line: "Erzlinie", Good: MED } }, { Load: { Line: 5, Good: KRY } },
    { Load: { Good: KRY } }, { Origin: HEL, Destination: KES }]) {
    assert.equal(valid({ ...job, ...patch }), false, JSON.stringify(patch));
  }
});
