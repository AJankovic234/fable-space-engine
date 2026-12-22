// Nach dem Fable-Build ausführen. Ein F7-Auftrag, der auch vermessen wird,
// zählt nur einmal. Die Flugreichweite entscheidet bei gleicher Anzahl.
import {Universe_sectors as sectors, Universe_reach as reach} from '../build/Universe/Shared/Universe.js';
import {Discovery_forSector as surveys, Discovery_forIndex as indexed} from '../build/Game/Exploration/Discovery.js';
import {bySector} from '../build/Game/Exploration/SectorPoi.js';

const rows = sectors.map((sector,i)=>{
  const jobs = bySector[i];
  const overlap = jobs.filter(job=>indexed(job.Id)).length;
  const places = surveys(i).length;
  return {
    System: sector.Name, Hafenaufträge: jobs.length, Vermessungen: places,
    Überschneidungen: overlap, Ziele: places+jobs.length-overlap, Radius_m: reach(i)
  };
}).sort((a,b)=>a.Ziele-b.Ziele || b.Radius_m-a.Radius_m);

const total=rows.reduce((sum,row)=>sum+row.Ziele,0);
console.table(rows.map(row=>({...row, Anteil:(row.Ziele*100/total).toFixed(1)+' %'})));
console.log('Nächster Ausbau · '+rows[0].System);
