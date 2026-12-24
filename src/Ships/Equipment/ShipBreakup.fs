namespace SpaceEngine

/// Gemeinsame, rein optische Zerlegung für Prolog, Sektoren und Simulator.
/// Die Flugbahnen entstehen einmal beim Abschuss, bevor der Schiffsplatz frei wird.
[<RequireQualifiedAccess>]
module ShipBreakup =
    // Die Nummern fliegender Bolzen stehen auch in Spielständen.
    type Cause =
        | Impact = 0 | Laser = 1 | Arc = 2 | Warhead = 3
        | Focus = 4 | Repeater = 5 | Plasma = 6 | Scatter = 7 | Cryo = 8 | Rail = 9
        | Turret = 10 | Beam = 11 | Battery = 12 | Torpedo = 13 | Enhanced = 14
        | Scout = 15 | Overdrive = 16 | Allied = 17 | Hostile = 18 | Wraith = 19
        | Chen = 20
        // Khar-Vulkath: Partikelwerfer, Plasma-Lanze und Sporentorpedo.
        | Particle = 21 | Lance = 22 | Spore = 23
        // Zhir-Ikath: Klinge des Sichelwerfers.
        | Sickle = 24
        // Skir-Uzath: Stachel an der Sehne.
        | Barb = 25
        // Nesh-Arakath: Giftdorn und Schaden, den ein vernähtes Schiff von seinem Nachbarn erbt.
        | Thorn = 26 | Silk = 27
        // Vrak-Ghulath: Speichel mit seiner Säure, Stich des Rüssels und geschleudertes leeres Schiff.
        | Spit = 28 | Rostrum = 29 | Husk = 30
    type Hull = Drone = 0 | Fighter = 1 | Heavy = 2 | Capital = 3

    type Fragment =
        { Offset: Vec3
          Travel: Vec3
          Spin: Vec3
          Scale: Vec3
          Delay: float
          Rate: float }

    type Burst =
        { Start: float
          Origin: Vec3
          Drift: Vec3
          Rotation: Quat
          Radius: float
          Hull: Hull
          Cause: Cause
          Axis: Vec3
          Cut: Vec3
          Lift: Vec3
          Accent: Vec3
          Variant: int
          Pace: float
          Duration: float
          Pieces: Fragment[]
          Jets: Vec3[] }

    [<Literal>]
    let Capacity = 18

    let explosive cause =
        match cause with
        | Cause.Warhead | Cause.Enhanced | Cause.Torpedo | Cause.Scout | Cause.Spore -> true
        | _ -> false

    let private accent cause =
        match cause with
        | Cause.Laser -> Vec3(0.52, 2.8, 1.44)
        | Cause.Wraith -> Vec3(0.32, 2.5, 3.2)
        | Cause.Focus -> Vec3(1.75, 0.42, 3.9)
        | Cause.Repeater -> Vec3(1.6, 3.1, 0.45)
        | Cause.Chen -> Vec3(2.6, 1.3, 0.48)
        | Cause.Plasma -> Vec3(3.6, 0.37, 0.82)
        | Cause.Scatter -> Vec3(2.4, 2.3, 0.45)
        | Cause.Cryo -> Vec3(0.42, 2.45, 3.4)
        | Cause.Rail -> Vec3(1.15, 1.42, 4.0)
        | Cause.Turret -> Vec3(0.26, 1.15, 3.6)
        | Cause.Arc -> Vec3(0.16, 1.25, 3.8)
        | Cause.Beam -> Vec3(3.8, 0.08, 0.46)
        | Cause.Overdrive -> Vec3(1.7, 3.6, 3.8)
        | Cause.Enhanced -> Vec3(1.0, 0.85, 3.9)
        | Cause.Particle -> Vec3(2.5, 0.5, 3.3)
        | Cause.Lance -> Vec3(1.9, 0.62, 4.0)
        | Cause.Spore -> Vec3(2.9, 0.42, 2.9)
        | Cause.Sickle -> Vec3(0.45, 3.6, 2.1)
        | Cause.Barb -> Vec3(3.7, 0.52, 0.30)
        | Cause.Thorn | Cause.Silk -> Vec3(1.5, 2.2, 3.6)
        | Cause.Spit | Cause.Rostrum -> Vec3(2.7, 3.2, 0.25)
        | Cause.Scout | Cause.Hostile -> Vec3(3.6, 0.25, 0.14)
        | Cause.Torpedo | Cause.Battery -> Vec3(3.9, 1.1, 0.12)
        | _ -> Vec3(3.2, 1.6, 0.38)

    // Feuerball und später gezündete Funken passen zur Waffe. Bei konventionellen
    // Treffern bleibt unter den farbigen Spitzen die heiße Triebwerksglut.
    let heatTint cause =
        match cause with
        | Cause.Cryo -> Vec3(0.035, 0.38, 0.72)
        | Cause.Plasma -> Vec3(1.0, 0.12, 0.28)
        | Cause.Focus -> Vec3(0.34, 0.09, 0.64)
        | Cause.Rail -> Vec3(0.22, 0.26, 0.77)
        | Cause.Beam -> Vec3(0.95, 0.04, 0.10)
        | Cause.Arc -> Vec3(0.08, 0.23, 0.56)
        | Cause.Turret -> Vec3(0.16, 0.32, 0.78)
        | Cause.Repeater -> Vec3(0.38, 0.71, 0.14)
        | Cause.Chen -> Vec3(0.92, 0.49, 0.16)
        | Cause.Scatter -> Vec3(0.72, 0.38, 0.07)
        | Cause.Overdrive -> Vec3(0.36, 0.68, 0.73)
        | Cause.Hostile -> Vec3(0.82, 0.08, 0.04)
        | Cause.Particle | Cause.Spore -> Vec3(0.54, 0.09, 0.52)
        | Cause.Lance -> Vec3(0.40, 0.13, 0.78)
        | Cause.Sickle -> Vec3(0.09, 0.66, 0.40)
        | Cause.Barb -> Vec3(0.86, 0.12, 0.06)
        | Cause.Thorn | Cause.Silk -> Vec3(0.30, 0.46, 0.78)
        | Cause.Spit | Cause.Rostrum -> Vec3(0.58, 0.70, 0.06)
        | _ -> Vec3.zero

    // Ein Stück Außenhaut mit versteifter Rückseite und glühender Bruchkante.
    let createBatch renderer =
        let b = MeshBuilder()
        let p = Vec3(-0.95, 0.0, -0.5)
        let q = Vec3(-0.72, 0.0, 0.68)
        b.Slab([| p; Vec3(0.9, 0.04, -0.28); Vec3(0.55, 0.12, 0.35); q |],
               [| 0.15; 0.05; 0.06; 0.15 |], Vec3.up, MeshColor.rgb 0.34 0.40 0.49)
        b.Box(Vec3(-0.14, -0.13, 0.0), Vec3(0.64, 0.08, 0.11), MeshColor.metal 0.16 0.19 0.23)
        let edge = Vec3(0.12, 0.0, 0.0)
        b.Slab([| p; p + edge; q + edge; q |], Array.create 4 0.16, Vec3.up, MeshColor.glow 2.4 0.47 0.05 1.0)
        Renderer.createBatch renderer (Renderer.createMesh renderer (b.Build())) (Capacity * 14) Opaque

    let expire (bursts: ResizeArray<Burst>) now =
        for i = bursts.Count - 1 downto 0 do
            if now - bursts.[i].Start >= bursts.[i].Duration then bursts.RemoveAt i

    let start (bursts: ResizeArray<Burst>) now (origin: Vec3) (velocity: Vec3) rotation radius hull cause (incoming: Vec3) =
        if bursts.Count = Capacity then bursts.RemoveAt 0
        let count, duration, speed =
            match hull with
            | Hull.Drone -> 4, 1.25, 4.4
            | Hull.Fighter -> 7, 2.1, 3.2
            | Hull.Heavy -> 10, 2.9, 1.9
            | _ -> 14, 4.2, 1.1
        // Eigener Generator, damit eine andere Waffe die nächsten KI-Würfe nicht ändert.
        let rng = Rng(int (now * 1000.0) ^^^ int (origin.X * 31.0 + origin.Y * 71.0 + origin.Z))
        let axis = if Vec3.lengthSq incoming > 1e-6 then Vec3.normalize incoming else Quat.forward rotation
        // Auch nahe Zeitstempel und benachbarte Schiffe sollen sich unterscheiden.
        // Dafür mehr als die obersten Bits des Xorshift-Werts verwenden.
        rng.NextFloat() |> ignore
        let pace = rng.Range(0.85, 1.15)
        let variant = int (rng.NextFloat() * 65536.0) % 3
        let cut = Quat.rotateVec3 (Quat.fromAxisAngle axis (rng.Range(-0.85, 0.85)))
                      (Quat.right (Quat.lookRotation axis (Quat.up rotation)))
        let lift = Vec3.cross cut axis
        let blast = explosive cause
        let kick, thrust =
            match cause with
            | Cause.Torpedo -> 1.8, 0.42
            | Cause.Enhanced -> 1.65, 0.25
            | Cause.Warhead -> 1.45, 0.14
            | Cause.Scout -> 1.22, 0.62
            | Cause.Plasma -> 0.62, 0.15
            | Cause.Cryo -> 0.87, 0.0
            | Cause.Rail -> 1.4, 1.3
            | Cause.Lance -> 1.3, 0.95
            | Cause.Spore -> 1.55, 0.2
            | Cause.Laser | Cause.Wraith | Cause.Overdrive | Cause.Particle -> 1.0, 0.35
            | _ -> 1.0, 0.0
        let side = if rng.NextFloat() < 0.5 then -1.0 else 1.0
        let skew = cut * side
        let cadence = pace * (if hull = Hull.Capital then 0.125 else 0.075)
        let pieces =
            Array.init count (fun i ->
                // Jäger verlieren zuerst die beiden Flächen. Bei großen Rümpfen
                // verteilen sich die Platten vom Bug bis zu den Triebwerken.
                let wing = hull = Hull.Fighter && i < 2
                let radial = if wing then Quat.right rotation * (if i = 0 then -1.0 else 1.0) else rng.UnitVector()
                let along = if hull >= Hull.Heavy then float i / float (count - 1) * 1.6 - 0.8 else 0.0
                // Radialer Bruch, einseitiger Ausbruch oder zwei auseinanderdriftende Gruppen.
                let split =
                    match variant with
                    | 1 -> skew * (if i % 3 = 0 then -0.75 else 0.55)
                    | 2 -> lift * (if i % 2 = 0 then 0.68 else -0.68)
                    | _ -> Vec3.zero
                let outward = radial + split + rng.UnitVector() * 0.28 + axis * thrust
                let size = if wing then 0.42 else rng.Range(0.09, 0.25)
                { Offset = (radial * (if wing then 0.48 else 0.18) + Quat.forward rotation * along) * radius
                  Travel = outward * (speed * radius * kick * rng.Range(0.48, 1.2))
                  Spin = rng.UnitVector()
                  Scale = Vec3(size, rng.Range(0.12, 0.42), size * rng.Range(0.55, 1.6)) * radius
                  Delay =
                    match hull with
                    | Hull.Capital | Hull.Heavy ->
                        let order =
                            match variant with
                            | 1 -> count - 1 - i
                            | 2 -> abs (2 * i - count + 1)
                            | _ -> i
                        float order * cadence
                    | _ when blast -> float ((i + variant) % 4) * 0.09 * pace
                    | _ when cause = Cause.Plasma -> float i * 0.064 * pace
                    | _ when cause = Cause.Cryo -> 0.15 * pace
                    | _ -> 0.0
                  Rate = rng.Range(1.3, 3.8) * sqrt speed })
        let transverse angle = cut * cos angle + lift * sin angle
        let jetCount = count * 2 + (if blast || cause = Cause.Cryo || cause = Cause.Scatter then 20 else 6)
        let jets =
            Array.init jetCount (fun i ->
                let direction =
                    match cause with
                    | Cause.Laser | Cause.Wraith | Cause.Overdrive | Cause.Beam ->
                        axis * rng.Range(0.4, 1.5) + cut * rng.Range(-1.6, 1.6) + lift * rng.Range(-0.32, 0.32)
                    | Cause.Scatter ->
                        transverse (float (i % 4) * 1.5708 + rng.Range(-0.18, 0.18)) + rng.UnitVector() * 0.13
                    | Cause.Focus | Cause.Enhanced ->
                        transverse (6.2832 * float i / float jetCount) * rng.Range(0.85, 1.1)
                    | Cause.Rail | Cause.Lance -> axis * rng.Range(1.2, 2.8) + rng.UnitVector() * 0.53
                    | Cause.Turret -> skew * (if i % 2 = 0 then 0.8 else -0.8) + rng.UnitVector() * 0.5
                    | Cause.Plasma -> rng.UnitVector() * 0.52
                    | Cause.Scout | Cause.Battery -> axis * 0.9 + rng.UnitVector() * 0.85
                    | _ -> rng.UnitVector()
                direction * (radius * rng.Range(3.0, if blast then 14.0 else 9.0)))
        if cause = Cause.Laser || cause = Cause.Wraith || cause = Cause.Overdrive then
            // Auch aus der Schützenperspektive bleibt die Schnittachse sichtbar.
            jets.[0] <- cut * (radius * 10.0)
            jets.[1] <- -jets.[0]
        let burst =
            { Start = now; Origin = origin; Drift = velocity * 0.5; Rotation = rotation
              Radius = radius; Hull = hull; Cause = cause; Duration = duration
              Axis = axis; Cut = cut; Lift = lift; Accent = accent cause; Variant = variant; Pace = pace
              Pieces = pieces; Jets = jets }
        bursts.Add burst
        burst

    let private streak batch (tip: Vec3) (delta: Vec3) width r g b =
        InstanceBatch.push batch (tip - delta * 0.5) (Quat.lookRotation delta Vec3.up)
            (Vec3(width, width, Vec3.length delta)) r g b 1.0

    /// Überschläge folgen den auseinanderfliegenden Teilen. Die Knicke wechseln
    /// in festen Zeitintervallen, unabhängig von der Bildrate.
    let private arc streaks origin (target: Vec3) seed radius power =
        let mutable prev = origin
        for j in 1 .. 6 do
            let phase = seed + float j * 7.61
            let p = Vec3.lerp origin target (float j / 6.0)
            let next =
                if j = 6 then p
                else p + Vec3(sin phase, cos (phase * 2.4), sin (phase * 3.1)) * (radius * 0.18)
            let delta = next - prev
            let tip = next + delta * 0.17
            streak streaks tip (delta * 1.5) (radius * 0.11) 0.0 (0.48 * power) (2.8 * power)
            streak streaks tip (delta * 1.5) (radius * 0.045) power (2.8 * power) (3.4 * power)
            prev <- next

    let private discharge (burst: Burst) t (center: Vec3) cameraRotation streaks glow rings lights =
        let s, cause, c = burst.Radius, burst.Cause, burst.Accent
        let u = t / burst.Pace
        let sprite pos size intensity =
            InstanceBatch.push glow pos cameraRotation (Vec3.one * (s * size))
                (c.X * intensity) (c.Y * intensity) (c.Z * intensity) 1.0
        let line origin (delta: Vec3) width intensity =
            streak streaks (origin + delta) delta (s * width) (c.X * intensity) (c.Y * intensity) (c.Z * intensity)
        let wave pos plane radius intensity =
            InstanceBatch.push rings pos plane (Vec3.one * (s * radius))
                (c.X * intensity) (c.Y * intensity) (c.Z * intensity) 1.0
        let blast = explosive cause
        let flash = max 0.0 (1.0 - u / (if blast then 0.52 else 0.32))
        if flash > 0.0 then
            let intensity = flash * flash
            sprite center (2.8 - flash) intensity
            Lights.addPoint lights center.X center.Y center.Z (s * 6.0) c.X c.Y c.Z (2.5 * intensity)
            if blast && cause <> Cause.Scout then
                let plane = burst.Rotation * Quat.fromAxisAngle Vec3.unitX (1.1 * burst.Pace)
                wave center plane (5.0 - 4.6 * intensity) (0.32 * flash)

        // Dem ersten Blitz folgen je nach Bruchbild ein kurzes Ausgasen zur
        // Seite oder zwei versetzte Zündungen in den wegbrechenden Hälften.
        if u > 0.2 && u < 1.05 && not (cause = Cause.Cryo || cause = Cause.Arc) then
            if burst.Variant = 1 then
                let a = (u - 0.2) / 0.85
                let tongue = burst.Pieces.[0].Travel * 0.6 + burst.Cut * (1.7 * s)
                let f = sin (a * 3.14159)
                let jet = tongue * (0.28 + 1.15 * a)
                line center jet (0.52 * f) (0.85 * f)
                for j = 1 to 5 do
                    let k = float j * 0.2
                    sprite (center + jet * k) (1.45 - k) (f * (1.0 - k * 0.7))
            elif burst.Variant = 2 then
                for i = 0 to 1 do
                    let a = (u - 0.21 - 0.16 * float i) / 0.64
                    if a > 0.0 && a < 1.0 then
                        let d = if i = 0 then burst.Lift else -burst.Lift
                        let pos = center + d * (s * (1.05 + 1.6 * a))
                        let f = (1.0 - a) * min 1.0 (a * 9.0)
                        sprite pos (1.2 + a * 1.4) (1.7 * f)
                        for k = 0 to 3 do
                            line pos (burst.Jets.[i * 4 + k] * (0.34 * a)) 0.069 f

        // Die Silhouette folgt der Schussrichtung, auch wenn der Schütze abdreht.
        match cause with
        | Cause.Rail | Cause.Lance | Cause.Beam when u < 0.53 ->
            let f = 1.0 - u / 0.53
            let ray = burst.Axis * (s * (if cause = Cause.Beam then 4.0 elif cause = Cause.Lance then 6.5 else 9.0))
            line (center - ray * 0.35) (ray * 1.35) ((if cause = Cause.Lance then 0.36 else 0.23) * f) f
            if cause <> Cause.Beam then
                let plane = Quat.lookRotation burst.Axis burst.Lift
                for j = 0 to 2 do
                    let a = u - 0.065 * float j
                    if a >= 0.0 then
                        let point = center + burst.Axis * (s * (a * 8.0 - 0.5))
                        wave point plane (0.36 + a * 5.2) (f * 0.29)
            else
                let d = burst.Cut * (s * (1.3 + u * 4.0))
                line center d 0.22 f
                line center (-d) 0.22 f
                sprite (center + d) 1.1 f
                sprite (center - d) 1.1 f
        | Cause.Focus when u < 0.48 ->
            let f = max 0.0 (1.0 - abs (u - 0.2) / 0.22)
            sprite center (1.2 + 2.3 * f) (f * 2.0)
        | Cause.Plasma when u < 1.15 ->
            for i = 0 to 5 do
                let a = u - float i * 0.085
                if a >= 0.0 && a < 0.72 then
                    let p = center + burst.Jets.[i] * (0.26 + 0.24 * a)
                    sprite p (0.45 + 2.1 * a) (1.15 * (1.0 - a / 0.72))
        | Cause.Repeater | Cause.Turret | Cause.Hostile | Cause.Allied ->
            let taps = if cause = Cause.Turret then 2 elif cause = Cause.Repeater then 4 else 3
            for i = 0 to taps - 1 do
                let a = u - 0.097 * float i
                if a >= 0.0 && a < 0.25 then
                    let spacing = if cause = Cause.Turret then 2.8 else 1.2
                    let pos = center + burst.Cut * (s * (float i - float (taps - 1) * 0.5) * spacing)
                    sprite pos (1.4 + a * 2.0) (1.9 * (1.0 - a * 4.0))
        | Cause.Torpedo | Cause.Enhanced | Cause.Spore when u > 0.19 && u < 0.93 ->
            let a = (u - 0.19) / 0.74
            let plane = Quat.lookRotation burst.Lift burst.Axis
            let p = center + burst.Axis * (s * a)
            wave p plane (0.3 + 6.4 * a) (0.32 * (1.0 - a))
            sprite p (1.6 + a * 4.0) (1.7 * (1.0 - a) ** 3.0)
            if cause = Cause.Torpedo then
                let d = burst.Cut * (s * (1.0 + a * 2.7))
                sprite (p + d) (1.2 + 1.9 * a) (1.0 - a)
                sprite (p - d) (1.2 + 1.9 * a) (1.0 - a)
        | Cause.Battery | Cause.Overdrive when u < 0.4 ->
            let d = burst.Lift * (s * (0.5 + 9.0 * u))
            line center d 0.16 (1.0 - u * 2.5)
            line center (-d) 0.16 (1.0 - u * 2.5)
        | _ -> ()

        if u < 1.2 then
            for i = 0 to burst.Jets.Length - 1 do
                let age =
                    match cause with
                    | Cause.Cryo -> u - 0.15
                    | Cause.Repeater -> u - float (i % 4) * 0.097
                    | Cause.Turret | Cause.Enhanced -> u - float (i % 2) * 0.097
                    | Cause.Hostile | Cause.Allied -> u - float (i % 3) * 0.097
                    | _ -> u
                let life = 0.36 + 0.06 * float (i % 8)
                let f = 1.0 - age / life
                if age >= 0.0 && f > 0.0 then
                    let jet = burst.Jets.[i]
                    let head = Vec3.mulAdd center jet (age + 0.035)
                    let tail = jet * (min (age + 0.035) (0.18 * f))
                    match cause with
                    | Cause.Focus ->
                        let turn = Quat.fromAxisAngle burst.Axis (u * 5.8)
                        let radial = Quat.rotateVec3 turn jet
                        let tangent = Vec3.cross burst.Axis radial
                        let distance = abs (u - 0.2) * 1.55
                        let pos = center + radial * distance
                        line pos (radial * (if u < 0.2 then -0.07 else 0.07) + tangent * 0.085) 0.075 f
                    | Cause.Cryo ->
                        line (head - tail) tail (0.045 + 0.13 * f) (1.2 * f)
                        if i % 3 = 0 then sprite head 0.68 (0.34 * f)
                    | Cause.Scatter ->
                        line (head - tail * 1.7) (tail * 1.7) (0.048 + 0.088 * f) (1.4 * f)
                        sprite head 0.36 (0.62 * f)
                    | Cause.Wraith when i < 2 ->
                        let shift = burst.Lift * (s * 0.13)
                        line (center + shift) (head - center) 0.094 f
                        line (center - shift) (head - center) 0.094 f
                    | Cause.Laser | Cause.Overdrive when i < 2 ->
                        line center (head - center) 0.12 f
                    | Cause.Plasma ->
                        sprite head (0.34 + 0.45 * f) (0.87 * f)
                    | _ ->
                        line (head - tail) tail (0.025 + f * 0.048) f

    let push (bursts: ResizeArray<Burst>) now cameraRotation plates streaks glow rings lights =
        InstanceBatch.clear plates
        for burst in bursts do
            let t = max 0.0 (now - burst.Start)
            let s = burst.Radius
            let center = Vec3.mulAdd burst.Origin burst.Drift t
            let electric = burst.Cause = Cause.Arc
            let blast = explosive burst.Cause
            let frozen = burst.Cause = Cause.Cryo
            let tint = heatTint burst.Cause
            let sprite pos size r g b =
                InstanceBatch.push glow pos cameraRotation (Vec3.one * size) r g b 1.0
            if t < 1.4 then discharge burst t center cameraRotation streaks glow rings lights

            for i = 0 to burst.Pieces.Length - 1 do
                let piece = burst.Pieces.[i]
                let burn = t - piece.Delay
                let travel = if burst.Hull >= Hull.Heavy || frozen then max 0.0 burn else t
                let p = center + piece.Offset + piece.Travel * travel
                let spin = Quat.fromAxisAngle piece.Spin (t * piece.Rate)
                let fade = max 0.0 (min 1.0 ((burst.Duration - t) * 2.5))
                let heat = max 0.0 (1.0 - t / (burst.Duration * 0.68))
                if frozen then
                    InstanceBatch.push plates p (spin * burst.Rotation) (piece.Scale * fade) 0.11 0.82 1.6 (heat * 0.65)
                else
                    InstanceBatch.push plates p (spin * burst.Rotation) (piece.Scale * fade)
                        (0.26 + heat) (0.32 + heat * 0.53) (0.38 + heat * 0.36) 0.0
                if electric && i < 5 && t < 0.56 then
                    let from =
                        if i = 0 || burst.Variant = 0 then center
                        else
                            let parent = burst.Pieces.[(i - 1) / burst.Variant]
                            let age = if burst.Hull >= Hull.Heavy then max 0.0 (t - parent.Delay) else t
                            center + parent.Offset + parent.Travel * age
                    arc streaks from p (float i * 31.7 + floor (t * 24.0) * 13.4) s (1.0 - t / 0.56)
                // Nachzündungen laufen längs des Rumpfs. Sprengköpfe zünden
                // mehrere auseinanderfliegende Teile kurz hintereinander.
                if burn >= 0.0 && heat > 0.0 then
                    let hot = heat * heat
                    let plume = (if blast then 1.55 elif frozen then 0.75 else 1.0) * s
                    let charge =
                        if frozen then 1.0
                        elif tint.X > 0.0 || burst.Cause = Cause.Enhanced then min 1.0 (max 0.0 ((0.86 - t) * 2.4))
                        else 0.0
                    let c = burst.Accent
                    for j = 0 to 4 do
                        let u = float j * 0.2
                        let pos = Vec3.mulAdd p piece.Travel (-u * min burn 0.34)
                        let f = hot * (1.0 - u)
                        let ember = f * (1.0 - charge)
                        let accent = f * charge * 0.42
                        sprite pos (plume * (0.54 + u * 0.58)) (1.6 * ember + c.X * accent)
                            (0.42 * ember * f + c.Y * accent) (0.046 * ember + c.Z * accent)
                    if piece.Delay > 0.0 && burn < 0.48 && not frozen then
                        let f = 1.0 - burn / 0.48
                        sprite p (plume * (1.8 - f)) (c.X * f) (c.Y * f * f) (c.Z * f * f)
