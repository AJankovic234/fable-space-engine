namespace SpaceEngine

/// Lokale Maße in Metern. Bug und Blickrichtung liegen auf -Z.
[<RequireQualifiedAccess>]
module RescueModels =
    let private ivory = MeshColor.glow 0.88 0.83 0.71 0.22
    let private grey = MeshColor.glow 0.45 0.47 0.48 0.12
    let private frame = MeshColor.rgb 0.045 0.056 0.072
    let private seal = MeshColor.rubber 0.012 0.015 0.019
    let private steel = MeshColor.metal 0.25 0.29 0.33
    let private orange = MeshColor.glow 1.0 0.21 0.018 0.34
    let private alarm = MeshColor.glow 1.0 0.042 0.009 1.0
    let private light = MeshColor.glow 1.0 0.91 0.69 1.0
    let private rib = ProceduralMeshes.hullSection

    /// Der äußere Kontaktkranz endet bei X = 18. Die Innenwand blickt in den Tunnel.
    let private airlock (b: MeshBuilder) =
        let circle x radius =
            ProceduralMeshes.ring (32,0.,0.,x,radius,radius)
            |> Array.map (fun p -> Vec3(p.Z,p.X,p.Y))
        let bezel = circle 17.65 6.15
        let mouth = circle 18. 3.95
        let back = circle 13.65 3.95
        b.Loft([| circle 12. 7.3; circle 15.6 7.3; bezel |],false,false,steel)
        let band (a: Vec3[]) (c: Vec3[]) color =
            for i = 0 to 31 do
                let j = (i+1) % 32
                b.PolygonOutward([| a.[i]; a.[j]; c.[j]; c.[i] |],Vec3.zero,color i)
        let rim, gasket, lamps = circle 18. 5.85, circle 18. 5.03, circle 18. 4.38
        band bezel rim (fun _ -> grey)
        band rim gasket (fun i -> if i % 4 = 0 then frame else orange)
        band gasket lamps (fun i -> if i % 8 = 0 || i % 8 = 7 then light else seal)
        band lamps mouth (fun _ -> steel)
        for i = 0 to 31 do
            let j = (i+1) % 32
            b.PolygonOutward([| mouth.[i]; mouth.[j]; back.[j]; back.[i] |],
                             mouth.[i] * 2., if i % 8 = 4 then orange else frame)
        b.PolygonOutward(back,Vec3.zero,seal)
        for s in [| -1.; 1. |] do
            b.Box(Vec3(13.71,0.,s*2.85),Vec3(0.06,1.82,0.12),light)
            b.Box(Vec3(14.,s*7.8,0.),Vec3(1.,0.62,2.42),frame)
            b.Box(Vec3(15.05,s*7.8,0.),Vec3(0.11,0.36,1.96),alarm)

    let private cellBlock (b: MeshBuilder) z =
        let a, c = rib 0. (z-4.95) 14. -10.6 10.6, rib 0. (z+4.95) 14. -10.6 10.6
        let plate = AetherTrafficMeshes.panel b a c
        AetherTrafficMeshes.shell b [| a; c |] grey frame frame frame
        plate 0 0.01 0.99 0.01 0.99 0.3 ivory steel
        plate 4 0.02 0.98 0.02 0.98 0.26 grey steel
        for side, shoulder, flank, keel in [| 1.,1,2,3; -1.,7,6,5 |] do
            let torn = side > 0. && z = 24.
            plate keel 0.02 0.98 0.01 0.99 0.22 grey steel
            if torn then
                // Die geborstene Verkleidung legt die Spanten frei. Der Druckkörper hält.
                for dz in [| -3.2; 0.; 3.1 |] do
                    ProceduralMeshes.beam b (Vec3(10.3,10.72,z+dz)) (Vec3(14.2,5.6,z+dz)) 0.28 steel
                plate flank 0.04 0.32 0.06 0.96 0.47 grey steel
                for y in [| -3.; -1.6; 0.; 2.8 |] do
                    ProceduralMeshes.beam b (Vec3(14.2,y,z-2.)) (Vec3(14.4,y+0.7,z+4.7)) 0.19 steel
                plate flank 0.53 0.85 0.34 0.42 0.24 alarm frame
            else
                plate shoulder 0.01 0.99 0.01 0.99 0.3 ivory steel
                plate flank 0.01 0.99 0.02 0.36 0.32 ivory grey
                plate flank 0.01 0.99 0.64 0.98 0.32 ivory grey
                for i = 0 to 3 do
                    let t = 0.07 + 0.23 * float i
                    let lamp = if z > 20. then (if i = 0 then alarm else seal) else light
                    plate flank t (t+0.105) 0.46 0.54 0.1 lamp steel
            if abs z = 13. then
                let t = if z > 0. then 0.06 else 0.76
                for face in [| shoulder; flank; keel |] do
                    plate face t (t+0.18) 0. 1. 0.44 orange frame
        if abs z = 13. then
            let t = if z > 0. then 0.06 else 0.76
            plate 0 t (t+0.18) 0. 1. 0.42 orange frame

    let transport () : MeshData =
        let b = MeshBuilder()
        let shell = AetherTrafficMeshes.shell b
        let hull =
            [| rib 0. -62.5 4.8 -3. 1.4
               rib 0. -55. 10.4 -6.7 5.7
               rib 0. -46. 12.6 -8.6 8.6
               rib 0. -39. 12.6 -8.6 8.6
               rib 0. 43. 12.6 -8.6 8.6
               rib 0. 53. 10.2 -7.3 7.3
               rib 0. 57. 7.8 -6.2 6.2 |]
        shell hull ivory ivory frame grey
        for face in [| 0; 1; 7 |] do
            AetherTrafficMeshes.panel b hull.[0] hull.[1] face 0.01 0.41 0.03 0.97 0.21 AetherTrafficMeshes.gold steel
            AetherTrafficMeshes.panel b hull.[1] hull.[2] face 0.1 0.66 0.03 0.97 0.18 (MeshColor.glass 0.055 0.1 0.15 0.14) frame
        AetherTrafficMeshes.fleetShield b (Vec3(0.,8.63,-43.1)) (Vec3.unitX*3.) (-Vec3.unitZ*3.1) Vec3.unitY
        for z in [| -35.; -24.; -13.; 13.; 24.; 35. |] do
            cellBlock b z
        shell [| rib 0. -7.45 13.5 -11.2 11.2; rib 0. 7.45 13.5 -11.2 11.2 |] ivory grey ivory grey
        airlock b
        let drive = AetherTrafficMeshes.driveWith (MeshColor.glow 0.22 0.39 0.51 0.32) frame b
        drive (Vec3(0.,0.,62.5)) 5.3
        for s in [| -1.; 1. |] do
            let x = s*12.6
            let engine =
                [| rib x 36. 2.3 -3.1 3.1; rib x 43. 5.1 -7.2 7.2
                   rib x 51. 5.1 -7.2 7.2; rib x 56. 4.2 -5.3 5.3 |]
            shell engine ivory grey frame steel
            drive (Vec3(x,0.,60.)) 4.15
            for i = 0 to 3 do
                b.Box(Vec3(s*17.78,0.,44.+1.89*float i),Vec3(0.19,3.55,0.44),steel)
            b.Box(Vec3(s*17.83,0.,42.95),Vec3(0.17,2.42,0.21),alarm)
            AetherTrafficMeshes.fleetShield b (Vec3(s*12.62,0.,-43.)) (-Vec3.unitZ*(s*2.55)) (Vec3.unitY*3.1) (Vec3.unitX*s)
            b.Box(Vec3(0.,s*11.7,0.),Vec3(3.2,0.56,6.1),frame)
            b.Box(Vec3(0.,s*12.58,0.),Vec3(1.86,0.42,0.64),alarm)
        b.Build()

    /// Claire beim Abstoß. Ein Arm greift vor, der andere bleibt am Schleusenrand zurück.
    let suit () : MeshData =
        let b = MeshBuilder()
        let points, indices = ProceduralMeshes.icosphere 1
        let rounded (p: Vec3) (r: Vec3) color =
            let vertices = points |> Array.map (fun v -> p + Vec3(v.X*r.X,v.Y*r.Y,v.Z*r.Z))
            for i in indices do
                let n = points.[i]
                b.Vertex(vertices.[i],Vec3.normalize (Vec3(n.X/r.X,n.Y/r.Y,n.Z/r.Z)),color)
        let section y w d =
            ProceduralMeshes.ring (12,0.,0.,y,w,d) |> Array.map (fun p -> Vec3(p.X,y,p.Y))
        b.Loft([| section -0.07 0.17 0.13; section 0.17 0.19 0.14
                  section 0.48 0.245 0.17; section 0.58 0.17 0.12 |],true,true,ivory)
        b.Loft([| section 0.05 0.2 0.15; section 0.13 0.2 0.15 |],true,true,frame)
        b.Box(Vec3(0.,0.34,0.19),Vec3(0.19,0.29,0.106),grey)
        b.Box(Vec3(0.,0.37,0.299),Vec3(0.17,0.066,0.01),orange)
        b.Box(Vec3(0.,0.39,-0.16),Vec3(0.12,0.077,0.035),frame)
        b.Box(Vec3(0.,0.415,-0.198),Vec3(0.082,0.014,0.005),light)
        rounded (Vec3(0.,0.595,0.)) (Vec3(0.182,0.064,0.172)) seal
        rounded (Vec3(0.,0.76,0.)) (Vec3(0.196,0.2,0.197)) ivory
        rounded (Vec3(0.,0.77,-0.096)) (Vec3(0.184,0.146,0.132)) seal
        rounded (Vec3(0.,0.775,-0.112)) (Vec3(0.176,0.126,0.128)) (MeshColor.metal 0.72 0.36 0.07)
        let limb (a: Vec3) (c: Vec3) r =
            let axis = Vec3.normalize (c-a)
            let x = Vec3.normalize (Vec3.cross axis Vec3.unitX)
            let y = Vec3.cross axis x
            let ring t radius =
                ProceduralMeshes.ring (8,0.,0.,0.,radius,radius)
                |> Array.map (fun q -> Vec3.lerp a c t + x*q.X + y*q.Y)
            let band t u size color =
                b.Loft([| ring t (size*r); ring u (size*r) |],false,false,color)
            band 0. 1. 0.83 frame
            b.Loft([| ring 0.08 r; ring 0.68 (0.91*r); ring 0.86 (0.86*r) |],true,true,ivory)
            band 0.62 0.76 0.94 orange
        for s in [| -1.; 1. |] do
            let hip = Vec3(s*0.114,-0.015,0.)
            let knee = Vec3(s*0.15,-0.44,s*0.085-0.045)
            let ankle = Vec3(s*0.2,-0.84,s*0.20+0.12)
            rounded hip (Vec3(0.115,0.115,0.115)) frame
            limb hip knee 0.116
            rounded knee (Vec3(0.103,0.104,0.107)) grey
            limb knee ankle 0.096
            rounded (ankle - Vec3.unitZ*0.04) (Vec3(0.099,0.103,0.175)) frame
            b.Box(ankle + Vec3(0.,-0.079,-0.04),Vec3(0.081,0.027,0.142),seal)
            let shoulder = Vec3(s*0.233,0.476,0.)
            let elbow, hand =
                if s > 0. then Vec3(0.36,0.53,-0.29),Vec3(0.34,0.7,-0.56)
                else Vec3(-0.4,0.24,0.15),Vec3(-0.51,0.06,0.39)
            rounded shoulder (Vec3(0.11,0.115,0.108)) orange
            limb shoulder elbow 0.086
            rounded elbow (Vec3(0.078,0.08,0.08)) frame
            limb elbow hand 0.074
            rounded hand (Vec3(0.06,0.074,0.11)) grey
            rounded (hand + Vec3(-s*0.052,0.038,-s*0.033)) (Vec3(0.034,0.041,0.058)) frame
            b.Box(Vec3(0.174*s,0.786,-0.081),Vec3(0.032,0.047,0.04),grey)
            b.Box(Vec3(0.174*s,0.786,-0.125),Vec3(0.024,0.024,0.007),light)
        b.Build()
