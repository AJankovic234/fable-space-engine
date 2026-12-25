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

    // Gleiche Teilung an beiden Modulschotten und am ausfahrbaren Faltenbalg.
    let private hoop x radius =
        ProceduralMeshes.ring (24,0.,0.,x,radius,radius)
        |> Array.map (fun p -> Vec3(p.Z,p.X,p.Y))

    let private band (b: MeshBuilder) (a: Vec3[]) (c: Vec3[]) inside color =
        for i = 0 to a.Length-1 do
            let j = (i+1) % a.Length
            b.PolygonOutward([| a.[i]; a.[j]; c.[j]; c.[i] |],inside a.[i],color i)

    /// Offene Schleusenkammer hinter dem Schleusenring: helle Wände, Lichtband, Innenschott.
    let private chamber (b: MeshBuilder) =
        let wall = MeshColor.glow 0.55 0.56 0.54 0.10
        let depths = [| 2.; 1.62; 1.56; 1.12; 1.06; 0.5 |]
        for i = 0 to depths.Length-2 do
            let color j =
                if i = 1 || i = 3 then (if j % 4 = 0 then light else frame)
                elif j % 6 = 0 then frame else wall
            band b (hoop depths.[i] 0.87) (hoop depths.[i+1] 0.87) (fun p -> p*2.) color
        b.PolygonOutward(hoop 0.5 0.87,Vec3.zero,grey)
        b.Loft([| hoop 0.5 0.62; hoop 0.55 0.58 |],false,true,frame)
        b.Box(Vec3(0.57,0.17,0.),Vec3(0.02,0.11,0.17),light)
        b.Box(Vec3(0.58,-0.18,0.),Vec3(0.03,0.028,0.24),orange)

    let private cabinHatch (b: MeshBuilder) side vented =
        let circle x = hoop (side*x)
        let outer, rim, mouth = circle 1.94 1.22, circle 2. 1.16, circle 2. 0.87
        let back = circle 1.81 0.87
        b.Loft([| circle 1.21 1.18; outer; rim |],false,false,steel)
        band b rim (circle 2. 0.96) (fun _ -> Vec3.zero)
            (fun i -> if i % 6 = 0 then light elif i % 3 = 0 then frame else orange)
        band b (circle 2. 0.96) mouth (fun _ -> Vec3.zero) (fun _ -> seal)
        if vented then chamber b
        else
            band b mouth back (fun p -> p*2.) (fun _ -> frame)
            b.PolygonOutward(back,Vec3.zero,grey)
            // Geteiltes Druckschott mit eingelassenem Handrad und beidseitigen Riegeln.
            b.Box(Vec3(side*1.82,0.,0.),Vec3(0.012,0.857,0.021),seal)
            for s in [| -1.; 1. |] do
                b.Box(Vec3(side*1.83,0.,s*0.55),Vec3(0.025,0.31,0.09),frame)
                b.Box(Vec3(side*1.87,0.,s*0.55),Vec3(0.022,0.19,0.042),ivory)
            b.Loft([| circle 1.8 0.29; circle 1.9 0.23 |],false,true,frame)
            band b (circle 1.91 0.21) (circle 1.91 0.15) (fun _ -> Vec3.zero) (fun _ -> orange)
            b.Box(Vec3(side*1.916,0.,0.),Vec3(0.018,0.036,0.19),orange)

    /// Schotthälfte für das Aufgleiten, Trennfuge bei Z = 0. Die zweite Hälfte ist um X gedreht.
    let hatchLeaf () : MeshData =
        let b = MeshBuilder()
        let half x radius =
            Array.append [| Vec3(x,-radius,0.012); Vec3(x,radius,0.012) |]
                [| for i in 1 .. 11 do
                     let a = System.Math.PI*float i/12.
                     yield Vec3(x,radius*cos a,radius*sin a) |]
        b.Loft([| half 1.64 0.885; half 1.70 0.885 |],true,true,grey)
        b.Box(Vec3(1.71,0.,0.03),Vec3(0.012,0.83,0.016),seal)
        b.Box(Vec3(1.712,0.,0.55),Vec3(0.02,0.31,0.09),frame)
        b.Box(Vec3(1.735,0.,0.55),Vec3(0.016,0.19,0.042),ivory)
        b.Box(Vec3(1.712,0.,0.16),Vec3(0.022,0.05,0.10),orange)
        b.Build()

    /// Kestrels abnehmbares Druckmodul für 24 Gerettete. Die Magnetbacken enden bei Y = 1,85.
    /// `vented` öffnet die Steuerbordseite zur Kammer.
    let private cabinWith vented : MeshData =
        let b = MeshBuilder()
        let section z = rib 0. z 1.74 -1.32 1.32
        let cap z = rib 0. z 1.39 -1.08 1.08
        if vented then
            // Dieselbe Hülle, nur ohne die Fläche hinter dem Steuerbordring.
            AetherTrafficMeshes.shell b [| cap -4.25; section -3.87; section -0.93 |] grey ivory frame grey
            AetherTrafficMeshes.shell b [| section 0.93; section 3.87; cap 4.25 |] grey ivory frame grey
            let a, c = section -0.93, section 0.93
            for i = 0 to a.Length-1 do
                let j = (i+1) % a.Length
                let middle = (a.[i]+a.[j]+c.[i]+c.[j])*0.25
                if middle.X < 1.5 then b.PolygonOutward([| a.[i]; a.[j]; c.[j]; c.[i] |],Vec3.zero,grey)
        else
            AetherTrafficMeshes.shell b [| cap -4.25; section -3.87; section 3.87; cap 4.25 |]
                grey ivory frame grey
        for a,c in [| -3.84,-2.62; -2.54,-1.34; -1.26,1.26; 1.34,2.54; 2.62,3.84 |] do
            let plate = AetherTrafficMeshes.panel b (section a) (section c)
            for face = 0 to 7 do
                if a <> -1.26 || face = 0 || face = 4 then
                    plate face 0. 1. 0. 1. 0.065 ivory steel
                    if abs (a+c) > 6. then
                        plate face 0.26 0.72 0. 1. 0.088 orange frame
        for side in [| -1.; 1. |] do
            cabinHatch b side (vented && side > 0.)
            for z in [| 1.3; 2.58; 3.86 |] do
                let strap dz = rib 0. (side*z+dz) 1.86 -1.45 1.45
                b.Loft([| strap -0.051; strap 0.051 |],true,true,steel)
            // Zwei Hinterschneidungen nehmen die Greifer des Spielerschiffs auf.
            b.Box(Vec3(side*0.58,1.45,0.),Vec3(0.29,0.09,1.19),steel)
            b.Box(Vec3(side*0.58,1.65,0.),Vec3(0.12,0.12,1.04),frame)
            b.Box(Vec3(side*0.58,1.78,0.),Vec3(0.235,0.07,1.12),grey)
            b.Box(Vec3(side*0.58,1.79,0.),Vec3(0.16,0.043,1.13),orange)
            b.Box(Vec3(side*0.99,-1.415,0.),Vec3(0.094,0.085,3.61),steel)
            for endSign in [| -1.; 1. |] do
                let z = endSign*1.94
                b.Box(Vec3(side*1.827,0.24,z),Vec3(0.029,0.205,0.45),frame)
                for i = -1 to 1 do
                    b.Box(Vec3(side*1.862,0.24,z+float i*0.27),Vec3(0.014,0.104,0.072),light)
                b.Box(Vec3(side*1.36,0.,endSign*4.19),Vec3(0.18,0.54,0.109),frame)
                b.Box(Vec3(side*1.36,0.,endSign*4.31),Vec3(0.097,0.27,0.032),alarm)
                // Kleine Kaltgasdüsen für die Trennung. Die Mündungen bleiben dunkel.
                for y in [| -0.37; 0.37 |] do
                    let nozzle d r = ProceduralMeshes.ring (12,side*0.96,y,endSign*d,r,r)
                    let lip = nozzle 4.4 0.142
                    let throat = nozzle 4.28 0.067
                    b.Loft([| nozzle 4.24 0.18; nozzle 4.32 0.109; lip |],false,false,steel)
                    band b lip throat (fun p -> Vec3(p.X,p.Y,endSign*4.24)) (fun _ -> frame)
                    b.PolygonOutward(throat,Vec3.zero,seal)
            // Helles Rettungskreuz an den Stirnseiten und an der Unterseite.
            b.Box(Vec3(0.,0.,side*4.284),Vec3(0.65,0.95,0.042),orange)
            b.Box(Vec3(0.,0.,side*4.34),Vec3(0.46,0.139,0.023),ivory)
            b.Box(Vec3(0.,0.,side*4.345),Vec3(0.139,0.46,0.026),ivory)
            b.Box(Vec3(0.,side*0.79,side*4.34),Vec3(0.42,0.046,0.019),light)
        b.Box(Vec3(0.,-1.397,0.),Vec3(0.81,0.031,0.93),orange)
        b.Box(Vec3(0.,-1.444,0.),Vec3(0.61,0.019,0.18),ivory)
        b.Box(Vec3(0.,-1.456,0.),Vec3(0.18,0.019,0.61),ivory)
        b.Build()

    let cabin () = cabinWith false
    let ventedCabin () = cabinWith true

    /// Offener, innen ausgekleideter Schleusentunnel. Nur X wird auf die Distanz gestreckt.
    let collar () : MeshData =
        let b = MeshBuilder()
        for i = 0 to 11 do
            let x = 0.08+float i*0.07
            let a, c = hoop (x+0.026) 1.27, hoop (x+0.044) 1.27
            b.Loft([| hoop x 1.20; a |],false,false,frame)
            b.Loft([| a; c |],false,false,if i=2 || i=9 then orange else grey)
            b.Loft([| c; hoop (x+0.07) 1.20 |],false,false,frame)
        let inner = 1.1
        band b (hoop 0. inner) (hoop 1. inner) (fun p -> p*2.) (fun i -> if i%6=0 then light else seal)
        for side in [| -1.; 1. |] do
            let circle d = hoop (0.5+side*(0.5-d))
            let outer = circle 0. 1.22
            let rim, lip = circle 0.013 1.28, circle 0.058 1.28
            b.Loft([| outer; rim |],false,false,steel)
            band b rim lip (fun _ -> Vec3(0.5,0.,0.)) (fun i -> if i%3=0 then frame else orange)
            b.Loft([| lip; circle 0.08 1.2 |],false,false,ivory)
            band b outer (circle 0. inner) (fun _ -> Vec3(0.5,0.,0.)) (fun _ -> steel)
        b.Build()
