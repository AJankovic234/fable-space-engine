import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3} from '../../build/Engine/Math/Math3D.js';
import {forSector,moveAt,laserHitAt} from '../../build/Universe/Shared/StationCollision.js';
import {Discovery_restore as restore} from '../../build/Game/Exploration/Discovery.js';
import {TradeSystem_createCargo as cargo,TradeSystem_freeVolume as free,TradeSystem_quantityOf as qty} from '../../build/Game/Economy/TradeSystem.js';
import {compressor,saw,coupling,valves} from '../../build/Universe/Eissen/EissenWorks.js';
import {shaft,observatory,socket,tips} from '../../build/Universe/Eissen/EissenIce.js';
import {update,reset,aim,hint,collect,lamp} from '../../build/Universe/Eissen/EissenRules.js';

const v=(x=0,y=0,z=0)=>new Vec3(x,y,z), nose=v(0,0,-1);
const at=(p,x=0,y=0,z=0)=>v(p.X+x,p.Y+y,p.Z+z),xyz=p=>[p.X,p.Y,p.Z];
const hull=forSector(6);
const fly=(p,t=70,{previous=p,dir=nose,speed=0,rt=false,scan=true}={})=>update(previous,p,dir,speed,t,rt,scan)[0];
test.beforeEach(()=>{restore([]);reset()});

test('both flight corridors are physically open in either direction and the banks intercept lasers and ships',()=>{
  for(const sign of [-1,1]){
    for (const [site,key,axis,bank] of [[shaft,'ei-schacht',y=>[0,y,0],y=>[235,y,0]],[saw,'ei-saege',x=>[x,0,0],x=>[x,223,0]]]){
      for(const path of [axis,bank]){
        const a=at(site.Position,...path(-sign*575)), b=at(site.Position,...path(sign*575));
        assert.equal(!!moveAt(hull,75,5,a,b,v()),path===bank,key);
        assert.equal(laserHitAt(hull,75,...xyz(a),...xyz(b))<1,path===bank,key);
        assert.equal(fly(b,75,{previous:a,scan:false}),path===bank?undefined:key);
        if(site===saw)assert.equal(fly(b,59,{previous:a,scan:false}),undefined);
      }
    }
  }
  for(const [x,z] of [[96,0],[70,70]])assert.equal(fly(at(shaft.Position,x,3,z),72,{previous:at(shaft.Position,x,-3,z)}),undefined);
});

test('magnet survey counts signed angle in band, resets on exit, accepts either direction and rejects shortcuts',()=>{
  const arc=(angle,y=0,r=386)=>at(observatory.Position,r*Math.cos(angle*Math.PI/12),y,r*Math.sin(angle*Math.PI/12));
  function step(a,b){return fly(b,33,{previous:a,scan:false})}
  assert.equal(step(arc(0),arc(12)),undefined);
  for(let i=0;i<16;i++)assert.equal(step(arc(i%2),arc((i+1)%2)),undefined);
  for (const off of [arc(5,116),arc(5,0,501),arc(5,0,314)]){
    for(let i=0;i<5;i++)step(arc(i),arc(i+1));
    step(arc(5),off);
    assert.match(hint('ei-warte',34,false),/ 0°/);
  }
  for(const sign of [-1,1]){
    reset();
    for(let i=0;i<12;i++)
      assert.equal(step(arc(sign*i+6),arc(sign*(i+1)+6)),i===11?'ei-warte':undefined);
  }
});

test('the Kaja link needs an uninterrupted three-second low speed lock on the bow',()=>{
  const p=at(socket,0,0,114);
  assert.equal(fly(p,0,{scan:false}),undefined);
  assert.equal(fly(p,2.9,{speed:10}),undefined);
  assert.equal(fly(p,3),undefined);
  assert.equal(fly(p,5.9,{dir:v(1)}),undefined);
  assert.equal(fly(p,6),undefined);
  assert.equal(fly(p,8.99),undefined);
  assert.equal(fly(p,9,{scan:false}),'ei-kaja');
});

test('the gold prism switches on schedule, needs the right bearing and gets the RT-9 range extension',()=>{
  for(const t of [0,23.99,24,48,72]){
    const i=Math.floor(t/24)%3,tip=tips[i];
    assert.deepEqual(aim('ei-prismen',v(),t),tip);
    assert.ok(lamp('ei-prismen',false,t,i).X>1);
    assert.equal(fly(at(tip,0,0,379),t),'ei-prismen');
    assert.equal(fly(at(tip,0,0,381),t),undefined);
    assert.equal(fly(at(tip,0,0,575),t,{rt:true}),'ei-prismen');
    assert.equal(fly(at(tip,0,0,575),t,{rt:true,dir:v(1)}),undefined);
  }
});

test('compressor and valves use opposite pressure phases and valve readings expire even during a long flush',()=>{
  for(const [t,r,ok] of [[0,370,true],[59,510,true],[25,369,false],[60,400,false],[330,400,false]])
    assert.equal(fly(at(compressor.Position,0,0,r),t),ok?'ei-druck':undefined);
  const a=at(valves[0],0,0,88),b=at(valves[1],0,0,88);
  assert.equal(fly(b,64),undefined);
  assert.equal(fly(a,75),undefined);
  assert.deepEqual(aim('ei-ventile',v(),75),valves[1]);
  assert.equal(fly(b,156),undefined);
  assert.deepEqual(aim('ei-ventile',v(),156),valves[0]);
  assert.equal(fly(a,330),undefined);
  assert.equal(fly(b,383.5),'ei-ventile');
  reset();
  assert.equal(fly(b,383.6),undefined);
});

test('the heat store respects reserved space and transfers the full phase-dependent load',()=>{
  for(const [t,id,n] of [[59,9,2],[60,4,3]]){
    const c=cargo(4);
    assert.equal(fly(at(coupling,0,0,-129),t),'ei-speicher');
    assert.equal(fly(at(coupling,0,0,-131),t),undefined);
    c.Freight={Tonnes:5-n};
    assert.equal(collect(c,t)[0],false);
    assert.equal(qty(c,id),0);
    c.Freight={Tonnes:4-n};
    assert.equal(collect(c,t)[0],true);
    assert.equal(qty(c,id),n);assert.equal(free(c),0);
  }
});
