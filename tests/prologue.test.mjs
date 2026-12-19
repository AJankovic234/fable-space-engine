import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { Vec3, QuatModule_forward as forward, QuatModule_fromAxisAngle as fromAxisAngle, QuatModule_rotateVec3 as rotate } from '../build/Math3D.js';
import { CameraModule_create as createCamera } from '../build/Camera.js';
import { osmium } from '../build/FtaMeshes.js';
import { StealthWingMeshes_wraith as wraith } from '../build/StealthWingMeshes.js';
import {
  Prologue_create as create,
  Prologue_step as step,
  Prologue_updateCamera as updateCamera,
  Prologue_skip as skip,
  Prologue_skipOpening as skipOpening,
  Prologue_triggerEmergencyTest as triggerEmergencyTest,
  Prologue_isDone as isDone,
  Prologue_scriptLines as scriptLines,
  Prologue_beaconActive as beaconActive,
  Prologue_musicMix as musicMix,
  Prologue_jumpSilence as jumpSilence,
  Prologue_EscalationFinalHit as escalationFinalHit,
  Prologue_EmergencyJumpDuration as emergencyJumpDuration,
  Prologue_GuetselEjectDuration as guetselEjectDuration,
  Prologue_SalvagePickupDuration as salvagePickupDuration,
  Prologue_obsidianCapsuleMesh as obsidianCapsuleMesh,
  Prologue_emptyInput as emptyInput,
  Prologue_insideHull as insideHull,
  Prologue_allyHull as allyHull,
  Prologue_flagshipStrain as flagshipStrain,
  Prologue_supportHint as supportHint,
  Prologue_armored as armored,
  Prologue_BeatFlank as beatFlank,
  Prologue_BeatDive as beatDive,
  Prologue_BeatSalvo as beatSalvo,
  Prologue_BeatTankHit as beatTankHit,
  Prologue_BeatTurnAway as beatTurnAway,
  Prologue_BeatTugDown as beatTugDown,
  Prologue_BeatClaireHit as beatClaireHit,
  Prologue_BeatBowCut as beatBowCut,
  Prologue_BeatClaireTrapped as beatClaireTrapped,
} from '../build/Prologue.js';

const advance = (state, seconds, input = emptyInput, dt = 0.05) => {
  const steps = Math.ceil(seconds / dt);
  for (let i = 0; i < steps; i++) step(state, input, Math.min(dt, seconds - i * dt));
};

const phaseTag = (p) => (p?.tag ?? p);

const cueTag = (c) => c?.tag ?? c;

test('prologue initializes in Opening with full FTA fleet and 31 approved dialogue lines', () => {
  const s = create();
  assert.equal(phaseTag(s.Phase), 0); // Opening
  assert.equal(s.Allies.length, 6);
  const callsigns = s.Allies.map(a => a.Callsign);
  assert.ok(callsigns.some(c => c.includes('Osmium')));
  assert.ok(callsigns.some(c => c.includes('Wolfram')));
  assert.ok(callsigns.some(c => c.includes('Iridium')));
  assert.ok(callsigns.some(c => c.includes('Rhodium')));
  assert.ok(callsigns.some(c => c.includes('Beryllium')));
  assert.ok(callsigns.some(c => c.includes('Niob')));
  assert.equal(scriptLines.length, 31);
  assert.equal(scriptLines[0].Id, 'prolog_01_wraith_init');
  assert.equal(scriptLines[30].Id, 'prolog_28_voss_dock');
  assert.equal(s.Wraith.Hull, s.Wraith.MaxHull);
  assert.equal(s.Wraith.Shield, s.Wraith.MaxShield);
});

test('Opening emits stealth BurstPing at ~5.5 s and transitions into Battle at 16 s', () => {
  const s = create();
  advance(s, 6.2);
  assert.ok(s.BurstPingEmitted);
  assert.ok(s.AudioCues.some(c => cueTag(c) === 0)); // BurstPing
  assert.equal(phaseTag(s.Phase), 0);
  advance(s, 10.2);
  assert.equal(phaseTag(s.Phase), 1); // Battle
  assert.ok(s.Enemies.length >= 5);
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
  assert.ok(s.FireFreeAt > 150 && s.Beats & beatBowCut);
  assert.ok(wolfram.Hull <= wolfram.MaxHull * 0.35);
  const heavy = s.Enemies.filter(e => e.Role === capital);
  assert.deepEqual(heavy.map(e => e.Name), ['AETHER Smilodon', 'AETHER Panther', 'AETHER Panther']);
  for (const e of heavy) {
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
  const names = ['Osmium', 'Wolfram', 'Iridium', 'Rhodium', 'Beryllium', 'Niob'];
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

test('every radio call has its moment on the battlefield, in script order', () => {
  const { s, beats, radio, events, wolframMovedAt } = chronicle;
  const starts = id => radio[scriptLines.find(l => l.Id.startsWith(id)).Id];
  const ends = id => starts(id) + scriptLines.find(l => l.Id.startsWith(id)).Duration;
  const near = (a, b, slack = 0.11) => assert.ok(Math.abs(a - b) <= slack, `${a} vs ${b}`);
  // Brenner announces the flank move, then the Wolfram starts it.
  near(beats[beatFlank], starts('prolog_03'));
  near(wolframMovedAt, starts('prolog_03'));
  // Rhodium calls two swarms from above; Niob drops its stores.
  near(beats[beatDive], starts('prolog_06'));
  near(beats[beatSalvo], starts('prolog_08'));
  // The drones reach the tug before anyone reports it.
  assert.ok(beats[beatTankHit] >= events.wave2 + 7 && beats[beatTankHit] <= events.wave2 + 14.1);
  near(starts('prolog_09'), beats[beatTankHit]);
  near(beats[beatTurnAway], starts('prolog_10'));
  // TARIFF-04 reports the tug disabled while it happens.
  assert.ok(beats[beatTugDown] >= ends('prolog_10') - 0.11 && beats[beatTugDown] < ends('prolog_10') + 2.6);
  assert.ok(beats[beatTugDown] < ends('prolog_11'));
  near(events.marked, ends('prolog_12'));
  near(events.hunters, events.marked);
  near(beats[beatClaireHit], starts('prolog_12b'));
  near(events.fireFree, ends('prolog_15'));
  // The Panthers cut the Wolfram, then Niob reports it, then Claire is trapped.
  assert.ok(beats[beatBowCut] > events.fireFree + 1 && beats[beatBowCut] <= events.fireFree + 9.1);
  near(starts('prolog_16_'), beats[beatBowCut]);
  near(beats[beatClaireTrapped], starts('prolog_16b'));
  assert.ok(starts('prolog_16b') >= ends('prolog_16_') - 0.11);
  near(starts('prolog_17'), events.breach);
  assert.ok(events.flagshipLost < starts('prolog_18') && events.claireLost > starts('prolog_18'));
  const order = Object.entries(radio).sort((a, b) => a[1] - b[1]).map(([id]) => id);
  const script = scriptLines.map(l => l.Id).filter(id => id in radio);
  // The coffee line is the one that moves: it follows the pursuer's end.
  const fixed = ids => ids.filter(id => id !== 'prolog_07b_beryllium_banter' && id !== 'prolog_13_wraith_shields');
  assert.deepEqual(fixed(order), fixed(script));
  assert.equal(phaseTag(s.Phase), 2);
  assert.equal(s.EarlyDeath, false);
});

test('the FTA formation stays spread out and no hull is ever flown through', () => {
  const { gaps, pierced } = chronicle;
  assert.equal(pierced, 0);
  assert.ok(gaps['Osmium-Wolfram'] > 200);
  assert.ok(gaps['Osmium-Iridium'] > 250);
  assert.ok(gaps['Wolfram-Iridium'] > 250);
  assert.ok(gaps['Osmium-Rhodium'] > 70);
  assert.ok(gaps['Wolfram-Rhodium'] > 100 && gaps['Iridium-Rhodium'] > 100);
  assert.ok(gaps['Osmium-Niob'] > 150 && gaps['Wolfram-Niob'] > 100 && gaps['Iridium-Niob'] > 100);
  assert.ok(gaps['Rhodium-Beryllium'] > 39 && gaps['Rhodium-Niob'] > 39 && gaps['Beryllium-Niob'] > 29);
});

test('the tug holds until TARIFF-04 writes it off, and the flagship breaks on schedule without relief', () => {
  const { s, events, tugFloor, flagshipBeforeBreach } = chronicle;
  const tug = s.Allies[2];
  assert.ok(tugFloor >= 0.3 - 1e-9);
  assert.ok(Math.abs(tug.Hull - tug.MaxHull * 0.12) < 1e-9 && tug.Alive);
  assert.ok(Math.abs(events.breach - 225) < 0.06);
  assert.ok(flagshipBeforeBreach < 215 && flagshipBeforeBreach >= 205);
  assert.ok(Math.abs(s.BattleTime - escalationFinalHit) < 0.06);
});

test('each heavy ship the pilot destroys buys the flagship time, twenty seconds at most', () => {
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
    assert.ok(Math.abs(s.BattleTime - s.EscalationAt - (escalationFinalHit - 225)) < 0.06);
    return s.EscalationAt;
  };
  // A Serval buys 3 s, a Gepard 5 s; four and two of them would make 22 s.
  assert.equal(breach(1), 228);
  assert.equal(breach(2), 233);
  assert.equal(breach(6), 245);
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
  const s = fight(battle(), 120, brake);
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
  const guard = s.Allies.find(a => a.Callsign.includes('Rhodium'));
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
  const flagship = s.Allies.find(a => a.Callsign === 'FTA Osmium');
  const heights = ({ Vertices: v }) => v.filter((_, i) => i % 10 === 1);
  const dome = flagship.Position.Y + Math.max(...heights(osmium()));
  const underside = Math.min(...heights(wraith()));
  advance(s, 1.4, { ...emptyInput, Boost: true }, tick);
  assert.ok(s.Wraith.Position.Z < flagship.Position.Z);
  assert.ok(s.Wraith.Position.Y + underside > dome);
});

test('Claire trails to port, flies through a turn with inertia and rejoins after a boost', () => {
  const s = battle(), w = s.Wraith, c = s.Allies[4];
  assert.ok(c.Position.X < w.Position.X - 80 && c.Position.Z > w.Position.Z + 65);
  const before = c.Position;
  for (let i=0; i<720; i++) {
    const last = c.Position, velocity = s.ClaireVelocity;
    step(s, {...emptyInput, Throttle:0.65, Yaw:i<72 ? 0.66 : 0, Roll:i<95 ? 0.75 : 0, Boost:i>=90 && i<228}, tick);
    assert.ok(dist(last,c.Position) <= tick*245.01);
    assert.ok(dist(velocity,s.ClaireVelocity) <= tick*195.01);
    assert.ok(dist(c.Position,w.Position) >= 32);
  }
  const q = w.Rotation, p = c.Position, a = w.Position;
  const local = rotate({X:-q.X,Y:-q.Y,Z:-q.Z,W:q.W}, new Vec3(p.X-a.X,p.Y-a.Y,p.Z-a.Z));
  assert.ok(dist(before,c.Position) > 400);
  assert.ok(local.Z > 60 && dist(p,a) < 225, 'back on the player’s aft quarter');
});

test('a forward dash draws a counterattack and Claire breaks formation to cover it', () => {
  const s = battle();
  let intercept = false, cover = false, rejoined = false;
  fight(s, 47, {...emptyInput, Throttle:0.7}, () => {
    intercept ||= s.Flights.some(f => f.OnWraith && f.Leg === 0 && !f.Held && dist(f.Position,s.Wraith.Position) < 700);
    cover ||= s.CoverTarget >= 0;
    rejoined ||= cover && s.CoverTarget < 0 && dist(s.Allies[4].Position,s.Wraith.Position) < 230;
  });
  assert.ok(intercept && cover && rejoined);
});

test('Wraith turns tightly, tracks with the chase camera and settles on release', () => {
  const s = battle();
  const w = s.Wraith;
  const camera = createCamera();
  const stiffness = [camera.RotationStiffness, camera.PositionStiffness];
  updateCamera(s, camera, tick);
  for (let i = 0; i < 60; i++) {
    step(s, { ...emptyInput, Yaw: 1, Throttle: 1 }, tick);
    updateCamera(s, camera, tick);
  }
  const heading = q => Math.atan2(-forward(q).X, -forward(q).Z);
  const turn = heading(w.Rotation);
  assert.ok(turn > 1.15 && turn < 1.3);
  assert.ok(Math.abs(heading(camera.Rotation) - turn) < 0.13);
  assert.deepEqual([camera.RotationStiffness, camera.PositionStiffness], stiffness);
  advance(s, 0.12, emptyInput, tick);
  assert.ok(Math.abs(w.YawRate) < 0.07);
  assert.ok(heading(w.Rotation) - turn < 0.08);
});

test('Wraith boost launches from idle, locks on depletion and yields immediately to the brake', () => {
  const s = battle();
  const w = s.Wraith;
  w.Velocity = new Vec3(0, 0, 0);
  const boost = { ...emptyInput, Boost: true };
  advance(s, 0.3, boost, tick);
  assert.ok(-w.Velocity.Z > 230);
  advance(s, 0.2, { ...boost, Brake: true, ThrottleDelta: 1 }, tick);
  assert.equal(w.Boost, 0);
  assert.equal(w.Throttle, 0);
  assert.ok(Math.abs(w.Velocity.Z) < 3.1);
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

test('Timed scripted escalation triggers prolog_17..19 and forces EmergencyJump', () => {
  const s = create();
  skipOpening(s);
  // Keep Wraith topped up to survive past escalation
  const totalSteps = Math.ceil((escalationFinalHit + 2.0) / 0.1);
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
  assert.ok(s.TriggeredRadio.has('prolog_22_wraith_seal'));

  advance(s, guetselEjectDuration + 0.2);
  assert.equal(phaseTag(s.Phase), 4); // SalvagePickup
  assert.ok(s.EjectEmitted);
  assert.ok(s.ImplodeEmitted);
  assert.ok(s.WraithImploded);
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

test('all radio slots cover their voice clip including a short gap to the next voice', () => {
  for (const { Id, Duration } of scriptLines) {
    const seconds = mp3Seconds(readFileSync(new URL('../public/assets/sfx/' + Id + '.mp3', import.meta.url)));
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

test('the wing rescue follows the introduction even with rapid kills, then Claire drifts and finishes her warning', () => {
  const s = battle();
  const claire = s.Allies.find(a => a.Callsign.includes('Beryllium'));
  const flagship = s.Allies.find(a => a.Callsign.includes('Osmium'));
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
    if (s.BattleTime < 55) {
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
  assert.deepEqual(heard, scriptLines.filter(l => l.Id.includes('beryllium')).map(l => l.Id));
  assert.ok(sawTarget && s.ClaireCovered && sawDrift);
  assert.ok(warning >= 5.8 && !claire.Alive);
  assert.ok(!s.EarlyDeath && s.FinalHitApplied);
});

test('Claire (Beryllium-2) plays her full 5-line tragic arc and is destroyed at prolog_18_beryllium_lost', () => {
  const s = create();
  skipOpening(s);
  const claire = s.Allies.find(a => a.Callsign.includes('Beryllium-2'));
  assert.ok(claire && claire.Alive);
  const totalSteps = Math.ceil((escalationFinalHit + 2.0) / 0.1);
  for (let i = 0; i < totalSteps && phaseTag(s.Phase) === 1; i++) {
    s.Wraith.Shield = s.Wraith.MaxShield;
    s.Wraith.Hull = s.Wraith.MaxHull;
    step(s, emptyInput, 0.1);
  }
  assert.ok(s.TriggeredRadio.has('prolog_07_beryllium_wing'));
  assert.ok(s.TriggeredRadio.has('prolog_07b_beryllium_banter'));
  assert.ok(s.TriggeredRadio.has('prolog_12b_beryllium_hit'));
  assert.ok(s.TriggeredRadio.has('prolog_16b_beryllium_trapped'));
  assert.ok(s.TriggeredRadio.has('prolog_18_beryllium_lost'));
  assert.equal(claire.Alive, false);
  assert.equal(claire.Hull, 0);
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
