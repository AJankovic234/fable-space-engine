import test from 'node:test';
import assert from 'node:assert/strict';
import { comparePersonalities, runPersonalities } from '../../tools/personality-balance.mjs';

const cutter = { Hull:0, Kit:0, Skill:1, Style:0, Count:1 };

test('paired personality controls swap perspectives and loyal flies like standard when alone', () => {
  const { groups, control } = comparePersonalities(cutter,[202]);
  const [standard,,,loyal] = groups;
  assert.equal(standard.fights,2);
  assert.equal(control.red.laserDamage,control.blue.laserTaken);
  assert.equal(control.red.laserTaken,control.blue.laserDamage);
  assert.equal(standard.wins,standard.losses);
  assert.equal(standard.mateDamage,null);
  assert.equal(standard.moves,0);
  assert.deepEqual(loyal,{ ...standard, kind:3, name:'Loyal' });
});

test('a wounded wing pilot allows actual shielding moves without counting initial damage', () => {
  const { groups } = comparePersonalities({ ...cutter, Count:2 },[203]);
  const loyal = groups[3];
  assert.ok(loyal.activated > 0 && loyal.moves >= loyal.activated);
  assert.ok(loyal.activeSeconds > 0 && loyal.activeSeconds <= loyal.duration);
  assert.ok(loyal.mateDamage < 135);
  for (const row of groups) {
    assert.equal(row.wins + row.losses + row.draws,row.fights);
    assert.ok(row.timeouts <= row.draws);
    assert.ok(row.hits <= row.shots);
  }
  assert.throws(() => runPersonalities({ pairs:2 }), /durch vier/);
});
