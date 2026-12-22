namespace SpaceEngine

// =====================================================================================
//  PlaceRules.fs  -  Flugregeln der Herde und des Kometen in Gütsel (WELT_REGELN R3, R7)
//
//  Herde (Wanderer):
//    Mitdriften: Im Pulk trägt der Strom das Schiff mit Bahntempo mit. Die Schollen stehen
//      dann relativ zum Schiff fast still; zwischen ihnen lässt sich in Ruhe schürfen.
//    Kältehof: Im Eis kühlen die Laser schneller, die Feuerrate steigt um die Hälfte.
//  Komet »Grubenlampe« (Landmarke mit Schweif):
//    Gasschweif (blau, gerade vom Kern weg): Ionen laden den Schild, auch in der Schildpause.
//    Staubschweif (bernstein, zur Seite gekrümmt): Staub schleift am Schild, nie an der Hülle.
//      Dafür verklumpt er zu Eiskristallen, die neben dem Schiff auftauchen.
//
//  Die Formen folgen genau der Darstellung in SectorSights (Lichtballen des Schweifs).
//  Reine Logik ohne Grafik: Main wendet die Wirkung an, Tests prüfen die Zonen.
// =====================================================================================

type TailZone =
    | NoTail
    | GasTail
    | DustTail

[<RequireQualifiedAccess>]
module HerdRules =
    /// Zusätzliche Abkühlung der Laser im Pulk (Anteil der Zeit): +50 % Feuerrate.
    let ColdCooling = 0.5

    /// Im Pulk: näher am Schwerpunkt als der Bahnschlauch breit ist.
    let inside (o: DriftOrbit) (centroid: Vec3) (p: Vec3) = Vec3.distance p centroid < o.Tube

    /// Strömung im Pulk. Innen trägt sie mit vollem Bahntempo, am Rand lässt sie nach.
    let carry (o: DriftOrbit) (centroid: Vec3) (p: Vec3) : Vec3 =
        let d = Vec3.distance p centroid
        if d >= o.Tube then Vec3.zero
        else
            let weight = if d <= o.Tube * 0.7 then 1.0 else (o.Tube - d) / (o.Tube * 0.3)
            DriftStream.tangent o (DriftStream.angleOf o p) * (o.Speed * weight)

[<RequireQualifiedAccess>]
module CometRules =
    /// Schildladung pro Sekunde im Gasschweif.
    let ShieldCharge = 15.0
    /// Schildabrieb pro Sekunde im Staubschweif.
    let DustAbrasion = 5.0
    /// So viele Sekunden im Staubschweif ergeben einen Eiskristall.
    let CrystalEvery = 6.0
    /// Nur große Kometen haben einen Staubschweif und Regeln.
    let MinLength = 1000.0

    /// Der große Komet des Sektors: Kern, Schweifrichtung, Schweiflänge.
    let comet (sector: int) =
        SectorSights.forSector sector
        |> Array.tryPick (fun s ->
            match s.Tail with
            | Some (direction, length) when length > MinLength -> Some (s.Position, direction, length)
            | _ -> None)

    let private side (direction: Vec3) = Vec3.normalize (Vec3.cross direction Vec3.up)

    /// Gasschweif: gerade Achse vom Kern weg, nach hinten breiter (wie die blauen Lichtballen).
    let inGas (core: Vec3) (direction: Vec3) (length: float) (p: Vec3) =
        let grow = max 1.0 (length / 380.0)
        let start = 25.0 * grow
        let along = Vec3.dot (p - core) direction - start
        let t = along / length
        if t < 0.0 || t > 1.0 then false
        else
            let axis = core + direction * (start + along)
            Vec3.distance p axis <= (26.0 + 70.0 * t) * grow * 0.5

    /// Staubschweif: gekrümmte Bahn zur Seite (wie die bernsteinfarbenen Lichtballen).
    let dustPoint (core: Vec3) (direction: Vec3) (length: float) (t: float) =
        core + direction * (60.0 + t * length * 0.7) + side direction * (t * t * length * 0.22)

    let dustRadius (t: float) = (110.0 + 260.0 * t) * 0.5

    let inDust (core: Vec3) (direction: Vec3) (length: float) (p: Vec3) =
        let mutable hit = false
        let samples = 40
        for k in 0 .. samples do
            let t = float k / float samples
            if not hit && Vec3.distance p (dustPoint core direction length t) <= dustRadius t then hit <- true
        hit

    /// In welchem Schweif liegt der Punkt? Wo sich beide nahe am Kern überlagern, gilt der Staub.
    let zone (sector: int) (p: Vec3) =
        match comet sector with
        | Some (core, direction, length) ->
            if inDust core direction length p then DustTail
            elif inGas core direction length p then GasTail
            else NoTail
        | None -> NoTail
