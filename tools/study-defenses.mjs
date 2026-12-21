// Planungswerte vor Boni. Erst Familie und Code zusammen kennzeichnen eine Studie.
// rate = Schildpunkte pro Sekunde. Kuriere und Tarnschiffe erholen sich schnell,
// große Schildspeicher brauchen trotz stärkerer Generatoren länger bis zur Vollladung.
export const studyDefenses = [
  // Freiliegende Kanzeln bieten wenig Schutz. Der Nahkampfjäger verträgt mehr direkte Treffer.
  { family: 'light', code: 'SC-01', hull: 60, shield: 80, rate: 16 },
  { family: 'light', code: 'S-12', hull: 70, shield: 90, rate: 14 },
  { family: 'light', code: 'F-18', hull: 100, shield: 100, rate: 15 },
  { family: 'light', code: 'F-24', hull: 75, shield: 105, rate: 18 },
  { family: 'light', code: 'SF-05', hull: 125, shield: 95, rate: 12 },
  { family: 'light', code: 'SR-07', hull: 75, shield: 95, rate: 17 },
  { family: 'light', code: 'K-09', hull: 90, shield: 115, rate: 13 },
  { family: 'light', code: 'X-02', hull: 95, shield: 145, rate: 21 },

  // Der Bomber trägt die stärkste Panzerung. Beim Prototyp übernehmen drei Schildringe den Hauptschutz.
  { family: 'heavy', code: 'SC-21', hull: 180, shield: 85, rate: 12 },
  { family: 'heavy', code: 'SF-32', hull: 205, shield: 95, rate: 13 },
  { family: 'heavy', code: 'H-14', hull: 225, shield: 115, rate: 14 },
  { family: 'heavy', code: 'HF-40', hull: 190, shield: 135, rate: 17 },
  { family: 'heavy', code: 'HB-06', hull: 275, shield: 125, rate: 12 },
  { family: 'heavy', code: 'HR-08', hull: 175, shield: 120, rate: 18 },
  { family: 'heavy', code: 'HK-12', hull: 175, shield: 190, rate: 19 },
  { family: 'heavy', code: 'HX-01', hull: 150, shield: 255, rate: 24 },

  // Werte für das ganze Schiff samt Kapsel. Die Drucksektionen geben mehr Hülle als der Gitterrahmen.
  { family: 'freighter', code: 'SC-01', hull: 90, shield: 80, rate: 12 },
  { family: 'freighter', code: 'TR-05', hull: 140, shield: 60, rate: 12 },
  { family: 'freighter', code: 'FC-12', hull: 115, shield: 100, rate: 19 },
  { family: 'freighter', code: 'FR-18', hull: 145, shield: 90, rate: 15 },
  { family: 'freighter', code: 'CM-03', hull: 215, shield: 95, rate: 14 },
  { family: 'freighter', code: 'MC-08', hull: 200, shield: 125, rate: 16 },
  { family: 'freighter', code: 'CM-14', hull: 285, shield: 120, rate: 12 },
  { family: 'freighter', code: 'MX-02', hull: 240, shield: 165, rate: 20 },

  // Die Tarnkorvette bleibt im offenen Gefecht verwundbar. Die Elite-Schilde schützen besonders gut gegen Chen.
  { family: 'corvette', code: 'CRV-01', hull: 335, shield: 205, rate: 20 },
  { family: 'corvette', code: 'CRV-04', hull: 405, shield: 225, rate: 22 },
  { family: 'corvette', code: 'CRV-08', hull: 270, shield: 210, rate: 24 },
  { family: 'corvette', code: 'CRV-X1', hull: 310, shield: 430, rate: 30 },
]
