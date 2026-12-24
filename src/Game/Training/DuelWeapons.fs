namespace SpaceEngine

/// Hauptspiel und Jägertraining teilen Flug und Abwehr. Die manuelle
/// Aufschaltung und die Trefferstatistik gehören zum Simulator.
module DuelWeapons =
    type Cue = Locked | Fired | Warning | Ejected | Impact of Vec3 | Denied

    type Launcher =
        { Shot: Inbound.State
          mutable Tracking: Team
          mutable DecoyReadyAt: float
          mutable Lock: float
          mutable ReadyAt: float }

    type State =
        { Rack: MissileRack
          Launchers: Launcher[]
          Defense: PointDefense.Gun[]
          mutable Intercepts: int
          Cues: ResizeArray<Cue>
          mutable Target: int
          mutable Lock: float
          mutable Fire: bool
          mutable Defend: bool
          mutable Flares: int
          mutable Refill: float
          /// Der Werfer braucht nach jeder Fackel einen Zyklus, auch im Labor.
          mutable FlareReadyAt: float
          mutable Fired: int
          mutable Hits: int
          mutable Deflected: int
          /// Täuschkörper, die Späher gegen eigene Raketen geworfen haben. Zu früh geworfen
          /// schaltet die Rakete nach dem Ausbrennen wieder auf.
          mutable Decoyed: int
          mutable Notice: string
          mutable NoticeUntil: float
          mutable LockProfile: string }

    [<Literal>]
    let FlareCapacity = 3

    [<Literal>]
    let FlareReload = 8.0

    /// Sekunden zwischen zwei Fackeln. Wer zu früh wirft, hat beim Wiederaufschalten keine bereit.
    [<Literal>]
    let FlareCycle = 1.5

    let create count =
        { Rack = Missiles.create ()
          Defense = PointDefense.create (); Intercepts = 0
          Launchers = Array.init count (fun _ ->
              { Shot = Inbound.create (); Tracking = Team.Player; Lock = 0.0; ReadyAt = 0.0; DecoyReadyAt = 0.0 })
          Cues = ResizeArray()
          Target = -1; Lock = 0.0; Fire = false; Defend = false
          Flares = FlareCapacity; Refill = 0.0; FlareReadyAt = 0.0; Fired = 0; Hits = 0; Deflected = 0; Decoyed = 0
          Notice = ""; NoticeUntil = 0.0; LockProfile = "" }

    let capture s input =
        s.Fire <- s.Fire || Input.wasPressed input GameAction.LaunchTorpedo
        s.Defend <- s.Defend || Input.wasPressed input GameAction.Decoy

    let private notice s time message =
        s.Notice <- message
        s.NoticeUntil <- time + 1.4

    let private inCone (source: Ship) (target: Ship) near (profile: MissileProfile) cosine =
        let offset = target.Position - source.Position
        let distance = Vec3.length offset
        distance >= near && distance <= profile.Range * FlightSystems.range source.Systems &&
        Vec3.dot offset (Quat.forward source.Rotation) >= cosine * distance

    let private lockStep current duration dt =
        let next = current + dt / duration
        if next >= 1.0 - 1e-8 then 1.0 else next

    /// Die Nesh-Arakath wirft mit J statt einer Rakete ein Netz, mit gehaltener Bremse legt sie eine
    /// Falle. Beides braucht keine Aufschaltung, das Netz sucht sich seine Beute vor der Nase selbst.
    let private throwNet s (world: World) (weaver: NeshSystems.State) =
        s.Lock <- 0.0
        if s.Fire && world.Player.Alive && weaver.Pause <= 0.0 then
            if weaver.Stock <= 0 then
                notice s world.Time "NETZE WACHSEN NACH"
                s.Cues.Add Denied
            else
                weaver.Throw <- true
                weaver.Lay <- world.Player.Controls.Brake
                s.Fired <- s.Fired + 1
        s.Fire <- false

    /// Die Vrak-Ghulath springt mit J ihre Beute an, mit gehaltener Bremse schleudert sie ein
    /// leeres Schiff. Wen der Sprung trifft, entscheidet der Kegel vor der Nase.
    let private pounce s (world: World) (hunter: VrakSystems.State) =
        let ship = world.Player
        s.Lock <- 0.0
        if s.Fire && ship.Alive && not (VrakSystems.busy hunter) then
            let reject message =
                notice s world.Time message
                s.Cues.Add Denied
            if ship.Controls.Brake then
                if (VrakSystems.throwable hunter ship.Position).IsNone then reject "KEIN LEERES SCHIFF IN REICHWEITE"
                elif hunter.Pause <= 0.0 then hunter.Fling <- true
            elif hunter.Rest > 0.0 then reject "RÜSSEL ERHOLT SICH"
            else
                match VrakCombat.quarry world ship hunter.Favored with
                | VrakCombat.Blocked -> reject "KEIN FREIER WEG ZUR BEUTE"
                | prey when prey < 0 -> reject "KEINE BEUTE VOR DER NASE"
                | _ ->
                    hunter.Pounce <- true
                    s.Fired <- s.Fired + 1
        s.Fire <- false

    /// Aufschaltung und Start für ein beliebiges Magazin. Das Training nutzt sein eigenes,
    /// die Kampagne das Bordmagazin mit Reserve und Forschung. Beide brauchen dieselbe
    /// ununterbrochene Erfassung im Suchkegel des Raketenprofils.
    let private lockRack s (rack: MissileRack) (world: World) selected dt =
        let pilot = world.Player
        let profile = rack.Profile
        if s.Target <> selected || s.LockProfile <> profile.Id then
            s.Target <- selected
            s.LockProfile <- profile.Id
            s.Lock <- 0.0
        let valid = pilot.Alive && selected >= 0 && world.Enemies.[selected].Alive
        let visible = valid && Turret.clearShot world pilot.Position world.Enemies.[selected].Position
        let aligned = visible && inCone pilot world.Enemies.[selected] 1.0 profile profile.LockCos
        let wasReady = s.Lock >= 1.0
        s.Lock <- if aligned then lockStep s.Lock profile.LockSeconds dt else 0.0
        if s.Lock >= 1.0 && not wasReady then
            s.Cues.Add Locked
            s.NoticeUntil <- 0.0
        if s.Fire && pilot.Alive then
            let reject msg =
                notice s world.Time msg
                s.Cues.Add Denied
            if not valid then reject "KEIN ZIEL"
            elif not visible then reject "ZIEL IN DECKUNG"
            elif Vec3.distance pilot.Position world.Enemies.[selected].Position > profile.Range * FlightSystems.range pilot.Systems then reject "AUSSER REICHWEITE"
            elif s.Lock < 1.0 then reject "ZIEL IM VISIER HALTEN"
            else
                match Missiles.tryLaunch world rack selected with
                | Ok _ ->
                    s.Fired <- s.Fired + 1
                    s.Lock <- 0.0
                    s.Cues.Add Fired
                | Error _ -> reject "MAGAZIN LÄDT NACH"
        s.Fire <- false

    let aimRack s rack (world: World) selected dt =
        match world.Player.Nesh, world.Player.Vrak with
        | Some weaver, _ -> throwNet s world weaver
        | _, Some hunter -> pounce s world hunter
        | _ -> lockRack s rack world selected dt

    let private aim s world selected dt = aimRack s s.Rack world selected dt

    let incoming (shot: Inbound.State) =
        shot.Body.Alive && not shot.Diverted && shot.Victim = Team.Player

    let outgoing s = s.Rack.Missiles |> Array.exists (fun m -> m.Alive)

    let private defend s (world: World) dt =
        if s.Flares < FlareCapacity then
            s.Refill <- s.Refill + dt
            if s.Refill >= FlareReload - 1e-8 then
                s.Flares <- s.Flares + 1
                s.Refill <- max 0.0 (s.Refill - FlareReload)
        if s.Defend && world.Player.Alive then
            if s.Flares = 0 then notice s world.Time "TÄUSCHKÖRPER LADEN"
            elif world.Time < s.FlareReadyAt then notice s world.Time "WERFER LÄDT"
            elif s.Launchers |> Array.exists (fun l -> incoming l.Shot) then
                for l in s.Launchers do
                    if incoming l.Shot then Inbound.divert l.Shot world.Player
                s.Flares <- s.Flares - 1
                s.FlareReadyAt <- world.Time + FlareCycle
                s.Cues.Add Ejected
                notice s world.Time "TÄUSCHKÖRPER AKTIV"
            else notice s world.Time "KEINE RAKETE IM ANFLUG"
        s.Defend <- false

    let private impact s (world: World) (point: Vec3) =
        Effects.sparks world point.X point.Y point.Z 22 1.0 0.58 0.18
        Effects.ring world point.X point.Y point.Z 0.0 0.0 0.0 0.0 0.0 0.0 0.42 13.0 1.0 0.6 0.28
        s.Cues.Add (Impact point)

    let private scout s (world: World) (brain: AiBrain) index authorized dt =
        let launcher = s.Launchers.[index]
        let shot = launcher.Shot
        let profile = shot.Profile
        let source = world.Enemies.[index]
        let victim = AI.opponent world index
        let practice = not world.DamageEnabled
        if launcher.Tracking <> victim.Team then
            launcher.Lock <- 0.0
            launcher.Tracking <- victim.Team
        let canLock =
            authorized && source.Alive && victim.Alive && not shot.Body.Alive && world.Time >= launcher.ReadyAt &&
            (if practice then s.Hits > 0 else brain.State <> AiState.Evade) &&
            // Späher fliegen den ersten Anlauf seitlich am Ziel vorbei.
            inCone source victim (if practice then 105.0 else 155.0) profile (if practice then 0.95 else profile.LockCos) &&
            Turret.clearShot world source.Position victim.Position
        let duration = if practice then 1.8 else max 0.25 (profile.LockSeconds - 0.6 * brain.Skill)
        launcher.Lock <- if canLock then lockStep launcher.Lock duration dt else 0.0
        if launcher.Lock >= 1.0 then
            Inbound.launch shot source victim
            launcher.Lock <- 0.0
            launcher.ReadyAt <- world.Time + (if practice then 3.8 else max 1.0 (profile.Cooldown - 5.0 * brain.Skill))
            if victim.Team = Team.Player then
                s.NoticeUntil <- 0.0
                s.Cues.Add Warning
        if shot.Body.Alive then
            match Inbound.update world shot dt with
            | 1 -> impact s world shot.Body.Position
            | 4 ->
                if shot.Victim = Team.Player then notice s world.Time "RAKETE AM FELS ZERSCHELLT"
                impact s world shot.Body.Position
            | 2 ->
                s.Deflected <- s.Deflected + 1
                notice s world.Time "RAKETE ABGELENKT"
                impact s world shot.Body.Position
            | 5 when shot.Victim = Team.Player ->
                notice s world.Time "FACKEL VERBRANNT · RAKETE ERFASST DICH WIEDER"
                s.Cues.Add Warning
            | _ -> ()

    /// Nur eine Fackel pro Abwehr. Ein späterer zweiter Schuss behält sein Ziel.
    let counterMissiles s (world: World) (brains: AiBrain[]) (rack: MissileRack) =
        for m in rack.Missiles do
            let i = m.Target
            if m.Alive && m.Decoy.IsNone && i >= 0 && i < s.Launchers.Length && world.DamageEnabled then
                let ship, brain, l = world.Enemies.[i], brains.[i], s.Launchers.[i]
                if ship.Alive && brain.Role = EnemyRole.Scout && brain.Skill >= PilotSkill.Regular &&
                   l.DecoyReadyAt <= world.Time && CombatThreat.noticed m brain.Skill &&
                   CombatThreat.missileEta world ship i m <= CombatThreat.flareTime brain.Skill then
                    let decoy, drift = Missiles.flare ship (-brain.Side)
                    Missiles.seduce m decoy drift
                    l.DecoyReadyAt <- world.Time + 18.0 - 6.0 * brain.Skill
                    s.Decoyed <- s.Decoyed + 1
                    if world.Counterattack.IsNone && brain.Maneuver <> AiManeuver.Withdrawal then
                        AI.breakContact brain ship world.Player 1.25
                    notice s world.Time (if ship.Vrak.IsSome then "WANZE WIRFT TÄUSCHKÖRPER" else "SPÄHER WIRFT TÄUSCHKÖRPER")
                    s.Cues.Add Ejected

    let recordMissile world (m: HomingMissile) dt =
        MissileVisuals.record world m
        match m.Decoy with
        | Some pos when m.Alive ->
            MissileVisuals.segment world (pos - m.DecoyVelocity * dt) pos 0.36 0.18 (Vec3(1.0,0.72,0.1))
        | _ -> ()

    let private trails s (world: World) dt =
        for l in s.Launchers do
            let shot = l.Shot
            MissileVisuals.record world shot.Body
            if shot.Body.Alive && shot.Diverted then
                let prev = shot.Decoy - shot.DecoyVelocity * dt
                MissileVisuals.segment world prev shot.Decoy 0.36 0.18 (Vec3(1.0,0.72,0.1))

    let defense s (world: World) (brains: AiBrain[]) dt =
        defend s world dt
        counterMissiles s world brains s.Rack
        let large = world.Player.IsDaaFrigate || world.Player.IsRaupe || world.Player.Mhor.IsSome
        if large && world.DamageEnabled then
            let incoming =
                s.Launchers |> Array.choose (fun l ->
                    if l.Shot.Victim = Team.Player && l.Shot.Body.Alive && not l.Shot.Diverted
                    then Some l.Shot.Body else None)
            let hits = PointDefense.update world world.Player s.Defense incoming dt
            if hits > 0 then
                s.Intercepts <- s.Intercepts + hits
                notice s world.Time "CHEN-CHEN · ABGEFANGEN"
        // Auch gegen große Staffeln bleiben höchstens zwei gleichzeitige Angriffe.
        let mutable active = 0
        for l in s.Launchers do
            if l.Shot.Body.Alive then active <- active + 1
        for i in 0 .. s.Launchers.Length - 1 do
            let l = s.Launchers.[i]
            let flying = l.Shot.Body.Alive
            // Nur im Gefecht gegen schwere Träger darf ein Bomber Torpedos
            // aufschalten. Bereits gestartete Geschosse behalten ihr Profil.
            let bomber = large && world.DamageEnabled && brains.[i].Role = EnemyRole.Bomber
            // Die Vrak-Ghulath trägt keine Raketen. Sie springt.
            let armed = (brains.[i].Role = EnemyRole.Scout && world.Enemies.[i].Vrak.IsNone) || bomber
            if flying || armed || l.Lock > 0.0 then
                if not flying then
                    if bomber then l.Shot.Profile <- MissileProfiles.torpedo
                    elif l.Shot.Profile.Effect = ShipBreakup.Cause.Torpedo then l.Shot.Profile <- MissileProfiles.scout
                scout s world brains.[i] i (active < 2 && armed) dt
                if not flying && l.Shot.Body.Alive then active <- active + 1
        trails s world dt

    /// Nach der Schiffsphysik liegen beide Endpunkte der Zielbahnen vor.
    /// Abwehr vor der Bewegung auswerten, dann den tatsächlichen Flugweg zeichnen.
    let advance s (world: World) (brains: AiBrain[]) allowDefense dt =
        if allowDefense then defense s world brains dt
        else s.Defend <- false
        let impacts = Missiles.update world s.Rack dt
        for m in s.Rack.Missiles do recordMissile world m dt
        impacts

    let update s (world: World) (brains: AiBrain[]) selected dt =
        if not world.DamageEnabled && (s.Hits > 0 || outgoing s) then
            s.Lock <- 0.0
            s.Fire <- false
        else aim s world selected dt
        for hit in advance s world brains true dt do
            if hit.HitEnemy then s.Hits <- s.Hits + 1
            impact s world hit.Position
