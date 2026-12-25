module SpaceEngine.ShipDrawing

open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.SystemModels
open SpaceEngine.MissionFlow
open SpaceEngine.FlightEffects

let internal playerBatch (scene: Scene) =
    match scene.Training with
    | Some duel -> simulatorBatch scene duel.Hull
    | None -> scene.HullBatches.[scene.Fleet.Active].Value

let internal playerShieldScale (scene: Scene) wraith =
    let player = scene.World.Player
    match scene.Fleet.Active with
    | _ when scene.Rescue |> Option.exists SilexRescue.hasModule -> player.ObbHalf * 1.30
    | 1 -> Vec3(3.25, 1.35, 3.65)
    | 2 when wraith -> player.ObbHalf * 1.16
    | 2 -> Vec3(2.45, 0.92, 2.75)
    | 3 -> Vec3(2.95, 1.05, 3.10)
    | ShipCatalog.Daa when player.IsDaaFrigate -> Vec3(8.9, 4.55, 16.4)
    | ShipCatalog.Raupe when player.IsRaupe -> Vec3(8.25, 5.85, 16.7)
    | ShipCatalog.Khar when player.IsKhar -> Vec3(5.55, 2.15, 5.35)
    | ShipCatalog.Zhir when player.IsZhir -> Vec3(3.10, 1.25, 4.10)
    | ShipCatalog.Mhor when player.Mhor.IsSome -> Vec3(9.8, 4.0, 15.8)
    | ShipCatalog.Skir when player.Skir.IsSome -> Vec3(3.00, 1.85, 4.10)
    | ShipCatalog.Nesh when player.Nesh.IsSome -> Vec3(4.35, 1.75, 5.05)
    | ShipCatalog.Vrak when player.Vrak.IsSome -> Vec3(4.20, 2.05, 5.55)
    | _ -> Vec3(2.85, 1.05, 2.95)

let internal pushShips (scene: Scene) (playerPosition: Vec3) (playerRotation: Quat) (alpha: float) =
    let world = scene.World
    let lights = scene.Renderer.Lights
    let player = world.Player
    // Leichtes Flackern aller Flammen
    let flicker = 0.92 + 0.08 * sin (scene.Time * 71.0)
    let hullBatch = playerBatch scene
    let wraith = match scene.Training with Some duel -> duel.Hull = -1 | None -> false
    InstanceBatch.clear hullBatch
    OutfitVisuals.clear scene.Outfit
    for batch in scene.DeckCargoBatches do InstanceBatch.clear batch
    for batch in scene.EnemyBatches do InstanceBatch.clear batch
    let hunters = hunterBatch scene
    hunters |> Option.iter InstanceBatch.clear
    InstanceBatch.clear scene.ExhaustBatch
    InstanceBatch.clear scene.EngineHaloBatch
    InstanceBatch.clear scene.ShieldBatch

    // Ein Blitz je tatsächlich feuerndem Rohr, auch bei Streuschüssen. Er folgt
    // der interpolierten Hülle und bleibt unabhängig von Fluggeschwindigkeit und Ladetakt.
    let shotFlash (ship: Ship) position rotation (style: CombatVfx.BoltStyle) =
        let k = CombatVfx.muzzleLight style (world.Time - ship.LastLaserAt - (1.0 - alpha) * PhysicsStep)
        if k > 0.0 && ship.LastLaserGuns <> 0 then
            let size = style.Muzzle * (0.32 + 0.38 * k)
            let gun bit point =
                if ship.LastLaserGuns &&& bit <> 0 then
                    pushEngineHalo scene position rotation point size (style.R*k) (style.G*k) (style.B*k)
                    let hot = k * k * 1.4
                    pushEngineHalo scene position rotation point (size * 0.42) (style.CoreR*hot) (style.CoreG*hot) (style.CoreB*hot)
            gun 1 ship.GunLeft
            gun 2 ship.GunRight
            if ship.IsDaaFrigate then
                gun 4 ShipHardpoints.daaGunLeft
                gun 8 ShipHardpoints.daaGunRight
            let center = position + Quat.rotateVec3 rotation ((ship.GunLeft + ship.GunRight) * 0.5)
            Lights.addPoint lights center.X center.Y center.Z (10.0 + style.Muzzle * 4.0) style.R style.G style.B (k * 1.1)

    if player.Alive then
        let flash = player.HitFlash
        let hull = if scene.Sortie.Role = CapitalFlight.Bomber then PlayerMeshes.bomberHull else PlayerMeshes.hulls.[scene.Fleet.Active]

        // In der Cockpit-Perspektive wird das eigene Aussenmodell ausgeblendet,
        // damit die Kamera nicht in die Rumpfnase schneidet.
        if scene.Camera.Mode = Chase then
            if scene.Sortie.Role <> CapitalFlight.Bomber then
                let tint = 1.0 + flash * 0.5
                InstanceBatch.push hullBatch playerPosition playerRotation Vec3.one tint tint tint (flash * 0.25)
                if not wraith then OutfitVisuals.push scene.Outfit scene.Fleet scene.Upgrades playerPosition playerRotation flash
                if scene.Trading && scene.Fleet.Active = 0 then
                    DeckCargo.iter scene.Cargo (fun bay commodity ->
                        let p = playerPosition + Quat.rotateVec3 playerRotation bay
                        InstanceBatch.push scene.DeckCargoBatches.[commodity] p playerRotation Vec3.one tint tint tint (flash*0.25))
                elif scene.Cargo.Freight.IsSome then
                    let job = scene.Cargo.Freight.Value
                    let mounts =
                        match scene.Fleet.Active with
                        | 1 -> DeckCargo.haulerMounts
                        | 3 -> DeckCargo.courierMounts
                        | ShipCatalog.Daa -> DeckCargo.daaMounts
                        | ShipCatalog.Raupe -> DeckCargo.raupeMounts
                        | ShipCatalog.Khar -> DeckCargo.kharMounts
                        | ShipCatalog.Zhir -> DeckCargo.zhirMounts
                        | ShipCatalog.Mhor -> DeckCargo.mhorMounts
                        | ShipCatalog.Skir -> DeckCargo.skirMounts
                        | ShipCatalog.Nesh -> DeckCargo.neshMounts
                        | ShipCatalog.Vrak -> DeckCargo.vrakMounts
                        | _ -> DeckCargo.escortMounts
                    let count = min mounts.Length (job.Tonnes / 4)
                    for i in 0 .. count - 1 do
                        let p = playerPosition + Quat.rotateVec3 playerRotation mounts.[i]
                        InstanceBatch.push scene.DeckCargoBatches.[DeckCargo.sealedIndex] p playerRotation Vec3.one tint tint tint (flash*0.25)

            if player.ShieldFlash > 0.01 then
                let sf = player.ShieldFlash
                let center = playerPosition + Quat.rotateVec3 playerRotation player.ObbCenter
                let shieldScale = playerShieldScale scene wraith
                InstanceBatch.push
                    scene.ShieldBatch
                    center
                    playerRotation
                    shieldScale
                    (0.18 * sf)
                    (0.72 * sf)
                    (1.45 * sf)
                    1.0
                Lights.addPoint lights center.X center.Y center.Z 15.0 0.24 0.76 1.0 (1.8 * sf)

        let thrust = if player.Controls.Brake then 0.0 else player.Controls.Throttle
        let courier = scene.Fleet.Kit = 1 && scene.Sortie.Role <> CapitalFlight.Bomber
        let length = (0.35 + (if courier then 2.15 else 1.5) * thrust + 3.4 * player.Boost) * flicker
        let glow = 0.35 + 0.65 * thrust + 0.9 * player.Boost
        let haloSize = 0.72 + player.Boost * 0.38
        // Die Bio-Antriebe brennen mit jedem Kit in ihrer Farbe: violett, jadegrün, bernsteinfarben, korallenrot, kaltweiß oder gallegelb.
        let bio, sprite, amber, coral = player.IsKhar, player.IsZhir, player.Mhor.IsSome, player.Skir.IsSome
        let pale, sour = player.Nesh.IsSome, player.Vrak.IsSome
        let haloR, haloG, haloB =
            if pale then 0.38 * glow, 0.48 * glow, 0.64 * glow
            elif sour then 0.50 * glow, 0.58 * glow, 0.06 * glow
            elif amber then 0.66 * glow, 0.28 * glow, 0.05 * glow
            elif coral then 0.68 * glow, 0.13 * glow, 0.08 * glow
            elif bio then 0.44 * glow, 0.09 * glow, 0.62 * glow
            elif sprite then 0.08 * glow, 0.58 * glow, 0.36 * glow
            elif courier then 0.68 * glow, 0.32 * glow, 0.08 * glow else 0.06 * glow, 0.26 * glow, 0.6 * glow
        // Pro Triebwerk ein breiter Mantel und ein schmaler heisser Kern
        let outerR, outerG, outerB =
            if pale then 0.60 * glow, 0.78 * glow, 1.02 * glow
            elif sour then 0.84 * glow, 0.94 * glow, 0.09 * glow
            elif amber then 1.05 * glow, 0.44 * glow, 0.07 * glow
            elif coral then 1.08 * glow, 0.20 * glow, 0.11 * glow
            elif bio then 0.70 * glow, 0.14 * glow, 0.98 * glow
            elif sprite then 0.12 * glow, 0.94 * glow, 0.56 * glow
            elif courier then 1.0 * glow, 0.48 * glow, 0.1 * glow else 0.10 * glow, 0.36 * glow, 0.95 * glow
        let coreR, coreG = if sour then 1.0 * glow, 1.0 * glow elif amber then 1.0 * glow, 0.80 * glow elif coral then 1.0 * glow, 0.66 * glow elif bio then 1.0 * glow, 0.62 * glow elif sprite then 0.62 * glow, 1.0 * glow else 0.75 * glow, 0.9 * glow
        let engines = if wraith then StealthWingMeshes.wraithDrives else hull.Engines
        let latched = scene.Rescue |> Option.exists SilexRescue.latched
        for nozzle, radius in (if latched then Array.empty else engines) do
            let size = radius / 0.34
            let plume = length * sqrt size
            pushEngineHalo scene playerPosition playerRotation nozzle (haloSize * size) haloR haloG haloB
            pushFlame scene playerPosition playerRotation nozzle plume radius outerR outerG outerB
            pushFlame scene playerPosition playerRotation nozzle (plume * 0.6) (radius * 0.5) coreR coreG glow

        // Triebwerkslicht: beleuchtet Heck und nahe Asteroiden
        let engine = playerPosition + Quat.rotateVec3 playerRotation (Vec3(0.0, 0.1, (fst engines.[0]).Z + 0.6))
        let lightR, lightG, lightB = if sour then 0.92, 1.0, 0.16 elif amber then 1.0, 0.56, 0.16 elif coral then 1.0, 0.30, 0.18 elif bio then 0.82, 0.34, 1.0 elif sprite then 0.30, 1.0, 0.68 elif courier then 1.0, 0.56, 0.18 else 0.35, 0.65, 1.0
        if not latched then
            Lights.addPoint lights engine.X engine.Y engine.Z 16.0 lightR lightG lightB (0.3 + 0.9 * thrust + 2.4 * player.Boost)

        // Positionslichter, nachglühende Düsen und Bremsdüsen des sichtbaren Rumpfs.
        if scene.Camera.Mode = Chase && not wraith then
            let braking = if player.Controls.Brake then min 1.0 (Vec3.length player.Velocity / 25.0) else 0.0
            ShipLife.push scene.EngineHaloBatch scene.ExhaustBatch scene.Camera.Rotation scene.Time hull playerPosition playerRotation (thrust + player.Boost) braking
            EngineTrails.player scene.Trails scene.GpuParticles player hull playerPosition playerRotation courier

    let eye = scene.Camera.Position
    let facing = scene.Camera.Rotation
    // Lichtpunkt, der mit der Entfernung mitwächst (Kern bleibt auch auf 300+ m einige Pixel
    // groß) und zur Kamera vorgezogen wird, damit die eigene Hülle ihn nicht anschneidet.
    let pushBeacon (point: Vec3) (size: float) (r: float) (g: float) (b: float) =
        let toEye = eye - point
        let distance = Vec3.length toEye
        let s = max size (min distance 1400.0 * 0.0095)
        let p = if distance > 1e-3 then point + toEye * (min (s * 0.7) (distance * 0.5) / distance) else point
        InstanceBatch.pushTRS scene.EngineHaloBatch p.X p.Y p.Z facing.X facing.Y facing.Z facing.W s s s r g b 1.0

    // Vor dem Angriff sind nur die abgestellten Rümpfe und ein einzelnes Arbeitslicht
    // sichtbar. Kein Feindkontakt im Radar, keine Abgasfahne und kein Ziel für Geschütze.
    if scene.Lookout >= 0 && scene.Phase = Salvaging && scene.Trading && tacticalFlight scene then
        let site = (Marauders.sites scene.Sector).[scene.Lookout]
        for i in 0 .. site.Roster.Length - 1 do
            let role, berth = site.Roster.[i], site.Berths.[i]
            let q = Quat.lookRotation ((currentSector scene).Outpost.Position - berth) Vec3.up
            InstanceBatch.push scene.EnemyBatches.[int role] berth q scene.EnemyScale 0.62 0.56 0.48 0.
            if i = 0 && scene.Time % 2.6 < 0.42 then
                let lamp = berth + Quat.rotateVec3 q ((EnemyProfiles.hull role).Beacon * scene.EnemyScale.X)
                pushBeacon lamp 0.45 1.5 0.77 0.19

    // Die feindliche Vrak-Ghulath: Rumpf, gallegelbe Triebwerke und Glut im Schlund, solange sie lädt.
    let pushHunter batch i (enemy: Ship) =
        let hull = PlayerMeshes.hulls.[ShipCatalog.Vrak]
        let position = Vec3.lerp enemy.PrevPosition enemy.Position alpha
        let rotation = Quat.slerp enemy.PrevRotation enemy.Rotation alpha
        let flash = enemy.HitFlash
        InstanceBatch.push batch position rotation Vec3.one (1.0 + flash) (1.0 + flash) (1.0 + flash) (flash * 0.4)
        if enemy.ShieldFlash > 0.01 then
            let sf = enemy.ShieldFlash
            let center = position + Quat.rotateVec3 rotation enemy.ObbCenter
            InstanceBatch.push scene.ShieldBatch center rotation (enemy.ObbHalf * 1.2) (0.95 * sf) (1.10 * sf) (0.22 * sf) 1.0
        let charge = scene.Brains.[i].WeaponCharge
        if charge > 0.0 then
            let size = 0.9 * (0.3 + 0.9 * charge) * (0.8 + 0.2 * sin (scene.Time * (14.0 + 34.0 * charge)))
            pushBeacon (position + Quat.rotateVec3 rotation ((enemy.GunLeft + enemy.GunRight) * 0.5)) size (1.7 * charge) (2.0 * charge) (0.2 * charge)
        let thrust = if enemy.Controls.Brake then 0.0 else enemy.Controls.Throttle
        let heat = 0.45 + 0.55 * thrust + 0.8 * enemy.Boost
        let reach = (0.6 + 1.5 * thrust + 2.6 * enemy.Boost) * flicker
        let far = min (Vec3.distance position eye) 1400.0 * 0.0055
        for nozzle, radius in hull.Engines do
            pushEngineHalo scene position rotation nozzle (max (radius * 2.6) far) (0.60 * heat) (0.68 * heat) (0.08 * heat)
            pushFlame scene position rotation nozzle (radius * 5.5 * reach) (radius * 1.3) (0.84 * heat) (0.94 * heat) (0.09 * heat)
            pushFlame scene position rotation nozzle (radius * 3.2 * reach) (radius * 0.7) heat heat (0.55 * heat)
        EngineTrails.hunter scene.Trails scene.GpuParticles i enemy hull position rotation eye
        let engine = position + Quat.rotateVec3 rotation (fst hull.Engines.[0])
        Lights.addPoint lights engine.X engine.Y engine.Z 16.0 0.92 1.0 0.16 (0.4 + 1.2 * thrust)
        let pulse = 0.85 + 0.15 * sin (scene.Time * 2.6 + float i * 1.7)
        pushBeacon (position + Quat.rotateVec3 rotation hull.Beacon) 0.4 (1.35 * pulse) (1.55 * pulse) (0.20 * pulse)

    for i in 0 .. world.Enemies.Length - 1 do
        let enemy = world.Enemies.[i]

        if enemy.Alive && enemy.Vrak.IsSome then
            if not (parked scene) then hunters |> Option.iter (fun batch -> pushHunter batch i enemy)
        elif enemy.Alive && scene.Rescue.IsNone then
            let position = Vec3.lerp enemy.PrevPosition enemy.Position alpha
            let rotation = Quat.slerp enemy.PrevRotation enemy.Rotation alpha
            let flash = enemy.HitFlash
            let brain = scene.Brains.[i]
            let profile = EnemyProfiles.profile brain.Role
            let corsair = if scene.Interception.IsSome then Some (EnemyProfiles.pirateShip brain.Role) else None
            let hull, batch =
                match corsair with
                | Some ship -> ship.Hull, scene.Traffic.Hulls.[int ship.Class]
                | None -> EnemyProfiles.hull brain.Role, scene.EnemyBatches.[int brain.Role]
            let size = scene.EnemyScale.X
            let at (point: Vec3) = position + Quat.rotateVec3 rotation (point * size)
            let training = FlightSchool.onRange scene.School.Step
            // Die Modelle tragen ihre Farben selbst; nur die Übungsdrohne bleibt ein Hologramm.
            // Bei lokalen Einsätzen tragen Piraten verwitterte Farben. Nox fliegt in Kartelllackierung.
            let pirate = pirateEncounter scene
            let marauder = EnemyProfiles.isMarauder brain.Role
            let tint = if training then Vec3(0.48,1.48,1.20) elif pirate && corsair.IsNone then Encounters.pirateTint i else Vec3.one
            let light = if corsair.IsSome then Vec3(1.38,0.36,0.08) elif training then Vec3(0.3,1.3,1.0) elif pirate then Encounters.pirateLight i profile.Tint else profile.Tint

            InstanceBatch.push
                batch
                position
                rotation
                scene.EnemyScale
                (tint.X + flash * 1.5)
                (tint.Y + flash * 1.5)
                (tint.Z + flash * 1.5)
                (flash * 0.6)

            if enemy.ShieldFlash > 0.01 then
                let sf = enemy.ShieldFlash
                let center = position + Quat.rotateVec3 rotation enemy.ObbCenter
                InstanceBatch.push
                    scene.ShieldBatch
                    center
                    rotation
                    (enemy.ObbHalf * 1.2)
                    (0.35 * sf)
                    (0.78 * sf)
                    (1.5 * sf)
                    1.0

            // Mündungsfeuer. Beim Aufladen glühen alle Rohre an; schwere Rollen werfen
            // zusätzlich Licht auf ihren Bug, damit die kommende Salve früh lesbar ist.
            let muzzle = hull.MuzzleSize * size
            let gunLeft = position + Quat.rotateVec3 rotation enemy.GunLeft
            let gunRight = position + Quat.rotateVec3 rotation enemy.GunRight
            let shot = CombatVfx.boltStyles.[CombatVfx.StyleEnemy + int brain.Role]
            if marauder then shotFlash enemy position rotation shot
            if not marauder && enemy.FireCooldown > enemy.FireInterval - 0.05 then
                pushBeacon gunLeft (muzzle * 1.3) 2.4 0.8 0.25
                pushBeacon gunRight (muzzle * 1.3) 2.4 0.8 0.25
                CombatLights.muzzle lights gunLeft gunRight muzzle (int brain.Role)
            elif brain.WeaponCharge > 0.0 then
                // Werte über 1 brennen den Kern zur festen Scheibe aus: auch auf Distanz ein greller Punkt.
                let charge = brain.WeaponCharge
                let pulse = 0.8 + 0.2 * sin (scene.Time * (14.0 + 34.0 * charge))
                let s = muzzle * (0.3 + 0.9 * charge) * pulse
                let r, g, b =
                    if marauder then shot.R * charge, shot.G * charge, shot.B * charge
                    else 2.4 * charge, 1.05 * charge, 0.22 * charge
                pushBeacon gunLeft s r g b
                pushBeacon gunRight s r g b
                for battery in hull.Batteries do
                    pushBeacon (at battery) s r g b
                if charge > 0.2 && (if marauder then brain.Role = EnemyRole.Clamp else brain.Role >= EnemyRole.Gunship) then
                    let bow = position + Quat.rotateVec3 rotation ((enemy.GunLeft + enemy.GunRight) * 0.5)
                    if marauder then Lights.addPoint lights bow.X bow.Y bow.Z (muzzle * 14.0) shot.R shot.G shot.B (1.5 * charge)
                    else Lights.addPoint lights bow.X bow.Y bow.Z (muzzle * 14.0) 1.0 0.7 0.3 (2.2 * charge)

            // Mehrere Triebwerke je Rolle; ab mittlerer Entfernung wachsen die Höfe mit,
            // damit das Heck als Lichtpunkt lesbar bleibt.
            let thrust = if enemy.Controls.Brake then 0.0 else enemy.Controls.Throttle
            let heat = 0.45 + 0.55 * thrust + 0.8 * enemy.Boost
            let reach = (0.6 + 1.5 * thrust + 2.6 * enemy.Boost) * flicker
            let far = min (Vec3.distance position eye) 1400.0 * 0.0055
            let mutable stern = Vec3.zero
            for nozzle, radius in hull.Engines do
                let n = nozzle * size
                let r = radius * size
                pushEngineHalo scene position rotation n (max (r * 2.6) far) (light.X * heat) (light.Y * heat * 0.55) (light.Z * heat * 0.45)
                pushFlame scene position rotation n (r * 5.5 * reach) (r * 2.1) (0.95 * heat) (0.32 * heat) (0.07 * heat)
                pushFlame scene position rotation n (r * 3.2 * reach) r heat (0.82 * heat) (0.52 * heat)
                stern <- stern + n
            EngineTrails.enemy scene.Trails scene.GpuParticles i enemy hull position rotation size eye
            let engine = position + Quat.rotateVec3 rotation (stern / float hull.Engines.Length)
            // Lights waehlt die wichtigsten Lichter selbst aus (LightSelection)
            Lights.addPoint lights engine.X engine.Y engine.Z (hull.Radius * size * 3.0) 1.0 0.45 0.15 (0.4 + 1.2 * thrust)

            // Positionslicht in Rollenfarbe (ruhiges Pulsieren), karminrote Doppelblitzer.
            let pulse = if pirate then Encounters.pirateFlicker scene.Time i else 0.85 + 0.15 * sin (scene.Time * 2.6 + float i * 1.7)
            pushBeacon (at hull.Beacon) ((0.35 + 0.15 * hull.MuzzleSize) * size) (light.X * pulse * 1.6) (light.Y * pulse * 1.6) (light.Z * pulse * 1.6)
            let blink = (scene.Time * 0.8 + float i * 0.37) % 1.0
            if marauder then
                // Alte Arbeitsleuchten mit unterschiedlich langen Schaltzyklen je Rumpf.
                if (scene.Time + float i * 0.56) % (1.3 + profile.ChargeTime) < 0.32 then
                    for strobe in hull.Strobes do
                        pushBeacon (at strobe) (0.36 * size) 1.55 0.85 0.28
            elif pirate then
                if Encounters.pirateStrobe scene.Time i then
                    for strobe in hull.Strobes do
                        pushBeacon (at strobe) (0.4 * size) (light.X * 1.2) (light.Y * 1.2) (light.Z * 1.2)
            elif blink < 0.07 || (blink > 0.14 && blink < 0.2) then
                for strobe in hull.Strobes do
                    pushBeacon (at strobe) (0.4 * size) 1.7 0.14 0.07

/// Uebernimmt die Explosionsblitze der Welt als Point Lights.
let internal pushFlashLights (scene: Scene) =
    let f = scene.World.Flashes
    let lights = scene.Renderer.Lights

    for i in 0 .. Flashes.Slots - 1 do
        let o = i * Flashes.Stride
        let intensity = float f.[o + 7]

        if intensity > 0.0 then
            Lights.addPoint
                lights
                (float f.[o])
                (float f.[o + 1])
                (float f.[o + 2])
                (float f.[o + 3])
                (float f.[o + 4])
                (float f.[o + 5])
                (float f.[o + 6])
                intensity

    // Docksburg: dynamische WebGL-Punktlichter für Triebwerkstest, Stapellauf,
    // Schweißbögen, Waschanlage, Richtstrahl, Zählhof-Scanner & Dock 00.
    if scene.Trading && scene.Sector = KeplerLayout.sector then
        let t = scene.World.Time
        let pt (p: Vec3) rad r g b inten = Lights.addPoint lights p.X p.Y p.Z rad r g b inten
        match KeplerCycle.teststandState t with
        | 1 -> pt (KeplerLayout.teststand09 + Vec3(50., 0., 0.)) 220. 1.0 0.44 0.12 (1.2 + 0.6 * abs (sin (t * 10.)))
        | 2 -> pt (KeplerLayout.teststand09 + Vec3(140., 0., 0.)) 420. 1.0 0.62 0.22 2.8
        | _ -> ()
        match KeplerCycle.launchHullPos t with
        | Some (hp, isManual, _) ->
            let r, g, b = if isManual then 1.0, 0.82, 0.35 else 0.32, 0.88, 1.0
            pt (hp + Vec3(0., 0., 135.)) 340. r g b 2.4
        | None -> ()
        if KeplerCycle.phase t = KeplerPhase.Schweissfenster || KeplerCycle.isWeldStorm t then
            let f0 = max 0.0 (sin (t * 23.0) * sin (t * 17.3))
            if f0 > 0.2 then pt KeplerLayout.k0412 260. 0.72 0.92 1.0 (2.2 * f0)
            let f1 = max 0.0 (sin (t * 23.0 + 2.1) * sin (t * 17.3 + 1.0))
            if f1 > 0.2 then pt KeplerLayout.jahrnull 260. 0.72 0.92 1.0 (2.2 * f1)
        pt KeplerLayout.klarspueler 175. 0.16 0.88 1.0 1.4
        if not (KeplerCycle.isBlackout t) && not (KeplerRules.hasFlag KeplerRules.BitZaehlhof) then
            for c in KeplerCycle.zaehlhofScanners t do pt c 195. 1.0 0.14 0.10 1.7
        if KeplerCycle.Dock00Lit || KeplerCycle.glintIntensity t > 0.2 then
            pt KeplerLayout.dock00 155. 1.0 0.74 0.32 (if KeplerCycle.Dock00Lit then 1.6 else 0.9)
        // Punktlichter für Signal-Kran Ruhrmark, Druckprobe 11 & Waagschale 07
        pt (KeplerLayout.ruhrmark + Vec3(0., 126., 0.)) 320. 0.88 0.96 1.0 1.8
        let dp = KeplerCycle.druckprobeState (KeplerRules.hasWunder KeplerRules.WunderDruckprobe) t
        if dp = 0 then pt KeplerLayout.druckprobe11 260. 0.16 0.92 1.0 2.0
        elif dp = 2 then pt KeplerLayout.druckprobe11 220. 1.0 0.14 0.10 1.6
        if KeplerCycle.waagschaleBalanced (KeplerRules.hasFlag KeplerRules.BitWaagschale) t then
            pt (KeplerLayout.waagschale07 + Vec3(0., 52., 0.)) 240. 0.20 1.0 0.56 1.7
    // Nordermünd: luxuriöse HDR-Punktlichter (Platin/Gold, Glas-Kaispitze, Binnenbecken, Sperrwerk, Dunkles Lot)
    if scene.Trading && scene.Sector = NordermuendLayout.sector then
        let t = scene.World.Time
        let pt (p: Vec3) rad r g b inten = Lights.addPoint lights p.X p.Y p.Z rad r g b inten
        pt (NordermuendLayout.kaispitze + Vec3(0., 88., 0.)) 420. 1.0 0.88 0.62 2.4
        pt (NordermuendLayout.binnenbecken + Vec3(0., 45., 0.)) 480. 1.0 0.86 0.58 2.2
        pt (NordermuendLayout.nordmark + Vec3(0., 165., 0.)) 360. 1.0 0.74 0.34 2.0
        pt (NordermuendLayout.kontorEins + Vec3(-120., 40., 140.)) 340. 0.92 0.76 0.52 1.7
        pt (NordermuendLayout.reiherstieg + Vec3(NordermuendLayout.craneX (NordermuendCycle.craneBay t), 42., 70.)) 280. 1.0 0.60 0.14 2.1
        if NordermuendRules.hasFlag NordermuendRules.BitAltonaLit then
            pt (NordermuendLayout.altona + Vec3(0., 130., 0.)) 380. 1.0 0.84 0.44 2.6
        if NordermuendRules.hasFlag NordermuendRules.BitRuhefeldLit then
            pt (NordermuendLayout.ruhefeld + Vec3(0., 28., 0.)) 240. 0.94 0.94 1.0 1.8
        let isWarn, isHit, wavePos = NordermuendCycle.surgeWave t
        if isHit then pt wavePos 520. 0.42 0.78 1.0 2.8
        elif isWarn then pt wavePos 360. 1.0 0.24 0.12 (1.5 + 0.6 * abs (sin (t * 10.0)))
        if NordermuendCycle.dunklesLotActive t then
            pt (NordermuendCycle.dunklesLotPos t + Vec3(0., 24., 0.)) 240. 0.72 0.28 1.2 2.4
    // Münsterwall: warmes Sandstein-, Messing- und Glasgarten-Licht
    if scene.Trading && scene.Sector = MuensterwallLayout.sector then
        let t = scene.World.Time
        let pt (p: Vec3) rad r g b inten = Lights.addPoint lights p.X p.Y p.Z rad r g b inten
        pt (MuensterwallLayout.port + Vec3(-94., 52., -36.)) 158. 1.0 0.73 0.39 1.7
        pt (MuensterwallLayout.port + Vec3(100., 85., -68.)) 120. 0.45 0.91 0.77 1.5
        pt (MuensterwallLayout.prinzipal + Vec3(0., 24., 0.)) 440. 1.0 0.80 0.44 2.1
        pt (MuensterwallLayout.uhrwerk + Vec3(0., 120., 0.)) 380. 1.0 0.84 0.46 2.0
        pt (MuensterwallLayout.friedenshalle + Vec3(0., 40., 40.)) 280. 1.0 0.88 0.56 1.8
        pt (MuensterwallLayout.akademie + Vec3(0., 68., 0.)) 360. 0.62 0.96 0.66 1.8
        pt (MuensterwallLayout.tuermer + Vec3(0., 250., 0.)) 320. 1.0 0.64 0.22 (if MuensterwallCycle.phase t = WeatherPhase.Aufzug then 2.4 else 1.5)
        if MuensterwallRules.hasFlag MuensterwallRules.BitZwingerLit then
            pt (MuensterwallLayout.zwinger + Vec3(0., 42., 0.)) 240. 0.96 0.94 0.86 1.8
        if MuensterwallCycle.silentPodActive t then
            pt (MuensterwallCycle.silentPodPos t) 220. 0.20 0.92 1.0 2.3

/// Spieler und Späher teilen Modell und Beleuchtung. Ausstoß, Zündung und
/// Marschflug folgen der Simulationszeit, auch bei einer Pause mitten im Start.
let internal pushMissile (scene: Scene) alpha (m: HomingMissile) target =
    if m.Alive then
        let profile = m.Profile
        let look = profile.Appearance
        let pos = Vec3.lerp m.PrevPosition m.Position alpha
        let q = Quat.slerp m.PrevRotation m.Rotation alpha
        let tint, c = look.Tint, look.Exhaust
        InstanceBatch.push scene.MissileBatch pos q look.Scale tint.X tint.Y tint.Z 0.22
        match m.Decoy with
        | Some point -> InstanceBatch.push scene.GlowBatch point scene.Camera.Rotation (Vec3.one * 2.4) 1.6 1.1 0.38 1.0
        | None -> ()
        let burn = m.Age - (1.0-alpha)*PhysicsStep - profile.LaunchDelay
        if burn > 0.0 then
            let jet = MissileVisuals.steering m
            let power = Vec3.length jet
            if power > 0.0 then
                let axis = jet / power
                let vent = pos + Quat.forward q * (0.53*look.Scale.Z) + axis*(0.15*look.Scale.X)
                InstanceBatch.push scene.VfxStreakBatch (vent+jet*0.41) (Quat.lookRotation jet (Quat.forward q))
                    (Vec3(0.13,0.13,0.82*power)) 0.54 1.54 2.2 1.0
                InstanceBatch.push scene.GlowBatch vent scene.Camera.Rotation (Vec3.one*0.39) (0.4*power) power (1.9*power) 1.0
            let close = if m.Decoy.IsSome then 0.0 else MissileVisuals.approach pos target
            if close > 0.0 then
                let tip = pos + Quat.forward q * (1.12*look.Scale.Z)
                let k = close*close*(0.84 + 0.16*sin (burn*48.0))
                InstanceBatch.push scene.GlowBatch tip scene.Camera.Rotation (Vec3.one*(0.38+0.91*k)) (2.1*k) (0.58*k) (0.12*k) 1.0
            let nozzle = Vec3(0.0,0.0,MissileVisuals.Nozzle * look.Scale.Z)
            let ignition = exp (-burn*17.0)
            let thrust = min 1.0 (burn*40.0) * (1.0 + 0.60*ignition + 0.055*sin (burn*86.0))
            let length = look.FlameLength * thrust
            pushFlame scene pos q nozzle length (0.50*look.Scale.X) c.X c.Y c.Z
            pushFlame scene pos q nozzle (length*0.52) (0.21*look.Scale.X) 1.5 1.45 1.25
            let halo = (0.85 + min 2.4 (Vec3.distance scene.Camera.Position pos * 0.009)) * thrust
            pushEngineHalo scene pos q nozzle halo (c.X+0.2) (c.Y+0.2) (c.Z+0.2)
            let light = pos + Quat.rotateVec3 q (nozzle + Vec3.unitZ * 0.55)
            Lights.addPoint scene.Renderer.Lights light.X light.Y light.Z (6.0+ignition*12.0) c.X c.Y c.Z (thrust*1.6)

let internal pushWingman (view: Scene) (wing: Wingman.State) alpha =
    let ocelot = view.Trading && Crew.fliesOcelot view.Crew
    let batch = if ocelot then view.Ocelot.Value else view.HullBatches.[2].Value
    let engines =
        if not ocelot then PlayerMeshes.hulls.[2].Engines
        elif view.Rescue |> Option.exists (fun s -> s.Phase = SilexRescue.Home && s.Time >= 12.) then Array.empty
        else AetherWingMeshes.ocelotDrives
    let shared = obj.ReferenceEquals(batch, playerBatch view)
    if not shared then InstanceBatch.clear batch
    let mate = wing.Ship
    if mate.Alive && (view.World.Player.Alive || view.Camera.Mode = Chase) then
        let p = Vec3.lerp mate.PrevPosition mate.Position alpha
        let q = Quat.slerp mate.PrevRotation mate.Rotation alpha
        let flash = mate.HitFlash
        if ocelot then InstanceBatch.push batch p q Vec3.one (1.+flash) (1.+flash) (1.+flash) (flash*0.35)
        else InstanceBatch.push batch p q Vec3.one (0.6+flash) (1.3+flash) (1.08+flash) (flash*0.35)
        for nozzle, radius in engines do
            let length = 0.5+1.6*mate.Controls.Throttle+3.4*mate.Boost
            if ocelot then
                pushEngineHalo view p q nozzle (2.4*radius) 0.6 0.35 1.3
                pushFlame view p q nozzle length radius 0.52 0.35 1.5
            else
                pushEngineHalo view p q nozzle (2.4*radius) 0.1 1.15 0.65
                pushFlame view p q nozzle length radius 0.1 1.3 0.8
        if mate.ShieldFlash > 0.01 then
            let f = mate.ShieldFlash
            InstanceBatch.push view.ShieldBatch (p+Quat.rotateVec3 q mate.ObbCenter) q (mate.ObbHalf*1.2) (0.2*f) (1.4*f) (0.9*f) 1.0
    if shared then None else Some batch

let internal pushDuelMissiles (view: Scene) (weapons: DuelWeapons.State) alpha =
    InstanceBatch.clear view.MissileBatch
    for m in weapons.Rack.Missiles do
        if m.Alive then pushMissile view alpha m (Array.tryItem m.Target view.World.Enemies)
    for l in weapons.Launchers do
        let target =
            if l.Shot.Diverted then None
            elif l.Shot.Victim = Team.Player then Some view.World.Player
            else view.World.Wingman
        pushMissile view alpha l.Shot.Body target
        if l.Shot.Body.Alive && l.Shot.Diverted then
            InstanceBatch.push view.GlowBatch l.Shot.Decoy view.Camera.Rotation (Vec3(2.4,2.4,2.4)) 1.6 1.1 0.38 1.0

let internal pushEquipmentAndMinerals (scene: Scene) (position: Vec3) (rotation: Quat) alpha =
    InstanceBatch.clear scene.CrystalBatch
    InstanceBatch.clear scene.TurretBaseBatch
    InstanceBatch.clear scene.TurretBatch
    pushDuelMissiles scene scene.Squadron.Weapons alpha
    let crystal (point: Vec3) (size: float) (kind: int) (angle: float) =
        let tint =
            match kind with
            | 2 -> Vec3(1.7, 0.95, 0.15)
            | 3 -> Vec3(1.5, 0.55, 1.7)
            | 4 -> Vec3(0.85, 0.94, 1.06)
            | 5 -> Vec3(1.85, 0.62, 0.12)
            | 6 -> Vec3(1.55, 0.84, 0.24)
            | _ -> Vec3(0.14, 1.2, 1.4)
        InstanceBatch.push scene.CrystalBatch point (Quat.fromAxisAngle Vec3.unitY angle) (Vec3(size,size,size)) tint.X tint.Y tint.Z 0.35
    // Nur bereits freigelegte Mineralien darstellen. Der Erzvorrat eines noch
    // ungetroffenen Asteroiden beeinflusst weder Geometrie noch Farbe oder Licht.
    for pickup in scene.Pickups do
        let size =
            match pickup.Kind with
            | 2 -> 1.3
            | 4 -> 1.1
            | 5 -> 1.35
            | 6 -> 1.05
            | _ -> 1.0
        crystal pickup.Position size pickup.Kind (scene.Time * 1.2 + pickup.Life)
        if Vec3.distanceSq position pickup.Position < 40000.0 then
            let p = pickup.Position
            let glow =
                match pickup.Kind with
                | 2 -> Vec3(0.27, 0.17, 0.04)
                | 3 -> Vec3(0.22, 0.08, 0.28)
                | 4 -> Vec3(0.14, 0.17, 0.22)
                | 5 -> Vec3(0.34, 0.12, 0.03)
                | 6 -> Vec3(0.24, 0.14, 0.04)
                | _ -> Vec3(0.04, 0.22, 0.22)
            InstanceBatch.push scene.GlowBatch p scene.Camera.Rotation (Vec3(4.0,4.0,4.0)) glow.X glow.Y glow.Z 1.0
    let pushTurret socket (turret: AutoTurret) =
        let mount = position + Quat.rotateVec3 rotation socket
        let scale = Turret.headScale scene.World.Player
        let head = mount - Quat.forward turret.Rotation * (turret.Flash * 0.09 * scale)
        InstanceBatch.push scene.TurretBaseBatch mount rotation (Vec3(scale,1.0,scale)) 1.0 1.0 1.0 0.0
        InstanceBatch.push scene.TurretBatch head turret.Rotation (Vec3.one*scale) 1.0 1.0 1.0 0.0
        if turret.Flash > 0.0 then
            let gun = if turret.LastBarrel = 0 then ShipHardpoints.turretGunLeft else ShipHardpoints.turretGunRight
            let flash = turret.Flash
            pushEngineHalo scene head turret.Rotation (gun*scale) (scale*(0.28 + flash * 0.25)) (0.15 * flash) (1.5 * flash) (1.8 * flash)
    let player = scene.World.Player
    if player.Alive && scene.Sortie.Role <> CapitalFlight.Bomber then
        if scene.Wallet.TurretOwned then pushTurret (Turret.mountFor player) scene.Turret
        if scene.DaaTurrets.Length > 0 && scene.Camera.Mode = Chase then
            Array.iter2 pushTurret (ShipCatalog.turretMounts scene.Fleet.Active) scene.DaaTurrets

    LandmarkMeshes.pushLights scene.Landmarks (sectorIndex scene) scene.Time scene.Renderer.Lights scene.EngineHaloBatch scene.Camera.Rotation
    match sightModels with
    | Some sights when scene.Trading ->
        SectorSights.pushLights sights (sectorIndex scene) scene.Time scene.Renderer.Lights scene.Camera.Rotation scene.World.Player.Position
        match DriftStream.orbit (sectorIndex scene), scene.DriftCentre with
        | Some orbit, Some centre -> SectorSights.pushDrift sights orbit centre scene.Time scene.Camera.Rotation scene.World.Player.Position
        | _ -> ()
        let sending (site: WreckSite) =
            WreckFields.hasLoot (WreckFields.remaining scene.WreckSalvage site) && WreckVoices.state site.Stock.Id = Sending
        SectorSights.pushWrecks sights (WreckFields.forSector (sectorIndex scene)) sending scene.Time scene.Renderer.Lights scene.Camera.Rotation scene.World.Player.Position
    | _ -> ()
