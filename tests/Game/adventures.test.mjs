import test from 'node:test';
import assert from 'node:assert/strict';
import {Vec3} from '../../build/Engine/Math/Math3D.js';
import {Universe_sectors as worlds,Universe_reach as reach} from '../../build/Universe/Shared/Universe.js';
import {forSector,moveAt} from '../../build/Universe/Shared/StationCollision.js';
import {Discovery_restore as restore,Discovery_chartSurveys as chart,Discovery_forSector as list,Discovery_forIndex as indexed,Discovery_extent as extent} from '../../build/Game/Exploration/Discovery.js';
import {empty,bySector,scan,flight,doneAt} from '../../build/Game/Exploration/SectorPoi.js';
import {stories,code,branch,active,stage,update,ending,reset,course,pod,limit,reward,repair,currentGate} from '../../build/Game/Missions/Adventures.js';

const v=(x=0,y=0,z=0)=>new Vec3(x,y,z),z=v(0,0,1);
const offset=(p,a,n)=>v(p.X+a.X*n,p.Y+a.Y*n,p.Z+a.Z*n);
const distance=(p,q)=>Math.hypot(p.X-q.X,p.Y-q.Y,p.Z-q.Z);
const visit=(...sites)=>restore(sites.map(p=>p.Key+':3'));

test('ten independent adventures with four distinct objectives each and no double-counted jobs',()=>{
  assert.equal(stories.length,worlds.length);
  assert.equal(new Set(stories.map(s=>s.Name)).size,worlds.length);
  let count=0;
  stories.forEach((s,i)=>{
    const entries=chart(i),jobs=bySector[i];
    assert.equal(entries.length+jobs.filter(p=>indexed(p.Id)).length,list(i).length);
    assert.ok(entries.length+jobs.length>=17);
    count+=entries.length+jobs.length;
    const steps=[s.First,s.Second,s.Aid.Place,s.Run.Place];
    assert.equal(new Set(steps.map(p=>p.Key)).size,4);
    for(const p of steps){
      assert.ok(entries.includes(p),p.Key);
      assert.ok(extent(p),p.Key);
    }
    assert.ok(jobs.includes(s.Aid.Job)&&jobs.includes(s.Run.Job));
    assert.equal(s.Aid.Job.Kind.name,'Maintenance');
    assert.equal(s.Run.Job.Kind.name,'CalibrationRing');
  });
  assert.equal(count,265);
});

function start(i,path) {
  reset();
  const id=code(i,path),b=branch(id),s=stories[i];
  const log={...empty,Adventure:id};
  visit();
  assert.equal(stage(log,id).fields[1].Key,s.First.Key);
  visit(s.First);
  assert.equal(stage(log,id).fields[1].Key,s.Second.Key);
  visit(s.First,s.Second);
  assert.equal(stage(log,code(i,0)).name,'Choose');
  assert.equal(stage(log,id).fields[1].Key,b.Place.Key);
  visit(s.First,s.Second,b.Place);
  assert.equal(stage(log,id).name,'Service');
  const p=b.Job.Position;
  const job=path===1?scan(log,b.Job,p,0,null):flight(log,b.Job,offset(p,z,-10),offset(p,z,10),4);
  assert.equal(job.name,'Completed');
  assert.equal(stage(job.fields[0],id).name,'Finale');
  return job.fields[0];
}

test('every help path needs an uninterrupted live lock and gives local repair service only once per landing',()=>{
  for(let i=0;i<worlds.length;i++){
    const log=start(i,1);
    const hold=(t,dt,speed=0,dir=z)=>{
      const p=offset(pod(i,t),z,-140);
      return update(log,i,p,p,dir,speed,t,dt);
    };
    assert.equal(hold(3,3).name,'Waiting');
    assert.equal(hold(4,1,12).name,'Waiting');
    assert.equal(hold(7,3).name,'Waiting');
    assert.equal(hold(8,1,0,v(1)).name,'Waiting');
    assert.equal(hold(11,3).name,'Waiting');
    const result=hold(12,1),[saved,id]=result.fields;
    assert.equal(result.name,'Finished');
    assert.equal(ending(saved,i),code(i,1));
    assert.equal(active(saved,i),undefined);
    assert.equal(reward(id),320);
    assert.equal(repair(saved,i,33,80),15);
    assert.equal(repair(saved,i,76,80),4);
    assert.equal(repair(saved,(i+1)%worlds.length,33,80),0);
    assert.equal(update(saved,i,v(),v(),z,0,20,5).name,'Waiting');
    assert.ok(doneAt(saved,stories[i].Aid.Job));
  }
});

test('each timed route is clear, ordered, swept across frames and restarts after expiry',()=>{
  for(let i=0;i<worlds.length;i++){
    const log=start(i,2),[points,axis]=course(i);
    const go=(j,dt=1)=>update(log,i,offset(points[j],axis,-135),offset(points[j],axis,135),axis,145,30,dt);
    let from=stories[i].Run.Job.Position;
    for(const p of points){
      assert.ok(distance(worlds[i].Outpost.Position,p)+95<reach(i));
      assert.equal(moveAt(forSector(i),20,6,from,p,v()),undefined,stories[i].Name);
      from=p;
    }
    assert.equal(go(1).name,'Waiting');
    assert.equal(go(0).name,'Signal');
    assert.match(go(1,limit(i)+.01).fields[0],/abgelaufen/);
    assert.equal(currentGate(),0);
    for(let j=0;j<3;j++)assert.equal(go(j).name,'Signal');
    const result=go(3),[saved,id]=result.fields;
    assert.equal(result.name,'Finished');
    assert.equal(ending(saved,i),code(i,2));
    assert.equal(reward(id),680);
    assert.equal(repair(saved,i,15,100),0);
    assert.equal(currentGate(),0);
    assert.equal(update({...saved,Adventure:id},i,v(),v(),z,0,0,1).name,'Waiting');
  }
});
