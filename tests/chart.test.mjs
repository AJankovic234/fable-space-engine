import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { camera } from '../src/chart.js';
import { Universe_sectors as sectors } from '../build/Universe.js';

test('chart overview, zoom limits and panning keep the viewport inside the map', () => {
  for (const [w, h] of [[390, 540], [950, 558], [1430, 900]]) {
    assert.deepEqual(camera(w, h, 0.75, -100, 100), { k: 1, x: 0, y: 0 });
    assert.deepEqual(camera(w, h, 4, -4*w, -3*h), { k: 3, x: -2*w, y: -2*h });
    assert.deepEqual(camera(w, h, 1.5, 80, -h), { k: 1.5, x: 0, y: -h/2 });
    assert.deepEqual(camera(w, h, 2, -w/3, -h/4), { k: 2, x: -w/3, y: -h/4 });
  }
});

test('each sector has its own WebP chart portrait under its stable ID', () => {
  const portraits = new Set();
  for (const { Id } of sectors) {
    const data = readFileSync(new URL(`../public/assets/chart/${Id}.webp`, import.meta.url));
    assert.equal(data.toString('ascii', 8, 12), 'WEBP', Id);
    portraits.add(data.toString('base64'));
  }
  assert.equal(portraits.size, sectors.length);
});
