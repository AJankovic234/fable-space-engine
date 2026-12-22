import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import { ShipCatalog_hulls as hulls } from '../../build/Ships/ShipCatalog.js';
import { regeln, bedarf, ep } from '../../src/Game/Progression/experience.js';
import { talents } from '../../src/Game/Progression/talents.js';
import { byId, preview, progress, award, level, invested, blockers, changePlan, finishPlan } from '../../src/UI/talent-preview.js';

const plan = (s, id, count = 1) => {
  for (let i = 0; i < count; i++) assert.ok(changePlan(s, byId[id], 1), id);
};

test('three five-tier trees have 39 distinct icons, complete effects and valid prerequisites', () => {
  const sprite = readFileSync(new URL('../../public/assets/icons/talents.svg', import.meta.url), 'utf8');
  assert.equal(new Set(talents.map(n => n.id)).size, 39);
  for (const tree of [0,1,2]) {
    const branch = talents.filter(n => n.tree === tree);
    assert.equal(branch.length, 13);
    assert.equal(branch.filter(n => n.master).length, 2);
    assert.equal(branch.filter(n => !n.master).reduce((sum,n) => sum + n.max, 0), [35,35,31][tree]);
  }
  for (const n of talents) {
    assert.ok(sprite.includes(`<symbol id="${n.id}"`), n.id);
    for (let step = 0; step <= n.max; step++) {
      const fx = n.value(step,hulls[0]);
      assert.ok(fx && !/NaN|undefined/.test(fx), n.id);
    }
    for (const id of n.prev) {
      assert.equal(byId[id].tree,n.tree);
      assert.equal(byId[id].tier,n.tier-1);
    }
    if (n.tier > 1 && !n.requires) assert.ok(n.prev.some(id => !byId[id].requires));
  }
});

test('EP use the shared sector bands and the 20–125% bounds, excess points stay at the cap', () => {
  assert.deepEqual(regeln.band(3), [17,27]);
  assert.equal(bedarf(1), 60);
  assert.equal(Math.round(ep(6,[17,27],5)), 98);
  assert.equal(Math.round(ep(6,[1,9],40)), 168);
  const s = preview(sectors,'start');
  s.total += award(s, sectors[0], 'auftrag24');
  assert.equal(progress(s).rank,2);
  assert.equal(progress(s).xp,0);
  s.total = 1e6;
  assert.equal(progress(s).rank,40);
  assert.ok(progress(s).xp > 0);
  assert.equal(preview([...sectors,{DangerLevel:5}]).cap,49);
  assert.equal(progress(preview(sectors,'veteran')).budget,54);
});

test('an allocation is local, consumes the shared pool and can be reverted or confirmed', () => {
  const s = preview(sectors);
  assert.equal(progress(s).free,6);
  plan(s,'h6');
  plan(s,'p2',5);
  assert.equal(progress(s).free,0);
  assert.equal(changePlan(s,byId.k1,1),false);
  finishPlan(s,false);
  assert.equal(progress(s).free,6);
  plan(s,'k1',2);
  finishPlan(s,true);
  assert.equal(level(s,'k1'),2);
  assert.equal(progress(s).pending,0);
  assert.equal(level(preview(sectors),'k1'),0);
});

test('a single predecessor is enough, undo cannot break a path or tier, planned nodes stay locked', () => {
  const s = preview(sectors,'veteran');
  plan(s,'k2',3);
  assert.equal(changePlan(s,byId.k5,1),false);
  plan(s,'k4');
  assert.equal(changePlan(s,byId.k2,-1),false);
  plan(s,'k1',3);
  plan(s,'k4',2);
  plan(s,'k7');
  assert.equal(changePlan(s,byId.k6,1),false);
  assert.equal(changePlan(s,byId.k4,-1),true);
  assert.equal(changePlan(s,byId.k4,-1),false);
  assert.equal(invested(s,2,3),8);
});

test('master talents require the trial and exclude the other choice', () => {
  const s = preview(sectors,'veteran');
  for (const [id, count] of Object.entries({h1:5,h2:5,h3:3,h6:1,h9:3,h4:2,h10:3})) plan(s,id,count);
  s.trials[0] = 7999;
  assert.ok(blockers(s,byId.h12).some(r => r.includes('Handelsbuch')));
  s.trials[0] = 8000;
  plan(s,'h12');
  assert.equal(changePlan(s,byId.h13,1),false);
  assert.equal(changePlan(s,byId.h12,-1),true);
  plan(s,'h13');
});
