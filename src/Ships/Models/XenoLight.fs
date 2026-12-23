namespace SpaceEngine

// =====================================================================================
//  XenoLight.fs  -  eingebackenes Licht für die gewachsenen Rümpfe
//
//  Die Alien-Schiffe liegen dicht unter der 16-Bit-Grenze, mehr Flächen gehen nicht.
//  Tiefe entsteht deshalb in den Eckenfarben, die ohnehin da sind:
//  (a) Verdeckung: Was unter einer Schuppe oder in einer Gelenkbeuge liegt, wird dunkel.
//  (b) Streulicht: Plasmaadern färben den Panzer daneben und lassen ihn mitglimmen.
//  Beides hängt nur vom Rumpf ab und wird einmal beim Bauen gerechnet.
// =====================================================================================

open System
open Fable.Core

[<RequireQualifiedAccess>]
module XenoLight =
    /// Blickrichtungen rund um den Rumpf und Kantenlänge ihrer Tiefenbilder.
    let private directions = 16
    let private size = 176
    /// Zellen des Lichtgitters entlang der längsten Seite.
    let private cells = 64

    let private floats (n: int) = JS.Constructors.Float32Array.Create n

    /// Offener Himmel je Ecke, 0 (ganz verdeckt) bis 1 (frei).
    let openness (data: JS.Float32Array) (count: int) (reach: float) =
        let span = 2.04 * reach
        let texel = span / float size
        let near, far = 0.10 * reach, 0.55 * reach
        let depth = floats (size * size)
        let u, w, z = floats count, floats count, floats count
        let free, total = floats count, floats count
        for i in 0 .. directions - 1 do
            // Fibonacci-Kugel: gleichmäßig verteilt, ohne Häufung an den Polen.
            let dy = 1.0 - (float i + 0.5) * 2.0 / float directions
            let level = sqrt (1.0 - dy * dy)
            let dx, dz = cos (float i * 2.39996323) * level, sin (float i * 2.39996323) * level
            let flatten = sqrt (dx * dx + dz * dz)
            let ax, az = dz / flatten, -dx / flatten
            let bx, by, bz = -az * dy, az * dx - ax * dz, ax * dy
            depth.fill -1e9f |> ignore
            for n in 0 .. count - 1 do
                let o = n * 10
                let x, y, d = float data.[o], float data.[o + 1], float data.[o + 2]
                u.[n] <- float32 ((0.5 + (ax * x + az * d) / span) * float size)
                w.[n] <- float32 ((0.5 + (bx * x + by * y + bz * d) / span) * float size)
                z.[n] <- float32 (dx * x + dy * y + dz * d)
            let mutable n = 0
            while n < count do
                let x, y, d = float u.[n], float w.[n], float z.[n]
                let x1, y1 = float u.[n + 1] - x, float w.[n + 1] - y
                let x2, y2 = float u.[n + 2] - x, float w.[n + 2] - y
                let area = x1 * y2 - y1 * x2
                if abs area > 1e-4 then
                    let d1, d2 = float z.[n + 1] - d, float z.[n + 2] - d
                    let left, right = ceil (x + min 0.0 (min x1 x2) - 0.5), floor (x + max 0.0 (max x1 x2) - 0.5)
                    let low, high = ceil (y + min 0.0 (min y1 y2) - 0.5), floor (y + max 0.0 (max y1 y2) - 0.5)
                    let mutable py = low
                    while py <= high do
                        let mutable px = left
                        while px <= right do
                            let ox, oy = px + 0.5 - x, py + 0.5 - y
                            let s = (ox * y2 - oy * x2) / area
                            let t = (oy * x1 - ox * y1) / area
                            if s >= 0.0 && t >= 0.0 && s + t <= 1.0 then
                                let k = int py * size + int px
                                let here = float32 (d + s * d1 + t * d2)
                                if here > depth.[k] then depth.[k] <- here
                            px <- px + 1.0
                        py <- py + 1.0
                n <- n + 3
            for n in 0 .. count - 1 do
                let o = n * 10
                let facing = float data.[o + 3] * dx + float data.[o + 4] * dy + float data.[o + 5] * dz
                if facing > 0.05 then
                    // Der Messpunkt schwebt eine Rasterzelle über der Haut, sonst verdeckt sie sich selbst.
                    let lift = texel
                    let px = int (float u.[n] + (float data.[o + 3] * ax + float data.[o + 5] * az) * lift / texel)
                    let py = int (float w.[n] + (float data.[o + 3] * bx + float data.[o + 4] * by + float data.[o + 5] * bz) * lift / texel)
                    let gap = float depth.[py * size + px] - float z.[n] - facing * lift
                    let hidden =
                        if gap <= 0.0 then 0.0
                        elif gap < near then 1.0
                        else max 0.30 (1.0 - 0.70 * (gap - near) / (far - near))
                    total.[n] <- total.[n] + float32 facing
                    free.[n] <- free.[n] + float32 (facing * (1.0 - hidden))
        for n in 0 .. count - 1 do
            free.[n] <- (if total.[n] > 0.0f then free.[n] / total.[n] else 1.0f)
        free

    /// Licht der leuchtenden Teile auf einem groben, weichgezeichneten Raumgitter.
    /// Liefert eine Funktion, die an einer Stelle die drei Farbkanäle in `out` ablegt.
    /// `lamp` sagt je Dreieck (erste Ecke), ob es als Lichtquelle zählt.
    let spill (data: JS.Float32Array) (count: int) (reach: float) (lamp: int -> bool) =
        let cell = 2.0 * reach / float cells
        let nx, ny, nz = cells + 6, cells / 2 + 6, cells + 6
        let mutable grid = floats (nx * ny * nz * 3)
        let mutable other = floats (nx * ny * nz * 3)
        let fx x = x / cell + float nx * 0.5
        let fy y = y / cell + float ny * 0.5
        let fz z = z / cell + float nz * 0.5
        let mutable n = 0
        while n < count do
            let o = n * 10
            let channel = float data.[o + 9]
            if (channel > 0.5 || channel <= -5.0) && lamp n then
                let at k c = float data.[o + 10 * k + c]
                let ux, uy, uz = at 1 0 - at 0 0, at 1 1 - at 0 1, at 1 2 - at 0 2
                let wx, wy, wz = at 2 0 - at 0 0, at 2 1 - at 0 1, at 2 2 - at 0 2
                let cx, cy, cz = uy * wz - uz * wy, uz * wx - ux * wz, ux * wy - uy * wx
                let share = 0.5 * sqrt (cx * cx + cy * cy + cz * cz) / (cell * cell) / 3.0
                // Je Dreieck drei Lichtpunkte auf den Kantenmitten.
                for k in 0 .. 2 do
                    let j = (k + 1) % 3
                    let i = int (fx ((at k 0 + at j 0) * 0.5))
                    let l = int (fy ((at k 1 + at j 1) * 0.5))
                    let m = int (fz ((at k 2 + at j 2) * 0.5))
                    if i > 1 && l > 1 && m > 1 && i < nx - 2 && l < ny - 2 && m < nz - 2 then
                        let g = ((m * ny + l) * nx + i) * 3
                        for c in 0 .. 2 do grid.[g + c] <- grid.[g + c] + float32 (share * at k (6 + c))
            n <- n + 3
        // Drei Durchgänge eines Dreierfilters je Achse, das nähert eine Glockenkurve an.
        for _ in 1 .. 3 do
            for stride in [| 3; 3 * nx; 3 * nx * ny |] do
                for k in stride .. grid.length - stride - 1 do
                    other.[k] <- 0.25f * grid.[k - stride] + 0.5f * grid.[k] + 0.25f * grid.[k + stride]
                let swap = grid
                grid <- other
                other <- swap
        fun (x: float) (y: float) (z: float) (out: JS.Float32Array) ->
            let gx, gy, gz = fx x - 0.5, fy y - 0.5, fz z - 0.5
            let i, l, m = int gx, int gy, int gz
            out.[0] <- 0.0f
            out.[1] <- 0.0f
            out.[2] <- 0.0f
            if i > 0 && l > 0 && m > 0 && i < nx - 1 && l < ny - 1 && m < nz - 1 then
                let tx, ty, tz = gx - float i, gy - float l, gz - float m
                for corner in 0 .. 7 do
                    let a, b, c = corner &&& 1, (corner >>> 1) &&& 1, corner >>> 2
                    let share = (if a = 1 then tx else 1.0 - tx) * (if b = 1 then ty else 1.0 - ty) * (if c = 1 then tz else 1.0 - tz)
                    let g = (((m + c) * ny + l + b) * nx + i + a) * 3
                    for k in 0 .. 2 do out.[k] <- out.[k] + float32 share * grid.[g + k]

    /// Backt Verdeckung und Streulicht in Panzer, Gewebe und Metall. Lack (die Kennzeichen
    /// der Menschen), Glas und Plasma behalten ihre Farbe.
    let bake (mesh: MeshData) : MeshData =
        let data = mesh.Vertices
        let count = data.length / 10
        let mutable reach = 0.0
        for n in 0 .. count - 1 do
            let x, y, z = float data.[n * 10], float data.[n * 10 + 1], float data.[n * 10 + 2]
            reach <- max reach (x * x + y * y + z * z)
        let reach = sqrt reach
        let free = openness data count reach
        let light = spill data count reach (fun _ -> true)
        let glow = floats 3
        let lift = 0.7 * 2.0 * reach / float cells
        for n in 0 .. count - 1 do
            let o = n * 10
            let surface = Materials.surface (float data.[o + 9])
            if surface = Materials.Chitin || surface = Materials.Rubber || surface = Materials.Metal then
                let shade = 0.10 + 0.90 * Math.Pow(float free.[n], 1.6)
                light (float data.[o] + float data.[o + 3] * lift) (float data.[o + 1] + float data.[o + 4] * lift)
                      (float data.[o + 2] + float data.[o + 5] * lift) glow
                let r, g, b = float glow.[0], float glow.[1], float glow.[2]
                let peak = max r (max g b)
                let power = 1.0 - exp (-2.6 * peak)
                let tint = 0.85 * power
                let scale = (0.16 + 0.84 * power) / max 1e-6 peak
                let blend c (lit: float) = float data.[o + c] * shade * (1.0 - tint) + lit * scale * tint
                let red, green, blue = blend 6 r, blend 7 g, blend 8 b
                data.[o + 6] <- float32 red
                data.[o + 7] <- float32 green
                data.[o + 8] <- float32 blue
                data.[o + 9] <- float32 (Materials.encode surface (0.62 * power * power))
        mesh
