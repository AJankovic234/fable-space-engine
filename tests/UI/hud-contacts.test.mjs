import test from "node:test";
import assert from "node:assert/strict";
import { distanceText, friendTitle, offerNearest, resetNearest, showsRange } from "../../build/UI/Hud/HudContacts.js";
import { Mat4Module_create as createMatrix, Vec3 } from "../../build/Engine/Math/Math3D.js";
import {
  HudModule_create as createHud, HudModule_clear as clear, HudModule_project as project,
  HudModule_noteHostile as noteHostile, HudModule_isNearest as isNearest,
  HudModule_rangeShown as rangeShown, HudModule_drawEnemyMarker as drawEnemyMarker,
  HudModule_flushRanges as flushRanges, HudModule_drawFriend as drawFriend,
  HudModule_drawRadarBase as drawRadarBase, HudModule_drawWorldMarkers as drawWorldMarkers,
  HudModule_drawTraffic as drawTraffic, HudModule_drawCustoms as drawCustoms,
} from "../../build/UI/Hud/HUD.js";
import { models, isFta } from "../../build/Universe/Shared/Traffic.js";
import { CapitalFlight_create as createSortie, CapitalFlight_allyPosition as allyPosition } from "../../build/Game/Flight/CapitalFlight.js";

// The colour language and the readout limits are compile-time constants of HudContacts.
const HostileTint = "rgba(255, 90, 70, 0.95)", FriendTint = "rgba(130, 240, 150, 0.95)", TargetTint = "#ffce79";
const NearestShown = 3, AttackersShown = 6;

/// A canvas context that records text and the fill colour it was drawn with.
const recorder = () => {
  const texts = [];
  const state = { fillStyle: "", strokeStyle: "" };
  const ctx = new Proxy(state, {
    get(target, key) {
      if (key === "fillText") return (text, x, y) => texts.push({ text, x, y, tint: target.fillStyle });
      if (key === "measureText") return text => ({ width: 7.2 * text.length });
      if (key in target) return target[key];
      return () => {};
    },
    set(target, key, value) { target[key] = value; return true; },
  });
  return { ctx, texts };
};

const hudWith = (width = 1280, height = 720) => {
  const { ctx, texts } = recorder();
  const hud = createHud({ getContext: () => ctx });
  hud.Width = width;
  hud.Height = height;
  hud.Ratio = 1;
  clear(hud);
  return { hud, texts };
};

/// Identity projection: world x/y in -1..1 land on the screen, anything beyond is off screen.
const view = createMatrix();

test("marker distances read in metres and switch to kilometres with a decimal comma", () => {
  assert.equal(distanceText(0), "0 m");
  assert.equal(distanceText(419.6), "420 m");
  assert.equal(distanceText(999.4), "999 m");
  assert.equal(distanceText(999.5), "1,0 km");
  assert.equal(distanceText(1249), "1,2 km");
  assert.equal(distanceText(1250), "1,3 km");
  assert.equal(distanceText(99949), "99,9 km");
  assert.equal(distanceText(123456), "123 km");
  assert.equal(distanceText(-5), "0 m");
  assert.equal(distanceText(NaN), "0 m");
  assert.equal(distanceText(420), distanceText(420.2), "the same text object serves every frame");
  assert.equal(friendTitle("CLAIRE / B-2", 138.2), "CLAIRE / B-2 · 138 m");
});

test("the nearest hostile distances stay sorted and bounded", () => {
  const slots = new Float64Array(AttackersShown);
  resetNearest(slots);
  assert.ok([...slots].every(d => d === Infinity));
  for (const d of [900, 120, 450, 60, 2000, 300, 310, 75, 5000]) offerNearest(slots, d);
  assert.deepEqual([...slots], [60, 75, 120, 300, 310, 450]);
  resetNearest(slots);
  offerNearest(slots, 40);
  assert.deepEqual([...slots.slice(0, 2)], [40, Infinity]);
});

test("a fifteen-ship fight labels the target, the nearest three and close attackers only", () => {
  const distances = Array.from({ length: 15 }, (_, i) => 100 + i * 80);
  const slots = new Float64Array(AttackersShown);
  resetNearest(slots);
  distances.forEach(d => offerNearest(slots, d));
  const shown = (i, { target = false, attacking = false, nearAim = false } = {}) =>
    showsRange(slots, target, attacking, nearAim, distances[i]);
  assert.equal(distances.filter((_, i) => shown(i)).length, NearestShown);
  assert.ok(shown(0) && shown(2) && !shown(3));
  assert.ok(shown(14, { target: true }), "the selected target always carries its distance");
  assert.ok(shown(5, { attacking: true }) && !shown(6, { attacking: true }), "attackers up to the sixth rank");
  assert.ok(shown(12, { nearAim: true }), "any contact under the sight is readable");
  assert.equal(distances.filter((_, i) => shown(i, { attacking: true })).length, AttackersShown);
});

test("the HUD counts hostiles per frame and forgets them on clear", () => {
  const { hud } = hudWith();
  for (const d of [800, 240, 90, 1500]) noteHostile(hud, d);
  assert.equal(hud.Hostiles, 4);
  assert.equal(hud.Nearest[0], 90);
  assert.ok(isNearest(hud, 800) && !isNearest(hud, 1500));
  clear(hud);
  assert.equal(hud.Hostiles, 0);
  assert.equal(hud.Nearest[0], Infinity);
});

test("the sight decides which far contacts are worth a distance", () => {
  const { hud } = hudWith();
  for (const d of [100, 200, 300, 400]) noteHostile(hud, d);
  project(hud, view, 0.05, 0, -1);
  assert.ok(rangeShown(hud, 640, 360, false, false, 400), "next to the sight");
  project(hud, view, 0.7, 0.5, -1);
  assert.ok(!rangeShown(hud, 640, 360, false, false, 400), "far from the sight, not among the nearest");
  assert.ok(rangeShown(hud, 640, 360, false, false, 300));
  assert.ok(rangeShown(hud, 640, 360, true, false, 400));
});

test("stacked contacts yield their distance to the target and to nearer ships", () => {
  const { hud, texts } = hudWith();
  const ranges = [640, 310, 520, 450];
  ranges.forEach(d => noteHostile(hud, d));
  // Four ships almost in line of sight; the farthest one is the selected target.
  ranges.forEach((d, i) => {
    project(hud, view, -0.5 + i * 0.004, 0.2, -1);
    drawEnemyMarker(hud, 16 / 9, 4, d, i === 0, false, false, false, false, "", "", true);
  });
  assert.equal(texts.length, 0, "distances wait until every marker is known");
  flushRanges(hud);
  assert.deepEqual(texts.map(t => t.text), ["640 m"], "the target bracket keeps other distances out");
  assert.equal(texts[0].tint, TargetTint);
  flushRanges(hud);
  assert.equal(texts.length, 1, "a second flush draws nothing twice");

  // Without a target the nearest ship wins the shared spot, the next one moves above its bracket.
  clear(hud);
  texts.length = 0;
  ranges.forEach(d => noteHostile(hud, d));
  ranges.forEach((d, i) => {
    project(hud, view, -0.5 + i * 0.004, 0.2, -1);
    drawEnemyMarker(hud, 16 / 9, 4, d, false, false, false, false, false, "", "", true);
  });
  flushRanges(hud);
  assert.deepEqual(texts.map(t => t.text), ["310 m", "450 m"]);
  assert.ok(texts[1].y < texts[0].y);
  assert.ok(texts.every(t => t.tint === HostileTint));
});

test("an off-screen attacker keeps a distance next to its edge arrow", () => {
  const { hud, texts } = hudWith();
  noteHostile(hud, 180);
  project(hud, view, 4, 0, -1);
  drawEnemyMarker(hud, 16 / 9, 4, 180, false, false, false, true, false, "", "VERFOLGER", true);
  flushRanges(hud);
  assert.deepEqual(texts.map(t => t.text), ["VERFOLGER · 180 m"]);
  assert.ok(texts[0].x < hud.EdgeX && hud.EdgeX > hud.Width - 60, "the text sits inward of the arrow at the right edge");
  // Without a readout only the arrow is drawn.
  project(hud, view, -4, 0, -1);
  drawEnemyMarker(hud, 16 / 9, 4, 900, false, false, false, false, false, "", "", false);
  flushRanges(hud);
  assert.equal(texts.length, 1);
});

test("friends are a green delta with name and distance, key friends keep an edge arrow", () => {
  const { hud, texts } = hudWith();
  const viewer = new Vec3(0, 0, 0);
  drawFriend(hud, view, viewer, new Vec3(0.3, 0.1, -215), "Kepler Zwei", 0.28, 110, true, false);
  drawFriend(hud, view, viewer, new Vec3(-0.4, 0.3, -600), "", 1, 44, false, true);
  drawFriend(hud, view, viewer, new Vec3(5, 0, -300), "FTA WOLFRAM", 1, 40, false, false);
  assert.equal(hud.Friends, 3, "allies out of view still count");
  assert.equal(hud.Markers.length, 2, "an ordinary ally out of view has no marker");
  const [named, quiet] = hud.Markers;
  assert.equal(named.Title, "Kepler Zwei · 215 m");
  assert.equal(named.Detail, "! HÜLLE 28 %");
  assert.equal(named.Tint, FriendTint);
  assert.equal(named.Glyph.tag, quiet.Glyph.tag);
  assert.ok(quiet.Quiet && quiet.Title === "");

  drawFriend(hud, view, viewer, new Vec3(-6, 0, 138), "CLAIRE / B-2", 0.2, 90, true, false);
  assert.equal(hud.Markers.length, 2);
  flushRanges(hud);
  assert.equal(texts.length, 1);
  assert.equal(texts[0].tint, FriendTint);
  assert.match(texts[0].text, /^! CLAIRE \/ B-2 · \d+ m$/);
  assert.ok(texts[0].x > hud.EdgeX && hud.EdgeX < 60);
});

test("the radar readout names hostile count, nearest hostile and friends, and stays away in free flight", () => {
  const { hud, texts } = hudWith();
  drawRadarBase(hud, 460, 0, 0);
  drawWorldMarkers(hud);
  assert.equal(texts.length, 0, "no contacts, no readout");

  clear(hud);
  drawRadarBase(hud, 460, 0, 0);
  for (const d of [1240, 312, 780]) noteHostile(hud, d);
  const reserved = hud.Reserved.length;
  drawWorldMarkers(hud);
  assert.deepEqual(texts.map(t => t.text), ["FEIND", "3", "312 m"]);
  assert.equal(hud.Reserved.length, reserved + 1, "labels keep clear of the readout");
  const panel = hud.Reserved[reserved];
  assert.ok(panel.X >= hud.Width * 0.5 + 92 && panel.X + panel.W <= hud.Width - 214, "between radar and score panel");

  clear(hud);
  texts.length = 0;
  drawRadarBase(hud, 760, 0, 0);
  noteHostile(hud, 1650);
  drawFriend(hud, view, new Vec3(0, 0, 0), new Vec3(9, 0, 0), "NIOB-4", 1, 40, false, false);
  drawFriend(hud, view, new Vec3(0, 0, 0), new Vec3(9, 0, 0), "RHODIUM-3", 1, 40, false, false);
  drawWorldMarkers(hud);
  assert.deepEqual(texts.map(t => t.text), ["FEIND", "1", "1,7 km", "FREUND", "2"]);

  // Without a radar in the frame (narrow window) nothing is drawn.
  clear(hud);
  texts.length = 0;
  noteHostile(hud, 100);
  drawWorldMarkers(hud);
  assert.equal(texts.length, 0);
});

test("FTA crews in cover range are friends in a fight; the two nearest give callsign and distance", () => {
  const { hud } = hudWith();
  const fta = models.findIndex(isFta);
  const civil = models.findIndex(m => m.FleetRole === "" && !m.Aether);
  assert.ok(fta >= 0 && civil >= 0);
  const ship = (Class, x, z, callsign) =>
    ({ Class, Position: new Vec3(x, 0, z), Name: models[Class].Name, Detail: callsign + " · Geleit", Broadcast: false });
  const fleet = { Contacts: [
    ship(fta, 0.2, -300, "FTA KOMPASS-01"), ship(civil, 0.1, -100, "Hafenshuttle"), undefined,
    ship(fta, -0.3, -500, "FTA KOMPASS-02"), ship(fta, 0.5, -700, "FTA KOMPASS-03"), ship(fta, 0, -900, "FTA KOMPASS-04"),
  ] };
  hud.InCombat = true;
  drawTraffic(hud, view, fleet, new Vec3(0, 0, 0));
  assert.equal(hud.Friends, 3, "the crew beyond 780 m cannot cover and the shuttle is no combat unit");
  assert.deepEqual(hud.Markers.map(m => m.Title), ["FTA KOMPASS-01 · 300 m", "FTA KOMPASS-02 · 500 m", ""]);
  assert.ok(hud.Markers.every(m => m.Tint === FriendTint));
  assert.ok(hud.Markers[2].Quiet && !hud.Markers[0].Quiet);
});

test("the escort bomber is marked like every other friend, hull warning included", () => {
  const { hud, texts } = hudWith();
  const sortie = createSortie();
  sortie.Role = 2;
  sortie.WingHull = 28;
  const ally = allyPosition(sortie);
  const blockade = { Lifted: false, Permit: 0 };
  // The identity view puts every far point off screen: the bomber keeps its edge arrow.
  drawCustoms(hud, view, blockade, sortie, new Vec3(ally.X, ally.Y, ally.Z + 215), new Vec3(1e6, 0, 0));
  assert.equal(hud.Friends, 1);
  flushRanges(hud);
  assert.ok(texts.some(t => t.text === "! Kepler Zwei · 215 m" && t.tint === FriendTint));
  // Seen on screen it is a delta with name, distance and hull.
  clear(hud);
  const near = createMatrix();
  near[0] = near[5] = 0.0003;
  drawCustoms(hud, near, blockade, sortie, new Vec3(ally.X, ally.Y, ally.Z + 215), new Vec3(1e6, 0, 0));
  const marker = hud.Markers.find(m => m.Title.startsWith("Kepler Zwei"));
  assert.equal(marker.Title, "Kepler Zwei · 215 m");
  assert.equal(marker.Detail, "! HÜLLE 28 %");
  assert.equal(marker.Tint, FriendTint);
});
