namespace SpaceEngine

open System

/// Die fremde Technik des Zhir-Ikath: Sichelwerfer und Hakenschlag.
/// Reine Regeln ohne Welt, Eingabe oder Darstellung. Zeiten in Spielsekunden.
[<RequireQualifiedAccess>]
module ZhirSystems =

    // ---------------------------------------------------------------------------------
    //  Sichelwerfer
    // ---------------------------------------------------------------------------------

    /// So viele Klingen trägt der Jäger zwischen den Kiefern. Mehr gibt es nicht, jede kommt zurück.
    [<Literal>]
    let Blades = 6

    /// Abstand zweier Würfe. Die Kiefer werfen abwechselnd.
    let throwInterval = 0.11

    /// Schaden eines Schnitts in Schüssen der beiden Rohre, die ein Waffenkit stattdessen trägt.
    let bladeDamage = 1.6

    /// Auf dem Rückweg schneidet die Klinge mit dem gezahnten Rücken.
    let returnGain = 1.5

    /// Wurftempo im Verhältnis zum Laserbolzen.
    let bladeSpeed = 0.85

    /// Nach dieser Flugzeit kehrt eine Klinge von selbst um.
    let reach = 0.75

    /// Ein Rückruf wirkt erst, wenn die Klinge so lange unterwegs ist.
    let shortest = 0.16

    /// Tempo des Heimwegs zusätzlich zur eigenen Fahrt, in m/s.
    let returnSpeed = 390.0

    /// Seitlicher Schwung bei der Umkehr. Er macht aus der Wende eine Schleife.
    let sweep = 70.0

    /// Findet eine Klinge so lange nicht heim, wächst sie im Kiefer nach.
    let returnLife = 4.0

    /// So lange folgt eine Klinge auf dem Heimweg der Witterung des Schiffs, das sie geschnitten hat.
    let scent = 0.45

    /// Halbe Breite des Schnitts und Fangradius der Kiefer in Metern.
    let bladeRadius = 0.8
    let catchRadius = 9.0

    /// Weg einer Klinge. Gewöhnliche Bolzen haben keinen.
    [<Literal>]
    let Outbound = 1uy
    [<Literal>]
    let Homeward = 2uy

    /// Wie hart eine heimkehrende Klinge nachlenkt (1/s). Der Wert wächst, damit keine
    /// Klinge um den Jäger kreist, statt gefangen zu werden.
    let homing elapsed = 5.0 + 11.0 * elapsed

    /// Kiefer des nächsten Wurfs bei `held` Klingen: links beginnt, dann abwechselnd.
    let leftJaw held = (Blades - held) % 2 = 0

    // ---------------------------------------------------------------------------------
    //  Hakenschlag
    // ---------------------------------------------------------------------------------

    /// Der Sprung verteilt seinen Schwung auf diese Zeit.
    let dartTime = 0.09

    /// Zusätzliche Geschwindigkeit des Sprungs in m/s. Die harte Dämpfung fängt ihn wieder ein.
    let dartSpeed = 165.0

    /// So lange laden die Sprungdrüsen nach.
    let dartRest = 1.6

    /// Unterhalb dieses Steuerausschlags zählt der Sprung als geradeaus.
    let private steering = 0.18

    /// Unterhalb dieses Schubs geht ein gerader Sprung nach hinten.
    let private idle = 0.08

    type Dart =
        { /// Ob der Boost im letzten Schritt schon gedrückt war. Nur ein neuer Druck löst aus.
          mutable Held: bool
          /// Restzeit des laufenden Schubs.
          mutable Push: float
          /// Restzeit bis zum nächsten Sprung.
          mutable Rest: float
          /// Richtung des Sprungs in der Welt.
          mutable Course: Vec3
          /// Seitenbefehl der Pfeiltasten im Kurvenflug: rechts, oben. Hat Vorrang vor dem Steuer.
          mutable Aside: Vec3
          /// Frisch gesprungen. Die Physik meldet es einmal an Klang und Bild.
          mutable Fresh: bool }

    let createDart () =
        { Held = false; Push = 0.0; Rest = 0.0; Course = Vec3.zero; Aside = Vec3.zero; Fresh = false }

    let resetDart dart =
        dart.Held <- false
        dart.Push <- 0.0
        dart.Rest <- 0.0
        dart.Course <- Vec3.zero
        dart.Aside <- Vec3.zero
        dart.Fresh <- false

    let ready dart = dart.Rest <= 0.0

    /// Ladung der Sprungdrüsen, 0 bis 1.
    let charge dart = 1.0 - max 0.0 (min 1.0 (dart.Rest / dartRest))

    /// Sprungrichtung im Schiff: erst die Seitentasten, dann das Steuer, sonst voraus oder zurück.
    let course (aside: Vec3) pitch yaw throttle =
        let steer = Vec3(-yaw, pitch, 0.0)
        if Vec3.lengthSq aside > 0.0 then Vec3.normalize aside
        elif Vec3.lengthSq steer > steering * steering then Vec3.normalize steer
        elif throttle < idle then Vec3.unitZ
        else -Vec3.unitZ

    /// Ein Physikschritt. Liefert die zusätzliche Geschwindigkeit dieses Schritts.
    let dart (state: Dart) boost pitch yaw throttle rotation dt =
        state.Rest <- max 0.0 (state.Rest - dt)
        if boost && not state.Held && state.Rest <= 0.0 then
            state.Course <- Quat.rotateVec3 rotation (course state.Aside pitch yaw throttle)
            state.Push <- dartTime
            state.Rest <- dartRest
            state.Fresh <- true
        state.Held <- boost
        if state.Push <= 0.0 then Vec3.zero
        else
            let share = min dt state.Push
            state.Push <- state.Push - share
            state.Course * (dartSpeed * share / dartTime)
