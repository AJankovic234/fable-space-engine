import test from 'node:test';
import assert from 'node:assert/strict';
import { start, current, valid, afterRescue } from '../../build/Story/DockDialogue.js';

test('nobody waits at the dock before the rescue', () => {
  for (const home of [true, false]) assert.equal(current(home, start), undefined);
  assert.equal(valid(start), false);
});

test('all reachable pages survive JSON, with one to four choices and valid continuations', () => {
  const seen = new Set();
  function walk(state) {
    const raw = JSON.stringify(state);
    if (seen.has(raw)) return;
    seen.add(raw);
    assert.ok(valid(JSON.parse(raw)), raw);
    assert.equal(current(false, state), undefined);
    const page = current(true, state);
    if (page) {
      assert.ok(page.Replies.length >= 1 && page.Replies.length <= 4);
      for (const r of page.Replies) {
        if (r.Action.tag === 0) assert.ok(current(true, r.Next));
        walk(r.Next);
      }
    }
  }
  for (const name of ['claire','vier','cut']) walk(afterRescue(name));
  assert.equal(seen.size, 18);
});

test('the hangar conversation remembers cell nine and leaves the pilot authorization unexplained',()=>{
  const first=new Set();
  for (const key of ['claire','vier','cut']) {
    const initial=afterRescue(key);
    assert.equal(current(false,initial),undefined);
    const atHome=current(true,initial);
    assert.equal(atHome.Portrait,'silex');
    first.add(atHome.Lines.at(-1)[1]);
    const reader=atHome.Replies[1].Next;
    const story=current(true,reader).Lines.flat().join(' ');
    assert.match(story,/Dunkeln/);
    assert.doesNotMatch(story,/Parasit|Banshee|Konditionierung/i);
  }
  assert.equal(first.size,3);
  assert.equal(valid(afterRescue('voss')),false);
});
