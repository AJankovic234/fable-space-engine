import test from 'node:test';
import assert from 'node:assert/strict';
import { createScenario, createExercise, setPersonality } from '../../build/Game/Training/Duel.js';
import { AI_raid as raid, AI_resync as resync, AI_reset as reset } from '../../build/Game/Combat/AI.js';
import { campaign } from '../../build/Game/Combat/PilotPersonality.js';
import { step as physics } from '../../build/Engine/Physics/Physics.js';
import { update as tactics } from '../../build/Game/Training/DuelTactics.js';
import { targetPanel } from '../../build/UI/Hud/HudContacts.js';
import { TradeSystem_createCargo as cargo } from '../../build/Game/Economy/TradeSystem.js';
import { Vec3, QuatModule_lookRotation as look } from '../../build/Engine/Math/Math3D.js';

const dt=1/120, point=(x,z)=>new Vec3(x,8000,z), zero=new Vec3(0,0,0);
const aggressive=1,cautious=2,loyal=3,opportunistic=4;
function flight(kind,style=0,skill=1){
  const s=createScenario(-1,skill,true,true,style,false);
  setPersonality(s,kind);
  const w=s.World, brains=s.Brains, p=w.Player, [ship,mate]=w.Enemies, brain=brains[0];
  const hold=cargo(16);
  p.Position=p.PrevPosition=point(0,0);
  p.Shield=0;
  p.ShieldDelay=10;
  p.Controls.Throttle=0;
  p.Velocity=zero;
  ship.Position=ship.PrevPosition=point(0,-300);
  mate.Position=mate.PrevPosition=point(150,-280);
  for(const e of w.Enemies){
    e.Rotation=e.PrevRotation=look(new Vec3(0,0,1),new Vec3(0,1,0));
    e.Velocity=zero;
  }
  mate.Shield=0;
  mate.Hull=mate.MaxHull*0.65;
  mate.ShieldDelay=10;
  brains[1].HealthAtEntry=mate.Hull;
  const fly=(frames,moving=false,raiding=false)=>{
    for(let i=0;i<frames;i++){
      if (raiding) raid(w,brains,hold,dt);
      else tactics(s.Tactics,w,brains,s.Weapons.Rack,dt);
      if(moving) physics(w,dt); else w.Time+=dt;
    }
  };
  const status=()=>{
    const text=[];
    targetPanel({save(){},restore(){},fillRect(){},fillText(t){text.push(t);}},
      {X:0,Y:0,W:220,H:104},ship,brain,300,0,false);
    return text.at(-1);
  };
  return {s,w,p,ship,mate,brain,brains,fly,status};
}

test('the same approach produces four actual courses at equal skill with unchanged hardware',()=>{
  const labels=['GREIFT DIREKT AN','DREHT SEITLICH AB','SCHIRMT PARTNER AB','NUTZT LÜCKE'];
  for(const style of [0,6]){
    const shots=[aggressive,cautious,loyal,opportunistic].map(kind=>flight(kind,style));
    for(const [i,s] of shots.entries()){
      s.fly(70);
      assert.equal(s.status(),labels[i]);
      assert.equal(s.brain.Skill,shots[0].brain.Skill);
      assert.ok(s.brains.every(b=>b.Personality.Kind===i+1));
      for(const field of ['MaxHull','MaxShield','CruiseSpeed','BoostSpeed','LaserDamage','FireInterval'])
        assert.equal(s.ship[field],shots[0].ship[field],field);
      s.fly(115,true);
      assert.equal(s.ship.Controls.Fire,false);
    }
    const [rush,avoid,screen,flank]=shots.map(s=>s.ship.Position);
    assert.ok(Math.abs(rush.X)<0.1 && rush.Z>avoid.Z+1);
    assert.ok(avoid.X < -3 && flank.X>1 && screen.X>flank.X+1);
  }
});

test('a joint attack keeps the flank orders for all four personalities',()=>{
  for(const kind of [aggressive,cautious,loyal,opportunistic]){
    const s=flight(kind);
    s.mate.Hull=s.mate.MaxHull;
    s.mate.Shield=s.mate.MaxShield;
    s.fly(70);
    assert.equal(s.status(),'ZANGE');
    assert.equal(s.brain.Personality.Move,0);
  }
});

test('loyal pilots follow the wounded side and release on recovery or loss',()=>{
  for(const sign of [-1,1]){
    const {mate,brain,ship,fly}=flight(loyal);
    mate.Position=point(sign*150,-280);
    fly(70);
    assert.equal(brain.Personality.Mate,1);
    assert.ok(ship.Controls.Yaw*sign>0.5);
    if(sign>0) mate.Alive=false;
    else {mate.Shield=mate.MaxShield;mate.Hull=mate.MaxHull;}
    fly(6);
    assert.equal(brain.Personality.Move,0);
    assert.equal(brain.Personality.Mate,-1);
  }
});

test('opportunists react to real openings and lose their read on repair or sensor loss',()=>{
  for(const part of [0,1]){
    const {p,ship,brain,fly}=flight(opportunistic);
    p.Shield=p.MaxShield;
    p.Systems.Focus=[0,part];
    fly(70,false,true);
    assert.equal(brain.Personality.Move,0);
    p.Systems.Faults[part]=3;
    fly(70,false,true);
    assert.equal(brain.Personality.Move,opportunistic);
    if(part===0) p.Systems.Faults[part]=0;
    else ship.Systems.Faults[5]=2;
    fly(6,false,true);
    assert.equal(brain.Personality.Move,0);
  }
});

test('skill controls the reaction delay and a cautious pilot has a recovery window',()=>{
  const novice=flight(cautious,0,0), ace=flight(cautious,0,2);
  // Keep the player out of the aiming cone that makes an ace dodge.
  for(const s of [novice,ace]){
    s.ship.Shield=0.4*s.ship.MaxShield;
    s.p.Rotation=s.ship.Rotation;
    s.fly(38);
  }
  assert.equal(ace.brain.Personality.Move,cautious);
  assert.equal(novice.brain.Personality.Move,0);
  novice.fly(40);
  assert.equal(novice.brain.Personality.Move,cautious);
  novice.fly(170);
  assert.equal(novice.brain.Personality.Move,0);
  assert.ok(novice.brain.Personality.Ready>novice.w.Time);
});

test('campaign placement is stable across load, and drills, heavy ships and reset pilots are neutral',()=>{
  const {w,ship,brain,brains,fly}=flight(aggressive);
  fly(70);
  assert.equal(brain.Personality.Move,aggressive);
  const seen=new Set();
  for(let sector=0;sector<4;sector++){
    w.SectorIndex=sector;
    campaign(brain.Personality,brain.Role,sector,0);
    const kind=brain.Personality.Kind;
    seen.add(kind);
    reset(brain,ship,ship.Position);
    assert.equal(brain.Personality.Kind,0);
    resync(w,brains);
    assert.equal(brain.Personality.Kind,kind);
    assert.equal(brain.Personality.Move,0);
    assert.equal(brain.Personality.Ready,0);
  }
  assert.equal(seen.size,4);
  for(const role of [0,2,3,4,5]){
    campaign(brain.Personality,role,1,1);
    assert.equal(brain.Personality.Kind!==0,role===5);
  }
  const drill=createExercise(-1,2);
  setPersonality(drill,aggressive);
  assert.ok(drill.Brains.every(b=>b.Personality.Kind===0));
  const fallback=flight(99);
  assert.equal(fallback.brain.Personality.Kind,0);
});
