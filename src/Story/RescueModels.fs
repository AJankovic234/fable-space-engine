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
    /// Grund des Hilfszeichens, heller als `IndustryMeshes.aidGreen`, weil er wie das ganze Modul leicht leuchtet.
    let private aidGreen = MeshColor.glow 0.022 0.31 0.125 0.30
    let private alarm = MeshColor.glow 1.0 0.042 0.009 1.0
    let private light = MeshColor.glow 1.0 0.91 0.69 1.0
    let private rib = ProceduralMeshes.hullSection

    /// Der äußere Kontaktkranz endet bei X = 18. Die Innenwand blickt in den Tunnel.
    let private airlock (b: MeshBuilder) outer accent =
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
        band bezel rim (fun _ -> outer)
        band rim gasket (fun i -> if i % 4 = 0 then frame else accent)
        band gasket lamps (fun i -> if i % 8 = 0 || i % 8 = 7 then light else seal)
        band lamps mouth (fun _ -> steel)
        for i = 0 to 31 do
            let j = (i+1) % 32
            b.PolygonOutward([| mouth.[i]; mouth.[j]; back.[j]; back.[i] |],
                             mouth.[i] * 2., if i % 8 = 4 then accent else frame)
        b.PolygonOutward(back,Vec3.zero,seal)
        for s in [| -1.; 1. |] do
            b.Box(Vec3(13.71,0.,s*2.85),Vec3(0.06,1.82,0.12),light)
            b.Box(Vec3(14.,s*7.8,0.),Vec3(1.,0.62,2.42),frame)
            b.Box(Vec3(15.05,s*7.8,0.),Vec3(0.11,0.36,1.96),alarm)

    // ---------------------------------------------------------------------------------
    //  Gefangenentransport 07: dunkles Blech, Gitter vor den Zellen, Warnstreifen
    // ---------------------------------------------------------------------------------

    let private iron = MeshColor.glow 0.215 0.235 0.265 0.09
    let private ironDark = MeshColor.glow 0.125 0.138 0.16 0.07
    let private keel = MeshColor.glow 0.085 0.094 0.11 0.06
    let private hazard = MeshColor.glow 0.90 0.50 0.03 0.24
    let private stencil = MeshColor.glow 0.82 0.82 0.76 0.26
    let private bars = MeshColor.metal 0.42 0.45 0.48
    let private darkCell = MeshColor.glass 0.018 0.026 0.036 0.04
    let private nightLight = MeshColor.glow 0.30 0.47 0.58 0.40
    let private scorched = MeshColor.rgb 0.018 0.017 0.018
    let private ember = MeshColor.glow 1.0 0.30 0.05 0.75
    let private deadDrive = MeshColor.rgb 0.028 0.030 0.035

    /// Fenster von Zelle neun, an Steuerbord vor der Schleuse.
    let cellNine = Vec3(14.6,0.,-24.)
    /// Hier schlagen an den aufgerissenen Triebwerken noch Funken.
    let sparks = [| Vec3(16.1,6.6,46.4); Vec3(-14.4,7.2,49.5); Vec3(4.1,8.4,54.2) |]

    /// Schräge Warnstreifen über einer Spantfläche, zwischen t0 und t1 längs.
    let private stripes (b: MeshBuilder) (a: Vec3[]) (c: Vec3[]) face t0 t1 count lift =
        let j = (face+1) % 8
        let raw t u = Vec3.lerp (Vec3.lerp a.[face] a.[j] u) (Vec3.lerp c.[face] c.[j] u) t
        let inside = (a.[0]+a.[4]+c.[0]+c.[4])*0.25
        let n = Vec3.normalize (Vec3.cross (raw t1 0.-raw t0 0.) (raw t0 1.-raw t0 0.))
        let n = if Vec3.dot n (raw t0 0.-inside) > 0. then n else -n
        let quad lift (corners: (float*float)[]) color =
            b.PolygonOutward(corners |> Array.map (fun (t,u) -> raw t u + n*lift),inside,color)
        quad lift [| t0,0.; t1,0.; t1,1.; t0,1. |] frame
        let w = 0.5/float count
        for k in 0 .. count-1 do
            let u = float k/float count
            quad (lift+0.03) [| t0,u; t0,u+w; t1,u+2.*w; t1,u+w |] hazard

    let private cellBlock (b: MeshBuilder) z =
        let a, c = rib 0. (z-4.95) 14. -10.6 10.6, rib 0. (z+4.95) 14. -10.6 10.6
        let plate = AetherTrafficMeshes.panel b a c
        AetherTrafficMeshes.shell b [| a; c |] ironDark frame frame keel
        // Schwere Spanten halten jeden Block wie ein Käfig zusammen.
        for dz in [| -4.75; 4.75 |] do
            b.Loft([| rib 0. (z+dz-0.36) 14.75 -11.3 11.3; rib 0. (z+dz+0.36) 14.75 -11.3 11.3 |],true,true,steel)
        plate 0 0.08 0.92 0.02 0.98 0.26 ironDark steel
        plate 0 0.30 0.70 0.30 0.70 0.55 frame steel
        plate 4 0.08 0.92 0.02 0.98 0.24 keel steel
        for side, shoulder, flank, lower in [| 1.,1,2,3; -1.,7,6,5 |] do
            let torn = side > 0. && z = 24.
            plate lower 0.08 0.92 0.01 0.99 0.22 keel steel
            if torn then
                // Die geborstene Verkleidung legt die Spanten frei. Der Druckkörper hält.
                for dz in [| -3.2; 0.; 3.1 |] do
                    ProceduralMeshes.beam b (Vec3(10.3,10.72,z+dz)) (Vec3(14.2,5.6,z+dz)) 0.28 bars
                plate flank 0.08 0.32 0.06 0.96 0.47 iron steel
                for y in [| -3.; -1.6; 0.; 2.8 |] do
                    ProceduralMeshes.beam b (Vec3(14.2,y,z-2.)) (Vec3(14.4,y+0.7,z+4.7)) 0.19 bars
                plate flank 0.53 0.85 0.34 0.42 0.24 ember frame
            else
                plate shoulder 0.08 0.92 0.01 0.99 0.3 iron steel
                plate flank 0.08 0.92 0.02 0.28 0.32 iron steel
                plate flank 0.08 0.92 0.72 0.98 0.32 iron steel
                if z = -35. then
                    // Wachabteil ohne Zellen: hier steht die Kennung.
                    plate flank 0.08 0.92 0.28 0.72 0.32 iron steel
                    let height = 6.6
                    let run = Vec3.unitZ * -side
                    SeriesParts.number b [| 0; 7 |] (Vec3(side*14.36,-height*0.5,z)-run*(height*0.69)) run Vec3.up height 0.06 stencil
                else
                    // Neben der Schleuse sitzen Warnstreifen, dort bleibt Platz für zwei Zellen.
                    for i = (if z = 13. then 1 else 0) to (if z = -13. then 1 else 2) do
                        let t = 0.115+0.275*float i
                        // Der Strom ist weg, nur in wenigen Zellen brennt das Nachtlicht.
                        let lit = (int (abs z)+i*3+(if side > 0. then 0 else 2)) % 5 = 0
                        plate flank t (t+0.22) 0.31 0.69 0.10 (if lit then nightLight else darkCell) frame
                        let middle = z-4.95+9.9*(t+0.11)
                        for k = -2 to 2 do
                            let at = middle+float k*0.44
                            ProceduralMeshes.beam b (Vec3(side*14.42,-2.3,at)) (Vec3(side*14.42,2.3,at)) 0.10 bars
                        for y in [| -0.85; 0.85 |] do
                            ProceduralMeshes.beam b (Vec3(side*14.46,y,middle-1.12)) (Vec3(side*14.46,y,middle+1.12)) 0.08 bars
            if abs z = 13. then
                let t = if z > 0. then 0.09 else 0.71
                for face, count in [| shoulder,3; flank,6; lower,3 |] do stripes b a c face t (t+0.20) count 0.44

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
        shell hull iron ironDark frame keel
        let bow = AetherTrafficMeshes.panel b hull.[1] hull.[2]
        for face in [| 0; 1; 7 |] do
            AetherTrafficMeshes.panel b hull.[0] hull.[1] face 0.06 0.92 0.03 0.97 0.24 ironDark steel
            // Schmale Sehschlitze zwischen aufgesetzten Panzerplatten.
            bow face 0.06 0.40 0.03 0.97 0.24 iron steel
            bow face 0.42 0.56 0.05 0.95 0.10 (MeshColor.glass 0.055 0.1 0.15 0.14) frame
            bow face 0.58 0.95 0.03 0.97 0.24 iron steel
        for face in [| 2; 6 |] do bow face 0.08 0.94 0.05 0.95 0.24 ironDark steel
        for z in [| -35.; -24.; -13.; 13.; 24.; 35. |] do
            cellBlock b z
        shell [| rib 0. -7.45 13.5 -11.2 11.2; rib 0. 7.45 13.5 -11.2 11.2 |] ironDark iron ironDark keel
        airlock b iron hazard
        // Wachturm mit zwei Scheinwerfern, daneben der abgeknickte Funkmast.
        let deck y w = [| for x,z in [| -0.6,-1.; 0.6,-1.; 1.,-0.6; 1.,0.6; 0.6,1.; -0.6,1.; -1.,0.6; -1.,-0.6 |] -> Vec3(x*w,y,z*w) |]
        b.Loft([| deck 11.1 4.2; deck 12.3 3.7 |],true,false,iron)
        b.Loft([| deck 12.3 3.6; deck 13.7 4.0 |],false,false,MeshColor.glass 0.05 0.09 0.13 0.22)
        b.Loft([| deck 13.7 4.3; deck 14.3 3.7 |],true,true,ironDark)
        for s in [| -1.; 1. |] do
            b.Box(Vec3(s*4.9,12.2,-4.4),Vec3(0.85,0.72,0.8),frame)
            b.Box(Vec3(s*4.9,12.2,-5.24),Vec3(0.66,0.55,0.07),light)
        let mast = Vec3(-3.4,11.2,5.2)
        ProceduralMeshes.beam b mast (mast+Vec3(-0.2,4.1,0.)) 0.34 bars
        ProceduralMeshes.beam b (mast+Vec3(-0.2,4.1,0.)) (mast+Vec3(-3.9,2.5,2.6)) 0.26 bars
        ProceduralMeshes.beam b (mast+Vec3(-2.7,2.2,0.9)) (mast+Vec3(-3.5,4.4,2.9)) 0.15 steel
        let drive = AetherTrafficMeshes.driveWith deadDrive scorched b
        drive (Vec3(0.,0.,62.5)) 5.3
        /// Aufgerissenes Blech: glühender Rand, dahinter Schwarz.
        let gash (points: Vec3[]) (normal: Vec3) =
            let middle = Array.reduce (+) points / float points.Length
            let sheet k lift = points |> Array.map (fun p -> middle+(p-middle)*k+normal*lift)
            b.PolygonOutward(sheet 1.10 0.05,middle-normal,ember)
            b.PolygonOutward(sheet 1.00 0.08,middle-normal,scorched)
        for s in [| -1.; 1. |] do
            let x = s*12.6
            let engine =
                [| rib x 36. 2.3 -3.1 3.1; rib x 43. 5.1 -7.2 7.2
                   rib x 51. 5.1 -7.2 7.2; rib x 56. 4.2 -5.3 5.3 |]
            shell engine iron ironDark frame keel
            drive (Vec3(x,0.,60.)) 4.15
            for i = 0 to 3 do
                b.Box(Vec3(s*17.78,0.,44.+1.89*float i),Vec3(0.19,3.55,0.44),steel)
            // Vier Krallen haben die Verkleidung über beiden Triebwerken aufgeschlitzt.
            for i = 0 to 3 do
                let z = 43.6+1.85*float i
                gash [| Vec3(x-s*2.9,7.2,z); Vec3(x-s*2.6,7.2,z+0.55); Vec3(x+s*3.3,7.2,z+1.7); Vec3(x+s*3.5,7.2,z+1.1) |] Vec3.unitY
            for y in [| 0.9; 2.7 |] do
                gash [| Vec3(s*17.7,y,50.3); Vec3(s*17.7,y+0.55,50.2); Vec3(s*17.7,y+0.2,44.); Vec3(s*17.7,y-0.35,44.4) |] (Vec3.unitX*s)
            AetherTrafficMeshes.fleetShield b (Vec3(s*12.62,0.,-43.)) (-Vec3.unitZ*(s*2.55)) (Vec3.unitY*3.1) (Vec3.unitX*s)
        b.Box(Vec3(0.,-11.7,0.),Vec3(3.2,0.56,6.1),frame)
        b.Box(Vec3(0.,-12.58,0.),Vec3(1.86,0.42,0.64),alarm)
        b.Build()

    /// Sanitätsschiff Martha: Rumpf aus der zivilen Werft, dieselbe Schleuse wie am Transporter.
    let clinic () : MeshData =
        let b = MeshBuilder()
        CivicMeshes.martha b
        airlock b ivory (MeshColor.glow 0.78 0.05 0.035 0.30)
        b.Build()

    /// Abgerissene Platten und Streben rund um den Transporter. Deshalb kommt die Martha nicht näher heran.
    /// Frei bleiben die Seite mit der Schleuse und beide Flugwege.
    let debris () : MeshData =
        let b = MeshBuilder()
        let rng = Rng(2607)
        // Richtungen vom Transporter aus, nach Kestrel und zur Martha
        let lanes = [| Vec3(-0.2507,-0.2206,0.9426); Vec3(0.2416,0.0863,-0.9665) |]
        let blocked (p: Vec3) =
            let beside = p.X > -10. && abs p.Y < 75. && abs p.Z < 150.
            let onLane = lanes |> Array.exists (fun d ->
                let along = Vec3.dot p d
                along > 0. && Vec3.length (p-d*along) < 62.)
            beside || onLane || Vec3.distance p (Vec3(-62.,-84.,405.)) < 45.
        let mutable placed = 0
        while placed < 170 do
            let p = rng.UnitVector() * (78.+360.*sqrt (rng.NextFloat()))
            if not (blocked p) then
                placed <- placed+1
                let q = Quat.fromAxisAngle (rng.UnitVector()) (rng.Range(0.,6.28))
                let at x y z = p + Quat.rotateVec3 q (Vec3(x,y,z))
                let big = placed % 9 = 0
                let w, d = (if big then rng.Range(5.,9.) else rng.Range(0.7,4.2)), (if big then rng.Range(7.,13.) else rng.Range(1.1,5.4))
                let paint =
                    if placed % 11 = 0 then hazard elif placed % 4 = 0 then ironDark elif placed % 3 = 0 then steel else iron
                b.Slab([| at -w 0. -d; at (w*0.66) 0. (-d*0.78); at w 0. (d*0.9); at (-w*0.7) 0. d |],[| 0.30; 0.16; 0.21; 0.34 |],Quat.up q,paint)
                if big then
                    for k in [| -0.6; 0.; 0.6 |] do
                        ProceduralMeshes.beam b (at (-w*1.15) 0.5 (d*k)) (at (w*1.1) 0.5 (d*k+0.8)) 0.34 bars
                elif placed % 5 = 0 then ProceduralMeshes.beam b (at -w 0.2 -d) (at (w*1.6) 0.9 (d*1.4)) 0.16 bars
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

    /// Zwei gelbe Haltestangen vor dem Außenschott. Daran zieht sich Silex hinaus.
    let private grabBars (b: MeshBuilder) =
        let yellow = MeshColor.glow 0.93 0.56 0.030 0.10
        for s in [| -1.; 1. |] do
            let x, z = SilexFlight.barX, s*SilexFlight.barSide
            let top = sqrt (0.87*0.87-z*z)
            let round y radius =
                [| for i in 0 .. 15 -> let a = System.Math.PI*float i/8. in Vec3(x+radius*cos a,y,z+radius*sin a) |]
            b.Loft([| round -top SilexFlight.barRadius; round top SilexFlight.barRadius |],false,false,yellow)
            for e in [| -1.; 1. |] do
                // Schellen an den Enden, dahinter der Fuß an der Kammerwand
                b.Loft([| round (e*(top-0.150)) 0.0235; round (e*(top-0.115)) 0.0235 |],true,true,frame)
                b.Box(Vec3(x-0.012,e*(top-0.055),z),Vec3(0.036,0.058,0.030),steel)

    let private cabinHatch (b: MeshBuilder) side vented =
        let circle x = hoop (side*x)
        let outer, rim, mouth = circle 1.94 1.22, circle 2. 1.16, circle 2. 0.87
        let back = circle 1.81 0.87
        b.Loft([| circle 1.21 1.18; outer; rim |],false,false,steel)
        band b rim (circle 2. 0.96) (fun _ -> Vec3.zero)
            (fun i -> if i % 6 = 0 then light elif i % 3 = 0 then frame else orange)
        band b (circle 2. 0.96) mouth (fun _ -> Vec3.zero) (fun _ -> seal)
        if side > 0. then grabBars b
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
            // Weißes Kreuz auf Grün an den Stirnseiten und an der Unterseite.
            b.Box(Vec3(0.,0.,side*4.284),Vec3(0.65,0.95,0.042),aidGreen)
            b.Box(Vec3(0.,0.,side*4.34),Vec3(0.46,0.139,0.023),ivory)
            b.Box(Vec3(0.,0.,side*4.345),Vec3(0.139,0.46,0.026),ivory)
            b.Box(Vec3(0.,side*0.79,side*4.34),Vec3(0.42,0.046,0.019),light)
        b.Box(Vec3(0.,-1.397,0.),Vec3(0.81,0.031,0.93),aidGreen)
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
