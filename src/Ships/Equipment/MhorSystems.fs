namespace SpaceEngine

open System

/// Die fremde Technik der Fregatte Mhor-Ghalath: Schlund, Augentürme und lebende Brut.
/// Reine Regeln und Zustand ohne Welt, Eingabe oder Darstellung. Zeiten in Spielsekunden.
/// Die Wirkung in der Welt steht in `MhorCombat`.
[<RequireQualifiedAccess>]
module MhorSystems =

    // ---------------------------------------------------------------------------------
    //  Schlund: ein Strahl aus dem Maul, der durch alles auf seiner Bahn schneidet
    // ---------------------------------------------------------------------------------

    let lanceRange = 520.0

    /// Schaden je Sekunde in Schüssen des Rumpfs: gegen Schilde und gegen die Hülle.
    let lanceShield = 6.0
    let lanceHull = 4.0
    let lanceRock = 6.0

    /// Halbe Breite des Strahls in Metern.
    let lanceRadius = 2.2

    /// Zielhilfe: Innerhalb dieses Winkels zur Nase biegt der Strahl zum nächsten Ziel.
    let lanceCone = cos (7.0 * Math.PI / 180.0)

    /// Wie schnell der Strahl der Zielhilfe nachschwenkt (1/s).
    let lanceSwing = 8.0

    /// Laden, Hitze je Sekunde, Abkühlung und Pause nach Überhitzen oder Loslassen.
    let lanceProfile damage : BeamProfile =
        { ShieldDps = damage * lanceShield; HullDps = damage * lanceHull
          FullRange = lanceRange; Range = lanceRange; ConeCos = lanceCone
          ChargeTime = 0.55; HeatPerSec = 20.0; CoolingPerSec = 32.0; LockoutTime = 0.5; Dwell = 0.0 }

    // ---------------------------------------------------------------------------------
    //  Augentürme
    // ---------------------------------------------------------------------------------

    [<Literal>]
    let Eyes = 4

    let eyeRange = 280.0
    let eyeInterval = 1.1

    /// Schaden je Augenbolzen in Schüssen des Rumpfs.
    let eyeDamage = 0.22

    /// Wie schnell ein Auge sich wendet (1/s).
    let eyeSwing = 7.0

    /// Die Augen sitzen oben und an den Flanken. Steil nach unten sehen sie nicht durch den Leib.
    let eyeFloor = -0.30

    // ---------------------------------------------------------------------------------
    //  Brut
    // ---------------------------------------------------------------------------------

    /// So viele Junge wohnen in den Beuteln. Mehr werden es nicht.
    [<Literal>]
    let Young = 6

    let droneSpeed = 140.0
    let droneTurn = 4.0

    /// Ab diesem Abstand zur Mutter schlüpfen die Jungen, und weiter als `leash` jagen sie nicht.
    let hatchRange = 420.0
    let leash = 650.0

    /// Pause zwischen zwei Schlüpfen.
    let hatchPause = 0.45

    /// Schaden je Biss in Schüssen des Rumpfs.
    let biteDamage = 0.25

    /// So dicht an die Hülle muss ein Junges für den Biss.
    let biteReach = 1.6

    /// Nach einem Biss dreht es so lange ab, bevor es wieder anläuft.
    let veerTime = 0.6

    /// Nach so vielen Bissen oder Sekunden kehrt ein Junges heim.
    [<Literal>]
    let Bites = 4

    let huntTime = 10.0

    /// So lange ruht es danach im Beutel.
    let rest = 7.0

    [<Literal>]
    let Nested = 0
    [<Literal>]
    let Hunting = 1
    [<Literal>]
    let Returning = 2

    type Eye =
        { mutable Cooldown: float
          /// Blickrichtung in der Welt.
          mutable Aim: Quat
          /// 1 beim Schuss, klingt ab.
          mutable Flash: float }

    type Drone =
        { mutable Stage: int
          /// Im Beutel die Restzeit der Ruhe, draußen die Zeit seit dem Schlupf.
          mutable Clock: float
          mutable Veer: float
          mutable Bitten: int
          /// Platz der Beute unter den Gegnern der Mutter, -1 = keine.
          mutable Prey: int
          mutable Position: Vec3
          mutable PrevPosition: Vec3
          mutable Velocity: Vec3 }

    type State =
        { mutable Lance: BeamState
          Eyes: Eye[]
          Brood: Drone[]
          /// Pause bis zum nächsten Schlupf.
          mutable Hatch: float
          /// Beute, die die Brut bevorzugt (das erfasste Ziel), -1 = die nächste.
          mutable Favored: int
          /// Ob der Strahl im letzten Schritt brannte. Meldet das Aufglühen nur einmal.
          mutable Lit: bool }

    let create (damage: float) =
        { Lance = Beam.create (lanceProfile damage)
          Eyes = Array.init Eyes (fun i -> { Cooldown = 0.14 * float i; Aim = Quat.identity; Flash = 0.0 })
          Brood =
            Array.init Young (fun i ->
                { Stage = Nested; Clock = 0.3 * float i; Veer = 0.0; Bitten = 0; Prey = -1
                  Position = Vec3.zero; PrevPosition = Vec3.zero; Velocity = Vec3.zero })
          Hatch = 0.0
          Favored = -1
          Lit = false }

    /// Neuer Einsatz mit dem Schaden der aktuellen Ausrüstung.
    let reset (state: State) (damage: float) =
        state.Lance <- Beam.create (lanceProfile damage)
        for i in 0 .. state.Eyes.Length - 1 do
            let eye = state.Eyes.[i]
            eye.Cooldown <- 0.14 * float i
            eye.Aim <- Quat.identity
            eye.Flash <- 0.0
        for i in 0 .. state.Brood.Length - 1 do
            let drone = state.Brood.[i]
            drone.Stage <- Nested
            drone.Clock <- 0.3 * float i
            drone.Veer <- 0.0
            drone.Bitten <- 0
            drone.Prey <- -1
        state.Hatch <- 0.0
        state.Favored <- -1
        state.Lit <- false

    /// Junge, die ausgeruht im Beutel warten.
    let ready (state: State) =
        let mutable n = 0
        for drone in state.Brood do
            if drone.Stage = Nested && drone.Clock <= 0.0 then n <- n + 1
        n
