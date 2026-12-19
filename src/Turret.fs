namespace SpaceEngine

type AutoTurret =
    { mutable Cooldown: float
      mutable Rotation: Quat
      mutable Target: int
      mutable LastBarrel: int
      mutable Flash: float }

[<RequireQualifiedAccess>]
module Turret =
    let Range = 280.0
    let Mount = Vec3(0.0, 0.85, 0.65)
    let mountFor (ship: Ship) =
        if ship.IsDaaFrigate then ShipHardpoints.daaTurret
        elif ship.IsRaupe then ShipHardpoints.raupeTurret
        else Mount
    let create () = { Cooldown = 0.0; Rotation = Quat.identity; Target = -1; LastBarrel = -1; Flash = 0.0 }
    let reset (turret: AutoTurret) =
        turret.Cooldown <- 0.0
        turret.Rotation <- Quat.identity
        turret.Target <- -1
        turret.LastBarrel <- -1
        turret.Flash <- 0.0

    let private clearShot (world: World) (origin: Vec3) (target: Vec3) =
        let field = world.Asteroids
        let mutable clear = true
        let mutable i = 0
        while clear && i < field.Count do
            let o = i * AsteroidField.Stride
            let d = field.Data
            clear <- Collision.segmentSphere origin.X origin.Y origin.Z target.X target.Y target.Z
                        (float d.[o]) (float d.[o+1]) (float d.[o+2]) (float d.[o+6] + 0.4) < 0.0
            i <- i + 1
        clear

    let private tick (turret: AutoTurret) dt =
        turret.Flash <- max 0.0 (turret.Flash - dt * 8.0)
        turret.Cooldown <- max 0.0 (turret.Cooldown - dt)
        turret.Target <- -1

    let private lead (player: Ship) (enemy: Ship) (origin: Vec3) =
        let relative = enemy.Position - origin
        let velocity = enemy.Velocity - player.Velocity
        let time = Ballistics.interceptTime relative.X relative.Y relative.Z velocity.X velocity.Y velocity.Z Combat.LaserSpeed
        enemy.Position + velocity * max 0.0 time

    let private track (world: World) (turret: AutoTurret) (origin: Vec3) (aim: Vec3) dt =
        let player = world.Player
        let desired = Vec3.normalize (aim - origin)
        let rotation = Quat.lookRotation desired (Quat.up player.Rotation)
        turret.Rotation <- Quat.slerp turret.Rotation rotation (min 1.0 (dt * 9.0))
        let forward = Quat.forward turret.Rotation
        if turret.Cooldown <= 0.0 && Vec3.dot forward desired > 0.998 && clearShot world origin aim then
            let barrel = if turret.LastBarrel = 0 then 1 else 0
            let gun = if barrel = 0 then ShipHardpoints.turretGunLeft else ShipHardpoints.turretGunRight
            let muzzle = origin + Quat.rotateVec3 turret.Rotation gun
            let v = forward * Combat.LaserSpeed + player.Velocity
            let q = turret.Rotation
            if LaserPool.spawn world.Lasers muzzle.X muzzle.Y muzzle.Z v.X v.Y v.Z q.X q.Y q.Z q.W 10.0 Team.Player then
                let boosted = PilotSkills.level world.Pilot 1 = 3
                if boosted then world.Lasers.Piercing.[world.Lasers.Count-1] <- 1uy
                turret.Cooldown <- if boosted then 0.36 / 1.4 else 0.36
                turret.LastBarrel <- barrel
                turret.Flash <- 1.0
                world.Events.Add(TurretFired muzzle)

    // Die Dachlafetten der Raupe stehen hintereinander. Bei flachem Schuss
    // muss die Bahn seitlich an den benachbarten Türmen vorbeiführen.
    let private roofArc (mount: Vec3) (dir: Vec3) =
        dir.Y >= -0.07 &&
        (dir.Y > 0.32 || abs dir.X > 0.35 ||
         (mount.Z < 0.0 && dir.Z < 0.0) || (mount.Z > 8.0 && dir.Z > 0.0))

    /// Ein eigener schwenkender Turm: echte Projektile, Vorhalt und Sichtprüfung.
    let update (world: World) (turret: AutoTurret) (owned: bool) (dt: float) =
        tick turret dt
        if owned && world.Player.Alive then
            let player = world.Player
            let origin = player.Position + Quat.rotateVec3 player.Rotation (mountFor player)
            let mutable nearest = Range * Range
            for i in 0 .. world.Enemies.Length - 1 do
                let enemy = world.Enemies.[i]
                if enemy.Alive then
                    let distance = Vec3.distanceSq origin enemy.Position
                    if distance < nearest && clearShot world origin enemy.Position &&
                       (not player.IsRaupe || roofArc ShipHardpoints.raupeTurret
                           (Quat.rotateVec3 (Quat.conjugate player.Rotation) (Vec3.normalize (lead player enemy origin - origin)))) then
                        nearest <- distance
                        turret.Target <- i
            if turret.Target >= 0 then
                let aim = lead player world.Enemies.[turret.Target] origin
                track world turret origin aim dt
            else
                turret.Rotation <- Quat.slerp turret.Rotation player.Rotation (min 1.0 (dt * 3.0))

    // Die Bugtürme decken den vorderen Halbkreis ab. Die höheren Gondeltürme
    // schwenken auch nach achtern. Flache Schüsse quer über das Deck bleiben gesperrt.
    let private inArc bow side (dir: Vec3) =
        dir.Y >= -0.07 && (not bow || dir.Z <= 0.0) &&
        (dir.Y > 0.35 || side * dir.X > (if bow then -0.90 else -0.65))

    let private scan (world: World) (turret: AutoTurret) index yawCenter side dt =
        let phase = world.Time * (0.46 + 0.04 * float index) + float index * 1.7
        let yaw = yawCenter + 0.42 * sin phase
        let direction = Vec3(side * sin yaw, 0.12 + 0.06 * cos phase, -cos yaw)
        let rest = world.Player.Rotation * Quat.lookRotation direction Vec3.up
        turret.Rotation <- Quat.slerp turret.Rotation rest (min 1.0 dt)

    /// Die DAA-Zwillingstürme verteilen sich auf sichtbare Ziele im eigenen Feuerbereich.
    let updateBattery (world: World) (heads: AutoTurret[]) (dt: float) =
        let player = world.Player
        if not (player.IsDaaFrigate || player.IsRaupe) || not player.Alive then
            for turret in heads do reset turret
        else
            let inverse = Quat.conjugate player.Rotation
            let mounts = if player.IsRaupe then ShipHardpoints.raupeTurrets else ShipHardpoints.daaTurrets
            for index in 0 .. min heads.Length mounts.Length - 1 do
                let turret = heads.[index]
                let previous = turret.Target
                tick turret dt
                let mount = mounts.[index]
                let origin = player.Position + Quat.rotateVec3 player.Rotation mount
                let bow = mount.Z < 0.0
                let side = if mount.X < 0.0 || (player.IsRaupe && index = 1) then -1.0 else 1.0
                let mutable best = infinity
                let mutable aim = Vec3.zero
                for i in 0 .. world.Enemies.Length - 1 do
                    let enemy = world.Enemies.[i]
                    if enemy.Alive then
                        let distance = Vec3.distanceSq origin enemy.Position
                        if distance < Range * Range then
                            // Freie Ziele zuerst. Kleine Abstandsänderungen sollen den Turm nicht umwerfen.
                            let mutable assigned = 0
                            for j in 0 .. index - 1 do
                                if heads.[j].Target = i then assigned <- assigned + 1
                            // Bug und Heck sichern zuerst die Längsachse, denn der
                            // mittlere Turm kann nur seitlich oder nach oben feuern.
                            let point = lead player enemy origin
                            let local = Quat.rotateVec3 inverse (Vec3.normalize (point - origin))
                            let flank = player.IsRaupe && index <> 1 && (abs local.X > 0.35 || local.Y > 0.32)
                            let penalty = 2.0 * float assigned + (if flank then 1.0 else 0.0)
                            let score = penalty * Range * Range + distance * (if previous = i then 0.85 else 1.0)
                            if score < best then
                                let clear = if player.IsRaupe then roofArc mount local else inArc bow side local
                                if clear && clearShot world origin enemy.Position then
                                    best <- score
                                    aim <- point
                                    turret.Target <- i
                if turret.Target >= 0 then track world turret origin aim dt
                else
                    let yaw = if bow then 0.57 elif player.IsRaupe && index = 1 then 1.57 else 2.48
                    scan world turret index yaw side dt

type HomingMissile =
    { mutable Alive: bool
      mutable Position: Vec3
      mutable PrevPosition: Vec3
      mutable Velocity: Vec3
      mutable Rotation: Quat
      mutable Target: int
      mutable Life: float }

type MissileRack =
    { mutable Ammo: int
      mutable Reserve: int
      mutable Capacity: int
      mutable ReloadInterval: float
      mutable Damage: float
      mutable Swarm: bool
      mutable ReloadTimer: float
      mutable FireCooldown: float
      Missiles: HomingMissile[] }

type MissileImpact = { HitEnemy: bool; Position: Vec3 }

[<RequireQualifiedAccess>]
module Missiles =
    [<Literal>]
    let MaxAmmo = 4
    [<Literal>]
    let ReserveCapacity = 6
    [<Literal>]
    let ReloadInterval = 16.0
    [<Literal>]
    let Cooldown = 0.45
    [<Literal>]
    let Range = 440.0
    [<Literal>]
    let Speed = 185.0
    [<Literal>]
    let TurnRate = 5.4
    [<Literal>]
    let DamageAmount = 38.0
    [<Literal>]
    let Lifetime = 4.5
    [<Literal>]
    let PoolSize = 8

    let create () : MissileRack =
        { Ammo = MaxAmmo
          Reserve = 0
          Capacity = MaxAmmo
          ReloadInterval = ReloadInterval
          Damage = DamageAmount
          Swarm = false
          ReloadTimer = 0.0
          FireCooldown = 0.0
          Missiles = Array.init PoolSize (fun _ ->
              { Alive = false; Position = Vec3.zero; PrevPosition = Vec3.zero
                Velocity = Vec3.zero; Rotation = Quat.identity; Target = -1; Life = 0.0 }) }

    let configure (rack: MissileRack) (hasMissilePod: bool) (hasMissileLoader: bool) =
        let cap = MaxAmmo + (if hasMissilePod then 2 else 0) + (if hasMissileLoader then 2 else 0)
        let baseReload = if hasMissilePod then 9.0 else ReloadInterval
        rack.Capacity <- cap
        rack.ReloadInterval <- if hasMissileLoader then baseReload * 0.65 else baseReload
        rack.Damage <- if hasMissilePod then 52.0 else DamageAmount
        rack.Ammo <- min cap rack.Ammo

    let applyResearch (rack: MissileRack) (cooling: bool) (swarm: bool) =
        if cooling then rack.ReloadInterval <- rack.ReloadInterval * 0.85
        rack.Swarm <- swarm

    let clear (rack: MissileRack) =
        for m in rack.Missiles do m.Alive <- false
        rack.FireCooldown <- 0.0

    let reload (rack: MissileRack) =
        clear rack
        rack.Ammo <- rack.Capacity
        rack.ReloadTimer <- 0.0

    let tryLaunch (world: World) (rack: MissileRack) (target: int) : Result<Vec3, string> =
        let player = world.Player
        if not player.Alive then Error ""
        elif rack.FireCooldown > 0.0 then Error ""
        elif rack.Ammo <= 0 && rack.Reserve <= 0 then Error "RAKETEN LADEN NACH"
        elif target < 0 || target >= world.Enemies.Length || not world.Enemies.[target].Alive then
            Error "KEIN ZIEL ERFASST · T/N ZUM ERFASSEN"
        elif Vec3.distance player.Position world.Enemies.[target].Position > Range then
            Error "ZIEL AUSSER REICHWEITE (MAX 440 m)"
        else
            let mutable slot = -1
            for i in 0 .. rack.Missiles.Length - 1 do
                if slot < 0 && not rack.Missiles.[i].Alive then slot <- i
            if slot < 0 then Error ""
            else
                let fwd = Quat.forward player.Rotation
                let up = Quat.up player.Rotation
                let side = Quat.right player.Rotation
                let origin =
                    if player.IsDaaFrigate then player.Position + fwd * 7.5 - up * 1.95
                    elif player.IsRaupe then player.Position + fwd * 10.2 - up * 2.45
                    else player.Position + fwd * 3.0 - up * 0.9
                let spawnOne s (pos: Vec3) (dir: Vec3) (tIdx: int) =
                    let m = rack.Missiles.[s]
                    m.Alive <- true
                    m.Position <- pos
                    m.PrevPosition <- pos
                    m.Rotation <- Quat.lookRotation dir up
                    m.Velocity <- dir * Speed + player.Velocity * 0.35
                    m.Target <- tIdx
                    m.Life <- Lifetime
                spawnOne slot origin fwd target
                if rack.Swarm then
                    let mutable extras = 0
                    let mutable cand = 0
                    let offsets = [| -1.0; 1.0 |]
                    for sign in offsets do
                        let mutable s2 = -1
                        for i in 0 .. rack.Missiles.Length - 1 do
                            if s2 < 0 && not rack.Missiles.[i].Alive then s2 <- i
                        if s2 >= 0 then
                            // Zweitziele in Reichweite suchen, sonst primaeres Ziel anfliegen.
                            let mutable subTarget = target
                            while cand < world.Enemies.Length && subTarget = target do
                                if cand <> target && world.Enemies.[cand].Alive &&
                                   Vec3.distance player.Position world.Enemies.[cand].Position <= Range then
                                    subTarget <- cand
                                cand <- cand + 1
                            let dir = Vec3.normalize (fwd + side * (sign * 0.22) + up * 0.08)
                            spawnOne s2 (origin + side * (sign * 1.4)) dir subTarget
                            extras <- extras + 1
                if rack.Ammo > 0 then rack.Ammo <- rack.Ammo - 1
                else rack.Reserve <- rack.Reserve - 1
                rack.FireCooldown <- Cooldown
                Ok origin

    let update (world: World) (rack: MissileRack) (dt: float) : ResizeArray<MissileImpact> =
        let impacts = ResizeArray<MissileImpact>()
        if dt <= 0.0 then impacts
        else
            rack.FireCooldown <- max 0.0 (rack.FireCooldown - dt)
            if rack.Ammo < rack.Capacity then
                rack.ReloadTimer <- rack.ReloadTimer + dt
                if rack.ReloadTimer >= rack.ReloadInterval then
                    rack.ReloadTimer <- rack.ReloadTimer - rack.ReloadInterval
                    rack.Ammo <- min rack.Capacity (rack.Ammo + 1)
            else
                rack.ReloadTimer <- 0.0

            let field = world.Asteroids
            let fdata = field.Data
            for m in rack.Missiles do
                if m.Alive then
                    m.PrevPosition <- m.Position
                    m.Life <- m.Life - dt
                    if m.Life <= 0.0 then
                        m.Alive <- false
                    else
                        if m.Target >= 0 && m.Target < world.Enemies.Length && world.Enemies.[m.Target].Alive then
                            let enemy = world.Enemies.[m.Target]
                            let aim = enemy.Position + enemy.Velocity * 0.15
                            let delta = aim - m.Position
                            let distSq = Vec3.lengthSq delta
                            if distSq > 1e-4 then
                                let desired = Quat.lookRotation (delta * (1.0 / sqrt distSq)) Vec3.up
                                m.Rotation <- Quat.slerp m.Rotation desired (min 1.0 (dt * TurnRate))
                        m.Velocity <- Quat.forward m.Rotation * Speed
                        m.Position <- Vec3.mulAdd m.PrevPosition m.Velocity dt

                        let mutable hit = false
                        let mutable ei = 0
                        while not hit && ei < world.Enemies.Length do
                            let enemy = world.Enemies.[ei]
                            if enemy.Alive then
                                let t =
                                    Collision.segmentSphere
                                        m.PrevPosition.X m.PrevPosition.Y m.PrevPosition.Z
                                        m.Position.X m.Position.Y m.Position.Z
                                        enemy.Position.X enemy.Position.Y enemy.Position.Z
                                        (enemy.Radius + 1.8)
                                if t >= 0.0 then
                                    let point = Vec3.lerp m.PrevPosition m.Position t
                                    Damage.ship world enemy rack.Damage
                                    m.Alive <- false
                                    hit <- true
                                    impacts.Add { HitEnemy = true; Position = point }
                            ei <- ei + 1

                        let mutable ai = 0
                        while not hit && ai < field.Count do
                            let o = ai * AsteroidField.Stride
                            let t =
                                Collision.segmentSphere
                                    m.PrevPosition.X m.PrevPosition.Y m.PrevPosition.Z
                                    m.Position.X m.Position.Y m.Position.Z
                                    (float fdata.[o]) (float fdata.[o + 1]) (float fdata.[o + 2])
                                    (float fdata.[o + 6] + 0.5)
                            if t >= 0.0 then
                                let point = Vec3.lerp m.PrevPosition m.Position t
                                m.Alive <- false
                                hit <- true
                                impacts.Add { HitEnemy = false; Position = point }
                            ai <- ai + 1
            impacts
