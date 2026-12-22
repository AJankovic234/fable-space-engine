namespace SpaceEngine

// =====================================================================================
//  DeadField.fs  -  Totfeld »Stummer Hund« in Gütsel: eine Gefahrenzone (WELT_REGELN R3, R7)
//
//  Drei Regeln, die nur hier gelten:
//  1. Entladungen: Zwischen den Riesen springen Blitze. Vor jedem Blitz glühen seine
//     beiden Endpunkte knapp eine Sekunde lang auf. Wer dann in der Bahn steht, nimmt Schaden.
//  2. Funkstille: In der Feldmitte reicht der Gravidar nur 150 m, Fernkontakte fallen aus.
//     Man sieht nichts, wird aber auch nicht gesehen.
//  3. Ladungsknoten: Manche Blitze lassen in der Bahnmitte einen Plasmakern zurück. Wer ihn
//     holt, fliegt genau dorthin, wo der nächste Blitz zwischen denselben Brocken springt.
//
//  Die Blitze sind eine reine Funktion der Zeit und der Riesen. Grafik (SectorSights) und
//  Regel (Main) fragen dieselbe Funktion und sehen deshalb dieselben Blitze.
// =====================================================================================

type DeadStrike =
    { A: Vec3
      B: Vec3
      /// Weltzeit, zu der der Blitz einschlägt, und seine Dauer in Sekunden.
      Start: float
      Duration: float
      /// Kennung des Blitzes (Kanal und Takt); dient als Zufallssaat der Grafik.
      Seed: float
      /// Lässt einen Ladungsknoten zurück.
      Node: bool }

[<RequireQualifiedAccess>]
module DeadField =
    let Sector = 0
    let centre = (SectorFields.planFor 0).Hotspots.[9]

    /// Funkstille innerhalb dieses Abstands zur Feldmitte; der Gravidar reicht dann nur so weit.
    let SilenceRadius = 750.0
    let SilenceRadar = 150.0
    /// So lange glühen die Endpunkte vor dem Einschlag.
    let WarnTime = 0.9
    /// Schaden eines Treffers (erst Schild, dann Hülle).
    let StrikeDamage = 28.0
    /// Halbe Breite der Blitzbahn; dazu kommt das Zucken des Blitzes.
    let HitRadius = 30.0
    /// Anteil der Blitze, die einen Ladungsknoten zurücklassen.
    let NodeChance = 0.15
    /// Ladungsknoten entstehen nur, wenn jemand nahe genug ist, um sie zu sehen.
    let NodeRange = 1500.0

    let private periods = [| 1.9; 2.7 |]

    /// Streuwert 0..1 aus einer Zahl (gleiche Formel wie die Grafik der Sehenswürdigkeiten).
    let hash (n: float) =
        let s = sin (n * 127.1) * 43758.5453
        s - floor s

    /// Die großen, erzlosen Brocken des Feldes, zwischen denen Blitze springen.
    let giants (field: AsteroidField) : (Vec3 * float)[] =
        let d = field.Data
        [| for i in 0 .. field.Count - 1 do
               let o = i * AsteroidField.Stride
               let p = Vec3(float d.[o], float d.[o + 1], float d.[o + 2])
               let r = float d.[o + 6]
               if r >= 40.0 && field.Ore.[i] = 0uy && Vec3.distance p centre < 1400.0 then yield p, r |]

    /// Der Blitz eines Kanals in seinem Takt `slot`, falls er schlägt.
    let strike (giants: (Vec3 * float)[]) (channel: int) (slot: float) : DeadStrike option =
        if giants.Length < 2 then None
        else
            let period = periods.[channel]
            let start = (slot - float channel * 0.37) * period
            let seed = slot * 3.1 + float channel * 71.0
            // Das Gewitter schwillt an und ab.
            let storm = 0.5 + 0.5 * sin (start * 0.11)
            if hash (seed + 0.5) >= 0.35 + 0.6 * storm then None
            else
                let i = int (hash (seed + 0.1) * float giants.Length) % giants.Length
                // Partner: der nächste Riese, damit der Funke über eine plausible Lücke springt.
                let pa, ra = giants.[i]
                let mutable best = -1
                let mutable bestDistance = System.Double.MaxValue
                for j in 0 .. giants.Length - 1 do
                    if j <> i then
                        let pb, _ = giants.[j]
                        let dist = Vec3.distance pa pb * (0.8 + 0.4 * hash (seed + float j))
                        if dist < bestDistance then
                            best <- j
                            bestDistance <- dist
                let pb, rb = giants.[best]
                let dir = Vec3.normalize (pb - pa)
                Some { A = pa + dir * (ra * 0.9); B = pb - dir * (rb * 0.9); Start = start
                       Duration = 0.3 + 0.35 * hash (seed + 0.9); Seed = seed
                       Node = hash (seed + 0.7) < NodeChance }

    let private slotAt channel time = floor (time / periods.[channel] + float channel * 0.37)

    /// Ausreißer »Stiller Hund«: Das Feld schweigt eine Schicht lang, ohne Blitze und Funkstille.
    let mutable Calm = false

    /// Blitze, die zur Zeit `time` schlagen.
    let active (giants: (Vec3 * float)[]) (time: float) =
        if Calm then [] else
        [ for channel in 0 .. 1 do
              match strike giants channel (slotAt channel time) with
              | Some s when time >= s.Start && time < s.Start + s.Duration -> yield s
              | _ -> () ]

    /// Blitze, die sich gerade aufladen, mit ihrem Ladestand (0 bis 1).
    let charging (giants: (Vec3 * float)[]) (time: float) =
        if Calm then [] else
        [ for channel in 0 .. 1 do
              match strike giants channel (slotAt channel time + 1.0) with
              | Some s when s.Start - time <= WarnTime -> yield s, 1.0 - (s.Start - time) / WarnTime
              | _ -> () ]

    /// Kürzester Abstand eines Punktes zur Blitzbahn.
    let distanceToArc (s: DeadStrike) (p: Vec3) =
        let ab = s.B - s.A
        let t = max 0.0 (min 1.0 (Vec3.dot (p - s.A) ab / max 1e-6 (Vec3.lengthSq ab)))
        Vec3.distance p (s.A + ab * t)

    /// Steht der Punkt in der Bahn? Der Blitz zuckt in der Mitte bis zu 9 % seiner Länge zur Seite.
    let hits (s: DeadStrike) (p: Vec3) = distanceToArc s p <= HitRadius + Vec3.distance s.A s.B * 0.06

    let midpoint (s: DeadStrike) = Vec3.lerp s.A s.B 0.5

    /// Funkstille in der Feldmitte.
    let silent (sector: int) (p: Vec3) = not Calm && sector = Sector && Vec3.distance p centre <= SilenceRadius
