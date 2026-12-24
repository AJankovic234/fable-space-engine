import test from 'node:test';
import assert from 'node:assert/strict';
import { build, approachLamps, weldPoint } from '../../build/Universe/Shared/Hangar04.js';
import { build as buildRock, scale as rockScale } from '../../build/Universe/Shared/Hangar04Rock.js';
import { hangarPosition, hangarRotation, origin } from '../../build/Game/Training/DuelArena.js';
import { Vec3, QuatModule_rotateVec3 as rotate } from '../../build/Engine/Math/Math3D.js';

const structure = build(), rock = buildRock();

function checkMesh({Vertices: v, Indices: ix}, scale) {
    assert.ok(ix.length > 0 && ix.length <= 65535);
    assert.equal(ix.length % 3, 0);
    assert.equal(v.length, ix.length * 10);
    assert.ok(v.every(Number.isFinite));
    let right = -Infinity, rear = -Infinity;
    for (let i = 0; i < v.length; i += 10) {
        const p = rotate(hangarRotation, new Vec3(v[i]*scale, v[i+1]*scale, v[i+2]*scale));
        right = Math.max(right, hangarPosition.X + p.X - origin.X);
        rear = Math.max(rear, hangarPosition.Z + p.Z - origin.Z);
    }
    assert.ok(right < -20 && rear < -60, 'clear space ahead and to the right of the asteroid');
}

test('Hangar 04 and its asteroid fit two 16-bit batches clear of the opening flight lane', () => {
    checkMesh(structure, 1);
    checkMesh(rock, rockScale);
    const leftLane = approachLamps.filter(p => p.X < 0);
    const rightLane = approachLamps.filter(p => p.X > 0);
    assert.ok(leftLane.length >= 2);
    assert.deepEqual(leftLane.map(p => p.Z), rightLane.map(p => p.Z));
});

function checkClear({Vertices: v, Indices: ix}, scale, bounds) {
    const lane = bounds.map(([min,max]) => [min/scale, max/scale]);
    for (let i = 0; i < ix.length; i += 3) {
        const clear = lane.some(([min, max], axis) => {
            const a = v[10 * ix[i] + axis];
            const b = v[10 * ix[i + 1] + axis];
            const c = v[10 * ix[i + 2] + axis];
            return Math.max(a, b, c) <= min || Math.min(a, b, c) >= max;
        });
        assert.ok(clear, 'obstruction at triangle ' + i / 3);
    }
}

test('The bay, crane and passage to the aft airlock stay clear of rock', () => {
    const lane = [[-0.75, 8.75], [-3, 3.8], [-21, 22]];
    assert.ok(weldPoint.X > lane[0][1]);
    checkClear(structure, 1, lane);
    checkClear(rock, rockScale, [[-9, 16], [-3, 5], [-21, 60]]);
    checkClear(rock, rockScale, [[31, 51], [5, 26], [-9.6, -4]]);
    checkClear(rock, rockScale, [[-4, 3], [-2, 5], [-120, -26]]);
});

test('Rock shading preserves the outward side of each facet, including crater walls', () => {
    const {Vertices: v, Indices: ix} = rock;
    for (let i = 0; i < ix.length; i += 3) {
        const a = 10*ix[i], b = 10*ix[i+1], c = 10*ix[i+2];
        const ux = v[b]-v[a], uy = v[b+1]-v[a+1], uz = v[b+2]-v[a+2];
        const vx = v[c]-v[a], vy = v[c+1]-v[a+1], vz = v[c+2]-v[a+2];
        const x = uy*vz-uz*vy, y = uz*vx-ux*vz, z = ux*vy-uy*vx;
        for (const p of [a,b,c]) {
            assert.ok(Math.abs(Math.hypot(v[p+3], v[p+4], v[p+5])-1) < 1e-5);
            assert.ok(x*v[p+3]+y*v[p+4]+z*v[p+5] > 0);
        }
    }
});

test('The rock including the tunnel is closed, with opposite winding on every shared edge', () => {
    const {Vertices: v, Indices: ix} = rock;
    const vertices = Array.from(ix, i => v.subarray(10*i, 10*i + 3).join(','));
    const edges = new Set();
    for (let i = 0; i < ix.length; i++) {
        const a = vertices[i], b = vertices[i%3 === 2 ? i-2 : i+1];
        const key = a+'|'+b;
        assert.ok(!edges.has(key));
        edges.add(key);
    }
    for (const edge of edges) assert.ok(edges.has(edge.split('|').reverse().join('|')));
});
