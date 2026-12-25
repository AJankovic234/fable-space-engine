import test from 'node:test';
import assert from 'node:assert/strict';
import {existsSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import * as R from '../../build/Story/SilexRescue.js';
import * as Radio from '../../build/Story/RescueRadio.js';
import {ShipModule_createPlayer as player} from '../../build/Engine/Physics/ShipState.js';
import {Vec3} from '../../build/Engine/Math/Math3D.js';
import {createSim} from '../combat-sim.mjs';
import {mp3Seconds} from '../mp3-length.mjs';

const file = id => fileURLToPath(new URL(`../../public/assets/sfx/${id}.mp3`, import.meta.url));
const clips = Radio.voiceClips.map(([id, text, , , , seconds]) => ({id, text, seconds}));
const seconds = new Map(clips.map(c => [c.id, c.seconds]));
const phase = s => s.Phase.cases()[s.Phase.tag];
const enter = (s, name) => R.enter(s, new R.Phase(s.Phase.cases().indexOf(name), []));
const at = (p, x, z, y = 0) => new Vec3(p.X + x, p.Y + y, p.Z + z);

/** What the radio plays while the clock of a scene runs: when each recording starts. */
function played(s, until, clock = t => { s.Time = t; }) {
  const heard = [];
  for (let t = 0; t <= until; t += 0.02) {
    clock(t);
    const id = Radio.voiceOf(s)?.[0];
    if (id && id !== heard.at(-1)?.id) heard.push({id, at: t});
  }
  return heard;
}
function nobodyInterrupts(heard, scene) {
  assert.ok(heard.length > 1, scene);
  heard.slice(1).forEach((next, i) => {
    const now = heard[i], left = next.at - now.at - seconds.get(now.id);
    assert.ok(left > 0.1, `${scene}: ${next.id} talks into ${now.id} (${left.toFixed(2)} s)`);
  });
}
function transfer(answer) {
  const s = R.create(), ship = player();
  ship.Position = at(R.transport, 30, 35);
  assert.ok(R.dock(s, ship));
  R.advance(s, R.couplingTime(s));
  assert.equal(phase(s), 'Transfer');
  if (answer !== undefined) {
    R.advance(s, 60);
    assert.ok(R.answer(s, answer));
  }
  return s;
}

test('every line of the rescue has its recording, and the table knows how long it is', () => {
  assert.equal(new Set(clips.map(c => c.text)).size, clips.length, 'every wording is recorded once');
  for (const {id, seconds: noted} of clips) {
    assert.ok(existsSync(file(id)), id);
    const real = mp3Seconds(file(id));
    assert.ok(Math.abs(real - noted) < 0.02, `${id}: ${real.toFixed(2)} s, noted ${noted} s`);
  }
});

test('in free flight a line stays until it is spoken', () => {
  for (const {id, text, seconds: spoken} of clips) assert.ok(Radio.hold(text) >= spoken + 0.39, id);
  // The same with the clock of the real conversations, from the first call to the last one before the transport.
  for (const metres of [6900, 3000, 900]) {
    const s = R.create(), world = createSim().world;
    world.Player.Position = at(R.transport, 0, metres);
    nobodyInterrupts(played(s, 110, () => Radio.advance(s, world, 0.02)), `${metres} m`);
  }
});

test('nobody talks over anybody while the people change ships', () => {
  nobodyInterrupts(played(transfer(), R.choiceAt - 0.01), 'boarding');
  for (const claire of [true, false]) {
    const s = transfer(claire);
    nobodyInterrupts(played(s, R.cutAt - R.choiceAt - 0.1, t => { s.Time = R.choiceAt + t; }),
      claire ? 'Claire gets the radio' : 'Vier talks');
    const open = transfer(claire);
    R.advance(open, R.listenAt - open.Time);
    assert.ok(R.signal(open));
    if (!claire) { R.advance(open, 0.2); assert.ok(R.signal(open)); }
    const since = open.SignalAt;
    nobodyInterrupts(played(open, 18, t => { open.Time = since + t; }), claire ? 'friendly' : 'strange');
  }
});

test('the two minutes at the lock, the release and the way home keep their pauses', () => {
  for (const bearing of [true, false]) {
    const s = R.create();
    s.Reacquired = bearing;
    enter(s, 'Evacuate');
    nobodyInterrupts(played(s, 120), 'two minutes');
    enter(s, 'Release');
    nobodyInterrupts(played(s, 18), 'release');
  }
  const s = R.create();
  enter(s, 'Home');
  s.DockCallAt = 0;
  const call = R.dockCall(s), heard = played(s, R.dockTalk, t => { s.Time = call + t; });
  nobodyInterrupts(heard, 'Kestrel');
  const last = heard.at(-1);
  assert.equal(heard.length, 8);
  assert.ok(last.at + seconds.get(last.id) + 0.5 < R.dockTalk, 'the last line ends before the scene does');
});
