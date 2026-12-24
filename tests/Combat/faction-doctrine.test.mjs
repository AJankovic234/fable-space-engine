import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, stateName, vec, DT } from '../combat-sim.mjs';
import { AI_update as fleet, AI_raid as raid, AI_ambushArmed as ambush } from '../../build/Game/Combat/AI.js';
import { Vec3, QuatModule_lookRotation as look, QuatModule_forward as forward } from '../../build/Engine/Math/Math3D.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { TradeSystem_createCargo as cargo } from '../../build/Game/Economy/TradeSystem.js';
import { AsteroidFieldModule_add as rock } from '../../build/Engine/Physics/AsteroidField.js';
import { SectorFields_debris as debris } from '../../build/Universe/Shared/SectorFields.js';
import { Turret_clearShot as clearShot } from '../../build/Game/Combat/Turret.js';
import { sites } from '../../build/Game/Missions/Marauders.js';
import { lair, muster, quarters, turnFront, unseen, wallOffset } from '../../build/Game/Combat/CombatDoctrine.js';
import { targetPanel } from '../../build/UI/Hud/HudContacts.js';

const DRONE = 0, SCOUT = 1, GUNSHIP = 2, BOMBER = 3, COMMANDER = 4, SPLINTER = 6, MULE = 7, CLAMP = 8, SHELTER = 8;
const point = (z, x = 0) => new Vec3(x, 0, z);
const empty = cargo(12);
const nox = (world, brains, dt) => raid(world, brains, empty, dt);
const alive = world => world.Enemies.filter(e => e.Alive);

function readout(sim, slot) {
  const text = [];
  const ctx = { save() {}, restore() {}, fillRect() {}, fillText(value) { text.push(value); } };
  targetPanel(ctx, { X: 0, Y: 0, W: 250, H: 104 }, sim.world.Enemies[slot], sim.brains[slot], 250, 0, false);
  return text.at(-1);
}

/// Fliegt mit echter Physik. Der Spieler bleibt stehen, wenn der Test ihn nicht bewegt.
function run(sim, doctrine, seconds, each = () => {}) {
  for (let i = 0; i < Math.round(seconds / DT); i++) {
    doctrine(sim.world, sim.brains, DT);
    step(sim.world, DT);
    if (each(sim.world.Time) === true) return true;
  }
  return false;
}

/// Ohne Physik: nur die Uhr läuft, alle bleiben an ihrem Platz.
function hold(sim, doctrine, seconds, each = () => {}) {
  for (let i = 0; i < Math.round(seconds / 0.04); i++) {
    doctrine(sim.world, sim.brains, 0.04);
    sim.world.Time += 0.04;
    if (each() === true) return true;
  }
  return false;
}

const spring = (world, brains, dt) => ambush(world, brains, undefined, dt);
const destroy = ship => { ship.Alive = false; ship.Hull = 0; };

test('an AETHER line stops firing when its flagship dies, then finds a new order', () => {
  const sim = createSim({ aether: true });
  const { world, brains } = sim;
  const lead = spawn(sim, 0, GUNSHIP, point(-240));
  for (const [slot, x] of [[1, -50], [2, 50]]) spawn(sim, slot, DRONE, point(-150, x));
  hold(sim, fleet, 0.2);
  assert.deepEqual([1, 2].map(i => brains[i].Order.Leader), [0, 0]);
  destroy(lead);
  hold(sim, fleet, 0.12);
  assert.equal(readout(sim, 1), 'WARTET AUF BEFEHL');
  assert.ok(!hold(sim, fleet, 2.2, () => [1, 2].some(i => brains[i].WeaponCharge > 0 || brains[i].FiringBurst)));
  assert.ok(hold(sim, fleet, 6, () => brains[1].FiringBurst), 'the pause ends');
});

test('scouts do not wait for orders and a ship that merely leaves costs none', () => {
  const sim = createSim({ aether: true });
  const { brains } = sim;
  const lead = spawn(sim, 0, GUNSHIP, point(-240));
  spawn(sim, 1, SCOUT, point(-150, -50));
  spawn(sim, 2, DRONE, point(-150, 50));
  hold(sim, fleet, 0.2);
  lead.Alive = false;
  hold(sim, fleet, 0.12);
  assert.notEqual(readout(sim, 2), 'WARTET AUF BEFEHL');
  Object.assign(lead, { Alive: true });
  hold(sim, fleet, 0.12);
  destroy(lead);
  hold(sim, fleet, 0.12);
  assert.equal(readout(sim, 2), 'WARTET AUF BEFEHL');
  assert.notEqual(readout(sim, 1), 'WARTET AUF BEFEHL');
});

test('only one AETHER ship holds the beam, and the next takes over when it falls', () => {
  const sim = createSim({ aether: true });
  const { world, brains } = sim;
  spawn(sim, 0, GUNSHIP, point(-230, -45));
  spawn(sim, 1, GUNSHIP, point(-230, 45));
  brains[1].State = brains[0].State;
  hold(sim, fleet, 10);
  assert.deepEqual([0, 1].map(i => stateName(brains[i])), ['Attack', 'Attack']);
  const triggers = () => [0, 1].map(i => world.Enemies[i].Beam.Trigger);
  assert.deepEqual(triggers(), [true, false]);
  destroy(world.Enemies[0]);
  hold(sim, fleet, 0.12);
  assert.equal(world.Enemies[1].Beam.Trigger, true);
});

test('the hunted Nox pirate plays bait only in a pack and while the shield holds', () => {
  const setup = (count, shield) => {
    const sim = createSim();
    spawn(sim, 0, SCOUT, point(-300));
    if (count > 1) spawn(sim, 1, SCOUT, point(210, 60));
    if (!shield) sim.world.Player.Shield = 0;
    return sim;
  };
  const pack = setup(2, true);
  hold(pack, nox, 0.4);
  assert.notEqual(readout(pack, 0), 'KÖDERT DICH', 'a glance is not a hunt');
  assert.ok(hold(pack, nox, 1, () => readout(pack, 0) === 'KÖDERT DICH'));
  assert.notEqual(readout(pack, 1), 'KÖDERT DICH');
  const bait = pack.world.Enemies[0];
  assert.equal(bait.Controls.Fire, false);
  for (const other of [setup(1, true), setup(2, false)])
    assert.ok(!hold(other, nox, 3, () => readout(other, 0) === 'KÖDERT DICH'));
});

test('a Nox pirate seen head-on goes around the sights before it attacks', () => {
  const sim = createSim();
  const { world, brains } = sim;
  spawn(sim, 0, SCOUT, point(-300));
  const flanker = spawn(sim, 1, SCOUT, point(-330, 190));
  let stalked = false, shotAhead = false;
  run(sim, nox, 5, () => {
    if (readout(sim, 1) !== 'UMGEHT DICH') return;
    stalked = true;
    if (brains[1].FiringBurst || flanker.Controls.Fire) shotAhead = true;
  });
  assert.ok(stalked);
  assert.ok(!shotAhead);
});

test('Marauders hold their fire until the last one is in range, then open together', () => {
  const trap = () => {
    const sim = createSim();
    spawn(sim, 0, CLAMP, point(-250, -40));
    spawn(sim, 1, MULE, point(-230, 40));
    spawn(sim, 2, SPLINTER, point(-420));
    return sim;
  };
  const waiting = trap();
  hold(waiting, spring, 2, () => {
    assert.ok(waiting.brains.slice(0, 3).every(b => b.WeaponCharge === 0 && !b.FiringBurst));
  });
  assert.equal(readout(waiting, 0), 'LAUERT');
  waiting.world.Enemies[2].Position = point(-200);
  hold(waiting, spring, 0.12);
  assert.deepEqual(waiting.brains.slice(0, 3).map(stateName), ['Attack', 'Attack', 'Attack']);

  const hit = trap();
  hold(hit, spring, 0.4);
  hit.world.Enemies[1].Hull -= 5;
  hold(hit, spring, 0.12);
  assert.equal(stateName(hit.brains[0]), 'Attack', 'a hit springs the trap');

  const late = trap();
  hold(late, spring, 5.4);
  assert.equal(stateName(late.brains[0]), 'Attack', 'patience ends');
});

test('no ship announces a salvo that its nose cannot deliver', () => {
  const sim = createSim({ aether: true });
  const { world, brains } = sim;
  const ship = spawn(sim, 0, GUNSHIP, point(-240));
  ship.Rotation = look(new Vec3(-1, 0, 0), new Vec3(0, 1, 0));
  const nose = () => forward(ship.Rotation).Z;
  let first = null, charges = 0, fired = 0, wasCharging = false;
  run(sim, fleet, 14, () => {
    world.Player.Shield = world.Player.MaxShield;
    const charging = brains[0].WeaponCharge > 0;
    if (charging && !wasCharging) { charges++; first ??= nose(); }
    if (ship.Controls.Fire && !fired) fired = charges;
    wasCharging = charging;
  });
  assert.ok(first > 0.5, `started to charge while still turned away: ${first}`);
  assert.equal(fired, 1, 'the first announced salvo is fired');
  assert.ok(alive(world).length === 1);
});

const immortal = world => Object.assign(world.Player, { Hull: world.Player.MaxHull, Position: point(0) });

test('a splinter ducks behind a small rock after its run, or behind the tug in open space', () => {
  for (const stony of [false, true]) {
    const sim = createSim();
    const { world, brains } = sim;
    const tug = stony ? spawn(sim, 0, MULE, point(-230, 120)) : spawn(sim, 0, CLAMP, point(-230));
    const splinter = spawn(sim, 1, SPLINTER, point(-210, 70));
    if (stony) rock(world.Asteroids, -20, 0, -180, 0, 0, 0, 16, 0, 1, 0, 0, 0, 1, 1, 1, 0);
    let hidden = 0;
    run(sim, spring, 16, () => {
      immortal(world);
      const post = brains[1].Order.Post;
      if (brains[1].Maneuver !== SHELTER || !post) return;
      if (vec.len(vec.sub(post, stony ? point(-180, -20) : tug.Position)) < 60) hidden += DT;
      assert.equal(splinter.Controls.Fire, false);
    });
    assert.ok(hidden > 0.8, `${stony ? 'rock' : 'tug'}: ${hidden}`);
  }
});

// ---- Raum: jede Fraktion nutzt die dritte Dimension anders ----

const angle = (a, b) => Math.acos(Math.max(-1, Math.min(1, vec.dot(a, b) / (vec.len(a) * vec.len(b)))));
/// Höhe über dem Spieler als Anteil der Entfernung: 1 genau darüber, -1 genau darunter.
const height = (sim, ship) => {
  const to = vec.sub(ship.Position, sim.world.Player.Position);
  return to.Y / vec.len(to);
};

test('an AETHER wall is stacked in height and reinforcements arrive in it', () => {
  const front = new Vec3(0, 0, 1);
  const places = [0, 1, 2, 3, 4, 5].map(rank => wallOffset(front, rank));
  assert.ok(places.filter(p => p.Y > 25).length >= 2 && places.filter(p => p.Y < -25).length >= 2);
  places.forEach((p, i) => {
    assert.ok(Math.abs(p.Z) < 1e-9);
    assert.ok(vec.len(p) > 40);
    for (const q of places.slice(0, i)) assert.ok(vec.len(vec.sub(p, q)) > 40);
  });
  const sim = createSim({ aether: true });
  const { world, brains } = sim;
  const place = role => muster(world, i => brains[i].Role, i => brains[i].Order.Leader, role);
  assert.equal(place(DRONE), undefined, 'no wall without a flagship');
  const lead = spawn(sim, 0, GUNSHIP, point(-380));
  assert.equal(place(SCOUT), undefined);
  const first = place(DRONE);
  spawn(sim, 1, DRONE, first);
  const second = place(DRONE);
  for (const p of [first, second]) assert.ok(vec.len(vec.sub(p, lead.Position)) < 80);
  assert.ok(vec.len(vec.sub(first, second)) > 40);
  lead.Position = point(-200);
  assert.equal(place(DRONE), undefined, 'nobody appears next to a close fight');
});

test('the AETHER flagship keeps command until it falls or the corvette arrives', () => {
  const sim = createSim({ aether: true });
  const { world, brains } = sim;
  const lead = spawn(sim, 0, GUNSHIP, point(-380));
  spawn(sim, 1, DRONE, point(-380, 45));
  hold(sim, fleet, 0.2);
  assert.equal(brains[1].Order.Leader, 0);
  const bomber = spawn(sim, 2, BOMBER, point(-380, 200));
  assert.ok(bomber.MaxHull > lead.MaxHull);
  hold(sim, fleet, 0.2);
  assert.equal(brains[1].Order.Leader, 0, 'a heavier newcomer does not move the wall');
  spawn(sim, 3, COMMANDER, point(-380, -200));
  hold(sim, fleet, 0.2);
  assert.equal(brains[1].Order.Leader, 3);
  world.Enemies[3].Alive = false;
  hold(sim, fleet, 0.2);
  assert.equal(brains[1].Order.Leader, 2, 'the heaviest ship takes over');
});

test('the AETHER wall turns slowly enough to be flanked', () => {
  const ahead = new Vec3(0, 0, 1), aside = new Vec3(1, 0, 0);
  assert.ok(Math.abs(angle(ahead, turnFront(ahead, aside, 0.05)) - 0.05) < 1e-3);
  assert.ok(angle(ahead, turnFront(ahead, new Vec3(0, 0, -1), 0.05)) > 0.04, 'even straight behind');
  const sim = createSim({ aether: true });
  const { world, brains } = sim;
  spawn(sim, 0, GUNSHIP, point(-300));
  spawn(sim, 1, DRONE, point(-300, 45));
  hold(sim, fleet, 0.2);
  const before = brains[0].Order.Front;
  world.Player.Position = new Vec3(300, 0, -300);
  hold(sim, fleet, 2);
  const turned = angle(before, brains[0].Order.Front);
  assert.ok(turned > 0.15 && turned < 0.4, String(turned));
});

test('AETHER gunners hold their fire while a comrade blocks the shot', () => {
  const shots = x => {
    const sim = createSim({ aether: true });
    spawn(sim, 0, GUNSHIP, point(-260));
    spawn(sim, 1, SCOUT, point(-150, x));
    let fired = 0;
    hold(sim, fleet, 6, () => { fired += sim.world.Enemies[0].Controls.Fire; });
    return fired;
  };
  assert.equal(shots(0), 0);
  assert.ok(shots(40) > 0);
});

test('Nox attack from their own directions, always above and below', () => {
  for (const count of [2, 3, 4]) {
    const heights = Array.from(quarters(count), Math.sin);
    assert.ok(Math.max(...heights) > 0.7 && Math.min(...heights) < -0.6, String(count));
  }
  const sim = createSim();
  for (const [slot, x] of [[0, -60], [1, 60], [2, 0]]) spawn(sim, slot, SCOUT, point(-330, x));
  hold(sim, nox, 0.2);
  assert.equal(new Set(sim.brains.slice(0, 3).map(b => b.Order.Quarter)).size, 3);
});

/// Der Überfallpunkt mit Trümmerfeld und den Startplätzen des Spiels.
function pocket(roles, seed) {
  const sim = createSim();
  const { world } = sim, player = world.Player;
  debris(world.Asteroids, 0, player.Position, player.Rotation, seed);
  const places = roles.map((role, i) => {
    const place = lair(world, player, Int32Array.from(roles), i);
    spawn(sim, i, role, place ?? point(-380, i * 60));
    return place;
  });
  return { sim, places };
}

test('Nox fighters lie hidden around the flight path while a heavy ship blocks the way', () => {
  let hidden = 0;
  for (let seed = 1; seed <= 12; seed++) {
    const { sim, places } = pocket([SCOUT, SCOUT, GUNSHIP], seed);
    assert.equal(places[2], undefined);
    for (const place of places.slice(0, 2)) {
      if (!place) continue;
      hidden++;
      assert.ok(!clearShot(sim.world, sim.world.Player.Position, place));
      const range = vec.len(vec.sub(place, sim.world.Player.Position));
      assert.ok(range > 120 && range < 245);
    }
  }
  assert.ok(hidden >= 20, hidden + ' of 24');
  assert.equal(pocket([SCOUT, SCOUT], 3).places[0], undefined, 'someone has to do the talking');
});

test('the pocket stays silent and invisible, then closes for everyone at once', () => {
  let closed = 0;
  for (let seed = 1; seed <= 6; seed++) {
    const { sim, places } = pocket([SCOUT, SCOUT, GUNSHIP], seed);
    if (!places[0] || !places[1]) continue;
    const { world, brains } = sim;
    const out = [0, 0];
    run(sim, nox, 5, time => {
      world.Player.Velocity = new Vec3(0, 0, -45);
      [0, 1].forEach(i => {
        const waiting = brains[i].Order.Duty === 6;
        if (time < 1.4) assert.ok(unseen(brains[i].Order) && brains[i].WeaponCharge === 0 && !brains[i].FiringBurst, 'seed ' + seed + ' ' + time);
        if (!waiting && !out[i]) out[i] = time;
      });
      return out[0] && out[1];
    });
    assert.ok(out[0] && out[1] && Math.abs(out[0] - out[1]) < 0.1, String(out));
    closed++;
  }
  assert.ok(closed >= 4);
});

test('a hiding Marauder waits deep below its bait', () => {
  for (let sector = 0; sector < 11; sector++) for (const site of sites(sector)) {
    const roles = Array.from(site.Roster);
    const bait = roles.includes(CLAMP) ? roles.indexOf(CLAMP) : roles.indexOf(MULE);
    site.Berths.forEach((berth, i) => {
      if (i !== bait) assert.ok(site.Berths[bait].Y - berth.Y > 90, site.Name);
    });
  }
});

test('a Splinter dives before it pulls up and fires from below', () => {
  const sim = createSim();
  const { world, brains } = sim;
  spawn(sim, 0, CLAMP, new Vec3(0, 40, -380));
  const splinter = spawn(sim, 1, SPLINTER, new Vec3(40, -40, -380));
  const shots = [];
  run(sim, spring, 9, () => {
    world.Player.Velocity = new Vec3(0, 0, -20);
    if (splinter.Controls.Fire) { shots.push(height(sim, splinter)); return true; }
  });
  assert.ok(shots.length && shots[0] < -0.3, String(shots));
});
