namespace SpaceEngine

/// Umgebaute Zivilschiffe der Freien Terranischen Allianz. Meter, Bug -Z, oben +Y.
[<RequireQualifiedAccess>]
module FtaMeshes =
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private pair x y z = sides |> Array.map (fun s -> v (x*s) y z)
    let private drives x y z radius = pair x y z |> Array.map (fun p -> p,radius)
    let private stack x h z r = Array.append (drives x h z r) (drives x -h z r)
    let private rib = ProceduralMeshes.hullSection
    let private beam = ProceduralMeshes.beam
    let private shell = AetherTrafficMeshes.shell
    let private panel = AetherTrafficMeshes.panel
    let private ivory = MeshColor.rgb 0.455 0.402 0.31
    let private bone = MeshColor.rgb 0.315 0.27 0.205
    let private dull = MeshColor.rgb 0.165 0.142 0.117
    let private ochre = MeshColor.rgb 0.54 0.255 0.039
    let private rust = MeshColor.rgb 0.29 0.087 0.034
    let private blue = MeshColor.rgb 0.055 0.13 0.19
    let private black = MeshColor.rgb 0.032 0.031 0.033
    let private steel = MeshColor.metal 0.25 0.235 0.215
    let private glass = MeshColor.glass 0.017 0.048 0.063 0.046
    let private lamp = MeshColor.glow 1.0 0.51 0.115 0.96
    let private cold = MeshColor.glow 0.34 0.77 1.0 0.87
    let private hot = MeshColor.glow 1. 0.82 0.46 1.

    // Lackabplatzer und Rostfahnen liegen auf den Deckplatten. Die Positionen
    // hängen nur vom Spant ab und verbrauchen keinen Zufallswert der Spielwelt.
    let private scars (b: MeshBuilder) (a: Vec3[]) (c: Vec3[]) depth n =
        let run = c.[0]-a.[0]
        let normal = Vec3.normalize (v 0. run.Z -run.Y)
        let p t u =
            Vec3.lerp (Vec3.lerp a.[0] a.[1] u) (Vec3.lerp c.[0] c.[1] u) t
            + normal*(depth+0.026)
        let inside = p 0.5 0.5-normal
        let paint corners color = b.PolygonOutward(corners,inside,color)
        for i in 0..n-1 do
            let t f = (float i+f)/float n
            let u = 0.15+float ((i*11+abs (int a.[0].Z))%9)*0.073
            paint [|p (t 0.05) u;p (t 0.26) (u-0.017);p (t 0.85) (u+0.02);p (t 0.07) (u+0.075)|] rust
            paint [|p (t 0.05) (u+0.09);p (t 0.55) (u+0.095);p (t 0.09) (u+0.12)|] dull
            for edge in [0.09;0.89] do
                paint [|p (t 0.14) edge;p (t 0.82) edge;p (t 0.82) (edge+0.024);p (t 0.14) (edge+0.024)|] steel

    // Alte Werftplatten und einzelne rostige Reparaturbleche. Das Raster folgt den
    // Spanten, damit die Bleche auch auf verjüngten Rümpfen bündig sitzen.
    let private hull b x (profile: (float*float*float*float)[]) band =
        let sections = profile |> Array.map (fun (z,w,lo,hi) -> rib x z w lo hi)
        shell b sections dull steel black black
        for i in 1..sections.Length-1 do
            let a,c = sections.[i-1],sections.[i]
            let span = c.[0].Z-a.[0].Z
            let d = min 0.38 (span*0.036)
            let skin = panel b a c
            let n = 1+min 3 (int (span/14.))
            if span>1. then scars b a c d n
            for face in [0;1;2;6;7] do
                let color = if i=band then ochre elif face=0 then ivory elif face=2 || face=6 then dull else bone
                for j in 0..n-1 do
                    let l,r = (float j+0.01)/float n,(float j+0.99)/float n
                    let wear = (i*11+face*3+j*5)%13
                    let paint =
                        if i=band then ochre elif wear=0 then dull elif wear=1 || wear=6 then bone
                        elif wear=5 && face<>0 then ivory else color
                    skin face l r 0.01 0.99 d paint steel
                    if wear%4=0 && span>4. then
                        skin face (l+(r-l)*0.14) (l+(r-l)*0.55) 0.21 0.65 (d*1.3) (if wear=4 then rust else steel) black
                    if (face=1 || face=7) && span>3. then
                        let u = if face=1 then 0.72 else 0.18
                        skin face (l+(r-l)*0.07) (l+(r-l)*0.34) u (u+0.115) (d*1.27) rust dull
            for face in [3;5] do skin face 0.04 0.96 0.05 0.95 d dull black
            if span>9. then
                for face in [2;6] do
                    let u = if face=2 then 0.08 else 0.79
                    for j in 0..min 5 (int (span/4.)) do
                        let l = 0.1+float j*0.13
                        skin face l (l+0.066) u (u+0.13) (d*1.5) (if j%3=0 then cold else glass) black

    let private vertical x y z radius =
        ProceduralMeshes.ring(12,x,z,y,radius,radius) |> Array.map (fun p -> v p.X p.Z p.Y)

    // Eingefasste Lüfter mit geneigten Lamellen auf den flachen Wartungsdecks.
    let private vent (b: MeshBuilder) (p: Vec3) w l =
        let at x h z = p + v (x*w) (h*w) (z*l)
        b.Box(at 0. -0.12 0.,v w (0.21*w) l,steel)
        b.Box(at 0. 0.08 0.,v (0.87*w) (0.04*w) (0.91*l),black)
        for i in -2..2 do
            let z = float i*0.33
            let blade x = [|at x 0.12 (z-0.1);at x 0.26 (z+0.07);at x 0.12 (z+0.1)|]
            b.Loft([|blade -0.83;blade 0.83|],true,true,dull)

    let private barrel (b: MeshBuilder) (muzzle: Vec3) r length pitch =
        let axis = v 0. (-sin pitch) (cos pitch)
        let up = v 0. (cos pitch) (sin pitch)
        let ring dz w =
            let center = muzzle + axis*(dz*length)
            ProceduralMeshes.ring(8,0.,0.,0.,w*r,w*r)
            |> Array.map (fun p -> center + Vec3.unitX*p.X + up*p.Y)
        b.Loft([|ring 0. 1.;ring 0.13 1.;ring 0.16 0.68;ring 0.7 0.68;ring 0.71 1.1;ring 1. 1.1|],true,true,steel)
        b.PolygonOutward(ring -0.003 0.69,muzzle,black)

    let private tube b x y z r length = barrel b (v x y z) r length 0.

    let private turret (b: MeshBuilder) x y z k pitch =
        let k = k * ShipHardpoints.fleetTurretScale
        let level h w = vertical x (y+h*k) z (w*k)
        b.Loft([|level -0.7 3.8;level 0.78 4.;level 1.1 3.3|],true,true,black)
        let cap dz w hi = rib x (z+dz*k) (w*k) (y+0.86*k) (y+hi*k)
        shell b [|cap -2.6 2.45 3.;cap 0. 3. 4.;cap 3. 2.55 3.3|] dull bone steel black
        for s in sides do
            let breech = v (x+s*k) (y+2.*k) (z-2.*k)
            let muzzle = breech + v 0. (sin pitch) (-cos pitch)*(7.4*k)
            barrel b muzzle (0.51*k) (7.4*k) pitch
            b.Box(v (x+s*2.88*k) (y+2.25*k) z,v (0.21*k) (0.69*k) (1.3*k),black)
            b.Box(v (x+s*3.06*k) (y+2.25*k) z,v (0.17*k) (0.48*k) (0.88*k),steel)
        b.Box(v x (y+3.68*k) (z-0.8*k),v (0.82*k) (0.53*k) (0.74*k),black)
        b.Box(v x (y+3.83*k) (z-1.54*k),v (0.51*k) (0.17*k) (0.06*k),cold)

    let private gun b x y z k = turret b x y z k 0.

    // Gefasste Sichtfenster laufen um den zivilen Brückenaufbau herum.
    let private bridge (b: MeshBuilder) x y z k =
        let p dx h dz = v (x+dx*k) (y+h*k) (z+dz*k)
        let deck h w l =
            [|-0.68,-1.;0.68,-1.;1.,-0.58;1.,0.7;0.7,1.;-0.7,1.;-1.,0.7;-1.,-0.58|]
            |> Array.map (fun (a,c) -> p (a*w) h (c*l))
        let foot,low,high = deck -1. 8.3 8.,deck 3.8 6.8 6.3,deck 6.1 7.6 7.1
        b.Loft([|foot;low|],true,true,bone)
        b.Loft([|low;high|],false,false,glass)
        b.Loft([|deck 6.1 8. 7.4;deck 6.7 7.3 6.7|],true,true,ivory)
        for i in 0..7 do
            let j = (i+1)%8
            let wall u h = Vec3.lerp (Vec3.lerp foot.[i] foot.[j] u) (Vec3.lerp low.[i] low.[j] u) h
            beam b (wall 0. 0.82) (wall 1. 0.82) (0.105*k) steel
            if i%2=0 then
                let normal = Vec3.normalize (Vec3.cross (low.[i]-foot.[i]) (foot.[j]-foot.[i]))
                for u in [0.09;0.64] do
                    let plate = [|wall u 0.27;wall (u+0.27) 0.27;wall (u+0.27) 0.69;wall u 0.69|]
                    ProceduralMeshes.armorPanel b plate normal (0.16*k) dull steel
            for u in [0.;0.5] do
                beam b (Vec3.lerp low.[i] low.[j] u) (Vec3.lerp high.[i] high.[j] u) (0.16*k) dull
        b.Box(p 0. 7.3 2.,v (2.*k) k (2.*k),dull)
        beam b (p 0. 7. 2.) (p 0. 15. 2.) (k*0.22) steel
        beam b (p -3. 11. 2.) (p 3. 11. 2.) (k*0.21) steel
        b.Box(p 0. 15. 2.,v (0.23*k) (0.31*k) (0.23*k),lamp)
        for s in sides do
            vent b (p (s*4.8) 6.72 1.8) (k*1.1) (k*2.4)
            beam b (p (s*2.8) 10.8 2.) (p (s*2.8) 12.5 2.) (k*0.105) steel
            beam b (p (s*6.4) 1.2 -5.9) (p (s*7.9) 1.2 -2.6) (k*0.27) ochre
        b.Box(p 0. 12.9 2.,v (1.65*k) (0.34*k) (0.37*k),bone)

    let private dish (b: MeshBuilder) x y z r =
        let p dx h dz = v (x+r*dx) (y+r*h) (z+r*dz)
        let ring d w =
            ProceduralMeshes.ring(16,0.,0.,d,w,w)
            |> Array.map (fun q -> p q.X (1.25+q.Y*0.82-q.Z*0.57) (q.Y*0.57+q.Z*0.82))
        let lip,hub = ring -0.32 1.,ring 0. 0.22
        beam b (p 0. -0.12 0.) (p 0. 1.28 0.) (0.12*r) steel
        b.Loft([|lip;hub|],false,true,dull)
        let pin = p 0. 1.81 -0.82
        for i in 0..15 do
            let j = (i+1)%16
            b.PolygonOutward([|lip.[i];lip.[j];hub.[j];hub.[i]|],p 0. 0. 2.,if i%3=0 then bone else ivory)
            if i%4=0 then beam b lip.[i] pin (r*0.021) steel
        b.Box(pin,v (r*0.078) (r*0.078) (r*0.09),cold)

    // Vierfachtriebwerke der alten Frachter und einzelne Gondeln der kleineren Umbauten.
    // Austrittsring, Flamme und Licht benutzen denselben Befestigungspunkt.
    let private finish (b: MeshBuilder) (engines: (Vec3*float)[]) (lights: Vec3[]) size =
        for socket,r in engines do
            let ring d w = ProceduralMeshes.ring(12,socket.X,socket.Y,socket.Z+d*r,w*r,w*r)
            let segment z0 w0 z1 w1 color =
                b.Loft([|ring z0 w0;ring z1 w1|],false,false,color)
            segment -5.8 1.06 -5.62 1.26 steel
            segment -5.62 1.26 -4.92 1.26 ochre
            segment -4.92 1.26 -3.58 1.26 ivory
            segment -3.58 1.26 -3.47 1.27 steel
            segment -3.47 1.27 -2.25 1.26 bone
            segment -2.25 1.26 -1.93 1.14 dull
            segment -1.93 1.14 -1.5 0.96 black
            segment -1.5 0.96 -0.45 1.08 steel
            segment -0.45 1.08 0. 1. black
            let back = socket-Vec3.unitZ*r
            b.PolygonOutward(ring -5.8 1.06,socket,black)
            b.PolygonOutward(ring -5.83 0.77,socket,steel)
            b.PolygonOutward(ring -5.84 0.47,socket,black)
            b.PolygonOutward(ring 0. 1.,back,steel)
            b.PolygonOutward(ring 0.008 0.82,back,lamp)
            b.PolygonOutward(ring 0.016 0.55,back,hot)
            // Je ein Hitzeschild pro Düsenfacette. Die Fugen folgen dem Konus.
            let a,c = ring -4.6 1.26,ring -3.79 1.26
            let neck,lip = ring -1.47 0.964,ring -0.55 1.069
            for i in 0..11 do
                let j = (i+1)%12
                let plate (start: Vec3[]) (stop: Vec3[]) depth paint =
                    let normal = Vec3.normalize (Vec3.cross (start.[j]-start.[i]) (stop.[i]-start.[i]))
                    ProceduralMeshes.armorPanel b [|start.[i];start.[j];stop.[j];stop.[i]|] normal
                                                  (r*depth) paint steel
                plate neck lip 0.073 (if i%3=0 then steel else black)
                if i%3=0 then plate a c 0.045 (if i=3 then rust else dull)
        for p in lights do
            b.Box(p,v size size (size*1.75),lamp)
        b.Build()

    /// Offenes Stahlfachwerk zwischen Arbeitskopf und Maschinenhaus.
    let private truss (b: MeshBuilder) x z0 z1 w h n =
        let at i s t = v (x+s*w) (t*h) (z0+(z1-z0)*float i/float n)
        let d = w*0.072
        for s in sides do
            for t in sides do beam b (at 0 s t) (at n s t) d steel
            // Versorgungsleitungen sitzen innen am Fachwerk, mit Schellen an den Spanten.
            for h in [-0.18;0.18] do
                beam b (at 0 (s*0.74) h) (at n (s*0.74) h) d (if h>0. then rust else steel)
            for i in 1..n-1 do
                beam b (at i (s*0.74) 0.26) (at i (s*0.74) -0.26) (d*1.35) bone
                beam b (at i (s*0.74) 0.) (at i s 0.) d dull
            for i in 0..n-1 do
                let a = if i%2=0 then 1. else -1.
                beam b (at i s a) (at (i+1) s -a) d ochre
                beam b (at i a s) (at (i+1) -a s) d dull
                beam b (at i s 1.) (at i s -1.) (d*0.78) steel

    let private crate (b: MeshBuilder) (p: Vec3) w h l paint =
        b.Box(p,v w h l,paint)
        for s in sides do
            for t in sides do
                b.Box(p+v (s*w) (t*h) 0.,v (w*0.045) (h*0.08) l,steel)
            for i in -3..3 do
                b.Box(p+v (s*w) 0. (float i*l*0.25),v (w*0.035) h (l*0.035),dull)

    let private crane (b: MeshBuilder) s z =
        let p x y dz = v (s*x) y (z+dz)
        let pivot h r = vertical (s*14.) h z r
        b.Loft([|pivot 16.4 5.2;pivot 18.6 5.2;pivot 19.2 4.6|],true,true,steel)
        b.Box(p 14. 21. 0.,v 4. 2. 4.,ochre)
        b.Box(p 13. 24. 1.,v 2.5 1.4 2.,dull)
        b.Box(p 13. 24. -1.,v 2.1 0.88 0.2,glass)
        beam b (p 14. 24. 2.) (p 14. 30. 2.) 0.42 steel
        beam b (p 14. 30. 2.) (p 31. 36.5 -27.) 0.15 black
        for t in sides do
            let boom f h = p (14.+f*17.) (20.+f*15.+h) (t*1.35-27.*f)
            beam b (boom 0. 0.) (boom 1. 0.) 0.51 ochre
            beam b (boom 0. 4.) (boom 1. 1.5) 0.38 steel
            for i in 0..5 do
                let t = float i/6.
                let a = if i%2=0 then 1. else 0.
                beam b (boom t (a*(4.-2.5*t))) (boom (t+1./6.) ((1.-a)*(3.58-2.5*t))) 0.23 ochre
        beam b (p 31. 36. -28.5) (p 31. 36. -25.5) 0.65 dull
        for t in sides do
            beam b (p 31. 36. (-27.+t)) (p 31. 24. (-27.+t*0.5)) 0.12 steel
        b.Box(p 31. 23. -27.,v 0.8 1.2 0.8,ochre)
        beam b (p 29. 21.8 -27.) (p 33. 21.8 -27.) 0.34 dull

    /// Palladium: Die Erzmulden blieben als offene Startbuchten erhalten.
    let palladiumDrives = stack 35. 12.5 140. 9.2
    let palladiumLights = pair 46.7 12.5 98.
    let palladium () =
        let b = MeshBuilder()
        hull b 0. [|-146.,11.,-11.,8.;-133.,18.,-16.,12.;-124.,20.,-18.,14.
                    -94.,26.,-20.,17.;-78.,27.,-18.,16.|] 2
        hull b 0. [|47.,27.,-18.,16.;67.,29.,-20.,20.;91.,29.,-20.,20.;128.,23.,-17.,16.|] 2
        b.Box(v 0. 0. -15.,v 11. 13. 65.,black)
        b.Box(v 0. -12. -15.,v 29. 2. 64.,dull)
        b.Box(v 0. 13. -15.,v 10. 2. 64.,steel)
        for i in 0..3 do
            let z = -78.+42.*float i
            let arch dz = rib 0. (z+dz) 31. -15. 17.
            shell b [|arch -2.6;arch 2.6|] ivory bone bone steel
            b.Box(v 0. 17. z,v 20. 0.4 2.,dull)
        for s in sides do
            let p x y z = v (s*x) y z
            beam b (p 19. 15. -78.) (p 19. 15. 48.) 1.2 ivory
            beam b (p 11. 15. -78.) (p 11. 15. 48.) 0.78 dull
            beam b (p 20. 18.8 -78.) (p 20. 18.8 48.) 0.22 ochre
            for i in 0..15 do
                let z = -78.+float i*8.4
                beam b (p 19.5 15.8 z) (p 20. 18.8 z) 0.19 steel
            for i in 0..2 do
                let z = -57.+float i*42.
                b.Box(p 11.4 0. z,v 0.42 10. 18.,steel)
                b.Box(p 13. 10. z,v 1. 0.48 14.,cold)
                b.Box(p 24. -9.9 z,v 9. 0.48 17.,ochre)
                // Schräg markierte Ladekanten und einzeln eingefasste Buchtleuchten.
                b.Box(p 32.8 -10.52 z,v 0.42 1.1 17.,black)
                for j in -5..5 do
                    let t = z+float j*2.9
                    let stripe y dz = p 33.24 y (t+dz)
                    b.PolygonOutward([|stripe -11.48 -1.2;stripe -9.56 0.;stripe -9.56 1.2;stripe -11.48 0.|],
                                     p 32. -10.52 t,ochre)
                for d in [-12.;0.;12.] do
                    b.Box(p 19. 13.6 (z+d),v 1.5 0.78 2.8,black)
                    b.Box(p 20.5 13.51 (z+d),v 0.12 0.37 2.24,hot)
                for d in [-12.;12.] do
                    beam b (p 13. -9.4 (z+d)) (p 33. -9.4 (z+d)) 0.25 hot
                crate b (p 17. -19. z) 10. 5.3 16. [|ochre;blue;rust|].[i]
                if i<>1 then crate b (p 19. -3.4 z) 7. 5.9 11. (if i=0 then rust else blue)
            crane b s (if s<0. then -78. else 48.)
            b.Box(p 6. 0. -146.,v 3. 7. 0.24,black)
            b.Box(p 24. -1. -100.,v 1. 5. 8.,steel)
            vent b (p 10. 17.12 -105.) 4.1 6.4
            for i in 0..4 do b.Box(p 10. (-6.+float i*2.7) -146.,v 2. 0.51 0.91,steel)
        bridge b 0. 20. 78. 1.85
        finish b palladiumDrives palladiumLights 0.37

    let private dome (b: MeshBuilder) x y z r =
        let ring h w = vertical x (y+h*r) z (r*w)
        b.Loft([|ring -0.15 1.13;ring 0.12 1.05|],true,true,steel)
        let rings = [|ring 0.12 1.;ring 0.53 0.81;ring 0.79 0.47;ring 0.89 0.12|]
        b.Loft(rings,false,true,glass)
        for i in 0..2..10 do
            for a,c in Array.pairwise rings do beam b a.[i] c.[i] (0.023*r) steel

    // Gepanzerter Leitstand zwischen Observatorium und Brücke. Die seitlichen
    // Abdeckungen steigen mit dem Deck an und schirmen die Kühlkanäle ab.
    let private commandDeck (b: MeshBuilder) =
        let r = rib 0.
        shell b [|r 9. 9. 19. 22.8;r 17. 16. 16. 26.;r 45. 16. 15. 26.;r 57. 12. 18. 23.|]
                bone ivory dull black
        // 18° Rohrerhöhung halten die Schusslinie oberhalb der Glaskuppel.
        turret b 0. 26. 26. 1.53 (System.Math.PI/10.)
        vent b (v 0. 26.1 39.) 5.2 4.7
        for s in sides do
            let p x y z = v (s*x) y z
            let cheek = rib (s*15.3)
            let a,c = cheek 20. 5. 18. 27.5,cheek 44. 5. 15. 27.5
            shell b [|cheek 12. 3. 19. 22.;a;c;cheek 52. 3. 19. 23.|] dull bone steel black
            let face = if s>0. then 2 else 6
            for i in 0..3 do
                let t = float i*0.25
                panel b a c face (t+0.01) (t+0.24) 0.08 0.92 0.52 (if i=1 then ochre else ivory) dull
            vent b (p 15.3 27.6 32.) 2.85 9.4
            beam b (p 9.2 26.15 18.) (p 9.2 26.15 44.) 0.43 ochre
            for z in [19.;30.;43.] do b.Box(p 9.2 26.31 z,v 0.78 0.58 0.46,steel)
            b.Box(p 6.8 23.65 13.2,v 1.68 0.46 0.78,black)
            b.Box(p 6.8 23.76 12.38,v 1.24 0.2 0.1,lamp)

    /// Osmium: Observatorium und seitliche Labore mit verstärkten Druckringen.
    let osmiumDrives = stack 35. 13. 148. 9.7
    let osmiumLights = pair 47.3 13. 106.
    let osmium () =
        let b = MeshBuilder()
        hull b 0. [|-149.,8.,-6.,4.;-135.,16.,-12.,10.;-120.,20.,-15.,14.;-108.,22.,-16.,15.
                    -76.,26.,-19.,19.;-55.,29.,-22.,22.;5.,31.,-22.,22.;42.,28.,-19.,17.
                    62.,30.,-20.,23.;90.,29.,-20.,23.;131.,22.,-17.,16.|] 3
        shell b [|rib 0. -142. 10. 3. 7.8;rib 0. -131. 15. 8. 13.;rib 0. -121. 14. 9. 14.3|] glass glass glass steel
        for s in [-1.;-0.34;0.34;1.] do
            beam b (v (s*7.4) 7.83 -142.) (v (s*11.1) 13.04 -131.) 0.36 ivory
        beam b (v -11.2 13.05 -131.) (v 11.2 13.05 -131.) 0.41 bone
        beam b (v 0. 0. -148.) (v 0. 0. -162.) 0.47 steel
        gun b 0. 19. -80. 1.74
        dish b 0. 22. -48. 10.9
        dome b 0. 22. -7. 14.6
        commandDeck b
        bridge b 0. 23. 74. 2.3
        dish b 0. 38. 64. 4.7
        for s in sides do
            let p x y z = v (s*x) y z
            let rim d r = vertical 26. (s*d) 0. r |> Array.map (fun a -> v a.Y a.Z a.X)
            b.Loft([|rim 20. 16.;rim 33. 16.;rim 37. 13.|],true,true,steel)
            let port,glassEdge,hub = rim 36.9 12.,rim 40. 10.,rim 42. 5.
            b.Loft([|port;glassEdge;hub|],false,true,glass)
            let baseRing,locks = rim 32. 16.35,rim 37. 13.6
            for i in 0..11 do
                beam b baseRing.[i] locks.[i] 0.92 (if i%3=0 then ochre else bone)
                beam b locks.[i] locks.[(i+1)%12] 0.68 black
                if i%2=0 then
                    beam b port.[i] glassEdge.[i] 0.37 steel
                    beam b glassEdge.[i] hub.[i] 0.37 steel
                    beam b hub.[i] hub.[(i+2)%12] 0.34 steel
            for i in 0..2 do
                let z = -44.+float i*17.
                dome b (s*24.) 17. z 5.8
            let belt = rib (s*30.4)
            shell b [|belt -48. 1.5 -8. -5.;belt -43. 3. -11. -2.;belt 1. 3. -11. -2.
                      belt 8. 1. -8. -5.|] steel dull black steel
            for i in 0..4 do
                let z = -38.5 + float i*8.6
                b.Box(p 33.45 -6.5 z,v 0.53 2.7 3.96,bone)
                b.Box(p 34. -5.3 z,v 0.17 0.41 2.65,dull)
            vent b (p 15.8 22.46 -31.) 2.5 9.
            for z in [-88.;-53.] do
                b.Box(p 25. 0. z,v 4. 4. 6.,dull)
                tube b (s*28.) 0. (z-17.) 1.05 14.
            tube b (s*10.) -14. -142. 1.5 29.
        finish b osmiumDrives osmiumLights 0.38

    /// Wolfram: stumpfer Brechkopf mit mehrlagiger Rammpanzerung.
    let wolframDrives = stack 23. 8.5 95. 6.35
    let wolframLights = pair 31. 8.5 67.
    let wolfram () =
        let b = MeshBuilder()
        hull b 0. [|-93.,16.,-12.,10.;-72.,23.,-16.,16.;-57.,25.,-17.,19.
                    -23.,25.,-17.,19.;-15.,21.,-15.,16.|] 4
        hull b 0. [|33.,19.,-13.,12.;48.,23.,-16.,16.;83.,16.,-11.,10.|] 1
        truss b 0. -17. 36. 16. 12. 4
        b.Box(v 0. 0. 10.,v 6. 5. 29.,black)
        let jaw z w h = rib 0. z w -h h
        b.Loft([|jaw -101. 12. 9.;jaw -98. 16. 13.;jaw -91. 17. 14.|],true,true,steel)
        b.Loft([|jaw -95. 17. 14.;jaw -91. 18. 15.|],false,false,rust)
        for s in sides do
            let p x y z = v (s*x) y z
            for y in [-7.;0.;7.] do
                b.Box(p 7. y -101.,v 4.6 2.85 0.5,dull)
                for x in [4.;7.;10.] do b.Box(p x y -101.5,v 0.78 2.34 0.12,steel)
            vent b (p 14.1 19.49 -39.) 3.15 10.
            // Doppelte Stoßdämpfer hinter dem Brechkopf.
            for y in [-3.6;3.6] do
                beam b (p 15.5 y -94.) (p 23. y -70.) 1.24 steel
                beam b (p 19.6 y -81.) (p 24.3 y -65.) 1.89 dull
                beam b (p 20.2 y -79.) (p 20.8 y -77.) 2.03 ochre
            b.Box(v (s*25.) 0. -41.,v 3. 5. 6.,steel)
            for h in [-1.4;1.4] do tube b (s*27.) h -69. 1.1 24.
        gun b 0. 19.4 -38. 2.65
        bridge b 0. 15. 54. 1.38
        finish b wolframDrives wolframLights 0.34

    /// Iridium: geteiltes Schleppgeschirr, Seiltrommel und seitlich montierte Tanks.
    let iridiumDrives = stack 15.5 6. 66. 4.45
    let iridiumLights = pair 21.1 6. 48.
    let iridium () =
        let b = MeshBuilder()
        hull b 0. [|-42.,14.,-9.,9.;-19.,18.,-11.,11.;-10.,18.,-11.,11.;9.,15.,-9.,10.|] 2
        truss b 0. 7. 33. 12. 8. 3
        hull b 0. [|29.,13.,-9.,9.;41.,16.,-11.,11.;58.,11.,-9.,8.|] 0
        for s in sides do
            hull b (s*10.) [|-69.,4.,-5.,5.;-61.,7.,-8.,8.;-47.,8.,-9.,9.;-28.,7.,-9.,9.|] 2
            gun b (s*10.) 9. -46. 1.18
            let tank z r = ProceduralMeshes.ring(10,s*18.,-1.,z,r,r)
            b.Loft([|tank -18. 1.9;tank -16. 3.2;tank 1. 3.2;tank 3. 1.7|],true,true,ochre)
            for z in [-14.;-2.] do b.Loft([|tank z 3.4;tank (z+1.3) 3.4|],false,false,steel)
            let p x y z = v (s*x) y z
            beam b (p 18. 1.8 -16.) (p 18. 3.7 -14.) 0.38 steel
            beam b (p 18. 3.7 -14.) (p 18. 3.7 2.) 0.38 rust
            beam b (p 18. 3.7 2.) (p 15. 3.7 5.) 0.38 steel
            for z in [-13.4;-1.4] do b.Box(p 18. 3.1 z,v 0.59 1.21 0.53,steel)
            vent b (p 10. 8.98 -55.8) 2.4 3.55
            tube b (s*16.) -5. -62. 0.9 19.
        let drum x r = vertical -56. x 0. r |> Array.map (fun p -> v p.Y p.Z p.X)
        b.Loft([|drum -4. 6.;drum 4. 6.|],true,true,black)
        for i in -3..3 do b.Loft([|drum (float i) 6.25;drum (float i+0.52) 6.25|],false,false,steel)
        for s in sides do
            b.Loft([|drum (s*2.25) 7.4;drum (s*3.) 7.4|],true,true,ochre)
            beam b (v (s*1.45) 5.8 -57.) (v (s*1.45) 9.8 -39.) 0.24 black
            b.Box(v (s*1.45) 9.6 -39.,v 0.77 1. 1.6,steel)
        bridge b 0. 10. -3. 1.18
        dish b 0. 17.9 -6. 2.25
        finish b iridiumDrives iridiumLights 0.27

    let private cockpit (b: MeshBuilder) (outline: Vec3[][]) width =
        shell b outline glass glass glass black
        for a,c in Array.pairwise outline do
            for i in [0;1;2;7] do beam b a.[i] c.[i] width bone
        for r in outline do
            for i in [7;0;1] do beam b r.[i] r.[(i+1)%8] width steel

    /// Die ehemaligen Grenzkuriere tragen noch die breiten Kühllufteinlässe.
    let rhodiumDrives = drives 7. 0. 22. 2.45
    let rhodiumLights = pair 14. 0. 13.
    let rhodium () =
        let b = MeshBuilder()
        hull b 0. [|-24.,1.4,-1.7,-0.5;-20.,2.8,-2.3,1.;-17.,3.4,-2.8,1.9
                    -9.,4.7,-3.3,3.2;1.,6.,-4.,4.;11.,5.,-3.1,3.4;18.,3.,-2.,2.|] 2
        let r = rib 0.
        cockpit b [|r -22. 1.5 -0.5 0.52;r -17. 2.4 1. 2.55;r -11. 2.8 2. 4.;r -7. 2.8 2. 4.2|] 0.13
        shell b [|r -6. 2.5 2. 3.8;r -2. 3.1 3. 6.2;r 7. 2.9 2. 5.3|] ivory bone dull steel
        dish b 0. 5.8 1.8 2.1
        for s in sides do
            let p x y z = v (s*x) y z
            let intake = rib (s*8.)
            shell b [|intake -0.5 3. -3. 3.;intake 1.2 3.25 -3.2 3.2;intake 7. 3. -3. 3.|] ivory bone black steel
            for y in [-1.6;-0.8;0.;0.8;1.6] do b.Box(p 8. y -0.54,v 2.4 0.1 0.19,steel)
            for x in [5.47;10.53] do b.Box(p x 0. -0.53,v 0.21 2.02 0.27,bone)
            b.Box(p 8. -2.44 -0.6,v 2.28 0.4 0.25,steel)
            b.Box(p 8. 2.49 -0.6,v 2.28 0.46 0.25,ochre)
            vent b (p 8. 3.21 3.21) 1.48 1.8
            b.Box(p 11.03 0.31 3.16,v 0.38 0.98 1.86,dull)
            b.Box(p 11.39 0.31 3.16,v 0.14 0.62 1.52,ivory)
            b.Box(p 11.41 0.31 1.62,v 0.13 0.3 0.08,cold)
            beam b (p 2.1 5.18 4.9) (p 2.2 7.5 6.32) 0.1 steel
            b.Slab([|p 5. 0. 2.;p 14. 0. 12.;p 14. 0. 14.;p 5. 0. 12.|],
                   [|0.56;0.17;0.17;0.56|],Vec3.unitY,bone)
            beam b (p 10.6 0.22 8.21) (p 13.95 0.16 12.) 0.15 ochre
            tube b (s*3.86) -1.6 -18. 0.46 13.
            tube b (s*0.8) -2.1 -23.8 0.34 6.
        finish b rhodiumDrives rhodiumLights 0.21

    let private wing (b: MeshBuilder) s root tip front rear span =
        let at t u =
            let z = front+(rear-span-front)*t
            v (s*(root+(tip-root)*t)) 0. (z+(rear-z)*u)
        let point t u = at t u + Vec3.unitY*(0.25-0.18*t)
        b.Slab([|at 0. 0.;at 1. 0.;at 1. 1.;at 0. 1.|],[|0.25;0.07;0.07;0.25|],Vec3.unitY,steel)
        let patch a c l r paint =
            let outline = [|point a l;point c l;point c r;point a r|]
            ProceduralMeshes.armorPanel b outline Vec3.unitY 0.047 paint dull
        patch 0. 0.76 0. 0.1 bone
        patch 0. 0.36 0.11 0.76 ivory
        patch 0.37 0.76 0.11 0.76 ivory
        patch 0.78 0.9 0. 1. ochre
        patch 0.91 1. 0. 1. bone
        patch 0.05 0.46 0.78 1. dull
        patch 0.47 0.75 0.78 1. bone
        // Wartungsklappe und Markierungen folgen der Verjüngung der Tragfläche.
        let surface t u = point t u + Vec3.unitY*0.049
        let mark a c l r paint =
            b.PolygonOutward([|surface a l;surface c l;surface c r;surface a r|],at a l,paint)
        mark 0.4 0.55 0.29 0.66 steel
        mark 0.65 0.68 0.16 0.72 rust
        for i in 0..3 do
            let u = 0.34+float i*0.08
            beam b (surface 0.42 u) (surface 0.53 u) 0.035 black
        for t in [0.34;0.51;0.69] do
            beam b (surface t 0.71) (surface t 0.86) 0.052 steel
        beam b (at 0. 0.) (at 1. 0.) 0.084 ochre

    let private rocket (b: MeshBuilder) x z =
        let ring dz r = ProceduralMeshes.ring(8,x,-0.61,z+dz,r,r)
        b.Box(v x -0.35 z,v 0.08 0.29 0.54,steel)
        b.Loft([|ring -1.25 0.03;ring -0.84 0.158|],true,false,rust)
        b.Loft([|ring -0.84 0.158;ring 0.97 0.158|],false,true,bone)
        b.Loft([|ring -0.54 0.164;ring -0.43 0.164|],false,false,ochre)
        b.PolygonOutward(ring 0.98 0.12,v x -0.61 z,black)
        b.Box(v x -0.61 (z+0.69),v 0.28 0.044 0.19,steel)

    let private fin (b: MeshBuilder) (p: Vec3) s k =
        let pt y z = p+v (s*y*0.44) y z*k
        b.Slab([|pt 0. 0.;pt 1.7 1.67;pt 1.7 2.3;pt 0. 2.65|],
               [|0.18*k;0.065*k;0.065*k;0.18*k|],Vec3.unitX,bone)
        beam b (pt 1.7 1.67) (pt 1.7 2.3) (0.095*k) ochre

    /// Niob: großer, hoch verglaster Wartungsbug, sechs Außenlasten und Zusatzaggregate.
    let niobDrives = drives 2.05 0.10 7.2 0.87
    let niobLights = pair 6.87 0. 3.52
    let niob () =
        let b = MeshBuilder()
        hull b 0. [|-6.8,0.64,-0.89,0.;-5.8,0.89,-1.04,0.37;-3.,1.36,-1.28,1.
                    0.,1.74,-1.28,1.31;3.5,1.64,-0.89,1.2;6.,1.,-0.49,0.49|] 1
        let r = rib 0.
        cockpit b [|r -6.54 0.57 -0.15 0.23;r -5.31 0.93 0.16 1.2;r -3.51 1.04 0.57 1.92;
                     r -1.52 0.87 0.92 1.91;r -0.41 0.67 1.08 1.35|] 0.057
        for s in sides do
            let p x y z = v (s*x) y z
            wing b s 0.97 6.87 -3.1 4.45 1.78
            for x in [3.53;4.35;5.24] do rocket b (s*x) (0.75+(x-3.53)*0.82)
            tube b (s*0.47) -0.82 -7.51 0.14 2.48
            tube b (s*6.86) 0. 1.21 0.13 3.5
            let pod dz w = ProceduralMeshes.ring(10,s*1.98,0.94,dz,w,w)
            b.Loft([|pod -1.92 0.47;pod -1.63 0.57;pod 1.91 0.53;pod 2.6 0.37|],true,true,dull)
            b.Loft([|pod -1.5 0.58;pod -1.22 0.58|],false,false,rust)
            b.PolygonOutward(pod -1.94 0.37,p 1.98 0.94 0.,black)
            b.PolygonOutward(pod -1.95 0.16,p 1.98 0.94 0.,steel)
            for z in [-0.88;0.96] do
                b.Loft([|pod z 0.59;pod (z+0.12) 0.59|],false,false,steel)
            beam b (p 1.98 1.49 -0.87) (p 1.98 1.49 1.) 0.08 bone
            fin b (p 2.1 0.82 3.37) s 1.
        vent b (v 0. 1.34 1.3) 0.72 1.35
        finish b niobDrives niobLights 0.083

    /// Beryllium: flacher, umgerüsteter Erkundungsgleiter der Allianz.
    let berylliumDrives = drives 1.71 0.31 5.63 0.71
    let berylliumLights = pair 5.68 0. 3.38
    let beryllium () =
        let b = MeshBuilder()
        hull b 0. [|-6.,0.22,-0.44,-0.13;-5.14,0.57,-0.6,0.11;-4.46,0.75,-0.64,0.22
                    -1.,1.19,-0.86,0.79;2.,1.28,-0.7,0.86;4.81,0.79,-0.37,0.44|] 2
        let r = rib 0.
        cockpit b [|r -4.85 0.46 -0.09 0.26;r -3.38 0.67 0.08 0.94;r -1.67 0.79 0.34 1.41;
                     r -0.34 0.71 0.63 1.24;r 0.44 0.46 0.8 0.9|] 0.038
        for s in sides do
            let p x y z = v (s*x) y z
            wing b s 0.62 5.68 -1.94 4.02 1.25
            rocket b (s*3.53) 1.81
            tube b (s*0.6) -0.38 -5.8 0.105 2.5
            fin b (p 1.64 0.72 2.3) s 0.82
            beam b (p 2.34 0.46 1.89) (p 4.25 0.48 3.03) 0.079 steel
            beam b (p 4.25 0.15 3.03) (p 4.25 0.5 3.03) 0.095 dull
            let sensor = rib (s*1.41)
            shell b [|sensor -1.06 0.18 0.01 0.34;sensor -0.57 0.34 0. 0.55
                      sensor 1.79 0.31 0. 0.53|] bone ochre black steel
            b.Box(p 1.41 0.2 -1.07,v 0.1 0.054 0.018,cold)
        vent b (v 0. 0.92 1.41) 0.51 0.71
        finish b berylliumDrives berylliumLights 0.075

    /// Tantal: zwei beweglich gelagerte Greifzangen, Werkzeugarm und blaue Suchoptik.
    let tantalDrives = drives 1.12 0. 1.84 0.315
    let tantalLights = pair 1.56 0. 0.86
    let tantal () =
        let b = MeshBuilder()
        hull b 0. [|-1.02,0.61,-0.31,0.42;-0.67,0.84,-0.54,0.74;0.3,0.86,-0.52,0.74;1.29,0.64,-0.41,0.58|] 1
        b.Box(v 0. 0.04 -1.03,v 0.48 0.25 0.044,black)
        b.Box(v 0. -0.53 -0.52,v 0.31 0.22 0.43,steel)
        let lens z r = ProceduralMeshes.ring(12,0.,-0.55,z,r,r)
        b.Loft([|lens -1.34 0.18;lens -1.11 0.23;lens -0.82 0.23|],true,true,steel)
        b.PolygonOutward(lens -1.35 0.157,Vec3.zero,black)
        b.Loft([|lens -1.35 0.126;lens -1.398 0.097|],false,false,glass)
        b.PolygonOutward(lens -1.398 0.097,Vec3.zero,cold)
        vent b (v 0. 0.78 -0.28) 0.4 0.27
        beam b (v 0. 0.67 0.23) (v 0. 1.63 0.47) 0.028 steel
        b.Box(v 0. 0.82 0.26,v 0.11 0.12 0.14,ochre)
        b.Box(v 0. 1.63 0.47,v 0.038 0.046 0.038,lamp)
        for s in sides do
            let p x y z = v (s*x) y z
            b.Box(p 1.21 0. 0.57,v 0.39 0.47 0.65,bone)
            for i in -2..2 do b.Box(p 1.21 (float i*0.13) -0.084,v 0.29 0.039 0.064,steel)
            b.Box(p 1.21 0.48 0.57,v 0.28 0.047 0.53,steel)
            for z in [0.23;0.57;0.91] do b.Box(p 1.21 0.53 z,v 0.25 0.046 0.12,ivory)
            b.Box(p 0.31 0.1 -1.08,v 0.065 0.065 0.03,lamp)
            let shoulder,elbow,wrist = p 0.78 0. -0.61,p 1.36 -0.32 -0.92,p 1.08 -0.67 -1.8
            for j in [shoulder;elbow;wrist] do
                let pin h r = vertical j.X (j.Y+h) j.Z r
                b.Loft([|pin -0.14 0.17;pin 0.14 0.17|],true,true,dull)
                b.Loft([|pin 0.14 0.14;pin 0.17 0.1|],false,true,steel)
                b.PolygonOutward(pin 0.174 0.061,j,black)
            beam b shoulder elbow 0.114 dull
            beam b elbow wrist 0.116 ochre
            let piston t = Vec3.lerp elbow wrist t + p 0.113 0.066 -0.028
            beam b (piston 0.) (piston 0.56) 0.052 black
            beam b (piston 0.56) (piston 1.) 0.033 steel
            for t in sides do
                let knuckle = p (1.08+t*0.23) -0.73 -2.13
                beam b wrist knuckle 0.071 steel
                beam b knuckle (p (1.08+t*0.13) -0.73 -2.38) 0.063 dull
        finish b tantalDrives tantalLights 0.067
