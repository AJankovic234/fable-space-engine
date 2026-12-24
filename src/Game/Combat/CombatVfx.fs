namespace SpaceEngine

// =====================================================================================
//  CombatVfx.fs  -  Rezepte fuer Kampfeffekte (reine Daten und Funktionen)
//
//  * Bolts: Aussehen je Quelle (Spieler, Overdrive, Impulsfokus, Turret,
//    Kreuzerbatterie, Gegnerrollen). Trefferlogik und Tempo liegen woanders.
//  * Treffer: Funkenzahl und Massstab nach Zielgroesse.
//  * Zerstoerung: vier Stufen nach Huellradius mit Partikelzahlen, Zeitplan der
//    Folgeexplosionen und einer Budget-Obergrenze je Abschuss.
//  * Budget: Drosselung kosmetischer Effekte, wenn der Partikelpool voll laeuft.
//
//  Effects (PhysicsAndPool.fs) setzt die Rezepte in Partikel um, Main.fs zeichnet.
// =====================================================================================

open System

[<RequireQualifiedAccess>]
module CombatVfx =

    // ---------------------------------------------------------------------------------
    //  Bolts
    // ---------------------------------------------------------------------------------

    /// Wer einen Bolt abgefeuert hat (LaserPool.Owner). Ab OwnerEnemySlot folgt der
    /// Gegner-Slot. 0 bleibt nach dem Laden eines Spielstands stehen: dann entscheidet
    /// das Team.
    [<Literal>]
    let OwnerUnknown = 0

    [<Literal>]
    let OwnerPlayer = 1

    [<Literal>]
    let OwnerBattery = 2

    [<Literal>]
    let OwnerEnemySlot = 3

    /// Saum (R, G, B), Kern, Dicke und Laenge in Metern, Lichthof am Kopf und
    /// Groesse des Muendungsblitzes.
    type BoltStyle =
        { R: float
          G: float
          B: float
          CoreR: float
          CoreG: float
          CoreB: float
          Thickness: float
          Length: float
          Halo: float
          Muzzle: float
          /// Dauer des Muendungsblitzes in Sekunden.
          Flash: float }

    /// Dauer des Muendungsblitzes in Sekunden.
    [<Literal>]
    let MuzzleTime = 0.055

    [<Literal>]
    let StylePlayer = 0

    [<Literal>]
    let StyleOverdrive = 1

    [<Literal>]
    let StyleFocus = 2

    [<Literal>]
    let StyleTurret = 3

    [<Literal>]
    let StyleBattery = 4

    /// StyleEnemy + Rolle (0 Drohne .. 8 Klammer).
    [<Literal>]
    let StyleEnemy = 5

    let private style r g b thickness length halo muzzle =
        // Der Kern ist die zum Weiss gezogene Saumfarbe: hell genug fuer Bloom,
        // aber noch als Farbe der Quelle lesbar.
        let core c = 0.9 + c * 0.55

        { R = r
          G = g
          B = b
          CoreR = core r
          CoreG = core g
          CoreB = core b
          Thickness = thickness
          Length = length
          Halo = halo
          Muzzle = muzzle
          Flash = MuzzleTime }

    /// Weißer Kern mit karminroter Korona. Die tatsächliche Länge kommt aus der Sichtlinie.
    let beamStyle = style 1.85 0.055 0.23 0.54 1.0 2.3 3.8

    /// Spielerwaffen bleiben kuehl (gruen, tuerkis, violett, blau), Gegner warm
    /// (orange bis magenta): Freund und Feind sind auf einen Blick getrennt.
    let boltStyles: BoltStyle[] =
        [| style 0.22 1.60 0.70 0.62 17.0 2.0 2.6 // Bordkanone
           style 0.85 1.80 1.95 0.82 19.0 2.4 3.2 // Overdrive
           style 0.95 0.45 1.95 0.74 18.0 2.3 3.0 // Impulsfokus-Kit
           style 0.25 0.85 1.95 0.40 12.0 1.4 1.7 // Auto-Turret
           style 2.00 0.70 0.16 2.60 38.0 8.0 13.0 // Kreuzerbatterie
           style 1.85 0.62 0.10 0.46 11.0 1.5 1.8 // Drohne
           style 1.90 0.30 0.16 0.42 16.0 1.5 1.8 // Spaeher
           style 1.95 0.14 0.08 0.80 15.0 2.2 2.8 // Kanonenboot
           style 1.90 0.16 0.85 1.20 11.0 3.0 3.6 // Bomber
           style 2.00 0.95 0.22 1.00 20.0 2.8 3.6 // Kommandoschiff
           style 2.10 1.35 0.24 0.78 12.0 2.4 3.3 // Sperrjaeger
           { style 2.00 0.98 0.42 0.39 10.0 1.4 1.7 with Flash = 0.038 } // Splitter
           { style 1.72 1.27 0.60 0.64 13.0 1.8 2.3 with Flash = 0.065 } // Maultier
           { style 1.86 0.52 0.61 1.00 16.0 2.6 3.0 with Flash = 0.095 } |] // Klammer

    /// Kurzer heller Kern und weicher Ausklang. Die Feuerpause hängt auch von der
    /// Reaktorleistung ab und ist daher keine Uhr für den tatsächlichen Abschuss.
    let muzzleLight (style: BoltStyle) elapsed =
        if elapsed >= style.Flash then 0.0
        else
            let k = 1.0 - max 0.0 elapsed / style.Flash
            k * (0.4 + 0.6 * k)

    /// Stil eines Bolts. `role` ist die Rolle des feuernden Gegners oder -1.
    let boltStyleId (owner: int) (playerTeam: bool) (overdrive: bool) (focus: bool) (role: int) : int =
        if owner = OwnerBattery then StyleBattery
        elif playerTeam then
            if owner <> OwnerPlayer then StyleTurret
            elif overdrive then StyleOverdrive
            elif focus then StyleFocus
            else StylePlayer
        else
            StyleEnemy + Math.Max(0, Math.Min(boltStyles.Length - StyleEnemy - 1, role))

    // ---------------------------------------------------------------------------------
    //  Bildsprache: Form und Verhalten eines Bolts ueber die Farbe hinaus
    // ---------------------------------------------------------------------------------

    /// Durchgehende Spindel: Spieler, Geschuetze, Nox.
    [<Literal>]
    let LookSolid = 0

    /// Guertel und FTA: analoge Technik. Helligkeit und Laenge rauschen, ab und zu
    /// setzt der Bolt kurz aus ("Echtes Leben rauscht").
    [<Literal>]
    let LookFlicker = 1

    /// AETHER: gleich helle Pakete in exakt gleichen Abstaenden, ohne jedes Flimmern.
    [<Literal>]
    let LookPackets = 2

    /// Tarnflotte: Randfaeden um eine leere Mitte. Kein Lichthof, kein Muendungsblitz,
    /// kein Licht auf der Umgebung. Von hinten bleibt nur ein Dreieck aus Punkten.
    [<Literal>]
    let LookHollow = 3

    [<Literal>]
    let Packets = 3

    /// Anteil eines Pakets an seinem Abschnitt, der Rest ist Luecke.
    [<Literal>]
    let PacketFill = 0.78

    [<Literal>]
    let HollowStrands = 3

    /// Abstand der Faeden von der Achse und ihre Dicke, beides in Bolt-Dicken.
    [<Literal>]
    let HollowRadius = 0.62

    [<Literal>]
    let HollowStrandWidth = 0.3

    /// Umlauf der Faeden um die Achse in Radiant pro Sekunde.
    [<Literal>]
    let HollowSpin = 11.0

    /// Helligkeit eines flackernden Bolts: drei Schwingungen ohne gemeinsamen Takt
    /// (etwa 10, 6 und 4 Hz) und ein kurzer Aussetzer, wenn die langsamste oben steht.
    /// `seed` trennt die Bolts voneinander. Ergebnis etwa 0,2 bis 1,1.
    let flicker (seed: float) (time: float) : float =
        let a = sin (time * 61.0 + seed * 12.9898)
        let b = sin (time * 37.0 + seed * 78.233)
        let c = sin (time * 23.0 + seed * 3.1717)
        let level = 0.8 + 0.3 * (0.5 * a + 0.3 * b + 0.2 * c)
        if c > 0.86 then level * 0.4 else level

    /// Bildsprache eines Bolts im regulaeren Flug. Der Wingman fliegt fuer die FTA,
    /// Gegner sind AETHER, ausser bei einem Nox-Ueberfall.
    let boltLook (wingman: bool) (enemy: bool) (pirates: bool) : int =
        if wingman then LookFlicker
        elif enemy && not pirates then LookPackets
        else LookSolid

    // ---------------------------------------------------------------------------------
    //  Bordwaffen des Spielers
    // ---------------------------------------------------------------------------------

    /// Impulsfokus: duenne Nadel mit pulsierendem, hellem Kopf.
    [<Literal>]
    let LookPulse = 4

    /// Repetierer: kurzer greller Kopf, dahinter eine schwache Leuchtspur.
    [<Literal>]
    let LookTracer = 5

    /// Plasmakanone: wabernde Kugel mit nachgluehendem Klumpen.
    [<Literal>]
    let LookOrb = 6

    /// Streulaser: Schrotklumpen aus einem Hauptkorn und zwei Begleitern.
    [<Literal>]
    let LookPellets = 7

    /// Kryo-Disruptor: weisser Kern, um den drei Frostfaeden kreisen.
    [<Literal>]
    let LookFrost = 8

    /// Phasen-Railgun: lange, duenne Nadel in einem breiten, schwachen Ionenkanal.
    [<Literal>]
    let LookNeedle = 9

    /// Schwere Schlepperkanone mit zwei abreißenden Glutstücken.
    [<Literal>]
    let LookSlug = 10

    // Eigene Geometrie im opaken Durchgang. Die übrigen Einträge sind
    // Energiewaffen und teilen sich die additive Spindel.
    [<Literal>]
    let LookDiamond = 11

    [<Literal>]
    let ChenEffect = 20

    let chenStyle = { style 1.65 0.88 0.34 0.26 0.92 0.42 1.48 with Flash = 0.034 }

    /// Partikelwerfer des Khar-Vulkath: heller Kopf, dem drei kreisende Körner folgen.
    [<Literal>]
    let LookSwarm = 12

    /// Plasma-Lanze: geschlossener Strahlkörper mit zwei umlaufenden Fäden.
    [<Literal>]
    let LookLance = 13

    /// Wirkungen der Bordwaffen des Khar-Vulkath in ShipBreakup.Cause.
    [<Literal>]
    let ParticleEffect = 21

    [<Literal>]
    let LanceEffect = 22

    let particleStyle = { style 1.30 0.38 1.90 0.46 9.5 1.8 2.3 with Flash = 0.05 }
    let lanceStyle = { style 1.05 0.34 2.30 0.95 42.0 5.0 4.2 with Flash = 0.14 }

    /// Klinge des Zhir-Ikath. Sie hat eigene Geometrie und nutzt vom Stil nur Farbe und Mündung.
    [<Literal>]
    let LookSickle = 14

    [<Literal>]
    let SickleEffect = 24

    let sickleStyle = { style 0.26 1.80 1.12 0.50 4.0 2.6 1.9 with Flash = 0.07 }

    /// Stachel des Skir-Uzath. Auch er hat eigene Geometrie, vom Stil gelten nur Farbe und Mündung.
    [<Literal>]
    let BarbEffect = 25

    let barbStyle = { style 1.90 0.30 0.18 0.50 4.0 2.6 1.7 with Flash = 0.09 }

    /// Giftdorn der Nesh-Arakath. Er fliegt als eigenes Modell mit einem Silberfaden dahinter.
    [<Literal>]
    let LookThorn = 15

    [<Literal>]
    let ThornEffect = 26

    let thornStyle = { style 0.80 1.12 1.75 0.24 5.0 1.7 1.3 with Flash = 0.05 }

    /// Speichel der Vrak-Ghulath. Er fliegt als zäher Klumpen mit eigenem Modell.
    [<Literal>]
    let LookSpit = 16

    [<Literal>]
    let SpitEffect = 28

    let spitStyle = { style 1.50 1.80 0.16 0.42 4.0 2.1 1.7 with Flash = 0.07 }

    /// Gemessen von der Spitze bis zum letzten Teilchen. Auch bei langsamen
    /// Bildraten soll sich die Spur erst auf dem schon geflogenen Weg aufbauen.
    let trailLength look fullLength travel =
        let span = if look = LookOrb then 1.55 elif look = LookPellets then 1.5 else 1.0
        min fullLength (max 0.0 travel / span)

    /// Wirkungen der Zusatzwaffen in ShipBreakup.Cause: Focus 4 bis Rail 9.
    [<Literal>]
    let FirstWeapon = 4

    [<Literal>]
    let LastWeapon = 9

    /// Zusatzwaffen in der Reihenfolge ihrer Wirkung: Impulsfokus, Repetierer,
    /// Plasmakanone, Streulaser, Kryo-Disruptor, Phasen-Railgun. Alle bleiben kuehl wie
    /// die Bordkanone und unterscheiden sich in Farbe, Form, Laenge und Muendungsblitz.
    let weaponStyles: BoltStyle[] =
        [| { style 0.95 0.45 1.95 0.50 22.0 2.6 3.4 with Flash = 0.06 }
           { style 0.95 1.85 0.30 0.36 22.0 1.3 1.5 with Flash = 0.03 }
           { style 0.30 1.25 2.10 1.40 5.5 7.0 6.0 with Flash = 0.10 }
           { style 0.15 1.85 1.55 0.60 5.0 1.6 4.2 with Flash = 0.07 }
           { style 0.70 1.55 2.05 0.70 15.0 2.4 3.4 with Flash = 0.08 }
           { style 0.40 0.55 2.20 0.24 60.0 3.0 7.5 with Flash = 0.12 } |]

    let weaponLooks = [| LookPulse; LookTracer; LookOrb; LookPellets; LookFrost; LookNeedle |]

    /// Index in weaponStyles fuer eine Wirkung, sonst -1 (Bordkanone, Overdrive, Gegner).
    let weapon (effect: int) : int =
        if effect >= FirstWeapon && effect <= LastWeapon then effect - FirstWeapon else -1

    /// Nur die eigenen Schuesse des Spielers zeigen seine Waffe. Gegner bleiben warm.
    let private ownWeapon (owner: int) (playerTeam: bool) (effect: int) : int =
        if owner = OwnerPlayer && playerTeam then weapon effect else -1

    /// Stil eines Bolts mit seiner Wirkung (LaserPool.ShotEffect).
    let styleOf (owner: int) (playerTeam: bool) (overdrive: bool) (focus: bool) (role: int) (effect: int) : BoltStyle =
        let w = ownWeapon owner playerTeam effect
        if effect = ChenEffect then chenStyle
        elif effect = ParticleEffect then particleStyle
        elif effect = LanceEffect then lanceStyle
        elif effect = SickleEffect then sickleStyle
        elif effect = BarbEffect then barbStyle
        elif effect = ThornEffect then thornStyle
        elif effect = SpitEffect then spitStyle
        elif w >= 0 then weaponStyles.[w] else boltStyles.[boltStyleId owner playerTeam overdrive focus role]

    /// Bildsprache eines Bolts mit seiner Wirkung.
    let lookOf (owner: int) (wingman: bool) (enemy: bool) (pirates: bool) (effect: int) : int =
        let w = ownWeapon owner (not enemy) effect
        if effect = ChenEffect then LookDiamond
        elif effect = ParticleEffect then LookSwarm
        elif effect = LanceEffect then LookLance
        elif effect = SickleEffect then LookSickle
        elif effect = ThornEffect then LookThorn
        elif effect = SpitEffect then LookSpit
        elif w >= 0 then weaponLooks.[w] else boltLook wingman enemy pirates

    /// Rueckstoss der Kamera beim eigenen Schuss, in Einheiten von Camera.shakeRotation.
    let recoil (effect: int) : float =
        match effect with
        | ChenEffect -> 0.10
        | LanceEffect -> 0.5
        | SickleEffect -> 0.12
        | BarbEffect -> 0.22
        | ThornEffect -> 0.03
        | SpitEffect -> 0.06
        | 6 -> 0.35
        | 7 -> 0.2
        | 9 -> 0.45
        | _ -> 0.0

    // ---------------------------------------------------------------------------------
    //  Treffer
    // ---------------------------------------------------------------------------------

    /// Massstab eines Treffereffekts nach Zielradius: Drohne 1, Korvette etwa 2,4.
    let hitScale (radius: float) : float =
        Math.Max(0.85, Math.Min(3.0, 0.55 + radius * 0.125))

    /// Funken eines Huellentreffers nach Zielradius und Schaden.
    let hitSparks (radius: float) (damage: float) : int =
        Math.Max(6, Math.Min(22, 5 + int (radius * 0.5 + damage * 0.45)))

    // ---------------------------------------------------------------------------------
    //  Zerstoerung
    // ---------------------------------------------------------------------------------

    /// Drohne, Spaeher: ein schneller Feuerball mit Truemmern.
    [<Literal>]
    let TierLight = 0

    /// Kanonenboot, Bomber: Aufbrechen, Folgeexplosionen, Hauptexplosion mit Stossring.
    [<Literal>]
    let TierHeavy = 1

    /// Kommando-Korvette: Kette entlang des Rumpfs, dann Kernbruch.
    [<Literal>]
    let TierCapital = 2

    /// Zollkreuzer: wie Capital, ueber die ganze Rumpflaenge.
    [<Literal>]
    let TierCruiser = 3

    let tier (radius: float) : int =
        if radius < 6.5 then TierLight
        elif radius < 12.0 then TierHeavy
        elif radius < 40.0 then TierCapital
        else TierCruiser

    /// Partikelzahlen der ersten Stufe und Zeitplan. `Secondaries` Folgeexplosionen
    /// verteilen sich auf [FirstSecondary, LastSecondary]; bei `Finale` zuendet die
    /// Hauptexplosion (0 = keine eigene Stufe). `Duration` ist das Ende des Nachgluehens.
    type BlastRecipe =
        { Fire: int
          Core: int
          Sparks: int
          Shards: int
          Debris: int
          Chunks: int
          Smoke: int
          Secondaries: int
          FirstSecondary: float
          LastSecondary: float
          Finale: float
          Duration: float
          /// Reichweite des Lichtblitzes als Vielfaches der Groesse.
          FlashRange: float
          FlashIntensity: float }

    let recipes: BlastRecipe[] =
        [| { Fire = 22; Core = 6; Sparks = 36; Shards = 8; Debris = 14; Chunks = 0; Smoke = 0
             Secondaries = 0; FirstSecondary = 0.0; LastSecondary = 0.0; Finale = 0.0; Duration = 1.6
             FlashRange = 22.0; FlashIntensity = 7.0 }
           { Fire = 20; Core = 6; Sparks = 30; Shards = 12; Debris = 16; Chunks = 5; Smoke = 8
             Secondaries = 3; FirstSecondary = 0.10; LastSecondary = 0.36; Finale = 0.50; Duration = 3.2
             FlashRange = 22.0; FlashIntensity = 6.0 }
           { Fire = 36; Core = 9; Sparks = 50; Shards = 20; Debris = 24; Chunks = 12; Smoke = 12
             Secondaries = 10; FirstSecondary = 0.18; LastSecondary = 2.05; Finale = 2.35; Duration = 3.8
             FlashRange = 16.0; FlashIntensity = 7.0 }
           { Fire = 84; Core = 21; Sparks = 84; Shards = 42; Debris = 49; Chunks = 42; Smoke = 28
             Secondaries = 26; FirstSecondary = 0.15; LastSecondary = 2.9; Finale = 3.2; Duration = 4.0
             FlashRange = 9.0; FlashIntensity = 9.0 } |]

    let recipe (tier: int) : BlastRecipe = recipes.[Math.Max(0, Math.Min(recipes.Length - 1, tier))]

    /// Feuerbaelle der ersten Stufe, verteilt entlang der Rumpfachse.
    let blastPoints (tier: int) : int =
        if tier >= TierCruiser then 7 elif tier = TierCapital then 3 else 1

    /// Partikel einer Folgeexplosion (Feuer, Kern, Lichtpuls, Funken, Splitter).
    [<Literal>]
    let SecondaryParticles = 30

    /// Partikel der Hauptexplosion (Finale) je Stufe: Feuerball, Funken, Splitter,
    /// Truemmer, Rauch, Stossringe.
    let finaleParticles (tier: int) : int =
        match tier with
        | TierHeavy -> 26 + 7 + 1 + 44 + 14 + 10 + 10 + 2
        | TierCapital -> 44 + 10 + 1 + 90 + 30 + 20 + 22 + 3
        | TierCruiser -> 90 + 20 + 1 + 140 + 50 + 40 + 40 + 3
        | _ -> 0

    /// Zeitpunkt der Folgeexplosion `index` (0-basiert) nach dem Abschuss.
    let secondaryTime (tier: int) (index: int) : float =
        let r = recipe tier
        if r.Secondaries <= 1 then r.FirstSecondary
        else r.FirstSecondary + (r.LastSecondary - r.FirstSecondary) * float index / float (r.Secondaries - 1)

    /// Stossringe der ersten Stufe: einer zur Kamera, einer in einer schraegen Ebene.
    [<Literal>]
    let BlastRings = 2

    /// Obergrenze aller Partikel einer Zerstoerung ueber alle Stufen, inklusive der
    /// unsichtbaren Zuender. Die erste Stufe zaehlt je Feuerball einen Lichtpuls und
    /// die Stossringe mit.
    let budget (tier: int) : int =
        let r = recipe tier
        let fuses = r.Secondaries + (if r.Finale > 0.0 then 1 else 0)
        r.Fire + r.Core + r.Sparks + r.Shards + r.Debris + r.Chunks + r.Smoke + blastPoints tier + BlastRings
        + fuses + r.Secondaries * SecondaryParticles + finaleParticles tier

    // ---------------------------------------------------------------------------------
    //  Rueckmeldung
    // ---------------------------------------------------------------------------------

    /// Reichweite der Druckwelle einer Explosion der Groesse `size` in Metern.
    let shakeReach (size: float) : float = Math.Min(900.0, 110.0 + size * 22.0)

    /// Kamerawackeln (Einheiten wie Scene.Shake) durch eine Explosion der Groesse `size`
    /// in `distance` Metern: grosse Schiffe ruetteln staerker und weiter, mit der
    /// Entfernung faellt es linear auf 0.
    let shake (size: float) (distance: float) : float =
        let reach = shakeReach size
        if distance >= reach then 0.0
        else Math.Min(2.2, 0.75 + size * 0.07) * (1.0 - Math.Max(0.0, distance) / reach)

    // ---------------------------------------------------------------------------------
    //  Budget
    // ---------------------------------------------------------------------------------

    /// Faktor fuer kosmetische Partikelzahlen (Funken, Spuren): 1 bis 60 % Poolfuellung,
    /// dann linear herunter auf 0,25. Explosionen selbst werden nicht gedrosselt.
    let throttle (used: int) (capacity: int) : float =
        let fill = float used / float (Math.Max(1, capacity))
        if fill <= 0.6 then 1.0 else Math.Max(0.25, 1.0 - (fill - 0.6) * 1.875)

    /// Triebwerksspuren entfallen ganz, sobald der Pool zu drei Vierteln belegt ist.
    let trailsAllowed (used: int) (capacity: int) : bool = used * 4 < capacity * 3

    /// Gedrosselte Anzahl, mindestens 1.
    let scaled (count: int) (factor: float) : int = Math.Max(1, int (float count * factor + 0.5))
