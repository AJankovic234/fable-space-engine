import test from 'node:test';
import assert from 'node:assert/strict';
import * as R from '../../build/Story/SilexRescue.js';
import * as Radio from '../../build/Story/RescueRadio.js';
import * as Walk from '../../build/Story/Silex/SilexFlight.js';
import {transport,clinic,debris,cabin,ventedCabin,collar} from '../../build/Story/RescueModels.js';
import {ShipModule_createPlayer as player} from '../../build/Engine/Physics/ShipState.js';
import {Vec3,QuatModule_forward as forward} from '../../build/Engine/Math/Math3D.js';
import {berth02, facing02} from '../../build/Universe/Shared/Hangar04.js';
import {createSim} from '../combat-sim.mjs';

const phase = s => s.Phase.cases()[s.Phase.tag];
const enter = (s,name) => R.enter(s,new R.Phase(s.Phase.cases().indexOf(name),[]));
const minus = (a,b) => new Vec3(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const distance = (a,b) => Math.hypot(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
const near = (a,b) => assert.ok(distance(a,b)<1e-6,`${a} != ${b}`);
const at = (p,x,z,y=0) => new Vec3(p.X+x,p.Y+y,p.Z+z);
const kestrel = new Vec3(260,24,-520);
const text = s => Radio.line(s)?.[1] ?? '';
const widths = [2.1,2.4,6.26,6.73,8.9];

function board(s,ship){
  ship.Position=at(R.transport,30,35);
  assert.ok(R.dock(s,ship));
  R.advance(s,R.couplingTime(s));
}
/** Bis zur Frage, wer mit Zelle neun redet. */
function asked(claire){
  const s=R.create(),ship=player();
  board(s,ship);
  R.advance(s,60);
  assert.ok(R.choosing(s));
  assert.ok(R.answer(s,claire));
  return [s,ship];
}
/** Zelle neun auf Vertrauen geöffnet, Modul an der Martha. */
function evacuating(claire=true){
  const [s,ship]=asked(claire);
  R.advance(s,R.listenAt-s.Time);
  assert.ok(R.signal(s));
  if(!claire){R.advance(s,.2); assert.ok(R.signal(s));}
  R.attach(s,ship);
  R.advance(s,R.castOff(s)-s.Time);
  assert.equal(phase(s),'Haul');
  ship.Position=at(R.clinic,34,32);
  assert.ok(R.dock(s,ship));
  R.advance(s,R.couplingTime(s));
  assert.equal(phase(s),'Evacuate');
  R.enter(s,s.Phase);
  return [s,ship];
}

test('the call is a real trip: seven kilometres to the transport, almost three more to the Martha',()=>{
  const out=distance(kestrel,R.transport),on=distance(R.transport,R.clinic);
  assert.ok(out>6500 && out<7500,`${out}`);
  assert.ok(on>2600 && on<3200,`${on}`);
  assert.ok(distance(kestrel,R.clinic)>out,'the hospital ship waits beyond the transport');
  // Beide Funksprüche nennen die Strecke, die wirklich zu fliegen ist.
  const s=R.create(),world=createSim().world,heard=[];
  const listen=metres=>{
    world.Player.Position=at(R.transport,0,metres);
    for(let i=0;i<900;i++){Radio.advance(s,world,.1); if(text(s)!==heard.at(-1)) heard.push(text(s));}
  };
  listen(6900); listen(3000); listen(900);
  const all=heard.join(' ');
  assert.match(all,/sieben Kilometer/);
  assert.match(all,/drei Kilometer hinter dem Transporter/);
});

test('Voss asks for the people, and nobody mentions salvage',()=>{
  for(const briefed of [true,false]){
    const s=R.create(),world=createSim().world,heard=[];
    s.Briefed=briefed;
    world.Player.Position=at(R.transport,0,6900);
    for(let i=0;i<900;i++){Radio.advance(s,world,.1); const l=Radio.line(s); if(l&&l[1]!==heard.at(-1)?.[1]) heard.push(l);}
    assert.equal(heard[0][0],briefed?'VIER':'VOSS');
    const all=heard.map(l=>l[1]).join(' ');
    if(!briefed) assert.match(all,/Vierundzwanzig Leute.*Rettungsmodul.*zur Martha.*Sanitätsschiff/);
    assert.match(all,/acht davon verletzt/);
    assert.doesNotMatch(all,/Bergelohn|bergen|Bergung/i);
    assert.equal(heard.filter(l=>/Bin unterwegs/.test(l[1])).length,1);
  }
});

test('looking into the empty fighter gets its answer at once, conversations wait for each other',()=>{
  const s=R.create(),world=createSim().world;
  world.Player.Position=at(R.transport,0,1400);
  Radio.advance(s,world,.1);
  const first=text(s);
  s.Inspected=true;
  Radio.advance(s,world,.1);
  assert.equal(text(s),first,'the current line is not cut off');
  const heard=[];
  for(let i=0;i<1500;i++){Radio.advance(s,world,.1); const l=text(s); if(l&&l!==heard.at(-1)) heard.push(l);}
  assert.match(heard[1],/Kanzel ist zu/);
  assert.equal(new Set(heard).size,heard.length,'nothing repeats');
  assert.ok(heard.some(l=>/Setzen Sie bitte von oben/.test(l)));
});

test('a fast ship still hears where to land, and never between a question and its answer',()=>{
  // 60 Sekunden sind gut 120 m/s, schneller ist kein Startschiff auch mit Boost.
  for(let seconds=60;seconds<=110;seconds+=5){
    const s=R.create(),world=createSim().world,heard=[];
    s.Briefed=true;
    for(let t=0;t<seconds;t+=.1){
      const left=7300*(1-t/seconds);
      world.Player.Position=at(R.transport,0,left);
      s.Inspected=left<560;
      Radio.advance(s,world,.1);
      const l=Radio.line(s);
      if(l&&l[1]!==heard.at(-1)?.[1]) heard.push([...l]);
    }
    const order=heard.map(l=>l[1]);
    assert.ok(order.some(l=>/Setzen Sie bitte von oben/.test(l)),`${seconds} s: ${order.join(' | ')}`);
    for(let i=0;i+1<heard.length;i++) if(heard[i][1].endsWith('?')) assert.notEqual(heard[i+1][0],'VIER',`${seconds} s: ${heard[i][1]}`);
    for(const [question,answer] of [['Was ist passiert?',/Radar/],['Und euer Geleitschutz?',/Drei Jäger/]]){
      const i=order.indexOf(question);
      if(i>=0&&i+1<order.length) assert.match(order[i+1],answer);
    }
  }
});

test('the saddle lines up on the open side and the pressure tunnel seals before boarding',()=>{
  const ship=player(),s=R.create(),half=ship.ObbHalf.X;
  ship.Position=at(R.transport,-25,0);
  assert.equal(R.dock(s,ship),false,'not through the hull');
  ship.Position=at(R.transport,120,0);
  assert.equal(R.dock(s,ship),false,'too far away');
  ship.Position=at(R.transport,36,35);
  assert.ok(R.dock(s,ship));
  assert.equal(phase(s),'AlignModule');
  assert.equal(R.anchored(s),true);
  near(R.mooring(s,ship)[0],ship.Position);
  assert.equal(R.tunnel(s),1);
  R.advance(s,s.AlignTime);
  assert.ok(R.latched(s));
  const [p]=R.mooring(s,ship);
  near(new Vec3(p.X,p.Y+R.cabinOffset(half).Y,p.Z),R.modulePort(half,R.transport));
  R.advance(s,2.4);
  assert.equal(phase(s),'Transfer');
  assert.equal(R.aboard(s),22);
  assert.equal(R.answer(s,true),false,'nobody has asked yet');
});

test('one module changes inertia and hitbox once, letting go restores the ship',()=>{
  const s=R.create(),ship=player();
  const shape=()=>[ship.ObbHalf,ship.ObbCenter,ship.Radius,ship.TurnResponse,ship.BrakeDamping,ship.DriftDamping,ship.RollAgility];
  const original=shape();
  R.attach(s,ship);
  const loaded=shape();
  assert.ok(R.hasModule(s));
  assert.ok(ship.ObbHalf.Z>=4.4 && ship.ObbCenter.Y-ship.ObbHalf.Y<=R.cabinOffset(ship.ObbHalf.X).Y-1.49);
  assert.ok(ship.Radius>original[2] && ship.BrakeDamping<original[4]);
  R.attach(s,ship);
  assert.deepEqual(shape(),loaded);
  R.detach(s,ship);
  R.detach(s,ship);
  assert.deepEqual(shape(),original);
  assert.equal(R.hasModule(s),false);
});

test('one connection for Claire or two distinct knocks for Four open cell nine',()=>{
  for (const claire of [true,false]) {
    const [s]=asked(claire);
    assert.equal(R.answer(s,!claire),false,'the choice stands');
    R.advance(s,R.listenAt-.01-s.Time);
    assert.equal(R.signal(s),false);
    R.advance(s,.02);
    assert.ok(R.signal(s));
    if(!claire) {
      assert.match(text(s),/Noch mal/);
      assert.equal(R.signal(s),false,'one key press is one knock');
      R.advance(s,.22);
      assert.ok(R.signal(s));
    }
    assert.equal(Radio.line(s)[0],claire?'CLAIRE':'VIER');
    assert.match(text(s),/roten Griff/);
    assert.equal(R.signal(s),false);
    R.advance(s,6);
    assert.equal(Radio.line(s)[0],'ZELLE 09');
    R.advance(s,4.5);
    assert.match(text(s),/Tür ist offen/);
    assert.equal(R.aboard(s),22);
    R.advance(s,4);
    assert.equal(R.aboard(s),24);
    assert.equal(R.shieldCost(s),0);
    assert.equal(R.memory(s),claire?'claire':'vier');
    R.advance(s,R.castOff(s)-s.Time+.01);
    assert.equal(phase(s),'Haul');
    assert.equal(R.tunnel(s),0);
  }
});

test('a late or incomplete reply requires cutting, and that costs shield, never people',()=>{
  const [s]=asked(false);
  R.advance(s,R.cutAt-1-s.Time);
  assert.ok(R.signal(s));
  R.advance(s,1.01);
  assert.equal(R.signal(s),false);
  assert.equal(R.memory(s),'cut');
  assert.equal(R.shieldCost(s),.4);
  assert.match(text(s),/ich schneide/);
  R.advance(s,R.cutThrough-R.cutAt);
  assert.match(text(s),/Tür ist durch/);
  R.advance(s,4.2);
  assert.equal(R.aboard(s),24);
  R.advance(s,R.castOff(s)-s.Time+.01);
  assert.equal(phase(s),'Haul');
});

test('the count never loses anyone through two full minutes at the Martha',()=>{
  const [s,ship]=evacuating();
  const lock=R.berth(ship.ObbHalf.X,R.clinic);
  let safe=0;
  for(let i=0;i<479;i++){
    R.advance(s,.25);
    assert.equal(phase(s),'Evacuate');
    assert.ok(R.anchored(s) && R.hasModule(s));
    assert.equal(R.dock(s,ship),false);
    near(R.mooring(s,ship)[0],lock);
    assert.ok(R.safe(s)>=safe);
    safe=R.safe(s);
    assert.equal(safe+R.aboard(s)+(s.Time>=R.hatchOpens?1:0),24);
    assert.doesNotMatch(text(s),/Parasit|Wirt|Assimilation|Banshee/i);
  }
  assert.ok(R.safe(s)===23,'Claire is out there, the others are safe');
  R.advance(s,.25);
  assert.equal(phase(s),'Release');
  // Abkoppeln muss Vier selbst.
  R.advance(s,50);
  assert.equal(phase(s),'Release');
  assert.ok(R.anchored(s) && R.hasModule(s));
  assert.equal(R.tunnel(s),1,'the empty module stays at the Martha');
  near(R.mooring(s,ship)[0],lock);
  enter(s,'Home');
  assert.equal(R.safe(s),23);
  R.advance(s,R.landingDuration);
  assert.equal(R.safe(s),24);
});

test('something shows up once on the way and is gone three seconds later',()=>{
  const s=R.create(),ship=player();
  enter(s,'Haul');
  ship.Position=at(R.transport,40,-200);
  assert.equal(R.glimpse(s,ship),false);
  ship.Position=at(R.clinic,0,1500);
  assert.ok(R.glimpse(s,ship));
  assert.equal(R.glimpse(s,ship),false);
  assert.ok(distance(R.shadowed(s),ship.Position)>500);
  R.advance(s,R.shadowDuration-.05);
  assert.ok(R.shadowed(s));
  R.advance(s,.1);
  assert.equal(R.shadowed(s),undefined);
});

test('the optical contact disappears and can be found again, even after a lost lock',()=>{
  const [s]=evacuating();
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

test('a long final frame of the pass cannot give a lock after the contact disappears',()=>{
  const [s]=evacuating();
  R.advance(s,29.6);
  R.observe(s,true,1.3);
  R.advance(s,1.3);
  R.observe(s,true,.25);
  assert.equal(s.Reacquired,false);
  assert.ok(Math.abs(s.Spotted-1.4)<1e-6);
  R.advance(s,.25);
  R.observe(s,true,.25);
  assert.equal(s.Spotted,0);
});

test('the beetle clears the hull of the Martha on every pass, also while Four is still hooked up',()=>{
  for(let t=17;t<=240;t+=.05){
    const p=minus(R.bugAt(t),R.clinic);
    if(Math.abs(p.X)<26 && Math.abs(p.Z)<73) assert.ok(p.Y>21 || Math.abs(p.X)>19,`${t.toFixed(2)} s: ${p}`);
  }
});

test('the fighter waits for the reader to turn green before confirming the scan',()=>{
  const [s]=evacuating();
  R.advance(s,R.identifiedAt-.01);
  assert.doesNotMatch(text(s),/Identifikation/);
  R.advance(s,.02);
  assert.match(text(s),/Identifikation abgeschlossen/);
  R.advance(s,3.3);
  assert.match(text(s),/Pilotenautorisierung/);
});

test('Claire crosses from the outer hatch to the empty cockpit before authorization',()=>{
  assert.equal(R.eva(70.99),false);
  assert.ok(R.eva(71));
  assert.equal(R.eva(85),false);
  for(const half of widths) {
    const seat=Walk.rootAt(half,Walk.seated-.01),start=Walk.rootAt(half,71);
    assert.ok(distance(start,R.berth(half,R.clinic))<7);
    // Bis sie über der Kanzel ist, kommt sie dem Sitz jede Sekunde näher.
    for(let t=71;t<Walk.arrivesAt;t++){
      const point=Walk.rootAt(half,t);
      assert.ok(point.X>18 && distance(point,seat)>distance(Walk.rootAt(half,t+1),seat),`halbe Breite ${half}, ${t} s`);
    }
    assert.ok(distance(seat,R.fighterSeat)<1.2,'her helmet ends up where the camera looks for her');
  }
  near(R.wingAt(98),R.fighter);
  assert.ok(distance(R.wingAt(120),R.fighter)>30);
  for(let t=98;t<=240;t+=.25){
    const p=minus(R.wingAt(t),R.clinic);
    assert.ok(p.X>20 || p.Z<-65,`${t} s: ${p}`);
    assert.ok(distance(R.wingAt(t),R.bugAt(t))>8,`${t} s`);
    if(t>=R.breakAt && t<=120) assert.ok(forward(R.wingRotation(t)).Z<0,'Silex banks away from the head-on pass');
  }
});

test('outside, her mouth only moves while her own line is on the radio',()=>{
  const [s]=evacuating();
  let spoken=0;
  for(R.advance(s,70-s.Time);s.Time<R.readerAt;R.advance(s,1/60)) if(Walk.faceAt(s.Time).Mouth>.12){
    const line=Radio.line(s);
    assert.ok(line && line[0]==='CLAIRE',`Mund offen ohne Satz, ${s.Time.toFixed(2)} s`);
    spoken+=1/60;
  }
  assert.ok(spoken>2.5,`${spoken.toFixed(1)} s gesprochen`);
});

test('every line at the locks stays long enough to be read',()=>{
  const check=(name,s,seconds)=>{
    let last='',since=0,clock=0;
    const done=()=>{ if(last){ const need=.7+.045*last.length; assert.ok(clock-since>=need-.06,`${name}: ${(clock-since).toFixed(1)} s für „${last}“`);} };
    for(;clock<seconds;clock+=.05){
      const now=text(s);
      if(now!==last){done(); last=now; since=clock;}
      R.advance(s,.05);
    }
  };
  // Bis zur Frage, danach beide Antworten und der Schneider
  const waiting=R.create(); board(waiting,player()); check('An Bord',waiting,18.4);
  for(const claire of [true,false]){ const [s]=asked(claire); check('Antwort',s,R.listenAt+12-R.choiceAt); }
  for(const claire of [true,false]){ const [s]=asked(claire); R.advance(s,R.listenAt+14-s.Time); R.signal(s); R.advance(s,.2); R.signal(s); check('Zelle neun',s,17.8); }
  const cut=asked(true)[0]; R.advance(cut,R.cutAt-cut.Time); check('Schneider',cut,13);
  for(const found of [false,true]){
    const [s]=evacuating(); s.Reacquired=found; check('Zwei Minuten',s,119.9);
    R.advance(s,.2); check('Abkoppeln',s,18);
  }
  const home=R.create(); enter(home,'Home'); check('Kestrel',home,R.dockCall(home)+R.dockTalk);
});
test('the distances called over the radio are the ones on the screen',()=>{
  const [s,ship]=evacuating(),here=R.berth(ship.ObbHalf.X,R.clinic),spoken=new Map();
  for(;s.Time<119;R.advance(s,.1)){
    const l=text(s);
    if(l) spoken.set(l,[...(spoken.get(l)??[]),s.Time]);
  }
  const during=word=>[...spoken].find(([l])=>l.includes(word))[1].map(t=>distance(here,R.bugAt(t)));
  for(const [word,metres] of [['sechshundert Meter',600],['dreihundert Meter',300]])
    assert.ok(during(word).some(d=>Math.abs(d-metres)<.05*metres),`${word}: ${during(word).map(Math.round)}`);
  assert.ok(during('keine zweihundert Meter').every(d=>d<200));
  const ahead=[...spoken].find(([l])=>l.includes('von vorn'))[1];
  assert.ok(ahead.every(t=>R.bugAt(t).Z<here.Z-60),'he really comes from ahead');
});

test('the scratch report continues over an early trip home and never repeats after a late one',()=>{
  for(const flight of [0,4.7,10,30]){
    const s=R.create(),world=createSim().world,lines=[];
    world.Enemies[0].Alive=true;
    enter(s,'Withdraw');
    const hear=()=>{const l=text(s); if(l&&l!==lines.at(-1)) lines.push(l);};
    for(let t=0;t<=flight;t+=.1){Radio.advance(s,world,.1); hear(); R.advance(s,.1);}
    s.DockCallAt=Radio.remaining(s);
    enter(s,'Home');
    assert.equal(R.arrivalDone(s),false);
    for(let t=0;t<R.dockCall(s)+R.dockTalk+.2;t+=.1){Radio.advance(s,world,.1); hear(); R.advance(s,.1);}
    assert.equal(R.arrivalDone(s),true);
    assert.equal(lines.filter(l=>l.includes('Die Vierundzwanzigste sollte')).length,1);
    assert.equal(lines.filter(l=>l.includes('Der wollte rein')).length,1);
    assert.ok(lines.findIndex(l=>l.includes('wie viele hast du'))>lines.findIndex(l=>l.includes('Der wollte rein')));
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
    for(const other of [R.carrierAt(t),R.landingAt(t)]) assert.ok(distance(R.clinicAt(t),other)>75,'the Martha stays outside');
  }
  near(R.landingAt(R.landingDuration),berth02);
  near(R.landingAt(90),berth02);
});

test('both hulls stop ships and shots, the empty module only after the saddle is clear',()=>{
  const s=R.create(),ship=player(),half=ship.ObbHalf.X;
  enter(s,'Outbound');
  ship.Position=at(R.transport,16,0);
  ship.Velocity=new Vec3(-30,0,-12);
  R.separate(s,half,ship);
  near(ship.Position,at(R.transport,18+half,0));
  assert.ok(R.onDockSide(ship,R.transport));
  near(ship.Velocity,new Vec3(0,0,-12));
  for(const [center] of [R.transportHull,R.clinicHull]) assert.ok(R.solid(center));
  assert.equal(R.solid(at(R.clinic,30,0)),false);
  // Beim Abkoppeln sitzt das Schiff noch auf dem Modul und darf nicht wegspringen.
  const berth=R.berth(half,R.clinic);
  enter(s,'Defend');
  ship.Position=berth;
  R.separate(s,half,ship);
  near(ship.Position,berth);
  R.advance(s,4.1);
  ship.Position=R.modulePort(half,R.clinic);
  R.separate(s,half,ship);
  assert.ok(distance(ship.Position,R.modulePort(half,R.clinic))>1);
  assert.equal(R.homeward(R.clinic),false);
  assert.ok(R.homeward(at(R.clinic,R.clearDistance+1,0)));
});

/** Anteil der Fläche mit einer Farbe, die der Filter annimmt. */
function painted({Vertices:v,Indices:n},wanted){
  let all=0,hit=0;
  for(let i=0;i<n.length;i+=3){
    const [a,b,c]=[0,1,2].map(k=>new Vec3(...v.subarray(n[i+k]*10,n[i+k]*10+3))),u=minus(b,a),w=minus(c,a);
    const area=Math.hypot(u.Y*w.Z-u.Z*w.Y,u.Z*w.X-u.X*w.Z,u.X*w.Y-u.Y*w.X)/2;
    all+=area;
    if(wanted(...v.subarray(n[i]*10+6,n[i]*10+9))) hit+=area;
  }
  return hit/all;
}

test('the two big ships are different vessels, all meshes use metres and finite vertices',()=>{
  for(const [name,make,axis,min,max] of [['transport',transport,2,122,127],['clinic',clinic,2,118,126],['cabin',cabin,2,8.7,8.9],
    ['ventedCabin',ventedCabin,2,8.7,8.9],['collar',collar,0,.98,1.02]]){
    const v=make().Vertices;
    assert.ok(v.length>1000&&v.every(Number.isFinite),name);
    let lo=Infinity,hi=-Infinity;
    for(let i=axis;i<v.length;i+=10){lo=Math.min(lo,v[i]);hi=Math.max(hi,v[i]);}
    assert.ok(hi-lo>min&&hi-lo<max,`${name}: ${hi-lo}`);
  }
  const white=(r,g,b)=>Math.min(r,g,b)>.38 && Math.max(r,g,b)<.6, red=(r,g,b)=>r>.35 && r>4*Math.max(g,b);
  const [prison,hospital]=[transport(),clinic()];
  assert.ok(painted(hospital,white)>.1 && painted(hospital,red)>.03,'white hull with red bands and crosses');
  assert.ok(painted(prison,white)<.03 && painted(prison,red)<.01,'the prison transport stays dark');
});

test('wreckage keeps the docking side and both flight lanes free',()=>{
  const v=debris().Vertices,unit=p=>{const l=Math.hypot(p.X,p.Y,p.Z);return new Vec3(p.X/l,p.Y/l,p.Z/l);};
  const lanes=[unit(minus(kestrel,R.transport)),unit(minus(R.clinic,R.transport))];
  let count=0;
  for(let i=0;i<v.length;i+=10){
    const p=new Vec3(v[i],v[i+1],v[i+2]);
    count++;
    assert.ok(Math.hypot(p.X,p.Y,p.Z)>60);
    for(const d of lanes){
      const along=p.X*d.X+p.Y*d.Y+p.Z*d.Z;
      if(along>0) assert.ok(Math.hypot(p.X-along*d.X,p.Y-along*d.Y,p.Z-along*d.Z)>42,'a lane is blocked');
    }
    if(p.X>5 && Math.abs(p.Y)<55) assert.ok(Math.abs(p.Z)>130,'the lock is blocked');
  }
  assert.ok(count>3000);
});
