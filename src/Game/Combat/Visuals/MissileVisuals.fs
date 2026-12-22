namespace SpaceEngine

open System

/// Lokale Startpositionen und Darstellung der kleinen Abfangraketen.
/// Schwere Torpedos der Geleitmission und des Prologs haben eigene Modelle.
module MissileVisuals =
    let private racks =
        PlayerMeshes.hulls |> Array.mapi (fun index hull ->
            // Sporentorpedos lösen sich aus den vier Hülsen unter den Flügeln.
            if index = ShipCatalog.Khar then KharMesh.sporeTips
            else
                hull.TorpedoMounts |> Array.map (fun mount ->
                    mount.Position + mount.Normal * 0.38 + mount.Direction * 0.85))

    let private wraith = [| Vec3(-4.5,-0.75,-1.35); Vec3(4.5,-0.75,-1.35) |]

    let mounts hull = if hull = -1 then wraith else racks.[hull]

    [<Literal>]
    let Nozzle = 0.94

    /// Die lokale Nase zeigt nach -Z. Rund geschliffener Suchkopf, Keramikhülle,
    /// vier kurze Steuerflächen, gepfeilte Leitwerke und eine offene Düse.
    let model () =
        let b, parts = MeshBuilder(), RoundParts()
        let alloy = MeshColor.metal 0.32 0.37 0.40
        let carbon = MeshColor.metal 0.052 0.073 0.094
        let ceramic = MeshColor.rgb 0.77 0.81 0.79
        let band = MeshColor.rgb 0.92 0.36 0.052
        let lens = MeshColor.glass 0.045 0.105 0.15 0.24
        let ring z r = ProceduralMeshes.ring (16,0.0,0.0,z,r,r)
        let shell color front back sections =
            let points = sections |> Array.map (fun (z,r) -> ring z r)
            parts.Add(b, fun () -> b.Loft(points,front,back,color))
        shell lens true false [| -1.12,0.028; -1.103,0.069; -1.035,0.105; -0.93,0.122 |]
        shell carbon false false [| -0.93,0.122; -0.90,0.136; -0.84,0.14 |]
        shell ceramic false false [| -0.84,0.14; -0.64,0.155; 0.48,0.155; 0.54,0.14 |]
        shell band true true [| -0.63,0.157; -0.53,0.157 |]
        shell carbon true true [| -0.51,0.157; -0.49,0.157 |]
        shell alloy true true [| 0.24,0.159; 0.29,0.159 |]
        shell carbon false false [| 0.54,0.14; 0.63,0.15; 0.79,0.15; 0.83,0.105 |]
        shell alloy false false [| 0.83,0.105; Nozzle,0.139 |]
        shell carbon true false [| 0.84,0.08; Nozzle,0.12 |]
        shell alloy false false [| 0.91,0.14; Nozzle,0.14; Nozzle,0.12 |]
        for i in 0 .. 3 do
            let a = Math.PI * (0.25 + float i * 0.5)
            let radial, normal = Vec3(cos a,sin a,0.0), Vec3(-sin a,cos a,0.0)
            let point r z = radial * r + Vec3.unitZ * z
            let fin color thickness points = b.Slab(points,Array.create 4 thickness,normal,color)
            fin alloy 0.014 [| point 0.14 -0.37; point 0.246 -0.16; point 0.246 -0.09; point 0.14 -0.14 |]
            fin ceramic 0.022 [| point 0.13 0.16; point 0.38 0.64; point 0.38 0.83; point 0.13 0.74 |]
            fin band 0.023 [| point 0.35 0.585; point 0.38 0.64; point 0.38 0.83; point 0.35 0.82 |]
        b.Build() |> PlayerNormals.finish parts

    /// Kameraparalleler Querschnitt. Breiter, weicher Saum um eine schmale,
    /// helle Mitte. Die Längsachse geht von +0,5 nach -0,5.
    let ribbon () =
        let b = MeshBuilder()
        let strip = [| -1.0,0.0; -0.44,0.13; -0.12,0.56; 0.0,1.0; 0.12,0.56; 0.44,0.13; 1.0,0.0 |]
        let color k = MeshColor.glow k k k 1.0
        for i in 1 .. strip.Length-1 do
            let x, start = strip.[i-1]
            let y, finish = strip.[i]
            let a, d = Vec3(x,0.0,0.5), Vec3(x,0.0,-0.5)
            let b0, c = Vec3(y,0.0,0.5), Vec3(y,0.0,-0.5)
            b.TriangleColors(a,b0,c,color start,color finish,color finish)
            b.TriangleColors(a,c,d,color start,color finish,color start)
        b.Build()

    /// Jedes Teilstück bleibt an der tatsächlich geflogenen Stelle und verblasst
    /// unabhängig vom Geschoss. Auch ein sofort wieder belegter Poolplatz ist sicher.
    let segment (world: World) (start: Vec3) (finish: Vec3) life width (c: Vec3) =
        let center, span = (start+finish)*0.5, finish-start
        ParticlePool.spawnAxis world.Particles ParticleKind.MissileTrail center.X center.Y center.Z
            0.0 0.0 0.0 life width c.X c.Y c.Z span.X span.Y span.Z

    let record (world: World) (m: HomingMissile) =
        if m.Alive && m.Age > m.Profile.LaunchDelay then
            let look = m.Profile.Appearance
            let z = Nozzle * look.Scale.Z + 0.8
            let a = m.PrevPosition - Quat.forward m.PrevRotation * z
            let b = m.Position - Quat.forward m.Rotation * z
            segment world a b look.TrailSeconds look.TrailWidth look.Exhaust

    let pushTrail (batch: InstanceBatch) (eye: Vec3) (center: Vec3) (axis: Vec3) width fraction r g b =
        let length = Vec3.length axis
        if length > 0.001 then
            let direction = axis / length
            let sight = eye - center
            let distance = Vec3.length sight
            let edge = Vec3.length (Vec3.cross direction sight) / max 0.01 distance
            // In der Heckansicht würden sich sonst alle Teilstücke weiß überlagern.
            let intensity = fraction * sqrt fraction * (0.14 + 1.12 * sqrt edge) * min 1.0 (distance/8.0)
            let drift = (1.0 - fraction) * 1.25
            // Breite und Helligkeit wellen sich im älteren Abgasstrahl. Die
            // Mittellinie bleibt auf der Flugbahn, auch in engen Kurven.
            let eddy = sin (center.X*0.38 + center.Y*0.41 + center.Z*0.35 + drift*5.0)
            let size = (width + min 1.05 (distance*0.0038)) * (1.0+drift*(1.0+0.29*eddy))
            let intensity = intensity * (1.0-0.18*drift*eddy)
            let q = Quat.lookRotation direction sight
            InstanceBatch.push batch center q (Vec3(size,size,length*1.05))
                ((r+0.12)*intensity) ((g+0.10)*intensity) ((b+0.09)*intensity) 1.0

    /// Querstrahl entgegen der tatsächlichen Kursänderung. Geradeausflug
    /// und Ausstoß vor der Zündung haben keinen Steuerimpuls.
    let steering (m: HomingMissile) =
        let nose = Quat.forward m.Rotation
        let previous = Quat.forward m.PrevRotation
        let lateral = previous - nose * Vec3.dot previous nose
        if m.Age <= m.Profile.LaunchDelay || Vec3.lengthSq lateral < 0.000001 then Vec3.zero
        else Vec3.clampLength 1.0 (lateral * 46.0)

    let approach (pos: Vec3) target =
        match target with
        | Some (ship: Ship) when ship.Alive ->
            max 0.0 (min 1.0 (1.0 - (Vec3.distance pos ship.Position - ship.Radius) / 78.0))
        | _ -> 0.0
