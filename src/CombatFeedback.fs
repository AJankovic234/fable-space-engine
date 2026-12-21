namespace SpaceEngine

// =====================================================================================
//  CombatFeedback.fs  -  reine Hilfsrechnungen fuer das Kampf-Feedback im HUD
//
//  * Trefferrichtung: Aus einer Richtung im Kamerasystem (x rechts, y oben,
//    Blick entlang -z) wird der Bildschirmwinkel des roten Hinweisbogens.
//  * Zielwahl nach Entfernung (Taste N): naechstgelegenes Ziel, jeder weitere
//    Druck das naechstfernere.
// =====================================================================================

open System

[<RequireQualifiedAccess>]
module CombatFeedback =

    /// Lebensdauer eines Trefferrichtungs-Hinweises in Sekunden.
    [<Literal>]
    let DamageIndicatorTime = 1.4

    [<Literal>]
    let PassTime = 0.24

    [<Literal>]
    let BreakTime = 0.44

    /// Nur Anzeigezustand. Die Balken merken sich die verlorenen Anteile
    /// einer Salve, auch bei mehreren Treffern im selben Physikschritt.
    type State =
        { mutable ShieldGlow: float
          mutable ShieldLoss: float
          mutable HullLoss: float
          mutable ShieldDown: float
          mutable TargetBreak: float
          mutable PassLeft: float
          mutable PassOffset: Vec3
          mutable Quiet: float }

    let create () =
        { ShieldGlow = 0.0; ShieldLoss = 0.0; HullLoss = 0.0; ShieldDown = 0.0
          TargetBreak = 0.0; PassLeft = 0.0; PassOffset = Vec3.zero; Quiet = 0.0 }

    let advance state dt =
        let fade = exp (-3.5 * dt)
        state.ShieldLoss <- state.ShieldLoss * fade
        state.HullLoss <- state.HullLoss * fade
        state.ShieldGlow <- max 0.0 (state.ShieldGlow - 2.5 * dt)
        state.ShieldDown <- max 0.0 (state.ShieldDown - dt)
        state.TargetBreak <- max 0.0 (state.TargetBreak - dt)
        state.PassLeft <- max 0.0 (state.PassLeft - dt)
        state.Quiet <- max 0.0 (state.Quiet - dt)

    let impact state (ship: Ship) shieldDamage hullDamage broken =
        state.PassLeft <- 0.0
        state.Quiet <- max state.Quiet PassTime
        state.ShieldLoss <- min 1.0 (state.ShieldLoss + shieldDamage / max 1.0 ship.MaxShield)
        state.HullLoss <- min 1.0 (state.HullLoss + hullDamage / max 1.0 ship.MaxHull)
        if broken then state.ShieldDown <- 1.35
        if hullDamage > 1e-6 then state.ShieldGlow <- 0.0
        elif shieldDamage > 0.0 then
            state.ShieldGlow <- min 0.85 (state.ShieldGlow + (if broken then 0.7 else 0.22) + shieldDamage * 0.02)

    /// Ein kurzer Impuls pro vorbeiziehender Salve. Ein Treffer hat Vorrang.
    let nearMiss state offset =
        if state.Quiet > 0.0 then false
        else
            state.PassOffset <- offset
            state.PassLeft <- PassTime
            state.Quiet <- 0.32
            true

    let passPan rotation offset =
        let local = Quat.rotateVec3 (Quat.conjugate rotation) offset
        local.X / max 0.01 (Vec3.length local)

    /// Bildschirmwinkel (Canvas-Konvention: 0 = rechts, pi/2 = unten) und Gewicht 0.25..1
    /// fuer eine Schadensquelle in Richtung (x, y, z) im Kamerasystem. Quellen genau
    /// hinter der Kamera zeigen nach unten (wie die Randpfeile); Quellen nahe der
    /// Blickrichtung sind ohnehin im Bild und werden schwaecher gezeichnet.
    let indicator (x: float) (y: float) (z: float) : struct (float * float) =
        let planar = sqrt (x * x + y * y)
        let length = sqrt (x * x + y * y + z * z)
        let angle = if planar < 1e-6 then Math.PI * 0.5 else atan2 (-y) x
        // Winkel zwischen Blickrichtung (-z) und Quelle: 0 = genau voraus, pi = genau hinten
        let offAxis = if length < 1e-9 then Math.PI else acos (Math.Max(-1.0, Math.Min(1.0, -z / length)))
        let weight = Math.Max(0.25, Math.Min(1.0, offAxis / 0.6))
        struct (angle, weight)

    /// Naechstes Ziel nach Entfernung von `from`: Ohne gueltiges aktuelles Ziel
    /// (`current` < 0 oder tot) das naechstgelegene, sonst das naechstfernere; nach dem
    /// fernsten wieder das naechstgelegene. Gleiche Entfernungen ordnet der Index.
    /// -1, wenn kein Gegner lebt.
    let nextByDistance (enemies: Ship[]) (from: Vec3) (current: int) : int =
        let currentDistance =
            if current >= 0 && current < enemies.Length && enemies.[current].Alive then
                Vec3.distanceSq enemies.[current].Position from
            else
                -1.0

        let mutable nearest = -1
        let mutable nearestDistance = Double.MaxValue
        let mutable next = -1
        let mutable nextDistance = Double.MaxValue

        for i in 0 .. enemies.Length - 1 do
            if enemies.[i].Alive then
                let d = Vec3.distanceSq enemies.[i].Position from

                if d < nearestDistance then
                    nearest <- i
                    nearestDistance <- d

                if currentDistance >= 0.0 && i <> current
                   && (d > currentDistance || (d = currentDistance && i > current))
                   && d < nextDistance then
                    next <- i
                    nextDistance <- d

        if next >= 0 then next else nearest
