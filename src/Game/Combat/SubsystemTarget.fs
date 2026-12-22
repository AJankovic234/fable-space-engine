namespace SpaceEngine

/// Gemeinsame Bedienung im freien Jägertraining und im regulären Flug.
/// Die Auswahl verändert nur Visier und Konvergenzentfernung der Bordkanonen.
module SubsystemTarget =
    open FlightSystems

    [<Literal>]
    let Range = 640.0

    type View =
        | Distant
        | Blocked
        | NoAngle
        | Exposed of SubsystemAim.Solution

    let private order =
        [| Part.Engine; Part.Port; Part.Starboard; Part.Sensors; Part.Generator; Part.Jets; Part.Reactor |]

    let private valid (world: World) slot =
        world.Player.Alive && world.Player.Systems.Enabled && world.DamageEnabled && world.LaserTrial.IsNone &&
        slot >= 0 && slot < world.Enemies.Length && world.Enemies.[slot].Alive &&
        world.Enemies.[slot].Systems.Enabled

    let cycle (world: World) slot =
        let sys = world.Player.Systems
        if valid world slot then
            let next =
                match sys.Focus with
                | Some (current, part) when current = slot -> 1 + Array.findIndex ((=) part) order
                | _ -> 0
            sys.Focus <- if next = order.Length then None else Some (slot, order.[next])
            true
        else
            sys.Focus <- None
            false

    let resolve (world: World) slot =
        let ship = world.Player
        match ship.Systems.Focus with
        | Some (current, part) when current = slot && valid world slot ->
            let enemy = world.Enemies.[slot]
            let limit = Range * FlightSystems.range ship.Systems
            let clear point = BeamCombat.clear world ship.Position point
            let view =
                if Vec3.distanceSq ship.Position enemy.Position > limit * limit then Distant
                elif not (clear enemy.Position) then Blocked
                else
                    match SubsystemAim.solve ship enemy part with
                    | None -> NoAngle
                    | Some aim when clear aim.Spot && clear aim.Impact -> Exposed aim
                    | Some _ -> Blocked
            Some (part, view)
        | _ -> None

    /// Keine seitliche Lenkung. Die Geschütze kreuzen sich weiterhin exakt
    /// auf der Nasenachse. Bei verlorener Lösung gilt das normale Flugprofil.
    let update (world: World) slot fallback =
        let ship = world.Player
        ship.Convergence <- fallback
        if ship.Systems.Focus.IsSome then
            match resolve world slot with
            | Some (_, Exposed aim) when aim.Depth > 10.0 -> ship.Convergence <- aim.Depth
            | None -> ship.Systems.Focus <- None
            | _ -> ()

    let hint = function
        | Part.Engine -> "ANS HECK"
        | Part.Port -> "LINKE FLANKE"
        | Part.Starboard -> "RECHTE FLANKE"
        | Part.Sensors -> "ZUM BUG"
        | Part.Generator -> "VON OBEN"
        | Part.Jets -> "HECKSEITE"
        | _ -> "VON UNTEN"
