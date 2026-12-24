import test from 'node:test';
import assert from 'node:assert/strict';
import * as R from '../../build/Story/SilexRescue.js';
import {transport,suit} from '../../build/Story/RescueModels.js';
import {ShipModule_createPlayer as player} from '../../build/Engine/Physics/ShipState.js';
import {Vec3,QuatModule_forward as forward} from '../../build/Engine/Math/Math3D.js';
import {berth02, facing02} from '../../build/Universe/Shared/Hangar04.js';

const phase = s => s.Phase.cases()[s.Phase.tag];
const distance = (a,b) => Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const near = (a,b) => assert.ok(distance(a,b)<1e-6);
const at = (p,x,z) => new Vec3(p.X+x,p.Y,p.Z+z);

test('the first transfer releases the clamps, the second requires a full 120 seconds',()=>{
  const s=R.create(),ship=player();
  ship.Position=R.start;
  assert.equal(R.dock(s,ship),false);
  ship.Position=at(R.eight,27,0);
  assert.equal(R.dock(s,ship),false);
  ship.Position=at(R.seven,30,35);
  assert.ok(R.dock(s,ship));
  assert.equal(R.anchored(s),true);
  near(R.mooring(s,ship)[0],ship.Position);
  assert.equal(R.answer(s,true),false);
  R.advance(s,60);
  assert.ok(R.choosing(s));
  assert.equal(s.Time,6);
  assert.ok(R.answer(s,true));
  assert.equal(R.answer(s,false),false);
  R.advance(s,4.99);
  assert.equal(R.passengers(s),6);
  near(R.mooring(s,ship)[0],R.berth(ship.ObbHalf.X,R.seven));
  R.advance(s,0.02);
  assert.equal(phase(s),'Eight');
  assert.equal(R.anchored(s),false);
  assert.equal(R.dock(s,ship),false);
  ship.Position=at(R.eight,34,32);
  assert.ok(R.dock(s,ship));
  const lock=R.berth(ship.ObbHalf.X,R.eight);
  let aboard=6;
  for(let i=1;i<480;i++){
    R.advance(s,.25);
    assert.equal(phase(s),'Evacuate');
    assert.ok(R.anchored(s));
    assert.equal(R.dock(s,ship),false);
    assert.ok(R.passengers(s)>=aboard && R.passengers(s)<24);
    aboard=R.passengers(s);
    if(i>10)near(R.mooring(s,ship)[0],lock);
    assert.doesNotMatch(R.line(s)?.[2]??'',/Parasit|Wirt|Assimilation|Banshee/i);
  }
  R.advance(s,.25);
  assert.equal(phase(s),'Release');
  assert.equal(R.passengers(s),24);
  R.advance(s,50);
  assert.ok(R.anchored(s));
  near(R.mooring(s,ship)[0],lock);
});

test('the optical contact disappears and can be found again, even after a lost lock',()=>{
  const s=R.create(),ship=player();
  ship.Position=at(R.seven,26,0);
  R.dock(s,ship); R.advance(s,6); R.answer(s,true); R.advance(s,5);
  ship.Position=at(R.eight,26,0);
  R.dock(s,ship);
  assert.equal(R.contact(16.99),false);
  R.advance(s,30);
  R.observe(s,true,1);
  R.advance(s,1);
  assert.equal(R.contact(s.Time),false);
  R.observe(s,true,2);
  assert.equal(s.Reacquired,false);
  assert.equal(R.openingShield(s,34),34);
  R.advance(s,13);
  R.observe(s,true,1.5);
  assert.equal(s.Reacquired,true);
  assert.equal(R.openingShield(s,34),0);
});

function evacuating(claire) {
  const s=R.create(),ship=player();
  ship.Position=at(R.seven,26,0);
  R.dock(s,ship); R.advance(s,6); R.answer(s,claire); R.advance(s,5);
  ship.Position=at(R.eight,26,0);
  R.dock(s,ship);
  return s;
}

test('one connection for Claire or two distinct knocks for Four open cell nine',()=>{
  for (const claire of [true,false]) {
    const s=evacuating(claire);
    R.advance(s,31.99);
    assert.equal(R.signal(s),false);
    R.advance(s,.02);
    assert.ok(R.signal(s));
    if(!claire) {
      assert.match(R.line(s)[2],/Noch mal/);
      assert.equal(R.signal(s),false);
      R.advance(s,.22);
      assert.ok(R.signal(s));
    }
    assert.equal(R.line(s)[1],claire?'CLAIRE':'VIER');
    assert.equal(R.signal(s),false);
    R.advance(s,3.6);
    assert.equal(R.line(s)[1],'ZELLE 09');
    assert.match(R.line(s)[2],claire?/Wand/:/klopft/);
    R.advance(s,3);
    assert.match(R.line(s)[2],/Tür auf/);
    R.advance(s,88);
    assert.equal(R.shieldCost(s),0);
    assert.equal(R.memory(s),claire?'claire':'vier');
    assert.equal(R.passengers(s),24);
  }
});

test('a long final frame of the pass cannot give a lock after the contact disappears',()=>{
  const s=evacuating(true);
  R.advance(s,29.6);
  R.observe(s,true,1.3);
  R.advance(s,1.3);
  R.observe(s,true,.25);
  assert.equal(s.Reacquired,false);
  assert.ok(Math.abs(s.Spotted-1.4)<1e-6);
  R.advance(s,.25);
  R.observe(s,true,.25);
  assert.equal(s.Spotted,0);
  for(let t=17;t<31;t+=.05){
    const p=R.bugAt(t);
    if(Math.abs(p.X)<26 && Math.abs(p.Z-R.eight.Z)<73) assert.ok(p.Y-R.eight.Y>21);
  }
});

test('the scratch report continues over an early jump and never repeats after a late one',()=>{
  for(const flight of [0,4.7,10,19]){
    const s=R.create();
    const enter=name=>R.enter(s,new R.Phase(s.Phase.cases().indexOf(name),[]));
    enter('Withdraw');
    let lines=[];
    function listen(seconds) {
      for (let i=0;i<Math.round(seconds*10);i++){
        const text=R.line(s)?.[2];
        if(text&&text!==lines.at(-1)) lines.push(text);
        R.advance(s,.1);
      }
    }
    listen(flight);
    enter('Home');
    assert.equal(R.arrivalDone(s),false);
    listen(34);
    assert.equal(R.arrivalDone(s),true);
    assert.equal(lines.filter(l=>l.includes('Luftschleuse')).length,1);
    assert.ok(lines.findIndex(l=>l.includes('Rechnungsempfänger'))>lines.findIndex(l=>l.includes('Luftschleuse')));
    assert.match(lines.at(-1),/auswendig/);
  }
});

test('Ocelot reverses through the doorway and settles on the exact stand used in both ship views',()=>{
  for(let t=0;t<=R.landingDuration;t+=.05){
    const p=R.landingAt(t);
    if(p.Z<6.6){
      assert.ok(Math.abs(p.X-berth02.X)<.001 && p.Y<=.46 && p.Y>=berth02.Y-.001);
      near(forward(R.landingRotation(t)),forward(facing02));
    }
    if(p.Y<0) assert.ok(Math.abs(p.Z-berth02.Z)<.001);
  }
  near(R.landingAt(R.landingDuration),berth02);
  near(R.landingAt(90),berth02);
});

test('a late or incomplete reply requires cutting, even when the target was tracked',()=>{
  const s=evacuating(false);
  R.advance(s,22);
  R.observe(s,true,2);
  R.advance(s,18);
  assert.ok(R.signal(s));
  R.advance(s,13);
  assert.equal(R.signal(s),false);
  assert.equal(R.memory(s),'cut');
  assert.equal(R.openingShield(s,34),0);
  assert.equal(R.shieldCost(s),.4);
  R.advance(s,67);
  assert.equal(phase(s),'Release');
  assert.equal(R.passengers(s),24);
});

test('the fighter waits for the reader to turn green before confirming the scan',()=>{
  const s=evacuating(true);
  R.advance(s,R.readerAt + R.scanDuration - .01);
  assert.equal(R.line(s)[1],'CLAIRE');
  R.advance(s,.02);
  assert.match(R.line(s)[2],/Identifikation abgeschlossen/);
  R.advance(s,2.4);
  assert.match(R.line(s)[2],/Pilotenautorisierung/);
});

test('Claire crosses from the outer hatch to the empty cockpit before authorization',()=>{
  assert.equal(R.eva(70.99),false);
  assert.ok(R.eva(71));
  assert.equal(R.eva(85),false);
  for(const half of [2.4,8.9]) {
    const start=R.suitAt(half,71);
    assert.ok(distance(start,R.berth(half,R.eight))<7);
    for(let i=0;i<14;i++){
      const point=R.suitAt(half,71+i);
      assert.ok(point.X>18 && distance(point,R.fighterSeat)>distance(R.suitAt(half,72+i),R.fighterSeat));
    }
    near(R.suitAt(half,85),R.fighterSeat);
  }
  near(R.wingAt(98),R.fighter);
  assert.ok(distance(R.wingAt(120),R.fighter)>30);
  for(let t=98;t<=120;t+=.25){
    const p=R.wingAt(t);
    assert.ok(p.X>20 || p.Z<R.eight.Z-65);
    assert.ok(distance(p,R.bugAt(t))>8);
    if(t>=R.breakAt) assert.ok(forward(R.wingRotation(t)).Z<0,'Silex banks away from the head-on pass');
  }
});

test('the hunter can be driven away alive, and distance also secures the escape',()=>{
  assert.equal(R.pressured({Alive:true,Hull:150,MaxHull:220}),false);
  assert.ok(R.pressured({Alive:true,Hull:140,MaxHull:220}));
  assert.ok(R.pressured({Alive:false}));
  assert.equal(R.clearOfWrecks(R.eight),false);
  assert.ok(R.clearOfWrecks(R.exit));
  assert.ok(R.clearOfWrecks(at(R.eight,710,0)));
  const ship=player();
  ship.Position=at(R.seven,16,0);
  ship.Velocity=new Vec3(-30,0,-12);
  R.separate(ship);
  near(ship.Position,R.berth(ship.ObbHalf.X,R.seven));
  near(ship.Velocity,new Vec3(0,0,-12));
});

test('transport and EVA meshes use metre scale and finite vertices',()=>{
  for(const [make,axis,min,max] of [[transport,2,122,127],[suit,1,1.8,2.1]]){
    const v=make().Vertices;
    assert.ok(v.length>1000&&v.every(Number.isFinite));
    let lo=Infinity,hi=-Infinity;
    for(let i=axis;i<v.length;i+=10){lo=Math.min(lo,v[i]);hi=Math.max(hi,v[i]);}
    assert.ok(hi-lo>min&&hi-lo<max);
  }
});
