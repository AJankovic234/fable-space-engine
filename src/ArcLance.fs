namespace SpaceEngine

/// Ein Kondensator pro Schiff. Die Trefferliste bleibt für den Blitz und das HUD erhalten.
type ArcLanceState =
    { mutable Selected: bool
      mutable Energy: float
      mutable SinceShot: float
      Hits: ResizeArray<int> }

[<RequireQualifiedAccess>]
module ArcLance =
    let range = 380.0
    let jumpRange = 70.0
    let maxTargets = 4
    let interval = 0.85
    let cost = 22.0
    let capacity = 100.0
    let damage hop = 18.0 * (0.55 ** float hop)

    let create () =
        { Selected = false; Energy = capacity; SinceShot = 2.0; Hits = ResizeArray<int>(maxTargets) }

    let tickPowered arc power dt =
        arc.SinceShot <- arc.SinceShot + dt
        // Erst nach einer Feuerpause lädt der Kondensator, auch im Laserbetrieb.
        let recharge = min dt (max 0.0 (arc.SinceShot - 1.5))
        arc.Energy <- min capacity (arc.Energy + recharge * 18.0 * power)

    let tick arc dt = tickPowered arc 1.0 dt

    /// Der erste Treffer braucht eine Zielerfassung. Die weiteren suchen jeweils
    /// ab dem letzten Treffer, bei gleichem Abstand entscheidet die Reihenfolge.
    let tryFireClear arc origin target count alive position clear =
        if arc.Energy < cost || arc.SinceShot < interval - 1e-9 ||
           target < 0 || target >= count || not (alive target) ||
           Vec3.distanceSq origin (position target) > range * range || not (clear -1 target) then false
        else
            arc.Hits.Clear()
            arc.Hits.Add target
            let mutable current = target
            while current >= 0 && arc.Hits.Count < maxTargets do
                let center = position current
                let mutable best = -1
                let mutable nearest = jumpRange * jumpRange
                for i in 0 .. count - 1 do
                    if alive i && not (arc.Hits.Contains i) then
                        let d = Vec3.distanceSq center (position i)
                        if (d < nearest || (best < 0 && d = nearest)) && clear current i then
                            nearest <- d
                            best <- i
                current <- best
                if best >= 0 then arc.Hits.Add best
            arc.Energy <- arc.Energy - cost
            arc.SinceShot <- 0.0
            true

    let tryFire arc origin target count alive position =
        tryFireClear arc origin target count alive position (fun _ _ -> true)

[<RequireQualifiedAccess>]
module ArcVisuals =
    let private maxSegments = 24
    let batchCapacity = ArcLance.maxTargets * maxSegments * 3

    /// Die Kontur zuckt in diskreten Schritten. Kein Zugriff auf den Zufallsgenerator
    /// der Simulation, auch bei unterschiedlicher Bildrate bleibt der Kampf identisch.
    let push batch glow lights rotation (arc: ArcLanceState) muzzle position =
        let age = arc.SinceShot
        if age < 0.22 then
            let intensity = min 1.0 ((0.22 - age) * 7.0)
            let phase = floor (age * 32.0) * 17.0
            let flare (point: Vec3) size =
                InstanceBatch.push glow point rotation (Vec3.one * size) (0.38 * intensity) (1.7 * intensity) (3.4 * intensity) 1.0
                Lights.addPoint lights point.X point.Y point.Z (size * 3.2) 0.14 0.67 1.0 (3.0 * intensity)
            flare muzzle 3.2
            let mutable start = muzzle
            for hop in 0 .. arc.Hits.Count - 1 do
                let finish = position arc.Hits.[hop]
                let delta = finish - start
                let length = Vec3.length delta
                let width = if hop = 0 then 0.78 else 0.54
                if length > 0.01 then
                    let axis = delta / length
                    let x = Vec3.normalize (Vec3.cross axis (if abs axis.Y > 0.9 then Vec3.unitX else Vec3.unitY))
                    let y = Vec3.cross axis x
                    let n = min maxSegments (max 6 (int (length / 8.0)))
                    let amplitude = min 4.5 (length * 0.055)
                    let mutable a = start
                    for j in 1 .. n do
                        let t = float j / float n
                        let seed = phase + 13.0 * float hop + float j
                        let b =
                            if j = n then finish
                            else
                                let jitter = x * sin (seed * 23.51) + y * sin (seed * 9.18)
                                Vec3.lerp start finish t + jitter * (amplitude * sin (t * System.Math.PI))
                        let q = Quat.lookRotation (b - a) Vec3.up
                        let len = Vec3.distance a b
                        let layer size r g blue =
                            let d = size * width
                            InstanceBatch.push batch a q (Vec3(d, d, len + d * 0.16)) (r * intensity) (g * intensity) (blue * intensity) 1.0
                        layer 2.7 0.015 0.12 0.39
                        layer 1.0 0.08 0.83 2.8
                        layer 0.43 2.4 2.9 3.4
                        a <- b
                flare finish (if hop = 0 then 10.0 else 7.5)
                start <- finish
