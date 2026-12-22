namespace SpaceEngine

open System

// =====================================================================================
//  SectorSights.fs  -  Sehenswürdigkeiten und Betrieb draußen im Sektor (Handelsflug)
//
//  Zwischen Tor und Station war der Raum leer: Felsen, sonst nichts. Jeder Sektor
//  bekommt jetzt eigene Bauwerke an seinen Einsatzorten, die man mit ihren
//  Leuchtfeuern schon von weitem sieht (Bohrtürme, die zwölf Notbojen, Rumpfskelette,
//  Horchgitter, Abwehrplattformen, ein Komet, ein zerbrochener Kreuzer, Zollbaken,
//  Schlackemasten). In den Erznestern arbeiten Schürferschiffe mit Bohrstrahlen.
//  Nur Darstellung: keine Kollision, kein Spielstand.
// =====================================================================================

type SightPart =
    | Rig = 0
    | Buoy = 1
    | Dish = 2
    | Skeleton = 3
    | Platform = 4
    | CometCore = 5
    | CruiserHalf = 6
    | Pylon = 7
    | Planetoid = 8
    | Headframe = 9
    | OreCamp = 10
    | RingBuoy = 11
    | Cable = 12
    | ShaftHead = 13
    | CruiserStern = 14
    | Debris = 15
    | Container = 16
    | Gasometer = 17
    | CoolSail = 18
    | FilterWall = 19
    | BunkBlock = 20
    | Crucible = 21

type Beacon =
    { Offset: Vec3
      Color: Vec3
      Size: float
      /// Blinkperiode in Sekunden (0 = ruhiges Licht) und Phasenversatz 0..1.
      Period: float
      Phase: float }

type Sight =
    { Name: string
      Position: Vec3
      Rotation: Quat
      Parts: (SightPart * Vec3 * Quat * float)[]
      Beacons: Beacon[]
      /// Radius für Sichtprüfung und HUD.
      Radius: float
      /// Kometenschweif (Richtung, Länge) oder keiner.
      Tail: (Vec3 * float) option }

/// Ein Schürferschiff an einem Erznest: hängt vor einem Felsen und bohrt.
type Miner =
    { mutable Rock: Vec3
      mutable RockRadius: float
      mutable Position: Vec3
      mutable Rotation: Quat
      mutable Busy: bool
      Nest: int
      Slot: int }

[<RequireQualifiedAccess>]
module SectorSights =
    let private v x y z = Vec3(x, y, z)
    let private tau = 2.0 * Math.PI
    let private yaw a = Quat.fromAxisAngle Vec3.up a

    // ---------------------------------------------------------------------------------
    //  Meshes

    let private steel = MeshColor.rgb 0.16 0.18 0.2
    let private darkSteel = MeshColor.rgb 0.07 0.08 0.09
    let private rust = MeshColor.rgb 0.36 0.16 0.07
    let private paint = MeshColor.rgb 0.5 0.27 0.05
    let private ivory = MeshColor.rgb 0.42 0.41 0.37
    let private rock = MeshColor.rgb 0.24 0.21 0.18
    let private lamp = MeshColor.glow 1.0 0.55 0.15 0.95
    let private ion = MeshColor.glow 0.3 0.85 1.0 0.9
    let private ember = MeshColor.glow 1.0 0.32 0.06 0.95

    let private beam b a c w color = ProceduralMeshes.beam b a c w color

    /// Zylinder (n-Eck) zwischen zwei Punkten.
    let private tube (b: MeshBuilder) (a: Vec3) (c: Vec3) radius n color =
        let axis = Vec3.normalize (c - a)
        let reference = if abs axis.Y > 0.9 then Vec3.unitX else Vec3.unitY
        let right = Vec3.normalize (Vec3.cross axis reference)
        let up = Vec3.cross axis right
        let ring (p: Vec3) r = Array.init n (fun i -> let t = tau * float i / float n in p + right * (cos t * r) + up * (sin t * r))
        b.Loft([| ring a radius; ring c radius |], true, true, color)

    /// Unregelmäßiger Felsklumpen (für Fundamente und den Kometenkern).
    let private lump (b: MeshBuilder) (center: Vec3) radius seed color =
        let rng = Rng(seed)
        let rows = 7
        let rings =
            Array.init rows (fun j ->
                let lat = Math.PI * (float j + 0.5) / float rows - Math.PI / 2.0
                Array.init 10 (fun i ->
                    let lon = tau * float i / 10.0
                    let r = radius * rng.Range(0.82, 1.12)
                    center + v (cos lat * cos lon * r) (sin lat * r) (cos lat * sin lon * r)))
        b.Loft(rings, true, true, color)

    /// Bohrturm auf einem Felsbrocken: Bohrdeck mit Warnkante, Gittermast mit Kreuzverbänden,
    /// Kronenblock und hängendem Flaschenzug, Rohrlager, Spülungstanks, Hebewerkhaus, Kran und Fackelausleger.
    let private rig () =
        let b = MeshBuilder()
        let warn = MeshColor.rgb 0.62 0.48 0.06
        let tank = MeshColor.rgb 0.30 0.32 0.30
        let window = MeshColor.glow 1.0 0.78 0.45 0.7
        lump b (v 0.0 -24.0 0.0) 26.0 4411 rock
        lump b (v 9.0 -36.0 7.0) 15.0 4417 rock
        // Deck und Warnkante; vier Ankerbeine greifen schräg in den Fels.
        b.Box(v 0.0 0.0 0.0, v 22.0 2.5 22.0, steel)
        b.Box(v 0.0 2.8 0.0, v 20.0 0.4 20.0, darkSteel)
        for k in 0 .. 9 do
            let t = -19.0 + float k * 4.2
            for edge in [ -21.6; 21.6 ] do
                let c = if k % 2 = 0 then warn else darkSteel
                b.Box(v t 2.9 edge, v 1.05 0.35 0.45, c)
                b.Box(v edge 2.9 t, v 0.45 0.35 1.05, c)
        for sx in [ -1.0; 1.0 ] do
            for sz in [ -1.0; 1.0 ] do
                beam b (v (sx * 20.0) -2.0 (sz * 20.0)) (v (sx * 13.0) -22.0 (sz * 13.0)) 0.9 rust
        // Bohrbühne als Unterbau unter dem Mast, mit Treppe.
        b.Box(v 0.0 6.5 0.0, v 9.5 3.5 9.5, darkSteel)
        for k in 0 .. 5 do b.Box(v (10.6 + float k * 1.3) (9.0 - float k * 1.1) 4.0, v 0.65 0.15 1.4, steel)
        // Gittermast: Eckstiele, Riegel und Kreuzverbände auf allen vier Seiten.
        let corner sx sz h = v (sx * (8.0 - 5.0 * h / 65.0)) (10.0 + h) (sz * (8.0 - 5.0 * h / 65.0))
        let sides = [ (-1.0, -1.0), (1.0, -1.0); (1.0, -1.0), (1.0, 1.0); (1.0, 1.0), (-1.0, 1.0); (-1.0, 1.0), (-1.0, -1.0) ]
        for sx in [ -1.0; 1.0 ] do
            for sz in [ -1.0; 1.0 ] do
                beam b (corner sx sz 0.0) (corner sx sz 56.0) 0.85 rust
        let levels = [| 0.0; 11.0; 22.0; 33.0; 44.0; 56.0 |]
        for k in 1 .. levels.Length - 1 do
            let lo, hi = levels.[k - 1], levels.[k]
            for (ax, az), (bx, bz) in sides do
                beam b (corner ax az hi) (corner bx bz hi) 0.45 rust
                beam b (corner ax az lo) (corner bx bz hi) 0.22 steel
                beam b (corner bx bz lo) (corner ax az hi) 0.22 steel
        // Kronenblock mit Seilscheibe und Arbeitsbühne.
        b.Box(v 0.0 67.0 0.0, v 4.6 1.2 4.6, darkSteel)
        b.Box(v 0.0 69.0 0.0, v 2.4 1.0 2.4, paint)
        tube b (v -1.2 70.6 0.0) (v 1.2 70.6 0.0) 2.0 12 steel
        // Flaschenzug auf halber Höhe, Seile nach oben, Haken nach unten.
        for dx in [ -0.7; 0.7 ] do beam b (v dx 68.0 0.0) (v dx 41.0 0.0) 0.08 darkSteel
        b.Box(v 0.0 39.0 0.0, v 1.6 2.4 1.2, warn)
        beam b (v 0.0 36.6 0.0) (v 0.0 34.0 0.0) 0.35 darkSteel
        b.Box(v 0.6 33.4 0.0, v 0.7 0.35 0.3, darkSteel)
        // Bohrgestänge vom Drehtisch bis in den Fels.
        tube b (v 0.0 33.0 0.0) (v 0.0 -48.0 0.0) 1.2 8 steel
        tube b (v 0.0 11.0 0.0) (v 0.0 9.6 0.0) 3.4 10 paint
        tube b (v 0.0 -40.0 0.0) (v 0.0 -50.0 0.0) 3.2 8 paint
        // Rohrlager: gestapelte Bohrrohre zwischen Rungen.
        for row in 0 .. 2 do
            for k in 0 .. 3 - row do
                let y = 3.9 + float row * 1.4
                let z = -16.0 + float k * 1.45 + float row * 0.72
                tube b (v 6.0 y z) (v 19.0 y z) 0.65 6 (if (row + k) % 3 = 0 then rust else steel)
        for x in [ 7.0; 12.5; 18.0 ] do
            beam b (v x 3.0 -17.2) (v x 8.2 -17.2) 0.25 paint
            beam b (v x 3.0 -10.0) (v x 8.2 -10.0) 0.25 paint
        // Spülungstanks.
        for x, z in [ 12.0, 13.0; 17.5, 13.0 ] do
            tube b (v x 3.0 z) (v x 11.0 z) 2.4 10 tank
            tube b (v x 11.0 z) (v x 11.6 z) 1.6 10 darkSteel
        beam b (v 12.0 10.0 13.0) (v 3.0 9.0 3.0) 0.3 steel
        // Hebewerkhaus mit Fensterband und Dachaufbau.
        b.Box(v -13.0 8.0 -11.0, v 6.0 5.0 6.0, ivory)
        b.Box(v -13.0 13.4 -11.0, v 6.4 0.4 6.4, darkSteel)
        b.Box(v -13.0 9.5 -4.9, v 4.5 0.8 0.15, window)
        b.Box(v -6.9 9.5 -11.0, v 0.15 0.8 3.5, window)
        b.Box(v -15.0 15.0 -12.0, v 1.5 1.2 1.5, steel)
        tube b (v -10.0 13.8 -14.0) (v -10.0 20.0 -14.0) 0.5 6 darkSteel
        // Kran mit Ausleger und Last.
        beam b (v 0.0 52.0 0.0) (v 36.0 54.0 0.0) 1.0 paint
        beam b (v -12.0 52.0 0.0) (v 0.0 52.0 0.0) 1.0 paint
        b.Box(v -14.0 52.0 0.0, v 3.0 3.0 3.0, darkSteel)
        beam b (v 34.0 53.0 0.0) (v 34.0 30.0 0.0) 0.2 darkSteel
        b.Box(v 34.0 28.0 0.0, v 3.0 2.5 3.0, ivory)
        // Fackelausleger: Gitterträger schräg hinaus, an der Spitze der Brennerkopf.
        let root, tip = v -18.0 4.0 17.0, v -31.0 13.0 28.0
        for dy, dz in [ 0.0, -1.2; 0.0, 1.2; 1.8, 0.0 ] do beam b (root + v 0.0 dy dz) (tip + v 0.0 dy dz) 0.28 rust
        for k in 1 .. 5 do
            let p = Vec3.lerp root tip (float k / 6.0)
            beam b (p + v 0.0 0.0 -1.2) (p + v 0.0 1.8 0.0) 0.14 steel
            beam b (p + v 0.0 1.8 0.0) (p + v 0.0 0.0 1.2) 0.14 steel
        tube b (tip + v 0.0 0.9 0.0) (tip + v -1.0 3.2 0.9) 0.7 8 darkSteel
        // Flutlichter am Mast und das Topplicht.
        for sx, sz, h in [ 1.0, 1.0, 22.0; -1.0, -1.0, 22.0; 1.0, -1.0, 44.0; -1.0, 1.0, 44.0 ] do
            b.Box(corner sx sz h + v (sx * 1.0) 0.0 (sz * 1.0), v 0.9 0.6 0.9, lamp)
        b.Box(v 0.0 72.0 0.0, v 1.3 1.3 1.3, lamp)
        b.Build()

    /// Große Markierungsboje (Endmaßstab, rund 15 m): Schwimmkörper mit Warnstreifen, Ballastspiere,
    /// Mast mit Radarreflektor und Solarflügeln, Laternenkäfig und Toppzeichen.
    let private ringBuoy () =
        let b = MeshBuilder()
        let warn = MeshColor.rgb 0.62 0.32 0.05
        let solar = MeshColor.metal 0.05 0.09 0.16
        let glass = MeshColor.glow 1.0 0.92 0.75 0.9
        let ring y r = ProceduralMeshes.ring (12, 0.0, 0.0, 0.0, r, r) |> Array.map (fun p -> v p.X y p.Y)
        b.Loft([| ring -2.4 1.0; ring -1.4 2.6; ring 1.2 2.6; ring 2.2 1.3 |], true, true, warn)
        b.Loft([| ring -0.4 2.66; ring 0.5 2.66 |], false, false, ivory)
        b.Loft([| ring 1.0 2.62; ring 1.25 2.62 |], false, false, darkSteel)
        tube b (v 0.0 -2.2 0.0) (v 0.0 -9.0 0.0) 0.38 6 steel
        b.Box(v 0.0 -9.6 0.0, v 0.9 0.7 0.9, darkSteel)
        tube b (v 0.0 2.0 0.0) (v 0.0 11.2 0.0) 0.3 6 steel
        for k in 0 .. 2 do
            let a = tau * float k / 3.0
            beam b (v (cos a * 1.1) 2.0 (sin a * 1.1)) (v 0.0 7.0 0.0) 0.1 steel
        // Radarreflektor aus drei gekreuzten Platten.
        b.Box(v 0.0 8.4 0.0, v 0.9 0.9 0.05, steel)
        b.Box(v 0.0 8.4 0.0, v 0.05 0.9 0.9, steel)
        b.Box(v 0.0 8.4 0.0, v 0.9 0.05 0.9, steel)
        for side in [ -1.0; 1.0 ] do
            b.Slab([| v (side * 0.3) 5.0 -0.8; v (side * 2.6) 5.6 -0.8; v (side * 2.6) 5.6 0.8; v (side * 0.3) 5.0 0.8 |],
                [| 0.05; 0.05; 0.05; 0.05 |], Vec3.normalize (v (-side * 0.25) 1.0 0.0), solar)
        // Laternenkäfig und doppeltes Toppzeichen.
        b.Box(v 0.0 11.4 0.0, v 0.9 0.2 0.9, darkSteel)
        b.Loft([| ring 11.6 0.55; ring 12.6 0.55 |], false, false, glass)
        b.Box(v 0.0 12.8 0.0, v 0.8 0.2 0.8, darkSteel)
        for dx, dz in [ -0.75, -0.75; 0.75, -0.75; 0.75, 0.75; -0.75, 0.75 ] do beam b (v dx 11.6 dz) (v dx 12.6 dz) 0.06 darkSteel
        tube b (v 0.0 13.0 0.0) (v 0.0 13.8 0.0) 0.12 5 steel
        b.Loft([| ring 13.8 0.1; ring 14.6 1.0; ring 15.4 0.1 |], true, true, warn)
        b.Loft([| ring 15.4 0.1; ring 16.2 1.0; ring 17.0 0.1 |], true, true, darkSteel)
        b.Build()

    [<Literal>]
    let private CableLength = 57.0

    /// Sperrkette zwischen zwei Bojen, entlang -Z, durchhängend und mit Schwimmern besetzt.
    let private cable () =
        let b = MeshBuilder()
        let point t = v 0.0 (-4.5 * 4.0 * t * (1.0 - t)) (-CableLength * t)
        let links = 14
        for k in 0 .. links - 1 do
            beam b (point (float k / float links)) (point (float (k + 1) / float links)) 0.16 darkSteel
            if k % 2 = 1 then b.Box(point (float k / float links) + v 0.0 0.2 0.0, v 0.55 0.55 0.75, (if k % 4 = 1 then paint else ivory))
        b.Build()

    /// Schachtkopf »Sohle Dreizehn«: ein Felspfropfen mit gemauertem Kragen, halb weggerissenem Gitterdeckel,
    /// Glut aus der Tiefe und einer Leuchttafel mit der Dreizehn.
    let private shaftHead () =
        let b = MeshBuilder()
        let warn = MeshColor.rgb 0.62 0.48 0.06
        let deep = MeshColor.glow 1.0 0.48 0.12 0.75
        let sign = MeshColor.glow 1.0 0.18 0.06 0.95
        let ring y r = ProceduralMeshes.ring (20, 0.0, 0.0, 0.0, r, r) |> Array.map (fun p -> v p.X y p.Y)
        lump b (v 0.0 -20.0 0.0) 31.0 6131 rock
        b.Loft([| ring -3.0 27.0; ring 4.0 26.0; ring 4.0 20.0; ring -9.0 20.0 |], false, false, steel)
        b.Loft([| ring -9.0 20.0; ring -9.0 0.5 |], false, false, darkSteel)
        b.Loft([| ring -8.6 18.0; ring -8.6 0.5 |], false, false, deep)
        for k in 0 .. 19 do
            if k % 2 = 0 then
                let a = tau * (float k + 0.5) / 20.0
                b.Box(v (cos a * 23.0) 4.2 (sin a * 23.0), v 1.6 0.25 1.6, warn)
        // Gitterdeckel: einige Träger fehlen, zwei hängen schräg in den Schacht.
        for k in -4 .. 4 do
            let x = float k * 4.2
            let half = sqrt (max 0.0 (400.0 - x * x))
            if k = -1 || k = 2 then beam b (v x 3.6 -half) (v (x + 2.0) -5.0 (half * 0.2)) 0.4 rust
            elif k <> 0 then beam b (v x 3.6 -half) (v x 3.6 half) 0.4 rust
        beam b (v -20.0 3.9 0.0) (v 20.0 3.9 0.0) 0.5 rust
        // Laternenmasten auf dem Kragen.
        for k in 0 .. 3 do
            let a = tau * float k / 4.0 + 0.4
            let p = v (cos a * 23.0) 4.0 (sin a * 23.0)
            beam b p (p + v 0.0 12.0 0.0) 0.3 steel
            b.Box(p + v 0.0 12.6 0.0, v 0.9 0.6 0.9, lamp)
        // Leuchttafel »13« auf zwei Stützen, beidseitig beschriftet.
        for x in [ -7.0; 7.0 ] do beam b (v x 4.0 -23.0) (v x 9.0 -23.0) 0.4 steel
        b.Box(v 0.0 13.5 -23.0, v 9.5 5.0 0.3, darkSteel)
        let seg (cx: float) (cy: float) (horizontal: bool) =
            for z in [ -23.5; -22.5 ] do
                b.Box(v cx cy z, (if horizontal then v 1.6 0.35 0.2 else v 0.35 1.4 0.2), sign)
        let digit cx (on: string) =
            let cy = 13.5
            for ch in on do
                match ch with
                | 'a' -> seg cx (cy + 3.0) true
                | 'b' -> seg (cx + 1.9) (cy + 1.5) false
                | 'c' -> seg (cx + 1.9) (cy - 1.5) false
                | 'd' -> seg cx (cy - 3.0) true
                | 'e' -> seg (cx - 1.9) (cy - 1.5) false
                | 'f' -> seg (cx - 1.9) (cy + 1.5) false
                | _ -> seg cx cy true
        digit -3.4 "bc"
        digit 3.4 "abcdg"
        b.Build()

    let private dish () =
        let b = MeshBuilder()
        b.Box(v 0.0 -22.0 0.0, v 4.0 1.5 4.0, darkSteel)
        tube b (v 0.0 -21.0 0.0) (v 0.0 -1.0 0.0) 0.9 6 steel
        let ring y r = ProceduralMeshes.ring (16, 0.0, 0.0, 0.0, r, r) |> Array.map (fun p -> v p.X y p.Y)
        // Flache Schüssel, Öffnung nach oben.
        b.Loft([| ring 0.0 2.0; ring 2.2 8.0; ring 4.0 13.0; ring 4.6 14.0 |], true, false, ivory)
        b.Loft([| ring 4.5 14.0; ring 2.0 8.5; ring -0.2 2.2 |], false, true, darkSteel)
        for i in 0 .. 2 do
            let a = tau * float i / 3.0
            beam b (v (cos a * 12.0) 4.4 (sin a * 12.0)) (v 0.0 13.0 0.0) 0.22 steel
        b.Box(v 0.0 13.5 0.0, v 0.9 0.9 0.9, ion)
        b.Build()

    /// Rumpfgerippe eines Erzleichters: Kiel mit Steven, Spanten in Rumpfform mit Decksbalken und
    /// Längsstringern, beplanktes Heck mit Lücken, zwei Laderaumschotten, leere Triebwerksrahmen,
    /// Gerüst an der Flanke und ein Portalkran mit Laufkatze und hängender Platte.
    let private skeleton () =
        let b = MeshBuilder()
        let warn = MeshColor.rgb 0.62 0.48 0.06
        let hull = MeshColor.rgb 0.3 0.29 0.26
        // Breite des Spants bei z: spitz am Bug, leicht eingezogen am Heck.
        let width (z: float) =
            let s = (z + 62.0) / 122.0
            22.0 * min 1.0 (Math.Pow(max 0.05 (s / 0.32), 0.6)) * (1.0 - 0.12 * max 0.0 (s - 0.75) / 0.25)
        let arc = 10
        let point (z: float) i =
            let a = Math.PI * (1.0 + float i / float arc)
            let w = width z
            v (cos a * w) (sin a * 18.0) z
        let top (z: float) side = v (side * width z * 0.94) 8.0 z
        let ribs = [| for k in 0 .. 11 -> -55.0 + float k * 10.0 |]
        // Kiel als Kastenträger mit zwei Gurten, Vorsteven bis über die Decksebene.
        b.Box(v 0.0 -19.2 0.0, v 1.6 1.4 58.0, steel)
        for x in [ -2.4; 2.4 ] do beam b (v x -18.0 -56.0) (v x -18.0 58.0) 0.35 darkSteel
        let stem = [| v 0.0 -19.0 -57.0; v 0.0 -14.0 -64.0; v 0.0 -5.0 -69.0; v 0.0 4.0 -71.5; v 0.0 9.0 -72.0 |]
        for i in 0 .. stem.Length - 2 do beam b stem.[i] stem.[i + 1] 1.0 paint
        for k, z in Array.indexed ribs do
            let c = if k % 3 = 0 then paint else rust
            // Spant 6 ist nur halb gesetzt.
            let last = if k = 6 then arc / 2 else arc
            for i in 0 .. last - 1 do beam b (point z i) (point z (i + 1)) 0.85 c
            beam b (point z 0) (top z -1.0) 0.7 c
            if k <> 6 then beam b (point z arc) (top z 1.0) 0.7 c
            if k % 2 = 0 && k <> 6 then
                beam b (top z -1.0) (top z 1.0) 0.5 steel
                b.Box(v 0.0 8.0 z, v 1.2 0.8 1.2, darkSteel)
            // Bodenwrange zwischen Spant und Kiel.
            beam b (point z (arc / 2 - 2)) (point z (arc / 2 + 2)) 0.4 darkSteel
        // Längsstringer und Schergang.
        for k in 0 .. ribs.Length - 2 do
            let z0, z1 = ribs.[k], ribs.[k + 1]
            for i in [ 1; 3; 7; 9 ] do beam b (point z0 i) (point z1 i) 0.35 steel
            for side in [ -1.0; 1.0 ] do beam b (top z0 side) (top z1 side) 0.45 rust
        // Außenhaut am Heck (Spanten 8 bis 11), mit herausgefallenen Platten.
        for k in 8 .. ribs.Length - 2 do
            let z0, z1 = ribs.[k], ribs.[k + 1]
            for i in 0 .. arc - 1 do
                if (k * 7 + i * 3) % 5 <> 0 then
                    let p = [| point z0 i; point z1 i; point z1 (i + 1); point z0 (i + 1) |]
                    let mid = (p.[0] + p.[2]) * 0.5
                    let n = Vec3.normalize (v mid.X (mid.Y + 2.0) 0.0)
                    b.Slab(p |> Array.map (fun q -> q + n * 0.6), [| 0.2; 0.2; 0.2; 0.2 |], n, (if (i + k) % 4 = 0 then darkSteel else hull))
        // Zwei Laderaumschotte aus Plattenstreifen, mit offener Luke.
        for z in [ -15.0; 15.0 ] do
            for j in 0 .. 7 do
                let y = -16.5 + float j * 3.0
                if j <> 4 then
                    let hw = width z * (if y < 0.0 then sqrt (max 0.0 (1.0 - (y / 18.0) ** 2.0)) else 0.94) - 0.8
                    b.Box(v 0.0 y z, v hw 1.3 0.25, if j % 3 = 0 then warn else hull)
        // Heckspiegel mit zwei leeren Triebwerksrahmen.
        for side in [ -1.0; 1.0 ] do
            let c = v (side * 8.0) -5.0 59.0
            let ring = Array.init 8 (fun i -> let a = tau * float i / 8.0 in c + v (cos a * 5.0) (sin a * 5.0) 0.0)
            for i in 0 .. 7 do
                beam b ring.[i] ring.[(i + 1) % 8] 0.5 darkSteel
                if i % 2 = 0 then beam b ring.[i] (ring.[i] + v 0.0 0.0 -6.0) 0.3 steel
        // Gerüst an der Backbordflanke: Stiele, Laufstege, Leitern.
        for k in 0 .. 4 do
            let z = -32.0 + float k * 10.0
            beam b (v -27.0 -20.0 z) (v -27.0 12.0 z) 0.3 steel
            beam b (v -24.0 -20.0 z) (v -24.0 12.0 z) 0.3 steel
            if k < 4 then
                for y in [ -10.0; 0.0; 10.0 ] do
                    b.Box(v -25.5 y (z + 5.0), v 1.6 0.15 5.0, warn)
                beam b (v -27.0 -20.0 z) (v -27.0 12.0 (z + 10.0)) 0.12 rust
        // Portalkran über dem Bug: Gitterstützen, doppelter Brückenträger, Laufkatze, Seil und Platte.
        for x in [ -31.0; 31.0 ] do
            for dz in [ -2.0; 2.0 ] do beam b (v x -22.0 (-55.0 + dz)) (v x 26.0 (-55.0 + dz)) 0.8 paint
            for j in 0 .. 5 do
                let y = -22.0 + float j * 8.0
                beam b (v x y -57.0) (v x (y + 8.0) -53.0) 0.25 paint
            b.Box(v x -22.5 -55.0, v 2.0 1.0 4.0, darkSteel)
        for dz in [ -1.6; 1.6 ] do beam b (v -32.0 26.0 (-55.0 + dz)) (v 32.0 26.0 (-55.0 + dz)) 1.0 paint
        for k in 0 .. 7 do b.Box(v (-28.0 + float k * 8.0) 27.2 -55.0, v 0.6 0.2 1.8, warn)
        b.Box(v 8.0 24.4 -55.0, v 3.0 1.6 2.6, darkSteel)
        for dx in [ -0.8; 0.8 ] do beam b (v (8.0 + dx) 23.0 -55.0) (v (8.0 + dx) 4.0 -55.0) 0.08 darkSteel
        b.Box(v 8.0 3.4 -55.0, v 1.2 0.6 1.2, warn)
        b.Box(v 8.0 1.4 -55.0, v 9.0 0.4 5.0, hull)
        // Lampen: Stevenkopf, Heck, Gerüstköpfe.
        b.Box(v 0.0 10.0 -72.0, v 0.9 0.9 0.9, lamp)
        b.Box(v 0.0 -12.0 61.0, v 1.0 1.0 0.6, lamp)
        for z in [ -32.0; 8.0 ] do b.Box(v -27.0 12.8 z, v 0.8 0.8 0.8, lamp)
        b.Build()

    let private platform () =
        let b = MeshBuilder()
        let hex y r = ProceduralMeshes.ring (6, 0.0, 0.0, 0.0, r, r) |> Array.map (fun p -> v p.X y p.Y)
        b.Loft([| hex -6.0 14.0; hex -2.0 24.0; hex 2.0 24.0; hex 4.0 20.0 |], true, true, steel)
        lump b (v 0.0 -16.0 0.0) 14.0 9907 rock
        b.Box(v 0.0 7.0 0.0, v 7.0 3.0 7.0, darkSteel)
        b.Box(v 0.0 11.0 -2.0, v 4.5 2.0 5.0, ivory)
        for x in [ -2.0; 2.0 ] do tube b (v x 11.5 -6.0) (v x 11.5 -26.0) 0.7 6 darkSteel
        tube b (v 12.0 4.0 12.0) (v 12.0 30.0 12.0) 0.5 6 steel
        b.Box(v 12.0 30.5 12.0, v 0.8 0.8 0.8, lamp)
        for i in 0 .. 2 do
            let a = tau * float i / 3.0 + 0.5
            b.Box(v (cos a * 20.0) 4.6 (sin a * 20.0), v 1.4 0.6 1.4, lamp)
        b.Build()

    let private cometCore () =
        let b = MeshBuilder()
        lump b Vec3.zero 34.0 7703 (MeshColor.rgb 0.62 0.7 0.78)
        lump b (v 18.0 10.0 -6.0) 16.0 7704 (MeshColor.rgb 0.72 0.8 0.86)
        lump b (v -14.0 -12.0 10.0) 14.0 7705 (MeshColor.rgb 0.5 0.56 0.64)
        b.Build()

    /// Rumpfquerschnitt eines Kreuzers: Achteck mit flachem Deck und Kiel; `jag` > 0 reißt den Rand auf.
    let private cruiserSection (z: float) r jag =
        Array.init 8 (fun i ->
            let a = tau * (float i + 0.5) / 8.0
            let rr = if jag > 0 then r * (1.0 + (float ((i * 7 + (jag - 1) * 3) % 5) - 2.0) * 0.12) else r
            v (cos a * rr) (sin a * rr * 0.62) z)

    /// Bruchkante bei `z`: Glut im Inneren, herausragende Decks, abgerissene Spanten, hängende Kabel.
    let private cruiserBreak (b: MeshBuilder) (z: float) r =
        b.Loft([| cruiserSection (z - 1.0) (r * 0.95) 1; cruiserSection (z - 6.0) (r * 0.63) 1 |], false, true, ember)
        for y, len in [ -6.0, 7.0; 2.0, 12.0; 8.5, 4.0 ] do
            let w = r * 0.85 * sqrt (max 0.1 (1.0 - (y / (r * 0.62)) ** 2.0))
            b.Box(v 0.0 y (z + len * 0.5 - 2.0), v w 0.35 (len * 0.5), darkSteel)
        for k in 0 .. 1 do
            let s = cruiserSection (z + 3.0 + float k * 5.0) (r * 0.97) 0
            let first, until = if k = 0 then 0, 6 else 2, 5
            for i in first .. until - 1 do beam b s.[i] s.[i + 1] 0.8 rust
        for x, l in [ -8.0, 14.0; 3.0, 22.0; 11.0, 9.0 ] do
            beam b (v x -4.0 (z + 2.0)) (v (x + 2.0) (-4.0 - l) (z + 6.0)) 0.25 darkSteel

    /// Bullaugen und Panzerplatten an beiden Flanken; ein paar Fenster glimmen noch im Notlicht.
    let private cruiserFlanks (b: MeshBuilder) (z0: float) (z1: float) r =
        let porthole = MeshColor.glow 1.0 0.25 0.12 0.5
        let dark = MeshColor.rgb 0.03 0.035 0.04
        let side = r * 0.924
        let mutable k = 0
        let mutable z = z0
        while z < z1 do
            for sx in [ -1.0; 1.0 ] do
                b.Box(v (sx * (side + 0.1)) 5.2 z, v 0.2 0.55 0.9, (if (k * 5 + int sx) % 7 = 2 then porthole else dark))
            k <- k + 1
            z <- z + 5.0
        let mutable z = z0 + 4.0
        let mutable j = 0
        while z < z1 - 6.0 do
            if j % 4 <> 3 then
                for sx in [ -1.0; 1.0 ] do b.Box(v (sx * (side + 0.35)) -1.2 z, v 0.45 3.0 5.2, (if (j + int sx) % 3 = 0 then rust else steel))
            j <- j + 1
            z <- z + 11.5

    /// Bughälfte eines zerbrochenen Kreuzers: Rammsporn, Turm mit Notlicht hinter der Brücke,
    /// Geschütztürme (ein Rohr verbogen), Kennungsband, Panzerplatten, Hangarluke und die aufgerissene Bruchkante.
    let private cruiserHalf () =
        let b = MeshBuilder()
        let emergency = MeshColor.glow 1.0 0.2 0.08 0.7
        let glass = MeshColor.rgb 0.04 0.05 0.06
        b.Loft([| cruiserSection -17.0 2.5 0; cruiserSection -10.0 9.0 0; cruiserSection 10.0 21.0 0; cruiserSection 70.0 23.0 0; cruiserSection 112.0 19.0 1 |], true, false, darkSteel)
        cruiserBreak b 112.0 19.0
        b.Loft([| cruiserSection 58.0 23.25 0; cruiserSection 64.0 23.3 0 |], false, false, paint)
        b.Loft([| cruiserSection 66.0 23.3 0; cruiserSection 67.5 23.3 0 |], false, false, ivory)
        cruiserFlanks b 6.0 104.0 23.0
        // Sensorblase und Rammsporn am Bug.
        b.Box(v 0.0 -5.5 -6.0, v 3.0 2.0 6.0, steel)
        beam b (v 0.0 -1.0 -17.0) (v 0.0 -1.0 -26.0) 1.1 rust
        // Aufbau: Sockel, Brückendeck mit Fensterband (zwei Scheiben im roten Notlicht), Mast und Schüssel.
        b.Box(v 0.0 15.0 40.0, v 7.0 5.0 16.0, steel)
        b.Box(v 0.0 21.0 44.0, v 6.0 2.2 9.0, darkSteel)
        b.Box(v 0.0 25.0 46.0, v 4.2 1.8 6.0, steel)
        for k in 0 .. 5 do
            b.Box(v (-5.0 + float k * 2.0) 21.6 34.9, v 0.85 0.7 0.15, (if k = 1 || k = 4 then emergency else glass))
        for sx in [ -1.0; 1.0 ] do b.Box(v (sx * 6.1) 21.6 44.0, v 0.15 0.7 7.0, glass)
        beam b (v 0.0 26.8 48.0) (v 0.0 41.0 49.0) 0.45 steel
        beam b (v -5.0 37.0 48.8) (v 5.0 37.0 48.8) 0.25 steel
        let dish y r = ProceduralMeshes.ring (10, 0.0, 0.0, 0.0, r, r) |> Array.map (fun p -> v (p.X + 3.0) y (p.Y + 54.0))
        b.Loft([| dish 27.0 0.4; dish 28.6 2.6 |], true, false, ivory)
        // Geschütztürme: oben vorn (ein Rohr verbogen) und unten mittschiffs.
        b.Box(v 0.0 13.2 18.0, v 5.0 1.2 5.0, steel)
        b.Box(v 0.0 15.6 18.5, v 4.0 1.8 4.5, darkSteel)
        tube b (v -1.5 16.0 14.0) (v -1.5 16.0 -1.0) 0.7 6 steel
        tube b (v 1.5 16.0 14.0) (v 2.5 16.4 6.0) 0.7 6 steel
        tube b (v 2.5 16.4 6.0) (v 5.5 18.5 0.0) 0.7 6 rust
        b.Box(v 0.0 -14.0 30.0, v 5.0 1.2 5.0, steel)
        b.Box(v 0.0 -16.2 30.0, v 4.0 1.6 4.5, darkSteel)
        for x in [ -1.5; 1.5 ] do tube b (v x -16.4 26.0) (v x -16.4 12.0) 0.7 6 steel
        // Hangarluke steuerbord, halb offen, und die alten Geschützkapseln.
        b.Box(v 21.4 -1.5 82.0, v 0.4 4.5 9.0, glass)
        b.Box(v 21.6 3.4 82.0, v 0.6 0.5 9.5, paint)
        b.Box(v 23.0 -6.5 82.0, v 2.2 0.3 9.0, darkSteel)
        for z in [ 20.0; 60.0; 90.0 ] do
            b.Box(v 14.0 6.0 z, v 4.0 3.0 6.0, rust)
            tube b (v 14.0 7.0 (z - 4.0)) (v 14.0 7.0 (z - 18.0)) 0.7 6 darkSteel
        // Brandlöcher backbord.
        for z in [ 30.0; 75.0 ] do b.Box(v -21.4 -2.0 z, v 0.4 3.0 8.0, ember)
        b.Build()

    /// Heckhälfte desselben Kreuzers: Triebwerksblock mit drei Düsen (in einer glimmt noch Restglut),
    /// Leitwerksflossen, ein Kühlflügel (der zweite abgerissen) und die Bruchkante nach vorn.
    let private cruiserStern () =
        let b = MeshBuilder()
        let radiator = MeshColor.metal 0.12 0.1 0.09
        b.Loft([| cruiserSection 4.0 19.0 0; cruiserSection 20.0 22.0 0; cruiserSection 70.0 23.0 0; cruiserSection 112.0 19.0 2 |], true, false, darkSteel)
        cruiserBreak b 112.0 19.0
        b.Loft([| cruiserSection 30.0 22.4 0; cruiserSection 34.0 22.45 0 |], false, false, paint)
        cruiserFlanks b 10.0 104.0 23.0
        // Triebwerksblock und Düsen.
        b.Box(v 0.0 0.0 -1.0, v 17.0 9.5 6.0, steel)
        for x in [ -12.0; 12.0 ] do b.Box(v x 0.0 6.0, v 3.0 7.0 4.0, rust)
        for i, (x, y) in List.indexed [ -9.0, -2.5; 9.0, -2.5; 0.0, 5.0 ] do
            let ring z r = ProceduralMeshes.ring (12, 0.0, 0.0, 0.0, r, r) |> Array.map (fun p -> v (x + p.X) (y + p.Y) z)
            b.Loft([| ring -7.0 4.6; ring -10.0 4.2; ring -24.0 6.4 |], false, false, darkSteel)
            b.Loft([| ring -9.0 4.4; ring -20.5 5.7 |], true, true, (if i = 2 then ember else MeshColor.rgb 0.03 0.03 0.035))
            b.Loft([| ring -23.0 6.55; ring -24.5 6.55 |], false, false, rust)
        // Flossen oben und unten.
        b.Slab([| v 0.0 12.0 30.0; v 0.0 12.0 4.0; v 0.0 32.0 -6.0; v 0.0 32.0 6.0 |], [| 0.6; 0.6; 0.4; 0.4 |], Vec3.unitX, steel)
        b.Slab([| v 0.0 -12.0 26.0; v 0.0 -12.0 6.0; v 0.0 -26.0 -2.0; v 0.0 -26.0 6.0 |], [| 0.6; 0.6; 0.4; 0.4 |], Vec3.unitX, steel)
        b.Box(v 0.0 32.4 0.0, v 0.8 0.4 6.0, paint)
        // Kühlflügel backbord, steuerbord nur noch der Stumpf mit Rippen.
        b.Slab([| v -21.0 2.0 18.0; v -60.0 4.0 14.0; v -60.0 4.0 44.0; v -21.0 2.0 48.0 |], [| 0.4; 0.3; 0.3; 0.4 |], Vec3.unitY, radiator)
        for k in 0 .. 7 do
            let z = 20.0 + float k * 3.6
            beam b (v -22.0 2.8 z) (v -59.0 4.8 (z - 2.0 + float k * 0.1)) 0.25 rust
        b.Slab([| v 21.0 2.0 18.0; v 33.0 2.6 17.0; v 30.0 2.4 30.0; v 21.0 2.0 34.0 |], [| 0.4; 0.3; 0.3; 0.4 |], Vec3.unitY, radiator)
        for z in [ 20.0; 25.0; 30.0 ] do beam b (v 22.0 2.8 z) (v (36.0 - (z - 20.0) * 0.4) 3.2 (z - 2.0)) 0.25 rust
        b.Build()

    /// Treibgut: zwei abgeknickte Rumpfplatten, ein Doppel-T-Träger, ein Spantstück und Kabelsalat (rund 12 m).
    let private debris () =
        let b = MeshBuilder()
        let hull = MeshColor.rgb 0.11 0.12 0.13
        b.Slab([| v -6.0 0.0 -4.0; v 1.0 0.0 -5.0; v 1.5 0.0 4.0; v -5.0 0.0 5.0 |], [| 0.3; 0.3; 0.3; 0.3 |], Vec3.unitY, hull)
        b.Slab([| v 1.0 0.0 -5.0; v 6.0 3.5 -3.0; v 5.5 4.0 2.0; v 1.5 0.0 4.0 |], [| 0.3; 0.3; 0.3; 0.3 |], Vec3.normalize (v -0.6 0.8 0.0), rust)
        for k in 0 .. 3 do b.Box(v (-4.5 + float k * 1.6) 0.5 0.0, v 0.15 0.3 4.2, darkSteel)
        let a, c = v -2.0 -3.0 -7.0, v 5.0 2.0 7.0
        beam b a c 0.7 steel
        beam b (a + v 0.0 0.9 0.0) (c + v 0.0 0.9 0.0) 0.2 steel
        beam b (a - v 0.0 0.9 0.0) (c - v 0.0 0.9 0.0) 0.2 steel
        let rib = Array.init 5 (fun i -> let t = Math.PI * (0.15 + 0.7 * float i / 4.0) in v (-3.0 + cos t * 6.0) (-1.0 - sin t * 5.0) -3.0)
        for i in 0 .. 3 do beam b rib.[i] rib.[i + 1] 0.45 paint
        let wire = [| v 1.0 0.2 4.0; v 3.0 -2.0 6.0; v 2.0 -4.0 8.0; v 4.0 -6.5 8.5 |]
        for i in 0 .. 2 do beam b wire.[i] wire.[i + 1] 0.1 darkSteel
        b.Box(v 5.6 4.1 -0.5, v 0.5 0.5 0.5, ember)
        b.Build()

    /// Verlorene Fracht: drei verschnürte Container mit Sicken und Türriegeln (rund 12 m).
    let private container () =
        let b = MeshBuilder()
        let teal = MeshColor.rgb 0.06 0.24 0.26
        let crate (c: Vec3) color =
            b.Box(c, v 2.5 2.6 6.0, color)
            for k in 0 .. 7 do
                let z = c.Z - 5.25 + float k * 1.5
                b.Box(v c.X c.Y z, v 2.6 2.7 0.18, color)
            for x in [ -1.0; 1.0 ] do
                b.Box(c + v (x * 1.2) 0.0 6.05, v 0.12 2.3 0.1, darkSteel)
                b.Box(c + v (x * 2.45) 0.0 0.0, v 0.15 2.75 6.05, darkSteel)
        crate (v 0.0 0.0 0.0) paint
        crate (v 0.0 5.35 1.5) teal
        crate (v 5.2 0.0 -1.0) ivory
        for z in [ -3.0; 3.0 ] do
            beam b (v -2.7 -2.7 z) (v -2.7 8.1 z) 0.1 darkSteel
            beam b (v -2.7 8.1 z) (v 2.7 8.1 z) 0.1 darkSteel
        b.Build()

    /// Signalmast: dreibeiniger Gittermast auf einem Felsanker, mit Pardunen abgespannt. Rahe mit zwei
    /// hängenden Grubenlaternen, Arbeitsbühne, Schichtampel (rot, gelb, grün) und Toppleuchte mit Blitzableiter.
    let private pylon () =
        let b = MeshBuilder()
        let warn = MeshColor.rgb 0.62 0.48 0.06
        let red = MeshColor.glow 1.0 0.14 0.06 0.95
        let yellow = MeshColor.glow 1.0 0.62 0.12 0.95
        let green = MeshColor.glow 0.25 1.0 0.4 0.9
        let glass = MeshColor.glow 1.0 0.8 0.5 0.85
        lump b (v 0.0 -28.0 0.0) 6.5 3307 rock
        b.Box(v 0.0 -22.8 0.0, v 3.6 0.8 3.6, darkSteel)
        for k in 0 .. 3 do b.Box(v (if k % 2 = 0 then -3.2 else 3.2) -21.8 (if k < 2 then -3.2 else 3.2), v 0.5 0.3 0.5, warn)
        // Drei Eckstiele, die sich nach oben verjüngen, mit Ringen und Diagonalen alle sieben Meter.
        let leg k (y: float) =
            let a = tau * float k / 3.0 + 0.5
            let r = 2.4 - 1.2 * (y + 22.0) / 42.0
            v (cos a * r) y (sin a * r)
        for k in 0 .. 2 do beam b (leg k -22.0) (leg k 20.0) 0.32 steel
        for j in 0 .. 5 do
            let lo, hi = -22.0 + float j * 7.0, -15.0 + float j * 7.0
            for k in 0 .. 2 do
                beam b (leg k hi) (leg ((k + 1) % 3) hi) 0.16 steel
                beam b (leg k lo) (leg ((k + 1) % 3) hi) 0.1 rust
        tube b (v 0.0 -22.0 0.0) (v 0.0 20.0 0.0) 0.35 5 darkSteel
        // Pardunen zu drei Auslegerfüßen.
        for k in 0 .. 2 do
            let a = tau * float k / 3.0 + 0.5 + Math.PI / 3.0
            let foot = v (cos a * 11.0) -24.0 (sin a * 11.0)
            beam b (v 0.0 -24.5 0.0) foot 0.3 rust
            b.Box(foot, v 0.7 0.5 0.7, darkSteel)
            beam b foot (v (cos a * 1.0) 17.0 (sin a * 1.0)) 0.06 darkSteel
        // Arbeitsbühne mit Geländer.
        let hex y r = ProceduralMeshes.ring (6, 0.0, 0.0, 0.0, r, r) |> Array.map (fun p -> v p.X y p.Y)
        b.Loft([| hex 7.6 3.8; hex 8.0 3.8 |], true, true, darkSteel)
        let rail = hex 9.2 3.7
        for k in 0 .. 5 do
            beam b rail.[k] rail.[(k + 1) % 6] 0.07 warn
            beam b (rail.[k] - v 0.0 1.2 0.0) rail.[k] 0.07 steel
        // Rahe als Fachwerkträger mit zwei Grubenlaternen an kurzen Ketten.
        for dz in [ -0.6; 0.6 ] do
            beam b (v -9.5 14.6 dz) (v 9.5 14.6 dz) 0.22 paint
            beam b (v -9.5 13.4 dz) (v 9.5 13.4 dz) 0.16 paint
        for k in 0 .. 7 do
            let x = -9.5 + float k * 19.0 / 7.0
            beam b (v x 13.4 0.0) (v (x + 19.0 / 7.0 * 0.5) 14.6 0.0) 0.1 steel
        for side in [ -1.0; 1.0 ] do
            beam b (v (side * 1.2) 6.0 0.0) (v (side * 6.5) 13.4 0.0) 0.18 paint
            beam b (v (side * 9.0) 13.4 0.0) (v (side * 9.0) 12.2 0.0) 0.06 darkSteel
            b.Box(v (side * 9.0) 12.0 0.0, v 0.75 0.25 0.75, darkSteel)
            b.Box(v (side * 9.0) 11.2 0.0, v 0.42 0.6 0.42, glass)
            b.Box(v (side * 9.0) 10.45 0.0, v 0.55 0.15 0.55, darkSteel)
        // Schichtampel unter der Bühne, nach beiden Seiten lesbar.
        b.Box(v 0.0 2.0 0.0, v 1.4 3.6 0.9, darkSteel)
        for z in [ -1.0; 1.0 ] do
            for y, c in [ 4.4, red; 2.0, yellow; -0.4, green ] do
                b.Box(v 0.0 y z, v 0.85 0.85 0.12, c)
                b.Box(v 0.0 (y + 1.05) (z * 1.25), v 1.0 0.1 0.35, darkSteel)
        // Leuchtenhaus im Topp, Blitzableiter und Hornantenne.
        b.Box(v 0.0 20.6 0.0, v 1.8 0.6 1.8, darkSteel)
        b.Box(v 0.0 22.0 0.0, v 1.4 0.8 1.4, steel)
        b.Box(v 0.0 23.4 0.0, v 1.2 0.6 1.2, lamp)
        b.Box(v 0.0 24.3 0.0, v 1.5 0.3 1.5, darkSteel)
        beam b (v 0.0 24.6 0.0) (v 0.0 29.0 0.0) 0.1 steel
        tube b (v 1.6 21.0 0.0) (v 3.4 21.6 0.0) 0.35 5 ivory
        b.Build()

    /// Die Dicke Berta: ein facettierter Brocken im Maßstab ihrer Kollisionskugel, mit Kratern,
    /// Gesteinsbändern und einer angeschnittenen Abbauwand samt Brecher und Arbeitslicht.
    let private planetoid () =
        let b = MeshBuilder()
        let rng = Rng(20231)
        let radius = SectorFields.BertaRadius
        let quarry = Vec3.normalize (v 340.0 96.0 -120.0)
        let craters =
            [| Vec3.normalize (v -0.5 0.6 0.6), 0.42, 0.10; Vec3.normalize (v 0.2 -0.8 0.55), 0.34, 0.08
               Vec3.normalize (v -0.7 -0.3 -0.6), 0.30, 0.07; Vec3.normalize (v 0.1 0.95 -0.3), 0.22, 0.05
               Vec3.normalize (v -0.95 0.2 0.1), 0.18, 0.045; Vec3.normalize (v 0.3 0.2 0.93), 0.16, 0.04 |]
        // Höhe über dem Einheitsradius und 0..1 für "Kraterboden".
        let relief (d: Vec3) =
            let mutable r =
                0.93 + 0.045 * sin (d.X * 3.1 + d.Y * 1.7 + 0.6) + 0.04 * sin (d.Y * 4.3 - d.Z * 2.9 + 2.1)
                + 0.028 * sin (d.Z * 6.1 + d.X * 5.3 + 4.0) + 0.016 * sin (d.X * 11.0 - d.Y * 9.0 + d.Z * 7.0)
            let mutable basin = 0.0
            for c, size, depth in craters do
                let angle = acos (max -1.0 (min 1.0 (Vec3.dot d c)))
                if angle < size then
                    let t = angle / size
                    r <- r - depth * (1.0 - t * t)
                    basin <- max basin (1.0 - t)
                elif angle < size * 1.3 then
                    r <- r + depth * 0.3 * (1.0 - (angle - size) / (size * 0.3))
            // Die Abbauwand ist eine ebene Schnittfläche.
            let facing = Vec3.dot d quarry
            if facing > 0.0 && r * facing > 0.80 then struct (0.80 / facing, basin, true) else struct (r, basin, false)
        let rows, cols = 26, 44
        let point j i =
            let lat = Math.PI * float j / float rows - Math.PI / 2.0
            let lon = tau * float i / float cols
            let d = v (cos lat * cos lon) (sin lat) (cos lat * sin lon)
            let struct (r, _, _) = relief d
            d * (r * radius)
        let shade (centre: Vec3) =
            let d = Vec3.normalize centre
            let struct (_, basin, cut) = relief d
            let k = rng.Range(0.72, 1.16)
            if cut then
                // Frischer Anschnitt: heller, in Terrassen gebändert.
                let step = if (int (floor (centre.Y / 26.0 + 100.0))) % 2 = 0 then 1.0 else 0.8
                MeshColor.rgb (0.40 * k * step) (0.31 * k * step) (0.22 * k * step)
            else
                let wave = sin (d.Y * 9.0 + 3.0 * sin (d.X * 4.0 + d.Z * 3.0))
                // Scharf abgesetzte Bänder: helle Adern in dunklem Gestein.
                let band = if wave > 0.55 then 1.0 elif wave > -0.2 then 0.42 else 0.0
                let dark = 1.0 - 0.75 * basin
                MeshColor.rgb ((0.04 + 0.15 * band) * k * dark) ((0.034 + 0.10 * band) * k * dark) ((0.032 + 0.062 * band) * k * dark)
        for j in 0 .. rows - 1 do
            for i in 0 .. cols - 1 do
                let a, c, e, f = point j i, point j (i + 1), point (j + 1) (i + 1), point (j + 1) i
                // Wechselnde Diagonale, damit die Facetten nicht in Streifen laufen.
                if (i + j) % 2 = 0 then
                    b.TriangleOutward(a, c, e, Vec3.zero, shade ((a + c + e) / 3.0))
                    b.TriangleOutward(a, e, f, Vec3.zero, shade ((a + e + f) / 3.0))
                else
                    b.TriangleOutward(a, c, f, Vec3.zero, shade ((a + c + f) / 3.0))
                    b.TriangleOutward(c, e, f, Vec3.zero, shade ((c + e + f) / 3.0))
        // Betrieb an der Abbauwand: Brecher, Förderbrücke ins Freie, Lichtmasten.
        let side = Vec3.normalize (Vec3.cross quarry Vec3.up)
        let up = Vec3.cross side quarry
        let face = quarry * (radius * 0.80)
        let on x y out = face + side * x + up * y + quarry * out
        let frame = Quat.lookRotation quarry up
        let block (centre: Vec3) (half: Vec3) color =
            let corner sx sy sz = centre + side * (half.X * sx) + up * (half.Y * sy) + quarry * (half.Z * sz)
            b.Hexahedron([| corner -1.0 -1.0 -1.0; corner 1.0 -1.0 -1.0; corner 1.0 1.0 -1.0; corner -1.0 1.0 -1.0
                            corner -1.0 -1.0 1.0; corner 1.0 -1.0 1.0; corner 1.0 1.0 1.0; corner -1.0 1.0 1.0 |], color)
        ignore frame
        block (on -18.0 -6.0 9.0) (v 16.0 11.0 9.0) rust
        block (on -18.0 8.0 12.0) (v 10.0 4.0 6.0) darkSteel
        block (on 14.0 -10.0 6.0) (v 10.0 7.0 6.0) ivory
        block (on 14.0 -8.0 12.2) (v 7.0 1.2 0.3) lamp
        beam b (on -18.0 -2.0 16.0) (on -40.0 14.0 150.0) 3.2 steel
        beam b (on -18.0 -8.0 14.0) (on -40.0 6.0 150.0) 1.2 rust
        block (on -40.0 10.0 154.0) (v 7.0 6.0 7.0) paint
        for x, y in [ -62.0, 40.0; 58.0, 34.0; -50.0, -52.0; 52.0, -48.0; 0.0, 66.0 ] do
            beam b (on x y 0.0) (on x y 26.0) 1.0 steel
            block (on x y 27.5) (v 2.6 2.6 1.4) lamp
        b.Build()

    /// Felssockel mit mehr Facetten als `lump`, für die großen Bauwerke.
    let private boulder (b: MeshBuilder) (center: Vec3) radius rows cols seed (flatTop: float) color =
        let rng = Rng(seed)
        let rings =
            Array.init rows (fun j ->
                let lat = Math.PI * (float j + 0.5) / float rows - Math.PI / 2.0
                Array.init cols (fun i ->
                    let lon = tau * float i / float cols
                    let r = radius * rng.Range(0.8, 1.1)
                    center + v (cos lat * cos lon * r) (min flatTop (sin lat * r * 0.8)) (cos lat * sin lon * r)))
        b.Loft(rings, true, true, color)

    /// Förderturm »Zeche Null«: Strebengerüst mit zwei Seilscheiben, Maschinenhaus und Kohlenwäsche,
    /// gut 330 m hoch auf einem Felssockel. Modelliert im Endmaßstab.
    let private headframe () =
        let b = MeshBuilder()
        boulder b (v 0.0 -120.0 -30.0) 150.0 9 14 9107 112.0 rock
        // Hängebank: Deck mit Warnkante.
        b.Box(v 0.0 -3.0 -50.0, v 62.0 3.0 118.0, darkSteel)
        b.Box(v 0.0 0.3 -50.0, v 58.0 0.4 114.0, steel)
        for z in [ -167.0; 67.0 ] do b.Box(v 0.0 0.9 z, v 62.0 0.5 1.4, paint)
        for x in [ -61.0; 61.0 ] do b.Box(v x 0.9 -50.0, v 1.4 0.5 118.0, paint)
        // Führungsgerüst: vier Eckstiele, nach oben verjüngt, mit Riegeln und Kreuzverbänden.
        let top = 262.0
        let leg sx sz h = let w = 40.0 - 24.0 * h / top in v (sx * w) h (sz * w)
        for sx in [ -1.0; 1.0 ] do
            for sz in [ -1.0; 1.0 ] do beam b (leg sx sz 0.0) (leg sx sz top) 3.4 rust
        let bays = 9
        for k in 0 .. bays do
            let h = top * float k / float bays
            let ringed = [| leg -1.0 -1.0 h; leg 1.0 -1.0 h; leg 1.0 1.0 h; leg -1.0 1.0 h |]
            for i in 0 .. 3 do
                beam b ringed.[i] ringed.[(i + 1) % 4] 1.7 rust
                if k < bays then
                    let h2 = top * float (k + 1) / float bays
                    let above = [| leg -1.0 -1.0 h2; leg 1.0 -1.0 h2; leg 1.0 1.0 h2; leg -1.0 1.0 h2 |]
                    beam b ringed.[i] above.[(i + 1) % 4] 1.0 steel
                    beam b ringed.[(i + 1) % 4] above.[i] 1.0 steel
        // Schacht, Spurlatten und Förderseile; zwei Förderkörbe stehen seit der Stilllegung, wo sie stehen.
        tube b (v 0.0 4.0 0.0) (v 0.0 -70.0 0.0) 9.0 10 darkSteel
        for x in [ -6.0; 6.0 ] do beam b (v x 300.0 0.0) (v x -40.0 0.0) 0.5 darkSteel
        for x in [ -11.5; -1.0; 1.0; 11.5 ] do
            for z in [ -6.5; 6.5 ] do beam b (v x 0.0 z) (v x (top - 2.0) z) 0.35 steel
        let warn = MeshColor.rgb 0.62 0.48 0.06
        let ice = MeshColor.rgb 0.5 0.58 0.66
        let cage (x: float) (y: float) =
            b.Box(v x (y + 7.5) 0.0, v 4.8 0.5 6.0, darkSteel)
            b.Box(v x (y - 7.5) 0.0, v 4.8 0.5 6.0, darkSteel)
            for sx in [ -1.0; 1.0 ] do
                for sz in [ -1.0; 1.0 ] do beam b (v (x + sx * 4.6) (y - 7.5) (sz * 5.8)) (v (x + sx * 4.6) (y + 7.5) (sz * 5.8)) 0.35 warn
                for k in 1 .. 4 do b.Box(v (x + sx * 4.6) (y - 7.5 + float k * 3.0) 0.0, v 0.12 0.12 5.8, steel)
            for k in -2 .. 2 do b.Box(v (x + float k * 1.8) y 5.9, v 0.12 7.4 0.12, steel)
            b.Box(v x (y + 9.2) 0.0, v 1.4 1.2 1.4, rust)
            b.Box(v x (y + 8.1) 0.0, v 4.9 0.25 6.1, ice)
        cage -6.0 168.0
        cage 6.0 34.0
        // Zwei Zwischenbühnen mit Gitterrosten und eine Wendeltreppe außen am Eckstiel.
        for k in [ 3; 6 ] do
            let h = top * float k / float bays
            let w = 40.0 - 24.0 * h / top
            for sx in [ -1.0; 1.0 ] do
                b.Box(v (sx * (w - 2.0)) (h + 0.6) 0.0, v 2.0 0.3 (w - 1.0), darkSteel)
                b.Box(v 0.0 (h + 0.6) (sx * (w - 2.0)), v (w - 1.0) 0.3 2.0, darkSteel)
                beam b (v (sx * w) (h + 3.0) (-w)) (v (sx * w) (h + 3.0) w) 0.25 warn
        let flights = 22
        for k in 0 .. flights - 1 do
            let h0, h1 = top * float k / float flights, top * float (k + 1) / float flights
            let w0, w1 = 40.0 - 24.0 * h0 / top + 3.0, 40.0 - 24.0 * h1 / top + 3.0
            let a, c = (if k % 2 = 0 then v w0 h0 (w0 - 8.0), v (w1 - 8.0) h1 w1 else v (w0 - 8.0) h0 w0, v w1 h1 (w1 - 8.0))
            beam b a c 0.5 steel
            b.Box(c, v 1.6 0.2 1.6, darkSteel)
        // Eiszapfen unter der Seilscheibenbühne und Reif auf der Hängebank.
        let rng = Rng(9113)
        for _ in 0 .. 15 do
            let x, z = rng.Range(-24.0, 24.0), rng.Range(-20.0, 20.0)
            let l = rng.Range(3.0, 13.0)
            beam b (v x (top + 1.0) z) (v (x + rng.Range(-0.4, 0.4)) (top + 1.0 - l) z) (rng.Range(0.25, 0.6)) ice
        for _ in 0 .. 13 do
            let x, z = rng.Range(-56.0, 56.0), rng.Range(-160.0, 60.0)
            if abs x > 14.0 || abs z > 14.0 then b.Box(v x 0.8 z, v (rng.Range(3.0, 11.0)) 0.25 (rng.Range(3.0, 9.0)), ice)
        // Gleis vom Schacht zur Kohlenwäsche mit vier Hunten; einer liegt umgekippt daneben.
        for z in [ 27.5; 32.5 ] do beam b (v 12.0 0.9 z) (v 58.0 0.9 z) 0.35 steel
        for k in 0 .. 11 do b.Box(v (14.0 + float k * 4.0) 0.75 30.0, v 0.5 0.2 3.6, darkSteel)
        for x in [ 20.0; 27.0; 34.0 ] do
            b.Box(v x 3.6 30.0, v 2.8 2.2 2.0, rust)
            b.Box(v x 5.9 30.0, v 2.4 0.5 1.6, rock)
        b.Box(v 45.0 3.0 37.5, v 2.8 2.0 2.2, rust)
        b.Box(v 45.0 2.9 41.6, v 2.4 1.8 1.2, rock)
        // Seilscheibenbühne und zwei Seilscheiben mit Speichen.
        b.Box(v 0.0 (top + 4.0) 0.0, v 26.0 3.0 22.0, darkSteel)
        b.Box(v 0.0 (top + 7.5) 0.0, v 27.0 0.6 23.0, paint)
        let axle = top + 44.0
        for x in [ -8.0; 8.0 ] do
            let rim k = let a = tau * float k / 20.0 in v x (axle + sin a * 30.0) (cos a * 30.0)
            for k in 0 .. 19 do tube b (rim k) (rim (k + 1)) 1.5 6 ivory
            for k in 0 .. 4 do beam b (rim (k * 2)) (rim (k * 2 + 10)) 0.7 steel
            beam b (v x (top + 7.0) -14.0) (v x axle 0.0) 2.0 rust
            beam b (v x (top + 7.0) 14.0) (v x axle 0.0) 2.0 rust
        tube b (v -12.0 axle 0.0) (v 12.0 axle 0.0) 2.4 8 darkSteel
        b.Box(v 0.0 (axle + 36.0) 0.0, v 2.2 2.2 2.2, ember)
        // Streben nach hinten zum Maschinenhaus, mit Querriegeln.
        for x in [ -14.0; 14.0 ] do beam b (v x axle -4.0) (v (x * 2.4) 2.0 -150.0) 4.2 rust
        for t in [ 0.25; 0.5; 0.75 ] do
            let at x = Vec3.lerp (v x axle -4.0) (v (x * 2.4) 2.0 -150.0) t
            beam b (at -14.0) (at 14.0) 1.6 rust
            beam b (at 14.0) (Vec3.lerp (v -14.0 axle -4.0) (v -33.6 2.0 -150.0) (t - 0.25)) 1.0 steel
        // Maschinenhaus mit Fensterband, die Seile laufen von den Scheiben schräg hinein.
        b.Box(v 0.0 17.0 -128.0, v 40.0 16.0 24.0, ivory)
        b.Box(v 0.0 35.0 -128.0, v 43.0 2.0 27.0, darkSteel)
        // Fensterband: fast alles dunkel, wenige Scheiben brennen noch, zwei sind eingeschlagen.
        let pane = MeshColor.rgb 0.04 0.05 0.06
        for k in 0 .. 15 do
            if k <> 5 && k <> 11 then b.Box(v (-30.0 + float k * 4.0) 22.0 -103.7, v 1.7 3.2 0.3, (if k % 6 = 2 then lamp else pane))
        for sx in [ -1.0; 1.0 ] do
            for k in 0 .. 7 do b.Box(v (sx * 40.2) 22.0 (-142.0 + float k * 4.0), v 0.3 3.2 1.7, (if k = 3 && sx > 0.0 then lamp else pane))
        // Leuchtschrift »0« auf dem Dach, nur noch zur Hälfte bestromt.
        let neon = MeshColor.glow 1.0 0.3 0.1 0.85
        for x in [ -12.0; 12.0 ] do beam b (v x 37.0 -112.0) (v x 44.0 -112.0) 1.0 steel
        b.Box(v 0.0 58.0 -112.0, v 16.0 15.0 0.8, darkSteel)
        b.Box(v 0.0 73.4 -112.0, v 16.4 0.5 1.0, ice)
        for z in [ -113.0; -111.0 ] do
            for x, y, hx, hy, lit in [ 0.0, 69.0, 7.0, 1.1, true; 0.0, 47.0, 7.0, 1.1, false
                                       -8.0, 63.5, 1.1, 5.0, true; -8.0, 52.5, 1.1, 5.0, false
                                       8.0, 63.5, 1.1, 5.0, true; 8.0, 52.5, 1.1, 5.0, true ] do
                b.Box(v x y z, v hx hy 0.25, (if lit then neon else rust))
        // Das Steuerbordseil ist gerissen: der Rest hängt in Schlaufen herab.
        beam b (v -8.0 (axle + 28.0) -10.0) (v -8.0 34.0 -118.0) 0.5 darkSteel
        let snap = Vec3.lerp (v 8.0 (axle + 28.0) -10.0) (v 8.0 34.0 -118.0) 0.34
        beam b (v 8.0 (axle + 28.0) -10.0) snap 0.5 darkSteel
        let hang = [| snap; snap + v 3.0 -40.0 4.0; snap + v -2.0 -80.0 -6.0; snap + v 4.0 -112.0 2.0 |]
        for i in 0 .. 2 do beam b hang.[i] hang.[i + 1] 0.5 darkSteel
        // Schrägband zur Kohlenwäsche auf Stützen.
        beam b (v 30.0 70.0 20.0) (v 44.0 62.0 48.0) 5.0 rust
        b.Box(v 44.0 44.0 44.0, v 15.0 20.0 13.0, rust)
        b.Box(v 44.0 66.0 44.0, v 17.0 2.0 15.0, darkSteel)
        b.Box(v 59.2 50.0 44.0, v 0.3 2.5 9.0, lamp)
        for x in [ 32.0; 56.0 ] do
            for z in [ 34.0; 54.0 ] do beam b (v x 0.0 z) (v x 24.0 z) 1.6 steel
        // Flutlichtmasten an den Deckecken.
        for x, z in [ -58.0, -160.0; 58.0, -160.0; -58.0, 62.0; 58.0, 62.0 ] do
            beam b (v x 0.0 z) (v x 42.0 z) 0.9 steel
            b.Box(v x 43.5 z, v 3.0 1.4 3.0, lamp)
        b.Build()

    /// Schürflager über einem Erznest: Arbeitsdeck mit Erzbunker, Förderband, Kran und Mannschaftsmodul.
    /// Das geförderte Kryo-Erz leuchtet im Bunker, in den Mulden und auf dem Band.
    let private oreCamp () =
        let b = MeshBuilder()
        let ore = MeshColor.glow 0.35 0.9 1.0 0.85
        let oreDim = MeshColor.glow 0.16 0.5 0.62 0.55
        // Arbeitsdeck mit Warnkante auf einem Fachwerkkiel.
        b.Box(v 0.0 0.0 0.0, v 30.0 1.2 17.0, darkSteel)
        b.Box(v 0.0 1.3 0.0, v 28.5 0.15 15.5, steel)
        for z in [ -16.6; 16.6 ] do b.Box(v 0.0 1.6 z, v 30.0 0.4 0.5, paint)
        for x in [ -29.6; 29.6 ] do b.Box(v x 1.6 0.0, v 0.5 0.4 17.0, paint)
        for z in [ -11.0; 11.0 ] do
            beam b (v -24.0 -9.0 z) (v 24.0 -9.0 z) 0.7 rust
            for k in 0 .. 4 do
                let x = -24.0 + float k * 9.6
                beam b (v x -9.0 z) (v (x + 4.8) -1.0 z) 0.4 rust
                beam b (v (x + 4.8) -1.0 z) (v (x + 9.6) -9.0 z) 0.4 rust
        for x in [ -24.0; 0.0; 24.0 ] do beam b (v x -9.0 -11.0) (v x -9.0 11.0) 0.5 rust
        // Erzbunker: Trichter auf vier Stützen, obenauf der Haufen mit Kristallspitzen.
        let square (c: Vec3) h = [| c + v -h 0.0 -h; c + v h 0.0 -h; c + v h 0.0 h; c + v -h 0.0 h |]
        b.Loft([| square (v -14.0 3.0 0.0) 3.0; square (v -14.0 13.0 0.0) 9.0; square (v -14.0 17.0 0.0) 9.0 |], true, true, steel)
        for sx in [ -1.0; 1.0 ] do
            for sz in [ -1.0; 1.0 ] do
                beam b (v (-14.0 + sx * 8.5) 1.3 (sz * 8.5)) (v (-14.0 + sx * 8.5) 17.0 (sz * 8.5)) 0.6 rust
        b.Box(v -14.0 17.1 0.0, v 8.6 0.3 8.6, oreDim)
        let rng = Rng(5519)
        for _ in 1 .. 9 do
            let c = v (-14.0 + rng.Range(-6.0, 6.0)) 17.0 (rng.Range(-6.0, 6.0))
            let tip = c + v (rng.Range(-1.5, 1.5)) (rng.Range(3.0, 7.5)) (rng.Range(-1.5, 1.5))
            let r = rng.Range(1.4, 2.6)
            let ring = Array.init 4 (fun i -> let t = tau * float i / 4.0 + 0.6 in c + v (cos t * r) 0.0 (sin t * r))
            for i in 0 .. 3 do b.TriangleOutward(ring.[i], ring.[(i + 1) % 4], tip, c + v 0.0 1.0 0.0, ore)
        // Erzmulden an der Deckkante, zwei gefüllt, eine leer.
        for k in 0 .. 2 do
            let c = v (6.0 + float k * 9.0) 3.6 -10.0
            b.Box(c, v 3.8 2.3 4.6, rust)
            b.Box(c + v 0.0 2.4 0.0, v 3.3 0.25 4.1, (if k = 2 then darkSteel else oreDim))
        // Förderband vom Bunker hinaus zur Abwurfschurre, mit Erzbrocken auf dem Gurt.
        let foot, head = v -22.0 14.0 0.0, v -64.0 27.0 0.0
        for z in [ -2.2; 2.2 ] do beam b (foot + v 0.0 0.0 z) (head + v 0.0 0.0 z) 0.5 paint
        beam b (foot + v 0.0 0.9 0.0) (head + v 0.0 0.9 0.0) 1.6 darkSteel
        for k in 1 .. 5 do b.Box(Vec3.lerp foot head (float k / 6.0) + v 0.0 2.1 0.0, v 0.9 0.5 0.9, oreDim)
        beam b (v -29.0 1.3 0.0) (Vec3.lerp foot head 0.45) 0.6 rust
        b.Box(head + v -1.0 -2.5 0.0, v 2.6 3.0 3.0, steel)
        // Kran mit Ausleger, Gegengewicht und Erzkübel am Seil.
        tube b (v 18.0 1.3 8.0) (v 18.0 38.0 8.0) 1.3 8 paint
        tube b (v 18.0 38.0 8.0) (v 18.0 46.0 8.0) 0.6 6 steel
        beam b (v 6.0 37.0 8.0) (v 52.0 40.0 8.0) 1.0 paint
        beam b (v 18.0 46.0 8.0) (v 52.0 40.0 8.0) 0.3 steel
        beam b (v 18.0 46.0 8.0) (v 6.0 37.0 8.0) 0.3 steel
        b.Box(v 7.0 35.0 8.0, v 3.0 2.4 2.4, darkSteel)
        beam b (v 46.0 39.5 8.0) (v 46.0 20.0 8.0) 0.15 darkSteel
        b.Box(v 46.0 18.5 8.0, v 2.2 1.5 2.2, rust)
        b.Box(v 46.0 20.1 8.0, v 1.8 0.2 1.8, oreDim)
        // Mannschaftsmodul mit Fensterband und Antenne, daneben der Tank.
        b.Box(v 4.0 5.3 9.0, v 8.0 4.0 5.0, ivory)
        b.Box(v 4.0 9.6 9.0, v 8.4 0.3 5.4, darkSteel)
        for k in 0 .. 3 do b.Box(v (-1.4 + float k * 3.6) 6.2 3.95, v 1.1 0.8 0.1, lamp)
        tube b (v 4.0 9.9 9.0) (v 4.0 19.0 9.0) 0.25 5 steel
        tube b (v -3.5 4.3 -12.5) (v 1.5 4.3 -12.5) 2.8 10 ivory
        // Flutlichtmasten an den Ecken und ein Arbeitslicht am Kielspier, das ins Nest zeigt.
        for x, z in [ -28.0, -15.0; 28.0, -15.0; -28.0, 15.0; 28.0, 15.0 ] do
            beam b (v x 1.3 z) (v x 22.0 z) 0.45 steel
            b.Box(v x 22.8 z, v 1.6 0.8 1.6, lamp)
        tube b (v 0.0 -9.0 0.0) (v 0.0 -30.0 0.0) 0.9 6 steel
        b.Box(v 0.0 -31.0 0.0, v 2.0 1.0 2.0, lamp)
        b.Build()

    /// Gasometer »Alte Krone«: hoher Gründerzeit-Druckspeicher mit Stahlkorsett und Druckablass-Düse.
    let private gasometer () =
        let b = MeshBuilder()
        let soot = MeshColor.rgb 0.09 0.08 0.08
        let copper = MeshColor.metal 0.46 0.25 0.14
        tube b (v 0.0 -88.0 0.0) (v 0.0 82.0 0.0) 56.0 16 rust
        tube b (v 0.0 -106.0 0.0) (v 0.0 -84.0 0.0) 38.0 12 darkSteel
        tube b (v 0.0 -128.0 0.0) (v 0.0 -104.0 0.0) 18.0 10 soot
        tube b (v 0.0 80.0 0.0) (v 0.0 104.0 0.0) 42.0 16 copper
        tube b (v 0.0 104.0 0.0) (v 0.0 116.0 0.0) 18.0 12 steel
        // Vier Stahlreifen und acht senkrechte Führungsstreben (klassisches Teleskop-Gasometer).
        for y in [ -64.0; -22.0; 22.0; 64.0 ] do
            tube b (v 0.0 (y - 3.5) 0.0) (v 0.0 (y + 3.5) 0.0) 60.0 16 darkSteel
        for i in 0 .. 7 do
            let a = tau * float i / 8.0
            let r = 63.0
            beam b (v (cos a * r) -88.0 (sin a * r)) (v (cos a * r) 98.0 (sin a * r)) 2.4 steel
            beam b (v (cos a * r) 98.0 (sin a * r)) (v (cos a * 40.0) 106.0 (sin a * 40.0)) 1.8 steel
        // Seitliche Druckrohre zur Kühlsegel-Aufnahme.
        for s in [ -1.0; 1.0 ] do
            beam b (v (s * 56.0) 10.0 0.0) (v (s * 96.0) 10.0 0.0) 5.5 steel
            b.Box(v (s * 92.0) 10.0 0.0, v 9.0 14.0 12.0, darkSteel)
        b.Build()

    /// Breites Kühlsegel / Radiator-Flügel für »Alte Krone«.
    let private coolSail () =
        let b = MeshBuilder()
        let fin = MeshColor.metal 0.16 0.24 0.30
        let edge = MeshColor.glow 0.24 0.72 0.88 0.55
        beam b (v -82.0 0.0 0.0) (v 82.0 0.0 0.0) 3.2 steel
        for s in [ -1.0; 1.0 ] do
            b.Box(v 0.0 (s * 24.0) 0.0, v 78.0 21.0 1.4, fin)
            for k in -3 .. 3 do
                beam b (v (float k * 23.0) 0.0 0.0) (v (float k * 23.0) (s * 45.0) 0.0) 1.5 darkSteel
            b.Box(v 0.0 (s * 45.5) 0.0, v 78.0 0.9 1.8, edge)
        b.Build()

    /// Filterbank »Dritte Lunge«: massive Gebläsewand mit vier Schächten und AETHER-Warntafel.
    let private filterWall () =
        let b = MeshBuilder()
        let casing = MeshColor.rgb 0.22 0.20 0.19
        let slate = MeshColor.metal 0.11 0.13 0.15
        b.Box(v 0.0 0.0 0.0, v 72.0 28.0 14.0, casing)
        b.Box(v 0.0 30.0 0.0, v 75.0 3.0 16.0, darkSteel)
        b.Box(v 0.0 -30.0 0.0, v 75.0 3.0 16.0, darkSteel)
        for k in 0 .. 3 do
            let x = -48.0 + float k * 32.0
            tube b (v x 0.0 -16.0) (v x 0.0 16.0) 12.5 12 slate
            tube b (v x 0.0 -18.0) (v x 0.0 -14.0) 14.0 12 steel
            tube b (v x 0.0 14.0) (v x 0.0 18.0) 14.0 12 steel
            beam b (v (x - 12.0) 0.0 -15.0) (v (x + 12.0) 0.0 -15.0) 1.1 steel
            beam b (v x -12.0 -15.0) (v x 12.0 -15.0) 1.1 steel
            // Auslassrohre nach unten.
            tube b (v x -30.0 0.0) (v x -52.0 0.0) 5.5 8 rust
        // AETHER-Grenzwerttafel an der Ostflanke.
        b.Box(v 84.0 8.0 0.0, v 8.0 14.0 2.5, darkSteel)
        beam b (v 72.0 8.0 0.0) (v 82.0 8.0 0.0) 1.8 steel
        b.Build()

    /// Alte Schichtcontainer an der Kühlhalde. Das Wohnviertel selbst steht im Oberdeck.
    let private bunkBlock () =
        let b = MeshBuilder()
        let plate = MeshColor.rgb 0.30 0.16 0.09
        let shield = MeshColor.metal 0.14 0.15 0.17
        b.Box(v 0.0 2.0 0.0, v 26.0 12.0 16.0, ivory)
        b.Box(v 0.0 15.0 0.0, v 28.0 2.2 18.0, plate)
        // Hitzeschild nach unten (-Y zeigt zur Lavawelt!).
        b.Box(v 0.0 -14.5 0.0, v 34.0 2.6 24.0, shield)
        for s in [ -1.0; 1.0 ] do
            beam b (v (s * 24.0) -12.5 -14.0) (v (s * 24.0) 12.0 -14.0) 1.6 darkSteel
            beam b (v (s * 24.0) -12.5 14.0) (v (s * 24.0) 12.0 14.0) 1.6 darkSteel
            // Natriumlicht-Fensterbänder.
            for k in -2 .. 2 do
                b.Box(v (float k * 9.0) 4.0 (s * 16.4), v 3.0 1.6 0.4, lamp)
        // Kühlrippen an der Oberseite (+Y).
        for k in -3 .. 3 do
            b.Box(v (float k * 7.0) 20.5 0.0, v 0.9 4.5 13.0, steel)
        b.Build()

    /// Offener Schlacketiegel für den Konvoi »Glutfluss«.
    let private crucible () =
        let b = MeshBuilder()
        let soot = MeshColor.rgb 0.07 0.06 0.06
        tube b (v 0.0 -11.0 0.0) (v 0.0 7.0 0.0) 16.5 12 soot
        tube b (v 0.0 5.0 0.0) (v 0.0 9.0 0.0) 18.5 12 steel
        // Glühende Schlackefläche oben im Tiegel.
        tube b (v 0.0 7.2 0.0) (v 0.0 8.2 0.0) 14.5 12 ember
        for s in [ -1.0; 1.0 ] do
            b.Box(v (s * 20.0) 1.0 0.0, v 3.5 3.0 4.0, darkSteel)
            beam b (v (s * 18.0) -9.0 0.0) (v (s * 21.0) 5.0 0.0) 1.4 rust
        b.Build()

    let partMesh part =
        match part with
        | SightPart.OreCamp -> oreCamp ()
        | SightPart.RingBuoy -> ringBuoy ()
        | SightPart.Cable -> cable ()
        | SightPart.ShaftHead -> shaftHead ()
        | SightPart.Planetoid -> planetoid ()
        | SightPart.Headframe -> headframe ()
        | SightPart.Rig -> rig ()
        | SightPart.Buoy -> fst (ProceduralMeshes.approachBuoy ())
        | SightPart.Dish -> dish ()
        | SightPart.Skeleton -> skeleton ()
        | SightPart.Platform -> platform ()
        | SightPart.CometCore -> cometCore ()
        | SightPart.CruiserHalf -> cruiserHalf ()
        | SightPart.CruiserStern -> cruiserStern ()
        | SightPart.Debris -> debris ()
        | SightPart.Container -> container ()
        | SightPart.Gasometer -> gasometer ()
        | SightPart.CoolSail -> coolSail ()
        | SightPart.FilterWall -> filterWall ()
        | SightPart.BunkBlock -> bunkBlock ()
        | SightPart.Crucible -> crucible ()
        | _ -> pylon ()

    let parts = [| SightPart.Rig; SightPart.Buoy; SightPart.Dish; SightPart.Skeleton; SightPart.Platform
                   SightPart.CometCore; SightPart.CruiserHalf; SightPart.Pylon
                   SightPart.Planetoid; SightPart.Headframe; SightPart.OreCamp
                   SightPart.RingBuoy; SightPart.Cable; SightPart.ShaftHead
                   SightPart.CruiserStern; SightPart.Debris; SightPart.Container
                   SightPart.Gasometer; SightPart.CoolSail; SightPart.FilterWall
                   SightPart.BunkBlock; SightPart.Crucible |]

    // ---------------------------------------------------------------------------------
    //  Aufstellung je Sektor

    let private red = v 1.0 0.12 0.06
    let private amber = v 1.0 0.58 0.14
    let private white = v 0.95 0.95 1.0
    let private cyan = v 0.25 0.85 1.0
    let private orange = v 1.0 0.36 0.06
    let private yellow = v 1.0 0.78 0.12
    let private green = v 0.25 1.0 0.35

    let private beacon offset color size period phase =
        { Offset = offset; Color = color; Size = size; Period = period; Phase = phase }

    let private sight name position heading parts beacons radius =
        { Name = name; Position = position; Rotation = yaw heading; Parts = parts; Beacons = beacons; Radius = radius; Tail = None }

    let private one part = [| part, Vec3.zero, Quat.identity, 1.0 |]

    /// Bohrturm; ein stillgelegter (Name enthält »stillgelegt«) hat keine Fackel und kein Flutlicht mehr.
    let private drillRig (name: string) position heading =
        let active = not (name.Contains "stillgelegt")
        sight name position heading (one SightPart.Rig)
            [| yield beacon (v 0.0 72.0 0.0) red 9.0 1.6 0.0
               yield beacon (v 21.0 3.5 21.0) amber 5.0 0.0 0.0
               yield beacon (v -21.0 3.5 -21.0) amber 5.0 0.0 0.0
               yield beacon (v 34.0 26.0 0.0) white 4.0 2.4 0.3
               if active then
                   // Fackel: zwei unruhig flackernde Flammenzungen an der Spitze des Auslegers.
                   yield beacon (v -32.0 17.5 29.0) orange 22.0 0.31 0.0
                   yield beacon (v -32.5 19.5 29.5) (v 1.0 0.75 0.3) 11.0 0.23 0.4
                   for sx, sz, h in [ 1.0, 1.0, 22.0; -1.0, -1.0, 22.0; 1.0, -1.0, 44.0; -1.0, 1.0, 44.0 ] do
                       let inset = 8.0 - 5.0 * h / 65.0
                       yield beacon (v (sx * (inset + 1.0)) (10.0 + h) (sz * (inset + 1.0))) white 4.5 0.0 0.0 |] 90.0

    /// Die zwölf Stimmen: Notbojen im Ring, die Lichter laufen reihum.
    let private buoyRing name position color echo =
        let n = 12
        let parts = Array.init n (fun i ->
            let a = tau * float i / float n
            SightPart.Buoy, v (cos a * 110.0) (sin (a * 3.0) * 9.0) (sin a * 110.0), yaw a, 5.0)
        let beacons = Array.init n (fun i ->
            let a = tau * float i / float n
            beacon (v (cos a * 110.0) (sin (a * 3.0) * 9.0 + 7.5) (sin a * 110.0)) color 6.0 (if echo then -200. - float i else 3.) (float i / float n))
        sight name position 0.0 parts beacons 125.0

    /// Bojenkreis in Endgröße: zwölf Markierungsbojen, verbunden durch eine Sperrkette mit Lauflicht.
    /// `shaft`: in der Mitte steht der Schachtkopf.
    let private markerRing name position color shaft =
        let n = 12
        let radius = 110.0
        let at i =
            let a = tau * float i / float n
            v (cos a * radius) (sin (a * 3.0) * 9.0) (sin a * radius)
        let parts =
            [| for i in 0 .. n - 1 do
                   yield SightPart.RingBuoy, at i, yaw (tau * float i / float n), 1.0
                   let p, q = at i + v 0.0 0.6 0.0, at (i + 1) + v 0.0 0.6 0.0
                   yield SightPart.Cable, p, Quat.lookRotation (q - p) Vec3.up, Vec3.distance p q / CableLength
               if shaft then yield SightPart.ShaftHead, Vec3.zero, Quat.identity, 1.0 |]
        let beacons =
            [| for i in 0 .. n - 1 do
                   // Laterne im Käfig, daneben drei Lauflichter auf der Kette; das Licht läuft reihum.
                   yield beacon (at i + v 0.0 12.1 0.0) color 7.0 4.0 (1.0 - float i / float n)
                   for k in 1 .. 3 do
                       let t = float k / 4.0
                       let p = Vec3.lerp (at i) (at (i + 1)) t + v 0.0 (0.6 - 18.0 * t * (1.0 - t)) 0.0
                       yield beacon p color 2.6 4.0 (1.0 - (float i + t) / float n)
               if shaft then
                   yield beacon (v 0.0 -4.0 0.0) orange 34.0 5.0 0.0
                   for k in 0 .. 3 do
                       let a = tau * float k / 4.0 + 0.4
                       yield beacon (v (cos a * 23.0) 16.8 (sin a * 23.0)) amber 5.0 0.0 0.0
                   yield beacon (v 0.0 13.5 -23.0) red 9.0 2.0 0.0
                   // Schachtatem: bei Gelb glimmt der Kopf, bei Rot steht eine Glutsäule über dem Schacht.
                   for k in 0 .. 8 do
                       yield beacon (v 0.0 (20.0 + 30.0 * float k) 0.0) orange (40.0 - 2.5 * float k) (float -ShiftClock.LampShaft) 0.0 |]
        sight name position 0.0 parts beacons 125.0

    let private dishArray name position heading =
        let parts = [| for x in -1 .. 1 do for z in -1 .. 1 do yield SightPart.Dish, v (float x * 55.0) 0.0 (float z * 55.0), yaw (float (x * 3 + z) * 0.7), 1.0 |]
        let beacons = [| for x in -1 .. 1 do for z in -1 .. 1 do yield beacon (v (float x * 55.0) 14.0 (float z * 55.0)) cyan 5.0 2.2 (float ((x + 1) * 3 + z + 1) * 0.07) |]
        sight name position heading parts beacons 100.0

    /// Rumpfgerippe; `working`: an der Helling wird noch geschweißt, sonst flackert nur ein sterbendes Gerüstlicht.
    let private hullSkeleton name position heading working =
        sight name position heading (one SightPart.Skeleton)
            [| yield beacon (v 0.0 10.0 -72.0) amber 6.0 0.0 0.0
               yield beacon (v -31.0 28.0 -55.0) red 6.0 1.4 0.0
               yield beacon (v 31.0 28.0 -55.0) red 6.0 1.4 0.5
               yield beacon (v 0.0 -12.0 62.0) white 5.0 0.0 0.0
               yield beacon (v -27.0 12.8 -32.0) amber 4.0 0.0 0.0
               if working then
                   yield beacon (v -27.0 12.8 8.0) amber 4.0 0.0 0.0
                   // Schweißpunkte an halbfertigen Spanten: grellblaues Flackern.
                   yield beacon (v -14.0 -14.0 5.0) (v 0.7 0.85 1.0) 7.0 0.17 0.0
                   yield beacon (v 15.0 -9.0 -25.0) (v 0.7 0.85 1.0) 6.0 0.23 0.5
                   yield beacon (v 8.0 2.0 -55.0) amber 5.0 0.0 0.0
               else
                   yield beacon (v -27.0 12.8 8.0) white 5.0 0.13 0.3 |] 95.0

    /// Baulichter für die drei Baustufen am Erzleichter: Gerüst (bernstein), Schweißpunkte (blau), Positionslichter.
    let private withBuildLights (s: Sight) =
        let lamp stage = float -(ShiftClock.LampBuild + stage)
        let extra =
            [| for z in [ -48.0; -16.0; 16.0; 48.0 ] do
                   yield beacon (v -30.0 22.0 z) amber 4.5 (lamp 1) 0.0
                   yield beacon (v 30.0 22.0 z) amber 4.5 (lamp 1) 0.0
               for p in [ v -12.0 -10.0 30.0; v 14.0 -6.0 -8.0; v -6.0 6.0 -40.0 ] do
                   yield beacon p (v 0.7 0.85 1.0) 7.0 (lamp 2) 0.0
               yield beacon (v 0.0 30.0 -70.0) red 7.0 (lamp 3) 0.0
               yield beacon (v -34.0 4.0 60.0) red 6.0 (lamp 3) 0.0
               yield beacon (v 34.0 4.0 60.0) (v 0.3 1.0 0.4) 6.0 (lamp 3) 0.0 |]
        { s with Beacons = Array.append s.Beacons extra }

    let private gunPlatform name position heading =
        sight name position heading (one SightPart.Platform)
            [| beacon (v 12.0 31.5 12.0) red 8.0 1.2 0.0
               beacon (v 0.0 13.5 -27.0) amber 4.0 0.0 0.0 |] 45.0

    let private comet name position (sunDir: Vec3) =
        { Name = name; Position = position; Rotation = Quat.identity
          Parts = [| SightPart.CometCore, Vec3.zero, yaw 0.4, 1.0 |]
          Beacons = [| beacon (v 0.0 0.0 0.0) (v 0.55 0.8 1.0) 70.0 0.0 0.0 |]
          Radius = 60.0
          // Der Schweif zeigt von der Sonne weg.
          Tail = Some (Vec3.normalize (sunDir * -1.0), 380.0) }

    let private cruiserWreck name position heading =
        sight name position heading
            [| SightPart.CruiserHalf, v -40.0 0.0 -110.0, Quat.fromAxisAngle Vec3.unitZ 0.35, 1.0
               SightPart.CruiserStern, v 30.0 18.0 120.0, yaw Math.PI * Quat.fromAxisAngle Vec3.unitZ -0.6, 1.0 |]
            [| beacon (v -40.0 0.0 0.0) orange 14.0 0.37 0.0
               beacon (v 30.0 18.0 10.0) orange 12.0 0.53 0.4
               beacon (v -60.0 -2.0 -80.0) orange 6.0 0.29 0.2 |] 150.0

    /// Ein Komet im Großformat: Kern und Schweif sind quer durch den Sektor zu sehen.
    let private bigComet name position (sunDir: Vec3) =
        { Name = name; Position = position; Rotation = Quat.identity
          Parts = [| SightPart.CometCore, Vec3.zero, yaw 1.1, 3.0 |]
          Beacons = [| beacon Vec3.zero (v 0.55 0.8 1.0) 210.0 0.0 0.0 |]
          Radius = 180.0
          Tail = Some (Vec3.normalize (sunDir * -1.0), 1700.0) }

    /// Förderturm »Zeche Null« (eigenes Modell), mit Positionslichtern bis über die Seilscheiben.
    let private headframeSight name position heading =
        sight name position heading (one SightPart.Headframe)
            [| beacon (v 0.0 346.0 0.0) red 26.0 2.2 0.0
               beacon (v 0.0 266.0 0.0) red 14.0 2.2 0.5
               beacon (v 0.0 130.0 40.0) red 10.0 2.2 0.25
               beacon (v -58.0 45.0 -160.0) amber 13.0 0.0 0.0
               beacon (v 58.0 45.0 -160.0) amber 13.0 0.0 0.0
               beacon (v -58.0 45.0 62.0) amber 13.0 0.0 0.0
               beacon (v 58.0 45.0 62.0) amber 13.0 0.0 0.0
               beacon (v -22.0 22.0 -100.0) amber 9.0 0.0 0.0
               // Die halbe Leuchtschrift »0« auf dem Dach stottert.
               beacon (v 4.0 64.0 -108.0) orange 30.0 0.27 0.0
               beacon (v 0.0 64.0 -116.0) orange 22.0 0.19 0.5 |] 380.0

    /// Die Dicke Berta als Bauwerk: das Modell des Brockens und das Arbeitslicht an der Abbauwand.
    let private bertaSight name =
        let quarry = Vec3.normalize (v 340.0 96.0 -120.0)
        let side = Vec3.normalize (Vec3.cross quarry Vec3.up)
        let up = Vec3.cross side quarry
        let face = quarry * (SectorFields.BertaRadius * 0.80)
        { Name = name; Position = SectorFields.dickeBerta; Rotation = Quat.identity
          Parts = one SightPart.Planetoid
          Beacons =
            [| for x, y in [ -62.0, 40.0; 58.0, 34.0; -50.0, -52.0; 52.0, -48.0; 0.0, 66.0 ] do
                   yield beacon (face + side * x + up * y + quarry * 30.0) amber 12.0 0.0 0.0
               yield beacon (face + side * -40.0 + up * 10.0 + quarry * 162.0) red 9.0 1.8 0.0 |]
          Radius = SectorFields.BertaRadius + 40.0; Tail = None }

    /// Schürflager über einem Erznest (Modell im Maßstab 1,6): Flutlicht an den Ecken, der Erzhaufen glimmt.
    let private oreCampSight name index (nest: OreNest) heading =
        let k = 1.6
        { Name = name; Position = nest.Center + v 0.0 (nest.Spread * 1.1 + 75.0) 0.0; Rotation = yaw heading
          Parts = [| SightPart.OreCamp, Vec3.zero, Quat.identity, k |]
          Beacons =
            [| for x, z in [ -28.0, -15.0; 28.0, -15.0; -28.0, 15.0; 28.0, 15.0 ] do
                   yield beacon (v x 24.0 z * k) amber 9.0 0.0 0.0
               // Der Erzhaufen glüht nach der Ergiebigkeit des Nests; darüber blinkt Bernstein bei reicher Ader.
               yield beacon (v -14.0 22.0 0.0 * k) cyan 24.0 (float -(ShiftClock.LampNest + index)) 0.0
               yield beacon (v 0.0 70.0 0.0 * k) amber 18.0 (float -(ShiftClock.LampRich + index)) 0.0
               yield beacon (v 46.0 21.0 8.0 * k) cyan 7.0 0.0 0.0
               yield beacon (v 0.0 -32.0 0.0 * k) white 12.0 0.0 0.0
               yield beacon (v 18.0 47.0 8.0 * k) red 8.0 1.9 0.0
               yield beacon (v -64.0 28.0 0.0 * k) red 6.0 1.9 0.5 |]
          Radius = 115.0; Tail = None }

    /// Der zerbrochene Kreuzer des Schiffsfriedhofs: Bug- und Heckhälfte mit Glut an den Bruchstellen, dazwischen
    /// ein Trümmerstrom aus Rumpfplatten und Trägern, dazu ein Spantengerippe, ein Plattformrest und verlorene Container.
    let private graveyard name position =
        let bow = v -90.0 0.0 -260.0, Quat.fromAxisAngle Vec3.unitZ 0.35, 2.2
        let stern = v 70.0 40.0 280.0, yaw Math.PI * Quat.fromAxisAngle Vec3.unitZ -0.6, 2.2
        let on (p: Vec3, q: Quat, k: float) (local: Vec3) = p + Quat.rotateVec3 q (local * k)
        let part kind (p: Vec3, q: Quat, k: float) = kind, p, q, k
        let rng = Rng(5150)
        let tumble () =
            let axis = v (rng.Range(-1.0, 1.0)) (rng.Range(-1.0, 1.0)) (rng.Range(-1.0, 1.0)) + v 0.0 0.05 0.0
            Quat.fromAxisAngle (Vec3.normalize axis) (rng.Range(0.0, tau))
        let gapA, gapB = on bow (v 0.0 0.0 112.0), on stern (v 0.0 0.0 112.0)
        // Trümmerstrom: dicht zwischen den Bruchstellen, nach außen hin dünner.
        let debris =
            Array.init 24 (fun _ ->
                let t = rng.Range(-0.6, 1.6)
                let spread = 25.0 + 120.0 * abs (t - 0.5)
                let off = v (rng.Range(-1.0, 1.0)) (rng.Range(-0.7, 0.7)) (rng.Range(-1.0, 1.0)) * spread
                Vec3.lerp gapA gapB t + off, tumble (), rng.Range(1.4, 3.6))
        let crates =
            Array.init 7 (fun _ ->
                v -230.0 -80.0 150.0 + v (rng.Range(-70.0, 70.0)) (rng.Range(-30.0, 30.0)) (rng.Range(-70.0, 70.0)), tumble (), rng.Range(1.5, 2.1))
        sight name position 0.0
            [| yield part SightPart.CruiserHalf bow
               yield part SightPart.CruiserStern stern
               yield SightPart.Skeleton, v 260.0 -90.0 -60.0, yaw 1.1 * Quat.fromAxisAngle Vec3.unitZ 0.5, 1.5
               yield SightPart.Platform, v -200.0 130.0 -20.0, Quat.fromAxisAngle Vec3.unitZ 1.9, 1.5
               for d in debris do yield part SightPart.Debris d
               for c in crates do yield part SightPart.Container c |]
            [| // Glut an beiden Bruchstellen, unruhig flackernd.
               yield beacon (on bow (v 0.0 0.0 108.0)) orange 30.0 0.37 0.0
               yield beacon (on bow (v 9.0 5.0 110.0)) orange 16.0 0.23 0.6
               yield beacon (on stern (v 0.0 0.0 108.0)) orange 26.0 0.53 0.4
               yield beacon (on stern (v -8.0 -4.0 110.0)) orange 14.0 0.29 0.2
               // Notlicht hinter der Brücke, Restglut in der oberen Düse, die Brandlöcher.
               yield beacon (on bow (v -3.0 21.6 34.0)) red 9.0 0.41 0.1
               yield beacon (on stern (v 0.0 5.0 -18.0)) orange 16.0 0.0 0.0
               for z in [ 30.0; 75.0 ] do yield beacon (on bow (v -22.5 -2.0 z)) orange 9.0 0.31 (z / 100.0)
               // Glimmende Trümmer und der Peilsender der Fracht.
               for k in 0 .. 5 do
                   let p, q, sc = debris.[k]
                   yield beacon (p + Quat.rotateVec3 q (v 5.6 4.1 -0.5 * sc)) orange 5.0 (0.19 + 0.04 * float k) (float k * 0.17)
               let p, q, sc = crates.[0]
               yield beacon (p + Quat.rotateVec3 q (v 0.0 8.6 0.0 * sc)) amber 7.0 3.0 0.0
               // Kurzschluss im Gerippe und ein letztes Positionslicht.
               yield beacon (v 260.0 -90.0 -60.0) white 9.0 0.13 0.0
               yield beacon (v -200.0 150.0 -20.0) red 10.0 2.6 0.0 |] 520.0

    /// Tonnenstrich: Bojen in festen Abständen entlang eines Wegs. Das Lauflicht läuft zum Ziel,
    /// und im Vorbeiflug liest man an den Bojen Tempo und Strecke ab. `offset` hält den Strich
    /// neben den Flugbahnen des Linienverkehrs.
    let private buoyLane name (start: Vec3) (target: Vec3) (offset: Vec3) spacing color =
        let reach = target - start
        let length = Vec3.length reach
        let dir = reach * (1.0 / length)
        let first, last = 520.0, length - 320.0
        let n = max 2 (int ((last - first) / spacing) + 1)
        let local i = dir * ((last - first) * (float i / float (n - 1) - 0.5))
        { Name = name; Position = start + dir * ((first + last) * 0.5) + offset; Rotation = Quat.identity
          Parts = Array.init n (fun i -> SightPart.Buoy, local i, Quat.identity, 4.0)
          Beacons = Array.init n (fun i -> beacon (local i + v 0.0 6.0 0.0) color 6.0 2.4 (1.0 - float i / float n))
          Radius = (last - first) * 0.5 + 30.0; Tail = None }

    /// Masten in einer Reihe entlang der lokalen Z-Achse: Toppfeuer im Wechseltakt, zwei Grubenlaternen
    /// an jeder Rahe. `strung`: zwischen den Masten hängt eine Signalleine, auf der ein Lauflicht wandert.
    let private mastLine name position heading count spacing color period strung =
        let at i = v 0.0 (float (i % 2) * 6.0) ((float i - float (count - 1) / 2.0) * spacing)
        let line i = at i + v 0.0 17.0 0.0
        let parts =
            [| for i in 0 .. count - 1 do
                   yield SightPart.Pylon, at i, Quat.identity, 1.0
                   if strung && i < count - 1 then
                       let p, q = line i, line (i + 1)
                       yield SightPart.Cable, p, Quat.lookRotation (q - p) Vec3.up, Vec3.distance p q / CableLength |]
        let beacons =
            [| for i in 0 .. count - 1 do
                   yield beacon (at i + v 0.0 23.6 0.0) color 6.0 period (if i % 2 = 0 then 0.0 else 0.5)
                   for side in [ -1.0; 1.0 ] do yield beacon (at i + v (side * 9.0) 11.2 0.0) amber 3.2 0.0 0.0
                   // Die Schichtampel unter der Bühne zeigt den Schichttakt (nur an der bespannten Reihe).
                   if strung then
                       for y, c, code in [ 4.4, red, ShiftClock.LampRed; 2.0, yellow, ShiftClock.LampYellow; -0.4, green, ShiftClock.LampGreen ] do
                           for z in [ -1.25; 1.25 ] do yield beacon (at i + v 0.0 y z) c 2.4 (float -code) 0.0
                   if strung && i < count - 1 then
                       let sag = 4.5 * Vec3.distance (line i) (line (i + 1)) / CableLength
                       for k in 1 .. 3 do
                           let t = float k / 4.0
                           let p = Vec3.lerp (line i) (line (i + 1)) t + v 0.0 (-4.0 * sag * t * (1.0 - t)) 0.0
                           yield beacon p color 2.4 3.2 (1.0 - (float i + t) / float count) |]
        sight name position heading parts beacons (spacing * float count / 2.0)

    let private sights =
        Universe.sectors |> Array.mapi (fun i sector ->
            let spots = (SectorFields.planFor i).Hotspots
            let at k = spots.[min k (spots.Length - 1)]
            match sector.Id with
            | "outer-belt" ->
                [| drillRig "Bohrturm »Alte Hoffnung« · stillgelegt" (at 0) 0.4
                   drillRig "Bohrturm »Neues Glück«" (at 1) 2.1
                   markerRing "Bojenkreis »Sohle Dreizehn«" (at 2) amber true
                   mastLine "Signalmasten »Letzte Schicht«" (at 3) 0.3 7 90.0 orange 1.6 true
                   withBuildLights (hullSkeleton "Erzleichter-Gerippe »Kumpel Anton«" (at 4) -0.7 false)
                   // Außenring: Großobjekte, die über fünf Kilometer lesbar bleiben.
                   drillRig "Bohrturm »Bertas Zahn«" (at 5) 1.3
                   bertaSight "Brocken »Dicke Berta«"
                   graveyard "Schiffsfriedhof »Stille Schicht«" (at 6)
                   bigComet "Komet »Grubenlampe«" (at 7) sector.Atmosphere.SunDir
                   headframeSight "Förderturm »Zeche Null« · seit der Gründerzeit kalt" (at 8) 0.9
                   markerRing "Warnbojen »Stummer Hund«" (at 9 + v 0.0 700.0 0.0) red false
                   // Tonnenstriche vom Depot zu Toren und Nestern, neben den Bahnen des Linienverkehrs.
                   let port = sector.Outpost.Position
                   let nests = (SectorFields.planFor i).Nests
                   buoyLane "Tonnenstrich Helios-IV" port sector.Gates.[0].Position (v 0.0 -90.0 0.0) 350.0 cyan
                   buoyLane "Tonnenstrich Drift-9" port sector.Gates.[1].Position (v 0.0 -90.0 0.0) 350.0 cyan
                   buoyLane "Tonnenstrich Kestrel-Ader" port nests.[0].Center (v 0.0 110.0 0.0) 350.0 amber
                   buoyLane "Tonnenstrich Haldenkamm" port nests.[1].Center (v 0.0 110.0 0.0) 350.0 amber
                   buoyLane "Tonnenstrich Firstenstock" port nests.[2].Center (v 110.0 0.0 0.0) 350.0 amber
                   buoyLane "Tonnenstrich Dicke Berta" port nests.[3].Center (v 0.0 110.0 0.0) 500.0 amber
                   // Über jedem Erznest steht ein Schürflager.
                   oreCampSight "Schürflager Kestrel-Ader" 0 nests.[0] 0.6
                   oreCampSight "Schürflager Haldenkamm" 1 nests.[1] 2.4
                   oreCampSight "Schürflager Firstenstock" 2 nests.[2] -1.1
                   oreCampSight "Schürflager Bertas Schürze" 3 nests.[3] 3.6 |]
            | "slag-refinery" ->
                let port = sector.Outpost.Position
                let nests = (SectorFields.planFor i).Nests
                // Malochergasse mit räumlich wandernder Abstich-Wellenlampe (LampWaveBase + 0..5).
                let waveMasts =
                    let baseSight = mastLine "Schlackemasten »Malochergasse«" (v -513.0 -20.0 68.0) -0.67 6 95.0 orange 2.0 false
                    let waveBeacons =
                        [| for k in 0 .. 5 do
                               yield beacon (v 0.0 (float (k % 2) * 6.0 + 18.0) ((float k - 2.5) * 95.0)) red 13.0 (float -(SlagCycle.LampWaveBase + k)) 0.0 |]
                    { baseSight with Beacons = Array.append baseSight.Beacons waveBeacons }
                let drill =
                    let baseDrill = drillRig "Schlackebohrer »Glück auf«" (at 1) 1.2
                    { baseDrill with Beacons = Array.append baseDrill.Beacons [| beacon (v 0.0 16.0 0.0) orange 15.0 (float -SlagCycle.LampFurnace) 0.0 |] }
                let krone =
                    sight "Gasometer »Alte Krone«" HeatRules.alteKrone 0.25
                        [| SightPart.Gasometer, Vec3.zero, Quat.identity, 1.0
                           SightPart.CoolSail, v -182.0 10.0 0.0, Quat.identity, 1.0
                           SightPart.CoolSail, v 182.0 10.0 0.0, Quat.identity, 1.0 |]
                        [| beacon (v 0.0 120.0 0.0) amber 16.0 0.0 0.0
                           beacon (v 0.0 -132.0 0.0) orange 18.0 (float -SlagCycle.LampFurnace) 0.0
                           beacon (v -260.0 10.0 0.0) cyan 10.0 2.4 0.0
                           beacon (v 260.0 10.0 0.0) cyan 10.0 2.4 0.5 |]
                        280.0
                let lunge =
                    sight "Filterbank »Dritte Lunge«" HeatRules.dritteLunge 0.5
                        (one SightPart.FilterWall)
                        [| beacon (v 0.0 34.0 0.0) amber 10.0 2.2 0.0
                           beacon (v -48.0 24.0 16.0) amber 12.0 (float -(SlagCycle.LampFilterBase + 1)) 0.0
                           beacon (v 0.0 24.0 16.0) white 14.0 (float -(SlagCycle.LampFilterBase + 2)) 0.0
                           beacon (v 48.0 24.0 16.0) cyan 12.0 (float -(SlagCycle.LampFilterBase + 3)) 0.0
                           beacon (v 84.0 12.0 4.0) red 12.0 (float -SlagCycle.LampFilterClean) 0.0 |]
                        130.0
                let watch =
                    sight "Haldenschicht »Kalte Wache«" (nests.[1].Center + v 0. 235. 0.) -0.45
                        [| SightPart.BunkBlock, v -72.0 0.0 0.0, Quat.identity, 1.0
                           SightPart.BunkBlock, Vec3.zero, yaw 0.12, 1.15
                           SightPart.BunkBlock, v 76.0 14.0 -22.0, yaw -0.18, 0.95
                           SightPart.Cable, v -46.0 8.0 0.0, Quat.lookRotation (v 46.0 0.0 0.0) Vec3.up, 46.0 / CableLength
                           SightPart.Cable, v 26.0 12.0 -4.0, Quat.lookRotation (v 50.0 4.0 -18.0) Vec3.up, 53.0 / CableLength |]
                        [| beacon (v -72.0 26.0 0.0) amber 9.0 0.0 0.0
                           beacon (v 0.0 30.0 0.0) amber 11.0 0.0 0.0
                           beacon (v 76.0 38.0 -22.0) amber 9.0 0.0 0.0
                           beacon (v -72.0 12.0 20.0) cyan 6.0 3.0 0.0 |]
                        145.0
                // Warnbojen »Brennkammer« hängen um die obere Kante der Rußwand, damit man sie vom Hafen aus liest.
                let chamberRing =
                    markerRing "Warnbojen »Brennkammer«" (HeatRules.brennkammer + v 0.0 320.0 0.0) red false
                [| waveMasts
                   drill
                   krone
                   lunge
                   watch
                   chamberRing
                   // Tonnenstriche nach universeller Zeichensprache (türkis = Weg/Kühlung, bernstein = Arbeit).
                   buoyLane "Tonnenstrich Kestrel-Tor" port sector.Gates.[0].Position (v -40. -120. 80.) 360. cyan
                   buoyLane "Tonnenstrich Kepler-Tor" port sector.Gates.[1].Position (v 80. 80. 0.) 400. cyan
                   buoyLane "Tonnenstrich Raureif-Tor" port sector.Gates.[2].Position (v 120. 0. 160.) 320. cyan
                   buoyLane "Tonnenstrich Pumpwerk" port HeatRules.pumpwerk (v 120.0 95.0 0.0) 320.0 cyan
                   buoyLane "Tonnenstrich Schlackenzunge" port nests.[0].Center (v -110.0 110.0 0.0) 260.0 amber
                   buoyLane "Tonnenstrich Alte Krone" port HeatRules.alteKrone (v 40. 0. -80.) 300. cyan
                   buoyLane "Tonnenstrich Kühlhalde" port nests.[1].Center (v 120. 0. -80.) 340. amber |]
            | "frontier-drift" ->
                let port = sector.Outpost.Position
                let nests = (SectorFields.planFor i).Nests
                [| buoyRing "Die zwölf Stimmen" (at 0) red true
                   drillRig "Schürferplattform »Eselsbrücke«" (at 1) 3.0
                   oreCampSight "Bojenlager Stimmennest" 0 nests.[0] 0.32
                   oreCampSight "Grubenwacht Schürfergrab" 1 nests.[1] -0.5
                   for k in 0..3 do
                       let gate = sector.Gates.[k]
                       let offset = [|v -170. -130. 0.;v 0. -140. 130.;v 175. -55. 0.;v 0. 175. -165.|]
                       buoyLane ("Bakenlinie " + gate.Label) port gate.Position offset.[k] 375. cyan |]
            | "kepler-yard" ->
                let kBase = hullSkeleton "Kiellegung 0412 · seit elftausend Tagen im Bau" (at 0) 0.9 true
                let rel (p: Vec3) = p - at 0
                let axisBeacons =
                    [| for a in KeplerLayout.nullAchseArches do
                           yield beacon (rel (a + v -140. 0. 0.)) cyan 14. (float -KeplerCycle.LampAxis) 0.0
                           yield beacon (rel (a + v 140. 0. 0.)) cyan 14. (float -KeplerCycle.LampAxis) 0.0
                       yield beacon (rel (KeplerLayout.frostKrater + v 0. 185. 0.)) cyan 22. (float -KeplerCycle.LampRelease) 0.0
                       yield beacon (rel (KeplerLayout.port + v 0. 140. 0.)) white 20. (float -KeplerCycle.LampLaunch) 0.0
                       yield beacon (rel (KeplerLayout.k0412 + v 0. 95. 0.)) white 16. (float -KeplerCycle.LampWeld) 0.0
                       yield beacon (rel (KeplerLayout.zaehlhof + v 0. 115. 0.)) red 18. (float -KeplerCycle.LampScan) 0.0 |]
                [| { kBase with Beacons = Array.append kBase.Beacons axisBeacons }
                   hullSkeleton "Rumpf »Jahrnull«" (at 1) -0.5 true |]
            | "aether-relay" ->
                let timed code (s: Sight) =
                    { s with Beacons=s.Beacons |> Array.mapi (fun i b ->
                          { b with Period = -float (code+i); Size=9. }) }
                [| dishArray "Horchgitter Band 7" (at 0) 0.3 |> timed 400
                   buoyRing "Sperrbojen »Bermudadreieck«" (at 1) red false |> timed 409 |]
            | "morgenlicht-bastion" ->
                [| gunPlatform "Abwehrplattform »Westwacht«" (at 0) 0.8
                   gunPlatform "Abwehrplattform »Nordwacht«" (at 1) -2.4 |]
            | "kaltstrom" ->
                [| comet "Komet »Iskra«" (at 0) sector.Atmosphere.SunDir |]
            | "wracksaum" ->
                [| cruiserWreck "Wrack der »Langen Leine«" (at 0) 0.6
                   drillRig "Bergungsbohrer »Export«" (at 1) -1.0 |]
            | "nordermuend" ->
                let fairway =
                    sight "Dalben-Reihe »Hauptfahrrinne«" (NordermuendLayout.fairwayBuoy 0) 0.0
                        [| for i in 0 .. 7 ->
                               SightPart.RingBuoy, NordermuendLayout.fairwayBuoy i - NordermuendLayout.fairwayBuoy 0, yaw (float i * 0.4), 1.0 |]
                        [| for i in 0 .. 7 ->
                               let pos = NordermuendLayout.fairwayBuoy i - NordermuendLayout.fairwayBuoy 0 + v 0. 12.1 0.
                               beacon pos cyan 11.0 (-float (500 + i)) 0.0 |]
                        1150.0
                let fence =
                    sight "Eigentumsgrenze »Nordergrund«" NordermuendLayout.nordergrund 0.0
                        [| for i in 0 .. 7 ->
                               SightPart.Pylon, NordermuendLayout.nordergrundPylon i - NordermuendLayout.nordergrund + v 0. 28. 0., yaw (float i * Math.PI / 4.0), 1.0 |]
                        [| for i in 0 .. 7 ->
                               let pos = NordermuendLayout.nordergrundPylon i - NordermuendLayout.nordergrund + v 0. 96. 0.
                               beacon pos red 10.5 (-float (512 + i)) 0.0 |]
                        330.0
                [| fairway; fence |]
            | "muensterwall" ->
                let gateBeacons =
                    sight "Stadttor-Leitfeuer »Promenade«" MuensterwallLayout.gateSued 0.0
                        [| for i in 0 .. 3 ->
                               SightPart.RingBuoy, MuensterwallLayout.cityGates.[i] - MuensterwallLayout.gateSued + v 0. -58. 0., yaw (float i * Math.PI * 0.5), 1.0 |]
                        [| for i in 0 .. 3 ->
                               beacon (MuensterwallLayout.cityGates.[i] - MuensterwallLayout.gateSued + v 0. 84. 0.) cyan 12.0 (-float (600 + i)) 0.0 |]
                        1800.0
                let ringMarks =
                    sight "Gleitmarken »Grüner Ring«" MuensterwallLayout.kernCenter 0.0
                        [| for i in 0 .. 11 ->
                               let a = float i * (Math.PI / 6.0)
                               SightPart.RingBuoy, v (cos a * MuensterwallLayout.promenadeRadius) 4. (sin a * MuensterwallLayout.promenadeRadius), yaw a, 1.0 |]
                        [| for i in 0 .. 11 ->
                               let a = float i * (Math.PI / 6.0)
                               beacon (v (cos a * MuensterwallLayout.promenadeRadius) 16. (sin a * MuensterwallLayout.promenadeRadius)) green 9.5 (-float (608 + i)) 0.0 |]
                        1700.0
                let weatherMast =
                    sight "Wetterfeuer »Türmer«" MuensterwallLayout.tuermer 0.0
                        [| SightPart.Pylon, v 0. 180. 0., Quat.identity, 1.0 |]
                        [| beacon (v 0. 252. 0.) amber 13.5 -620.0 0.0 |]
                        260.0
                [| gateBeacons; ringMarks; weatherMast |]
            | _ ->
                [| mastLine "Zollbaken »Sparrenburg«" (at 0) 0.5 8 70.0 amber 1.1 false
                   mastLine "Zollbaken »Teuto«" (at 1) -0.9 8 70.0 amber 1.1 false |])

    let forSector (index: int) = sights.[max 0 (min (sights.Length - 1) index)]

    /// Tonnenstriche und Schürflager führen zu einem anderen Ort oder stehen direkt an ihm.
    /// Bojen und Lampen bleiben zu sehen, eine eigene Marke im Cockpit bekommen sie nicht.
    let private marked =
        sights
        |> Array.map (Array.filter (fun s -> not (s.Name.StartsWith "Tonnenstrich" || s.Name.StartsWith "Schürflager")))

    let markedFor (index: int) = marked.[max 0 (min (marked.Length - 1) index)]

    /// Helligkeit eines Leuchtfeuers zur Zeit `time`: ruhig oder kurz aufblitzend.
    let intensity (b: Beacon) time =
        // Negative Periode: geschaltetes Licht (Schichtampel, Schachtkopf, Baulichter, Ofengang).
        if b.Period < 0.0 then
            let code = int -b.Period
            if code >= 600 then MuensterwallCycle.lamp code time
            elif code >= 500 then NordermuendCycle.lamp code time
            elif code >= 400 then ThetaCycle.lamp time (code-400)
            elif code >= 300 then KeplerCycle.lamp code time
            elif code >= 200 then EchoCycle.lamp time (code - 200)
            elif code >= 100 then SlagCycle.lamp code time else ShiftClock.lamp code time
        elif b.Period = 0.0 then 0.85
        else
            let phase = ((time / b.Period + b.Phase) % 1.0 + 1.0) % 1.0
            0.12 + 0.88 * Math.Pow(max 0.0 (cos (phase * tau)), 8.0)

    let beaconPosition (s: Sight) (b: Beacon) = s.Position + Quat.rotateVec3 s.Rotation b.Offset

    // ---------------------------------------------------------------------------------
    //  Schürfer an den Erznestern

    [<Literal>]
    let MinersPerNest = 2

    [<Literal>]
    let TailPuffs = 16

    let createMiners (sector: int) =
        (SectorFields.planFor sector).Nests
        |> Array.mapi (fun nest _ ->
            Array.init MinersPerNest (fun slot ->
                { Rock = Vec3.zero; RockRadius = 0.0; Position = Vec3.zero; Rotation = Quat.identity
                  Busy = false; Nest = nest; Slot = slot }))
        |> Array.concat

    /// Sucht für jeden Schürfer einen Felsen am Rand seines Nests (Erz zuerst) und stellt
    /// ihn davor. Felsen, die inzwischen zerstört sind, werden neu vergeben.
    let updateMiners (miners: Miner[]) (sector: int) (field: AsteroidField) =
        let nests = (SectorFields.planFor sector).Nests
        let d = field.Data
        let exists (p: Vec3) =
            let mutable found = false
            let mutable i = 0
            while not found && i < field.Count do
                let o = i * AsteroidField.Stride
                let dx = float d.[o] - p.X
                let dy = float d.[o + 1] - p.Y
                let dz = float d.[o + 2] - p.Z
                if dx * dx + dy * dy + dz * dz < 1.0 then found <- true
                i <- i + 1
            found
        for m in miners do
            if not m.Busy || not (exists m.Rock) then
                let nest = nests.[m.Nest]
                // Jeder Schürfer arbeitet auf seiner Seite des Nests.
                let side = v (if m.Slot = 0 then 1.0 else -1.0) 0.2 (if m.Slot = 0 then 0.4 else -0.3)
                let target = nest.Center + Vec3.normalize side * nest.Spread * 0.9
                let mutable best = -1
                let mutable bestScore = Double.MaxValue
                for i in 0 .. field.Count - 1 do
                    let o = i * AsteroidField.Stride
                    let p = v (float d.[o]) (float d.[o + 1]) (float d.[o + 2])
                    let r = float d.[o + 6]
                    if r >= 4.0 && r <= 20.0 && Vec3.distance p nest.Center < nest.Spread * 2.2 then
                        let score = Vec3.distance p target - (if field.Ore.[i] > 0uy then 40.0 else 0.0)
                        if score < bestScore then
                            best <- i
                            bestScore <- score
                if best >= 0 then
                    let o = best * AsteroidField.Stride
                    let rockPos = v (float d.[o]) (float d.[o + 1]) (float d.[o + 2])
                    let r = float d.[o + 6]
                    let outward = Vec3.normalize (rockPos - nest.Center + side * 4.0)
                    m.Rock <- rockPos
                    m.RockRadius <- r
                    m.Position <- rockPos + outward * (r + 22.0) + v 0.0 4.0 0.0
                    m.Rotation <- Quat.lookRotation (rockPos - m.Position) Vec3.up
                    m.Busy <- true
                else m.Busy <- false

    /// Bohrstrahl vom Bug des Schürfers zur Felsoberfläche.
    let drill (m: Miner) =
        let toRock = m.Rock - m.Position
        let length = max 1.0 (Vec3.length toRock - m.RockRadius)
        let nose = m.Position + Vec3.normalize toRock * 6.0
        nose, Vec3.normalize toRock, max 1.0 (length - 6.0)

    // ---------------------------------------------------------------------------------
    //  Zeichnen

    type Models =
        { Parts: InstanceBatch[]
          Miner: InstanceBatch
          Beam: InstanceBatch
          Halo: InstanceBatch
          mutable MinerSector: int
          mutable Miners: Miner[]
          mutable NextScan: float
          Arc: InstanceBatch
          /// Große Brocken im Totfeld (Ort, Radius), zwischen denen Entladungen springen.
          mutable DeadGiants: (Vec3 * float)[] }

    let create (renderer: Renderer) =
        let batch mesh count blend = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) count blend
        let partBatches = parts |> Array.map (fun p -> batch (partMesh p) 96 Opaque)
        for b in partBatches do
            b.Shininess <- 48.0
            b.Specular <- 0.35
        let beamMesh =
            let b = MeshBuilder()
            b.Box(v 0.0 0.0 -0.5, v 0.35 0.35 0.5, MeshColor.glow 1.0 0.62 0.25 1.0)
            b.Build()
        { Parts = partBatches
          Miner = batch (CivilTrafficMeshes.tug ()) 8 Opaque
          Beam = batch beamMesh 8 Additive
          Halo = batch (ProceduralMeshes.glowSprite 12 3) 768 Additive
          MinerSector = -1
          Miners = Array.empty
          NextScan = 0.0
          Arc =
            (let b = MeshBuilder()
             b.Box(v 0.0 0.0 -0.5, v 0.5 0.5 0.5, MeshColor.glow 1.0 1.0 1.0 1.0)
             batch (b.Build()) 64 Additive)
          DeadGiants = Array.empty }

    /// Deckende Bauwerke und Schürfer; vor den additiven Effekten aufrufen.
    let drawOpaque renderer (models: Models) sector (field: AsteroidField) frustum time =
        for b in models.Parts do InstanceBatch.clear b
        InstanceBatch.clear models.Miner
        InstanceBatch.clear models.Beam
        for s in forSector sector do
            if Frustum.intersectsSphere frustum s.Position.X s.Position.Y s.Position.Z (s.Radius + 40.0) then
                for part, offset, rotation, scale in s.Parts do
                    let attitude =
                        if part = SightPart.Dish && sector = ThetaLayout.sector then
                            let axis = Vec3.normalize (OuterRoutes.sites.[sector].Origin - s.Position)
                            let sweep = if ThetaCycle.listening time then 0. else 0.42 * sin (ThetaCycle.phase time * Math.PI/10.)
                            let aim = Vec3.normalize (axis + Vec3.up * sweep)
                            Quat.fromAxisAngle (Vec3.normalize (Vec3.cross Vec3.up aim)) (acos (Vec3.dot Vec3.up aim)) * rotation
                        else s.Rotation * rotation
                    InstanceBatch.push models.Parts.[int part] (s.Position + Quat.rotateVec3 s.Rotation offset)
                        attitude (v scale scale scale) 1.0 1.0 1.0 0.0
        if sector = EchoLayout.sector then
            let p = EchoCycle.courier time
            let q = Quat.lookRotation (EchoCycle.courier (time+0.1) - p) Vec3.up
            InstanceBatch.push models.Miner p q (v 1.8 1.8 1.8) 0.46 0.83 0.74 0.
        if sector = ThetaLayout.sector then
            let p = ThetaCycle.probe time
            let q = Quat.lookRotation (ThetaCycle.probe (time+0.1) - p) Vec3.up
            InstanceBatch.push models.Miner p q (v 1.25 1.25 1.8) 0.79 0.68 0.51 0.
        if models.MinerSector <> sector then
            models.MinerSector <- sector
            models.Miners <- createMiners sector
            models.NextScan <- 0.0
        if time >= models.NextScan then
            updateMiners models.Miners sector field
            models.NextScan <- time + 1.0
            // Die Riesen im Totfeld werden mit dem Schürfer-Takt neu gesucht, falls einer zerschossen wurde.
            models.DeadGiants <- if sector <> DeadField.Sector then Array.empty else DeadField.giants field
        for m in models.Miners do
            if m.Busy then
                let bob = v 0.0 (sin (time * 0.6 + float m.Slot) * 0.8) 0.0
                InstanceBatch.push models.Miner (m.Position + bob) m.Rotation Vec3.one 1.0 1.0 1.0 0.0
                let nose, direction, length = drill m
                let pulse = 0.65 + 0.35 * sin (time * 23.0 + float m.Slot * 2.0)
                InstanceBatch.push models.Beam (nose + bob) (Quat.lookRotation direction Vec3.up) (v pulse pulse length) pulse pulse pulse 1.0
        if sector = 1 then
            for i, (pos, dir, _) in Array.indexed (HeatRules.crucibles time) do
                let q = Quat.lookRotation dir Vec3.up
                InstanceBatch.push models.Parts.[int SightPart.Crucible] pos q Vec3.one 1.0 1.0 1.0 0.0
                ignore i
        for b in models.Parts do if b.Count > 0 then Renderer.draw renderer b
        if models.Miner.Count > 0 then Renderer.draw renderer models.Miner

    /// Streuwert 0..1 aus einer Zahl, für feste Positionen ohne Zufallsgenerator.
    let private hash (n: float) =
        let s = sin (n * 127.1) * 43758.5453
        s - floor s

    /// Glitzernde Eis- und Erzsplitter in einer Wolke um `centre`; jeder Splitter blitzt in seinem eigenen Takt auf.
    let private glints (models: Models) (centre: Vec3) (extent: Vec3) count seed time (cameraRotation: Quat) (viewer: Vec3) =
        for k in 0 .. count - 1 do
            let f = seed + float k
            let twinkle = Math.Pow(max 0.0 (sin (time * (0.7 + hash (f + 0.5)) + f * 3.0)), 8.0)
            if twinkle > 0.02 then
                let p = centre + v ((hash (f + 0.1) - 0.5) * 2.0 * extent.X) ((hash (f + 0.2) - 0.5) * 2.0 * extent.Y) ((hash (f + 0.3) - 0.5) * 2.0 * extent.Z)
                // Wie die Feuer wachsen die Splitter mit der Distanz, bleiben aber feine Punkte.
                let size = max 3.5 (min (Vec3.distance p viewer) 6000.0 * 0.0045)
                InstanceBatch.push models.Halo p cameraRotation (v size size size) (0.55 * twinkle) (0.9 * twinkle) (1.0 * twinkle) 1.0

    /// Das Wanderfeld zieht eine Staubfahne auf seiner Bahn hinter sich her, liegt in einem kalten Schein und glitzert.
    let pushDrift (models: Models) (orbit: DriftOrbit) (centre: Vec3) time (cameraRotation: Quat) (viewer: Vec3) =
        let angle = DriftStream.angleOf orbit centre
        let off = centre - DriftStream.point orbit angle
        InstanceBatch.push models.Halo centre cameraRotation (v 640.0 640.0 640.0) 0.03 0.055 0.07 1.0
        for k in 1 .. 14 do
            let t = float k / 14.0
            let p = DriftStream.point orbit (angle - t * 0.5) + off * (1.0 - t)
            let size = 210.0 + 250.0 * t
            let fade = 0.11 * Math.Pow(1.0 - t, 1.2) + 0.004
            InstanceBatch.push models.Halo p cameraRotation (v size size size) (0.55 * fade) (0.8 * fade) (1.0 * fade) 1.0
        let r = orbit.Tube * 0.8
        glints models centre (v r r r) 14 300.0 time cameraRotation viewer

    /// Totfeld »Stummer Hund«: trüber Staub und statische Entladungen, die zwischen den Riesen überspringen.
    /// Aus der Ferne sieht man es wetterleuchten.
    let private pushDeadField (models: Models) time (lights: Lights) (cameraRotation: Quat) (viewer: Vec3) =
        let dead = (SectorFields.planFor 0).Hotspots.[9]
        for k in 0 .. 6 do
            let f = 500.0 + float k
            let p = dead + v ((hash (f + 0.1) - 0.5) * 900.0) ((hash (f + 0.2) - 0.5) * 420.0) ((hash (f + 0.3) - 0.5) * 900.0)
            let size = 420.0 + 260.0 * hash (f + 0.4)
            InstanceBatch.push models.Halo p cameraRotation (v size size size) 0.035 0.03 0.05 1.0
        let giants = models.DeadGiants
        if giants.Length >= 2 then
            // Vor jedem Blitz glühen seine beiden Endpunkte auf (DeadField.WarnTime). Wer das
            // sieht, hat knapp eine Sekunde, um aus der Bahn zu kommen.
            for s, charge in DeadField.charging giants time do
                let flick = if hash (floor (time * 30.0) + s.Seed) < 0.3 then 0.5 else 1.0
                let glow = (0.25 + 0.75 * charge * charge) * flick
                let size = 40.0 + 80.0 * charge
                for e in [ s.A; s.B ] do
                    InstanceBatch.push models.Halo e cameraRotation (v size size size) (0.6 * glow) (0.75 * glow) (1.0 * glow) 1.0
            // Das Gewitter schwillt an und ab; zwei Kanäle schlagen unabhängig voneinander.
            for s in DeadField.active giants time do
                    let age = time - s.Start
                    let duration = s.Duration
                    let seed = s.Seed
                    let a = s.A
                    let b = s.B
                    let dir = Vec3.normalize (b - a)
                    let side = Vec3.normalize (Vec3.cross dir (if abs dir.Y > 0.9 then Vec3.unitX else Vec3.unitY))
                    let lift = Vec3.cross dir side
                    let span = Vec3.distance a b
                    let flicker = if hash (floor (time * 24.0) + seed) < 0.25 then 0.35 else 1.0
                    let k = flicker * (1.0 - age / duration * 0.5)
                    let jitter = floor (time * 18.0)
                    let segments = 7
                    let point n =
                        if n = 0 then a elif n = segments then b
                        else
                            let t = float n / float segments
                            let amp = span * 0.09 * sin (t * Math.PI)
                            Vec3.lerp a b t + side * ((hash (jitter + seed + float n) - 0.5) * 2.0 * amp)
                            + lift * ((hash (jitter + seed + float n + 0.5) - 0.5) * 2.0 * amp)
                    let thick = max 2.6 (min (Vec3.distance (Vec3.lerp a b 0.5) viewer) 8000.0 * 0.0028)
                    let bolt (p: Vec3) (q: Vec3) width =
                        InstanceBatch.push models.Arc p (Quat.lookRotation (q - p) Vec3.up) (v width width (Vec3.distance p q)) (0.75 * k) (0.86 * k) (1.0 * k) 1.0
                    for n in 0 .. segments - 1 do bolt (point n) (point (n + 1)) thick
                    // Ein Seitenast zuckt aus der Mitte des Blitzes ins Leere.
                    let fork = point 3
                    let mutable tip = fork
                    for n in 1 .. 3 do
                        let f = jitter + seed + 40.0 + float n
                        let next = tip + dir * (span * 0.06) + side * ((hash f - 0.3) * span * 0.12) + lift * ((hash (f + 0.5) - 0.5) * span * 0.12)
                        bolt tip next (thick * 0.55)
                        tip <- next
                    let mid = Vec3.lerp a b 0.5
                    InstanceBatch.push models.Halo mid cameraRotation (v (span * 1.1) (span * 1.1) (span * 1.1)) (0.16 * k) (0.2 * k) (0.32 * k) 1.0
                    for e in [ a; b ] do
                        InstanceBatch.push models.Halo e cameraRotation (v 70.0 70.0 70.0) (0.75 * k) (0.88 * k) (1.0 * k) 1.0
                    if Vec3.distance mid viewer < 1800.0 then
                        Lights.addPoint lights mid.X mid.Y mid.Z (span * 1.4) 0.6 0.75 1.0 (1.6 * k)

    /// Wracks: der Notrufsender blinkt und funkt Ringe aus, an den Bruchkanten schlagen Funken,
    /// ein Leck bläst Gas ab, und im Inneren glimmt es. `sending`: der Notruf läuft noch.
    let pushWrecks (models: Models) (sites: WreckSite[]) (sending: WreckSite -> bool) time (lights: Lights) (cameraRotation: Quat) (viewer: Vec3) =
        for site in sites do
            let distance = Vec3.distance site.Position viewer
            if distance < 2600.0 then
                let world (local: Vec3) = site.Position + Quat.rotateVec3 site.Rotation local
                let near = distance < 450.0
                let seed = site.Position.X * 0.013 + site.Position.Z * 0.007
                if sending site then
                    let tip = world (WreckFields.signalTip site.Kind)
                    let pulse = Math.Pow(max 0.0 (sin (time * 3.3 + seed)), 14.0) + Math.Pow(max 0.0 (sin (time * 3.3 + seed - 0.6)), 14.0)
                    let k = 0.15 + 0.85 * min 1.0 pulse
                    let size = max 4.0 (min distance 2600.0 * 0.009)
                    InstanceBatch.push models.Halo tip cameraRotation (v size size size) (1.0 * k) (0.1 * k) (0.06 * k) 1.0
                    // Funkringe: ein schwacher Schein, der vom Mast wegwächst und verblasst.
                    let ring = (time * 0.5 + seed) - floor (time * 0.5 + seed)
                    let r = 6.0 + 70.0 * ring
                    let fade = 0.12 * (1.0 - ring) * (1.0 - ring)
                    InstanceBatch.push models.Halo tip cameraRotation (v r r r) fade (0.05 * fade) (0.04 * fade) 1.0
                    if near && pulse > 0.3 then
                        Lights.addPoint lights tip.X tip.Y tip.Z 40.0 1.0 0.1 0.05 0.9
                // Funkenschlag: kurze Schauer an wechselnden Bruchstellen.
                let points = WreckFields.sparks site.Kind
                let shot = floor (time * 2.6 + seed)
                let phase = time * 2.6 + seed - shot
                if hash shot < 0.45 then
                    let at = world points.[int (hash (shot + 0.3) * float points.Length) % points.Length]
                    let flash = (1.0 - phase) * (1.0 - phase)
                    InstanceBatch.push models.Halo at cameraRotation (v 3.4 3.4 3.4) (0.8 * flash) (0.85 * flash) (1.0 * flash) 1.0
                    for j in 0 .. 5 do
                        let f = shot * 7.0 + float j
                        let dir = Vec3.normalize (v (hash (f + 0.1) - 0.5) (hash (f + 0.2) - 0.45) (hash (f + 0.3) - 0.5))
                        let p = at + dir * (phase * (5.0 + 6.0 * hash (f + 0.4)))
                        let s = 0.9 * (1.0 - phase)
                        InstanceBatch.push models.Halo p cameraRotation (v s s s) 1.0 (0.75 - 0.35 * phase) (0.3 * (1.0 - phase)) 1.0
                    if near then Lights.addPoint lights at.X at.Y at.Z 18.0 0.8 0.85 1.0 (1.4 * flash)
                // Gasleck: Schwaden treiben aus dem Rumpf und verwehen.
                let leakAt, leakDir = WreckFields.leak site.Kind
                let origin = world leakAt
                let heading = Quat.rotateVec3 site.Rotation (Vec3.normalize leakDir)
                for j in 0 .. 5 do
                    let t = (time * 0.18 + float j / 6.0 + seed) - floor (time * 0.18 + float j / 6.0 + seed)
                    let p = origin + heading * (t * 26.0) + v 0.0 (t * t * 4.0) 0.0
                    let s = 2.0 + 11.0 * t
                    let fade = 0.12 * (1.0 - t) * min 1.0 (t * 6.0)
                    InstanceBatch.push models.Halo p cameraRotation (v s s s) (0.6 * fade) (0.7 * fade) (0.8 * fade) 1.0
                // Glutnester im Inneren atmen langsam.
                for j, e in Array.indexed (WreckFields.embers site.Kind) do
                    let p = world e
                    let k = 0.55 + 0.3 * sin (time * 1.3 + float j * 2.0 + seed) + 0.15 * sin (time * 7.1 + float j)
                    InstanceBatch.push models.Halo p cameraRotation (v 11.0 11.0 11.0) (0.85 * k) (0.26 * k) (0.06 * k) 1.0
                    if near then Lights.addPoint lights p.X p.Y p.Z 22.0 1.0 0.36 0.1 (0.7 * k)

    /// Ofenhausen: Brennkammer-Rußwand, Überdruck-Geysire, wandernde Abstich-Welle,
    /// Glutfluss-Tiegelschein, Alte-Krone-Aufwind und Kühlfahne am Pumpwerk.
    let private pushOfenhausen (models: Models) time (lights: Lights) (cameraRotation: Quat) (viewer: Vec3) =
        let cold = SlagCycle.isColdTap time
        let overburn = SlagCycle.isOverburn time
        // Aus den Spalten lösen sich glühende Tropfen. Die Ofenphase steuert
        // denselben Wärmeschein wie die Rumpflast an der Gesteinsoberfläche.
        if Vec3.distanceSq viewer OfenTerrain.fire.Position < 6300.*6300. then
            let level = SlagCycle.furnaceLevel time
            for centre,r in OfenTerrain.hotRocks do
                let glow = (0.32 + level*0.52) * (1. + 0.1*sin (time*2.7 + centre.X))
                let d = Vec3.distance centre viewer
                InstanceBatch.push models.Halo centre cameraRotation (Vec3.one*(r*3.1)) glow (glow*0.23) (glow*0.04) 1.
                if d < r+410. && not cold then
                    Lights.addPoint lights centre.X centre.Y centre.Z (r+235.) 1. 0.24 0.04 (glow*2.8)
                if r > 70. && d < 2450. && not cold then
                    for j in 0..7 do
                        let f = float j+centre.Z
                        let t = (time*0.25 + hash f) % 1.
                        let a = tau*hash (f+0.9)
                        let p = centre + v (cos a) (hash (f+1.6)-0.25) (sin a)*(r+85.*t) + Vec3.up*(63.*t*t)
                        let k = sin (Math.PI*t)*glow
                        InstanceBatch.push models.Halo p cameraRotation (Vec3.one*(6.+5.*t)) (k*2.) (k*0.86) (k*0.13) 1.
        if Vec3.distanceSq viewer OfenTerrain.reef.Position < 4300.*4300. then
            glints models OfenTerrain.reef.Position (v 440. 295. 635.) 54 512. time cameraRotation viewer
            for j in 0..15 do
                let f = float j
                let t = (time*0.071 + f/16.) % 1.
                let p = OfenTerrain.world OfenTerrain.reef (v (95.*cos (f*2.4)) (87.*sin (f*2.4)) (620.-1240.*t))
                let k = 0.16*sin (Math.PI*t)
                InstanceBatch.push models.Halo p cameraRotation (Vec3.one*181.) (0.16*k) (0.86*k) k 1.
        if Vec3.distanceSq viewer OfenTerrain.scrap.Position < 3200.*3200. then
            glints models OfenTerrain.scrap.Position (v 460. 380. 480.) 32 125. time cameraRotation viewer
        // Türkiser Kondensatvorhang im offenen Schacht. Der Fallstrom endet
        // beim Kalt-Abstich. Die Fenster über den vier Stegen bleiben warm.
        let flow = HeatRules.downflow time
        // Dampf über dem Tauscher. Erst nach dem Wiederanlauf sprüht auch
        // das Löschdepot. Beide Fahnen bleiben am Arbeitsplatz durchscheinend.
        let steam (work: OfenSites.Work) running =
            if running && Vec3.distanceSq viewer work.Site.Position < 4200.*4200. then
                for j in 0..13 do
                    let f = float j
                    let t = (time*0.29 + hash (f+18.)) % 1.
                    let p = OfenSites.world work (v (sin (f*2.7)*31.) (t*142.-31.) (cos (f*2.7)*38.))
                    let k = 0.21*sin (t*Math.PI)
                    InstanceBatch.push models.Halo p cameraRotation (Vec3.one*(24.+t*55.)) (k*0.55) (k*0.86) k 1.
        steam OfenSites.baths true
        steam OfenSites.depot OfenSurvey.depotRunning
        if flow > 0. && Vec3.distanceSq viewer OfenLayout.taukranz < 6500.*6500. then
            for j in 0..27 do
                let i = float j
                let t = (time * flow / 520. + hash (i + 19.)) % 1.
                let a = i * 2.4
                let r = 63. + 22. * hash (i + 81.)
                let p = OfenLayout.taukranz + v (r*cos a) (260. - t*520.) (r*sin a)
                let size = 25. + 12. * sin (t * Math.PI)
                let k = sin (t * Math.PI) * (0.18 + flow/200.)
                InstanceBatch.push models.Halo p cameraRotation (Vec3.one * size) (0.39*k) (0.9*k) k 1.
        if Vec3.distanceSq viewer OfenLayout.glockengrund < 6200.*6200. then
            for x in [-105.;105.] do
                for z in [-105.;105.] do
                    let p = OfenLayout.glockengrund + v x 4. z
                    let size = min 126. (Vec3.distance viewer p * 0.046)
                    InstanceBatch.push models.Halo p cameraRotation (Vec3.one * size) 0.62 0.27 0.06 1.
        // Ruß- & Glutwolke in der Brennkammer.
        for k in 0 .. 11 do
            let f = 700.0 + float k
            let p = HeatRules.brennkammer + v ((hash (f + 0.1) - 0.5) * 900.0) ((hash (f + 0.2) - 0.5) * 520.0) ((hash (f + 0.3) - 0.5) * 900.0)
            let size = 380.0 + 260.0 * hash (f + 0.4)
            let glow = if cold then 0.025 else 0.06
            InstanceBatch.push models.Halo p cameraRotation (v size size size) (glow * 1.1) (glow * 0.42) (glow * 0.20) 1.0
        // Geysir-Vorwarnung (schäumender Fuß) und aktive Fontäne.
        for g, charge in HeatRules.chargingGeysers time do
            let s = 26.0 + 42.0 * charge
            InstanceBatch.push models.Halo g.Base cameraRotation (v s s s) (0.9 * charge) (0.35 * charge) (0.08 * charge) 1.0
        for g in HeatRules.activeGeysers time do
            let mid = Vec3.lerp g.Base g.Top 0.5
            let h = Vec3.distance g.Base g.Top
            InstanceBatch.push models.Arc g.Base (Quat.lookRotation (g.Top - g.Base) Vec3.up) (v 24.0 24.0 h) 1.0 0.38 0.08 1.0
            InstanceBatch.push models.Halo mid cameraRotation (v 120.0 120.0 120.0) 0.42 0.16 0.05 1.0
            if Vec3.distance mid viewer < 1600.0 then
                Lights.addPoint lights mid.X mid.Y mid.Z 320.0 1.0 0.38 0.08 1.5
        // Wandernde Abstich-Welle (Hephaistos → Malochergasse → Schlackenzunge).
        match SlagCycle.wavePoint time with
        | Some wp ->
            let r = if overburn then 280.0 else 175.0
            let cr, cg, cb = if overburn then 1.0, 0.94, 0.72 else 1.0, 0.34, 0.07
            InstanceBatch.push models.Halo wp cameraRotation (v (r * 1.4) (r * 1.4) (r * 1.4)) (0.55 * cr) (0.55 * cg) (0.55 * cb) 1.0
            InstanceBatch.push models.Halo wp cameraRotation (v (r * 0.65) (r * 0.65) (r * 0.65)) cr cg cb 1.0
            if Vec3.distance wp viewer < 1800.0 then
                Lights.addPoint lights wp.X wp.Y wp.Z (r * 2.2) cr cg cb 2.0
        | None -> ()
        // Tiegel-Konvoi »Glutfluss«: grünes Leitfeuer auf Tiegel 0, abnehmender Glutschein nach Abkühlgrad.
        for i, (pos, _, cooled) in Array.indexed (HeatRules.crucibles time) do
            let heat = 1.0 - cooled
            let glow = if cold then 0.08 else 0.25 + 0.55 * heat
            InstanceBatch.push models.Halo (pos + v 0.0 12.0 0.0) cameraRotation (v 42.0 42.0 42.0) (glow * 1.0) (glow * (0.34 + 0.12 * heat)) (glow * 0.08) 1.0
            if i = 0 then
                let size = max 11.0 (min (Vec3.distance pos viewer) 7000.0 * 0.015)
                InstanceBatch.push models.Halo (pos + v 0.0 26.0 0.0) cameraRotation (v size size size) 0.25 1.0 0.35 1.0
        // Druckablass-Düse unter »Alte Krone«: aufsteigende Dampf-/Thermik-Säule.
        for j in 0 .. 7 do
            let t = (time * 0.35 + float j / 8.0) % 1.0
            let p = HeatRules.alteKrone + v 0.0 (-560.0 + t * 500.0) 0.0
            let s = 38.0 + 36.0 * (1.0 - abs (t * 2.0 - 1.0))
            InstanceBatch.push models.Halo p cameraRotation (v s s s) 0.14 0.18 0.22 1.0
        // Kühlfahne am reparierten Pumpwerk »Dicke Luft«.
        if SlagCycle.PumpRunning then
            for j in 0 .. 5 do
                let t = (time * 0.22 + float j / 6.0) % 1.0
                let p = HeatRules.pumpwerk + v 0.0 (20.0 + t * 180.0) 0.0
                let s = 45.0 + 110.0 * t
                let fade = 0.22 * (1.0 - t)
                InstanceBatch.push models.Halo p cameraRotation (v s s s) (0.20 * fade) (0.85 * fade) (1.0 * fade) 1.0
        // Rußwolke nach gesprengtem Druckablass-Ventil.
        match SlagCycle.BlastCloud with
        | Some (c, rem) ->
            let k = min 1.0 (rem / 6.0)
            for j in 0 .. 5 do
                let f = 910.0 + float j
                let p = c + v ((hash (f + 0.1) - 0.5) * 260.0) ((hash (f + 0.2) - 0.5) * 180.0) ((hash (f + 0.3) - 0.5) * 260.0)
                InstanceBatch.push models.Halo p cameraRotation (v 260.0 260.0 260.0) (0.09 * k) (0.05 * k) (0.03 * k) 1.0
        | None -> ()
        // Offenes Druckablass-Ventil am Abstichfeld: roter Warnring.
        if HeatRules.valveOpen time then
            let pulse = 0.4 + 0.6 * abs (sin (time * 6.0))
            let size = max 14.0 (min (Vec3.distance HeatRules.abstichFeld viewer) 6000.0 * 0.018)
            InstanceBatch.push models.Halo HeatRules.abstichFeld cameraRotation (v size size size) (1.0 * pulse) (0.14 * pulse) (0.06 * pulse) 1.0
        // Ausreißer »Schwarzschicht«: blauweißes Kaltlicht im Ruß.
        match SlagCycle.GhostBeacon with
        | Some gp ->
            let k = SlagCycle.ghostPulse time
            let size = max 13.0 (min (Vec3.distance gp viewer) 7000.0 * 0.020)
            InstanceBatch.push models.Halo gp cameraRotation (v size size size) (0.55 * k) (0.85 * k) (1.0 * k) 1.0
            if k > 0.5 && Vec3.distance gp viewer < 650.0 then
                Lights.addPoint lights gp.X gp.Y gp.Z 70.0 0.55 0.85 1.0 1.2
        | None -> ()
        // Schlackenzunge: bernsteinfarbener Glanz in der Abkühlphase.
        if SlagCycle.phase time = SlagPhase.Cool then
            let k = 0.16 + 0.08 * sin (time * 3.0)
            InstanceBatch.push models.Halo HeatRules.schlackenZunge cameraRotation (v 220.0 220.0 220.0) (1.0 * k) (0.58 * k) (0.14 * k) 1.0
            if overburn then
                InstanceBatch.push models.Halo HeatRules.schlackenZunge cameraRotation (v 280.0 280.0 280.0) 0.18 0.16 0.11 1.0

    let private thetaLights (models: Models) time lights camera (viewer: Vec3) =
        let dot point r (color: Vec3) k =
            InstanceBatch.push models.Halo point camera (v r r r) (color.X*k) (color.Y*k) (color.Z*k) 1.
        let line p q width (color: Vec3) k =
            InstanceBatch.push models.Arc p (Quat.lookRotation (q-p) Vec3.up) (v width width (Vec3.distance p q))
                (color.X*k) (color.Y*k) (color.Z*k) 1.
        let green = v 0.07 0.94 0.32
        let quiet = ThetaCycle.listening time
        for i in 0..15 do
            let pos = ThetaCycle.probe (time - 0.15*float i)
            let k = 1. - float i/16.
            dot pos (max 13. (0.009 * Vec3.distance viewer pos)*k) green k
        // Zwei Wellen laufen knapp versetzt vom Schüsselrand zum Brennpunkt.
        if quiet && Vec3.distanceSq viewer ThetaLayout.dish < 4800.*4800. then
            for delay in [0.;0.48] do
                let f = ((time+delay)%3.)/3.
                let r = 232.*(1.-f)
                let centre = ThetaLayout.dish + v 0. (120.*(1.-f)) 0.
                for i in 0..39 do
                    let a = tau*float i/40.
                    dot (centre+v (r*cos a) 0. (r*sin a)) (max 8. (r*0.31)) cyan (0.36+0.33*f)
            let p = ThetaLayout.dish
            for i in 0..7 do
                let a = tau*float i/8.
                let rim = p+v (224.*cos a) 1. (224.*sin a)
                let receiver = p+v (66.*cos a) 9. (66.*sin a)
                line rim receiver 0.85 cyan 0.45
                dot (Vec3.lerp rim receiver (time%1.)) 14. cyan 1.
            Lights.addPoint lights p.X p.Y p.Z 280. 0.1 0.78 1. 2.
        let b = ThetaLayout.bermuda
        if ThetaCycle.warning time then
            let k = if ThetaCycle.surge time then 1. else 0.3+0.22*sin (time*13.)
            dot b 325. red (k*0.35)
            Lights.addPoint lights b.X b.Y b.Z 300. 1. 0.05 0.02 (3.*k)
        elif quiet then dot b 30. amber 0.9
        // Einlaufendes Licht macht den Sog schon vor den Steinbahnen lesbar.
        if Vec3.distanceSq viewer ThetaLayout.lens < 4200.*4200. then
            let centre = ThetaLayout.lens
            let violet = v 0.44 0.23 1.
            for i in 0..2 do
                let fork = centre + ThetaLayout.tine i
                let side = Vec3.cross Vec3.up (Vec3.normalize (ThetaLayout.tine i))
                for j in -2..2 do
                    let y = float j*27.+6.*sin (time*2.7+float j)
                    let p = fork+v 0. y 0.
                    let k = 0.28 + 0.21*sin (time*5.+float j*0.7)
                    line (p-side*61.) (p+side*61.) 0.82 cyan k
                    dot (p+side*(61.*cos (time*3.+float j))) 13. cyan (k*2.)
                let tip = fork + Vec3.up*130.
                for sign in [-1.;1.] do dot (tip+side*(sign*72.)) 23. amber 0.95
                for j in 0..71 do
                    let f = (float j/72. + time*0.20)%1.
                    let a = float i*tau/3. + f*f*5.
                    let p = centre + v (sin a) (0.23*sin (a*3.)) (cos a) * (245.*(1.-f))
                    dot p (12.+14.*f) violet (if quiet then 0.08 else 0.28)
            for i in 0..59 do
                let a = tau*float i/60.+time*0.7
                let k = 0.6+0.38*cos (3.*a-time*4.)
                dot (centre+v (76.*cos a) (17.*sin a) (76.*sin a)) 20. cyan (k*(if quiet then 0.17 else 0.62))
            let energy = if quiet then 0.25 else 1.
            dot centre 165. violet energy
            dot centre 47. (v 0.7 0.86 1.) (energy*2.2)
            Lights.addPoint lights centre.X centre.Y centre.Z 460. 0.43 0.31 1. (energy*5.)
        for side in [-1.;1.] do
            let p = ThetaLayout.mirror + v 0. (side*34.) 0.
            let hue = if side>0. then cyan else amber
            dot p 18. hue 0.8
            let axle = ThetaLayout.mirror + v (149.*side) 26. -34.
            dot axle 36. amber 0.68
            let lamp = ThetaLayout.mirror + v (side*93.) -35. -26.
            Lights.addPoint lights lamp.X lamp.Y lamp.Z 164. hue.X hue.Y hue.Z 2.4
            let street = ThetaLayout.homes + v 0. 18. (side*54.)
            Lights.addPoint lights street.X street.Y street.Z 160. 1. 0.56 0.25 1.75
        let lamp = ThetaLayout.pod + v 0. 6. -34.
        dot lamp 20. amber 0.18
        Lights.addPoint lights lamp.X lamp.Y lamp.Z 46. 1. 0.46 0.14 1.6
        if Vec3.distanceSq viewer ThetaLayout.delay < 3400.*3400. then
            for i in 0..5 do
                let a = tau*float i/6.
                let p = ThetaLayout.delay + v (88.*cos a) (88.*sin a) 0.
                line (p-v 0. 0. 240.) (p+v 0. 0. 240.) 0.7 cyan 0.35
                dot (p+v 0. 0. (240.*sin (time*1.6))) 18. cyan 0.8

    /// Leuchtfeuer, Bohrfunken und Lichter. `lights`: Kandidaten für die Lichtauswahl.
    let pushLights (models: Models) sector time (lights: Lights) (cameraRotation: Quat) (viewer: Vec3) =
        InstanceBatch.clear models.Halo
        InstanceBatch.clear models.Arc
        if sector = 0 then pushDeadField models time lights cameraRotation viewer
        if sector = 1 then pushOfenhausen models time lights cameraRotation viewer
        if sector = ThetaLayout.sector then thetaLights models time lights cameraRotation viewer
        if sector = EchoLayout.sector then
            // Ein Funkring breitet sich von der sendenden Boje aus. Auch aus
            // der Ferne bleibt die wandernde, kurze Spitze vom Grundlicht unterscheidbar.
            if not (EchoCycle.quiet time) then
                let ring = (forSector sector).[0]
                let p = beaconPosition ring ring.Beacons.[EchoCycle.slot time]
                let phase = (time%3.)/3.
                let r = 18. + 167.*phase
                let k = (1.-phase)*(1.-phase)
                let size = max 12. (min 125. (Vec3.distance viewer p * 0.022))
                InstanceBatch.push models.Halo p cameraRotation (v size size size) (0.66+k) 0.09 0.02 1.
                for i in 0..31 do
                    let a = tau*float i/32.
                    let q = p + Quat.rotateVec3 cameraRotation (v (r*cos a) (r*sin a) 0.)
                    let width = max 4. (r * 0.165)
                    InstanceBatch.push models.Halo q cameraRotation (v width width width) (k*0.52) (k*0.10) (k*0.02) 1.
            // Die Spur zeigt die Bewegungsrichtung. Keine Phantomkontakte im Kampfradar.
            for j in 0..14 do
                let p = EchoCycle.courier (time + EchoCycle.period - 0.18*float j)
                let k = 1. - float j / 15.
                let r = max 12. (Vec3.distance viewer p * 0.010) * (0.28 + 0.72*k)
                InstanceBatch.push models.Halo p cameraRotation (v r r r) (0.07*k) (0.92*k) (0.22*k) 1.
            let centre = EchoLayout.hole
            if Vec3.distanceSq viewer centre < 4300.*4300. then
                glints models centre (v 450. 310. 450.) 66 138. time cameraRotation viewer
                let live = EchoCycle.pulse time
                let k = if live then 0.65 else 0.055
                InstanceBatch.push models.Halo centre cameraRotation (v 430. 430. 430.) k 0.036 0.053 1.
                if live then Lights.addPoint lights centre.X centre.Y centre.Z 420. 1. 0.08 0.06 2.8
            // Das Bernsteinlicht über dem Bohrdeck zeigt das Arbeitsfenster.
            if EchoCycle.openBand time then
                let p = EchoLayout.rig + v 0. 102. 0.
                InstanceBatch.push models.Halo p cameraRotation (v 34. 34. 34.) 1. 0.55 0.05 1.
        // Lockruf der Orte aus dem Ortsverzeichnis: eine Bake über dem Ort,
        // Bernstein für Bergungsgut, Türkis für Mess- und Wartungsanlagen.
        if sector >= 0 && sector < SectorPoi.bySector.Length then
            for site in SectorPoi.bySector.[sector] do
                let p = site.Position + v 0.0 28.0 0.0
                let color = match site.Kind with SectorPoi.Depot _ -> amber | _ -> cyan
                let b = beacon Vec3.zero color 7.0 1.8 (float site.Id * 0.37)
                let k = intensity b time
                let size = max b.Size (min (Vec3.distance p viewer) 8000.0 * 0.010)
                InstanceBatch.push models.Halo p cameraRotation (v size size size) (color.X * k) (color.Y * k) (color.Z * k) 1.0
                // Ausreißer »Fremdes Signal«: violette Boje mit Doppelblitz, über Kilometer als Punkt sichtbar.
        match (if sector = 0 then ShiftClock.Foreign else None) with
        | Some p ->
            let k = ShiftClock.foreignFlash time
            let size = max 12.0 (min (Vec3.distance p viewer) 9000.0 * 0.022)
            InstanceBatch.push models.Halo p cameraRotation (v size size size) (0.72 * k) (0.3 * k) (1.0 * k) 1.0
            InstanceBatch.push models.Halo p cameraRotation (v 4.0 4.0 4.0) 0.9 0.8 1.0 1.0
            if k > 0.5 && Vec3.distance p viewer < 600.0 then Lights.addPoint lights p.X p.Y p.Z 60.0 0.7 0.3 1.0 1.0
        | None -> ()
        for s in forSector sector do
            for b in s.Beacons do
                let p = beaconPosition s b
                let k = intensity b time
                // Auf Kilometer-Distanz wächst das Feuer mit, damit es als Lichtpunkt sichtbar bleibt.
                let size = max b.Size (min (Vec3.distance p viewer) 8000.0 * 0.010)
                InstanceBatch.push models.Halo p cameraRotation (v size size size) (b.Color.X * k) (b.Color.Y * k) (b.Color.Z * k) 1.0
                if k > 0.5 && Vec3.distance p viewer < 450.0 then
                    Lights.addPoint lights p.X p.Y p.Z (b.Size * 9.0) b.Color.X b.Color.Y b.Color.Z (0.9 * k)
            // Kometenschweif als Kette weicher Lichtballen, nach hinten größer und schwächer.
            match s.Tail with
            | Some (direction, length) ->
                let side = Vec3.normalize (Vec3.cross direction Vec3.up)
                // Ein langer Schweif bekommt mehr Lichtballen und einen zweiten, gekrümmten Staubschweif.
                let puffs = if length > 1000.0 then TailPuffs * 2 else TailPuffs
                if length > 1000.0 then
                    InstanceBatch.push models.Halo s.Position cameraRotation (v 520.0 520.0 520.0) 0.10 0.17 0.24 1.0
                    for k in 0 .. TailPuffs - 1 do
                        let t = float k / float (TailPuffs - 1)
                        let p = s.Position + direction * (60.0 + t * length * 0.7) + side * (t * t * length * 0.22)
                        let size = 110.0 + 260.0 * t
                        let fade = 0.20 * Math.Pow(1.0 - t, 1.2)
                        InstanceBatch.push models.Halo p cameraRotation (v size size size) (0.95 * fade) (0.82 * fade) (0.58 * fade) 1.0
                for k in 0 .. puffs - 1 do
                    let t = float k / float (puffs - 1)
                    let sway = side * (sin (time * 0.35 + t * 4.0) * 10.0 * t)
                    // Lange Schweife tragen entsprechend größere Lichtballen.
                    let grow = max 1.0 (length / 380.0)
                    let p = s.Position + direction * (25.0 * grow + t * length) + sway * grow
                    let size = (26.0 + 70.0 * t) * grow
                    let fade = (if length > 1000.0 then 0.5 else 0.34) * Math.Pow(1.0 - t, 1.3)
                    InstanceBatch.push models.Halo p cameraRotation (v size size size) (0.45 * fade) (0.72 * fade) (1.0 * fade) 1.0
            | None -> ()
        // Gütsel: über jedem Erznest hängt kalter Erzstaub, in dem Splitter glitzern.
        if sector = 0 then
            let nests = (SectorFields.planFor sector).Nests
            for n in 0 .. nests.Length - 1 do
                let nest = nests.[n]
                let seed = float n * 17.0
                for k in 0 .. 5 do
                    let f = seed + float k
                    let drift = v (sin (time * 0.05 + f)) (cos (time * 0.04 + f * 1.7)) (sin (time * 0.045 + f * 2.3)) * 14.0
                    let p =
                        nest.Center + drift
                        + v ((hash (f + 0.1) - 0.5) * 2.0 * nest.Spread) ((hash (f + 0.2) - 0.5) * nest.Spread) ((hash (f + 0.3) - 0.5) * 2.0 * nest.Spread)
                    let size = nest.Spread * (1.5 + hash (f + 0.4))
                    let fade = 0.20 + 0.06 * sin (time * 0.3 + f)
                    InstanceBatch.push models.Halo p cameraRotation (v size size size) (0.16 * fade) (0.36 * fade) (0.48 * fade) 1.0
                glints models nest.Center (v (nest.Spread * 1.3) (nest.Spread * 0.7) (nest.Spread * 1.3)) 14 (seed + 40.0) time cameraRotation viewer
        for m in models.Miners do
            if m.Busy then
                let nose, direction, length = drill m
                let hit = nose + direction * length
                // Glut an der Bohrstelle und Funken, die vom Fels weg zum Schürfer spritzen.
                let heat = 0.22 + 0.08 * sin (time * 17.0 + float m.Slot)
                InstanceBatch.push models.Halo hit cameraRotation (v 16.0 16.0 16.0) (1.0 * heat) (0.42 * heat) (0.12 * heat) 1.0
                for j in 0 .. 3 do
                    let f = float (m.Nest * 8 + m.Slot * 4 + j)
                    let cycle = time * 1.7 + hash f
                    let phase = cycle - floor cycle
                    let shot = floor cycle + f * 7.0
                    let spray = Vec3.normalize (v (hash (shot + 0.1) - 0.5) (hash (shot + 0.2) - 0.5) (hash (shot + 0.3) - 0.5) - direction * 0.6)
                    let size = 2.4 * (1.0 - phase)
                    InstanceBatch.push models.Halo (hit + spray * (phase * 11.0)) cameraRotation (v size size size) 1.0 (0.7 - 0.4 * phase) (0.25 * (1.0 - phase)) 1.0
                let flicker = 0.6 + 0.4 * sin (time * 31.0 + float m.Slot)
                InstanceBatch.push models.Halo hit cameraRotation (v 5.0 5.0 5.0) (1.0 * flicker) (0.55 * flicker) (0.18 * flicker) 1.0
                if Vec3.distance hit viewer < 400.0 then
                    Lights.addPoint lights hit.X hit.Y hit.Z 45.0 1.0 0.55 0.2 (0.8 * flicker)

    /// Additive Teile: Bohrstrahlen, Leuchtfeuer und Kometenschweif.
    let drawAdditive renderer (models: Models) =
        if models.Beam.Count > 0 then Renderer.draw renderer models.Beam
        if models.Arc.Count > 0 then Renderer.draw renderer models.Arc
        if models.Halo.Count > 0 then Renderer.draw renderer models.Halo
