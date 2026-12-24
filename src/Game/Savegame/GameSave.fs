namespace SpaceEngine

open Fable.Core

/// Frühere Spielstände können ein begonnenes Bergemanöver enthalten.
type SavedRecovery = { Latched: bool; Progress: float }

type SavedRun =
    { Trading: bool; SectorId: string; Wave: int; Phase: int; PhaseTimer: float
      Spawned: int; SpawnTimer: float; Patrol: int[]; Score: int; Kills: int
      Interception: RouteInterception option
      Profit: float; Trips: int; Docked: bool; Completed: bool; Combo: int; ComboTimer: float
      HeardContacts: int option; Recovery: SavedRecovery option; School: FlightSchoolState option
      Dialogue: DockDialogue.State option
      Blockade: BlockadeState option; Sortie: CapitalFlightState option; Fleet: HangarFleet option
      /// Lieferketten (WIRTSCHAFT_2601AE.md); ältere Stände beginnen ohne Nachkommastellen.
      Economy: EconomyState option
      CourseTarget: string option; CourseVia: string option
      WreckSalvage: WreckStock[] option; SalvagedMissiles: int option
      /// Zwei Bit je Wrack (WreckVoices): gesicherte und gekappte Notrufe.
      WreckVoices: int option
      PortPackets: int option
      Operation: SavedOp option
      Watch: Attendance.Log option
      OuterFlight: OuterRoutes.FlightLog option
      Marauders: Marauders.Log option
      Defense: FleetDefense.Timers option
      Poi: SectorPoi.Log option
      /// Gefechtsbilanz des Prologs, wenn der Flug auf Kestrel nach „NULL-SIGNATUR“ begann
      /// (leer, wenn der Prolog vor dem Gefecht übersprungen wurde).
      Origin: string option
      Crew: Crew.State option
      /// Erkundungsstufen der Orte als "Kennung:Stufe" (Discovery); leer, solange alles unbekannt ist.
      Discovery: string[] option }

type SavedShip =
    { Position: float[]; Rotation: float[]; Velocity: float[]
      /// Pitch-/Yaw-/Rollrate, Boost.
      Motion: float[]
      /// Hülle, Schild, Schildverzögerung, Waffencooldown, Overdrive.
      Status: float[]
      /// Pitch, Yaw, Roll, Schub, Boosttaste, Bremse, Feuer.
      Controls: float[]
      Systems: float[] option }

type SavedBrain =
    { State: int; Timing: float[]; Firing: bool
      Home: float[]; Waypoint: float[]; Evade: float[]; Aim: float[] }

type SavedEnemy =
    { Index: int; Role: int; Ship: SavedShip; Brain: SavedBrain
      Jettisoned: bool option; Breakaway: string option }
type SavedMarket = { SectorId: string; Stocks: int[] }
type SavedField = { Data: float[]; Variants: int[]; Ore: int[] }
type SavedLasers = { Data: float[]; Teams: int[]; Piercing: int[] option; ShotEffects: int[] option }
type SavedPickup = { Position: float[]; Velocity: float[]; Kind: int; Quantity: int; Life: float }
type SavedTurret = { Rotation: float[]; Cooldown: float; Target: int; LastBarrel: int }
type SavedSettings = { Camera: int; Muted: bool; InvertPitch: bool; Sensitivity: float }
type SaveData =
    { Version: int; SavedAt: float; Run: SavedRun; Wallet: Wallet; Cargo: CargoHold
      HullProfiles: bool option
      /// Fehlt in Ständen, deren Module und Schutzforschung feste Punkte gaben.
      ModuleShares: bool option
      Markets: SavedMarket[]; Upgrades: int[]; Player: SavedShip; Enemies: SavedEnemy[]
      Asteroids: SavedField; Lasers: SavedLasers; Pickups: SavedPickup[]; Turret: SavedTurret
      DaaTurrets: SavedTurret[] option
      Wing: SavedShip option
      WingLost: bool option
      /// Rettungskapseln auf dem Rücken der Vrak-Ghulath.
      Pods: VrakSystems.Captive[] option
      WorldTime: float; RandomState: float; Settings: SavedSettings; Pilot: PilotProgress option; Addons: int option; Research: ResearchState option }

[<RequireQualifiedAccess>]
module GameSave =
    [<Emit("JSON.stringify($0, (_, v) => ArrayBuffer.isView(v) ? Array.from(v) : v)")>]
    let encode (data: SaveData) : string = jsNative
    [<Emit("JSON.parse($0)")>]
    let private parse (json: string) : SaveData = jsNative
    [<Emit("typeof $0 === 'number' && Number.isFinite($0)")>]
    let private number (value: obj) : bool = jsNative
    [<Emit("Number.isInteger($0)")>]
    let private integer (value: obj) : bool = jsNative
    [<Emit("typeof $0 === 'boolean'")>]
    let private boolean (value: obj) : bool = jsNative
    [<Emit("typeof $0 === 'string'")>]
    let private text (value: obj) : bool = jsNative
    [<Emit("Array.isArray($0)")>]
    let private array (value: obj) : bool = jsNative

    let private range lo hi v = number (box v) && v >= lo && v <= hi
    let private intRange lo hi v = integer (box v) && v >= lo && v <= hi
    let private items maxCount predicate (values: 'T[]) =
        array (box values) && values.Length <= maxCount && Array.forall predicate values
    let private numbers count lo hi values = items count (range lo hi) values && values.Length = count
    let private vec values = numbers 3 -1e8 1e8 values
    let private quat values = numbers 4 -1.0 1.0 values && let n = Array.sumBy (fun v -> v*v) values in n > 0.98 && n < 1.02
    let private bool v = boolean (box v)
    let private validTurret (t: SavedTurret) =
        not (isNull (box t)) && quat t.Rotation && range 0.0 10.0 t.Cooldown &&
        intRange -1 15 t.Target && intRange -1 1 t.LastBarrel
    let private ship hull shield (s: SavedShip) =
        vec s.Position && quat s.Rotation && numbers 3 -1e6 1e6 s.Velocity
        && numbers 4 -20.0 20.0 s.Motion && range 0.0 1.0 s.Motion.[3]
        && numbers 5 0.0 1e5 s.Status && range 0.000001 hull s.Status.[0]
        && range 0.0 shield s.Status.[1]
        && numbers 7 -1.0 1.0 s.Controls && range 0.0 1.0 s.Controls.[3]
        && (s.Controls.[4..6] |> Array.forall (fun v -> v = 0.0 || v = 1.0))
        && Option.forall (fun a ->
            numbers 15 0.0 60.0 a && numbers 7 0.0 9.0 a.[0..6]
            && range 0.0 1.0 a.[7] && (a.[8] = 0.0 || a.[8] = 1.0)
            && intRange 0 3 (int a.[9]) && floor a.[9] = a.[9]
            && (a.[10] = 0.0 || a.[10] = 1.0)
            && Array.sum a.[11..14] <= WraithShield.capacity + 1e-6 && (a.[2] = 0.0 || a.[3] = 0.0)) s.Systems
    let private brain (b: SavedBrain) =
        intRange 0 3 b.State && numbers 6 -10.0 1e9 b.Timing && range 0.0 1.0 b.Timing.[5]
        && bool b.Firing && vec b.Home && vec b.Waypoint && vec b.Evade && vec b.Aim

    let private sectorMask = (1 <<< Universe.sectors.Length) - 1

    let private validPilot p =
        items 3 (intRange 0 3) p.Levels && p.Levels.Length = 3
        && intRange 1 sectorMask p.Visited && PilotSkills.contains p.Visited 0
        && intRange 0 sectorMask p.Relics && (p.Relics &&& p.Visited) = p.Relics
        && intRange 0 sectorMask p.Rescues && (p.Rescues &&& p.Visited) = p.Rescues
        && (p.Levels.[2] = 3 || p.Rescues = 0) && PilotSkills.points p >= 0
        && range 0.0 45.0 p.PulseCooldown && range 0.0 (min 8.0 p.PulseCooldown) p.PulseTime
        && (p.Levels.[0] = 3 || p.PulseCooldown = 0.0)
        && range 0.0 25.0 p.BypassCooldown && (p.Levels.[2] >= 2 || p.BypassCooldown = 0.0)

    /// Spielstände vor den Lieferketten speichern sechs Waren, neuere alle.
    let private validGoodsCount count =
        count = TradeSystem.commodities.Length || count = TradeSystem.legacyCommodityCount

    /// Belegtes Volumen über die gespeicherten Waren; ältere Stände haben weniger Einträge.
    let private savedVolume (cargo: CargoHold) =
        let mutable total = match cargo.Freight with Some job -> job.Tonnes | None -> 0
        for i in 0 .. cargo.Quantities.Length - 1 do
            total <- total + cargo.Quantities.[i] * TradeSystem.commodities.[i].UnitVolume
        total

    let private validMarkets sectorId (markets: SavedMarket[]) =
        let validMarket market =
            text (box market.SectorId) &&
            match Universe.tryFindSector market.SectorId with
            | None -> false
            | Some sector ->
                let entries = (TradeSystem.createMarket sector).Entries
                items entries.Length (intRange 0 30) market.Stocks &&
                (market.Stocks.Length = entries.Length || market.Stocks.Length = TradeSystem.legacyCommodityCount) &&
                (market.Stocks |> Array.mapi (fun i stock -> stock <= entries.[i].MaxStock) |> Array.forall id)
        if not (items Universe.sectors.Length validMarket markets) then false
        else
            let known = markets |> Array.map (fun m -> m.SectorId) |> Set.ofArray
            let requiredCount =
                if markets.Length = Universe.legacySectorCount || markets.Length = 8 || markets.Length = 9 || markets.Length = 10 then markets.Length
                else Universe.sectors.Length
            markets.Length = requiredCount && Set.count known = requiredCount && Set.contains sectorId known &&
            (Universe.sectors |> Array.take requiredCount |> Array.forall (fun s -> Set.contains s.Id known))

    let private validWreckSalvage (stocks: WreckStock[]) =
        let validStock (left: WreckStock) =
            text (box left.Id) &&
            (WreckFields.stocks |> Array.exists (fun original ->
                left.Id = original.Id &&
                intRange 0 original.Titanium left.Titanium && intRange 0 original.Missiles left.Missiles))
        items WreckFields.stocks.Length validStock stocks &&
        (stocks |> Array.map (fun stock -> stock.Id) |> Array.distinct |> Array.length) = stocks.Length

    let private inBomber (s: SaveData) =
        s.Run.Sortie |> Option.exists (fun f -> f.Role = CapitalFlight.Bomber)

    /// Grundwerte der Rümpfe, solange Module 25 Hülle und 30 Schild gaben. Nur für die Umrechnung.
    let private formerHulls =
        // Die Alien-Schiffe kamen erst mit den heutigen Regeln und behalten ihre Werte.
        let current index = (let hull = ShipCatalog.hulls.[index] in hull.BaseHull, hull.BaseShield)
        [| 100.0, 100.0; 160.0, 80.0; 80.0, 110.0; 90.0, 120.0; 180.0, 180.0; 260.0, 120.0; current ShipCatalog.Khar; current ShipCatalog.Zhir; current ShipCatalog.Mhor; current ShipCatalog.Skir; current ShipCatalog.Nesh; current ShipCatalog.Vrak |]

    let private currentRules (s: SaveData) = s.HullProfiles.IsSome && s.ModuleShares.IsSome

    let private limits (s: SaveData) current =
        let research = defaultArg s.Research (Research.create ())
        let index = s.Run.Fleet |> Option.map (fun fleet -> fleet.Active) |> Option.defaultValue 0
        if current then
            let spec = ShipCatalog.hulls.[index]
            Research.hullPoints research spec s.Upgrades.[2], Research.shieldPoints research spec s.Upgrades.[1]
        else
            // Vor den Rumpfprofilen hatten alle Schiffe die Basis 100/100.
            let hull, shield = if s.HullProfiles.IsNone then 100.0, 100.0 else formerHulls.[index]
            hull + 25.0 * float s.Upgrades.[2] + (if Research.has research Research.CompositeArmour then 30.0 else 0.0),
            shield + 30.0 * float s.Upgrades.[1] + (if Research.has research Research.ResonanceCoils then 20.0 else 0.0)

    let private validProtection (s: SaveData) =
        let hull, shield = limits s (currentRules s)
        // Die zusätzliche Ladung bleibt bei einem Sprung und im geparkten Schiff erhalten.
        let visited key = s.Run.Discovery |> Option.exists (Array.contains (key + ":3"))
        let shield =
            if currentRules s && DortmondRules.released visited then DortmondRules.capacity shield
            else shield
        (s.Run.Sortie |> Option.forall (fun f ->
            range 0.0 hull f.ParkedHull && range 0.0 shield f.ParkedShield)) &&
        (if inBomber s then ship Mission.bomberHull Mission.bomberShield s.Player
         else ship hull shield s.Player)

    let private migrateProtection (s: SaveData) =
        if currentRules s then s
        else
            let oldHull, oldShield = limits s false
            let hull, shield = limits s true
            let moveHull value = ShipCatalog.transfer value oldHull hull
            let moveShield value = ShipCatalog.transfer value oldShield shield
            if not (inBomber s) then
                s.Player.Status.[0] <- moveHull s.Player.Status.[0]
                s.Player.Status.[1] <- moveShield s.Player.Status.[1]
            s.Run.Sortie |> Option.iter (fun f ->
                f.ParkedHull <- moveHull f.ParkedHull
                f.ParkedShield <- moveShield f.ParkedShield)
            { s with HullProfiles = Some true; ModuleShares = Some true }

    let private validExtraJobs (log:SectorPoi.Log) =
        let validIds check ids =
            items (SectorPoi.sites.Length-SectorPoi.legacyCount)
                (fun id -> intRange SectorPoi.legacyCount (SectorPoi.sites.Length-1) id && check id) ids
            && (Array.distinct ids).Length = ids.Length
        let pending id =
            let site = SectorPoi.sites.[id]
            site.Kind = SectorPoi.ReceiverPair && not (SectorPoi.doneAt log site)
        Option.forall (validIds (fun _ -> true)) log.ExtraDone &&
        Option.forall (validIds pending) log.ExtraWestFix

    let private validAdventures entries (log:SectorPoi.Log) =
        let count = Adventures.stories.Length
        let visited (p:DiscoveryPlace) = entries |> Option.exists (Array.contains (p.Key + ":3"))
        let validPath id =
            intRange 0 (3*count-1) id &&
            (Adventures.pathOf id = 0 ||
             (let s = Adventures.stories.[Adventures.sectorOf id]
              visited s.First && visited s.Second))
        let validEnd id =
            validPath id && Adventures.pathOf id <> 0 &&
            (let b = Adventures.branch id
             visited b.Place && SectorPoi.doneAt log b.Job)
        Option.forall (fun ids ->
            items count validEnd ids && (ids |> Array.distinctBy Adventures.sectorOf).Length = ids.Length) log.Endings &&
        Option.forall (fun id ->
            validPath id && (Adventures.ending log (Adventures.sectorOf id)).IsNone) log.Adventure

    let private validCrew (r: SavedRun) (crew: Crew.State) =
        let validBerth (p: Crew.Berth) =
            not (isNull (box p)) && intRange -1 Crew.maxXP p.XP &&
            intRange 0 2 p.Skill && intRange 0 3 p.Job && intRange 0 2 p.Choice && bool p.Visited &&
            intRange 0 (if p.Job = 0 then 0 else Crew.duration p.Job) p.Left &&
            (p.Job <> 3 || p.Left > 0) &&
            (p.Skill = 0 || Crew.level p >= 2) &&
            (p.Choice = 0 || (p.Visited && p.XP >= 30)) &&
            (not p.Visited || p.XP >= 10) &&
            (p.XP >= 0 || p.Job = 0)
        r.Trading && intRange -1 (Crew.pilots.Length-1) crew.Wing &&
        Option.forall (fun id -> text (box id) && (Universe.tryFindSector id).IsSome) crew.Home &&
        items Crew.pilots.Length validBerth crew.Members && crew.Members.Length = Crew.pilots.Length &&
        Option.forall (fun n -> intRange 1 3 n && crew.Home.IsSome && crew.Members.[0].Choice > 0) crew.Signal &&
        (Crew.assigned crew |> Option.forall (fun p -> p.XP >= 0 && p.Job = 0)) &&
        match crew.Rescued with
        | Some rescued -> bool rescued && rescued && crew.Home.IsSome && crew.Members.[0].XP >= 0
        | None -> crew.Members.[0].XP < 0 || Crew.available r.Origin (defaultArg r.Poi SectorPoi.empty) 0

    let private validMate (r: SavedRun) mate =
        if not r.Trading then r.Phase = 1 && ship 100.0 50.0 mate
        else
            not r.Docked && Option.forall (fun (s: CapitalFlightState) -> s.Role = 0) r.Sortie &&
            (r.Crew |> Option.exists (fun crew ->
                Crew.assigned crew |> Option.exists (fun p ->
                    let hull, shield = Crew.limits crew.Wing p
                    ship hull shield mate)))

    /// Alle untrusted JSON-Felder prüfen, bevor irgendein Live-Zustand geändert wird.
    let private valid (s: SaveData) =
        let r = s.Run
        s.Version = 1 && integer (box s.Version) && range 0.0 9e15 s.SavedAt
        && bool r.Trading && text (box r.SectorId) && (Universe.tryFindSector r.SectorId |> Option.isSome)
        && intRange 0 6 r.Wave && intRange 0 2 r.Phase && range -1.0 120.0 r.PhaseTimer
        && intRange 0 14 r.Spawned && range -1.0 60.0 r.SpawnTimer
        && items 4 (intRange 0 (int EnemyRole.Clamp)) r.Patrol && intRange 0 1000000000 r.Score && intRange 0 10000000 r.Kills
        && range -1e9 1e9 r.Profit && intRange 0 10000000 r.Trips && bool r.Docked && bool r.Completed
        && intRange 1 4 r.Combo && range 0.0 8.01 r.ComboTimer
        && Option.forall (intRange 0 StoryRadio.heardMask) r.HeardContacts
        && Option.forall (fun state ->
            r.Trading && DockDialogue.valid state && (r.Crew |> Option.exists (fun c -> c.Rescued = Some true))) r.Dialogue
        && Option.forall (fun id -> r.Trading && not r.Completed && text (box id) && (Universe.tryFindSector id |> Option.isSome)) r.CourseTarget
        && Option.forall (fun id ->
            r.CourseTarget.IsSome && Some id <> r.CourseTarget && id <> r.SectorId &&
            text (box id) && (Universe.tryFindSector id |> Option.isSome)) r.CourseVia
        && Option.forall (fun stocks -> r.Trading && validWreckSalvage stocks) r.WreckSalvage
        && Option.forall (fun reserve -> r.Trading && intRange 0 Missiles.ReserveCapacity reserve) r.SalvagedMissiles
        && Option.forall (fun voices -> r.Trading && intRange 0 WreckVoices.maxMask voices && WreckVoices.valid voices) r.WreckVoices
        && Option.forall (fun entries -> r.Trading && array (box entries) && Discovery.valid entries) r.Discovery
        && Option.forall (fun origin -> r.Trading && text (box origin) && KestrelWake.validOrigin origin) r.Origin
        && Option.forall (fun mask -> r.Trading && integer (box mask) && PortWork.valid mask) r.PortPackets
        && Option.forall (fun (t: FleetDefense.Timers) ->
            r.Trading && range 0.0 1.01e9 t.CoverReady && range 0.0 1.01e9 t.ReserveReady
            && range 0.0 1.01e9 t.VeilReady) r.Defense
        && Option.forall (fun (log: SectorPoi.Log) ->
            r.Trading && intRange 0 SectorPoi.allMask log.Done && intRange 0 SectorPoi.receiverMask log.WestFix
            && (log.WestFix &&& SectorPoi.receiverMask) = log.WestFix && (log.WestFix &&& log.Done) = 0
            && validExtraJobs log
            && validAdventures r.Discovery log
            && Option.forall (intRange 0 (SectorPoi.sites.Length-1)) log.Pinned
            && Option.forall (fun key ->
                log.Pinned.IsNone && text (box key) && Discovery.validSurveyPin key &&
                (key = "th-klinik" || (r.Discovery |> Option.exists (Array.exists (fun entry -> entry = key + ":2" || entry = key + ":3"))))) log.SurveyPin) r.Poi
        && Option.forall (fun (log: OuterRoutes.FlightLog) ->
            let sector = Universe.sectors |> Array.findIndex (fun sector -> sector.Id = r.SectorId)
            r.Trading && intRange 0 ((1 <<< Universe.sectors.Length)-1) log.Finds
            && intRange 0 OuterRoutes.trapMask log.Sprung && (log.Sprung &&& OuterRoutes.trapMask) = log.Sprung
            && bool log.Tracking && bool log.Engaged
            && (not log.Engaged || (OuterRoutes.has log.Sprung sector && r.Phase = 1 &&
                r.Operation.IsNone && r.Patrol = (OuterRoutes.defenders sector |> Array.map int)))) r.OuterFlight
        && Option.forall (fun (w: Attendance.Log) -> r.Trading && intRange 1 1000000 w.Seed
                                                    && intRange 0 50000000 w.Heard) r.Watch
        && Option.forall (fun (op: SavedOp) ->
            let sector = Universe.sectors |> Array.findIndex (fun sector -> sector.Id = r.SectorId)
            r.Trading && intRange 0 60003 op.Ticket && intRange 0 ((SectorOps.places sector).Length-1) op.Site
            && range 0.0 240.0 op.Remaining && bool op.Active && bool op.Inbound
            && (not op.Inbound || (op.Active && SectorOps.kindFor Universe.sectors.[sector].DangerLevel op.Ticket = Bounty))
            && (not op.Active || (r.Phase = 1 && r.Patrol = (SectorOps.roster (SectorOps.kindFor Universe.sectors.[sector].DangerLevel op.Ticket) Universe.sectors.[sector].DangerLevel |> Array.map int)))) r.Operation
        && (r.School |> Option.forall (fun school ->
            intRange 0 FlightSchool.Dock school.Step && intRange 0 2 school.PaidTargets && r.Trading &&
            (school.Step = FlightSchool.Off ||
             (not r.Docked && r.SectorId = Universe.sectors.[0].Id &&
              (if FlightSchool.onRange school.Step then
                   r.Phase = 1 && r.Spawned = 1 && r.Patrol.Length = 1 && r.Patrol.[0] = int EnemyRole.Drone &&
                   s.Enemies.Length = 1 && (school.Step <> FlightSchool.MovingTarget || school.PaidTargets >= 1)
               else r.Phase = 2 && r.Spawned = 0 && r.Patrol.Length = 0 && s.Enemies.Length = 0)))))
        && (r.Blockade.IsSome = r.Sortie.IsSome)
        && (r.Blockade |> Option.forall (fun state -> r.Trading && Blockade.valid state && state.Started))
        && (r.Economy |> Option.forall (fun state -> r.Trading && Situations.valid (Situations.upgrade state)))
        && (r.Sortie |> Option.forall (fun f ->
            r.Trading && r.Blockade.IsSome && intRange 0 2 f.Role && intRange 0 2 f.Hits && intRange 0 3 f.Defeated
            && numbers 2 0.0 32.0 f.Guns && intRange 0 2 f.Ammo && range 0.0 CapitalFlight.lockTime f.Lock
            && range 0.0 1.0 f.Flight && range -1e8 1e8 f.Launch.X && range -1e8 1e8 f.Launch.Y && range -1e8 1e8 f.Launch.Z
            && (f.Flight = 0.0 || (f.Role <> 0 && f.Ammo < 2 && Vec3.distance f.Launch CapitalFlight.position <= CapitalFlight.range + 1.0))
            && range 0.0 1.0 f.Approach && range 0.0 100.0 f.WingHull && range 0.0 5.0 f.Volley && intRange 0 1 f.NextGun
            && range 0.0 CapitalFlight.landingTime f.Landing && (r.Blockade.Value.Lifted = (f.Hits = 2))
            && (if f.Role = 0 then f.Lock = 0.0 && f.Flight = 0.0
                else r.SectorId = Universe.sectors.[1].Id && not r.Docked && r.Blockade.Value.BomberReady && f.ParkedHull > 0.0)))
        && (r.Recovery |> Option.forall (fun state ->
            let kind = (Universe.tryFindSector r.SectorId |> Option.get).Outpost.Kind
            bool state.Latched && range 0.0 6.4 state.Progress &&
            match kind with
            | Refinery -> state.Progress <= 2.8 && (state.Latched || state.Progress = 0.0)
            | FrontierBazaar -> not state.Latched
            | OrbitalYard -> not state.Latched && (state.Progress = 0.0 || state.Progress = 1.0)
            | ResearchRelay -> not state.Latched && state.Progress <= 4.8
            | _ -> not state.Latched && state.Progress = 0.0))
        && intRange 0 1000000000 s.Wallet.Credits && intRange 0 1000000000 s.Wallet.Earned
        && intRange 0 1000000000 s.Wallet.SalvageEarned && bool s.Wallet.TurretOwned
        && Option.forall (intRange 0 15) s.Addons
        && Option.forall Research.valid s.Research
        && Option.forall validPilot s.Pilot
        && (r.Fleet |> Option.forall (fun fleet -> ShipCatalog.valid fleet && (r.Trading || fleet.Kits = 1)))
        && (let extra =
                (if s.Pilot |> Option.exists (fun p -> p.Levels.[1] >= 2) then 8 else 0) +
                (if s.Research |> Option.exists (fun rs -> Research.has rs Research.QuantumHold) then 16 else 0)
            let baseHold = ShipCatalog.hulls.[r.Fleet |> Option.map (fun fleet -> fleet.Active) |> Option.defaultValue 0].Hold
            let expansion = s.Cargo.Capacity - baseHold - extra
            integer (box s.Cargo.Capacity) && expansion >= 0 && expansion <= 24 && expansion % 8 = 0)
        && items TradeSystem.commodities.Length (intRange 0 s.Cargo.Capacity) s.Cargo.Quantities
        && validGoodsCount s.Cargo.Quantities.Length
        && (s.Cargo.Freight |> Option.forall (fun job -> r.Trading && Freight.valid job))
        && numbers s.Cargo.Quantities.Length 0.0 1e9 s.Cargo.AvgCost && savedVolume s.Cargo <= s.Cargo.Capacity
        && items 3 (intRange 0 3) s.Upgrades && s.Upgrades.Length = 3
        && Option.forall (fun value -> bool value && value) s.HullProfiles
        && Option.forall (fun value -> bool value && value) s.ModuleShares && validProtection s
        && validMarkets r.SectorId s.Markets
        && Option.forall (validCrew r) r.Crew
        && Option.forall (fun mate -> s.WingLost <> Some true && validMate r mate) s.Wing
        && Option.forall bool s.WingLost && (s.WingLost <> Some true || (not r.Trading && r.Phase = 1))
        && items 16 (fun e ->
            intRange 0 15 e.Index && intRange 0 (int EnemyRole.Clamp) e.Role &&
            Option.forall bool e.Jettisoned && brain e.Brain && ship 10000.0 10000.0 e.Ship &&
            Option.forall (fun status ->
                AI.nimble (enum<EnemyRole> e.Role) &&
                (status = "spent" || (status = "active" && e.Brain.State = 3))) e.Breakaway) s.Enemies
        && (s.Enemies |> Array.map (fun e -> e.Index) |> Array.distinct |> Array.length) = s.Enemies.Length
        && items 1024 (intRange 0 (AsteroidField.Variants-1)) s.Asteroids.Variants
        && items 1024 (intRange 0 2) s.Asteroids.Ore && s.Asteroids.Ore.Length = s.Asteroids.Variants.Length
        && numbers (s.Asteroids.Variants.Length*16) -1e9 1e9 s.Asteroids.Data
        && (s.Asteroids.Variants |> Array.mapi (fun i _ -> range 0.01 1000.0 s.Asteroids.Data.[i*16+6] && s.Asteroids.Data.[i*16+15] > 0.0) |> Array.forall id)
        && items 512 (intRange 0 (int Team.Wingman)) s.Lasers.Teams && numbers (s.Lasers.Teams.Length*12) -1e9 1e9 s.Lasers.Data
        && (s.Lasers.Teams |> Array.mapi (fun i _ -> range 0.0 5.0 s.Lasers.Data.[i*12+10] && range 0.0 10000.0 s.Lasers.Data.[i*12+11]) |> Array.forall id)
        && Option.forall (items 512 (fun i -> intRange 0 (s.Lasers.Teams.Length - 1) i && s.Lasers.Teams.[i] = 0)) s.Lasers.Piercing
        // Der Stachel hängt am Schiff und fliegt nie als freies Geschoss, Dornen und Speichel schon.
        && Option.forall (fun effects -> items 512 (fun effect -> intRange 1 (int ShipBreakup.Cause.Sickle) effect || effect = int ShipBreakup.Cause.Thorn || effect = int ShipBreakup.Cause.Spit) effects
                                         && effects.Length = s.Lasers.Teams.Length) s.Lasers.ShotEffects
        && items 96 (fun p -> vec p.Position && numbers 3 -1000.0 1000.0 p.Velocity && intRange 1 6 p.Kind && intRange 1 (if p.Kind = 2 then 2 else 1) p.Quantity && range 0.0 90.0 p.Life) s.Pickups
        && validTurret s.Turret
        && Option.forall (fun pods ->
            r.Fleet |> Option.exists (fun fleet -> fleet.Active = ShipCatalog.Vrak)
            && items VrakSystems.Seats (fun (pod: VrakSystems.Captive) ->
                intRange 0 (VrakSystems.Seats - 1) pod.Seat && range 1.0 200.0 pod.Full && range 0.0 pod.Full pod.Strength) pods
            && (pods |> Array.map (fun pod -> pod.Seat) |> Array.distinct |> Array.length) = pods.Length) s.Pods
        && (s.DaaTurrets |> Option.forall (fun heads ->
            r.Fleet |> Option.exists (fun fleet ->
                let count = (ShipCatalog.turretMounts fleet.Active).Length
                count > 0 && items count validTurret heads && heads.Length = count)))
        && range 0.0 1e9 s.WorldTime && integer (box s.RandomState) && range 1.0 4294967295.0 s.RandomState
        && intRange 0 1 s.Settings.Camera && bool s.Settings.Muted && bool s.Settings.InvertPitch && range 0.0001 0.02 s.Settings.Sensitivity
        && (let sector = Universe.tryFindSector r.SectorId |> Option.get
            let roles = if r.Trading then r.Patrol else (Mission.stage r.Wave).Enemies |> Array.map int
            let log = defaultArg r.Marauders Marauders.empty
            let sites = Marauders.sites (Universe.sectors |> Array.findIndex (fun s -> s.Id = sector.Id))
            (r.Trading || sector.Id = (Universe.sectorByIndex (max 0 (r.Wave-1))).Id)
            && (r.Trading || r.Marauders.IsNone)
            && Option.forall (fun (leg: RouteInterception) ->
                r.Trading && not r.Docked && not r.Completed && not (Marauders.engaged log)
                && (r.Phase = 1 || r.Phase = 2) && r.Spawned = r.Patrol.Length && TradeRoutes.validPatrol r.Patrol
                && bool leg.FromGate && (sector.Gates |> Array.exists (fun gate -> gate.TargetSectorId = leg.DestinationId))
                && Option.forall (fun (f: CapitalFlightState) -> f.Role = 0) r.Sortie
                && Option.forall (fun (f: OuterRoutes.FlightLog) -> not f.Engaged) r.OuterFlight
                && Option.forall (fun (op: SavedOp) -> not op.Active) r.Operation
                && Option.forall (fun (school: FlightSchoolState) -> school.Step = FlightSchool.Off) r.School) r.Interception
            && intRange 0 ((1 <<< sites.Length) - 1) log.Spent && intRange -1 (sites.Length - 1) log.Active
            && (if Marauders.engaged log then
                    (log.Spent &&& (1 <<< log.Active)) <> 0 && r.Phase = 1 && not r.Docked
                    && r.Spawned = r.Patrol.Length && r.Patrol = (sites.[log.Active].Roster |> Array.map int)
                    && Option.forall (fun (f: CapitalFlightState) -> f.Role = 0) r.Sortie
                    && Option.forall (fun (op: SavedOp) -> not op.Active) r.Operation
                    && Option.forall (fun (school: FlightSchoolState) -> school.Step = FlightSchool.Off) r.School
                else r.Patrol |> Array.forall (fun role -> role <= int EnemyRole.Blocker))
            && (not r.Trading || r.Wave = 0)
            && r.Spawned <= roles.Length
            && (r.Phase <> 1 || (r.Spawned > 0 && roles.Length > 0 && (r.Trading || r.Wave > 0)))
            && (r.Phase = 1 || s.Enemies.Length = 0)
            && (s.Enemies |> Array.forall (fun e ->
                let profile = EnemyProfiles.profile (enum<EnemyRole> e.Role)
                let level = if r.Trading then sector.DangerLevel-1 else r.Wave-1
                let scale = 1.0 + float (max 0 (min 12 (level-1))) * 0.04
                e.Index < r.Spawned && e.Role = roles.[e.Index] && e.Ship.Status.[0] <= profile.Hull*scale && e.Ship.Status.[1] <= profile.Shield*scale))
            && (not r.Completed || (not r.Trading && r.Wave = 6 && s.Enemies.Length = 0))
            && (not r.Docked || Vec3.distance (Vec3(s.Player.Position.[0],s.Player.Position.[1],s.Player.Position.[2])) sector.Outpost.Position <= sector.Outpost.DockRadius + 0.01))

    let decode (json: string) : Result<SaveData,string> =
        try
            if System.String.IsNullOrWhiteSpace json || json.Length > 2000000 then Error "Die Spielstandsdatei ist leer oder zu groß."
            else
                let data = parse json
                if data.Version <> 1 then Error "Diese Spielstand-Version wird noch nicht unterstützt. Die Datei bleibt unverändert."
                elif valid data then Ok (migrateProtection data)
                else Error "Der Spielstand enthält ungültige oder unvollständige Daten."
        with _ -> Error "Die Datei ist kein gültiger Fable-Space-Spielstand."

    let isValid json = match decode json with Ok _ -> true | Error _ -> false
    let private v (p: Vec3) = [|p.X;p.Y;p.Z|]
    let private q (p: Quat) = [|p.X;p.Y;p.Z;p.W|]
    let private vector (p: float[]) = Vec3(p.[0],p.[1],p.[2])
    let private rotation (p: float[]) = Quat.normalize (Quat(p.[0],p.[1],p.[2],p.[3]))
    let captureTurret (t: AutoTurret) : SavedTurret =
        { Rotation=q t.Rotation; Cooldown=max 0.0 t.Cooldown; Target=t.Target; LastBarrel=t.LastBarrel }

    let private restoreTurret (t: AutoTurret) (saved: SavedTurret) =
        Turret.reset t
        t.Rotation <- rotation saved.Rotation
        t.Cooldown <- saved.Cooldown
        t.Target <- saved.Target
        t.LastBarrel <- saved.LastBarrel

    let restoreBattery (heads: AutoTurret[]) (data: SaveData) =
        match data.DaaTurrets with
        | Some saved -> Array.iter2 restoreTurret heads saved
        | None -> Array.iter Turret.reset heads

    let private flag b = if b then 1.0 else 0.0
    let private captureShip (s: Ship) =
        let sys = s.Systems
        { Position=v s.Position; Rotation=q s.Rotation; Velocity=v s.Velocity
          Systems=if sys.Enabled then Some (Array.concat [| sys.Faults; [|sys.Heat; flag sys.Hot; float (int sys.Power); flag sys.Directed|]; sys.Fields |]) else None
          Motion=[|s.PitchRate;s.YawRate;s.RollRate;s.Boost|]
          Status=[|s.Hull;s.Shield;max 0.0 s.ShieldDelay;max 0.0 s.FireCooldown;s.Overdrive|]
          Controls=[|s.Controls.Pitch;s.Controls.Yaw;s.Controls.Roll;s.Controls.Throttle;flag s.Controls.Boost;flag s.Controls.Brake;flag s.Controls.Fire|] }
    let private captureBrain (b: AiBrain) =
        { State=(match b.State with AiState.Patrol -> 0 | AiState.Chase -> 1 | AiState.Attack -> 2 | AiState.Evade -> 3)
          Timing=[|b.StateTime;b.ThinkTimer;b.HealthAtEntry;b.AttackDuration;b.EvadeDuration;b.WeaponCharge|]
          Firing=b.FiringBurst; Home=v b.Home; Waypoint=v b.Waypoint; Evade=v b.EvadeDirection; Aim=v b.AimPoint }

    let capture run settings now (world: World) (brains: AiBrain[]) (wallet: Wallet) (cargo: CargoHold) (markets: StationMarket[]) levels (turret: AutoTurret) (pickups: ResizeArray<MineralPickup>) =
        { Version=1; HullProfiles=Some true; ModuleShares=Some true; SavedAt=now; Run=run; Settings=settings; Wallet=wallet; Cargo=cargo; Upgrades=levels
          Markets=markets |> Array.map (fun m -> {SectorId=m.SectorId;Stocks=m.Entries |> Array.map (fun e -> e.Stock)})
          Player=captureShip world.Player
          Wing=world.Wingman |> Option.filter (fun wing -> wing.Alive) |> Option.map captureShip
          WingLost=world.Wingman |> Option.map (fun wing -> not wing.Alive)
          Pods=world.Player.Vrak |> Option.map VrakSystems.captives |> Option.filter (fun pods -> pods.Length > 0)
          Enemies=world.Enemies |> Array.mapi (fun i e ->
              if e.Alive then
                  let b = brains.[i]
                  Some { Index=i; Role=int b.Role; Ship=captureShip e; Brain=captureBrain b
                         Breakaway =
                             if b.State = AiState.Evade && b.Maneuver = AiManeuver.Breakaway then Some "active"
                             elif b.ThreatWatch.Salvo = CombatThreat.Answered then Some "spent"
                             else None
                         Jettisoned=if b.Jettisoned then Some true else None }
              else None) |> Array.choose id
          Asteroids={Data=Array.init (world.Asteroids.Count*16) (fun i -> float world.Asteroids.Data.[i]);Variants=Array.init world.Asteroids.Count (fun i -> int world.Asteroids.Variant.[i]);Ore=Array.init world.Asteroids.Count (fun i -> int world.Asteroids.Ore.[i])}
          Lasers={Data=Array.init (world.Lasers.Count*12) (fun i -> float world.Lasers.Data.[i]);Teams=Array.init world.Lasers.Count (fun i -> int world.Lasers.Team.[i])
                  Piercing=Some [| for i in 0 .. world.Lasers.Count-1 do if world.Lasers.Piercing.[i] <> 0uy then yield i |]
                  ShotEffects=Some (Array.init world.Lasers.Count (fun i -> int world.Lasers.ShotEffect.[i]))}
          Pickups=pickups |> Seq.map (fun p -> {Position=v p.Position;Velocity=v p.Velocity;Kind=p.Kind;Quantity=p.Quantity;Life=p.Life}) |> Seq.toArray
          Turret=captureTurret turret; DaaTurrets=None
          WorldTime=world.Time;RandomState=float world.Rng.State;Pilot=Some world.Pilot;Addons=Some wallet.Addons;Research=None }

    let private restoreShip (data: SavedShip) (s: Ship) =
        Ship.reset s (vector data.Position) (rotation data.Rotation)
        data.Systems |> Option.iter (fun a ->
            let sys = s.Systems
            sys.Enabled <- true
            Array.blit a 0 sys.Faults 0 7
            sys.Heat <- a.[7]
            sys.Hot <- a.[8] = 1.0
            sys.Power <- enum<CombatCore.Priority> (int a.[9])
            sys.Directed <- a.[10] = 1.0
            Array.blit a 11 sys.Fields 0 4)
        s.Velocity <- vector data.Velocity
        s.PitchRate <- data.Motion.[0]; s.YawRate <- data.Motion.[1]; s.RollRate <- data.Motion.[2]; s.Boost <- data.Motion.[3]
        s.Hull <- data.Status.[0]; s.Shield <- data.Status.[1]; s.ShieldDelay <- data.Status.[2]; s.FireCooldown <- data.Status.[3]; s.Overdrive <- data.Status.[4]
        s.Controls.Throttle <- data.Controls.[3]
        if s.Team = Team.Enemy then
            s.Controls.Pitch <- data.Controls.[0]; s.Controls.Yaw <- data.Controls.[1]; s.Controls.Roll <- data.Controls.[2]
            s.Controls.Boost <- data.Controls.[4] = 1.0; s.Controls.Brake <- data.Controls.[5] = 1.0; s.Controls.Fire <- data.Controls.[6] = 1.0

    /// Nur mit erfolgreich decodierten Daten aufrufen; keine Web-/Dateizugriffe.
    let restore (data: SaveData) (world: World) (brains: AiBrain[]) (wallet: Wallet) (cargo: CargoHold) (markets: StationMarket[]) (levels: int[]) (turret: AutoTurret) (pickups: ResizeArray<MineralPickup>) =
        Array.blit data.Upgrades 0 levels 0 3
        Mission.resetPlayer world.Player
        World.reset world 0
        wallet.Credits <- data.Wallet.Credits; wallet.Earned <- data.Wallet.Earned; wallet.SalvageEarned <- data.Wallet.SalvageEarned; wallet.TurretOwned <- data.Wallet.TurretOwned; wallet.Addons <- data.Addons |> Option.defaultValue 0
        TradeSystem.resetCargo cargo data.Cargo.Capacity
        cargo.Freight <- data.Cargo.Freight
        Array.blit data.Cargo.Quantities 0 cargo.Quantities 0 data.Cargo.Quantities.Length
        Array.blit data.Cargo.AvgCost 0 cargo.AvgCost 0 data.Cargo.AvgCost.Length
        for i in 0 .. markets.Length-1 do
            let market = TradeSystem.createMarket Universe.sectors.[i]
            data.Markets |> Array.tryFind (fun saved -> saved.SectorId = market.SectorId)
            |> Option.iter (fun saved -> TradeSystem.restoreStocks market saved.Stocks)
            markets.[i] <- market
        let sector = Universe.tryFindSector data.Run.SectorId |> Option.get
        world.SectorIndex <- Universe.sectors |> Array.findIndex (fun s -> s.Id = sector.Id)
        world.Pilot <-
            match data.Pilot with
            | Some p -> { p with Levels = Array.copy p.Levels }
            | None ->
                let p = PilotSkills.create ()
                if data.Run.Trading then PilotSkills.visit p world.SectorIndex
                else for i in 0 .. world.SectorIndex do PilotSkills.visit p i
                p
        Research.applyLoadout (defaultArg data.Research (Research.create ())) world.Player levels world.Pilot
            (defaultArg data.Run.Fleet (ShipCatalog.create ()))
        if inBomber data then Mission.configureBomber world.Player
        restoreShip data.Player world.Player
        world.Player.Vrak |> Option.iter (fun hunter -> VrakSystems.restore hunter (defaultArg data.Pods Array.empty))
        // Frühe Crew-Spielstände können einen Wingman ohne Basis enthalten.
        // Die Personalakte bleibt erhalten, die Eskorte ruht bis zum Kauf.
        let canFly = not data.Run.Trading || Option.exists (fun (c: Crew.State) -> c.Home.IsSome) data.Run.Crew
        if canFly && (data.Wing.IsSome || data.WingLost = Some true) then
            let wing =
                match data.Run.Crew with
                | Some crew -> Crew.escort crew world.Player
                | None -> Wingman.createEscort world.Player
            match data.Wing with
            | Some saved -> restoreShip saved wing
            | None -> wing.Alive <- false
            world.Wingman <- Some wing
        else world.Wingman <- None
        let level = if data.Run.Trading then sector.DangerLevel-1 else data.Run.Wave-1
        let aether = not data.Run.Trading || (data.Run.Sortie |> Option.exists (fun f -> f.Role <> 0))
        for enemy in data.Enemies do
            let s, b = world.Enemies.[enemy.Index], brains.[enemy.Index]
            EnemyProfiles.configureEncounter s (enum<EnemyRole> enemy.Role) level aether data.Run.Interception.IsSome
            restoreShip enemy.Ship s
            b.Role <- enum<EnemyRole> enemy.Role
            b.Jettisoned <- defaultArg enemy.Jettisoned false
            b.ThreatWatch.Salvo <- if enemy.Breakaway.IsSome then CombatThreat.Answered else CombatThreat.Watching
            b.Maneuver <- if enemy.Breakaway = Some "active" then AiManeuver.Breakaway else AiManeuver.Standard
            b.State <- [|AiState.Patrol;AiState.Chase;AiState.Attack;AiState.Evade|].[enemy.Brain.State]
            let timing = enemy.Brain.Timing
            b.StateTime <- timing.[0]; b.ThinkTimer <- timing.[1]; b.HealthAtEntry <- timing.[2]; b.AttackDuration <- timing.[3]; b.EvadeDuration <- timing.[4]; b.WeaponCharge <- timing.[5]
            b.FiringBurst <- enemy.Brain.Firing; b.Home <- vector enemy.Brain.Home; b.Waypoint <- vector enemy.Brain.Waypoint; b.EvadeDirection <- vector enemy.Brain.Evade; b.AimPoint <- vector enemy.Brain.Aim
        world.Asteroids.Count <- data.Asteroids.Variants.Length
        for i in 0 .. data.Asteroids.Data.Length-1 do world.Asteroids.Data.[i] <- float32 data.Asteroids.Data.[i]
        for i in 0 .. world.Asteroids.Count-1 do
            world.Asteroids.Variant.[i] <- byte data.Asteroids.Variants.[i]
            world.Asteroids.Ore.[i] <- byte data.Asteroids.Ore.[i]
        world.Lasers.Count <- data.Lasers.Teams.Length
        for i in 0 .. data.Lasers.Data.Length-1 do world.Lasers.Data.[i] <- float32 data.Lasers.Data.[i]
        for i in 0 .. world.Lasers.Count-1 do
            world.Lasers.Team.[i] <- byte data.Lasers.Teams.[i]
            world.Lasers.Owner.[i] <- byte CombatVfx.OwnerUnknown
            world.Lasers.ShotEffect.[i] <-
                match data.Lasers.ShotEffects with
                | Some effects -> byte effects.[i]
                | None when data.Lasers.Teams.[i] = int Team.Enemy -> byte ShipBreakup.Cause.Hostile
                | _ -> byte ShipBreakup.Cause.Laser
            world.Lasers.Piercing.[i] <- 0uy
            world.Lasers.Leg.[i] <- 0uy
            world.Lasers.Cuts.[i] <- 0
        data.Lasers.Piercing |> Option.iter (Array.iter (fun i -> world.Lasers.Piercing.[i] <- 1uy))
        // Fliegende Klingen stecken nach dem Laden wieder im Kiefer.
        for i in world.Lasers.Count-1 .. -1 .. 0 do
            if world.Lasers.ShotEffect.[i] = byte ShipBreakup.Cause.Sickle then LaserPool.kill world.Lasers i
        pickups.Clear()
        for p in data.Pickups do pickups.Add {Position=vector p.Position;Velocity=vector p.Velocity;Kind=p.Kind;Quantity=p.Quantity;Life=p.Life}
        restoreTurret turret data.Turret
        world.Time <- data.WorldTime
        world.Rng.State <- uint32 data.RandomState
