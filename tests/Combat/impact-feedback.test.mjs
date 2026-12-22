import test from 'node:test';
import assert from 'node:assert/strict';
import {
  WorldModule_create as create,
  WorldModule_reset as reset
} from '../../build/Engine/Physics/SimulationWorld.js';
import { hitShip as hit } from '../../build/Game/Combat/Damage.js';
import { step } from '../../build/Engine/Physics/Physics.js';
import { Vec3, QuatModule_fromAxisAngle as rotate } from '../../build/Engine/Math/Math3D.js';
import { nearMiss, passPan } from '../../build/Game/Combat/CombatFeedback.js';
import {
  HudModule_create as hudFor, HudModule_drawPlayerGauges as gauges, HudModule_playerImpact as impact,
  HudModule_confirmKill as kill, HudModule_resetImpacts as clear, HudModule_update as update,
} from '../../build/UI/Hud/HUD.js';

function setup() {
  const w=create(0);
  reset(w,0);
  const p=w.Player;
  p.MaxHull=p.Hull=100;
  p.MaxShield=p.Shield=50;
  const labels=[], bars=[];
  const ctx={fillText(t){labels.push(t)},fillRect(...r){bars.push([this.fillStyle,...r])},strokeRect(){}};
  const hud=hudFor({getContext:()=>ctx});
  hud.Width=1000;
  hud.Height=640;
  function draw(){
    labels.length=bars.length=0;
    gauges(hud,{Down:new Uint8Array(64)},0,p);
  }
  const hits=()=>w.Events.filter(e=>e.cases()[e.tag]==='ShipHit').map(e=>e.fields);
  return {w,p,hud,draw,labels,bars,hits};
}

test('one burst can break the shield and cross critical hull exactly once, even with multiple hits per step',()=>{
  const {w,p,hits}=setup();
  p.Shield=8;
  p.Hull=35;
  hit(w,p,4,false);
  hit(w,p,10,false);
  hit(w,p,1,false);
  assert.deepEqual(hits(),[
    [0,4,true,0,false,false],
    [0,10,true,6,true,true],
    [0,1,false,1,false,false],
  ]);
  assert.equal(p.Hull,28);
  assert.equal(p.Shield,0);
});

test('piercing a live shield, draining it exactly, practice hits and destruction have distinct results',()=>{
  for(const [amount,pierce,enabled,expected] of [
    [20,true,true,[true,5,false,false]],
    [50,false,true,[true,0,true,false]],
    [140,false,false,[true,0,false,false]],
    [160,false,true,[true,110,false,false]],
  ]){
    const {w,p,hits}=setup();
    w.DamageEnabled=enabled;
    hit(w,p,amount,pierce);
    assert.deepEqual(hits()[0].slice(2),expected);
  }
});

test('the shield pulse gives way to hull damage, both gauges retain the burst and the critical warning stays readable',()=>{
  const {hud,p,draw,bars,labels}=setup();
  const soft=impact(hud,p,10,0,false);
  assert.equal(hud.DamageFlash,0);
  assert.ok(hud.Impacts.ShieldGlow>0);
  p.Shield=0;
  p.Hull=90;
  const hard=impact(hud,p,40,10,true);
  assert.ok(hard>soft && hud.DamageFlash>0);
  assert.equal(hud.Impacts.ShieldGlow,0);
  draw();
  assert.ok(labels.includes('SCHILD AUS'));
  assert.ok(bars.some(([color,,,width,height])=>color==='#bbeaff' && width===190 && height===3));
  assert.ok(bars.some(([color,,,width,height])=>color==='#ffb27e' && Math.abs(width-19)<1e-6 && height===3));
  p.Hull=29;
  for(const dt of [0,0.65,1.5]){
    update(hud,dt);
    draw();
    assert.ok(labels.includes('HÜLLE KRITISCH'));
    assert.ok(!labels.includes('SCHILD AUS'));
  }
  assert.equal(hud.DamageFlash,0);
  assert.ok(!bars.some(([color])=>color==='#bbeaff' || color==='#ffb27e'));
});

test('the shield gauge counts down the actual hit delay and only reports charging for a live, depleted shield',()=>{
  const {w,p,hud,draw,labels,bars}=setup();
  hud.Width=390;
  const status=()=>{
    draw();
    return labels.find(t=>t.startsWith('LÄDT') || t==='GESPERRT');
  };
  assert.equal(status(),undefined);
  p.ShieldRechargeDelay=0.11;
  hit(w,p,10,false);
  assert.equal(status(),'LÄDT IN 0,2 s');
  assert.ok(labels.includes('80'));
  step(w,0.02);
  assert.equal(status(),'LÄDT IN 0,1 s');
  for(let i=0;i<11;i++) step(w,0.01);
  assert.ok(p.Shield>40);
  assert.equal(status(),'LÄDT');
  p.ShieldDelay=Infinity;
  assert.equal(status(),'GESPERRT');
  p.Alive=false;
  assert.equal(status(),undefined);
  p.Alive=true;
  p.MaxShield=p.Shield=0;
  assert.equal(status(),undefined);
  assert.ok(bars.every(([,x,y,width,height])=>[x,y,width,height].every(Number.isFinite)));
});

test('a near miss follows the view, stays silent during a burst and yields to damage, kills and camera resets',()=>{
  const {hud,p}=setup(), right=new Vec3(4,0,0), left=new Vec3(-4,0,0);
  assert.equal(passPan(p.Rotation,right),1);
  assert.ok(passPan(rotate(new Vec3(0,1,0),Math.PI),right)<-0.99);
  assert.equal(nearMiss(hud.Impacts,right),true);
  assert.equal(nearMiss(hud.Impacts,left),false);
  assert.equal(hud.Impacts.PassOffset,right);
  assert.equal(hud.DamageFlash,0);
  assert.ok(hud.DamageDirs.every(v=>v===0));
  update(hud,0.28);
  assert.equal(hud.Impacts.PassLeft,0);
  impact(hud,p,1,0,false);
  update(hud,0.08);
  assert.equal(nearMiss(hud.Impacts,left),false);
  update(hud,0.25);
  assert.equal(nearMiss(hud.Impacts,left),true);
  impact(hud,p,0,5,false);
  assert.equal(hud.Impacts.PassLeft,0);
  hud.Impacts.TargetBreak=0.3;
  kill(hud);
  assert.equal(hud.Impacts.TargetBreak,0);
  hud.DamageDirs[3]=0.5;
  clear(hud);
  assert.equal(hud.Impacts.Quiet+hud.KillMarker+hud.DamageFlash+hud.Impacts.HullLoss,0);
  assert.ok(hud.DamageDirs.every(v=>v===0));
});
