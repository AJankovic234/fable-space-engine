import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3} from '../../build/Engine/Math/Math3D.js';
import {forSector,moveAt,laserHitAt} from '../../build/Universe/Shared/StationCollision.js';
import {TradeSystem_createCargo as hold, TradeSystem_quantityOf as quantity} from '../../build/Game/Economy/TradeSystem.js';
import {bySector,empty,scan} from '../../build/Game/Exploration/SectorPoi.js';
import {dortmond,westwind,shears} from '../../build/Universe/Shared/RimSites.js';
import {cranePanel,cable,furnace,press} from '../../build/Universe/Dortmond/DortmondYard.js';
import {lifeboat,tender,reader,scale,weighingPoint} from '../../build/Universe/Dortmond/DortmondSites.js';
import {beacon,tug,brake,brakeGap} from '../../build/Universe/Dortmond/DortmondTransfer.js';
import {bridge,linden,power} from '../../build/Universe/Dortmond/DortmondRefuge.js';
import {segment,collect,reset,charge,chartReport,unlocked,aim} from '../../build/Universe/Dortmond/DortmondRules.js';
import {update,target,hint,lamp,waiting} from '../../build/Universe/Shared/RimRules.js';
import {Discovery_restore as restore, Discovery_saved as saved, Discovery_valid as valid,
  Discovery_progress as progress, Discovery_updateRim as survey, Discovery_forIndex as indexed,
  Discovery_chartSurveys as chart, Discovery_forSight as byName, Discovery_isNamed as named} from '../../build/Game/Exploration/Discovery.js';

const v=(x=0,y=0,z=0)=>new Vec3(x,y,z);
const offset=(p,x=0,y=0,z=0)=>v(p.X+x,p.Y+y,p.Z+z);
const hull=forSector(dortmond), nose=v(0,0,-1);
const fly=(p,{from=p,dir=nose,speed=0,t=42,rt=false,scan=true}={})=>
  update(dortmond,from,p,dir,speed,t,rt,scan);
const pass=(p,t,speed)=>fly(offset(p,0,0,-300),{from:offset(p,0,0,300),t,speed,scan:false});
const clear=(p,x=0,y=0)=>{
  const a=offset(p,x,y,420),b=offset(p,x,y,-420);
  return !moveAt(hull,12,5,a,b,v()) && laserHitAt(hull,12,a.X,a.Y,a.Z,b.X,b.Y,b.Z)>=1;
};

test('Dortmond catalog adds distinct jobs and named survey pins without losing the old rim log',()=>{
  restore(['dm-westwind:3','dm-schere:2','dm-kapseln:1']);
  const places=chart(dortmond),jobs=bySector[dortmond];
  assert.equal(places.length,17);
  assert.equal(jobs.length,6);
  assert.ok(jobs.every(job=>!indexed(job.Id)));
  assert.equal(new Set([...places.map(p=>p.Source.fields[0]),...jobs.map(s=>s.Name)]).size,23);
  assert.equal([...places,...jobs].reduce((sum,p)=>sum+p.Fee,0),4300);
  assert.deepEqual(progress(dortmond),[1,17]);
  assert.deepEqual(places.filter(named).map(p=>p.Key).sort(),['dm-schere','dm-westwind']);
  assert.equal(byName(dortmond,westwind.Name).Key,'dm-westwind');
  const pair=jobs.find(job=>job.Id===21);
  const fix=scan({...empty,SurveyPin:'dm-schere'},pair,offset(pair.Position,-85),0,hold(9));
  assert.equal(fix.fields[0].Pinned,21);
  assert.equal(fix.fields[0].SurveyPin,undefined);
  restore([]);
});

test('crane shares regular and extended pauses with the shears, the furnace takes readings in the opposite phase',()=>{
  restore([]);
  assert.deepEqual(target('dm-kran',v(),0),cranePanel);
  const panel=offset(cranePanel,0,0,130);
  assert.equal(moveAt(hull,0,5,offset(panel,0,0,300),panel,v()),undefined);
  for(const [t,pause] of [[0,false],[29.99,false],[30,true],[47.99,true],[48,false],[157.99,false],[158,true],[192,false]]) {
    assert.equal(waiting('dm-kran',t),!pause);
    assert.equal(waiting('dm-kran',t),waiting('dm-schere',t));
    assert.equal(waiting('dm-ofen',t),pause);
    assert.equal(lamp('dm-kran',false,t,0).Y>.2,pause);
    assert.equal(lamp('dm-ofen',false,t,0).Y>.2,!pause);
    assert.equal(fly(panel,{t})[0],pause?'dm-kran':undefined);
    assert.equal(fly(offset(furnace.Position,0,0,400),{t})[0],pause?undefined:'dm-ofen');
  }
  assert.equal(fly(offset(cranePanel,0,0,131))[0],undefined);
  for(const d of [339,340,500,501])
    assert.equal(fly(offset(furnace.Position,0,0,d),{t:8})[0],[340,500].includes(d)?'dm-ofen':undefined);
  assert.equal(fly(target('dm-schere',shears.Position,10),{t:10})[0],undefined);
});

test('weighing point follows the brightest lamp for all twelve segments and leaves the hub unscored',()=>{
  restore([]);
  for(let i=0;i<12;i++){
    const t=i*12, aim=weighingPoint(i);
    assert.equal(segment(t+11.99),i);
    assert.equal(segment(t+12),(i+1)%12);
    assert.deepEqual(target('dm-waage',scale.Position,t),aim);
    assert.ok(lamp('dm-waage',false,t,i).Y>lamp('dm-waage',false,t,(i+1)%12).Y);
    assert.ok(clear(aim));
    assert.equal(pass(aim,t,100)[0],'dm-waage');
    assert.equal(pass(aim,t+12,100)[0],undefined);
    assert.equal(pass(scale.Position,t,100)[0],undefined);
  }
  assert.equal(clear(scale.Position,252),false);
  assert.ok(hint('dm-waage',11.9,false).includes('1 s'));
});

test('cable run respects both speed bounds and the drums block ships and lasers',()=>{
  restore([]);
  for (const x of [-75,0,75]){
    const lane=offset(cable.Position,x,90);
    assert.ok(clear(lane));
    for (const speed of [29,30,90,91]){
      const [key,used,message]=pass(lane,3,speed);
      assert.equal(used,false);
      if(speed===29||speed===91){assert.equal(key,undefined);assert.match(message,/30 bis 90/)}
      else assert.equal(key,'dm-seil');
    }
  }
  assert.equal(pass(offset(cable.Position,76),11,55)[0],undefined);
  for(const x of [-205,205])assert.equal(clear(cable.Position,x),false);
});

test('press waits for the full cargo lot, respects reserved space and offers a different lot in the pause',()=>{
  restore([]);
  const p=target('dm-presse',press.Position,0), cargo=hold(4);
  assert.equal(fly(offset(p,181))[0],undefined);
  assert.equal(fly(offset(p,180))[0],'dm-presse');
  cargo.Freight={Tonnes:2};
  assert.equal(collect(cargo,29)[0],false);
  assert.equal(quantity(cargo,0),0);
  assert.equal(collect(cargo,30)[0],true);
  assert.equal(quantity(cargo,2),1);
  const other=hold(4);
  assert.equal(collect(other,29)[0],true);
  assert.equal(quantity(other,0),3);
  const spot=offset(p,90);
  survey(dortmond,spot,nose,.1,'dm-presse');
  assert.deepEqual(fly(spot),[undefined,false,'']);
  restore([]);
});

test('rescue surveys reward precise docking, speed and scanner alignment and persist once',()=>{
  restore([]);
  const boot=offset(lifeboat.Position,0,0,210);
  const bay=offset(tender.Position,60,52,110);
  assert.ok(clear(tender.Position));
  assert.equal(clear(tender.Position,132),false);
  assert.equal(fly(boot,{speed:8})[0],undefined);
  assert.equal(fly(bay,{speed:5})[0],undefined);
  assert.equal(fly(offset(bay,1))[0],undefined);
  const pos=offset(reader,0,0,550);
  assert.equal(fly(pos)[0],undefined);
  assert.equal(fly(pos,{rt:true,dir:v(1)})[0],undefined);
  assert.equal(fly(offset(reader,0,0,380))[0],'dm-speicher');
  for (const [p,key] of [[boot,'dm-boot'],[bay,'dm-mathilde'],[pos,'dm-speicher']]){
    assert.equal(fly(p,{scan:false})[0],undefined);
    assert.equal(fly(p,{rt:true,speed:4})[0],key);
    const events=[...survey(dortmond,p,nose,.1,key)];
    assert.equal(events.filter(e=>e.tag===2).length,1);
  }
  const log=saved();
  assert.ok(valid(log));
  restore([]);
  restore(log);
  assert.deepEqual(progress(dortmond),[3,17]);
  for (const p of [boot,bay,pos])assert.deepEqual(fly(p,{rt:true}),[undefined,false,'']);
  restore([]);
});

test('only the lit optical head answers from the front and the pusher requires a slow approach between its arms',()=>{
  reset();restore([]);
  for(let i=0;i<3;i++) {
    const t=i*16, l=beacon.Lamps[i], head=offset(beacon.Position,l.X,l.Y,l.Z);
    assert.deepEqual(target('dm-boje',beacon.Position,t+15.99),head);
    assert.ok(lamp('dm-boje',false,t,i).Y>lamp('dm-boje',false,t,(i+1)%3).Y);
    const scan=(d,opts)=>fly(offset(head,0,0,d),{t,...opts})[0];
    assert.equal(scan(380),'dm-boje');
    assert.equal(scan(381),undefined);
    assert.equal(scan(610,{rt:true}),'dm-boje');
    assert.equal(scan(300,{scan:false}),undefined);
    assert.equal(scan(300,{dir:v(1)}),undefined);
    assert.equal(scan(-300,{dir:v(0,0,1)}),undefined);
    assert.equal(scan(300,{t:t+16}),undefined);
  }
  const berth=offset(tug.Position,48,40,20);
  assert.equal(moveAt(hull,0,5,offset(berth,0,0,400),berth,v()),undefined);
  assert.equal(fly(berth,{speed:9.99})[0],'dm-alke');
  assert.equal(fly(berth,{speed:10})[0],undefined);
  assert.equal(fly(offset(berth,1))[0],undefined);
  assert.equal(fly(offset(berth,0,0,-1))[0],undefined);
  assert.equal(clear(tug.Position,110),false);
});

test('braking needs the two frames in order, within twelve seconds, with a continuous approach',()=>{
  restore([]);reset();
  const gate=(z,speed,t=1,x=0)=>fly(offset(brake.Position,x,0,z-2),
    {from:offset(brake.Position,x,0,z+2),speed,t,scan:false});
  const enter=(s=50)=>gate(brakeGap,s);
  const leave=(s=25,t=13,x=0)=>gate(-brakeGap,s,t,x)[0];
  assert.ok(clear(brake.Position,70,85));
  assert.equal(clear(brake.Position,120),false);
  assert.equal(leave(),undefined);
  for(const s of [49,111]) {enter(s);assert.equal(leave(),undefined)}
  enter();assert.equal(leave(26),undefined);
  enter();assert.equal(leave(25,13.01),undefined);
  enter();assert.equal(leave(25,13,71),undefined);
  enter();reset();assert.equal(leave(),undefined);
  enter();fly(offset(brake.Position,0,0,6),{from:brake.Position,t:3});assert.equal(leave(),undefined);
  enter();fly(offset(brake.Position,100),{from:offset(brake.Position,0,0,3),t:4});assert.equal(leave(),undefined);
  for(const s of [50,110]) {
    assert.deepEqual(target('dm-bremse',brake.Position,1),offset(brake.Position,0,0,brakeGap));
    assert.equal(enter(s)[0],undefined);
    assert.deepEqual(target('dm-bremse',brake.Position,2),offset(brake.Position,0,0,-brakeGap));
    assert.match(hint('dm-bremse',2,false),/11 s/);
    assert.ok(lamp('dm-bremse',false,2,2).X>lamp('dm-bremse',false,2,0).X);
    assert.equal(leave(25,13,70),'dm-bremse');
  }
});

test('the idle circuit switches with the cutting shift and both apertures clear the power lines',()=>{
  restore([]);reset();
  assert.equal(clear(bridge.Position),false);
  for(const t of [0,29.99,30,47.99,48,157.99,158,192]) {
    const side=waiting('dm-schere',t)?1:-1;
    const lit=offset(bridge.Position,0,side*100);
    assert.deepEqual(target('dm-bruecke',bridge.Position,t),lit);
    assert.ok(lamp('dm-bruecke',false,t,side>0?1:0).Y>1);
    for (const x of [-70,70]) for (const y of [-50,50]) {
      assert.ok(clear(lit,x,y));
      assert.equal(pass(offset(lit,x,y),t,120)[0],'dm-bruecke');
    }
    assert.equal(pass(offset(lit,71),t,120)[0],undefined);
    assert.equal(pass(offset(bridge.Position,0,-side*100),t,120)[0],undefined);
  }
});

test('Linde has two independent meters, reachable in either order, and loses the partial reading on departure',()=>{
  restore([]);reset();
  const p=linden.Position;
  for(const s of [-1,1]) {
    const a=offset(p,260*s),b=offset(p,-260*s);
    assert.deepEqual(aim('dm-linde',p,a,1),a);
    assert.equal(fly(offset(p,s*169))[0],undefined);
    assert.deepEqual(fly(a,{scan:false}),[undefined,false,'']);
    assert.equal(fly(a)[0],undefined);
    assert.deepEqual(aim('dm-linde',p,a,1),b);
    assert.equal(fly(a)[0],undefined);
    fly(offset(p,0,801),{scan:false});
    assert.equal(fly(b)[0],undefined);
    reset();
    assert.equal(fly(a)[0],undefined);
    assert.equal(fly(b)[0],'dm-linde');
  }
});

test('power test needs four uninterrupted seconds, all six records release the service after reload',()=>{
  restore([]);reset();
  const p=power.Position, testAt=(t,speed=5)=>fly(p,{scan:false,t,speed})[0];
  for(const t of [0,2,8,14]) for(const x of [-55,55]) {
    const a=offset(p,x,50,360),b=offset(p,x,50,-360);
    assert.equal(moveAt(hull,t,5,a,b,v()),undefined);
    assert.ok(laserHitAt(hull,t,a.X,a.Y,a.Z,b.X,b.Y,b.Z)>=1);
  }
  assert.equal(clear(p,190),false);
  assert.equal(testAt(1),undefined);
  assert.equal(testAt(4,6),undefined);
  assert.equal(testAt(5),undefined);
  reset();
  assert.equal(testAt(9),undefined);
  assert.equal(testAt(12.99),undefined);
  assert.equal(testAt(13),'dm-strom');
  const keys=['dm-boje','dm-alke','dm-bremse','dm-linde','dm-bruecke','dm-strom'];
  for(const key of keys) {
    restore(keys.filter(k=>k!==key).map(k=>k+':3'));
    assert.match(chartReport(byName(dortmond,westwind.Name)),/5\/6/);
    assert.equal(charge(p,0,100,100,1),100);
    assert.equal([...survey(dortmond,p,nose,.1,key)].filter(e=>e.tag===2).length,1);
    const log=saved();
    assert.ok(valid(log));
    restore([]);reset();restore(log);
    assert.ok(unlocked());
    assert.match(chartReport(byName(dortmond,power.Name)),/120 %/);
    assert.equal([...survey(dortmond,p,nose,.1,key)].filter(e=>e.tag===2).length,0);
    assert.equal(charge(p,0,100,100,.5),110);
    assert.equal(charge(p,5,118,100,1),120);
    assert.equal(charge(p,6,100,100,1),100);
    assert.equal(charge(offset(p,0,0,91),0,100,100,1),100);
  }
  restore([]);reset();
});
