import test from 'node:test';
import assert from 'node:assert/strict';
import {
  Vec3, QuatModule_identity as identity, QuatModule_fromAxisAngle as axisAngle,
  QuatModule_rotateVec3 as rotate,
} from '../../build/Engine/Math/Math3D.js';
import { create, total, setTotal, balance, reinforce, recharge, sector, absorb } from '../../build/Ships/Equipment/WraithShield.js';

const close = (actual, expected) => assert.ok(Math.abs(actual - expected) < 1e-10, `${actual} vs ${expected}`);

test('damage sectors follow yaw, pitch and roll, including vertical sources', () => {
  const q = axisAngle(new Vec3(2 / 3, -1 / 3, 2 / 3), 2.4);
  for (const [direction, expected] of [
    [new Vec3(1, 0, -2), 0], [new Vec3(3, -5, -2), 1],
    [new Vec3(-2, 0, 3), 2], [new Vec3(-5, 0, 1), 3],
    [new Vec3(0, 3, 0), 0], [new Vec3(0, -3, 0), 2],
  ]) {
    assert.equal(sector(identity, direction), expected);
    assert.equal(sector(q, rotate(q, direction)), expected);
  }
  assert.equal(sector(identity, new Vec3(1, 0, -1)), 0);
  assert.equal(sector(identity, new Vec3(0, 0, 0)), 0);
});

test('only the struck sector absorbs damage and only excess reaches the hull', () => {
  const fields = create();
  assert.equal(total(fields), 120);
  assert.equal(absorb(fields, 3, 12), 0);
  assert.equal(absorb(fields, 3, 25), 7);
  assert.equal(absorb(fields, 3, 3), 3);
  assert.equal(absorb(fields, 0, -5), 0);
  assert.deepEqual([...fields], [30, 30, 30, 0]);
  assert.deepEqual([...create()], [30, 30, 30, 30]);
});

test('reinforcement draws proportionally and stops at 60 or when donors are empty', () => {
  const fields = [25, 30, 15, 5];
  reinforce(fields, 0);
  assert.deepEqual(fields, [35, 24, 12, 4]);
  for (let i = 0; i < 4; i++) reinforce(fields, 0);
  assert.equal(fields[0], 60);
  close(total(fields), 75);
  balance(fields);
  fields.forEach(x => close(x, 18.75));
  setTotal(fields, 8);
  reinforce(fields, 2);
  reinforce(fields, 2);
  assert.deepEqual(fields, [0, 0, 8, 0]);
  setTotal(fields, 500);
  assert.deepEqual(fields, [30, 30, 30, 30]);
  setTotal(fields, -1);
  assert.equal(total(fields), 0);
});

test('recharge lifts the weakest first, preserves overload and respects the total cap', () => {
  const fields = [55, 0, 5, 20];
  recharge(fields, 11);
  assert.deepEqual(fields, [55, 8, 8, 20]);
  recharge(fields, 100);
  close(total(fields), 120);
  assert.equal(fields[0], 55);
  fields.slice(1).forEach(x => close(x, 65 / 3));
  recharge(fields, -10);
  close(total(fields), 120);
  const depleted = [29.8, 30, 30, 30];
  recharge(depleted, 0.3);
  assert.deepEqual(depleted, [30, 30, 30, 30]);
});
