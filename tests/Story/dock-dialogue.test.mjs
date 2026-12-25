import test from 'node:test';
import assert from 'node:assert/strict';
import { existsSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { start, current, valid, afterRescue, voiceClips, spoken } from '../../build/Story/DockDialogue.js';
import { mp3Seconds } from '../mp3-length.mjs';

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
    assert.match(story,/Hauptsicherung.*bevor das Licht anging/);
    assert.doesNotMatch(story,/Parasit|Banshee|Konditionierung/i);
  }
  assert.equal(first.size,3);
  assert.equal(valid(afterRescue('voss')),false);
});

test('every line of the hangar conversation is recorded, and the page is spoken from top to bottom',()=>{
  const clips=new Map(voiceClips.map(([text,id,seconds])=>[text,{id,seconds}])),heard=new Set();
  assert.equal(clips.size,voiceClips.length,'every wording is recorded once');
  function walk(state) {
    const page=current(true,state);
    if (!page) return;
    const lines=page.Lines.filter(([who])=>who);
    const voices=spoken('',page);
    assert.deepEqual(voices.map(([who,id])=>[who,id]),lines.map(([who,text])=>[who,clips.get(text)?.id]),state.Page);
    voices.forEach(([,id])=>heard.add(id));
    for (const reply of page.Replies) {
      const [answer,...rest]=spoken(reply.Text,current(true,reply.Next));
      assert.equal(answer?.[0],'Vier',reply.Text);
      assert.deepEqual(rest,spoken('',current(true,reply.Next)));
      heard.add(answer[1]);
      walk(reply.Next);
    }
  }
  for (const key of ['claire','vier','cut']) walk(afterRescue(key));
  assert.equal(heard.size,clips.size,'no recording is left over');
  for (const {id,seconds} of clips.values()) {
    const file=fileURLToPath(new URL(`../../public/assets/sfx/${id}.mp3`,import.meta.url));
    assert.ok(existsSync(file),id);
    assert.ok(Math.abs(mp3Seconds(file)-seconds)<.04,`${id}: ${mp3Seconds(file).toFixed(2)} s, noted ${seconds} s`);
  }
});
