import test from 'node:test';
import assert from 'node:assert/strict';
import { WorldModule_create as world } from '../../build/Engine/Physics/SimulationWorld.js';
import { arena, duel, equip, pilots, stages } from '../../tools/progression-balance.mjs';

const full = stages.at(-1);

test('the stress test flies the real loadout and repeats exactly for the same seed', () => {
  const { Player: ship } = world(1);
  assert.equal(equip(ship, full), 3, 'siphon points per hit');
  assert.deepEqual([ship.MaxHull, ship.MaxShield, Number(ship.WeaponPower.toFixed(2))], [280, 250, 1.68]);
  assert.equal(equip(ship, { ...full, hull: 5 }), 1, 'a turret battery siphons less per hit');

  const flight = () => arena({ turret: true, decoys: true, nanites: true }, 3, { ...pilots[1], limit: 45 });
  const first = flight();
  assert.deepEqual(flight(), first);
  assert.ok(first.kills > 0 && first.time > 20, `${first.kills} kills in ${first.time.toFixed(0)} s`);
});

test('a fully fitted cutter wins lab duels against the stock cutter', () => {
  const wins = [2602, 2603, 2604, 2605].map(seed => duel(full, {}, seed).win).reduce((a, b) => a + b);
  assert.ok(wins >= 3, `${wins} of 4`);
});
