namespace SpaceEngine

/// Gemeinsame Flugentscheidungen im Kurvenkampf. Schussfreigabe, Aufträge
/// und akute Gefahren bewertet der jeweilige Pilot vor der Kursübernahme.
module PilotFlight =
    let minThrottle = 0.55
    let pursuitGain = 2.0
    let pursuitCone = 0.9993
    let extendTime = 4.0
    let private jinkThreat = 0.985

    /// Kampagne und Training kennen auch Anflüge ohne vorherigen Feuerpass.
    /// Die Zeit im engen Kreis zählt nur gegen dasselbe sichtbare Ziel.
    type Contact =
        { mutable Target: Ship option
          mutable Circling: float
          mutable ExposedFor: float
          mutable Extends: int }

    let create () = { Target = None; Circling = 0.0; ExposedFor = 0.0; Extends = 0 }

    let clear contact =
        contact.Target <- None
        contact.Circling <- 0.0
        contact.ExposedFor <- 0.0
        contact.Extends <- 0

    let rank skill =
        if skill >= PilotSkill.Ace then 2.0
        elif skill >= PilotSkill.Regular then 1.0
        else 0.0

    let behind threat facing = threat < 0.0 && facing > 0.7

    /// Für den Vorhalt zählt die beobachtete Drift nur bei Sichtkontakt.
    let track world ship target flight skill =
        flight > 0.0 && skill >= PilotSkill.Regular && TeamTactics.visible world ship target

    /// Nur die Fahrt entlang der Sichtlinie hält den Abstand zum Verfolger.
    let pursuitThrottle style (ship: Ship) (target: Ship) (delta: Vec3) distance =
        let trail =
            match style with
            | PilotTactics.Style.Offensive -> 90.0
            | PilotTactics.Style.Defensive -> 170.0
            | _ -> 120.0
        let line = delta * (1.0 / max 0.01 distance)
        let speed = Vec3.dot target.Velocity line + (distance - trail) * 0.8
        min 1.0 (max minThrottle (speed / ship.CruiseSpeed))

    /// Im Duell eine begonnene Wende zum Gegner zu Ende fliegen. Der
    /// Verfolgte kann auch ohne ersten Frontalpass im Visier feststecken.
    let shouldExtend duel passed exposed threat facing distance =
        let trapped = duel && exposed >= CombatThreat.breakDuration && threat > jinkThreat
        (passed || trapped) && distance < 120.0 && facing < 0.9 &&
        not (behind threat facing) && not (duel && facing >= 0.45)

    /// Unterschiedliche Abstände verhindern, dass beide Piloten im Gleichtakt wenden.
    let extendDistance phase count =
        260.0 * (1.0 + 0.35 * sin (phase * 7.0 + float count * 2.3))

    let extendCourse (ship: Ship) (delta: Vec3) distance threat now phase =
        let away = Vec3.normalize (Quat.forward ship.Rotation - delta * (1.0 / max 0.01 distance))
        let wobble =
            if threat > jinkThreat then Quat.up ship.Rotation * (0.25 * sin (now * 3.0 + phase))
            else Vec3.zero
        Vec3.normalize (away + wobble)

    let exposure previous interval threat facing distance reach =
        if threat > jinkThreat && distance < reach && facing < 0.97 then previous + interval else 0.0

    let observe contact target dt threat facing distance reach =
        if not (contact.Target |> Option.exists (fun other -> obj.ReferenceEquals(other, target))) then
            clear contact
            contact.Target <- Some target
        contact.Circling <-
            if distance < 80.0 && facing < 0.75 then contact.Circling + dt else 0.0
        contact.ExposedFor <- exposure contact.ExposedFor dt threat facing distance reach

    /// Die Hakenrichtung wechselt um den goldenen Winkel. Rekruten reagieren
    /// nach 0,40 s, Piloten nach 0,24 s und Asse nach 0,08 s.
    let jink duel facing exposed level (ship: Ship) (delta: Vec3) distance now phase (aim: Vec3) =
        if (duel && facing >= 0.7) || exposed <= 0.4 * (1.0 - 0.4 * level) then None
        else
            let period = 0.95 - 0.2 * level
            let step = floor ((now + phase) / period)
            let line = delta * (1.0 / max 0.01 distance)
            let up = Quat.up ship.Rotation
            let across = Vec3.normalize (Vec3.cross line (if abs (Vec3.dot up line) < 0.9 then up else Quat.right ship.Rotation))
            let over = Vec3.cross across line
            let angle = phase + step * 2.39996
            let lateral = across * cos angle + over * sin angle
            Some (Vec3.normalize (aim + lateral * (0.25 + 0.2 * level)))
