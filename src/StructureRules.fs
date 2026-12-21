namespace SpaceEngine

open System

/// Bereich eines Bauwerks, in dem eine Flugregel gilt; gemeldet wird beim Einflug.
type StructureZone =
    | NoStructure
    /// Aktiver Bohrturm (brennende Fackel): Die Bohrmannschaft flickt die Hülle.
    | RigCrew of string
    /// Stillgelegter Bohrturm »Alte Hoffnung«: Notspind, einmal je Schicht gefüllt.
    | Locker
    /// Signalmasten »Letzte Schicht«: Die Signalleine zieht bei Grün in Laufrichtung.
    | SignalLine
    /// Bojenkreis »Sohle Dreizehn«: Bei Rot bläst der Schacht aus.
    | ShaftRing
    /// Förderturm »Zeche Null«: Eisnebel bremst, im Turmkern hängen die Förderkörbe.
    | IcedTower
    /// Erzleichter »Kumpel Anton«: Titanschrott abliefern, der Bau wächst.
    | Slipway
    /// Brocken »Dicke Berta«: Der Sog zieht zur Abbauwand.
    | BertaPull

type StructureEvent =
    | ZoneEntered of StructureZone
    /// Der Notspind springt auf: Brennstoffzellen an dieser Stelle.
    | LockerOpened of Vec3
    /// Der Schacht atmet aus und wirft Erz; nur gemeldet, wenn das Schiff in Reichweite ist.
    | ShaftVented of Vec3
    /// Das Schiff stand in der Glutsäule (einmal je Ausatmen).
    | ShaftHit
    /// Die Förderkörbe sind gehoben (einmalig).
    | CagesSalvaged of Vec3
    /// Titanschrott abgeliefert: Tonnen, Baustufe danach, ob die Stufe gerade erreicht wurde.
    | Delivered of tonnes: int * stage: int * stageUp: bool

/// Laufende Wirkung der Bauwerke auf das Schiff in diesem Frame.
type StructureEffects =
    { /// Versatz je Sekunde (Signalleine, Bertas Sog).
      Carry: Vec3
      /// Bremsung je Sekunde (Anteil der Geschwindigkeit; Eisnebel).
      Drag: float
      /// Hüllenpunkte je Sekunde (Bohrmannschaft, Werftkolonne).
      Repair: float }

/// Flugregeln der Bauwerke von Gütsel (WELT_REGELN §5 R2, R11, R16). Eine Regel ist am Bauwerk
/// ablesbar: Fackel heißt Mannschaft an Bord, die Schichtampel zeigt den Takt, der Schachtkopf
/// glimmt vor dem Ausatmen, Eis hängt am Förderturm, die Baulichter zählen die Baustufe.
[<RequireQualifiedAccess>]
module StructureRules =

    [<Literal>]
    let Sector = 0

    /// Wer langsamer ist, schwebt: Spind, Körbe und Abliefern brauchen ruhiges Halten.
    [<Literal>]
    let HoverSpeed = 12.0

    [<Literal>]
    let RigRange = 140.0

    [<Literal>]
    let RepairRate = 4.0

    [<Literal>]
    let LockerRange = 130.0

    [<Literal>]
    let LockerHold = 2.0

    [<Literal>]
    let LockerCells = 2

    [<Literal>]
    let LineRange = 35.0

    [<Literal>]
    let LineSpeed = 45.0

    [<Literal>]
    let RingRange = 125.0

    [<Literal>]
    let VentRadius = 45.0

    [<Literal>]
    let VentHeight = 260.0

    [<Literal>]
    let VentDamage = 30.0

    [<Literal>]
    let VentOre = 3

    /// Nur wer so nah ist, sieht das Erz fliegen (sonst wächst der Pickup-Vorrat unbemerkt).
    [<Literal>]
    let VentOreRange = 1500.0

    [<Literal>]
    let IceRange = 330.0

    [<Literal>]
    let IceDrag = 0.5

    [<Literal>]
    let CageRange = 70.0

    [<Literal>]
    let CageHold = 3.0

    [<Literal>]
    let CageTitanium = 4

    [<Literal>]
    let SlipwayRange = 140.0

    /// Abliefern: Tonnen je Sekunde und Preis je Tonne (anderthalbfacher Grundpreis Titanschrott).
    [<Literal>]
    let DeliverRate = 2.0

    [<Literal>]
    let DeliverPrice = 27

    /// Prämie, wenn der Erzleichter fertig ist.
    [<Literal>]
    let CompletionBonus = 150

    /// Gelieferte Tonnen, ab denen Stufe 1, 2 und 3 steht.
    let Stages = [| 10; 25; 45 |]

    [<Literal>]
    let BertaReach = 1300.0

    [<Literal>]
    let BertaPullSpeed = 18.0

    [<Literal>]
    let BuildMark = "bau-kumpel-anton"

    [<Literal>]
    let CageMark = "fund-zeche-null"

    let private named (name: string) =
        SectorSights.forSector Sector |> Array.tryFind (fun s -> s.Name = name)

    let private oldHope = lazy (named "Bohrturm »Alte Hoffnung« · stillgelegt")
    let private rigs =
        lazy ([| "Bohrturm »Neues Glück«"; "Bohrturm »Bertas Zahn«" |] |> Array.choose named)
    let private signalMasts = lazy (named "Signalmasten »Letzte Schicht«")
    let private shaftRing = lazy (named "Bojenkreis »Sohle Dreizehn«")
    let private headframe = lazy (named "Förderturm »Zeche Null« · seit der Gründerzeit kalt")
    let private anton = lazy (named "Erzleichter-Gerippe »Kumpel Anton«")

    /// Punkt im Koordinatensystem des Bauwerks.
    let localOf (s: Sight) (p: Vec3) = Quat.rotateVec3 (Quat.conjugate s.Rotation) (p - s.Position)

    let private worldOf (s: Sight) (local: Vec3) = s.Position + Quat.rotateVec3 s.Rotation local

    let private rigCentre (s: Sight) = worldOf s (Vec3(0.0, 30.0, 0.0))

    // --- Einzelregeln (rein, für Tests und HUD) -----------------------------------

    /// Baustufe zu gelieferten Tonnen.
    let stageFor (tonnes: int) = Stages |> Array.filter (fun t -> tonnes >= t) |> Array.length

    /// Bauwerk, dessen Bohrmannschaft das Schiff hier flicken würde (Fackel brennt, nicht bei Rot).
    let crewAt (sector: int) (p: Vec3) =
        if sector <> Sector then None
        else rigs.Value |> Array.tryFind (fun s -> Vec3.distance p (rigCentre s) < RigRange)

    let nearLocker (sector: int) (p: Vec3) =
        sector = Sector
        && (match oldHope.Value with Some s -> Vec3.distance p (rigCentre s) < LockerRange | None -> false)

    /// Zug der Signalleine: Richtung des Lauflichts, voll bis 60 % der Reichweite, nur bei Grün.
    let lineCarry (sector: int) (p: Vec3) (time: float) =
        match (if sector = Sector then signalMasts.Value else None) with
        | Some s ->
            let l = localOf s p
            let off = sqrt (l.X * l.X + (l.Y - 18.0) * (l.Y - 18.0))
            let along = abs l.Z <= 280.0
            if along && off < LineRange && ShiftClock.phase time = ShiftPhase.Green then
                let k = if off < LineRange * 0.6 then 1.0 else (LineRange - off) / (LineRange * 0.4)
                Quat.rotateVec3 s.Rotation (Vec3(0.0, 0.0, 1.0)) * (LineSpeed * k)
            else Vec3.zero
        | None -> Vec3.zero

    let onLine (sector: int) (p: Vec3) =
        match (if sector = Sector then signalMasts.Value else None) with
        | Some s ->
            let l = localOf s p
            abs l.Z <= 280.0 && sqrt (l.X * l.X + (l.Y - 18.0) * (l.Y - 18.0)) < LineRange
        | None -> false

    /// Kopf des Schachts von Sohle Dreizehn, falls es ihn gibt.
    let shaftHead (sector: int) =
        if sector = Sector then shaftRing.Value |> Option.map (fun s -> s.Position) else None

    let inRing (sector: int) (p: Vec3) =
        match shaftHead sector with
        | Some c -> Vec3.distance p c < RingRange
        | None -> false

    /// Steht der Punkt in der Säule über dem Schacht?
    let inColumn (sector: int) (p: Vec3) =
        match (if sector = Sector then shaftRing.Value else None) with
        | Some s ->
            let l = localOf s p
            sqrt (l.X * l.X + l.Z * l.Z) < VentRadius && l.Y > -20.0 && l.Y < VentHeight
        | None -> false

    let private towerCore (s: Sight) = worldOf s (Vec3(0.0, 150.0, 0.0))
    let private cagePoint (s: Sight) = worldOf s (Vec3(0.0, 120.0, 0.0))

    let iced (sector: int) (p: Vec3) =
        sector = Sector
        && (match headframe.Value with Some s -> Vec3.distance p (towerCore s) < IceRange | None -> false)

    let atCages (sector: int) (p: Vec3) =
        sector = Sector
        && (match headframe.Value with Some s -> Vec3.distance p (cagePoint s) < CageRange | None -> false)

    let atSlipway (sector: int) (p: Vec3) =
        sector = Sector
        && (match anton.Value with Some s -> Vec3.distance p s.Position < SlipwayRange | None -> false)

    /// Bertas Sog: zur Mitte, an der Oberfläche am stärksten, an der Reichweite null.
    let bertaPull (sector: int) (p: Vec3) =
        if sector <> Sector then Vec3.zero
        else
            let toCentre = SectorFields.dickeBerta - p
            let d = Vec3.length toCentre
            let surface = d - SectorFields.BertaRadius
            if d < 1.0 || surface >= BertaReach then Vec3.zero
            else
                let k = max 0.0 (min 1.0 (1.0 - surface / BertaReach))
                toCentre * (BertaPullSpeed * k / d)

    /// Wirkende Zone mit Vorrang: die kleinsten, genauesten Bereiche zuerst.
    let zoneAt (sector: int) (p: Vec3) =
        if sector <> Sector then NoStructure
        elif onLine sector p then SignalLine
        elif inRing sector p || inColumn sector p then ShaftRing
        elif atSlipway sector p then Slipway
        elif nearLocker sector p then Locker
        else
            match crewAt sector p with
            | Some s -> RigCrew s.Name
            | None ->
                if iced sector p then IcedTower
                elif Vec3.lengthSq (bertaPull sector p) > 0.0 then BertaPull
                else NoStructure

    /// Meldung beim Einflug: Titel und Zeile; `time` für den Schichttakt.
    let notice (zone: StructureZone) (time: float) =
        let phase = ShiftClock.phase time
        let takt = sprintf "Schichtampel %s · noch %d s" (ShiftClock.phaseName phase) (int (ceil (ShiftClock.remaining time)))
        match zone with
        | RigCrew name ->
            let short = match name.IndexOf '»' with | -1 -> name | i -> name.Substring i
            "BOHRMANNSCHAFT · " + short.ToUpperInvariant(),
            "Die Fackel brennt: Langsam halten, die Mannschaft flickt die Hülle. Bei Rot ist sie in Deckung."
        | Locker ->
            "NOTSPIND · ALTE HOFFNUNG", "Kurz still halten: Der Spind wird jede Schicht neu bestückt."
        | SignalLine ->
            "SIGNALLEINE · LETZTE SCHICHT", "Bei Grün zieht die Leine in Laufrichtung der Lichter. " + takt
        | ShaftRing ->
            "SCHACHTATEM · SOHLE DREIZEHN", "Bei Gelb räumen, bei Rot bläst der Schacht und wirft Erz. " + takt
        | IcedTower ->
            "EISNEBEL · ZECHE NULL", "Reif auf der Hülle bremst. Im Turmkern hängen noch die alten Förderkörbe."
        | Slipway ->
            "HELLING · KUMPEL ANTON",
            sprintf "Titanschrott langsam abliefern: %d CR je Tonne, der Bau wächst mit." DeliverPrice
        | BertaPull ->
            "BERTAS SOG", "Der Brocken zieht. Wer sich treiben lässt, landet an der Abbauwand."
        | NoStructure -> "", ""

    // --- Zustand ----------------------------------------------------------------------

    let mutable private zone = NoStructure
    let mutable private lockerCycle = Int32.MinValue
    let mutable private lockerHold = 0.0
    let mutable private cageHold = 0.0
    let mutable private ventCycle = Int32.MinValue
    let mutable private hitCycle = Int32.MinValue
    let mutable private delivery = 0.0

    /// Neuer Lauf oder geladener Spielstand: flüchtige Zähler zurück, Baustufe aus den Merkern.
    let reset () =
        zone <- NoStructure
        lockerCycle <- Int32.MinValue
        lockerHold <- 0.0
        cageHold <- 0.0
        ventCycle <- Int32.MinValue
        hitCycle <- Int32.MinValue
        delivery <- 0.0
        ShiftClock.BuildStage <- stageFor (Discovery.mark BuildMark)

    let none = { Carry = Vec3.zero; Drag = 0.0; Repair = 0.0 }

    /// Ein Frame: `titanium` ist der Titanschrott im Frachtraum. Liefert die Wirkung aufs Schiff
    /// und die Ereignisse, deren Folgen (Zahlung, Fracht, Pickups, Schaden) der Aufrufer trägt.
    let update (sector: int) (position: Vec3) (velocity: Vec3) (time: float) (dt: float) (titanium: int) =
        ShiftClock.BuildStage <- stageFor (Discovery.mark BuildMark)
        if sector <> Sector then
            zone <- NoStructure
            none, []
        else
            let events = ResizeArray<StructureEvent>()
            let hovering = Vec3.length velocity < HoverSpeed
            let phase = ShiftClock.phase time
            let cycle = ShiftClock.cycleIndex time
            let now = zoneAt sector position
            if now <> zone && now <> NoStructure then events.Add(ZoneEntered now)
            zone <- now
            // Notspind: einmal je Schicht, nach kurzem Stillhalten.
            if nearLocker sector position && hovering && lockerCycle <> cycle then
                lockerHold <- lockerHold + dt
                if lockerHold >= LockerHold then
                    lockerCycle <- cycle
                    lockerHold <- 0.0
                    events.Add(LockerOpened position)
            else lockerHold <- 0.0
            // Schachtatem: Erz zu Beginn des Ausatmens, ein Treffer, wer in der Säule steht.
            if ShiftClock.venting time then
                match shaftHead sector with
                | Some head when ventCycle <> cycle ->
                    ventCycle <- cycle
                    if Vec3.distance position head < VentOreRange then events.Add(ShaftVented(head + Vec3(0.0, 60.0, 0.0)))
                | _ -> ()
                if inColumn sector position && hitCycle <> cycle then
                    hitCycle <- cycle
                    events.Add ShaftHit
            // Förderkörbe: einmal für immer.
            if atCages sector position && hovering && Discovery.mark CageMark = 0 then
                cageHold <- cageHold + dt
                if cageHold >= CageHold then
                    cageHold <- 0.0
                    Discovery.setMark CageMark 1
                    events.Add(CagesSalvaged position)
            else cageHold <- 0.0
            // Abliefern an der Helling, bis der Erzleichter fertig ist.
            let delivered = Discovery.mark BuildMark
            let before = stageFor delivered
            if atSlipway sector position && hovering && titanium > 0 && before < Stages.Length then
                delivery <- delivery + DeliverRate * dt
                if delivery >= 1.0 then
                    let tonnes = min titanium (int (floor delivery))
                    delivery <- delivery - float tonnes
                    let total = delivered + tonnes
                    Discovery.setMark BuildMark total
                    let after = stageFor total
                    ShiftClock.BuildStage <- after
                    events.Add(Delivered(tonnes, after, after > before))
            else delivery <- 0.0
            // Laufende Wirkung.
            let working = phase <> ShiftPhase.Red
            let atRig = (crewAt sector position).IsSome
            let crew = atRig || (atSlipway sector position && ShiftClock.BuildStage >= Stages.Length)
            // Am Bohrturm nimmt die Mannschaft das Schiff an die Leine: »Bertas Zahn« steht im Sog.
            let pull = if atRig then Vec3.zero else bertaPull sector position
            let effects =
                { Carry = lineCarry sector position time + pull
                  Drag = (if iced sector position then IceDrag else 0.0)
                  Repair = (if crew && working && hovering then RepairRate else 0.0) }
            effects, List.ofSeq events
