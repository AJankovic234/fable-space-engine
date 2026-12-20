namespace SpaceEngine

/// Aufschaltung und Abwehr im Jägertraining. Jedes Gefecht hat eigene
/// Magazine. J und G werden auch bei mehreren Physikschritten nur einmal ausgewertet.
module DuelWeapons =
    type Cue = Locked | Fired | Warning | Ejected | Impact of Vec3 | Denied

    type Launcher =
        { Shot: Inbound.State
          mutable Tracking: Team
          mutable Lock: float
          mutable ReadyAt: float }

    type State =
        { Rack: MissileRack
          Launchers: Launcher[]
          Cues: ResizeArray<Cue>
          mutable Target: int
          mutable Lock: float
          mutable Fire: bool
          mutable Defend: bool
          mutable Flares: int
          mutable Refill: float
          mutable Fired: int
          mutable Hits: int
          mutable Deflected: int
          mutable Notice: string
          mutable NoticeUntil: float
          mutable TrailAt: float }

    [<Literal>]
    let FlareCapacity = 3

    [<Literal>]
    let FlareReload = 8.0

    let create count =
        { Rack = Missiles.create ()
          Launchers = Array.init count (fun _ ->
              { Shot = Inbound.create (); Tracking = Team.Player; Lock = 0.0; ReadyAt = 0.0 })
          Cues = ResizeArray()
          Target = -1; Lock = 0.0; Fire = false; Defend = false
          Flares = FlareCapacity; Refill = 0.0; Fired = 0; Hits = 0; Deflected = 0
          Notice = ""; NoticeUntil = 0.0; TrailAt = 0.0 }

    let capture s input =
        s.Fire <- s.Fire || Input.wasPressed input GameAction.LaunchTorpedo
        s.Defend <- s.Defend || Input.wasPressed input GameAction.ScanRelic

    let private notice s time message =
        s.Notice <- message
        s.NoticeUntil <- time + 1.4

    let private inCone (source: Ship) (target: Ship) near cosine =
        let offset = target.Position - source.Position
        let distance = Vec3.length offset
        distance >= near && distance <= Missiles.Range &&
        Vec3.dot offset (Quat.forward source.Rotation) >= cosine * distance

    let private lockStep current duration dt =
        let next = current + dt / duration
        if next >= 1.0 - 1e-8 then 1.0 else next

    let private aim s (world: World) selected dt =
        let pilot = world.Player
        if s.Target <> selected then
            s.Target <- selected
            s.Lock <- 0.0
        let valid = pilot.Alive && selected >= 0 && world.Enemies.[selected].Alive
        let aligned = valid && inCone pilot world.Enemies.[selected] 1.0 0.978
        let wasReady = s.Lock >= 1.0
        s.Lock <- if aligned then lockStep s.Lock 1.0 dt else 0.0
        if s.Lock >= 1.0 && not wasReady then
            s.Cues.Add Locked
            s.NoticeUntil <- 0.0
        if s.Fire && pilot.Alive then
            let reject msg =
                notice s world.Time msg
                s.Cues.Add Denied
            if not valid then reject "KEIN ZIEL"
            elif Vec3.distance pilot.Position world.Enemies.[selected].Position > Missiles.Range then reject "AUSSER REICHWEITE"
            elif s.Lock < 1.0 then reject "ZIEL IM VISIER HALTEN"
            else
                match Missiles.tryLaunch world s.Rack selected with
                | Ok _ ->
                    s.Fired <- s.Fired + 1
                    s.Lock <- 0.0
                    s.Cues.Add Fired
                | Error _ -> reject "MAGAZIN LÄDT NACH"
        s.Fire <- false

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
            elif s.Launchers |> Array.exists (fun l -> incoming l.Shot) then
                for l in s.Launchers do
                    if incoming l.Shot then Inbound.divert l.Shot world.Player
                s.Flares <- s.Flares - 1
                s.Cues.Add Ejected
                notice s world.Time "TÄUSCHKÖRPER AKTIV"
            else notice s world.Time "KEINE RAKETE IM ANFLUG"
        s.Defend <- false

    let private impact s (world: World) (point: Vec3) =
        Effects.sparks world point.X point.Y point.Z 22 1.0 0.58 0.18
        Effects.ring world point.X point.Y point.Z 0.0 0.0 0.0 0.0 0.0 0.0 0.42 13.0 1.0 0.6 0.28
        s.Cues.Add (Impact point)

    let private scout s (world: World) (brain: AiBrain) index dt =
        let launcher = s.Launchers.[index]
        let shot = launcher.Shot
        let source = world.Enemies.[index]
        let victim = AI.opponent world index
        let practice = not world.DamageEnabled
        if launcher.Tracking <> victim.Team then
            launcher.Lock <- 0.0
            launcher.Tracking <- victim.Team
        let canLock =
            source.Alive && victim.Alive && not shot.Body.Alive && world.Time >= launcher.ReadyAt &&
            (if practice then s.Hits > 0 else brain.State <> AiState.Evade) &&
            // Späher fliegen den ersten Anlauf seitlich am Ziel vorbei.
            inCone source victim (if practice then 105.0 else 155.0) (if practice then 0.95 else 0.88)
        let duration = if practice then 1.8 else 1.55 - 0.6 * brain.Skill
        launcher.Lock <- if canLock then lockStep launcher.Lock duration dt else 0.0
        if launcher.Lock >= 1.0 then
            Inbound.launch shot source victim
            launcher.Lock <- 0.0
            launcher.ReadyAt <- world.Time + (if practice then 3.8 else 16.0 - 5.0 * brain.Skill)
            if victim.Team = Team.Player then
                s.NoticeUntil <- 0.0
                s.Cues.Add Warning
        if shot.Body.Alive then
            match Inbound.update world shot dt with
            | 1 -> impact s world shot.Body.Position
            | 2 ->
                s.Deflected <- s.Deflected + 1
                notice s world.Time "RAKETE ABGELENKT"
                impact s world shot.Body.Position
            | _ -> ()

    let private trails s (world: World) =
        if world.Time >= s.TrailAt then
            s.TrailAt <- world.Time + 0.025
            let glow (p: Vec3) life size r g b =
                ParticlePool.spawn world.Particles ParticleKind.Glow p.X p.Y p.Z 0.0 0.0 0.0 life size r g b
            for m in s.Rack.Missiles do
                if m.Alive then glow m.Position 0.32 2.4 0.28 0.76 1.0
            for l in s.Launchers do
                if l.Shot.Body.Alive then
                    glow l.Shot.Body.Position 0.38 2.8 1.0 0.27 0.06
                    if l.Shot.Diverted then glow l.Shot.Decoy 0.52 3.6 1.0 0.8 0.22

    let update s (world: World) (brains: AiBrain[]) selected dt =
        if not world.DamageEnabled && (s.Hits > 0 || outgoing s) then
            s.Lock <- 0.0
            s.Fire <- false
        else aim s world selected dt
        defend s world dt
        for hit in Missiles.update world s.Rack dt do
            if hit.HitEnemy then s.Hits <- s.Hits + 1
            impact s world hit.Position
        for i in 0 .. s.Launchers.Length - 1 do scout s world brains.[i] i dt
        trails s world
