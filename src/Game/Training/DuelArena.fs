namespace SpaceEngine

open Fable.Core

/// Persistent arena sensors and navigation belong to a single training round.
module DuelArena =
    type State =
        { Belt: bool
          Hidden: bool[]
          LastSeen: Vec3[]
          ShelterUntil: float[]
          Threat: JS.Float32Array }

    let origin = Vec3(0.0, 8000.0, 0.0)
    // Links vom Anflug. Reine Kulisse außerhalb von Physik, Zielsensoren und KI.
    let hangarPosition = origin + Vec3(-64., -14., -163.)
    let hangarRotation = Quat.fromAxisAngle Vec3.unitY 1.04

    // Keep the opening lanes clear, with large flanking rocks within one turn.
    // A tilted belt beyond them gives the pilot a horizon even in free drift.
    let private seed (field: AsteroidField) (origin: Vec3) =
        let add x y z radius =
            let i = field.Count
            let phase = float i * 2.39996
            let axis = Vec3.normalize (Vec3(cos phase, 0.6, sin phase))
            let tint = 0.78 + 0.18 * cos (phase * 3.0)
            AsteroidField.add field (origin.X+x) (origin.Y+y) (origin.Z+z) 0.0 0.0 0.0 radius
                axis.X axis.Y axis.Z (0.035 + 0.02 * sin phase) phase
                (tint*0.94) tint (tint*1.08) (i % AsteroidField.Variants) |> ignore
        for x,y,z,r in
            [ -106., -18., -145., 42.; 119., 33., -205., 53.; -76., 66., -305., 38.
              182., -145., -352., 31.; -181., -40., -372., 65.; 202., 54., -456., 42.
              12., 135., -128., 31.; -24., -139., -246., 55.; 106., 13., 125., 40.
              -161., 65., 65., 36.; 13., 160., -645., 62.; -155., 82., -624., 27.
              265., -42., -90., 58.; -283., 63., -175., 48.; 188., 111., -301., 22. ] do
            add x y z r
        for i in 0 .. 47 do
            let phi = 2.39996 * float i
            let r = 485.0 + 8.0 * float ((i * 17) % 46)
            let x = cos phi * r
            add x (0.29*x + 108.0*sin (3.4*phi)) (r*sin phi - 240.0) (12.0 + 29.0 * (1.0 + sin (1.9*phi)))

    let create (world: World) belt =
        // Bei Startschub treffen die Staffeln etwa 570 m vor dem Spieler aufeinander.
        if belt then seed world.Asteroids (world.Player.Position + Vec3(0.0, 0.0, -330.0))
        { Belt = belt; Hidden = Array.zeroCreate world.Enemies.Length
          LastSeen = Array.create world.Enemies.Length world.Player.Position
          ShelterUntil = Array.create world.Enemies.Length -20.0
          Threat = JS.Constructors.Float32Array.Create 3 }

    let sense arena (world: World) (pilot: Ship) =
        if arena.Belt then
            for i = 0 to world.Enemies.Length-1 do
                let enemy = world.Enemies.[i]
                arena.Hidden.[i] <- enemy.Alive && not (Turret.clearShot world pilot.Position enemy.Position)

    let private route (ship: Ship) point =
        let offset = point - ship.Position
        let c = ship.Controls
        c.Fire <- false
        c.Boost <- false
        c.Brake <- Vec3.lengthSq offset < 22.0*22.0
        c.Throttle <- if c.Brake then 0.0 else 0.85
        AI.steerTowards ship (Vec3.normalize offset) 1.4

    // The wingman and manoeuvres added after AI.update also need a final clearance check.
    let private avoid arena (world: World) (ship: Ship) =
        let speed = Vec3.length ship.Velocity
        let heading = if speed > 5.0 then ship.Velocity / speed else Quat.forward ship.Rotation
        let p = ship.Position
        let t = arena.Threat
        let danger = AsteroidField.findThreat world.Asteroids p.X p.Y p.Z heading.X heading.Y heading.Z
                        (38.0 + speed * 1.55) (ship.Radius + 7.0) t
        if danger > 0.17 then
            let away = Vec3(float t.[0],float t.[1],float t.[2])
            let c = ship.Controls
            AI.steerTowards ship (Vec3.normalize (away + heading * 0.42)) 1.25
            c.Boost <- false
            c.Throttle <- min c.Throttle 0.56
            if danger > 0.5 then c.Fire <- false
            if danger > 0.7 && speed > 27.0 then c.Brake <- true

    let navigate arena (world: World) (wing: Wingman.State option) (brains: AiBrain[]) =
        if arena.Belt then
            for i = 0 to world.Enemies.Length-1 do
                let ship = world.Enemies.[i]
                if ship.Alive then
                    let target = AI.opponent world i
                    let blocked = not (Turret.clearShot world ship.Position target.Position)
                    if blocked then
                        ship.Controls.Fire <- false
                        PilotPersonality.cancel brains.[i].Personality
                    else arena.LastSeen.[i] <- target.Position + target.Velocity * 0.75
                    if not brains.[i].AvoidingShip && world.Counterattack.IsNone && brains.[i].Defense.IsNone &&
                       brains.[i].Maneuver <> AiManeuver.Regroup then
                        if ship.Shield < 0.2 * ship.MaxShield && world.Time > arena.ShelterUntil.[i] + 8.0 then
                            arena.ShelterUntil.[i] <- world.Time + 9.0
                        if world.Time < arena.ShelterUntil.[i] && ship.Shield < 0.45 * ship.MaxShield then
                            CombatCover.shelter world ship arena.LastSeen.[i] 270.0
                            |> Option.iter (fun point ->
                                PilotPersonality.cancel brains.[i].Personality
                                route ship point)
                        elif blocked then
                            // Search at the last observed intercept, not the hidden ship's live position.
                            let last = arena.LastSeen.[i]
                            if Vec3.distanceSq last ship.Position < 32.0*32.0 then
                                arena.LastSeen.[i] <- last + Quat.right ship.Rotation * 95.0
                            route ship arena.LastSeen.[i]
                    avoid arena world ship
            match wing with
            | Some mate when mate.Ship.Alive ->
                if mate.Target >= 0 && not (Turret.clearShot world mate.Ship.Position world.Enemies.[mate.Target].Position) then
                    mate.Ship.Controls.Fire <- false
                avoid arena world mate.Ship
            | _ -> ()
