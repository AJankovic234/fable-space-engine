import test from 'node:test';
import assert from 'node:assert/strict';
import { createSim, spawn, vec, DT } from '../combat-sim.mjs';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import { sites, lookout, triggers, engaged, engage, finish, escaped, empty } from '../../build/Game/Missions/Marauders.js';
import { sites as outer } from '../../build/Game/Exploration/OuterRoutes.js';
import { splinter, mule, clamp } from '../../build/Ships/Models/MarauderMeshes.js';
import { EnemyProfiles_hull as hull, EnemyProfiles_profile as profile } from '../../build/Game/Combat/EnemyProfiles.js';
import { AI_ambushArmed as ambush } from '../../build/Game/Combat/AI.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { Missiles_create as rack } from '../../build/Game/Combat/Turret.js';
import { Salvage_wreckDrops as drops } from '../../build/Game/Economy/Salvage.js';

const distance = (a, b) => vec.len(vec.sub(a,b));
const behind = (site, z) => vec.add(site.Center, new Vec3(0,0,z));

test('hideouts stay off the gate approaches and clear of outer-route guards', () => {
  for (const [sector, def] of sectors.entries()) {
    const groups = sites(sector);
    assert.ok(groups.length > 0);
    for (const [index, site] of groups.entries()) {
      assert.ok(distance(site.Center, def.Outpost.Position) > 2500, site.Name);
      for (const gate of def.Gates) assert.ok(distance(site.Center, gate.Position) > 1400, site.Name);
      assert.ok(distance(site.Center, outer[sector].Origin) > 2150, site.Name);
      assert.ok(site.Roster.length >= 2 && site.Roster.length <= 3);
      assert.ok(new Set(site.Roster).size >= 2);
      assert.equal(site.Berths.length, site.Roster.length);
      for (const [i, p] of site.Berths.entries()) {
        assert.ok([6,7,8].includes(site.Roster[i]));
        assert.ok(distance(p,site.Center) < 100);
        for (const q of site.Berths.slice(0,i)) assert.ok(distance(p,q) > 90);
      }
      assert.equal(lookout(sector, empty, -1, behind(site,750)), index);
      const log = engage(empty,index);
      assert.ok(engaged(log));
      assert.ok(!escaped(sector,log,behind(site,990)));
      assert.ok(escaped(sector,log,behind(site,1001)));
      const cleared = finish(log);
      assert.equal(lookout(sector,cleared,-1,site.Center), -1);
      assert.ok(!engaged(cleared));
      groups.forEach((g,j) => {
        if (j !== index) assert.equal(lookout(sector,cleared,-1,g.Center), j);
      });
    }
  }
});

test('unidentified contacts wait for approach or directed fire', () => {
  const site = sites(0)[0];
  const player = {Controls:{Fire:false}, Rotation:identity, Position:behind(site,600)};
  assert.ok(!triggers(site,player));
  player.Controls.Fire=true;
  assert.ok(triggers(site,player));
  player.Position=behind(site,-600);
  assert.ok(!triggers(site,player));
  player.Controls.Fire=false;
  player.Position=behind(site,-350);
  assert.ok(triggers(site,player));
});

for (const [index, build] of [splinter, mule, clamp].entries()) {
  const role = 6+index;
  const h = hull(role);
  test(profile(role).Name + ' has a matching hit box, weapons, engines and lamps', () => {
    const {Vertices:v,Indices:indices} = build();
    assert.ok(v.every(Number.isFinite) && v.length/10 < 65536 && v.length/10 > 500);
    assert.equal(indices.length,v.length/10);
    const points = [];
    for (let i=0; i<v.length; i+=10) {
      const p = new Vec3(v[i], v[i+1], v[i+2]);
      points.push(p);
      for (const a of ['X','Y','Z']) assert.ok(Math.abs(p[a]-h.ObbCenter[a]) <= h.ObbHalf[a]+1e-5, a);
      assert.ok(vec.len(p) <= h.Radius);
    }
    for (const m of [h.GunLeft,h.GunRight,h.Beacon,...h.Strobes])
      assert.ok(points.some(p=>distance(p,m)<0.25));
    for (const [nozzle,radius] of h.Engines)
      assert.ok(nozzle.Z>0 && points.some(p=>distance(p,nozzle)<=radius));
    assert.ok(drops(role).some(([kind])=>kind===4));
  });

  test(profile(role).Name + ' closes and fires on an unladen player without a beam or reinforcements', () => {
    const sim = createSim(), {world:w, brains} = sim;
    const enemy = spawn(sim,0,role,vec.add(w.Player.Position,new Vec3(0,0,-370)));
    const weapons = rack();
    assert.equal(enemy.Beam,undefined);
    assert.deepEqual(enemy.GunLeft,h.GunLeft);
    assert.deepEqual(enemy.GunRight,h.GunRight);
    assert.deepEqual(enemy.ObbHalf,h.ObbHalf);
    let charged=false;
    for (let i=0;i<120*12 && w.Lasers.Count===0;i++) {
      ambush(w,brains,weapons,DT);
      charged ||= brains[0].WeaponCharge>0;
      step(w,DT);
    }
    assert.ok(charged && w.Lasers.Count>0);
    assert.ok(distance(enemy.Position,w.Player.Position)<profile(role).AttackRange);
  });
}
