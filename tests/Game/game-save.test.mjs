import test from 'node:test';
import assert from 'node:assert/strict';
import { GameSave_capture as capture, GameSave_decode as decode, GameSave_restore as restore,
  GameSave_captureTurret as captureTurret, GameSave_restoreBattery as restoreBattery } from '../../build/Game/Savegame/GameSave.js';
import { ShipCatalog_startFleet as startFleet } from '../../build/Ships/ShipCatalog.js';
import { AsteroidFieldModule_clearDockingArea as clearDockingArea } from '../../build/Engine/Physics/AsteroidField.js';
import {
  WorldModule_create as createWorld,
  WorldModule_reset as resetWorld
} from '../../build/Engine/Physics/SimulationWorld.js';
import { ShipModule_reset as resetShip } from '../../build/Engine/Physics/ShipState.js';
import { LaserPoolModule_spawn as laser } from '../../build/Engine/Physics/LaserPool.js';
import { step, heldBlades } from '../../build/Engine/Physics/Physics.js';
import { AI_createBrain as createBrain, AI_reset as resetBrain, AI_update as updateAI, AI_resync as resync } from '../../build/Game/Combat/AI.js';
import { hitShip as hit } from '../../build/Game/Combat/Damage.js';
import { EnemyProfiles_configure as configure } from '../../build/Game/Combat/EnemyProfiles.js';
import { Mission_resetPlayer as resetPlayer, Mission_applyUpgrade as upgrade } from '../../build/Game/Missions/Mission.js';
import { Economy_create as wallet } from '../../build/Game/Economy/Economy.js';
import { TradeSystem_createCargo as cargo, TradeSystem_createUniverseMarkets as markets, TradeSystem_buyGood as buy, TradeSystem_buyPrice as ask, TradeSystem_sellPrice as bid } from '../../build/Game/Economy/TradeSystem.js';
import { Turret_create as turret } from '../../build/Game/Combat/Turret.js';
import { Salvage_create as pickups, Salvage_spawn as spawn } from '../../build/Game/Economy/Salvage.js';
import { Vec3, QuatModule_identity as identity } from '../../build/Engine/Math/Math3D.js';
import { Rng__NextFloat as random } from '../../build/Engine/Rendering/ProceduralMeshes.js';
import { Blockade_create as newBlockade } from '../../build/Game/Economy/Blockade.js';
import { CapitalFlight_create as newSortie, CapitalFlight_position as cruiser } from '../../build/Game/Flight/CapitalFlight.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import { forSector, move } from '../../build/Universe/Shared/StationCollision.js';
import { createEscort } from '../../build/Game/Combat/Wingman.js';
import { captives } from '../../build/Ships/Equipment/VrakSystems.js';
import { create as makeCrew, escort as crewEscort } from '../../build/Game/Progression/Crew.js';
import { sites as hideouts, empty as unspent, engage as ambush } from '../../build/Game/Missions/Marauders.js';

// The same typed-array conversion used by GameSave.encode's emitted JSON serializer.
const json = data => JSON.stringify(data, (_, value) => ArrayBuffer.isView(value) ? Array.from(value) : value);
const settings = { Camera: 1, Muted: true, InvertPitch: true, Sensitivity: .0018 };
const run = () => ({Trading:true,SectorId:'slag-refinery',Wave:0,Phase:1,PhaseTimer:0,Spawned:2,SpawnTimer:8,Patrol:new Int32Array([0,1]),Score:1200,Kills:7,Profit:123.5,Trips:3,Docked:false,Completed:false,Combo:2,ComboTimer:3});
function rig() {
  const w=createWorld(16);resetPlayer(w.Player);resetWorld(w,12);
  return {w,brains:Array.from({length:16},(_,i)=>createBrain(i)),wallet:wallet(),cargo:cargo(24),markets:markets(),levels:new Int32Array(3),turret:turret(),pickups:pickups()};
}
function snapshot(r, state=run()) { return capture(state,settings,1794940000000,r.w,r.brains,r.wallet,r.cargo,r.markets,r.levels,r.turret,r.pickups); }
function fixture() {
  const r=rig();upgrade(r.w.Player,r.levels,0);upgrade(r.w.Player,r.levels,1);upgrade(r.w.Player,r.levels,2);
  r.w.Player.Position=new Vec3(-90,55,-150);r.w.Player.PrevPosition=r.w.Player.Position;r.w.Player.Velocity=new Vec3(2,1,-20);
  r.w.Player.Hull=73;r.w.Player.Shield=41;r.w.Player.ShieldDelay=2.5;r.w.Player.FireCooldown=.1;r.w.Player.Controls.Throttle=.4;
  r.wallet.Credits=800;r.wallet.Earned=900;r.wallet.SalvageEarned=200;r.wallet.TurretOwned=true;
  r.wallet.Credits+=buy(r.markets[0],r.cargo,r.wallet.Credits,1,8).CreditsDelta;
  r.w.Asteroids.Ore[0]=0;
  const e=r.w.Enemies[1];configure(e,1,1);resetShip(e,new Vec3(-130,45,-350),identity);e.Hull-=5;e.Shield-=2;
  resetBrain(r.brains[1],e,r.w.Player.Position);r.brains[1].Role=1;r.brains[1].StateTime=1.25;r.brains[1].WeaponCharge=.4;
  laser(r.w.Lasers,-100,40,-200,0,0,-520,0,0,0,1,12,0);
  spawn(r.pickups,new Vec3(-100,50,-160),2,2);r.pickups[0].Quantity=1;r.pickups[0].Life=42;
  r.turret.Cooldown=.17;r.turret.LastBarrel=1;r.turret.Target=1;r.w.Time=18.5;
  return r;
}
function read(value) { const result=decode(typeof value==='string'?value:json(value));assert.equal(result.tag,0,result.fields[0]);return result.fields[0]; }

test('route interception preserves the unfinished jump, pirate roster and lock across reloads',()=>{
  const r=fixture();
  const leg={DestinationId:'outer-belt',FromGate:true};
  const state={...run(),Interception:leg,PhaseTimer:6.25,Patrol:[1,1]};
  const data=read(snapshot(r,state));
  assert.deepEqual(data.Run.Interception,leg);
  assert.deepEqual(Array.from(data.Run.Patrol),[1,1]);
  assert.equal(data.Run.PhaseTimer,6.25);
  assert.equal(data.Enemies.length,1);
  const dest=rig();
  restore(data,dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.equal(dest.w.Enemies[1].Beam,undefined);
  assert.equal(dest.w.Enemies[1].GunRight.X,0.52);
  for (const patch of [{Docked:true},{Patrol:[0,1]},{Phase:0},{Spawned:1},
    {Interception:{...leg,DestinationId:state.SectorId}},{Interception:{...leg,FromGate:1}}]) {
    assert.equal(decode(json({...data,Run:{...data.Run,...patch}})).tag,1);
  }
  const cleared=read({...data,Enemies:[],Run:{...data.Run,Phase:2,PhaseTimer:0}});
  assert.equal(cleared.Run.Interception.DestinationId,leg.DestinationId);
});

test('a marauder ambush resumes with its surviving ship, independent of a pending sector offer',()=>{
  const r=rig(),dest=rig(),group=hideouts(1)[0],role=group.Roster[0];
  const enemy=r.w.Enemies[0],brain=r.brains[0];
  configure(enemy,role,1);
  resetShip(enemy,group.Berths[0],identity);
  brain.Role=role;
  resetBrain(brain,enemy,group.Center);
  enemy.Hull-=8;
  const state={...run(),Marauders:ambush(unspent,0),Patrol:group.Roster,Spawned:group.Roster.length,
    Operation:{Ticket:2,Site:0,Remaining:25,Active:false,Inbound:false}};
  const data=read(snapshot(r,state));
  restore(data,dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.equal(dest.w.Enemies[0].Hull,enemy.Hull);
  assert.equal(dest.w.Enemies[0].Beam,undefined);
  assert.equal(dest.w.Enemies[1].Alive,false);
  assert.equal(dest.brains[0].Role,role);
  assert.equal(data.Run.Operation.Remaining,25);
  for (const patch of [{Marauders:undefined},{Marauders:{Active:0,Spent:0}},{Marauders:{Active:99,Spent:1}},
    {Patrol:[role,1]},{Spawned:1},{Phase:0},{Operation:{...state.Operation,Active:true}}]) {
    assert.equal(decode(json({...data,Run:{...data.Run,...patch}})).tag,1);
  }
});

test('rescuing Silex resolves a missing pilot without rewriting the prologue or finishing a side quest',()=>{
  const c=makeCrew(),r=rig();
  c.Home='outer-belt';
  c.Wing=0;
  c.Members[0].XP=0;
  const origin='KRANICH GERETTET · SILEX VERMISST';
  const saved=()=>snapshot(r,{...run(),Origin:origin,Crew:c});
  assert.equal(decode(json(saved())).tag,1);
  c.Rescued=true;
  const result=read(saved()).Run;
  assert.equal(result.Origin,origin);
  assert.equal(result.Crew.Wing,0);
  assert.equal(result.Crew.Rescued,true);
  assert.equal(result.Poi,undefined);
  const dialogue={Page:'silex-hand',Contact:'vier'};
  const withDialogue=snapshot(r,{...run(),Origin:origin,Crew:c,Dialogue:dialogue});
  assert.deepEqual(read(withDialogue).Run.Dialogue,dialogue);
  assert.equal(decode(json(snapshot(r,{...run(),Dialogue:dialogue}))).tag,1);
  for (const bad of [{Rescued:'yes'},{Home:undefined},{Wing:-1,Members:makeCrew().Members}]) {
    const invalid=snapshot(r,{...run(),Origin:origin,Crew:{...c,...bad}});
    assert.equal(decode(json(invalid)).tag,1);
  }
});

test('a trade save restores the hired pilot and independent job, without granting a free or duplicate wing',()=>{
  const c=makeCrew(),r=rig(),dest=rig();
  c.Home='slag-refinery';
  c.Wing=1;
  Object.assign(c.Members[1],{XP:55,Skill:2});
  Object.assign(c.Members[2],{XP:0,Job:2,Left:1});
  r.w.Wingman=crewEscort(c,r.w.Player);
  r.w.Wingman.Hull=46;
  const save=JSON.parse(json(snapshot(r,{...run(),Crew:c})));
  const parsed=read(save);
  restore(parsed,dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.equal(dest.w.Wingman.Hull,46);
  assert.equal(dest.w.Wingman.MaxShield,91);
  assert.equal(parsed.Run.Crew.Home,'slag-refinery');
  assert.equal(parsed.Run.Crew.Members[2].Left,1);
  const invalid=crew=>assert.equal(decode(json({...save,Run:{...save.Run,Crew:crew}})).tag,1);
  invalid({...c,Home:'unknown-sector'});
  invalid({...c,Home:1});
  invalid({...c,Signal:1});
  const followup=structuredClone(save);
  Object.assign(followup.Run.Crew.Members[0],{XP:55,Visited:true,Choice:2});
  followup.Run.Crew.Signal=3;
  assert.equal(read(followup).Run.Crew.Signal,3);
  invalid({...followup.Run.Crew,Signal:4});
  const legacy=structuredClone(save);
  delete legacy.Run.Crew.Home;
  const old=read(legacy);
  restore(old,dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.equal(dest.w.Wingman,undefined);
  assert.equal(old.Run.Crew.Members[1].XP,55);
  for(const bad of [undefined,{},false,{...c,Wing:-1},{...c,Wing:0},{...c,Wing:2},{...c,Wing:3},{...c,Members:[]}])invalid(bad);
  for(const bad of [{XP:141},{XP:0,Skill:2},{Job:1,Left:1},{Choice:2},{Visited:1},{Left:-1},{Skill:3}]){
    const changed=structuredClone(save.Run.Crew);
    Object.assign(changed.Members[1],bad);
    invalid(changed);
  }
  const boosted=structuredClone(save);
  boosted.Wing.Status[1]=92;
  assert.equal(decode(json(boosted)).tag,1);
});

test('combat faults, energy, wing and allied bolts survive a mission save and malformed fields are rejected',()=>{
  const r=rig(),dest=rig();
  const mission={...run(),Trading:false,SectorId:sectors[0].Id,Wave:1,Patrol:[]};
  r.w.Wingman=createEscort(r.w.Player);
  const sys=r.w.Player.Systems;
  sys.Enabled=true;sys.Power=2;sys.Heat=.7;sys.Faults[0]=4;
  r.w.Wingman.Hull=55;
  laser(r.w.Lasers,-100,40,-200,0,0,-520,0,0,0,1,8,2);
  const data=JSON.parse(json(snapshot(r,mission)));
  restore(read(data),dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.equal(dest.w.Wingman.Hull,55);
  assert.equal(dest.w.Player.Systems.Power,2);
  assert.equal(dest.w.Player.Systems.Faults[0],4);
  assert.equal(dest.w.Lasers.Team[0],2);
  data.Player.Systems[0]=99;
  assert.equal(decode(json(data)).tag,1);
});

test('a saved shield break resumes without granting a second turn or leaking into the next spawn',()=>{
  // Slot 1 is the scout in this patrol.
  const r=rig(), e=r.w.Enemies[1], b=r.brains[1];
  configure(e,1,1);
  resetShip(e,new Vec3(0,0,-1400),identity);
  b.Role=1;
  resetBrain(b,e,r.w.Player.Position);
  e.Systems.Enabled=true;
  function fly(s,ticks) {
    for(let i=0;i<ticks;i++){
      updateAI(s.w,s.brains,1/120);
      step(s.w,1/120);
    }
  }
  function load(data) {
    const d=rig();
    restore(read(data),d.w,d.brains,d.wallet,d.cargo,d.markets,d.levels,d.turret,d.pickups);
    resync(d.w,d.brains);
    return d;
  }
  hit(r.w,e,e.MaxShield/2,false);
  fly(r,100);
  const active=snapshot(r);
  assert.equal(active.Enemies[0].Breakaway,'active');
  const mid=load(active);
  assert.equal(mid.brains[1].Maneuver,11);
  assert.equal(mid.brains[1].StateTime,b.StateTime);
  fly(mid,230);
  assert.notEqual(mid.brains[1].Maneuver,11);
  const spent=snapshot(mid);
  assert.equal(spent.Enemies[0].Breakaway,'spent');
  const end=load(spent);
  fly(end,230);
  const ship=end.w.Enemies[1];
  hit(end.w,ship,ship.MaxShield/2,false);
  fly(end,90);
  assert.notEqual(end.brains[1].Maneuver,11);
  resetBrain(end.brains[1],ship,end.w.Player.Position);
  assert.equal(snapshot(end).Enemies[0].Breakaway,undefined);
  spent.Enemies[0].Breakaway='active';
  assert.equal(decode(json(spent)).tag,1);
  delete spent.Enemies[0].Breakaway;
  assert.ok(load(spent).w.Enemies[1].Alive);
});

test('a retreating raider cannot jettison its cargo twice after a save',()=>{
  const r=fixture(),dest=rig();
  r.brains[1].Jettisoned=true;
  const data=read(snapshot(r));
  restore(data,dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.equal(dest.brains[1].Jettisoned,true);
});

test('in-flight weapon effects survive saves, validate per bolt and fall back for old saves', () => {
  const source = fixture(), dest = rig();
  source.w.Lasers.ShotEffect[0] = 8;
  const data = JSON.parse(json(snapshot(source)));
  const load = () => restore(read(data),dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  load();
  assert.equal(dest.w.Lasers.ShotEffect[0], 8);
  for (const invalid of [[], [100], [8,8]]) {
    data.Lasers.ShotEffects = invalid;
    assert.equal(decode(json(data)).tag, 1);
  }
  delete data.Lasers.ShotEffects;
  load();
  assert.equal(dest.w.Lasers.ShotEffect[0], 1);
});

test('fleet response timers are optional in old saves and validated in trade runs', () => {
  const data = JSON.parse(json(snapshot(fixture())));
  assert.equal(read(data).Run.Defense, undefined);
  data.Run.Defense = {CoverReady: 21, ReserveReady: 35, VeilReady: 63.5};
  assert.deepEqual(read(data).Run.Defense, data.Run.Defense);
  for (const key of Object.keys(data.Run.Defense)) {
    const invalid = {...data.Run.Defense, [key]: -1};
    assert.equal(decode(json({...data, Run:{...data.Run, Defense:invalid}})).tag, 1);
  }
});

test('POI jobs preserve completed sites, partial readings and remote bearings in trade saves', () => {
  const data=JSON.parse(json(snapshot(fixture())));
  assert.equal(read(data).Run.Poi, undefined);
  const Poi={Done:1, WestFix:1<<4, Pinned:17};
  data.Run.Poi=Poi;
  assert.deepEqual(read(data).Run.Poi,Poi);
  for (const bad of [{Done:1<<28},{Done:1.5},{WestFix:1},{Done:1<<4},{Pinned:66},{Pinned:-1},
      {ExtraDone:[27]},{ExtraDone:[66]},{ExtraDone:[29,29]},{ExtraDone:[28.5]},{ExtraDone:'28'},
      {ExtraWestFix:[28]},{ExtraWestFix:[31,31]},{ExtraDone:[31],ExtraWestFix:[31]}]) {
    assert.equal(decode(json({...data,Run:{...data.Run,Poi:{...Poi,...bad}}})).tag,1);
  }
  data.Run.Poi={Done:1<<23,WestFix:1<<21,Pinned:21};
  assert.deepEqual(read(data).Run.Poi,data.Run.Poi);
  data.Run.Poi={Done:(1<<27)|(1<<24),WestFix:1<<25,Pinned:25};
  assert.deepEqual(read(data).Run.Poi,data.Run.Poi);
  data.Run.Poi={...Poi,ExtraDone:[28,29,30],ExtraWestFix:[31],Pinned:31};
  assert.deepEqual(read(data).Run.Poi,data.Run.Poi);
  data.Run.Poi={...Poi,ExtraDone:[28,29,30,31]};
  assert.deepEqual(read(data).Run.Poi,data.Run.Poi);
});

test('only all six confirmed Dortmond handover records allow the 120% shield in a flight save',()=>{
  const r=rig(), data=JSON.parse(json(snapshot(r)));
  const records=['dm-boje','dm-alke','dm-bremse','dm-bruecke','dm-linde','dm-strom'];
  data.Player.Status[1]=120;
  assert.equal(decode(json(data)).tag,1);
  for(const missing of records) {
    data.Run.Discovery=records.map(k=>k+(k===missing?':2':':3'));
    assert.equal(decode(json(data)).tag,1);
  }
  data.Run.Discovery=records.map(k=>k+':3');
  const dest=rig();
  restore(read(data),dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.equal(dest.w.Player.Shield,120);
  assert.equal(dest.w.Player.MaxShield,100);
  data.Player.Status[1]=120.01;
  assert.equal(decode(json(data)).tag,1);
});

test('a remote survey pin must identify a known chart site and cannot compete with a job pin',()=>{
  const data=JSON.parse(json(snapshot(fixture())));
  const Poi={Done:1<<20,WestFix:0,SurveyPin:'dm-kran'};
  data.Run.Poi=Poi;
  for(const stage of [2,3]) {
    data.Run.Discovery=['dm-kran:'+stage];
    assert.deepEqual(read(data).Run.Poi,Poi);
  }
  for(const extra of [{Poi:{...Poi,Pinned:20}},{Discovery:['dm-kran:1']},{Discovery:undefined},
                      {Poi:{...Poi,SurveyPin:'gs-zellenbunker'},Discovery:['gs-zellenbunker:3']},
                      {Poi:{...Poi,SurveyPin:123}}]) {
    assert.equal(decode(json({...data,Run:{...data.Run,...extra}})).tag,1);
  }
  data.Run.Poi={Done:1<<26,WestFix:0,SurveyPin:'bf-staffel'};
  data.Run.Discovery=['bf-gabel:3','bf-staffel:2'];
  assert.deepEqual(read(data).Run.Poi,data.Run.Poi);
  data.Run.Poi={Done:0,WestFix:0,ExtraDone:[30],SurveyPin:'ei-ventile'};
  data.Run.Discovery=['ei-ventile:2'];
  assert.deepEqual(read(data).Run.Poi,data.Run.Poi);
});

test('saved adventures require their own discoveries, a completed job and at most one ending per sector',()=>{
  const data=JSON.parse(json(snapshot(fixture()))),base={Done:0,WestFix:0};
  data.Run.Poi={...base,Adventure:0};
  assert.deepEqual(read(data).Run.Poi,data.Run.Poi);
  const invalid=bad=>assert.equal(decode(json({...data,Run:{...data.Run,Poi:{...base,...bad}}})).tag,1);
  for(const bad of [{Adventure:1},{Adventure:33},{Adventure:-1},{Adventure:'2'},{Endings:[1]},{Endings:[0]},{Endings:false}]) invalid(bad);
  data.Run.Discovery=['ei-kaja:3','ei-warte:3'];
  data.Run.Poi={...base,Adventure:19};
  assert.deepEqual(read(data).Run.Poi,data.Run.Poi);
  invalid({Endings:[19],ExtraDone:[28]});
  data.Run.Discovery.push('ei-winter:3','ei-schacht:3');
  invalid({Endings:[19]});
  for (const bad of [{Endings:[19,19]},{Endings:[19,20]},{Endings:[19],Adventure:18},{Endings:[33]}]) invalid({...bad,ExtraDone:[28,30]});
  data.Run.Poi={...base,Endings:[20],Adventure:0,ExtraDone:[30,59]};
  assert.deepEqual(read(data).Run.Poi,data.Run.Poi);
});

test('discovery stages are optional in old saves and validated in trade runs', () => {
  const data=JSON.parse(json(snapshot(fixture())));
  assert.equal(read(data).Run.Discovery, undefined);
  data.Run.Discovery=['gs-zeche-null:3','gs-herde:1'];
  assert.deepEqual(read(data).Run.Discovery,data.Run.Discovery);
  for (const bad of [['gs-zeche-null:0'],['nirgendwo:2'],['gs-herde:1','gs-herde:3'],[5],'gs-herde:1']) {
    assert.equal(decode(json({...data,Run:{...data.Run,Discovery:bad}})).tag,1,JSON.stringify(bad));
  }
  assert.equal(decode(json({...data,Run:{...data.Run,Trading:false,Discovery:['gs-herde:1']}})).tag,1);
});

test('exterior discoveries, bearings and ambushes round-trip alongside legacy saves', () => {
  const data = JSON.parse(json(snapshot(fixture())));
  assert.equal(read(data).Run.OuterFlight,undefined);
  const log = {Finds:17,Sprung:1<<7,Tracking:true,Engaged:false};
  data.Run.OuterFlight=log;
  assert.deepEqual(read(data).Run.OuterFlight,log);
  for (const change of [{Finds:1<<sectors.length},{Sprung:2},{Tracking:1},{Engaged:true}]) {
    assert.equal(decode(json({...data, Run:{...data.Run,OuterFlight:{...log,...change}}})).tag,1);
  }
});

test('legacy saves near the berth and inside overlapping Helios decks restore without damage', () => {
  const port = sectors[1].Outpost.Position;
  const near = new Vec3(port.X,port.Y,port.Z+30);
  const inside = new Vec3(port.X+7,port.Y-10,port.Z-99);
  for (const position of [near,inside]) {
    const source = rig(), dest = rig();
    source.w.Asteroids.Count = 0;
    source.w.Player.Position = position;
    source.w.Player.PrevPosition = position;
    const data = read(snapshot(source));
    restore(data,dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
    const ship = dest.w.Player;
    assert.deepEqual(ship.Position,position);
    step(dest.w,1/60);
    if (position === near) assert.deepEqual(ship.Position,position);
    else {
      assert.notDeepEqual(ship.Position,position);
      assert.deepEqual(ship.PrevPosition,ship.Position);
      assert.equal(move(forSector(1),ship.Radius,ship.Position,ship.Position,ship.Velocity),undefined);
    }
    assert.equal(ship.Hull,source.w.Player.Hull);
    assert.equal(ship.Shield,source.w.Player.Shield);
  }
});

test('loading combat wave two clears the saved Helios approach and preserves rocks in the Kestrel corridor', () => {
  const source = rig(), dest = rig();
  const field = source.w.Asteroids;
  field.Count = 2;
  const points = sectors.slice(0, 2).map(({Outpost: {Position: p}}) => [p.X, p.Y, p.Z + 350]);
  points.forEach((point, i) => {
    field.Data.set(point, i * 16);
    field.Data[i * 16 + 6] = 3;
  });
  const mission = {...run(), Trading: false, Wave: 2, Phase: 2, Spawned: 0, Patrol: []};
  const data = read(snapshot(source, mission));
  dest.w.SectorIndex = 0;
  restore(data, dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  assert.equal(dest.w.SectorIndex, 1);
  clearDockingArea(dest.w.SectorIndex, false, dest.w.Asteroids);
  assert.equal(dest.w.Asteroids.Count, 1);
  assert.deepEqual(Array.from(dest.w.Asteroids.Data.subarray(0, 3)), points[0]);
});

test('save roundtrip preserves the economy, damaged upgraded ships, combat, depleted ore, loose cargo and RNG',()=>{
  const source=fixture(),saved=read(snapshot(source)),dest=rig();
  restore(saved,dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.deepEqual(JSON.parse(json(snapshot(dest))),JSON.parse(json(snapshot(source))));
  assert.equal(dest.w.Enemies[0].Alive,false,'destroyed enemy is not resurrected');
  assert.equal(dest.w.Enemies[1].Alive,true);
  assert.equal(dest.w.Player.Hull,73);assert.equal(dest.w.Player.MaxHull,150);assert.equal(dest.w.Player.MaxShield,140);
  assert.equal(dest.w.Asteroids.Ore[0],0);assert.equal(dest.pickups[0].Quantity,1);
  for(const i of sectors.keys()) for(let j=0;j<6;j++){assert.equal(ask(dest.markets[i],j),ask(source.markets[i],j));assert.equal(bid(dest.markets[i],j),bid(source.markets[i],j));}
  for(let i=0;i<8;i++) assert.equal(random(dest.w.Rng),random(source.w.Rng));
});

test('six-, eight- and nine-sector saves preserve markets by ID and initialise added ports', () => {
  const source = fixture(), dest = rig();
  for (const size of [6, 8, 9]) {
    const old = snapshot(source);
    old.Markets = old.Markets.slice(0, size).reverse();
    const restored = read(old);
    assert.equal(restored.Run.CourseTarget, undefined);
    assert.equal(restored.Run.CourseVia, undefined);
    restore(restored, dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
    assert.deepEqual(dest.markets.slice(0, size), source.markets.slice(0, size));
    assert.deepEqual(dest.markets.slice(size), markets().slice(size));
    const duplicate = {...old, Markets: [old.Markets[1], ...old.Markets.slice(1)]};
    assert.equal(decode(json(duplicate)).tag, 1);
  }
});

test('a flight from a new port retains its selected course, market and pilot progress', () => {
  const source = rig(), dest = rig();
  const runWithCourse = {...run(), SectorId: 'wracksaum', CourseTarget: 'kaltstrom', CourseVia: 'schleierpass', Phase: 2, Patrol: [], Spawned: 0};
  Object.assign(source.w.Pilot, {Visited: (1 << 6) | (1 << 7) | 1, Relics: 1 << 7});
  assert.equal(buy(source.markets[7], source.cargo, 200, 0, 2).Ok, true);
  const saved = snapshot(source, runWithCourse);
  saved.Markets.reverse();
  const data = read(saved);
  assert.equal(data.Run.CourseTarget, 'kaltstrom');
  assert.equal(data.Run.CourseVia, 'schleierpass');
  restore(data, dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  assert.equal(dest.w.SectorIndex, 7);
  assert.equal(json(dest.w.Pilot), json(source.w.Pilot));
  assert.deepEqual(dest.markets, source.markets);
  for (const CourseTarget of ['unknown', 6]) {
    assert.equal(decode(json({...saved, Run: {...runWithCourse, CourseTarget}})).tag, 1);
  }
  for (const CourseVia of ['unknown', 'wracksaum', 'kaltstrom', 8]) {
    assert.equal(decode(json({...saved, Run: {...runWithCourse, CourseVia}})).tag, 1);
  }
  assert.equal(decode(json({...saved, Pilot: {...saved.Pilot, Visited: 1 | (1 << sectors.length)}})).tag, 1);
});

test('wreck inventories and reserve weapons are optional and validated against their original capacities', () => {
  const saved = JSON.parse(json(snapshot(fixture())));
  assert.equal(read(saved).Run.WreckSalvage, undefined);
  const stock = {Id: 'wracksaum-eskorte', Titanium: 1, Missiles: 0};
  saved.Run.WreckSalvage = [stock];
  saved.Run.SalvagedMissiles = 2;
  assert.deepEqual(read(saved).Run.WreckSalvage, [stock]);
  assert.equal(read(saved).Run.SalvagedMissiles, 2);
  for (const change of [
    {WreckSalvage: [{...stock, Id: 'unknown'}]}, {WreckSalvage: [{...stock, Missiles: 3}]},
    {WreckSalvage: [stock, stock]}, {SalvagedMissiles: 7}, {SalvagedMissiles: -1},
  ]) {
    assert.equal(decode(json({...saved, Run: {...saved.Run, ...change}})).tag, 1);
  }
});

test('recovery checkpoints are optional in old saves and validated for their equipment', () => {
  const data = snapshot(rig());
  assert.equal(read(data).Run.Recovery,undefined);
  data.Run.Recovery = {Latched:true,Progress:1.2};
  assert.deepEqual(read(data).Run.Recovery,{Latched:true,Progress:1.2});
  for (const invalid of [{Latched:false,Progress:1},{Latched:true,Progress:3},{Latched:1,Progress:0}]) {
    data.Run.Recovery = invalid;
    assert.equal(decode(json(data)).tag,1);
  }
});

test('legacy holds and freight saves restore correctly; malformed or over-capacity freight is rejected', () => {
  const data=JSON.parse(json(snapshot(fixture()))), dest=rig();
  delete data.Cargo.Freight;
  assert.equal(read(data).Cargo.Freight,undefined);
  const job={Origin:0,Destination:1,Tonnes:8,Fee:76};
  data.Cargo.Freight=job;
  restore(read(data),dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.deepEqual(dest.cargo.Freight,job);
  for(const patch of [{Fee:760},{Destination:5},{Origin:1},{Tonnes:16},{Tonnes:24,Fee:172}]) {
    data.Cargo.Freight={...job,...patch};
    assert.equal(decode(json(data)).tag,1);
  }
});

test('line freight keeps its line and good through a save; a changed line or fee is refused', () => {
  const data=JSON.parse(json(snapshot(fixture()))), dest=rig();
  const job={Origin:0,Destination:1,Tonnes:8,Fee:228,Load:{Line:'Erzlinie',Good:1}};
  data.Cargo.Freight=job;
  restore(read(data),dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.deepEqual(dest.cargo.Freight,job);
  for(const patch of [{Fee:76},{Load:{Line:'Südlinie',Good:1}},{Load:{Line:'Erzlinie',Good:5}}]) {
    data.Cargo.Freight={...job,...patch};
    assert.equal(decode(json(data)).tag,1,JSON.stringify(patch));
  }
});

test('shadow freight keeps its fixer and good through a save; a changed fixer, good or fee is refused', () => {
  const data=JSON.parse(json(snapshot(fixture()))), dest=rig();
  const job={Origin:7,Destination:5,Tonnes:8,Fee:472,Load:{Line:'Schattenfracht Karst',Good:2}};
  data.Cargo.Freight=job;
  restore(read(data),dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.deepEqual(dest.cargo.Freight,job);
  for(const patch of [{Fee:354},{Load:{Line:'Schattenfracht Kipper',Good:2}},{Load:{Line:'Schattenfracht Karst',Good:5}},{Destination:9}]) {
    data.Cargo.Freight={...job,...patch};
    assert.equal(decode(json(data)).tag,1,JSON.stringify(patch));
  }
});

test('old saves fly the cutter; the fleet, kit, large hold and damaged ship survive a reload', () => {
  const data = snapshot(fixture());
  const restored = rig();
  const load = () => restore(read(data),restored.w,restored.brains,restored.wallet,restored.cargo,restored.markets,restored.levels,restored.turret,restored.pickups);
  load();
  assert.equal(restored.w.Player.CruiseSpeed, 60);
  assert.equal(restored.w.Player.ShieldRechargeDelay, 3.5);
  data.Run.Fleet = {Active:1,Owned:3,Kit:1,Kits:3};
  data.Cargo.Capacity=56;
  data.Cargo.Quantities[1]=45;
  load();
  assert.equal(restored.w.Player.CruiseSpeed, 60, '48 base plus 12 from the courier kit');
  assert.ok(Math.abs(restored.w.Player.LaserDamage - 13.8) < 1e-9, '12 base with a level-one laser');
  assert.equal(restored.w.Player.Hull, 73);
  assert.equal(restored.cargo.Quantities[1], 45);
  for (const patch of [{Active:2},{Active:12},{Kit:2},{Owned:3.5},{Kits:2}]) {
    const bad=JSON.parse(json(data));
    Object.assign(bad.Run.Fleet,patch);
    assert.equal(decode(json(bad)).tag,1);
  }
  data.Run.Fleet = {Active:1,Owned:3,Kit:3,Kits:11};
  data.Player.Status[2] = 0.75;
  load();
  assert.equal(restored.w.Player.ShieldRechargeDelay, 2);
  assert.equal(restored.w.Player.ShieldDelay, 0.75);
});

test('the DAA hangar restores its four guns and speed without persisting the start code', () => {
  const data = snapshot(rig(), {...run(), Fleet: startFleet(4, 'DAAone')});
  assert.ok(!json(data).includes('DAAone'));
  data.Cargo.Capacity = 16;
  const saved = read(data), dest = rig();
  restore(saved, dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  assert.equal(dest.w.Player.IsDaaFrigate, true);
  assert.equal(dest.w.Player.CruiseSpeed, 165);
  assert.equal(dest.w.Player.BoostSpeed, 150);
  assert.equal(dest.cargo.Capacity, 16);
});

test('a Khar-Vulkath resumes with its throwers, adaptive hull and lance bolts in flight', () => {
  const source = rig();
  const data = snapshot(source, {...run(), Fleet: startFleet(6, '')});
  data.Cargo.Capacity = 8;
  laser(source.w.Lasers, 0, 0, -30, 0, 0, -520, 0, 0, 0, 1, 38.5, 0);
  source.w.Lasers.ShotEffect[0] = 22;
  data.Lasers = snapshot(source).Lasers;
  const saved = read(data), dest = rig();
  restore(saved, dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  assert.equal(dest.w.Player.IsKhar, true);
  assert.deepEqual([dest.w.Player.MaxHull, dest.w.Player.MaxShield, dest.w.Player.ShotEffect], [240, 170, 21]);
  assert.equal(dest.w.Lasers.ShotEffect[0], 22);
  for (const [effect, rejected] of [[25, 1], [26, 0], [27, 1]]) {
    data.Lasers.ShotEffects[0] = effect;
    assert.equal(decode(json(data)).tag, rejected, `effect ${effect}`);
  }
});

test('a Zhir-Ikath resumes with all six blades back between its jaws', () => {
  const source = rig();
  // Der leichte Rumpf trägt weniger als der Kutter der Vorlage.
  Object.assign(source.w.Player, {Hull: 55, Shield: 60});
  const data = snapshot(source, {...run(), Fleet: startFleet(7, '')});
  data.Cargo.Capacity = 8;
  laser(source.w.Lasers, 0, 0, -30, 0, 0, -442, 0, 0, 0, 1, 26, 0);
  laser(source.w.Lasers, 0, 0, -60, 0, 0, -520, 0, 0, 0, 1, 13, 0);
  source.w.Lasers.ShotEffect[0] = 24;
  source.w.Lasers.Leg[0] = 2;
  data.Lasers = snapshot(source).Lasers;
  const saved = read(data), dest = rig();
  dest.w.Lasers.Leg.fill(1);
  dest.w.Lasers.Cuts.fill(3);
  restore(saved, dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  const p = dest.w.Player;
  assert.equal(p.IsZhir, true);
  assert.deepEqual([p.MaxHull, p.MaxShield, p.ShotEffect], [60, 80, 24]);
  assert.equal(dest.w.Lasers.Count, 1, 'nur der gewöhnliche Bolzen fliegt weiter');
  assert.deepEqual([dest.w.Lasers.ShotEffect[0], dest.w.Lasers.Leg[0], dest.w.Lasers.Cuts[0]], [1, 0, 0]);
  assert.equal(heldBlades(dest.w, p, 0), 6);
});

test('a Skir-Uzath resumes with its stinger sheathed at the tail', () => {
  const source = rig();
  Object.assign(source.w.Player, {Hull: 60, Shield: 50});
  const data = snapshot(source, {...run(), Fleet: startFleet(9, '')});
  data.Cargo.Capacity = 8;
  const saved = read(data), dest = rig();
  restore(saved, dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  const p = dest.w.Player;
  assert.deepEqual([p.MaxHull, p.MaxShield, p.ShotEffect, p.Skir.Stage, p.Skir.Prey], [75, 70, 25, 0, -1]);
});

test('a Nesh-Arakath resumes with folded legs and a full stock of nets', () => {
  const source = rig();
  Object.assign(source.w.Player, {Hull: 90, Shield: 50});
  const data = snapshot(source, {...run(), Fleet: startFleet(10, '')});
  data.Cargo.Capacity = 8;
  const saved = read(data), dest = rig();
  restore(saved, dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  const p = dest.w.Player;
  assert.deepEqual([p.MaxHull, p.MaxShield, p.ShotEffect, p.Nesh.Leg, p.Nesh.Stock], [140, 130, 26, 0, 3]);
});

test('a Vrak-Ghulath resumes with the pods on its back, forged ones are refused', () => {
  const source = rig(), pod = { Seat: 2, Strength: 21.5, Full: 50.2 };
  Object.assign(source.w.Player, {Hull: 90, Shield: 50});
  const data = snapshot(source, {...run(), Fleet: startFleet(11, '')});
  data.Cargo.Capacity = 8;
  data.Pods = [pod];
  const saved = read(data), dest = rig();
  restore(saved, dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  const p = dest.w.Player;
  assert.deepEqual([p.MaxHull, p.MaxShield, p.ShotEffect, p.Vrak.Stage], [190, 110, 28, 0]);
  assert.deepEqual(captives(p.Vrak).map(x => ({ ...x })), [pod]);
  assert.deepEqual(read(snapshot(dest, {...run(), Fleet: startFleet(11, '')})).Pods, [pod]);

  for (const forged of [[{ ...pod, Seat: 3 }], [pod, pod], [{ ...pod, Strength: 60 }], [{ ...pod, Full: 9000, Strength: 1 }], [{ ...pod, Seat: 0.5 }]])
    assert.equal(decode(json({ ...data, Pods: forged })).tag, 1, JSON.stringify(forged));
  assert.equal(decode(json({ ...data, Run: { ...data.Run, Fleet: startFleet(10, '') } })).tag, 1, 'nur sie trägt Kapseln');
});

test('the four DAA turrets persist independently of the shop turret and reset for legacy saves', () => {
  const data = snapshot(rig(), {...run(), Fleet: startFleet(4, 'DAAone')});
  data.Cargo.Capacity = 16;
  const legacy = read(data);
  data.DaaTurrets = Array.from({length: 4}, (_, i) =>
    captureTurret(Object.assign(turret(), {Cooldown: .05*(i+1), LastBarrel: i%2, Target: i})));
  const heads = Array.from({length: 4}, () => turret());
  const saved = read(data);
  restoreBattery(heads, saved);
  assert.equal(saved.Wallet.TurretOwned, false);
  assert.deepEqual(heads.map(captureTurret), data.DaaTurrets);
  restoreBattery(heads, legacy);
  assert.deepEqual(heads, Array.from({length: 4}, () => turret()));
  const other = snapshot(rig(), {...run(), Fleet: startFleet(0, '')});
  other.DaaTurrets = data.DaaTurrets;
  assert.equal(decode(json(other)).tag, 1);
  data.DaaTurrets[3].Cooldown = -1;
  assert.equal(decode(json(data)).tag, 1);
  data.DaaTurrets.pop();
  assert.equal(decode(json(data)).tag, 1);
});

test('the Sozialraupe saves a full 144 t hold and three independent roof turrets', () => {
  const data = snapshot(rig(), {...run(), Fleet: startFleet(5, '')});
  data.Cargo.Capacity = 144;
  data.Cargo.Quantities[1] = 144;
  data.DaaTurrets = Array.from({length: 3}, (_, i) => captureTurret(Object.assign(turret(), {Target: i})));
  const dest = rig(), saved = read(data);
  restore(saved, dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  assert.equal(dest.w.Player.IsRaupe, true);
  assert.equal(dest.w.Player.CruiseSpeed, 36);
  assert.equal(dest.cargo.Quantities[1], 144);
  const heads = Array.from({length: 3}, () => turret());
  restoreBattery(heads, saved);
  assert.deepEqual(heads.map(h => h.Target), [0, 1, 2]);
  data.DaaTurrets.push(captureTurret(turret()));
  assert.equal(decode(json(data)).tag, 1);
});

test('combat saves keep the selected and purchased hulls and restore the fitted hull', () => {
  const source = rig(), dest = rig();
  const mission = {...run(), Trading: false, SectorId: sectors[0].Id, Phase: 0, Spawned: 0, Patrol: []};
  const data = snapshot(source, mission);
  data.Run.Fleet = {Active: 2, Owned: (1 << 2) | (1 << 3), Kit: 0, Kits: 1};
  data.Player.Status[0] = 65;
  data.Player.Status[1] = 85;
  data.Cargo.Capacity = 8;
  const saved = read(data);
  assert.deepEqual(saved.Run.Fleet, data.Run.Fleet);
  restore(saved, dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  assert.equal(dest.w.Player.CruiseSpeed, 82);
  assert.equal(dest.cargo.Capacity, 8);
  data.Run.Fleet.Owned = 1 << 3;
  assert.equal(decode(json(data)).tag, 1);
});

test('old 100/100 hulls migrate once, retaining relative damage and the exact research and upgrade limits', () => {
  const data = snapshot(fixture(), {...run(), Fleet:startFleet(1,'')});
  data.Cargo.Capacity = 32;
  data.Research = {LabInstalled:true,Unlocked:(1<<5)|(1<<6)|(1<<7)};
  delete data.HullProfiles;
  delete data.ModuleShares;
  data.Player.Status[0] = 77.5;
  data.Player.Status[1] = 150;
  const migrated = read(data);
  assert.deepEqual(migrated.Player.Status.slice(0,2), [137,181]);
  const saved = read(migrated), dest = rig();
  restore(saved,dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  const ship = dest.w.Player;
  assert.deepEqual([ship.Hull,ship.Shield,ship.MaxHull,ship.MaxShield], [137,181,274,181]);
  assert.equal(ship.ShieldRate,16);
  for (const [h,s] of [[275,181],[274,182]]) {
    saved.Player.Status[0] = h;
    saved.Player.Status[1] = s;
    assert.equal(decode(json(saved)).tag,1);
  }
  data.Player.Status[0] = 156;
  assert.equal(decode(json(data)).tag,1);
});

test('saves with flat module points convert to hull shares once and keep their former limits', () => {
  const data = snapshot(fixture(), {...run(), Fleet:startFleet(1,'')});
  data.Cargo.Capacity = 32;
  data.Research = {LabInstalled:true,Unlocked:(1<<5)|(1<<6)|(1<<7)};
  delete data.ModuleShares;
  // Damals 160/80 am Lastkahn, dazu je eine Modulstufe, Panzer und Spulen: 215 Hülle, 130 Schild.
  data.Player.Status[0] = 107.5;
  data.Player.Status[1] = 65;
  const converted = read(data);
  assert.deepEqual(converted.Player.Status.slice(0,2), [137,90.5]);
  assert.deepEqual([converted.HullProfiles,converted.ModuleShares], [true,true]);
  assert.deepEqual(read(converted).Player.Status, converted.Player.Status);
  for (const [i,value] of [[0,216],[1,131]]) {
    const bad = structuredClone(data);
    bad.Player.Status[i] = value;
    assert.equal(decode(json(bad)).tag,1);
  }
  assert.equal(decode(json({...data,ModuleShares:false})).tag,1);
  // Ein voller Sperber von früher bleibt voll, obwohl seine Grundwerte gesunken sind.
  const sparrow = snapshot(rig(), {...run(), Fleet:startFleet(2,'')});
  sparrow.Cargo.Capacity = 8;
  delete sparrow.ModuleShares;
  sparrow.Player.Status[0] = 80;
  sparrow.Player.Status[1] = 110;
  assert.deepEqual(read(sparrow).Player.Status.slice(0,2), [65,85]);
});

test('a borrowed bomber and its parked ship have separate limits through migration and reload', () => {
  const data = snapshot(rig(), {...run(),Fleet:startFleet(5,'')});
  data.Cargo.Capacity = 144;
  data.Run.Blockade = Object.assign(newBlockade(),{Started:true,BomberReady:true});
  data.Run.Sortie = Object.assign(newSortie(),{Role:1,ParkedHull:75,ParkedShield:50});
  delete data.HullProfiles;
  delete data.ModuleShares;
  const saved = read(data), dest = rig();
  assert.deepEqual([saved.Run.Sortie.ParkedHull,saved.Run.Sortie.ParkedShield], [195,60]);
  restore(saved,dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.deepEqual([dest.w.Player.MaxHull,dest.w.Player.MaxShield], [100,100]);
  saved.Player.Status[0] = 101;
  assert.equal(decode(json(saved)).tag,1);
  saved.Player.Status[0] = 100;
  saved.Run.Sortie.ParkedHull = 261;
  assert.equal(decode(json(saved)).tag,1);
});

test('the trade campaign accepts legacy saves and restores a launched torpedo without granting a free shot', () => {
  const data=snapshot(rig());
  assert.equal(read(data).Run.Sortie,undefined);
  data.Run.Blockade=Object.assign(newBlockade(),{Started:true,BomberReady:true});
  data.Run.Sortie=Object.assign(newSortie(),{Role:1,Ammo:1,Flight:.7,ParkedHull:73,ParkedShield:32,
    Launch:new Vec3(cruiser.X,cruiser.Y,cruiser.Z+230)});
  const saved=read(data);
  assert.equal(saved.Run.Sortie.Flight,.7);
  assert.equal(saved.Run.Sortie.Ammo,1);
  assert.equal(saved.Run.Sortie.ParkedHull,73);
  for(const invalid of [{Flight:1.1},{Role:0},{Hits:2},{Guns:[-1,32]},{Launch:{X:0,Y:0,Z:700}}]) {
    const bad=structuredClone(saved);Object.assign(bad.Run.Sortie,invalid);
    assert.equal(decode(json(bad)).tag,1);
  }
  const combat=structuredClone(saved);combat.Run.Trading=false;
  assert.equal(decode(json(combat)).tag,1);
});

test('the talk with Claire is optional and rejects unknown pages, impossible contacts or a pilot who was never rescued',()=>{
  const data=JSON.parse(json(snapshot(fixture())));
  assert.equal(read(data).Run.Dialogue,undefined);
  const crew=makeCrew();
  Object.assign(crew,{Home:'outer-belt',Rescued:true});
  crew.Members[0].XP=0;
  data.Run.Crew=JSON.parse(JSON.stringify(crew));
  data.Run.Dialogue={Page:'silex',Contact:'cut'};
  assert.deepEqual(read(data).Run.Dialogue,data.Run.Dialogue);
  for (const bad of [{Page:'silex',Contact:'voss'}, {Page:'silex',Contact:''}, {Page:'unknown',Contact:'claire'},
    {Page:'silex',Contact:5}, {}, 1]){
    data.Run.Dialogue=bad;
    assert.equal(decode(json(data)).tag,1);
  }
  data.Run.Dialogue={Page:'silex',Contact:'cut'};
  delete data.Run.Crew.Rescued;
  assert.equal(decode(json(data)).tag,1);
});

test('dock contact history survives a round trip and is optional for older flights',()=>{
  const data=JSON.parse(json(snapshot(fixture())));
  delete data.Run.HeardContacts;
  assert.equal(read(data).Run.HeardContacts,undefined);
  data.Run.HeardContacts=(1<<7)|1;
  assert.equal(read(data).Run.HeardContacts,129);
  data.Run.HeardContacts |= (1<<12) | (1<<17);
  assert.equal(read(data).Run.HeardContacts,(1<<17)+(1<<12)+129);
  data.Run.HeardContacts=1<<29;
  assert.equal(read(data).Run.HeardContacts,1<<29);
  for(const invalid of [-1,1<<30,0.5,'1']){
    data.Run.HeardContacts=invalid;
    assert.equal(decode(json(data)).tag,1);
  }
});

test('flight school checkpoints fit their sector and live target; old games stay outside the lesson',()=>{
  const saved=JSON.parse(json(snapshot(rig())));
  Object.assign(saved.Run,{SectorId:'outer-belt',Phase:2,Spawned:0,Patrol:[]});
  assert.equal(read(saved).Run.School,undefined);
  saved.Run.School={Step:1,PaidTargets:0};
  assert.deepEqual(read(saved).Run.School,{Step:1,PaidTargets:0});
  for(const invalid of [{Step:3,PaidTargets:0},{Step:9,PaidTargets:0},{Step:2,PaidTargets:3}]){
    const bad=structuredClone(saved);bad.Run.School=invalid;
    assert.equal(decode(json(bad)).tag,1);
  }
  saved.Run.SectorId='slag-refinery';
  assert.equal(decode(json(saved)).tag,1);
  saved.Run.School={Step:0,PaidTargets:2};
  assert.equal(read(saved).Run.School.PaidTargets,2);
});

test('stack, scan history, extra hold and consumed rescues survive a save; legacy data migrates',()=>{
  const source=fixture(), dest=rig();
  Object.assign(source.w.Pilot,{Visited:63, Relics:63, Rescues:2, PulseCooldown:17, PulseTime:0, BypassCooldown:9});
  source.w.Pilot.Levels.set([3,3,3]); source.cargo.Capacity=48;
  const data=read(snapshot(source));
  restore(data,dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.equal(dest.w.Pilot.Rescues,2);
  assert.equal(dest.cargo.Capacity,48);
  assert.ok(Math.abs(dest.w.Player.LaserDamage-14.76)<1e-9);
  const bad=structuredClone(data); bad.Pilot.Visited=1; bad.Pilot.Relics=0;
  assert.equal(decode(json(bad)).tag,1);
  const old=JSON.parse(json(snapshot(fixture()))); delete old.Pilot; delete old.Lasers.Piercing;
  restore(read(old),dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.equal(dest.w.Pilot.Visited,3);
  assert.equal(dest.w.Pilot.Rescues,0);
  assert.equal(dest.w.Player.CruiseSpeed,60);
});

test('decode rejects malformed, incompatible or inconsistent data before a live restore can happen',()=>{
  const base=JSON.parse(json(snapshot(fixture())));
  const corruptions=[
    s=>s.Version=2,s=>delete s.Player,s=>s.Wallet.Credits=-1,s=>s.Wallet.Credits='200',s=>s.Run.Trading='true',
    s=>s.Cargo.Quantities[2]=40,s=>s.Cargo.Capacity=17,s=>s.Cargo.AvgCost[0]=null,s=>s.Upgrades=[0,9,0],
    s=>s.Markets[0].Stocks[2]=30,s=>s.Markets[0].SectorId='unknown',s=>s.Markets.shift(),
    s=>s.Player.Rotation=[0,0,0,0],s=>s.Player.Position[0]=null,s=>s.Player.Status[0]=0,
    s=>s.Enemies.push(s.Enemies[0]),s=>s.Enemies[0].Index=4,s=>s.Enemies[0].Role=4,s=>s.Enemies[0].Ship.Status[0]=9999,
    s=>s.Run.Phase=2,s=>s.Run.Spawned=0,s=>s.Run.Docked=true,s=>s.Run.Completed=true,s=>s.Run.SectorId='missing',
    s=>s.Asteroids.Data.pop(),s=>s.Asteroids.Variants[0]=8,s=>s.Asteroids.Ore[0]=3,
    s=>s.Lasers.Teams[0]=9,s=>s.Pickups[0].Quantity=3,s=>s.RandomState=0,s=>s.Settings.Sensitivity=100,
    s=>s.Pickups=Array(97).fill(s.Pickups[0]),s=>s.Enemies=Array(17).fill(s.Enemies[0]),
  ];
  for(const change of corruptions){const value=structuredClone(base);change(value);assert.equal(decode(json(value)).tag,1,change.toString());}
  for(const invalid of ['','null','{broken','[]','{}',' '.repeat(2000001)]) assert.equal(decode(invalid).tag,1);
});

test('saved player controls release held weapons and steering without changing throttle or momentum',()=>{
  const source=fixture();source.w.Player.Controls.Pitch=1;source.w.Player.Controls.Fire=true;source.w.Player.Controls.Boost=true;
  source.w.Player.Boost=.7;source.w.Player.PitchRate=.4;
  const saved=read(snapshot(source)),dest=rig();restore(saved,dest.w,dest.brains,dest.wallet,dest.cargo,dest.markets,dest.levels,dest.turret,dest.pickups);
  assert.equal(dest.w.Player.Controls.Fire,false);assert.equal(dest.w.Player.Controls.Boost,false);assert.equal(dest.w.Player.Controls.Pitch,0);
  assert.equal(dest.w.Player.Controls.Throttle,.4);assert.equal(dest.w.Player.PitchRate,.4);assert.equal(dest.w.Player.Boost,.7);
});

test('ordinary simulation snapshots, quiet trading and all combat mission phases are valid',()=>{
  const r=fixture();for(let i=0;i<240;i++)step(r.w,1/120);
  read(snapshot(r));
  const empty=rig();empty.w.Enemies.forEach(e=>e.Alive=false);
  read(snapshot(empty,{...run(),SectorId:'outer-belt',Phase:2,Spawned:0,Patrol:[]}));
  for(let wave=0;wave<=6;wave++){
    // Resolve sector order from the engine's markets rather than relying on labels.
    const sector=empty.markets[Math.max(0,wave-1)].SectorId;
    const state={...run(),Trading:false,SectorId:sector,Wave:wave,Phase:0,Spawned:0,Patrol:[]};
    read(snapshot(empty,state));
    if(wave>0)read(snapshot(empty,{...state,Phase:2}));
  }
});

test('saves from before the supply chains keep six goods and the new goods start on their rest stock', () => {
  const r = fixture(), data = JSON.parse(json(snapshot(r)));
  assert.equal(data.Cargo.Quantities.length, 13);
  assert.equal(data.Markets[0].Stocks.length, 13);
  data.Cargo.Quantities = data.Cargo.Quantities.slice(0, 6);
  data.Cargo.AvgCost = data.Cargo.AvgCost.slice(0, 6);
  for (const market of data.Markets) market.Stocks = market.Stocks.slice(0, 6);
  data.Markets[0].Stocks[1] = 3;
  const dest = rig(), fresh = markets();
  restore(read(data), dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  assert.equal(dest.cargo.Quantities[1], 8);
  assert.deepEqual(Array.from(dest.cargo.Quantities.slice(6)), [0, 0, 0, 0, 0, 0, 0]);
  assert.equal(dest.markets[0].Entries[1].Stock, 3);
  for (let i = 6; i < 13; i++) assert.equal(dest.markets[2].Entries[i].Stock, fresh[2].Entries[i].Stock);
  for (const length of [5, 7, 12, 14]) {
    const bad = JSON.parse(json(data));
    bad.Cargo.Quantities = Array.from({ length }, () => 0);
    bad.Cargo.AvgCost = Array.from({ length }, () => 0);
    assert.equal(decode(json(bad)).tag, 1, `cargo with ${length} goods`);
    const market = JSON.parse(json(data));
    market.Markets[0].Stocks = Array.from({ length }, () => 1);
    assert.equal(decode(json(market)).tag, 1, `market with ${length} goods`);
  }
});

test('rations and electronics in the hold survive a save with their purchase cost', () => {
  const r = fixture(), drift = r.markets[2], relay = r.markets[4];
  r.wallet.Credits += buy(drift, r.cargo, r.wallet.Credits, 6, 3).CreditsDelta;
  r.wallet.Credits += buy(relay, r.cargo, r.wallet.Credits, 11, 2).CreditsDelta;
  assert.deepEqual([r.cargo.Quantities[6], r.cargo.Quantities[11]], [3, 2]);
  const dest = rig();
  restore(read(snapshot(r)), dest.w, dest.brains, dest.wallet, dest.cargo, dest.markets, dest.levels, dest.turret, dest.pickups);
  assert.deepEqual([dest.cargo.Quantities[6], dest.cargo.Quantities[11]], [3, 2]);
  assert.equal(dest.cargo.AvgCost[6], r.cargo.AvgCost[6]);
  assert.equal(dest.cargo.AvgCost[11], r.cargo.AvgCost[11]);
  assert.equal(dest.markets[2].Entries[6].Stock, drift.Entries[6].Stock);
  assert.equal(dest.markets[4].Entries[11].Stock, relay.Entries[11].Stock);
});

import { SupplyChains_create as createEconomy, SupplyChains_turnover as turnover, SupplyChains_blockLine as blockLine,
  SupplyChains_calm as calm } from '../../build/Game/Economy/SupplyChains.js';

test('the supply-chain state survives a save and broken states are refused', () => {
  const r = fixture(), economy = createEconomy(r.markets.length);
  turnover(economy, blockLine('Erzlinie', calm), r.markets);
  economy.Clock = 75.5;
  const data = JSON.parse(json(snapshot(r, {...run(), Economy: economy})));
  const saved = read(data).Run.Economy;
  assert.equal(saved.Turnovers, 1);
  assert.equal(saved.Clock, 75.5);
  assert.deepEqual(Array.from(saved.Fractions[1]), Array.from(economy.Fractions[1]));
  for (const patch of [e => e.Clock = 240, e => e.Fractions[1][1] = -0.1, e => e.Strike = [true], e => e.NotCount[0] = 'x']) {
    const bad = JSON.parse(JSON.stringify(data));
    patch(bad.Run.Economy);
    assert.equal(decode(JSON.stringify(bad)).tag, 1, String(patch));
  }
  delete data.Run.Economy;
  read(data);
});

import { Situations_create as createSituations, Situations_prepare as prepareSituation,
  Situations_step as situationStep } from '../../build/Game/Missions/Situations.js';

test('a running situation survives a save; stage-two economies load without one', () => {
  const r = fixture(), economy = createSituations(r.markets.length, 4711);
  economy.Situations = [prepareSituation(economy, 1)];
  situationStep(economy, false, r.markets, false);
  situationStep(economy, false, r.markets, false);
  const data = JSON.parse(json(snapshot(r, {...run(), Economy: economy})));
  const saved = read(data).Run.Economy;
  assert.equal(saved.Seed, economy.Seed);
  assert.deepEqual([saved.Situations[0].Kind, saved.Situations[0].Rumour, saved.Situations[0].Elapsed], [1, 0, 1]);
  assert.equal(saved.Chronicle[0], economy.Chronicle[0]);
  for (const patch of [e => e.Situations[0].Kind = 12, e => e.Situations[0].Elapsed = 4, e => e.Seed = 0]) {
    const bad = JSON.parse(JSON.stringify(data));
    patch(bad.Run.Economy);
    assert.equal(decode(JSON.stringify(bad)).tag, 1, String(patch));
  }
  const old = JSON.parse(JSON.stringify(data));
  for (const key of ['Seed', 'Situations', 'LastEnded', 'SupplyLevels', 'Chronicle']) delete old.Run.Economy[key];
  assert.equal(decode(JSON.stringify(old)).tag, 0, 'a stage-two economy still loads');
});
