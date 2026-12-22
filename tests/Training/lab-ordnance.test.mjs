import test from 'node:test';
import assert from 'node:assert/strict';
import { create, step, dt, duration } from '../../build/Game/Training/CombatLab.js';
import { maxTicks, reasons, result, statFields, summarize, timeoutReason } from '../../src/UI/lab-run.js';

const side = (o = {}) => ({ Hull: 0, Kit: 0, Skill: 1, Count: 1, Style: 0, Missile: 0, Flares: false, ...o });
const match = (Seed, Blue = side(), Red = side(), Belt = false) => create({ Blue, Red, Seed, Belt });

function finish(s, each) {
  while (!s.Outcome) {
    step(s);
    if (each) each(s);
  }
  return s;
}

function rocks(s) {
  const field = s.World.Asteroids, d = field.Data, list = [];
  for (let i = 0; i < field.Count; i++) list.push([d[i * 16], d[i * 16 + 1], d[i * 16 + 2], d[i * 16 + 6]]);
  return list;
}

test('older configurations without ordnance fields fly without missiles, decoys or rocks', () => {
  const s = finish(create({ Blue: { Hull: 0, Kit: 0, Skill: 1, Count: 1 }, Red: { Hull: 0, Kit: 0, Skill: 1, Count: 1 }, Seed: 2602 }),
    s => assert.ok([...s.BlueRack.Missiles, ...s.RedRack.Missiles].every(m => !m.Alive)));
  assert.equal(s.World.Asteroids.Count, 0);
  for (const stats of [s.BlueStats, s.RedStats]) {
    for (const key of ['Missiles', 'MissileHits', 'MissileDamage', 'Flares', 'Diverted']) assert.equal(stats[key], 0);
  }
  assert.ok(s.BlueStats.ShieldBreaks + s.RedStats.ShieldBreaks > 0);
});

test('each pilot keeps at most one missile in flight from a locked, visible target within range', () => {
  let launched = 0, hits = 0;
  for (const seed of [2602, 2603, 2604, 2605]) {
    const s = match(seed, side({ Missile: 1, Count: 2 }), side({ Count: 2 }));
    let previous = 0;
    finish(s, s => {
      const alive = s.BlueRack.Missiles.filter(m => m.Alive);
      assert.ok(alive.length <= 2);
      assert.ok(s.BlueRack.Missiles.slice(2).every(m => !m.Alive));
      assert.ok(s.RedRack.Missiles.every(m => !m.Alive));
      for (const p of s.Blue) assert.ok(p.Launcher.Ammo >= 0 && p.Launcher.Ammo <= 4);
      // A new launch starts at the hardpoint with the interceptor profile.
      if (s.BlueStats.Missiles > previous) {
        const fresh = alive.find(m => m.Age < dt * 1.5);
        assert.ok(fresh);
        assert.equal(fresh.Profile.Id, 'interceptor');
        const target = s.Red[fresh.Target].Ship;
        const distance = Math.hypot(...['X', 'Y', 'Z'].map(k => target.Position[k] - fresh.Position[k]));
        assert.ok(distance <= 440 + 5 && distance >= 50, `launch at ${distance.toFixed(0)} m`);
      }
      previous = s.BlueStats.Missiles;
    });
    launched += s.BlueStats.Missiles;
    hits += s.BlueStats.MissileHits;
    assert.equal(s.RedStats.Missiles, 0);
    assert.equal(s.RedStats.Diverted, 0);
    assert.equal(s.BlueStats.MissileDamage > 0, s.BlueStats.MissileHits > 0);
  }
  assert.ok(launched >= 8, `${launched} launches`);
  assert.ok(hits >= launched / 2, `${hits}/${launched} hits`);
});

test('decoys divert only part of the missiles, each costs a charge and the dispenser keeps its cycle', () => {
  let launched = 0, hits = 0, diverted = 0, flares = 0, bare = 0, bareHits = 0;
  for (const seed of [2602, 2603, 2604, 2605, 2606, 2607]) {
    let last = -Infinity, count = 3;
    const s = finish(match(seed, side({ Missile: 2 }), side({ Flares: true })), s => {
      const l = s.Red[0].Launcher;
      assert.ok(l.Flares >= 0 && l.Flares <= 3);
      if (l.Flares < count) {
        assert.ok(s.World.Time - last >= 1.5 - 1e-9, 'flares closer than the dispenser cycle');
        last = s.World.Time;
      }
      count = l.Flares;
    });
    launched += s.BlueStats.Missiles;
    hits += s.BlueStats.MissileHits;
    diverted += s.RedStats.Diverted;
    flares += s.RedStats.Flares;
    assert.equal(s.BlueStats.Flares, 0);
    const open = finish(match(seed, side({ Missile: 2 }), side()));
    bare += open.BlueStats.Missiles;
    bareHits += open.BlueStats.MissileHits;
  }
  assert.ok(launched >= 10);
  // Fackeln helfen nur im Wurffenster: weniger Treffer als ohne, aber nicht null.
  assert.ok(hits > 0 && hits / launched < 0.75 * bareHits / bare, `${hits}/${launched} against ${bareHits}/${bare}`);
  assert.ok(diverted >= launched / 4, `${diverted}/${launched} diverted`);
  assert.ok(flares >= diverted / 2 && flares <= launched + 2);
});

test('swapping teams mirrors fights with missiles, decoys and the asteroid field', () => {
  for (const [blue, red, belt, seed] of [
    [side({ Missile: 1 }), side({ Flares: true }), false, 2602],
    [side({ Missile: 2, Flares: true, Count: 2 }), side({ Missile: 3, Count: 2, Skill: 2 }), false, 2610],
    [side(), side(), true, 2602],
    [side({ Hull: 2, Count: 2, Missile: 1, Flares: true }), side({ Hull: 2, Count: 2, Missile: 1, Flares: true }), true, 2604],
    [side({ Hull: -1, Missile: 3 }), side({ Hull: 4, Flares: true }), true, 2620],
  ]) {
    const a = finish(match(seed, blue, red, belt)), b = finish(match(seed + 1, red, blue, belt));
    assert.equal(a.Tick, b.Tick);
    assert.equal(a.Outcome, [0, 2, 1, 3][b.Outcome]);
    assert.deepEqual(a.BlueStats, b.RedStats);
    assert.deepEqual(a.RedStats, b.BlueStats);
  }
});

test('the asteroid field is point symmetric, keeps the opening lanes clear and survives a fight', () => {
  const s = match(2602, side({ Count: 2 }), side({ Count: 2 }), true);
  const field = rocks(s);
  assert.equal(field.length, 16);
  for (let i = 0; i < field.length; i += 2) {
    const [x, y, z, r] = field[i], [mx, my, mz, mr] = field[i + 1];
    assert.deepEqual([mx, my, mz, mr], [-x, y, -z, r]);
    assert.ok(r >= 24);
  }
  for (const ship of [s.World.Player, s.World.Wingman, ...s.World.Enemies]) {
    for (const [x, y, z, r] of field) {
      const gap = Math.hypot(ship.Position.X - x, ship.Position.Y - y, ship.Position.Z - z) - r;
      assert.ok(gap > 60, `start ${gap.toFixed(0)} m from a rock`);
    }
  }
  finish(s);
  assert.deepEqual(rocks(s), field);
});

test('a rock between both ships prevents the missile lock that open space allows', () => {
  for (const [offset, expected] of [[0, 0], [120, 1]]) {
    const s = match(2602, side({ Missile: 1 }), side(), true);
    // Rock 0 sits at (-150, 7976, -70) with a radius of 44 m.
    const [x, y, z] = rocks(s)[0];
    for (let i = 0; i < 160; i++) {
      for (const [ship, dz, yaw] of [[s.World.Player, -180, 0], [s.World.Enemies[0], 180, 1]]) {
        Object.assign(ship.Position, { X: x + offset, Y: y, Z: z + dz });
        Object.assign(ship.PrevPosition, ship.Position);
        Object.assign(ship.Rotation, yaw ? { X: 0, Y: 0, Z: 0, W: 1 } : { X: 0, Y: 1, Z: 0, W: 0 });
        Object.assign(ship.Velocity, { X: 0, Y: 0, Z: 0 });
      }
      step(s);
    }
    assert.equal(s.BlueStats.Missiles, expected, `offset ${offset} m`);
  }
});

test('pilots fly around the rocks in two-ship fights with missiles', () => {
  let impacts = 0, fights = 0;
  for (const seed of [2602, 2603, 2604, 2605]) {
    const s = match(seed, side({ Count: 2, Missile: 1 }), side({ Count: 2, Missile: 1 }), true);
    finish(s, s => {
      for (const e of s.World.Events) if (e.cases()[e.tag] === 'CollisionImpact') impacts++;
    });
    fights++;
    assert.ok(s.Outcome === 1 || s.Outcome === 2 || s.Outcome === 3);
  }
  assert.ok(impacts <= fights, `${impacts} collisions in ${fights} fights`);
});

test('a timeout names what happened in the final ten seconds', () => {
  const s = match(2602);
  s.Tick = maxTicks;
  s.Outcome = 3;
  const tenSeconds = Math.round(10 / dt);
  for (const [shot, hit, hull, reason] of [
    [maxTicks - tenSeconds, 0, 0, 1],
    [maxTicks - 5, maxTicks - tenSeconds - 1, 0, 2],
    [maxTicks - 5, maxTicks - 20, maxTicks - tenSeconds, 3],
    [maxTicks - 5, maxTicks - 20, maxTicks - 30, 4],
  ]) {
    Object.assign(s, { LastShot: shot, LastHit: hit, LastHull: hull });
    assert.equal(timeoutReason(s), reason, reasons[reason]);
  }
  s.Outcome = 1;
  assert.equal(timeoutReason(s), 0);
  assert.equal(maxTicks, Math.round(duration / dt));
});

test('series rows and totals carry missile, decoy, shield and system counts', () => {
  const rows = [2602, 2603].map(Seed => result(finish(match(Seed, side({ Missile: 1 }), side({ Flares: true })))));
  for (const row of rows) {
    assert.deepEqual(Object.keys(row.blue), statFields);
    assert.equal(row.reason, 0);
  }
  const total = summarize(rows);
  for (const key of statFields) assert.equal(total.blue[key], rows[0].blue[key] + rows[1].blue[key]);
  assert.equal(total.expired, 0);
  assert.ok(total.red.Flares > 0);
  assert.ok(total.blue.ShieldBreaks + total.red.ShieldBreaks > 0);
  // Two simultaneous rows with missing fields from older exports still add up.
  assert.equal(summarize([{ ticks: 1, outcome: 1, blue: { Shots: 2, Hits: 1, Damage: 3 }, red: { Shots: 0, Hits: 0, Damage: 0 } }]).blue.Missiles, 0);
});

// Beide Schiffe auf fester Position halten: Blau zielt auf Rot, Rot zeigt weg und schießt nicht.
// Both ships face +Z. The red one can carry a velocity, its position stays pinned.
function hold(s, distance, ticks, each, drift = { X: 0, Y: 0, Z: 0 }) {
  const [blue, red] = [s.World.Player, s.World.Enemies[0]];
  for (let i = 0; i < ticks; i++) {
    for (const [ship, z, velocity] of [[blue, 0, { X: 0, Y: 0, Z: 0 }], [red, distance, drift]]) {
      Object.assign(ship.Position, { X: 0, Y: 8000, Z: z });
      Object.assign(ship.PrevPosition, ship.Position);
      Object.assign(ship.Rotation, { X: 0, Y: 1, Z: 0, W: 0 });
      Object.assign(ship.Velocity, velocity);
    }
    step(s);
    if (each) each(s, i);
  }
}

test('the lab beam replaces the bolts, charges, then strips shields faster than hull', () => {
  const s = match(2602, side({ Kit: 20 }), side());
  const beam = s.Blue[0].Beam, red = s.World.Enemies[0];
  const laser = s.World.Player.LaserDamage;
  assert.equal(beam.Profile.ShieldDps, 9 * laser);
  assert.equal(beam.Profile.HullDps, 3.5 * laser);
  let firstFire = -1, shieldGone = -1;
  hold(s, 150, 220, (s, i) => {
    assert.equal(s.World.Player.Controls.Fire, false);
    if (beam.Firing && firstFire < 0) firstFire = i;
    if (red.Shield <= 0 && shieldGone < 0) shieldGone = i;
  });
  assert.equal(s.BlueStats.Shots, 1);
  assert.equal(s.BlueStats.Hits, 1);
  assert.ok(firstFire >= Math.round(beam.Profile.ChargeTime / dt) - 1, `fired after ${firstFire} ticks`);
  // Full power within 200 m: the shield breaks after 100 / ShieldDps seconds, rounded to 5 Hz pulses.
  const breakTicks = shieldGone - firstFire;
  assert.ok(breakTicks >= 100 / beam.Profile.ShieldDps / dt - 1 && breakTicks <= 100 / beam.Profile.ShieldDps / dt + 25,
    `shield broke after ${breakTicks} ticks`);
  assert.ok(red.Hull < 100 && red.Hull > 100 - beam.Profile.HullDps * 0.6, `hull ${red.Hull}`);
  assert.ok(Math.abs(s.BlueStats.Damage - (200 - red.Shield - red.Hull)) < 1e-6);
  assert.equal(s.World.Lasers.Count, 0);
});

test('a target crossing at the dwell speed takes half the beam', () => {
  const dealt = crossing => {
    const s = match(2602, side({ Kit: 20 }), side());
    hold(s, 150, 120, undefined, { X: crossing, Y: 0, Z: 0 });
    return [s.BlueStats.Damage, s.Blue[0].Beam.Profile.Dwell];
  };
  const [still, dwell] = dealt(0);
  const [crossing] = dealt(dwell), [fast] = dealt(3 * dwell);
  assert.equal(dwell, 15);
  assert.ok(still > 0);
  assert.ok(Math.abs(crossing / still - 0.5) < 0.05, `crossing ${crossing} of ${still}`);
  assert.ok(Math.abs(fast / still - 0.1) < 0.03, `fast ${fast} of ${still}`);
});

test('the beam charges on approach and fires as the target enters range', () => {
  const first = closing => {
    const s = match(2602, side({ Kit: 20 }), side());
    const beam = s.Blue[0].Beam, range = beam.Profile.Range;
    hold(s, range + 20, 60, undefined, { X: 0, Y: 0, Z: -closing });
    const charged = beam.Charge;
    let tick = -1;
    hold(s, range - 20, 120, (s, i) => { if (tick < 0 && s.BlueStats.Damage > 0) tick = i; });
    return [charged, tick, beam.Profile.ChargeTime];
  };
  // Standing 20 m outside, the beam stays cold. Closing at 100 m/s, it is ready on arrival.
  const [cold, late, charge] = first(0), [ready, early] = first(100);
  assert.equal(cold, 0);
  assert.equal(ready, charge);
  assert.ok(early >= 0 && early <= Math.round(0.2 / dt) + 1, `ready beam hit after ${early} ticks`);
  assert.ok(late >= Math.round((charge + 0.2) / dt) - 1, `cold beam hit after ${late} ticks`);
});

test('a sustained beam overheats into a lockout and a rock blocks it completely', () => {
  const s = match(2602, side({ Kit: 20, Hull: 1 }), side({ Hull: 1 }));
  s.World.Enemies[0].MaxHull = s.World.Enemies[0].Hull = 1e6;
  let lockout = false;
  hold(s, 250, 900, () => { if (s.Blue[0].Beam.Lockout > 0 && s.Blue[0].Beam.Heat > 50) lockout = true; });
  assert.ok(lockout);
  // Rock 0 at (-150, 7976, -70) with 44 m radius, 240 m between the ships, 120 m to the side in open space.
  for (const [offset, open] of [[0, false], [120, true]]) {
    const s = match(2602, side({ Kit: 20 }), side(), true);
    const [x, y, z] = rocks(s)[0];
    for (let i = 0; i < 150; i++) {
      for (const [ship, dz] of [[s.World.Player, -120], [s.World.Enemies[0], 120]]) {
        Object.assign(ship.Position, { X: x + offset, Y: y, Z: z + dz });
        Object.assign(ship.PrevPosition, ship.Position);
        Object.assign(ship.Rotation, { X: 0, Y: 1, Z: 0, W: 0 });
        Object.assign(ship.Velocity, { X: 0, Y: 0, Z: 0 });
      }
      step(s);
    }
    assert.equal(s.BlueStats.Damage > 0, open, `offset ${offset} m`);
    assert.equal(s.World.Enemies[0].Shield < 100, open);
  }
});

test('beam fights mirror when teams swap, in open space and among rocks', () => {
  for (const [blue, red, belt, seed] of [
    [side({ Kit: 20 }), side({ Kit: 4 }), false, 2602],
    [side({ Kit: 20, Count: 2, Hull: 2 }), side({ Count: 2, Hull: 2, Missile: 1, Flares: true }), true, 2606],
    [side({ Kit: 20, Hull: 4 }), side({ Kit: 20, Hull: -1, Flares: true }), false, 2612],
  ]) {
    const a = finish(match(seed, blue, red, belt)), b = finish(match(seed + 1, red, blue, belt));
    assert.equal(a.Tick, b.Tick);
    assert.equal(a.Outcome, [0, 2, 1, 3][b.Outcome]);
    assert.deepEqual(a.BlueStats, b.RedStats);
    assert.deepEqual(a.RedStats, b.BlueStats);
  }
});
