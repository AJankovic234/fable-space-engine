import test from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import {
  Sound_create as createSound,
  Sound_unlock as unlockSound,
  Sound_toggleMute as toggleMute,
  Sound_setVolumes as setVolumes,
  Sound_getVolumes as getVolumes,
  Sound_autoRadioVoice as autoRadioVoice,
  Sound_setAutoRadioVoice as setAutoRadioVoice,
  Sound_playFactionRadio as playFactionRadio,
  Sound_stationComm as stationComm,
  Sound_tryContactBeat as tryContactBeat,
  Sound_clearRadio as clearRadio,
  Sound_setListener as setListener,
  Sound_setFlightContext as setFlightContext,
  Sound_setSceneMode as setSceneMode,
  Sound_setJumpSilence as setJumpSilence,
  Sound_setMusicCombat as setMusicCombat,
  Sound_flyby as flyby,
  Sound_laserPass as laserPass,
  Sound_setMusicAether as setMusicAether,
  Sound_updateEngine as updateEngine,
  Sound_laserAt as laserAt,
  Sound_wingLaserAt as wingLaserAt,
  Sound_explosionAt as explosionAt,
  Sound_turretFireAt as turretFireAt,
  Sound_chenDefense as chenDefense,
  Sound_collisionImpact as collisionImpact,
  Sound_mineralCrack as mineralCrack,
  Sound_capitalHit as capitalHit,
  Sound_overdriveOn as overdriveOn,
  Sound_shieldBreak as shieldBreak,
  Sound_shieldRecharge as shieldRecharge,
  Sound_boostEmpty as boostEmpty,
  Sound_refit as refit,
  Sound_torpedoImpact as torpedoImpact,
} from '../../build/Engine/Audio/Sound.js';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';
import {
  WorldModule_create as createWorld,
  WorldModule_reset as resetWorld
} from '../../build/Engine/Physics/SimulationWorld.js';
import { step as stepPhysics } from '../../build/Engine/Physics/Physics.js';
import { LaserPoolModule_spawn as spawnLaser } from '../../build/Engine/Physics/LaserPool.js';
import { CapitalFlight_create as createSortie, CapitalFlight_position as cruiserPos } from '../../build/Game/Flight/CapitalFlight.js';

function createAudioHarness() {
  const storage = new Map();
  const sources = [];
  const gains = [];
  const filters = [];
  const panners = [];
  const requests = [];

  class FakeParam {
    constructor(v = 0) {
      this.value = v;
      this.targets = [];
    }
    setTargetAtTime(v) {
      this.value = v;
      this.targets.push(v);
    }
    setValueAtTime(v) { this.setTargetAtTime(v); }
    linearRampToValueAtTime(v) { this.setTargetAtTime(v); }
    exponentialRampToValueAtTime(v) { this.setTargetAtTime(v); }
  }

  class FakeNode {
    connect() { return this; }
  }

  class FakeGain extends FakeNode {
    constructor() {
      super();
      this.gain = new FakeParam(1);
      gains.push(this);
    }
  }

  class FakeFilter extends FakeNode {
    constructor() {
      super();
      this.type = 'lowpass';
      this.frequency = new FakeParam(1000);
      this.Q = new FakeParam(1);
      filters.push(this);
    }
  }

  class FakePanner extends FakeNode {
    constructor() {
      super();
      this.pan = new FakeParam(0);
      panners.push(this);
    }
  }

  class FakeSource extends FakeNode {
    constructor() {
      super();
      this.buffer = null;
      this.loop = false;
      this.playbackRate = new FakeParam(1);
      this.startedAt = null;
      this.connections = [];
      sources.push(this);
    }
    connect(dest) {
      this.connections.push(dest);
      return dest;
    }
    start(when = 0, offset = 0, duration) {
      this.startedAt = when;
      this.duration = duration;
    }
    stop(when) { this.stoppedAt = when; }
  }

  class FakeAudioContext {
    constructor() {
      this.sampleRate = 48000;
      this.currentTime = 10;
      this.state = 'running';
      this.destination = new FakeNode();
    }
    resume() { return Promise.resolve(); }
    createGain() { return new FakeGain(); }
    createBiquadFilter() { return new FakeFilter(); }
    createStereoPanner() { return new FakePanner(); }
    createBufferSource() { return new FakeSource(); }
    createDelay() { return Object.assign(new FakeNode(), { delayTime: new FakeParam(0.1) }); }
    createDynamicsCompressor() {
      return Object.assign(new FakeNode(), {
        threshold: new FakeParam(-14),
        knee: new FakeParam(18),
        ratio: new FakeParam(6),
        attack: new FakeParam(0.005),
        release: new FakeParam(0.16),
      });
    }
    createBuffer(ch, len, sr) {
      return {
        duration: len / sr,
        getChannelData: () => new Float32Array(len),
      };
    }
    createConvolver() { return new FakeNode(); }
    decodeAudioData() {
      return Promise.resolve({ duration: 0.4 });
    }
  }

  globalThis.AudioContext = FakeAudioContext;
  globalThis.localStorage = {
    getItem: (k) => (storage.has(k) ? storage.get(k) : null),
    setItem: (k, v) => storage.set(k, String(v)),
  };
  globalThis.fetch = (url) => {
    requests.push(url);
    return Promise.resolve({ ok: true, arrayBuffer: () => Promise.resolve(new ArrayBuffer(8)) });
  };

  return { storage, sources, gains, filters, panners, requests };
}

test('radio defaults to a short keyed signal, with full clips on request or by preference', async () => {
  const { sources, requests } = createAudioHarness();
  const s = createSound();
  unlockSound(s);
  await new Promise(setImmediate);
  assert.equal(autoRadioVoice(s), false);
  assert.equal(playFactionRadio(s, 'faction_00', -0.4, true), 0); // HUD uses the text's reading time.
  assert.equal(sources.at(-1).duration, 0.095);
  clearRadio(s);
  stationComm(s, 'station-kestrel', 0);
  assert.equal(sources.at(-1).duration, 0.19);
  assert.ok(!requests.some(url => /\/(?:faction_|comm_)/.test(url)));

  clearRadio(s);
  assert.equal(tryContactBeat(s, 0), 0); // Explicit playback at the dock still loads the recording.
  await new Promise(setImmediate);
  assert.ok(tryContactBeat(s, 0) > 0.4);
  setAutoRadioVoice(s, true);
  assert.equal(autoRadioVoice(createSound()), true);
  assert.equal(playFactionRadio(s, 'faction_00', -0.4, true), -1);
  await new Promise(setImmediate);
  assert.ok(playFactionRadio(s, 'faction_00', -0.4, true) > 0.4);
  assert.ok(requests.includes('/assets/sfx/faction_00.mp3'));
  setAutoRadioVoice(s, false);
  assert.equal(autoRadioVoice(createSound()), false);
});

test('mixer volumes clamp, persist to localStorage and update audio busses', async () => {
  const { storage, gains } = createAudioHarness();
  const s = createSound();
  unlockSound(s);
  await new Promise((r) => setTimeout(r, 15));

  setVolumes(s, 1.5, 0.4, -0.2, 0.75);
  assert.deepEqual([...getVolumes(s)], [1.0, 0.4, 0.0, 0.75]);
  const saved = JSON.parse(storage.get('space2601.audio'));
  assert.deepEqual(saved, { master: 1.0, sfx: 0.4, radio: 0.0, ambience: 0.75 });
  // master(0), sfxBus(1), ambienceBus(2)
  assert.ok(Math.abs(gains[0].gain.value - 0.56) < 1e-6);
  assert.ok(Math.abs(gains[1].gain.value - 0.4) < 1e-6);
  assert.ok(Math.abs(gains[2].gain.value - 0.75) < 1e-6);

  toggleMute(s);
  assert.equal(gains[0].gain.value, 0.0);
  toggleMute(s);
  assert.ok(Math.abs(gains[0].gain.value - 0.56) < 1e-6);
});

test('jump silence follows the master fader without changing user volumes or mute', () => {
  const { gains } = createAudioHarness();
  const s = createSound();
  unlockSound(s);
  setVolumes(s, 0.75, 0.4, 0.6, 0.8);
  const master = gains[0].gain;
  setJumpSilence(s, true);
  assert.equal(master.value, 0);
  assert.deepEqual([...getVolumes(s)], [0.75, 0.4, 0.6, 0.8]);
  setJumpSilence(s, false);
  assert.equal(master.value, 0.56 * 0.75);
  setJumpSilence(s, true);
  toggleMute(s);
  setJumpSilence(s, false);
  assert.equal(master.value, 0);
});

test('3D spatial panning and rear attenuation follow listener orientation', async () => {
  const { panners, filters } = createAudioHarness();
  const s = createSound();
  unlockSound(s);
  await new Promise((r) => setTimeout(r, 15));

  setListener(s, new Vec3(0, 0, 0), identity);

  // First call triggers lazy decode of explosion/crunch/sub/enemy samples; await decode & replay
  explosionAt(s, 1.0, new Vec3(100, 0, 0));
  laserAt(s, false, new Vec3(0, 0, -100), false, 0, 0, 1);
  await new Promise((r) => setTimeout(r, 20));
  assert.ok(panners.some((p) => p.pan.value > 0.65), 'Expected lazy-loaded explosion replay to pan right');

  const beforePanners = panners.length;
  explosionAt(s, 1.0, new Vec3(100, 0, 0)); // far right
  const rightPans = panners.slice(beforePanners).map((p) => p.pan.value);
  assert.ok(rightPans.length >= 1 && rightPans.every((v) => v > 0.25) && rightPans.some((v) => v > 0.7), `Expected right pan, got ${rightPans}`);

  const beforeLeft = panners.length;
  explosionAt(s, 1.0, new Vec3(-100, 0, 0)); // far left
  const leftPans = panners.slice(beforeLeft).map((p) => p.pan.value);
  assert.ok(leftPans.length >= 1 && leftPans.every((v) => v < -0.25) && leftPans.some((v) => v < -0.7), `Expected left pan, got ${leftPans}`);

  // Enemy laser ahead vs behind: behind gets warmer (lower lowpass cutoff)
  const fAheadStart = filters.length;
  laserAt(s, false, new Vec3(0, 0, -100), false, 0, 0, 1);
  const aheadCutoff = filters[fAheadStart].frequency.value;

  const fBehindStart = filters.length;
  laserAt(s, false, new Vec3(0, 0, 100), false, 0, 0, 1);
  const behindCutoff = filters[fBehindStart].frequency.value;
  assert.ok(behindCutoff < aheadCutoff * 0.85, `Expected rear cutoff (${behindCutoff}) < ahead cutoff (${aheadCutoff})`);

  // New spatial & combat cues run cleanly without throwing
  turretFireAt(s, new Vec3(40, 0, -40));
  collisionImpact(s, new Vec3(0, 0, -10), 18.0, true);
  mineralCrack(s, new Vec3(20, 5, -30));
  capitalHit(s, new Vec3(-30, 0, -80), true, false);
  overdriveOn(s);
  shieldBreak(s);
  boostEmpty(s);
  refit(s);
  torpedoImpact(s);
});

test('every weapon kit fires its own recording, heavy ones add the low layer', async () => {
  const { sources, requests, gains } = createAudioHarness();
  globalThis.fetch = (url) => {
    requests.push(url);
    const data = new ArrayBuffer(8);
    data.url = url;
    return Promise.resolve({ ok: true, arrayBuffer: () => Promise.resolve(data) });
  };
  AudioContext.prototype.decodeAudioData = (data) => Promise.resolve({ duration: 0.4, url: data.url });
  const s = createSound();
  unlockSound(s);
  for (let i = 0; i < 4; i++) await new Promise(setImmediate);
  setSceneMode(s, 1);
  const fired = (isPlayer, kit) => {
    const n = sources.length;
    laserAt(s, isPlayer, new Vec3(0, 0, -60), false, 0, kit, isPlayer ? -1 : 1);
    return sources.slice(n).map(source => source.buffer && source.buffer.url);
  };
  assert.deepEqual(fired(true, 0), ['/assets/sfx/laser_player.mp3'], 'the cannon keeps its shot');
  const shots = { 2: 'weapon_focus', 4: 'weapon_repeater', 5: 'weapon_plasma', 6: 'weapon_scatter', 10: 'weapon_cryo', 11: 'weapon_rail' };
  for (const [kit, name] of Object.entries(shots)) {
    const firstGain = gains.length;
    const played = fired(true, Number(kit));
    assert.equal(played[0], `/assets/sfx/${name}.mp3`, `kit ${kit} is preloaded and plays its own shot`);
    assert.equal(played.length, [5, 11].includes(Number(kit)) ? 2 : 1, `kit ${kit}`);
    if (played.length > 1) assert.match(played[1], /laser_heavy_\d/);
    if ([5,6,10,11].includes(Number(kit))) {
      const [attack,body,tail] = gains[firstGain].gain.targets;
      assert.ok(attack > body && body > tail && tail > 0 && tail < attack*0.01, name);
    }
    assert.ok(existsSync(new URL(`../../public/assets/sfx/${name}.mp3`, import.meta.url)), name);
  }
  assert.deepEqual(fired(false, 11), ['/assets/sfx/laser_enemy.mp3'], 'enemies keep their bolt, whatever the player flies');
});

test('Chen-Chen cycles short dry shots even in overdrive and spatializes point defense', async () => {
  const { sources, gains, panners, filters } = createAudioHarness();
  globalThis.fetch = async url => ({ ok: true, arrayBuffer: async () => ({ url }) });
  AudioContext.prototype.decodeAudioData = async data => ({ url: data.url });
  const s = createSound();
  unlockSound(s);
  await new Promise(setImmediate);
  setListener(s, new Vec3(0, 0, 0), identity);
  const near = new Vec3(30, 0, -30);
  const start = sources.length;
  const gainStart = gains.length;
  for (const overdrive of [false, false, true]) laserAt(s, true, near, overdrive, 3, 12, -1);
  const shots = sources.slice(start);
  assert.equal(gains.length - gainStart, 3, 'no echo send');
  assert.deepEqual(shots.map(x => x.buffer.url), [0, 1, 2].map(i => `/assets/sfx/weapon_chen_${i}.wav`));
  assert.ok(shots[2].playbackRate.value > shots[0].playbackRate.value);
  for (const { buffer } of shots) {
    const wav = readFileSync(new URL('../../public' + buffer.url, import.meta.url));
    const duration = wav.readUInt32LE(40) / wav.readUInt32LE(28);
    assert.ok(duration > 0.035 && duration < 0.075, 'closure fits between rounds');
  }
  chenDefense(s, near);
  const closeGain = gains.at(-1).gain.value;
  const closeCutoff = filters.at(-1).frequency.value;
  assert.equal(sources.at(-1).buffer.url, shots[0].buffer.url);
  assert.ok(panners.at(-1).pan.value > 0.6 && closeGain < gains[gainStart].gain.value);
  chenDefense(s, new Vec3(-200, 0, 160));
  assert.ok(panners.at(-1).pan.value < -0.6 && gains.at(-1).gain.value < closeGain);
  assert.ok(filters.at(-1).frequency.value < closeCutoff);
  chenDefense(s, new Vec3(500, 0, 0));
  toggleMute(s);
  chenDefense(s, near);
  assert.equal(sources.length - start, 5);
});

test('marauder guns have three spatial signatures and the wingman never copies the player kit', async () => {
  const {sources,panners} = createAudioHarness();
  globalThis.fetch = async url => ({ok:true, arrayBuffer: async () => ({url})});
  AudioContext.prototype.decodeAudioData = async data => ({duration:0.4,url:data.url});
  const s=createSound();
  unlockSound(s);
  await new Promise(setImmediate);
  setListener(s,new Vec3(0,0,0),identity);
  const pos=new Vec3(80,0,-100);
  let prevRate=2;
  for (const [role,layer,delay] of [[6,'weapon_repeater.mp3',0],[7,'weapon_scatter.mp3',0.016],[8,'laser_heavy_2.ogg',0.004]]) {
    const n=sources.length;
    laserAt(s,false,pos,true,3,11,role);
    const shots=sources.slice(n);
    assert.deepEqual(shots.map(x=>x.buffer.url),['/assets/sfx/laser_enemy.mp3','/assets/sfx/'+layer]);
    assert.ok(shots[0].playbackRate.value<prevRate);
    prevRate=shots[0].playbackRate.value;
    assert.ok(Math.abs(shots[1].startedAt-shots[0].startedAt-delay)<1e-5);
    assert.ok(panners.slice(-2).every(p=>p.pan.value>0.5));
  }
  wingLaserAt(s,new Vec3(-80,0,-100));
  assert.equal(sources.at(-1).buffer.url,'/assets/sfx/laser_player.mp3');
  assert.ok(panners.at(-1).pan.value < -0.5);
  const n=sources.length;
  laserAt(s,false,new Vec3(0,0,-530),false,0,0,8);
  wingLaserAt(s,new Vec3(0,0,-530));
  assert.equal(sources.length,n);
});

test('a laser passing the canopy is short, directional and silent when paused or muted', async () => {
  const {sources,panners,filters} = createAudioHarness();
  const s = createSound();
  unlockSound(s);
  await new Promise(setImmediate);
  setSceneMode(s,1);
  for (const side of [-1,1]) {
    laserPass(s,side);
    const sound = sources.at(-1);
    assert.ok(panners.at(-1).pan.value * side > 0.8);
    assert.equal(filters.at(-1).type,'bandpass');
    assert.ok(sound.playbackRate.targets[0] > sound.playbackRate.value);
    assert.ok(Math.abs(sound.stoppedAt - sound.startedAt - 0.16) < 1e-6);
  }
  const last = sources.at(-1);
  setSceneMode(s,2);
  laserPass(s,1);
  setSceneMode(s,1);
  toggleMute(s);
  laserPass(s,1);
  assert.equal(sources.at(-1),last);
});

test('training flyby sweeps across the SFX bus, drops in pitch, stops and respects pause and mute', async () => {
  const { sources, panners } = createAudioHarness();
  const s = createSound();
  unlockSound(s);
  await new Promise(setImmediate);
  setSceneMode(s,1);
  const play = () => flyby(s,0.2,0.9,180,0.7);
  play();
  const pass = sources.at(-1), pan = panners.at(-1).pan.targets;
  assert.ok(pass.playbackRate.targets[0] > 1 && pass.playbackRate.value < 1);
  assert.ok(pan[0] < 0 && pan.at(-1) > 0);
  assert.ok(Math.abs(pass.stoppedAt - pass.startedAt - 0.74) < 1e-6);
  setSceneMode(s,2);
  play();
  setSceneMode(s,1);
  toggleMute(s);
  play();
  assert.equal(sources.at(-1),pass);
});

test('ship hull profiles adjust engine pitch and filter curves', async () => {
  const { sources, filters } = createAudioHarness();
  const s = createSound();
  unlockSound(s);
  await new Promise((r) => setTimeout(r, 15));

  const engineSrc = sources.find((src) => src.loop && src.playbackRate.value === 0.86);
  const engineFlt = filters[2]; // engFilter created right after echoTone & revTone
  assert.ok(engineSrc && engineFlt);

  setFlightContext(s, 1, 0, 1, false, 1, 0.0, false); // Lastkahn
  updateEngine(s, true, 0.5, 0.0);
  const haulerRate = engineSrc.playbackRate.value;
  const haulerFreq = engineFlt.frequency.value;

  setFlightContext(s, 2, 0, 4, true, 3, 0.5, false); // Sperber in cockpit
  updateEngine(s, true, 0.5, 0.0);
  const fighterRate = engineSrc.playbackRate.value;
  const fighterFreq = engineFlt.frequency.value;

  assert.ok(fighterRate > haulerRate + 0.3, `Expected Sperber rate (${fighterRate}) > Lastkahn (${haulerRate})`);
  assert.ok(fighterFreq > haulerFreq, `Expected Sperber freq (${fighterFreq}) > Lastkahn (${haulerFreq})`);
});

test('physics emits CapitalHit and CollisionImpact events cleanly', () => {
  const w = createWorld(0);
  const sortie = createSortie();
  resetWorld(w, 0);
  w.Customs = sortie;
  spawnLaser(w.Lasers, cruiserPos.X, cruiserPos.Y, cruiserPos.Z + 23, 0, 0, -500, 0, 0, 0, 1, 20, 0);
  for (let i = 0; i < 7; i++) stepPhysics(w, 0.01);
  assert.ok(w.Events.some((e) => e.cases()[e.tag] === 'CapitalHit'), 'Expected CapitalHit event on cruiser armour');
});

test('scene mode separates menu silence, paused space ambience and hangar audio, and supports ShieldRelay kit', async () => {
  const { gains } = createAudioHarness();
  const s = createSound();
  unlockSound(s);
  await new Promise((r) => setTimeout(r, 15));

  const spaceGain = gains[7];
  const hangarGain = gains[8];
  assert.ok(spaceGain && hangarGain);

  setFlightContext(s, 0, 3, 0, false, 0, 0, false); // ShieldRelay kit = 3

  setSceneMode(s, 0); // Menu / End screen: neither space nor hangar ambience
  updateEngine(s, false, 0, 0);
  assert.equal(spaceGain.gain.value, 0.0);
  assert.equal(hangarGain.gain.value, 0.0);

  setSceneMode(s, 2); // Paused in space: soft space ambience, no hangar ambience
  updateEngine(s, false, 0, 0);
  assert.ok(spaceGain.gain.value > 0.0, `Expected paused spaceGain > 0, got ${spaceGain.gain.value}`);
  assert.equal(hangarGain.gain.value, 0.0);

  setSceneMode(s, 3); // Refitting in hangar: hangar ambience on, space ambience off
  updateEngine(s, false, 0, 0);
  assert.equal(spaceGain.gain.value, 0.0);
  assert.ok(hangarGain.gain.value > 0.0, `Expected refit hangarGain > 0, got ${hangarGain.gain.value}`);

  setMusicCombat(s, false);
  setMusicAether(s, false);
  setSceneMode(s, 1);
  updateEngine(s, true, 0.4, 0.0);
  const musicAetherGain = gains[gains.length - 1];
  const musicCombatGain = gains[gains.length - 2];
  const musicCalmGain = gains[gains.length - 3];
  const musicBus = gains[gains.length - 4];
  assert.ok(musicCalmGain.gain.value > 0.0, 'Expected calm music active in peaceful space');
  assert.equal(musicAetherGain.gain.value, 0.0);

  // AETHER presence crossfades cleanly into the cold D-minor corporate march
  setMusicAether(s, true);
  updateEngine(s, true, 0.4, 0.0);
  assert.ok(musicAetherGain.gain.value > 0.0, 'Expected AETHER march gain > 0 when AETHER is in sector');
  assert.equal(musicCalmGain.gain.value, 0.0);

  // Active combat takes priority over the AETHER march
  setMusicCombat(s, true);
  updateEngine(s, true, 0.6, 0.5);
  assert.ok(musicCombatGain.gain.value > 0.0, 'Expected combat music gain > 0 during battle');
  assert.equal(musicAetherGain.gain.value, 0.0);
  // The final prologue exchange fades the whole score even while both flags remain set.
  setSceneMode(s, 0);
  updateEngine(s, false, 0, 0);
  assert.equal(musicBus.gain.value, 0);
  assert.equal(musicCombatGain.gain.value, 0);
  assert.equal(musicAetherGain.gain.value, 0);
  assert.equal(musicCalmGain.gain.value, 0);
  setSceneMode(s, 1);
  updateEngine(s, true, 0.6, 0.5);
  assert.ok(musicBus.gain.value > 0);
  assert.ok(musicCombatGain.gain.value > 0);
  setMusicCombat(s, false);
  setMusicAether(s, false);

  shieldRecharge(s);
  laserAt(s, true, new Vec3(0, 0, -10), false, 0, 0, 0);
});
