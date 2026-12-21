namespace SpaceEngine

open System

/// Gemeinsame Rechenregeln. Keine Welt, Eingabe, Uhr oder Darstellung.
/// Zeiten in Spielsekunden, Entfernungen in Metern, Schäden in Schiffspunkten.
[<RequireQualifiedAccess>]
module CombatCore =
    type Priority = Balanced = 0 | Drive = 1 | Weapons = 2 | Shields = 3

    /// Zwölf Reaktoreinheiten. Vorrang verschiebt je eine Einheit der anderen Systeme.
    let units (priority: Priority) (system: Priority) =
        if priority = Priority.Balanced then 4
        elif priority = system then 6
        else 3

    let rate priority system = float (units priority system) / 4.0

    type LaserProfile =
        { Speed: float; Life: float; Damage: float; Interval: float }

    let standardLaser = { Speed = 520.0; Life = 1.25; Damage = 12.0; Interval = 0.13 }
    let wraithLaser = { standardLaser with Speed = 540.0; Interval = 0.14 }

    let boltSpeed (profile: LaserProfile) scale =
        if scale > 0.0 then profile.Speed * scale else profile.Speed

    let shotInterval interval power overdrive =
        (if overdrive then interval * 0.62 else interval) / power

    /// Die Felder verwenden eine einheitliche Skala. Bergung, Notfallschild und
    /// Ausrüstungswechsel können den Gesamtwert außerhalb eines Treffers ändern.
    let syncFields fields directed shield capacity =
        let expected = if capacity > 0.0 then WraithShield.capacity * (shield / capacity) else 0.0
        let delta = expected - WraithShield.total fields
        if not directed || delta < -1e-6 then WraithShield.setTotal fields expected
        // Auch den letzten Rest auffüllen. Nach einer Umleitung auf drei
        // Spender kann die Summe knapp unter der vollen Kapazität liegen.
        elif delta > 0.0 then WraithShield.recharge fields delta

    let redirect fields index =
        if index < 0 then WraithShield.balance fields
        else WraithShield.reinforce fields index

    /// Ein Treffer verbucht seinen Schaden genau einmal. Ohne Richtung gilt der
    /// Gesamtschild. Nur der gerichtete Fall verändert die übergebenen Felder.
    /// Der Aufrufer entscheidet über Hüllenuntergrenzen, Ausfälle und Zerstörung.
    let resolveHit fields shield capacity sector pierces damage =
        let incoming = max 0.0 damage
        let blockable = if pierces then incoming * 0.75 else incoming
        let absorbed =
            if sector < 0 || capacity <= 0.0 then min shield blockable
            else
                syncFields fields true shield capacity
                let scale = WraithShield.capacity / capacity
                let left = WraithShield.absorb fields sector (blockable * scale)
                min shield (max 0.0 (blockable - left / scale))
        struct (absorbed, incoming - absorbed)

    /// Eine Schildanlage kann vier Punkte Geschossenergie für einen Schildpunkt
    /// abfangen. Nur der beim Schildbruch übrige Anteil trifft die Hülle.
    let kineticHit fields shield capacity sector damage =
        let struct (absorbed, remainder) = resolveHit fields shield capacity sector false (damage * 0.25)
        struct (absorbed, remainder * 4.0)

    /// Ein angefangener Sperrschritt bleibt vollständig gesperrt.
    let recharge fields directed shield capacity delay perSecond dt =
        let next =
            if delay > 0.0 || shield >= capacity then shield
            else min capacity (shield + perSecond * dt)
        if directed then syncFields fields true next capacity
        next

    /// Zeit bis ein Projektil mit Geschwindigkeit `speed` ein Ziel trifft, das sich
    /// relativ zum Schuetzen bei (px, py, pz) befindet und mit (vx, vy, vz) bewegt.
    /// Loest |P + V t| = speed * t; liefert -1, wenn das Ziel nicht einholbar ist.
    /// Der Vorhaltepunkt ist dann Zielposition + Zielgeschwindigkeit * t.
    let interceptTime
        (px: float)
        (py: float)
        (pz: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (speed: float)
        : float =
        let a = vx * vx + vy * vy + vz * vz - speed * speed
        let b = 2.0 * (px * vx + py * vy + pz * vz)
        let c = px * px + py * py + pz * pz

        if abs a < 1e-6 then
            // Ziel so schnell wie das Projektil: lineare Gleichung
            if abs b < 1e-9 then -1.0
            else
                let t = -c / b
                if t > 0.0 then t else -1.0
        else
            let discriminant = b * b - 4.0 * a * c

            if discriminant < 0.0 then
                -1.0
            else
                let root = sqrt discriminant
                let t1 = (-b - root) / (2.0 * a)
                let t2 = (-b + root) / (2.0 * a)
                let lo = Math.Min(t1, t2)
                let hi = Math.Max(t1, t2)

                if lo > 0.0 then lo
                elif hi > 0.0 then hi
                else -1.0

    /// Für den Zielpunkt zählt die Bewegung relativ zum Geschoss vor dem
    /// Abschuss. Der Vorhalt entfällt, wenn dessen Flugzeit nicht ausreicht.
    let leadTime profile scale px py pz vx vy vz =
        let t = interceptTime px py pz vx vy vz (boltSpeed profile scale)
        if t > 0.0 && t < profile.Life then t else -1.0

    /// Strecke (x0,y0,z0)-(x1,y1,z1) gegen Kugel. Liefert den Streckenparameter
    /// t in [0, 1] des ersten Treffers oder -1. Beginnt die Strecke in der Kugel, ist t = 0.
    let segmentSphere
        (x0: float)
        (y0: float)
        (z0: float)
        (x1: float)
        (y1: float)
        (z1: float)
        (cx: float)
        (cy: float)
        (cz: float)
        (radius: float)
        : float =
        let dx = x1 - x0
        let dy = y1 - y0
        let dz = z1 - z0
        let mx = x0 - cx
        let my = y0 - cy
        let mz = z0 - cz
        let c = mx * mx + my * my + mz * mz - radius * radius

        if c <= 0.0 then
            0.0
        else
            let b = mx * dx + my * dy + mz * dz

            // Startpunkt ausserhalb und Bewegung von der Kugel weg
            if b >= 0.0 then
                -1.0
            else
                let a = dx * dx + dy * dy + dz * dz
                let discriminant = b * b - a * c

                if discriminant < 0.0 || a < 1e-12 then
                    -1.0
                else
                    let t = (-b - sqrt discriminant) / a
                    if t <= 1.0 then t else -1.0
