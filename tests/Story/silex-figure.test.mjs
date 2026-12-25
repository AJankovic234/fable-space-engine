import test from 'node:test';
import assert from 'node:assert/strict';
import * as R from '../../build/Story/SilexRescue.js';
import * as Figure from '../../build/Story/Silex/SilexFigure.js';
import * as Walk from '../../build/Story/Silex/SilexFlight.js';
import {helmet,visor} from '../../build/Story/Silex/SilexHead.js';
import {hand,phalanx,phalanxGuard} from '../../build/Story/Silex/SilexSuit.js';
import {AetherWingMeshes_ocelot as ocelot,AetherWingMeshes_ocelotOpen as ocelotOpen,AetherWingMeshes_ocelotHood as ocelotHood} from '../../build/Ships/Models/AetherWingMeshes.js';
import {QuatModule_rotateVec3 as rotate,QuatModule_identity as upright} from '../../build/Engine/Math/Math3D.js';

const v=(X,Y,Z)=>({X,Y,Z});
const minus=(a,b)=>v(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const plus=(a,b)=>v(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
const dot=(a,b)=>a.X*b.X+a.Y*b.Y+a.Z*b.Z;
const long=a=>Math.hypot(a.X,a.Y,a.Z);
const unit=a=>{const l=long(a);return v(a.X/l,a.Y/l,a.Z/l);};
const figure=(pose,root,turn)=>{
  const parts=new Map();
  Figure.assemble(pose,root,turn,(part,p,q)=>parts.set(part,{p,q}));
  return parts;
};
const at=(half,t)=>figure(Walk.poseAt(t),Walk.rootAt(half,t),Walk.turnAt(t));
const point=(joint,x,y,z)=>plus(joint.p,rotate(joint.q,v(x,y,z)));
const head=joint=>point(joint,0,.155,0);
const rest=()=>Figure.limb(0,0,0,0,0);
const standing=()=>({Bow:0,Turn:0,Look:0,Side:0,Tilt:0,Arms:[rest(),rest()],Legs:[rest(),rest()],Grip:[0,0]});
const hulls=[2.1,2.4,3.3,4.44,6.26,6.73,8.6];

test('every part of the suit is a sound mesh',()=>{
  const meshes=Figure.meshes();
  assert.equal(meshes.length,Figure.parts);
  for(const mesh of [...meshes,visor(),hand(),phalanx(),phalanxGuard(),ocelotOpen(),ocelotHood()]) {
    const count=mesh.Vertices.length/10;
    assert.ok(count>20 && count<=65535);
    assert.ok(mesh.Indices.length%3===0 && mesh.Indices.every(i=>i<count));
    for(let i=0;i<mesh.Vertices.length;i+=10){
      const n=Math.hypot(mesh.Vertices[i+3],mesh.Vertices[i+4],mesh.Vertices[i+5]);
      assert.ok(Math.abs(n-1)<.01,'unit normal');
      assert.ok(Number.isFinite(mesh.Vertices[i]+mesh.Vertices[i+1]+mesh.Vertices[i+2]+mesh.Vertices[i+6]));
    }
  }
});

test('upright, Claire has the proportions of a grown woman in armour',()=>{
  const meshes=Figure.meshes(),box=[9,-9,9,-9,9,-9];
  Figure.assemble(standing(),v(0,0,0),upright,(part,p,q)=>{
    const m=meshes[part].Vertices;
    for(let i=0;i<m.length;i+=10){
      const w=plus(p,rotate(q,v(m[i],m[i+1],m[i+2])));
      [w.X,w.Y,w.Z].forEach((x,k)=>{box[2*k]=Math.min(box[2*k],x);box[2*k+1]=Math.max(box[2*k+1],x);});
    }
  });
  const [width,height,depth]=[1,3,5].map(k=>box[k]-box[k-1]);
  assert.ok(height>1.74 && height<1.88,`${height} m`);
  assert.ok(width>.45 && width<.68,`${width} m`);
  assert.ok(depth>.3 && depth<.52,`${depth} m`);
  const parts=figure(standing(),v(0,0,0),upright);
  for(const pair of [Figure.upperArm,Figure.foreArm,Figure.openHand,Figure.thigh,Figure.shin,Figure.boot]){
    const right=parts.get(pair).p,left=parts.get(pair+1).p;
    assert.ok(right.X>0 && Math.abs(right.X+left.X)<1e-9 && Math.abs(right.Y-left.Y)<1e-9);
  }
  // Bauteile verdecken die Fuge am Gelenk, der Helm sitzt über dem Kragen.
  assert.ok(head(parts.get(Figure.head)).Y>.62);
  assert.ok(helmet().Vertices.length/10>10000);
});

test('the walk is one continuous movement from the airlock into the seat',()=>{
  for(const half of hulls){
    let last=at(half,Walk.opening);
    for(let t=Walk.opening+1/60;t<Walk.seated;t+=1/60){
      const now=at(half,t);
      for(const [part,joint] of now){
        const before=last.get(part);
        if(!before) continue; // Hand schließt oder öffnet sich
        assert.ok(long(minus(joint.p,before.p))<.14,`Teil ${part} springt bei ${t.toFixed(2)} s`);
        const same=Math.abs(joint.q.X*before.q.X+joint.q.Y*before.q.Y+joint.q.Z*before.q.Z+joint.q.W*before.q.W);
        assert.ok(2*Math.acos(Math.min(1,same))<.12,`Teil ${part} zuckt bei ${t.toFixed(2)} s`);
      }
      last=now;
    }
  }
});

test('she passes the open hatch in the middle and clears even the widest hull',()=>{
  assert.equal(Walk.hatch(Walk.opening-.01),0);
  assert.ok(Walk.hatch(70.9)>.99 && Walk.hatch(72.6)>.99);
  assert.equal(Walk.hatch(79),0);
  for(const half of hulls){
    const port=R.modulePort(half,R.clinic);
    assert.equal(Walk.visible(Walk.opening-.01),false);
    for(let t=Walk.opening;t<77;t+=1/60){
      const body=at(half,t),inside=[head(body.get(Figure.head)),body.get(Figure.pelvis).p,point(body.get(Figure.chest),0,.2,.2)];
      for(const world of inside){
        const p=minus(world,port);
        if(p.X<2.1) assert.ok(p.X>.65 && Math.hypot(p.Y,p.Z)<.7,`Schleuse, halbe Breite ${half}, ${t.toFixed(2)} s`);
        // Unter der Bordwand bleibt sie auf Höhe des Moduls.
        else if(half>3 && p.X<half) assert.ok(p.Y<1.3,`Rumpf, halbe Breite ${half}, ${t.toFixed(2)} s`);
      }
    }
  }
});

test('the canopy opens before she arrives and closes over her',()=>{
  assert.equal(Walk.canopy(75),0);
  assert.ok(Walk.canopy(82)>.99 && Walk.canopy(85.5)>.99);
  assert.equal(Walk.canopy(Walk.seated),0);
  assert.equal(Walk.visible(Walk.seated),false);
  const span=mesh=>{const b=[9,-9];for(let i=2;i<mesh.Vertices.length;i+=10){b[0]=Math.min(b[0],mesh.Vertices[i]);b[1]=Math.max(b[1],mesh.Vertices[i]);}return b;};
  span(ocelotOpen()).forEach((z,i)=>assert.ok(Math.abs(z-span(ocelot())[i])<1e-6,'the open fighter keeps its length'));
  const seat=at(2.1,Walk.seated-.01),local=p=>rotate({X:-R.fighterRot.X,Y:-R.fighterRot.Y,Z:-R.fighterRot.Z,W:R.fighterRot.W},minus(p,R.fighter));
  assert.ok(local(point(seat.get(Figure.head),0,.33,0)).Y<1.06,'the helmet fits under the canopy');
  assert.ok(local(seat.get(Figure.boot).p).Z>-2.5 && local(seat.get(Figure.boot).p).Y<.3);
});

test('each shot keeps her in the picture, and three of four show her face',()=>{
  assert.ok(R.eva(Walk.cutAcross) && Walk.cutAcross<Walk.cutFace && Walk.cutFace<81 && Walk.cutArrival<R.readerAt);
  for(const half of hulls) for(let t=70;t<R.readerAt;t+=.05){
    const [eye,focus,fov]=Walk.shotAt(half,t),body=at(half,t),helm=body.get(Figure.head);
    const front=unit(minus(focus,eye)),right=unit(v(-front.Z,0,front.X)),up=v(right.Y*front.Z-right.Z*front.Y,right.Z*front.X-right.X*front.Z,right.X*front.Y-right.Y*front.X);
    const seen=minus(head(helm),eye),depth=dot(seen,front),reach=Math.tan(fov/2);
    assert.ok(depth>1,`Kamera zu nah, ${t.toFixed(2)} s`);
    assert.ok(Math.abs(dot(seen,up)/depth)<reach*.86 && Math.abs(dot(seen,right)/depth)<reach*1.5*.9,`halbe Breite ${half}, ${t.toFixed(2)} s`);
    if(t>71.8 && (t<Walk.cutAcross || t>Walk.cutFace+.3))
      assert.ok(dot(rotate(helm.q,v(0,0,-1)),unit(minus(eye,head(helm))))>.45,`Gesicht abgewandt, ${t.toFixed(2)} s`);
  }
});
