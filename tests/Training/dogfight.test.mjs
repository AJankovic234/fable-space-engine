// Kurvenkampf der wendigen Jäger: Können der Piloten, Ausbruch aus der Schusslinie,
// Schussfenster, Verfolgung im Heck und Hilfe für einen gejagten Kameraden.
// Deterministisch wie tests/Combat/combat.test.mjs: jede Simulation beginnt mit einer frischen Welt.
import test from "node:test";
import assert from "node:assert/strict";
import { createSim, spawn, run, stateName, vec, DT } from "../combat-sim.mjs";
import { EnemyProfiles_profile as profile } from "../../build/Game/Combat/EnemyProfiles.js";
import {
  AI_createBrain as createBrain, AI_resync as resync, AI_nimble as nimble,
  AI_reactionTime as reactionTime, AI_jinkTime as jinkTime, AI_jinkWindow as jinkWindow, AI_tailPatience as tailPatience,
} from "../../build/Game/Combat/AI.js";
import { Vec3, QuatModule_forward as forward } from "../../build/Engine/Math/Math3D.js";

const DRONE = 0, SCOUT = 1, GUNSHIP = 2, BOMBER = 3, COMMANDER = 4, BLOCKER = 5;
const JINK = 5, TAIL = 6; // AiManeuver
const ACE = 4, REGULAR = 0; // Slots mit Können 0,97 und 0,5

/// Kosinus des Winkels zwischen der Nase des Spielers und der Richtung zum Gegner.
const bearing = (sim, i) => {
  const p = sim.world.Player;
  const to = vec.sub(sim.world.Enemies[i].Position, p.Position);
  return vec.dot(forward(p.Rotation), to) / vec.len(to);
};
const range = (sim, i) => vec.len(vec.sub(sim.world.Enemies[i].Position, sim.world.Player.Position));

/// Ein Gegner genau vor der Nase eines stehenden Piloten. `firing` hält dessen Waffen warm,
/// als hätte er gerade geschossen.
function inSights(slot, role, firing, seconds, watch = () => {}) {
  const sim = createSim({ passive: true });
  spawn(sim, slot, role, new Vec3(0, 0, -230));
  let first = null;
  sim.hook = (s) => {
    if (firing) s.world.Player.FireCooldown = 0.2;
    if (first === null && s.brains[slot].Jink > 0) first = s.time;
    watch(s);
  };
  run(sim, seconds);
  return { sim, first };
}

test("every squadron mixes rookies, regulars and aces, and skill sets the reflexes", () => {
  const brains = Array.from({ length: 16 }, (_, i) => createBrain(i));
  const skills = brains.map(b => b.Skill);
  assert.equal(skills[REGULAR], 0.5);
  assert.ok(skills.every(s => s >= 0 && s < 1));
  assert.ok(skills.filter(s => s >= 0.8).length >= 3, "aces");
  assert.ok(skills.filter(s => s < 0.3).length >= 3, "rookies");
  const mean = skills.reduce((a, b) => a + b, 0) / skills.length;
  assert.ok(Math.abs(mean - 0.5) < 0.06, `the average pilot stays average: ${mean.toFixed(2)}`);
  const rookie = brains[skills.indexOf(Math.min(...skills))], ace = brains[ACE];
  assert.ok(ace.Skill > 0.95);
  assert.ok(reactionTime(ace) < 0.25 && reactionTime(rookie) > 0.5);
  assert.ok(jinkWindow(ace) < jinkWindow(rookie), "an ace leaves the shorter firing window");
  assert.ok(tailPatience(ace) > tailPatience(rookie) + 3, "and stays longer on a tail");
  assert.deepEqual([DRONE, SCOUT, GUNSHIP, BOMBER, COMMANDER, BLOCKER].map(nimble), [false, true, false, false, false, true]);
});

test("a regular pilot breaks only under fire, an ace as soon as it is aimed at", () => {
  // Nur anvisiert: der Durchschnittspilot fliegt weiter, das Ass bricht nach einer Fünftelsekunde aus.
  assert.equal(inSights(REGULAR, SCOUT, false, 1.2).first, null);
  const ace = inSights(ACE, SCOUT, false, 1.2);
  assert.ok(ace.first !== null && ace.first < 0.4, `ace breaks after ${ace.first} s`);
  // Unter Feuer reagiert auch er, nach seiner Reaktionszeit.
  const regular = inSights(REGULAR, SCOUT, true, 1.5);
  const brain = regular.sim.brains[REGULAR];
  assert.ok(regular.first !== null && regular.first >= reactionTime(brain) - 0.05 && regular.first < reactionTime(brain) + 0.2, `regular breaks after ${regular.first} s`);
});

test("the break leaves the line of fire, without firing, and is shown on the target display", () => {
  let offLine = 0, fired = 0, shown = 0, jinking = 0;
  const { sim } = inSights(REGULAR, SCOUT, true, 2.2, (s) => {
    const b = s.brains[REGULAR], e = s.world.Enemies[REGULAR];
    if (b.Jink <= 0) return;
    jinking++;
    if (e.Controls.Fire) fired++;
    if (b.Maneuver === JINK) shown++;
    offLine = Math.max(offLine, Math.hypot(e.Position.X, e.Position.Y));
  });
  const brain = sim.brains[REGULAR];
  assert.ok(Math.abs(jinking * DT - jinkTime(brain)) < 0.08, `break lasts ${(jinking * DT).toFixed(2)} s`);
  assert.equal(fired, 0);
  assert.ok(shown > jinking * 0.9);
  // Der Pilot steht auf der Z-Achse und schaut nach -Z: Abstand von dieser Achse.
  assert.ok(offLine > 6, `${offLine.toFixed(1)} m beside the line of fire`);
  assert.ok(bearing(sim, REGULAR) < 0.9925, "out of the sights afterwards");
});

test("after a break the pilot flies on for a few seconds without reacting: the firing window", () => {
  // Ein Durchschnittspilot jagt den Späher und schießt, wann immer er aufliegt.
  const sim = createSim({});
  spawn(sim, 0, SCOUT, new Vec3(30, 10, -380));
  const brain = sim.brains[0], enemy = sim.world.Enemies[0];
  const starts = [];
  let was = false;
  sim.hook = (s) => {
    const now = brain.Jink > 0;
    if (now && !was) starts.push(s.time);
    was = now;
  };
  run(sim, 40, () => !enemy.Alive);
  assert.ok(!enemy.Alive, "the scout can still be shot down");
  assert.ok(starts.length >= 2, `breaks: ${starts.length}`);
  for (let i = 1; i < starts.length; i++) {
    assert.ok(starts[i] - starts[i - 1] >= jinkTime(brain) + jinkWindow(brain) - 0.05, `window before break ${i + 1}`);
  }
});

test("heavy ships hold their line under fire, and a blocker finishes an announced fan first", () => {
  for (const role of [DRONE, GUNSHIP, BOMBER, COMMANDER]) {
    assert.equal(inSights(REGULAR, role, true, 4).first, null, profile(role).Name);
  }
  let bound = false, charge = 0, burst = false, was = false, breaks = 0;
  inSights(REGULAR, BLOCKER, true, 25, (s) => {
    const b = s.brains[REGULAR];
    const now = b.Jink > 0;
    if (now && !was) { breaks++; if (burst || charge > 0) bound = true; }
    was = now; charge = b.WeaponCharge; burst = b.FiringBurst;
  });
  assert.ok(breaks >= 1, "the blocker does break");
  assert.equal(bound, false, "never out of a charged or running fan");
});

test("a scout stays on the tail of a pilot who flies straight, matches his speed and keeps firing", () => {
  const sim = createSim({ passive: true });
  const player = sim.world.Player;
  spawn(sim, 0, SCOUT, new Vec3(60, 20, -380));
  const brain = sim.brains[0], enemy = sim.world.Enemies[0];
  const p = profile(SCOUT);
  let run_ = 0, longest = 0, shown = 0, misplaced = 0, gap = 0, samples = 0;
  sim.hook = (s) => {
    player.Controls.Throttle = 0.6;
    if (stateName(brain) === "Attack") { run_ += DT; longest = Math.max(longest, run_); } else run_ = 0;
    if (brain.Maneuver === TAIL) {
      shown++;
      // Die Anzeige stimmt: er sitzt wirklich hinter dem Piloten, in Schussweite.
      if (bearing(s, 0) > -0.3 || range(s, 0) > p.AttackRange + 5) misplaced++;
      gap += range(s, 0); samples++;
    }
  };
  run(sim, 60);
  // Ohne Heckverfolgung endet jeder Angriff nach höchstens 4,6 s.
  assert.ok(longest > 6, `longest attack ${longest.toFixed(1)} s`);
  assert.ok(longest < 4.6 + tailPatience(brain) + 0.2, "but he does let go");
  assert.ok(shown * DT > 15, `on the tail for ${(shown * DT).toFixed(0)} s`);
  assert.equal(misplaced, 0);
  assert.ok(gap / samples > p.BreakDistance + 20 && gap / samples < p.AttackRange, `holds ${(gap / samples).toFixed(0)} m`);
  assert.ok(sim.stats.damageTaken >= 40 && player.Alive, `a real threat, not a kill: ${sim.stats.damageTaken}`);
});

test("wingmen cut straight to the pilot's tail while he hunts their comrade", () => {
  const boosted = (harried) => {
    const sim = createSim({ passive: true });
    spawn(sim, 0, SCOUT, new Vec3(0, 0, -260));
    spawn(sim, 1, SCOUT, new Vec3(380, 30, -200));
    let count = 0;
    sim.hook = (s) => {
      // Der Kamerad bricht gerade aus (oder eben nicht).
      s.brains[0].Jink = harried ? 0.5 : 0;
      s.brains[0].Sighted = -9;
      if (stateName(s.brains[1]) === "Chase" && s.world.Enemies[1].Controls.Boost) count++;
    };
    run(sim, 6);
    return count * DT;
  };
  const calm = boosted(false), helping = boosted(true);
  assert.ok(helping > calm + 1.5, `sprint ${helping.toFixed(1)} s instead of ${calm.toFixed(1)} s`);
});

test("turning-fight fields are not saved and start clean after loading", () => {
  const brains = Array.from({ length: 4 }, (_, i) => createBrain(i));
  const sim = createSim({ passive: true });
  for (const b of brains) Object.assign(b, { Jink: 0.7, Sighted: 0.4, Maneuver: TAIL });
  resync(sim.world, brains);
  for (const b of brains) {
    assert.equal(b.Jink, 0);
    assert.equal(b.Sighted, 0);
    assert.equal(b.Maneuver, 0);
  }
});
