import test from 'node:test';
import assert from 'node:assert/strict';
import * as R from '../../build/Story/SilexRescue.js';
import * as Figure from '../../build/Story/Silex/SilexFigure.js';
import * as Walk from '../../build/Story/Silex/SilexFlight.js';
import {helmet,visor,lids,mouths} from '../../build/Story/Silex/SilexHead.js';
import {hand,phalanx,phalanxGuard} from '../../build/Story/Silex/SilexSuit.js';
import {ventedCabin} from '../../build/Story/RescueModels.js';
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
  Figure.assemble(pose,root,turn,(part,p,q,size)=>parts.set(part,{p,q,size}));
  return parts;
};
const at=(half,t)=>figure(Walk.poseAt(t),Walk.rootAt(half,t),Walk.turnAt(t));
const point=(joint,x,y,z)=>plus(joint.p,rotate(joint.q,v(x,y,z)));
const head=joint=>point(joint,0,.155,0);
const rest=()=>Figure.limb(0,0,0,0,0);
const standing=()=>({Bow:0,Turn:0,Look:0,Side:0,Tilt:0,Arms:[rest(),rest()],Legs:[rest(),rest()],Grip:[0,0]});
const hulls=[2.1,2.4,3.3,4.44,6.26,6.73,8.6];
const meshes=Figure.meshes();
/** Punkte eines Teils in der Welt, jeder `step`-te. */
const skin=(part,{p,q,size},step=1)=>{
  const m=meshes[Figure.meshOf(part)].Vertices,out=[];
  for(let i=0;i<m.length;i+=10*step) out.push(plus(p,rotate(q,v(m[i]*size.X,m[i+1]*size.Y,m[i+2]*size.Z))));
  return out;
};
/** Ort im Maß des Jägers. */
const aboard=p=>rotate({X:-R.fighterRot.X,Y:-R.fighterRot.Y,Z:-R.fighterRot.Z,W:R.fighterRot.W},minus(p,R.fighter));

test('every part of the suit is a sound mesh',()=>{
  assert.equal(meshes.length,Figure.meshOf(Figure.parts-1)+1);
  assert.ok(lids().length>2 && mouths().length>4,'blinking and speaking need steps in between');
  for(const mesh of [...meshes,...lids(),...mouths(),visor(),hand(),phalanx(),phalanxGuard(),ocelotOpen(),ocelotHood()]) {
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
  const box=[9,-9,9,-9,9,-9];
  for(const [part,joint] of figure(standing(),v(0,0,0),upright)) for(const w of skin(part,joint))
    [w.X,w.Y,w.Z].forEach((x,k)=>{box[2*k]=Math.min(box[2*k],x);box[2*k+1]=Math.max(box[2*k+1],x);});
  const [width,height,depth]=[1,3,5].map(k=>box[k]-box[k-1]);
  assert.ok(height>1.74 && height<1.88,`${height} m`);
  assert.ok(width>.45 && width<.68,`${width} m`);
  assert.ok(depth>.3 && depth<.52,`${depth} m`);
  const parts=figure(standing(),v(0,0,0),upright);
  for(const pair of [Figure.upperArm,Figure.foreArm,Figure.hand,Figure.thigh,Figure.shin,Figure.boot]){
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
        assert.ok(long(minus(joint.p,before.p))<.14,`Teil ${part} springt bei ${t.toFixed(2)} s`);
        const same=Math.abs(joint.q.X*before.q.X+joint.q.Y*before.q.Y+joint.q.Z*before.q.Z+joint.q.W*before.q.W);
        // Eine Hand schließt sich in drei Zehntelsekunden, die Fingerspitzen drehen dabei am weitesten.
        assert.ok(2*Math.acos(Math.min(1,same))<(part<Figure.finger?.12:.26),`Teil ${part} zuckt bei ${t.toFixed(2)} s`);
      }
      last=now;
    }
  }
});

test('no wrist, elbow or knee turns further than a human one',()=>{
  for(let t=Walk.opening;t<Walk.seated;t+=1/60){
    const {Arms,Legs}=Walk.poseAt(t);
    for(const arm of Arms){
      [arm.Roll,arm.Flex,arm.Tip].forEach((angle,i)=>{
        const [least,most]=Figure.limits[i];
        assert.ok(angle>least+.05 && angle<most-.05,`Handgelenk ${i} steht bei ${t.toFixed(2)} s auf ${angle.toFixed(2)}`);
      });
      // Knochen und Unterarmdrehung zusammen: Kein Handgelenk ist gleichzeitig stark geknickt und gekippt.
      assert.ok(Math.hypot(arm.Flex,arm.Tip)<.75,`geknicktes Handgelenk bei ${t.toFixed(2)} s`);
    }
    for(const limb of [...Arms,...Legs]) assert.ok(limb.Bend>.03 && limb.Bend<2.3,`Gelenk ${limb.Bend.toFixed(2)} bei ${t.toFixed(2)} s`);
  }
});

test('her hands close around the bars and the windscreen frame and stay on them',()=>{
  const port=R.modulePort(2.1,R.clinic),grips=t=>{
    const body=at(2.1,t);
    return [1,-1].map((side,i)=>{
      const c=Figure.gripCentre;
      return {side,closed:Walk.poseAt(t).Grip[i],centre:point(body.get(Figure.hand+i),side*c.X,c.Y,c.Z)};
    });
  };
  let bars=[0,0],frame=[0,0];
  for(let t=70;t<72;t+=1/60) for(const {side,closed,centre} of grips(t)) if(closed>.6){
    const p=minus(centre,port);
    assert.ok(Math.hypot(p.X-Walk.barX,p.Z-side*Walk.barSide)<.006,`Hand neben der Stange, ${t.toFixed(2)} s`);
    assert.ok(Math.abs(p.Y)<.45,'zwischen den Schellen');
    bars[side>0?0:1]+=1/60;
  }
  // Der Scheibenrahmen läuft oben über die Kanzel: Die Hände liegen links und rechts von der Mitte.
  for(let t=83;t<R.readerAt;t+=1/60) for(const {side,closed,centre} of grips(t)) if(closed>.6){
    const p=aboard(centre);
    assert.ok(Math.abs(p.Z+2.53)<.006 && p.Y>.86 && p.Y<.94 && side*p.X>.12 && side*p.X<.28,`Hand neben dem Rahmen, ${t.toFixed(2)} s`);
    frame[side>0?0:1]+=1/60;
  }
  for(const time of [...bars,...frame]) assert.ok(time>.6,`nur ${time.toFixed(2)} s Halt`);
  // Beide Stangen gibt es wirklich, und zwar dort, wo sie zufasst.
  const hull=ventedCabin().Vertices,near=[0,0];
  for(let i=0;i<hull.length;i+=10) [1,-1].forEach((side,k)=>{
    if(Math.abs(Math.hypot(hull[i]-Walk.barX,hull[i+2]-side*Walk.barSide)-Walk.barRadius)<.001) near[k]++;
  });
  assert.ok(near.every(n=>n>=32));
});

test('nothing of her sinks into the airlock, and her knees pass behind the instrument panel',()=>{
  const port=R.modulePort(2.1,R.clinic);
  for(let t=Walk.opening;t<73;t+=1/15) for(const [part,joint] of at(2.1,t)) for(const w of skin(part,joint,4)){
    const p=minus(w,port);
    assert.ok(p.X>.53,`Teil ${part} im Innenschott, ${t.toFixed(2)} s`);
    if(p.X<2) assert.ok(Math.hypot(p.Y,p.Z)<.875,`Teil ${part} in der Kammerwand, ${t.toFixed(2)} s`);
  }
  for(let t=Walk.arrivesAt;t<R.readerAt;t+=1/15){
    const body=at(2.1,t);
    for(const part of [Figure.thigh,Figure.knee,Figure.shin,Figure.boot]) for(const i of [0,1]) for(const w of skin(part+i,body.get(part+i),4)){
      const p=aboard(w);
      assert.ok(p.Y>-.36,`Fuß im Boden, ${t.toFixed(2)} s`);
      if(p.Y>.27 && p.Y<.42) assert.ok(p.Z>-2.24,`Bein im Instrumentenbrett, ${t.toFixed(2)} s`);
    }
  }
});

test('she blinks now and then and otherwise keeps her eyes open',()=>{
  let shut=0,blinks=0,last=0;
  for(let t=Walk.opening;t<Walk.seated;t+=1/60){
    const {Lids,Mouth}=Walk.faceAt(t);
    assert.ok(Lids>=0 && Lids<=1 && Mouth>=0 && Mouth<=1);
    if(Lids>.5){shut+=1/60; if(last<=.5) blinks++;}
    last=Lids;
  }
  assert.ok(blinks>=5 && blinks<=12 && shut<2.5,`${blinks} Lidschläge, ${shut.toFixed(2)} s`);
});

test('gas, frost and dust stay within the glow batch and end with the walk',()=>{
  for(const half of hulls) for(let t=Walk.opening;t<Walk.seated;t+=1/20){
    const specks=Walk.specksAt(half,t);
    assert.ok(specks.length<=200,`${specks.length} Teilchen bei ${t.toFixed(2)} s`);
    for(const [p,size,tint] of specks) assert.ok(Number.isFinite(p.X+p.Y+p.Z+tint.X+tint.Y+tint.Z) && size>0 && size<4 && tint.X>=0);
  }
  assert.equal(Walk.specksAt(2.1,Walk.seated-.01).length,0);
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
  const seat=at(2.1,Walk.seated-.01);
  assert.ok(aboard(point(seat.get(Figure.head),0,.33,0)).Y<1.06,'the helmet fits under the canopy');
  assert.ok(aboard(seat.get(Figure.boot).p).Z>-2.5 && aboard(seat.get(Figure.boot).p).Y<.3);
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
