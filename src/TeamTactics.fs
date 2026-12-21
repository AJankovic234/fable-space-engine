namespace SpaceEngine

/// Ein Anflug zu zweit. Beide Piloten entscheiden anhand derselben Positionen,
/// bevor einer von ihnen seinen Steuerbefehl oder seine Feuerfreigabe ändert.
module TeamTactics =
    type Move = Free | Flank | Wait | Strike | Support

    type State =
        { mutable Partner: int
          mutable Target: Ship option
          mutable Move: Move
          mutable Axis: Vec3
          mutable Until: float }

    let create () =
        { Partner = -1; Target = None; Move = Free; Axis = Vec3.zero; Until = 0.0 }

    let clear s =
        s.Partner <- -1
        s.Target <- None
        s.Move <- Free
        s.Until <- 0.0
        s.Axis <- Vec3.zero

    let visible (world: World) (ship: Ship) (target: Ship) =
        let range = 450.0 * FlightSystems.range ship.Systems
        target.Alive && Vec3.distanceSq ship.Position target.Position <= range * range &&
        Turret.clearShot world ship.Position target.Position

    /// Vergleich in Metern. Für einen völlig offenen Schild lohnt ein
    /// Umweg von 120 m. Eine ganze Kehrtwende kostet dagegen 200 m.
    let targetCost (world: World) (ship: Ship) (target: Ship) =
        let delta = target.Position - ship.Position
        let distance = Vec3.length delta
        if not (visible world ship target) then distance + 100.0
        else
            let ahead = Vec3.dot (Quat.forward ship.Rotation) delta / max 0.001 distance
            let exposed = if target.MaxShield > 0.0 then 1.0 - target.Shield / target.MaxShield else 1.0
            let damage = 1.0 - target.Hull / max 1.0 target.MaxHull
            distance - (120.0 * exposed + 100.0 * damage + 100.0 * ahead)

    let private assign s partner target move axis until =
        s.Partner <- partner
        s.Target <- Some target
        s.Move <- move
        s.Axis <- axis
        s.Until <- until

    let private aligned (ship: Ship) delta distance =
        Vec3.dot (Quat.forward ship.Rotation) delta > distance * 0.8

    let tracks s target =
        s.Target |> Option.exists (fun old -> obj.ReferenceEquals(old, target))

    /// Kürzester Abstand bis zum Ablauf der Absprache bei unverändertem
    /// Relativkurs. Quer vorbeifliegende Partner erreichen die Schussweite
    /// auch mit hohem Tempo nicht zwangsläufig.
    let private inTime range remaining delta (ship: Ship) (target: Ship) =
        let velocity = ship.Velocity - target.Velocity
        let t = Vec3.dot delta velocity / max 1e-6 (Vec3.lengthSq velocity)
        Vec3.lengthSq (delta - velocity * min remaining (max 0.0 t)) < range * range

    /// Der erste Pilot wartet nur kurz. Bei engem Vorbeiflug sofort eindrehen.
    /// Nach der Freigabe bleiben Waffenwinkel und Ladezeit Sache des Piloten.
    let approach now range i skill a (ship: Ship) (target: Ship) j mateSkill b (mate: Ship) (other: Ship) =
        let delta = target.Position - ship.Position
        let second = other.Position - mate.Position
        let d, e = Vec3.length delta, Vec3.length second
        let same = a.Partner = j && b.Partner = i && tracks a target && tracks b other
        let release () =
            assign a j target Strike Vec3.zero (now + 1.15)
            assign b i other Strike Vec3.zero (now + 1.15)
        if same && a.Move = Strike then
            if now >= a.Until then
                clear a
                clear b
        elif min d e < 145.0 || (same && now >= a.Until) then
            if same then release ()
            else
                clear a
                clear b
        elif not same && (max d e <= range ||
                          Vec3.dot (Quat.forward ship.Rotation) delta < 0.5 * d ||
                          Vec3.dot (Quat.forward mate.Rotation) second < 0.5 * e) then
            clear a
            clear b
        else
            let firstReady = d < range && aligned ship delta d
            let secondReady = e < range && aligned mate second e
            let limit = if same then a.Until else now + 3.5
            // Bei gemischten Rotten entscheidet der Pilot, der warten müsste.
            let waitingSkill = if firstReady then skill else mateSkill
            let until =
                if firstReady || secondReady then min limit (now + (PilotSkill.timing waitingSkill).Wait)
                else limit
            let missed =
                waitingSkill >= PilotSkill.Ace &&
                ((firstReady && not (inTime range (until - now) second mate other)) ||
                 (secondReady && not (inTime range (until - now) delta ship target)))
            if (firstReady && secondReady) || missed then release ()
            else
                // Feste Querachse ab Beginn. Rollen des Ziels und kreuzende
                // Flugbahnen dürfen die zugewiesenen Seiten nicht vertauschen.
                let axis =
                    if same then a.Axis
                    else
                        let line = Vec3.normalize (delta + second)
                        let up = if abs line.Y > 0.9 then Vec3.unitX else Vec3.unitY
                        let lateral = Vec3.normalize (Vec3.cross line up)
                        if Vec3.dot (ship.Position - mate.Position) lateral < 0.0 then -lateral else lateral
                assign a j target (if firstReady then Wait else Flank) axis until
                assign b i other (if secondReady then Wait else Flank) (-axis) until

    /// Den Verfolger von hinten unter Druck setzen, sobald der Partner ausbricht.
    let support s partner target =
        assign s partner target Support Vec3.zero 0.0

    let course s (ship: Ship) (target: Ship) range =
        let delta = target.Position - ship.Position
        let gap = Vec3.length delta - range
        match s.Move with
        | Flank ->
            let width = min 115.0 (max 0.0 (gap * 1.3))
            Some (delta + target.Velocity * 0.65 + s.Axis * width)
        | Wait -> Some (delta + target.Velocity * 0.4)
        | Support when gap > 0.0 ->
            Some (delta + target.Velocity * 0.65 - Quat.forward target.Rotation * 95.0)
        | _ -> None
