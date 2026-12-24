import test from 'node:test';
import assert from 'node:assert/strict';
import { hitShip } from '../../build/Game/Combat/Damage.js';
import { driftSpeed } from '../../build/Ships/Equipment/VrakSystems.js';
import {
  canShake, capture, createHunt, createLoadout, leave, remaining, rescuing, result, setPersonality, start, step,
} from '../../build/Game/Training/Duel.js';
import { adrift, label, resin } from '../../build/Game/Training/DuelHunter.js';
import { debrief } from '../../build/UI/DuelUi.js';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';

// Rümpfe wie in der Auswahl: -1 Wraith, 1 Lastkahn, 2 Sperber, 8 Mhor-Ghalath, 11 Vrak-Ghulath.
const WRAITH = -1, BARGE = 1, SPERBER = 2, MHOR = 8, VRAK = 11;
const FLYING = 2, DEBRIEF = 4, ADRIFT = 1, WORN = 3, ROLL_LEFT = 3, dt = 1 / 120;
const phase = s => s.Phase.tag ?? s.Phase;
const pods = (ship, stage) => ship.Vrak.Pod.filter(p => p.Stage === stage);

function keys() {
  return { HeldCodes: new Set(), ShieldOrders: [], Down: new Uint8Array(50), Pressed: new Uint8Array(50), StickX: 0, StickY: 0, WheelThrottle: 0, HoldStick: false };
}

/// Fliegt die Runde bis `until` und zählt die Ereignisse. `act` steuert vor jedem Schritt.
function fly(s, seconds, { act = () => {}, until = () => false } = {}) {
  const k = keys(), seen = {};
  if (phase(s) === 0) start(s);
  for (let n = 0; n < seconds * 120 && phase(s) !== DEBRIEF && !until(s, seen); n++) {
    k.Down.fill(0);
    act(s, k);
    capture(s, k);
    step(s, k, 1, dt);
    for (const e of s.World.Events) {
      const name = e.cases()[e.tag];
      seen[name] = (seen[name] ?? 0) + 1;
    }
  }
  return seen;
}

/// Hält die Beute mürbe, damit sie bald springt.
const soften = s => {
  s.World.Player.Shield = 0;
  s.World.Player.Hull = Math.min(s.World.Player.Hull, 0.3 * s.World.Player.MaxHull);
};
const kill = (s, slot) => {
  const e = s.World.Enemies[slot];
  e.Shield = 0;
  e.Hull = 0.01;
  e.Vrak?.Pod.forEach(p => { p.Strength = 0.01; });
  hitShip(s.World, e, 500, s.World.Player.Position);
};

test('a hunt pits one Vrak-Ghulath with three captives against you, a scout joins for two', () => {
  const solo = createHunt(WRAITH, 0, 0, 1, true, false, false);
  assert.equal(solo.World.Enemies.length, 1);
  const bug = solo.World.Enemies[0];
  assert.ok(bug.Vrak);
  assert.equal(pods(bug, WORN).length, 3);
  assert.ok(pods(bug, WORN).every(p => p.Strength === resin));
  assert.equal(solo.Report.Captives, 3);
  assert.equal(label(bug), 'Wanze');
  const pair = createHunt(SPERBER, 0, 0, 1, true, true, false);
  assert.deepEqual(pair.World.Enemies.map(label), ['Wanze', 'Späher']);
  assert.equal(pair.Report.Captives, 3);
  const frigate = createHunt(MHOR, 0, 0, 1, true, false, false);
  assert.deepEqual(frigate.World.Enemies.map(e => pods(e, WORN).length), [2, 2]);
  assert.equal(frigate.Report.Captives, 4);
});

test('the scout rounds stay as they were, without a bug and without captives', () => {
  for (const paired of [false, true]) {
    const s = createLoadout(WRAITH, 0, 0, 1, true, paired, 0, false);
    assert.ok(s.World.Enemies.every(e => !e.Vrak && e.MaxHull === 100 && e.MaxShield === 50));
    assert.equal(s.Hunters.length, 0);
    assert.equal(s.Report.Captives, 0);
    assert.doesNotMatch(debrief(s, 10), /Kapseln/);
  }
});

test('scout personalities do not change the bug', () => {
  const s = createHunt(WRAITH, 0, 0, 1, true, false, false);
  const before = s.Brains[0].Personality.Kind;
  setPersonality(s, 2);
  assert.equal(s.Brains[0].Personality.Kind, before);
});

test('she spits, leaps at soft prey and drags the pod out, the ship stays behind empty', () => {
  const s = createHunt(SPERBER, 0, 0, 1, true, false, false);
  const before = s.Weapons.Launchers[0].ReadyAt;
  const opening = fly(s, 25, { act: s => { s.World.Player.Hull = s.World.Player.MaxHull; }, until: (_, seen) => seen.LaserFired >= 3 });
  assert.ok(opening.LaserFired >= 3, 'sie speit');
  assert.ok(s.World.Player.Alive);
  const seen = fly(s, 90, { act: soften });
  assert.ok(s.Weapons.Launchers.every(l => l.ReadyAt === before), 'sie trägt keine Raketen');
  assert.equal(seen.PodTaken, 1);
  assert.equal(phase(s), DEBRIEF);
  assert.ok(s.World.Player.Juice.Hollow);
  assert.ok(!s.World.Player.Alive);
  assert.ok(result(s) < 0);
  assert.equal(s.Report.Captives, 4);
  assert.match(debrief(s, 10), /Kapseln {2}0 von 4 gerettet\nDeine Kapsel klebt auf ihrem Rücken\./);
});

test('rolling as soon as she leaps shakes her off', () => {
  assert.ok(canShake(createHunt(SPERBER, 0, 0, 1, true, false, false).World.Player));
  assert.ok(!canShake(createHunt(BARGE, 0, 0, 1, true, false, false).World.Player));
  const s = createHunt(SPERBER, 0, 0, 1, true, false, false);
  let warned = 0;
  const seen = fly(s, 90, {
    act: (s, k) => {
      soften(s);
      warned = s.World.Player.Juice.Stalked > 0 ? warned + dt : 0;
      if (warned > 0.35) k.Down[ROLL_LEFT] = 1;
    },
    until: (_, seen) => seen.ShakenOff > 0 || seen.PodTaken > 0,
  });
  assert.equal(seen.ShakenOff, 1);
  assert.equal(seen.PodTaken, undefined);
  assert.ok(s.World.Player.Alive);
});

test('shot down she lets go of the pods, the round waits while you pick them up', () => {
  const s = createHunt(WRAITH, 0, 0, 1, true, false, false);
  fly(s, 8);
  kill(s, 0);
  assert.equal(remaining(s), 0);
  fly(s, 3);
  assert.equal(phase(s), FLYING);
  assert.ok(rescuing(s));
  const free = adrift(s.World);
  assert.equal(free.length, 3);
  assert.ok(free.every(p => p.Stage === ADRIFT));
  const seen = fly(s, 40, {
    act: s => {
      const pod = adrift(s.World)[0], p = s.World.Player;
      if (pod) p.Position = new Vec3(pod.Position.X + 20, pod.Position.Y, pod.Position.Z);
    },
  });
  assert.equal(seen.PodRescued, 3);
  assert.equal(phase(s), DEBRIEF);
  assert.ok(s.FinishTime < s.World.Time, 'die Bergung zählt nicht zur Kampfzeit');
  assert.ok(result(s) > 0);
  assert.match(debrief(s, 10), /Kapseln {2}3 von 3 gerettet$/);
});

test('freed pods brake until they only drift', () => {
  const s = createHunt(WRAITH, 0, 0, 1, true, false, false);
  fly(s, 8);
  kill(s, 0);
  fly(s, 0.1);
  const speed = p => Math.hypot(p.Velocity.X, p.Velocity.Y, p.Velocity.Z);
  adrift(s.World).forEach(p => { p.Velocity = new Vec3(0, 0, -100); });
  s.World.Player.Position = new Vec3(0, 20000, 0);
  fly(s, 5);
  const free = adrift(s.World);
  assert.equal(free.length, 3);
  assert.ok(free.every(p => Math.abs(speed(p) - driftSpeed) < 0.01));
});

test('you may leave before everybody is on board', () => {
  const s = createHunt(WRAITH, 0, 0, 1, true, false, false);
  leave(s);
  assert.equal(phase(s), 0);
  fly(s, 8);
  leave(s);
  assert.equal(phase(s), FLYING, 'mitten im Kampf geht das nicht');
  kill(s, 0);
  fly(s, 1);
  leave(s);
  assert.equal(phase(s), DEBRIEF);
  assert.match(debrief(s, 10), /Kapseln {2}0 von 3 gerettet$/);
});

test('Falke 2 fetches your pod once both foes are gone', () => {
  const s = createHunt(SPERBER, 0, 0, 1, true, true, false);
  const guard = s => { s.World.Wingman.Hull = s.World.Wingman.MaxHull; };
  const taken = fly(s, 90, { act: s => { soften(s); guard(s); }, until: s => s.World.Player.Juice.Hollow });
  assert.equal(taken.PodTaken, 1);
  fly(s, 2, { act: guard });
  assert.equal(phase(s), FLYING);
  kill(s, 0);
  kill(s, 1);
  fly(s, 60, { act: guard });
  assert.equal(phase(s), DEBRIEF);
  assert.equal(adrift(s.World).length, 0);
  assert.ok(result(s) > 0);
  assert.match(debrief(s, 10), /Falke 2 hat deine Kapsel geborgen\.$/);
});

test('she pulls up before she rams a pilot she wants alive', () => {
  for (const skill of [0, 1, 2]) {
    const s = createHunt(WRAITH, 0, 0, skill, true, false, false);
    const seen = fly(s, 60, { act: s => { s.World.Player.Hull = s.World.Player.MaxHull; s.World.Player.Shield = s.World.Player.MaxShield; } });
    assert.equal(seen.CollisionImpact ?? 0, 0, `Stufe ${skill}`);
    assert.ok(seen.LaserFired > 0);
  }
});

test('your own Vrak-Ghulath can meet a hostile one', () => {
  const s = createHunt(VRAK, 0, 0, 1, true, false, false);
  assert.ok(s.World.Player.Vrak && s.World.Enemies[0].Vrak);
  assert.equal(pods(s.World.Player, WORN).length, 0);
  fly(s, 20);
  assert.ok(phase(s) === FLYING || phase(s) === DEBRIEF);
});
