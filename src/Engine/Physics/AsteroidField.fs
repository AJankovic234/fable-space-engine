namespace SpaceEngine

open System
open Fable.Core

/// Asteroiden. Pro Asteroid:
/// [x, y, z, vx, vy, vz, Radius, Achse x, Achse y, Achse z, Drehrate, Phase, r, g, b, Lebenspunkte]
type AsteroidField =
    { Data: JS.Float32Array
      /// Mesh-Variante (0..Variants-1).
      Variant: JS.Uint8Array
      /// Ungeborgenes Erz: 0 = leer, 1 = tuerkis, 2 = bernsteinfarben.
      Ore: JS.Uint8Array
      Capacity: int
      mutable Count: int }

[<RequireQualifiedAccess>]
module AsteroidField =

    [<Literal>]
    let Stride = 16

    /// Anzahl unterschiedlicher Asteroiden-Meshes.
    [<Literal>]
    let Variants = 8

    let create (capacity: int) : AsteroidField =
        { Data = JS.Constructors.Float32Array.Create(capacity * Stride)
          Variant = JS.Constructors.Uint8Array.Create capacity
          Ore = JS.Constructors.Uint8Array.Create capacity
          Capacity = capacity
          Count = 0 }

    /// Fuegt einen Asteroiden hinzu; liefert false, wenn das Feld voll ist.
    let add
        (field: AsteroidField)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (radius: float)
        (ax: float)
        (ay: float)
        (az: float)
        (spin: float)
        (phase: float)
        (r: float)
        (g: float)
        (b: float)
        (variant: int)
        : bool =
        if field.Count >= field.Capacity then
            false
        else
            let o = field.Count * Stride
            let d = field.Data
            d.[o] <- float32 x
            d.[o + 1] <- float32 y
            d.[o + 2] <- float32 z
            d.[o + 3] <- float32 vx
            d.[o + 4] <- float32 vy
            d.[o + 5] <- float32 vz
            d.[o + 6] <- float32 radius
            d.[o + 7] <- float32 ax
            d.[o + 8] <- float32 ay
            d.[o + 9] <- float32 az
            d.[o + 10] <- float32 spin
            d.[o + 11] <- float32 phase
            d.[o + 12] <- float32 r
            d.[o + 13] <- float32 g
            d.[o + 14] <- float32 b
            d.[o + 15] <- float32 (radius * Combat.AsteroidHpPerRadius)
            field.Variant.[field.Count] <- byte variant
            // Bruchstuecke und andere nachtraegliche Steine erzeugen kein neues Erz.
            field.Ore.[field.Count] <- 0uy
            field.Count <- field.Count + 1
            true

    let remove (field: AsteroidField) (index: int) =
        let last = field.Count - 1

        if index <> last then
            let d = field.Data
            let src = last * Stride
            let dst = index * Stride

            for k in 0 .. Stride - 1 do
                d.[dst + k] <- d.[src + k]

            field.Variant.[index] <- field.Variant.[last]
            field.Ore.[index] <- field.Ore.[last]

        field.Count <- last

    /// Hält Anflugkorridor, Sprungtore und Relikt des angegebenen Sektors frei.
    let clearDockingArea sectorIndex cruiserPresent (field: AsteroidField) =
        let sector = Universe.sectorByIndex sectorIndex
        let outpost = sector.Outpost
        let archive = RelicArchive.position outpost.Position sectorIndex
        let works = outpost.Position + StationMeshes.worksCenter
        let worksRadius = StationMeshes.worksRadius outpost.Kind
        let serviceSite = PortWork.center sectorIndex
        let facilities = Habitats.inSector sectorIndex
        let wrecks = WreckFields.forSector sectorIndex
        let mutable i = 0
        while i < field.Count do
            let o = i * Stride
            let radius = float field.Data.[o+6]
            let point = Vec3(float field.Data.[o], float field.Data.[o+1], float field.Data.[o+2])
            let inArrivalLane = abs (point.X-outpost.Position.X) < 40.0 + radius && abs (point.Y-outpost.Position.Y) < 40.0 + radius && point.Z > outpost.Position.Z && point.Z < outpost.Position.Z+720.0
            let inCustomsLane =
                if not cruiserPresent then false
                else
                    let d = point - CapitalFlight.position
                    let e = CapitalFlight.extent
                    abs d.X < e.X + 16.0 + radius && abs d.Y < e.Y + 14.0 + radius && d.Z > -e.Z - 8.0 - radius && d.Z < 475.0 + radius
            let nearGate =
                sector.Gates |> Array.exists (fun gate -> Vec3.distance point gate.Position < gate.TriggerRadius + radius + 24.0)
            let inStation = Vec3.distance point works < worksRadius + radius + 6.0 || Vec3.distance point outpost.Position < outpost.DockRadius + radius + 25.0
            let nearWreck = wrecks |> Array.exists (fun wreck -> Vec3.distance point wreck.Position < WreckFields.SalvageRange + radius + 18.0)
            let nearFacility =
                facilities |> Array.exists (fun s -> Vec3.distance point s.Position < s.Radius + radius + 35.)
            if inArrivalLane || inCustomsLane || nearGate || inStation || nearFacility || nearWreck || Vec3.distance point archive < radius + 60.0 || Vec3.distance point serviceSite < radius + 100.0 then
                remove field i
            else i <- i + 1

    /// Erzeugt das Startfeld: ein dichtes, durchfliegbares Feld vor dem Startpunkt
    /// und einen flachen Guertel um den Ursprung. Nur beim Setup/Neustart aufrufen.
    let private generateBelt (field: AsteroidField) (rng: Rng) count oreChance =
        field.Count <- 0

        for i in 0 .. count - 1 do
            let nearField = i < 90

            // Groesse: viele kleine Brocken, wenige Riesen (Riesen nur im Guertel)
            let radius =
                if i < 3 then
                    9.0 + float i * 1.5
                elif nearField then
                    2.0 + 13.0 * Math.Pow(rng.NextFloat(), 2.0)
                elif rng.NextFloat() < 0.04 then
                    rng.Range(50.0, 90.0)
                else
                    2.0 + 30.0 * Math.Pow(rng.NextFloat(), 2.5)

            let mutable position =
                // Drei gut erreichbare Vorkommen erklaeren Bergbau direkt im Startgebiet.
                if i < 3 then
                    Vec3((float i - 1.0) * 34.0, float (i % 2) * 18.0 - 6.0, -130.0 - float i * 45.0)
                elif nearField then
                    Vec3(0.0, 0.0, -240.0) + rng.UnitVector() * rng.Range(50.0, 300.0)
                else
                    let angle = rng.Range(0.0, 2.0 * Math.PI)
                    let distance = 60.0 + 890.0 * sqrt (rng.NextFloat())
                    let height = (rng.NextFloat() + rng.NextFloat() - 1.0) * 130.0
                    Vec3(cos angle * distance, height, sin angle * distance)

            // Startbereich des Spielers freihalten
            let clearance = 45.0 + radius

            if Vec3.length position < clearance then
                position <- Vec3.normalize (position + Vec3(0.01, 0.0, 0.0)) * (clearance + 10.0)

            let axis = rng.UnitVector()
            let shade = rng.Range(0.36, 0.62)
            let bluish = rng.NextFloat() < 0.3

            let added =
                add
                    field
                    position.X
                    position.Y
                    position.Z
                    0.0
                    0.0
                    0.0
                    radius
                    axis.X
                    axis.Y
                    axis.Z
                    // Grosse Brocken drehen sich langsamer
                    (rng.Range(0.05, 0.5) * 6.0 / (4.0 + radius))
                    (rng.Range(0.0, 2.0 * Math.PI))
                    (if bluish then shade * 0.88 else shade)
                    (if bluish then shade * 0.94 else shade * 0.93)
                    (if bluish then shade else shade * 0.84)
                    (i % Variants)

            if added && (i < 3 || rng.NextFloat() < oreChance) then
                field.Ore.[field.Count - 1] <- if i % 3 = 1 then 2uy else 1uy

    let generate field rng count = generateBelt field rng count 0.25

    let generateForSector (field: AsteroidField) rng count (sector: SectorDef) =
        let density = min field.Capacity (int (round (float count * sector.AsteroidDensity)))
        generateBelt field rng density sector.OreRichness

    /// Bewegt driftende Asteroiden (Bruchstuecke); die Drift klingt langsam ab.
    let update (field: AsteroidField) (dt: float) =
        let d = field.Data
        let damping = exp (-0.35 * dt)

        for i in 0 .. field.Count - 1 do
            let o = i * Stride
            let vx = float d.[o + 3]
            let vy = float d.[o + 4]
            let vz = float d.[o + 5]

            if vx <> 0.0 || vy <> 0.0 || vz <> 0.0 then
                d.[o] <- float32 (float d.[o] + vx * dt)
                d.[o + 1] <- float32 (float d.[o + 1] + vy * dt)
                d.[o + 2] <- float32 (float d.[o + 2] + vz * dt)
                d.[o + 3] <- float32 (vx * damping)
                d.[o + 4] <- float32 (vy * damping)
                d.[o + 5] <- float32 (vz * damping)

    /// Sucht den Asteroiden, der einem Schiff auf seinem Kurs am gefaehrlichsten wird
    /// (fuer die Ausweichlogik der KI). (px..pz) = Position, (fx..fz) = normalisierte
    /// Flugrichtung. Liefert die Dringlichkeit 0..1 und schreibt die normalisierte
    /// Ausweichrichtung (quer zum Kurs, weg vom Hindernis) nach out[0..2].
    let findThreat
        (field: AsteroidField)
        (px: float)
        (py: float)
        (pz: float)
        (fx: float)
        (fy: float)
        (fz: float)
        (lookAhead: float)
        (margin: float)
        (out: JS.Float32Array)
        : float =
        let d = field.Data
        let mutable best = 0.0
        let mutable bx = 0.0
        let mutable by = 0.0
        let mutable bz = 0.0

        for i in 0 .. field.Count - 1 do
            let o = i * Stride
            let dx = float d.[o] - px
            let dy = float d.[o + 1] - py
            let dz = float d.[o + 2] - pz
            let safe = float d.[o + 6] + margin
            // Abstand entlang des Kurses bis zum naechsten Punkt am Asteroiden
            let along = dx * fx + dy * fy + dz * fz

            if along > -safe && along < lookAhead + safe then
                // Seitlicher Versatz des Asteroidenmittelpunkts zur Kurslinie
                let lx = dx - fx * along
                let ly = dy - fy * along
                let lz = dz - fz * along
                let lateralSq = lx * lx + ly * ly + lz * lz

                if lateralSq < safe * safe then
                    // Je naeher und je zentraler, desto dringlicher
                    let closeness = 1.0 - Math.Max(0.0, along - safe) / lookAhead
                    let centered = 1.0 - sqrt lateralSq / safe
                    let urgency = closeness * (0.35 + 0.65 * centered)

                    if urgency > best then
                        best <- urgency
                        let lateral = sqrt lateralSq

                        if lateral > 1e-3 then
                            bx <- -lx / lateral
                            by <- -ly / lateral
                            bz <- -lz / lateral
                        else
                            // Genau auf Kollisionskurs: irgendeine Querrichtung waehlen
                            let cx = fy * 0.0 - fz * 1.0
                            let cy = fz * 0.0 - fx * 0.0
                            let cz = fx * 1.0 - fy * 0.0
                            let cl = sqrt (cx * cx + cy * cy + cz * cz)

                            if cl > 1e-3 then
                                bx <- cx / cl
                                by <- cy / cl
                                bz <- cz / cl
                            else
                                bx <- 1.0
                                by <- 0.0
                                bz <- 0.0

        out.[0] <- float32 bx
        out.[1] <- float32 by
        out.[2] <- float32 bz
        best
