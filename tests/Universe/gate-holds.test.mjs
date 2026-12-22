// Wirtschaft Stufe 4 (WIRTSCHAFT_2601AE.md §10): Torfrachter gesperrter Linien warten am Tor,
// die Galaxiekarte zeigt Lagen und stehende Linien.
import test from "node:test";
import assert from "node:assert/strict";
import { Universe_sectors as sectors } from "../../build/Universe/Shared/Universe.js";
import { manifests, shipPose, holdings, holdPoint, hold, heldPose } from "../../build/Universe/Shared/Traffic.js";
import { TradeSystem_createUniverseMarkets as createMarkets } from "../../build/Game/Economy/TradeSystem.js";
import { SupplyChains_lines as lines, SupplyChains_freighterSix as freighterSix } from "../../build/Game/Economy/SupplyChains.js";
import {
  Situations_create as create,
  Situations_prepare as prepare,
  Situations_step as step,
  Situations_gateHolds as gateHolds,
  Situations_gateLines as gateLines,
  Situations_chart as chart,
  Situations_hideoutCleared as hideoutCleared,
} from "../../build/Game/Missions/Situations.js";

const at = id => sectors.findIndex(s => s.Id === id);
const KES = at("outer-belt"), HEL = at("slag-refinery"), DRI = at("frontier-drift"), LL = at("wracksaum");
const [RAID, OFFENSIVE, ION] = [3, 4, 8];
const dist = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const ease = 8; // Traffic.HoldEase, als Literal nicht exportiert

function world() {
  const markets = createMarkets();
  return { markets, economy: create(markets.length, 1) };
}
function begin(w, kind, patch) {
  const s = prepare(w.economy, kind);
  patch(s);
  w.economy.Situations = [...w.economy.Situations, s];
  for (let u = 0; u <= s.Rumour - 1; u++) step(w.economy, false, w.markets, false);
  return s;
}
/** Größter Weg je 0,1 s zwischen from und to. Ein Sprung wäre ein Vielfaches des Fahrplanschritts. */
function largestStep(pose, from, to) {
  let prev = pose(from), most = 0;
  for (let t = from + 0.1; t <= to; t += 0.1) {
    const p = pose(t);
    most = Math.max(most, dist(p, prev));
    prev = p;
  }
  return most;
}

test("every gate shuttle has a waiting point just outside its gate", () => {
  sectors.forEach((sector, s) => sector.Gates.forEach((gate, g) => {
    const lane = manifests[s][g].Lane, k = holdPoint(lane);
    assert.ok(k >= 1, `${sector.Id} → ${gate.TargetSectorId} has a waiting point`);
    const d = dist(lane.Points[k], gate.Position);
    assert.ok(d > gate.TriggerRadius && d < gate.TriggerRadius + 140, `${sector.Id} → ${gate.TargetSectorId} waits ${d.toFixed(0)} m from the gate`);
  }));
});

test("on arrival a held shuttle already waits at its gate and later moves off without a jump", () => {
  const flight = manifests[KES][0], lane = flight.Lane, holds = holdings();
  const plain = largestStep(t => shipPose(flight, t)[0], 0, lane.Period);
  hold(holds, KES, 100, ["Erzlinie · Test", ""], true);
  for (const t of [100, 900, 5000]) {
    const [p, , thrust] = heldPose(holds, KES, 0, flight, t);
    assert.ok(dist(p, lane.Points[holdPoint(lane)]) < 0.01, `waiting at ${t} s`);
    assert.equal(thrust, 0);
  }
  const [other] = heldPose(holds, KES, 1, manifests[KES][1], 100);
  assert.ok(dist(other, shipPose(manifests[KES][1], 100)[0]) < 1e-9, "the other gate keeps its timetable");
  hold(holds, KES, 200, ["", ""], false);
  assert.ok(largestStep(t => heldPose(holds, KES, 0, flight, t)[0], 200, 200 + lane.Period) <= plain * 1.05);
  assert.equal(heldPose(holds, KES, 0, flight, 200 + ease + 1)[2], 1, "back at full speed after the ramp");
});

test("a shuttle stopped in flight brakes at its waiting point, and holds of another sector do not apply", () => {
  const flight = manifests[KES][0], lane = flight.Lane, holds = holdings();
  const plain = largestStep(t => shipPose(flight, t)[0], 0, lane.Period);
  hold(holds, KES, 0, ["", ""], true);
  hold(holds, KES, 30, ["Erzlinie · Test", ""], false);
  assert.ok(dist(heldPose(holds, KES, 0, flight, 30)[0], shipPose(flight, 30)[0]) < 1e-9, "no jump when the hold comes");
  assert.ok(largestStep(t => heldPose(holds, KES, 0, flight, t)[0], 30, 30 + lane.Period * 1.5) <= plain * 1.05);
  const [p, , thrust] = heldPose(holds, KES, 0, flight, 30 + lane.Period * 1.5);
  assert.ok(dist(p, lane.Points[holdPoint(lane)]) < 0.01 && thrust === 0, "within one lap it waits at the gate");
  const [elsewhere, , full] = heldPose(holds, HEL, 0, manifests[HEL][0], 500);
  assert.ok(dist(elsewhere, shipPose(manifests[HEL][0], 500)[0]) < 1e-9 && full === 1);
});

test("a raid on the ore line stops its shuttles at both gates, a rumour stops none", () => {
  const w = world(), erz = lines.findIndex(l => l.Name === "Erzlinie");
  const s = prepare(w.economy, RAID);
  Object.assign(s, { Target: erz, Sector: HEL, Hideout: 0 });
  w.economy.Situations = [s];
  assert.deepEqual([...gateHolds(w.economy, KES)], ["", "", ""], "the rumour stops nothing");
  assert.deepEqual([...chart(w.economy).Marks].map((m, i) => (m ? [i, m] : null)).filter(Boolean), [[HEL, 1]]);
  step(w.economy, false, w.markets, false);
  const toHelios = sectors[KES].Gates.findIndex(g => g.TargetSectorId === "slag-refinery");
  const toKestrel = sectors[HEL].Gates.findIndex(g => g.TargetSectorId === "outer-belt");
  assert.equal(gateHolds(w.economy, KES)[toHelios], "Erzlinie · Überfall auf die Erzlinie");
  assert.equal(gateHolds(w.economy, HEL)[toKestrel], "Erzlinie · Überfall auf die Erzlinie");
  assert.equal([...gateHolds(w.economy, KES)].filter(Boolean).length, 1);
  assert.ok([...gateHolds(w.economy, DRI)].every(r => r === ""));
  const view = chart(w.economy);
  assert.deepEqual(JSON.parse(JSON.stringify(view.Cuts)), [[Math.min(KES, HEL), Math.max(KES, HEL)]]);
  assert.equal(view.Marks[HEL], 2);
  assert.deepEqual([...view.Notes[KES]], ["Tor nach Helios · Erzlinie steht"]);
  assert.equal(view.Notes[HEL][0], "Lage · Überfall auf die Erzlinie · noch 5 Umschläge");
  assert.match(view.Notes[HEL][1], /^Hilfsziel · Versteck .+ in Helios räumen/);
  hideoutCleared(w.economy, HEL, 0);
  assert.deepEqual([...gateHolds(w.economy, KES)], ["", "", ""], "the cleared hideout frees the line");
  assert.equal(chart(w.economy).Cuts.length, 0);
});

test("a pirate offensive stops every line through the sector, also at the neighbour's gate", () => {
  const w = world();
  begin(w, OFFENSIVE, s => { s.Target = LL; });
  const reasons = [...gateHolds(w.economy, LL)];
  assert.equal(reasons.length, sectors[LL].Gates.length);
  assert.ok(reasons.every(r => r.endsWith(" · Piratenoffensive in Letzte Leine")), reasons.join(" | "));
  const toLeine = sectors[DRI].Gates.findIndex(g => g.TargetSectorId === "wracksaum");
  assert.equal(gateHolds(w.economy, DRI)[toLeine], "Südlinie, Flottenlinie und Schrottlinie · Piratenoffensive in Letzte Leine");
  const view = chart(w.economy);
  assert.equal(view.Cuts.length, sectors[LL].Gates.length);
  assert.ok([...view.Cuts].every(([a, b]) => a < b && (a === LL || b === LL)));
  assert.ok(view.Notes[DRI].includes("Tor nach Letzte Leine · Südlinie, Flottenlinie und Schrottlinie stehen"));
});

test("a global storm is listed in every sector but marks only the sectors it closes", () => {
  const w = world();
  begin(w, ION, () => {});
  const view = chart(w.economy);
  sectors.forEach((sector, i) => {
    assert.equal(view.Marks[i], sector.DangerLevel >= 3 ? 2 : 0, sector.Id);
    assert.ok(view.Notes[i].some(n => n.startsWith("Lage · Ionensturm · überall")), sector.Id);
  });
  assert.ok([...view.Cuts].every(([a, b]) => sectors[a].DangerLevel >= 3 || sectors[b].DangerLevel >= 3));
});

test("Frachter Sechs has its own story ship and never stands for a gate shuttle", () => {
  for (const [a, b] of [["frontier-drift", "outer-belt"], ["outer-belt", "slag-refinery"]]) {
    const names = [...gateLines(a, b)].map(l => l.Name);
    assert.ok(names.length > 0 && !names.includes(freighterSix), `${a} ⇄ ${b}: ${names.join(", ")}`);
  }
});
