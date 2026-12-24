import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { KestrelWake_create as create, KestrelWake_step as step, KestrelWake_advance as advance,
         KestrelWake_skip as skip, KestrelWake_isDone as isDone, KestrelWake_activeLine as activeLine,
         KestrelWake_scanCount as scanCount, KestrelWake_light as light, KestrelWake_fade as fade,
         KestrelWake_lines as lines, KestrelWake_lineStarts as starts, KestrelWake_stops as stops,
         KestrelWake_HatchAt as hatchAt, KestrelWake_VoiceAt as voiceAt, KestrelWake_StampAt as stampAt,
         KestrelWake_StampLine as stampLine, KestrelWake_EndAt as endAt, KestrelWake_Duration as duration,
         KestrelWake_lineLength as lineLength, KestrelWake_logEntries as logEntries,
         KestrelWake_validOrigin as validOrigin, KestrelWake_MaxTally as maxTally,
         KestrelWake_activeVideo as activeVideo, KestrelWake_captionAt as captionAt,
         KestrelWake_videoClips as videoClips, KestrelWake_clipRate as clipRate,
         KestrelWake_PreloadLead as preloadLead, KestrelWake_ClearAt as clearAt } from '../../build/Story/KestrelWake.js';

const run = (s, until, dt = 1 / 60) => {
  const cues = [];
  while (!isDone(s) && s.Time < until) { step(s, dt); cues.push(...s.Cues); s.Cues.length = 0; }
  return cues;
};

test('the scene runs from the closed hatch through every sentence to black', () => {
  assert.ok(hatchAt < voiceAt);
  for (let i = 1; i < starts.length; i++) {
    assert.ok(starts[i] >= starts[i - 1] + lineLength(lines[i - 1]), `line ${i} starts after line ${i - 1} ends`);
  }
  assert.ok(stampAt > starts[stampLine] + lineLength(lines[stampLine]));
  assert.ok(stampAt < starts[stampLine + 1], 'the stamp lands before Voss tells the pilot to breathe');
  assert.ok(duration > endAt && duration < 90, `scene stays short (${duration.toFixed(1)} s)`);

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
    'louvre', 'knock', 'locker', 'chain', 'stamp', 'air', 'yard']);
  const order = ['line:1', 'louvre', 'line:2', 'knock', 'line:3', 'locker', 'line:4', 'chain', 'line:5',
    'line:7', 'stamp', 'air', 'line:8', 'line:9', 'yard', 'line:10'].map(c => cues.indexOf(c));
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
  while (!isDone(s) && presses < 20) { advance(s); presses++; run(s, s.Time + 0.02); }
  assert.ok(isDone(s));
  assert.equal(presses, stops.length - 2 + 1, 'one press per remaining stop, one to leave the fade');
});

test('skipping into a new film lands on its cut, so its first sound still plays', () => {
  for (const [film, sound, line] of [[1, 'louvre', 2], [2, 'chain', 5]]) {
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

// Länge einer MP3 in Sekunden ohne Encoder-Verzögerung und Polster (LAME-Tag), wie in prologue.test.mjs.
function mp3Seconds(buf) {
  const rates = [[11025, 12000, 8000], null, [22050, 24000, 16000], [44100, 48000, 32000]];
  const kbps1 = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320];
  const kbps2 = [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160];
  let o = buf.toString('latin1', 0, 3) === 'ID3'
    ? 10 + ((buf[6] << 21) | (buf[7] << 14) | (buf[8] << 7) | buf[9]) : 0;
  let samples = 0, rate = 0, first = true;
  while (o + 4 <= buf.length && buf[o] === 0xff && (buf[o + 1] & 0xe0) === 0xe0) {
    const version = (buf[o + 1] >> 3) & 3, mono = (buf[o + 3] >> 6) === 3;
    rate = rates[version][(buf[o + 2] >> 2) & 3];
    const perFrame = version === 3 ? 1152 : 576;
    const kbps = (version === 3 ? kbps1 : kbps2)[buf[o + 2] >> 4];
    const size = Math.floor(perFrame / 8 * kbps * 1000 / rate) + ((buf[o + 2] >> 1) & 1);
    const tag = o + 4 + (version === 3 ? (mono ? 17 : 32) : (mono ? 9 : 17));
    const name = buf.toString('latin1', tag, tag + 4);
    if (first && (name === 'Xing' || name === 'Info')) {
      const d = tag + 141;
      samples -= (buf[d] << 4) | (buf[d + 1] >> 4);
      samples -= ((buf[d + 1] & 15) << 8) | buf[d + 2];
    } else samples += perFrame;
    first = false;
    o += size;
  }
  return samples / rate;
}

test('every recorded sentence fits its recording', () => {
  assert.equal(lines.length, 11);
  assert.ok(lines.every(l => l.Recorded), 'all eleven Voss lines are recorded');
  for (const line of lines.filter(l => l.Recorded)) {
    const seconds = mp3Seconds(readFileSync(new URL('../../public/assets/sfx/' + line.Id + '.mp3', import.meta.url)));
    assert.ok(Math.abs(line.Voice - seconds) < 0.06, `${line.Id}: Voice ${line.Voice} s, Datei ${seconds.toFixed(2)} s`);
    assert.ok(lineLength(line) > seconds, line.Id);
  }
});

test('Voss waits for an answer and the subtitles follow his pauses', () => {
  assert.ok(starts[1] - starts[0] - lines[0].Voice >= 1.4);
  lines.forEach((line, i) => {
    const shown = [];
    for (let t = 0; t <= line.Voice; t += 0.02) {
      const text = captionAt(i, starts[i] + t);
      if (shown.at(-1) !== text) shown.push(text);
    }
    assert.equal(shown.join(' '), line.Text);
  });
  assert.equal(captionAt(5, starts[5] + 3), 'Kestrel vier. Die hat ’nem Kurier gehört.');
  assert.equal(captionAt(5, starts[5] + 4), 'Bei dem war ich zu spät.');
  assert.equal(captionAt(6, starts[6] + 4), 'Und AETHERs Drohnen lassen dich in Ruhe.');
  assert.equal(captionAt(6, starts[6] + 6), 'Meistens.');
});

test('transition video timeline switches across films A to D', () => {
  assert.equal(activeVideo(0), undefined);
  assert.equal(activeVideo(hatchAt - 0.1), undefined);
  assert.deepEqual(activeVideo(hatchAt), ['/assets/intro/kestrel-erwachen.mp4', 0]);
  const [bFile, bOff] = activeVideo(starts[2]);
  assert.equal(bFile, '/assets/intro/kestrel-luft.mp4');
  assert.ok(Math.abs(bOff - 26 / 24) < 1e-9);
  const [cFile, cOff] = activeVideo(starts[5]);
  assert.equal(cFile, '/assets/intro/kestrel-plakete.mp4');
  assert.ok(Math.abs(cOff - 14 / 24) < 1e-9);
  const [dFile, dOff] = activeVideo(starts[9] + 2.5);
  assert.equal(dFile, '/assets/intro/kestrel-wrackplatz.mp4');
  assert.ok(Math.abs(dOff - 2.5) < 1e-9);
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
    // The flashlight close-up and reader lamp have fixed positions in the edits.
    if (i === 0) assert.ok(Math.abs(startAt + 7 / rate - voiceAt) < 0.08);
    if (i === 2) assert.ok(Math.abs(startAt + 516 / 24 / rate - stampAt) < 0.02);
  }
});

test('the stamp has been read before Voss speaks again and before the wreck yard', () => {
  assert.equal(clearAt, starts[stampLine + 1]);
  assert.ok(clearAt < videoClips.at(-1)[0]);
  assert.ok(clearAt - stampAt >= 2, 'stamp stays readable for at least two seconds');
  assert.ok(clearAt < endAt);
});
