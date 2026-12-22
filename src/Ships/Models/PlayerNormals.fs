namespace SpaceEngine

// =====================================================================================
//  PlayerNormals.fs  -  weiche Lichtverläufe für die Spielerrümpfe
//
//  MeshBuilder schattiert jedes Dreieck flach. Hier entstehen eigene Normalen, ohne die
//  gemeinsame Mesh-Grundlage zu ändern:
//  (a) ein Spantenprofil mit gewölbten Schultern statt Fasen,
//  (b) aufgesetzte Platten, deren Deckfläche je Ecke die Profilnormale trägt,
//  (c) ein Nachlauf, der runde Teile (Düsen, Trommeln, Läufe) nach dem Bauen glättet.
// =====================================================================================

open System
open System.Collections.Generic

/// Spantenprofil mit gerundeten Schultern. Die acht logischen Zonen sind dieselben wie bei
/// ProceduralMeshes.hullSection (0 Deck, 1/7 obere Schultern, 2/6 Flanken, 3/5 untere
/// Schultern, 4 Kiel); `Zones.[f]` nennt die Punktindizes der Zone vom Anfang bis zum Ende.
type HullProfile =
    { Points: Vec3[]
      /// Normale in der Schnittebene (Z-Anteil 0) je Punkt.
      Normals: Vec3[]
      Zones: int[][] }

/// Vertexbereiche runder Teile eines Meshes; PlayerNormals.finish glättet sie nach dem Bauen.
type RoundParts() =
    let ranges = ResizeArray<int * int>()

    member _.Ranges = ranges

    /// Zeichnet `draw` und merkt sich die dabei entstandenen Vertices als ein rundes Teil.
    member _.Add(b: MeshBuilder, draw: unit -> unit) =
        let first = b.VertexCount
        draw ()
        if b.VertexCount > first then ranges.Add((first, b.VertexCount - first))

[<RequireQualifiedAccess>]
module PlayerNormals =
    /// Streifen je oberer Schulter (Deckkante bis Flanke).
    let shoulderStrips = 3
    /// Streifen je unterer Schulter (Flanke bis Kiel); die Unterseite bekommt weniger.
    let bilgeStrips = 2
    /// Flächen, die mehr als diesen Winkel einschließen, behalten eine harte Kante (Grad).
    let hardEdgeDegrees = 45.0
    /// Beiträge unter diesem Anteil der größten Gewichtung an einem Punkt fallen weg.
    let minShare = 0.05

    let private cosHard = cos (hardEdgeDegrees * Math.PI / 180.0)

    /// Punkt und Schnittnormale auf einem elliptischen Viertelbogen um `c` (Halbachsen a in X,
    /// b in Y). t = 0 liegt auf der waagrechten Kante (Deck oder Kiel), t = 1 auf der Flanke.
    let private corner (c: Vec3) a b sx sy t =
        let angle = t * Math.PI * 0.5
        let p = Vec3(c.X + sx * a * sin angle, c.Y + sy * b * cos angle, c.Z)
        // Gradient der Ellipse, mit a·b multipliziert, damit flache Bögen nicht durch 0 teilen.
        let raw = Vec3(sx * b * sin angle, sy * a * cos angle, 0.0)
        let n = if Vec3.lengthSq raw > 1e-18 then raw else Vec3(sx * sin angle, sy * cos angle, 0.0)
        p, Vec3.normalize n

    /// Breite Schulter für lange Kufen: Das ebene Deck nimmt 0,45 der halben Breite ein, die
    /// Wölbung den Rest und 0,40 der Höhe; fünf Streifen oben, drei unten.
    let wideDeckShare = 0.45
    let wideCornerShare = 0.55
    let wideBevelShare = 0.40
    let wideShoulderStrips = 5
    let wideBilgeStrips = 3

    /// Gerundeter Spant mit freien Anteilen: `inner` und `corner` teilen die halbe Breite in
    /// ebenes Deck und Wölbung, `bevelShare` ist der Höhenanteil jeder Wölbung.
    let private shapedSection x z width bottom top innerShare cornerShare bevelShare strips bilge : HullProfile =
        let bevel = (top - bottom) * bevelShare
        let a = width * cornerShare
        let inner = width * innerShare
        let upperRight = Vec3(x + inner, top - bevel, z)
        let lowerRight = Vec3(x + inner, bottom + bevel, z)
        let lowerLeft = Vec3(x - inner, bottom + bevel, z)
        let upperLeft = Vec3(x - inner, top - bevel, z)
        let at c sx sy t = corner c a bevel sx sy t
        let bend c sx sy steps (t0: float) (t1: float) =
            Array.init (steps + 1) (fun i -> at c sx sy (t0 + (t1 - t0) * float i / float steps))
        let zones =
            [| [| at upperLeft -1.0 1.0 0.0; at upperRight 1.0 1.0 0.0 |]
               bend upperRight 1.0 1.0 strips 0.0 1.0
               [| at upperRight 1.0 1.0 1.0; at lowerRight 1.0 -1.0 1.0 |]
               bend lowerRight 1.0 -1.0 bilge 1.0 0.0
               [| at lowerRight 1.0 -1.0 0.0; at lowerLeft -1.0 -1.0 0.0 |]
               bend lowerLeft -1.0 -1.0 bilge 0.0 1.0
               [| at lowerLeft -1.0 -1.0 1.0; at upperLeft -1.0 1.0 1.0 |]
               bend upperLeft -1.0 1.0 strips 1.0 0.0 |]
        // Jede Zone beginnt am letzten Punkt der vorigen; der Umlauf schließt bei Zone 0.
        let points = ResizeArray<Vec3>()
        let normals = ResizeArray<Vec3>()
        let starts = Array.zeroCreate<int> 8
        for f in 0 .. 7 do
            starts.[f] <- points.Count
            let zone = zones.[f]
            for j in 0 .. zone.Length - 2 do
                let p, n = zone.[j]
                points.Add p
                normals.Add n
        let total = points.Count
        { Points = points.ToArray()
          Normals = normals.ToArray()
          Zones = Array.init 8 (fun f -> Array.init zones.[f].Length (fun j -> (starts.[f] + j) % total)) }

    /// Spant wie ProceduralMeshes.hullSection: Deckhöhe, Deckbreite (0,74 der Breite),
    /// Flankenlage und Kiel bleiben, nur die Schultern sind gewölbt statt gefast.
    let roundedSection x z width bottom top : HullProfile =
        shapedSection x z width bottom top 0.74 0.26 0.23 shoulderStrips bilgeStrips

    /// Spant mit breiter Schulter (lange Kufen): Deckhöhe, Breite, Flanke und Kiel bleiben,
    /// die Wölbung reicht weit ins Deck und in die Flanke und läuft weich ins ebene Deck aus.
    let wideSection x z width bottom top : HullProfile =
        shapedSection x z width bottom top wideDeckShare wideCornerShare wideBevelShare wideShoulderStrips wideBilgeStrips

    /// Flächennormale eines Spantenrumpfs aus der Schnittnormale und der Längsrichtung
    /// zwischen zwei Spanten (Verjüngung und Sprung des Rumpfs kippen die Normale).
    let surfaceNormal (section: Vec3) (along: Vec3) =
        let tangent = Vec3(-section.Y, section.X, 0.0)
        let n = Vec3.cross tangent along
        if Vec3.lengthSq n < 1e-18 then section
        else
            let n = Vec3.normalize n
            if Vec3.dot n section < 0.0 then -n else n

    let private polyLength (points: Vec3[]) =
        let mutable sum = 0.0
        for j in 1 .. points.Length - 1 do
            sum <- sum + Vec3.length (points.[j] - points.[j - 1])
        sum

    /// Dreieck mit eigener Normale je Ecke; die Windung folgt den Normalen.
    let private smoothTriangle (b: MeshBuilder) (p0: Vec3, n0: Vec3) (p1: Vec3, n1: Vec3) (p2: Vec3, n2: Vec3) (color: MeshColor) =
        let g = Vec3.cross (p1 - p0) (p2 - p0)
        if Vec3.lengthSq g > 1e-14 then
            if Vec3.dot g (n0 + n1 + n2) >= 0.0 then
                b.Vertex(p0, n0, color)
                b.Vertex(p1, n1, color)
                b.Vertex(p2, n2, color)
            else
                b.Vertex(p0, n0, color)
                b.Vertex(p2, n2, color)
                b.Vertex(p1, n1, color)

    /// Aufgesetzte Platte über einer Zone zwischen zwei Spanten. `a` und `c` sind die Punkte
    /// der Zone an beiden Spanten (gleich viele), `an` und `cn` ihre Flächennormalen.
    /// Die Deckfläche ist um `lift` abgehoben und trägt je Ecke die Profilnormale; mit
    /// `flat` (Deckplatten) behält sie exakt ihre Ebenennormale. Ringsum bleibt eine Fuge
    /// der Breite `gap`, deren Fasen flach in `edge` schattiert sind.
    let panel (b: MeshBuilder) (a: Vec3[]) (an: Vec3[]) (c: Vec3[]) (cn: Vec3[]) (inside: Vec3) gap lift
              (edge: MeshColor) (color: MeshColor) (flat: bool) =
        let k = a.Length - 1
        let shortest =
            min (min (polyLength a) (polyLength c)) (min (Vec3.length (c.[0] - a.[0])) (Vec3.length (c.[k] - a.[k])))
        if k >= 1 && shortest > gap * 2.6 then
            // Fugeneinzug: längs zum anderen Spant, an den Zonenenden zusätzlich entlang des Bogens.
            let inset (row: Vec3[]) (other: Vec3[]) share j =
                let p = row.[j]
                let mutable q = p + Vec3.normalize (other.[j] - p) * (gap * share)
                if j = 0 then q <- q + Vec3.normalize (row.[1] - p) * (gap * share)
                if j = k then q <- q + Vec3.normalize (row.[k - 1] - p) * (gap * share)
                q
            let plane =
                let raw = Vec3.normalize (Vec3.cross (a.[k] - a.[0]) (c.[0] - a.[0]))
                let centre = (a.[0] + a.[k] + c.[0] + c.[k]) / 4.0
                if Vec3.dot raw (centre - inside) < 0.0 then -raw else raw
            let normalA = if flat then Array.create (k + 1) plane else an
            let normalC = if flat then Array.create (k + 1) plane else cn
            let footA = Array.init (k + 1) (inset a c 0.4)
            let footC = Array.init (k + 1) (inset c a 0.4)
            let topA = Array.init (k + 1) (fun j -> inset a c 1.0 j + normalA.[j] * lift)
            let topC = Array.init (k + 1) (fun j -> inset c a 1.0 j + normalC.[j] * lift)
            let mutable sum = Vec3.zero
            let mutable up = Vec3.zero
            for j in 0 .. k do
                sum <- sum + footA.[j] + footC.[j]
                up <- up + normalA.[j] + normalC.[j]
            let core = sum / float (2 * (k + 1)) - Vec3.normalize up * lift
            if flat then
                b.PolygonOutward([| topA.[0]; topA.[k]; topC.[k]; topC.[0] |], core, color)
            else
                for j in 0 .. k - 1 do
                    let qa0, qa1 = (topA.[j], normalA.[j]), (topA.[j + 1], normalA.[j + 1])
                    let qc0, qc1 = (topC.[j], normalC.[j]), (topC.[j + 1], normalC.[j + 1])
                    smoothTriangle b qa0 qa1 qc1 color
                    smoothTriangle b qa0 qc1 qc0 color
            // Fasen im Umlauf: Spant a vorwärts, Spant c rückwärts.
            let footRing = Array.append footA (Array.rev footC)
            let topRing = Array.append topA (Array.rev topC)
            let n = footRing.Length
            for i in 0 .. n - 1 do
                let j = (i + 1) % n
                b.PolygonOutward([| footRing.[i]; footRing.[j]; topRing.[j]; topRing.[i] |], core, edge)

    /// Abstand zur Grenze beim Vergleich der Kosinusse: Nur Flächen, die echt weniger als
    /// hardEdgeDegrees einschließen, gelten als weich verbunden; genau 45° bleibt hart.
    let private softMargin = 1e-9

    let private softBend (a: Vec3) (b: Vec3) = Vec3.dot a b > cosHard + softMargin

    /// Nachlauf für runde Teile: glättet die Normalen der ganzen Dreiecke im Bereich
    /// [first, first + count) eines fertigen Meshes. Ecken werden exakt nach Position
    /// verschweißt. An jedem Punkt bilden die Dreiecke Glättungsgruppen, die über gemeinsame
    /// weiche Kanten (echt unter hardEdgeDegrees) verbunden sind; jede Gruppe bekommt eine
    /// gemeinsame, flächengewichtete Normale, Beiträge unter minShare der größten Gewichtung
    /// der Gruppe fallen weg. Positionen, Farben und die Vertexzahl bleiben unverändert.
    let smoothRange (mesh: MeshData) (first: int) (count: int) =
        let v = mesh.Vertices
        let triangles = count / 3
        let corners = triangles * 3
        let pos i = Vec3(float v.[i * 10], float v.[i * 10 + 1], float v.[i * 10 + 2])
        let faceNormal = Array.create triangles Vec3.zero
        let weight = Array.create triangles 0.0
        for t in 0 .. triangles - 1 do
            let i = first + 3 * t
            let p0 = pos i
            let raw = Vec3.cross (pos (i + 1) - p0) (pos (i + 2) - p0)
            let area = Vec3.length raw * 0.5
            weight.[t] <- area
            faceNormal.[t] <- if area > 1e-14 then Vec3.normalize raw else Vec3.zero
        // Jede Ecke bekommt die Nummer ihres verschweißten Punkts.
        let ids = Dictionary<string, int>()
        let point = Array.zeroCreate<int> corners
        let groups = ResizeArray<ResizeArray<int>>()
        for k in 0 .. corners - 1 do
            let i = first + k
            let key = string v.[i * 10] + "|" + string v.[i * 10 + 1] + "|" + string v.[i * 10 + 2]
            let id =
                match ids.TryGetValue key with
                | true, id -> id
                | _ ->
                    let id = groups.Count
                    ids.[key] <- id
                    groups.Add(ResizeArray<int>())
                    id
            point.[k] <- id
            groups.[id].Add k
        // Zwei Dreiecke an einem Punkt teilen eine Kante, wenn sie noch einen Punkt gemeinsam haben.
        let sharesEdge (ka: int) (kb: int) =
            let ta, tb = ka / 3, kb / 3
            let mutable shared = false
            for a in 0 .. 2 do
                let pa = point.[ta * 3 + a]
                if pa <> point.[ka] then
                    for c in 0 .. 2 do
                        if point.[tb * 3 + c] = pa then shared <- true
            shared
        for group in groups do
            let m = group.Count
            let valid = Array.init m (fun j -> Vec3.lengthSq faceNormal.[group.[j] / 3] > 0.5)
            // Glättungsgruppen: verbunden über gemeinsame weiche Kanten.
            let parent = Array.init m (fun j -> j)
            let rec root j = if parent.[j] = j then j else root parent.[j]
            let creases = ResizeArray<int * int>()
            for a in 0 .. m - 1 do
                for c in a + 1 .. m - 1 do
                    let ka, kc = group.[a], group.[c]
                    if valid.[a] && valid.[c] && ka / 3 <> kc / 3 && sharesEdge ka kc then
                        if softBend faceNormal.[ka / 3] faceNormal.[kc / 3] then
                            let ra, rc = root a, root c
                            if ra <> rc then parent.[max ra rc] <- min ra rc
                        else
                            creases.Add(a, c)
            // Ein geschlossener Fächer kann dieselbe harte Kante über weiche Kanten
            // umgehen. Die beiden Flächen an dieser Kante behalten dort ihre Normalen.
            let fixedCorner = Array.create m false
            for a, c in creases do
                if root a = root c then
                    fixedCorner.[a] <- true
                    fixedCorner.[c] <- true
            let largest = Array.zeroCreate<float> m
            for j in 0 .. m - 1 do
                if valid.[j] then
                    let r = root j
                    largest.[r] <- max largest.[r] weight.[group.[j] / 3]
            let sum = Array.create m Vec3.zero
            for j in 0 .. m - 1 do
                if valid.[j] then
                    let r = root j
                    let t = group.[j] / 3
                    if weight.[t] >= minShare * largest.[r] then sum.[r] <- sum.[r] + faceNormal.[t] * weight.[t]
            for j in 0 .. m - 1 do
                if valid.[j] then
                    let s = sum.[root j]
                    let n = if not fixedCorner.[j] && Vec3.lengthSq s > 1e-24 then Vec3.normalize s else faceNormal.[group.[j] / 3]
                    let i = (first + group.[j]) * 10
                    v.[i + 3] <- float32 n.X
                    v.[i + 4] <- float32 n.Y
                    v.[i + 5] <- float32 n.Z
        mesh

    /// Glättet alle vorgemerkten runden Teile und gibt das Mesh zurück.
    let finish (parts: RoundParts) (mesh: MeshData) =
        for first, count in parts.Ranges do
            smoothRange mesh first count |> ignore
        mesh
