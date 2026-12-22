namespace SpaceEngine

open System

/// Die fremde Technik des Skir-Uzath: ein Stachel an einer lebenden Sehne. Sitzt er, hängt der
/// Jäger am Gegner, saugt ihm den Schild ab und pumpt Gift hinein. Loslassen reißt ihn heraus.
/// Reine Regeln und Zustand ohne Welt, Eingabe oder Darstellung. Zeiten in Spielsekunden.
/// Die Wirkung in der Welt steht in `SkirCombat`.
[<RequireQualifiedAccess>]
module SkirSystems =

    // ---------------------------------------------------------------------------------
    //  Schuss
    // ---------------------------------------------------------------------------------

    /// Tempo des Stachels im Verhältnis zum Laserbolzen und seine Reichweite in Metern.
    let barbSpeed = 0.84
    let reach = 300.0

    /// So weit neben der Hülle greifen die Haken noch.
    let barbRadius = 0.9

    /// Er wittert Beute in diesem Kegel um seine Bahn und lenkt so schnell nach (1/s).
    /// Dieser Wert entscheidet über die Kampfstärke, mehr als jeder Schaden (KAMPFBALANCE.md).
    let scentCone = cos (12.0 * Math.PI / 180.0)
    let scentTurn = 2.7

    /// Schaden des Einstichs in Schüssen des Rumpfs.
    let stabDamage = 0.8

    /// Tempo des Heimwegs zusätzlich zur eigenen Fahrt, danach ruht der Köcher.
    let reelSpeed = 300.0
    let rest = 1.0

    // ---------------------------------------------------------------------------------
    //  Sehne
    // ---------------------------------------------------------------------------------

    /// Weiter dehnt sich die Sehne nicht, dann reißt der Stachel ohne Wirkung ab.
    let snapLength = 330.0

    /// Die Sehne zieht sich von selbst zusammen, mit Boost viel schneller. Die Bremse gibt nach.
    let gather = 26.0
    let haul = 120.0
    let payOut = 70.0

    /// Kürzester Abstand zur Hülle der Beute.
    let shortest = 34.0

    /// Zug je Meter Dehnung (1/s²), Dämpfung (1/s) und größte Beschleunigung in m/s².
    let stiffness = 4.0
    let damping = 2.6
    let pullLimit = 230.0

    /// Anteil des Zugs, der die Beute mitreißt, bei gleicher Größe. Größere Beute rührt sich kaum.
    let tow (own: float) (prey: float) = 0.34 * min 1.0 (Math.Pow(own / max 0.1 prey, 2.0))

    /// Solange der Stachel sitzt, dämpft der Antrieb die Drift nur noch so stark. Das gibt den Schwung.
    let looseDrift = 1.15

    /// Verdeckt ein Fels oder eine Station die Sehne so lange, ist sie durchgescheuert.
    let chafe = 0.22

    // ---------------------------------------------------------------------------------
    //  Zehren und Gift
    // ---------------------------------------------------------------------------------

    /// Takt der Wirkung und Schaden je Sekunde in Schüssen des Rumpfs.
    let interval = 0.2
    let drainShield = 1.8
    let drainHull = 1.0

    /// So viel des abgesaugten Schilds kommt dem eigenen zugute.
    let feed = 0.5

    /// Je kürzer die Sehne, desto kräftiger saugt sie: 1 ab 120 m, 1,8 unter 30 m.
    let closeness length = 1.0 + 0.8 * max 0.0 (min 1.0 ((120.0 - length) / 90.0))

    /// Nach dieser Zeit ist die Giftblase leer, der Stachel also voll wirksam.
    let venomTime = 3.0

    /// Länger hält kein Stachel, dann reißt er von selbst heraus.
    let holdTime = 5.5

    /// Schaden beim Herausreißen in Schüssen des Rumpfs, ohne und mit vollem Gift.
    let ripFloor = 0.6
    let ripFull = 4.5
    let rip venom = ripFloor + (ripFull - ripFloor) * venom

    // ---------------------------------------------------------------------------------
    //  Zustand
    // ---------------------------------------------------------------------------------

    [<Literal>]
    let Ready = 0
    [<Literal>]
    let Flying = 1
    [<Literal>]
    let Hooked = 2
    [<Literal>]
    let Reeling = 3

    /// Woran der Stachel hängt: Schiff, Fels oder Kreuzer.
    [<Literal>]
    let Ship = 0
    [<Literal>]
    let Rock = 1
    [<Literal>]
    let Hulk = 2

    type State =
        { mutable Stage: int
          /// Zeit im laufenden Abschnitt.
          mutable Clock: float
          mutable Tick: float
          mutable Position: Vec3
          mutable PrevPosition: Vec3
          mutable Velocity: Vec3
          /// Flugrichtung oder Stichrichtung für die Darstellung.
          mutable Course: Vec3
          mutable Catch: int
          /// Platz der Beute: Gegner, Fels oder Teil des Kreuzers.
          mutable Prey: int
          /// Sitz des Stachels: im System der Beute, bei Felsen ab der Mitte, am Kreuzer in der Welt.
          mutable Anchor: Vec3
          /// Letzte Mitte des Felsens. Das Feld ordnet sich um, daran findet er sich wieder.
          mutable Rock: Vec3
          /// Länge der Sehne ohne Dehnung.
          mutable Length: float
          /// Zug der letzten Rechnung, 0 bis 1.
          mutable Strain: float
          mutable Venom: float
          mutable Hidden: float
          /// Saugfluss zum Jäger, 1 beim Takt, klingt ab. `Rich` heißt: Es ist Schild, nicht Hülle.
          mutable Flow: float
          mutable Rich: bool }

    let create () =
        { Stage = Ready; Clock = 0.0; Tick = 0.0
          Position = Vec3.zero; PrevPosition = Vec3.zero; Velocity = Vec3.zero; Course = -Vec3.unitZ
          Catch = Ship; Prey = -1; Anchor = Vec3.zero; Rock = Vec3.zero
          Length = 0.0; Strain = 0.0; Venom = 0.0; Hidden = 0.0; Flow = 0.0; Rich = false }

    let reset state =
        state.Stage <- Ready
        state.Clock <- 0.0
        state.Tick <- 0.0
        state.Prey <- -1
        state.Length <- 0.0
        state.Strain <- 0.0
        state.Venom <- 0.0
        state.Hidden <- 0.0
        state.Flow <- 0.0

    let hooked state = state.Stage = Hooked

    /// Ob der Stachel an einem Schiff sitzt, also zehrt und Gift aufbaut.
    let feeding state = state.Stage = Hooked && state.Catch = Ship

    /// Driftdämpfung des Rumpfs, solange der Stachel sitzt. Mit vollem Schub nähme es der Antrieb mit
    /// dem Abfangen vor der Beute auf.
    let loosen state drift = if state.Stage = Hooked then min looseDrift drift else drift

    /// Neue Sehnenlänge: von selbst kürzer, mit Boost schnell kürzer, mit Bremse länger.
    let adjust boost brake (floor: float) length dt =
        let rate = if brake then payOut elif boost then -haul else -gather
        let next = length + rate * dt
        if rate > 0.0 then min (snapLength - 40.0) (max length next)
        else min length (max floor next)

    /// Vor der Beute versteift sich die Sehne und fängt den Jäger ab, statt ihn hineinzuziehen:
    /// größtes Annäherungstempo in dieser Entfernung und größte Verzögerung in m/s².
    let approach distance floor = 2.0 * max 0.0 (distance - floor)
    let arrest = 340.0

    /// Beschleunigung, mit der die gedehnte Sehne zieht. `opening` ist das Tempo, mit dem sich beide trennen.
    let pull length distance opening =
        if distance <= length then 0.0
        else min pullLimit (stiffness * (distance - length) + damping * max 0.0 opening)
