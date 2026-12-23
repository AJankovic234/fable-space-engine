namespace SpaceEngine

/// Nahabwehr der Großschiffe, unabhängig vom Feuerbefehl der Hauptbatterien.
[<RequireQualifiedAccess>]
module PrologueTurrets =
    type private Mount =
        { Barrels: Vec3[]
          Side: float
          MinElevation: float }

    // Rohrenden in Modellkoordinaten wie in FtaMeshes.turret und AetherFleetMeshes.turret.
    // Das zweite Geschütz der Merian muss über die Kuppel hinwegschießen.
    let private fta x y z size pitch =
        let k = size * ShipHardpoints.fleetTurretScale
        let tip dx = Vec3(x + dx*k, y + (2.0 + 7.4*sin pitch)*k, z - (2.0 + 7.4*cos pitch)*k)
        { Barrels = [| tip -1.0; tip 1.0 |]
          Side = sign x |> float
          MinElevation = if pitch > 0.0 then 0.30 else -0.07 }

    let private aether x y z size triple =
        let k = size * ShipHardpoints.fleetTurretScale
        let tip dx = Vec3(x + dx*k, y + 1.94*k, z - 11.5*k)
        { Barrels = if triple then [| tip -1.76; tip 0.0; tip 1.76 |] else [| tip -1.18; tip 1.18 |]
          Side = sign x |> float
          MinElevation = -0.07 }

    let private allied =
        [| [| fta 0.0 19.0 -80.0 1.74 0.0; fta 0.0 26.0 26.0 1.53 (System.Math.PI / 10.0) |]
           [| fta 0.0 19.4 -38.0 2.65 0.0 |]
           [| for x in [-10.0; 10.0] -> fta x 9.0 -46.0 1.18 0.0 |] |]

    let private serval = [| aether 0.0 2.4 9.0 0.56 false |]
    let private gepard = [| aether 0.0 3.3 -17.0 0.77 false |]
    let private panther =
        [| yield aether 0.0 9.55 -63.0 2.55 true
           for x in [-49.0; 49.0] do yield aether x 13.45 57.0 1.95 false |]
    let private smilodon =
        [| for side in [-1.0; 1.0] do
               yield aether (43.0*side) 17.4 -99.0 2.65 true
               yield aether (55.0*side) 26.55 -48.0 2.95 true
               yield aether (89.0*side) 20.4 54.0 2.45 false
               yield aether (90.0*side) 20.4 115.0 2.75 false |]

    let private speed = 500.0
    let private life = 2.2

    let update (s: PrologueState) previousTime duelHolds fireBolt addBlast clearLine disabled =
        let shoot team source (ship: Vec3) rotation (mounts: Mount[]) burst shot =
            let mutable nearest = infinity
            let mutable muzzle = Vec3.zero
            let mutable aim = Vec3.zero
            let mutable onWraith = false
            let consider target (point: Vec3) (velocity: Vec3) range player =
                let distance = Vec3.distanceSq ship point
                if distance < nearest && distance < range * range then
                    // Eine Salve pro Rumpf. Bei totem Winkel übernimmt der nächste Turm.
                    let mutable n = 0
                    while n < mounts.Length && distance < nearest do
                        let mount = mounts.[(burst + n) % mounts.Length]
                        let tip = mount.Barrels.[shot % mount.Barrels.Length]
                        let origin = ship + Quat.rotateVec3 rotation tip
                        let d = point - origin
                        let t = Ballistics.interceptTime d.X d.Y d.Z velocity.X velocity.Y velocity.Z speed
                        if t > 0.0 && t < life - 0.1 then
                            let mark = point + velocity * t
                            let dir = Quat.rotateVec3 (Quat.conjugate rotation) (Vec3.normalize (mark - origin))
                            // Kein flacher Schuss nach achtern oder quer durch die Aufbauten.
                            if dir.Y >= mount.MinElevation
                               && (dir.Y > 0.45 || (dir.Z < 0.08 && dir.X * mount.Side >= -0.08))
                               && clearLine s origin mark source target then
                                nearest <- distance
                                muzzle <- origin
                                aim <- mark - origin
                                onWraith <- player
                        n <- n + 1

            if team = 1 then
                for i in 0 .. s.Enemies.Count - 1 do
                    let e = s.Enemies.[i]
                    if e.Alive && not e.IsCapital && e.Kind <> AetherKind.KindGepard
                       && e.Role <> AetherRole.Ace && e.Role <> AetherRole.Pursuer && e.Role <> AetherRole.Stalker then
                        consider i e.Position e.Velocity (if e.Role = AetherRole.Bomber then 550.0 else 850.0) false
            else
                for i in 0 .. s.WingPairs.Length - 1 do
                    let fighter = s.Allies.[6 + i]
                    if fighter.Alive then consider -1 fighter.Position s.WingPairs.[i].Velocity 900.0 false
                if s.Wraith.Alive && not duelHolds && s.BattleTime >= s.VeilUntil then
                    consider -1 s.Wraith.Position s.Wraith.Velocity 560.0 true

            if nearest < infinity then
                let before = s.Bolts.Count
                fireBolt s team muzzle aim speed (if team = 1 then 3.0 else 1.5) life
                if before < s.Bolts.Count then
                    if onWraith then
                        s.Enemies.[source].WraithVolleyUntil <- max s.Enemies.[source].WraithVolleyUntil (s.BattleTime + Vec3.length aim / speed)
                    addBlast s muzzle 0.12 11.0 (if team = 1 then 4 else 3)
                    if shot = 0 then s.AudioCues.Add(if team = 1 then AllyLaser muzzle else EnemyLaser muzzle)

        // Staffelung nach Schiffsplatz. Nur beim Überschreiten eines Schusstakts
        // Ziele und Deckung prüfen, ohne je Frame alle Sichtlinien abzutasten.
        let volley team source position rotation mounts offset =
            let burst = int (floor ((s.BattleTime - offset) / 2.4))
            let start = offset + float burst * 2.4
            if burst >= 0 && previousTime < start + 0.28 then
                for shot in 0 .. 2 do
                    let at = start + float shot * 0.14
                    if previousTime < at && at <= s.BattleTime then
                        shoot team source position rotation mounts burst shot

        for i in 0 .. allied.Length - 1 do
            let a = s.Allies.[i]
            if a.Alive && a.Hull > 0.2 * a.MaxHull && a.FireCooldown < infinity then
                volley 1 (-2 - i) a.Position a.Rotation allied.[i] (0.50 + float i * 0.67)
        for i in 0 .. s.Enemies.Count - 1 do
            let e = s.Enemies.[i]
            if e.Alive && e.Kind >= AetherKind.KindServal && not (disabled e CapitalPart.Guns) then
                let guns =
                    match e.Kind with
                    | AetherKind.KindServal -> serval
                    | AetherKind.KindGepard -> gepard
                    | AetherKind.KindPanther -> panther
                    | _ -> smilodon
                volley 2 i e.Position e.Rotation guns (0.20 + float (i % 11) * 0.21)
