namespace SpaceEngine

/// Lokale, selbstheilende Störungen. Die Werte der eingebauten Ausrüstung
/// bleiben unverändert, auch bei einer Reparatur oder einem Schiffstausch.
module FlightSystems =
    type Part = Engine = 0 | Jets = 1 | Port = 2 | Starboard = 3 | Generator = 4 | Sensors = 5 | Reactor = 6

    /// Richtung zum Schützen beim ersten Ausfall, unabhängig von der Zielwahl.
    type Breach = { Part: Part; Local: Vec3; Bearing: Vec3; Time: float }

    type State =
        { Faults: float[]
          mutable Breach: Breach option
          /// Nur beim Spieler, für die Dauer der aktuellen Zielerfassung.
          mutable Focus: (int * Part) option
          Fields: float[]
          mutable Directed: bool
          mutable Power: CombatCore.Priority
          mutable Heat: float
          mutable Hot: bool
          /// Anteil der üblichen Ausfalldauer. Rumpfmodule und Verbundpanzer senken ihn,
          /// `reset` lässt ihn wie jede eingebaute Ausrüstung stehen.
          mutable Downtime: float
          mutable Enabled: bool }

    let create () =
        { Faults = Array.zeroCreate 7; Breach = None; Focus = None; Fields = WraithShield.create ()
          Directed = false; Power = CombatCore.Priority.Balanced; Heat = 0.0; Hot = false; Downtime = 1.0; Enabled = false }

    let reset s =
        s.Breach <- None
        s.Focus <- None
        Array.fill s.Faults 0 s.Faults.Length 0.0
        s.Directed <- false
        s.Power <- CombatCore.Priority.Balanced
        s.Heat <- 0.0
        s.Hot <- false
        s.Enabled <- false

    let down s (part: Part) = s.Faults.[int part] > 0.0

    let selectedPower current input =
        if Input.wasPressed input GameAction.PowerDrive then CombatCore.Priority.Drive
        elif Input.wasPressed input GameAction.PowerWeapons then CombatCore.Priority.Weapons
        elif Input.wasPressed input GameAction.PowerShields then CombatCore.Priority.Shields
        elif Input.wasPressed input GameAction.PowerBalanced then CombatCore.Priority.Balanced
        else current

    let powerKeys s input = s.Power <- selectedPower s.Power input

    let location (local: Vec3) =
        let x,y,z = abs local.X, abs local.Y, abs local.Z
        if y > max x z then
            if local.Y > 0.0 then Part.Generator else Part.Reactor
        elif x > z * 0.75 then
            // Ein Punkt genau auf der Querachse bleibt auch nach Hin- und
            // Rückdrehung in der Kanonenzone.
            if local.Z > 1e-8 then Part.Jets
            elif local.X < 0.0 then Part.Port else Part.Starboard
        elif local.Z > 0.0 then Part.Engine
        else Part.Sensors

    // Bei einem Doppeltreffer bleibt eine Kanone für Gegenwehr verfügbar.
    let protectedCannon s part =
        (part = Part.Port && down s Part.Starboard) || (part = Part.Starboard && down s Part.Port)

    let damage s local amount =
        if s.Enabled && amount > 0.0 && Vec3.lengthSq local > 1e-8 then
            let part = location local
            let i = int part
            if not (protectedCannon s part) then
                let fresh = not (down s part)
                s.Faults.[i] <- max s.Faults.[i] (s.Downtime * min 9.0 (3.0 + amount * 0.18))
                if fresh then Some part else None
            else None
        else None

    let names = [| "ANTRIEB"; "DÜSEN"; "KANONE L"; "KANONE R"; "GENERATOR"; "SENSOREN"; "REAKTOR" |]
    let status s =
        let mutable i = -1
        for n in 0 .. s.Faults.Length - 1 do
            if s.Faults.[n] > 0.0 && (i < 0 || s.Faults.[n] > s.Faults.[i]) then i <- n
        if i < 0 then "" else sprintf "%s %.0f s" names.[i] (ceil s.Faults.[i])

    let rate s system =
        let factor = CombatCore.rate s.Power system
        if down s Part.Reactor then factor * 0.75 else factor

    let thrust s =
        let output = 0.55 + 0.45 * rate s CombatCore.Priority.Drive
        if down s Part.Engine then output * 0.62 else output

    let turn s = if down s Part.Jets then 0.58 else 1.0
    let range s = if down s Part.Sensors then 0.50 else 1.0
    let regen s = if down s Part.Generator then 0.20 else rate s CombatCore.Priority.Shields

    let tick s dt =
        for i in 0 .. s.Faults.Length - 1 do
            if s.Faults.[i] > 0.0 then s.Faults.[i] <- max 0.0 (s.Faults.[i] - dt)
        s.Heat <- max 0.0 (s.Heat - dt * (if s.Hot then 0.40 else 0.22))
        if s.Heat <= 0.30 then s.Hot <- false

    let fired s interval =
        // Wärmeeintrag pro Sekunde, dadurch bleiben Schnellfeuerwaffen brauchbar.
        s.Heat <- min 1.0 (s.Heat + interval * 0.45)
        if s.Heat >= 1.0 then s.Hot <- true

    let redirect s shield capacity index =
        CombatCore.syncFields s.Fields s.Directed shield capacity
        s.Directed <- index >= 0
        CombatCore.redirect s.Fields index
