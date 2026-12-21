namespace SpaceEngine

/// Kurzzeitgedächtnis eines Piloten. Keine Änderungen an Waffen oder Flugdaten.
module CombatMorale =
    type State =
        { mutable Nearby: int
          mutable Loss: float
          mutable Confidence: float
          mutable Bold: bool
          mutable Shaken: bool
          mutable Broken: bool
          mutable Reacted: bool
          mutable Rally: int }

    let create () =
        { Nearby = 0; Loss = 0.0; Confidence = 0.65; Bold = false
          Shaken = false; Broken = false; Reacted = false; Rally = -1 }

    let reset s =
        s.Nearby <- 0
        s.Loss <- 0.0
        s.Confidence <- 0.65
        s.Bold <- false
        s.Shaken <- false
        s.Broken <- false
        s.Reacted <- false
        s.Rally <- -1

    let piloted role = role <> EnemyRole.Drone && role <> EnemyRole.Commander

    /// Die eigene Rotte meldet ihre Position. Verstärkung auf der Gegenseite
    /// zählt nur, wenn die eigenen Sensoren sie tatsächlich erfassen.
    let assess s (world: World) (ship: Ship) skill nearby losses support dt =
        s.Nearby <- nearby
        s.Loss <- min 2.0 (max 0.0 (s.Loss - dt * 0.15) + float losses)
        let visible target = TeamTactics.visible world ship target
        let opponents =
            (if support > 0 || world.Wingman.IsSome then
                 (if visible world.Player then 1 else 0) +
                 (if world.Wingman |> Option.exists visible then 1 else 0)
             else 0)
        let advantage = if opponents = 0 then 0 else min 2 (1 + support - opponents)
        let damage = 1.0 - ship.Hull / max 1.0 ship.MaxHull
        let exposed = if ship.MaxShield > 0.0 && ship.Shield <= 0.0 then 0.09 else 0.0
        let mutable faults = 0
        for remaining in ship.Systems.Faults do
            if remaining > 0.0 then faults <- faults + 1
        let goal =
            0.62 + 0.14 * skill + 0.16 * float advantage
            - damage * 0.42 - exposed - 0.04 * float (min 3 faults)
            - s.Loss * (0.44 - 0.20 * skill)
        // Die Erholung dauert länger als der Schreck. Getrennte Schwellen
        // lassen eine Formation auch in der Nähe der Grenze stabil bleiben.
        let time = if goal < s.Confidence then 0.5 else 1.6
        s.Confidence <- s.Confidence + (max 0.0 (min 1.0 goal) - s.Confidence) * min 1.0 (dt / time)
        s.Bold <- advantage > 0 && s.Confidence >= (if s.Bold then 0.74 else 0.79)
        s.Shaken <- s.Confidence <= (if s.Shaken then 0.53 else 0.43)
        s.Broken <- s.Loss > 0.0 && s.Confidence <= (if s.Broken then 0.26 else 0.17)
        if not s.Shaken then s.Reacted <- false
