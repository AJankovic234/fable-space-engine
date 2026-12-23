import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { Vec3, QuatModule_forward as forward, QuatModule_fromAxisAngle as fromAxisAngle, QuatModule_rotateVec3 as rotate } from '../../build/Engine/Math/Math3D.js';
import { CameraModule_create as createCamera, CameraModule_update as chase } from '../../build/Engine/Rendering/Camera.js';
import { LightsModule_create as createLights } from '../../build/Engine/Rendering/WebGLRenderer.js';
import { pushWraiths } from '../../build/Story/Prologue/PrologueRender.js';
import { adjustThrottle } from '../../build/Engine/Physics/Flight.js';
import { ShipModule_createPlayer as createPlayer } from '../../build/Engine/Physics/ShipState.js';
import { configure, step as fly } from '../../build/Game/Training/DuelFlight.js';
import { osmium } from '../../build/Ships/Models/FtaMeshes.js';
import { StealthWingMeshes_wraith as wraith } from '../../build/Ships/Models/StealthWingMeshes.js';
import {
  create,
  step,
  updateCamera,
  skip,
  skipOpening,
  intervene,
  triggerEmergencyTest,
  isDone,
  scriptLines,
  squadLines,
  awaitingVoice,
  beaconActive,
  musicMix,
  jumpSilence,
  FinalSequenceDuration as finalSequenceDuration,
  EmergencyJumpDuration as emergencyJumpDuration,
  GuetselEjectDuration as guetselEjectDuration,
  SalvagePickupDuration as salvagePickupDuration,
  obsidianCapsuleMesh,
  emptyInput,
  insideHull,
  allyHull,
  flagshipStrain,
  supportHint,
  armored,
  BeatFlank as beatFlank,
  BeatDive as beatDive,
  BeatSalvo as beatSalvo,
  BeatTankHit as beatTankHit,
  BeatTurnAway as beatTurnAway,
  BeatTugDown as beatTugDown,
  BeatClaireHit as beatClaireHit,
  BeatBowCut as beatBowCut,
  BeatClaireTrapped as beatClaireTrapped,
  filmCue,
  wraithReveal,
  tally,
  flightLog,
} from '../../build/Story/Prologue/Prologue.js';
import { KestrelWake_logEntries as logEntries, KestrelWake_validOrigin as validOrigin } from '../../build/Story/KestrelWake.js';

const advance = (state, seconds, input = emptyInput, dt = 0.05) => {
  const steps = Math.ceil(seconds / dt);
  for (let i = 0; i < steps; i++) step(state, input, Math.min(dt, seconds - i * dt));
};

const phaseTag = (p) => (p?.tag ?? p);

const cueTag = (c) => c?.tag ?? c;

test('prologue initializes in Opening with the FTA, a cloaked three-ship flight and 46 radio lines', () => {
  const s = create();
  assert.equal(phaseTag(s.Phase), 0); // Opening
  assert.equal(s.Allies.length, 12);
  assert.equal(s.WingPairs.length, 6);
  assert.deepEqual(s.Allies.slice(10).map(a => a.Callsign), ['WRAITH 02','WRAITH 03']);
  assert.equal(new Set(s.Allies.map(a=>a.Callsign)).size, s.Allies.length);
  const callsigns = s.Allies.map(a => a.Callsign);
  assert.ok(callsigns.some(c => c.includes('Merian')));
  assert.ok(callsigns.some(c => c.includes('Bollwerk')));
  assert.ok(callsigns.some(c => c.includes('Kranich')));
  assert.ok(callsigns.some(c => c.includes('Bora')));
  assert.ok(callsigns.some(c => c.includes('Silex')));
  assert.ok(callsigns.some(c => c.includes('Hagel')));
  assert.equal(scriptLines.length, 46);
  assert.deepEqual(scriptLines.slice(0,5).map(l => l.Faction), [5,1,1,5,5]);
  assert.equal(scriptLines[5].Id, 'prolog_00_banshee_online');
  assert.equal(scriptLines.at(-1).Id, 'prolog_28_voss_dock');
  assert.equal(s.Wraith.Hull, s.Wraith.MaxHull);
  assert.equal(s.Wraith.Shield, s.Wraith.MaxShield);
});

const command = s => {
  intervene(s);
  for (let i=0; i<70 && s.ActiveRadio?.Cue.Id==='prolog_shadow_order'; i++) step(s, emptyInput, 0.05);
};

test('the cloaked flight brakes in formation, with an early order cutting straight to its post', () => {
  const s = create();
  const offsets = () => s.Allies.slice(10).map(({ Position: p }) =>
    [p.X - s.Wraith.Position.X, p.Y - s.Wraith.Position.Y, Math.round(p.Z - s.Wraith.Position.Z)]);
  const formation = [[-22, -2.5, 10], [22, 2.5, 20]];
  assert.equal(s.Wraith.Position.Z - s.Allies[0].Position.Z, 1940);
  for (let i = 0; i < 84; i++) {
    const { Position, Velocity } = s.Wraith;
    step(s, emptyInput, 0.05);
    assert.ok(s.Wraith.Position.Z < Position.Z);
    assert.ok(s.Wraith.Velocity.Z > Velocity.Z && s.Wraith.Velocity.Z <= 0);
    assert.deepEqual(offsets(), formation);
    assert.equal(wraithReveal(s), 0);
    assert.equal(s.Wraith.Boost, 0);
  }
  advance(s, 0.1);
  assert.equal(s.Wraith.Position.Z - s.Allies[0].Position.Z, 620);
  assert.ok(Math.abs(s.Wraith.Velocity.Z) < 1e-8);
  const early = create();
  advance(early, 0.6);
  intervene(early);
  assert.deepEqual(early.Wraith.Position, s.Wraith.Position);
  assert.deepEqual(early.Wraith.PrevPosition, s.Wraith.Position);
  assert.deepEqual(early.Allies.slice(10).map(a => a.Position), s.Allies.slice(10).map(a => a.Position));
  assert.equal(wraithReveal(early), 0);
});

test('the cloaked squad reports, then waits for its leader without advancing the battle clock', () => {
  const s = create();
  advance(s, 22);
  assert.ok(s.BurstPingEmitted && s.AudioCues.some(c => cueTag(c) === 0));
  assert.equal(phaseTag(s.Phase), 0);
  assert.equal(s.BattleTime, 0);
  assert.equal(wraithReveal(s), 0);
  assert.equal(s.Wraith.Boost, 0);
  assert.deepEqual([...s.TriggeredRadio], [
    'prolog_shadow_two', 'prolog_fta_bollwerk_kontakt', 'prolog_fta_kranich_mayday', 'prolog_shadow_three'
  ]);
  assert.ok(s.Bolts.length > 0 && s.Bolts.length < 100);
  const trail = s.Bolts.at(-1), previous = { ...trail.Position };
  step(s, emptyInput, 0.05);
  assert.ok(far(trail.Position, previous) > 1, 'crossfire continues during observation');
  command(s);
  advance(s, 3.8);
  assert.equal(phaseTag(s.Phase), 1);
});

test('early and late orders keep the internal net private and hail Silex first, exactly once', () => {
  for (const delay of [0.2, 5.8, 10, 15, 25]) {
    const s = create();
    advance(s, delay);
    intervene(s);
    assert.equal(s.ActiveRadio.Cue.Id,'prolog_shadow_order');
    intervene(s);
    advance(s, 3.45);
    assert.ok(wraithReveal(s) > 0 && wraithReveal(s) < 1);
    assert.equal(s.ActiveRadio.Cue.Text, 'Banshee online.');
    assert.match(s.ActiveRadio.Cue.Channel, /AN SILEX/);
    advance(s, 11);
    const calls = s.AudioCues.map(c=>c.fields?.[0]).filter(c=>c?.Id);
    const order = calls.findIndex(c=>c.Id==='prolog_shadow_order');
    assert.ok(calls.slice(0,order).every(c=>c.Faction===5 || c.Id.startsWith('prolog_fta_')));
    assert.deepEqual(calls.slice(order+1,order+5).map(c=>c.Id), [
      'prolog_00_banshee_online','prolog_00b_banshee_support','prolog_00c_claire_contact','prolog_01_wraith_init'
    ]);
    assert.equal(calls.filter(c=>c.Id==='prolog_shadow_order').length,1);
    assert.ok(s.Flights.some(f => f.OnWing));
  }
});

test('skipping the opening before or during the signal starts Wraith radio without replay or delay', () => {
  for (const t of [0, 13.4]) {
    const s = create();
    advance(s, t);
    skipOpening(s);
    step(s, emptyInput, 1 / 120);
    assert.equal(s.ActiveRadio.Cue.Id, 'prolog_01_wraith_init');
    assert.ok(!s.RadioQueue.some(cue => cue.Id === 'prolog_00_banshee_online'));
  }
});

test('all four Banshee lines are recorded and cleared from awaitingVoice', () => {
  const pending = scriptLines.filter(l => awaitingVoice(l.Id));
  assert.deepEqual(pending, []);
  for (const id of [
    'prolog_00_banshee_online', 'prolog_07_beryllium_wing',
    'prolog_16b_beryllium_trapped', 'prolog_18_beryllium_lost',
  ]) {
    const line = scriptLines.find(l => l.Id === id);
    assert.ok(line && line.Text.includes('Banshee'), id);
  }
});

test('skipOpening jumps straight into Battle', () => {
  const s = create();
  skipOpening(s);
  assert.equal(phaseTag(s.Phase), 1); // Battle
});

test('Wraith controls and cyan lasers fire in Battle without any cloak state', () => {
  const s = create();
  skipOpening(s);
  const startZ = s.Wraith.Position.Z;
  const fireInput = { ...emptyInput, Throttle: 1.0, Fire: true };
  advance(s, 1.0, fireInput, 0.05);
  assert.ok(s.Wraith.Position.Z < startZ, 'Wraith moves forward');
  assert.ok(s.ShotsFired >= 5, 'Wraith fires twin cyan lasers');
  assert.equal('Cloak' in s.Wraith, false);
});

const tick = 1 / 120;
const battle = () => {
  const s = create();
  skipOpening(s);
  return s;
};

// Battlefield layout, measured from the flagship along -Z.
const fleetCenter = new Vec3(0, 0, -260);
const secondLine = 820, gunLine = 1500, capitalLine = 2000;
const wing = 0, line = 1, escort = 2, hunter = 3, capital = 5; // AetherRole
const margay = 0, ocelot = 1, caracal = 2;                      // AetherKind
const dist = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const brake = { ...emptyInput, Brake: true };

// Neither the hidden observer nor FTA point defence steps in.
const unguarded = s => {
  s.VeilReady = s.CoverReady = s.ReserveReady = Infinity;
  return s;
};

// Runs the battle with a pilot who cannot be hurt, up to a battle time.
const fight = (s, until, input = emptyInput, each = () => {}) => {
  while (phaseTag(s.Phase) === 1 && s.BattleTime < until) {
    s.Wraith.Shield = s.Wraith.MaxShield;
    s.Wraith.Hull = s.Wraith.MaxHull;
    step(s, input, 0.05);
    each(s);
  }
  return s;
};

const members = (s, flight) => s.Enemies.filter(e => e.Alive && e.Flight === flight.Id && (e.Role === wing || e.Role === hunter));
const newBolts = (s, seen) => s.Bolts.filter(b => b.Team === 2 && !seen.has(b) && seen.add(b));
// Closest distance between a bolt's flight path and a point.
const missBy = ({ PrevPosition: p, Velocity: v }, target) => {
  const t = ((target.X - p.X) * v.X + (target.Y - p.Y) * v.Y + (target.Z - p.Z) * v.Z) / (v.X * v.X + v.Y * v.Y + v.Z * v.Z);
  return Math.hypot(p.X + v.X * t - target.X, p.Y + v.Y * t - target.Y, p.Z + v.Z * t - target.Z);
};

test('AETHER flights approach in formation, fire one volley together and pass beside the flagship', () => {
  const s = battle();
  for (const a of s.Allies) a.FireCooldown = Infinity;
  const flagship = s.Allies[0];
  const hull = allyHull(0);
  const [first, second, reserve] = s.Flights;
  assert.deepEqual(s.Flights.map(f => [f.Kind, members(s, f).length, f.Held]), [[margay, 4, false], [margay, 4, false], [ocelot, 3, true]]);
  const seen = new Set();
  let volleys = 0, nearest = Infinity;
  fight(s, 22, brake, () => {
    const fired = newBolts(s, seen);
    for (const f of [first, second]) {
      const ships = members(s, f);
      const salvo = fired.filter(b => ships.some(e => e.Position === b.PrevPosition));
      if (salvo.length === 0) continue;
      // Everyone in the flight fires in the same step, at the same point.
      assert.equal(salvo.length, ships.length);
      for (const b of salvo) assert.ok(missBy(b, flagship.Position) < 0.01);
      // Wedge: nobody strays, nobody overlaps.
      for (const e of ships) assert.ok(dist(e.Position, f.Position) < 62);
      for (const [i, e] of ships.entries()) for (const o of ships.slice(i + 1)) assert.ok(dist(e.Position, o.Position) > 15);
      volleys++;
    }
    for (const e of s.Enemies) {
      assert.equal(insideHull(hull, flagship.Position, flagship.Rotation, e.Position, 0), false);
      if (e.Role === wing && e.Flight !== reserve.Id) nearest = Math.min(nearest, dist(e.Position, flagship.Position));
    }
  });
  assert.ok(volleys >= 4);
  assert.ok(nearest > 100 && nearest < 320);
  assert.equal(members(s, reserve).length, 3);
});

test('the reserve holds the second line until a flight is lost, and replacements arrive from far behind', () => {
  const s = battle();
  const [first, , reserve] = s.Flights;
  fight(s, 12, brake);
  assert.ok(reserve.Held);
  for (const e of members(s, reserve)) {
    const range = fleetCenter.Z - e.Position.Z;
    assert.ok(range > secondLine - 320 && range < secondLine + 320);
  }
  const flights = s.NextFlight;
  for (const e of members(s, first)) e.Alive = false;
  step(s, brake, 0.05);
  assert.equal(reserve.Held, false);
  assert.equal(s.Flights.includes(first), false);
  // Seven fighters left of nine wanted: the next flight starts 2700 m out and waits its turn.
  const fresh = s.Flights.find(f => f.Id >= flights);
  assert.ok(fresh && fresh.Held);
  assert.ok(fleetCenter.Z - fresh.Position.Z > 2600);
  let attacked = false;
  fight(s, 26, brake, () => { attacked ||= reserve.Leg === 0 && reserve.Fire; });
  assert.ok(attacked);
});

test('the gun line halts 1500 m out, fires one volley and closes up after a loss', () => {
  const s = battle();
  fight(s, 120);
  const ships = () => s.Enemies.filter(e => e.Alive && e.Role === line).sort((a, b) => a.Position.X - b.Position.X);
  const onStation = spacing => {
    const boats = ships();
    boats.forEach((e, i) => {
      assert.ok(Math.abs(fleetCenter.Z - e.Position.Z - gunLine) < 3);
      assert.ok(Math.abs(e.Position.X - (i - (boats.length - 1) / 2) * spacing) < 4);
    });
    return boats;
  };
  assert.equal(onStation(260).length, 6);
  const seen = new Set(s.Bolts);
  const volleys = [];
  fight(s, 127.6, emptyInput, () => {
    const salvo = newBolts(s, seen).filter(b => ships().some(e => e.Position === b.PrevPosition));
    if (salvo.length) volleys.push(salvo);
  });
  // 2.5 s apart, all six at once, all on the flagship now that the tug drifts.
  assert.equal(volleys.length, 3);
  for (const salvo of volleys) {
    assert.equal(salvo.length, 6);
    for (const b of salvo) assert.ok(missBy(b, s.Allies[0].Position) < 0.01);
  }
  ships()[2].Alive = false;
  fight(s, 140);
  assert.equal(onStation(260).length, 5);
});

test('cruisers arrive with dressed escorts, halt 2000 m out and hold the main battery until "Feuer frei"', () => {
  const s = battle();
  const wolfram = s.Allies[1];
  let burning = 0;
  fight(s, 400, emptyInput, () => {
    if (!s.FireFree) burning += s.BatteryHits;
    if (!(s.Beats & beatBowCut)) assert.equal(s.TriggeredRadio.has('prolog_16_niob_wolfram_burning'), false);
    return s.EscalationStarted && skip(s);
  });
  assert.equal(burning, 0);
  assert.ok(s.BatteryHits > 100);
  assert.ok(s.FireFreeAt > s.WaveAt && s.Beats & beatBowCut);
  assert.ok(wolfram.Hull <= wolfram.MaxHull * 0.35);
  const heavy = s.Enemies.filter(e => e.Role === capital);
  assert.deepEqual(heavy.slice(0,3).map(e => e.Name), ['AETHER Tilgung', 'AETHER Storno', 'AETHER Regress']);
  assert.ok(heavy.length > 3, 'further capital ships come through the corridor');
  for (const e of heavy.slice(0,3)) {
    assert.ok(Math.abs(dist(e.Position, e.Station)) < 5);
    assert.ok(fleetCenter.Z - e.Position.Z > capitalLine - 150);
  }
  const escorts = s.Enemies.filter(e => e.Role === escort);
  assert.equal(escorts.length, 6);
  for (const e of escorts) assert.ok(dist(e.Position, s.Enemies[e.Flight].Position) < 320);
});

// One complete battle without a single kill, recorded once.
const chronicle = (() => {
  const s = battle();
  const names = ['Merian', 'Bollwerk', 'Kranich', 'Bora', 'Silex', 'Hagel'];
  const hulls = [0, 1, 2, 3].map(allyHull);
  const beats = {}, radio = {}, events = {}, gaps = {};
  let last, pierced = 0, tugFloor = Infinity, flagshipBeforeBreach = 0;
  const wolframStart = s.Allies[1].Position;
  let wolframMovedAt;
  const note = (key, flag) => { if (flag && !(key in events)) events[key] = s.BattleTime; };
  fight(s, 400, emptyInput, () => {
    const before = last;
    last = s.ActiveRadio?.Cue.Id;
    if (last && last !== before) radio[last] = s.BattleTime;
    for (let bit = 1; bit <= 256; bit *= 2) if (s.Beats & bit && !(bit in beats)) beats[bit] = s.BattleTime;
    const a = s.Allies;
    if (wolframMovedAt === undefined && a[1].Position !== wolframStart) wolframMovedAt = s.BattleTime;
    note('wave2', s.Wave2Spawned);
    note('wave3', s.Wave3Spawned);
    note('marked', s.Marked);
    note('hunters', s.Flights.some(f => f.Hunt));
    note('duel', s.Duel === 1);
    note('duelOver', s.Duel > 1);
    note('fireFree', s.FireFree);
    note('breach', s.EscalationStarted);
    note('flagshipLost', !a[0].Alive);
    note('claireLost', !a[4].Alive);
    if (!(s.Beats & beatTugDown)) tugFloor = Math.min(tugFloor, a[2].Hull / a[2].MaxHull);
    if (!s.EscalationStarted) flagshipBeforeBreach = a[0].Hull;
    for (let i = 0; i < 6; i++) for (let j = i + 1; j < 6; j++) {
      if (!a[i].Alive || !a[j].Alive) continue;
      const key = names[i] + '-' + names[j];
      gaps[key] = Math.min(gaps[key] ?? Infinity, dist(a[i].Position, a[j].Position));
    }
    for (let i = 0; i < 4; i++) {
      if (!a[i].Alive) continue;
      const inside = p => insideHull(hulls[i], a[i].Position, a[i].Rotation, p, 0);
      for (let j = 0; j < 6; j++) if (j !== i && a[j].Alive && inside(a[j].Position)) pierced++;
      for (const e of s.Enemies) if (e.Alive && e.Radius < 20 && inside(e.Position)) pierced++;
      if (inside(s.Wraith.Position)) pierced++;
    }
  });
  return { s, beats, radio, events, gaps, pierced, tugFloor, flagshipBeforeBreach, wolframMovedAt };
})();

test('combat reports follow observed hits and orders precede their execution', () => {
  const { s, beats, radio, events, wolframMovedAt } = chronicle;
  const starts = id => radio[scriptLines.find(l => l.Id.startsWith(id)).Id];
  const ends = id => starts(id) + scriptLines.find(l => l.Id.startsWith(id)).Duration;
  const near = (a, b, slack = 0.11) => assert.ok(Math.abs(a - b) <= slack, `${a} vs ${b}`);
  // Brenner announces the flank move, then the Wolfram starts it.
  near(beats[beatFlank], starts('prolog_03'));
  near(wolframMovedAt, starts('prolog_03'));
  // Bora calls two swarms from above; Hagel drops its stores.
  near(beats[beatDive], starts('prolog_06'));
  near(beats[beatSalvo], starts('prolog_08'));
  // It takes a real bomb impact to break the tank. The second takes out the drive.
  assert.ok(beats[beatTankHit] > events.wave2 + 15);
  assert.ok(starts('prolog_09') >= beats[beatTankHit] - 0.1);
  near(beats[beatTurnAway], starts('prolog_10'));
  assert.ok(beats[beatTugDown] > beats[beatTankHit]);
  assert.ok(beats[beatTugDown] < ends('prolog_11'));
  near(events.marked, ends('prolog_12'));
  // AUDIT-09 first sends a single executor. The hunter pair follows once the duel is
  // decided or its deadline of a minute has passed.
  near(events.duel, events.marked);
  assert.ok(events.hunters > events.marked + 1);
  assert.ok(events.hunters <= Math.min(events.marked + 60, (events.duelOver ?? Infinity) + 22) + 0.11);
  if (beats[beatClaireHit]) assert.ok(starts('prolog_12b') >= beats[beatClaireHit] - 0.1);
  near(events.fireFree, ends('prolog_15'));
  // The bow only fails under sustained fire. Optional distress calls depend on damage.
  assert.ok(beats[beatBowCut] > events.fireFree);
  assert.ok(starts('prolog_16_') >= beats[beatBowCut] - 0.11);
  assert.ok(starts('prolog_16a') >= ends('prolog_16_') - 0.11);
  if (beats[beatClaireTrapped]) assert.ok(starts('prolog_16b') >= beats[beatClaireTrapped] - 0.1);
  for (const id of ['prolog_16a_bollwerk_flee', 'prolog_16c_kranich_surrender', 'prolog_16d_aether_reject']) {
    assert.ok(id in radio && radio[id] < events.breach, `expected ${id} before breach`);
  }
  near(starts('prolog_17'), events.breach);
  assert.ok(events.flagshipLost < starts('prolog_18') && events.claireLost > starts('prolog_18'));
  assert.ok(starts('prolog_19') >= ends('prolog_18') - 0.11);
  assert.equal(phaseTag(s.Phase), 2);
  assert.equal(s.EarlyDeath, false);
});

test('the FTA formation stays spread out and no hull is ever flown through', () => {
  const { gaps, pierced } = chronicle;
  assert.equal(pierced, 0);
  assert.ok(gaps['Merian-Bollwerk'] > 200);
  assert.ok(gaps['Merian-Kranich'] > 250);
  assert.ok(gaps['Bollwerk-Kranich'] > 250);
  assert.ok(gaps['Merian-Bora'] > 70);
  assert.ok(gaps['Bollwerk-Bora'] > 100 && gaps['Kranich-Bora'] > 100);
  assert.ok(gaps['Merian-Hagel'] > 150 && gaps['Bollwerk-Hagel'] > 100 && gaps['Kranich-Hagel'] > 100);
  assert.ok(gaps['Bora-Silex'] > 39 && gaps['Bora-Hagel'] > 39 && gaps['Silex-Hagel'] > 29);
});

test('unopposed bombers disable Kranich and sustained pressure breaches the Merian', () => {
  const { s, events, tugFloor, flagshipBeforeBreach } = chronicle;
  const tug = s.Allies[2];
  assert.ok(tugFloor >= 0.3 - 1e-9);
  assert.ok(Math.abs(tug.Hull - tug.MaxHull * 0.12) < 1e-9 && tug.Alive);
  assert.ok(events.breach > events.fireFree && events.breach < 300);
  // The breach comes at 110 points. The last hit may land just after that check.
  assert.ok(flagshipBeforeBreach > 100 && flagshipBeforeBreach < 150);
  assert.ok(s.BreachHull <= 110);
  assert.ok(Math.abs(s.BattleTime - events.breach - finalSequenceDuration) < 0.06);
});

test('each destroyed line ship removes firepower and adds a capped repair credit', () => {
  const breach = kills => {
    const s = battle();
    fight(s, 400, emptyInput, () => {
      if (!s.Wave2Spawned || s.HeavyKills >= kills) return;
      const boat = s.Enemies.find(e => e.Alive && e.Role === line);
      boat.Hull = 1;
      if (armored(boat)) {
        // Isolate the time credit from target acquisition and missile travel.
        Object.assign(s.Support, {InFlight: s.Enemies.indexOf(boat), Life: 1, Position: boat.Position, Velocity: new Vec3(0,0,0)});
      } else {
        s.Bolts.push({ Alive: true, Team: 0, Position: boat.Position, PrevPosition: boat.Position, Velocity: new Vec3(0, 0, -1), Life: 1, Damage: 12 });
      }
    });
    assert.equal(s.HeavyKills, kills);
    assert.ok(Math.abs(s.BattleTime - s.EscalationAt - finalSequenceDuration) < 0.06);
    return s;
  };
  const one = breach(1), two = breach(2), six = breach(6);
  assert.deepEqual([one.Relief, two.Relief, six.Relief], [3, 8, 20]);
  assert.ok(six.EscalationAt > chronicle.events.breach + 10, 'taking out the line buys time');
});

test('only heavy torpedoes penetrate a frigate or cruiser, including at one hull point', () => {
  const s = fight(battle(), 185, brake);
  const protectedShips = s.Enemies.filter(e => e.Alive && armored(e));
  assert.deepEqual([...new Set(protectedShips.map(e => e.Kind))].sort(), [4,5,6]);
  assert.ok(s.Enemies.some(e => e.Kind === 3 && !armored(e)));
  for (const e of protectedShips) {
    e.Hull = 1;
    for (const team of [0, 1]) {
      s.Bolts.push({Alive:true, Team:team, Position:e.Position, PrevPosition:e.Position, Velocity:new Vec3(0,0,1), Life:1, Damage:9999});
    }
  }
  step(s, brake, tick);
  assert.equal(s.HeavyKills, 0);
  assert.equal(s.HitMarkerTimer, 0);
  assert.ok(protectedShips.every(e => e.Alive && e.Hull === 1));
  const e = protectedShips[0], w = s.Wraith;
  s.TargetIdx = s.Enemies.indexOf(e);
  w.Arc.Selected = true;
  w.Position = new Vec3(e.Position.X, e.Position.Y, e.Position.Z + 300);
  step(s, {...brake, Fire:true}, tick);
  assert.equal(w.Arc.Energy, 100);
  assert.equal(e.Hull, 1);
  assert.equal(s.Support.Remaining, 2);
});

test('Niob needs continuous designation, fires two independent torpedoes and cannot fire a third', () => {
  const s = fight(battle(), 125, brake);
  const w = s.Wraith, pod = s.Support;
  const ships = s.Enemies.filter(e => e.Alive && e.Kind === 4);
  assert.equal(ships.length, 2);
  for (const [i,e] of ships.entries()) {
    s.TargetIdx = s.Enemies.indexOf(e);
    const position = z => new Vec3(e.Position.X, e.Position.Y, e.Position.Z + z);
    w.Position = position(1300);
    step(s, {...brake, LaunchTorpedo:true}, tick);
    assert.match(supportHint(s), /annähern/);
    assert.equal(pod.LockTime, 0);
    w.Position = position(330);
    advance(s, 1, brake, 1/60);
    step(s, {...brake, LaunchTorpedo:true}, tick);
    assert.equal(pod.InFlight, -1);
    assert.equal(pod.Remaining, 2-i);
    w.Rotation = fromAxisAngle(new Vec3(0,1,0), 0.4);
    step(s, brake, tick);
    assert.equal(pod.LockTime, 0);
    w.Rotation = fromAxisAngle(new Vec3(0,1,0), 0);
    advance(s, 1.5, brake, 1/60);
    assert.match(supportHint(s), /J · Torpedo/);
    step(s, {...brake, LaunchTorpedo:true}, tick);
    assert.equal(pod.InFlight, s.TargetIdx);
    assert.equal(pod.Remaining, 1-i);
    assert.equal(e.Hull, e.MaxHull);
    const target = s.TargetIdx;
    step(s, {...brake, CycleTarget:true}, tick);
    assert.notEqual(s.TargetIdx, target);
    assert.equal(pod.InFlight, target);
    fight(s, s.BattleTime + 10, brake);
    assert.equal(e.Alive, false);
    assert.equal(pod.InFlight, -1);
  }
  assert.equal(s.HeavyKills, 2);
  assert.equal(s.Relief, 10);
  fight(s, 183, brake);
  s.TargetIdx = s.Enemies.findIndex(e => e.Kind === 5);
  const cruiser = s.Enemies[s.TargetIdx];
  w.Position = new Vec3(cruiser.Position.X, cruiser.Position.Y, cruiser.Position.Z+540);
  advance(s, 2, {...brake, LaunchTorpedo:true});
  assert.equal(pod.InFlight, -1);
  assert.equal(pod.Remaining, 0);
  assert.match(supportHint(s), /Keine Torpedos/);
});

test('the flagship loses hull by the fire of the heavy ships still shooting', () => {
  const s = fight(battle(), 100);
  const before = flagshipStrain(s);
  const gunboats = s.Enemies.filter(e => e.Role === line);
  gunboats[0].Alive = gunboats[1].Alive = false; // a Serval and a Gepard
  assert.ok(Math.abs(before - flagshipStrain(s) - 0.6) < 1e-9);
});

test('AUDIT-09 marks the black fighter: a hunter pair stays on it and fire control leads its course', () => {
  const s = battle();
  for (const e of s.Enemies) e.Alive = false;
  s.ReinforceAt = Infinity;
  for (const a of s.Allies) a.FireCooldown = Infinity;
  s.Marked = true;
  const w = s.Wraith;
  // Crossing flight: an unled shot would pass well behind.
  w.Rotation = fromAxisAngle(new Vec3(0, 1, 0), Math.PI / 2);
  const seen = new Set();
  let led = 0;
  fight(s, 16, { ...emptyInput, Throttle: 0.35 }, () => {
    for (const b of newBolts(s, seen)) {
      const t = 0.5;
      const ahead = new Vec3(w.Position.X + w.Velocity.X * t, w.Position.Y + w.Velocity.Y * t, w.Position.Z + w.Velocity.Z * t);
      const rel = { PrevPosition: b.PrevPosition, Velocity: new Vec3(b.Velocity.X - w.Velocity.X, b.Velocity.Y - w.Velocity.Y, b.Velocity.Z - w.Velocity.Z) };
      assert.ok(missBy(rel, w.Position) < 1.5);
      assert.ok(missBy(b, w.Position) > missBy(b, ahead));
      led++;
    }
  });
  const pair = s.Flights.find(f => f.Hunt);
  assert.ok(pair && pair.OnWraith);
  assert.deepEqual(members(s, pair).map(e => e.Name), ['AETHER Ocelot · Sonderposten', 'AETHER Ocelot · Sonderposten']);
  assert.ok(led >= 2);
});

const fatalBolt = s => {
  const { X, Y, Z } = s.Wraith.Position;
  s.Wraith.Shield = 0;
  s.Wraith.Hull = s.Wraith.MaxHull * 0.06;
  s.Bolts.push({ Alive: true, Team: 2, Position: new Vec3(X, Y, Z - 2), PrevPosition: new Vec3(X, Y, Z + 2), Velocity: new Vec3(0, 0, 100), Life: 1, Damage: 20 });
};

test('the hidden observer breaks one fatal lock without a word, then needs 45 s', () => {
  const s = battle();
  s.CoverReady = s.ReserveReady = Infinity;
  const w = s.Wraith;
  const quiet = s.RadioQueue.length;
  fatalBolt(s);
  step(s, brake, 0.05);
  assert.equal(phaseTag(s.Phase), 1);
  assert.equal(s.VeilSaves, 1);
  assert.ok(Math.abs(w.Hull - w.MaxHull * 0.08) < 1e-9);
  assert.equal(s.RadioQueue.length, quiet);
  assert.ok(s.SigPingTimer > 0);
  // The whole formation loses its firing solution for a moment.
  assert.ok(s.Enemies.every(e => e.FireCooldown >= 3.1));
  assert.ok(s.Flights.every(f => f.Volley >= 3.1));
  fatalBolt(s);
  step(s, brake, 0.05);
  assert.ok(Math.abs(w.Hull - w.MaxHull * 0.06) < 1e-9);
  advance(s, 3.3, brake);
  for (const e of s.Enemies) e.Alive = false;
  fatalBolt(s);
  step(s, brake, 0.05);
  assert.equal(phaseTag(s.Phase), 2);
  assert.equal(s.EarlyDeath, true);
});

test('FTA point defence shoots down the bolt that would hit, and spends its reserve once the shield is gone', () => {
  const s = battle();
  s.VeilReady = Infinity;
  for (const e of s.Enemies) e.Alive = false;
  const w = s.Wraith;
  const incoming = shield => {
    const { X, Y, Z } = w.Position;
    w.Shield = shield;
    w.Hull = w.MaxHull;
    s.Bolts.push({ Alive: true, Team: 2, Position: new Vec3(X, Y, Z - 30), PrevPosition: new Vec3(X, Y, Z - 30), Velocity: new Vec3(0, 0, 100), Life: 1, Damage: 20 });
    advance(s, 0.4, brake);
    return [s.CoverSaves, w.Shield < shield, w.Hull < w.MaxHull];
  };
  assert.deepEqual(incoming(w.MaxShield), [1, false, false]);
  assert.ok(s.AudioCues.some(c => cueTag(c) === 18)); // FtaIntercept
  // Within the same 2.4 s nobody is ready again ...
  assert.deepEqual(incoming(w.MaxShield), [1, true, false]);
  // ... unless the shield is down: then the reserve fires, once in 16 s.
  assert.deepEqual(incoming(0), [2, false, false]);
  assert.deepEqual(incoming(0), [2, false, true]);
});

test('Silex reports a point defence save only when her ship intercepted the shot', () => {
  for (const guard of [4, 3]) { // Beryllium and Rhodium
    const s = battle(), { X, Y, Z } = s.Wraith.Position;
    s.Allies[guard].Position = new Vec3(X - 55, Y, Z - 25);
    const from = new Vec3(X, Y, Z - 30);
    s.Bolts.push({ Alive: true, Team: 2, Position: from, PrevPosition: from, Velocity: new Vec3(0, 0, 100), Life: 1, Damage: 20 });
    step(s, brake, tick);
    assert.equal(s.CoverSaves, 1);
    assert.equal(s.CoverOrigin, s.Allies[guard].Position);
    assert.equal(s.ClaireCall.includes('abgefangen, Banshee!'), guard === 4);
  }
});

test('hulls are solid: the Wraith bounces off, bolts end at the plating', () => {
  const s = battle();
  for (const e of s.Enemies) e.Alive = false;
  s.ReinforceAt = Infinity;
  const flagship = s.Allies[0];
  const hull = allyHull(0);
  const w = s.Wraith;
  const { X, Y, Z } = flagship.Position;
  w.Position = new Vec3(X, Y, Z + 230);
  let turnedBack = false;
  for (let i = 0; i < 360; i++) {
    step(s, { ...emptyInput, Throttle: 1 }, tick);
    assert.equal(insideHull(hull, flagship.Position, flagship.Rotation, w.Position, 0), false);
    if (w.Velocity.Z > 0) turnedBack = true;
  }
  assert.ok(turnedBack && w.Position.Z > Z + 140);
  assert.ok(w.Shield < w.MaxShield);
  assert.ok(w.Hull >= w.MaxHull * 0.2);
  assert.ok(s.AudioCues.some(c => cueTag(c) === 19)); // HullScrape
  assert.equal(phaseTag(s.Phase), 1);
  // Where a bolt along the flagship's axis ends, and whether the plating lit up.
  const shot = (team, from, speed) => {
    const bolt = { Alive: true, Team: team, Position: new Vec3(X, Y, Z + from), PrevPosition: new Vec3(X, Y, Z + from), Velocity: new Vec3(0, 0, speed), Life: 2, Damage: 10 };
    s.Bolts.push(bolt);
    flagship.HitFlash = 0;
    let lit = false;
    for (let i = 0; i < 120 && s.Bolts.includes(bolt); i++) {
      step(s, brake, tick);
      lit ||= flagship.HitFlash > 0;
    }
    return [s.Bolts.includes(bolt), Math.round(bolt.Position.Z - Z), lit];
  };
  // A stray Wraith bolt dies at the stern without hurting anyone, an AETHER bolt at the bow.
  const [flying, stern, harmed] = shot(0, 300, -500);
  assert.ok(!flying && !harmed && stern > 140 && stern < 152);
  const [still, bow, lit] = shot(2, -300, 600);
  assert.ok(!still && lit && bow < -140 && bow > -168);
});

test('Rhodium shields the exposed Wraith at the cost of its own hull without taking over targeting', () => {
  const s = unguarded(battle());
  const RHODIUM = 3;
  const guard = s.Allies.find(a => a.Kind === RHODIUM);
  const w = s.Wraith;
  w.Velocity = new Vec3(0, 0, 0);
  w.Throttle = w.Shield = 0;
  w.ShieldDelay = 5;
  guard.Hull = 1;
  const { X, Y, Z } = w.Position;
  guard.Position = new Vec3(X + 65, Y, Z - 52);
  for (const e of s.Enemies) e.Speed = 0;
  const attacker = s.Enemies[0];
  attacker.Position = new Vec3(X, Y, Z - 120);
  s.TargetIdx = 1;
  advance(s, 0.7);
  assert.ok(Math.abs(guard.Position.X - X) < 1 && guard.Position.Z < Z);
  const salvo = () => {
    s.Bolts.push({ Team: 2, Alive: true, Position: attacker.Position, Velocity: new Vec3(0, 0, 310), Life: 2.5, Damage: 7.5 });
    advance(s, 0.45);
  };
  salvo();
  assert.equal(guard.Alive, false);
  assert.equal(w.Hull, w.MaxHull);
  salvo();
  assert.equal(w.Hull, w.MaxHull - 7.5);
  assert.equal(s.TargetIdx, 1);
});

test('the opening boost path clears the Osmium observatory', () => {
  const s = battle();
  const flagship = s.Allies.find(a => a.Callsign === 'FTA Merian');
  const heights = ({ Vertices: v }) => v.filter((_, i) => i % 10 === 1);
  const dome = flagship.Position.Y + Math.max(...heights(osmium()));
  const underside = Math.min(...heights(wraith()));
  advance(s, 1.8, { ...emptyInput, Boost: true }, tick);
  assert.ok(s.Wraith.Position.Z < flagship.Position.Z);
  assert.ok(s.Wraith.Position.Y + underside > dome);
});

test('Claire pulls ahead to port, flies through a turn with inertia and rejoins in view after a boost', () => {
  const s = battle(), w = s.Wraith, c = s.Allies[4];
  // Measure formation flying without a new intercept pulling her off station.
  s.ReinforceAt = Infinity;
  for (const e of s.Enemies) e.Alive = false;
  assert.ok(c.Position.X < w.Position.X - 80 && c.Position.Z > w.Position.Z + 65);
  const before = c.Position;
  for (let i=0; i<720; i++) {
    const last = c.Position, velocity = s.ClaireVelocity;
    step(s, {...emptyInput, Throttle:0.65, Yaw:i<72 ? 0.66 : 0, Roll:i<95 ? 0.75 : 0, Boost:i>=90 && i<228}, tick);
    assert.ok(dist(last,c.Position) <= tick*310.01);
    assert.ok(dist(velocity,s.ClaireVelocity) <= tick*320.01);
    assert.ok(dist(c.Position,w.Position) >= 100);
  }
  const q = w.Rotation, p = c.Position, a = w.Position;
  const local = rotate({X:-q.X,Y:-q.Y,Z:-q.Z,W:q.W}, new Vec3(p.X-a.X,p.Y-a.Y,p.Z-a.Z));
  assert.ok(dist(before,c.Position) > 400);
  assert.ok(local.X < -50 && local.Z < -90 && dist(p,a) > 130 && dist(p,a) < 190, 'back ahead of the port wing');
});

test('Claire can engage a fighter across the bow from her own flank without crossing the sight', () => {
  const s = battle(), w = s.Wraith, c = s.Allies[4], shooter = s.Enemies[0];
  shooter.WraithVolleyUntil = 4;
  let shots = 0;
  for (let i = 0; i < 3 * 120; i++) {
    // The attacker holds on the opposite side of the player's firing lane.
    shooter.Position = new Vec3(w.Position.X + 145, w.Position.Y, w.Position.Z - 245);
    shooter.Velocity = new Vec3(0, 0, 0);
    const cooldown = c.FireCooldown;
    step(s, brake, tick);
    if (c.FireCooldown > cooldown) shots++;
    assert.ok(c.Position.X < w.Position.X - 100);
  }
  assert.ok(shots >= 2, 'Silex still lays down covering fire');
});

test('a forward dash draws a counterattack and Claire breaks formation to cover it', () => {
  const s = battle();
  let intercept = false, cover = false, rejoined = false;
  fight(s, 47, {...emptyInput, Throttle:0.7}, () => {
    assert.ok(dist(s.Allies[4].Position, s.Wraith.Position) > 110, 'leave room while intercepting');
    intercept ||= s.Flights.some(f => f.OnWraith && f.Leg === 0 && !f.Held && dist(f.Position,s.Wraith.Position) < 700);
    cover ||= s.CoverTarget >= 0;
    rejoined ||= cover && s.CoverTarget < 0 && dist(s.Allies[4].Position,s.Wraith.Position) < 230;
  });
  assert.ok(intercept && cover && rejoined);
});

test('prologue Wraith matches training through fine input, tight turns, drift, strafe and braking', () => {
  const s = battle(), w = s.Wraith, ship = createPlayer();
  configure(ship, -1);
  ship.Position = w.Position;
  ship.Velocity = w.Velocity = new Vec3(12, 0, -45);
  ship.Controls.Throttle = w.Throttle;
  const compare = (ticks, changes) => {
    const input = { ...emptyInput, Throttle: -1, ...changes };
    const c = ship.Controls;
    c.Pitch = input.Pitch;
    c.Yaw = input.Yaw;
    c.Roll = input.Roll;
    c.Boost = input.Boost;
    c.Brake = input.Brake;
    for (let i = 0; i < ticks; i++) {
      c.Throttle = input.Throttle >= 0 ? input.Throttle : adjustThrottle(c.Throttle, input.ThrottleDelta, tick);
      fly(ship, -1, true, input.Drift, input.StrafeX, input.StrafeY, tick);
      step(s, input, tick);
    }
    assert.equal(w.Throttle, c.Throttle);
    for (const key of ['PitchRate', 'YawRate', 'RollRate', 'Rotation', 'Boost', 'Velocity', 'Position'])
      assert.deepEqual(w[key], ship[key], key);
  };
  compare(12, { Pitch: 0.02, Yaw: -0.035, Roll: 0.05, ThrottleDelta: 1 });
  compare(42, { Throttle: 0.33, Pitch: 0.25, Yaw: 1, StrafeX: 1, StrafeY: -1 });
  const course = w.Velocity;
  compare(72, { Yaw: -1, Roll: 1, Drift: true });
  assert.deepEqual(w.Velocity, course);
  compare(12, { Drift: true, StrafeY: 1 });
  compare(168, { Pitch: -0.5, Yaw: 1, Roll: -1, ThrottleDelta: 1 });
  assert.equal(w.Throttle, 1);
  compare(36, { Boost: true, Drift: true });
  compare(24, {});
  compare(60, { Brake: true, Boost: true, Drift: true, StrafeX: -1 });
});

test('Wraith chase camera follows a turn with main game damping', () => {
  const s = battle();
  const w = s.Wraith;
  const camera = createCamera();
  const reference = createCamera();
  const stiffness = [camera.RotationStiffness, camera.PositionStiffness];
  updateCamera(s, camera, tick);
  reference.Rotation = camera.Rotation;
  for (let i = 0; i < 60; i++) {
    step(s, { ...emptyInput, Yaw: 1, Throttle: 1 }, tick);
    updateCamera(s, camera, tick);
    chase(reference, w.Position, w.Rotation, w.Boost, tick);
  }
  assert.ok(forward(camera.Rotation).X < -0.3);
  assert.deepEqual(camera.Rotation, reference.Rotation);
  assert.deepEqual([camera.RotationStiffness, camera.PositionStiffness], stiffness);
});

test('Wraith boost launches from idle, locks on depletion and yields immediately to the brake', () => {
  const s = battle();
  const w = s.Wraith;
  w.Velocity = new Vec3(0, 0, 0);
  const boost = { ...emptyInput, Boost: true };
  advance(s, 2.4, boost, tick);
  assert.ok(-w.Velocity.Z > 244 && -w.Velocity.Z <= 245);
  advance(s, 0.5, { ...boost, Brake: true, ThrottleDelta: 1 }, tick);
  assert.equal(w.Boost, 0);
  assert.equal(w.Throttle, 0);
  assert.ok(Math.abs(w.Velocity.Z) < 2.2);
  w.BoostReserve = 0.01;
  advance(s, 0.3, boost, tick);
  assert.ok(w.BoostLocked && w.Boost === 0);
  advance(s, 0.8, boost, tick);
  assert.ok(!w.BoostLocked && w.Boost > 0);
});

const shootingRange = () => {
  const s = battle();
  // A clear range: no friendly hull in the line of fire.
  for (const a of s.Allies.slice(0, 4)) a.Position = new Vec3(a.Position.X, 3000, a.Position.Z);
  s.Wraith.Position = s.Wraith.Velocity = new Vec3(0, 0, 0);
  s.Enemies.forEach((e, i) => {
    e.Speed = 0;
    e.Velocity = new Vec3(0, 0, 0);
    e.Position = new Vec3(100 + i * 30, 0, 300);
  });
  s.TargetIdx = 0;
  return s;
};

const shoot = s => {
  step(s, { ...emptyInput, Fire: true }, tick);
  return s.Bolts.find(b => b.Team === 0);
};

test('both laser barrels compensate a near miss without steering or changing the manual target', () => {
  const s = shootingRange();
  const enemy = s.Enemies[1];
  enemy.Position = new Vec3(22, 0, -450);
  const rotation = s.Wraith.Rotation;
  advance(s, 0.15, { ...emptyInput, Fire: true }, tick);
  assert.equal(s.ShotsFired, 2);
  advance(s, 0.9, emptyInput, tick);
  assert.equal(s.Kills, 0);
  assert.equal(enemy.Hull, enemy.MaxHull - 24);
  assert.equal(s.TargetIdx, 0);
  assert.deepEqual(s.Wraith.Rotation, rotation);
});

test('laser assist leads a crossing fighter at launch and never bends a bolt in flight', () => {
  const s = shootingRange();
  const enemy = s.Enemies[0];
  enemy.Position = new Vec3(-30, 0, -420);
  enemy.Velocity = new Vec3(60, 0, 0);
  const bolt = shoot(s);
  const { X, Z } = bolt.Velocity;
  const t = (-420 - bolt.PrevPosition.Z) / Z;
  // Both barrels use the same lead time, measured from the midpoint between them.
  assert.ok(Math.abs(bolt.PrevPosition.X + X * t - (-30 + 60 * t)) < 0.1);
  enemy.Position = new Vec3(-180, 0, -420);
  advance(s, 0.2, emptyInput, tick);
  assert.equal(bolt.Velocity.X, X);
  assert.equal(bolt.Velocity.Z, Z);
});

test('assist fades near five degrees, caps close-range deflection and ignores invalid targets', () => {
  const angle = (x, z, alive = true) => {
    const s = shootingRange();
    s.Enemies[0].Position = new Vec3(x, -0.34, z);
    s.Enemies[0].Alive = alive;
    const v = shoot(s).Velocity;
    return Math.atan2(Math.abs(v.X), -v.Z) * 180 / Math.PI;
  };
  const edge = angle(32, -400);
  assert.ok(edge > 0 && edge < angle(20, -400));
  assert.ok(Math.abs(angle(0, -25) - 4) < 0.001);
  assert.equal(angle(37, -400), 0);
  assert.equal(angle(5, -1100), 0);
  assert.equal(angle(10, -400, false), 0);
  assert.equal(angle(5, 400), 0);
});

test('Early fatal hit clamps Wraith hull to 5%, skips prolog_17..19, and triggers EmergencyJump', () => {
  const s = unguarded(create());
  skipOpening(s);
  // Force Wraith down to critical hull right before an enemy bolt lands
  s.Wraith.Shield = 0;
  s.Wraith.Hull = s.Wraith.MaxHull * 0.06;
  s.Bolts.push({
    Alive: true,
    Team: 2,
    Position: { X: s.Wraith.Position.X, Y: s.Wraith.Position.Y, Z: s.Wraith.Position.Z - 2 },
    PrevPosition: { X: s.Wraith.Position.X, Y: s.Wraith.Position.Y, Z: s.Wraith.Position.Z + 2 },
    Velocity: { X: 0, Y: 0, Z: 100 },
    Life: 1.0,
    Damage: 20.0,
  });
  step(s, emptyInput, 0.05);
  assert.equal(phaseTag(s.Phase), 2); // EmergencyJump
  assert.equal(s.EarlyDeath, true);
  assert.ok(Math.abs(s.Wraith.Hull - s.Wraith.MaxHull * 0.05) < 0.01);
  assert.equal(s.TriggeredRadio.has('prolog_17_osm_breach'), false);
  assert.equal(s.TriggeredRadio.has('prolog_18_beryllium_lost'), false);
  assert.equal(s.TriggeredRadio.has('prolog_19_wraith_multilock'), false);
  assert.ok(s.TriggeredRadio.has('prolog_20_wraith_schleier'));
  assert.equal(s.JumpChargeEmitted, false);
  advance(s, emergencyJumpDuration - 3.0);
  assert.ok(s.JumpChargeEmitted);
});

test('Fleet collapse triggers prolog_17..19 and forces EmergencyJump', () => {
  const s = create();
  skipOpening(s);
  // Keep Wraith topped up to survive past escalation
  const totalSteps = 300 / 0.1;
  for (let i = 0; i < totalSteps && phaseTag(s.Phase) === 1; i++) {
    s.Wraith.Shield = s.Wraith.MaxShield;
    s.Wraith.Hull = s.Wraith.MaxHull;
    step(s, emptyInput, 0.1);
  }
  assert.equal(phaseTag(s.Phase), 2); // EmergencyJump
  assert.equal(s.EarlyDeath, false);
  assert.ok(s.TriggeredRadio.has('prolog_17_osm_breach'));
  assert.ok(s.TriggeredRadio.has('prolog_18_beryllium_lost'));
  assert.ok(s.TriggeredRadio.has('prolog_19_wraith_multilock'));
  assert.ok(s.TriggeredRadio.has('prolog_20_wraith_schleier'));
});

test('EmergencyJump -> GuetselEject -> SalvagePickup -> Done plays full cues and 1.8 s beacon cadence', () => {
  const s = unguarded(create());
  skipOpening(s);
  s.Wraith.Shield = 0;
  s.Wraith.Hull = s.Wraith.MaxHull * 0.06;
  s.Bolts.push({
    Alive: true,
    Team: 2,
    Position: { X: s.Wraith.Position.X, Y: s.Wraith.Position.Y, Z: s.Wraith.Position.Z - 2 },
    PrevPosition: { X: s.Wraith.Position.X, Y: s.Wraith.Position.Y, Z: s.Wraith.Position.Z + 2 },
    Velocity: { X: 0, Y: 0, Z: 100 },
    Life: 1.0,
    Damage: 20.0,
  });
  step(s, emptyInput, 0.05);
  assert.equal(phaseTag(s.Phase), 2); // EmergencyJump

  advance(s, emergencyJumpDuration + 0.2);
  assert.equal(phaseTag(s.Phase), 3); // GuetselEject
  assert.ok(s.JumpChargeEmitted);
  assert.ok(s.JumpSnapEmitted);
  assert.ok(s.StackGlitchEmitted);
  assert.ok(!s.TriggeredRadio.has('prolog_22_wraith_seal'), 'leave the rift exit clear of dialogue');

  advance(s, guetselEjectDuration + 0.2);
  assert.equal(phaseTag(s.Phase), 4); // SalvagePickup
  assert.ok(s.EjectEmitted);
  assert.ok(s.ImplodeEmitted);
  assert.ok(s.WraithImploded);
  assert.ok(s.TriggeredRadio.has('prolog_22_wraith_seal'));
  assert.ok(s.TriggeredRadio.has('prolog_23_wraith_destruct'));

  advance(s, salvagePickupDuration + 1.0);
  assert.equal(phaseTag(s.Phase), 5); // Done
  assert.equal(isDone(s), true);
  assert.ok(s.TugClampEmitted);
  assert.ok(s.AudioCues.some(c => cueTag(c) === 14)); // BeaconDoublePulse
  assert.ok(s.AudioCues.some(c => cueTag(c) === 15)); // TugClamp
  assert.ok(s.TriggeredRadio.has('prolog_24_ader_hail'));
  assert.ok(s.TriggeredRadio.has('prolog_28_voss_dock'));

  // 1.8 s double-pulse cadence check
  assert.equal(beaconActive(0.05), true);
  assert.equal(beaconActive(0.22), false);
  assert.equal(beaconActive(0.40), true);
  assert.equal(beaconActive(0.90), false);
  assert.equal(beaconActive(1.85), true);
});

test('skip transitions straight to Done from any phase', () => {
  const s = create();
  skip(s);
  assert.equal(isDone(s), true);
  assert.equal(s.Skipped, true);
});

test('obsidianCapsuleMesh produces valid geometry with unit normals and emissive accents', () => {
  const mesh = obsidianCapsuleMesh();
  assert.ok(mesh.Vertices.length > 0 && mesh.Vertices.length % 10 === 0);
  assert.ok(mesh.Indices instanceof Uint16Array && mesh.Indices.length > 0);
  const vertCount = mesh.Vertices.length / 10;
  assert.ok(mesh.Indices.every(i => i < vertCount));
  let emissive = 0;
  for (let i = 0; i < mesh.Vertices.length; i += 10) {
    assert.ok(Number.isFinite(mesh.Vertices[i]));
    const nLen = Math.hypot(mesh.Vertices[i + 3], mesh.Vertices[i + 4], mesh.Vertices[i + 5]);
    assert.ok(Math.abs(nLen - 1) < 0.001);
    if (mesh.Vertices[i + 9] > 0) emissive++;
  }
  assert.ok(emissive > 0, 'capsule has emissive cyan seam / red strobe');
});

test('triggerEmergencyTest jumps from Battle into SCHLEIER-0 and player kills trigger feedback timers', () => {
  const s = create();
  skipOpening(s);
  const target = s.Enemies[0];
  target.Hull = 10;
  s.Bolts.push({
    Alive: true,
    Team: 0,
    Position: { X: target.Position.X, Y: target.Position.Y, Z: target.Position.Z + 1 },
    PrevPosition: { X: target.Position.X, Y: target.Position.Y, Z: target.Position.Z - 1 },
    Velocity: { X: 0, Y: 0, Z: 500 },
    Life: 1.0,
    Damage: 24.0,
  });
  step(s, emptyInput, 0.01);
  assert.ok(s.Kills >= 1);
  assert.ok(s.HitMarkerTimer > 0);
  assert.ok(s.KillFlashTimer > 0);
  assert.ok(s.Shake > 0);

  triggerEmergencyTest(s);
  assert.equal(phaseTag(s.Phase), 2); // EmergencyJump
  assert.equal(s.EarlyDeath, true);
  assert.equal(s.TriggeredRadio.has('prolog_17_osm_breach'), false);
  assert.equal(s.TriggeredRadio.has('prolog_18_beryllium_lost'), false);
  assert.equal(s.TriggeredRadio.has('prolog_19_wraith_multilock'), false);
  assert.ok(s.TriggeredRadio.has('prolog_20_wraith_schleier'));
});

// Exact playing time of an MP3: frames times samples per frame, minus the
// encoder delay and padding that the LAME tag in the first frame records.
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
      // Delay and padding: two 12-bit numbers, 141 bytes after the tag name.
      const d = tag + 141;
      samples -= (buf[d] << 4) | (buf[d + 1] >> 4);
      samples -= ((buf[d + 1] & 15) << 8) | buf[d + 2];
    } else samples += perFrame;
    first = false;
    o += size;
  }
  return samples / rate;
}

test('all existing radio clips have a short gap to the next voice', () => {
  for (const { Id, Duration } of [...scriptLines, ...squadLines]) {
    if (Id === 'prolog_00_banshee_online' && awaitingVoice(Id)) continue;
    const seconds = mp3Seconds(readFileSync(new URL('../../public/assets/sfx/' + Id + '.mp3', import.meta.url)));
    assert.ok(Duration >= seconds + 0.3 && Duration <= seconds + 0.5, Id);
  }
});

test('evacuation runs through the last Voss transmission, with a quiet interval and a title', () => {
  const s = battle();
  triggerEmergencyTest(s);
  const played = [];
  let silence = 0, last = '', titleTime = 0;
  for (let i = 0; i < 120 * 110 && !isDone(s); i++) {
    step(s, emptyInput, tick);
    const line = s.ActiveRadio?.Cue.Id;
    if (line && last !== line) played.push([line, s.TotalTime]);
    last = line;
    if (jumpSilence(s)) {
      silence += tick;
      assert.equal(s.JumpSnapEmitted, false);
      assert.equal(line, undefined);
    }
    if (line === 'prolog_27_ader_clamp') assert.equal(s.TugClampEmitted, true);
    if (line === 'prolog_28_voss_dock') assert.equal(musicMix(s).Calm, 0);
    if (phaseTag(s.Phase) === 4 && s.PhaseTime > salvagePickupDuration - 5) {
      assert.equal(line, undefined);
      assert.ok(Math.abs(s.CapsulePos.Z - s.TugPos.Z - 14.6) < 0.001);
      titleTime += tick;
    }
  }
  assert.ok(isDone(s) && titleTime > 4.9);
  assert.ok(silence > 0.55 && silence < 0.65);
  const expected = scriptLines.slice(-9);
  assert.deepEqual(played.map(([id]) => id), expected.map(l => l.Id));
  played.forEach(([, start], i) => {
    const end = played[i + 1]?.[1] ?? s.TotalTime - titleTime;
    assert.ok(end - start >= expected[i].Duration - 2 * tick, expected[i].Id);
  });
  assert.equal(s.RadioQueue.length, 0);
});

test('the fleet return temporarily overrides held drift and lateral thrust', () => {
  const s = battle(), w = s.Wraith;
  w.Position = new Vec3(0, 0, -3970);
  w.Velocity = new Vec3(0, 0, -120);
  const input = { ...emptyInput, Throttle: 1, Drift: true, StrafeX: 1 };
  step(s, input, tick);
  assert.ok(s.Returning && !w.Drift);
  for (let i = 0; i < 12 * 120 && s.Returning; i++) step(s, input, tick);
  assert.ok(!s.Returning && w.Drift && w.Velocity.Z > 0);
});

test('boost turns back at the edge without a speed discontinuity', () => {
  const s = battle();
  const w = s.Wraith;
  // Open space: the corridor is the only thing that turns the Wraith.
  for (const e of s.Enemies) e.Alive = false;
  s.ReinforceAt = Infinity;
  let farthest = 0, returned = false;
  for (let i = 0; i < 48 * 120; i++) {
    const pos = w.Position;
    step(s, { ...emptyInput, Throttle: 1, Boost: true }, tick);
    const { X, Y, Z } = w.Position;
    const moved = Math.hypot(X - pos.X, Y - pos.Y, Z - pos.Z) / tick;
    assert.ok(Math.abs(moved - Math.hypot(w.Velocity.X, w.Velocity.Y, w.Velocity.Z)) < 1e-6);
    farthest = Math.max(farthest, Math.hypot(X, Y, Z + 260));
    if (farthest > 3700 && !s.Returning) returned = true;
  }
  assert.ok(farthest < 4300 && returned);
});

test('the wing rescue follows the introduction even with rapid kills and Claire stays in the fight', () => {
  const s = battle();
  const claire = s.Allies.find(a => a.Callsign.includes('Silex'));
  const flagship = s.Allies.find(a => a.Callsign.includes('Merian'));
  const input = { ...emptyInput, Throttle: -1, Fire: true, Boost: true };
  s.Kills = 12;
  const heard = [];
  let last, sawTarget = false, beforeDrift, sawDrift = false, warning = 0;
  for (let i = 0; i < 270 * 120 && phaseTag(s.Phase) === 1; i++) {
    if (s.PursuerIdx < 0) step(s, input, tick);
    else {
      // The attacker now cuts across the bow. Track it with the flight controls.
      const e = s.Enemies[s.PursuerIdx], w = s.Wraith, q = w.Rotation;
      const p = e.Position, v = e.Velocity, lead = dist(w.Position,p)/540;
      const local = rotate({X:-q.X,Y:-q.Y,Z:-q.Z,W:q.W}, new Vec3(
        p.X-w.Position.X+lead*v.X, p.Y-w.Position.Y+lead*v.Y, p.Z-w.Position.Z+lead*v.Z));
      const steer = angle => Math.max(-1, Math.min(1, angle*3.2));
      const request = s.OfferPursuer;
      step(s, {...input, Boost:false, Throttle:0.5, CycleTarget:request,
        Yaw:steer(Math.atan2(-local.X,-local.Z)),
        Pitch:steer(Math.atan2(local.Y, Math.hypot(local.X,local.Z)))}, tick);
      if (request) assert.equal(s.TargetIdx, s.PursuerIdx);
    }
    const line = s.ActiveRadio?.Cue.Id;
    if (line !== last && line?.includes('beryllium')) heard.push(line);
    last = line;
    if (!s.TriggeredRadio.has('prolog_07_beryllium_wing') || s.BattleTime < 40) {
      assert.equal(s.Wave, 1);
      assert.equal(s.PursuerIdx, -1);
    }
    if (s.PursuerIdx >= 0) sawTarget = true;
    if (line === 'prolog_16b_beryllium_trapped') {
      if (beforeDrift) {
        const { X, Y, Z } = claire.Position;
        assert.ok(Math.hypot(X - beforeDrift.X, Y - beforeDrift.Y, Z - beforeDrift.Z) < tick * 3);
        sawDrift = true;
      }
      beforeDrift = claire.Position;
    }
    if (line === 'prolog_18_beryllium_lost') {
      assert.equal(flagship.Alive, false);
      if (claire.Alive) warning += tick;
    }
  }
  assert.deepEqual(heard, ['prolog_07_beryllium_wing','prolog_07b_beryllium_banter','prolog_18_beryllium_lost']);
  assert.ok(sawTarget && s.ClaireCovered && !sawDrift);
  assert.ok(warning >= 5.8 && !claire.Alive);
  assert.ok(s.BreachHull <= 110);
  assert.ok(!s.EarlyDeath && s.FinalHitApplied);
});

test('without rescue Claire omits the coffee promise and Kestrel records her as missing', () => {
  const s = create();
  skipOpening(s);
  const claire = s.Allies.find(a => a.Callsign.includes('Silex'));
  assert.ok(claire && claire.Alive);
  assert.equal(flightLog(s), tally(s));
  const totalSteps = 300 / 0.1;
  for (let i = 0; i < totalSteps && phaseTag(s.Phase) === 1; i++) {
    s.Wraith.Shield = s.Wraith.MaxShield;
    s.Wraith.Hull = s.Wraith.MaxHull;
    step(s, emptyInput, 0.1);
  }
  assert.ok(s.TriggeredRadio.has('prolog_07_beryllium_wing'));
  assert.equal(s.TriggeredRadio.has('prolog_07b_beryllium_banter'), false);
  assert.equal(s.TriggeredRadio.has('prolog_12b_beryllium_hit'), !!(s.Beats & beatClaireHit));
  assert.equal(s.TriggeredRadio.has('prolog_16b_beryllium_trapped'), !!(s.Beats & beatClaireTrapped));
  assert.ok(s.TriggeredRadio.has('prolog_18_beryllium_lost'));
  assert.equal(claire.Alive, false);
  assert.equal(claire.Hull, 0);
  assert.equal(flightLog(s), tally(s) + ' · SILEX VERMISST');
  assert.ok(validOrigin(flightLog(s)));
  assert.match(logEntries(flightLog(s)).at(-1)[1], /SILEX VERMISST/);
});

test('musicMix drives the full 6-stage Prologue escalation curve', () => {
  const s = create();
  // Opening early: muffled calm
  s.PhaseTime = 2.0;
  let m = musicMix(s);
  assert.ok(m.Calm > 0 && m.Combat === 0 && m.Aether === 0 && m.FilterHz < 1000);
  // Opening ambush: combat surges and filter opens
  s.PhaseTime = 14.0;
  m = musicMix(s);
  assert.ok(m.Combat > 0.2 && m.FilterHz > 10000);
  // Battle Wave 1
  skipOpening(s);
  s.Wave = 1; s.EscalationStarted = false;
  m = musicMix(s);
  assert.ok(m.Combat > 0.3 && m.Aether === 0 && m.Calm === 0);
  // Battle Wave 2: AETHER march creeps in
  s.Wave = 2;
  m = musicMix(s);
  assert.ok(m.Combat > 0.35 && m.Aether > 0.1);
  // Battle Wave 3: AETHER march takes lead
  s.Wave = 3;
  m = musicMix(s);
  assert.ok(m.Aether > m.Combat && m.CombatRate > 1.04);
  // Scripted Escalation: peak dread, then quiet fade so Claire speaks into silence
  s.EscalationStarted = true;
  s.EscalationTime = 0.0;
  m = musicMix(s);
  assert.ok(m.Aether > 0.5 && m.CombatRate > 1.08);
  s.EscalationTime = 6.0;
  m = musicMix(s);
  assert.equal(m.Aether, 0);
  assert.equal(m.Combat, 0);
  // EmergencyJump & GuetselEject: hard vacuum drop
  triggerEmergencyTest(s);
  m = musicMix(s);
  assert.equal(m.Calm + m.Combat + m.Aether, 0);
  advance(s, emergencyJumpDuration + 0.2);
  assert.equal(phaseTag(s.Phase), 3); // GuetselEject
  m = musicMix(s);
  assert.equal(m.Calm + m.Combat + m.Aether, 0);
  // SalvagePickup: silence for bare beacon, then warm calm bloom
  advance(s, guetselEjectDuration + 0.2);
  assert.equal(phaseTag(s.Phase), 4); // SalvagePickup
  s.PhaseTime = 2.0;
  m = musicMix(s);
  assert.equal(m.Calm + m.Combat + m.Aether, 0);
  s.PhaseTime = 13.0;
  m = musicMix(s);
  assert.ok(m.Calm > 0.2 && m.Combat === 0 && m.Aether === 0);
  // Done: silence
  skip(s);
  m = musicMix(s);
  assert.equal(m.Calm + m.Combat + m.Aether, 0);
});

// ---- Duel, final volley and battle tally ------------------------------------------------

const safe = (s, seconds) => {
  for (let i = 0; i < Math.round(seconds / 0.05); i++) {
    s.Wraith.Shield = s.Wraith.MaxShield;
    s.Wraith.Hull = s.Wraith.MaxHull;
    step(s, emptyInput, 0.05);
  }
};

// A battle that has just reached the write-off order: VOLLZUG-01 is inbound.
const duel = () => {
  const s = battle();
  while (s.Duel === 0 && s.BattleTime < 200) safe(s, 0.05);
  return s;
};
const boltAt = (s, target, team, damage) => {
  const { X, Y, Z } = target.Position;
  s.Bolts.push({ Alive: true, Team: team, Position: new Vec3(X, Y, Z - 2), PrevPosition: new Vec3(X, Y, Z + 2), Velocity: new Vec3(0, 0, 100), Life: 1, Damage: damage });
};
test('the write-off order sends VOLLZUG-01 alone: the hunter pair and the other flights hold off', () => {
  const s = duel();
  const ace = s.Enemies[s.AceIdx];
  assert.equal(s.Duel, 1);
  assert.equal(ace.Name, 'AETHER VOLLZUG-01');
  assert.equal(s.TargetIdx, s.AceIdx);
  assert.ok(dist(ace.Position, s.Wraith.Position) > 650, 'he starts outside weapon range');
  assert.equal(s.Flights.some(f => f.Hunt), false);
  let closest = Infinity, shots = 0;
  const seen = new Set();
  newBolts(s, seen);
  for (let i = 0; i < 300; i++) {
    safe(s, 0.05);
    closest = Math.min(closest, dist(ace.Position, s.Wraith.Position));
    shots += newBolts(s, seen).filter(b => dist(b.PrevPosition, ace.Position) < 30).length;
  }
  assert.ok(closest < 200, `he closes in (${closest.toFixed(0)} m)`);
  assert.ok(closest > ace.Radius * 0.55 + 4.5, 'the ace clears the Wraith on his pass');
  assert.ok(shots >= 3, 'he fires in bursts');
  assert.equal(s.Flights.some(f => f.Hunt), false);
  assert.equal(tally(s).includes('DUELL'), false);
});

test('the duel runs over three rounds: two emergency shields, then the kill refills shield and afterburner', () => {
  const s = duel();
  const ace = s.Enemies[s.AceIdx];
  const hull = ace.MaxHull;
  const near = (a, b) => assert.ok(Math.abs(a - b) < 1e-6, `${a} vs ${b}`);
  // Fleet fire only scratches him: the duel belongs to the Wraith.
  boltAt(s, ace, 1, 40);
  safe(s, 0.05);
  near(ace.Hull, hull - 10);
  // However hard the hit, the first round ends at two thirds.
  boltAt(s, ace, 0, 500);
  safe(s, 0.05);
  near(ace.Hull, hull * 2 / 3);
  assert.equal(s.AceStage, 1);
  boltAt(s, ace, 0, 500);
  safe(s, 0.05);
  near(ace.Hull, hull * 2 / 3);
  safe(s, 1.6);
  boltAt(s, ace, 0, 500);
  safe(s, 0.05);
  near(ace.Hull, hull / 3);
  assert.equal(s.AceStage, 2);
  safe(s, 1.6);
  const kills = s.Kills;
  s.Wraith.Shield = 4;
  s.Wraith.BoostReserve = 0.1;
  boltAt(s, ace, 0, 500);
  step(s, emptyInput, 0.05);
  assert.equal(ace.Alive, false);
  assert.equal(s.Duel, 2);
  assert.equal(s.Kills, kills + 1);
  assert.equal(s.Wraith.Shield, s.Wraith.MaxShield);
  assert.equal(s.Wraith.BoostReserve, 1);
  assert.ok(tally(s).includes('DUELL GEWONNEN'));
  // The hunter pair stays away for a while after the win.
  safe(s, 15);
  assert.equal(s.Flights.some(f => f.Hunt), false);
});

test('a duel that is not decided ends as lost or open, and the tally says which', () => {
  const lost = unguarded(duel());
  fatalBolt(lost);
  step(lost, emptyInput, 0.05);
  assert.equal(phaseTag(lost.Phase), 2);
  assert.equal(lost.Duel, 3);
  assert.ok(tally(lost).includes('DUELL VERLOREN'));

  const open = duel();
  fight(open, 500);
  assert.equal(phaseTag(open.Phase), 2);
  assert.equal(open.EarlyDeath, false);
  assert.equal(open.Duel, 4);
  assert.match(tally(open), /^0 ABSCHÜSSE · 0 SCHWERE · DUELL OFFEN · VERBAND \d:\d\d GEHALTEN$/);
});

test('the final salvo is seen before it lands: bolts converge on the Wraith 0.8 s ahead of the hit', () => {
  const s = battle();
  while (!s.FinalVolley && phaseTag(s.Phase) === 1 && s.BattleTime < 500) safe(s, 0.05);
  assert.equal(phaseTag(s.Phase), 1);
  const w = s.Wraith;
  const inbound = s.Bolts.filter(b => b.Alive && b.Team === 2 && b.Damage < 0.1);
  assert.ok(inbound.length >= 6);
  const mark = new Vec3(w.Position.X + w.Velocity.X * 0.8, w.Position.Y + w.Velocity.Y * 0.8, w.Position.Z + w.Velocity.Z * 0.8);
  for (const b of inbound) assert.ok(missBy(b, mark) < 14, 'aimed at where the Wraith will be');
  const start = s.BattleTime;
  fight(s, 500);
  assert.equal(phaseTag(s.Phase), 2);
  assert.ok(Math.abs(s.BattleTime - start - 0.8) < 0.11);
});

test('all three Wraiths stay invisible until the same nose-to-tail sweep, with no exhaust before ignition', () => {
  const s = create(), cam = createCamera();
  const batch = () => ({ Capacity: 6, Count: 0, Data: new Float32Array(6 * 20) });
  const flight = [s.Wraith, ...s.Allies.slice(10)];
  let front = -8;
  for (const t of [0, 12.4, 12.89, 12.9, 12.96, 13.35, 13.69, 13.8, 13.95]) {
    s.PhaseTime = t;
    updateCamera(s, cam, tick);
    const hulls = batch(), drives = batch(), halos = batch(), lights = createLights();
    pushWraiths(s, cam, hulls, drives, halos, lights, 1);
    assert.equal(hulls.Count, t <= 12.9 ? 0 : 3);
    assert.equal(drives.Count, t <= 13.8 ? 0 : 6);
    assert.equal(halos.Count, drives.Count);
    if (t <= 12.9) assert.equal(lights.CandidateCount, 0);
    if (t <= 12.9 || t >= 13.8) continue;

    assert.equal(lights.CandidateCount, 3);
    const z = lights.CandidatePosRange[2] - s.Wraith.Position.Z;
    assert.ok(z > front && z < 8);
    front = z;
    const { X, Y, Z, W } = cam.Rotation;
    for (const [i, { Position: p }] of flight.entries()) {
      assert.ok(Math.abs(lights.CandidatePosRange[4 * i + 2] - p.Z - z) < 0.001);
      // The bow, stern and both wing tips fit in the shot even at 4:3.
      for (const [x, dz] of [[0, -8], [0, 8], [-6.9, 5.85], [6.9, 5.85]]) {
        const delta = new Vec3(p.X + x - cam.Position.X, p.Y - cam.Position.Y, p.Z + dz - cam.Position.Z);
        const view = rotate({ X: -X, Y: -Y, Z: -Z, W }, delta);
        const halfHeight = -view.Z * Math.tan(cam.Fov / 2);
        assert.ok(Math.abs(view.X) < halfHeight * 4 / 3 && Math.abs(view.Y) < halfHeight, `ship ${i} in frame at ${t}`);
      }
    }
  }
});

test('the Wraith waits cloaked, drops the field with the last cut and only then lights its engines', () => {
  const s = create();
  assert.equal(wraithReveal(s), 0);
  advance(s, 12.8);
  command(s);
  // Cloaked through the whole opening, also in the wide shot of the formation.
  assert.equal(wraithReveal(s), 0);
  const hold = { ...s.Wraith.Position };
  let last = 0, rings = 0, hadRing = false, litAt = null, shownAt = null;
  while (phaseTag(s.Phase) === 0) {
    step(s, emptyInput, 1 / 120);
    if (phaseTag(s.Phase) !== 0) break;
    const reveal = wraithReveal(s);
    assert.ok(reveal >= last && reveal <= 1);
    if (reveal < 1) assert.deepEqual({ ...s.Wraith.Position }, hold);
    last = reveal;
    // The field collapses with one cyan ring.
    const ring = s.Blasts.some(b => b.Kind === 1);
    if (ring && !hadRing) rings++;
    hadRing = ring;
    if (shownAt === null && reveal === 1) shownAt = s.PhaseTime;
    if (litAt === null && s.Wraith.Boost > 0) litAt = { at: s.PhaseTime, reveal };
  }
  assert.equal(rings, 1);
  assert.ok(Math.abs(shownAt - 13.8) < 0.009, `fully visible at ${shownAt.toFixed(2)} s`);
  assert.equal(litAt.reveal, 1);
  assert.ok(litAt.at >= shownAt && litAt.at < 13.82);
  // The battle itself has no cloak: visible from the first frame, also when the opening is skipped.
  assert.equal(wraithReveal(s), 1);
  assert.equal(wraithReveal(battle()), 1);
});

// ---- Film and engine share one timeline ----------------------------------------------------

const reel = s => { const [file, time, show] = filmCue(s); return { file, time, show }; };
const lineDuration = id => scriptLines.find(l => l.Id.startsWith(id)).Duration;

test('the silent opening reel carries the FTA intercepts and holds before the pilot until ordered', () => {
  const bytes = readFileSync(new URL('../../public/assets/intro/prolog-anflug-fta.mp4', import.meta.url));
  const mvhd = bytes.indexOf('mvhd');
  assert.ok(mvhd > 0 && !bytes.includes('soun'));
  const offset = mvhd + (bytes[mvhd + 4] === 1 ? 24 : 16);
  assert.equal(bytes.readUInt32BE(offset + 4) * 24 / bytes.readUInt32BE(offset), 573);
  const s = create();
  for (const [t,id] of [[5.6,'prolog_fta_bollwerk_kontakt'], [9,'prolog_fta_kranich_mayday'], [13,'prolog_shadow_three']]) {
    advance(s, t - s.TotalTime);
    assert.equal(s.ActiveRadio.Cue.Id, id);
    assert.equal(reel(s).show, 1);
    assert.ok(Math.abs(reel(s).time - t) < 0.01);
  }
  advance(s, 12);
  assert.deepEqual(reel(s), { file: 'anflug-fta', time: 420/24, show: 0 });
  assert.equal(wraithReveal(s), 0);
  const early = create();
  advance(early, 0.4);
  for (const state of [s, early]) {
    intervene(state);
    assert.equal(reel(state).show, 1);
    assert.ok(Math.abs(reel(state).time - 420/24) < 0.001);
    advance(state, 1, emptyInput, tick);
    assert.ok(Math.abs(reel(state).time - 444/24) < 0.01);
    advance(state, 2.3, emptyInput, tick);
    assert.ok(Math.abs(reel(state).time - 499/24) < 1/24);
    assert.equal(state.ActiveRadio.Cue.Id, 'prolog_00_banshee_online');
  }
});

test('the opening film hands over to a battle already under fire', () => {
  const s = create();
  advance(s, 4);
  assert.equal(reel(s).file, 'anflug-fta');
  assert.equal(reel(s).show, 1);
  advance(s, 8.5);
  command(s);
  advance(s, 3.9);
  assert.equal(phaseTag(s.Phase), 1);
  assert.equal(s.FromFilm, true);
  assert.equal(reel(s).show, 0);
  // The fleets are already trading fire when the player takes over.
  assert.ok(s.Bolts.filter(b => b.Alive).length >= 12);
  // Starting the battle by key shows no film either.
  assert.equal(reel(battle()).show, 0);
});

const far = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const flagshipAt = { X: 0, Y: 0, Z: -260 };

test('the first wave flies in from far out as one strike group and opens fire from long range', () => {
  const s = create();
  const home = s.Enemies.map(e => ({ ...e.Position }));
  const spread = () => Math.max(...s.Enemies.map(e => far(e.Position, s.Enemies[0].Position)));
  const shape = () => s.Enemies.map(e => far(e.Position, s.Enemies[0].Position));
  let last = Infinity, firstBolt = null, firstHit = null, group = null;
  for (let i = 0; i < 16 * 20 - 1; i++) {
    if (i===248) command(s);
    step(s, emptyInput, 0.05);
    const lead = far(s.Enemies[0].Position, flagshipAt);
    assert.ok(lead < last, 'the wave closes in all the time');
    last = lead;
    if (s.PhaseTime > 7 && s.PhaseTime < 10.6) {
      // While the camera flies through it, all three flights form one staggered group that holds its shape.
      assert.ok(spread() < 180, `one group: ${spread().toFixed(0)} m`);
      group ??= shape();
      shape().forEach((d, i) => assert.ok(Math.abs(d - group[i]) < 0.01));
    }
    if (firstBolt === null && s.Bolts.some(b => b.Team === 2)) firstBolt = { at: s.PhaseTime, range: lead };
    if (firstHit === null && s.Allies.slice(0, 3).some(a => a.HitFlash > 0)) firstHit = s.PhaseTime;
    if (s.PhaseTime < 1) assert.ok(lead > 3000, `far out at the start: ${lead.toFixed(0)} m`);
  }
  assert.equal(phaseTag(s.Phase), 0);
  // They open fire once the camera rides with them, from more than two kilometres.
  assert.ok(firstBolt.at > 7 && firstBolt.at < 7.6, `first salvo at ${firstBolt.at.toFixed(2)} s`);
  assert.ok(firstBolt.range > 2000, `from ${firstBolt.range.toFixed(0)} m`);
  // The first hits land while the picture shows the formation, before the Wraith starts.
  assert.ok(firstHit > 10.6 && firstHit < 12.2, `first hit at ${firstHit.toFixed(2)} s`);
  // Staged fire costs nothing: every hull is intact.
  for (const ally of s.Allies) assert.equal(ally.Hull, ally.MaxHull, ally.Callsign);
  // After the cut it fans out: at the end every ship is back at its own starting line.
  assert.ok(spread() > 800);
  for (let i = 0; i < home.length; i++) assert.ok(far(s.Enemies[i].Position, home[i]) < 8);
});

test('the opening changes nothing about the battle that follows', () => {
  const watched = create(), skipped = battle();
  // Only the salvo that is in flight at the hand-over is left; it was already in the picture.
  let inFlight = [], others = 0;
  while (phaseTag(watched.Phase) === 0) {
    if (!watched.Intervention && watched.PhaseTime >= 12.4) intervene(watched);
    inFlight = watched.Bolts.filter(b => b.Team === 2).map(b => ({ ...b.Position }));
    others = watched.Bolts.length - inFlight.length;
    step(watched, emptyInput, 1 / 120);
  }
  assert.equal(others, 0);
  assert.equal(inFlight.length, 10);
  // Holding, releasing the order and crossing the cut each quantize to a frame.
  assert.ok(Math.abs(watched.TotalTime - 16 - lineDuration('prolog_shadow_order')) < 3 / 120);
  const salvo = watched.Bolts.filter(b => b.Team === 2);
  assert.equal(salvo.length, 10);
  for (let i = 0; i < 10; i++) assert.ok(far(salvo[i].Position, inFlight[i]) < 4, `bolt ${i} continues its path`);
  for (const bolt of salvo) assert.equal(bolt.Damage, 0.5);
  // Ships stand exactly where a skipped opening puts them.
  assert.equal(watched.Enemies.length, skipped.Enemies.length);
  watched.Enemies.forEach((e, i) => {
    assert.deepEqual({ ...e.Position }, { ...skipped.Enemies[i].Position });
    assert.deepEqual({ ...e.Rotation }, { ...skipped.Enemies[i].Rotation });
  });
  watched.Allies.forEach((a, i) => {
    assert.deepEqual({ ...a.Position }, { ...skipped.Allies[i].Position });
    assert.equal(a.Hull, skipped.Allies[i].Hull);
    assert.equal(a.HitFlash, 0);
  });
  assert.deepEqual({ ...watched.Wraith.Position }, { ...skipped.Wraith.Position });
  assert.deepEqual({ ...watched.Wraith.Velocity }, { ...skipped.Wraith.Velocity });
  assert.equal(watched.Blasts.length, 0);
  assert.equal(watched.Seed, skipped.Seed);
});

test('the Wraith waits behind the formation with Claire and arrives at battle speed', () => {
  const s = create();
  advance(s, 6);
  const hold = { ...s.Wraith.Position };
  const claire = s.Allies[4];
  // The cloaked flight watches from far behind; Claire already fights close to the fleet.
  assert.ok(hold.Z > 340 && hold.Y > 60);
  assert.ok(claire.Position.Z < hold.Z - 150);
  advance(s, 6.8);
  assert.deepEqual({ ...s.Wraith.Position }, hold, 'still waiting while the salvos come in');
  assert.equal(s.Wraith.Boost, 0);
  command(s);
  // Engines light with the last cut; the run ends at the battle start with the battle's speed.
  let speed = 0;
  while (phaseTag(s.Phase) === 0) {
    const z = s.Wraith.Position.Z;
    step(s, emptyInput, 1 / 120);
    if (phaseTag(s.Phase) === 0) speed = (z - s.Wraith.Position.Z) * 120;
  }
  assert.ok(Math.abs(speed - 45) < 1, `arrives at ${speed.toFixed(1)} m/s`);
  assert.deepEqual({ ...s.Wraith.Velocity }, { X: 0, Y: 0, Z: -45 });
  assert.deepEqual([claire.Position.X - s.Wraith.Position.X, claire.Position.Y - s.Wraith.Position.Y, claire.Position.Z - s.Wraith.Position.Z], [-108, 24, 82]);
});

test('one continuous silent jump reel matches the cues frame by frame', () => {
  const s = battle();
  triggerEmergencyTest(s);
  const bytes = readFileSync(new URL('../../public/assets/intro/prolog-schleier.mp4', import.meta.url));
  const mvhd = bytes.indexOf('mvhd');
  assert.ok(mvhd > 0 && !bytes.includes('soun'));
  const offset = mvhd + (bytes[mvhd + 4] === 1 ? 24 : 16);
  const seconds = Number(offset === mvhd + 24 ? bytes.readBigUInt64BE(offset + 4) : bytes.readUInt32BE(offset + 4)) / bytes.readUInt32BE(offset);
  assert.equal(seconds * 24, 384);
  assert.deepEqual(reel(s), { file: 'schleier', time: 0, show: 0 });
  const marks = new Map([[24, 0], [10, 108], [11, 122], [22, 167], [12, 269], [13, 334]]);
  let prev = -1;
  for (let i = 0; i < 120 * 22 && phaseTag(s.Phase) !== 4; i++) {
    s.AudioCues.length = 0;
    step(s, emptyInput, tick);
    if (phaseTag(s.Phase) === 4) break;
    const { file, time, show } = reel(s);
    assert.equal(file, 'schleier');
    if (!show) { assert.equal(prev, -1); continue; }
    if (prev >= 0) assert.ok(time >= prev && time - prev < 2 * tick);
    prev = time;
    for (const c of s.AudioCues) {
      const tag = cueTag(c);
      if (marks.has(tag)) {
        assert.ok(Math.abs(time * 24 - marks.get(tag)) < 1, 'cue ' + tag + ' frame ' + time * 24);
        marks.delete(tag);
      }
    }
  }
  assert.equal(marks.size, 0);
  assert.ok(Math.abs(prev - seconds) < 0.02);
  assert.equal(s.WraithImploded, true);
});

test('the 3D rescue lets the beacon answer before the winch, grip and confirmation', () => {
  const s = battle();
  triggerEmergencyTest(s);
  advance(s, emergencyJumpDuration + guetselEjectDuration + 0.05);
  const endOfQuestion = 1.5 + lineDuration('prolog_24') + lineDuration('prolog_25') + lineDuration('prolog_26') - 0.4;
  const pulses = [], winch = [], grip = [];
  let voiceAt = 0;
  for (let i = 0; i < 120 * 25 && !voiceAt; i++) {
    s.AudioCues.length = 0;
    step(s, emptyInput, tick);
    assert.equal(reel(s).file, '', 'the beacon stays attached to the same capsule');
    for (const c of s.AudioCues) {
      const events = { 14: pulses, 15: grip, 25: winch }[cueTag(c)];
      if (events) events.push(s.PhaseTime);
    }
    if (s.ActiveRadio?.Cue.Id === 'prolog_27_ader_clamp') voiceAt = s.PhaseTime;
  }
  assert.equal(grip.length, 1);
  assert.equal(winch.length, 1);
  assert.ok(pulses.at(-1) > endOfQuestion && pulses.at(-1) < winch[0]);
  assert.ok(Math.abs(grip[0] - winch[0] - 1.30) < 0.02);
  assert.ok(voiceAt - grip[0] > 0.38);
  assert.ok(Math.abs(s.CapsulePos.Z - s.TugPos.Z - 14.6) < 0.001);
  assert.ok(salvagePickupDuration < 32);
});

test('the clamp replaces one pulse, then the beacon goes silent on Voss’s order', () => {
  const s = battle();
  triggerEmergencyTest(s);
  advance(s, emergencyJumpDuration + guetselEjectDuration + 0.1);
  let command, grip;
  const pulses = [];
  for (let i = 0; i < 120 * 32 && !isDone(s); i++) {
    s.AudioCues.length = 0;
    step(s, emptyInput, tick);
    if (s.ActiveRadio?.Cue.Id === 'prolog_28_voss_dock') command ??= s.PhaseTime;
    for (const cue of s.AudioCues) {
      if (cueTag(cue) === 15) grip = s.PhaseTime;
      if (cueTag(cue) === 14) pulses.push(s.PhaseTime);
    }
  }
  assert.ok(pulses.every(p => Math.abs(p - grip) >= 1.8 - 2 * tick));
  assert.ok(pulses.at(-1) > command && pulses.at(-1) < command + 0.4);
  assert.ok(isDone(s));
});
