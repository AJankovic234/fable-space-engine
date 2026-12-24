namespace SpaceEngine

open System

/// Die fremde Technik der Vrak-Ghulath, der Raubwanze. Sie sammelt Menschen, damit die Parasiten
/// aus ihnen neue Schen machen: Speichel weicht Schild und Hülle auf, der Rüssel zieht die
/// Rettungskapsel mit dem lebenden Piloten heraus, Harz klebt sie auf den Rücken. Das Schiff bleibt
/// leer zurück. Reine Regeln und Zustand ohne Welt, Eingabe oder Darstellung. Zeiten in
/// Spielsekunden. Die Wirkung in der Welt steht in `VrakCombat`.
[<RequireQualifiedAccess>]
module VrakSystems =

    // ---------------------------------------------------------------------------------
    //  Speichel
    // ---------------------------------------------------------------------------------

    /// Tempo im Verhältnis zum Laserbolzen und Reichweite in Metern.
    let spitSpeed = 0.80
    let reach = 340.0

    /// So weit neben der Hülle bleibt ein Klumpen noch haften.
    let spitRadius = 1.2

    /// Abstand zweier Klumpen.
    let spitInterval = 0.17

    /// Säure eines Klumpens in Schüssen des Rumpfs. Sie frisst nach dem Aufprall weiter.
    let acid = 0.9

    /// Mehr Säure als von so vielen Klumpen hält keine Hülle.
    let soaked = 9.0

    /// Anteil der Säure, der je Sekunde wirkt, und Abstand zweier Wirkungstakte.
    let burn = 0.55
    let burnTick = 0.4

    /// Die Säure frisst die Hülle nur bis hierher: Sie will den Piloten lebend.
    let husked = 0.04

    /// So viele Klumpen weichen die Hülle ganz auf, so schnell trocknet sie danach wieder.
    let softening = 8.0
    let drying = 0.10
    let dryDelay = 1.6

    // ---------------------------------------------------------------------------------
    //  Rüssel
    // ---------------------------------------------------------------------------------

    /// Reichweite des Sprungs, Tempo gegenüber der Beute und längste Dauer.
    let leapRange = 150.0
    let leapSpeed = 235.0
    let leapTime = 1.3

    /// Beute in diesem Kegel vor der Nase nimmt der Sprung an.
    let leapCone = cos (32.0 * Math.PI / 180.0)

    /// Mürbe ist Beute ohne Schild, deren Hülle unter diesen Anteil gefallen ist: trocken und
    /// ganz aufgeweicht. Dünne Hüllen durchstößt der Rüssel sofort (`thin` in Schüssen).
    let ripeDry = 0.25
    let ripeSoaked = 0.55
    let thin = 3.0

    /// Der Stich in harte Beute, in Schüssen. Ein Viertel geht durch den Schild.
    let stab = 4.0
    let stabSoak = 0.35

    /// So lange braucht der Rüssel, bis die Kapsel frei ist. In großen Schiffen sitzt sie tiefer.
    let pullTime radius = min 2.4 (1.0 + 0.07 * max 0.0 (radius - 2.0))

    /// Pause nach einem Fang und nach einem Stich ins Leere oder in harte Beute.
    let caught = 2.5
    let missed = 5.0

    /// Wer am Rüssel hängt, dreht und schiebt nur noch so gut und schießt nicht.
    let numbTurn = 0.45
    let numbThrust = 0.6

    /// Rollen schüttelt sie ab: so viele Radiant, gleich in welche Richtung. Ein Jäger schafft das
    /// gerade noch, wenn er sofort reagiert, ein Frachter nicht.
    let shakeRoll = 1.5

    // ---------------------------------------------------------------------------------
    //  Kapseln und leere Schiffe
    // ---------------------------------------------------------------------------------

    /// Während der Rüssel zieht, zapft er Tanks und Leitungen an. Das flickt diesen Anteil der
    /// eigenen Hülle, bei großen Schiffen mehr.
    let plunder radius = if radius >= 11.0 then 0.60 elif radius >= 7.0 then 0.35 else 0.25
    let largestPlunder = 0.60

    /// So schnell flickt sie sich: Anteil der eigenen Hülle je Sekunde.
    let mending = 0.09

    /// So viele Kapseln passen auf den Rücken.
    [<Literal>]
    let Seats = 3

    /// Das Harz um eine Kapsel fängt so viel Hüllenschaden ab, je nach Rumpf der Beute. Danach
    /// bricht es, und die Kapsel treibt frei davon.
    let toughness hull = min 110.0 (38.0 + 0.32 * hull)

    /// So lange braucht eine Kapsel auf den Rücken, und so lange in den Bauch, wenn der voll ist.
    let fetchTime = 0.9
    let stowTime = 0.7

    /// Bis hierher reicht der Faden, der ein leeres Schiff holt. Schwerere bewegt er nicht.
    let threadReach = 260.0
    let heaviest = 11.0

    /// So lange braucht ein leeres Schiff am Faden bis über ihren Rücken.
    let whipTime distance = 0.2 + distance / 600.0

    /// Ein geschleudertes Schiff: Tempo, Reichweite, halbe Breite, Lenkung (1/s) in diesem Kegel,
    /// Wucht in Schüssen.
    let flingSpeed = 300.0
    let flingRange = 420.0
    let flingWidth = 1.8
    let flingTurn = 2.2
    let flingCone = cos (16.0 * Math.PI / 180.0)
    let flingDamage = 5.0
    let flingPause = 0.6

    /// Leere Schiffe und freie Kapseln treiben so lange weiter.
    let driftTime = 90.0

    /// Eine freie Kapsel bremst mit ihren Düsen, Anteil des Tempos je Sekunde, bis sie nur noch treibt.
    /// Mit dem Tempo der Raubwanze holte sie sonst niemand mehr ein.
    let podBrake = 0.8
    let driftSpeed = 7.0

    /// Wer einer freien Kapsel so nah kommt, nimmt sie auf. Vorher treibt sie kurz für sich.
    let rescueRange = 35.0
    let rescueDelay = 1.5

    // ---------------------------------------------------------------------------------
    //  Zustand der Beute
    // ---------------------------------------------------------------------------------

    /// So viele Klumpen bleiben sichtbar an einer Hülle kleben.
    [<Literal>]
    let Blobs = 8

    /// Was die Raubwanze an einem Schiff hinterlassen hat. Jedes Schiff hat diesen Zustand.
    type Juice =
        { /// Säure, die noch wirkt, und der Schaden eines Klumpens.
          mutable Acid: float
          mutable Clock: float
          /// Wie aufgeweicht die Hülle ist, 0 bis 1, und die Zeit seit dem letzten Klumpen.
          mutable Soft: float
          mutable Since: float
          /// > 0, solange eine Raubwanze anspringt oder festsitzt, und davon nur im Festsitzen.
          mutable Stalked: float
          mutable Numb: float
          /// Schon gerollte Radiant.
          mutable Shaken: float
          /// Die Kapsel ist heraus: Das Schiff treibt leer weiter, statt zu explodieren.
          mutable Hollow: bool
          /// Sitzt ein Mensch darin? Aus Drohnen ist nichts zu holen.
          mutable Crewed: bool
          /// Modell des leeren Schiffs: Rolle des Gegners, ab `NoxSkin` ein Nox-Schiff, ab
          /// `YardSkin` ein Rumpf aus der Werft, sonst -1.
          mutable Skin: int
          /// Sitz der Klumpen im System der Beute und ihre Größe.
          Spots: Vec3[]
          Sizes: float[]
          mutable Next: int }

    [<Literal>]
    let NoxSkin = 32
    [<Literal>]
    let YardSkin = 64

    /// Rumpf der Werft, -1 für den Wraith, und sein Modell.
    let yardSkin hull = YardSkin + 1 + hull
    let yardHull skin = skin - YardSkin - 1

    let createJuice () =
        { Acid = 0.0; Clock = 0.0; Soft = 0.0; Since = 0.0; Stalked = 0.0; Numb = 0.0; Shaken = 0.0
          Hollow = false; Crewed = true; Skin = -1
          Spots = Array.create Blobs Vec3.zero; Sizes = Array.zeroCreate Blobs; Next = 0 }

    /// Wäscht ein Schiff ab. Besatzung und Modell bleiben.
    let clearJuice juice =
        juice.Acid <- 0.0
        juice.Clock <- 0.0
        juice.Soft <- 0.0
        juice.Since <- 0.0
        juice.Stalked <- 0.0
        juice.Numb <- 0.0
        juice.Shaken <- 0.0
        juice.Hollow <- false
        juice.Next <- 0
        for i in 0 .. Blobs - 1 do juice.Sizes.[i] <- 0.0

    let numb juice = juice.Numb > 0.0

    /// Faktoren auf Drehrate und Schub. Das Rollen bleibt frei.
    let turn juice = if numb juice then numbTurn else 1.0
    let thrust juice = if numb juice then numbThrust else 1.0

    /// Ein Klumpen klebt. `damage` ist ein Schuss des Rumpfs.
    let soak juice seat damage =
        juice.Acid <- min (soaked * damage * acid) (juice.Acid + damage * acid)
        juice.Soft <- min 1.0 (juice.Soft + 1.0 / softening)
        juice.Since <- 0.0
        juice.Spots.[juice.Next] <- seat
        juice.Sizes.[juice.Next] <- 1.0
        juice.Next <- (juice.Next + 1) % Blobs

    /// Ein Physikschritt der Beute. Liefert den Säureschaden, der jetzt fällig ist, sonst 0.
    let tick juice dt =
        juice.Stalked <- max 0.0 (juice.Stalked - dt)
        juice.Numb <- max 0.0 (juice.Numb - dt)
        if juice.Stalked <= 0.0 then juice.Shaken <- 0.0
        juice.Since <- juice.Since + dt
        if juice.Since > dryDelay then
            juice.Soft <- max 0.0 (juice.Soft - drying * dt)
            for i in 0 .. Blobs - 1 do juice.Sizes.[i] <- max 0.0 (juice.Sizes.[i] - 0.4 * dt)
        if juice.Acid <= 0.0 then
            juice.Clock <- 0.0
            0.0
        else
            juice.Clock <- juice.Clock + dt
            if juice.Clock < burnTick then 0.0
            else
                juice.Clock <- juice.Clock - burnTick
                let bite = min juice.Acid (juice.Acid * burn * burnTick + 0.6)
                juice.Acid <- juice.Acid - bite
                bite

    /// Unter diesem Anteil der Hülle ist die Beute mürbe.
    let ripeShare soft = ripeDry + (ripeSoaked - ripeDry) * soft

    /// Ob der Rüssel durchkommt. `shot` ist ein Schuss der Raubwanze.
    let ripe juice hull maxHull shield shot =
        shield <= 0.0 && (hull <= maxHull * ripeShare juice.Soft || hull <= thin * shot)

    /// Ob schon der Stich töten würde. Ein Pilot ist lebend mehr wert, dann zieht der Rüssel.
    let fatal juice hull shield shot =
        juice.Crewed && hull + min shield (0.75 * stab * shot) <= stab * shot

    /// Wie mürbe die Beute ist, 0 bis 1. Zuerst muss der Schild fallen, dann die Hülle.
    let ripeness juice hull maxHull shield maxShield shot =
        if ripe juice hull maxHull shield shot then 1.0
        elif shield > 0.0 then 0.35 * (1.0 - min 1.0 (shield / max 1.0 maxShield))
        else
            let goal = max (maxHull * ripeShare juice.Soft) (thin * shot)
            0.35 + 0.64 * max 0.0 (1.0 - (hull - goal) / max 1.0 (maxHull - goal))

    // ---------------------------------------------------------------------------------
    //  Zustand der Raubwanze
    // ---------------------------------------------------------------------------------

    /// Abschnitte des Rüssels: bereit, im Sprung, zieht die Kapsel.
    [<Literal>]
    let Ready = 0
    [<Literal>]
    let Leaping = 1
    [<Literal>]
    let Pulling = 2

    /// Abschnitte einer Kapsel und eines leeren Schiffs. `Fetched` heißt: unterwegs zum Rücken oder
    /// am Faden, `Stowed`: rutscht in den Bauch.
    [<Literal>]
    let Gone = 0
    [<Literal>]
    let Adrift = 1
    [<Literal>]
    let Fetched = 2
    [<Literal>]
    let Worn = 3
    [<Literal>]
    let Flung = 4
    [<Literal>]
    let Stowed = 5

    /// Eine Rettungskapsel mit einem Menschen darin.
    type Pod =
        { mutable Stage: int
          mutable Clock: float
          /// Platz auf dem Rücken, -1 für alle anderen.
          mutable Seat: int
          /// Was das Harz noch abfängt.
          mutable Strength: float
          mutable Full: float
          mutable Position: Vec3
          mutable PrevPosition: Vec3
          mutable Rotation: Quat
          mutable Velocity: Vec3
          mutable Spin: Vec3 }

    /// Ein Schiff ohne Piloten.
    type Husk =
        { mutable Stage: int
          mutable Clock: float
          mutable Skin: int
          /// Länge in Metern und ob es für den Faden zu schwer ist.
          mutable Span: float
          mutable Heavy: bool
          /// Das aufgebrochene Cockpit im System des Schiffs.
          mutable Wound: Vec3
          mutable Position: Vec3
          mutable PrevPosition: Vec3
          mutable Rotation: Quat
          mutable Velocity: Vec3
          mutable Spin: Vec3
          mutable Flown: float
          /// Am Faden: Ausgangspunkt gegenüber der Raubwanze und Dauer.
          mutable Hooked: Vec3
          mutable Whip: float }

    /// So viele Kapseln und so viele leere Schiffe gibt es zugleich.
    [<Literal>]
    let Pods = 8
    [<Literal>]
    let Husks = 9

    type State =
        { mutable Stage: int
          mutable Clock: float
          mutable Rest: float
          /// Ganze Länge der laufenden Pause und ihr Tempo (1 ohne Leitwerk, Nachlader und Kühlung).
          mutable Wait: float
          mutable Recovery: float
          /// Kurz nach dem Loslassen stößt sie noch mit niemandem zusammen.
          mutable Grace: float
          /// Platz der Beute und Ort der Raubwanze gegenüber ihr beim Aufsetzen.
          mutable Prey: int
          mutable Offset: Vec3
          mutable Span: float
          /// Anteil der eigenen Hülle, den sie noch flicken kann.
          mutable Stores: float
          /// So viele Menschen hat sie geholt.
          mutable Taken: int
          Pod: Pod[]
          Husk: Husk[]
          mutable Pause: float
          /// Kapseln, deren Harz in diesem Schritt gebrochen ist (Bits der Plätze).
          mutable Broken: int
          /// Befehle dieses Schritts.
          mutable Pounce: bool
          mutable Fling: bool
          /// Erfasstes Ziel, auf das Sprung und Wurf zuerst gehen, oder -1.
          mutable Favored: int }

    let private createPod () : Pod =
        { Stage = Gone; Clock = 0.0; Seat = -1; Strength = 0.0; Full = 1.0
          Position = Vec3.zero; PrevPosition = Vec3.zero; Rotation = Quat.identity
          Velocity = Vec3.zero; Spin = Vec3.zero }

    let private createHusk () : Husk =
        { Stage = Gone; Clock = 0.0; Skin = -1; Span = 6.0; Heavy = false; Wound = Vec3.zero
          Position = Vec3.zero; PrevPosition = Vec3.zero; Rotation = Quat.identity
          Velocity = Vec3.zero; Spin = Vec3.zero; Flown = 0.0; Hooked = Vec3.zero; Whip = 1.0 }

    let create () =
        { Stage = Ready; Clock = 0.0; Rest = 0.0; Wait = 1.0; Recovery = 1.0; Grace = 0.0; Prey = -1; Offset = Vec3.zero; Span = 1.0
          Stores = 0.0; Taken = 0
          Pod = Array.init Pods (fun _ -> createPod ()); Husk = Array.init Husks (fun _ -> createHusk ())
          Pause = 0.0; Broken = 0; Pounce = false; Fling = false; Favored = -1 }

    /// Lässt die Beute los. `rest` ist die Pause bis zum nächsten Sprung.
    let release state rest =
        if state.Stage <> Ready then state.Grace <- 0.7
        state.Stage <- Ready
        state.Clock <- 0.0
        state.Prey <- -1
        state.Rest <- rest * state.Recovery
        state.Wait <- max 0.01 state.Rest

    /// Zieht den Rüssel ein und lässt alles verschwinden, was draußen treibt. Was auf dem Rücken
    /// klebt, bleibt.
    let settle state =
        release state 0.0
        state.Pounce <- false
        state.Fling <- false
        state.Pause <- 0.0
        state.Broken <- 0
        for pod in state.Pod do
            if pod.Stage = Fetched then pod.Stage <- Worn
            elif pod.Stage <> Worn then pod.Stage <- Gone
        for husk in state.Husk do husk.Stage <- Gone

    /// Neuer Anflug, etwa nach einem Sprungtor. Die Kapseln auf dem Rücken fliegen mit.
    let reset state =
        settle state
        state.Stores <- 0.0
        state.Favored <- -1

    /// Raketenleitwerk, Nachlader und Kühlung verkürzen hier die Pause des Rüssels.
    let provision state pod loader =
        state.Recovery <- (if pod then 0.80 else 1.0) * (if loader then 0.85 else 1.0)

    let busy state = state.Stage <> Ready

    /// Wie weit der Rüssel wieder bereit ist, 0 bis 1.
    let readiness state = 1.0 - min 1.0 (state.Rest / state.Wait)

    /// Die Kapsel auf einem Platz des Rückens, auch wenn sie erst dorthin unterwegs ist.
    let seated state seat = state.Pod |> Array.tryFind (fun pod -> pod.Seat = seat && (pod.Stage = Worn || pod.Stage = Fetched))

    let worn state = state.Pod |> Array.sumBy (fun pod -> if pod.Stage = Worn then 1 else 0)

    /// Das Harz um die Kapseln fängt Hüllenschaden ab, das der zuletzt aufgeklebten zuerst. Liefert
    /// den Rest.
    let absorb state damage =
        let mutable left = damage
        for seat in Seats - 1 .. -1 .. 0 do
            if left > 0.0 then
                match seated state seat with
                | Some pod when pod.Stage = Worn ->
                    let taken = min left pod.Strength
                    pod.Strength <- pod.Strength - taken
                    left <- left - taken
                    if pod.Strength <= 1e-6 then state.Broken <- state.Broken ||| (1 <<< seat)
                | _ -> ()
        left

    /// Eine Kapsel verlässt ihren Platz: in den Bauch oder ins Freie.
    let unseat (pod: Pod) stage =
        pod.Stage <- stage
        pod.Clock <- 0.0
        pod.Seat <- -1

    /// Nimmt eine Kapsel auf. Ist der Rücken voll, rutscht die mit dem dünnsten Harz in den Bauch und
    /// macht Platz. Hält das neue Harz selbst am wenigsten aus, kommt die neue gleich dorthin.
    let capture state hull position rotation velocity spin =
        let full = toughness hull
        let free = seq { 0 .. Seats - 1 } |> Seq.tryFind (fun seat -> (seated state seat).IsNone)
        let seat =
            match free with
            | Some seat -> seat
            | None ->
                let weakest = seq { 0 .. Seats - 1 } |> Seq.choose (seated state) |> Seq.minBy (fun pod -> pod.Strength)
                if weakest.Strength >= full then -1
                else
                    let seat = weakest.Seat
                    unseat weakest Stowed
                    seat
        let pod =
            match state.Pod |> Array.tryFind (fun pod -> pod.Stage = Gone) with
            | Some pod -> pod
            // Alle belegt: die am längsten treibende weicht.
            | None -> state.Pod |> Array.maxBy (fun pod -> if pod.Seat < 0 then pod.Clock else -1.0)
        pod.Stage <- if seat >= 0 then Fetched else Stowed
        pod.Clock <- 0.0
        pod.Seat <- seat
        pod.Full <- full
        pod.Strength <- full
        pod.Position <- position
        pod.PrevPosition <- position
        pod.Rotation <- rotation
        pod.Velocity <- velocity
        pod.Spin <- spin
        state.Taken <- state.Taken + 1
        pod

    /// Lässt das leere Schiff zurück.
    let abandon state skin span radius wound position rotation velocity spin =
        let husk =
            match state.Husk |> Array.tryFind (fun husk -> husk.Stage = Gone) with
            | Some husk -> husk
            | None -> state.Husk |> Array.maxBy (fun husk -> if husk.Stage = Adrift then husk.Clock else -1.0)
        husk.Stage <- Adrift
        husk.Clock <- 0.0
        husk.Flown <- 0.0
        husk.Skin <- skin
        husk.Span <- span
        husk.Heavy <- radius >= heaviest
        husk.Wound <- wound
        husk.Position <- position
        husk.PrevPosition <- position
        husk.Rotation <- rotation
        husk.Velocity <- velocity
        husk.Spin <- spin
        husk

    /// Das nächste leere Schiff, das der Faden von `position` aus erreicht.
    let throwable state (position: Vec3) : Husk option =
        let mutable best = None
        let mutable reach = threadReach
        for husk in state.Husk do
            if husk.Stage = Adrift && not husk.Heavy then
                let distance = Vec3.distance husk.Position position
                if distance < reach then
                    reach <- distance
                    best <- Some husk
        best

    /// Flickt sich einen Schritt lang. Liefert den geheilten Anteil der eigenen Hülle.
    let mend state dt =
        let part = min state.Stores (mending * dt)
        state.Stores <- state.Stores - part
        part

    // ---------------------------------------------------------------------------------
    //  Aufheben über Werft, Sprungtor und Spielstand
    // ---------------------------------------------------------------------------------

    type Captive = { Seat: int; Strength: float; Full: float }

    /// Wer auf dem Rücken klebt. Eine Kapsel auf dem Weg dorthin zählt schon mit.
    let captives state : Captive[] =
        state.Pod
        |> Array.filter (fun pod -> (pod.Stage = Worn || pod.Stage = Fetched) && pod.Strength > 0.0)
        |> Array.map (fun pod -> { Seat = pod.Seat; Strength = pod.Strength; Full = pod.Full })

    let restore state (saved: Captive[]) =
        for pod in state.Pod do pod.Stage <- Gone
        // Ein Spielstand kann entstanden sein, während der Rüssel saß: Die Schiffe stecken ineinander.
        state.Grace <- 1.0
        saved |> Array.truncate Seats |> Array.iteri (fun i captive ->
            let pod = state.Pod.[i]
            pod.Stage <- Worn
            // Lange genug, dass alles über sie gewachsen ist.
            pod.Clock <- 60.0
            pod.Seat <- captive.Seat
            pod.Strength <- captive.Strength
            pod.Full <- captive.Full)
