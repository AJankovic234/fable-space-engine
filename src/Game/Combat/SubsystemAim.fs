namespace SpaceEngine

/// Zielhilfe für die vorhandenen Trefferzonen. Die Kanonen bleiben auf der Schiffsachse.
module SubsystemAim =
    type Solution = { Spot: Vec3; Lead: Vec3; Impact: Vec3; Depth: float }

    let private surface (ship: Ship) (eye: Vec3) (part: FlightSystems.Part) =
        // Abstände der Laser-OBB vom Schiffsursprung, auf den sich location bezieht.
        let c, h = ship.ObbCenter, ship.ObbHalf
        let sx =
            match part with
            | FlightSystems.Part.Port -> -1.0
            | FlightSystems.Part.Starboard -> 1.0
            | _ -> if eye.X < c.X then -1.0 else 1.0
        let sy = if eye.Y < c.Y then -1.0 else 1.0
        let sz =
            match part with
            | FlightSystems.Part.Engine | FlightSystems.Part.Jets -> 1.0
            | _ -> -1.0
        let x, y, z = h.X + 0.15 + sx*c.X, h.Y + 0.15 + sy*c.Y, h.Z + 0.15 + sz*c.Z
        let dx, dy, dz = sx*eye.X - x, sy*eye.Y - y, sz*eye.Z - z

        // Nur von außen sichtbare Flächen der konvexen Box. Bei schräger Sicht
        // zählen sowohl Blickwinkel als auch die verfügbare Breite der Zone.
        let mutable best = 0.0
        let mutable spot = None
        let consider exposure width point =
            if exposure > 0.0 && exposure * width > best && FlightSystems.location point = part then
                best <- exposure * width
                spot <- Some point

        // Die Trennlinie |X| = 0,75 |Z| aus FlightSystems.location schneidet je
        // nach Rumpfform auch Stirn- oder Seitenflächen. Jeweils die Mitte nehmen.
        let slope = 0.75
        match part with
        | FlightSystems.Part.Generator | FlightSystems.Part.Reactor ->
            consider dy y (Vec3(0.0, sy*y, 0.0))
        | FlightSystems.Part.Sensors | FlightSystems.Part.Engine ->
            consider dz (min x (slope*z)) (Vec3(0.0, c.Y, sz*z))
            consider dx (z - x/slope) (Vec3(sx*x, c.Y, sz*(z + x/slope)*0.5))
            consider dy (z - y) (Vec3(0.0, sy*y, sz*(z + y)*0.5))
        | FlightSystems.Part.Port | FlightSystems.Part.Starboard | FlightSystems.Part.Jets ->
            let midZ width = sz * 0.5 * min z (width/slope)
            let midX = (x + y)*0.5
            consider dx (min z (x/slope)) (Vec3(sx*x, c.Y, midZ x))
            consider dz (x - slope*z) (Vec3(sx*(x + slope*z)*0.5, c.Y, sz*z))
            consider dy (x - y) (Vec3(sx*midX, sy*y, midZ midX))
        | _ -> ()
        spot

    /// Konstante Relativgeschwindigkeit, aktuelle Lage. Jeder Bolt erbt die
    /// Geschwindigkeit des Schützen und konvergiert auf der eigenen Blickachse.
    let solve (shooter: Ship) (target: Ship) (part: FlightSystems.Part) : Solution option =
        let eye = Quat.rotateVec3 (Quat.conjugate target.Rotation) (shooter.Position - target.Position)
        match surface target eye part with
        | None -> None
        | Some local ->
            let spot = target.Position + Quat.rotateVec3 target.Rotation local
            let d, v = spot - shooter.Position, target.Velocity - shooter.Velocity
            let t = CombatCore.leadTime (Ship.gunProfile shooter) shooter.BoltSpeedScale d.X d.Y d.Z v.X v.Y v.Z
            if t > 0.0 then
                let lead = Vec3.mulAdd spot v t
                Some { Spot = spot; Lead = lead; Impact = Vec3.mulAdd spot target.Velocity t
                       Depth = Vec3.distance shooter.Position lead }
            else None
