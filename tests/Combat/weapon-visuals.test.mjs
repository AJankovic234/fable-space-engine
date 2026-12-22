import test from "node:test";
import assert from "node:assert/strict";
import {
  WorldModule_create as createWorld,
  WorldModule_reset as resetWorld
} from '../../build/Engine/Physics/SimulationWorld.js';
import { ShipModule_reset as resetShip } from '../../build/Engine/Physics/ShipState.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { LaserPoolModule_spawn as spawn, LaserPoolModule_tag as tag } from '../../build/Engine/Physics/LaserPool.js';
import { Vec3, QuatModule_identity as identity, QuatModule_fromAxisAngle as rotate } from "../../build/Engine/Math/Math3D.js";
import { EnemyProfiles_configure as configure } from "../../build/Game/Combat/EnemyProfiles.js";
import { EnemyMeshes_gunship as gunship } from "../../build/Ships/Models/EnemyMeshes.js";
import { LightsModule_create as lights } from "../../build/Engine/Rendering/WebGLRenderer.js";
import { create as barrel } from "../../build/Ships/Equipment/WeaponMeshes.js";
import { contacts, surface, mounts, canopy, projectile } from "../../build/Game/Combat/Visuals/WeaponVisuals.js";
import { heat, travel, fire, contact, expire } from "../../build/Game/Combat/WeaponFx.js";
import { steering, approach } from "../../build/Game/Combat/Visuals/MissileVisuals.js";

const dt = 1/120, zero = new Vec3(0,0,0), effects = [1,4,5,6,7,8,9,20];
const batch = () => ({Count:0, Capacity:256, Data:new Float32Array(20*256)});
const frame = Now => ({Now, View:identity, Eye:zero, Detail:true, Glow:batch(), Rings:batch(), Streaks:batch(), Lights:lights()});
function setup() {
  const w = createWorld(1);
  resetWorld(w,0);
  const e = w.Enemies[0];
  configure(e,2,1);
  resetShip(e,new Vec3(0,0,-70),identity);
  e.Controls.Throttle = 0;
  e.ShieldDelay = 4;
  return [w,e];
}

test("eight distinct sleeves fit the original sockets through the recoil stroke", () => {
  const shapes = new Set();
  for (const effect of effects) {
    const {Vertices:v,Indices:i} = barrel(effect);
    assert.ok(v.every(Number.isFinite) && i.length > 0 && i.length <= (effect===20 ? 1350 : 1200));
    assert.ok(i.every(index=>index*10 < v.length));
    const profile=[];
    for(let n=0;n<v.length;n+=10){
      assert.ok(Math.abs(v[n]) <= 0.151 && Math.abs(v[n+1]) <= 0.136);
      profile.push(v[n+2]);
    }
    shapes.add(profile.join());
    assert.equal(travel(effect,0),0);
    assert.equal(travel(effect,0.25),0);
    assert.ok(travel(effect,0.02)>0 && Math.min(...profile)+travel(effect,0.02)<0);
  }
  assert.equal(shapes.size,effects.length);
});

test("heat, muzzle, glass reflection and recoil share the firing bank, even with scatter", () => {
  const [w] = setup(), p=w.Player;
  p.ShotEffect=7; p.ScatterShots=true; p.IsDaaFrigate=true;
  p.Systems.Faults[2]=2; p.Controls.Fire=true;
  step(w,dt);
  const fx=p.WeaponFx;
  assert.deepEqual([...fx.Heat],[0,0.25,0,0.25,0,0]);
  const glass = new Float32Array(12);
  canopy({Post:{Weapon:glass}},p,w.Time);
  assert.equal(glass[11],2);
  const f=frame(w.Time);
  mounts(f,p,zero,identity,null,false,true,false);
  assert.equal(f.Streaks.Count,6);
  fire(fx,w.Time+0.1,2);
  assert.ok(heat(fx,w.Time+0.1,1)>0.25 && heat(fx,w.Time+3,1)<0.01);
  resetShip(p,zero,identity);
  assert.deepEqual([...fx.Heat],[0,0,0,0,0,0]);
});

function impact(effect,shield=40) {
  const [w,e]=setup(), pool=w.Lasers;
  e.Shield=shield;
  const before=e.Hull;
  spawn(pool,0,0,-30,0,0,-520,0,0,0,1,8,0);
  tag(pool,1);
  pool.ShotEffect[0]=effect;
  pool.Piercing[0]=Number(effect===6||effect===9);
  for(let n=0;n<30 && pool.Count;n++) step(w,dt);
  assert.equal(pool.Count,0);
  const hit=e.WeaponFx.Contacts[0];
  assert.equal(hit.Shield,e.Shield<shield);
  assert.equal(hit.Hull,e.Hull<before);
  assert.equal(hit.Broken,shield>0 && e.Shield===0);
  if (effect === 20) {
    assert.equal(shield-e.Shield,Math.min(shield,2));
    assert.equal(before-e.Hull,Math.max(0,8-4*shield));
  } else assert.equal(before-e.Hull+shield-e.Shield,8);
  return {w,e,hit};
}

test("each contact follows the resolved split, including shield collapse and piercing", () => {
  const model=gunship();
  for(const effect of effects){
    for(const shield of [0,1,3,40]){
      const {w,e,hit}=impact(effect,shield);
      assert.equal(hit.Cause,effect);
      assert.equal(hit.Hull,shield<(effect===20?2:8) || effect===6 || effect===9);
      const f=frame(w.Time+0.06);
      contacts(f,e,1,model,1);
      assert.ok(f.Glow.Count+f.Rings.Count+f.Streaks.Count>0);
      for (const b of [f.Glow,f.Rings,f.Streaks]) assert.ok(b.Count<256 && b.Data.every(Number.isFinite));
      assert.equal(!!hit.Surface,hit.Hull);
      if (hit.Hull){
        const point=hit.Surface, x=f.Glow.Data[12];
        e.Position=new Vec3(10,0,-70);
        const moved=frame(f.Now);
        contacts(moved,e,1,model,1);
        assert.equal(hit.Surface,point);
        assert.ok(Math.abs(moved.Glow.Data[12]-x-10)<1e-4);
      }
    }
  }
});

test("surface projection handles face, edge, scale and degenerate triangles",()=>{
  const mesh={Vertices:new Float32Array(30), Indices:new Uint16Array([0,0,0,0,1,2])};
  mesh.Vertices[10]=1;mesh.Vertices[21]=1;
  assert.deepEqual(surface(mesh,2,new Vec3(0.5,0.25,3)),new Vec3(0.5,0.25,0));
  assert.deepEqual(surface(mesh,2,new Vec3(2,2,3)),new Vec3(1,1,0));
});

test("the fading ion channel stops at the hit, even after the pool slot is gone",()=>{
  const {w,e}=impact(9);
  const p=w.Player, state=p.WeaponFx, wake=state.Wakes[0];
  assert.ok(wake.Tip.Z > e.Position.Z);
  const f=frame(w.Time+0.05);
  mounts(f,p,zero,identity,null,false,false,false);
  assert.equal(f.Streaks.Count,6);
  for(let i=0;i<6;i++){
    const d=f.Streaks.Data, o=i*20;
    assert.ok(d[o+14]-Math.abs(d[o+10])/2>=wake.Tip.Z-1e-4);
  }
  expire(state,w.Time+0.16);
  assert.equal(state.Wakes.length,0);
  f.Detail=false;
  projectile(f,9,0,wake.Tip,wake.Velocity,60,0.1);
  assert.equal(f.Streaks.Count,6);
});

test("contact history stays bounded, expires on the game clock and resets on reuse",()=>{
  const {e}=impact(8);
  for(let i=0;i<32;i++) contact(e.WeaponFx,1+i/120,zero,8,true,false,false);
  assert.equal(e.WeaponFx.Contacts.length,8);
  expire(e.WeaponFx,3);
  assert.equal(e.WeaponFx.Contacts.length,0);
  contact(e.WeaponFx,3,zero,6,false,true,false);
  resetShip(e,zero,identity);
  assert.equal(e.WeaponFx.Contacts.length,0);
});

test("missile correction is opposite the turn and the nose only lights near a live target",()=>{
  const m={Age:0,Profile:{LaunchDelay:0.065},PrevRotation:identity,Rotation:rotate(new Vec3(0,1,0),0.025)};
  assert.deepEqual(steering(m),zero);
  m.Age=0.1;
  assert.ok(steering(m).X>0);
  m.PrevRotation=m.Rotation;
  assert.deepEqual(steering(m),zero);
  const [,e]=setup();
  assert.ok(approach(zero,e)>0);
  assert.equal(approach(new Vec3(0,0,200),e),0);
  assert.equal(approach(zero,undefined),0);
});
