namespace SpaceEngine

open System
open Fable.Core

module Physics =

    let private normal = JS.Constructors.Float32Array.Create 3

    /// Quelle eines Schusses (CombatVfx.Owner*). `slot` zählt nur bei Gegnern.
    let ownerOf (ship: Ship) slot =
        match ship.Team with
        | Team.Player -> CombatVfx.OwnerPlayer
        | Team.Wingman -> CombatVfx.OwnerBattery
        | _ -> CombatVfx.OwnerEnemySlot + Math.Max(0, slot)

    /// Klingen, die der Zhir-Ikath gerade zwischen den Kiefern hält.
    let heldBlades (world: World) ship slot =
        max 0 (ZhirSystems.Blades - LaserPool.blades world.Lasers (ownerOf ship slot))

    /// Alle Kanonen teilen sich eine Salve, einen Cooldown und ein Soundereignis.
    /// Beim Khar-Vulkath zählen auch die Plasma-Lanzen zur Salve, die sie auslöst.
    let private fire (world: World) (ship: Ship) slot =
        let q = ship.Rotation
        let forward = Quat.forward q
        let left = ship.Position + Quat.rotateVec3 q ship.GunLeft
        let right = ship.Position + Quat.rotateVec3 q ship.GunRight
        let dmg = if ship.Overdrive > 0.0 then ship.LaserDamage * 1.3 else ship.LaserDamage

        let owner = ownerOf ship slot
        let boltSpeed = CombatCore.boltSpeed CombatCore.standardLaser ship.BoltSpeedScale
        let effect =
            match ship.Team with
            | _ when ship.ShotEffect = ShipBreakup.Cause.Chen -> ShipBreakup.Cause.Chen
            | _ when ship.ShotEffect = ShipBreakup.Cause.Cryo -> ShipBreakup.Cause.Cryo
            | _ when ship.ShotEffect = ShipBreakup.Cause.Sickle -> ShipBreakup.Cause.Sickle
            | _ when ship.ShotEffect = ShipBreakup.Cause.Thorn -> ShipBreakup.Cause.Thorn
            | _ when ship.ShotEffect = ShipBreakup.Cause.Spit -> ShipBreakup.Cause.Spit
            | Team.Wingman -> ShipBreakup.Cause.Allied
            | Team.Enemy -> ShipBreakup.Cause.Hostile
            | _ when ship.Overdrive > 0.0 && ship.ShotEffect = ShipBreakup.Cause.Laser -> ShipBreakup.Cause.Overdrive
            | _ -> ship.ShotEffect
        let mutable firedGuns = 0
        let spawn gun (origin: Vec3) (dir: Vec3) damage effect piercing =
            let ok =
                LaserPool.spawn world.Lasers origin.X origin.Y origin.Z
                    (dir.X * boltSpeed + ship.Velocity.X)
                    (dir.Y * boltSpeed + ship.Velocity.Y)
                    (dir.Z * boltSpeed + ship.Velocity.Z)
                    q.X q.Y q.Z q.W damage ship.Team
            if ok then
                firedGuns <- firedGuns ||| gun
                LaserPool.tag world.Lasers owner
                world.Lasers.ShotEffect.[world.Lasers.Count - 1] <- byte effect
                if piercing then world.Lasers.Piercing.[world.Lasers.Count - 1] <- 1uy
        let spawnBolt gun origin dir = spawn gun origin dir dmg effect ship.PiercingShots

        let converging = ship.Convergence > 1.0
        let focus = if converging then Vec3.mulAdd ship.Position forward ship.Convergence else Vec3.zero
        let aim (origin: Vec3) = if converging then Vec3.normalize (focus - origin) else forward
        let port = not (FlightSystems.down ship.Systems FlightSystems.Part.Port)
        let starboard = not (FlightSystems.down ship.Systems FlightSystems.Part.Starboard)
        let firePair first left right =
            if port then spawnBolt first left (aim left)
            if starboard then spawnBolt (first <<< 1) right (aim right)
            if ship.ScatterShots then
                // Das zweite Paar kreuzt die Achse im Nahkampf. Dahinter öffnet
                // sich der Fächer unabhängig von der Zielentfernung wieder.
                let cross = Vec3.mulAdd ship.Position forward 125.0
                if port then spawnBolt first left (Vec3.normalize (cross - left))
                if starboard then spawnBolt (first <<< 1) right (Vec3.normalize (cross - right))

        // Ein Kiefer wirft eine Klinge. Ist einer ausgefallen, wirft der andere alle.
        let throwBlade () =
            let gun, origin =
                if (ZhirSystems.leftJaw (heldBlades world ship slot) && port) || not starboard then 1, left else 2, right
            if port || starboard then
                let pool = world.Lasers
                let before = pool.Count
                spawn gun origin (aim origin) (dmg * ZhirSystems.bladeDamage) effect false
                if pool.Count > before then
                    pool.Leg.[before] <- ZhirSystems.Outbound
                    pool.Data.[before * LaserPool.Stride + 10] <- float32 ship.BladeReach

        // Ein Bein schießt seinen Dorn, reihum durch alle acht. Die Bahnen laufen vor dem Schiff zusammen.
        let shootThorn (state: NeshSystems.State) =
            let leg = NeshSystems.nextLeg state port starboard
            if leg >= 0 then
                let origin = ship.Position + Quat.rotateVec3 q ShipHardpoints.neshThorns.[leg]
                let target = if converging then focus else Vec3.mulAdd ship.Position forward NeshSystems.crossing
                let pool = world.Lasers
                let before = pool.Count
                spawn 0 origin (Vec3.normalize (target - origin)) dmg effect ship.PiercingShots
                if pool.Count > before then
                    pool.Data.[before * LaserPool.Stride + 10] <- float32 (NeshSystems.reach / boltSpeed)
                    state.Leg <- (leg + 1) % NeshSystems.Legs
                    state.Spent.[leg] <- 1.0

        // Ein Klumpen Speichel aus der Spitze des Rüssels. Ausgefallene Werfer betreffen ihn nicht.
        let drool () =
            let origin = ship.Position + Quat.rotateVec3 q ShipHardpoints.vrakSpout
            let target = if converging then focus else Vec3.mulAdd ship.Position forward VrakSystems.reach
            let pool = world.Lasers
            let before = pool.Count
            spawn 0 origin (Vec3.normalize (target - origin)) dmg effect ship.PiercingShots
            if pool.Count > before then pool.Data.[before * LaserPool.Stride + 10] <- float32 (VrakSystems.reach / boltSpeed)

        let before = world.Lasers.Count
        if Ship.throwsBlades ship then throwBlade ()
        elif Ship.drools ship then drool ()
        elif Ship.bristles ship then shootThorn ship.Nesh.Value
        else firePair 1 left right
        if ship.IsDaaFrigate then
            firePair 4
                (ship.Position + Quat.rotateVec3 q ShipHardpoints.daaGunLeft)
                (ship.Position + Quat.rotateVec3 q ShipHardpoints.daaGunRight)
        elif ship.IsKhar then
            let at socket = ship.Position + Quat.rotateVec3 q socket
            firePair 4 (at ShipHardpoints.kharLowerLeft) (at ShipHardpoints.kharLowerRight)
            ship.LanceSalvos <- ship.LanceSalvos + 1
            if ship.LanceSalvos >= KharSystems.LanceSalvos then
                ship.LanceSalvos <- 0
                let lance gun socket =
                    let origin = at socket
                    spawn gun origin (aim origin) (dmg * KharSystems.lanceDamage) ShipBreakup.Cause.Lance true
                if port then lance 16 ShipHardpoints.kharLanceLeft
                if starboard then lance 32 ShipHardpoints.kharLanceRight
        if world.Lasers.Count > before then
            ship.LastLaserAt <- world.Time
            ship.LastLaserGuns <- firedGuns
            if ship.Team = Team.Player || world.LaserTrial.IsSome then WeaponFx.fire ship.WeaponFx world.Time firedGuns
            match world.LaserTrial with
            | Some observer -> observer.Fired ship.Team (world.Lasers.Count - before)
            | None -> ()
            let m =
                match ship.Nesh with
                | Some state when Ship.bristles ship ->
                    let leg = (state.Leg + NeshSystems.Legs - 1) % NeshSystems.Legs
                    ship.Position + Quat.rotateVec3 q ShipHardpoints.neshThorns.[leg] + forward * 0.8
                | _ when Ship.drools ship -> ship.Position + Quat.rotateVec3 q ShipHardpoints.vrakSpout
                | _ -> (left + right) * 0.5 + forward * 0.8
            if ship.Team = Team.Player then
                let c = CombatVfx.styleOf owner true (ship.Overdrive > 0.0) false 0 (int effect)
                Effects.flash world m.X m.Y m.Z (8.0 + ship.Radius * 5.0) c.R c.G c.B 0.68
            else
                Effects.muzzleFlash world m.X m.Y m.Z ship.Radius false
            world.Events.Add(LaserFired(ship.Team, ship.Position, slot))


    /// Flugmodell, Bewaffnung und Schildregeneration eines Schiffs.
    let private stepShip (world: World) (ship: Ship) slot (dt: float) (fly: Ship -> float -> unit) =
        WeaponFx.expire ship.WeaponFx world.Time
        if ship.Alive then
            let torn = ship.Web.Held > dt
            if NeshSystems.tick ship.Web (if Flight.assistedPilot ship then ship.RollRate else 0.0) dt then
                world.Events.Add(Unwebbed(ship.Team, ship.Position, torn))
            VrakCombat.corrode world ship dt
            fly ship dt
            let hull = StationCollision.forSector world.SectorIndex
            match StationCollision.moveAt hull world.Time ship.Radius ship.PrevPosition ship.Position ship.Velocity with
            | ValueSome (struct (previous, position, velocity)) ->
                ship.PrevPosition <- previous
                ship.Position <- position
                ship.Velocity <- velocity
            | ValueNone -> ()

            if ship.Overdrive > 0.0 then
                ship.Overdrive <- Math.Max(0.0, ship.Overdrive - dt)

            ship.FireCooldown <- ship.FireCooldown - dt

            let systems = ship.Systems
            if systems.Enabled then FlightSystems.tick systems dt
            // Bei 120 Hz sind 75 ms exakt neun Schritte. Rundungsreste dürfen
            // die mechanische Salve nicht um einen ganzen Schritt verzögern.
            let ready = ship.FireCooldown <= 0.0 || (ship.ShotEffect = ShipBreakup.Cause.Chen && ship.FireCooldown < 1e-9)
            if ship.IsZhir && ship.Dart.Fresh then
                ship.Dart.Fresh <- false
                let p, v = ship.Position, ship.Dart.Course
                Effects.burst world ParticleKind.Glow 10 p.X p.Y p.Z (-v.X * 22.0) (-v.Y * 22.0) (-v.Z * 22.0) 1.4 4.0 16.0 0.22 0.46 0.30 0.62 0.16 1.30 0.82
                Effects.ring world p.X p.Y p.Z (ship.Velocity.X * 0.3) (ship.Velocity.Y * 0.3) (ship.Velocity.Z * 0.3) v.X v.Y v.Z 0.34 (ship.Radius * 1.5) 0.12 1.05 0.68
                world.Events.Add(Darted(ship.Team, p))
            // Mit leeren Kiefern wartet der Abzug auf die nächste heimkehrende Klinge.
            let loaded = not (Ship.throwsBlades ship) || heldBlades world ship slot > 0
            if ship.Controls.Fire && ready && loaded && not (Ship.lances ship) && not (Ship.stings ship) && not (Ship.muzzled ship) && not systems.Hot then
                fire world ship slot
                let power = FlightSystems.rate systems CombatCore.Priority.Weapons
                ship.FireCooldown <- CombatCore.shotInterval ship.FireInterval power (ship.Overdrive > 0.0)
                if systems.Enabled && Flight.assistedPilot ship then FlightSystems.fired systems ship.FireInterval
            elif ship.FireCooldown < 0.0 then
                ship.FireCooldown <- 0.0

            let regen =
                if ship.Team = Team.Enemy && world.Pilot.PulseTime > 0.0 then 0.0
                else ship.ShieldRate * FlightSystems.regen systems
            ship.Shield <- CombatCore.recharge systems.Fields systems.Directed ship.Shield ship.MaxShield ship.ShieldDelay regen dt
            ship.ShieldDelay <- max 0.0 (ship.ShieldDelay - dt)

            // Partikelspuren bei kritischer Huelle (Funken/Feuer) oder aktivem Boost
            ship.TrailTimer <- ship.TrailTimer - dt

            if ship.TrailTimer <= 0.0 then
                ship.TrailTimer <- 0.045
                let hullRatio = ship.Hull / ship.MaxHull

                let v = ship.Velocity
                let trails = CombatVfx.trailsAllowed world.Particles.Count world.Particles.Capacity

                if hullRatio < 0.42 || FlightSystems.down ship.Systems FlightSystems.Part.Engine then
                    let p = ship.Position + Quat.rotateVec3 ship.Rotation (Vec3(0.0, 0.1, 1.4))
                    Effects.burst world ParticleKind.Glow 2 p.X p.Y p.Z (v.X * 0.35) (v.Y * 0.35) (v.Z * 0.35) 0.5 3.0 11.0 0.25 0.55 0.18 0.42 1.2 0.45 0.12

                    // Schwere Schiffe kuendigen ihr Ende an: Vorexplosionen auf der Huelle
                    if hullRatio < 0.25 && ship.Radius >= 6.5 && world.Rng.NextFloat() < 0.07 then
                        let h = ship.ObbHalf
                        let local = Vec3(world.Rng.Range(-h.X, h.X), h.Y * 0.6, world.Rng.Range(-h.Z, h.Z))
                        let p = ship.Position + Quat.rotateVec3 ship.Rotation (ship.ObbCenter + local)
                        Effects.hullPop world p.X p.Y p.Z v.X v.Y v.Z (ship.Radius * 0.16)

                if not trails then
                    ()
                elif ship.Team = Team.Player then
                    if ship.Boost > 0.45 then
                        // Boostspur: zwei helle Baender hinter den Duesen
                        let left, right =
                            if ship.IsDaaFrigate then ShipHardpoints.daaEngineLeft, ShipHardpoints.daaEngineRight
                            elif ship.IsRaupe then ShipHardpoints.raupeEngineLeft, ShipHardpoints.raupeEngineRight
                            elif ship.IsKhar then fst ShipHardpoints.kharDrives.[0], fst ShipHardpoints.kharDrives.[1]
                            elif ship.IsZhir then fst ShipHardpoints.zhirDrives.[0], fst ShipHardpoints.zhirDrives.[1]
                            elif ship.Mhor.IsSome then fst ShipHardpoints.mhorDrives.[0], fst ShipHardpoints.mhorDrives.[1]
                            elif ship.Skir.IsSome then fst ShipHardpoints.skirDrives.[0], fst ShipHardpoints.skirDrives.[1]
                            elif ship.Nesh.IsSome then fst ShipHardpoints.neshDrives.[0], fst ShipHardpoints.neshDrives.[1]
                            elif ship.Vrak.IsSome then fst ShipHardpoints.vrakDrives.[0], fst ShipHardpoints.vrakDrives.[1]
                            else ShipHardpoints.playerEngineLeft, ShipHardpoints.playerEngineRight
                        let pL = ship.Position + Quat.rotateVec3 ship.Rotation left
                        let pR = ship.Position + Quat.rotateVec3 ship.Rotation right
                        // Die Bio-Antriebe brennen violett (Khar-Vulkath) und jadegrün (Zhir-Ikath) statt blau.
                        let r, g, b =
                            if ship.IsKhar then 0.88, 0.26, 1.40 elif ship.IsZhir then 0.16, 1.36, 0.84
                            elif ship.Mhor.IsSome then 1.36, 0.60, 0.16 elif ship.Skir.IsSome then 1.40, 0.26, 0.16
                            elif ship.Nesh.IsSome then 0.80, 1.02, 1.40 elif ship.Vrak.IsSome then 1.10, 1.26, 0.12 else 0.22, 0.80, 1.40
                        Effects.burst world ParticleKind.Glow 2 pL.X pL.Y pL.Z (v.X * 0.2) (v.Y * 0.2) (v.Z * 0.2) 0.12 1.0 5.0 0.28 0.55 0.22 0.40 r g b
                        Effects.burst world ParticleKind.Glow 2 pR.X pR.Y pR.Z (v.X * 0.2) (v.Y * 0.2) (v.Z * 0.2) 0.12 1.0 5.0 0.28 0.55 0.22 0.40 r g b
                elif ship.Boost > 0.3 || Vec3.lengthSq v > 34.0 * 34.0 then
                    // Schnelle Gegner ziehen eine kurze Glutspur vom Heck
                    let p = ship.Position + Quat.rotateVec3 ship.Rotation (ship.ObbCenter + Vec3(0.0, 0.0, ship.ObbHalf.Z))
                    let s = 0.16 + ship.Radius * 0.035
                    Effects.burst world ParticleKind.Glow 1 p.X p.Y p.Z (v.X * 0.2) (v.Y * 0.2) (v.Z * 0.2) (s * 0.5) 1.0 4.0 0.30 0.55 s (s * 1.7) 1.25 0.50 0.16

        if ship.HitFlash > 0.0 then
            ship.HitFlash <- Math.Max(0.0, ship.HitFlash - dt * 6.0)

        if ship.ShieldFlash > 0.0 then
            ship.ShieldFlash <- Math.Max(0.0, ship.ShieldFlash - dt * 3.2)

    /// Prueft einen Bolt (Strecke p0-p1) gegen ein Schiff: erst die Huellkugel,
    /// dann die OBB. Liefert t in [0, 1] oder -1.
    let private laserVsShip
        (ship: Ship)
        (x0: float)
        (y0: float)
        (z0: float)
        (x1: float)
        (y1: float)
        (z1: float)
        (reach: float)
        : float =
        if not ship.Alive then
            -1.0
        elif
            Collision.segmentSphere x0 y0 z0 x1 y1 z1 ship.Position.X ship.Position.Y ship.Position.Z ship.Radius < 0.0
        then
            -1.0
        else
            Collision.segmentObb ship x0 y0 z0 x1 y1 z1 reach

    /// Nur der Schritt, in dem der Abstand vom Spieler wieder zunimmt, meldet
    /// den Vorbeiflug. Die halboffene Strecke (0, 1] teilt sich ihre Endpunkte
    /// mit dem naechsten Schritt, auch nach Rundung im Float32-Pool.
    let private laserPass (world: World) x0 y0 z0 x1 y1 z1 =
        let player = world.Player
        let p = player.Position
        let rx = x0 - player.PrevPosition.X
        let ry = y0 - player.PrevPosition.Y
        let rz = z0 - player.PrevPosition.Z
        let dx = x1 - p.X - rx
        let dy = y1 - p.Y - ry
        let dz = z1 - p.Z - rz
        let lengthSq = dx * dx + dy * dy + dz * dz
        let approach = -(rx * dx + ry * dy + rz * dz)
        if approach > 0.0 && approach <= lengthSq then
            let t = approach / lengthSq
            let ox = rx + dx * t
            let oy = ry + dy * t
            let oz = rz + dz * t
            let x = p.X + ox
            let y = p.Y + oy
            let z = p.Z + oz
            // Bei schraegem Anflug kann der Bolt nach dem engsten Pass am
            // Ursprung noch eine Ecke treffen. Die ganze Bahn pruefen.
            if Collision.sphereObb player x y z 2.0 normal > 0.0 then
                let span = (player.Radius + 1.0) / sqrt lengthSq
                let hit =
                    Collision.segmentObb player
                        (x - dx * span) (y - dy * span) (z - dz * span)
                        (x + dx * span) (y + dy * span) (z + dz * span) 0.15
                if hit < 0.0 then
                    world.Events.Add(LaserNearMiss(Vec3(ox, oy, oz)))

    /// Werfer einer Klinge, solange er lebt.
    let thrower (world: World) owner =
        let alive (ship: Ship) = if ship.Alive then ValueSome ship else ValueNone
        if owner = CombatVfx.OwnerPlayer then alive world.Player
        elif owner = CombatVfx.OwnerBattery then
            match world.Wingman with
            | Some wing -> alive wing
            | None -> ValueNone
        else
            let slot = owner - CombatVfx.OwnerEnemySlot
            if slot >= 0 && slot < world.Enemies.Length then alive world.Enemies.[slot] else ValueNone

    /// Das Schiff, dessen Witterung eine heimkehrende Klinge noch folgt.
    let private prey (world: World) (pool: LaserPool) index =
        let slot = int pool.Prey.[index] - 1
        let life = float pool.Data.[index * LaserPool.Stride + 10]
        if slot < 0 || pool.Cuts.[index] &&& (1 <<< slot) <> 0 || ZhirSystems.returnLife - life > ZhirSystems.scent then ValueNone
        else
            let alive (ship: Ship) = if ship.Alive then ValueSome ship else ValueNone
            if int pool.Team.[index] <> int Team.Enemy then
                if slot < world.Enemies.Length then alive world.Enemies.[slot] else ValueNone
            elif slot = 0 then alive world.Player
            else
                match world.Wingman with
                | Some wing -> alive wing
                | None -> ValueNone

    /// Schickt eine Klinge auf den Heimweg. `carry` ist der Anteil des Schwungs, der bleibt.
    /// Der Rückweg zählt im Labor als eigener Schuss, denn er kann noch einmal treffen.
    let private turnBlade (world: World) (pool: LaserPool) index carry =
        let d = pool.Data
        let o = index * LaserPool.Stride
        let q = Quat(float d.[o + 6], float d.[o + 7], float d.[o + 8], float d.[o + 9])
        // Klingen aus dem linken und rechten Kiefer ziehen ihre Schleife nach außen.
        let aside = Quat.rotateVec3 q (Vec3((if index % 2 = 0 then -1.0 else 1.0), 0.35, 0.0)) * ZhirSystems.sweep
        d.[o + 3] <- float32 (float d.[o + 3] * carry + aside.X)
        d.[o + 4] <- float32 (float d.[o + 4] * carry + aside.Y)
        d.[o + 5] <- float32 (float d.[o + 5] * carry + aside.Z)
        d.[o + 10] <- float32 ZhirSystems.returnLife
        d.[o + 11] <- float32 (float d.[o + 11] * ZhirSystems.returnGain)
        pool.Leg.[index] <- ZhirSystems.Homeward
        pool.Cuts.[index] <- 0
        match world.LaserTrial with
        | Some observer -> observer.Fired (enum<Team> (int pool.Team.[index])) 1
        | None -> ()

    /// Lenkt eine Klinge vor ihrem Flugschritt. False, wenn sie gefangen wurde oder ihren Werfer
    /// verloren hat und deshalb aus dem Pool verschwindet.
    let private guideBlade (world: World) (pool: LaserPool) index dt =
        match thrower world (int pool.Owner.[index]) with
        | ValueNone -> false
        | ValueSome ship ->
            let d = pool.Data
            let o = index * LaserPool.Stride
            let life = float d.[o + 10]
            if pool.Leg.[index] = ZhirSystems.Outbound then
                // Loslassen ruft alle Klingen zurück. Laborpiloten steuern die Wende über BladeReach.
                let recalled = not ship.PilotProfile && not ship.Controls.Fire && ZhirSystems.reach - life >= ZhirSystems.shortest
                if recalled || life <= dt then turnBlade world pool index 1.0
                true
            else
                let home = ship.Position - Vec3(float d.[o], float d.[o + 1], float d.[o + 2])
                let distance = Vec3.length home
                if distance <= ZhirSystems.catchRadius then
                    world.Events.Add(BladeCaught(ship.Team, ship.Position))
                    false
                else
                    let blend = Flight.responseBlend (ZhirSystems.homing (ZhirSystems.returnLife - life)) dt
                    // Der Heimweg führt noch einmal durch das Schiff, das sie auf dem Hinweg geschnitten hat.
                    let wanted =
                        match prey world pool index with
                        | ValueSome target ->
                            let path = target.Position + Quat.rotateVec3 target.Rotation target.ObbCenter - (ship.Position - home)
                            target.Velocity + path * (ZhirSystems.returnSpeed / max 1.0 (Vec3.length path))
                        | ValueNone -> ship.Velocity + home * (ZhirSystems.returnSpeed / distance)
                    d.[o + 3] <- float32 (float d.[o + 3] + (wanted.X - float d.[o + 3]) * blend)
                    d.[o + 4] <- float32 (float d.[o + 4] + (wanted.Y - float d.[o + 4]) * blend)
                    d.[o + 5] <- float32 (float d.[o + 5] + (wanted.Z - float d.[o + 5]) * blend)
                    true

    /// Bewegt alle Bolts und wertet Treffer aus (Asteroiden, gegnerische Schiffe).
    let private updateLasers (world: World) (dt: float) =
        let pool = world.Lasers
        let station = StationCollision.forSector world.SectorIndex
        let d = pool.Data
        let field = world.Asteroids
        let a = field.Data
        let enemies = world.Enemies
        let mutable i = 0

        while i < pool.Count do
          if pool.Leg.[i] <> 0uy && not (guideBlade world pool i dt) then LaserPool.kill pool i
          else
            let o = i * LaserPool.Stride
            // Auf dem Heimweg weicht eine Klinge Gestein und Stationen aus, statt daran hängen zu bleiben.
            let leg = pool.Leg.[i]
            let homeward = leg = ZhirSystems.Homeward
            let thorn = pool.ShotEffect.[i] = byte ShipBreakup.Cause.Thorn
            let spit = pool.ShotEffect.[i] = byte ShipBreakup.Cause.Spit
            let reach = if leg <> 0uy then ZhirSystems.bladeRadius elif thorn then NeshSystems.thornRadius elif spit then VrakSystems.spitRadius else 0.15
            let cuts = pool.Cuts.[i]
            let x0 = float d.[o]
            let y0 = float d.[o + 1]
            let z0 = float d.[o + 2]
            let x1 = x0 + float d.[o + 3] * dt
            let y1 = y0 + float d.[o + 4] * dt
            let z1 = z0 + float d.[o + 5] * dt
            let team = int pool.Team.[i]
            let damage = float d.[o + 11]

            // Fruehesten Treffer entlang der Strecke suchen
            let mutable hitT = 2.0
            let mutable hitAsteroid = -1
            let mutable hitShip = None
            let mutable hitEnemy = -1
            // Bit des getroffenen Ziels in `Cuts`.
            let mutable mark = 0

            for k in 0 .. (if homeward then -1 else field.Count - 1) do
                let ao = k * AsteroidField.Stride

                let t =
                    Collision.segmentSphere
                        x0
                        y0
                        z0
                        x1
                        y1
                        z1
                        (float a.[ao])
                        (float a.[ao + 1])
                        (float a.[ao + 2])
                        (float a.[ao + 6])

                if t >= 0.0 && t < hitT then
                    hitT <- t
                    hitAsteroid <- k

            if team = int Team.Player || team = int Team.Wingman then
                for k in 0 .. enemies.Length - 1 do
                    let t = if cuts &&& (1 <<< k) <> 0 then -1.0 else laserVsShip enemies.[k] x0 y0 z0 x1 y1 z1 reach

                    if t >= 0.0 && t < hitT then
                        hitT <- t
                        hitAsteroid <- -1
                        hitShip <- Some enemies.[k]
                        hitEnemy <- k
                        mark <- 1 <<< k
            else
                let t = if cuts &&& 1 <> 0 then -1.0 else laserVsShip world.Player x0 y0 z0 x1 y1 z1 reach

                if t >= 0.0 && t < hitT then
                    hitT <- t
                    hitAsteroid <- -1
                    hitShip <- Some world.Player
                    mark <- 1

                match world.Wingman with
                | Some wing ->
                    let t = if cuts &&& 2 <> 0 then -1.0 else laserVsShip wing x0 y0 z0 x1 y1 z1 reach
                    if t >= 0.0 && t < hitT then
                        hitT <- t
                        hitAsteroid <- -1
                        hitShip <- Some wing
                        mark <- 2
                | None -> ()

            let mutable capitalPart = -2
            match world.Customs with
            | Some state when not homeward ->
                let struct (t, part) = CapitalCombat.trace state (team = int Team.Player) (Vec3(x0,y0,z0)) (Vec3(x1,y1,z1))
                if t < hitT then
                    hitT <- t
                    capitalPart <- part
            | _ -> ()

            let stationT = if homeward then 2.0 else StationCollision.laserHitAt station world.Time x0 y0 z0 x1 y1 z1
            let advance life =
                d.[o] <- float32 x1
                d.[o + 1] <- float32 y1
                d.[o + 2] <- float32 z1
                d.[o + 10] <- float32 life
            // Endpunkt vor dem Tausch des Poolplatzes sichern, auch bei Deckung.
            let owned = int pool.Owner.[i] = CombatVfx.OwnerPlayer && team = int Team.Player
            let cause = enum<ShipBreakup.Cause> (int pool.ShotEffect.[i])
            if owned && cause = ShipBreakup.Cause.Rail then
                let t = min stationT hitT
                let life = float d.[o+10]
                if t <= 1.0 || life <= dt then
                    let f = max 0.0 (min 1.0 t)
                    let tip = Vec3(x0+(x1-x0)*f, y0+(y1-y0)*f, z0+(z1-z0)*f)
                    let velocity = Vec3(float d.[o+3],float d.[o+4],float d.[o+5])
                    WeaponFx.stopRail world.Player.WeaponFx world.Time tip velocity (Combat.LaserLife - life + dt*f)
            if stationT <= 1.0 && stationT <= hitT then
                if leg = 0uy then LaserPool.kill pool i
                else
                    Effects.sparks world x0 y0 z0 4 0.5 1.2 0.8
                    turnBlade world pool i -0.4
                    i <- i + 1
            elif hitT <= 1.0 then
                let hx = x0 + (x1 - x0) * hitT
                let hy = y0 + (y1 - y0) * hitT
                let hz = z0 + (z1 - z0) * hitT

                if capitalPart <> -2 then
                    CapitalCombat.hit world world.Customs.Value capitalPart damage (Vec3(hx,hy,hz))
                elif hitAsteroid >= 0 then
                    Effects.sparks world hx hy hz 5 1.2 0.8 0.4
                    let ore = int field.Ore.[hitAsteroid]
                    let ao = hitAsteroid * AsteroidField.Stride
                    let radius = float a.[ao + 6]
                    // Erz liegt unter einer Kruste (Combat.oreCrust): Erst wenn ein Treffer die
                    // Trefferpunkte unter den Grundwert des Felsens drückt, bricht die Ader auf.
                    let crust = float a.[ao + 15] - damage - radius * Combat.AsteroidHpPerRadius
                    if team = int Team.Player && ore > 0 && crust > 0.0 then
                        Effects.sparks world hx hy hz 6 1.0 0.55 0.15
                        world.Events.Add(OreCrustHit(Vec3(hx, hy, hz), min 1.0 (crust / Combat.oreCrust radius)))
                    elif team = int Team.Player && ore > 0 then
                        // Vor Schaden/Swap entfernen: auch zwei gleichzeitige Bolts bergen
                        // dieses Vorkommen nur einmal. Gegnerfeuer verbraucht das Erz nicht.
                        field.Ore.[hitAsteroid] <- 0uy
                        let center = Vec3(float a.[ao], float a.[ao + 1], float a.[ao + 2])
                        let hit = Vec3(hx, hy, hz)
                        let fromCenter = hit - center
                        let toPlayer = world.Player.Position - hit
                        let direction =
                            if Vec3.lengthSq toPlayer > 1e-6 then Vec3.normalize toPlayer
                            elif Vec3.lengthSq fromCenter > 1e-6 then Vec3.normalize fromCenter
                            else Vec3.unitY
                        // Vom echten Einschlag Richtung Spieler bis ausserhalb der
                        // erweiterten Oberflaeche: Kristalle bleiben auch am Rand erreichbar.
                        let reach = radius + 6.0
                        let projection = Vec3.dot fromCenter direction
                        let offset =
                            -projection + sqrt (max 0.0 (projection * projection + reach * reach - Vec3.lengthSq fromCenter))
                        let position = Vec3.mulAdd hit direction (max 0.0 offset)
                        let count = max 1 (min 4 (int (radius / 6.0) + 1))
                        world.Events.Add(MineralReleased(position, ore, count))
                    Damage.asteroid world hitAsteroid damage (enum<Team> team)
                else
                    let target = hitShip.Value

                    // Schildtreffer: Ringe auf der Blase; Huellentreffer: Funken und Splitter.
                    // Beides von der Oberflaeche weg und im Massstab des Ziels.
                    let tp = target.Position
                    let tv = target.Velocity
                    let mutable nx = hx - tp.X
                    let mutable ny = hy - tp.Y
                    let mutable nz = hz - tp.Z
                    let nl = sqrt (nx * nx + ny * ny + nz * nz)

                    if nl > 1e-4 then
                        nx <- nx / nl
                        ny <- ny / nl
                        nz <- nz / nl
                    else
                        ny <- 1.0

                    if target.Shield > 0.0 then
                        // Eigene Salven erhalten zusätzlich den farbigen Kontakt
                        // am Schild. Die kurzen Standardwellen bleiben dahinter.
                        let strength =
                            if not owned || not world.DamageEnabled then 1.0
                            elif cause = ShipBreakup.Cause.Scatter then 0.19
                            else 0.38
                        Effects.shieldHit world hx hy hz nx ny nz tv.X tv.Y tv.Z target.Radius strength
                    elif cause = ShipBreakup.Cause.Chen
                         || (owned && (CombatVfx.weapon (int cause) >= 0 || int cause >= CombatVfx.ParticleEffect)) then
                        // Dieselbe Wärmefarbe wie beim späteren Zerbrechen, ohne
                        // zusätzliche Partikel oder Änderungen der Zufallsfolge.
                        Effects.weaponHeat world cause (fun () ->
                            Effects.hullHit world hx hy hz nx ny nz tv.X tv.Y tv.Z target.Radius damage)
                    else
                        Effects.hullHit world hx hy hz nx ny nz tv.X tv.Y tv.Z target.Radius damage
                    if target.Team = Team.Player then
                        // Gegen die Relativbewegung des Bolts zurueck liegt der Schuetze.
                        let pv = world.Player.Velocity
                        let sx = pv.X - float d.[o + 3]
                        let sy = pv.Y - float d.[o + 4]
                        let sz = pv.Z - float d.[o + 5]
                        let length = sqrt (sx * sx + sy * sy + sz * sz)
                        if length > 1e-6 then
                            world.Events.Add(PlayerHitFrom(Vec3(sx / length, sy / length, sz / length)))
                    if team = int Team.Wingman && target.Team = Team.Enemy && damage > 0.0 then
                        world.WingmanHits <- world.WingmanHits + 1
                    elif int pool.Owner.[i] = CombatVfx.OwnerPlayer && target.Team = Team.Enemy && damage > 0.0 then
                        world.PlayerLaserHits <- world.PlayerLaserHits + 1
                    let shielded = target.Shield > 0.0
                    let hullBefore, shieldBefore = target.Hull, target.Shield
                    let before = hullBefore + shieldBefore
                    Damage.hitShipAt world target damage (pool.Piercing.[i] <> 0uy) cause
                        (Vec3(float d.[o + 3], float d.[o + 4], float d.[o + 5])) (Vec3(nx,ny,nz))
                    if owned && target.Alive && damage > 0.0 then
                        let local = Quat.rotateVec3 (Quat.conjugate target.Rotation) (Vec3(hx,hy,hz) - tp)
                        WeaponFx.contact target.WeaponFx world.Time local cause
                            (target.Shield < shieldBefore) (target.Hull < hullBefore) (shielded && target.Shield <= 0.0)
                    match world.LaserTrial with
                    | Some observer -> observer.Hit (enum team) (max 0.0 (before - (target.Hull + target.Shield)))
                    | None -> ()
                    // Der Dorn bleibt stecken, der achte lässt das Gift bersten.
                    if thorn && damage > 0.0 then
                        NeshCombat.stick world (enum team) target (Vec3(hx, hy, hz))
                            (Vec3(float d.[o + 3], float d.[o + 4], float d.[o + 5])) damage
                    if spit && damage > 0.0 then VrakCombat.splash world target (Vec3(hx, hy, hz)) damage
                    if hitEnemy >= 0 && shielded && target.Shield <= 0.0 && target.Alive && world.Wingman.IsSome then
                        world.Events.Add(EnemyShieldLost(hitEnemy, enum team))

                if leg = 0uy then LaserPool.kill pool i
                elif hitShip.IsSome && capitalPart = -2 && hitAsteroid < 0 then
                    // Durch das Schiff hindurch. Ein zweites Ziel auf demselben Weg zählt als weiterer Schuss.
                    if cuts <> 0 then
                        match world.LaserTrial with
                        | Some observer -> observer.Fired (enum team) 1
                        | None -> ()
                    pool.Cuts.[i] <- cuts ||| mark
                    if not homeward then pool.Prey.[i] <- byte ((if hitEnemy >= 0 then hitEnemy elif mark = 1 then 0 else 1) + 1)
                    advance (float d.[o + 10] - dt)
                    i <- i + 1
                else
                    turnBlade world pool i -0.4
                    i <- i + 1
            // i bleibt stehen: auf dem Platz liegt jetzt ein anderer Bolt
            else
                let life = float d.[o + 10] - dt

                if life <= 0.0 then
                    LaserPool.kill pool i
                else
                    advance life
                    if team = int Team.Enemy && damage > 0.0 && world.Player.Alive
                       && world.DamageEnabled && world.LaserTrial.IsNone then
                        laserPass world x0 y0 z0 (float d.[o]) (float d.[o + 1]) (float d.[o + 2])
                    i <- i + 1

    /// Schiff gegen alle Asteroiden: Kugel gegen OBB, Herausschieben, Abprallen,
    /// Schaden nach Aufprallgeschwindigkeit. Laeuft rueckwaerts, weil ein
    /// zerplatzender Asteroid das Feld umordnet.
    let private collideShipAsteroids (world: World) (ship: Ship) =
        if ship.Alive then
            let field = world.Asteroids
            let a = field.Data
            let mutable k = field.Count - 1

            while k >= 0 do
                let o = k * AsteroidField.Stride
                let radius = float a.[o + 6]
                let dx = float a.[o] - ship.Position.X
                let dy = float a.[o + 1] - ship.Position.Y
                let dz = float a.[o + 2] - ship.Position.Z
                let reach = radius + ship.Radius

                // Broad Phase: Huellkugeln
                if dx * dx + dy * dy + dz * dz < reach * reach then
                    let depth = Collision.sphereObb ship (float a.[o]) (float a.[o + 1]) (float a.[o + 2]) radius normal

                    if depth > 0.0 then
                        let nx = float normal.[0]
                        let ny = float normal.[1]
                        let nz = float normal.[2]
                        // Relativgeschwindigkeit entlang der Stossnormale (< 0 = Annaeherung)
                        let rvx = ship.Velocity.X - float a.[o + 3]
                        let rvy = ship.Velocity.Y - float a.[o + 4]
                        let rvz = ship.Velocity.Z - float a.[o + 5]
                        let vn = rvx * nx + rvy * ny + rvz * nz

                        ship.Position <-
                            Vec3(
                                ship.Position.X + nx * depth,
                                ship.Position.Y + ny * depth,
                                ship.Position.Z + nz * depth
                            )

                        if vn < 0.0 then
                            // Abprallen mit Energieverlust
                            ship.Velocity <-
                                Vec3(
                                    (ship.Velocity.X - nx * vn * 1.4) * 0.85,
                                    (ship.Velocity.Y - ny * vn * 1.4) * 0.85,
                                    (ship.Velocity.Z - nz * vn * 1.4) * 0.85
                                )

                            let impact = -vn

                            if impact > 6.0 then
                                world.Events.Add(CollisionImpact(ship.Position, impact, ship.Team = Team.Player))
                                if ship.Team = Team.Player then
                                    world.Events.Add(PlayerHitFrom(Vec3.normalize (Vec3(-nx, -ny, -nz))))
                                // Die Stoßdämpfer der Sozialraupe schützen nur das eigene Schiff.
                                let damage = (impact - 6.0) * 0.9
                                Damage.ship world ship (if ship.IsRaupe then damage * 0.6 else damage)
                                // Wer schnell genug rammt, zertruemmert kleine Brocken
                                Damage.asteroid world k (impact * 0.5) ship.Team

                k <- k - 1

    /// Zwei Schiffe: Huellkugeln, dann OBB gegen OBB; bei Kontakt auseinander-
    /// schieben, Geschwindigkeit entlang der Verbindungslinie tauschen, Rammschaden.
    let private collideShips (world: World) (a: Ship) (b: Ship) =
        if a.Alive && b.Alive && not (VrakCombat.clinging a b) then
            let dx = b.Position.X - a.Position.X
            let dy = b.Position.Y - a.Position.Y
            let dz = b.Position.Z - a.Position.Z
            let reach = a.Radius + b.Radius
            let distSq = dx * dx + dy * dy + dz * dz

            if distSq < reach * reach && Collision.obbObb a b then
                let dist = Math.Max(1e-3, sqrt distSq)
                let nx = dx / dist
                let ny = dy / dist
                let nz = dz / dist
                // Annaeherungsgeschwindigkeit entlang der Verbindungslinie
                let vn =
                    (b.Velocity.X - a.Velocity.X) * nx
                    + (b.Velocity.Y - a.Velocity.Y) * ny
                    + (b.Velocity.Z - a.Velocity.Z) * nz

                // Leicht auseinanderschieben, damit sie sich nicht verhaken
                let push = (reach - dist) * 0.08
                a.Position <- Vec3(a.Position.X - nx * push, a.Position.Y - ny * push, a.Position.Z - nz * push)
                b.Position <- Vec3(b.Position.X + nx * push, b.Position.Y + ny * push, b.Position.Z + nz * push)

                if vn < 0.0 then
                    // Gleiche Massen: jeder bekommt den halben (leicht ueberhoehten) Impuls
                    let j = vn * 0.9
                    a.Velocity <- Vec3(a.Velocity.X + nx * j, a.Velocity.Y + ny * j, a.Velocity.Z + nz * j)
                    b.Velocity <- Vec3(b.Velocity.X - nx * j, b.Velocity.Y - ny * j, b.Velocity.Z - nz * j)
                    let impact = -vn

                    if impact > 5.0 then
                        let mx = (a.Position.X + b.Position.X) * 0.5
                        let my = (a.Position.Y + b.Position.Y) * 0.5
                        let mz = (a.Position.Z + b.Position.Z) * 0.5
                        Effects.sparks world mx my mz 14 1.5 0.9 0.4
                        world.Events.Add(CollisionImpact(Vec3(mx, my, mz), impact, a.Team = Team.Player || b.Team = Team.Player))
                        if a.Team = Team.Player then world.Events.Add(PlayerHitFrom(Vec3(nx, ny, nz)))
                        elif b.Team = Team.Player then world.Events.Add(PlayerHitFrom(Vec3(-nx, -ny, -nz)))
                        let damage = Collision.shipImpactDamage impact
                        Damage.ship world a damage
                        Damage.ship world b damage

    /// Ein fester Simulationsschritt. Die Steuerbefehle aller Schiffe muessen
    /// vorher gesetzt sein (Spieler: Eingabe, Gegner: AI.update).
    let stepWithFlights (world: World) (dt: float) flyPlayer flyWing flyEnemies =
        world.Time <- world.Time + dt
        ShipBreakup.expire world.Breakups world.Time
        PilotSkills.tick world.Pilot dt
        let enemies = world.Enemies

        // Gleichzeitig eintreffende Bolzen wirken in Pool-Reihenfolge auf die
        // lokalen Systeme. Das Gefechtslabor tauscht beim Rückkampf auch diese.
        let enemiesFirst = match world.LaserTrial with Some trial -> trial.EnemiesFirst | None -> false
        if enemiesFirst then
            for i in 0 .. enemies.Length - 1 do
                stepShip world enemies.[i] i dt flyEnemies

        stepShip world world.Player -1 dt flyPlayer
        match world.Wingman with
        | Some wing -> stepShip world wing -2 dt flyWing
        | None -> ()

        if not enemiesFirst then
            for i in 0 .. enemies.Length - 1 do
                stepShip world enemies.[i] i dt flyEnemies

        updateLasers world dt
        let organs (ship: Ship) slot =
            MhorCombat.update world ship (ownerOf ship slot) dt
            SkirCombat.update world ship slot dt
            NeshCombat.update world ship dt
            VrakCombat.update world ship dt
        organs world.Player -1
        world.Wingman |> Option.iter (fun wing -> organs wing -2)
        for i in 0 .. enemies.Length - 1 do organs enemies.[i] i
        for enemy in enemies do
            match enemy.Beam with
            | Some beam -> BeamCombat.ship world enemy beam dt
            | None -> ()
        AsteroidField.update world.Asteroids dt

        collideShipAsteroids world world.Player
        match world.Customs with
        | Some state ->
            CapitalCombat.separate world.Player
            if state.Role <> 0 then
                CapitalCombat.defend world state dt
                BeamCombat.cruiser world state dt
            else Beam.reset world.CruiserBeam
        | None -> ()

        for i in 0 .. enemies.Length - 1 do
            collideShipAsteroids world enemies.[i]

        match world.Wingman with
        | Some wing ->
            collideShipAsteroids world wing
            collideShips world world.Player wing
            for enemy in enemies do collideShips world wing enemy
        | None -> ()

        for i in 0 .. enemies.Length - 1 do
            collideShips world world.Player enemies.[i]

            for j in i + 1 .. enemies.Length - 1 do
                collideShips world enemies.[i] enemies.[j]

        Effects.updateFuses world dt
        ParticlePool.update world.Particles dt
        Effects.updateFlashes world dt

    let stepWithPilot world dt fly = stepWithFlights world dt fly Flight.step Flight.step

    let step (world: World) (dt: float) =
        stepWithPilot world dt Flight.step

    /// Phasen-Reflektor: vernichtet anfliegende feindliche Laserbolzen im Umkreis `radius`.
    let clearEnemyBolts (world: World) (center: Vec3) (radius: float) =
        let pool = world.Lasers
        let d = pool.Data
        let rSq = radius * radius
        let mutable cleared = 0
        let mutable i = 0
        while i < pool.Count do
            if pool.Team.[i] = byte Team.Enemy then
                let o = i * LaserPool.Stride
                let dx = float d.[o] - center.X
                let dy = float d.[o + 1] - center.Y
                let dz = float d.[o + 2] - center.Z
                if dx * dx + dy * dy + dz * dz <= rSq then
                    LaserPool.kill pool i
                    cleared <- cleared + 1
                else
                    i <- i + 1
            else
                i <- i + 1
        cleared
