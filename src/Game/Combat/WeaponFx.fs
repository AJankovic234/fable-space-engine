namespace SpaceEngine

/// Kurzlebige Darstellung am Schiff. Kein Zufallszug aus der Simulation, keine
/// Änderung von Waffenwerten oder Spielständen. Zeiten folgen der Physikuhr.
[<RequireQualifiedAccess>]
module WeaponFx =
    /// Rohre je Schiff. Der Sturmfalke nutzt vier, der Khar-Vulkath sechs.
    [<Literal>]
    let Guns = 6

    type Contact =
        { At: float
          Local: Vec3
          mutable Surface: Vec3 option
          Cause: ShipBreakup.Cause
          Shield: bool
          Hull: bool
          Broken: bool }

    type Wake = { At: float; Tip: Vec3; Velocity: Vec3; Flight: float }

    type State =
        { Last: float[]
          Heat: float[]
          Contacts: ResizeArray<Contact>
          Wakes: ResizeArray<Wake> }

    let create () =
        { Last = Array.create Guns -10.0
          Heat = Array.zeroCreate Guns
          Contacts = ResizeArray()
          Wakes = ResizeArray() }

    let reset state =
        for i in 0 .. Guns - 1 do
            state.Last.[i] <- -10.0
            state.Heat.[i] <- 0.0
        state.Contacts.Clear()
        state.Wakes.Clear()

    let heat state now i =
        state.Heat.[i] * exp (-1.9 * max 0.0 (now - state.Last.[i]))

    let fire state now mask =
        for i in 0 .. Guns - 1 do
            if mask &&& (1 <<< i) <> 0 then
                state.Heat.[i] <- min 1.0 (heat state now i + 0.25)
                state.Last.[i] <- now

    /// Schneller Rücklauf und gedämpfte Rückkehr der beweglichen Laufhülse.
    let travel cause elapsed =
        let stroke, duration =
            match cause with
            | ShipBreakup.Cause.Rail -> 0.045, 0.205
            | ShipBreakup.Cause.Plasma -> 0.041, 0.165
            | ShipBreakup.Cause.Repeater -> 0.019, 0.075
            | ShipBreakup.Cause.Chen -> 0.044, 0.069
            | ShipBreakup.Cause.Scatter -> 0.038, 0.12
            // Gewachsene Werfer haben keine bewegliche Hülse.
            | ShipBreakup.Cause.Particle | ShipBreakup.Cause.Sickle | ShipBreakup.Cause.Barb | ShipBreakup.Cause.Thorn | ShipBreakup.Cause.Spit -> 0.0, 0.11
            | _ -> 0.026, 0.11
        let t = elapsed / duration
        if t <= 0.0 || t >= 1.0 then 0.0
        else stroke * min 1.0 (t / 0.16) * min 1.0 (pown ((1.0 - t) / 0.84) 2)

    let contact state now local cause shield hull broken =
        // Auch acht Streubolzen der DAA passen gemeinsam an einen Rumpf.
        if state.Contacts.Count >= 8 then state.Contacts.RemoveAt 0
        state.Contacts.Add { At = now; Local = local; Surface = None; Cause = cause; Shield = shield; Hull = hull; Broken = broken }

    [<Literal>]
    let WakeTime = 0.15

    let stopRail state now tip velocity flight =
        if state.Wakes.Count >= 8 then state.Wakes.RemoveAt 0
        state.Wakes.Add { At = now; Tip = tip; Velocity = velocity; Flight = flight }

    let expire state now =
        while state.Contacts.Count > 0 && now - state.Contacts.[0].At > 1.25 do
            state.Contacts.RemoveAt 0
        while state.Wakes.Count > 0 && now - state.Wakes.[0].At > WakeTime do
            state.Wakes.RemoveAt 0
