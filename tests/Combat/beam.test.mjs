import test from "node:test";
import assert from "node:assert/strict";
import { createSim, spawn, run, DT, vec } from "../combat-sim.mjs";
import { Vec3, QuatModule_lookRotation as look } from "../../build/Engine/Math/Math3D.js";
import { Beam_power as power, Beam_aether as profile } from "../../build/Game/Combat/Beam.js";
import { BeamCombat_ship as fire, BeamCombat_reflect as reflect } from '../../build/Game/Combat/HeavyWeapons.js';
import { step as physics } from '../../build/Engine/Physics/Physics.js';
import { CapitalFlight_create as cruiser, CapitalFlight_position as center, CapitalFlight_gunOffsets as guns } from "../../build/Game/Flight/CapitalFlight.js";
import { create as Prologue_create, skipOpening as Prologue_skipOpening, step as Prologue_step, emptyInput as Prologue_emptyInput } from "../../build/Story/Prologue/Prologue.js";

const GUNSHIP = 2, BOMBER = 3, COMMANDER = 4;
const close = (a, b) => assert.ok(Math.abs(a - b) < 1e-6, `${a} vs ${b}`);

// Isolate the fixed-step beam from manoeuvres and laser damage.
function rig(distance = 150) {
  const sim = createSim({ aether: true, passive: true });
  const ship = spawn(sim, 0, GUNSHIP, new Vec3(0, 0, -distance));
  const { world } = sim;
  const beam = ship.Beam;
  beam.Trigger = true;
  const tick = seconds => {
    for (let i = 0; i < Math.round(seconds / DT); i++) fire(world, ship, beam, DT);
  };
  return { ship, world, player: world.Player, beam, tick };
}

test("AETHER equips the three heavy roles alongside their lasers, never pirates or fighters", () => {
  for (const role of [0, 1, GUNSHIP, BOMBER, COMMANDER, 5]) {
    const sim = createSim({ aether: true, passive: true });
    const ship = spawn(sim, 0, role, new Vec3(0, 0, -150));
    const armed = [GUNSHIP, BOMBER, COMMANDER].includes(role);
    assert.equal(!!ship.Beam, armed);
    assert.ok(ship.LaserDamage > 0);
    if (armed) {
      run(sim, 2.1);
      assert.ok(ship.Beam.Firing, `role ${role} acquired a target`);
      assert.ok(sim.stats.enemyShots > 0);
    }
  }
  const sim = createSim({ aether: true });
  for (const role of [GUNSHIP, BOMBER, COMMANDER]) {
    sim.options.aether = true;
    spawn(sim, 0, role, new Vec3(0, 0, -150));
    sim.options.aether = false;
    assert.equal(spawn(sim, 0, role, new Vec3(0, 0, -150)).Beam, undefined);
  }
});

test("0.8 s warning, range falloff and time-correct shield break at 26/12 DPS", () => {
  const { tick, player, beam } = rig();
  tick(0.8);
  close(beam.Charge, 0.8);
  assert.equal(beam.Firing, false);
  assert.equal(player.Shield, 100);
  tick(1);
  close(player.Shield, 74);
  close(player.ShieldDelay, player.ShieldRechargeDelay);
  close(beam.Heat, 22);
  tick(3);
  assert.equal(player.Shield, 0);
  close(player.Hull, 100 - 12 * (4 - 100 / 26));
  assert.ok(vec.len(beam.Impact) > 0, "terminates at the hull");
  assert.equal(power(profile, 200), 1);
  close(power(profile, 260), 0.65);
  close(power(profile, 320), 0.3);
  const far = rig(320);
  far.tick(1.8);
  close(far.player.Shield, 100 - 26 * 0.3);
  const beyond = rig(321);
  beyond.tick(2);
  assert.equal(beyond.beam.Charge, 0);
});

test("heat cuts off the last partial tick, cools at 30/s and locks out for 2.5 s", () => {
  const { beam, player, tick } = rig();
  player.Shield = 0;
  tick(0.8 + Math.ceil(100 / 22 / DT) * DT);
  close(beam.Heat, 100);
  close(beam.Lockout, 2.5);
  assert.equal(beam.Firing, false);
  close(player.Hull, 100 - 12 * 100 / 22);
  tick(2.5);
  close(beam.Heat, 25);
  close(beam.Charge, 0);
  tick(0.85);
  assert.equal(beam.Firing, true);
});

test("turning after charge cannot drag the 6° cone along, and a rock cuts the beam", () => {
  const { tick, player, beam, ship } = rig();
  tick(1.1);
  player.Position = new Vec3(15, 0, 0);
  tick(DT);
  assert.equal(beam.Firing, true);
  player.Position = new Vec3(16, 0, 0);
  ship.Rotation = look(new Vec3(16, 0, 150), new Vec3(0, 1, 0));
  tick(DT);
  assert.equal(beam.Firing, false);
  const covered = rig();
  covered.tick(1.2);
  const field = covered.world.Asteroids;
  field.Count = 1;
  field.Data.set([0, 0, -75, 0, 0, 0, 8]);
  const shield = covered.player.Shield;
  covered.tick(1);
  assert.equal(covered.beam.Charge, 0);
  assert.equal(covered.player.Shield, shield);
});

test("the phase reflector interrupts active beams even without incoming bolts", () => {
  const { tick, player, world, beam } = rig();
  tick(1.1);
  assert.equal(reflect(world), 1);
  assert.equal(reflect(world), 0);
  const shield = player.Shield;
  tick(2.5);
  assert.equal(beam.Firing, false);
  assert.equal(player.Shield, shield);
});

test("the customs cruiser only fires on a sortie, from a working battery", () => {
  const { world } = createSim();
  const state = world.Customs = cruiser();
  world.Player.Position = vec.add(vec.add(center, guns[0]), new Vec3(0, 0, 170));
  const advance = () => { for (let i = 0; i < 145; i++) physics(world, DT); };
  advance();
  assert.equal(world.CruiserBeam.Charge, 0);
  state.Role = 1;
  advance();
  assert.equal(world.CruiserBeam.Firing, true);
  assert.ok(world.Player.Shield < 100);
  state.Guns.fill(0);
  physics(world, DT);
  assert.equal(world.CruiserBeam.Firing, false);
});

test("the prologue equips Serval and larger ships and uses the Wraith shield", () => {
  const s = Prologue_create();
  Prologue_skipOpening(s);
  s.BattleTime = 130; // Earliest third wave, even with ten kills.
  s.Kills = 10;
  Prologue_step(s, Prologue_emptyInput, DT);
  const armed = s.Enemies.filter(e => e.BeamMount);
  // Gun line, cruisers and escorts: every hull from the Serval up carries the optic.
  const SERVAL = 3, GEPARD = 4, PANTHER = 5, SMILODON = 6;
  assert.deepEqual([...new Set(armed.map(e => e.Kind))].sort(),
    [SERVAL, GEPARD, PANTHER, SMILODON]);
  const serval = armed.find(e => e.Kind === SERVAL);
  for (const e of s.Enemies) e.FireCooldown = 20;
  serval.Position = vec.add(s.Wraith.Position, new Vec3(0, 0, -150));
  serval.Speed = 0;
  const shield = s.Wraith.Shield;
  for (let i = 0; i < 130; i++) Prologue_step(s, Prologue_emptyInput, DT);
  assert.ok(serval.BeamMount[1].Firing);
  close(s.Wraith.Shield, shield - 5.2);
  close(s.Wraith.Shields[0], 30 - 5.2);
  assert.deepEqual([...s.Wraith.Shields.slice(1)], [30, 30, 30]);
});
