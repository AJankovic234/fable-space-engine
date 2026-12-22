// dotnet fable src -o build && node tools/render-fighter-study.mjs [--heavy | --freighters | --corvettes]
// Das Modellarchiv ist in die Vorschau eingebettet. Sie läuft auch über file://.
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { gzipSync } from 'node:zlib';
import { studies, comparison } from '../build/Ships/Studies/FighterStudies.js';
import { studies as heavyStudies } from '../build/Ships/Studies/HeavyFighterStudies.js';
import { studies as freighters } from '../build/Ships/Studies/FreighterStudies.js';
import { studies as corvettes } from '../build/Ships/Studies/CorvetteStudies.js';

const xyz = p => [p.X, p.Y, p.Z];

// Weiche Kontaktschatten für den neutralen Hangar. Pro Richtung wird die
// vorderste Fläche auf ein kleines Tiefenraster projiziert. Nur die Kopie
// für die Vorschau erhält die daraus gemittelte Verschattung.
function shade(vertices) {
  const steps=48, count=vertices.length/10;
  let span=8;
  for(let i=0;i<vertices.length;i+=10)
    span=Math.max(span,2.05*Math.hypot(vertices[i],vertices[i+1],vertices[i+2]));
  // Auf den langen Korvetten würden mehrere schmale Fugen in dieselbe
  // Rasterzelle fallen. Die Schattenbreite folgt der Zellgröße.
  const size=span>60?1024:384;
  const depths=new Float32Array(size*size), occlusion=new Float32Array(count);
  const u=new Float32Array(count), v=new Float32Array(count), z=new Float32Array(count);
  for(let i=0;i<steps;i++){
    const theta=i*2.39996323, a=Math.cos(theta), b=Math.sin(theta);
    const h=(i+.5)*2/steps-1, r=Math.sqrt(1-h*h);
    depths.fill(-Infinity);
    for(let n=0;n<count;n++){
      const j=n*10, x=vertices[j], y=vertices[j+1], d=vertices[j+2];
      u[n]=(0.5+(b*x-a*d)/span)*size;
      v[n]=(0.5+(r*y-h*(a*x+b*d))/span)*size;
      z[n]=r*(a*x+b*d)+h*y;
    }
    for(let n=0;n<count;n+=3){
      const x=u[n],y=v[n], ax=u[n+1]-x,ay=v[n+1]-y,bx=u[n+2]-x,by=v[n+2]-y;
      const det=ax*by-ay*bx;
      if(Math.abs(det)<.001)continue;
      const x1=Math.ceil(x+Math.min(0,ax,bx)),x2=x+Math.max(0,ax,bx);
      const y1=Math.ceil(y+Math.min(0,ay,by)),y2=y+Math.max(0,ay,by);
      for(let py=y1;py<=y2;py++)for(let px=x1;px<=x2;px++){
        const s=((px-x)*by-(py-y)*bx)/det,t=((py-y)*ax-(px-x)*ay)/det;
        if(s<0||t<0||s+t>1)continue;
        const k=py*size+px;
        depths[k]=Math.max(depths[k],z[n]*(1-s-t)+z[n+1]*s+z[n+2]*t);
      }
    }
    for(let n=0;n<count;n++){
      const j=n*10, cos=r*(a*vertices[j+3]+b*vertices[j+5])+h*vertices[j+4];
      if(cos<=0)continue;
      const gap=depths[Math.round(v[n])*size+Math.round(u[n])]-z[n];
      if(gap*cos>.768*span/size)occlusion[n]+=cos*4/steps;
    }
  }
  for(let n=0;n<count;n++){
    const j=n*10;
    if(vertices[j+9]>0)continue;
    const value=1-Math.round(Math.min(.67,occlusion[n]*.81)*32)/32;
    for(let k=6;k<=8;k++)vertices[j+k]*=value;
  }
}
function pack({Code, Name, Role, Detail, Mesh, Jets, Light}) {
  const {Vertices, Indices} = Mesh();
  if (Indices.length * 10 !== Vertices.length || Indices.some((n, i) => n !== i))
    throw new Error('Das Vorschauformat erwartet fortlaufende Dreiecke.');
  const preview=Vertices.slice();
  shade(preview);
  const bytes = Buffer.from(preview.buffer, preview.byteOffset, preview.byteLength);
  return {code:Code, name:Name, role:Role, detail:Detail,
    jets:Jets.map(([p,r]) => [...xyz(p),r]), tint:xyz(Light),
    mesh:gzipSync(bytes, {level:9}).toString('base64')};
}
const heavy = process.argv.includes('--heavy');
const cargo = process.argv.includes('--freighters');
const military = process.argv.includes('--corvettes');
// Der Drehpunkt bleibt bei einer Nahaufnahme am Bauteil. Die Breite ist
// in Modellkoordinaten angegeben, die Blickwinkel in Bogenmaß.
const closeups = {
  'CRV-01': {label:'Bugpanzer und Kennung',target:[-2.7,1.6,-20.3],width:27,yaw:-1.11,pitch:.32},
  'CRV-04': {label:'Radar und VLS-Zellen',target:[-5.8,9.7,1.8],width:44,yaw:-.89,pitch:.49},
  'CRV-08': {label:'Railgun und Kühleinlass',target:[-11.4,.4,-12.7],width:36,yaw:-1.03,pitch:.44},
  'CRV-X1': {label:'Schildprojektoren',target:[-14.9,1.6,2.6],width:32,yaw:-.96,pitch:.38},
  'SC-01': {label:'Kreuzrahmen',target:[-.61,.31,-.23],width:4.19,yaw:-.89,pitch:.6},
  'TR-05': {label:'Funkantenne',target:[-.36,.69,1.21],width:3.64,yaw:-1.15,pitch:.4},
  'FC-12': {label:'Kurierkanzel',target:[-.28,.19,-1.69],width:3.58,yaw:-.87,pitch:.62},
  'FR-18': {label:'Containeraufhängung',target:[-.46,.14,-.94],width:4.61,yaw:-1.14,pitch:.51},
  'CM-03': {label:'Drucksektionen',target:[-.64,.59,.22],width:4.61,yaw:-1.05,pitch:.46},
  'MC-08': {label:'Hochbrücke',target:[-.44,1.17,2.81],width:5.49,yaw:-.75,pitch:.42},
  'CM-14': {label:'Doppeldüsen',target:[-2.52,.1,2.13],width:5.78,yaw:-2.16,pitch:.27},
  'MX-02': {label:'Panoramabrücke',target:[-.36,.99,1.51],width:4.69,yaw:-.91,pitch:.37},
  'SC-21': {label:'Wärmetauscher', target:[-1.34,.24,-.72], width:3.37, yaw:-.94, pitch:.63},
  'SF-32': {label:'Zusatzpanzerung', target:[-.73,.17,-1.62], width:3.31, yaw:-.85, pitch:.51},
  'H-14':  {label:'Werferbank', target:[-1.78,.09,-.91], width:2.92, yaw:-.46, pitch:.42},
  'HF-40': {label:'Wechselmagazin', target:[-2.04,-.01,-.02], width:2.68, yaw:-.81, pitch:.31},
  'HB-06': {label:'Bombenschacht und Heckturm', target:[0,-.78,.16], width:4.05, yaw:-2.29, pitch:-.92},
  'HR-08': {label:'Sensorfelder', target:[-.73,.13,-2.18], width:2.78, yaw:-.54, pitch:.77},
  'HK-12': {label:'Plasmabeschleuniger', target:[-.74,.22,-1.78], width:2.62, yaw:-.98, pitch:.62},
  'HX-01': {label:'Schildprojektor', target:[0,.51,.18], width:2.97, yaw:-.62, pitch:.84}
};
const fleet = military ? corvettes.map(({Model,Credits,LengthMeters,Armor,Armament}) => ({
  ...pack(Model), credits:Credits, metres:LengthMeters, armor:Armor, armament:Armament, closeup:closeups[Model.Code]
})) : cargo ? freighters.map(({Model,Credits,ClassName,Capacity,Range,Dock}) => ({
  ...pack(Model), credits:Credits, size:ClassName, capacity:Capacity, range:Range,
  dock:Dock && {position:xyz(Dock.Position),release:xyz(Dock.Release)}, closeup:closeups[Model.Code]
})) : heavy ? heavyStudies.map(({Model, Credits, Speed, Armor, Stealth, Turrets}) => ({
  ...pack(Model), credits:Credits, speed:Speed, armor:Armor, stealth:Stealth, turrets:Turrets.length,
  closeup:closeups[Model.Code]
})) : studies.map(pack);
// Die Gnat liegt nur einmal im Archiv. Maßstabsvergleich und Kupplungen nutzen dasselbe Modell.
const reference = cargo ? freighters.find(s=>s.Dock).Dock.Craft : comparison;
const archive = {fleet, reference:pack(reference), light:heavy&&!cargo ? studies.map(pack) : []};
const out = new URL('../artifacts/werft/', import.meta.url);
mkdirSync(out, {recursive:true});
const template = readFileSync(new URL('fighter-study.html', import.meta.url), 'utf8');
const page = template.replaceAll('__TITLE__', military ? 'Korvetten' : cargo ? 'Frachter' : heavy ? 'Schwere Jäger' : 'Leichte Jäger')
  .replace('__FLEET__', JSON.stringify(archive));
writeFileSync(new URL(military ? 'korvetten.html' : cargo ? 'frachter.html' : heavy ? 'schwerjaeger.html' : 'leichtjaeger.html', out), page);
