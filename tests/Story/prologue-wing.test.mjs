import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3, QuatModule_rotateVec3 as rotate, QuatModule_forward as forward } from '../../build/Engine/Math/Math3D.js';
import { CameraModule_create as createCamera } from '../../build/Engine/Rendering/Camera.js';
import { create, skipOpening, step, emptyInput, flightLog, flagshipStrain,
  BeatTankHit, BeatTugDown, onAir, updateCamera, triggerEmergencyTest, isDone } from '../../build/Story/Prologue/Prologue.js';
import { KestrelWake_validOrigin as validOrigin } from '../../build/Story/KestrelWake.js';

const start = () => { const s = create(); skipOpening(s); return s; };
const inbound = e => e.Alive && e.Role === 7 && !e.BombAway;
const hostileShot = (p, damage) => ({
  Alive: true, Team: 2, Heavy: false, Bomb: false, Position: p, PrevPosition: p,
  Velocity: new Vec3(0, 0, 1), Damage: damage, Life: 1
});
function tick(s, input = emptyInput) {
  // Keep the pilot alive while exercising the normal fleet damage pipeline.
  s.Wraith.Shield = s.Wraith.MaxShield;
  s.Wraith.Hull = s.Wraith.MaxHull;
  step(s, input, 0.05);
  const cues = s.AudioCues.map(c => ({ name: c.cases()[c.tag], at: c.fields[0] }));
  s.AudioCues.length = 0;
  return cues;
}
function until(s, predicate, limit) {
  while (s.Phase.tag === 1 && s.BattleTime < limit && !predicate(s)) tick(s);
  assert.ok(predicate(s), 'condition missing at ' + s.BattleTime.toFixed(2));
}

test('a passive lock cannot give orders, T on a bomber brings Wraith 03 and replaces the fallen Wraith 02', () => {
  const s = start();
  until(s, p => p.Wave === 2, 90);
  const bombers = s.Enemies.filter(inbound);
  assert.equal(bombers.length, 3);
  s.TargetIdx = s.Enemies.indexOf(bombers[0]);
  tick(s);
  assert.equal(s.RaidTarget, -1);
  s.Allies[10].Alive = false;
  tick(s, { ...emptyInput, CycleTarget: true });
  assert.equal(s.RaidTarget, s.TargetIdx);
  assert.ok(inbound(s.Enemies[s.TargetIdx]));
  const joined = s.WingPairs.map((p,i) => p.Joined ? i : -1).filter(i => i >= 0);
  assert.deepEqual(joined, [0,5]);
  const pilots = joined.map(i => s.Allies[6+i]);
  assert.notEqual(s.WingPairs[0].Target, s.WingPairs[5].Target);
  const replies = new Set(), shooters = new Set();
  while (s.RaidTarget >= 0 && s.BattleTime < 115) {
    const origins = pilots.map(p => p.Position);
    tick(s);
    if (s.Messages.length) replies.add(s.Messages[0].Sender);
    if (s.SquadCall) replies.add(s.SquadCall.Cue.Speaker);
    for (const b of s.Bolts) {
      const n = origins.indexOf(b.PrevPosition);
      if (b.Team !== 2 && n >= 0) shooters.add(pilots[n].Callsign);
    }
  }
  for (const p of pilots) {
    assert.ok(replies.has(p.Callsign), p.Callsign + ' acknowledged');
    assert.ok(shooters.has(p.Callsign), p.Callsign + ' fired');
  }
  assert.ok(s.WingPairs.every(p => !p.Joined));
  assert.ok(bombers.some(e => !e.Alive && !e.BombAway));
});

test('a launched bomb survives the carrier and prevents a premature all-clear', () => {
  const s = start();
  until(s, p => p.Bolts.some(b => b.Bomb), 120);
  assert.equal(s.Beats & BeatTankHit, 0);
  for (const e of s.Enemies) if (e.Role === 7) e.Alive = false;
  tick(s);
  assert.equal(s.TugEscaped, false);
  until(s, p => !!(p.Beats & BeatTankHit), 125);
  assert.ok(s.TriggeredRadio.has('prolog_09_iridium_hit'));
  assert.equal(s.Beats & BeatTugDown, 0, 'one bomb is survivable');
  until(s, p => p.TugEscaped, 126);
  assert.ok(s.Allies[2].Hull > 0);
});

test('saving Silex and escorting Kranich changes the survivors, saves the pilot and still loses the battle', () => {
  const s = start();
  until(s, p => p.PursuerIdx >= 0, 60);
  const attacker = s.Enemies[s.PursuerIdx];
  s.Bolts.push({ ...hostileShot(attacker.Position, 200), Team: 0 });
  tick(s);
  assert.ok(s.ClaireCovered);
  assert.ok(s.TriggeredRadio.has('prolog_07b_beryllium_banter'));
  until(s, p => p.Wave === 2, 90);
  tick(s, { ...emptyInput, CycleTarget: true });
  until(s, p => p.TugEscaped, 115);
  assert.equal(s.Beats & BeatTugDown, 0);
  assert.ok(s.Allies[0].Hull > 900, 'spare shield transferred');
  const messages = new Set();
  const entries = s.JumpCount;
  while (s.Phase.tag === 1 && s.BattleTime < 350) {
    tick(s);
    if (s.Messages[0]?.Hostile) messages.add(s.Messages[0].Sender);
  }
  assert.ok(messages.has('TARIFF-04') && messages.has('TILGUNG'));
  assert.ok(s.ClaireSaves > 0);
  assert.ok(s.JumpCount >= entries + 5);
  assert.equal(s.TriggeredRadio.has('prolog_16c_kranich_surrender'), false);
  assert.equal(s.Allies[0].Alive, false);
  assert.ok(s.ClaireRescued && s.Allies[4].Hull > 0);
  assert.ok(s.FinalHitApplied && !s.EarlyDeath);
  assert.match(flightLog(s), /KRANICH GERETTET.*SILEX ENTWISCHT/);
  assert.doesNotMatch(flightLog(s), /VERMISST/);
  assert.ok(validOrigin(flightLog(s)));
});

test('reinforcements arrive at full strength and time alone cannot destroy a healthy flagship', () => {
  const s = start();
  s.ReinforceAt = Infinity;
  s.NextJump = 0;
  const original = s.Enemies.length;
  tick(s);
  assert.equal(s.JumpCount, 1);
  assert.ok(s.Enemies.length > original);
  assert.ok(s.Blasts.some(b => b.Kind === 6));
  until(s, p => p.Wave3Spawned, 150);
  for (const e of s.Enemies) e.Alive = false;
  s.NextJump = s.HunterAt = Infinity;
  s.Bolts.length = 0;
  s.BattleTime = 270;
  const merian = s.Allies[0];
  const hp = merian.Hull;
  tick(s);
  assert.equal(flagshipStrain(s), 0);
  assert.equal(merian.Hull, hp);
  assert.equal(s.EscalationStarted, false);
  merian.Hull = 110;
  tick(s);
  assert.ok(s.EscalationStarted && s.TriggeredRadio.has('prolog_17_osm_breach'));
});

const gap = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
// Screen position of a point in a 16:9 picture, -1..1 on both axes.
function onScreen(camera, p) {
  const q = camera.Rotation, c = camera.Position;
  const l = rotate({ X: -q.X, Y: -q.Y, Z: -q.Z, W: q.W }, new Vec3(p.X - c.X, p.Y - c.Y, p.Z - c.Z));
  const h = -l.Z * Math.tan(camera.Fov / 2);
  return { x: l.X / (h * 16 / 9), y: l.Y / h, ahead: l.Z < 0 };
}
const inPicture = (camera, p) => {
  const { x, y, ahead } = onScreen(camera, p);
  return ahead && Math.abs(x) < 0.95 && Math.abs(y) < 0.9;
};

// StrikeMode
const calm = 0, hunted = 2, locked = 3, burning = 4, veiled = 5;
const stalkers = s => s.Enemies.filter(e => e.Alive && e.Role === 8);
const shoot = (s, e, damage) => s.Bolts.push({ ...hostileShot(e.Position, damage), Team: 0 });

test('stray fire wounds the two Wraiths but never kills them, and nobody is hunted before the write-off order', () => {
  const s = start();
  tick(s);
  for (const ship of s.Allies.slice(10)) {
    s.Bolts.push(hostileShot(ship.Position, ship.Hull + 10));
    tick(s);
    assert.ok(ship.Alive && ship.Hull > 0 && ship.Hull < 0.3 * ship.MaxHull, ship.Callsign);
  }
  while (!s.Marked && s.BattleTime < 140) { tick(s); assert.equal(s.Strike.Mode, calm); }
  assert.ok(s.Marked);
});

test('without help SCHLEIER-0 takes over from both Wraiths before the breach: 02 jumps away, the beams tear 03 apart', () => {
  const s = start(), camera = createCamera(), veils = s.Strike.Veils;
  const falls = {}, heard = [], modes = [], charge = [0, 0];
  let last, mode = calm, chase = 0, chaseSeen = 0;
  while (s.Phase.tag === 1 && !s.EscalationStarted && s.BattleTime < 330) {
    const before = s.Allies.slice(10).map(a => a.Alive);
    const idle = veils.map(v => v.Age < 0);
    const words = s.SquadCall?.Cue.Id;
    const cues = tick(s);
    updateCamera(s, camera, 0.05);
    if (s.Strike.Mode >= hunted) { chase++; if (inPicture(camera, s.Allies[s.Strike.Prey].Position)) chaseSeen++; }
    if (s.Strike.Mode !== mode) modes.push(mode = s.Strike.Mode);
    assert.ok(!cues.some(c => c.name.startsWith('PhaseJump')), 'their protocol makes no sound');
    s.Allies.slice(10).forEach((a, k) => {
      if (idle[k] && veils[k].Age >= 0) {
        // The protocol cuts the radio while the ship still flies.
        falls[a.Callsign] = { at: s.BattleTime, words, beams: veils[k].Beams.length + (s.Strike.Battery >= 0 ? 1 : 0) };
        assert.ok(a.Alive);
        assert.ok(s.Messages.some(m => m.Sender === a.Callsign && m.Text === 'Signal verloren.'));
      }
      if (a.Alive) charge[k] = Math.max(charge[k], veils[k].Charge);
      if (before[k] && !a.Alive) {
        falls[a.Callsign].flown = s.BattleTime - falls[a.Callsign].at;
        const here = p => gap(p, a.Position) < 1;
        assert.ok(s.Blasts.some(x => here(x.Position) && x.Age < 0.1 && (k === 1 || x.Kind === 1)), 'a closing rift or an explosion');
        assert.equal(cues.some(c => c.name === 'EnemyExplode' && here(c.at)), k === 1, 'only Wraith 03 explodes');
      }
    });
    if (onAir(s) && onAir(s).Cue !== last) { last = onAir(s).Cue; heard.push(last.Id); }
    if (s.Strike.Mode === burning || s.Strike.Mode === locked) assert.equal(s.ActiveRadio, undefined, 'nobody talks over the last words');
  }
  assert.ok(s.EscalationStarted);
  assert.deepEqual(veils.map(v => v.Jumped), [true, false]);
  assert.ok(charge[0] > 0.99 && charge[1] < 0.85, 'the field of Wraith 03 never holds: ' + charge);
  assert.ok(falls['WRAITH 02'].flown > 2.9 && falls['WRAITH 03'].flown > 2.4, 'long enough to watch');
  assert.ok(falls['WRAITH 02'].beams === 0 && falls['WRAITH 03'].beams >= 3, 'massive fire on Wraith 03 only');
  assert.equal(s.Strike.Battery, -1, 'the main battery is free again');
  assert.equal(falls['WRAITH 02'].words, 'squad_two_falls');
  assert.equal(falls['WRAITH 03'].words, 'squad_three_beam');
  assert.ok(falls['WRAITH 03'].at > falls['WRAITH 02'].at + 10);
  const order = ['squad_two_hunted', 'squad_two_falls', 'prolog_shadow_loss2', 'squad_three_grief', 'squad_three_beam', 'prolog_shadow_loss3', 'squad_claire_alone'];
  assert.deepEqual(heard.filter(id => order.includes(id)), order);
  assert.deepEqual(modes.filter(m => m !== 1), [hunted, burning, veiled, calm, locked, veiled, calm]);
  assert.ok(chaseSeen / chase > 0.85, `in the picture ${(100 * chaseSeen / chase).toFixed(0)} %`);
  assert.equal(stalkers(s).length, 0, 'the hunters rejoin the fleet');
});

test('T finds the hunters, only the player can shake them off, and a saved Wraith 02 is hunted once more by three', () => {
  const s = start();
  until(s, p => p.Strike.Mode === hunted, 170);
  assert.equal(stalkers(s).length, 2);
  tick(s, { ...emptyInput, CycleTarget: true });
  const first = s.TargetIdx;
  assert.equal(s.Enemies[first].Role, 8);
  tick(s, { ...emptyInput, CycleTarget: true });
  assert.ok(s.TargetIdx !== first && s.Enemies[s.TargetIdx].Role === 8);
  const [one, two] = stalkers(s);
  s.Bolts.push({ ...hostileShot(one.Position, 100), Team: 1 });
  tick(s);
  assert.ok(one.Alive && one.Hull > 0.7 * one.MaxHull, 'fleet fire only scratches them');
  shoot(s, one, 500); tick(s);
  assert.equal(s.Strike.Mode, hunted);
  shoot(s, two, 500); tick(s); tick(s);
  assert.equal(s.Strike.Mode, calm);
  assert.equal(s.Strike.Rescues, 1);
  assert.ok(s.Allies[10].Alive);
  let thanks = false;
  until(s, p => { thanks ||= p.SquadCall?.Cue.Id === 'squad_two_saved'; return !p.Allies[11].Alive; }, 260);
  assert.ok(thanks);
  assert.ok(s.Allies[10].Alive, 'the main battery takes Wraith 03 first');
  until(s, p => p.Strike.Mode === hunted, 300);
  assert.equal(s.Strike.Prey, 10);
  assert.equal(stalkers(s).length, 3);
  assert.equal(s.SquadCall.Cue.Id, 'squad_two_again');
});

test('a destroyed beam turret saves Wraith 03, and whoever outlives the breach falls in the last fire', () => {
  const s = start();
  until(s, p => p.Strike.Mode === hunted, 170);
  for (const e of stalkers(s)) shoot(s, e, 500);
  until(s, p => p.Strike.Mode === locked, 260);
  const tilgung = s.Enemies[s.Strike.Battery];
  assert.equal(tilgung.Kind, 6);
  assert.equal(tilgung.Objective, 'WRAITH 03');
  tilgung.Systems[0].Integrity = 0;
  tick(s);
  assert.ok(s.Allies[11].Alive && s.Strike.Mode === calm);
  while (!s.EscalationStarted && s.BattleTime < 330) { tick(s); for (const e of stalkers(s)) shoot(s, e, 500); }
  const wing = s.Allies.slice(10);
  assert.ok(wing.every(a => a.Alive));
  // Even now a stray shot only wounds them.
  for (const ship of wing) s.Bolts.push(hostileShot(ship.Position, 500));
  tick(s);
  assert.ok(wing.every(a => a.Alive && a.Hull > 0) && s.Strike.Veils.every(v => v.Age < 0));
  until(s, p => p.Strike.Veils.every(v => v.Age >= 0), 360);
  assert.ok(wing.every(a => a.Alive), 'both protocols run at the same time');
  until(s, () => wing.every(a => !a.Alive), 360);
  assert.ok(s.EscalationTime < 20);
  assert.deepEqual(s.Strike.Veils.map(v => v.Jumped), [true, false]);
});

test('the beams find Wraith 03 even when the lead has left the fleet behind', () => {
  const s = start(), veil = s.Strike.Veils[1];
  while (s.Phase.tag === 1 && veil.Age < 0 && s.BattleTime < 330) tick(s, { ...emptyInput, Throttle: 0.7 });
  assert.ok(veil.Age >= 0 && gap(s.Wraith.Position, s.Allies[0].Position) > 2500, 'far away from the Merian');
  assert.ok(veil.Beams.length + (s.Strike.Battery >= 0 ? 1 : 0) >= 3, 'beams on Wraith 03: ' + veil.Beams.length);
});

test('an early death ends the strike on the wing: the own protocol gets the radio and the story reaches its end', () => {
  const closing = reached => {
    const s = start(), lines = [];
    let last;
    until(s, reached, 330);
    triggerEmergencyTest(s);
    for (let t = 0; t < 120 && !isDone(s); t += 0.05) {
      tick(s);
      const cue = onAir(s)?.Cue;
      if (cue && cue !== last) lines.push(cue.Id);
      last = cue;
    }
    assert.ok(isDone(s), 'the salvage waited forever for a silent radio');
    return { s, lines };
  };
  const calmEnd = closing(p => p.BattleTime > 60).lines;
  assert.ok(calmEnd.length >= 9 && calmEnd[0] === 'prolog_20_wraith_schleier', calmEnd.join());
  const burned = closing(p => p.Strike.Mode === burning);
  assert.deepEqual(burned.lines, calmEnd);
  assert.equal(burned.s.Strike.Veils[0].Jumped, true, 'Wraith 02 still gets away');
  assert.deepEqual(closing(p => p.Strike.Mode === locked).lines, calmEnd);
  const torn = closing(p => p.Strike.Veils[1].Age > 1);
  assert.deepEqual(torn.lines, calmEnd);
  assert.ok(!torn.s.Allies[11].Alive && !torn.s.Strike.Veils[1].Jumped);
});

test('the squad flies in the picture of the chase camera, also through a roll and a long turn, and clears the sight', () => {
  const s = start(), camera = createCamera();
  s.ReinforceAt = s.NextJump = Infinity;
  for (const e of s.Enemies) e.Alive = false;
  const ships = [s.Allies[10], s.Allies[11], s.Allies[4]];
  const seen = [0, 0, 0];
  let frames = 0;
  for (let i = 0; i < 24 * 60; i++) {
    const t = i / 60;
    const input = { ...emptyInput, Throttle: 0.7, Roll: t > 6 && t < 7.5 ? 0.8 : 0, Yaw: t > 9 && t < 14 ? 0.5 : 0 };
    step(s, input, 1 / 60);
    s.AudioCues.length = 0;
    updateCamera(s, camera, 1 / 60);
    if (t < 4) continue;
    frames++;
    const aim = forward(s.Wraith.Rotation), w = s.Wraith.Position;
    ships.forEach((ship, k) => {
      if (inPicture(camera, ship.Position)) seen[k]++;
      const d = new Vec3(ship.Position.X - w.X, ship.Position.Y - w.Y, ship.Position.Z - w.Z);
      const depth = d.X * aim.X + d.Y * aim.Y + d.Z * aim.Z;
      if (depth > 0 && (t < 9 || t > 16)) assert.ok(Math.sqrt(gap(d, new Vec3(0,0,0)) ** 2 - depth ** 2) > 20, ship.Callsign + ' blocks the sight');
    });
  }
  seen.forEach((n, k) => assert.ok(n / frames > 0.85, `${ships[k].Callsign} visible ${(100 * n / frames).toFixed(0)} %`));
  assert.ok(gap(camera.Position, s.Wraith.Position) > 40, 'the camera keeps its distance');
});

test('T sends both Wraiths against the marked fighter, an automatic lock does not, and they return afterwards', () => {
  const s = start();
  s.ReinforceAt = s.NextJump = Infinity;
  const prey = s.Enemies[0];
  for (const e of s.Enemies) if (e !== prey) e.Alive = false;
  const hold = () => {
    const w = s.Wraith.Position;
    prey.Position = new Vec3(w.X + 40, w.Y, w.Z - 420);
    prey.Velocity = new Vec3(0, 0, -45);
    prey.Hull = prey.MaxHull;
  };
  s.TargetIdx = 0;
  hold(); tick(s);
  assert.equal(s.SquadTarget, -1, 'a passive lock is no order');
  hold(); tick(s, { ...emptyInput, TargetNearest: true });
  assert.equal(s.SquadTarget, 0);
  const shooters = new Set();
  for (let i = 0; i < 120; i++) {
    const from = [s.Allies[10].Position, s.Allies[11].Position];
    hold(); tick(s);
    for (const b of s.Bolts) if (b.Team === 3) from.forEach((p, k) => { if (gap(p, b.PrevPosition) < 1e-6) shooters.add(k); });
  }
  assert.deepEqual([...shooters].sort(), [0, 1], 'both fire at the same target');
  // One on each side of the line of fire.
  assert.ok(s.Allies[10].Position.X < s.Wraith.Position.X && s.Allies[11].Position.X > s.Wraith.Position.X + 40);
  for (let i = 0; i < 80; i++) { hold(); tick(s); }
  assert.equal(s.SquadTarget, -1, 'the order expires when the player loses interest');
  prey.Alive = false;
  for (let i = 0; i < 80; i++) tick(s);
  for (const ship of s.Allies.slice(10)) assert.ok(gap(ship.Position, s.Wraith.Position) < 115, ship.Callsign + ' is back on station');
});

test('the duel and Claire’s pursuer stay with the player', () => {
  const s = start();
  until(s, p => p.PursuerIdx >= 0, 60);
  s.TargetIdx = s.PursuerIdx;
  s.OfferPursuer = true;
  tick(s, { ...emptyInput, CycleTarget: true });
  assert.equal(s.TargetIdx, s.PursuerIdx);
  assert.notEqual(s.SquadTarget, s.PursuerIdx);
});

test('squad calls speak only in radio gaps, the script waits for the last word, and a busy net turns them into text', () => {
  const s = start();
  s.Enemies[0].Position = new Vec3(0, 78, -350);
  tick(s);
  assert.ok(s.ActiveRadio);
  s.TargetIdx = 1;
  tick(s, { ...emptyInput, TargetNearest: true });
  assert.equal(s.SquadCall, undefined);
  assert.ok(s.Messages.some(m => m.Sender === 'WRAITH 02'), 'text while the story is on the air');
  let overlaps = 0, calls = 0, last;
  while (s.Phase.tag === 1 && s.BattleTime < 330) {
    tick(s, { ...emptyInput, CycleTarget: s.BattleTime % 6 < 0.05, Fire: true });
    if (s.SquadCall && s.ActiveRadio) overlaps++;
    if (s.SquadCall && s.SquadCall.Cue !== last) { calls++; last = s.SquadCall.Cue; }
    if (s.SquadCall) assert.equal(onAir(s), s.SquadCall);
    if (s.EscalationStarted) assert.equal(s.SquadCall, undefined);
  }
  assert.equal(overlaps, 0);
  assert.ok(calls >= 4, `${calls} calls`);
});
