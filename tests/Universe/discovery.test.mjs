// Lebenszyklus der Orte (Discovery): unbekannt → bemerkt → benannt → untersucht.
// Gütsel ist das Referenzsystem (WELT_REGELN.md, Abschnitt 4 und 7).
import test from 'node:test';
import assert from 'node:assert/strict';
import { Vec3 } from '../../build/Engine/Math/Math3D.js';
import { Universe_sectors as sectors } from '../../build/Universe/Shared/Universe.js';
import { DriftStream_orbit as orbit, DriftStream_point as orbitPoint } from '../../build/Universe/Shared/SectorFields.js';
import {
  Discovery_places as places, Discovery_forSector as forSector, Discovery_extent as extent, Discovery_stage as stage,
  Discovery_update as update, Discovery_saved as saved, Discovery_restore as restore, Discovery_valid as valid,
  Discovery_progress as progress, Discovery_peilProgress as peilProgress, Discovery_PeilSeconds as peilSeconds,
  Discovery_forDrift as forDrift, Discovery_currentLead as currentLead, Discovery_pickLead as pickLead,
  Discovery_leadCall as leadCall, Discovery_FirstLeadDelay as firstLeadDelay, Discovery_byKey as byKey,
} from '../../build/Game/Exploration/Discovery.js';
import { DeadField_SilenceRadius as silenceRadius } from '../../build/Universe/Guetsel/DeadField.js';

const Unknown = 0, Noticed = 1, Named = 2, Examined = 3;
const NoticedEvent = 0, NamedEvent = 1, ExaminedEvent = 2, LeadEvent = 3;
const sub = (a, b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
const len = v => Math.hypot(v.X, v.Y, v.Z);
const unit = v => { const l = len(v) || 1; return new Vec3(v.X / l, v.Y / l, v.Z / l); };
const along = (from, to, metres) => { const d = unit(sub(to, from)); return new Vec3(from.X + d.X * metres, from.Y + d.Y * metres, from.Z + d.Z * metres); };
const herd = orbit(0);
const herdCentre = orbitPoint(herd, 0);
const where = place => extent(place, herdCentre);
const events = list => Array.from(list);
const away = new Vec3(0, 0, 1);
const fixed = forSector(0).filter(p => p.Source.tag !== 3); // ohne das Wanderfeld (DriftPlace)

test('every Gütsel place resolves to a position, keys are unique and ranges are ordered', () => {
  assert.ok(forSector(0).length >= 15);
  assert.equal(new Set(places.map(p => p.Key)).size, places.length);
  for (const place of places) {
    const found = where(place);
    assert.ok(found, `${place.Key} has no position`);
    assert.ok(place.LureRange > place.PeilRange, `${place.Key}: the lure must reach further than a bearing`);
    assert.ok(place.PeilRange > place.NameRange, `${place.Key}: a bearing must reach further than the name`);
    assert.ok(place.NameRange > place.ExamineRange, `${place.Key}: the name must be readable before arrival`);
  }
  const port = sectors[0].Outpost.Position;
  for (const place of fixed) {
    const [centre, radius] = where(place);
    assert.ok(len(sub(centre, port)) - radius > place.NameRange, `${place.Key} is already named from the depot`);
  }
});

test('R1: from the depot and from both gates at least three places can be noticed', () => {
  const lookouts = [sectors[0].Outpost.Position, ...sectors[0].Gates.map(g => g.Position)];
  for (const from of lookouts) {
    restore([]);
    update(0, from, away, herdCentre, 0.016);
    const noticed = forSector(0).filter(p => stage(p) === Noticed);
    assert.ok(noticed.length >= 3, `only ${noticed.length} lures from ${from.X},${from.Y},${from.Z}`);
    assert.ok(forSector(0).every(p => stage(p) <= Noticed), 'nothing may be named from afar without a bearing');
  }
});

test('a place starts unknown, is noticed inside its lure range and named on approach', () => {
  restore([]);
  const place = fixed.find(p => p.Key === 'gs-zeche-null');
  const [centre, radius] = where(place);
  assert.equal(stage(place), Unknown);
  const outside = along(centre, sectors[0].Outpost.Position, radius + place.LureRange + 200);
  update(0, outside, away, herdCentre, 0.016);
  assert.equal(stage(place), Unknown);
  const lure = along(centre, sectors[0].Outpost.Position, radius + place.LureRange - 100);
  const first = events(update(0, lure, away, herdCentre, 0.016)).filter(e => e.fields[0].Key === place.Key);
  assert.deepEqual(first.map(e => e.tag), [NoticedEvent]);
  assert.equal(stage(place), Noticed);
  const close = along(centre, sectors[0].Outpost.Position, radius + place.NameRange - 10);
  const named = events(update(0, close, away, herdCentre, 0.016)).filter(e => e.fields[0].Key === place.Key);
  assert.deepEqual(named.map(e => e.tag), [NamedEvent]);
  const arrived = along(centre, sectors[0].Outpost.Position, radius + place.ExamineRange - 10);
  const done = events(update(0, arrived, away, herdCentre, 0.016)).filter(e => e.fields[0].Key === place.Key);
  assert.deepEqual(done.map(e => e.tag), [ExaminedEvent]);
  assert.equal(stage(place), Examined);
  assert.deepEqual(progress(0), [1, forSector(0).length]);
});

test('holding the nose on a noticed place names it from afar; looking away lets the bearing fade', () => {
  restore([]);
  const place = fixed.find(p => p.Key === 'gs-neues-glueck');
  const [centre, radius] = where(place);
  const from = along(centre, sectors[0].Outpost.Position, radius + place.PeilRange - 300);
  const nose = unit(sub(centre, from));
  update(0, from, nose, herdCentre, 0.016);
  assert.equal(stage(place), Noticed);
  update(0, from, nose, herdCentre, peilSeconds * 0.5);
  assert.ok(peilProgress(place) > 0.45 && peilProgress(place) < 0.6);
  update(0, from, away, herdCentre, peilSeconds * 0.2);
  assert.ok(peilProgress(place) < 0.45, 'looking away lets the bearing fade');
  let named = [];
  for (let i = 0; i < 60 && stage(place) < Named; i++) named = named.concat(events(update(0, from, nose, herdCentre, 0.1)));
  assert.equal(stage(place), Named);
  assert.ok(named.some(e => e.tag === NamedEvent && e.fields[0].Key === place.Key));
  // Außerhalb der Peilweite hilft Zielen nicht.
  restore([]);
  const far = along(centre, sectors[0].Outpost.Position, radius + place.PeilRange + 400);
  for (let i = 0; i < 40; i++) update(0, far, unit(sub(centre, far)), herdCentre, 0.1);
  assert.equal(stage(place), Noticed);
});

test('wrecks stay unknown until their distress mast is in range, and the herd is examined from inside', () => {
  restore([]);
  const wreck = forSector(0).find(p => p.Key === 'gs-wrack-schichtende');
  update(0, sectors[0].Outpost.Position, away, herdCentre, 0.016);
  assert.equal(stage(wreck), Unknown, 'the graveyard lies far beyond the distress range from the depot');
  const drift = forDrift(0);
  assert.equal(stage(drift), Noticed, 'the green guide light is visible from the depot');
  const inside = new Vec3(herdCentre.X + 10, herdCentre.Y, herdCentre.Z);
  const got = events(update(0, inside, away, herdCentre, 0.016)).filter(e => e.fields[0].Key === drift.Key);
  assert.deepEqual(got.map(e => e.tag), [ExaminedEvent]);
  assert.equal(stage(drift), Examined);
});

test('stages persist as key:stage entries and invalid entries are rejected', () => {
  restore([]);
  assert.deepEqual(Array.from(saved()), []);
  restore(['gs-zeche-null:3', 'gs-herde:1']);
  assert.deepEqual(Array.from(saved()).sort(), ['gs-herde:1', 'gs-zeche-null:3']);
  assert.equal(stage(fixed.find(p => p.Key === 'gs-zeche-null')), Examined);
  for (const bad of [['gs-zeche-null:0'], ['gs-zeche-null:4'], ['nirgendwo:2'], ['gs-herde:1', 'gs-herde:2'], ['gs-herde'], [7]]) {
    assert.equal(valid(bad), false, JSON.stringify(bad));
  }
  restore(['nirgendwo:2']);
  assert.deepEqual(Array.from(saved()), [], 'an invalid list restores to all unknown');
});

test('reaching a place sets a lead to an unexamined place, and examining the lead pays the bonus', () => {
  restore([]);
  const port = sectors[0].Outpost.Position;
  const zeche = fixed.find(p => p.Key === 'gs-zeche-null');
  const [centre, radius] = where(zeche);
  const got = events(update(0, along(centre, port, radius + zeche.ExamineRange - 10), away, herdCentre, 0.016));
  const examined = got.find(e => e.tag === ExaminedEvent && e.fields[0].Key === zeche.Key);
  assert.ok(examined);
  assert.equal(examined.fields[1], false, 'the first place was nobody\'s lead');
  const set = got.find(e => e.tag === LeadEvent);
  assert.ok(set, 'reaching a place sets a lead');
  const lead = set.fields[0];
  assert.equal(set.fields[1].Key, zeche.Key);
  assert.notEqual(lead.Key, zeche.Key);
  assert.equal(currentLead().Key, lead.Key);
  assert.ok(stage(lead) === Noticed, 'a lead is at least noticed but not yet named');
  assert.ok(Array.from(saved()).includes('spur:' + lead.Key));
  // Der Ort der Spur wird vermessen: Aufschlag und eine neue Spur.
  const [lc, lr] = where(lead);
  const next = events(update(0, lead.Source.tag === 3 ? lc : along(lc, port, lr + lead.ExamineRange - 1), away, lc, 0.016));
  const done = next.find(e => e.tag === ExaminedEvent && e.fields[0].Key === lead.Key);
  assert.ok(done);
  assert.equal(done.fields[1], true, 'examining the lead pays the bonus');
  // Liegen zwei Orte beieinander, kann die neue Spur im selben Schritt mit vermessen werden;
  // dann folgt gleich die nächste. Es zählt die zuletzt gesetzte Spur.
  const again = next.filter(e => e.tag === LeadEvent).pop();
  assert.ok(again && again.fields[0].Key !== lead.Key && stage(again.fields[0]) < Examined);
  assert.equal(currentLead().Key, again.fields[0].Key);
});

test('leads prefer places without a name, the first lead comes after a quiet while, and spur entries persist', () => {
  restore(forSector(0).filter(p => p.Key !== 'gs-grubenlampe' && p.Key !== 'gs-herde').map(p => p.Key + ':2'));
  for (const roll of [0, 0.3, 0.6, 0.99]) assert.equal(pickLead(0, '', roll).Key === 'gs-grubenlampe' || pickLead(0, '', roll).Key === 'gs-herde', true);
  restore(forSector(0).map(p => p.Key + ':3'));
  assert.equal(pickLead(0, '', 0.5), undefined, 'nothing left to lead to');
  restore([]);
  const port = sectors[0].Outpost.Position;
  let first = [];
  for (let t = 0; t < firstLeadDelay - 1; t += 1) first = first.concat(events(update(0, port, away, herdCentre, 1)));
  assert.ok(!first.some(e => e.tag === LeadEvent), 'no lead before the quiet while');
  first = events(update(0, port, away, herdCentre, 2));
  const set = first.find(e => e.tag === LeadEvent);
  assert.ok(set && set.fields[1] === undefined, 'the first lead comes without a place reached');
  restore(['gs-herde:1', 'spur:gs-herde']);
  assert.equal(currentLead().Key, 'gs-herde');
  restore(['gs-herde:3', 'spur:gs-herde']);
  assert.equal(currentLead(), undefined, 'a lead on an examined place is done');
  assert.equal(valid(['spur:nirgendwo']), false);
  assert.equal(valid(['spur:gs-herde', 'spur:gs-herde']), false);
});

test('the radio call for a lead describes the place without naming it and repeats the report', () => {
  const zeche = byKey('gs-zeche-null'), berta = byKey('gs-dicke-berta');
  for (let roll = 0; roll < 12; roll++) {
    const [callsign, text] = leadCall(berta, zeche, roll);
    assert.ok(callsign.length > 0);
    assert.ok(text.startsWith(zeche.Report));
    assert.ok(text.includes(berta.Hint));
    assert.ok(!text.includes('Dicke Berta'), 'the lead is described, not named');
  }
  for (const place of places) {
    assert.ok(place.Hint.length > 10 && place.Report.length > 10, place.Key);
    assert.ok(!place.Hint.includes('»'), `${place.Key}: a hint must not give the name away`);
  }
});

test('the Totfeld counts as examined once the player flies into its radio silence', () => {
  restore([]);
  const hund = byKey('gs-stummer-hund');
  const [centre, radius] = where(hund);
  assert.equal(radius, silenceRadius);
  update(0, new Vec3(centre.X, centre.Y + radius + 20, centre.Z), away, herdCentre, 0.016);
  assert.equal(stage(hund), Named);
  update(0, new Vec3(centre.X, centre.Y + radius - 20, centre.Z), away, herdCentre, 0.016);
  assert.equal(stage(hund), Examined);
});
