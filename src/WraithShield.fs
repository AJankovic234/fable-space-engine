namespace SpaceEngine

/// Schildfelder im Uhrzeigersinn ab Bug: Bug, Steuerbord, Heck, Backbord.
[<RequireQualifiedAccess>]
module WraithShield =
    let private normal = 30.0
    let private capacity = 4.0 * normal

    let create () : float[] = Array.create 4 normal

    let total (fields: float[]) =
        fields.[0] + fields.[1] + fields.[2] + fields.[3]

    let setTotal (fields: float[]) amount =
        let share = max 0.0 (min capacity amount) / 4.0
        for i in 0 .. 3 do fields.[i] <- share

    let balance fields = setTotal fields (total fields)

    let reinforce (fields: float[]) index =
        let mutable available = 0.0
        for i in 0 .. 3 do
            if i <> index then available <- available + fields.[i]
        let moved = min available (min 10.0 (2.0 * normal - fields.[index]))
        if moved > 0.0 then
            let keep = (available - moved) / available
            for i in 0 .. 3 do
                if i <> index then fields.[i] <- fields.[i] * keep
            fields.[index] <- fields.[index] + moved

    /// Alle gleich schwachen Felder gemeinsam bis zum nächsthöheren Stand auffüllen.
    let recharge (fields: float[]) amount =
        let mutable left = min amount (capacity - total fields)
        while left > 0.0 do
            let lowest = Array.min fields
            let mutable next = normal
            let mutable count = 0
            for value in fields do
                if value = lowest then count <- count + 1
                else next <- min next value
            let cost = (next - lowest) * float count
            let level = if cost <= left then next else lowest + left / float count
            for i in 0 .. 3 do
                if fields.[i] = lowest then fields.[i] <- level
            // Am Normalwert dürfen auch Rundungsreste keine weitere Runde starten.
            left <- if next = normal then 0.0 else left - cost

    let sector (rotation: Quat) (towardSource: Vec3) : int =
        let local = Quat.rotateVec3 (Quat.conjugate rotation) towardSource
        // Senkrechte Treffer trotz Rundungsrauschen eindeutig zuordnen.
        if max (abs local.X) (abs local.Z) <= 1e-8 * abs local.Y then
            if local.Y < 0.0 then 2 else 0
        elif abs local.X > abs local.Z then
            if local.X > 0.0 then 1 else 3
        elif local.Z > 0.0 then 2
        else 0

    let absorb (fields: float[]) index damage =
        let incoming = max 0.0 damage
        let blocked = min fields.[index] incoming
        fields.[index] <- fields.[index] - blocked
        incoming - blocked
