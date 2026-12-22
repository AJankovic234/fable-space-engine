import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { camera } from '../../src/UI/chart.js';
import { chartLayout, route, tryPort } from '../../build/UI/StarMap.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';

test('Kronwerk lies northeast of Morgenlicht and is reached through its gate', () => {
  const index = id => sectors.findIndex(s => s.Id === id);
  const start = index('outer-belt'), gate = index('morgenlicht-bastion'), port = index('nordermuend');
  const [nodes] = chartLayout(sectors);
  const [name, x, y] = nodes[port];
  assert.equal(name, 'Kronwerk');
  assert.ok(x > nodes[gate][1] && y < nodes[gate][2]);
  assert.deepEqual(route(start, port).slice(-2), [gate, port]);
  assert.deepEqual(route(port, gate), [port, gate]);
});

test('new systems replace projections in place without adding fictional destinations', () => {
  const systems = [...sectors];
  const [nodes, planned] = chartLayout(systems);
  assert.equal(nodes.length, systems.length);
  assert.equal(nodes.length + planned.length, 20);
  const places = [...nodes.map(([, x, y]) => [x, y]), ...planned];
  for (const [i, [x, y]] of places.entries()) {
    assert.ok(x >= 8 && x <= 92 && y >= 3 && y <= 98);
    for (const [u, v] of places.slice(0, i)) {
      assert.ok(Math.hypot(x - u, y - v) >= 12);
    }
  }
  for (const [i, [x, y]] of planned.entries()) {
    const name = 'S-' + (systems.length + 1);
    assert.equal(tryPort(name), undefined);
    systems.push({ Id: 'extra-' + i, Name: name });
    const [expanded, remaining] = chartLayout(systems);
    assert.deepEqual(expanded.at(-1), [name, x, y]);
    assert.deepEqual(remaining, planned.slice(i + 1));
  }
});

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
    const data = readFileSync(new URL(`../../public/assets/chart/${Id}.webp`, import.meta.url));
    assert.equal(data.toString('ascii', 8, 12), 'WEBP', Id);
    portraits.add(data.toString('base64'));
  }
  assert.equal(portraits.size, sectors.length);
});
