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
    /// Schaden je Bolzen und Takt. Die Flottentürme von Sturmfalke und Sozialraupe sind das große
    /// Modell, der Auto-Turret kleiner Rümpfe schießt halb so stark und halb so schnell.
    /// Von Waffenausbau und Kühlung übernehmen Flottentürme die Hälfte. Sie geben die meisten Schüsse
    /// ab, mit vollen Prozenten wäre der Laser dort jeder Schutzstufe überlegen.
    let private fleetGun (ship: Ship) = ship.IsDaaFrigate || ship.IsRaupe
    let private boltDamage fleet power = 5.0 * (if fleet then 1.0 + power else power)
    let damage (ship: Ship) = boltDamage (fleetGun ship) ship.WeaponPower
    /// Für die Werft: Turmschaden auf einem Rumpf des Katalogs.
    let damageFor hull power = boltDamage ((ShipCatalog.turretMounts hull).Length > 0) power
    let interval (ship: Ship) = if fleetGun ship then 0.18 * (1.0 + ship.Cooling) else 0.72 * ship.Cooling
    let Mount = Vec3(0.0, 0.85, 0.65)
    let headScale (ship: Ship) =
        if ship.IsDaaFrigate || ship.IsRaupe then ShipHardpoints.fleetTurretScale
        else ShipHardpoints.lightGunScale
    let mountFor (ship: Ship) =
        if ship.IsDaaFrigate then ShipHardpoints.daaTurret
        elif ship.IsRaupe then ShipHardpoints.raupeTurret
        elif ship.IsKhar then ShipHardpoints.kharTurret
        elif ship.IsZhir then ShipHardpoints.zhirTurret
        elif ship.Mhor.IsSome then ShipHardpoints.mhorTurret
        elif ship.Skir.IsSome then ShipHardpoints.skirTurret
        elif ship.Nesh.IsSome then ShipHardpoints.neshTurret
        elif ship.Vrak.IsSome then ShipHardpoints.vrakTurret
        else Mount
    let create () = { Cooldown = 0.0; Rotation = Quat.identity; Target = -1; LastBarrel = -1; Flash = 0.0 }
    let reset (turret: AutoTurret) =
        turret.Cooldown <- 0.0
        turret.Rotation <- Quat.identity
        turret.Target <- -1
        turret.LastBarrel <- -1
        turret.Flash <- 0.0

    let internal clearShot (world: World) (origin: Vec3) (target: Vec3) =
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
            let muzzle = origin + Quat.rotateVec3 turret.Rotation (gun * headScale player)
            let v = forward * Combat.LaserSpeed + player.Velocity
            let q = turret.Rotation
            if LaserPool.spawn world.Lasers muzzle.X muzzle.Y muzzle.Z v.X v.Y v.Z q.X q.Y q.Z q.W (damage player) Team.Player then
                world.Lasers.ShotEffect.[world.Lasers.Count - 1] <- byte ShipBreakup.Cause.Turret
                let boosted = PilotSkills.level world.Pilot 1 = 3
                if boosted then world.Lasers.Piercing.[world.Lasers.Count-1] <- 1uy
                turret.Cooldown <- if boosted then interval player / 1.4 else interval player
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
      mutable LaunchId: int
      mutable DefenseHits: int
      mutable Decoy: Vec3 option
      mutable DecoyVelocity: Vec3
      /// Flugalter, bei dem die Fackel ausbrennt.
      mutable DecoyUntil: float
      mutable Profile: MissileProfile
      mutable Age: float
      mutable CruiseSpeed: float
      mutable Position: Vec3
      mutable PrevPosition: Vec3
      mutable Velocity: Vec3
      mutable Rotation: Quat
      mutable PrevRotation: Quat
      mutable Target: int
      mutable Life: float }

type MissileRack =
    { mutable Ammo: int
      mutable Profile: MissileProfile
      mutable Mounts: Vec3[]
      mutable NextMount: int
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
    let Cooldown = MissileProfiles.interceptor.Cooldown
    let Range = MissileProfiles.interceptor.Range
    let Speed = MissileProfiles.interceptor.Speed
    let TurnRate = MissileProfiles.interceptor.TurnRate
    let DamageAmount = MissileProfiles.interceptor.Damage
    let Lifetime = MissileProfiles.interceptor.Lifetime
    [<Literal>]
    let PoolSize = 8

    /// Sekunden, die eine Fackel den Suchkopf bindet.
    [<Literal>]
    let DecoyBurn = 0.8

    /// Halber Öffnungswinkel des Suchkopfs nach dem Start, cos 30°.
    [<Literal>]
    let SeekerCos = 0.866

    /// Die Fackel löst sich langsam und behält fast die ganze Schiffsgeschwindigkeit.
    /// Erst ein Ausweichmanöver nach dem Wurf trennt Schiff und Fackel im Suchkopf.
    [<Literal>]
    let FlareEject = 20.0
    [<Literal>]
    let FlareInherit = 0.9

    /// Ort und Geschwindigkeit einer Fackel, seitlich (-1 links, 1 rechts), schräg nach oben und achtern.
    let flare (ship: Ship) side =
        let eject = Quat.rotateVec3 ship.Rotation (Vec3(side * 0.8, 0.5, 0.35))
        Vec3.mulAdd ship.Position eject ship.Radius, ship.Velocity * FlareInherit + Vec3.normalize eject * FlareEject

    let internal createBody () : HomingMissile =
        { Alive = false; LaunchId = 0; DefenseHits = 0; Profile = MissileProfiles.interceptor; Age = 0.0; CruiseSpeed = Speed
          Decoy = None; DecoyVelocity = Vec3.zero; DecoyUntil = 0.0
          Position = Vec3.zero; PrevPosition = Vec3.zero; Velocity = Vec3.zero
          Rotation = Quat.identity; PrevRotation = Quat.identity; Target = -1; Life = 0.0 }

    let internal release (m: HomingMissile) (profile: MissileProfile) (source: Ship) pos dir target =
        // Auch im Boost muss der Flugkörper den Werfer nach vorn verlassen.
        let forwardSpeed = Vec3.dot source.Velocity dir
        let eject = max profile.LaunchSpeed (forwardSpeed * (1.0 - profile.Inherit) + 25.0)
        let carrierSpeed =
            if source.Controls.Boost then max forwardSpeed (source.CruiseSpeed + source.BoostSpeed)
            else forwardSpeed
        m.Profile <- profile
        m.LaunchId <- m.LaunchId + 1
        m.DefenseHits <- 0
        m.Decoy <- None
        m.DecoyUntil <- 0.0
        m.CruiseSpeed <- max profile.Speed (carrierSpeed + 35.0)
        m.Age <- 0.0
        m.Life <- profile.Lifetime
        m.Position <- pos
        m.PrevPosition <- pos
        m.Rotation <- Quat.lookRotation dir (Quat.up source.Rotation)
        m.PrevRotation <- m.Rotation
        m.Velocity <- dir * eject + source.Velocity * profile.Inherit
        m.Target <- target
        m.Alive <- true

    /// Der Suchkopf folgt der Fackel, bis sie ausbrennt.
    let seduce (m: HomingMissile) (pos: Vec3) (velocity: Vec3) =
        m.Decoy <- Some pos
        m.DecoyVelocity <- velocity
        m.DecoyUntil <- m.Age + DecoyBurn

    /// Das Ziel liegt vor der Nase, in Reichweite des restlichen Treibstoffs und in freier Sicht.
    let sees (world: World) (m: HomingMissile) (target: Ship) =
        let offset = target.Position - m.Position
        let distance = Vec3.length offset
        target.Alive && distance <= m.Life * m.CruiseSpeed &&
        Vec3.dot offset (Quat.forward m.Rotation) >= SeekerCos * distance &&
        Turret.clearShot world m.Position target.Position

    /// Nach dem Ausbrennen schaltet der Kopf das alte Ziel wieder auf, wenn er es sieht.
    /// Sonst zerstört sich der Flugkörper. 0 nichts geschehen, 1 wieder erfasst, 2 verloren.
    let expire (world: World) (m: HomingMissile) (target: Ship option) =
        match m.Decoy with
        | Some _ when m.Alive && m.Age >= m.DecoyUntil - 1e-9 ->
            m.Decoy <- None
            match target with
            | Some ship when sees world m ship -> 1
            | _ ->
                m.Alive <- false
                2
        | _ -> 0

    let create () : MissileRack =
        { Ammo = MaxAmmo
          Profile = MissileProfiles.interceptor
          Mounts = [||]
          NextMount = 0
          Reserve = 0
          Capacity = MaxAmmo
          ReloadInterval = ReloadInterval
          Damage = DamageAmount
          Swarm = false
          ReloadTimer = 0.0
          FireCooldown = 0.0
          Missiles = Array.init PoolSize (fun _ -> createBody ()) }

    let setProfile (rack: MissileRack) (profile: MissileProfile) =
        rack.Profile <- profile
        rack.Damage <- profile.Damage

    let configure (rack: MissileRack) (hasMissilePod: bool) (hasMissileLoader: bool) =
        let cap = MaxAmmo + (if hasMissilePod then 2 else 0) + (if hasMissileLoader then 2 else 0)
        let baseReload = if hasMissilePod then 9.0 else ReloadInterval
        rack.Capacity <- cap
        rack.ReloadInterval <- if hasMissileLoader then baseReload * 0.65 else baseReload
        setProfile rack (if hasMissilePod then MissileProfiles.enhanced else MissileProfiles.interceptor)
        rack.Ammo <- min cap rack.Ammo

    /// Der Khar-Vulkath verschießt Sporentorpedos statt Abfangraketen. Nach `configure` aufrufen:
    /// Das Leitwerk Mk II hebt ihren Schaden im selben Verhältnis wie den der Abfangrakete.
    let loadSpores (rack: MissileRack) =
        let gain = rack.Damage / DamageAmount
        setProfile rack { MissileProfiles.spore with Damage = MissileProfiles.spore.Damage * gain }

    let applyResearch (rack: MissileRack) (cooling: bool) (swarm: bool) =
        if cooling then rack.ReloadInterval <- rack.ReloadInterval * 0.85
        rack.Swarm <- swarm

    let clear (rack: MissileRack) =
        for m in rack.Missiles do m.Alive <- false
        rack.FireCooldown <- 0.0
        rack.NextMount <- 0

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
        elif Vec3.distance player.Position world.Enemies.[target].Position > rack.Profile.Range * FlightSystems.range player.Systems then
            Error (sprintf "ZIEL AUSSER REICHWEITE (MAX %.0f m)" (rack.Profile.Range * FlightSystems.range player.Systems))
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
                    if rack.Mounts.Length > 0 then
                        let index = rack.NextMount % rack.Mounts.Length
                        rack.NextMount <- (index + 1) % rack.Mounts.Length
                        player.Position + Quat.rotateVec3 player.Rotation rack.Mounts.[index]
                    elif player.IsDaaFrigate then player.Position + fwd * 7.5 - up * 1.95
                    elif player.IsRaupe then player.Position + fwd * 10.2 - up * 2.45
                    elif player.IsKhar then player.Position + fwd * 1.2 - up * 1.1
                    elif player.Mhor.IsSome then player.Position + fwd * 2.0 - up * 2.4
                    else player.Position + fwd * 3.0 - up * 0.9
                let spawnOne s pos dir tIdx =
                    release rack.Missiles.[s] rack.Profile player pos dir tIdx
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
                                   Vec3.distance player.Position world.Enemies.[cand].Position <= rack.Profile.Range then
                                    subTarget <- cand
                                cand <- cand + 1
                            let dir = Vec3.normalize (fwd + side * (sign * 0.22) + up * 0.08)
                            spawnOne s2 (origin + side * (sign * 1.4)) dir subTarget
                            extras <- extras + 1
                if rack.Ammo > 0 then rack.Ammo <- rack.Ammo - 1
                else rack.Reserve <- rack.Reserve - 1
                rack.FireCooldown <- rack.Profile.Cooldown
                Ok origin

    // Die Bahn dreht um die kürzeste Achse zur Abfangrichtung. Keine Neuausrichtung
    // an der Welthochachse: Die Rollage bleibt auch beim Flug über den Pol stetig.
    let private steer (m: HomingMissile) (target: Vec3) (velocity: Vec3) dt =
        let d = target - m.Position
        let lead = Ballistics.interceptTime d.X d.Y d.Z velocity.X velocity.Y velocity.Z m.CruiseSpeed
        let aim = Vec3.mulAdd d velocity (max 0.0 (min (min m.Life 1.6) lead))
        let nose = Quat.forward m.Rotation
        let axis = Vec3.cross nose aim
        let sine = Vec3.length axis
        let angle = atan2 sine (Vec3.dot nose aim)
        if angle > 1e-8 then
            let normal = if sine > 1e-8 then axis / sine else Quat.up m.Rotation
            let turn = min (m.Profile.TurnRate * dt) (angle * (1.0 - exp (-12.0 * dt)))
            m.Rotation <- Quat.normalize (Quat.fromAxisAngle normal turn * m.Rotation)

    // Bis zur Zündung gilt die Ausstoßgeschwindigkeit. Beim Hochlaufen des Motors
    // klingt die vom Träger geerbte Drift stetig bis zur Marschgeschwindigkeit ab.
    let private fly (m: HomingMissile) target (velocity: Vec3) elapsed remaining =
        let p = m.Profile
        let dt = min (1.0 / 120.0) (min m.Life remaining)
        let delay = p.LaunchDelay - m.Age
        if delay > 1e-9 then
            let h = min dt delay
            m.Position <- Vec3.mulAdd m.Position m.Velocity h
            h
        else
            let speed = min m.CruiseSpeed (p.LaunchSpeed + max 0.0 (-delay) * p.Acceleration)
            let gap = m.CruiseSpeed - speed
            let h = if gap > 1e-8 && p.Acceleration > 0.0 then min dt (gap / p.Acceleration) else dt
            let next = min m.CruiseSpeed (speed + h * p.Acceleration)
            let drift = m.Velocity - Quat.forward m.Rotation * speed
            let keep = if gap > 1e-8 then (m.CruiseSpeed - next) / gap else 0.0
            match target with
            | Some start -> steer m (Vec3.mulAdd start velocity elapsed) velocity h
            | None -> ()
            let v = Quat.forward m.Rotation * next + drift * keep
            m.Position <- Vec3.mulAdd m.Position (m.Velocity + v) (0.5 * h)
            m.Velocity <- v
            h

    // Ein großer Zeitschritt folgt derselben Kurve. Jede Teilstrecke wird auf
    // den frühesten Treffer geprüft, auch im letzten Bruchteil der Lebensdauer.
    let internal advance (m: HomingMissile) dt target velocity sweep =
        m.PrevPosition <- m.Position
        m.PrevRotation <- m.Rotation
        let mutable elapsed = 0.0
        let mutable hit = false
        while m.Alive && elapsed < dt do
            let start = m.Position
            let rotation = m.Rotation
            let h = fly m target velocity elapsed (dt - elapsed)
            let t = sweep start m.Position (elapsed / dt) ((elapsed + h) / dt)
            hit <- t >= 0.0
            if hit then
                m.Position <- Vec3.lerp start m.Position t
                m.Rotation <- Quat.slerp rotation m.Rotation t
            let used = if hit then t * h else h
            elapsed <- elapsed + used
            m.Age <- m.Age + used
            m.Life <- m.Life - used
            m.Alive <- not hit && m.Life > 1e-10
        hit

    // Relativ zum bewegten Ziel prüfen, damit sich schnell kreuzende Bahnen treffen.
    let internal sweepSphere (previous: Vec3) (current: Vec3) radius (a: Vec3) (b: Vec3) t0 t1 =
        let first = a - Vec3.lerp previous current t0
        let last = b - Vec3.lerp previous current t1
        Collision.segmentSphere first.X first.Y first.Z last.X last.Y last.Z 0.0 0.0 0.0 radius

    // Both seekers must resolve the first contact on each integration substep.
    let internal firstRock (field: AsteroidField) (a: Vec3) (b: Vec3) =
        let data = field.Data
        let mutable nearest = 2.0
        for i in 0 .. field.Count - 1 do
            let o = i * AsteroidField.Stride
            let t =
                Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z
                    (float data.[o]) (float data.[o + 1]) (float data.[o + 2])
                    (float data.[o + 6] + 0.5)
            if t >= 0.0 && t < nearest then nearest <- t
        nearest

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
            for m in rack.Missiles do
                let aimed =
                    if m.Target >= 0 && m.Target < world.Enemies.Length && world.Enemies.[m.Target].Alive then
                        Some world.Enemies.[m.Target]
                    else None
                if expire world m aimed = 2 then impacts.Add { HitEnemy = false; Position = m.Position }
                if m.Alive then
                    let mutable struck = -1
                    let sweep (a: Vec3) (b: Vec3) t0 t1 =
                        let mutable nearest = 2.0
                        for i in 0 .. world.Enemies.Length - 1 do
                            let e = world.Enemies.[i]
                            if e.Alive then
                                let t = sweepSphere e.PrevPosition e.Position (e.Radius + m.Profile.FuseRadius) a b t0 t1
                                if t >= 0.0 && t < nearest then
                                    nearest <- t
                                    struck <- i
                        // Der Suchkopf folgt der Fackel, der Rumpf bleibt ein reales Hindernis.
                        match m.Decoy with
                        | Some pos ->
                            let t = sweepSphere pos (Vec3.mulAdd pos m.DecoyVelocity dt) 3.0 a b t0 t1
                            if t >= 0.0 && t < nearest then
                                nearest <- t
                                struck <- -1
                        | None -> ()
                        let rock = firstRock field a b
                        if rock < nearest then
                            nearest <- rock
                            struck <- -1
                        if nearest <= 1.0 then nearest else -1.0
                    let start, velocity =
                        match m.Decoy, aimed with
                        | Some pos, _ -> Some pos, m.DecoyVelocity
                        | _, Some e -> Some e.PrevPosition, e.Velocity
                        | _ -> None, Vec3.zero
                    let hit = advance m dt start velocity sweep
                    if m.Alive then m.Decoy <- m.Decoy |> Option.map (fun pos -> Vec3.mulAdd pos velocity dt)
                    if hit then
                        if struck >= 0 then
                            let enemy = world.Enemies.[struck]
                            let shielded = enemy.Shield > 0.0
                            Damage.hitShipAt world enemy m.Profile.Damage false m.Profile.Effect m.Velocity (m.Position - enemy.Position)
                            if shielded && enemy.Shield <= 0.0 && enemy.Alive && world.Wingman.IsSome then
                                world.Events.Add(EnemyShieldLost(struck, Team.Player))
                        impacts.Add { HitEnemy = struck >= 0; Position = m.Position }
            impacts

/// Eine feindliche Lenkrakete im Jägertraining. Nach dem Auswurf verfolgt
/// der Suchkopf nur noch den frei fliegenden Täuschkörper.
[<RequireQualifiedAccess>]
module Inbound =
    type State =
        { Body: HomingMissile
          mutable Profile: MissileProfile
          mutable Victim: Team
          mutable Diverted: bool
          mutable Decoy: Vec3
          mutable DecoyVelocity: Vec3 }

    let create () : State =
        { Body = Missiles.createBody (); Profile = MissileProfiles.scout; Victim = Team.Player; Diverted = false
          Decoy = Vec3.zero; DecoyVelocity = Vec3.zero }

    let launch (s: State) (source: Ship) (victim: Ship) =
        let direction = Quat.forward source.Rotation
        let origin = Vec3.mulAdd source.Position direction (source.Radius + 0.5)
        Missiles.release s.Body s.Profile source origin direction -1
        s.Victim <- victim.Team
        s.Diverted <- false
        s.Decoy <- Vec3.zero
        s.DecoyVelocity <- Vec3.zero

    let divert (s: State) (victim: Ship) =
        if s.Body.Alive && not s.Diverted && victim.Alive && victim.Team = s.Victim then
            let side = if Vec3.dot (s.Body.Position - victim.Position) (Quat.right victim.Rotation) < 0.0 then -1.0 else 1.0
            let pos, velocity = Missiles.flare victim side
            s.Decoy <- pos
            s.DecoyVelocity <- velocity
            s.Body.DecoyUntil <- s.Body.Age + Missiles.DecoyBurn
            s.Diverted <- true

    // Auch hinter der Fackel bleibt der Rumpf ein Hindernis: 6 meldet diesen Treffer.
    let private approach (world: World) (s: State) (start: Vec3) (finish: Vec3) (velocity: Vec3) radius (hull: Ship option) dt =
        let m = s.Body
        let age = m.Age
        let mutable blocked = false
        let mutable struck = false
        let sweep a b t0 t1 =
            let target = Missiles.sweepSphere start finish radius a b t0 t1
            let mutable nearest = if target >= 0.0 then target else 2.0
            struck <- false
            match hull with
            | Some ship ->
                let t = Missiles.sweepSphere ship.PrevPosition ship.Position (ship.Radius + m.Profile.FuseRadius) a b t0 t1
                if t >= 0.0 && t < nearest then
                    nearest <- t
                    struck <- true
            | None -> ()
            let rock = Missiles.firstRock world.Asteroids a b
            blocked <- rock <= 1.0 && rock < nearest
            if blocked then rock elif nearest <= 1.0 then nearest else -1.0
        let hit = Missiles.advance m dt (Some start) velocity sweep
        if s.Diverted then s.Decoy <- Vec3.mulAdd start velocity (m.Age - age)
        if blocked then 4 elif hit && struck then 6 elif hit then 1 elif m.Alive then 0 else 3

    /// 0 unterwegs/inaktiv, 1 Schiff getroffen, 2 abgelenkt, 3 Ziel verloren/verfehlt, 4 Asteroid,
    /// 5 nach ausgebrannter Fackel wieder aufgeschaltet. Sieht der Kopf sein Ziel dann nicht, zerstört er sich.
    let update (world: World) (s: State) (dt: float) : int =
        let m = s.Body
        if not m.Alive || dt <= 0.0 then 0
        else
            let target =
                (if s.Victim = Team.Player then Some world.Player else world.Wingman)
                |> Option.filter (fun ship -> ship.Alive && ship.Team = s.Victim)
            let strike (ship: Ship) =
                if ship.Team = Team.Player then
                    world.Events.Add(PlayerHitFrom(Vec3.normalize (ship.Velocity - m.Velocity)))
                Damage.hitShipAt world ship m.Profile.Damage false m.Profile.Effect m.Velocity (m.Position - ship.Position)
            let mutable reacquired = false
            if s.Diverted && m.Age >= m.DecoyUntil - 1e-9 then
                s.Diverted <- false
                match target with
                | Some ship when Missiles.sees world m ship -> reacquired <- true
                | _ -> m.Alive <- false
            if not m.Alive then 2
            elif s.Diverted then
                let next = Vec3.mulAdd s.Decoy s.DecoyVelocity dt
                match approach world s s.Decoy next s.DecoyVelocity 3.0 target dt with
                | 0 -> 0
                | 4 -> 4
                | 6 ->
                    target |> Option.iter strike
                    1
                | _ -> 2
            else
                match target with
                | Some ship ->
                    let result = approach world s ship.PrevPosition ship.Position ship.Velocity (ship.Radius + m.Profile.FuseRadius) None dt
                    if result = 1 then strike ship
                    if reacquired && result = 0 then 5 else result
                | None ->
                    m.Alive <- false
                    3
