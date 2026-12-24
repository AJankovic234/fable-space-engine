namespace SpaceEngine

// =====================================================================================
//  AI.fs  -  Steuerung der Gegner-Schiffe
//
//  Zustandsmaschine:
//
//      Patrol --(Spieler entdeckt)--> Chase --(in Reichweite)--> Attack
//         ^                             ^                           |
//         |                             |          (zu nah / zu lange / beschossen)
//         +---(Spieler zerstoert)-------+---(Ausweichen beendet)-- Evade
//
//  Jede Fraktion kämpft als Verband anders (CombatDoctrine, verteilt in "brief"):
//      AETHER       Linie neben dem Führungsschiff, gemeinsame Salven, nur ein Strahl zugleich.
//                   Fällt das Führungsschiff, stockt der Angriff.
//      Nox          Rudel. Der Gejagte lockt weg, die anderen gehen ins Heck. Wägt die Beute
//                   gegen das Risiko für das eigene Schiff ab.
//      Marauder     Falle. Alle halten das Feuer bis zur gemeinsamen Eröffnung, danach grobes
//                   Streufeuer und Deckung hinter Brocken oder der Klammer.
//  Darunter bleibt die Rumpfrolle:
//      Drohne       Schwarm: rueckt zusammen, kreist und feuert im gemeinsamen Takt.
//      Spaeher      Flanke: kommt von der Seite, kurzer Vorbeiflug, loest sich mit Sprint.
//      Kanonenboot  haelt Abstand, zeigt in der Feuerpause die Breitseite, weicht Nahkampf aus.
//      Bomber       Anlauf mit Nachbrenner, eingefrorene schwere Salve, dreht ab.
//      Korvette     drei Phasen nach Huelle: Buggeschuetze, dazu Batteriefaecher, am Ende Nahkampf.
//
//  Die KI erzeugt ausschliesslich Steuerbefehle (ShipControls). Geflogen wird mit
//  demselben Flugmodell wie der Spieler - Gegner haben also dieselbe Traegheit
//  und koennen genauso ausmanoevriert werden.
//
//  Die Entscheidungen ("think") laufen pro Gegner mit 30 Hz und zeitlich versetzt;
//  zwischen zwei Entscheidungen bleiben die Steuerbefehle stehen. Das haelt die
//  Zahl kurzlebiger Vec3-Objekte klein und kostet keine spuerbare Praezision.
// =====================================================================================

open System
open Fable.Core

type AiState =
    /// Fliegt Wegpunkte um den eigenen Startbereich ab.
    | Patrol
    /// Hat den Spieler entdeckt und schliesst mit Vollschub auf.
    | Chase
    /// In Schussweite: haelt vor und feuert.
    | Attack
    /// Bricht den Angriff ab und entfernt sich im Zickzack.
    | Evade

/// Erkennbares Flugmanöver für die Zielanzeige. Die Ursache eines
/// abgebrochenen Anflugs ist für fremde Sensoren nicht erkennbar.
type AiManeuver =
    | Standard = 0
    | Line = 1
    | Reserve = 2
    | Pincer = 3
    | Withdrawal = 4
    /// Bricht aus der Schusslinie des Spielers aus.
    | Jink = 5
    /// Sitzt im Heck des Spielers und hält dort den Abstand.
    | Tail = 6
    | Guard = 7
    | Shelter = 8
    | Advance = 9
    | Regroup = 10
    | Breakaway = 11
    | Extend = 12
    /// AETHER: Führungsschiff verloren, die Linie wartet auf einen neuen Feuerbefehl.
    | Leaderless = 13
    /// Nox: lässt sich jagen, damit die anderen ins Heck kommen.
    | Bait = 14
    /// Nox: schleicht am Visier vorbei nach hinten.
    | Stalk = 15
    /// Marauder: hält das Feuer, bis alle in Reichweite sind.
    | Trap = 16
    /// Nox: schleicht im Schatten von Brocken heran.
    | Sneak = 17
    /// Marauder: taucht unter dem Spieler durch und zieht von unten hoch.
    | Rise = 18

type AiBrain =
    { mutable Role: EnemyRole
      mutable State: AiState
      mutable Maneuver: AiManeuver
      mutable AvoidingShip: bool
      mutable Defense: SystemDefense.Plan option
      Morale: CombatMorale.State
      Personality: PilotPersonality.State
      /// Aufgabe im Verband der eigenen Fraktion.
      Order: CombatDoctrine.State
      /// Sekunden seit Eintritt in den aktuellen Zustand.
      mutable StateTime: float
      /// Zeit bis zur naechsten Entscheidung.
      mutable ThinkTimer: float
      mutable Home: Vec3
      mutable Waypoint: Vec3
      mutable EvadeDirection: Vec3
      /// Huelle + Schild beim Eintritt in den Zustand (erkennt erlittenen Schaden).
      mutable HealthAtEntry: float
      mutable AttackDuration: float
      mutable EvadeDuration: float
      /// Zuletzt berechneter Vorhaltepunkt in Weltkoordinaten (fuer HUD/Debug).
      mutable AimPoint: Vec3
      /// Sichtbare Aufladung vor einer Salve (0..1); Main zeichnet die Warnleuchten.
      mutable WeaponCharge: float
      mutable FiringBurst: bool
      /// Individueller Phasenversatz, damit nicht alle Gegner synchron wackeln.
      Phase: float
      // ---- Rollentaktik. Steht nicht im Spielstand; AI.resync leitet sie nach dem Laden ab. ----
      /// +1/-1: Flanken- und Kreisrichtung; Spaeher wechseln sie nach jedem Anflug.
      mutable Side: float
      /// Schwere Salven frieren waehrend der Aufladung den Kurs des Spielers ein (Ort, Geschwindigkeit,
      /// Weltzeit) und feuern entlang dieser Bahn: wer danach den Kurs wechselt, weicht aus.
      mutable Locked: bool
      mutable Lock: Vec3
      mutable LockVelocity: Vec3
      mutable LockTime: float
      /// Korvette: 1..3, steigt mit sinkender Huelle.
      mutable BossPhase: int
      /// Beim Phasenwechsel gesetzt; Encounters.takeEscortCall holt es ab.
      mutable EscortCall: bool
      mutable BatteryTimer: float
      /// Beginn des laufenden Salventakts in StateTime. Wer noch dreht, schiebt ihn vor sich her.
      mutable SalvoStart: float
      /// Die Nase käme zu spät: diese Salve im gemeinsamen Takt aussetzen.
      mutable SalvoHeld: bool
      /// Restzeit des Schildstosses nach einem Phasenwechsel (Korvette unverwundbar).
      mutable PhaseShift: float
      // ---- Kurvenkampf. Steht ebenfalls nicht im Spielstand. ----
      /// Können des Piloten, 0 (Neuling) bis 1 (Ass): Reaktionszeit, Zielfehler, Ausdauer im Heck.
      Skill: float
      Style: PilotTactics.Style
      Tactics: PilotTactics.State
      Contact: PilotFlight.Contact
      Pair: TeamTactics.State
      mutable EscortPost: Vec3 option
      /// Im Simulator kommt ein Späher schon vor dem ersten Vorbeiflug unter Feuer.
      mutable AlertRange: float
      mutable Jettisoned: bool
      /// Sekunden im Visier des Spielers. Negativ: Er hat gerade reagiert und fliegt sein
      /// Programm weiter, ohne erneut auszubrechen - das Schussfenster des Spielers.
      mutable Sighted: float
      /// Restzeit des laufenden Ausbruchs aus der Schusslinie.
      mutable Jink: float
      ThreatWatch: CombatThreat.Watch
      /// Bei einem erkannten Geschoss quer zu dessen Relativgeschwindigkeit ausbrechen.
      mutable DodgeAxis: Vec3
      /// +1/-1: Seite des Ausbruchs, wechselt jedes Mal.
      mutable JinkTurn: float }

[<RequireQualifiedAccess>]
module AI =

    let private fleetOrder = CombatDoctrine.Aether
    let private ambushOrder = CombatDoctrine.Ambush

    /// Ein Trainingsstil schlägt einen Flug vor. Nur die KI erteilt den
    /// Steuerbefehl und prüft anschließend Nachbarn und Kollisionskurs.
    type StyleOrder =
        | Course of direction: Vec3 * throttle: float * boost: bool * brake: bool
        | Attitude of pitch: float * yaw: float * roll: float * throttle: float * boost: bool
        | Speed of throttle: float * boost: bool
        | Withdraw of duration: float

    type StyleDecision = int -> AiBrain -> Ship -> bool -> StyleOrder option

    /// Nox sieht die Ladung, nicht das Konto oder den Einkaufspreis des Piloten.
    let prizeValue (cargo: CargoHold) =
        let mutable value = match cargo.Freight with Some freight -> freight.Fee | None -> 0
        for i in 0 .. cargo.Quantities.Length - 1 do
            value <- value + cargo.Quantities.[i] * TradeSystem.commodities.[i].BasePrice
        min 1.0 (float value / 420.0)

    /// Abstand zwischen zwei Entscheidungen (30 Hz).
    [<Literal>]
    let ThinkInterval = 0.03333333333333333

    /// cos(1.5 Grad): gefeuert wird nur, wenn die Nase so genau auf dem Vorhaltepunkt liegt
    /// (in 200 Einheiten Entfernung sind das rund 5 Einheiten Abweichung).
    [<Literal>]
    let FireConeCos = 0.99966

    /// Ruderverzug, bis sich die Drehrate aufgebaut hat (s), und größter Winkel der Feuerfreigabe (rad).
    [<Literal>]
    let private TurnLag = 0.12

    [<Literal>]
    let private MaxFireCone = 0.06

    /// Zeit zum Einrollen und Ausrichten vor einer Salve (s).
    [<Literal>]
    let private TurnReserve = 0.7

    // Fable erzeugt fuer jeden feldlosen DU-Fall bei jeder Verwendung ein neues
    // Objekt. Diese einmal angelegten Instanzen machen Zustandswechsel allokationsfrei.
    let private patrol = Patrol
    let private chase = Chase
    let private attack = Attack
    let private evade = Evade

    let private threat = JS.Constructors.Float32Array.Create 3

    /// Ab diesem Anteil der Aufladung steht der Zielpunkt schwerer Salven fest.
    [<Literal>]
    let LockAt = 0.75

    /// Im Visier: so nah und so genau liegt die Nase des Spielers auf dem Schiff (cos 7 Grad).
    [<Literal>]
    let SightRange = 300.0

    [<Literal>]
    let SightCone = 0.9925

    /// Ab diesem Können bricht ein Pilot schon aus, wenn er nur anvisiert wird.
    [<Literal>]
    let AceSkill = PilotSkill.Ace

    /// Hinter dem Spieler: mehr als 110 Grad neben seiner Nase.
    [<Literal>]
    let TailBearing = -0.35

    /// Neulinge reagieren nach gut einer halben Sekunde im Feuer, Asse nach einer Fünftelsekunde.
    let reactionTime (brain: AiBrain) = CombatThreat.reactionTime brain.Skill

    /// Dauer eines Ausbruchs und die Pause danach, in der der Pilot nicht erneut reagiert.
    let jinkTime (brain: AiBrain) = CombatThreat.jinkTime brain.Skill
    let jinkWindow (brain: AiBrain) = CombatThreat.jinkWindow brain.Skill

    /// So lange bleibt ein Späher über seine Angriffszeit hinaus im Heck des Spielers.
    let tailPatience (brain: AiBrain) = 3.0 + 4.0 * brain.Skill

    /// Wendige Rümpfe führen Kurvenkämpfe; schwere Schiffe halten ihre Linie.
    let nimble (role: EnemyRole) =
        role = EnemyRole.Scout || role = EnemyRole.Blocker || role = EnemyRole.Splinter

    /// Abstand zwischen zwei Batteriefaechern der Korvette.
    [<Literal>]
    let BatteryInterval = 0.34

    /// Korvettenphase aus der Huelle: ueber zwei Drittel 1, ueber ein Drittel 2, darunter 3.
    let bossPhase (ship: Ship) : int =
        let hull = if ship.MaxHull > 0.0 then ship.Hull / ship.MaxHull else 1.0
        if hull > 0.66 then 1 elif hull > 0.33 then 2 else 3

    /// Pause zwischen zwei Salven; die Korvette verkuerzt sie in ihrer letzten Phase.
    let restTime (brain: AiBrain) (profile: EnemyProfile) : float =
        if brain.Role = EnemyRole.Commander && brain.BossPhase >= 3 then profile.RestTime * EnemyProfiles.EnragedRest
        else profile.RestTime

    let createBrain (index: int) : AiBrain =
        { Role = EnemyRole.Drone
          State = patrol
          Maneuver = AiManeuver.Standard
          AvoidingShip = false
          Defense = None
          Morale = CombatMorale.create ()
          Personality = PilotPersonality.create ()
          Order = CombatDoctrine.create ()
          StateTime = 0.0
          // Versetzte Entscheidungszeitpunkte verteilen die Last ueber die Frames
          ThinkTimer = float index * ThinkInterval * 0.37
          Home = Vec3.zero
          Waypoint = Vec3.zero
          EvadeDirection = Vec3.unitX
          HealthAtEntry = 0.0
          AttackDuration = 6.0
          EvadeDuration = 2.5
          AimPoint = Vec3.zero
          WeaponCharge = 0.0
          FiringBurst = false
          Phase = float index * 1.618
          Side = (if index % 2 = 0 then 1.0 else -1.0)
          Locked = false
          Lock = Vec3.zero
          LockVelocity = Vec3.zero
          LockTime = 0.0
          BossPhase = 1
          EscortCall = false
          BatteryTimer = 0.0
          SalvoStart = 0.0
          SalvoHeld = false
          PhaseShift = 0.0
          // Goldener Schnitt: jede Staffel mischt Neulinge, Erfahrene und Asse; Slot 0 liegt in der Mitte.
          Skill = (0.5 + float index * 0.6180339887) % 1.0
          // Feste Zuordnung pro Staffelplatz, unabhängig von Rang und Ausrüstung.
          Style = match (index + index / 3) % 3 with
                  | 1 -> PilotTactics.Style.Offensive
                  | 2 -> PilotTactics.Style.Defensive
                  | _ -> PilotTactics.Style.Adaptive
          Tactics = PilotTactics.create ()
          Contact = PilotFlight.create ()
          Pair = TeamTactics.create ()
          EscortPost = None
          AlertRange = SightRange
          Jettisoned = false
          Sighted = 0.0
          Jink = 0.0
          ThreatWatch = CombatThreat.create ()
          DodgeAxis = Vec3.zero
          JinkTurn = (if index % 2 = 0 then 1.0 else -1.0) }

    let private enter (brain: AiBrain) (ship: Ship) (state: AiState) =
        brain.State <- state
        PilotPersonality.cancel brain.Personality
        brain.Order.Post <- None
        brain.Order.Cover <- None
        if state = Chase then brain.Order.Below <- Vec3.zero
        brain.Defense <- None
        brain.Morale.Rally <- -1
        brain.Maneuver <- AiManeuver.Standard
        brain.StateTime <- 0.0
        brain.SalvoStart <- 0.0
        brain.SalvoHeld <- false
        brain.HealthAtEntry <- ship.Hull + ship.Shield

    let private resetDanger (brain: AiBrain) =
        brain.Defense <- None
        PilotTactics.reset brain.Tactics
        PilotFlight.clear brain.Contact
        TeamTactics.clear brain.Pair
        brain.EscortPost <- None
        brain.Sighted <- 0.0
        brain.Jink <- 0.0
        brain.DodgeAxis <- Vec3.zero
        brain.ThreatWatch.Exposure <- 0.0

    /// Nach dem (Re-)Spawn sofort aufschliessen; die konfigurierte Rolle bleibt erhalten.
    let reset (brain: AiBrain) (ship: Ship) (home: Vec3) =
        brain.AvoidingShip <- false
        ship.Systems.Breach <- None
        brain.ThreatWatch.Salvo <- CombatThreat.Watching
        PilotPersonality.set brain.Personality PilotPersonality.Kind.Standard
        CombatMorale.reset brain.Morale
        CombatDoctrine.reset brain.Order
        brain.Jettisoned <- false
        brain.Home <- home
        brain.Waypoint <- home
        brain.AimPoint <- home
        brain.WeaponCharge <- 0.0
        brain.FiringBurst <- false
        brain.Locked <- false
        brain.BossPhase <- 1
        brain.EscortCall <- false
        brain.BatteryTimer <- 0.0
        brain.PhaseShift <- 0.0
        resetDanger brain
        brain.ThinkTimer <- (brain.Phase % 1.0) * ThinkInterval
        enter brain ship chase

    /// Nach dem Laden: Taktikfelder aus dem gespeicherten Zustand ableiten, ohne dass die
    /// Korvette ihren Phasenwechsel (Schild, Eskortenruf) ein zweites Mal ausloest.
    let resync (world: World) (brains: AiBrain[]) =
        for i in 0 .. brains.Length - 1 do
            let brain = brains.[i]
            brain.AvoidingShip <- false
            world.Enemies.[i].Systems.Breach <- None
            CombatMorale.reset brain.Morale
            CombatDoctrine.reset brain.Order
            // Ein geladenes Gefecht läuft schon, die Falle ist längst zu.
            brain.Order.Sprung <- true
            PilotPersonality.campaign brain.Personality brain.Role world.SectorIndex i
            let breaking = brain.State = evade && brain.Maneuver = AiManeuver.Breakaway
            if not breaking then brain.Maneuver <- AiManeuver.Standard
            brain.Locked <- false
            brain.EscortCall <- false
            brain.BatteryTimer <- 0.0
            brain.PhaseShift <- 0.0
            brain.SalvoStart <- 0.0
            brain.SalvoHeld <- false
            resetDanger brain
            if breaking then brain.Sighted <- -(max 0.0 (brain.EvadeDuration - brain.StateTime) + jinkWindow brain)
            brain.Side <- if sin brain.Phase >= 0.0 then 1.0 else -1.0
            brain.BossPhase <-
                if brain.Role = EnemyRole.Commander && world.Enemies.[i].Alive then bossPhase world.Enemies.[i] else 1

    let private clampUnit (v: float) : float =
        if v > 1.0 then 1.0
        elif v < -1.0 then -1.0
        else v

    /// Uebersetzt eine gewuenschte Flugrichtung (Welt, normalisiert) in Pitch/Yaw/Roll.
    /// Strategie wie bei einem Flugzeug: das Ziel durch Rollen in die Hochachsen-
    /// Ebene bringen und dann mit dem (schnelleren) Pitch hinziehen; Yaw korrigiert fein.
    /// `gain` > 1 fuehrt die Nase straffer nach (genaueres Zielen im Angriff).
    let steerTowards (ship: Ship) (direction: Vec3) (gain: float) =
        let c = ship.Controls
        // Zielrichtung im Schiffssystem: -Z vorne, +X rechts, +Y oben
        let local = Quat.rotateVec3 (Quat.conjugate ship.Rotation) direction
        let x = local.X
        let y = local.Y
        let z = local.Z

        // Yaw: positiv = Ziel liegt links
        c.Yaw <- clampUnit (Math.Atan2(-x, -z) * 2.5 * gain)

        // Pitch: liegt das Ziel hinter dem Schiff, voll durchziehen
        c.Pitch <-
            if z > 0.0 then
                (if y >= 0.0 then 1.0 else -1.0)
            else
                clampUnit (Math.Atan2(y, sqrt (x * x + z * z)) * 3.0 * gain)

        // Roll: Ziel in die Ebene der Hochachse drehen (oben ODER unten, je nachdem
        // was naeher liegt); ohne seitlichen Versatz wird nicht gerollt.
        let rollError = Math.Atan2((if y >= 0.0 then -x else x), abs y)
        c.Roll <- clampUnit (rollError * 2.0) * Math.Min(1.0, abs x * 5.0)

    /// Träge Rümpfe hinken einem querenden Ziel hinterher: `steerTowards` dreht nur so schnell, wie
    /// die Nase schon daneben liegt. Dieser Vorsprung gleicht genau diesen Rückstand je Achse aus.
    /// Er lenkt nur das Ruder; für die Feuerfreigabe zählt weiter der Vorhaltepunkt.
    let private leadTurn (ship: Ship) (aim: Vec3) (relative: Vec3) distance gain =
        let agility = max 0.25 (FlightSystems.turn ship.Systems)
        let right, up = Quat.right ship.Rotation, Quat.up ship.Rotation
        let pace axis rate = Vec3.dot relative axis / max 60.0 distance * min 1.2 (1.0 / (gain * rate * agility) + TurnLag)
        Vec3.normalize aim + right * pace right (2.5 * ship.MaxYawRate) + up * pace up (3.0 * ship.MaxPitchRate)

    /// Seite des Spielers, von der dieser Pilot nach der Taktik seiner Fraktion angreift. Null ohne feste Seite.
    let private side (brain: AiBrain) (player: Ship) =
        let order = brain.Order
        if order.Quarter >= 0.0 then CombatDoctrine.lateral player order.Quarter
        elif brain.Role <> EnemyRole.Clamp then order.Below
        else Vec3.zero

    /// Marauder: noch nicht tief genug unter dem Spieler, um hochzuziehen. Liefert den Weg dorthin.
    let private descent (brain: AiBrain) (ship: Ship) (player: Ship) =
        let below, line = brain.Order.Below, player.Position - ship.Position
        let distance = Vec3.length line
        if brain.Role = EnemyRole.Clamp || Vec3.lengthSq below = 0.0 || distance < 90.0 then None
        else
            let struct (steep, enough) = CombatDoctrine.dive (nimble brain.Role) (distance - (EnemyProfiles.profile brain.Role).AttackRange)
            if -(Vec3.dot below line) >= distance * enough then None
            else Some (Vec3.normalize (Vec3.mulAdd line player.Velocity 0.8) + below * steep)

    /// AETHER schießt nicht durch eigene Schiffe. Wer ihre Wand von der Kante anfliegt, hat das vorderste als Schild.
    let private friendAhead (world: World) slot (ship: Ship) (aim: Vec3) =
        let a, b = ship.Position, ship.Position + aim
        let mutable blocked = false
        for i in 0 .. world.Enemies.Length - 1 do
            let other = world.Enemies.[i]
            if i <> slot && other.Alive && not blocked then
                blocked <- Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z other.Position.X other.Position.Y other.Position.Z other.Radius >= 0.0
        blocked

    /// Muss der Pilot jetzt eindrehen, damit die Nase zu Beginn der Salve auf dem Ziel liegt?
    /// Zählt die eigene Drehrate, den offenen Winkel und wie schnell das Ziel dabei weiterwandert.
    let private turnIn (ship: Ship) facing (toTarget: Vec3) (relative: Vec3) distance remaining =
        let line = toTarget * (1.0 / max 0.01 distance)
        let drift = Vec3.length (relative - line * Vec3.dot relative line) / max 60.0 distance
        let rate = max 0.2 (0.8 * ship.MaxPitchRate * FlightSystems.turn ship.Systems - 0.5 * drift)
        acos (clampUnit facing) / rate + TurnReserve >= remaining

    /// Feuerfreigabe: Der Schuss träfe den Rumpf. Aus der Nähe ist das Ziel größer als 1,5 Grad,
    /// in der Ferne gilt weiter der enge Kegel.
    let private onTarget spray (ship: Ship) (target: Ship) (aim: Vec3) length =
        let reach = if spray then CombatDoctrine.sprayCone else min MaxFireCone (0.7 * target.Radius / length)
        Vec3.dot (Quat.forward ship.Rotation) aim > length * min FireConeCos (cos reach)

    // Driftzeit plus die Zeit, um mit der Querbeschleunigung v * Drehrate
    // einen eigenen Radius zur Seite zu kommen.
    let private passTime (ship: Ship) =
        let drag = if Flight.assistedPilot ship then ship.DriftDamping else Flight.Drag
        let lateral = ship.CruiseSpeed * ship.MaxPitchRate * FlightSystems.turn ship.Systems
        max 1.0 (1.0 / drag + sqrt (2.0 * ship.Radius / max 1.0 lateral))

    let private avoidExcept (world: World) (ship: Ship) ramTarget =
        let horizon = passTime ship
        // Im Labor liegen bis zu 0,1 s zwischen zwei Kurskorrekturen.
        let margin = if ship.PilotProfile then 8.0 else 2.0
        let exempt = defaultArg ramTarget ship
        let mutable soonest = infinity
        let mutable hazard = ship
        let mutable inside = false
        let check (other: Ship) =
            if other.Alive && not (obj.ReferenceEquals(ship, other)) && not (obj.ReferenceEquals(exempt, other)) then
                // Beim Auflaufen auf einen langen Rumpf kann der Bug schon
                // die Reserve unterschreiten, obwohl die Mittelpunkte erst
                // viel später auf gleicher Höhe wären. Wegflug bleibt frei.
                let clearance = ship.Radius + other.Radius + margin
                let close = ship.PilotProfile && Vec3.distanceSq ship.Position other.Position < clearance * clearance
                let time = CombatThreat.shipTime ship.Position ship.Velocity other.Position other.Velocity
                               clearance (if close then infinity else horizon)
                if time < soonest then
                    soonest <- time
                    hazard <- other
                    inside <- close
        check world.Player
        match world.Wingman with Some wing -> check wing | None -> ()
        for other in world.Enemies do check other
        if soonest < infinity then
            let delta = hazard.Position - ship.Position
            let away = CombatThreat.passDirection delta (hazard.Velocity - ship.Velocity) soonest
            let forward = Quat.forward ship.Rotation
            let c = ship.Controls
            c.Fire <- false
            // Bei kreuzenden Flügelpartnern nimmt nur das auf dem gemeinsamen
            // Kurs hintere Schiff Fahrt heraus. So bremsen nicht beide synchron.
            let yieldToPartner =
                (ship.Team = Team.Enemy) = (hazard.Team = Team.Enemy) &&
                Vec3.dot ship.Velocity hazard.Velocity > 0.0 &&
                Vec3.dot delta (ship.Velocity + hazard.Velocity) > 0.0
            let overtaking = Vec3.dot delta hazard.Velocity >= 0.0 &&
                             Vec3.dot forward delta > 0.9 * Vec3.length delta
            // Bei einem späten Kurswechsel im Boost reicht die Drehzeit
            // manchmal nicht. Nur das schnellere Schiff bremst zusätzlich,
            // und nur wenn sich die Hüllkugeln tatsächlich schneiden würden.
            let speedSq = Vec3.lengthSq ship.Velocity
            let emergency =
                soonest < 0.5 && speedSq > ship.CruiseSpeed * ship.CruiseSpeed &&
                speedSq > Vec3.lengthSq hazard.Velocity &&
                CombatThreat.shipTime ship.Position ship.Velocity hazard.Position hazard.Velocity
                    (ship.Radius + hazard.Radius) horizon < infinity
            c.Brake <- emergency || ((inside || soonest < horizon * 0.75) && (yieldToPartner || overtaking))
            if c.Brake || not (Flight.assistedPilot ship) then c.Boost <- false
            c.Throttle <- if c.Brake then 0.0 else 1.0
            steerTowards ship (Vec3.normalize (away + forward * 0.2)) 2.0
        soonest < infinity

    let avoidShips world ship = avoidExcept world ship None |> ignore

    // Nur schwere Nox-Schiffe ziehen einen bereits passenden Anflug durch.
    // Selbst ohne eigenen Schild muss mindestens der halbe Rumpf bleiben.
    let private canRam raiding (brain: AiBrain) (ship: Ship) (target: Ship) =
        raiding && (brain.Role = EnemyRole.Gunship || brain.Role = EnemyRole.Bomber) &&
        (brain.State = chase || brain.State = attack) && not brain.Morale.Shaken &&
        brain.EscortPost.IsNone && brain.Jink <= 0.0 && target.Alive && target.Shield <= 0.0 &&
        Vec3.dot (Quat.forward ship.Rotation) (Vec3.normalize (target.Position - ship.Position)) > 0.94 &&
        CombatThreat.shipTime ship.Position ship.Velocity target.Position target.Velocity
            (ship.Radius + target.Radius) (passTime ship) < infinity &&
        // Auch die Beschleunigung bis zum Aufprall einrechnen.
        ship.Hull - Collision.shipImpactDamage (max ship.CruiseSpeed (Vec3.length ship.Velocity) + Vec3.length target.Velocity)
            >= ship.MaxHull * 0.5

    let private startEvade (world: World) (brain: AiBrain) (ship: Ship) (toPlayer: Vec3) (distance: float) =
        let rng = world.Rng
        let own = side brain world.Player
        let side = if rng.NextFloat() < 0.5 then -1.0 else 1.0
        let forward = Quat.forward ship.Rotation
        let right = Quat.right ship.Rotation
        let up = Quat.up ship.Rotation

        let away =
            if distance > 1e-3 then
                toPlayer * (-1.0 / distance)
            else
                forward

        match brain.Role with
        | EnemyRole.Scout | EnemyRole.Splinter ->
            // Loesen: mit voller Fahrt am Spieler vorbei und geradeaus weiter (keine Kehre im Nahbereich),
            // damit der naechste Anflug wieder aus der Distanz und von der Flanke kommt
            let turn = right * (side * 0.45) + up * rng.Range(-0.3, 0.3)
            brain.EvadeDirection <- Vec3.normalize (forward + (if Vec3.lengthSq own > 0.0 then own * 0.5 + turn * 0.4 else turn) + away * 0.2)
            brain.EvadeDuration <- rng.Range(4.0, 5.0)
        | EnemyRole.Gunship | EnemyRole.Clamp ->
            // Abstand zurueckgewinnen statt Kurvenkampf
            brain.EvadeDirection <- Vec3.normalize (away + right * (side * 0.35) + up * rng.Range(-0.2, 0.2) + own * 0.5)
            brain.EvadeDuration <- rng.Range(4.0, 5.0)
        | EnemyRole.Bomber ->
            // Abdrehen: am Spieler vorbei und Raum fuer den naechsten Anlauf schaffen
            let profile = EnemyProfiles.profile brain.Role
            brain.EvadeDirection <- Vec3.normalize (forward * 0.5 + right * (brain.Side * 0.9) + up * 0.3 + away * 0.6)
            brain.EvadeDuration <- profile.RestTime + rng.Range(-0.4, 0.4)
            brain.Side <- -brain.Side
        | EnemyRole.Blocker ->
            // Nach der Salve seitlich abdrehen und mit dem naechsten Durchgang die Seite wechseln.
            brain.EvadeDirection <- Vec3.normalize (right * brain.Side + forward * 0.4 + away * 0.2 + up * 0.24)
            brain.EvadeDuration <- (EnemyProfiles.profile brain.Role).RestTime
            brain.Side <- -brain.Side
        | _ ->
            // Seitlich wegbrechen, dabei Fahrt behalten und sich vom Spieler entfernen
            brain.EvadeDirection <-
                Vec3.normalize (forward * 0.35 + right * (side * 0.8) + up * rng.Range(-0.5, 0.5) + away * 0.65)
            brain.EvadeDuration <- rng.Range(1.4, 2.0)

        brain.Locked <- false
        enter brain ship evade

    /// Vorhalt auf die eingefrorene Bahn: wo waere der Spieler beim Einschlag, wenn er den Kurs
    /// seit dem Einfrieren gehalten haette? Liefert den Zielpunkt relativ zum Schiff.
    let private lockedAim (world: World) (brain: AiBrain) (ship: Ship) : Vec3 =
        let track = Vec3.mulAdd brain.Lock brain.LockVelocity (world.Time - brain.LockTime) - ship.Position
        let relative = brain.LockVelocity - ship.Velocity
        let time = Ballistics.interceptTime track.X track.Y track.Z relative.X relative.Y relative.Z Combat.LaserSpeed
        if time > 0.0 then Vec3.mulAdd track relative time else track

    /// Gesteuerte Salven. Bomber und Korvette folgen einem eingefrorenen Kurs,
    /// der Sperrjaeger deckt zur Schusszeit einen kurzen, breiten Korridor ab.
    let private fireSalvo (world: World) (brain: AiBrain) (ship: Ship) (slot: int) (focus: Vec3) =
        let bow = Quat.forward ship.Rotation
        let mutable fired = false
        let shoot (origin: Vec3) (target: Vec3) (damage: float) (gimbal: float) =
            let direction = Vec3.normalize (target - origin)
            if Vec3.dot direction bow > gimbal then
                let v = Vec3.mulAdd ship.Velocity direction Combat.LaserSpeed
                let q = Quat.lookRotation direction Vec3.unitY
                if LaserPool.spawn world.Lasers origin.X origin.Y origin.Z v.X v.Y v.Z q.X q.Y q.Z q.W damage Team.Enemy then
                    if brain.Role = EnemyRole.Blocker then
                        LaserPool.tag world.Lasers (CombatVfx.OwnerEnemySlot + slot)
                    fired <- true
        if brain.Role = EnemyRole.Commander then
            let hull = EnemyMeshes.hull (int brain.Role)
            let scale = ShipHardpoints.interceptorScale
            let right = Quat.right ship.Rotation
            let up = Quat.up ship.Rotation
            let damage = ship.LaserDamage * EnemyProfiles.BatteryDamage
            // Obere und untere Batteriepaare wechseln sich ab
            let upper = int (world.Time / BatteryInterval) % 2 = 0
            for k in 0 .. hull.Batteries.Length - 1 do
              if (k < 2) = upper then
                let origin = ship.Position + Quat.rotateVec3 ship.Rotation (hull.Batteries.[k] * scale)
                let sx = if k % 2 = 0 then -1.0 else 1.0
                let sy = if k < 2 then 1.0 else -1.0
                shoot origin (focus + right * (sx * EnemyProfiles.BatterySpread) + up * (sy * EnemyProfiles.BatterySpread * 0.25)) damage 0.6
        elif brain.Role = EnemyRole.Blocker then
            let left = ship.Position + Quat.rotateVec3 ship.Rotation ship.GunLeft
            let right = ship.Position + Quat.rotateVec3 ship.Rotation ship.GunRight
            let lateral = Quat.right ship.Rotation
            let outer = lateral * (Vec3.distance ship.Position focus * 0.075)
            let inner = lateral * 0.8
            shoot left (focus - outer) ship.LaserDamage 0.82
            shoot left (focus - inner) ship.LaserDamage 0.82
            shoot right (focus + inner) ship.LaserDamage 0.82
            shoot right (focus + outer) ship.LaserDamage 0.82
            // Der normale, gespeicherte Cooldown verhindert eine zweite Salve im Fenster.
            if fired then ship.FireCooldown <- ship.FireInterval
        else
            shoot (ship.Position + Quat.rotateVec3 ship.Rotation ship.GunLeft) focus ship.LaserDamage 0.9
            shoot (ship.Position + Quat.rotateVec3 ship.Rotation ship.GunRight) focus ship.LaserDamage 0.9
            // Muendungsfeuer wie bei einem normalen Schuss (Main liest FireCooldown)
            if fired then ship.FireCooldown <- ship.FireInterval
        if fired then world.Events.Add(LaserFired(Team.Enemy, ship.Position, slot))

    /// Ein abgebrochener Anflug bleibt ein normales, speicherbares Ausweichmanöver.
    /// Kein Abschuss, kein Despawn und kein Verlust eines Kopfgeldziels.
    let breakContact (brain: AiBrain) (ship: Ship) (player: Ship) duration =
        PilotTactics.forget brain.Tactics
        TeamTactics.clear brain.Pair
        let away = Vec3.normalize (ship.Position - player.Position)
        brain.EvadeDirection <- Vec3.normalize (away + Quat.right ship.Rotation * (brain.Side * 0.48))
        brain.EvadeDuration <- duration
        brain.Jink <- 0.0
        brain.DodgeAxis <- Vec3.zero
        brain.ThreatWatch.Exposure <- 0.0
        brain.Locked <- false
        brain.FiringBurst <- false
        brain.WeaponCharge <- 0.0
        ship.Controls.Fire <- false
        ship.Beam |> Option.iter (fun beam -> beam.Trigger <- false)
        enter brain ship evade
        brain.Maneuver <- AiManeuver.Withdrawal

    /// Platz hinter der nächsten Klammer, vom Spieler aus gesehen.
    let private tugPost (world: World) (brains: AiBrain[]) (ship: Ship) (player: Ship) reach =
        let mutable post, best = None, reach
        for i in 0 .. world.Enemies.Length - 1 do
            let tug = world.Enemies.[i]
            if tug.Alive && brains.[i].Role = EnemyRole.Clamp && not (obj.ReferenceEquals(tug, ship)) then
                let line = tug.Position - player.Position
                let behind = Vec3.mulAdd tug.Position line (CombatDoctrine.behindTug / max 1.0 (Vec3.length line))
                let gap = Vec3.distance ship.Position behind
                if gap < best then
                    best <- gap
                    post <- Some behind
        post

    /// Der nächste Brocken, hinter den das Schiff rechtzeitig kommt. Fehlt er, muss die Klammer herhalten.
    /// Das schafft nur der wendige Splitter, das Maultier braucht für die Kehre zu lange.
    let private marauderCover (world: World) (brains: AiBrain[]) (brain: AiBrain) (ship: Ship) (player: Ship) reach =
        match CombatCover.shelterFrom CombatDoctrine.smallCover world ship player.Position reach with
        | None when nimble brain.Role -> tugPost world brains ship player reach
        | post -> post

    /// Marauder ducken sich in der Feuerpause weg, wenn sie rechtzeitig in Deckung kommen.
    let private seekCover doctrine (world: World) (brains: AiBrain[]) (brain: AiBrain) (ship: Ship) (player: Ship) reach =
        if doctrine = CombatDoctrine.Ambush then
            brain.Order.Search <- world.Time + 0.6
            brain.Order.Post <- marauderCover world brains brain ship player reach

    /// Das stärkste einsatzbereite Schiff im örtlichen Verband gibt die Linie vor.
    /// Gleiche Stärke wird stabil nach Slot entschieden, auch nach einem Ladevorgang.
    let private formation (world: World) (brains: AiBrain[]) slot (ship: Ship) =
        let brain = brains.[slot]
        let morale = brain.Morale
        let active = ship.Systems.Enabled && world.DamageEnabled && CombatMorale.piloted brain.Role
        let mutable leader = -1
        let mutable strength = 0.0
        let mutable count = 0
        let mutable engaged = 0
        let mutable harried = false
        let mutable together = false
        let mutable nearby, losses, support = 0, 0, 0
        let mutable rally, closest = -1, 560.0 * 560.0
        for i in 0 .. world.Enemies.Length - 1 do
            let other = world.Enemies.[i]
            let gap = Vec3.distanceSq ship.Position other.Position
            // Schwere Schiffe belegen zwei Plätze der ersten Linie. Ihre Begleiter
            // rücken bei einer Lücke oder einem Durchbruch nach.
            if other.Alive && brains.[i].State = attack then
                engaged <- engaged + (if CombatDoctrine.commands brains.[i].Role then 2 else 1)
            if i <> slot && gap < 560.0 * 560.0 then
                // Ein Bit pro Platz der 16er-Staffel. Nur zuvor anwesende,
                // zerstörte Schiffe zählen. Wegflug und Aufgabe sind kein Verlust.
                let bit = 1 <<< i
                if other.Alive then
                    nearby <- nearby ||| bit
                    if gap < 550.0 * 550.0 then together <- true
                    if brains.[i].Jink > 0.0 && gap < 550.0 * 550.0 then harried <- true
                    elif brains.[i].State <> evade && other.Hull > other.MaxHull * 0.42 then
                        support <- support + 1
                        if gap < closest then
                            closest <- gap
                            rally <- i
                elif other.Hull <= 0.0 && (morale.Nearby &&& bit) <> 0 then losses <- losses + 1
            if other.Alive && brains.[i].State <> evade && gap < 560.0 * 560.0 then
                count <- count + 1
                if other.MaxHull > strength then
                    strength <- other.MaxHull
                    leader <- i
        if active then CombatMorale.assess morale world ship brain.Skill nearby losses support ThinkInterval
        else CombatMorale.reset morale
        struct (leader, count, engaged, harried, rally, together)

    /// Bei einer Ablösung entscheidet der tatsächliche Schütze über das neue Ziel.
    /// Ohne Ablösung teilen Gegnerpaare die erste Attacke auf. Ein einzelner verbliebener
    /// Jäger greift den Rottenführer an, nach dessen Ausfall den Flügelmann.
    let opponent (world: World) slot =
        match world.Wingman, world.Counterattack with
        | Some wing, Some run when wing.Alive && world.Player.Alive && run.Responder = slot ->
            if run.Against = Team.Wingman then wing else world.Player
        | Some wing, _ when wing.Alive &&
                           (not world.Player.Alive || (slot % 2 = 1 && world.Enemies.[slot-1].Alive)) -> wing
        | _ -> world.Player

    let private retask (brain: AiBrain) (ship: Ship) =
        enter brain ship chase
        brain.ThinkTimer <- 0.0
        resetDanger brain
        brain.Locked <- false
        brain.WeaponCharge <- 0.0
        brain.FiringBurst <- false
        ship.Controls.Fire <- false

    /// Nur ein Hilferuf gleichzeitig. Keine neue Angriffskette durch jeden Hüllentreffer.
    let requestCover (world: World) (brains: AiBrain[]) slot shooter duration =
        match world.Wingman with
        | Some wing when world.Counterattack.IsNone && world.Enemies.Length = 2 &&
                         world.Enemies.[0].Alive && world.Enemies.[1].Alive &&
                         wing.Alive && world.Player.Alive ->
            let other = 1 - slot
            let fromShip = if shooter = Team.Wingman then wing else world.Player
            brains.[slot].Jink <- 0.0
            brains.[slot].ThinkTimer <- 0.0
            breakContact brains.[slot] world.Enemies.[slot] fromShip 3.2
            retask brains.[other] world.Enemies.[other]
            world.Counterattack <- Some { Responder = other; Against = shooter; Until = world.Time + duration }
        | _ -> ()

    let finishCover (world: World) (brains: AiBrain[]) =
        match world.Counterattack with
        | Some run when world.Time >= run.Until || not world.Player.Alive ||
                        not (world.Wingman |> Option.exists (fun wing -> wing.Alive)) ||
                        not world.Enemies.[0].Alive || not world.Enemies.[1].Alive ->
            let ship = world.Enemies.[run.Responder]
            world.Counterattack <- None
            if ship.Alive && run.Against <> (opponent world run.Responder).Team then
                retask brains.[run.Responder] ship
        | _ -> ()

    let avoidingFire (brain: AiBrain) =
        brain.Defense.IsSome || brain.Maneuver = AiManeuver.Jink || brain.Jink > 0.0
        || (brain.State = evade && (brain.Maneuver = AiManeuver.Withdrawal || brain.Maneuver = AiManeuver.Regroup ||
                                   brain.Maneuver = AiManeuver.Breakaway || brain.Maneuver = AiManeuver.Extend))

    let private tactical (world: World) (brain: AiBrain) (ship: Ship) =
        ship.Systems.Enabled && world.DamageEnabled && nimble brain.Role

    let updatePower (world: World) (brain: AiBrain) (ship: Ship) =
        if tactical world brain ship && brain.State <> patrol && not brain.FiringBurst && brain.WeaponCharge <= 0.0 then
            CombatThreat.distributePower ship (brain.State = evade || brain.Jink > 0.0)
        elif nimble brain.Role then
            ship.Systems.Power <- CombatCore.Priority.Balanced

    let private defendSystem (world: World) (brain: AiBrain) (ship: Ship) =
        let sys = ship.Systems
        match sys.Breach with
        | None -> ()
        | Some hit ->
            let age = world.Time - hit.Time
            // Keine Manöverkette durch Dauerfeuer. Rollen mit eigenen Phasen
            // und laufende Ablösungen behalten ihre Befehle.
            if not sys.Enabled || not world.DamageEnabled || not (FlightSystems.down sys hit.Part) ||
               brain.Role = EnemyRole.Drone || brain.Role = EnemyRole.Commander ||
               brain.Defense.IsSome || brain.State = patrol || brain.Maneuver = AiManeuver.Withdrawal ||
               world.Counterattack.IsSome || age > 2.5 then
                sys.Breach <- None
            elif age >= reactionTime brain && brain.Jink <= 0.0 &&
                 not brain.FiringBurst && brain.WeaponCharge <= 0.0 &&
                 not (ship.Beam |> Option.exists (fun beam -> beam.Firing || beam.Charge > 0.0)) then
                sys.Breach <- None
                TeamTactics.clear brain.Pair
                PilotTactics.forget brain.Tactics
                brain.Locked <- false
                enter brain ship evade
                brain.Defense <- Some (SystemDefense.beginMove world ship hit)
                brain.Maneuver <- AiManeuver.Guard
                brain.EvadeDuration <- if hit.Part = FlightSystems.Part.Engine then 3.8 else 2.1
                brain.EvadeDirection <- Quat.forward ship.Rotation

    /// Nur ein Ausbruch je Krise. Wer schon den Rückzug angetreten hat,
    /// bekommt nach Ablauf seines Manövers wieder ein Angriffsfenster.
    let private regroup doctrine (world: World) (brain: AiBrain) (ship: Ship) (player: Ship) rally =
        let morale = brain.Morale
        // Unter Führung bleibt AETHER in der Linie. Plünderer warten nicht aufeinander.
        let led =
            doctrine = CombatDoctrine.Aether && brain.Order.Leader >= 0 &&
            (let flagship = world.Enemies.[brain.Order.Leader] in flagship.Alive && not (obj.ReferenceEquals(flagship, ship)))
        let rally = if doctrine = CombatDoctrine.Ambush then -1 else rally
        if morale.Shaken && not morale.Reacted && not led then
            if brain.Maneuver = AiManeuver.Withdrawal then morale.Reacted <- true
            elif (brain.State = chase || brain.State = attack) && player.Alive &&
                 brain.EscortPost.IsNone && world.Counterattack.IsNone && brain.Jink <= 0.0 &&
                 ship.Systems.Breach.IsNone && not brain.FiringBurst && brain.WeaponCharge <= 0.0 &&
                 not (ship.Beam |> Option.exists (fun beam -> beam.Firing || beam.Charge > 0.0)) then
                morale.Reacted <- true
                breakContact brain ship player (4.0 - 1.4 * brain.Skill)
                if rally >= 0 && not morale.Broken then
                    morale.Rally <- rally
                    brain.Maneuver <- AiManeuver.Regroup

    let private coordinate doctrine (world: World) (brains: AiBrain[]) =
        let ships = world.Enemies
        let reach = 550.0 * 550.0
        let gap i j = Vec3.distanceSq ships.[i].Position ships.[j].Position
        let pressured (b: AiBrain) = b.Jink > 0.0 || b.Defense.IsSome || b.Maneuver = AiManeuver.Withdrawal
        let available i =
            let b = brains.[i]
            let ship = ships.[i]
            ship.Alive && b.Role = EnemyRole.Scout && b.Jink <= 0.0 && not b.Morale.Shaken &&
            (ship.Shield > 0.0 || ship.Hull >= ship.MaxHull * 0.7) &&
            b.EscortPost.IsNone && b.Maneuver <> AiManeuver.Reserve && world.Counterattack.IsNone &&
            (b.State = chase || (b.State = attack && b.Pair.Move = TeamTactics.Strike))
        let approach i j =
            TeamTactics.approach world.Time (EnemyProfiles.profile EnemyRole.Scout).AttackRange
                i brains.[i].Skill brains.[i].Pair ships.[i] (opponent world i)
                j brains.[j].Skill brains.[j].Pair ships.[j] (opponent world j)
        // Zuerst auflösen. Eine Ausweichrolle, ein Notruf oder Sichtverlust
        // darf den anderen Späher nicht im Wartezustand zurücklassen.
        for i in 0 .. ships.Length - 1 do
            let p = brains.[i].Pair
            let j = p.Partner
            if j >= 0 && (p.Move = TeamTactics.Support || not (available i && available j && gap i j < reach) ||
                          brains.[j].Pair.Partner <> i || not (TeamTactics.tracks p (opponent world i)) ||
                          not (TeamTactics.visible world ships.[i] (opponent world i))) then
                TeamTactics.clear p
                if brains.[j].Pair.Partner = i then TeamTactics.clear brains.[j].Pair
        for i in 0 .. ships.Length - 1 do
            if available i then
                let p = brains.[i].Pair
                let target = opponent world i
                if p.Partner < 0 && TeamTactics.visible world ships.[i] target then
                    // Nox behält die lose Zange. Beide Fraktionen helfen einem
                    // ausbrechenden Kameraden gegen den gemeinsamen Verfolger.
                    let mutable nearest = reach
                    let mutable partner = -1
                    for j in 0 .. ships.Length - 1 do
                        let mate = brains.[j]
                        if i <> j && ships.[j].Alive && mate.Role = EnemyRole.Scout then
                            let distance = gap i j
                            if distance < nearest then
                                let help = pressured mate && obj.ReferenceEquals(target, opponent world j)
                                if help || (doctrine = CombatDoctrine.Aether && j > i && available j && mate.Pair.Partner < 0 &&
                                            TeamTactics.visible world ships.[j] (opponent world j)) then
                                    nearest <- distance
                                    partner <- j
                    if partner >= 0 then
                        if pressured brains.[partner] then TeamTactics.support p partner target
                        else approach i partner
                elif p.Partner > i then approach i p.Partner

    /// Kurswahl vor der Kollisionsprüfung. Die Beobachtung darf auch bei
    /// gebundenen Rudern weiterlaufen. Höhere Befehle sperren die unteren.
    let private flightOrder (world: World) slot (brain: AiBrain) (ship: Ship) (target: Ship)
                            (profile: EnemyProfile) reserve (hook: Vec3 option) (style: StyleDecision option) =
        let engaged = brain.State = chase || brain.State = attack
        let defending = hook.IsSome || avoidingFire brain
        let committed = brain.FiringBurst || brain.WeaponCharge > 0.0
        let free = not reserve && not defending && not committed && target.Alive
        let independent = brain.Pair.Move = TeamTactics.Free && brain.EscortPost.IsNone && world.Counterattack.IsNone
        let scout = brain.Role = EnemyRole.Scout
        let plan = brain.Tactics
        let campaignStyle = scout && brain.Style <> PilotTactics.Style.Classic && style.IsNone
        if campaignStyle then
            if reserve || not independent then PilotTactics.forget plan
            elif defending || not engaged then
                if brain.Style = PilotTactics.Style.Adaptive then
                    PilotTactics.watch plan world ship target ThinkInterval brain.Skill
                else PilotTactics.forget plan
            else PilotTactics.observe plan brain.Style world ship target brain.Side ThinkInterval brain.Skill

        // Ein loyaler Pilot darf beim Unterstützen selbst den Deckungspunkt wählen.
        let pilot = brain.Personality
        let personal =
            if pilot.Kind = PilotPersonality.Kind.Standard then None
            elif free && engaged && tactical world brain ship && not brain.Morale.Shaken &&
                 brain.Maneuver <> AiManeuver.Line && not (PilotTactics.countering plan) &&
                 brain.EscortPost.IsNone && world.Counterattack.IsNone && not ship.Controls.Fire &&
                 (brain.Pair.Move = TeamTactics.Free ||
                  (pilot.Kind = PilotPersonality.Kind.Loyal && brain.Pair.Move = TeamTactics.Support)) then
                PilotPersonality.course pilot world ship target brain.Side brain.Skill ThinkInterval
            else
                PilotPersonality.cancel pilot
                None

        let training =
            match style with
            | Some decide when scout ->
                let available = independent && not reserve && not brain.Morale.Shaken && not defending &&
                                personal.IsNone && target.Alive
                // Auch bei gebundenen Rudern den Stil aktualisieren, damit er
                // Zielwechsel bemerkt und unterbrochene Manöver beendet.
                match decide slot brain target available with
                | Some order when available && not committed -> Some order
                | _ -> None
            | _ -> None

        match hook with
        | Some course ->
            brain.Maneuver <- AiManeuver.Jink
            Some (Course(course, 1.0, false, false))
        | None when not free -> None
        | None ->
            match brain.EscortPost, personal with
            | Some post, _ when engaged && Vec3.distanceSq ship.Position post > 40.0 * 40.0 &&
                                Turret.clearShot world ship.Position post ->
                Some (Course(post - ship.Position, 1.0, ship.Controls.Boost, false))
            | None, _ when engaged && brain.Order.Duty = CombatDoctrine.Duty.Bait ->
                brain.Maneuver <- AiManeuver.Bait
                Some (Course(CombatDoctrine.baitCourse ship target brain.Side world.Time brain.Phase, 1.0, profile.BoostSpeed > 0.0, false))
            | None, Some (course, throttle, boost) ->
                Some (Course(course, throttle, boost && profile.BoostSpeed > 0.0, false))
            | None, None when brain.State = chase && brain.Order.Duty = CombatDoctrine.Duty.Stalk && brain.Pair.Move = TeamTactics.Free ->
                brain.Maneuver <- AiManeuver.Stalk
                let line = target.Position - ship.Position
                let bearing = -(Vec3.dot (Quat.forward target.Rotation) line) / max 0.01 (Vec3.length line)
                Some (Course(CombatDoctrine.stalkCourse ship target brain.Order.Quarter bearing, 1.0, profile.BoostSpeed > 0.0, false))
            | None, None when brain.State = chase && brain.Order.Duty = CombatDoctrine.Duty.Sneak && brain.Order.Cover.IsSome ->
                brain.Maneuver <- AiManeuver.Sneak
                let offset = brain.Order.Cover.Value - ship.Position
                let gap = Vec3.length offset
                // Im Schatten angekommen: Triebwerk aus, Bug schon zur Kante, an der es gleich hinausgeht.
                if gap < CombatCover.Arrived then
                    let edge = CombatCover.emerge world ship target
                    Some (Course(defaultArg edge target.Position - ship.Position, 0.0, false, true))
                else Some (Course(offset, min 1.0 (gap / 40.0 + 0.25), gap > 80.0 && profile.BoostSpeed > 0.0, false))
            | None, None when brain.State = chase && brain.Order.Hidden && brain.Order.Quarter >= 0.0 &&
                              (CombatCover.emerge world ship target).IsSome ->
                let edge = (CombatCover.emerge world ship target).Value
                Some (Course(edge - ship.Position, 1.0, profile.BoostSpeed > 0.0, false))
            | None, None when brain.State = chase && brain.Pair.Move <> TeamTactics.Free ->
                TeamTactics.course brain.Pair ship target profile.AttackRange
                |> Option.map (fun course ->
                    let throttle = if brain.Pair.Move = TeamTactics.Wait then 0.45 else 1.0
                    Course(course, throttle, brain.Pair.Move = TeamTactics.Support, false))
            | None, None when independent && engaged && campaignStyle &&
                              (plan.Move <> PilotTactics.Free || brain.Maneuver = AiManeuver.Tail) ->
                match PilotTactics.order plan brain.Style ship target with
                | Some (PilotTactics.Turn direction) -> Some (Course(direction, 1.0, true, false))
                | Some (PilotTactics.Pace(throttle, boost)) -> Some (Speed(throttle, boost))
                | None -> None
            | _ -> training

    let private think doctrine rack (style: StyleDecision option) (world: World) (brains: AiBrain[]) (slot: int) (ship: Ship) =
        let brain = brains.[slot]
        let player = opponent world slot
        let rng = world.Rng
        let c = ship.Controls
        let toPlayer = player.Position - ship.Position
        let distance = Vec3.length toPlayer
        let playerAlive = player.Alive
        let role = brain.Role
        let profile = EnemyProfiles.profile role
        let struct (leader, count, engaged, harried, rally, together) = formation world brains slot ship
        let supported = count > 1
        let morale = brain.Morale
        let pushing =
            morale.Bold && brain.EscortPost.IsNone && world.Counterattack.IsNone &&
            brain.Pair.Move = TeamTactics.Free && brain.Jink <= 0.0
        let raiding, appetite =
            match doctrine with
            | CombatDoctrine.Aether -> false, 0.0
            // Fraktionslose schätzen nur ihre örtliche Überzahl ein. Die Ladung ist ihnen unbekannt.
            | CombatDoctrine.Ambush -> true, (if supported then 0.68 else 0.12)
            | CombatDoctrine.Nox prize ->
                // Eine Bresche lockt auch bei wenig Fracht. Der Phasenversatz ist
                // reproduzierbar und verbraucht keinen Zufall aus der Spielwelt.
                let opening = if player.Shield <= 0.0 then 0.36 elif player.Hull < player.MaxHull * 0.5 then 0.18 else 0.0
                let risk = if player.Overdrive > 0.0 then 0.55 elif not supported then 0.16 else 0.0
                true, clampUnit (prize * 0.8 + opening - risk + 0.16 * sin (brain.Phase + world.Time * 0.45))
        let usualRange =
            if role = EnemyRole.Gunship && ship.Beam.IsSome then 150.0
            elif role = EnemyRole.Commander && brain.BossPhase >= 3 then EnemyProfiles.EnragedRange
            elif raiding then profile.PreferredRange * (1.08 - appetite * 0.24)
            else profile.PreferredRange
        let preferred = if pushing then usualRange * 0.85 else usualRange

        let order = brain.Order
        let duty = order.Duty
        // Unter Führung feuern auch die Drohnen im Takt der Kanonenboote: eine Salve statt vieler Nadelstiche.
        let volley = role = EnemyRole.Drone && duty = CombatDoctrine.Duty.Line
        let lead = EnemyProfiles.profile (if volley then EnemyRole.Gunship else role)
        let cycle = lead.ChargeTime + lead.BurstTime + restTime brain lead
        let salvoOffset = lead.ChargeTime - profile.ChargeTime
        // AETHER taktet Drohnen und die Kanonenboote der Linie jeweils gemeinsam.
        // Neu eintreffende Schiffe warten immer auf eine vollständige Aufladung.
        // Mit Führungsschiff kämpft AETHER als Wand und achtet auf die eigenen Leute in der Schusslinie.
        let led = doctrine = CombatDoctrine.Aether && order.Leader >= 0
        let sharedClock = not raiding && (role = EnemyRole.Drone || (role = EnemyRole.Gunship && ship.Beam.IsSome))

        let salvoClock () =
            if sharedClock then
                let beat = (world.Time - salvoOffset) % cycle
                if beat < 0.0 then beat + cycle else beat
            else max 0.0 (brain.StateTime - brain.SalvoStart) % cycle

        // Spaeher: noch auf dem Weg zur Flanke? Sonst (seitlich des Spielers oder schon nah) eindrehen.
        let flanking =
            role = EnemyRole.Scout && brain.Pair.Move = TeamTactics.Free && brain.EscortPost.IsNone
            && not (world.Counterattack |> Option.exists (fun run -> run.Responder = slot))
            && brain.StateTime < EnemyProfiles.FlankPatience && distance > EnemyProfiles.FlankCommit
            && -(Vec3.dot (Quat.forward player.Rotation) toPlayer) / distance >= EnemyProfiles.FlankBearing

        // ---- Kurvenkampf: im Visier des Spielers, in seinem Heck ----
        // Kosinus des Winkels zwischen der Nase des Spielers und der Richtung zu diesem Schiff.
        let bearing = if distance > 1e-3 then -(Vec3.dot (Quat.forward player.Rotation) toPlayer) / distance else 1.0
        let facing = Vec3.dot (Quat.forward ship.Rotation) toPlayer / max 0.01 distance
        let duel = not together && not (world.Wingman |> Option.exists (fun wing -> wing.Alive && world.Player.Alive))
        let aimedAt =
            playerAlive && nimble role && distance < brain.AlertRange * FlightSystems.range ship.Systems && bearing > SightCone &&
            Turret.clearShot world ship.Position player.Position
        // Die meisten Piloten reagieren erst auf Feuer, Asse schon auf das Visier.
        let alert = aimedAt && (brain.Skill >= AceSkill || player.Controls.Fire || player.FireCooldown > 0.0)
        brain.Sighted <-
            if brain.Sighted < 0.0 then min 0.0 (brain.Sighted + ThinkInterval)
            elif alert then brain.Sighted + ThinkInterval
            else max 0.0 (brain.Sighted - ThinkInterval * 2.0)
        // Eine angekündigte Salve wird zu Ende geflogen; nur der Späher bricht jederzeit aus.
        let salvoBound = role <> EnemyRole.Scout && (brain.FiringBurst || brain.WeaponCharge > 0.0)
        let withdrawing = brain.State = evade && brain.Maneuver = AiManeuver.Withdrawal
        let risk =
            if nimble role && not withdrawing && brain.State <> patrol then
                CombatThreat.assess brain.ThreatWatch world ship slot rack brain.Skill ThinkInterval
            else
                brain.ThreatWatch.Exposure <- 0.0
                CombatThreat.Continue
        let dodge axis =
            brain.Jink <- jinkTime brain
            brain.DodgeAxis <- axis
            brain.JinkTurn <- -brain.JinkTurn
            brain.Sighted <- -(jinkTime brain + jinkWindow brain)
        if not salvoBound && not withdrawing && brain.State <> patrol then
            match risk with
            | CombatThreat.Withdraw axis ->
                breakContact brain ship player (ship.ShieldRechargeDelay + 1.0)
                brain.EvadeDirection <- Vec3.normalize (brain.EvadeDirection + axis * brain.Side)
            | CombatThreat.Dodge axis when brain.Jink <= 0.0 && brain.Sighted >= 0.0 -> dodge axis
            | _ when brain.Defense.IsNone && brain.Jink <= 0.0 && brain.Sighted >= reactionTime brain -> dodge Vec3.zero
            | _ -> ()
        // Ein Späher, der hinter dem Spieler in Schussweite sitzt, bleibt dort.
        let tailing = role = EnemyRole.Scout && playerAlive && bearing < TailBearing && distance < profile.AttackRange &&
                      PilotFlight.behind bearing facing

        // Ein neuer Treffer löst höchstens einen Rückzug aus. AETHER hält selbst
        // angeschlagen die Linie, solange der Verband noch Deckung gibt.
        let damage = brain.HealthAtEntry - (ship.Hull + ship.Shield)
        // Die zweite Linie wartet auf eine Lücke, verteidigt sich aber sofort
        // gegen einen Durchbruch oder direkten Beschuss.
        let reserve =
            not raiding && brain.State = chase && role <> EnemyRole.Commander && engaged >= 3
            && distance > 200.0 && damage <= 0.0 && brain.StateTime < 8.0 && brain.EscortPost.IsNone
        if reserve || brain.Jink > 0.0 then TeamTactics.clear brain.Pair
        let hull = ship.Hull / max 1.0 ship.MaxHull
        if playerAlive && (brain.State = attack || brain.State = chase) && damage > 0.0 then
            if raiding && (hull < 0.46 - 0.18 * appetite ||
                           damage > (ship.MaxHull + ship.MaxShield) * (0.18 + appetite * 0.14)) then
                breakContact brain ship player (4.4 - 1.4 * appetite + 0.6 * sin brain.Phase)
                seekCover doctrine world brains brain ship player (ship.CruiseSpeed * 3.5)
            elif not raiding && not supported && hull < 0.25 && role <> EnemyRole.Commander && role <> EnemyRole.Drone then
                breakContact brain ship player 2.8

        if playerAlive then defendSystem world brain ship
        else ship.Systems.Breach <- None
        regroup doctrine world brain ship player rally
        let ram = canRam raiding brain ship player

        // ---- 1. Zustandswechsel ----
        match brain.State with
        | Patrol ->
            // Missionsgegner geben auch einen weit entfernten Spieler nicht auf.
            if playerAlive then
                enter brain ship chase
            elif
                Vec3.distanceSq ship.Position brain.Waypoint < 1600.0
                || brain.StateTime > 14.0
                // Das Patrouillengebiet ist gewandert: alter Wegpunkt ist ueberholt
                || Vec3.distanceSq brain.Waypoint brain.Home > 160000.0
            then
                // Naechster Wegpunkt in einer flachen Scheibe um das Patrouillengebiet
                brain.Waypoint <-
                    Vec3(
                        brain.Home.X + rng.Range(-260.0, 260.0),
                        brain.Home.Y + rng.Range(-90.0, 90.0),
                        brain.Home.Z + rng.Range(-260.0, 260.0)
                    )

                brain.StateTime <- 0.0
        | Chase ->
            // Splitter und Nox-Jäger kommen quer zur Bahn des Spielers und haben nur eine kurze Salve.
            // Sie laden erst, wenn ihr Bug schon fast auf den Vorhalt zeigt.
            let leading =
                let lead = Vec3.mulAdd toPlayer (player.Velocity - ship.Velocity) (distance / Combat.LaserSpeed)
                Vec3.dot (Quat.forward ship.Rotation) lead > 0.965 * Vec3.length lead
            let ready =
                if reserve || distance >= profile.AttackRange || duty = CombatDoctrine.Duty.Hold ||
                   duty = CombatDoctrine.Duty.Stalk || duty = CombatDoctrine.Duty.Sneak || duty = CombatDoctrine.Duty.Bait || duty = CombatDoctrine.Duty.Leaderless then false
                elif (role = EnemyRole.Bomber || role = EnemyRole.Blocker || role = EnemyRole.Splinter) && distance > 1e-3 then
                    // Der Anlauf beginnt erst, wenn die Nase auf dem Spieler liegt.
                    if role = EnemyRole.Splinter then leading else facing > 0.94
                elif role = EnemyRole.Scout && distance > 1e-3 then
                    // Spaeher greifen erst an, wenn sie neben oder hinter dem Spieler stehen
                    // und die eigene Nase schon grob auf ihm liegt (kein Angriff aus der Kehre).
                    not flanking && brain.Pair.Move <> TeamTactics.Wait && brain.Pair.Move <> TeamTactics.Flank &&
                    (if order.Quarter >= 0.0 then leading else facing > 0.8)
                else true

            if not playerAlive then
                enter brain ship patrol
            elif ready then
                brain.AttackDuration <-
                    match role with
                    | EnemyRole.Scout -> rng.Range(3.2, 4.6)
                    | EnemyRole.Drone -> rng.Range(8.0, 11.0)
                    | _ -> rng.Range(18.0, 25.0)
                brain.Locked <- false
                enter brain ship attack
                if doctrine = CombatDoctrine.Ambush && order.Rank >= 0 && role <> EnemyRole.Splinter then
                    brain.SalvoStart <- float order.Rank * CombatDoctrine.trapStagger - profile.ChargeTime * CombatDoctrine.trapPreload
                    order.Rank <- -1
            elif doctrine = CombatDoctrine.Ambush && role = EnemyRole.Splinter && duty <> CombatDoctrine.Duty.Hold && distance < profile.BreakDistance * 1.6 then
                // Verpasst: durchziehen und neu ansetzen, statt eng um den Spieler zu kreisen.
                startEvade world brain ship toPlayer distance
        | Attack when ram -> ()
        | Attack ->
            let cycleTime = salvoClock ()
            let committed = not brain.SalvoHeld && cycleTime > profile.ChargeTime * 0.5 && cycleTime < profile.ChargeTime + profile.BurstTime

            if not playerAlive then
                enter brain ship patrol
            elif (role = EnemyRole.Bomber || role = EnemyRole.Blocker || role = EnemyRole.Splinter) && brain.StateTime > profile.ChargeTime + profile.BurstTime then
                // Ein Anlauf, eine Salve: danach abdrehen
                startEvade world brain ship toPlayer distance
                seekCover doctrine world brains brain ship player (ship.CruiseSpeed * 3.5)
            elif (role = EnemyRole.Gunship || role = EnemyRole.Clamp) && distance < preferred * 0.5 && not committed then
                startEvade world brain ship toPlayer distance
            elif distance < profile.BreakDistance
                 || brain.StateTime > brain.AttackDuration + (if tailing then tailPatience brain else 0.0)
                 || (role = EnemyRole.Scout && damage > 26.0 && not supported) then
                startEvade world brain ship toPlayer distance
            elif distance > profile.AttackRange * 1.25 then
                enter brain ship chase
            elif doctrine = CombatDoctrine.Ambush && cycleTime >= profile.ChargeTime + profile.BurstTime &&
                 brain.StateTime >= profile.ChargeTime + profile.BurstTime && world.Time >= order.Search then
                // Schießen, ducken, schießen. Ohne Deckung in der Nähe bleibt es beim Stellungswechsel.
                match marauderCover world brains brain ship player (ship.CruiseSpeed * (profile.RestTime + 1.5)) with
                | Some post ->
                    startEvade world brain ship toPlayer distance
                    brain.EvadeDuration <- profile.RestTime + 1.5
                    order.Post <- Some post
                | None -> ()
                order.Search <- world.Time + 0.6
        | Evade when brain.Defense.IsSome ->
            let plan = brain.Defense.Value
            if not playerAlive then enter brain ship patrol
            elif not ship.Systems.Enabled || not (FlightSystems.down ship.Systems plan.Hit.Part) ||
                 brain.StateTime >= brain.EvadeDuration || brain.Jink > 0.0 || world.Counterattack.IsSome then
                enter brain ship chase
        | Evade when brain.Maneuver = AiManeuver.Regroup ->
            if not playerAlive then enter brain ship patrol
            elif morale.Rally < 0 || brain.StateTime >= brain.EvadeDuration || brain.Jink > 0.0 || world.Counterattack.IsSome then
                enter brain ship chase
            else
                let ally = world.Enemies.[morale.Rally]
                if not ally.Alive || ally.Hull <= ally.MaxHull * 0.42 || brains.[morale.Rally].State = evade ||
                   Vec3.distanceSq ship.Position ally.Position > 560.0 * 560.0 then
                    // Den ursprünglichen Rückzug ohne neue Frist zu Ende fliegen.
                    morale.Rally <- -1
                    brain.Maneuver <- AiManeuver.Withdrawal
        | Evade when order.Post.IsSome ->
            // Aufgestöbert oder genug gewartet: wieder raus.
            if not playerAlive then enter brain ship patrol
            elif brain.StateTime > brain.EvadeDuration + 1.2 || distance < 70.0 || brain.Jink > 0.0 then
                brain.Side <- -brain.Side
                enter brain ship chase
            elif world.Time >= order.Search then
                // Der Spieler umfliegt den Brocken, der Schatten wandert mit.
                order.Search <- world.Time + 0.6
                // Ist der Weg gerade verstellt, gilt der alte Platz weiter.
                match marauderCover world brains brain ship player (ship.CruiseSpeed * 3.5) with
                | None -> ()
                | post -> order.Post <- post
        | Evade when brain.Maneuver = AiManeuver.Extend ->
            if not playerAlive then enter brain ship patrol
            elif brain.StateTime >= brain.EvadeDuration ||
                 distance > PilotFlight.extendDistance brain.Phase brain.Contact.Extends ||
                 not (brain.Contact.Target |> Option.exists (fun target -> obj.ReferenceEquals(target, player))) then
                brain.Side <- -brain.Side
                enter brain ship chase
        | Evade ->
            let clear = role = EnemyRole.Scout && brain.Maneuver <> AiManeuver.Withdrawal &&
                        brain.Maneuver <> AiManeuver.Breakaway &&
                        brain.StateTime > 1.2 && distance > EnemyProfiles.ScoutBreakAway
            // Bomber holen erst Anlauf, bevor sie wieder eindrehen (hoechstens doppelt so lange).
            let cramped = role = EnemyRole.Bomber && distance < EnemyProfiles.BomberRunUp && brain.StateTime < brain.EvadeDuration * 2.0
            // Auch Drohnen und schwere Schiffe brauchen Raum. Sonst kreisen sie am Ziel, ohne den Bug herumzubekommen.
            let crowded = not (nimble role) && role <> EnemyRole.Bomber && distance < profile.PreferredRange * 0.6 &&
                          brain.StateTime < brain.EvadeDuration + 1.5
            if (brain.StateTime > brain.EvadeDuration && not cramped && not crowded) || clear then
                if role = EnemyRole.Scout then brain.Side <- -brain.Side
                if playerAlive then
                    enter brain ship chase
                else
                    enter brain ship patrol

        // Erst nach Rückzug, Systemabwehr und regulärem Vorbeiflug entscheiden.
        // Eine bereits beantwortete Salve wird bei einem Zielwechsel nicht nachgeholt.
        if tactical world brain ship && CombatThreat.respondToHit brain.ThreatWatch ship world.Time brain.Skill &&
           playerAlive && not together && not reserve && not salvoBound &&
           (brain.State = chase || brain.State = attack) && brain.Sighted >= 0.0 && brain.Jink <= 0.0 &&
           brain.Pair.Move = TeamTactics.Free && brain.EscortPost.IsNone && world.Counterattack.IsNone &&
           ship.Systems.Breach.IsNone then
            PilotTactics.forget brain.Tactics
            enter brain ship evade
            brain.Maneuver <- AiManeuver.Breakaway
            brain.EvadeDirection <- Vec3.normalize (CombatThreat.breakDirection ship brain.Side)
            brain.EvadeDuration <- CombatThreat.breakDuration
            brain.Sighted <- -(brain.EvadeDuration + jinkWindow brain)
            brain.ThreatWatch.Exposure <- 0.0
            brain.Locked <- false

        // Beim freien Eindrehen darf ein Späher Haken schlagen oder einen
        // festgefahrenen Kurvenkampf lösen. Staffelbefehle und Abwehr bleiben bestehen.
        let contact = brain.Contact
        let mutable hook = None
        if role = EnemyRole.Scout && brain.State = chase && not reserve && brain.Jink <= 0.0 &&
           brain.Pair.Move = TeamTactics.Free && brain.EscortPost.IsNone &&
           world.Counterattack.IsNone && ship.Systems.Breach.IsNone && TeamTactics.visible world ship player then
            // In der Pause nach einem Ausweichmanöver bleibt das Schussfenster
            // offen. Die Zeit im engen Kreis läuft trotzdem weiter.
            let underFire = player.Controls.Fire || player.FireCooldown > 0.0 || brain.Skill >= AceSkill
            let threat = if underFire && brain.Sighted >= 0.0 then bearing else 0.0
            PilotFlight.observe contact player ThinkInterval threat facing distance (brain.AlertRange * FlightSystems.range ship.Systems)
            if PilotFlight.shouldExtend duel (contact.Circling >= 2.0) contact.ExposedFor threat facing distance then
                contact.Extends <- contact.Extends + 1
                contact.Circling <- 0.0
                contact.ExposedFor <- 0.0
                enter brain ship evade
                brain.Maneuver <- AiManeuver.Extend
                brain.EvadeDuration <- PilotFlight.extendTime
            elif contact.ExposedFor > 0.0 then
                hook <- PilotFlight.jink duel facing contact.ExposedFor (PilotFlight.rank brain.Skill)
                            ship toPlayer distance world.Time brain.Phase (Vec3.normalize toPlayer)
        elif brain.Maneuver <> AiManeuver.Extend then
            contact.Circling <- 0.0
            contact.ExposedFor <- 0.0

        // ---- 2. Verhalten des (ggf. neuen) Zustands ----
        c.Fire <- false
        c.Boost <- false
        c.Brake <- false
        brain.WeaponCharge <- 0.0
        brain.FiringBurst <- false
        if brain.Maneuver = AiManeuver.Jink || brain.Maneuver = AiManeuver.Tail || brain.Maneuver >= AiManeuver.Leaderless ||
           (brain.State = attack && brain.Maneuver = AiManeuver.Line) then brain.Maneuver <- AiManeuver.Standard
        let beaming =
            match ship.Beam with
            | Some beam ->
                // Die Korvette deckt die Ferne mit Batterien. Der Beam schützt den
                // Nahbereich, in den sie in Phase drei selbst vorrückt.
                let acquire = role <> EnemyRole.Commander || distance <= EnemyProfiles.EnragedRange
                beam.Trigger <- brain.State = attack && brain.PhaseShift <= 0.0 && not brain.Order.BeamHeld && (acquire || beam.Charge > 0.0)
                beam.Firing
            | None -> false
        let mutable desired = Quat.forward ship.Rotation
        let mutable aimGain = 1.0
        let mutable guardAxis = Vec3.zero

        match brain.State with
        | Patrol ->
            desired <- brain.Waypoint - ship.Position
            c.Throttle <- 0.45
        | Chase | Attack when ram ->
            desired <- toPlayer
            c.Throttle <- 1.0
        | Chase ->
            // Auf die vorausberechnete Spielerposition zuhalten statt hinterherzufliegen
            brain.Maneuver <- AiManeuver.Standard
            let lookTime = Math.Min(distance / ship.CruiseSpeed, 1.0)
            desired <- Vec3.mulAdd toPlayer player.Velocity lookTime
            c.Throttle <- 1.0

            match role with
            | EnemyRole.Scout ->
                // Flankenpunkt seitlich und leicht hinter dem Spieler anfliegen
                if flanking then
                    // Jagt der Spieler gerade einen Kameraden, geht es ohne Umweg in sein Heck.
                    let wide = if harried then 0.35 else 1.0
                    desired <-
                        desired
                        + (if order.Quarter >= 0.0 then side brain player * (profile.FlankOffset * wide)
                           else Quat.right player.Rotation * (profile.FlankOffset * brain.Side * wide)
                                + Quat.up player.Rotation * (sin brain.Phase * 30.0))
                        - Quat.forward player.Rotation * (if harried then 130.0 else 40.0)
                // Kurze Sprints; auch ihr Sprint bleibt langsamer als der Spieler.
                c.Boost <- distance > 200.0 && (harried || (world.Time + brain.Phase) % 6.0 < 1.5)
            | EnemyRole.Drone when not raiding ->
                // Schwarm: zu den anderen Drohnen aufschliessen und gemeinsam pendeln
                let mutable cx = 0.0
                let mutable cy = 0.0
                let mutable cz = 0.0
                let mutable mates = 0
                for i in 0 .. brains.Length - 1 do
                    let other = world.Enemies.[i]
                    if i <> slot && other.Alive && brains.[i].Role = EnemyRole.Drone && brains.[i].State <> evade then
                        cx <- cx + other.Position.X
                        cy <- cy + other.Position.Y
                        cz <- cz + other.Position.Z
                        mates <- mates + 1
                let mutable heading = Vec3.normalize desired
                if mates > 0 then
                    let toSwarm = Vec3(cx / float mates, cy / float mates, cz / float mates) - ship.Position
                    let gap = Vec3.length toSwarm
                    if gap > 45.0 then
                        heading <- heading + toSwarm * (Math.Min(0.7, (gap - 45.0) / 110.0) / gap)
                let w = world.Time * 1.4 + (if mates > 0 then 0.0 else brain.Phase)
                desired <- heading + Quat.right ship.Rotation * (sin w * 0.16) + Quat.up ship.Rotation * (cos (w * 0.7) * 0.1)
            | EnemyRole.Bomber ->
                // Zu nah fuer einen Anlauf und nicht ausgerichtet: erst Abstand holen statt eng zu kreisen
                if distance > 1e-3 && distance < EnemyProfiles.BomberRunUp * 0.6
                   && Vec3.dot (Quat.forward ship.Rotation) toPlayer / distance < 0.94 then
                    desired <- toPlayer * (-1.0 / distance) + Quat.right ship.Rotation * (brain.Side * 0.3)
            | _ -> ()

            if reserve then
                brain.Maneuver <- AiManeuver.Reserve
                desired <- toPlayer
                c.Throttle <- 0.0
                c.Boost <- false
                c.Brake <- true
                if duty = CombatDoctrine.Duty.Line && order.Leader >= 0 then
                    // Die zweite Reihe wartet nicht irgendwo, sondern füllt schon die Wand auf.
                    let post = CombatDoctrine.wallPost world.Enemies.[order.Leader].Position order.Front player.Position (distance + CombatDoctrine.wallScreen) order.Rank
                    let offset = post - ship.Position
                    if Vec3.lengthSq offset > 20.0 * 20.0 then
                        desired <- offset
                        c.Throttle <- 0.8
                        c.Brake <- false
            elif doctrine = CombatDoctrine.Ambush && (duty = CombatDoctrine.Duty.Hold || distance > profile.AttackRange) &&
                 (descent brain ship player).IsSome then
                // Erst unter den Spieler, dann hochziehen. Die Klammer bleibt als Blickfang vorn.
                brain.Maneuver <- if duty = CombatDoctrine.Duty.Hold then AiManeuver.Trap else AiManeuver.Rise
                desired <- (descent brain ship player).Value
                c.Throttle <- 1.0
                c.Boost <- profile.BoostSpeed > 0.0
            elif doctrine = CombatDoctrine.Ambush && role = EnemyRole.Splinter && duty <> CombatDoctrine.Duty.Hold && distance <= profile.AttackRange then
                // Hochziehen: der Bug muss vor der Salve herum sein, nicht hinterherschleppen.
                let relative = player.Velocity - ship.Velocity
                desired <- leadTurn ship (Vec3.mulAdd toPlayer relative (distance / Combat.LaserSpeed)) relative distance 1.0
            elif doctrine = CombatDoctrine.Ambush && distance > profile.AttackRange then
                // Der Splitter schneidet den Fluchtweg, die beiden Umbauten folgen aus der Deckung.
                if role = EnemyRole.Splinter then
                    desired <- Vec3.mulAdd toPlayer player.Velocity (min 3.0 (distance / 115.0))
                    c.Boost <- true
                elif role = EnemyRole.Mule then
                    c.Boost <- distance > 340.0
            elif duty = CombatDoctrine.Duty.Hold then
                // In Reichweite, aber noch fehlt einer: Bug aufs Ziel, Rohre kalt.
                brain.Maneuver <- AiManeuver.Trap
                c.Throttle <- if distance > profile.PreferredRange then 0.5 else 0.15
            elif duty = CombatDoctrine.Duty.Leaderless then
                brain.Maneuver <- AiManeuver.Leaderless
                desired <- Quat.forward ship.Rotation
                c.Throttle <- 0.4
            elif pushing && brain.Jink <= 0.0 && distance > profile.AttackRange then
                // Bei lokaler Überzahl die Flanke enger nehmen. Die Grenzen
                // für Feuerfreigabe, Salventakt und Höchsttempo bleiben gleich.
                desired <- Vec3.normalize desired + Vec3.normalize toPlayer
                c.Boost <- profile.BoostSpeed > 0.0
                brain.Maneuver <- AiManeuver.Advance
            elif raiding && distance > profile.AttackRange then
                if supported then brain.Maneuver <- AiManeuver.Pincer
                // Lose Zange: die einzelnen Plünderer wählen ihre eigene Seite
                // und ziehen bei lohnender Beute früher zur Mitte.
                let w = world.Time * 0.72 + brain.Phase
                let offset = brain.Side * (0.32 - appetite * 0.21) + sin w * 0.14
                desired <-
                    Vec3.normalize desired +
                    (if order.Quarter >= 0.0 then side brain player * (0.42 - appetite * 0.21 + sin w * 0.14)
                     else Quat.right player.Rotation * offset + Quat.up player.Rotation * (cos w * 0.18))
                c.Boost <- appetite > 0.48 && cos w > -0.5
            elif not raiding && supported && leader <> slot && brains.[leader].State = chase
                 && brains.[leader].Role <> EnemyRole.Drone && role <> EnemyRole.Scout && distance > profile.AttackRange then
                // Querlinie zum Flaggschiff, leichte Schiffe als vorgeschobener
                // Schirm. Beim Erreichen der Schussweite übernimmt die Waffenrolle.
                brain.Maneuver <- AiManeuver.Line
                let flagship = world.Enemies.[leader]
                let axis = Vec3.normalize (player.Position - flagship.Position)
                if duty = CombatDoctrine.Duty.Line then
                    // Im Anmarsch mit dem Führungsschiff mitfliegen, jeder an seinem Platz in der Wand.
                    let station = CombatDoctrine.wallPost flagship.Position order.Front player.Position preferred order.Rank
                    let offset = Vec3.mulAdd (station - ship.Position) flagship.Velocity 1.2
                    let gap = Vec3.dot offset (Vec3.normalize toPlayer)
                    desired <- offset + Vec3.normalize toPlayer * 40.0
                    c.Throttle <- if gap < -12.0 then 0.15 else 1.0
                else
                    let station = flagship.Position + CombatDoctrine.wallOffset axis ((slot - leader - 1 + brains.Length) % brains.Length)
                    desired <- Vec3.normalize desired + Vec3.normalize (station - ship.Position) * 0.68
                    if brain.StateTime < 3.0 && Vec3.dot (ship.Position - station) axis > 25.0 then
                        c.Throttle <- 0.46
        | Attack ->
            // Lead-Target-Prediction: Wo ist der Spieler, wenn der Bolt ankommt?
            // Bolts erben die Geschwindigkeit des Schuetzen, deshalb zaehlt die
            // RELATIVE Geschwindigkeit des Ziels.
            let relative = player.Velocity - ship.Velocity

            let time =
                Ballistics.interceptTime
                    toPlayer.X
                    toPlayer.Y
                    toPlayer.Z
                    relative.X
                    relative.Y
                    relative.Z
                    Combat.LaserSpeed

            let linear =
                if time > 0.0 then
                    Vec3.mulAdd toPlayer relative time
                else
                    toPlayer
            let tracking = role = EnemyRole.Scout && PilotFlight.track world ship player time brain.Skill
            let lead = if tracking then PilotTactics.driftingLead player linear time brain.Skill else linear

            brain.AimPoint <- ship.Position + lead

            // Kleine, langsam wandernde Zielabweichung - sonst waere jeder Schuss ein Treffer
            // Neulinge streuen stärker, Asse halten ruhiger; im Mittel bleibt der Wert des Profils.
            let wobble = distance * profile.AimError * (if nimble role then 1.3 - 0.6 * brain.Skill else 1.0)
            let w = world.Time * 0.85 + brain.Phase

            let mutable aim =
                Vec3(
                    lead.X + sin w * wobble,
                    lead.Y + cos (w * 1.3) * wobble,
                    lead.Z + sin (w * 0.7 + 1.0) * wobble
                )

            aimGain <- 1.5

            // Jede Salve beginnt mit einer echten, sichtbaren Vorwarnung. Zwischen
            // den Salven entsteht Zeit zum Gegenangriff oder zum Positionswechsel.
            // Eine Aufladung ist ein Versprechen: Wer den Bug nicht rechtzeitig herumbekommt, wartet damit.
            let late =
                not (nimble role) && role <> EnemyRole.Bomber && role <> EnemyRole.Commander &&
                turnIn ship facing toPlayer relative distance (profile.ChargeTime + profile.BurstTime * 0.5 + TurnReserve)
            if not sharedClock && late && salvoClock () < 2.0 * ThinkInterval then brain.SalvoStart <- brain.StateTime
            let cycleTime = salvoClock ()
            if cycleTime < 2.0 * ThinkInterval then brain.SalvoHeld <- late
            // Ohne Führung fehlt der Feuerbefehl, und ein Köder hat anderes zu tun.
            if duty = CombatDoctrine.Duty.Leaderless || duty = CombatDoctrine.Duty.Bait then
                brain.SalvoHeld <- true
                brain.Locked <- false
                if not sharedClock then brain.SalvoStart <- brain.StateTime
            let joined = (not sharedClock || brain.StateTime >= cycleTime) && not brain.SalvoHeld
            let salvoEnd = profile.ChargeTime + profile.BurstTime
            let locks = role = EnemyRole.Bomber || (role = EnemyRole.Commander && brain.BossPhase >= 2)

            if not joined then
                ()
            elif cycleTime < profile.ChargeTime then
                let charge = cycleTime / profile.ChargeTime
                brain.WeaponCharge <- charge
                if charge < LockAt then
                    brain.Locked <- false
                elif locks && not brain.Locked then
                    // Kurs einfrieren: die Salve folgt dieser Bahn, nicht mehr dem Spieler.
                    brain.Lock <- player.Position
                    brain.LockVelocity <- player.Velocity
                    brain.LockTime <- world.Time
                    brain.Locked <- true
                    brain.BatteryTimer <- 0.0
            elif cycleTime < salvoEnd then
                brain.FiringBurst <- true
            else
                brain.Locked <- false

            // Bomber feuern die Buggeschuetze entlang der eingefrorenen Bahn; vorher halten sie
            // ohne Zielfehler vor, damit beim Einfrieren nichts springt.
            if role = EnemyRole.Bomber then
                if brain.Locked then
                    aim <- lockedAim world brain ship
                    brain.AimPoint <- ship.Position + aim
                else
                    aim <- lead

            desired <-
                if tracking then PilotTactics.trackingCourse (Vec3.normalize aim) relative distance brain.Skill
                // Ab Phase 2 trägt die Korvette den Kampf mit den Batterien. Wer dann den Kurs wechselt, entkommt ihr.
                // Aus dem Kessel schießt ein Nox quer zur Bahn des Spielers und muss den Bug mitziehen.
                elif (role = EnemyRole.Scout && order.Quarter < 0.0) || role = EnemyRole.Bomber || (role = EnemyRole.Commander && brain.BossPhase >= 2) then aim
                else leadTurn ship aim relative distance aimGain

            // Abstand halten: aufschliessen, wenn weit weg; Schub raus, wenn nah
            let holdRange =
                if distance > preferred * 1.3 then 0.85
                elif distance > preferred then 0.35
                else 0.0

            // Kreisbahn um den Spieler (Drohnen, Kanonenboot): quer zur Sichtlinie mit Abstandskorrektur
            let orbit (pull: float) =
                let line = if distance > 1e-3 then toPlayer / distance else Quat.forward ship.Rotation
                let axis = if abs line.Y > 0.9 then Vec3.unitX else Vec3.unitY
                let tangent =
                    let own = side brain player
                    let own = own - line * Vec3.dot own line
                    // Mit fester Angriffsseite dorthin, sonst waagerecht um den Spieler.
                    if Vec3.lengthSq own > 0.1 then Vec3.normalize own
                    else Vec3.normalize (Vec3.cross line axis) * brain.Side
                let radial = Math.Max(-0.8, Math.Min(0.8, (distance - preferred) / preferred * 2.0))
                tangent * pull + line * radial

            // Unter Führung nimmt AETHER in der Feuerpause seinen Platz in der Wand ein, statt zu kreisen.
            // Auch das Führungsschiff hält dann seine Stelle. Dort zeigt der Bug schon wieder zum Spieler.
            let mutable pace = -1.0
            let station circle =
                if duty = CombatDoctrine.Duty.Line && order.Leader >= 0 then
                    brain.Maneuver <- AiManeuver.Line
                    let post = CombatDoctrine.wallPost world.Enemies.[order.Leader].Position order.Front player.Position preferred order.Rank
                    let offset = post - ship.Position
                    let gap = Vec3.length offset
                    if gap > 16.0 then
                        pace <- min 1.0 (gap / 45.0 + 0.2)
                        offset
                    else
                        pace <- 0.0
                        toPlayer
                elif led && order.Leader = slot && order.Rank > 0 then
                    pace <- holdRange
                    toPlayer
                else circle

            let resting = joined && cycleTime >= salvoEnd
            // In der Feuerpause versetzen, bis der eigene Bug gerade noch rechtzeitig zurückkommt.
            let circling = resting && not (turnIn ship facing toPlayer relative distance (cycle - cycleTime + profile.ChargeTime))

            match role with
            | EnemyRole.Scout when tailing ->
                aimGain <- PilotFlight.pursuitGain
                c.Throttle <- PilotFlight.pursuitThrottle brain.Style ship player toPlayer distance
                c.Boost <- distance > preferred * 1.25 && Vec3.dot player.Velocity toPlayer > ship.CruiseSpeed * distance
                brain.Maneuver <- AiManeuver.Tail
            | EnemyRole.Splinter ->
                c.Throttle <- 1.0
                c.Boost <- true
            | EnemyRole.Scout ->
                // Vorbeiflug: Fahrt behalten, bis der Abstand zum Loesen zwingt
                c.Throttle <- if pushing then 1.0 else 0.8
            | EnemyRole.Bomber ->
                // Anlauf mit Nachbrenner
                c.Throttle <- 1.0
                c.Boost <- true
            | EnemyRole.Blocker ->
                // Bereits beim Laden bremsen: der Faecher sperrt die kurze Anfluglinie.
                c.Throttle <- holdRange
                c.Brake <- distance < preferred
            | EnemyRole.Drone ->
                // Zwischen zwei Schwarmsalven kreisen, rechtzeitig vor der Salve eindrehen
                if circling then
                    desired <- station (orbit 0.9)
                    aimGain <- 1.0
                    c.Throttle <- 0.75
                else
                    // Auf Wunschabstand stehen bleiben, statt mit Restschub ins Ziel zu treiben.
                    c.Brake <- distance < preferred * 0.85
                    c.Throttle <- if c.Brake then 0.0 else max holdRange 0.2
            | EnemyRole.Mule ->
                // Der Frachter bremst zum Feuern und zieht in der Ladepause seitlich weg.
                if circling then
                    desired <- orbit 0.72
                    c.Throttle <- 0.85
                else
                    c.Throttle <- holdRange
                    c.Brake <- distance < preferred
            | EnemyRole.Gunship | EnemyRole.Clamp ->
                // In der Feuerpause Breitseite zeigen und seitlich versetzen
                if beaming then
                    // Der Strahl braucht keinen Vorhalt. Beim Abkühlen wieder Breitseite zeigen.
                    desired <- toPlayer
                    c.Throttle <- holdRange
                elif circling then
                    desired <- station (orbit 0.8)
                    aimGain <- 1.0
                    // Erst abdrehen, dann Fahrt aufnehmen: sonst schiebt jede Pause das Boot naeher heran
                    let offLine = distance < 1e-3 || Vec3.dot (Quat.forward ship.Rotation) toPlayer / distance < 0.7
                    c.Throttle <- if offLine || distance > preferred then 0.7 else 0.1
                else
                    c.Throttle <- holdRange
            | EnemyRole.Commander ->
                c.Throttle <- if brain.BossPhase >= 3 && distance > preferred then 1.0 else holdRange
            | _ ->
                c.Throttle <- holdRange
            if pace >= 0.0 then
                c.Throttle <- pace
                c.Brake <- pace = 0.0
            elif duty = CombatDoctrine.Duty.Line && order.Leader >= 0 then
                // Beim Laden und Feuern nicht aus der Wand heraustreiben.
                let post = CombatDoctrine.wallPost world.Enemies.[order.Leader].Position order.Front player.Position preferred order.Rank
                if Vec3.dot (post - ship.Position) (Quat.forward ship.Rotation) < 8.0 then
                    c.Throttle <- 0.0
                    c.Brake <- true
            if duty = CombatDoctrine.Duty.Leaderless then
                brain.Maneuver <- AiManeuver.Leaderless
                desired <- Quat.forward ship.Rotation
                c.Throttle <- 0.4
                c.Boost <- false

            let aimLength = Vec3.length aim
            // Rohre auf die Zielentfernung einstellen
            ship.Convergence <- aimLength

            if brain.FiringBurst && role = EnemyRole.Blocker && ship.FireCooldown <= 0.0 && distance < profile.AttackRange then
                fireSalvo world brain ship slot (ship.Position + aim)
            elif brain.FiringBurst && role <> EnemyRole.Bomber && role <> EnemyRole.Blocker && distance < profile.AttackRange * 1.1 && aimLength > 1e-3 then
                c.Fire <-
                    if tailing then Vec3.dot (Quat.forward ship.Rotation) aim > aimLength * PilotFlight.pursuitCone
                    else onTarget (doctrine = CombatDoctrine.Ambush) ship player aim aimLength && not (led && friendAhead world slot ship aim)

            // Gerichtete Salven: Bomber immer, Korvette ab Phase 2 zusaetzlich zu den Buggeschuetzen.
            if locks && brain.FiringBurst && brain.Locked then
                brain.BatteryTimer <- brain.BatteryTimer - ThinkInterval
                if brain.BatteryTimer <= 0.0 then
                    brain.BatteryTimer <- (if role = EnemyRole.Bomber then profile.FireInterval else BatteryInterval)
                    fireSalvo world brain ship slot (ship.Position + lockedAim world brain ship)
        | Evade when brain.Maneuver = AiManeuver.Extend ->
            brain.EvadeDirection <- PilotFlight.extendCourse ship toPlayer distance bearing world.Time brain.Phase
            desired <- brain.EvadeDirection
            aimGain <- 1.2
            c.Throttle <- 1.0
            c.Boost <- duel
        | Evade when brain.Maneuver = AiManeuver.Breakaway ->
            desired <- brain.EvadeDirection
            aimGain <- 1.5
            c.Throttle <- 1.0
            c.Boost <- profile.BoostSpeed > 0.0
        | Evade when brain.Defense.IsSome ->
            let plan = brain.Defense.Value
            let remaining = min ship.Systems.Faults.[int plan.Hit.Part] (brain.EvadeDuration - brain.StateTime)
            match SystemDefense.shelter world ship plan remaining with
            | Some point ->
                brain.Maneuver <- AiManeuver.Shelter
                let offset = point - ship.Position
                let gap = Vec3.length offset
                c.Brake <- gap < 6.0
                c.Throttle <- if c.Brake then 0.0 else min 1.0 (gap / 24.0)
                if not c.Brake then desired <- offset
                aimGain <- 1.4
            | None ->
                brain.Maneuver <- AiManeuver.Guard
                guardAxis <- SystemDefense.turnAxis ship plan
                c.Throttle <- 0.8
        | Evade when brain.Maneuver = AiManeuver.Regroup ->
            // Auf der abgewandten Seite hinter dem Kameraden einordnen.
            let mate = world.Enemies.[morale.Rally]
            let post = Vec3.mulAdd mate.Position brain.EvadeDirection 60.0
            let offset = post - ship.Position
            if Turret.clearShot world ship.Position post then
                let gap = Vec3.length offset
                desired <- if gap > 12.0 then offset else Quat.forward mate.Rotation
                c.Throttle <- if gap > 48.0 then 1.0 else 0.35
                c.Boost <- gap > 135.0 && profile.BoostSpeed > 0.0
            else
                morale.Rally <- -1
                brain.Maneuver <- AiManeuver.Withdrawal
                desired <- brain.EvadeDirection
                c.Throttle <- 1.0
        | Evade when order.Post.IsSome ->
            brain.Maneuver <- AiManeuver.Shelter
            let offset = order.Post.Value - ship.Position
            let gap = Vec3.length offset
            // Angekommen: bremsen und den Bug schon dorthin drehen, wo der Spieler auftauchen wird.
            c.Brake <- gap < 8.0
            c.Throttle <- if c.Brake then 0.0 else min 1.0 (gap / 24.0 + 0.2)
            c.Boost <- gap > 70.0 && profile.BoostSpeed > 0.0
            desired <- if c.Brake then toPlayer else offset
            aimGain <- 1.4
        | Evade ->
            // Ausweichrichtung mit ueberlagertem Zickzack
            let w = world.Time * 1.6 + brain.Phase

            desired <-
                brain.EvadeDirection
                + Quat.up ship.Rotation * (sin w * 0.2)
                + Quat.right ship.Rotation * (cos (w * 0.8) * 0.25)

            // Träge Rümpfe erst wegdrehen, dann Fahrt aufnehmen. Sonst schiebt sie jedes Absetzen näher heran.
            c.Throttle <- if role = EnemyRole.Drone && facing > 0.4 && distance < profile.PreferredRange then 0.15 else 1.0
            // Spaeher loesen sich mit Sprint
            c.Boost <- raiding || role = EnemyRole.Scout || role = EnemyRole.Blocker

        let mutable attitude = None
        match flightOrder world slot brain ship player profile reserve hook style with
        | Some (Course(course, throttle, boost, brake)) ->
            desired <- course
            aimGain <- 1.4
            c.Throttle <- throttle
            c.Boost <- boost
            c.Brake <- brake
            c.Fire <- false
        | Some (Attitude(pitch, yaw, roll, throttle, boost)) ->
            desired <- Quat.forward ship.Rotation
            attitude <- Some (Vec3(pitch, yaw, roll))
            c.Throttle <- throttle
            c.Boost <- boost
            c.Brake <- false
            c.Fire <- false
        | Some (Speed(throttle, boost)) ->
            c.Throttle <- max PilotFlight.minThrottle throttle
            c.Boost <- boost
        | Some (Withdraw duration) ->
            breakContact brain ship player duration
            desired <- brain.EvadeDirection
            c.Throttle <- 1.0
            c.Boost <- true
        | None -> ()

        // Ausbruch aus der Schusslinie: mit vollem Schub quer zur Sichtlinie wegziehen, ohne zu feuern.
        // Die Richtung dreht dabei langsam weiter, damit daraus eine Rolle statt einer Geraden wird.
        if brain.Jink > 0.0 then
            let elapsed = jinkTime brain - brain.Jink
            brain.Jink <- brain.Jink - ThinkInterval
            let line = if distance > 1e-3 then toPlayer / distance else Quat.forward ship.Rotation
            let axis = if abs line.Y > 0.9 then Vec3.unitX else Vec3.unitY
            let side = Vec3.normalize (Vec3.cross line axis)
            let lift = Vec3.cross side line
            let w = elapsed * 1.5
            let rise = if sin brain.Phase >= 0.0 then 1.0 else -1.0
            let lateral =
                if Vec3.lengthSq brain.DodgeAxis > 0.0 then brain.DodgeAxis
                else side
            desired <- Vec3.normalize desired * 0.3 + lateral * (cos w * brain.JinkTurn) + lift * (sin w * rise + 0.25 * rise)
            aimGain <- 1.5
            c.Throttle <- 1.0
            // Nur Asse zünden dabei den Nachbrenner; die anderen bleiben im Kurvenkampf.
            c.Boost <- profile.BoostSpeed > 0.0 && brain.Skill >= AceSkill
            c.Brake <- false
            c.Fire <- false
            if brain.Maneuver = AiManeuver.Standard then brain.Maneuver <- AiManeuver.Jink

        // Nachbarn frueh seitlich umfliegen. Skalare Akkumulatoren vermeiden pro
        // Nachbar neue Vektoren und halten auch groessere Gegnergruppen bezahlbar.
        let intended = Vec3.normalize desired
        let mutable separationX = 0.0
        let mutable separationY = 0.0
        let mutable separationZ = 0.0
        let mutable crowding = 0.0
        for other in world.Enemies do
            if other.Alive && not (obj.ReferenceEquals(ship, other)) then
                let dx = ship.Position.X - other.Position.X
                let dy = ship.Position.Y - other.Position.Y
                let dz = ship.Position.Z - other.Position.Z
                let distanceSq = dx * dx + dy * dy + dz * dz
                let space = ship.Radius + other.Radius + 26.0
                if distanceSq < space * space then
                    let gap = sqrt distanceSq
                    let pressure = 1.0 - gap / space
                    crowding <- max crowding pressure
                    if gap > 0.01 then
                        let weight = pressure * pressure / gap
                        separationX <- separationX + dx * weight
                        separationY <- separationY + dy * weight
                        separationZ <- separationZ + dz * weight
                    else
                        separationX <- separationX + sin brain.Phase
                        separationY <- separationY + cos brain.Phase

        let direction =
            Vec3.normalize (intended + Vec3(separationX, separationY, separationZ) * 2.8)

        if crowding > 0.15 then
            c.Throttle <- max c.Throttle 0.3
        if crowding > 0.45 then
            c.Throttle <- min c.Throttle 0.4
            c.Boost <- false
        if Vec3.dot intended direction < 0.995 then
            c.Fire <- false

        // ---- 3. Hindernisvermeidung (hat Vorrang vor allem anderen) ----
        let speed = Vec3.length ship.Velocity

        let heading =
            if speed > 5.0 then
                ship.Velocity / speed
            else
                Quat.forward ship.Rotation

        let urgency =
            AsteroidField.findThreat
                world.Asteroids
                ship.Position.X
                ship.Position.Y
                ship.Position.Z
                heading.X
                heading.Y
                heading.Z
                (40.0 + speed * 1.6)
                (ship.Radius + 6.0)
                threat

        brain.AvoidingShip <- avoidExcept world ship (if ram then Some player else None)
        // Wer still hinter seinem Brocken wartet, darf dicht dran bleiben.
        let waiting = brain.Maneuver = AiManeuver.Sneak && c.Throttle <= 0.0 && speed < 8.0
        if urgency > 0.0 && not waiting then
            let away = Vec3(float threat.[0], float threat.[1], float threat.[2])
            let weight = Math.Min(1.0, urgency * 2.5)
            // Quer zum Kurs ausweichen, aber etwas Vorwaertsanteil behalten
            steerTowards ship (Vec3.normalize (direction * (1.0 - weight) + (heading * 0.4 + away) * weight)) 1.0

            if urgency > 0.5 then
                c.Fire <- false
                c.Boost <- false
                c.Throttle <- min c.Throttle 0.3
        elif brain.AvoidingShip then ()
        elif crowding <= 0.0 && (brain.Maneuver = AiManeuver.Guard || attitude.IsSome) then
            // Die Drehung benutzt die normalen, ggf. beschädigten Steuerdüsen.
            let axes = defaultArg attitude guardAxis
            c.Pitch <- axes.X
            c.Yaw <- axes.Y
            c.Roll <- axes.Z
        else
            steerTowards ship direction aimGain

        updatePower world brain ship

    /// Korvette: Phasen nach Huelle. Jeder Wechsel haelt die Huelle an der Schwelle fest, laedt
    /// den Schild neu, ruft Eskorte und beginnt mit einer frischen, sichtbaren Aufladung.
    /// Waehrend des kurzen Schildstosses prallt alles ab - so findet jede Phase auch dann statt,
    /// wenn der Spieler mit Overdrive feuert.
    let private updateBoss (brain: AiBrain) (ship: Ship) (dt: float) =
        if bossPhase ship > brain.BossPhase then
            brain.BossPhase <- brain.BossPhase + 1
            ship.Hull <- max ship.Hull (ship.MaxHull * (if brain.BossPhase = 2 then 0.34 else 0.02))
            brain.PhaseShift <- EnemyProfiles.PhaseShield
            brain.EscortCall <- true
            brain.Locked <- false
            if brain.State = attack then
                brain.StateTime <- 0.0
                brain.SalvoStart <- 0.0
        if brain.PhaseShift > 0.0 then
            brain.PhaseShift <- brain.PhaseShift - dt
            ship.Shield <- ship.MaxShield
            ship.ShieldDelay <- 0.0
            ship.ShieldFlash <- max ship.ShieldFlash 0.7

    /// Aufgaben im Verband verteilen, bevor der erste Pilot entscheidet. Alle sehen dieselbe Lage.
    let private brief doctrine (world: World) (brains: AiBrain[]) dt =
        let ships, player, now = world.Enemies, world.Player, world.Time
        let engaged (b: AiBrain) = b.State = chase || b.State = attack
        let committed (b: AiBrain) = b.FiringBurst || b.WeaponCharge > 0.0
        match doctrine with
        | CombatDoctrine.Aether ->
            let flagship = CombatDoctrine.flagship world (fun i -> brains.[i].Role) (fun i -> brains.[i].Order.Leader)
            // Die Wand dreht sich träge. Ein neues Führungsschiff übernimmt ihre Richtung.
            let mutable front = Vec3.zero
            if flagship >= 0 then
                let order = brains.[flagship].Order
                let before = order.Leader
                if Vec3.lengthSq order.Front = 0.0 && before >= 0 then order.Front <- brains.[before].Order.Front
                let line = player.Position - ships.[flagship].Position
                if Vec3.lengthSq line > 1.0 then
                    order.Front <- CombatDoctrine.turnFront order.Front (Vec3.normalize line) (CombatDoctrine.wallTurn * dt)
                front <- order.Front
            let mutable rank = 0
            for i in 0 .. ships.Length - 1 do
                let ship, brain = ships.[i], brains.[i]
                if ship.Alive then
                    let order, role = brain.Order, brain.Role
                    if order.Leader >= 0 && order.Leader <> i && role <> EnemyRole.Scout && engaged brain then
                        let lost = ships.[order.Leader]
                        if not lost.Alive && lost.Hull <= 0.0 && Vec3.distanceSq lost.Position ship.Position < 700.0 * 700.0 then
                            order.Duty <- CombatDoctrine.Duty.Leaderless
                            order.Until <- now + CombatDoctrine.commandGap
                    order.Leader <- flagship
                    if order.Duty <> CombatDoctrine.Duty.Leaderless || now >= order.Until then
                        if flagship >= 0 && flagship <> i && CombatDoctrine.inWall role then
                            order.Duty <- CombatDoctrine.Duty.Line
                            order.Front <- front
                            order.Rank <- rank
                            rank <- rank + 1
                        else order.Duty <- CombatDoctrine.Duty.Free
            // Am Rang des Führungsschiffs steht, wie viele in seiner Wand stehen.
            if flagship >= 0 then brains.[flagship].Order.Rank <- rank
            // Im Verband strahlt nur einer. Er behält den Strahl, solange er angreift. Danach
            // übernimmt das schwerste Schiff, also zuerst das Führungsschiff.
            let mutable beamer, claim = -1, 0.0
            for i in 0 .. ships.Length - 1 do
                let ship, brain = ships.[i], brains.[i]
                let near = brain.Role <> EnemyRole.Commander || Vec3.distance ship.Position player.Position <= EnemyProfiles.EnragedRange
                if ship.Alive && ship.Beam.IsSome && brain.State = attack && near then
                    let score = ship.MaxHull + (if brain.Order.BeamHeld then 0.0 else 10000.0)
                    if score > claim then
                        claim <- score
                        beamer <- i
            for i in 0 .. ships.Length - 1 do brains.[i].Order.BeamHeld <- beamer >= 0 && beamer <> i
        | CombatDoctrine.Nox _ ->
            let nose = Quat.forward player.Rotation
            let bearing (ship: Ship) =
                let line = ship.Position - player.Position
                Vec3.dot nose line / max 0.01 (Vec3.length line)
            // Den jagt der Spieler gerade: am nächsten an seiner Nase und in Reichweite.
            let mutable pack, marked, best = 0, -1, 0.93
            for i in 0 .. ships.Length - 1 do
                let ship = ships.[i]
                if ship.Alive && brains.[i].Role <> EnemyRole.Drone && brains.[i].Maneuver <> AiManeuver.Withdrawal then
                    pack <- pack + 1
                    if not brains.[i].Order.Hidden && Vec3.distanceSq ship.Position player.Position < 360.0 * 360.0 && bearing ship > best then
                        best <- bearing ship
                        marked <- i
            // Jedem im Rudel seine Richtung. Neu verteilt wird nur, wenn sich das Rudel ändert.
            let inPack i = ships.[i].Alive && brains.[i].Role <> EnemyRole.Drone && brains.[i].Maneuver <> AiManeuver.Withdrawal
            let mutable stale = false
            for i in 0 .. ships.Length - 1 do
                if inPack i && brains.[i].Order.Rank <> pack then stale <- true
            if stale then
                let free = ResizeArray<float>(CombatDoctrine.quarters pack)
                for i in 0 .. ships.Length - 1 do
                    if inPack i then
                        let current = CombatDoctrine.angleOf ships.[i] player
                        let mutable pick = 0
                        for k in 1 .. free.Count - 1 do
                            if cos (free.[k] - current) > cos (free.[pick] - current) then pick <- k
                        brains.[i].Order.Quarter <- free.[pick]
                        brains.[i].Order.Rank <- pack
                        free.RemoveAt pick
            // Einer beschäftigt den Spieler, solange die anderen schleichen.
            let busy i =
                let mutable found = false
                for k in 0 .. ships.Length - 1 do
                    if k <> i && ships.[k].Alive && (brains.[k].State = attack || brains.[k].Order.Duty = CombatDoctrine.Duty.Bait) then found <- true
                found
            // Der Kessel am Überfallpunkt schließt sich für alle im selben Moment.
            let mutable pocket, strike = false, false
            for i in 0 .. ships.Length - 1 do
                let ship, order = ships.[i], brains.[i].Order
                if ship.Alive && order.Duty = CombatDoctrine.Duty.Sneak && order.SneakReady <= 0.0 then
                  pocket <- true
                  if now >= order.SneakEnd - CombatDoctrine.sneakTime + CombatDoctrine.lairQuiet &&
                     (now >= order.Wait || bearing ship < 0.35 || Vec3.distanceSq ship.Position player.Position < 130.0 * 130.0 ||
                      ship.Hull + ship.Shield < brains.[i].HealthAtEntry - 0.5) then strike <- true
            // Verdeckter Anflug von Brocken zu Brocken. Liefert, ob das Schiff gerade schleicht.
            let sneak i (ship: Ship) (brain: AiBrain) =
                let order = brain.Order
                let distance = Vec3.distance ship.Position player.Position
                let next () =
                    let goal = player.Position + CombatDoctrine.lateral player order.Quarter * 70.0 - nose * 110.0
                    CombatCover.stalk world ship player.Position goal (ship.CruiseSpeed * 5.0) CombatDoctrine.sneakDetour
                let finish () =
                    order.Cover <- None
                    order.SneakReady <- now + CombatDoctrine.sneakPause
                    false
                if brain.State <> chase || order.Quarter < 0.0 || (i = marked && not order.Hidden) then false
                elif order.Duty = CombatDoctrine.Duty.Sneak then
                    match order.Cover with
                    | None -> finish ()
                    | _ when order.SneakReady <= 0.0 && strike -> finish ()
                    | _ when now >= order.SneakEnd || distance < 85.0 -> finish ()
                    | Some post when Vec3.distance ship.Position post < CombatCover.Arrived ->
                        if order.Wait <= 0.0 then order.Wait <- now + CombatDoctrine.sneakHold
                        // Warten, bis der Spieler wegsieht oder die Geduld endet. Dann weiter oder zuschlagen.
                        if now < order.Wait && (order.SneakReady <= 0.0 || bearing ship > 0.3 || now < order.Wait - CombatDoctrine.sneakHold + 0.6) then true
                        else
                            order.Wait <- 0.0
                            order.Cover <- if distance < (EnemyProfiles.profile brain.Role).AttackRange * 0.85 then None else next ()
                            order.Cover.IsSome || finish ()
                    | Some _ ->
                        if now >= order.Search then
                            order.Search <- now + 0.7
                            match next () with
                            | None -> ()
                            | cover -> order.Cover <- cover
                        true
                elif now >= order.SneakReady && now >= order.Search && (order.SneakReady <= 0.0 || (distance > CombatDoctrine.sneakRange && busy i)) then
                    order.Search <- now + 0.5
                    // Wer schon im Schatten liegt, wartet dort auf seinen Moment. Der Sprecher bleibt offen vorn.
                    let lurking = not (Turret.clearShot world player.Position ship.Position)
                    let opening = order.SneakReady <= 0.0
                    order.Cover <- if lurking then Some ship.Position elif opening then None else next ()
                    order.Wait <- if not lurking then 0.0 else now + (if opening then CombatDoctrine.lairHold else CombatDoctrine.sneakHold)
                    order.SneakEnd <- now + CombatDoctrine.sneakTime
                    order.Cover.IsSome || (opening && finish ())
                else false
            // Ein offener Schild beendet jede Zurückhaltung. Allein lohnt kein Spiel mit Köder.
            let playing = pack > 1 && player.Alive && player.Shield > 0.0 && world.DamageEnabled
            let glance = int (now * 10.0) <> int ((now - 1.0 / 120.0) * 10.0)
            for i in 0 .. ships.Length - 1 do
                let ship, brain = ships.[i], brains.[i]
                if ship.Alive then
                    let order = brain.Order
                    if glance || brain.StateTime <= 0.0 then order.Hidden <- not (Turret.clearShot world player.Position ship.Position)
                    if i <> marked then order.Marked <- -1.0
                    elif order.Marked < 0.0 then order.Marked <- now
                    if brain.Role = EnemyRole.Drone || not playing || not (engaged brain) || committed brain || brain.Morale.Shaken ||
                       not (obj.ReferenceEquals(opponent world i, player)) then order.Duty <- CombatDoctrine.Duty.Free
                    elif pocket && not strike && nimble brain.Role && brain.State = chase && order.Duty <> CombatDoctrine.Duty.Sneak &&
                         not (order.SneakReady <= 0.0 && order.Hidden) then
                        // Ein Jäger als Sprecher steht im Weg und redet, bis der Kessel zu ist. Ein Kanonenboot eröffnet selbst.
                        order.Duty <- CombatDoctrine.Duty.Hold
                    elif order.Duty = CombatDoctrine.Duty.Bait && now < order.Until && bearing ship > 0.6 then ()
                    elif i = marked && nimble brain.Role && now >= order.Ready && now - order.Marked >= CombatDoctrine.markTime then
                        order.Duty <- CombatDoctrine.Duty.Bait
                        order.Until <- now + CombatDoctrine.baitTime
                        order.Ready <- order.Until + CombatDoctrine.baitPause
                    elif sneak i ship brain then order.Duty <- CombatDoctrine.Duty.Sneak
                    elif brain.State = chase && brain.StateTime < CombatDoctrine.stalkPatience &&
                         bearing ship > (if nimble brain.Role then 0.3 else 0.75) &&
                         Vec3.distanceSq ship.Position player.Position > 120.0 * 120.0 then
                        order.Duty <- CombatDoctrine.Duty.Stalk
                    else order.Duty <- CombatDoctrine.Duty.Free
        | CombatDoctrine.Ambush ->
            // Die Falle ist zu, sobald alle in Reichweite sind, einer getroffen wird oder die Geduld endet.
            let mutable sprung, waiting = false, false
            for i in 0 .. ships.Length - 1 do
                let ship, brain = ships.[i], brains.[i]
                if ship.Alive then
                    let inside = Vec3.distance ship.Position player.Position < (EnemyProfiles.profile brain.Role).AttackRange
                    if brain.Order.Sprung || not (engaged brain) || brain.State = attack ||
                       ship.Hull + ship.Shield < brain.HealthAtEntry - 0.5 ||
                       (inside && brain.StateTime > CombatDoctrine.trapPatience) then sprung <- true
                    if not inside then waiting <- true
            let mutable rank = 0
            for i in 0 .. ships.Length - 1 do
                let brain = brains.[i]
                if ships.[i].Alive then
                    if Vec3.lengthSq brain.Order.Below = 0.0 then brain.Order.Below <- -(Quat.up player.Rotation)
                    if not brain.Order.Sprung then
                        brain.Order.Rank <- rank
                        rank <- rank + 1
                    brain.Order.Sprung <- sprung || not waiting
                    brain.Order.Duty <- if brain.Order.Sprung then CombatDoctrine.Duty.Free else CombatDoctrine.Duty.Hold

    /// Fuehrt fuer alle lebenden Gegner faellige Entscheidungen aus.
    /// Einmal pro Physikschritt aufrufen, vor Physics.step.
    let private updateGroup doctrine rack style (world: World) (brains: AiBrain[]) (dt: float) =
        let enemies = world.Enemies

        if enemies.Length > 1 then
            let mutable plan = false
            for i in 0 .. enemies.Length - 1 do
                let b = brains.[i]
                if enemies.[i].Alive && b.Role = EnemyRole.Scout && b.ThinkTimer <= dt then plan <- true
            if plan then coordinate doctrine world brains
        if world.DamageEnabled then brief doctrine world brains dt

        for i in 0 .. enemies.Length - 1 do
            let ship = enemies.[i]

            if ship.Alive && world.Pilot.PulseTime > 5.0 && brains.[i].Role = EnemyRole.Drone then
                ship.Controls.Fire <- false
                brains.[i].FiringBurst <- false
                brains.[i].WeaponCharge <- 0.0
                brains.[i].State <- AiState.Patrol
                brains.[i].Maneuver <- AiManeuver.Standard
                brains.[i].ThinkTimer <- 0.0
            elif ship.Alive then
                let brain = brains.[i]
                if brain.Role = EnemyRole.Commander then updateBoss brain ship dt
                brain.StateTime <- brain.StateTime + dt
                brain.ThinkTimer <- brain.ThinkTimer - dt

                if brain.ThinkTimer <= 0.0 then
                    brain.ThinkTimer <- brain.ThinkTimer + ThinkInterval

                    if brain.ThinkTimer < 0.0 then
                        brain.ThinkTimer <- 0.0

                    think doctrine rack style world brains i ship

    /// Missionsverbände und Zolljäger gehören zu AETHER.
    let update world brains dt = updateGroup fleetOrder None None world brains dt
    let updateArmed world brains rack dt = updateGroup fleetOrder (Some rack) None world brains dt
    let ambushArmed world brains rack dt = updateGroup ambushOrder (Some rack) None world brains dt
    let train world brains rack style dt = updateGroup fleetOrder rack style world brains dt

    let raid world brains cargo dt = updateGroup (CombatDoctrine.Nox (prizeValue cargo)) None None world brains dt
    let raidArmed world brains cargo rack dt = updateGroup (CombatDoctrine.Nox (prizeValue cargo)) (Some rack) None world brains dt
