export const trees = [
  { name: 'Handel', subject: 'Handel und Gewerbe', color: '#ffbe65', lanes: ['Fracht', 'Netz', 'Markt & Bergung'], trial: 'Handelsbuch', goal: '8 000 CR verbuchtes Handelsergebnis' },
  { name: 'Pilot', subject: 'Flug und Gefecht', color: '#76e5f9', lanes: ['Flug', 'Gefechtsführung', 'Waffen & Schild'], trial: 'Abschussbuch', goal: '40 Abschüsse, davon 5 schwere Ziele' },
  { name: 'Kommandant', subject: 'Wingmen und Flotte', color: '#c2a0ff', lanes: ['Bordabwehr', 'Geleit & Flotte', 'Wingmen'], trial: 'Führungsbuch', goal: '15 Abschüsse durch Turret, Eskorte oder Wingman' },
];
// Keys match the concept prototype and its icon atlas. Previews never enter the save file.
const dec = (n, d = 1) => n.toFixed(d).replace('.', ',');
// Gemeinsame Werte für die Vorschau und den Waffenvergleich.
export const aimedDamage = (damage, rank) => damage * (1 + 0.04 * rank);
export const shieldDelay = (delay, rank) => delay * (1 - 0.1 * rank);
function talent(id, tree, tier, col, name, max, prev, description, value, options = {}) {
  return { id, tree, tier, col, name: name.replaceAll('|', ''), max, prev, description, value, ...options };
}

export const talents = [
  talent('h1', 0, 1, 0, 'Pack|ordnung', 5, [], 'Laderaum +1 t je Stufe.', (s, ship) => `${ship.Hold + s} t Laderaum im ${ship.Name}`),
  talent('h2', 0, 1, 2, 'Markt|gespür', 5, [], '+3 % auf jede positive Verkaufsmarge je Stufe.', s => `+${3 * s} % Verkaufsmarge`),
  talent('h3', 0, 2, 0, 'Fracht|kontor', 3, ['h1'], 'Auftragshonorar +10 % je Stufe.', s => `${Math.round(172 * (1 + 0.1 * s))} CR für 24 t Kestrel → Helios`),
  talent('h4', 0, 2, 1, 'Händler|netz', 3, ['h1', 'h2'], 'Die Routenkarten zeigen Angebot und Nachfrage. Erst für Nachbarhäfen, dann zwei Sprünge weit und schließlich für alle besuchten Häfen.', s => ['keine Marktdaten', 'Marktdaten der Nachbarhäfen', 'Marktdaten bis zwei Sprünge', 'Marktdaten aller besuchten Häfen'][s]),
  talent('h5', 0, 2, 2, 'Bergungs|routine', 3, ['h2'], 'Der Magnet zieht 20 % je Stufe stärker und schneller. Die Reichweite kommt aus der Forschung. Ab Stufe 3 Archivsignale auf 700 statt 350 m.', s => `Magnet zieht mit bis ${90 + 18 * s} m/s${s >= 3 ? ', Archivsignale 700 m' : ''}`),
  talent('h6', 0, 3, 0, 'Sammel|fracht', 1, ['h3'], 'Zwei Frachtaufträge gleichzeitig.', s => s ? '2 Aufträge gleichzeitig' : '1 Auftrag gleichzeitig'),
  talent('h7', 0, 3, 1, 'Groß|abnehmer', 3, ['h4'], 'Ab 8 t derselben Ware sinkt der Einkaufspreis um 2 % je Stufe.', s => `−${2 * s} % Einkaufspreis ab 8 t`),
  talent('h8', 0, 3, 2, 'Wrack|auswertung', 3, ['h5'], 'Schwere Gegner hinterlassen 1 t Nav-Daten. Marge auf Nav-Daten und Plasmakerne +10 % je Stufe.', s => s ? `1 t Nav-Daten je schwerem Gegner, +${10 * s} % Marge` : 'keine Nav-Daten aus Wracks'),
  talent('h9', 0, 4, 0, 'Risiko|zuschlag', 3, ['h6'], 'Ein Auftrag im Eigenflug ohne Geleit zahlt +10 % Honorar je Stufe.', s => `+${10 * s} % Honorar im Eigenflug`),
  talent('h10', 0, 4, 1, 'Werft|konditionen', 3, ['h6', 'h7', 'h8'], 'Rümpfe, Frachtraumausbau, Ausrüstung und Kits kosten 8 % je Stufe weniger.', s => `Lastkahn ${Math.round(380 * (1 - 0.08 * s))} CR statt 380 CR`),
  talent('h11', 0, 4, 2, 'Lager|kenntnis', 3, ['h8'], 'Der Preisabschlag durch steigenden Lagerbestand fällt bei deinen Verkäufen 15 % je Stufe geringer aus.', s => `Preisabschlag −${15 * s} %`),
  talent('h12', 0, 5, 0, 'Groß|spedition', 1, ['h9', 'h10'], 'Die Frachtbörse bietet zusätzlich Sendungen zu 48 t an. Ein weiterer Auftragsplatz.', s => s ? '48-t-Sendungen und ein Auftragsplatz mehr' : 'Sendungen bis 24 t', { master: true }),
  talent('h13', 0, 5, 1, 'Markt|macher', 1, ['h10', 'h11'], 'Deine Verkäufe senken den Preis bis zum Abflug nicht mehr. Waren mit hoher Nachfrage bringen +10 % Marge.', s => s ? 'Preis bleibt stabil, +10 % bei hoher Nachfrage' : 'Verkäufe drücken den Preis', { master: true }),

  talent('p1', 1, 1, 0, 'Steuer|gefühl', 5, [], 'Wendigkeit beim Nicken, Gieren und Rollen +4 % je Stufe.', s => `Wendigkeit +${4 * s} %`),
  talent('p2', 1, 1, 2, 'Schützen|auge', 5, [], 'Schaden der Bordwaffe +4 % je Stufe.', (s, ship) => `${dec(aimedDamage(ship.Laser, s))} Schaden je Schuss im ${ship.Name}`),
  talent('p3', 1, 2, 0, 'Reise|trimm', 3, ['p1'], 'Reisetempo +2 m/s je Stufe.', (s, ship) => `${ship.Cruise + 2 * s} m/s Reisetempo im ${ship.Name}`),
  talent('p4', 1, 2, 1, 'Täusch|körper', 3, ['p1', 'p2'], 'Täuschkörper kommen 1 s je Stufe schneller zurück. Ab Stufe 3 sind vier statt drei vorrätig.', s => `${s >= 3 ? 4 : 3} Täuschkörper, zurück nach ${8 - s} s`),
  talent('p5', 1, 2, 2, 'Schild|takt', 3, ['p2'], 'Der Schild beginnt 10 % je Stufe früher wieder zu laden.', s => `Schild lädt nach ${dec(shieldDelay(3.5, s), 2)} s`),
  talent('p6', 1, 3, 0, 'Brems|drill', 3, ['p3'], 'Retro-Bremse +12 % je Stufe. Seitliches Nachrutschen endet 10 % je Stufe früher.', s => `Retro-Bremse +${12 * s} %, Drift −${10 * s} %`),
  talent('p7', 1, 3, 1, 'Not|reserve', 1, ['p4'], 'Beim Schildbruch zündet 4 s Overdrive, frühestens alle 25 s.', s => s ? '4 s Overdrive beim Schildbruch' : 'kein Overdrive beim Schildbruch'),
  talent('p8', 1, 3, 2, 'Raketen|führung', 3, ['p5'], 'Aufschaltung 15 % je Stufe schneller.', s => `Aufschaltung in ${dec(1 - 0.15 * s, 2)} s`),
  talent('p9', 1, 4, 0, 'Antritt', 3, ['p6'], 'Beschleunigung auf Reisetempo 10 % je Stufe schneller.', s => `Beschleunigung +${10 * s} %`),
  talent('p10', 1, 4, 1, 'Sieges|ladung', 3, ['p6', 'p7', 'p8'], 'Jeder Abschuss lädt 5 Schildpunkte je Stufe zusätzlich.', s => `${16 + 5 * s} Schildpunkte je Abschuss`),
  talent('p11', 1, 4, 2, 'System|treffer', 3, ['p8'], '+10 % Schaden je Stufe am mit Z/Y gewählten System.', s => `+${10 * s} % Systemschaden`),
  talent('p12', 1, 5, 0, 'Ausweich|schub', 1, ['p9', 'p10'], 'Auf Tastendruck ein seitlicher Satz von etwa 20 m in 0,5 s. Laufende Aufschaltungen auf dein Schiff brechen ab. Alle 15 s.', s => s ? 'Ausweichsatz alle 15 s' : 'kein Ausweichsatz', { master: true }),
  talent('p13', 1, 5, 1, 'Letzte Reserve', 1, ['p10', 'p11'], 'Der erste tödliche Treffer je Sektor lässt dich mit 30 % Hülle, vollem Schild und 3 s Overdrive weiterfliegen.', s => s ? 'einmal je Sektor gerettet' : 'keine Rettung', { master: true }),

  talent('k1', 2, 1, 0, 'Feuer|leitung', 5, [], 'Der Auto-Turret feuert 8 % je Stufe schneller.', s => `Turret +${8 * s} % Feuerrate`),
  talent('k2', 2, 1, 2, 'Geleit|verhand|lung', 5, [], 'Geleitgebühr −5 % je Stufe.', s => `Geleit nach Helios ${Math.round(50 * (1 - 0.05 * s))} CR statt 50 CR`),
  talent('k3', 2, 2, 0, 'Ziel|analyse', 3, ['k1'], '8, 16 oder 25 % des Turret-Schadens gehen direkt auf die Hülle.', s => `${[0, 8, 16, 25][s]} % Turret-Schaden direkt auf die Hülle`),
  talent('k4', 2, 2, 1, 'Piraten|funk', 3, ['k1', 'k2'], 'Beim Überfall im freien Raum endet die Sprungsperre 4 s je Stufe früher.', s => `Sprung bereit nach ${20 - 4 * s} s`),
  talent('k5', 2, 2, 2, 'Flügel|mann', 1, ['k2'], 'Ein Rumpf aus deiner Flotte fliegt mit dir. Wie in Morgenlicht gibst du mit 7, 8, 9 und 0 die Befehle Deckung, Angriff, Abfangen und Formation.', s => s ? '1 Wingman' : 'kein Wingman', { requires: 'Wingman im Handelsflug' }),
  talent('k6', 2, 3, 0, 'Stör|impuls', 1, ['k3'], 'Nach dem Störimpuls (V) laden Gegner 8 s keine Schilde, Drohnen feuern 3 s nicht. Alle 45 s.', s => s ? 'Störimpuls mit V' : 'kein Störimpuls'),
  talent('k7', 2, 3, 1, 'Konvoi|führung', 3, ['k4'], 'Die Werft-Eskorte schützt je Stufe einen weiteren Zielhafen gebührenfrei.', s => `Werft-Eskorte für ${1 + s} ${s ? 'Zielhäfen' : 'Zielhafen'}`),
  talent('k8', 2, 3, 2, 'Staffel|drill', 3, ['k5'], 'Schild und Hülle des Wingmans +10 % je Stufe. Nach einem Verlust ist er 30 s je Stufe früher wieder bereit.', s => `Wingman +${10 * s} % Schild und Hülle`, { requires: 'Wingman im Handelsflug' }),
  talent('k9', 2, 4, 0, 'Breit|band|störer', 3, ['k6'], 'Der Störimpuls wirkt 2 s je Stufe länger. Abklingzeit −5 s je Stufe.', s => `Störimpuls ${8 + 2 * s} s, alle ${45 - 5 * s} s`),
  talent('k10', 2, 4, 1, 'Instand|setzung', 3, ['k6', 'k7', 'k8'], 'Reparaturen und Werftbauten kosten 10 % je Stufe weniger Credits.', s => `Reparatur und Werftbau −${10 * s} %`),
  talent('k11', 2, 4, 2, 'Zweiter Flügel|mann', 1, ['k8'], 'Ein zweiter Rumpf fliegt mit. Befehle gehen an beide oder an einen.', s => s ? '2 Wingmen' : '1 Wingman', { requires: 'Wingman im Handelsflug' }),
  talent('k12', 2, 5, 0, 'Reederei', 1, ['k9', 'k10'], 'Bis zu zwei geparkte Frachtrümpfe fahren selbst eine gewählte Route. Ihr Ergebnis wird beim nächsten Andocken verbucht.', s => s ? '2 Rümpfe fahren selbst' : 'geparkte Rümpfe stehen still', { master: true, requires: 'Flottenaufträge' }),
  talent('k13', 2, 5, 1, 'Staffel|führer', 1, ['k11'], 'Mit dem Befehl „Zange“ greifen beide Wingmen dein Ziel von zwei Seiten an. Wingmen fliegen mit der Hälfte deiner Stufen in Steuergefühl und Schützenauge.', s => s ? 'Befehl Zange, Wingmen mit halben Pilot-Stufen' : 'keine Rottenbefehle', { master: true, requires: 'Wingman im Handelsflug' }),
];
