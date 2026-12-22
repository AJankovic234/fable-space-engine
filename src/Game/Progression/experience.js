// ---- Regeln: hier wird balanciert -------------------------------------------------------
export const regeln = {
  // EP je Einsatzminute (EM) für Inhalte der Stufe s. Wächst um 7 % je Stufe.
  stufenwert: s => 10 * 1.07 ** (s - 1),
  // Spielminuten von Rang r nach r + 1, wenn der Inhalt zum Rang passt.
  minutenJeRang: r => 6 + 2 * (r - 1),
  // EP einer Tätigkeit liegen zwischen 20 % und 125 % des eigenen Stufenwerts.
  klemme: [0.2, 1.25],
  // Stufenband eines Sektors aus seiner Gefahrenstufe: 1–9, 8–18, 17–27, 26–36 (Gefahr 5: 35–45).
  // Innerhalb des Bandes zahlen seine Inhalte EP passend zum eigenen Rang.
  band: gefahr => [Math.max(1, 9 * gefahr - 10), 9 * gefahr],
  // Höchstrang = oberes Ende des höchsten Bandes + 4.
  hoechstrangAbstand: 4,
  // Einmalige Inhalte nimmt ein Pilot schon so viele Ränge vor dem Band mit.
  zugang: 2,
};

// ---- Katalog: wiederholbare Tätigkeiten (Minuten geschätzt, EM vergeben) ---------------
// Faustregel: EM = typische Minuten. Sichere Tätigkeiten etwas darunter, riskante darüber.
export const wiederholbar = {
  handelsfahrt: { min: 5, em: 4.5, status: 'Platzhalter', was: 'Kauf, Sprung, Verkauf mit Gewinn (Referenzmarge offen)' },
  auftrag8:     { min: 4, em: 4,   status: 'vorhanden',   was: 'Frachtauftrag 8 t' },
  auftrag24:    { min: 6, em: 6,   status: 'vorhanden',   was: 'Frachtauftrag 24 t' },
  bergung:      { min: 3, em: 2.5, status: 'vorhanden',   was: 'Erz und Wrackgut bergen' },
  welle:        { min: 3, em: 3.3, status: 'vorhanden',   was: 'Piratenwelle auf ungeschützter Route' },
  notruf:       { min: 4, em: 4,   status: 'vorhanden',   was: 'Sektor-Einsatz Notruf' },
  kopfgeld:     { min: 7, em: 8.5, status: 'vorhanden',   was: 'Sektor-Einsatz Kopfgeld' },
  treibgut:     { min: 3, em: 2.5, status: 'vorhanden',   was: 'Sektor-Einsatz Treibgut' },
  rettung:      { min: 5, em: 5,   status: 'vorhanden',   was: 'Sektor-Einsatz Rettungskapsel' },
};

// ---- Katalog: einmalige Inhalte je Sektor ----------------------------------------------
export const einmal = {
  erstbesuch: { min: 3,  em: 10 },
  fundort:    { min: 2,  em: 2 },
  relikt:     { min: 4,  em: 8, tp: 1 },
  questKlein: { min: 6,  em: 8 },
  questMittel:{ min: 12, em: 15 },
  questGross: { min: 20, em: 25 },
  story:      { min: 25, em: 30 },
};

export const bedarf = r => regeln.minutenJeRang(r) * regeln.stufenwert(r);
// EP = EM × Stufenwert des Rangs, auf das Band des Inhalts begrenzt, dann geklemmt.
export const ep = (em, [unten, oben], rang) => {
  const eigen = regeln.stufenwert(rang);
  const wert = regeln.stufenwert(Math.min(Math.max(rang, unten), oben));
  return em * Math.min(Math.max(wert, regeln.klemme[0] * eigen), regeln.klemme[1] * eigen);
};
