import test from 'node:test';
import assert from 'node:assert/strict';
import { Playback, accuracy, maxTicks, result, seedAt, simulate, statFields, summarize } from '../../src/UI/lab-run.js';

const config = {
  Blue: { Hull: 2, Kit: 6, Skill: 1, Count: 2 },
  Red: { Hull: 1, Kit: 11, Skill: 2, Count: 1 },
  Seed: 2602
};

test('playback uses the same ticks at different frame rates, in slow motion and after scrubbing', () => {
  const normal = new Playback(config), slow = new Playback(config);
  let observed = 0;
  for (let i=0; i<60; i++) normal.advance(1/60,1,()=>observed++);
  for (let i=0; i<120; i++) slow.advance(1/30,0.25,()=>{});
  assert.equal(observed,120);
  assert.deepEqual(result(normal.state),result(slow.state));
  assert.deepEqual(normal.state.World.Player.Position,slow.state.World.Player.Position);
  normal.single(()=>observed++);
  normal.advance(0.1,4,()=>observed++);
  assert.equal(observed,121);
  assert.equal(normal.state.Tick,121);
  normal.seek(24);
  assert.equal(normal.state.Tick,24);
  assert.equal(normal.paused,true);
  normal.seek(120);
  assert.deepEqual(normal.state.World.Player.Position,slow.state.World.Player.Position);
  normal.seek(maxTicks);
  const row = simulate(config);
  assert.deepEqual(result(normal.state),row);
  normal.single(()=>assert.fail('an ended match must remain frozen'));
  normal.seek(0);
  normal.paused=false;
  for(let i=0; i<maxTicks/48 && !normal.paused; i++) normal.advance(0.1,4,()=>{});
  assert.deepEqual(result(normal.state),row);
});

test('faster threat recognition still lets aces finish attacks against less experienced pilots', () => {
  for (const Hull of [0,1,2]) {
    const side = Skill => ({Hull,Kit:0,Skill,Count:1});
    const rows = Array.from({length:16},(_,i) =>
      simulate({Blue:side(2), Red:side(1), Seed:seedAt(2602,i)}));
    const {blue,red} = summarize(rows);
    assert.ok(blue.wins > red.wins, `hull ${Hull}, ace ${blue.wins}, pilot ${red.wins}`);
  }
});

test('each step in flight skill offers an advantage over a mixed set of adaptive team engagements', () => {
  for(const higher of [1,2]){
    const rows=[];
    for (const Hull of [0,1,2]){
      const side=Skill=>({Hull,Kit:0,Skill,Count:2,Style:3});
      for(let i=0;i<16;i++){
        rows.push(simulate({Blue:side(higher),Red:side(higher-1),Seed:seedAt(2602,i)}));
      }
    }
    const {blue,red}=summarize(rows);
    assert.ok(blue.wins>red.wins && red.wins>0,`rank ${higher}, wins ${blue.wins} vs ${red.wins}`);
  }
});

test('series keep complete mirrored pairs across wraparound and weight accuracy by projectile count', () => {
  const seeds = Array.from({length:100},(_,i)=>seedAt(9999999,i));
  assert.deepEqual(seeds.slice(0,4),[9999999,9999998,1,0]);
  assert.equal(new Set(seeds).size,100);
  const a = { Shots: 10, Hits: 3, Damage: 15 }, b = { Shots: 2, Hits: 2, Damage: 11 };
  const total = summarize([
    { ticks: 120, outcome: 2, blue: a, red: b },
    { ticks: 240, outcome: 3, blue: b, red: a }
  ]);
  // Older rows without missile and system counts add up as zero.
  const none = Object.fromEntries(statFields.slice(3).map(key => [key, 0]));
  assert.deepEqual(total.blue,{wins:0,Shots:12,Hits:5,Damage:26,...none});
  assert.equal(accuracy(total.blue),500/12);
  assert.equal(total.red.wins,1);
  assert.equal(total.draws,1);
  assert.equal(total.mean,1.5);
  assert.equal(accuracy(summarize([]).blue),0);
});
