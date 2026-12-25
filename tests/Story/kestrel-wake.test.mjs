import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { mp3Seconds } from '../mp3-length.mjs';
import { KestrelWake_create as create, KestrelWake_step as step, KestrelWake_advance as advance,
         KestrelWake_skip as skip, KestrelWake_isDone as isDone, KestrelWake_activeLine as activeLine,
         KestrelWake_scanCount as scanCount, KestrelWake_light as light, KestrelWake_fade as fade,
         KestrelWake_lines as lines, KestrelWake_lineStarts as starts, KestrelWake_stops as stops,
         KestrelWake_HatchAt as hatchAt, KestrelWake_VoiceAt as voiceAt, KestrelWake_StampAt as stampAt,
         KestrelWake_StampLine as stampLine, KestrelWake_EndAt as endAt, KestrelWake_Duration as duration,
         KestrelWake_lineEnd as lineEnd, KestrelWake_MinCaption as minCaption, KestrelWake_logEntries as logEntries,
         KestrelWake_validOrigin as validOrigin, KestrelWake_MaxTally as maxTally,
         KestrelWake_activeVideo as activeVideo, KestrelWake_captionAt as captionAt,
         KestrelWake_videoClips as videoClips, KestrelWake_clipRate as clipRate,
         KestrelWake_PreloadLead as preloadLead, KestrelWake_ClearAt as clearAt } from '../../build/Story/KestrelWake.js';

/** Index of a sentence by its place in the script: a to d are the films, the number counts in them. */
const at = id => {
  const i = lines.findIndex(l => l.Id.startsWith(`kestrel_wake_${id}_`));
  assert.ok(i >= 0, id);
  return i;
};

const run = (s, until, dt = 1 / 60) => {
  const cues = [];
  while (!isDone(s) && s.Time < until) { step(s, dt); cues.push(...s.Cues); s.Cues.length = 0; }
  return cues;
};

test('the scene runs from the closed hatch through every sentence to black', () => {
  assert.ok(hatchAt < voiceAt);
  for (let i = 1; i < starts.length; i++) {
    assert.ok(starts[i] - starts[i - 1] - lines[i - 1].Voice >= 0.3, `line ${i} leaves line ${i - 1} time to end`);
    assert.ok(lineEnd(i - 1) <= starts[i], `line ${i - 1} makes room for line ${i}`);
  }
  assert.equal(stampLine, at('c7'));
  assert.ok(stampAt > lineEnd(stampLine));
  assert.ok(stampAt < starts[stampLine + 1], 'the stamp lands before Voss tells the pilot to breathe');
  assert.ok(duration > endAt && duration < 135, `scene stays short (${duration.toFixed(1)} s)`);

  const s = create('3 ABSCHÜSSE');
  assert.equal(light(0), 0);
  assert.equal(activeLine(0), -1);
  assert.equal(scanCount(0), 0);
  const cues = run(s, duration);
  assert.ok(isDone(s));
  assert.equal(fade(s.Time), 1);
  assert.equal(light(voiceAt), 1);
  assert.equal(scanCount(voiceAt), 3);
  assert.deepEqual(cues.filter(c => c.startsWith('line:')), lines.map((_, i) => `line:${i}`));
  assert.deepEqual(cues.filter(c => !c.startsWith('line:')), ['pulse', 'pulse', 'hatch', 'scan', 'scan', 'glitch', 'scan',
    'louvre', 'knock', 'locker', 'chain', 'stamp', 'air', 'knock', 'yard']);
  const line = id => `line:${at(id)}`;
  const order = [line('a3'), 'louvre', line('b1'), line('b2'), 'knock', line('b5'), 'locker', line('b6'), 'chain', line('c1'),
    line('c7'), 'stamp', 'air', line('c8'), line('c10'), line('d1'), 'yard', line('d2')].map(c => cues.indexOf(c));
  assert.ok(cues.lastIndexOf('knock') > cues.indexOf(line('c10')) && cues.lastIndexOf('knock') < cues.indexOf(line('d1')), 'he knocks on the hatch and goes');
  assert.deepEqual(order, order.toSorted((a, b) => a - b), 'the sounds fall between the sentences they belong to');
});

test('space jumps to the next stop and keeps the cue it lands on', () => {
  const s = create('');
  advance(s);
  assert.ok(Math.abs(s.Time - hatchAt) < 0.01);
  assert.deepEqual(run(s, s.Time + 0.1), ['hatch']);
  advance(s);
  assert.equal(activeLine(s.Time + 0.01), 0);
  const cues = run(s, s.Time + 0.1);
  assert.deepEqual(cues, ['line:0'], 'the scan lines jumped over stay silent');
  let presses = 0;
  while (!isDone(s) && presses < 40) { advance(s); presses++; run(s, s.Time + 0.02); }
  assert.ok(isDone(s));
  assert.equal(presses, stops.length - 2 + 1, 'one press per remaining stop, one to leave the fade');
});

test('skipping into a new film lands on its cut, so its first sound still plays', () => {
  for (const [film, sound, line] of [[1, 'louvre', at('b1')], [2, 'chain', at('c1')]]) {
    const s = create('');
    while (s.Time < videoClips[film][0] - 0.01) advance(s);
    assert.ok(Math.abs(s.Time - videoClips[film][0]) < 0.01);
    assert.deepEqual(run(s, starts[line] + 0.05), [sound, `line:${line}`]);
  }
});

test('K goes straight into the fade', () => {
  const s = create('');
  run(s, 2);
  skip(s);
  assert.equal(s.Time, endAt);
  assert.equal(activeLine(s.Time), -1);
  run(s, duration);
  assert.ok(isDone(s));
});

test('the logbook keeps the battle only as an unreadable checksum', () => {
  const [first, second] = logEntries('14 ABSCHÜSSE · 2 SCHWERE · VERBAND 3:52 GEHALTEN');
  assert.match(first[1], /Kestrel-04/);
  assert.match(second[0], /SCHLEIER-0/);
  assert.match(second[1], /14 ABSCHÜSSE/);
  assert.equal(logEntries('').length, 1, 'a prologue skipped before the battle leaves no checksum');
  assert.ok(validOrigin('x'.repeat(maxTally)));
  assert.ok(!validOrigin('x'.repeat(maxTally + 1)));
});

test('every sentence is recorded, and its length is the length of the recording', () => {
  assert.equal(lines.length, 23);
  lines.forEach((line, i) => {
    const seconds = mp3Seconds(new URL('../../public/assets/sfx/' + line.Id + '.mp3', import.meta.url));
    assert.ok(Math.abs(line.Voice - seconds) < 0.06, `${line.Id}: Voice ${line.Voice} s, Datei ${seconds.toFixed(2)} s`);
    assert.ok(lineEnd(i) > starts[i] + seconds, line.Id);
  });
});

test('the pilot asks back, and has no name until Voss gives him one', () => {
  assert.ok(lines.every(l => l.Id.endsWith('_voss') ? l.Who === 'VOSS' : l.Id.endsWith('_vier')));
  const own = lines.filter(l => l.Who !== 'VOSS'), named = at('c10');
  assert.ok(own.length >= 7, 'a talk, not a lecture');
  for (const l of own) assert.equal(l.Who, lines.indexOf(l) < named ? 'DU' : 'VIER', l.Id);
  assert.match(lines[named].Text, /^Vier\./);
  // Nobody holds a speech: after two sentences at the latest somebody else speaks or something happens.
  assert.ok(lines.every(l => l.Voice < 8));
});

test('the subtitles follow the pauses of the voices and stay long enough to read', () => {
  lines.forEach((line, i) => {
    const shown = [];
    for (let t = 0; t <= line.Voice; t += 0.02) {
      const text = captionAt(i, starts[i] + t);
      if (shown.at(-1)?.text !== text) shown.push({ text, from: t });
    }
    assert.equal(shown.map(s => s.text).join(' '), line.Text);
    shown.forEach((s, k) => {
      const until = shown[k + 1]?.from ?? lineEnd(i) - starts[i];
      assert.ok(s.text.length / (until - s.from) < 21, `${line.Id}: „${s.text}“ ${(until - s.from).toFixed(2)} s`);
    });
  });
  assert.ok(lineEnd(at('b1')) - starts[at('b1')] > 1 && minCaption >= 1.2);
  const caption = (id, t) => captionAt(at(id), starts[at(id)] + t);
  assert.equal(caption('c1', 4), 'Kestrel vier. Die hat Halden gehört, ’nem Kurier.');
  assert.equal(caption('c1', 4.5), 'Bei dem war ich zu spät.');
  assert.equal(caption('d3', 4.2), 'Dann melde ich die Nummer ab, und du stehst wieder ohne Luft da.');
  assert.equal(caption('d3', 4.6), 'Aber so schätz ich dich nicht ein.');
});

test('transition video timeline switches across films A to D', () => {
  assert.equal(activeVideo(0), undefined);
  assert.equal(activeVideo(hatchAt - 0.1), undefined);
  assert.deepEqual(activeVideo(hatchAt), ['/assets/intro/kestrel-erwachen.mp4', 0]);
  for (const [id, file, offset] of [['b1', 'kestrel-luft', 28 / 24], ['c1', 'kestrel-plakete', 14 / 24], ['d1', 'kestrel-wrackplatz', 0], ['d4', 'kestrel-wrackplatz', 376 / 24]]) {
    const [name, into] = activeVideo(starts[at(id)]);
    assert.equal(name, `/assets/intro/${file}.mp4`);
    assert.ok(Math.abs(into - offset) < 1e-9, id);
  }
});

// Filmlänge aus dem mvhd-Kopf einer MP4-Datei.
const mp4Seconds = (path) => {
  const b = readFileSync(path);
  const at = b.indexOf('mvhd');
  assert.ok(at > 0, path + ' has no mvhd box');
  const v1 = b[at + 4] === 1;
  const scale = b.readUInt32BE(at + (v1 ? 24 : 16));
  const dur = v1 ? Number(b.readBigUInt64BE(at + 28)) : b.readUInt32BE(at + 20);
  return dur / scale;
};

test('wake clips play continuously to the next line or fade without frozen frames', () => {
  for (let i = 0; i < videoClips.length; i++) {
    const [startAt, file] = videoClips[i];
    const seconds = mp4Seconds('public' + file);
    const stop = videoClips[i + 1]?.[0] ?? duration;
    assert.ok(seconds >= 15.5 && stop - preloadLead > startAt);
    const rate = clipRate(i, seconds);
    assert.ok(Math.abs(rate - 1) < 0.001, file + ' plays at its own speed');
    assert.ok(Math.abs(startAt + seconds / rate - stop) < 0.01);
    // The lamp in the pilot's eyes and the lamp of the reader have fixed places in the edits.
    if (i === 0) assert.ok(Math.abs(startAt + 128 / 24 / rate - voiceAt) < 0.02);
    if (i === 2) assert.ok(Math.abs(startAt + 848 / 24 / rate - stampAt) < 0.02);
  }
});

test('the stamp has been read before Voss speaks again and before the wreck yard', () => {
  assert.equal(clearAt, starts[stampLine + 1]);
  assert.ok(clearAt < videoClips.at(-1)[0]);
  assert.ok(clearAt - stampAt >= 2, 'stamp stays readable for at least two seconds');
  assert.ok(clearAt < endAt);
});
