namespace SpaceEngine

// =====================================================================================
//  PlayerKit.fs  -  gemeinsamer Bausatz der Spielerrümpfe
//
//  Eine Formgrammatik in zwei Baugrößen: Klasse I für die 4,4-m-Rümpfe und den Bomber,
//  Klasse II (etwa dreifach) für die 25-m-Schiffe der DAA. Runde Teile werden in einem
//  RoundParts vorgemerkt und nach dem Bauen von PlayerNormals.finish geglättet.
//  Schiffskonvention: Bug -Z, oben +Y, backbord -X.
// =====================================================================================

open System

/// Baugröße des Bausatzes: Maßstab der Teile, Fugenbreite und Hub aufgesetzter Platten.
type KitSize = { Scale: float; Seam: float; Lift: float }

/// Anbaupunkt eines Werfers. `Position` ist die Mitte der Montagefläche, `Normal` zeigt aus
/// der Fläche, `Direction` ist die Austrittsrichtung. `Space` ist der reservierte Bauraum als
/// Halbachsen in Metern (quer, entlang der Normale, längs); er liegt auf der Platte, längs
/// folgt der Rumpfachse in der Plattenebene, zur Austrittsrichtung hin.
type LauncherMount =
    { Position: Vec3
      Direction: Vec3
      Normal: Vec3
      Space: Vec3 }

/// Vertexbereiche (Anfang, Anzahl) der verschlossenen Montageplatten eines gebauten Rumpfs,
/// je Platz in der Reihenfolge von TorpedoMounts und FlareMounts. Die Tests erkennen die
/// eigene Platte eines Platzes an diesem Bereich, nicht an ihrer Lage.
type LauncherPlates =
    { Torpedo: (int * int)[]
      Flare: (int * int)[] }

[<RequireQualifiedAccess>]
module PlayerKit =
    // ---------------------------------------------------------------------------------
    //  Baugrößen
    // ---------------------------------------------------------------------------------

    /// Maßstab der Klasse I (4,4-m-Rümpfe, Bomber) und der Klasse II (DAA-Schiffe).
    let classIScale = 1.0
    let classIIScale = 3.0
    /// Fugenbreite zwischen aufgesetzten Platten in Metern.
    let classISeam = 0.018
    let classIISeam = 0.054
    /// Hub der Platten über dem Grundkörper in Metern.
    let classILift = 0.010
    let classIILift = 0.030

    let classI = { Scale = classIScale; Seam = classISeam; Lift = classILift }
    let classII = { Scale = classIIScale; Seam = classIISeam; Lift = classIILift }

    /// Segmente der runden Teile. Kleine Läufe und Unterseiten bekommen weniger.
    let nozzleSegments = 24
    let gunSegments = 14
    let retroSegments = 12
    let saddleSegments = 24
    let frameSegments = 6

    // ---------------------------------------------------------------------------------
    //  Größenannahme der Werfer (Klasse I, volle Maße in Metern). Noch ohne Funktion:
    //  Die Plätze reservieren Bauraum und Austrittskorridor für spätere Werfer.
    // ---------------------------------------------------------------------------------

    /// Torpedowerfer: Länge, Breite, Höhe und freier Korridor nach vorn.
    let torpedoLength = 1.1
    let torpedoWidth = 0.22
    let torpedoHeight = 0.22
    let torpedoCorridor = 3.0
    /// Halbmesser des Austrittskorridors.
    let torpedoBore = 0.11
    /// Täuschkörperkassette: Länge, Höhe (Dicke), Breite und Korridor nach achtern-außen-oben.
    let flareLength = 0.30
    let flareHeight = 0.10
    let flareWidth = 0.24
    let flareCorridor = 1.5
    let flareBore = 0.05

    /// Montageplatten: Halbmaße der Torpedoplatte (quer, längs, etwa 1:3) und Plattendicke.
    let torpedoPlateHalfWidth = 0.085
    let torpedoPlateHalfLength = 0.30
    let plateThickness = 0.018

    /// Reservierter Bauraum als Halbachsen (quer, Normale, längs).
    let torpedoSpace (size: KitSize) =
        Vec3(torpedoWidth * 0.5, torpedoHeight * 0.5, torpedoLength * 0.5) * size.Scale

    let flareSpace (size: KitSize) =
        Vec3(flareWidth * 0.5, flareHeight * 0.5, flareLength * 0.5) * size.Scale

    let mount (position: Vec3) (direction: Vec3) (normal: Vec3) (space: Vec3) =
        { Position = position
          Direction = Vec3.normalize direction
          Normal = Vec3.normalize normal
          Space = space }

    /// Achsen des Bauraums: quer, Normale, längs (Rumpfachse in der Plattenebene).
    let mountFrame (m: LauncherMount) =
        let n = Vec3.normalize m.Normal
        let axis = if abs n.Z > 0.95 then Vec3.unitY else Vec3.unitZ
        let along = Vec3.normalize (axis - n * Vec3.dot axis n)
        let along = if Vec3.dot along m.Direction < 0.0 then -along else along
        Vec3.cross n along, n, along

    /// Mitte des Bauraums: er liegt auf der Montagefläche.
    let mountCentre (m: LauncherMount) = m.Position + Vec3.normalize m.Normal * m.Space.Y

    /// Punkt, an dem die Austrittsrichtung den Bauraum verlässt; dort beginnt der Korridor.
    let launchPoint (m: LauncherMount) =
        let across, normal, along = mountFrame m
        let d = Vec3.normalize m.Direction
        let mutable reach = 1e9
        for axis, half in [ across, m.Space.X; normal, m.Space.Y; along, m.Space.Z ] do
            let c = abs (Vec3.dot d axis)
            if c > 1e-9 then reach <- min reach (half / c)
        mountCentre m + d * reach

    // ---------------------------------------------------------------------------------
    //  Werkstoffe des Bausatzes
    // ---------------------------------------------------------------------------------

    let private iron = MeshColor.metal 0.085 0.095 0.10
    let private steel = MeshColor.metal 0.20 0.22 0.23
    let private rubber = MeshColor.rubber 0.020 0.024 0.028
    let private jet = MeshColor.glow 0.80 0.92 1.0 1.0
    let private jetWall = MeshColor.glow 0.06 0.13 0.26 0.30
    let private hotWall = MeshColor.glow 0.32 0.20 0.36 0.45
    let private ember = MeshColor.glow 1.0 0.36 0.10 0.50
    let private gunLamp = MeshColor.glow 0.47 0.92 1.0 0.8
    /// Montageplatten: dunkleres Metall mit feinem, hellerem Rand.
    let private plateMetal = MeshColor.metal 0.050 0.056 0.062
    let private plateRim = MeshColor.metal 0.15 0.16 0.17
    /// Ringdüse der Klasse II: blanker Lippenring, Fugen und angelaufene Laschen, Leuchtband.
    let private alloy = MeshColor.metal 0.34 0.36 0.37
    let private scorch = MeshColor.metal 0.24 0.14 0.08
    let private seam = MeshColor.rgb 0.030 0.036 0.042
    let private ringIce = MeshColor.glow 0.42 0.90 1.00 1.0
    let private ringBlue = MeshColor.glow 0.018 0.25 1.00 0.79
    /// Sichtfenster der Einstiegsluke.
    let private porthole = MeshColor.glass 0.02 0.05 0.08 0.30

    let private hoop n (centre: Vec3) z r = ProceduralMeshes.ring (n, centre.X, centre.Y, z, r, r)

    /// Band zwischen zwei Ringen gleicher Punktzahl. `facing` nennt je Viereckmitte die
    /// Richtung, in die die Fläche zeigen soll (Ringscheiben, Innenwände von Düsen).
    let private band (b: MeshBuilder) (a: Vec3[]) (c: Vec3[]) (facing: Vec3 -> Vec3) color =
        let n = a.Length
        for i in 0 .. n - 1 do
            let j = (i + 1) % n
            let mid = (a.[i] + a.[j] + c.[j] + c.[i]) / 4.0
            b.PolygonOutward([| a.[i]; a.[j]; c.[j]; c.[i] |], mid - facing mid, color)

    /// Folge von Bändern über mehrere Ringe.
    let private bands (b: MeshBuilder) (rings: Vec3[][]) facing color =
        for k in 0 .. rings.Length - 2 do
            band b rings.[k] rings.[k + 1] facing color

    /// Blickrichtungen um eine Längsachse durch `centre` (Achse Z).
    let private outwardZ (centre: Vec3) (m: Vec3) = Vec3(m.X - centre.X, m.Y - centre.Y, 0.0)
    let private inwardZ (centre: Vec3) (m: Vec3) = Vec3(centre.X - m.X, centre.Y - m.Y, 0.0)

    /// Quader in einem beliebigen Achsenkreuz (quer, Normale, längs).
    let private block (b: MeshBuilder) (centre: Vec3) (u: Vec3) (v: Vec3) (w: Vec3) (half: Vec3) color =
        let corner su sv sw = centre + u * (half.X * su) + v * (half.Y * sv) + w * (half.Z * sw)
        b.Hexahedron(
            [| corner -1.0 -1.0 -1.0; corner 1.0 -1.0 -1.0; corner 1.0 -1.0 1.0; corner -1.0 -1.0 1.0
               corner -1.0 1.0 -1.0; corner 1.0 1.0 -1.0; corner 1.0 1.0 1.0; corner -1.0 1.0 1.0 |],
            color)

    /// Rechteck mit gefasten Ecken in der Ebene (u, w) um `centre`.
    let private chamfered (centre: Vec3) (u: Vec3) (w: Vec3) hu hw cut =
        [| centre + u * (-hu + cut) + w * -hw; centre + u * (hu - cut) + w * -hw
           centre + u * hu + w * (-hw + cut); centre + u * hu + w * (hw - cut)
           centre + u * (hu - cut) + w * hw; centre + u * (-hu + cut) + w * hw
           centre + u * -hu + w * (hw - cut); centre + u * -hu + w * (-hw + cut) |]

    // ---------------------------------------------------------------------------------
    //  Teile
    // ---------------------------------------------------------------------------------

    /// Düsenauslass mit Öffnung nach +Z: runde Glocke, umlaufender Statorring außen und
    /// Statorschaufeln im Hals, glimmende Innenwand und heller Kern. Austritt und Radius
    /// kommen aus PlayerHull.Engines; die Lippe liegt genau in der Austrittsebene. `n` Segmente
    /// im Umlauf, `blades` Statorschaufeln.
    let nozzleWith (n: int) (blades: int) (b: MeshBuilder) (parts: RoundParts) (exit: Vec3) radius (shell: MeshColor) (stator: MeshColor) =
        let r = radius
        let depth = radius
        let ring dz k = hoop n exit (exit.Z + dz * depth) (k * r)
        let outward = outwardZ exit
        let inward = inwardZ exit
        parts.Add(b, fun () ->
            // Außenhaut der Glocke bis zur Lippe.
            bands b [| ring -1.0 0.80; ring -0.55 0.93; ring -0.20 0.99; ring -0.04 1.0; ring 0.0 1.0 |] outward shell
            // Lippe in der Austrittsebene, dann die Innenwand in den Hals.
            band b (ring 0.0 1.0) (ring 0.0 0.90) (fun _ -> Vec3.unitZ) iron
            bands b [| ring 0.0 0.90; ring -0.06 0.87; ring -0.30 0.80 |] inward jetWall
            bands b [| ring -0.30 0.80; ring -0.55 0.69; ring -0.76 0.56 |] inward hotWall)
        // Heller Kern im Hals.
        b.PolygonOutward(ring -0.76 0.56, Vec3(exit.X, exit.Y, exit.Z - depth * 2.0), jet)
        // Statorring: abgesetzter Gurt außen.
        parts.Add(b, fun () ->
            bands b [| ring -0.80 0.86; ring -0.77 0.95; ring -0.68 0.95; ring -0.66 0.92 |] outward stator)
        // Statorschaufeln vor dem Kern; dazwischen bleibt der Kern sichtbar.
        for i in 0 .. blades - 1 do
            let a = 2.0 * Math.PI * (float i + 0.25) / float blades
            let radial = Vec3(cos a, sin a, 0.0)
            let tangent = Vec3(-sin a, cos a, 0.0)
            let centre = Vec3(exit.X, exit.Y, exit.Z - 0.62 * depth) + radial * (0.42 * r)
            block b centre radial tangent Vec3.unitZ (Vec3(0.20 * r, 0.018 * r, 0.05 * depth)) iron

    /// Runde Düse der Serienschiffe: `nozzleSegments` im Umlauf, zwölf Statorschaufeln.
    let nozzle b parts exit radius shell stator = nozzleWith nozzleSegments 12 b parts exit radius shell stator

    /// Kanzelrahmen: runde Leiste entlang `path`, um `lift` über der Fläche mit den
    /// Normalen `normals`. Rippen über das Glas und Rückgrat nutzen dasselbe Teil.
    let canopyFrame (b: MeshBuilder) (parts: RoundParts) (size: KitSize) (path: Vec3[]) (normals: Vec3[]) lift (color: MeshColor) =
        let width = 0.034 * size.Scale
        let height = 0.016 * size.Scale
        let last = path.Length - 1
        let ring i =
            let tangent = Vec3.normalize (path.[min last (i + 1)] - path.[max 0 (i - 1)])
            let n = Vec3.normalize normals.[i]
            let side = Vec3.normalize (Vec3.cross tangent n)
            Array.init (frameSegments + 1) (fun k ->
                let a = Math.PI * float k / float frameSegments
                path.[i] + side * (cos a * width * 0.5) + n * (lift + sin a * height))
        let rings = Array.init path.Length ring
        // Nur die Wölbung, keine Bodenfläche: Aus der Kanzel bleibt der Blick frei.
        parts.Add(b, fun () ->
            for i in 0 .. last - 1 do
                let a, c = rings.[i], rings.[i + 1]
                let baseMid = (path.[i] + path.[i + 1]) * 0.5 + (normals.[i] + normals.[i + 1]) * (lift * 0.5)
                for k in 0 .. frameSegments - 1 do
                    b.PolygonOutward([| a.[k]; a.[k + 1]; c.[k + 1]; c.[k] |], baseMid, color))

    /// Runde Laserlafette: freier Lauf mit Mündungskrone, Mantel mit zwei Spannringen und
    /// ausgerundetem Heck. Die Mündung liegt genau am Hardpoint, der Lauf zeigt nach -Z.
    let gun (b: MeshBuilder) (parts: RoundParts) (size: KitSize) (muzzle: Vec3) (jacket: MeshColor) (metal: MeshColor) (housing: MeshColor) =
        let s = size.Scale
        let n = gunSegments
        let ring dz r = hoop n muzzle (muzzle.Z + dz * s) (r * s)
        let outward = outwardZ muzzle
        parts.Add(b, fun () ->
            // Krone und Lauf in Metall, Mantel im Lack; die Mündungsfläche zeigt nach vorn.
            b.Loft([| ring 0.0 0.050; ring 0.012 0.054; ring 0.07 0.054; ring 0.09 0.040; ring 0.40 0.036 |], false, false, metal)
            b.Loft([| ring 0.40 0.036; ring 0.41 0.060; ring 0.50 0.074; ring 1.02 0.080; ring 1.28 0.070; ring 1.45 0.030 |],
                   false, true, jacket)
            band b (ring 0.0 0.050) (ring 0.0 0.034) (fun _ -> -Vec3.unitZ) metal)
        parts.Add(b, fun () -> band b (ring 0.0 0.034) (ring 0.10 0.030) (inwardZ muzzle) rubber)
        b.PolygonOutward(ring 0.10 0.030, Vec3(muzzle.X, muzzle.Y, muzzle.Z + 1.0 * s), gunLamp)
        for z in [ 0.56; 0.96 ] do
            parts.Add(b, fun () ->
                bands b [| ring z 0.078; ring (z + 0.012) 0.086; ring (z + 0.05) 0.086; ring (z + 0.062) 0.081 |] outward housing)

    /// Bremsdüse mit Öffnung nach vorn (-Z): runder Stutzen, dunkle Bohrung, glimmender Kern.
    let retro (b: MeshBuilder) (parts: RoundParts) (size: KitSize) (nozzle: Vec3) (housing: MeshColor) =
        let s = size.Scale
        let n = retroSegments
        let ring dz r = hoop n nozzle (nozzle.Z + dz * s) (r * s)
        parts.Add(b, fun () ->
            b.Loft([| ring 0.24 0.028; ring 0.16 0.050; ring 0.05 0.058; ring 0.01 0.060; ring 0.0 0.060 |], true, false, housing)
            band b (ring 0.0 0.060) (ring 0.0 0.044) (fun _ -> -Vec3.unitZ) housing)
        parts.Add(b, fun () -> band b (ring 0.0 0.044) (ring 0.06 0.034) (inwardZ nozzle) rubber)
        b.PolygonOutward(ring 0.06 0.034, Vec3(nozzle.X, nozzle.Y, nozzle.Z + 1.0 * s), ember)

    /// Wartungsklappe: gefaster Rahmen, eingelassener Deckel, Scharnier und Riegel.
    let hatch (b: MeshBuilder) (parts: RoundParts) (size: KitSize) (centre: Vec3) (normal: Vec3) (along: Vec3)
              halfWidth halfLength (lid: MeshColor) (frame: MeshColor) =
        let s = size.Scale
        let n = Vec3.normalize normal
        let w = Vec3.normalize along
        let u = Vec3.cross n w
        let cut = 0.025 * s
        ProceduralMeshes.armorPanel b (chamfered centre u w halfWidth halfLength cut) n (0.006 * s) frame iron
        ProceduralMeshes.armorPanel b (chamfered (centre + n * (0.006 * s)) u w (halfWidth - 0.014 * s) (halfLength - 0.014 * s) cut)
            n (0.004 * s) lid frame
        // Scharnier am vorderen Ende, Riegel am hinteren.
        let hinge = centre + n * (0.014 * s) - w * (halfLength - 0.03 * s)
        parts.Add(b, fun () ->
            b.Loft([| for k in [ -1.0; 1.0 ] ->
                        Array.init 8 (fun i ->
                            let a = 2.0 * Math.PI * float i / 8.0
                            hinge + u * (k * (halfWidth - 0.02 * s)) + n * (cos a * 0.008 * s) + w * (sin a * 0.008 * s)) |],
                   true, true, steel))
        block b (centre + n * (0.012 * s) + w * (halfLength - 0.035 * s)) u n w (Vec3(0.022 * s, 0.004 * s, 0.010 * s)) steel

    /// Versenkter Lafettensattel: Der Flansch des Geschützturms ruht in einer flachen Mulde
    /// (Sitz bei `flange`, Radius 0,47 · Maßstab), umgeben von einem niedrigen Wulst, der
    /// weich in den Rumpf ausläuft. Kein Teil steht über flange + 0,016 · Maßstab.
    let saddle (b: MeshBuilder) (parts: RoundParts) (size: KitSize) (flange: Vec3) (fairing: MeshColor) (seat: MeshColor) (mark: MeshColor) =
        let s = size.Scale
        let n = saddleSegments
        let ring r y =
            Array.init n (fun i ->
                let a = 2.0 * Math.PI * (float i + 0.5) / float n
                Vec3(flange.X + cos a * r * s, flange.Y + y * s, flange.Z + sin a * r * s))
        // Sitz: ebene Scheibe genau auf Flanschhöhe mit dunklem Innenring.
        b.PolygonOutward(ring 0.47 0.0, flange - Vec3.unitY, seat)
        b.PolygonOutward(ring 0.40 0.002, flange - Vec3.unitY, iron)
        let radial (m: Vec3) = Vec3(m.X - flange.X, 0.0, m.Z - flange.Z)
        parts.Add(b, fun () ->
            // Innenwand der Mulde zeigt zur Mitte, der Wulst nach oben und außen.
            band b (ring 0.47 0.0) (ring 0.47 0.008) (fun m -> -(radial m)) iron
            bands b [| ring 0.47 0.008; ring 0.495 0.014; ring 0.53 0.014; ring 0.565 0.0; ring 0.595 -0.03
                       ring 0.62 -0.075; ring 0.64 -0.13 |] (fun m -> Vec3.unitY * 0.3 + Vec3.normalize (radial m)) fairing)
        // Vier flache Markierungen auf dem Wulst, quer zu den Hauptachsen.
        for i in 0 .. 3 do
            let a = Math.PI * 0.5 * float i
            let radial = Vec3(cos a, 0.0, sin a)
            let tangent = Vec3(-sin a, 0.0, cos a)
            let c = flange + radial * (0.512 * s) + Vec3.unitY * (0.0155 * s)
            b.PolygonOutward([| c - tangent * (0.022 * s) - radial * (0.012 * s); c + tangent * (0.022 * s) - radial * (0.012 * s)
                                c + tangent * (0.022 * s) + radial * (0.012 * s); c - tangent * (0.022 * s) + radial * (0.012 * s) |],
                             c - Vec3.unitY, mark)

    /// Verschlossene Torpedo-Montageplatte (etwa 1:3) mit zwei Klauen; keine Öffnungen.
    /// Die Plattenfläche liegt in `m.Position`, die Klauen ragen in den Bauraum.
    /// Gibt den Vertexbereich (Anfang, Anzahl) der Platte zurück.
    let torpedoPlate (b: MeshBuilder) (size: KitSize) (m: LauncherMount) =
        let start = b.VertexCount
        let s = size.Scale
        let across, normal, along = mountFrame m
        let t = plateThickness * s
        let hw, hl = torpedoPlateHalfWidth * s, torpedoPlateHalfLength * s
        let foot = m.Position - normal * t
        ProceduralMeshes.armorPanel b (chamfered foot across along hw hl (0.03 * s)) normal t plateMetal plateRim
        for side in [ -1.0; 1.0 ] do
            let at = m.Position + along * (side * 0.19 * s)
            block b (at + normal * (0.010 * s)) across normal along (Vec3(0.062 * s, 0.010 * s, 0.026 * s)) plateMetal
            block b (at + normal * (0.026 * s)) across normal along (Vec3(0.045 * s, 0.008 * s, 0.018 * s)) plateRim
        start, b.VertexCount - start

    /// Verschlossene Täuschkörperkassette: flache Platte mit feinem Zellraster (drei mal
    /// vier Zellen), ohne Öffnungen. `backing` ist die Tiefe des Sockels hinter der Fläche.
    /// Gibt den Vertexbereich (Anfang, Anzahl) der Kassette zurück.
    let flareCassette (b: MeshBuilder) (size: KitSize) (m: LauncherMount) backing =
        let start = b.VertexCount
        let s = size.Scale
        let across, normal, along = mountFrame m
        let hw, hl = m.Space.X * 0.92, m.Space.Z * 0.92
        let depth = plateThickness * s + backing
        ProceduralMeshes.armorPanel b (chamfered (m.Position - normal * depth) across along hw hl (0.02 * s)) normal depth plateMetal plateRim
        let rib = 0.004 * s
        for i in 1 .. 3 do
            let w = -hl + 2.0 * hl * float i / 4.0
            block b (m.Position + along * w + normal * (rib * 0.5)) across normal along (Vec3(hw * 0.9, rib * 0.5, 0.005 * s)) plateRim
        for i in 1 .. 2 do
            let u = -hw + 2.0 * hw * float i / 3.0
            block b (m.Position + across * u + normal * (rib * 0.5)) across normal along (Vec3(0.005 * s, rib * 0.5, hl * 0.9)) plateRim
        start, b.VertexCount - start

    // ---------------------------------------------------------------------------------
    //  Teile der Klasse II (DAA-Schiffe): Anbaupunkte mit achteckiger Bohrung, Ringdüse
    //  und genormte Einstiegsluke als Größenanker.
    // ---------------------------------------------------------------------------------

    /// Ringdüse: umlaufender Leuchtring mit zurückgesetzter Turbine um `center`; `axis` zeigt
    /// aus der Öffnung in den Antrieb hinein (Einlass) oder aus ihm heraus (Auslass, Austritt in
    /// der Ebene von `center`). `n` Punkte je Ring; der Nachlauf glättet Ring und Schaufeln,
    /// Stufen ab 45° bleiben hart.
    let ringNozzleWith (n: int) (b: MeshBuilder) (parts: RoundParts) (center: Vec3) (axis: Vec3) radius =
        let up = Vec3(0.0, abs axis.Z, abs axis.Y)
        let at depth r k =
            let a = Math.PI * 2.0 * k / float n
            center + (Vec3.unitX * cos a + up * sin a) * (radius*r) - axis * (radius*depth)
        let ring d0 r0 d1 r1 color =
            for i in 0..n-1 do
                let a = float i
                let c = a+1.0
                let inside = at (d1+0.5) (r0+0.25) (a+0.5)
                b.PolygonOutward([|at d0 r0 a;at d0 r0 c;at d1 r1 c;at d1 r1 a|],inside,color)
        parts.Add(b, fun () ->
            ring 0.0 1.0 0.0 0.958 alloy
            ring 0.0 0.958 0.034 0.872 iron
            ring 0.034 0.872 0.052 0.848 ringBlue
            ring 0.052 0.848 0.056 0.795 ringIce
            ring 0.056 0.795 0.088 0.756 ringBlue
            ring 0.088 0.756 0.205 0.724 jetWall
            ring 0.205 0.724 0.208 0.702 steel
            ring 0.208 0.702 0.43 0.60 rubber
            for i in 0..n-1 do
                let a = float i
                let blade = [|at 0.43 0.60 a; at 0.43 0.60 (a+1.0)
                              at 0.50 0.242 (a+3.0); at 0.50 0.242 (a+2.0)|]
                b.PolygonOutward(blade,center-axis*radius,(if i%2=0 then iron else seam))
                if i%4=0 then
                    b.PolygonOutward([|at 0.0 0.954 a;at 0.0 0.954 (a+0.20)
                                       at 0.023 0.89 (a+0.20);at 0.023 0.89 a|],center-axis*radius,scorch)
            ring 0.50 0.242 0.32 0.193 steel
            ring 0.32 0.193 0.29 0.159 ringBlue
            ring 0.29 0.159 0.29 0.113 iron)
        b.PolygonOutward(Array.init n (fun i -> at 0.29 0.113 (float i)),center-axis*radius,ringIce)

    /// Ringdüse mit den 32 festen Punkten je Ring (Einlässe des Sturmfalken).
    let ringNozzle b parts center axis radius = ringNozzleWith 32 b parts center axis radius

    /// Laserlafette für Anbaupunkte mit Bohrung: Die achteckige Bohrung (`bore`, `depth`) liegt
    /// genau am Hardpoint, dahinter folgt der runde Mantel des Bausatzes mit zwei Spannringen
    /// und ausgerundetem Heck. Der Lauf zeigt nach -Z.
    let gunBore (b: MeshBuilder) (parts: RoundParts) (size: KitSize) (muzzle: Vec3) bore depth
                (jacket: MeshColor) (metal: MeshColor) (housing: MeshColor) (lamp: MeshColor) =
        let s = size.Scale
        let ring dz r = hoop gunSegments muzzle (muzzle.Z + dz) r
        let r0 = bore * 1.06
        ProceduralMeshes.turretBore b muzzle.X muzzle.Y muzzle.Z bore depth metal rubber lamp
        parts.Add(b, fun () ->
            b.Loft([| ring depth (r0 * 0.98); ring (depth + 0.012 * s) (r0 + 0.012 * s); ring (depth + 0.10 * s) (r0 + 0.020 * s)
                      ring (depth + 0.40 * s) (r0 + 0.026 * s); ring (depth + 0.50 * s) (r0 + 0.008 * s)
                      ring (depth + 0.57 * s) (r0 * 0.45) |], false, true, jacket))
        for z in [ 0.08; 0.26 ] do
            parts.Add(b, fun () ->
                bands b [| ring (depth + z * s) (r0 + 0.018 * s); ring (depth + (z + 0.012) * s) (r0 + 0.034 * s)
                           ring (depth + (z + 0.062) * s) (r0 + 0.020 * s) |] (outwardZ muzzle) housing)

    /// Bremsdüse für Anbaupunkte mit Bohrung: achteckige Bohrung am Hardpoint, darum der runde
    /// Stutzen des Bausatzes, der nach hinten ausgerundet in den Rumpf läuft.
    let retroBore (b: MeshBuilder) (parts: RoundParts) (size: KitSize) (nozzle: Vec3) bore depth (housing: MeshColor) =
        let s = size.Scale
        let ring dz r = hoop retroSegments nozzle (nozzle.Z + dz) r
        let r0 = bore * 1.06
        let front = 0.015 * s
        ProceduralMeshes.turretBore b nozzle.X nozzle.Y nozzle.Z bore depth housing rubber ember
        parts.Add(b, fun () ->
            band b (ring front (bore * 1.03)) (ring front (r0 + 0.012 * s)) (fun _ -> -Vec3.unitZ) housing
            b.Loft([| ring front (r0 + 0.012 * s); ring (front + 0.012 * s) (r0 + 0.016 * s); ring (depth * 0.6) (r0 + 0.016 * s)
                      ring depth (r0 + 0.008 * s); ring (depth + 0.08 * s) (r0 * 0.6) |], false, true, housing))

    /// Einstiegsluke, genormt als Größenanker: Halbmaße der Tür (quer, hoch) in Klasse I, Zahl
    /// und Abstand der Trittstufen. In Klasse II hat die Tür Menschenmaß (0,9 × 1,5 m), die
    /// Stufen liegen 0,21 m auseinander.
    let boardingHalfWidth = 0.15
    let boardingHalfHeight = 0.25
    let boardingSteps = 3
    let boardingStepPitch = 0.07

    /// Runder Stab ohne Endkappen (Griff, Sprosse, Scharnier): zehn Segmente, geglättet.
    let private rod (b: MeshBuilder) (parts: RoundParts) (start: Vec3) (finish: Vec3) radius color =
        let axis = Vec3.normalize (finish - start)
        let reference = if abs axis.Y > 0.9 then Vec3.unitX else Vec3.unitY
        let u = Vec3.normalize (Vec3.cross axis reference)
        let v = Vec3.cross axis u
        let ring (c: Vec3) =
            Array.init 10 (fun i ->
                let a = 2.0 * Math.PI * (float i + 0.5) / 10.0
                c + u * (cos a * radius) + v * (sin a * radius))
        parts.Add(b, fun () -> b.Loft([| ring start; ring finish |], false, false, color))

    /// Einstiegsluke: gefaster Rahmen, eingelassene Tür mit Sichtfenster, durchgehendes Scharnier
    /// und Griffstange. Die Tür liegt in der Ebene (`centre`, `normal`), `up` zeigt zur Oberkante.
    /// Darunter folgen `boardingSteps` runde Trittstufen ab `stepTop` in Richtung `stepDown` auf
    /// einer Fläche mit der Normale `stepNormal` (bei ebener Flanke dieselbe wie die Tür); ihre
    /// Halter greifen in die Haut.
    let boardingHatch (b: MeshBuilder) (parts: RoundParts) (size: KitSize) (centre: Vec3) (normal: Vec3) (up: Vec3)
                      (stepTop: Vec3) (stepNormal: Vec3) (stepDown: Vec3) (door: MeshColor) (frame: MeshColor) =
        let s = size.Scale
        let n = Vec3.normalize normal
        let v = Vec3.normalize (up - n * Vec3.dot up n)
        let u = Vec3.cross v n
        let hw, hh = boardingHalfWidth * s, boardingHalfHeight * s
        ProceduralMeshes.armorPanel b (chamfered centre u v hw hh (0.03 * s)) n (0.008 * s) frame iron
        let leaf = centre + n * (0.008 * s)
        ProceduralMeshes.armorPanel b (chamfered leaf u v (hw - 0.014 * s) (hh - 0.014 * s) (0.024 * s)) n (0.004 * s) door frame
        b.PolygonOutward(chamfered (leaf + n * (0.0045 * s) + v * (hh * 0.42)) u v (hw * 0.42) (hh * 0.20) (0.008 * s),
                         centre - n, porthole)
        let hinge = leaf - u * (hw - 0.022 * s) + n * (0.006 * s)
        rod b parts (hinge - v * (hh * 0.7)) (hinge + v * (hh * 0.7)) (0.008 * s) steel
        let grip = leaf + u * (hw - 0.04 * s) + n * (0.026 * s)
        rod b parts (grip - v * (hh * 0.30)) (grip + v * (hh * 0.30)) (0.006 * s) steel
        for k in [ -1.0; 1.0 ] do
            block b (grip + v * (k * hh * 0.26) - n * (0.011 * s)) u n v (Vec3(0.005 * s, 0.013 * s, 0.006 * s)) steel
        let sn = Vec3.normalize stepNormal
        let sd = Vec3.normalize (stepDown - sn * Vec3.dot stepDown sn)
        let su = Vec3.normalize (Vec3.cross sd sn)
        let half = hw * 0.8
        for i in 0 .. boardingSteps - 1 do
            let rung = stepTop + sd * (boardingStepPitch * s * float i) + sn * (0.024 * s)
            rod b parts (rung - su * half) (rung + su * half) (0.008 * s) steel
            for k in [ -1.0; 1.0 ] do
                block b (rung + su * (k * half) - sn * (0.010 * s)) su sn sd (Vec3(0.006 * s, 0.028 * s, 0.008 * s)) iron

    // ---------------------------------------------------------------------------------
    //  Registermarke
    // ---------------------------------------------------------------------------------

    /// Schablonenweiß der Registermarken und das Rot der Löschvermerke.
    let stencil = MeshColor.rgb 0.62 0.61 0.56
    let strike = MeshColor.rgb 0.60 0.055 0.035

    /// Registermarke: Strichcode der Kennung auf dem Viereck a, b, c, d (Striche stehen entlang
    /// a→d, die Folge läuft a→b). Die Kurier-SIN des Piloten führt das Register als terminiert,
    /// deshalb zieht sich ein roter Löschvermerk quer über die Marke.
    let sinMark (b: MeshBuilder) (p0: Vec3) (p1: Vec3) (p2: Vec3) (p3: Vec3) (inside: Vec3) lift =
        let at u v = Vec3.lerp (Vec3.lerp p0 p1 u) (Vec3.lerp p3 p2 u) v
        let raw = Vec3.normalize (Vec3.cross (p1 - p0) (p3 - p0))
        let n = if Vec3.dot raw (p0 - inside) < 0.0 then -raw else raw
        // Abwechselnd Strich und Lücke in Modulbreiten; die drei langen Striche sind die Randzeichen.
        let modules = [| 2; 1; 1; 2; 3; 1; 1; 1; 2; 2; 1; 3; 3; 1; 1; 2; 2; 1; 1; 1; 3; 2; 1; 1; 2 |]
        let total = float (Array.sum modules)
        let mutable u = 0.0
        modules |> Array.iteri (fun i w ->
            let next = u + float w / total
            if i % 2 = 0 then
                let low = if i = 0 || i = 12 || i = modules.Length - 1 then 0.0 else 0.16
                b.PolygonOutward([| at u low + n * lift; at next low + n * lift
                                    at next 1.0 + n * lift; at u 1.0 + n * lift |], inside, stencil)
            u <- next)
        let over = n * (lift + 0.004)
        b.PolygonOutward([| at -0.04 0.02 + over; at 1.04 0.66 + over; at 1.04 0.96 + over; at -0.04 0.32 + over |],
                         inside, strike)

/// Sichtbare Anbaupunkte eines Spielerrumpfs (Bug -Z, oben +Y, backbord -X).
type PlayerHull =
    { /// Hauptantriebe zuerst, dann die Hilfsantriebe. Austritt und Radius in Metern.
      Engines: (Vec3 * float)[]
      /// Positionslichter: backbord rot, steuerbord grün.
      PortLight: Vec3
      StarboardLight: Vec3
      /// Weißer Blitzer am höchsten Punkt.
      Beacon: Vec3
      /// Bremsdüsen, Austritt nach vorn (-Z).
      Retros: Vec3[]
      /// Sockel der Ausbaustufen (OutfitVisuals): Schildemitter, Panzerplatten, Schildrelais.
      Shield: Vec3[]
      Armour: Vec3[]
      Relay: Vec3
      /// Anbaupunkte für Torpedowerfer und Täuschkörperkassetten (PlayerKit), noch ohne
      /// Funktion: Sie reservieren Bauraum und Austrittskorridor und tragen eine verschlossene Platte.
      TorpedoMounts: LauncherMount[]
      FlareMounts: LauncherMount[] }
