import test from 'node:test';
import assert from 'node:assert/strict';
import { studies } from '../../build/Ships/Studies/FreighterStudies.js';
import { nanoGnat, gnatCouplingZ } from '../../build/Ships/Studies/FighterStudies.js';

const carriers = studies.filter(s => s.Dock);

// Clip each triangle at the mating plane. The outer bound uses the farthest
// corner. Projection on the radial axis through the centroid gives a lower
// bound for the whole clipped face, including the edges between vertices.
function checkSection(v, plane, direction, check) {
  for(let i=0;i<v.length;i+=30) {
    const points=[];
    for(let j=0;j<3;j++) {
      const a=i+10*j,b=i+10*((j+1)%3);
      const za=(v[a+2]-plane)*direction,zb=(v[b+2]-plane)*direction;
      if(za>0) points.push([v[a],v[a+1]]);
      if((za>0)!==(zb>0)) {
        const t=za/(za-zb);
        points.push([v[a]+(v[b]-v[a])*t,v[a+1]+(v[b+1]-v[a+1])*t]);
      }
    }
    if(!points.length) continue;
    const [x,y]=points.reduce(([sx,sy],[px,py])=>[sx+px,sy+py],[0,0]);
    const len=Math.hypot(x,y);
    check(len ? Math.min(...points.map(([a,b])=>(a*x+b*y)/len)) : 0,
          Math.max(...points.map(([a,b])=>Math.hypot(a,b))));
  }
}

test('eight independent freight designs follow the study price order', () => {
  assert.deepEqual(studies.map(s => [s.Model.Code,s.Credits]), [
    ['SC-01',8000], ['TR-05',16000], ['FC-12',28000], ['FR-18',48000],
    ['CM-03',75000], ['MC-08',125000], ['CM-14',195000], ['MX-02',280000]
  ]);
  assert.equal(new Set(studies.map(s => s.Model.Mesh)).size, 8);
  assert.deepEqual(studies.map(s => s.ClassName),
    [...Array(4).fill('Kleiner Frachter'), ...Array(4).fill('Mittlerer Frachter')]);
  assert.ok(studies.every(s => s.Capacity && s.Range));
  assert.deepEqual(carriers.map(s => s.Model.Name), ['Nano-Hauler','Dart-Hauler','Orion-Carrier']);
});

for (const {Model, Dock} of studies) {
  test(Model.Name+' has a standalone 16-bit mesh with lit thrusters', () => {
    const {Vertices:v,Indices:ids} = Model.Mesh();
    assert.ok(ids.length > 0 && ids.length <= 65535 && ids.length % 3 === 0);
    assert.ok(ids.every((n,i) => n === i));
    assert.equal(v.length,ids.length*10);
    assert.ok(v.every(Number.isFinite));
    for (let i=0;i<v.length;i+=10)
      assert.ok(Math.abs(Math.hypot(v[i+3],v[i+4],v[i+5])-1) < .001);
    assert.ok(Model.Jets.length > 0);
    for (const [p,r] of Model.Jets) {
      assert.ok(r > 0 && v.some((_,i) => i%10 === 0 && v[i+9] > 0 &&
        Math.hypot(v[i]-p.X,v[i+1]-p.Y,v[i+2]-p.Z) < r*1.6));
    }
  });

  if (Dock) test(Model.Name+' fits the original Gnat and clears its four nozzles', () => {
    assert.equal(Dock.Craft,nanoGnat);
    const {Position:p,Release:d} = Dock;
    assert.ok(p.X===0 && p.Y===0 && d.X===0 && d.Y===0 && d.Z<0);
    const hull=Model.Mesh().Vertices, fighter=Dock.Craft.Mesh().Vertices;
    const seam=p.Z+gnatCouplingZ;
    const bow=Math.min(...hull.filter((_,i)=>i%10===2));
    assert.ok(Math.abs(bow-seam)<1e-5,'coupling surfaces meet');
    // The rear struts fit inside the socket, the engines outside it.
    // Translation toward the bow only reduces the overlapping sections.
    const aft=Math.max(...fighter.filter((_,i)=>i%10===2))+p.Z;
    checkSection(fighter,gnatCouplingZ+1e-5,1,(min,max)=>
      assert.ok(max<.38 || min>.82,'fighter intrudes into coupling ring'));
    checkSection(hull,aft,-1,(min,max)=>
      assert.ok(min>.38 && max<.82,'carrier blocks struts or engines'));
    assert.ok(aft+d.Z<bow-1,'separated Gnat clears the carrier');
  });
}
