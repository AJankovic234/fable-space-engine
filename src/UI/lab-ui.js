import { Playback, accuracy, maxTicks, missiles, reasons, seconds, styles, summarize, timeoutReason } from './lab-run.js';
import { ShipCatalog_hulls as catalogue } from '../../build/Ships/ShipCatalog.js';

const $ = id => document.getElementById('lab-' + id);
const profiles = { ...catalogue, [-1]: { Name:'Wraith', Art:'wraith' } };
const hulls = Object.fromEntries(Object.entries(profiles).map(([id, profile]) => [id, profile.Name]));
const weapons = {0:'Bordkanone',2:'Impulsfokus',4:'Schnellfeuer-Repetierer',5:'Plasmakanone',
  6:'Schrot-Streulaser',10:'Kryo-Disruptor',11:'Phasen-Railgun',12:'Chen-Chen Gun',20:'Strahlkanone'};
// Ohne Kit tragen die Alien-Schiffe (Katalogplätze 6 bis 9) ihre gewachsenen Waffen.
const grown = {6:'Partikelwerfer',7:'Sichelwerfer',8:'Schlund',9:'Sehnenstachel'};
const gun = (hull, kit) => Number(kit) === 0 && grown[hull] || weapons[kit];
const pilots = ['Rekrut','Pilot','Ass'];
const causes = ['Läuft','Sieg Blau','Sieg Rot','Unentschieden'];
const metric = n => n.toFixed(1).replace('.',',');
const rate = stats => stats.Shots ? metric(accuracy(stats)) + ' %' : '–';
const time = ticks => seconds(ticks).toFixed(2).replace('.',',') + ' s';
const describe = side => side.Count + ' × ' + hulls[side.Hull] + ' · ' + styles[side.Style];
const extras = side => (side.Missile ? ' · ' + missiles[side.Missile] : '') + (side.Flares ? ' · Täuschkörper' : '');
const detail = side => pilots[side.Skill] + ' · ' + gun(side.Hull, side.Kit) + extras(side);
// Raketenzeile nur, wenn eine Staffel Raketen oder Täuschkörper trägt.
const ordnance = (side, a) => [side.Missile ? 'Raketen ' + a.MissileHits + '/' + a.Missiles + ' · ' + metric(a.MissileDamage) + ' Schaden' : '',
  side.Flares ? 'Täuschkörper ' + a.Flares + ' · ' + a.Diverted + ' abgelenkt' : '',
  a.Intercepts ? 'Chen-Chen ' + a.Intercepts + ' abgefangen' : ''].filter(Boolean).join(' · ');
const effects = a => 'Schildbrüche ' + a.ShieldBreaks + ' · Systemausfälle ' + a.Disabled;
const root = document.getElementById('lab');
const controls = { Mode:0, Yaw:0, Pitch:0, Zoom:1, Forward:0, Side:0, Lift:0, Running:false, Wheel:0,
  FreeYaw:1.24, FreePitch:0.26 };
const held = new Set();
let worker, batch, playback, loadView, closeLab, fromSeries, pendingSteps, drag;

function select(side, name, label, options, value, wide=false) {
  const box=document.createElement('div'), tag=document.createElement('label'), el=document.createElement('select');
  if (wide) box.className='lab-wide';
  tag.htmlFor=el.id='lab-'+side+'-'+name;
  tag.textContent=label;
  for(const [key,text] of Object.entries(options)) el.add(new Option(text,key));
  el.value=String(value);
  box.append(tag,el);
  $(side).append(box);
  return el;
}

function makeSide(side) {
  const img = document.createElement('img');
  img.className='lab-photo';
  img.alt='';
  $(side).append(img);
  const hull=select(side,'hull','Schiff',hulls,2);
  select(side,'ships','Anzahl',{1:'1 Schiff',2:'2 Schiffe'},1);
  const kit=select(side,'kit','Bordwaffe',weapons,0,true);
  const update=()=>{
    img.src='/assets/ships/'+profiles[hull.value].Art+'.webp';
    kit.options[0].text=gun(hull.value,0);
  };
  hull.onchange=update;
  update();
  select(side,'skill','Flugkönnen',pilots,1);
  select(side,'style','Kampfstil',styles,0);
  select(side,'missile','Rakete',missiles,0);
  select(side,'flares','Täuschkörper',{0:'Aus',1:'An'},0);
}

function readSide(side) {
  const field = key => Number($(side+'-'+key).value);
  return { Hull:field('hull'), Kit:field('kit'), Skill:field('skill'), Count:field('ships'), Style:field('style'),
    Missile:field('missile'), Flares:field('flares')===1 };
}

function page(name) {
  for (const id of ['setup','view','series']) $(id).hidden=id!==name;
  held.clear();
  drag=null;
  pendingSteps=0;
  if (name!=='view') {
    playback=null;
    loadView(undefined);
  }
  root.scrollTop=0;
}

function setup() {
  stopWorker();
  batch=null;
  root.hidden=false;
  page('setup');
  $('blue-hull').focus({preventScroll:true});
}

function leave() {
  stopWorker();
  batch=playback=null;
  held.clear();
  root.hidden=true;
  closeLab();
  document.getElementById('menu-lab').focus();
}

function changeCamera() {
  controls.Mode=Number($('camera').value);
  controls.Zoom=1;
  controls.Yaw=controls.Mode===3 ? controls.FreeYaw : controls.Mode===0 ? 1.24 : 0;
  controls.Pitch=controls.Mode===3 ? controls.FreePitch : controls.Mode===0 ? 0.26 : 0.21;
  controls.Wheel=0;
  $('tips').textContent=controls.Mode===3 ?
    'WASD fliegen · Q/E Höhe · Ziehen zum Drehen · Mausrad vor/zurück' :
    'Ziehen zum Drehen · Mausrad zum Zoomen · P Pause · Punkt für einen Schritt (1/120 s)';
}

function watch(config,series=false) {
  page('view');
  fromSeries=series;
  playback=new Playback(config);
  $('back').textContent=series?'Zur Serie':'Zur Auswahl';
  $('timeline').max=String(maxTicks);
  $('run').textContent='Startwert '+config.Seed;
  $('camera').value='0';
  changeCamera();
  loadView(playback.state);
  updateBoard();
  document.activeElement?.blur();
}

function back() {
  if (fromSeries) page('series');
  else setup();
}

function updateBoard() {
  const s=playback.state;
  const show=(name,side,stats,ships)=>{
    const el=$(name+'-live');
    const hull=ships.reduce((sum,p)=>sum+Math.max(0,p.Ship.Hull),0);
    const shield=ships.reduce((sum,p)=>sum+(p.Ship.Alive?p.Ship.Shield:0),0);
    el.children[0].textContent=(name==='blue'?'Blau':'Rot')+' · '+describe(side);
    el.children[1].textContent=detail(side)+' · Schild '+Math.round(shield)+' · Hülle '+Math.round(hull);
    el.children[2].textContent=stats.Hits+'/'+stats.Shots+' Treffer · '+rate(stats)+' · '+metric(stats.Damage)+' Schaden';
    el.children[3].textContent=[ordnance(side,stats),effects(stats)].filter(Boolean).join(' · ');
  };
  show('blue',s.Config.Blue,s.BlueStats,s.Blue);
  show('red',s.Config.Red,s.RedStats,s.Red);
  $('time').textContent=time(s.Tick);
  const reason=timeoutReason(s);
  $('phase').title=reasons[reason];
  $('phase').textContent= reason ? 'Zeitlimit · Remis' :
    s.Outcome ? causes[s.Outcome] : playback.paused ? 'Pausiert' : 'Im Gefecht';
  $('play').textContent=s.Outcome?'Neustart':playback.paused?'Weiter':'Pause';
  $('step').disabled=!!s.Outcome;
  if (s.Outcome) $('timeline').max=String(s.Tick);
  $('timeline').value=String(s.Tick);
  $('tick').textContent='Schritt '+s.Tick;
}

function toggle() {
  if (playback.state.Outcome) watch(playback.state.Config,fromSeries);
  else {
    playback.paused=!playback.paused;
    updateBoard();
  }
}

export function frameLab(elapsed, onStep) {
  const start=playback.state.Tick;
  if (pendingSteps) {
    for(let i=0; i<pendingSteps; i++) playback.single(onStep);
    pendingSteps=0;
  } else playback.advance(elapsed,Number($('speed').value),onStep);
  if(start!==playback.state.Tick) updateBoard();
  controls.Running=!playback.paused;
  const key=k=>held.has('Key'+k)?1:0;
  controls.Forward=key('W')-key('S');
  controls.Side=key('D')-key('A');
  controls.Lift=key('E')-key('Q');
  return controls;
}

function stopWorker() {
  if (!worker) return;
  worker.onmessage=worker.onerror=null;
  worker.terminate();
  worker=null;
}

function finishSeries(title) {
  stopWorker();
  $('series-title').textContent=title;
  $('stop').hidden=true;
  $('export').disabled=!batch.rows.length;
  for(const btn of $('rows').querySelectorAll('button')) btn.disabled=false;
}

function updateSeries(row) {
  const { config, rows, count }=batch;
  if(row) {
    rows.push(row);
    const tr=$('rows').insertRow();
    for(const text of [row.seed,row.reason?'Zeitlimit':causes[row.outcome],time(row.ticks),row.blue.Hits+'/'+row.blue.Shots,row.red.Hits+'/'+row.red.Shots])
      tr.insertCell().textContent=text;
    tr.cells[1].title=reasons[row.reason];
    if(row.outcome!==3) tr.cells[1].className=row.outcome===1?'lab-blue':'lab-red';
    const button=document.createElement('button');
    button.textContent='Ansehen';
    button.disabled=!!worker;
    button.onclick=()=>watch({...config,Seed:row.seed},true);
    tr.insertCell().append(button);
  }
  const total=summarize(rows);
  $('progress').firstElementChild.value=rows.length*100/count;
  $('progress').lastElementChild.textContent=rows.length+' / '+count;
  $('total').replaceChildren();
  for(const name of ['blue','red']) {
    const side=name==='blue'?config.Blue:config.Red;
    const a=total[name], n=rows.length||1;
    const card=document.createElement('article');
    card.className='lab-'+name;
    const title=document.createElement('strong');
    title.textContent=(name==='blue'?'Blau':'Rot')+' · '+a.wins+' Siege · '+metric(100*a.wins/n)+' %';
    card.append(title);
    for(const line of [describe(side)+' · '+detail(side),a.Hits+'/'+a.Shots+' Treffer · '+rate(a),
      'Ø '+metric(a.Damage/n)+' Waffenschaden pro Gefecht',ordnance(side,a),effects(a)].filter(Boolean)){
      const span=document.createElement('span');
      span.textContent=line;
      card.append(span);
    }
    $('total').append(card);
  }
  const expired=reasons.map((_,i)=>rows.filter(r=>r.reason===i).length);
  const detailTimeouts=expired.map((k,i)=>i&&k?k+' × '+reasons[i]:'').filter(Boolean).join(', ');
  $('status').textContent=total.draws+' unentschieden · '+total.expired+' Zeitlimits'+(detailTimeouts?' ('+detailTimeouts+')':'')+
    ' · Ø '+metric(total.mean)+' s je Gefecht';
  if(rows.length===count) finishSeries('Serienauswertung');
}

function series(config,count) {
  page('series');
  batch={ config,count,rows:[] };
  $('series-title').textContent='Serie läuft';
  $('stop').hidden=false;
  $('export').disabled=true;
  $('rows').replaceChildren();
  updateSeries();
  try {
    worker=new Worker(new URL('./lab-worker.js',import.meta.url),{type:'module'});
    worker.onmessage=event=>updateSeries(event.data);
    worker.onerror=()=>finishSeries('Serie unterbrochen');
    worker.postMessage({config,count});
  } catch {
    finishSeries('Serie konnte nicht starten');
  }
}

function csv() {
  const {config,rows}=batch;
  const fields=['Schiff','Anzahl','Waffe','Können','Kampfstil','Rakete','Täuschkörper','Schüsse','Treffer','Schaden',
    'Raketen','Raketentreffer','Raketenschaden','Täuschkörper ausgeworfen','Raketen abgelenkt','Schildbrüche','Systemausfälle','Nahabwehr Abschüsse'];
  const header=['Startwert','Umgebung','Ausgang','Zeitlimit-Grund','Schritte','Sekunden',...['Blau','Rot'].flatMap(s=>fields.map(k=>s+' '+k))];
  const num=x=>String(x).replace('.',',');
  const part=(s,a)=>[hulls[s.Hull],s.Count,gun(s.Hull,s.Kit),pilots[s.Skill],styles[s.Style],missiles[s.Missile||0],s.Flares?'An':'Aus',
    a.Shots,a.Hits,num(a.Damage),a.Missiles,a.MissileHits,num(a.MissileDamage),a.Flares,a.Diverted,a.ShieldBreaks,a.Disabled,a.Intercepts];
  const data=rows.map(r=>[r.seed,config.Belt?'Asteroidenfeld':'Freier Raum',causes[r.outcome],reasons[r.reason],r.ticks,
    seconds(r.ticks).toFixed(4).replace('.',','),...part(config.Blue,r.blue),...part(config.Red,r.red)]);
  const file=new Blob(['\ufeff'+[header,...data].map(line=>line.join(';')).join('\r\n')],{type:'text/csv;charset=utf-8'});
  const link=document.createElement('a');
  link.href=URL.createObjectURL(file);
  link.download='Gefechtslabor-'+config.Seed+'.csv';
  link.click();
  setTimeout(()=>URL.revokeObjectURL(link.href),1000);
}

export function mountLab(load,exit) {
  loadView=load;
  closeLab=exit;
  for(const name of ['blue','red']){
    makeSide(name);
    $(name+'-live').append(document.createElement('strong'),document.createElement('span'),document.createElement('span'),
      document.createElement('span'));
  }
  document.getElementById('menu-lab').onclick=setup;
  root.querySelector('.lab-exit').onclick=leave;
  $('roll').onclick=()=>{$('seed').value=String(Math.floor(Math.random()*10000000));};
  $('swap').onclick=()=>{
    for(const key of ['hull','kit','skill','ships','style','missile','flares']){
      const a=$('blue-'+key), b=$('red-'+key);
      [a.value,b.value]=[b.value,a.value];
    }
    $('blue-hull').onchange();
    $('red-hull').onchange();
  };
  $('count').onchange=()=>{
    const single=$('count').value==='1';
    $('start').textContent=single?'Gefecht starten':'Serie berechnen';
    $('hint').textContent=single?'Gleiche Auswahl und gleicher Startwert ergeben denselben Flug. Nach 90 Sekunden endet das Gefecht unentschieden. Ein Täuschkörper lenkt alle Raketen ab, die gerade auf das Schiff zufliegen.':
      'Je zwei Gefechte tauschen die Ausgangslagen. Jede Runde lässt sich anschließend einzeln ansehen.';
  };
  $('count').onchange();
  $('setup').onsubmit=event=>{
    event.preventDefault();
    const c={Blue:readSide('blue'),Red:readSide('red'),Seed:Number($('seed').value),Belt:$('belt').value==='1'};
    const count=Number($('count').value);
    if(count===1) watch(c);
    else series(c,count);
  };
  $('config').onclick=setup;
  $('stop').onclick=()=>finishSeries('Serie abgebrochen');
  $('export').onclick=csv;
  $('play').onclick=toggle;
  $('step').onclick=()=>{pendingSteps++;};
  $('camera').onchange=changeCamera;
  $('back').onclick=back;
  $('replay').onclick=()=>watch(playback.state.Config,fromSeries);
  $('timeline').oninput=()=>{
    pendingSteps=0;
    playback.seek(Number($('timeline').value));
    loadView(playback.state);
    updateBoard();
  };
  const space=$('space');
  space.onpointerdown=e=>{
    space.setPointerCapture(e.pointerId);
    drag=[e.clientX,e.clientY];
    document.activeElement?.blur();
  };
  space.onpointermove=e=>{
    if(!drag) return;
    controls.Yaw-=(e.clientX-drag[0])*0.007;
    controls.Pitch=Math.max(-1.48,Math.min(1.48,controls.Pitch+(e.clientY-drag[1])*0.007));
    drag=[e.clientX,e.clientY];
  };
  space.onlostpointercapture=()=>{drag=null;};
  space.onwheel=e=>{
    e.preventDefault();
    if(controls.Mode===3) controls.Wheel-=Math.sign(e.deltaY)*12;
    else controls.Zoom=Math.min(5,Math.max(0.12,controls.Zoom*Math.exp(Math.sign(e.deltaY)*0.14)));
  };
  window.addEventListener('keydown',e=>{
    if(root.hidden || e.ctrlKey || e.metaKey || e.altKey) return;
    if(e.code==='Escape'){
      if(playback) back();
      else if(!$('series').hidden) setup();
      else leave();
      e.preventDefault();
    } else if(playback) {
      if(e.code==='KeyP' || e.code==='Period'){
        e.preventDefault();
        if(!e.repeat) {
          if(e.code==='KeyP') toggle();
          else pendingSteps++;
        }
      } else held.add(e.code);
    }
  });
  window.addEventListener('keyup',e=>held.delete(e.code));
  window.addEventListener('blur',()=>{
    held.clear();
    if(playback && !playback.state.Outcome) {
      playback.paused=true;
      updateBoard();
    }
  });
}
