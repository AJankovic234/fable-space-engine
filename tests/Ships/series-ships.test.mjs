import test from "node:test";
import assert from "node:assert/strict";
import {
  PlayerMeshes_models as models, PlayerMeshes_seriesBare as bare, PlayerMeshes_seriesCount as seriesCount,
  PlayerMeshes_hulls as hulls,
} from "../../build/Ships/Models/PlayerMeshes.js";
import { surface } from "../../build/Engine/Rendering/Materials.js";
import { Shaders_fragment as fragment } from "../../build/Engine/Rendering/WebGLRenderer.js";

const names = ["cutter", "hauler", "sparrow", "kingfisher"];
const PAINT = 0, GLASS = 2;

for (const [i, name] of names.entries()) {
  const lit = models[i]().Vertices, plain = bare[i]().Vertices;

  test(`${name}: the baked light changes colours only, never the shape or the lamps`, () => {
    assert.equal(lit.length, plain.length);
    let darker = 0, painted = 0;
    for (let k = 0; k < lit.length; k += 10) {
      for (let c = 0; c < 6; c++) assert.equal(lit[k + c], plain[k + c]);
      const kind = surface(plain[k + 9]);
      assert.equal(surface(lit[k + 9]), kind);
      const lamp = kind === PAINT && plain[k + 9] > 0;
      if (lamp || kind === GLASS) for (let c = 6; c < 10; c++) assert.equal(lit[k + c], plain[k + c]);
      if (kind !== PAINT || lamp) continue;
      painted++;
      if (lit[k + 7] < plain[k + 7] * 0.8) darker++;
      for (let c = 6; c < 9; c++) assert.ok(lit[k + c] >= 0 && lit[k + c] <= 1);
    }
    // Shade gathers in corners and under decks, but the ship as a whole keeps its colours.
    assert.ok(darker > painted * 0.05 && darker < painted * 0.8, `${darker} of ${painted} vertices in the shade`);
  });

  test(`${name}: the engine shows a dark plug in front of its glowing core`, () => {
    for (const [exit, radius] of hulls[i].Engines) {
      let plug = 0, core = 0;
      for (let k = 0; k < plain.length; k += 10) {
        const r = Math.hypot(plain[k] - exit.X, plain[k + 1] - exit.Y) / radius;
        const depth = (exit.Z - plain[k + 2]) / radius;
        if (r < 0.26 && depth > 0.1 && depth < 0.7 && plain[k + 9] <= 0) plug++;
        if (r < 0.65 && depth > 0.8 && depth < 0.9 && plain[k + 9] > 0.9) core++;
      }
      assert.ok(plug > 30 && core > 30, `${plug} plug and ${core} core vertices`);
    }
  });
}

test("only the four series ships wear the shipyard plating", () => {
  assert.equal(seriesCount, names.length);
  assert.equal(bare.length, seriesCount);
  assert.ok(models.length > seriesCount);
  assert.ok(fragment.includes("uMaterial < -3.5"));
});
