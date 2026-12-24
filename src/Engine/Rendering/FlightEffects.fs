module SpaceEngine.FlightEffects

open SpaceEngine.SceneState
open SpaceEngine.FlightState
open SpaceEngine.MissionFlow

// -------------------------------------------------------------------------------------
//  Darstellung
// -------------------------------------------------------------------------------------

let internal simulatorBatch (scene: Scene) hull =
    if hull = DuelFlight.WraithHull then scene.SimulatorWraith.Value
    else scene.HullBatches.[hull].Value

/// Stapel der feindlichen Vrak-Ghulath im Jägertraining. Sie trägt den Rumpf aus der Werft, nicht
/// das Modell der Späherrolle. Fliegt der Spieler selbst eine, ist es derselbe Stapel.
let internal hunterBatch (scene: Scene) =
    match scene.Training with
    | Some duel when Duel.hunted duel -> Some (simulatorBatch scene ShipCatalog.Vrak)
    | _ -> None

/// In der Auswahl steht nur das eigene Schiff im Bild.
let internal parked (scene: Scene) =
    match scene.Training with
    | Some duel -> duel.Phase = Duel.Briefing
    | None -> false

/// Prüft die Hüllkugel an derselben interpolierten Position, die das Mesh erhält.
let internal pushAsteroids (scene: Scene) (batches: InstanceBatch[]) (backstep: float) =
    let field = scene.World.Asteroids
    let a = field.Data
    let time = scene.World.Time - backstep
    let distance = scene.Graphics.Preset.SmallObjectDistance
    let eye = scene.Camera.Position

    for batch in batches do InstanceBatch.clear batch

    for i in 0 .. field.Count - 1 do
        let o = i * AsteroidField.Stride
        let radius = float a.[o + 6]
        let x = float a.[o] - float a.[o + 3] * backstep
        let y = float a.[o + 1] - float a.[o + 4] * backstep
        let z = float a.[o + 2] - float a.[o + 5] * backstep
        let inRange =
            if distance = infinity then true
            else
                let dx, dy, dz = x - eye.X, y - eye.Y, z - eye.Z
                // Große Brocken bleiben auch auf niedrigen Stufen weit sichtbar, sonst verschwinden ferne Felder.
                let limit = distance * max 1.0 (radius / 10.0) + radius
                dx * dx + dy * dy + dz * dz <= limit * limit
        // Der Riesenbrocken hat sein eigenes Modell (SectorSights) und wird hier nicht gezeichnet.
        if radius < 150.0 && inRange && Frustum.intersectsSphere scene.AsteroidFrustum x y z radius then
            let half = (float a.[o + 11] + time * float a.[o + 10]) * 0.5
            let s = sin half
            InstanceBatch.pushTRS
                batches.[AsteroidMeshes.variant (int field.Variant.[i]) (float a.[o + 7])]
                x y z
                (float a.[o + 7] * s)
                (float a.[o + 8] * s)
                (float a.[o + 9] * s)
                (cos half)
                radius radius radius
                (float a.[o + 12])
                (float a.[o + 13])
                (float a.[o + 14])
                0.0

/// Alle Laser-Bolts in einem Draw-Call: farbiger Saum plus heller Kern je Bolt
/// (Aussehen je Quelle aus CombatVfx). Jeder Bolt bekommt zusaetzlich einen Lichthof
/// im Glow-Batch - von hinten gesehen waere er sonst nur ein Punkt - und in den
/// ersten Millisekunden einen Muendungsstern am Rohr.
/// Muss NACH pushParticles laufen (das leert den Glow-Batch).
let internal pushLasers (scene: Scene) (backstep: float) mounts =
    let pool = scene.World.Lasers
    let d = pool.Data
    let cameraRotation = scene.Camera.Rotation
    let cx = cameraRotation.X
    let cy = cameraRotation.Y
    let cz = cameraRotation.Z
    let cw = cameraRotation.W
    let overdrive = scene.World.Player.Overdrive > 0.0
    let focus = scene.Fleet.Kit = 2 && scene.Sortie.Role <> CapitalFlight.Bomber
    let glow = scene.GlowBatch
    let pirates = pirateEncounter scene
    InstanceBatch.clear scene.LaserBatch
    WeaponVisuals.each InstanceBatch.clear scene.Hardware
    InstanceBatch.clear scene.Hardware.Column
    let particles = scene.World.Particles
    let fx: WeaponVisuals.Frame =
        { Streaks = scene.VfxStreakBatch; Rings = scene.VfxRingBatch; Glow = glow
          Eye = scene.Camera.Position; View = cameraRotation; Lights = scene.Renderer.Lights
          Now = scene.World.Time - backstep
          Detail = CombatVfx.trailsAllowed particles.Count particles.Capacity }
    let shipMuzzles = Option.isSome mounts
    match mounts with
    | Some (position, rotation, alpha) ->
        let visible = scene.Camera.Mode = Chase && scene.Sortie.Role <> CapitalFlight.Bomber
        let large = scene.Fleet.Active = ShipCatalog.Daa || scene.Fleet.Active = ShipCatalog.Raupe
        WeaponVisuals.mounts fx scene.World.Player position rotation scene.Outfit visible large (visible && scene.Upgrades.[0] > 0)
        let weapons = match scene.Training with Some duel -> duel.Weapons | None -> scene.Squadron.Weapons
        if large || scene.World.Player.Mhor.IsSome then
            WeaponVisuals.defense fx scene.Hardware scene.World.Player position rotation visible weapons.Defense
        if visible && scene.World.Player.Alive && Ship.throwsBlades scene.World.Player then
            WeaponVisuals.blades scene.Hardware position rotation (Physics.heldBlades scene.World scene.World.Player -1)
        if scene.Camera.Mode = Cockpit then WeaponVisuals.canopy scene.Renderer scene.World.Player fx.Now
        for i in 0 .. scene.World.Enemies.Length-1 do
            let target = scene.World.Enemies.[i]
            if target.Vrak.IsSome then
                // Ohne Rohr, nur mit Glut im Schlund. Der gewachsene Rumpf ist zu fein, um für jeden
                // Treffer das nächste Dreieck zu suchen: Die Glut sitzt dicht unter der Trefferbox.
                if target.Alive && not (parked scene) then
                    WeaponVisuals.mounts fx target (Vec3.lerp target.PrevPosition target.Position alpha) (Quat.slerp target.PrevRotation target.Rotation alpha) scene.Outfit true false false
                    for hit in target.WeaponFx.Contacts do
                        if hit.Surface.IsNone then hit.Surface <- Some (target.ObbCenter + (hit.Local - target.ObbCenter) * 0.8)
                    WeaponVisuals.contacts fx target alpha scene.EnemySurfaces.[int EnemyRole.Scout] 1.0
            elif target.WeaponFx.Contacts.Count > 0 then
                let role = scene.Brains.[i].Role
                let mesh =
                    if scene.Interception.IsSome && target.Alive then Traffic.models.[int (EnemyProfiles.pirateShip role).Class].Mesh ()
                    else scene.EnemySurfaces.[int role]
                WeaponVisuals.contacts fx target alpha mesh scene.EnemyScale.X
    | None -> ()

    // Ein leeres Schiff behält das Modell der Beute. Rümpfe aus der Werft gibt es nur in den Simulatoren.
    let husk skin =
        if skin < 0 then None
        elif skin >= VrakSystems.YardSkin then Some (simulatorBatch scene (VrakSystems.yardHull skin), 1.0)
        elif skin >= VrakSystems.NoxSkin then Array.tryItem (skin - VrakSystems.NoxSkin) scene.Traffic.Hulls |> Option.map (fun batch -> batch, scene.EnemyScale.X)
        else Array.tryItem skin scene.EnemyBatches |> Option.map (fun batch -> batch, scene.EnemyScale.X)

    // Fregatte, Zehrer, Netzwerferin und Raubwanze bringen ihre Organe mit, gleich auf welcher Seite sie stehen.
    let alpha = 1.0 - backstep / PhysicsStep
    let organs (ship: Ship) =
        if ship.Mhor.IsSome || ship.Skir.IsSome || ship.Nesh.IsSome || ship.Vrak.IsSome then
            let draw position rotation outside =
                WeaponVisuals.mother fx scene.Hardware ship position rotation alpha outside
                WeaponVisuals.stinger fx scene.Hardware ship position rotation alpha outside
                WeaponVisuals.weaver fx scene.Hardware ship position rotation alpha outside
                WeaponVisuals.sucker fx scene.Hardware ship position rotation alpha outside husk
            match mounts with
            | Some (position, rotation, _) when obj.ReferenceEquals(ship, scene.World.Player) ->
                draw position rotation (scene.Camera.Mode = Chase && scene.Sortie.Role <> CapitalFlight.Bomber)
            | _ ->
                draw (Vec3.lerp ship.PrevPosition ship.Position alpha) (Quat.slerp ship.PrevRotation ship.Rotation alpha) true
    organs scene.World.Player
    scene.World.Wingman |> Option.iter organs
    if not (parked scene) then
        for ship in scene.World.Enemies do organs ship

    // Dornen, Kokon und Nähte hängen an der Beute, auch am eigenen Schiff.
    let place (ship: Ship) =
        match mounts with
        | Some (position, rotation, _) when obj.ReferenceEquals(ship, scene.World.Player) -> struct (position, rotation)
        | _ -> struct (Vec3.lerp ship.PrevPosition ship.Position alpha, Quat.slerp ship.PrevRotation ship.Rotation alpha)
    let wrapped (ship: Ship) =
        let struct (position, rotation) = place ship
        WeaponVisuals.webbed fx scene.Hardware ship position rotation
        WeaponVisuals.soaked fx scene.Hardware ship position rotation
    let sewn (a: Ship) (b: Ship) =
        if a.Alive && b.Alive && a.Web.Group <> 0 && a.Web.Group = b.Web.Group then
            let struct (pa, _) = place a
            let struct (pb, _) = place b
            WeaponVisuals.seam fx scene.Hardware a pa b pb
    wrapped scene.World.Player
    scene.World.Wingman |> Option.iter (fun wing ->
        wrapped wing
        sewn scene.World.Player wing)
    let enemies = scene.World.Enemies
    for i in 0 .. enemies.Length - 1 do
        wrapped enemies.[i]
        if enemies.[i].Web.Group <> 0 then
            // Vom Ersten aus sternförmig: ein Faden je Schiff statt jeder mit jedem.
            let first = enemies |> Array.findIndex (fun ship -> ship.Alive && ship.Web.Group = enemies.[i].Web.Group || obj.ReferenceEquals(ship, enemies.[i]))
            if first <> i then sewn enemies.[first] enemies.[i]

    for i in 0 .. pool.Count - 1 do
      if pool.Leg.[i] <> 0uy then
        let o = i * LaserPool.Stride
        let velocity = Vec3(float d.[o + 3], float d.[o + 4], float d.[o + 5])
        let p = Vec3(float d.[o], float d.[o + 1], float d.[o + 2]) - velocity * backstep
        // Klingen entfalten sich auf den ersten Metern und falten sich vor dem Fang wieder ein.
        let away =
            match Physics.thrower scene.World (int pool.Owner.[i]) with
            | ValueSome ship -> Vec3.distance p ship.Position
            | ValueNone -> 60.0
        let homeward = pool.Leg.[i] = ZhirSystems.Homeward
        let grown = max 0.0 (min 1.0 ((away - (if homeward then 7.0 else 3.0)) / 22.0))
        let turn = Quat(float d.[o + 6], float d.[o + 7], float d.[o + 8], float d.[o + 9])
        WeaponVisuals.sickle fx scene.Hardware p velocity turn homeward grown (float d.[o + 11] + float (i % 2) * 1.9)
      elif int pool.ShotEffect.[i] = CombatVfx.ThornEffect then
        let o = i * LaserPool.Stride
        let velocity = Vec3(float d.[o + 3], float d.[o + 4], float d.[o + 5])
        let p = Vec3(float d.[o], float d.[o + 1], float d.[o + 2]) - velocity * backstep
        let age = NeshSystems.reach / (Combat.LaserSpeed * NeshSystems.thornSpeed) - float d.[o + 10]
        WeaponVisuals.thorn fx scene.Hardware p velocity (max 0.0 (age - backstep))
      elif int pool.ShotEffect.[i] = CombatVfx.SpitEffect then
        let o = i * LaserPool.Stride
        let velocity = Vec3(float d.[o + 3], float d.[o + 4], float d.[o + 5])
        let p = Vec3(float d.[o], float d.[o + 1], float d.[o + 2]) - velocity * backstep
        let age = VrakSystems.reach / (Combat.LaserSpeed * VrakSystems.spitSpeed) - float d.[o + 10]
        WeaponVisuals.spit fx scene.Hardware ((scene.World.Time - age) * 7.31) p velocity (max 0.0 (age - backstep))
      else
        let o = i * LaserPool.Stride
        let owner = int pool.Owner.[i]
        let slot = owner - CombatVfx.OwnerEnemySlot
        let role = if slot >= 0 && slot < scene.Brains.Length then int scene.Brains.[slot].Role else 0
        let team = int pool.Team.[i]
        let effect = int pool.ShotEffect.[i]
        let style = CombatVfx.styleOf owner (team <> int Team.Enemy) overdrive focus role effect
        let enemyRole = enum<EnemyRole> role
        let look =
            match enemyRole with
            | EnemyRole.Splinter -> CombatVfx.LookTracer
            | EnemyRole.Mule -> CombatVfx.LookFlicker
            | EnemyRole.Clamp -> CombatVfx.LookSlug
            | _ -> CombatVfx.lookOf owner (team = int Team.Wingman) (team = int Team.Enemy) pirates effect
        let mounted = owner = CombatVfx.OwnerPlayer || EnemyProfiles.isMarauder enemyRole || look = CombatVfx.LookDiamond
        let vx = float d.[o + 3]
        let vy = float d.[o + 4]
        let vz = float d.[o + 5]
        let speed = System.Math.Max(1.0, sqrt (vx * vx + vy * vy + vz * vz))
        let age = Combat.LaserLife - float d.[o + 10]
        // Flugzeit zum Zeichenzeitpunkt: Die Darstellung liegt `backstep` hinter der Simulation.
        let flown = System.Math.Max(0.0, age - backstep)
        let x = float d.[o] - vx * backstep
        let y = float d.[o + 1] - vy * backstep
        let z = float d.[o + 2] - vz * backstep
        // Spreizung, Vorhalt und Eigengeschwindigkeit ändern die tatsächliche
        // Schussachse. Auch der Schweif folgt exakt der geflogenen Strecke.
        let qx, qy, qz, qw =
            if mounted then
                let w = speed - vz
                let n = sqrt (vx*vx + vy*vy + w*w)
                if n > 1e-6 then vy/n, -vx/n, 0.0, w/n else 0.0, 1.0, 0.0, 0.0
            else float d.[o+6], float d.[o+7], float d.[o+8], float d.[o+9]
        let thickness = style.Thickness
        // Die Spitze trifft am physikalischen Ort. Auch die 60-m-Railspur wächst
        // erst hinter ihr, statt schon beim Feuern durch nahe Ziele zu ragen.
        let length = if mounted then CombatVfx.trailLength look style.Length (speed * flown) else style.Length
        let shift = if mounted then -0.5 * length / speed else 0.0
        // Der Pool tauscht beim Treffer Slots. Abschusszeit und Schütze bleiben stabil.
        let seed = (scene.World.Time - age) * 7.31 + float owner * 0.618

        // Form und Verhalten nach Fraktion und Waffe (CombatVfx.Look*); `lit` skaliert Lichthof und Muendungsstern.
        let lit =
            if look = CombatVfx.LookDiamond then
                let tracer = int (round ((scene.World.Time-age)/0.075)) % 3 = 0
                WeaponVisuals.diamond fx scene.Hardware (Vec3(x,y,z)) (Vec3(vx,vy,vz)) (speed*flown) 1.0 tracer
                0.0
            else
                BoltVisuals.push scene.LaserBatch look seed fx.Now (x + vx * shift) (y + vy * shift) (z + vz * shift)
                    qx qy qz qw length thickness style.R style.G style.B style.CoreR style.CoreG style.CoreB
        if look = CombatVfx.LookOrb || look = CombatVfx.LookPulse || look = CombatVfx.LookNeedle then
            WeaponVisuals.projectile fx look seed (Vec3(x,y,z)) (Vec3(vx,vy,vz)) length flown
            if look = CombatVfx.LookOrb && fx.Detail then
                let center = Vec3(x + vx*shift,y + vy*shift,z + vz*shift)
                WeaponVisuals.refraction scene.Renderer scene.Camera center (fx.Now*23.0+seed)

        // Lichthof am Kopf des Bolts
        let head = shift + length * (if look = CombatVfx.LookOrb then 0.08 else 0.32) / speed
        let halo = style.Halo
        // Zwei Plasmakugeln nebeneinander sollen auch im Bloom getrennte Kerne behalten.
        let hk = (if look = CombatVfx.LookOrb then 0.26 elif look = CombatVfx.LookPellets then 0.48 else 0.75) * lit
        if lit > 0.0 then
            InstanceBatch.pushTRS glow (x + vx * head) (y + vy * head) (z + vz * head) cx cy cz cw halo halo halo (style.R * hk) (style.G * hk) (style.B * hk) 1.0

        // Im Labor und bei freien Geschützen fehlt das mitbewegte Rohr aus pushShips.
        if not (mounted && shipMuzzles) && lit > 0.0 && flown < style.Flash then
            let k = CombatVfx.muzzleLight style flown
            let mx = x - vx * flown
            let my = y - vy * flown
            let mz = z - vz * flown
            let s = style.Muzzle * (0.55 + 0.45 * k)
            InstanceBatch.pushTRS glow mx my mz cx cy cz cw s s s (style.R * k) (style.G * k) (style.B * k) 1.0
            InstanceBatch.pushTRS glow mx my mz cx cy cz cw (s * 0.45) (s * 0.45) (s * 0.45) (style.CoreR * k) (style.CoreG * k) (style.CoreB * k) 1.0
    fx

/// Vom rechten Bugrohr bis zur getroffenen Oberfläche. Ein gemeinsamer Draw-Call
/// für Kern und beide Säume, auch wenn mehrere Schiffe gleichzeitig feuern.
let internal pushBeams (scene: Scene) (playerPosition: Vec3) alpha =
    let batch = scene.BeamBatch
    let world = scene.World
    let draw (beam: BeamState) origin scale =
        let hit = beam.Impact + (playerPosition - world.Player.Position)
        BeamVisuals.push batch scene.GlowBatch scene.Renderer.Lights scene.Camera.Rotation scene.Time beam origin hit scale
    InstanceBatch.clear batch
    if world.Player.Alive then
        for ship in world.Enemies do
            match ship.Beam with
            | Some beam when ship.Alive && beam.Charge > 0.0 ->
                let position = Vec3.lerp ship.PrevPosition ship.Position alpha
                let rotation = Quat.slerp ship.PrevRotation ship.Rotation alpha
                draw beam (position + Quat.rotateVec3 rotation ship.GunRight) 1.0
            | _ -> ()
        if world.Customs.IsSome && world.CruiserBeam.Charge > 0.0 then
            draw world.CruiserBeam world.CruiserBeam.Emitter 2.5
        let defense = scene.Defense
        if pirateEncounter scene && world.Time < defense.FlashUntil then
            let axis = defense.Impact - defense.Origin
            let fade = (defense.FlashUntil - world.Time) / 0.16
            InstanceBatch.push batch defense.Origin (Quat.lookRotation axis Vec3.up)
                (Vec3(0.26, 0.26, Vec3.length axis)) (2.4 * fade) (1.3 * fade) (0.25 * fade) 1.0
            InstanceBatch.push scene.GlowBatch defense.Impact scene.Camera.Rotation
                (Vec3.one * 3.0) (2.2 * fade) (1.25 * fade) (0.3 * fade) 1.0
    // Docksburg: dynamische Richtstrahlen, Scanner-Fächer, Stapellauf-Kielwasser,
    // Frost-Siegel, Rissprüfung-Anzeige, Brückenkopf-Ringe, Klarspüler-Dampf & UNIT-00.
    if scene.Trading && scene.Sector = KeplerLayout.sector then
        let t = world.Time
        let glow (p: Vec3) size r g b =
            InstanceBatch.push scene.GlowBatch p scene.Camera.Rotation (Vec3.one * size) r g b 1.0
        let ray (a: Vec3) (b: Vec3) thick r g bb =
            let d = b - a
            let len = Vec3.length d
            if len > 0.5 then
                InstanceBatch.push batch a (Quat.lookRotation d Vec3.up) (Vec3(thick, thick, len)) r g bb 1.0
        // 1. UNIT-00 (Auge + Wegweiserstrahl bei Begleitung)
        let uPos = KeplerRules.unit00GuidePos t
        glow uPos 18. 0.40 0.96 1.0
        match KeplerRules.unit00Target playerPosition with
        | Some tgt ->
            let dir = Vec3.normalize (tgt - uPos)
            ray uPos (uPos + dir * 240.0) 0.55 0.22 0.92 1.0
        | None -> ()
        // 2. Schub-Boje »Morgenstern« + Leitlinie zu Margas Wiege
        if not (KeplerRules.hasFlag KeplerRules.BitMorgenstern) then
            glow KeplerRules.MorgensternPos 18. 1.0 0.78 0.28
            let cradle = KeplerLayout.marga + Vec3(0., 0., -80.)
            glow cradle 22. 0.12 0.92 0.96
            if Vec3.distance KeplerRules.MorgensternPos cradle < 850.0 then
                ray KeplerRules.MorgensternPos cradle 0.45 0.14 0.88 0.95
        // 3. Laser-Richtbank »Lot & Schnur« (echte, pro Prisma gedrehte Strahlen!)
        for a, b in KeplerRules.lotBeamSegments () do
            ray a b 0.95 0.26 0.96 1.0
            glow b 12. 0.55 0.95 1.0
        // 4. Zählhof-Scanner (3-strahliger roter Such-Fächer je Scannerkopf)
        if not (KeplerCycle.isBlackout t) && not (KeplerRules.hasFlag KeplerRules.BitZaehlhof) then
            for c in KeplerCycle.zaehlhofScanners t do
                glow c 32. 1.0 0.14 0.10
                for dx in [ -42.; 0.; 42. ] do
                    ray c (c + Vec3(dx, -95., 0.)) 1.15 1.0 0.10 0.08
        // 5. Schrott-Karussell (glimmende Kerne der 3 wandernden Magnetringe)
        for r in KeplerCycle.karussellRings t do
            glow r 18. 0.20 0.92 1.0
        // 6. Großer Stapellauf (mehrsträngiges Kielwasser hinter dem 260-m-Rumpf)
        match KeplerCycle.launchHullPos t with
        | Some (hp, isManual, _) ->
            let cr, cg, cb = if isManual then 1.0, 0.86, 0.38 else 0.20, 0.88, 1.0
            glow (hp + Vec3(0., 0., 135.)) 42. cr cg cb
            for ox in [ -14.; 0.; 14. ] do
                ray (hp + Vec3(ox, 0., 130.)) (hp + Vec3(ox, 0., 620.)) (if ox = 0. then 2.6 else 1.2) cr cg cb
        | None -> ()
        // 7. Eis-Drydock »Nullpunkt«: nur intakte Frost-Siegel leuchten cyan
        if not (KeplerRules.hasFlag KeplerRules.BitEisDrydock) then
            for i in 0..2 do
                if (KeplerRules.FrostSeals &&& (1 <<< i)) = 0 then
                    glow (KeplerLayout.eisDrydock + KeplerRules.frostSealOffsets.[i]) 22. 0.15 0.92 1.0
        // 8. Klangkörper »Rissprüfung 06«: Platte 3 glimmt amber/frostig, gelöst = türkises Kreuz
        let p3 = KeplerLayout.risspruefung + Vec3((float KeplerRules.crackedPlateIndex - 1.5) * 116., 0., 8.)
        if KeplerRules.hasFlag KeplerRules.BitRisspruefung then
            ray (p3 + Vec3(-22., -22., 0.)) (p3 + Vec3(22., 22., 0.)) 1.3 0.12 0.94 0.96
            ray (p3 + Vec3(-22., 22., 0.)) (p3 + Vec3(22., -22., 0.)) 1.3 0.12 0.94 0.96
        else
            glow p3 (16. + 8. * abs (sin (t * 8.0))) 1.0 0.56 0.18
        // 9. Projekt »Brückenkopf«: jeder der 3 Spant-Ringe wechselt bernstein → türkis
        for i in 0..2 do
            let doneRing = KeplerRules.hasFlag KeplerRules.BitBrueckenkopf || (KeplerRules.HoloRings &&& (1 <<< i)) <> 0
            if doneRing then glow KeplerLayout.brueckenkopfRings.[i] 26. 0.12 0.94 1.0
            else glow KeplerLayout.brueckenkopfRings.[i] 22. 1.0 0.58 0.14
        // 10. Waschanlage »Klarspüler«: rotierende Bürstenbögen & wirbelnder Dampfnebel im Tunnel
        for dz in [ -52.; -24.; 0.; 24.; 52. ] do
            let a = t * 2.8 + dz * 0.07
            glow (KeplerLayout.klarspueler + Vec3(cos a * 26., sin a * 22., dz)) 32. 0.28 0.90 1.0
            glow (KeplerLayout.klarspueler + Vec3(-cos a * 18., -sin a * 18., dz)) 22. 0.78 0.96 1.0
        // 11. Schablone-07-Tafeln (dezent elfenbein-türkis)
        for i in 0..2 do
            if (KeplerRules.SchabloneSeen &&& (1 <<< i)) = 0 then
                glow KeplerLayout.schablone07.[i] 14. 0.85 0.92 1.0
        // 12. Ausreißer »Die Freigabe« am Frost-Krater
        if KeplerCycle.ReleaseBeacon && not (KeplerRules.hasFlag KeplerRules.BitFreigabe) then
            glow (KeplerLayout.frostKrater + Vec3(0., 165., 0.)) 44. 0.45 0.90 1.0
        // 13. Teststand 09: tosender Triebwerks-Schubstrahl mit 5 Mach-Rauten + Vorglühen
        let tsState = KeplerCycle.teststandState t
        if tsState = 1 then
            let p = 0.6 + 0.4 * abs (sin (t * 11.0))
            glow (KeplerLayout.teststand09 + Vec3(48., 0., 0.)) (42. * p) 1.0 0.42 0.10
        elif tsState = 2 then
            let jetStart = KeplerLayout.teststand09 + Vec3(45., 0., 0.)
            let jetEnd = KeplerLayout.teststand09 + Vec3(535., 0., 0.)
            ray jetStart jetEnd 14.0 1.0 0.56 0.14
            ray jetStart (KeplerLayout.teststand09 + Vec3(360., 0., 0.)) 6.5 1.0 0.92 0.68
            for k in 0..4 do
                let dx = 75. + float k * 82. + ((t * 240.0) % 82.0)
                let sz = max 18. (58. - float k * 8.)
                glow (KeplerLayout.teststand09 + Vec3(dx, 0., 0.)) sz 1.0 (0.68 - float k * 0.08) 0.22
        // 14. Schweißfenster / Schweiß-Gewitter: zuckende blauweiße Lichtbögen an 0412 & Jahrnull
        let weldOn = KeplerCycle.phase t = KeplerPhase.Schweissfenster || KeplerCycle.isWeldStorm t
        if weldOn then
            let storm = if KeplerCycle.isWeldStorm t then 1.55 else 1.0
            for idx, anchor in [ 0, KeplerLayout.k0412; 1, KeplerLayout.jahrnull ] do
                let pulse = max 0.0 (sin (t * 23.0 + float idx * 2.1) * sin (t * 17.3 + float idx))
                if pulse > 0.22 then
                    let pA = anchor + Vec3(sin (t * 3.1 + float idx) * 42., cos (t * 2.7) * 26., cos (t * 1.9) * 58.)
                    let pB = pA + Vec3(18., -14., 22.)
                    glow pA (36. * pulse * storm) 0.72 0.92 1.0
                    ray pA pB (1.1 * storm) 0.82 0.96 1.0
        // 15. Stille Helling »Wächter 01«: 6 grüne Katapult-Lauflichter entlang der Startröhre
        for k in 0..5 do
            let u = ((t * 2.4 + float k / 6.0) % 1.0)
            let p = KeplerLayout.stilleHelling + Vec3(0., 2., -125. + u * 250.)
            glow p (16. + 10. * sin (u * System.Math.PI)) 0.18 1.0 0.56
        // 16. Himmels-Treppe »Kabel 0«: steigender cyaner Express-Winden-Puls + Eis-Halo bei Kabine 3
        let liftU = (t * 0.16) % 1.0
        let liftY = KeplerLayout.kabel0Deep.Y + liftU * (KeplerLayout.kabel0Head.Y - KeplerLayout.kabel0Deep.Y)
        glow (Vec3(KeplerLayout.kabel0Head.X, liftY, KeplerLayout.kabel0Head.Z)) 34. 0.14 0.94 1.0
        glow KeplerLayout.kabel0Deep 48. 0.36 0.82 1.0
        // 17. Eis-Drydock »Nullpunkt«: schimmernde Kristall-Reflexe um die 00-AE-Kapsel
        for k in 0..2 do
            let a = t * 0.55 + float k * (2.0 * System.Math.PI / 3.0)
            glow (KeplerLayout.eisDrydock + Vec3(cos a * 68., sin (a * 1.3) * 34., sin a * 68.)) 16. 0.55 0.90 1.0
        // 18. Richt-Linse »Heimweh«: diegetischer gold-cyaner Teleskop-Sichtstrahl auf unbekannten Glanz!
        match KeplerRules.telescopeTargetPos playerPosition with
        | Some tgt ->
            let lens = KeplerLayout.heimweh
            let dir = Vec3.normalize (tgt - lens)
            ray lens (lens + dir * 1450.0) 0.75 0.65 0.96 0.82
            glow lens 32. 0.50 0.94 1.0
        | None -> ()
        // 19. Signal-Kran »Ruhrmark«: 2.200 m schwenkender Leuchtturm-Suchstrahl über dem Süd-Anflug!
        let craneHead = KeplerLayout.ruhrmark + Vec3(0., 126., 0.)
        let sweepDir = KeplerCycle.ruhrmarkSweep t
        ray craneHead (craneHead + sweepDir * 2200.0) 2.2 0.88 0.96 1.0
        glow craneHead 34. 0.94 0.98 1.0
        // 20. Schwerkraft-Pendel »Waagschale 07«: End-Baken schalten im Waagerecht-Fenster auf Grün!
        let wLocked = KeplerRules.hasFlag KeplerRules.BitWaagschale
        let wBal = KeplerCycle.waagschaleBalanced wLocked t
        let wAng = KeplerCycle.waagschaleAngle wLocked t
        let wr, wg, wb = if wBal then 0.18, 1.0, 0.56 else 1.0, 0.58, 0.12
        for sx in [ -168.; 168. ] do
            let pt = KeplerLayout.waagschale07 + Vec3(sx * cos wAng, 52. + sx * sin wAng, 0.)
            glow pt 26. wr wg wb
        // 21. Hüllen-Kammer »Druckprobe 11«: pulsierender 125 %-Overcharge-Kern (rot bei geschlossenem Schott!)
        let dState = KeplerCycle.druckprobeState (KeplerRules.hasWunder KeplerRules.WunderDruckprobe) t
        let dr, dg, db =
            match dState with
            | 0 -> 0.16, 0.92, 1.0
            | 1 -> 1.0, 0.62, 0.12
            | _ -> 1.0, 0.14, 0.10
        glow KeplerLayout.druckprobe11 (34. + 10. * abs (sin (t * 4.5))) dr dg db
        // 22. Schießstand »Blindgänger 04«: 5 Zielscheiben-Marker (bernstein = offen, grün = getroffen!)
        let discs = KeplerCycle.blindgaengerTargets t
        for i in 0..4 do
            let isHit = (KeplerRules.RangeHits &&& (1 <<< i)) <> 0
            if isHit then glow discs.[i] 16. 0.22 1.0 0.56
            else glow discs.[i] 22. 1.0 0.56 0.12
    // Nordermünd: Salut-Ringe, Gezeiten-Leitfeuer, Lotsenverband-Kielwasser, Dunkles Lot & Warnwellen
    if scene.Trading && scene.Sector = NordermuendLayout.sector then
        let t = world.Time
        let glow (p: Vec3) size r g b =
            InstanceBatch.push scene.GlowBatch p scene.Camera.Rotation (Vec3.one * size) r g b 1.0
        for i in 0 .. 2 do
            let doneRing = NordermuendRules.hasFlag NordermuendRules.BitKontorAcc || (NordermuendRules.KontorRings &&& (1 <<< i)) <> 0
            let r, g, b = if doneRing then 1.0, 0.84, 0.40 else 0.72, 0.34, 1.0
            glow NordermuendLayout.kontorRings.[i] 24. r g b
        // Binnenbecken-Fontäne
        let fountain = 0.75 + 0.25 * sin (t * 3.1)
        glow (NordermuendLayout.binnenbecken + Vec3(0., 34., 0.)) (38. * fountain) 0.96 0.88 0.62
        // Kaispitze Wellenkrone
        let kGlow = if NordermuendCycle.phase t = TidePhase.Stauwasser then 1.3 else 0.78
        glow (NordermuendLayout.kaispitze + Vec3(0., 96., 0.)) 42. (1.0 * kGlow) (0.86 * kGlow) (0.56 * kGlow)
        // Nordmark Glockenring
        let bellGlow = if NordermuendCycle.phase t = TidePhase.Stauwasser then 1.4 else 0.55
        glow (NordermuendLayout.nordmark + Vec3(0., 185., 0.)) 32. (1.0 * bellGlow) (0.76 * bellGlow) (0.34 * bellGlow)
        // Altona Schaltbojen + West-Leuchtturm
        for i in 0 .. 2 do
            let lit = NordermuendRules.hasFlag NordermuendRules.BitAltonaLit || (NordermuendRules.AltonaBuoys &&& (1 <<< i)) <> 0
            let r, g, b = if lit then 1.0, 0.82, 0.38 else 1.0, 0.52, 0.14
            glow (NordermuendLayout.altonaBuoy i) 16. r g b
        if NordermuendRules.hasFlag NordermuendRules.BitAltonaLit then
            glow (NordermuendLayout.altona + Vec3(0., 128., 0.)) 48. 1.15 0.92 0.52
        // Ruhefeld Bronzeschale
        if NordermuendRules.hasFlag NordermuendRules.BitRuhefeldLit then
            glow (NordermuendLayout.ruhefeld + Vec3(0., 26., 0.)) 30. 0.95 0.95 1.0
        // Lotsenverband Kielwasser (grüne Leitperlen)
        let cp, _, cf = NordermuendCycle.convoyPose t
        glow (cp + Vec3(0., 22., 0.)) 16. 0.18 1.0 0.52
        for k in 1 .. 6 do
            let wakePos = cp - cf * (50. + float k * 34.)
            glow wakePos (8. - float k * 0.7) 0.14 0.82 0.56
        // Dunkles Lot (violetter Doppelblitz)
        if NordermuendCycle.dunklesLotActive t then
            let lp = NordermuendCycle.dunklesLotPos t
            let pulse = 0.45 + 0.55 * abs (sin (t * 4.5))
            glow (lp + Vec3(0., 26., 0.)) (38. * pulse) 0.76 0.32 1.25
        // Sperrwerk Wellenwarnung
        let isWarn, isHit, wavePos = NordermuendCycle.surgeWave t
        if isWarn || isHit then
            let k = if isHit then 1.4 else 0.7 + 0.3 * sin (t * 14.0)
            glow (wavePos + Vec3(0., 80., 0.)) 62. (1.0 * k) (0.28 * k) (0.14 * k)

/// Partikel: Leuchtpunkte und Glutwolken als Billboards (Rotation = Kamerarotation)
/// in den additiven Batch, Funken als Leuchtstriche entlang ihrer Flugrichtung,
/// Stossringe in ihrer Ebene, Truemmer als taumelnde, beleuchtete Brocken.
let internal pushParticles (scene: Scene) (backstep: float) =
    let pool = scene.World.Particles
    let d = pool.Data
    let cameraRotation = scene.Camera.Rotation
    let cx = cameraRotation.X
    let cy = cameraRotation.Y
    let cz = cameraRotation.Z
    let cw = cameraRotation.W
    InstanceBatch.clear scene.GlowBatch
    InstanceBatch.clear scene.DebrisBatch
    InstanceBatch.clear scene.VfxStreakBatch
    InstanceBatch.clear scene.VfxRingBatch
    InstanceBatch.clear scene.MissileTrailBatch

    for i in 0 .. pool.Count - 1 do
        let o = i * ParticlePool.Stride
        let vx = float d.[o + 3]
        let vy = float d.[o + 4]
        let vz = float d.[o + 5]
        let x = float d.[o] - vx * backstep
        let y = float d.[o + 1] - vy * backstep
        let z = float d.[o + 2] - vz * backstep
        let life = float d.[o + 6]
        // t laeuft von 1 (frisch) nach 0 (erloschen)
        let t = life / float d.[o + 7]
        let size = float d.[o + 8]
        let kind = int pool.Kind.[i]

        if kind = ParticleKind.Glow then
            // Waechst leicht und verglimmt quadratisch
            let s = size * (1.3 - 0.6 * t)
            let fade = t * t

            InstanceBatch.pushTRS
                scene.GlowBatch
                x
                y
                z
                cx
                cy
                cz
                cw
                s
                s
                s
                (float d.[o + 9] * fade)
                (float d.[o + 10] * fade)
                (float d.[o + 11] * fade)
                1.0
        elif kind = ParticleKind.MissileTrail then
            let span = Vec3(float d.[o+12],float d.[o+13],float d.[o+14])
            MissileVisuals.pushTrail scene.MissileTrailBatch scene.Camera.Position (Vec3(x,y,z)) span size t
                (float d.[o+9]) (float d.[o+10]) (float d.[o+11])
        elif kind = ParticleKind.Streak then
            // Strich entlang der Flugrichtung; die Laenge folgt dem Tempo (Bewegungsunschaerfe)
            let speed = sqrt (vx * vx + vy * vy + vz * vz)
            let inv = 1.0 / System.Math.Max(1e-3, speed)
            let dx = vx * inv
            let dy = vy * inv
            let dz = vz * inv
            // Kuerzeste Drehung von -Z auf die Flugrichtung
            let w = 1.0 - dz
            let norm = sqrt (dx * dx + dy * dy + w * w)
            let qx, qy, qw = if norm > 1e-5 then dy / norm, -dx / norm, w / norm else 0.0, 1.0, 0.0
            let thick = size
            let length = System.Math.Min(size * 45.0, System.Math.Max(size * 8.0, speed * 0.06))

            InstanceBatch.pushTRS
                scene.VfxStreakBatch
                x
                y
                z
                qx
                qy
                0.0
                qw
                thick
                thick
                length
                (float d.[o + 9] * t)
                (float d.[o + 10] * t)
                (float d.[o + 11] * t)
                1.0
        elif kind = ParticleKind.Ring then
            // Schnell auf, dann auslaufend (ease-out); Normale aus der Achse, sonst zur Kamera
            let e = 1.0 - t * t * t
            let s = size * (0.12 + 0.88 * e)
            let fade = t * sqrt t
            let nx = float d.[o + 12]
            let ny = float d.[o + 13]
            let nz = float d.[o + 14]
            let w = 1.0 + nz
            let norm = sqrt (nx * nx + ny * ny + w * w)
            let free = nx * nx + ny * ny + nz * nz < 0.25
            let qx = if free then cx elif norm > 1e-5 then -ny / norm else 1.0
            let qy = if free then cy elif norm > 1e-5 then nx / norm else 0.0
            let qz = if free then cz else 0.0
            let qw = if free then cw elif norm > 1e-5 then w / norm else 0.0

            InstanceBatch.pushTRS
                scene.VfxRingBatch
                x
                y
                z
                qx
                qy
                qz
                qw
                s
                s
                s
                (float d.[o + 9] * fade)
                (float d.[o + 10] * fade)
                (float d.[o + 11] * fade)
                1.0
        elif kind = ParticleKind.Smoke then
            // Glutwolke: blendet weich ein, waechst und verglimmt spaet
            let s = size * (0.7 + 1.6 * (1.0 - t))
            let fade = t * System.Math.Min(1.0, (1.0 - t) * 6.0)

            InstanceBatch.pushTRS
                scene.GlowBatch
                x
                y
                z
                cx
                cy
                cz
                cw
                s
                s
                s
                (float d.[o + 9] * fade)
                (float d.[o + 10] * fade)
                (float d.[o + 11] * fade)
                1.0
        elif kind = ParticleKind.Debris then
            // Taumeln um eine feste, aus der Geschwindigkeit abgeleitete Achse
            let len = System.Math.Max(1e-3, sqrt (vx * vx + vy * vy + vz * vz))
            let half = life * 2.2
            let sh = sin half / len
            // Kurz vor dem Erloeschen schrumpfen statt abrupt zu verschwinden
            let s = size * System.Math.Min(1.0, t * 5.0)

            InstanceBatch.pushTRS
                scene.DebrisBatch
                x
                y
                z
                (vy * sh)
                (vz * sh)
                (vx * sh)
                (cos half)
                s
                (s * 0.7)
                (s * 1.2)
                (float d.[o + 9])
                (float d.[o + 10])
                (float d.[o + 11])
                0.0

    ShipBreakup.push scene.World.Breakups (scene.World.Time - backstep) cameraRotation
        scene.HullFragments scene.VfxStreakBatch scene.GlowBatch scene.VfxRingBatch scene.Renderer.Lights

/// Raumstaub: Die Koerner liegen in einem Wuerfel, der sich periodisch wiederholt
/// und immer um die Kamera zentriert ist. Bei Fahrt werden sie entlang der
/// Flugrichtung zu Strichen gestreckt - der wichtigste Geschwindigkeitseindruck.
let internal pushDust (scene: Scene) =
    let d = scene.Dust
    let camera = scene.Camera.Position
    let velocity = scene.World.Player.Velocity
    let speed = Vec3.length velocity
    let half = DustCell * 0.5
    let mutable qx = 0.0
    let mutable qy = 0.0
    let mutable qz = 0.0
    let mutable qw = 1.0

    if speed > 1.0 then
        let q = Quat.lookRotation velocity Vec3.unitY
        qx <- q.X
        qy <- q.Y
        qz <- q.Z
        qw <- q.W

    // Gedeckelt: ungebremst wuerden die Koerner im Boost zu bildschirmlangen Strichen.
    let stretch = System.Math.Min(5.5, speed * (0.035 + scene.World.Player.Boost * 0.085))
    let boostGlow = scene.World.Player.Boost * 0.35
    let sun = (currentSector scene).Atmosphere.SunColor
    let sunPeak = max sun.X (max sun.Y sun.Z)
    let dustTint =
        if sunPeak > 0.01 then Vec3.lerp (Vec3(0.62, 0.74, 1.0)) (sun / sunPeak) 0.38
        else Vec3(0.62, 0.74, 1.0)
    InstanceBatch.clear scene.DustBatch

    for i in 0 .. DustCount - 1 do
        let o = i * DustStride
        // Position relativ zur Kamera, periodisch in [-half, half)
        let mutable dx = float d.[o] - camera.X
        let mutable dy = float d.[o + 1] - camera.Y
        let mutable dz = float d.[o + 2] - camera.Z
        dx <- dx - floor (dx / DustCell) * DustCell - half
        dy <- dy - floor (dy / DustCell) * DustCell - half
        dz <- dz - floor (dz / DustCell) * DustCell - half
        // Zum Rand hin ausblenden, damit das Umspringen unsichtbar bleibt
        let distanceSq = dx * dx + dy * dy + dz * dz
        let fade = 1.0 - distanceSq / (half * half)

        if fade > 0.0 then
            let size = float d.[o + 3]
            // Koerner direkt vor der Linse blenden aus, statt quer durchs Bild zu ziehen.
            let near = System.Math.Min(1.0, distanceSq / 144.0)
            let brightness = (0.55 + boostGlow) * fade * near

            InstanceBatch.pushTRS
                scene.DustBatch
                (camera.X + dx)
                (camera.Y + dy)
                (camera.Z + dz)
                qx
                qy
                qz
                qw
                size
                size
                (size + stretch)
                (dustTint.X * brightness)
                (dustTint.Y * brightness)
                (dustTint.Z * brightness)
                1.0

/// Eine Abgasflamme: beginnt an der Duese (lokale Koordinaten) und reicht
/// `length` nach hinten.
let internal pushFlame
    (scene: Scene)
    (position: Vec3)
    (rotation: Quat)
    (nozzle: Vec3)
    (length: float)
    (width: float)
    (r: float)
    (g: float)
    (b: float)
    =
    let center = position + Quat.rotateVec3 rotation (Vec3(nozzle.X, nozzle.Y, nozzle.Z + length * 0.5))

    InstanceBatch.pushTRS
        scene.ExhaustBatch
        center.X
        center.Y
        center.Z
        rotation.X
        rotation.Y
        rotation.Z
        rotation.W
        width
        width
        length
        r
        g
        b
        1.0

/// Kameraparalleler Lichthof am Duesenaustritt; der Tiefentest verdeckt ihn
/// automatisch, wenn man das Schiff von vorn sieht.
let internal pushEngineHalo (scene: Scene) (position: Vec3) (rotation: Quat) (nozzle: Vec3) (size: float) (r: float) (g: float) (b: float) =
    let p = position + Quat.rotateVec3 rotation (Vec3(nozzle.X, nozzle.Y, nozzle.Z + 0.10))
    let q = scene.Camera.Rotation
    InstanceBatch.pushTRS scene.EngineHaloBatch p.X p.Y p.Z q.X q.Y q.Z q.W size size size r g b 1.0
