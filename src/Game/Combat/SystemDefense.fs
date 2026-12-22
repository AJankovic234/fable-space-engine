namespace SpaceEngine

/// Ein einzelner Ausfall löst höchstens ein Manöver aus. Die Schussrichtung
/// bleibt im Raum stehen, auch wenn der Schütze später hinter Deckung abdreht.
module SystemDefense =
    open FlightSystems

    type Plan =
        { Hit: Breach
          Normal: Vec3
          Threat: Vec3 option }

    let private normal (hit: Breach) =
        match hit.Part with
        | Part.Engine -> Vec3.unitZ
        | Part.Sensors -> Vec3.forward
        | Part.Port -> Vec3(-1.0, 0.0, 0.0)
        | Part.Starboard -> Vec3.unitX
        | Part.Generator -> Vec3.unitY
        | Part.Jets ->
            let right = hit.Local.X > 0.0
            Vec3.normalize (Vec3((if right then 1.0 else -1.0), 0.0, 1.0))
        | _ -> Vec3(0.0, -1.0, 0.0)

    // Nur sichtbare Kontakte in der Einfallsrichtung für die Deckungssuche
    // verwenden. Der Schütze kann auch der Flügelmann sein.
    let beginMove (world: World) (ship: Ship) (hit: Breach) =
        let mutable best = 0.65
        let mutable origin = None
        let observe (other: Ship) =
            let bearing = Vec3.normalize (other.Position - ship.Position)
            let alignment = Vec3.dot bearing hit.Bearing
            if alignment > best && TeamTactics.visible world ship other then
                origin <- Some other.Position
                best <- alignment
        if hit.Part = Part.Engine then
            observe world.Player
            world.Wingman |> Option.iter observe
        { Hit = hit; Normal = normal hit; Threat = origin }

    let shelter (world: World) (ship: Ship) plan remaining =
        match plan.Threat with
        | Some origin ->
            let reach = ship.CruiseSpeed * thrust ship.Systems * remaining
            CombatCover.shelter world ship origin (max 12.0 reach)
        | None -> None

    /// Kürzeste Drehung der getroffenen Seite aus der Schusslinie. Bei einem
    /// senkrechten Treffer gibt es keine bevorzugte Seite für die erste Rolle.
    let turnAxis (ship: Ship) plan =
        let source = Quat.rotateVec3 (Quat.conjugate ship.Rotation) plan.Hit.Bearing
        if Vec3.dot plan.Normal source <= -0.18 then Vec3.zero
        else
            let axis = Vec3.cross source plan.Normal
            if Vec3.lengthSq axis > 1e-6 then Vec3.normalize axis
            elif abs plan.Normal.Z > 0.8 then Vec3.unitX
            else Vec3.unitZ
