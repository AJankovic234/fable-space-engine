namespace SpaceEngine

/// Sichtbare Gefahr auf dem aktuellen Kurs. Trifft keine Annahmen über künftige
/// Steuerbefehle und verändert weder Geschosse noch Flugphysik.
module CombatThreat =
    type Response = Continue | Dodge of Vec3 | Withdraw of Vec3

    // Kleinster Abstand im Bezugssystem des Schiffs. Die Flugzeit wird auf
    // die Restlebensdauer begrenzt, auch bei sehr schnellen Geschossen.
    let private approach dx dy dz vx vy vz life radius horizon =
        let closing = -(dx * vx + dy * vy + dz * vz)
        if closing <= 0.0 || life <= 0.0 then infinity
        else
            let t = min life (closing / (vx * vx + vy * vy + vz * vz))
            let x, y, z = dx + t * vx, dy + t * vy, dz + t * vz
            if t <= horizon && x*x + y*y + z*z <= radius * radius then t else infinity

    /// Zeit bis zur engsten Annäherung. Auf freien und auseinanderlaufenden
    /// Kursen bleibt der Pilot bei seinem Manöver.
    let shipTime (position: Vec3) (velocity: Vec3) (other: Vec3) (motion: Vec3) clearance horizon =
        approach (other.X - position.X) (other.Y - position.Y) (other.Z - position.Z)
                 (motion.X - velocity.X) (motion.Y - velocity.Y) (motion.Z - velocity.Z)
                 infinity clearance horizon

    let passDirection (delta: Vec3) (relative: Vec3) time =
        let offset = Vec3.mulAdd delta relative time
        if Vec3.lengthSq offset > 0.25 then Vec3.normalize (-offset)
        else
            // Bei fast exaktem Gegenkurs liefert die umgekehrte Relativfahrt
            // dem zweiten Piloten die Gegenseite, unabhängig von seiner Rollage.
            let axis = if abs relative.X > abs relative.Z then Vec3.unitZ else Vec3.unitX
            Vec3.normalize (Vec3.cross relative axis)

    /// Für den Suchkopf etwas mehr Spielraum als für einen geraden Laser lassen.
    let missileTime (world: World) (ship: Ship) slot (m: HomingMissile) =
        if not m.Alive || m.Target <> slot || m.Decoy.IsSome || not world.DamageEnabled then infinity
        else
            let delta = m.Position - ship.Position
            let relative = m.Velocity - ship.Velocity
            let range = 320.0 * FlightSystems.range ship.Systems
            let t = approach delta.X delta.Y delta.Z relative.X relative.Y relative.Z m.Life
                        (ship.Radius + m.Profile.FuseRadius + 12.0) 1.2
            if t < infinity && Vec3.lengthSq delta <= range * range && Turret.clearShot world ship.Position m.Position
            then t else infinity

    /// Restflugzeit einer sichtbaren Rakete auf dieses Schiff: Abstand durch Annäherung.
    /// So schätzt ein Pilot den Wurfzeitpunkt der Fackel, unabhängig von der Bahnkrümmung.
    let missileEta (world: World) (ship: Ship) slot (m: HomingMissile) =
        if not m.Alive || m.Target <> slot || m.Decoy.IsSome || not world.DamageEnabled then infinity
        else
            let delta = m.Position - ship.Position
            let distance = Vec3.length delta
            let closing = -(Vec3.dot delta (m.Velocity - ship.Velocity)) / max 1e-6 distance
            let range = 320.0 * FlightSystems.range ship.Systems
            if closing > 1.0 && distance <= range && Turret.clearShot world ship.Position m.Position
            then distance / closing else infinity

    let reactionTime skill = 0.55 - 0.35 * skill

    /// Eine Rakete ist erkannt, wenn seit Start oder neuer Aufschaltung die Reaktionszeit verstrichen ist.
    let noticed (m: HomingMissile) skill = m.Age >= m.DecoyUntil + reactionTime skill

    /// Restflugzeit, bei der ein Pilot die Fackel wirft. Ein Rekrut wirft zu früh,
    /// ein Ass erst kurz vor dem Einschlag, wenn die Fackel die Rakete bis zum Ausbrennen bindet.
    let flareTime skill = 1.7 - skill
    let jinkTime skill = 0.6 + 0.4 * skill
    let jinkWindow skill = 3.8 - 1.6 * skill

    /// Jeder Pilot merkt sich nur die Dauer des sichtbaren Beschusses. Der
    /// Laserpool vertauscht beim Löschen Einträge, daher keine Slot-Verweise halten.
    type Salvo = Watching | ReactAt of float | Answered
    type Watch = { mutable Exposure: float; mutable Salvo: Salvo }
    let create () = { Exposure = 0.0; Salvo = Watching }

    let breakDuration = 1.75
    let lowShield (ship: Ship) = ship.Shield <= 0.5 * ship.MaxShield
    let breakDirection (ship: Ship) side =
        Quat.right ship.Rotation * side + Quat.forward ship.Rotation * 0.3

    /// Auch ein bereits eingeschlagenes Geschoss hinterlässt eine Ladepause.
    /// Das Zeitfenster zählt einmal, selbst wenn gerade Deckung Vorrang hat.
    let respondToHit (watch: Watch) (ship: Ship) now skill =
        match watch.Salvo with
        | Watching when ship.ShieldDelay > 0.0 && ship.MaxShield > 0.0 ->
            watch.Salvo <- ReactAt (now + reactionTime skill)
            false
        | ReactAt _ when ship.ShieldDelay <= 0.0 ->
            watch.Salvo <- Watching
            false
        | ReactAt at when now >= at && lowShield ship ->
            watch.Salvo <- Answered
            true
        | _ -> false

    /// Die Reaktorleistung bleibt begrenzt. Kein Verkürzen der Ladepause.
    let distributePower (ship: Ship) evading =
        ship.Systems.Power <-
            // Bei Generatorausfall ist die Laderate unabhängig von der Leistung.
            if ship.Shield < ship.MaxShield && ship.ShieldDelay <= 0.0 && not ship.Controls.Fire &&
               not (FlightSystems.down ship.Systems FlightSystems.Part.Generator) then CombatCore.Priority.Shields
            elif lowShield ship && evading then CombatCore.Priority.Drive
            else CombatCore.Priority.Balanced

    let assess (watch: Watch) (world: World) (ship: Ship) slot (rack: MissileRack option) skill dt =
        let pool = world.Lasers
        let pos, vel = ship.Position, ship.Velocity
        let range = (390.0 + 180.0 * skill) * FlightSystems.range ship.Systems
        let mutable first = infinity
        let mutable incoming = Vec3.zero
        let mutable damage = 0.0
        if world.DamageEnabled then
            let d = pool.Data
            let red = ship.Team = Team.Enemy
            for i = 0 to pool.Count - 1 do
                if (int pool.Team.[i] = int Team.Enemy) <> red then
                    let o = i * LaserPool.Stride
                    let x, y, z = float d.[o] - pos.X, float d.[o+1] - pos.Y, float d.[o+2] - pos.Z
                    if x*x + y*y + z*z <= range * range && d.[o+11] > 0.0f then
                        let vx, vy, vz = float d.[o+3] - vel.X, float d.[o+4] - vel.Y, float d.[o+5] - vel.Z
                        let t = approach x y z vx vy vz (float d.[o+10]) (ship.Radius + 0.8) 1.2
                        if t < infinity && Turret.clearShot world pos (pos + Vec3(x,y,z)) then
                            damage <- damage + float d.[o+11]
                            if t < first then
                                first <- t
                                incoming <- Vec3(vx,vy,vz)
        watch.Exposure <- if first < infinity then watch.Exposure + dt else 0.0
        if watch.Exposure < reactionTime skill then
            first <- infinity
            damage <- 0.0
        match rack with
        | Some weapons ->
            for missile in weapons.Missiles do
                if missile.Alive && noticed missile skill then
                    let t = missileTime world ship slot missile
                    if t < infinity then
                        damage <- damage + missile.Profile.Damage
                        if t < first then
                            first <- t
                            incoming <- missile.Velocity - vel
        | None -> ()
        if first = infinity then Continue
        else
            let course = Vec3.normalize incoming
            let up = Quat.up ship.Rotation
            let axis = if abs (Vec3.dot up course) < 0.9 then up else Quat.right ship.Rotation
            // Ein leicht schräger Ausbruch gibt auch beim Frontalanflug eine
            // eindeutige Rollrichtung vor, unabhängig von Rundungsfehlern.
            let side = Vec3.cross course axis
            let across = Vec3.normalize (side + Vec3.cross course side * 0.25)
            let depleted = ship.Shield <= ship.MaxShield * 0.15
            let critical = ship.Hull <= ship.MaxHull * 0.55
            // Ein Ass rechnet bei angeschlagener Hülle die bereits erkannten
            // Treffer ein. Bei intaktem Schild bleibt Platz zum Ausweichen.
            let reserve = if skill >= PilotSkill.Ace then ship.MaxHull * 0.55 else 0.0
            let atRisk = ship.Hull <= ship.MaxHull * 0.8 && ship.Hull + ship.Shield - damage <= reserve
            if depleted && (critical || atRisk) then Withdraw across
            else Dodge across
