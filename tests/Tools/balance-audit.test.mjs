import test from 'node:test';
import assert from 'node:assert/strict';
import { simulate, summarize } from '../../src/UI/lab-run.js';
import { auditSeries, baselineSeries, closingStats } from '../../tools/balance-audit.mjs';

const cutter = { Hull:0, Kit:0, Skill:1, Style:0, Count:1 };
const sparrow = { ...cutter, Hull:2 };
const adaptive = { ...sparrow, Style:3 };
const courier = { ...cutter, Hull:3 };

test('instant repairs are isolated replays and count both gains and losses', () => {
  const seeds = [2621,2643];
  const baseline = summarize(seeds.map(Seed => simulate({ Blue:cutter, Red:cutter, Seed })));
  const { systems, fights, timeouts, tempo, ...stats } = auditSeries(cutter,cutter,seeds,true);
  assert.deepEqual(stats,baseline);
  assert.equal(fights,seeds.length);
  assert.equal(timeouts,0);
  // Only the two original flights contribute. One pilot in the first flight
  // and both in the second recover their shields and shoot again.
  assert.deepEqual(tempo,{ breaks:3, survivedTwoSeconds:3, recovered:3, reengaged:3, short:0, long:0 });
  // Sensor repair gains one win and costs another.
  const sensors = systems[5];
  assert.equal(sensors.affected,2);
  assert.ok(sensors.shipSeconds > 0);
  assert.equal(sensors.gained,1);
  assert.equal(sensors.lost,1);
  assert.deepEqual(systems.at(-1),{ ...sensors, name:'ALLE' });
  assert.equal(systems[0].affected,0);
});

test('the audit separates simultaneous losses from live opponents at the time limit', () => {
  const mutual = auditSeries(adaptive,sparrow,[110168]);
  const timeout = auditSeries(courier,courier,[2610]);
  assert.equal(mutual.draws,1);
  assert.equal(mutual.timeouts,0);
  assert.equal(timeout.draws,1);
  assert.equal(timeout.timeouts,1);
  assert.equal(timeout.mean,90);
  assert.equal(timeout.tempo.long,1);
  assert.deepEqual(timeout.systems,[]);
});

test('M2 keeps a double loss out of the timeout analysis and measures only the last ten seconds', () => {
  const mutual = baselineSeries(adaptive,sparrow,[110168]);
  assert.equal(mutual.runs[0].outcome,3);
  assert.equal(mutual.runs[0].finish,undefined);
  assert.equal(mutual.timeouts,0);
  const { runs, timeouts, finalTenSeconds } = baselineSeries(courier,courier,[2610]);
  assert.equal(timeouts,1);
  assert.deepEqual(finalTenSeconds,{ oneOnOne:1, noShots:0, noHits:0, noHullLoss:0 });
  const {shots,hits,hullLost} = runs[0].finish;
  assert.equal(shots,58);
  assert.equal(hits,22);
  assert.ok(Math.abs(hullLost - 6) < 1e-6);
});

test('closing stats distinguish a silent orbit, misses and shield hits even without a live timeout', () => {
  const finishes = [
    {blue:1,red:1,shots:0,hits:0,hullLost:0},
    {blue:2,red:1,shots:38,hits:0,hullLost:0},
    {blue:1,red:1,shots:38,hits:2,hullLost:0},
    {blue:2,red:2,shots:60,hits:28,hullLost:40}
  ];
  assert.deepEqual(closingStats(finishes),{ oneOnOne:2, noShots:1, noHits:2, noHullLoss:3 });
});
