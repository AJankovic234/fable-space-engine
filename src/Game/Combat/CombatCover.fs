namespace SpaceEngine

module CombatCover =
    /// So nah am Schatten eines Brockens gilt ein Schiff als angekommen (m).
    [<Literal>]
    let Arrived = 16.0

    // Sweep the hull along the whole approach, including past the cover itself.
    let private clearApproach (world: World) (a: Vec3) (b: Vec3) padding =
        let field = world.Asteroids
        let d = field.Data
        let mutable clear = true
        let mutable i = 0
        while clear && i < field.Count do
            let k = i * AsteroidField.Stride
            clear <- Collision.segmentSphere a.X a.Y a.Z b.X b.Y b.Z
                         (float d.[k]) (float d.[k+1]) (float d.[k+2]) (float d.[k+6] + padding) < 0.0
            i <- i + 1
        clear && ValueOption.isNone (StationCollision.moveAt (StationCollision.forSector world.SectorIndex) world.Time padding a b Vec3.zero)

    /// Find a reachable position screened from the last observed threat.
    let shelterFrom smallest (world: World) (ship: Ship) (threat: Vec3) (reach: float) : Vec3 option =
        let field = world.Asteroids
        let d = field.Data
        let start = ship.Position
        let padding = ship.Radius + 4.0
        let mutable bestSq = if reach > 0.0 then reach * reach else 0.0
        let mutable point = None
        let consider candidate =
            let distanceSq = Vec3.distanceSq start candidate
            if distanceSq < bestSq && clearApproach world start candidate padding then
                bestSq <- distanceSq
                point <- Some candidate
        for i = 0 to field.Count-1 do
            let k = i * AsteroidField.Stride
            let radius = float d.[k+6]
            if radius >= smallest && radius > padding then
                let center = Vec3(float d.[k], float d.[k+1], float d.[k+2])
                let depth = radius + ship.Radius + 21.0
                let limit = reach + depth + radius
                if Vec3.distanceSq start center <= limit * limit && Vec3.distanceSq threat center > radius * radius then
                    let away = Vec3.normalize (center - threat)
                    let axis = Vec3.mulAdd center away depth
                    // Project onto the shadow disk, leaving room for the entire hull.
                    // Its near edge can be reached even if the axial route clips the rock.
                    let offset = start - center
                    let lateral = offset - away * Vec3.dot offset away
                    let width = Vec3.length lateral
                    if width > 1e-6 then
                        consider (Vec3.mulAdd axis lateral (min 1.0 ((radius - padding) / width)))
                    consider axis
        point

    let shelter world ship threat reach = shelterFrom 24.0 world ship threat reach

    /// Liegeplatz im Schatten eines großen Brockens, möglichst in Richtung `wanted`, zwischen `near` und `far`
    /// vom Ziel entfernt. `exit` ist die Seite, an der es später hinausgeht. Andere Schiffe behalten ihren Platz.
    let lair (world: World) (threat: Vec3) (wanted: Vec3) (exit: Vec3) near far padding : Vec3 option =
        let d = world.Asteroids.Data
        let mutable best = 0.5
        let mutable point = None
        for i = 0 to world.Asteroids.Count-1 do
            let k = i * AsteroidField.Stride
            let radius = float d.[k+6]
            if radius >= 18.0 then
                let center = Vec3(float d.[k], float d.[k+1], float d.[k+2])
                let line = center - threat
                let range = Vec3.length line
                let axis = line / max 1.0 range
                // Nicht mittig dahinter, sondern näher an der Kante `exit`: So ist er schnell draußen.
                let edge = exit - axis * Vec3.dot exit axis
                let shift = if Vec3.lengthSq edge > 1e-4 then Vec3.normalize edge * (radius - padding * 0.5) * 0.4 else Vec3.zero
                let post = Vec3.mulAdd center axis (radius + padding + 14.0) + shift
                let distance = Vec3.distance threat post
                let fit = Vec3.dot wanted axis
                if distance > near && distance < far && fit > best && clearApproach world post post padding &&
                   world.Enemies |> Array.forall (fun ship -> not ship.Alive || Vec3.distanceSq ship.Position post > 60.0 * 60.0) then
                    best <- fit
                    point <- Some post
        point

    /// Verdeckt ein Brocken die Sicht aufs Ziel, führt dieser Punkt an seinem Rand vorbei, möglichst zur
    /// Seite der Flugrichtung des Ziels, denn dorthin wandert auch die Sichtlinie. Geradeaus stünde das Schiff nur vor dem eigenen Versteck.
    let emerge (world: World) (ship: Ship) (target: Ship) : Vec3 option =
        let threat, wish = target.Position, Quat.forward target.Rotation * 0.5 + target.Velocity * 0.03
        let d = world.Asteroids.Data
        let start = ship.Position
        let line = threat - start
        let range = Vec3.length line
        let axis = line / max 1.0 range
        let mutable nearest = min range 150.0
        let mutable point = None
        for i = 0 to world.Asteroids.Count-1 do
            let k = i * AsteroidField.Stride
            let radius = float d.[k+6] + ship.Radius + 6.0
            let offset = Vec3(float d.[k], float d.[k+1], float d.[k+2]) - start
            let along = Vec3.dot offset axis
            let aside = axis * along - offset
            if along > 0.0 && along - radius < nearest && Vec3.lengthSq aside < radius * radius then
                nearest <- along - radius
                let wish = wish - axis * Vec3.dot wish axis
                // Lieber die nahe Kante als die gewünschte Seite.
                let edge = aside * (3.5 / radius) + wish
                // Tangente an den Brocken samt Sicherheitsabstand: der kürzeste Weg, den die Kollisionswarnung noch zulässt.
                let gap = Vec3.length offset
                let back = offset * (-1.0 / max 1.0 gap)
                let across = edge - back * Vec3.dot edge back
                if Vec3.lengthSq across > 0.01 then
                    let ratio = min 0.98 ((radius + 2.0) / max 1.0 gap)
                    let touch = offset + back * (gap * ratio * ratio) + Vec3.normalize across * (gap * ratio * sqrt (1.0 - ratio * ratio))
                    point <- Some (start + touch * 1.5)
        point

    /// Nächste Etappe eines verdeckten Anflugs: der Schatten eines Brockens auf dem Weg zu `goal`.
    /// `detour` begrenzt den Umweg gegenüber dem direkten Kurs.
    let stalk (world: World) (ship: Ship) (threat: Vec3) (goal: Vec3) reach detour : Vec3 option =
        let d = world.Asteroids.Data
        let start = ship.Position
        let padding = ship.Radius + 3.0
        let mutable best = Vec3.distance start goal * detour
        let mutable point = None
        for i = 0 to world.Asteroids.Count-1 do
            let k = i * AsteroidField.Stride
            let radius = float d.[k+6]
            if radius > padding then
                let center = Vec3(float d.[k], float d.[k+1], float d.[k+2])
                let line = center - threat
                let range = Vec3.length line
                if range > 100.0 + radius && Vec3.distance start center < reach + radius then
                    let post = Vec3.mulAdd center line ((radius + padding + 8.0) / range)
                    let leg = Vec3.distance start post
                    let rest = Vec3.distance post goal
                    if leg > 22.0 && leg < reach && leg * 0.4 + rest < best && clearApproach world start post padding then
                        // Ein Weg, der selbst im Schatten liegt, darf länger sein als einer über freies Feld.
                        let seen at = if clearApproach world threat (Vec3.lerp start post at) 0.0 then 0.4 else 0.0
                        let cost = leg * (0.4 + seen 0.35 + seen 0.7) + rest
                        if cost < best then
                            best <- cost
                            point <- Some post
        point
