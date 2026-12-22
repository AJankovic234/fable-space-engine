// Aufgeräumtes HUD: Ferne Orte zeigen nur ihr Symbol, Text bekommt der eine unter dem Visier.
import test from "node:test";
import assert from "node:assert/strict";
import { Mat4Module_create as createMatrix, Vec3 } from "../../build/Engine/Math/Math3D.js";
import {
  HudModule_create as createHud, HudModule_clear as clear,
  HudModule_drawJumpGates as drawGates, HudModule_drawStation as drawStation,
} from "../../build/UI/Hud/HUD.js";
import { Universe_sectorByIndex as sectorByIndex } from "../../build/Universe/Shared/Universe.js";
import { SectorSights_forSector as sightsFor, SectorSights_markedFor as markedFor } from "../../build/Universe/Shared/SectorSights.js";

const sector = sectorByIndex(0);
// Weit draußen: Jedes Tor ist mehrere Kilometer entfernt.
const outside = new Vec3(0, 0, 12000);

function hudWith(scale) {
  const hud = createHud({ getContext: () => ({ setTransform() {}, clearRect() {} }) });
  hud.Width = 960;
  hud.Height = 540;
  const view = createMatrix();
  view[0] = view[5] = scale;
  return { hud, view };
}

// `clear` setzt das Visier zurück; ohne `sight` gilt die Bildmitte.
function gates(hud, view, sight) {
  clear(hud);
  if (sight) [hud.SightOn, hud.SightX, hud.SightY] = [true, sight.X, sight.Y];
  drawGates(hud, view, sector, outside);
  return [...hud.Markers];
}

const named = markers => markers.filter(m => !m.Quiet && m.Title !== "");
const corner = { X: 4, Y: 4 };

test("far gates are full diamonds without text until the sight is on one of them", () => {
  const { hud, view } = hudWith(0.0002);
  const first = gates(hud, view, corner);
  assert.ok(first.length >= 2);
  assert.ok(first.every(m => m.Title === "" && !m.Quiet && m.Radius === 8), "the diamonds stay visible");

  for (const target of first) {
    const [only, ...more] = named(gates(hud, view, target));
    assert.equal(more.length, 0);
    assert.deepEqual([only.X, only.Y], [target.X, target.Y]);
    assert.match(only.Title, / km$/, "distances read short far away");
  }
});

test("of several places under the sight only the nearest one is named", () => {
  // Ein winziger Maßstab drängt alle Tore dicht um die Bildmitte.
  const { hud, view } = hudWith(0.00001);
  const markers = gates(hud, view);
  assert.ok(markers.length >= 2);
  const [only, ...more] = named(markers);
  assert.equal(more.length, 0);
  const off = m => Math.hypot(m.X - hud.Width / 2, m.Y - hud.Height / 2);
  assert.ok(markers.every(m => off(only) <= off(m)));

  hud.InCombat = true;
  assert.ok(gates(hud, view).every(m => m.Quiet), "a fight keeps far places quiet");
});

test("the course gate keeps its name from afar", () => {
  const { hud, view } = hudWith(0.0002);
  hud.CourseGate = sector.Gates[1].TargetSectorId;
  const course = gates(hud, view, corner).find(m => m.Title.startsWith("Kurs · "));
  assert.ok(course && !course.Quiet);
});

test("the depot drops its docking hint from afar and shows it up close", () => {
  const { hud, view } = hudWith(0.0002);
  const port = sector.Outpost;
  for (const [offset, far] of [[3000, true], [600, false]]) {
    const eye = new Vec3(port.Position.X, port.Position.Y, port.Position.Z + offset);
    clear(hud);
    drawStation(hud, view, 16 / 9, port, eye, false);
    const [marker] = hud.Markers;
    assert.ok(marker.Title.startsWith(port.Name));
    assert.equal(marker.Detail === "", far);
  }
});

test("buoy lanes and ore camps stay in space but get no cockpit mark", () => {
  const all = sightsFor(0).map(s => s.Name);
  const signpost = name => /^(Tonnenstrich|Schürflager)/.test(name);
  assert.ok(all.some(n => n.startsWith("Tonnenstrich")) && all.some(n => n.startsWith("Schürflager")));
  assert.deepEqual(markedFor(0).map(s => s.Name), all.filter(n => !signpost(n)));
});
