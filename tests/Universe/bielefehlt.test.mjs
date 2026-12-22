import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3} from '../../build/Engine/Math/Math3D.js';
import {forSector,moveAt,laserHitAt} from '../../build/Universe/Shared/StationCollision.js';
import {TradeSystem_createCargo as hold,TradeSystem_quantityOf as quantity} from '../../build/Game/Economy/TradeSystem.js';
import {bySector} from '../../build/Game/Exploration/SectorPoi.js';
import {bielefehlt as sector} from '../../build/Universe/Shared/RimSites.js';
import {gates,relay,heads,socket,lens} from '../../build/Universe/Bielefehlt/BielefehltSites.js';
import {lens as archive,quay,spindle,oxygen,fuel} from '../../build/Universe/Bielefehlt/BielefehltHarbor.js';
import {reset,aim,collect,falseHead} from '../../build/Universe/Bielefehlt/BielefehltRules.js';
import {update,hint,lamp,waiting} from '../../build/Universe/Shared/RimRules.js';
import {Discovery_restore as restore, Discovery_saved as saved, Discovery_valid as valid,
  Discovery_progress as progress, Discovery_updateRim as survey, Discovery_forIndex as indexed,
  Discovery_chartSurveys as chart, Discovery_isNamed as named} from '../../build/Game/Exploration/Discovery.js';

const v=(x=0,y=0,z=0)=>new Vec3(x,y,z);
const offset=(p,x=0,y=0,z=0)=>v(p.X+x,p.Y+y,p.Z+z);
const ahead=(p,d)=>offset(p,0,0,d);
const hull=forSector(sector), nose=v(0,0,-1);
const fly=(p,{from=p,dir=nose,speed=0,t=42,rt=false,scan=true}={})=>
  update(sector,from,p,dir,speed,t,rt,scan);
const cross=(i,t,sign=1,x=0)=>{
  const c=offset(gates[i],x);
  return fly(ahead(c,50*sign),{from:ahead(c,-50*sign),t,speed:83,scan:false});
};
function clear(a,b){
  assert.equal(moveAt(hull,12,5,a,b,v()),undefined);
  assert.ok(laserHitAt(hull,12,a.X,a.Y,a.Z,b.X,b.Y,b.Z)>=1);
}
test.beforeEach(()=>{reset();restore([])});

test('Graue Wacht keeps old surveys and exposes 25 distinct objectives',()=>{
  restore(['bf-wache:3','bf-gabel:2','bf-sender:1']);
  const places=chart(sector),jobs=bySector[sector];
  assert.deepEqual(progress(sector),[1,19]);
  assert.ok(jobs.every(job=>!indexed(job.Id)));
  assert.equal(new Set([...places.map(p=>p.Source.fields[0]),...jobs.map(s=>s.Name)]).size,25);
  assert.deepEqual(places.filter(named).map(p=>p.Key).sort(),['bf-gabel','bf-wache']);
  assert.equal(places.reduce((s,p)=>s+p.Fee,0)+jobs.reduce((s,p)=>s+p.Fee,0),4890);
});

test('the three relay frames are flyable in sequence from either end, with a precise 18 second deadline',()=>{
  for(const sign of [1,-1]){
    const first=sign===1?0:2,last=2-first;
    clear(gates[first],gates[1]);
    clear(gates[1],gates[last]);
    const start=ahead(gates[first],-120*sign);
    assert.deepEqual(aim('bf-staffel',relay.Position,start,10),gates[first]);
    assert.equal(cross(first,10,sign)[0],undefined);
    assert.deepEqual(aim('bf-staffel',relay.Position,start,11),gates[1]);
    assert.match(hint('bf-staffel',11,false),/2\/3.*17 s/);
    assert.ok(lamp('bf-staffel',false,11,2).Y>lamp('bf-staffel',false,11,0).Y);
    assert.equal(cross(1,19,sign)[0],undefined);
    assert.deepEqual(aim('bf-staffel',relay.Position,gates[1],20),gates[last]);
    assert.equal(cross(last,28,sign)[0],'bf-staffel');
  }
  assert.ok(laserHitAt(hull,0,gates[1].X+171,gates[1].Y,gates[1].Z-80,
    gates[1].X+171,gates[1].Y,gates[1].Z+80)<1);
});

test('missed gates, reversing, timeouts and a flight reset cancel the relay without a reward',()=>{
  cross(0,4);cross(1,12);
  assert.match(cross(2,22.01)[2],/abgelaufen/);
  cross(0,30);
  assert.match(cross(1,33,1,69)[2],/unterbrochen/);
  assert.equal(cross(2,36)[0],undefined);
  cross(0,41);cross(1,44);
  assert.match(cross(1,45,-1)[2],/unterbrochen/);
  cross(0,50);cross(1,53);reset();
  assert.equal(cross(2,55)[0],undefined);
  cross(0,60);cross(1,63,1,68);
  assert.equal(cross(2,67)[0],'bf-staffel');
});

test('both customs heads swap roles and the archive opens only outside the false transmission',()=>{
  for(const [t,busy] of [[35.99,false],[36,true],[60,false],[96,true],[257.99,false],[258,true]]){
    const i=falseHead(t);
    assert.equal(i,Math.floor(t/60)%2);
    assert.equal(waiting('bf-archiv',t),busy);
    assert.equal(waiting('bf-zoll',t),!busy);
    assert.equal(fly(ahead(archive,385),{t})[0],busy?undefined:'bf-archiv');
    assert.equal(fly(ahead(heads[i],125),{t})[0],busy?'bf-zoll':undefined);
    assert.equal(fly(ahead(heads[i],126),{t})[0],undefined);
    assert.equal(fly(ahead(heads[1-i],110),{t})[0],undefined);
    if(busy) {
      const red=lamp('bf-zoll',false,t,i),real=lamp('bf-zoll',false,t,1-i);
      assert.ok(red.X>red.Z && real.Z>real.X);
      assert.match(fly(ahead(heads[1-i],110),{t})[2],/echte Kasse/);
    }
  }
  assert.equal(fly(ahead(archive,580),{t:14})[0],undefined);
  assert.equal(fly(ahead(archive,580),{t:14,rt:true})[0],'bf-archiv');
  assert.equal(fly(ahead(archive,580),{t:14,rt:true,dir:v(1)})[0],undefined);
});

test('Lotte needs four uninterrupted seconds at the stern and releases the distress signal once',()=>{
  const p=ahead(socket,120),listen=(t,speed=0)=>fly(p,{t,speed,scan:false});
  clear(p,ahead(socket,30));
  assert.equal(listen(10)[0],undefined);
  assert.equal(listen(13.99)[0],undefined);
  assert.equal(listen(14,12)[0],undefined);
  assert.equal(listen(15)[0],undefined);
  assert.equal(fly(ahead(socket,136),{t:18})[0],undefined);
  assert.equal(listen(19)[0],undefined);
  assert.match(hint('bf-lotte',20,false),/3 s/);
  const [key]=listen(23,11);
  assert.equal(key,'bf-lotte');
  survey(sector,p,nose,.1,key);
  const log=saved();
  assert.ok(valid(log));
  restore([]);restore(log);
  assert.equal(listen(30)[0],undefined);
  assert.equal(listen(35)[0],undefined);
  assert.deepEqual(progress(sector),[1,19]);
});

test('quay, spindle and telescope enforce their own approach geometry',()=>{
  const q=quay.Position;
  clear(ahead(q,-350),ahead(q,350));
  assert.equal(fly(q,{speed:6})[0],undefined);
  assert.equal(fly(offset(q,56))[0],undefined);
  assert.equal(fly(offset(q,55,45,110),{speed:5})[0],'bf-kai');
  for(const [x,y,ok] of [[329,110,false],[330,50,true],[420,166,false],[520,165,true],[521,72,false]])
    assert.equal(fly(offset(spindle.Position,x,y),{scan:false})[0],ok?'bf-spindel':undefined);
  clear(ahead(lens,555),ahead(lens,40));
  assert.equal(fly(ahead(lens,355))[0],undefined);
  assert.equal(fly(ahead(lens,560))[0],'bf-auge');
  assert.equal(fly(ahead(lens,650))[0],undefined);
  assert.equal(fly(ahead(lens,650),{rt:true})[0],'bf-auge');
  assert.equal(fly(offset(lens,66,0,410))[0],undefined);
  assert.equal(fly(ahead(lens,-440),{dir:v(0,0,1)})[0],undefined);
});

test('gasworks leaves the choice open on insufficient space and pays only the selected outlet',()=>{
  const cargo=hold(4), o=ahead(oxygen,125), f=ahead(fuel,125);
  cargo.Freight={Tonnes:1};
  for(const p of [o,f]){
    clear(p,ahead(p,200));
    assert.equal(fly(ahead(p,1))[0],undefined);
    assert.equal(fly(p)[0],'bf-gas');
  }
  assert.equal(collect(cargo,o)[0],false);
  assert.equal(quantity(cargo,10),0);
  assert.equal(collect(cargo,f)[0],true);
  assert.equal(quantity(cargo,4),3);
  survey(sector,f,nose,.1,'bf-gas');
  assert.deepEqual(fly(o),[undefined,false,'']);
  assert.deepEqual(fly(f),[undefined,false,'']);
  const other=hold(4);
  assert.equal(collect(other,o)[0],true);
  assert.equal(quantity(other,10),4);
  assert.equal(quantity(other,4),0);
});
