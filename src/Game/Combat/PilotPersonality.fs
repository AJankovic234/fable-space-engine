namespace SpaceEngine

/// Kurze Entscheidungen im freien Anflug. Rang, Flugstil und Schiffswerte
/// bleiben unabhängig von der persönlichen Risikobereitschaft.
module PilotPersonality =
    type Kind = Standard = 0 | Aggressive = 1 | Cautious = 2 | Loyal = 3 | Opportunistic = 4

    /// Silex bleibt dieselbe Pilotin, auch wenn sie in einem anderen Schiff zurückkehrt.
    module Claire =
        let callsign = "Silex (Claire)"
        let intent shieldFraction hullFraction exposed =
            if exposed || shieldFraction <= 0.35 || hullFraction < 0.7 then Kind.Loyal
            else Kind.Aggressive

    type State =
        { mutable Kind: Kind
          mutable Move: Kind
          mutable Target: Ship option
          mutable Mate: int
          mutable Observed: float
          mutable Until: float
          mutable Ready: float
          mutable Axis: Vec3 }

    let create () =
        { Kind = Kind.Standard; Move = Kind.Standard; Target = None; Mate = -1
          Observed = 0.0; Until = 0.0; Ready = 0.0; Axis = Vec3.zero }

    let cancel s =
        s.Move <- Kind.Standard
        s.Target <- None
        s.Mate <- -1
        s.Observed <- 0.0

    let set s kind =
        cancel s
        s.Kind <- kind
        s.Ready <- 0.0
        s.Until <- 0.0

    /// Gleiche Zuordnung bei einem erneuten Laden, ohne den Weltzufall zu verbrauchen.
    let campaign s role sector slot =
        let kind =
            if role = EnemyRole.Scout || role = EnemyRole.Blocker then
                enum<Kind> (1 + (sector + slot) % 4)
            else Kind.Standard
        set s kind

    let name = function
        | Kind.Aggressive -> "Aggressiv"
        | Kind.Cautious -> "Vorsichtig"
        | Kind.Loyal -> "Loyal"
        | Kind.Opportunistic -> "Opportunistisch"
        | _ -> "Standard"

    let description = function
        | Kind.Aggressive -> "Mit intaktem Schild sucht er den direkten Angriff."
        | Kind.Cautious -> "Bei einem Frontalangriff oder schwachem Schild dreht er seitlich ab."
        | Kind.Loyal -> "Im Team schirmt er einen bedrängten Kameraden ab."
        | Kind.Opportunistic -> "Fallen dein Schild, dein Antrieb oder deine Düsen aus, stößt er in deine Flanke."
        | _ -> ""

    let label = function
        | Kind.Aggressive -> "GREIFT DIREKT AN"
        | Kind.Cautious -> "DREHT SEITLICH AB"
        | Kind.Loyal -> "SCHIRMT PARTNER AB"
        | Kind.Opportunistic -> "NUTZT LÜCKE"
        | _ -> ""

    let private visible (world: World) (ship: Ship) (other: Ship) =
        let reach = 450.0 * FlightSystems.range ship.Systems
        other.Alive && Vec3.distanceSq ship.Position other.Position <= reach * reach &&
        BeamCombat.clear world ship.Position other.Position

    let private threatened (world: World) (ship: Ship) =
        let mutable mate = -1
        let mutable best = 450.0 * 450.0
        for i = 0 to world.Enemies.Length - 1 do
            let other = world.Enemies.[i]
            if other.Alive && not (obj.ReferenceEquals(ship, other)) &&
               (other.Hull < other.MaxHull * 0.7 || (other.MaxShield > 0.0 && other.Shield <= 0.0)) then
                let gap = Vec3.distanceSq ship.Position other.Position
                if gap < best && visible world ship other then
                    best <- gap
                    mate <- i
        mate

    let private opening (target: Ship) =
        (target.MaxShield > 0.0 && target.Shield <= 0.0) ||
        FlightSystems.down target.Systems FlightSystems.Part.Engine ||
        FlightSystems.down target.Systems FlightSystems.Part.Jets

    let private sideAxis (ship: Ship) line side =
        let right = Quat.right ship.Rotation
        let lateral = right - line * Vec3.dot right line
        (if Vec3.lengthSq lateral < 0.01 then Quat.up ship.Rotation else Vec3.normalize lateral) * side

    /// Beobachtung und Reaktionszeit beginnen nach Sicht- oder Zielverlust neu.
    /// Wiederholtes Abdrehen darf weder den Angriff noch die Feuerpause ersetzen.
    let course s (world: World) (ship: Ship) (target: Ship) side skill dt =
        let now = world.Time
        let moving = s.Move <> Kind.Standard
        if (moving && now >= s.Until) || (not moving && now < s.Ready) ||
           not (visible world ship target) then
            cancel s
            None
        else
            let delta = target.Position - ship.Position
            let distance = Vec3.length delta
            let line = Vec3.normalize delta
            let mate = if s.Kind = Kind.Loyal then threatened world ship else -1
            let eligible =
                match s.Kind with
                | Kind.Aggressive -> distance > 110.0 && ship.Shield > ship.MaxShield * 0.25
                | Kind.Cautious ->
                    distance < 325.0 && (ship.Shield <= 0.5 * ship.MaxShield ||
                                         Vec3.dot (Quat.forward target.Rotation) line < -0.75)
                | Kind.Loyal -> mate >= 0
                | Kind.Opportunistic -> distance > 90.0 && opening target
                | _ -> false
            if not eligible then
                cancel s
                None
            else
                if s.Mate <> mate || not (s.Target |> Option.exists (fun old -> obj.ReferenceEquals(old, target))) then
                    cancel s
                    s.Target <- Some target
                    s.Mate <- mate
                s.Observed <- s.Observed + dt
                if s.Observed < CombatThreat.reactionTime skill then None
                else
                    if s.Move = Kind.Standard then
                        s.Move <- s.Kind
                        s.Axis <- sideAxis ship line side
                        s.Until <- now + (if s.Kind = Kind.Cautious then 1.15 else 2.0)
                        s.Ready <- s.Until + 3.0
                    match s.Move with
                    | Kind.Aggressive -> Some (delta + target.Velocity * 0.45, 1.0, distance > 160.0)
                    | Kind.Cautious -> Some (s.Axis - line * 0.55, 1.0, true)
                    | Kind.Loyal ->
                        let ally = world.Enemies.[mate]
                        let toward = target.Position - ally.Position
                        let post = ally.Position + Vec3.normalize toward * min 95.0 (Vec3.length toward * 0.4)
                        let offset = post - ship.Position
                        if not (BeamCombat.clear world ship.Position post) then
                            cancel s
                            None
                        elif Vec3.lengthSq offset < 35.0 * 35.0 then Some (delta, 0.35, false)
                        else Some (offset, 1.0, Vec3.lengthSq offset > 110.0 * 110.0)
                    | Kind.Opportunistic ->
                        let flank = Quat.right target.Rotation * (side * 75.0) - Quat.forward target.Rotation * 55.0
                        Some (delta + target.Velocity * 0.65 + flank, 1.0, true)
                    | _ -> None
