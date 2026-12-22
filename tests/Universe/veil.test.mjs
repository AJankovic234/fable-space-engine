import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3,Vec3Module_normalize as normal} from '../../build/Engine/Math/Math3D.js';
import {forSector,moveAt,laserHitAt} from '../../build/Universe/Shared/StationCollision.js';
import {Discovery_restore as restore,Discovery_saved as saved,Discovery_updateRim as visit,
  Discovery_progress as progress} from '../../build/Game/Exploration/Discovery.js';
import {jelly,shoal,leader,vortex,chimes} from '../../build/Universe/Bielefehlt/VeilLife.js';
import {sail,ghost,night,dawn} from '../../build/Universe/Bielefehlt/VeilSpace.js';
import {update,lamp,hint} from '../../build/Universe/Shared/RimRules.js';
import {aim,broadcast,reset} from '../../build/Universe/Bielefehlt/BielefehltRules.js';
import {drift,repair,tone,arrival} from '../../build/Universe/Bielefehlt/VeilRules.js';

const v=(x=0,y=0,z=0)=>new Vec3(x,y,z), nose=v(0,0,-1);
const at=(p,x=0,y=0,z=0)=>v(p.X+x,p.Y+y,p.Z+z);
const axis=(p,q)=>normal(v(q.X-p.X,q.Y-p.Y,q.Z-p.Z));
const hull=forSector(8);
const fly=(p,t,{from=p,speed=0,dir=nose,scan=false,rt=false}={})=>update(8,from,p,dir,speed,t,rt,scan);
const pass=(s,t,speed,sign=-1,x=0)=>fly(at(s.Position,x,0,sign*10),t,{from:at(s.Position,x,0,-sign*10),speed});
function clear(p,q,t=0) {
  assert.equal(moveAt(hull,t,6,p,q,v()),undefined);
  assert.ok(laserHitAt(hull,t,p.X,p.Y,p.Z,q.X,q.Y,q.Z)>=1);
}
test.beforeEach(()=>{restore([]);reset()});

test('jelly: a slow uninterrupted drift unlocks hull repair, even on a later visit',()=>{
  const c=jelly.Position,p=at(c,0,-70);
  for(const t of [0,6,14]) clear(at(p,0,0,400),at(p,0,0,-400),t);
  assert.equal(repair(p,0,80,100,1),80);
  fly(p,0);fly(p,2,{speed:8});
  assert.equal(fly(p,3)[0],undefined);
  reset();
  assert.equal(fly(p,6)[0],undefined);
  assert.equal(fly(p,9,{speed:7.9})[0],'bf-qualle');
  visit(8,p,nose,.1,'bf-qualle');
  const data=saved();restore([]);restore(data);
  assert.equal(repair(p,7,80,100,.5),82);
  assert.equal(repair(p,0,99,100,1),100);
  assert.equal(repair(p,8,90,100,.5),90);
  assert.equal(repair(at(p,87),0,90,100,1),90);
});

test('lantern fish: the reticle moves with the leader and there is room above its entire orbit',()=>{
  for(let i=0;i<120;i++){
    const t=i*Math.PI*16/120, a=at(leader(t),0,85);
    assert.deepEqual(aim('bf-zug',shoal.Position,a,t),a);
    clear(a,at(leader(t+.42),0,85),t);
  }
  const follow=(t,speed=29)=>fly(at(leader(t),0,85),t,{speed})[0];
  assert.equal(follow(0),undefined);
  follow(3,56);
  assert.equal(follow(4),undefined);
  follow(7,11);
  assert.equal(follow(8,12),undefined);
  assert.equal(follow(12,55),'bf-zug');
});

test('tidal core: coasting flies a quarter orbit under drag and braking disengages the flow immediately',()=>{
  const c=vortex.Position, dt=1/60;
  assert.deepEqual(drift(at(c,264),v(),false,0,dt),v());
  assert.deepEqual(drift(at(c,446),v(),false,0,dt),v());
  assert.deepEqual(drift(at(c,335),nose,true,0,dt),nose);
  let p=at(c,335),velocity=v(),done;
  for(let i=0;i<720&&!done;i++){
    velocity=drift(p,velocity,false,i*dt,dt);
    const decay=Math.exp(-1.1*dt);
    velocity=v(velocity.X*decay,0,velocity.Z*decay);
    const q=at(p,velocity.X*dt,0,velocity.Z*dt);
    clear(p,q,i*dt);
    done=fly(q,i*dt,{from:p})[0];
    p=q;
  }
  assert.equal(done,'bf-kern');
  assert.ok(p.X<c.X && p.Z<c.Z);
  reset();
  assert.equal(fly(at(c,-335),5,{from:at(c,335)})[0],undefined);
});

test('the chimes follow the bright tip and require three separate aligned scans, with extended RT-9 range',()=>{
  const c=chimes.Position,p=at(c,0,155,395);
  for(const [j,i] of [0,2,1].entries()){
    const l=chimes.Lamps[i],q=at(c,l.X,l.Y,l.Z);
    assert.deepEqual(aim('bf-klang',c,p,0),q);
    assert.equal(tone(),i);
    assert.ok(lamp('bf-klang',false,2,i).X>lamp('bf-klang',false,2,(i+1)%3).X);
    assert.equal(fly(p,0,{scan:true,dir:v(1)})[0],undefined);
    assert.equal(fly(p,0,{dir:axis(p,q)})[1],false);
    assert.equal(tone(),i);
    const [key,used]=fly(p,j,{dir:axis(p,q),scan:true});
    assert.ok(used);
    assert.equal(key,j===2?'bf-klang':undefined);
  }
  const far=at(aim('bf-klang',c,p,0),0,0,640);
  fly(far,4,{scan:true});assert.equal(tone(),0);
  fly(far,5,{scan:true,rt:true});assert.equal(tone(),2);
  fly(at(c,0,0,1150),6);assert.equal(tone(),0);
});

test('the sail reverses with every broadcast, including the long fifth minute, and the centre stays clear',()=>{
  const p=sail.Position;
  for(const x of [-100,0,100])clear(at(p,x,0,420),at(p,x,0,-420));
  for(const t of [0,35.9,36,59.9,60,257.99,258,300]) {
    const sign=broadcast(t)[0]?1:-1;
    const wind=drift(p,v(),false,t,.5);
    assert.ok(wind.Z*sign>110);
    assert.deepEqual(drift(p,wind,true,t,.1),wind);
    assert.equal(pass(sail,t,70,sign)[0],'bf-segel');
    assert.equal(pass(sail,t,70,-sign)[0],undefined);
    assert.equal(pass(sail,t,70,sign,101)[0],undefined);
    const index=Math.floor(t*6)%9;
    assert.ok(lamp('bf-segel',false,t,2*(sign>0?index:8-index)).Y>3);
  }
});

test('Mare cannot be touched or farmed and only discharges while the pilot is aboard at the transition',()=>{
  const p=ghost.Position;
  clear(at(p,0,0,440),at(p,0,0,-440),42);
  assert.equal(fly(p,60)[0],undefined);
  fly(p,119);fly(at(p,0,39),119.5);assert.equal(fly(p,120)[0],undefined);
  fly(p,179);reset();assert.equal(fly(p,180)[0],undefined);
  assert.equal(fly(p,239.9)[0],undefined);
  assert.equal(fly(p,240)[0],'bf-mare');
  assert.equal(fly(p,240.1)[0],undefined);
  assert.match(hint('bf-mare',258,false),/42 s/);
});

test('both fold exits are clear, the return needs a real crossing, and the shortcut never pays twice',()=>{
  for(const [key,site,other] of [['bf-nacht',night,dawn],['bf-licht',dawn,night]]) {
    assert.deepEqual(arrival(key),at(other.Position,0,0,330));
    for(let i=0;i<12;i++){
      const a=i*Math.PI/6,x=100*Math.cos(a),y=100*Math.sin(a);
      clear(at(site.Position,x,y,400),at(site.Position,x,y,-400),i*2);
    }
  }
  assert.equal(fly(dawn.Position,0,{scan:true})[0],undefined);
  assert.equal(pass(dawn,0,44)[0],undefined);
  assert.equal(pass(dawn,0,45,1)[0],'bf-licht');
  visit(8,dawn.Position,nose,.1,'bf-licht');
  for (const [site,key] of [[night,'bf-nacht'],[dawn,'bf-licht']]){
    const hop=(speed=0,x=0)=>fly(at(site.Position,x),5,{speed,scan:true});
    assert.equal(hop(12)[0],undefined);
    assert.equal(hop(0,101)[0],undefined);
    assert.equal(fly(site.Position,6)[0],undefined);
    assert.deepEqual(hop(11),[key,true,'']);
    visit(8,site.Position,nose,.1,key);
    const data=saved();reset();restore(data);
    assert.equal(hop()[0],key);
    assert.equal([...visit(8,site.Position,nose,.1,key)].filter(e=>e.tag===2).length,0);
  }
  assert.deepEqual(progress(8),[2,19]);
});
