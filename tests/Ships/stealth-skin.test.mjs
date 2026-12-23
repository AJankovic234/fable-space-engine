import test from "node:test";
import assert from "node:assert/strict";
import * as Wings from "../../build/Ships/Models/StealthWingMeshes.js";
import * as Fleet from "../../build/Ships/Models/StealthFleetMeshes.js";
import { bake } from "../../build/Ships/Models/HullLight.js";
import { StealthLivery_seam as seam } from "../../build/Ships/Models/StealthWingMeshes.js";
import { plating, material } from "../../build/Ships/Models/StealthSkin.js";
import { MeshBuilder_$ctor, MeshBuilder__Build } from "../../build/Engine/Rendering/ProceduralMeshes.js";
import { Vec3_$ctor_Z7AD9E565 as vec3 } from "../../build/Engine/Math/Math3D.js";
import { surface } from "../../build/Engine/Rendering/Materials.js";
import { Shaders_fragment as fragment } from "../../build/Engine/Rendering/WebGLRenderer.js";

const PAINT = 0, GLASS = 2;
const wing = name => [name, Wings[`StealthWingMeshes_${name}`], Wings[`StealthWingMeshes_${name}Drives`]];
const ships = [
  ...["wraith", "eclipse", "ghost", "nexus"].map(wing),
  ["void", Fleet.voidCorvette, Fleet.voidDrives],
  ...["revenant", "nightshade", "spectre", "mirage", "phantom"].map(name => [name, Fleet[name], Fleet[`${name}Drives`]]),
];

for (const [name, model, drives] of ships) {
  test(`${name}: the baked light changes colours only, never the shape or the lamps`, () => {
    const plain = model().Vertices, lit = bake([seam], drives, model()).Vertices;
    assert.equal(lit.length, plain.length);
    let darker = 0, painted = 0;
    for (let k = 0; k < lit.length; k += 10) {
      for (let c = 0; c < 6; c++) assert.equal(lit[k + c], plain[k + c]);
      const kind = surface(plain[k + 9]), lamp = kind === PAINT && plain[k + 9] > 0;
      assert.equal(surface(lit[k + 9]), kind);
      if (lamp || kind === GLASS) for (let c = 6; c < 10; c++) assert.equal(lit[k + c], plain[k + c]);
      if (kind !== PAINT || lamp) continue;
      painted++;
      if (lit[k + 7] < plain[k + 7] * 0.8) darker++;
    }
    assert.ok(darker > painted * 0.04 && darker < painted * 0.85, `${darker} of ${painted} vertices in the shade`);
  });
}

test("the skin's panels grow with the hull and never fall back to the shipyard plating", () => {
  assert.deepEqual([9.3, 23, 101.2, 170].map(plating), [1, 3, 6.5, 6.5]);
  for (const reach of [2.5, 8, 23, 48, 64, 95, 110, 170]) assert.ok(material(reach) < -4.5);
  // The stealth branch has to come first: the plating of the series ships also matches it.
  const stealth = fragment.indexOf("} else if (uMaterial < -4.5)"), yard = fragment.indexOf("} else if (uMaterial < -3.5)");
  assert.ok(stealth > 0 && yard > stealth);
});

test("the Wraith still fills the box that shots are tested against", () => {
  const { Vertices: v } = Wings.StealthWingMeshes_wraith();
  const low = [Infinity, Infinity, Infinity], high = [-Infinity, -Infinity, -Infinity];
  for (let k = 0; k < v.length; k += 10) for (let c = 0; c < 3; c++) {
    low[c] = Math.min(low[c], v[k + c]); high[c] = Math.max(high[c], v[k + c]);
  }
  // DuelFlight: centre (0, 0.91, 0), half extents (6.90, 1.84, 8.0).
  const boxLow = [-6.9, -0.93, -8], boxHigh = [6.9, 2.75, 8];
  for (let c = 0; c < 3; c++) {
    assert.ok(low[c] >= boxLow[c] - 0.1 && low[c] <= boxLow[c] + 0.35, `axis ${c}: from ${low[c]}`);
    assert.ok(high[c] <= boxHigh[c] + 0.1 && high[c] >= boxHigh[c] - 0.35, `axis ${c}: to ${high[c]}`);
  }
});

test("every slat of a louvre bay faces outwards, along its whole length", () => {
  for (const side of [-1, 1]) {
    const b = MeshBuilder_$ctor();
    Wings.StealthWingMeshes_louverBay(b, vec3(side * 9, 0, 0), side, 2, 12, 1, 10, true);
    const { Vertices: v } = MeshBuilder__Build(b), rows = new Set();
    // Slats are the only slanted paint above the frame, whose bevels end at 0.34 of the depth.
    for (let k = 0; k < v.length; k += 10) {
      const nx = v[k + 3] * side, nz = Math.abs(v[k + 5]);
      if (surface(v[k + 9]) !== PAINT || v[k + 9] > 0 || v[k] * side - 9 < 0.4 || nx < 0.2 || nz < 0.05) continue;
      rows.add(Math.round((v[k + 2] + 12) / 24 * 10));
    }
    assert.ok(rows.size >= 9, `slats seen in ${rows.size} of 10 sections`);
  }
});
