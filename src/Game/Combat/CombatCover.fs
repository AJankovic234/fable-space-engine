namespace SpaceEngine

module CombatCover =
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
