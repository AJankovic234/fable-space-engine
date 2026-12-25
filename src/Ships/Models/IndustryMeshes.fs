namespace SpaceEngine

open System

/// Zivile Industrieschiffe des Gürtels. Meter, Bug -Z, oben +Y. Die Längen folgen den
/// umgebauten FTA-Rümpfen: Der Erzfrachter »Hephaistos« ist die Schwesterklasse der
/// Palladium-Vorlage, die Raffinerie »Vulcanus« bleibt knapp unter dem Flaggschiff Osmium,
/// der Schubschlepper »Kraken« ist kleiner als der zum Geleitzerstörer umgebaute Iridium,
/// und die Wartungsdrohne »Mantis-IV« liegt zwischen Tantal und Beryllium.
/// Die Bauweise ist dieselbe wie bei den FTA-Umbauten: Blechraster mit Wartungsklappen,
/// Rostfahnen, Fensterbänder, gestufte Gondeln mit Hitzeschilden und gefasste Brückenhäuser.
/// Statt der ockerfarbenen FTA-Streifen trägt jede Klasse ihren eigenen Reedereianstrich.
[<RequireQualifiedAccess>]
module IndustryMeshes =
    let private v x y z = Vec3(x,y,z)
    let private sides = [| -1.0; 1.0 |]
    let private beam = ProceduralMeshes.beam
    let private rib = ProceduralMeshes.hullSection
    let private shell = AetherTrafficMeshes.shell
    let private panel = AetherTrafficMeshes.panel
    let private steel = MeshColor.rgb 0.105 0.12 0.13
    let private black = MeshColor.rgb 0.032 0.031 0.033
    let private dull = MeshColor.rgb 0.15 0.145 0.135
    let private bone = MeshColor.rgb 0.31 0.29 0.25
    let private plate = MeshColor.rgb 0.27 0.28 0.27
    let private frame = MeshColor.rgb 0.38 0.38 0.36
    let private rubber = MeshColor.rubber 0.028 0.034 0.040
    let private ivory = MeshColor.rgb 0.42 0.41 0.37
    let private blueGrey = MeshColor.rgb 0.125 0.224 0.298
    let private rust = MeshColor.rgb 0.28 0.10 0.045
    let private oxide = MeshColor.rgb 0.389 0.083 0.044
    let private yellow = MeshColor.rgb 0.568 0.341 0.048
    let private orange = MeshColor.rgb 0.56 0.164 0.028
    let private olive = MeshColor.rgb 0.116 0.254 0.108
    let private ore = MeshColor.rgb 0.085 0.075 0.068
    let private solar = MeshColor.metal 0.05 0.09 0.17
    let private alloy = MeshColor.metal 0.36 0.38 0.385
    let private glass = MeshColor.glass 0.026 0.066 0.094 0.08
    let private cabin = MeshColor.glow 1.0 0.56 0.16 0.72
    let private cold = MeshColor.glow 0.34 0.77 1.0 0.87
    let private furnace = MeshColor.glow 1.0 0.40 0.07 0.95
    let private weld = MeshColor.glow 0.75 0.92 1.0 1.0
    let private ion = MeshColor.glow 0.27 0.80 1.0 1.0
    let private jet = MeshColor.glow 1.0 0.51 0.14 0.98
    let private gunmetal = MeshColor.metal 0.16 0.18 0.19
    let private armor = ProceduralMeshes.armorPanel

    /// Reedereianstrich: Deck, Flanke, abgeplatzte Felder und ein Kennstreifen.
    type private Livery = { Deck: MeshColor; Flank: MeshColor; Worn: MeshColor; Band: MeshColor }

    // ---------------------------------------------------------------------------------
    //  Baukasten

    let private vertical x y z radius =
        ProceduralMeshes.ring(12,x,z,y,radius,radius) |> Array.map (fun p -> v p.X p.Z p.Y)

    let private frameAt (start: Vec3) (finish: Vec3) =
        let d = Vec3.normalize (finish-start)
        let reference = if abs d.Y > 0.9 then Vec3.unitZ else Vec3.up
        let across = Vec3.normalize (Vec3.cross d reference)
        across, Vec3.cross d across

    /// Rundrohr zwischen zwei Punkten: Tanks, Leitungen, Kolonnen.
    let internal tube (b: MeshBuilder) (start: Vec3) (finish: Vec3) radius sides color =
        let across,up = frameAt start finish
        let section = ProceduralMeshes.ring(sides,0.0,0.0,0.0,radius,radius)
        let at (c: Vec3) = section |> Array.map (fun p -> c + across*p.X + up*p.Y)
        b.Loft([|at start; at finish|],true,true,color)

    let private cone (b: MeshBuilder) (start: Vec3) (tip: Vec3) radius sides color =
        let across,up = frameAt start tip
        let section = ProceduralMeshes.ring(sides,0.0,0.0,0.0,radius,radius) |> Array.map (fun p -> start + across*p.X + up*p.Y)
        b.Loft([|section; Array.create sides tip|],true,false,color)

    /// Das Zeichen für Medizin und Rettung im ganzen Spiel: weißes Kreuz auf Grün, wie auf
    /// Erste-Hilfe-Schildern. Ein rotes Kreuz auf Weiß ist geschützt (§ 125 OWiG), ein weißes
    /// auf Rot ebenso. Form und Farben stehen deshalb nur hier.
    let internal aidGreen = MeshColor.rgb 0.017 0.212 0.084
    let internal aidWhite = MeshColor.rgb 0.567 0.550 0.51

    /// Nur das Kreuz, für einen Grund, der schon grün ist. `reach` ist die Länge eines Arms ab der Mitte.
    let internal aidCross (b: MeshBuilder) (origin: Vec3) (across: Vec3) (up: Vec3) (normal: Vec3) reach =
        let p x y = origin + (across*x + up*y)*reach
        let arm = 0.37
        for x0,x1,y0,y1 in [-arm,arm,-1.,1.; -1.,-arm,-arm,arm; arm,1.,-arm,arm] do
            b.PolygonOutward([|p x0 y0; p x1 y0; p x1 y1; p x0 y1|], origin - normal, aidWhite)

    /// Erhabenes grünes Schild mit weißem Kreuz. `size` ist die halbe Kante.
    let internal aidSign (b: MeshBuilder) (origin: Vec3) (across: Vec3) (up: Vec3) (normal: Vec3) size =
        let corner x y = origin + (across*x + up*y)*size
        armor b [|corner -1. -1.; corner 1. -1.; corner 1. 1.; corner -1. 1.|] normal (size*0.042) aidGreen steel
        aidCross b (origin + normal*(size*0.051)) across up normal (size*0.80)

    let internal globe (b: MeshBuilder) (c: Vec3) radius color =
        let rings =
            [| for k in 0..8 ->
                   let a = Math.PI * float k / 8.0
                   let r = radius * sin a
                   ProceduralMeshes.ring(14,c.X,c.Y,c.Z - radius*cos a,r,r) |]
        b.Loft(rings,false,false,color)

    /// Halbkuppel über einer senkrechten Kolonne.
    let internal dome (b: MeshBuilder) (c: Vec3) radius color =
        let rings =
            [| for k in 0..4 ->
                   let a = Math.PI * 0.5 * float k / 4.0
                   vertical c.X (c.Y + radius*sin a) c.Z (radius*cos a) |]
        b.Loft(rings,false,false,color)

    /// Leitung mit Schellen an jedem Knick.
    let internal pipeRun (b: MeshBuilder) (points: Vec3[]) r color =
        for a,c in Array.pairwise points do tube b a c r 8 color
        for i in 0..points.Length-1 do
            let p = points.[i]
            let d = if i=0 then points.[1]-p else p-points.[i-1]
            let axis = Vec3.normalize d * (r*0.92)
            tube b (p-axis) (p+axis) (r*1.35) 8 gunmetal

    /// Hydraulikzylinder: Gummimantel, blanke Kolbenstange.
    let internal ram (b: MeshBuilder) (a: Vec3) (c: Vec3) r =
        let seal = Vec3.lerp a c 0.56
        tube b a seal r 8 rubber
        tube b (Vec3.lerp a c 0.53) seal (r*1.12) 8 steel
        tube b seal c (r*0.55) 8 alloy

    /// Gelenkbolzen quer zur Bewegungsebene.
    let internal pin (b: MeshBuilder) (p: Vec3) (axis: Vec3) r =
        tube b (p - axis*r) (p + axis*r) (r*0.9) 10 steel
        tube b (p + axis*r) (p + axis*(r*1.25)) (r*0.5) 10 alloy

    // Lackabplatzer und Rostfahnen auf den Deckplatten, nur vom Spant abhängig.
    let private scars (b: MeshBuilder) (a: Vec3[]) (c: Vec3[]) depth n (worn: MeshColor) =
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
            paint [|p (t 0.05) u;p (t 0.26) (u-0.017);p (t 0.85) (u+0.02);p (t 0.07) (u+0.075)|] worn
            paint [|p (t 0.05) (u+0.09);p (t 0.55) (u+0.095);p (t 0.09) (u+0.12)|] dull
            for edge in [0.09;0.89] do
                paint [|p (t 0.14) edge;p (t 0.82) edge;p (t 0.82) (edge+0.024);p (t 0.14) (edge+0.024)|] steel

    /// Beplankter Achtkantrumpf: Blechraster, Wartungsklappen, Rostfahnen und
    /// auf langen Flanken ein Fensterband mit einzelnen erleuchteten Kabinen.
    let private plated (b: MeshBuilder) x (profile: (float*float*float*float)[]) (l: Livery) band windows =
        let sections = profile |> Array.map (fun (z,w,lo,hi) -> rib x z w lo hi)
        shell b sections steel steel steel black
        for i in 1..sections.Length-1 do
            let a,c = sections.[i-1],sections.[i]
            let span = c.[0].Z-a.[0].Z
            let d = min 0.38 (span*0.036)
            let skin = panel b a c
            let n = 1+min 4 (int (span/12.0))
            if span > 1.0 then scars b a c d n l.Worn
            for face in [0;1;2;6;7] do
                let color = if face = 2 || face = 6 then l.Flank else l.Deck
                for j in 0..n-1 do
                    let lo,hi = (float j+0.01)/float n,(float j+0.99)/float n
                    let wear = (i*11+face*3+j*5+int (abs x))%13
                    let paint =
                        if i = band then l.Band
                        elif wear = 0 && span > 3. then l.Worn
                        else
                            let f = if wear%3=0 then 0.78 elif wear%3=1 then 0.93 else 1.
                            MeshColor.rgb (color.R*f) (color.G*f) (color.B*f)
                    skin face lo hi 0.01 0.99 d paint steel
                    if wear%4 = 0 && span > 4.0 then
                        skin face (lo+(hi-lo)*0.14) (lo+(hi-lo)*0.55) 0.21 0.65 (d*1.3) (if wear = 4 then rust else steel) black
                    if (face = 1 || face = 7) && span > 3.0 then
                        let u = if face = 1 then 0.72 else 0.18
                        skin face (lo+(hi-lo)*0.07) (lo+(hi-lo)*0.34) u (u+0.115) (d*1.27) l.Worn dull
            for face in [3;4;5] do
                let color = if i=band then l.Band elif face=4 then steel else dull
                skin face 0.012 0.988 0.025 0.975 d color black
            if windows && span > 9.0 then
                for face in [2;6] do
                    let u = if face = 2 then 0.08 else 0.79
                    for j in 0..min 5 (int (span/4.0)) do
                        let lo = 0.1+float j*0.13
                        skin face lo (lo+0.066) u (u+0.13) (d*1.5) (if j%3 = 0 then cabin else glass) black

    /// Eingefasster Lüfter mit geneigten Lamellen auf flachen Decks.
    let internal vent (b: MeshBuilder) (p: Vec3) w l =
        let at x h z = p + v (x*w) (h*w) (z*l)
        b.Box(at 0. -0.12 0.,v w (0.21*w) l,steel)
        b.Box(at 0. 0.08 0.,v (0.87*w) (0.04*w) (0.91*l),black)
        for i in -2..2 do
            let z = float i*0.33
            let blade x = [|at x 0.12 (z-0.1);at x 0.26 (z+0.07);at x 0.12 (z+0.1)|]
            b.Loft([|blade -0.83;blade 0.83|],true,true,dull)

    /// Senkrechte Kühlrippen an einer Flanke (Normale ±X).
    let private radiator (b: MeshBuilder) x y z0 z1 height depth count =
        let side = float (sign x)
        b.Box(v x y ((z0+z1)*0.5), v 0.2 (height*0.55) ((z1-z0)*0.5+0.4), steel)
        for i in 0..count-1 do
            let z = z0 + (z1-z0)*float i/float (count-1)
            b.Box(v (x+side*depth*0.5) y z, v (depth*0.5) (height*0.5) 0.14, if i%5 = 2 then rust else dull)

    /// Container mit Kantenrahmen und Sicken.
    let internal crate (b: MeshBuilder) (p: Vec3) w h l paint =
        b.Box(p,v w h l,paint)
        for s in sides do
            for t in sides do
                b.Box(p+v (s*w) (t*h) 0.,v (w*0.045) (h*0.08) l,steel)
            for i in -2..2 do
                b.Box(p+v (s*w) 0. (float i*l*0.33),v (w*0.035) h (l*0.035),dull)

    /// Schräge Warnstreifen auf einer Fläche.
    let internal chevrons (b: MeshBuilder) (origin: Vec3) (along: Vec3) (up: Vec3) (normal: Vec3) count width height =
        let inside = origin - normal
        let at a h lift = origin + along*a + up*h + normal*lift
        let total = float count*width
        b.PolygonOutward([|at 0. 0. 0.03; at total 0. 0.03; at total height 0.03; at 0. height 0.03|], inside, black)
        let lean = min (width*0.45) (height*0.6)
        for i in 0..count-1 do
            let t = float i*width
            if t+width*0.5+lean <= total then
                b.PolygonOutward([|at t 0. 0.06; at (t+width*0.5) 0. 0.06; at (t+width*0.5+lean) height 0.06; at (t+lean) height 0.06|],
                                 inside, yellow)

    /// Scheinwerfer: Gehäuse und nach vorn (-Z) leuchtendes Glas.
    let private searchlight (b: MeshBuilder) (p: Vec3) k =
        b.Box(p, v (0.6*k) (0.5*k) (0.55*k), steel)
        b.Box(p - Vec3.unitZ*(0.58*k), v (0.44*k) (0.34*k) (0.05*k), cabin)
        b.Box(p + v 0. (-0.75*k) 0., v (0.18*k) (0.3*k) (0.18*k), dull)

    let internal dish (b: MeshBuilder) x y z r =
        let p dx h dz = v (x+r*dx) (y+r*h) (z+r*dz)
        let ring d w =
            ProceduralMeshes.ring(16,0.,0.,d,w,w)
            |> Array.map (fun q -> p q.X (1.25+q.Y*0.82-q.Z*0.57) (q.Y*0.57+q.Z*0.82))
        let lip,hub = ring -0.32 1.,ring 0. 0.22
        beam b (p 0. -0.12 0.) (p 0. 1.28 0.) (0.12*r) steel
        b.Loft([|lip;hub|],false,true,dull)
        let tip = p 0. 1.81 -0.82
        for i in 0..15 do
            let j = (i+1)%16
            b.PolygonOutward([|lip.[i];lip.[j];hub.[j];hub.[i]|],p 0. 0. 2.,if i%3 = 0 then bone else ivory)
            if i%4 = 0 then beam b lip.[i] tip (r*0.021) steel
        b.Box(tip,v (r*0.078) (r*0.078) (r*0.09),cold)

    /// Antennenmast mit Querträgern und Toplicht.
    let internal mast (b: MeshBuilder) (foot: Vec3) height k =
        beam b foot (foot + Vec3.up*height) (0.2*k) steel
        for f in [0.55;0.8] do
            let y = foot + Vec3.up*(height*f)
            beam b (y - Vec3.unitX*(1.6*k)) (y + Vec3.unitX*(1.6*k)) (0.1*k) steel
        b.Box(foot + Vec3.up*height, v (0.22*k) (0.3*k) (0.22*k), cabin)

    /// Achteckiges Brückenhaus mit Glasband, Rahmen, Panzerblechen, Lüftern und Mast.
    let private bridge (b: MeshBuilder) x y z k (l: Livery) =
        let p dx h dz = v (x+dx*k) (y+h*k) (z+dz*k)
        let deck h w d =
            [|-0.68,-1.;0.68,-1.;1.,-0.58;1.,0.7;0.7,1.;-0.7,1.;-1.,0.7;-1.,-0.58|]
            |> Array.map (fun (a,c) -> p (a*w) h (c*d))
        let foot,low,high = deck -1. 8.3 8.,deck 3.8 6.8 6.3,deck 6.1 7.6 7.1
        b.Loft([|foot;low|],true,true,ivory)
        b.Loft([|low;high|],false,false,glass)
        b.Loft([|deck 6.1 8. 7.4;deck 6.7 7.3 6.7|],true,true,bone)
        for i in 0..7 do
            let j = (i+1)%8
            let wall u h = Vec3.lerp (Vec3.lerp foot.[i] foot.[j] u) (Vec3.lerp low.[i] low.[j] u) h
            beam b (wall 0. 0.82) (wall 1. 0.82) (0.105*k) steel
            if i%2 = 0 then
                let normal = Vec3.normalize (Vec3.cross (low.[i]-foot.[i]) (foot.[j]-foot.[i]))
                for u in [0.09;0.64] do
                    let sheet = [|wall u 0.27;wall (u+0.27) 0.27;wall (u+0.27) 0.69;wall u 0.69|]
                    ProceduralMeshes.armorPanel b sheet normal (0.16*k) (if u < 0.5 then l.Deck else l.Flank) steel
            for u in [0.;0.5] do
                beam b (Vec3.lerp low.[i] low.[j] u) (Vec3.lerp high.[i] high.[j] u) (0.16*k) dull
        b.Box(p 0. 7.3 2.,v (2.*k) k (2.*k),dull)
        mast b (p 0. 7.5 2.) (7.5*k) k
        for s in sides do
            vent b (p (s*4.8) 6.72 1.8) (k*1.1) (k*2.4)
            beam b (p 0. 10.8 2.) (p (s*2.8) 10.8 2.) (k*0.13) steel
            beam b (p (s*2.8) 10.8 2.) (p (s*2.8) 12.5 2.) (k*0.105) steel
            beam b (p (s*6.4) 1.2 -5.9) (p (s*7.9) 1.2 -2.6) (k*0.27) l.Band
        b.Box(p 0. 12.9 2.,v (1.65*k) (0.34*k) (0.37*k),bone)

    /// Verbrauchte Platten, Wartungsfelder und ein vertiefter Auslass pro Gondel.
    let private engines (b: MeshBuilder) (sockets: (Vec3*float)[]) paint band =
        for socket,r in sockets do
            let ring d w = ProceduralMeshes.ring(12,socket.X,socket.Y,socket.Z+d*r,w*r,w*r)
            let section a u c w color = b.Loft([|ring a u;ring c w|],false,false,color)
            section -5.8 0.97 -5.6 1.16 gunmetal
            section -5.6 1.16 -5.34 1.20 bone
            section -5.34 1.20 -4.78 1.20 band
            section -4.78 1.20 -2.35 1.20 steel
            section -2.35 1.20 -2.12 1.18 band
            section -2.12 1.18 -1.88 1.08 gunmetal
            section -1.88 1.08 -1.64 0.84 black
            b.PolygonOutward(ring -5.8 0.97,socket,rubber)
            b.PolygonOutward(ring -5.81 0.68,socket,steel)
            b.PolygonOutward(ring -5.82 0.42,socket,black)
            for z0,z1 in [-4.78,-3.39;-3.39,-2.35] do
                let a,c = ring z0 1.20,ring z1 1.20
                for i in 0..11 do
                    let j = (i+1)%12
                    let n = Vec3.normalize (a.[i]+a.[j]-socket*2.-Vec3.unitZ*(2.*z0*r))
                    let enamel = if z0 > -4. && i%4=1 then bone else paint
                    armor b [|a.[i];a.[j];c.[j];c.[i]|] n (r*0.042) enamel steel
                    if i%3=0 && z0 < -4. then
                        for t in [0.30;0.5;0.70] do
                            let p u = Vec3.lerp (Vec3.lerp a.[i] a.[j] u) (Vec3.lerp c.[i] c.[j] u) t + n*(r*0.048)
                            beam b (p 0.19) (p 0.81) (r*0.046) gunmetal
            AetherTrafficMeshes.driveWith jet rust b socket r

    /// Die Ringsegmente schließen die Mitte nicht. Dort bleiben Schleusen,
    /// Arbeitsscheinwerfer oder das unfertige Stationsmodul sichtbar.
    let internal collar (b: MeshBuilder) (center: Vec3) axis radius width depth color =
        let across,up = frameAt center (center+axis)
        let at i =
            let a = Math.PI*float i/8.
            let radial = across*cos a + up*sin a
            let p r h = center+radial*r+axis*h
            [|p radius 0.;p radius depth;p (radius-width) depth;p (radius-width) 0.|]
        for i in 0..15 do b.Loft([|at i;at (i+1)|],false,false,color)

    let internal socket (b: MeshBuilder) (basePos: Vec3) axis radius rim face =
        let at t = basePos+axis*(t*radius)
        tube b (at -0.3) (at 0.18) radius 16 gunmetal
        collar b (at 0.16) axis (radius*0.93) (radius*0.19) (radius*0.23) rim
        tube b (at 0.17) (at 0.24) (radius*0.64) 16 face

    /// Verriegeltes Bodenschott mit versenkten Führungen. Der Rahmen reicht
    /// bis durch die Kielbeplankung, die Türen liegen zwischen den Schienen.
    let private discharge (b: MeshBuilder) y z w length paint =
        let p x h d = v (x*w) (y+h*w) (z+d*length)
        b.Box(p 0. 0. 0.,v w (w*0.11) length,gunmetal)
        for s in sides do
            b.Box(p (s*0.43) -0.12 0.,v (w*0.41) (w*0.063) (length*0.94),paint)
            beam b (p (s*0.94) -0.12 -1.02) (p (s*0.94) -0.12 1.02) (w*0.09) alloy
            for d in [-0.62;0.62] do
                beam b (p (s*0.17) -0.19 d) (p (s*0.91) -0.19 d) (w*0.05) steel
                b.Box(p (s*0.96) -0.17 d,v (w*0.117) (w*0.10) (length*0.11),yellow)

    // Arbeitsplatzschild mit eingeschlossener Warnraute.
    let private hazard (b: MeshBuilder) (p: Vec3) side k =
        let n = Vec3.unitX*side
        let diamond r h =
            let o = p+n*(h*k)
            [|o-Vec3.unitZ*(r*k);o+Vec3.up*(r*k);o+Vec3.unitZ*(r*k);o-Vec3.up*(r*k)|]
        armor b (diamond 1. 0.) n (k*0.05) oxide steel
        armor b (diamond 0.72 0.048) n (k*0.042) ivory oxide
        b.Box(p+v (side*0.095*k) (k*0.16) 0., v (k*0.025) (k*0.22) (k*0.095),black)
        b.Box(p+v (side*0.095*k) (-k*0.27) 0.,v (k*0.025) (k*0.09) (k*0.095),black)

    let private navLights (b: MeshBuilder) (lamps: Vec3[]) size =
        b.Box(lamps.[0], v size size (size*1.45), MeshColor.glow 1.0 0.035 0.018 0.92)
        b.Box(lamps.[1], v size size (size*1.45), MeshColor.glow 0.045 0.93 0.32 0.92)

    /// Gittermastkran: Drehkranz, Führerhaus, Fachwerkausleger, Seil und Haken.
    let internal latticeCrane (b: MeshBuilder) (root: Vec3) (tip: Vec3) k color =
        b.Loft([|vertical root.X root.Y root.Z (1.5*k); vertical root.X (root.Y+1.2*k) root.Z (1.5*k)
                 vertical root.X (root.Y+1.6*k) root.Z (1.2*k)|],true,true,steel)
        let dir = Vec3.normalize (v (tip.X-root.X) 0. (tip.Z-root.Z))
        let cab = root + Vec3.up*(1.6*k)
        b.Box(cab + v 0. (1.1*k) 0., v (1.3*k) (1.1*k) (1.3*k), color)
        b.Box(cab + v 0. (1.5*k) 0. + dir*(1.25*k), v (0.75*k) (0.45*k) (0.75*k), glass)
        b.Box(cab + v 0. (0.9*k) 0. - dir*(1.8*k), v (1.0*k) (0.8*k) (0.7*k), dull)
        let heel = cab + Vec3.up*(2.4*k)
        let axis = tip - heel
        let across = Vec3.normalize (Vec3.cross axis Vec3.up) * (0.8*k)
        let lift = Vec3.normalize (Vec3.cross across axis) * (1.2*k)
        let at t (o: Vec3) = heel + axis*t + o*(1.0-0.6*t)
        for o in [across; -across; lift] do beam b (at 0. o) (at 1. o) (0.17*k) color
        for i in 0..7 do
            let t0,t1 = float i/8., float (i+1)/8.
            beam b (at t0 across) (at t1 -across) (0.08*k) color
            beam b (at t0 across) (at t1 lift) (0.08*k) steel
            beam b (at t0 -across) (at t1 lift) (0.08*k) steel
        let top = cab + Vec3.up*(6.0*k) - dir*(1.5*k)
        beam b (cab + Vec3.up*(2.2*k) - dir*(1.5*k)) top (0.2*k) color
        beam b top (at 1. lift) (0.05*k) rubber
        beam b tip (tip - Vec3.up*(7.*k)) (0.05*k) rubber
        b.Box(tip - Vec3.up*(7.5*k), v (0.45*k) (0.55*k) (0.45*k), yellow)

    /// Laufsteg mit Geländer zwischen zwei Punkten.
    let private catwalk (b: MeshBuilder) (a: Vec3) (c: Vec3) width =
        let across,_ = frameAt a c
        let off = across*width
        b.Loft([|[|a-off;a+off;a+off+Vec3.up*0.12;a-off+Vec3.up*0.12|]
                 [|c-off;c+off;c+off+Vec3.up*0.12;c-off+Vec3.up*0.12|]|],true,true,steel)
        let n = max 1 (int (Vec3.distance a c / 4.0))
        for s in sides do
            beam b (a+off*s+Vec3.up*1.1) (c+off*s+Vec3.up*1.1) 0.05 yellow
            for i in 0..n do
                let p = Vec3.lerp a c (float i/float n) + off*s
                beam b p (p+Vec3.up*1.1) 0.04 steel

    /// Umlaufende Arbeitsbühne an einer senkrechten Kolonne.
    let private gallery (b: MeshBuilder) (c: Vec3) r =
        tube b (c - Vec3.up*0.25) (c + Vec3.up*0.25) (r+1.4) 12 steel
        let rail = [| for i in 0..5 -> let a = Math.PI*float i/3.0 in c + v (cos a*(r+1.3)) 1.2 (sin a*(r+1.3)) |]
        for i in 0..5 do
            beam b rail.[i] rail.[(i+1)%6] 0.05 yellow
            beam b rail.[i] (rail.[i]-Vec3.up*1.2) 0.05 steel

    /// Rohrbrücke: Portale mit vier Leitungen obenauf.
    let private pipeRack (b: MeshBuilder) x y z0 z1 =
        let n = max 1 (int ((z1-z0)/10.0))
        for i in 0..n do
            let z = z0 + (z1-z0)*float i/float n
            for s in sides do beam b (v (x+s*1.7) y z) (v (x+s*1.7) (y+4.2) z) 0.18 steel
            beam b (v (x-1.9) (y+4.2) z) (v (x+1.9) (y+4.2) z) 0.18 steel
            beam b (v (x-1.7) (y+2.0) z) (v (x+1.7) (y+2.0) z) 0.12 dull
        for k in 0..3 do
            let px = x - 1.35 + 0.9*float k
            tube b (v px (y+4.85) z0) (v px (y+4.85) z1) 0.42 8 (if k%2 = 0 then rust else alloy)
        tube b (v x (y+2.6) z0) (v x (y+2.6) z1) 0.55 8 dull

    /// Schräg liegendes Schrottblech.
    let private shard (b: MeshBuilder) (c: Vec3) w l tilt yaw color =
        let ca,sa = cos yaw, sin yaw
        let p x z = c + v (x*ca - z*sa) (x*tilt) (x*sa + z*ca)
        b.Slab([|p -w -l; p w -l; p w l; p -w l|],[|0.22;0.22;0.22;0.22|],Vec3.normalize (v (-tilt*ca) 1.0 (-tilt*sa)),color)

    /// Kastenfachwerk entlang Z mit innenliegenden Versorgungsleitungen und Schellen.
    let private truss (b: MeshBuilder) x y z0 z1 hw hh bays width (l: Livery) =
        let at k sx sy = v (x+sx*hw) (y+sy*hh) (z0+(z1-z0)*float k/float bays)
        for s in sides do
            for t in sides do beam b (at 0 s t) (at bays s t) width steel
            for h in [-0.2;0.2] do
                beam b (at 0 (s*0.78) h) (at bays (s*0.78) h) (width*0.45) (if h > 0. then rust else dull)
            for k in 0..bays do
                beam b (at k s -1.) (at k s 1.) (width*0.8) steel
                beam b (at k -1. s) (at k 1. s) (width*0.8) steel
                if k > 0 && k < bays then
                    beam b (at k (s*0.78) 0.3) (at k (s*0.78) -0.3) (width*0.6) bone
                    beam b (at k (s*0.78) 0.) (at k s 0.) (width*0.5) dull
            for k in 0..bays-1 do
                let a = if k%2 = 0 then 1. else -1.
                beam b (at k s a) (at (k+1) s -a) (width*0.6) l.Band
                beam b (at k a s) (at (k+1) -a s) (width*0.6) dull

    // ---------------------------------------------------------------------------------

    /// Drehkran mit Seilwinde, Haken und angelegten Greifbacken.
    let crane () =
        let b = MeshBuilder()
        latticeCrane b Vec3.zero (v 0. 11. -23.) 1. yellow
        tube b (v -1.28 10.9 -23.) (v 1.28 10.9 -23.) 0.75 10 steel
        for s in sides do
            let bend = v (s*1.6) 2. -23.
            beam b (v 0. 3.5 -23.) bend 0.26 gunmetal
            beam b bend (v (s*0.72) 0.74 -23.) 0.29 steel
            pin b bend Vec3.unitZ 0.44
        b.Build()

    /// Der Portalkran verfährt längs der Schienen. Seine Traverse bleibt
    /// oberhalb der höchsten Schüttung und zwischen den Anschlägen.
    let gantryPosition t = v 0. 0. (-20. + 66.*sin (0.092*t))

    let gantry () =
        let b = MeshBuilder()
        for s in sides do
            for dz in [-1.5;1.5] do
                beam b (v (s*15.2) 13.9 dz) (v (s*14.0) 22.0 dz) 0.69 yellow
            b.Box(v (s*15.2) 14.5 0., v 0.9 0.6 2.6, steel)
        for dz in [-1.5;1.5] do beam b (v -14.5 22.0 dz) (v 14.5 22.0 dz) 0.79 yellow
        for i in 0..5 do
            let x = -13.0 + float i*5.2
            beam b (v x 22.0 -1.5) (v (x+2.6) 22.0 1.5) 0.18 steel
        b.Box(v 4.0 23.1 0., v 2.2 0.9 2.0, dull)
        b.Box(v 4.0 21.4 -1.6, v 1.3 0.8 0.5, glass)
        beam b (v 4.0 22.0 0.) (v 4.0 16.5 0.) 0.08 rubber
        b.Box(v 4.0 16.1 0., v 4.8 0.48 2.8, yellow)
        for s in sides do
            for z in [-2.;2.] do
                let p x = v (s*x) 14.45 z
                tube b (p 14.5) (p 16.4) 0.64 10 gunmetal
                beam b (v 4. 21.7 0.) (v (4.+s*4.) 16.38 z) 0.09 steel
            beam b (v (s*15.2) 14.5 -1.5) (v (s*14.) 22. 1.5) 0.30 steel
            b.Box(v (s*14.) 22.85 0.,v 0.49 0.45 0.49,cabin)
        chevrons b (v -0.8 15.7 -2.81) Vec3.unitX Vec3.up -Vec3.unitZ 7 1.37 0.77
        b.Build()

    //  Schwerlast-Erzfrachter »Hephaistos« · 260 m

    let hephaistosDrives = [| for x in [-9.5;9.5] do for y in [-6.5;6.5] -> v x y 130.0, 5.2 |]
    let hephaistosLights = [| v -16.92 2.0 -112.0; v 16.92 2.0 -112.0 |]
    let private freighter = { Deck = blueGrey; Flank = blueGrey; Worn = rust; Band = plate }

    /// Stumpfer Bug, offener Fachwerkrumpf mit Erzmulden, Portalkran und Brückenhaus über dem Maschinenhaus.
    let hephaistos () =
        let b = MeshBuilder()
        let l = freighter
        plated b 0.0 [| -130.0,8.0,-8.0,6.0; -124.0,14.0,-12.0,10.0; -112.0,16.0,-13.0,11.0; -96.0,15.0,-12.0,10.0 |] l 9 false
        // Bugschott mit zwei gerahmten Lüfterbänken und Schleppösen.
        for s in sides do
            let x = s*4.46
            b.Box(v x -1. -130.12,v 2.76 5.34 0.22,gunmetal)
            b.Box(v x -1. -130.32,v 2.38 4.88 0.07,black)
            for i in -4..4 do
                b.Box(v x (float i-1.) -130.4,v 2.24 0.21 0.06,alloy)
            socket b (v (s*8.) -9. -123.5) -Vec3.unitZ 1.97 rust black
            let p z y = v (s*5.5) y z
            let a,c = p -123. 10.36,p -116. 11.
            armor b [|a;c;v 0. c.Y c.Z;v 0. a.Y a.Z|] Vec3.up 0.46 glass dull
            beam b (v (s*3.) 10.76 -123.) (v (s*3.) 11.46 -116.) 0.19 gunmetal
            let lamp = v (s*15.98) 2. -112.
            b.Box(lamp,v 0.72 1.26 1.64,steel)
            chevrons b (v (s*16.36) -6.5 -115.) Vec3.unitZ Vec3.up (Vec3.unitX*s) 4 1.9 1.91
            searchlight b (v (s*9.1) 9.91 -123.8) 1.26
            radiator b (s*15.56) -1. -107. -99. 5. 1.4 7
        vent b (v -3.5 10.9 -109.) 2.6 3.6
        dish b 4.7 10.9 -105. 2.45
        // Kiel, Leitungen und Fachwerk der Laderäume.
        b.Box(v 0.0 0.0 -20.0, v 3.4 3.4 76.0, steel)
        b.Box(v 0.0 3.5 -20.0, v 2.2 0.2 76.0, rust)
        for s in sides do pipeRun b [| for z in -96.0 .. 19.0 .. 56.0 -> v (s*4.3) -2.4 z |] 0.7 dull
        truss b 0.0 0.0 -96.0 56.0 15.2 12.6 8 0.64 l
        let paints = [| blueGrey; rust; plate; oxide; blueGrey; plate; bone |]
        for k in 0..7 do
            let zc = -96.0 + 19.0*(float k + 0.5)
            for side in sides do
                for level in sides do
                    let pick = (k*3 + int side + int level*2 + 6) % 7
                    if pick <> 0 || level < 0. then
                        let x,y = side*7.5,level*6.2
                        crate b (v x y zc) 6.4 5.4 8.4 paints.[pick]
                        if level > 0.0 && pick%3 = 0 then
                            // Offene Mulde: Erzschüttung mit einzelnen Brocken.
                            b.Box(v x (y+5.5) zc, v 5.8 0.35 7.8, ore)
                            for i in 0..3 do
                                let dx,dz = float (i%2)*4.0-2.0, float (i/2)*6.0-3.0
                                b.Loft([|rib (x+dx) (zc+dz-1.6) 1.31 11.92 13.11
                                         rib (x+dx+0.32) (zc+dz) 1.92 11.96 (13.5+float i*0.34)
                                         rib (x+dx) (zc+dz+1.94) 1.5 12.02 13.4|],false,true,if i=2 then rust else ore)
                        elif level > 0.0 then
                            b.Box(v x (y+5.6) zc, v 4.2 0.3 6.4, steel)
                            b.Box(v x (y+6.0) (zc-5.2), v 3.0 0.25 0.4, yellow)
        // Portalkran auf Schienen über dem Laderaum.
        for s in sides do
            beam b (v (s*15.2) 13.55 -96.) (v (s*15.2) 13.55 56.) 0.51 yellow
            for z in [-94.;54.] do b.Box(v (s*15.2) 14.4 z,v 0.92 1.45 0.9,steel)
            for i in 0..8 do
                let z = -96.+float i*19.
                let at y = v (s*15.2) y z
                beam b (at -12.6) (at 12.6) 0.87 gunmetal
                for y in [-11.4;0.;11.4] do b.Box(at y,v 1.12 1.29 1.14,frame)
                if i < 8 then
                    let dir = if i%2=0 then 1. else -1.
                    beam b (at (-dir*12.6)) (at (dir*12.6)+Vec3.unitZ*19.) 0.46 frame
                for y in [-6.2;6.2] do
                    b.Box(at y+v (-s*1.14) 0. 0.,v 1.12 1.2 1.66,steel)
        // Verschließbare Auslässe unter den Erzmulden.
        for z in [-67.5;-10.5;27.5] do
            b.Loft([|rib 0. (z-6.) 10. -15. -11.;rib 0. (z+6.) 10. -15. -11.|],true,true,steel)
            for s in sides do b.Box(v (s*4.2) -15.2 z,v 4. 0.38 5.44,rust)
        // Maschinenhaus mit Brückenhaus.
        plated b 0.0 [| 56.0,14.0,-11.0,11.0; 60.0,15.5,-12.5,12.5; 96.0,15.5,-12.5,12.5; 102.0,13.0,-10.5,10.0 |] l 1 true
        for s in sides do
            radiator b (s*15.7) -3.0 64.0 92.0 6.0 1.4 14
            searchlight b (v (s*10.0) 13.4 57.0) 1.0
        for z in [66.0;90.0] do vent b (v 0.0 12.6 z) 3.0 3.6
        bridge b 0.0 13.6 78.0 1.65 l
        dish b -9.0 12.6 88.0 2.0
        engines b hephaistosDrives blueGrey orange
        navLights b hephaistosLights 0.42
        b.Build()

    // ---------------------------------------------------------------------------------
    //  Mobiles Raffinerieschiff »Vulcanus« · 300 m

    let vulcanusDrives = [| for x in [-11.0;11.0] do for y in [-10.5;4.5] -> v x y 150.0, 6.3 |]
    let vulcanusLights = [| v -24.4 2.0 -118.0; v 24.4 2.0 -118.0 |]
    let private refinery = { Deck = plate; Flank = frame; Worn = rust; Band = orange }

    // Die Glühfenster liegen außen auf den beiden Schmelzkesseln.
    let vulcanusFurnaces = [|for s in sides -> v (s*23.1) 23. 7.|]

    /// Zwischen Tanklager und Maschinenhaus führen vier Ladebrückenpaare
    /// zur Umschlaghalle. Die Stoffströme verlaufen außen über Rohrbögen.
    let vulcanus () =
        let b = MeshBuilder()
        let l = refinery
        plated b 0. [|-133.,17.,-13.,7.; -125.,24.,-17.,12.;-108.,24.,-17.,12.
                      -96.,22.,-16.,5.;-34.,22.,-16.,5.;-26.,24.,-17.,14.
                      -14.,24.,-17.,14.;-7.,22.,-16.,5.;82.,22.,-16.,5.;92.,24.,-17.,13.
                      122.,24.,-17.,13.;132.,19.,-13.,9.|] l 6 true
        for s in sides do
            let x = s*11.
            plated b x [|-149.4,7.,-12.,5.;-146.,9.5,-14.,7.;-126.,10.,-15.,8.|] l 1 false
            b.Box(v x -3.5 -149.57,v 4.77 6.12 0.29,steel)
            for i in -2..2 do b.Box(v x (float i*2.08-3.5) -149.89,v 3.86 0.82 0.11,furnace)
            searchlight b (v x 7.61 -145.) 1.26
            b.Box(v (s*23.85) 2. -118.,v 0.68 1.2 1.85,steel)
            // Teleskopische Andockstege mit seitlichen Schienen und Fangbaken.
            for z in [-82.;-54.;23.;52.] do
                let p u y dz = v (s*u) y (z+dz)
                b.Box(p 20. -5. 0.,v 3.1 6.1 7.,gunmetal)
                for i in -2..2 do b.Box(p 23.1 (float i*1.72-4.) 0.,v 0.26 0.64 5.3,(if i=1 then cabin else bone))
                b.Box(p 34. -10.2 0.,v 14. 0.84 4.85,steel)
                for side in sides do
                    beam b (p 22. -9. (side*4.4)) (p 48. -9. (side*4.4)) 0.42 bone
                    beam b (p 16. -15. (side*3.1)) (p 39. -11. (side*3.1)) 0.68 gunmetal
                    b.Box(p 47.8 -8.45 (side*4.4),v 0.52 0.5 0.52,cold)
                for i in 0..4 do b.Box(p (25.+float i*5.) -9.32 0.,v 2.27 0.18 3.77,plate)
                chevrons b (p 48.04 -10.94 -4.8) Vec3.unitZ Vec3.up (Vec3.unitX*s) 5 1.92 1.41
            // Drei getrennte Vorratsbehälter mit Armaturen unter dem Schutzgitter.
            for z in [-86.;-65.;-44.] do
                let c = v (s*11.1) 14.5 z
                globe b c 9.2 ivory
                tube b (c-Vec3.up*0.68) (c+Vec3.up*0.68) 9.33 14 rust
                tube b (c-Vec3.up*9.3) (c-Vec3.up*6.4) 6.62 12 gunmetal
                tube b (c+Vec3.up*8.6) (c+Vec3.up*10.4) 2.66 12 steel
                beam b (c+Vec3.up*10.) (v 0. 24.5 z) 0.84 alloy
            for z in [-96.;-75.;-54.;-33.] do
                beam b (v (s*20.8) 4. z) (v (s*20.8) 27. z) 0.83 steel
                beam b (v (s*20.8) 27. z) (v 0. 27. z) 0.82 plate
                if z < -34. then beam b (v (s*20.8) 27. z) (v 0. 27. (z+21.)) 0.55 gunmetal
            beam b (v (s*20.8) 27. -96.) (v (s*20.8) 27. -33.) 0.83 frame
            radiator b (s*24.) -6. 95. 119. 7. 1.92 11
            vent b (v (s*14.) 12.62 -115.) 3.8 4.8
            // Feuerfestes Futter, rotglühender Mantel, Rippen, Haube und Abzug.
            let p h = v (s*12.) h 7.
            for lo,hi,r,color in [5.,14.,10.7,steel;13.,17.,11.,rust;16.,30.,10.7,furnace
                                  29.,33.,11.,gunmetal;32.,42.,10.,bone;41.,44.,9.65,steel] do
                tube b (p lo) (p hi) r 16 color
            for i in 0..7 do
                let a = Math.PI*float i/4.
                let d = v (10.68*cos a) 0. (10.68*sin a)
                beam b (p 16.+d) (p 30.+d) 0.55 gunmetal
            gallery b (p 33.) 10.1
            dome b (p 43.) 9.4 plate
            pipeRun b [|p 51.;p 56.;v (s*12.) 56. 34.;v (s*12.) 37. 34.|] 1.95 gunmetal
            pipeRun b [|v (s*12.) 12. -19.;v (s*12.) 25. -19.;v (s*12.) 25. -2.|] 1.68 rust
            // Nachgeschaltete Kondensatoren und Rücklauf zur Sammelleitung.
            let tank y = v (s*12.) y 34.
            tube b (tank 5.) (tank 33.) 8.44 14 plate
            for y in [10.;27.] do tube b (tank y) (tank (y+1.46)) 8.69 14 rust
            dome b (tank 33.) 8.26 bone
            pipeRun b [|tank 21.;v (s*12.) 21. 53.;v (s*8.) 21. 62.|] 1.44 alloy
            pipeRun b [|v (s*20.) 6.5 3.;v (s*20.) 6.5 49.;v (s*20.) 6.5 84.|] 1.44 rust
            // Thermische Entlastung über gekapselte Austrittsstutzen.
            let stack y = v (s*17.) y 78.
            tube b (stack 5.) (stack 54.) 3.84 12 steel
            for y in [15.;28.;42.;48.] do tube b (stack y) (stack (y+1.61)) 4.3 12 rust
            socket b (stack 54.) Vec3.up 4.5 gunmetal black
            pipeRun b [|stack 36.;v (s*16.) 36. 62.;v (s*11.) 36. 62.|] 1.8 steel
        pipeRun b [|v 0. 7. -99.;v 0. 24.5 -99.;v 0. 24.5 -25.;v 0. 12. -25.|] 1.4 gunmetal
        pipeRack b 0. 5.2 -5. 51.
        for z in [-5.;51.] do b.Box(v 0. 7.72 z,v 2.56 2.96 1.18,gunmetal)
        for z in [-73.;11.;57.] do discharge b -16.38 z 10.2 13. bone
        // Zentraler Destillationsturm.
        let top y = v 0. y 62.
        tube b (top 5.) (top 55.) 12.9 16 rust
        tube b (top 17.) (top 45.) 13.1 16 plate
        for y in [14.;43.;54.] do gallery b (top y) 13.28
        dome b (top 54.7) 12.81 bone
        tube b (top 66.) (top 69.) 3. 12 steel
        pipeRun b [|top 68.;top 73.;v 0. 73. 83.;v 0. 5. 83.|] 2.2 gunmetal
        for y in [18.;35.;51.] do beam b (v 0. y 74.) (v 0. y 83.) 0.85 steel
        for x in [-4.;4.] do vent b (v x 14.5 -20.) 3.24 4.
        bridge b 0. 14.2 106. 1.76 l
        engines b vulcanusDrives plate orange
        navLights b vulcanusLights 0.46
        b.Build()

    //  Asteroiden-Bergbauschiff »Bergmesser« · 170 m

    let bergmesserDrives = [| for x in [-9.5;9.5] do for y in [-7.5;5.5] -> v x y 82.0, 5.0 |]
    let bergmesserLights = [| v -20.6 6.0 -40.0; v 20.6 6.0 -40.0 |]
    let private miner = { Deck = yellow; Flank = yellow; Worn = rust; Band = dull }

    // Das Walzenpaar greift hinter den versetzten Zahnleisten ein. Die
    // Lager reichen von den Seitenwangen bis auf die beiden Achsen.
    let bergmesserRollers = [|for h in sides -> v 0. (-2.+h*3.58) -68.|]
    let bergmesserScale = 0.79

    let bergmesser () =
        let b = MeshBuilder()
        let l = miner
        plated b 0.0 [| -62.0,16.0,-13.0,11.0; -56.0,20.0,-15.0,13.0; -20.0,20.0,-15.0,13.0; 20.0,20.0,-15.0,13.0
                        50.0,20.0,-15.0,13.0; 58.0,17.0,-13.0,11.0 |] l 1 true
        plated b 0.0 [| 57.0,16.0,-12.0,10.0; 62.0,18.0,-14.0,12.0; 70.0,18.0,-14.0,12.0 |] { l with Deck = plate; Flank = plate } 9 false
        b.Box(v 0. -2. -63.,v 15.6 8.8 1.52,rubber)
        for x in [-10.;-5.;0.;5.;10.] do
            b.Box(v x -2. -64.58,v 1.31 6.2 0.16,furnace)
        // Spreizbacken mit freiem Blick auf den Schlund.
        plated b 0. [|-85.9,10.,8.,11.;-78.,14.,7.,13.;-60.,17.,5.9,12.5|] l 1 false
        plated b 0. [|-84.2,11.,-16.,-12.6;-76.,15.,-16.5,-11.;-60.,17.,-15.,-9.8|] l 1 false
        for s in sides do
            let x = s*15.25
            b.Loft([|rib x -73.3 1.16 -9.4 5.3;rib x -68. 2.26 -13.1 9.6;rib x -60. 2.72 -13.7 10.1|],true,true,steel)
            for p in bergmesserRollers do
                let at w = p+Vec3.unitX*(s*w)
                tube b (at 13.15) (at 18.21) 3.32 12 gunmetal
                socket b (at 18.) (Vec3.unitX*s) 2.74 yellow steel
            for y in [-12.;8.] do
                let basePos = v (s*19.4) (y*0.68) -56.
                let anchor = v (s*13.4) y -77.2
                pin b basePos (Vec3.unitX*s) 2.77
                pin b anchor (Vec3.unitX*s) 1.86
                ram b basePos anchor 1.27
            searchlight b (v (s*10.4) 11.24 -81.) 1.26
            b.Box(v (s*19.8) 6. -40.,v 0.88 1.46 2.,dull)
        for i in -3..3 do
            let x = float i*3.25
            let z = -85.+(if abs i=3 then 3.3 else 0.)
            cone b (v x 8.85 z) (v x 2.65 (z-0.8)) 1.51 7 alloy
            cone b (v (x+1.46) -13.35 (z+2.6)) (v (x+1.46) -6.68 (z+1.1)) 1.46 7 bone
            cone b (v x 7.8 -77.) (v x 3.5 -77.6) 1.26 6 steel
            cone b (v x -11.45 -75.5) (v x -7.7 -76.) 1.31 6 steel
        chevrons b (v -7.2 8.57 -85.94) Vec3.unitX Vec3.up -Vec3.unitZ 7 2.04 1.66
        chevrons b (v -8. -15.44 -84.24) Vec3.unitX Vec3.up -Vec3.unitZ 8 2. 2.
        // Förderband vom Maul über den Rücken in den Bunker.
        let belt z0 z1 = b.Box(v 0.0 15.2 ((z0+z1)*0.5), v 2.2 0.35 ((z1-z0)*0.5), black)
        belt -56.0 10.0
        for z in -54.0 .. 4.0 .. 8.0 do
            tube b (v -2.4 14.6 z) (v 2.4 14.6 z) 0.4 8 alloy
            for s in sides do beam b (v (s*2.6) 13.0 z) (v (s*2.6) 15.6 z) 0.12 steel
        for i in 0..7 do b.Box(v (float (i%3)-1.0) 15.9 (-50.0+float i*7.5), v 0.8 0.5 1.0, ore)
        for s in sides do beam b (v (s*2.9) 16.2 -56.0) (v (s*2.9) 16.2 10.0) 0.08 yellow
        crate b (v 0.0 16.5 14.0) 4.0 3.0 4.0 steel
        // Kranarme mit Greifern.
        for s in sides do
            let root = v (s*12.0) 13.18 -40.0
            let elbow = v (s*16.0) 27.0 -62.0
            let wrist = v (s*13.0) 18.0 -82.0
            b.Loft([|vertical root.X root.Y root.Z 3.0; vertical root.X (root.Y+1.8) root.Z 3.0; vertical root.X (root.Y+2.4) root.Z 2.4|],true,true,steel)
            beam b root elbow 1.7 yellow
            beam b elbow wrist 1.4 yellow
            chevrons b (Vec3.lerp root elbow 0.2 + v (s*1.72) -1.0 0.0) (Vec3.normalize (elbow-root)) Vec3.up (v s 0.0 0.0) 3 2.4 1.4
            ram b (root + v 0.0 3.0 -1.0) (Vec3.lerp root elbow 0.75 + v 0.0 1.8 0.0) 0.65
            ram b (elbow + v 0.0 1.6 -1.0) (Vec3.lerp elbow wrist 0.7 + v 0.0 1.6 0.0) 0.5
            pin b elbow Vec3.unitX 1.8
            b.Box(wrist, v 2.2 2.2 2.2, steel)
            for dx in [-2.0;2.0] do
                let knuckle = wrist + v (s*dx) -2.0 -3.0
                beam b wrist knuckle 0.7 steel
                beam b knuckle (knuckle + v (-s*dx*0.5) -1.6 -2.5) 0.55 rubber
            // Außen liegende Bunker mit Druckschotten und diagonalem Tragwerk.
            for center in [-16.;21.] do
                let x = s*20.8
                plated b x [|center-16.,1.41,-9.,6.;center-12.,3.1,-11.,8.;center+12.,3.1,-11.,8.
                             center+16.,1.41,-9.,6.|] {l with Flank=steel;Deck=dull} 1 false
                let point y z = v (s*24.4) y (center+z)
                for y in [-9.;6.] do beam b (point y -12.) (point y 12.) 0.63 gunmetal
                for dir in sides do
                    beam b (point -9. (dir*12.)) (point 6. (dir*12.)) 0.63 yellow
                    beam b (point -9. (dir*12.)) (point 6. (-dir*12.)) 0.55 frame
                socket b (point -1.5 0.) (Vec3.unitX*s) 2.37 yellow black
            pipeRun b [|v (s*18.) 9. -36.;v (s*21.) 9. -30.;v (s*21.) 9. 35.;v (s*16.) 9. 48.|] 0.92 steel
            radiator b (s*18.2) -3. 60. 68. 6. 0.9 6
        for z in [-29.;5.;34.] do discharge b -15.36 z 9.6 10. rust
        bridge b 0. 14. 29. 1.21 l
        for s in sides do
            vent b (v (s*9.) 13.35 -17.) 3.1 7.
            vent b (v (s*9.) 13.35 46.) 3.3 4.
        dish b 0. 13.3 47. 2.6
        engines b bergmesserDrives yellow dull
        navLights b bergmesserLights 0.42
        b.Build()

    // ---------------------------------------------------------------------------------
    //  Treibstoff- & Gastanker »Titan-Gas« · 200 m

    let titanGasDrives = [| for x in [-7.5;7.5] do for y in [-6.0;6.0] -> v x y 100.0, 5.0 |]
    let private bowTankZ = -76.6
    let titanGasLights = [|for s in sides -> v (s*22.6) 0. bowTankZ|]
    let private tanker = { Deck = ivory; Flank = plate; Worn = rust; Band = orange }

    let private smallTanks = [|-38.;-6.;26.|]
    let titanValves = [|for z in smallTanks -> v -3.4 19.5 z|]

    /// Äquatorband und Sattelgurte folgen dem Kugelprofil. Zwischen den
    /// Behältern bleiben die Isolierschichten getrennt.
    let private cryoSphere (b: MeshBuilder) (c: Vec3) r =
        let p a = vertical c.X (c.Y+r*sin a) c.Z (r*cos a)
        for i in -5..4 do
            let a = Math.PI*float i/10.
            b.Loft([|p a;p (a+Math.PI/10.)|],false,false,if i= -3 then frame else ivory)
        tube b (c-Vec3.up*(r*0.085)) (c+Vec3.up*(r*0.085)) (r*1.013) 12 rust
        for sign in sides do
            let y = sign*r*0.09
            tube b (c+Vec3.up*(y-0.18)) (c+Vec3.up*(y+0.18)) (r*1.017) 12 alloy
        for i in 0..11 do
            let a = Math.PI*float i/6.
            let radial = v (cos a) 0. (sin a)
            let at k =
                let angle = float k*Math.PI/10.
                c+(radial*cos angle+Vec3.up*sin angle)*(r+0.08)
            for k in -4..3 do
                beam b (at k) (at (k+1)) (if i%3=0 then 0.31 else 0.15) (if i%3=0 then gunmetal else bone)
        for h,w,d,color in [0.94,0.31,1.,steel;1.,0.24,1.08,bone;1.08,0.19,1.14,gunmetal] do
            tube b (c+Vec3.up*(h*r)) (c+Vec3.up*(d*r)) (r*w) 12 color

    let titanGas () =
        let b = MeshBuilder()
        let l = tanker
        cryoSphere b (v 0. 0. bowTankZ) 22.
        for z in smallTanks do cryoSphere b (v 0. 0. z) 14.5
        socket b (v 0. 0. -97.65) -Vec3.unitZ 6.46 steel rubber
        // Kiel und Längsträger liegen außerhalb der Druckbehälter.
        truss b 0. -17.5 -55. 46. 6. 2.45 6 0.51 l
        for s in sides do
            let at y z = v (s*15.25) y z
            for y in [-9.8;-1.4] do beam b (at y -64.) (at y 46.) 0.72 gunmetal
            for z in smallTanks do
                for d in sides do
                    beam b (at -9.8 z) (at -1.4 (z+d*16.)) 0.53 frame
                    beam b (at -9.8 (z+d*16.)) (at -1.4 z) 0.39 steel
                beam b (at -9.8 z) (v (s*6.) -17.5 z) 0.77 steel
                beam b (v (s*6.) -15.75 z) (v (s*5.7) -12.9 z) 1.08 rust
                b.Box(at -4.8 z,v 0.87 5.61 1.,steel)
                beam b (at -5. z) (v (s*13.) -4.9 z) 0.88 plate
                // Absperrhähne über den Abzweigen, thermisch getrennte Leitungen.
                let o = v (s*3.4) 18. z
                tube b (o-Vec3.up*3.94) (o+Vec3.up*1.1) 0.81 10 steel
                tube b (o+Vec3.up*0.89) (o+Vec3.up*1.33) 1.24 12 oxide
                b.Box(o+Vec3.up*1.47,v 0.43 0.2 0.43,cold)
            let q y z = v (s*3.4) y z
            pipeRun b [|q 24.7 bowTankZ;q 24.7 -59.;q 18. -51.;q 18. 43.;q 11. 49.|] 0.96 (if s>0. then alloy else steel)
            beam b (q 24.7 bowTankZ) (v 0. 24.7 bowTankZ) 0.78 steel
            for z in smallTanks do beam b (q 17. z) (v 0. 16.25 z) 0.47 steel
            // Seitliche Umfüllstation mit Schlauchkupplung und Gefahrzeichen.
            let center = v (s*16.7) -12.3 -5.
            tube b (center-Vec3.unitZ*19.) (center+Vec3.unitZ*19.) 3.64 14 bone
            for z in [-22.;-14.;4.;12.] do
                tube b (v center.X center.Y z) (v center.X center.Y (z+1.12)) 3.98 14 gunmetal
                beam b (at -8. z) (v center.X center.Y z) 0.88 steel
            socket b (center-Vec3.unitZ*19.) -Vec3.unitZ 3.22 rust black
            hazard b (center+v (s*3.62) 0. 0.) s 2.54
            b.Box(v (s*20.78) 0. (bowTankZ-5.3),v 0.76 2.5 2.5,rust)
            hazard b (v (s*21.54) 0. (bowTankZ-5.3)) s 2.31
            beam b (at -7. 42.) (v (s*11.9) -5. 46.) 1.33 steel
            beam b (v (s*6.) -17.5 46.) (v (s*6.) -10. 53.) 0.98 gunmetal
        catwalk b (v 0. 16.7 -52.) (v 0. 16.7 43.) 1.16
        catwalk b (v 0. 16.7 43.) (v 0. 11.2 49.) 1.16
        // Maschinenhaus mit Brücke.
        plated b 0.0 [| 40.0,10.0,-10.0,9.0; 44.0,13.0,-12.0,11.0; 74.0,13.0,-12.0,11.0; 78.0,11.0,-10.0,9.0 |] l 9 true
        bridge b 0.0 11.6 58.0 1.36 l
        for s in sides do
            b.Box(v (s*13.1) 0.0 60.0, v 0.4 6.3 2.0, rust)
            radiator b (s*13.2) -6.0 46.0 72.0 3.0 1.0 10
            searchlight b (v (s*9.0) 10.8 44.0) 0.9
        vent b (v 0.0 11.2 72.0) 2.4 2.6
        engines b titanGasDrives plate orange
        navLights b titanGasLights 0.42
        b.Build()

    // ---------------------------------------------------------------------------------
    //  Bergungs- & Demontageschiff »Scrav-8« · 132 m
    let scravDrives = [| for x in [-7.5;7.5] do for y in [-7.0;4.0] -> v x y 62.0, 4.2 |]
    let scravLights = [| v -19.05 3.0 -32.0; v 19.05 3.0 -32.0 |]
    let private wrecker = { Deck = oxide; Flank = oxide; Worn = rust; Band = yellow }

    let scravCrane = v 0. 14.45 19.

    /// Die Wanne sitzt zwischen den beiden Zangenträgern. Der Hebekran
    /// reicht zum Bug, ohne das Steuerhaus oder die Greifarme zu streifen.
    let scrav () =
        let b = MeshBuilder()
        let l = wrecker
        plated b 0. [|-31.,13.,-11.,-5.;-25.,16.,-12.,-5.;15.,16.,-12.,-5.
                      20.,16.,-12.,11.;36.,17.,-12.,11.;46.,15.,-11.,9.|] l 1 false
        b.Box(v 0. -5. 0.,v 10.1 0.44 17.6,rubber)
        // Auffangrampe und aufgebogene Prallbleche vor der Wanne.
        for i in -1..1 do
            let x = float i*5.7
            b.Slab([|v (x-2.7) -7. -38.;v (x+2.7) -7. -38.;v (x+2.7) -4.5 -28.;v (x-2.7) -4.5 -28.|],
                   [|0.34;0.34;0.63;0.63|],Vec3.up,if i=0 then rust else steel)
        for s in sides do
            let x = s*13.53
            plated b x [|-41.,3.41,-6.,5.;-36.,4.7,-9.,8.;-27.,4.7,-9.,8.;-22.,3.96,-8.,6.
                         5.,3.96,-8.,6.;11.,4.74,-9.,8.;21.,4.74,-9.,8.;28.,3.72,-9.,6.|] l 3 false
            for z in [-29.;13.] do
                let p x = v (s*x) -1. z
                tube b (p 17.6) (p 19.13) 4.65 12 gunmetal
                socket b (p 19.1) (Vec3.unitX*s) 4.31 oxide steel
                pin b (p 20.2) (Vec3.unitX*s) 1.53
            for y in [-4.;2.] do
                let p z = v (s*17.84) y z
                tube b (p -25.) (p 10.) 1.11 10 steel
                tube b (p -20.) (p 5.) 1.27 10 rust
                tube b (p -21.) (p -18.) 1.38 10 yellow
            beam b (v x 7. -33.) (v x 7. 21.) 0.89 alloy
            b.Box(v (s*17.8) 2.8 -32.,v 1.14 0.88 0.92,steel)
            for z in [-23.;-10.;3.] do
                let c = v (s*8.46) 0. z
                beam b (c-Vec3.up*5.) (c+Vec3.up*5.) 0.71 steel
                beam b (c+Vec3.up*4.85) (v x 6.46 z) 0.66 steel
            // Arretierte Auswurfklappen unter den beiden Holmen.
            for z in [-14.;-3.;8.] do
                let a = v (s*17.) -6. z
                let d = a+v (s*6.) -6. 0.
                b.Slab([|a;a+Vec3.unitZ*8.;d+Vec3.unitZ*8.;d|],[|0.56;0.56;0.31;0.31|],Vec3.up,dull)
                beam b d (d+Vec3.unitZ*8.) 0.42 yellow
        for i in 0..15 do
            let x = -6. + float ((i*5)%7)*2.
            let z = -23. + float i*2.35
            let color = [|rust;plate;blueGrey;dull;yellow|].[i%5]
            shard b (v x (-3.76+float (i%3)*1.13) z) 3.2 4.1 (0.32*float ((i%5)-2)) (0.4*float i) color
        for z in [-20.;-3.] do
            let at d = v -2. 0. (z+d)
            tube b (at 0.) (at 13.) 4.43 12 dull
            socket b (at 0.) -Vec3.unitZ 4.25 gunmetal black
            tube b (at 6.) (at 7.5) 4.62 12 plate
            shard b (v 4. 1.7 z) 3.5 5.4 0.84 0.67 rust
        tube b (v 0. 7. 19.) scravCrane 3.23 12 steel
        discharge b -12.28 -6. 8.5 15. oxide
        for s in sides do
            // Eingeklappte Schneidbrenner zeigen in die Schrottwanne.
            let basePos = v (s*12.) 7.55 -29.
            let knee = v (s*11.) 13.2 -20.
            let tip = v (s*6.8) 8.2 -15.
            tube b basePos (basePos+Vec3.up*1.6) 1.69 10 gunmetal
            beam b basePos knee 0.64 yellow
            beam b knee tip 0.54 steel
            pin b knee Vec3.unitX 0.97
            ram b basePos (Vec3.lerp knee tip 0.48) 0.38
            tube b tip (tip+v (-s*1.2) -1.81 0.) 0.49 10 alloy
            cone b (tip+v (-s*1.2) -1.81 0.) (tip+v (-s*1.8) -2.72 0.) 0.5 8 rust
            // Schwere Zange mit Hydraulik.
            let shoulder = v (s*12.0) -2.0 -38.0
            let elbow = v (s*20.0) -2.0 -52.0
            let hand = v (s*13.0) -2.0 -63.0
            socket b (v (s*13.53) -1. -41.) -Vec3.unitZ 3.91 steel rubber
            b.Box(shoulder, v 3.0 3.0 3.0, steel)
            beam b shoulder elbow 1.9 oxide
            beam b elbow hand 1.5 gunmetal
            beam b (Vec3.lerp elbow hand 0.14) (Vec3.lerp elbow hand 0.67) 1.68 yellow
            chevrons b (Vec3.lerp shoulder elbow 0.25 + v 0.0 1.62 0.0) (Vec3.normalize (elbow-shoulder)) (v -s 0.0 0.0) Vec3.up 3 2.2 1.0
            pin b elbow Vec3.up 1.9
            ram b (shoulder + v 0.0 2.6 0.0) (Vec3.lerp elbow hand 0.4 + v 0.0 1.7 0.0) 0.6
            ram b (shoulder + v 0.0 -2.6 0.0) (Vec3.lerp elbow hand 0.4 + v 0.0 -1.7 0.0) 0.6
            b.Box(hand, v 2.4 2.4 2.4, steel)
            for knuckle,tip in [| v (s*9.0) -2.0 -66.0, v (s*6.5) -2.0 -69.0
                                  v (s*14.5) 3.5 -66.0, v (s*12.0) 1.5 -69.5
                                  v (s*14.5) -7.5 -66.0, v (s*12.0) -5.5 -69.5 |] do
                beam b hand knuckle 1.0 steel
                beam b knuckle tip 0.8 rubber
                pin b knuckle Vec3.unitX 0.9
            searchlight b (v (s*13.6) 5.82 -39.) 1.45
            radiator b (s*16.72) -3. 27. 37. 5.45 1.82 8
            b.Box(v (s*16.87) 1.8 34.,v 0.63 3.32 4.5,yellow)
            hazard b (v (s*17.5) 1.8 34.) s 2.72
        bridge b 0. 11.84 32. 1.06 l
        for x in [-10.;10.] do vent b (v x 10.97 30.) 2.11 3.64
        engines b scravDrives oxide yellow
        navLights b scravLights 0.42
        b.Build()

    // ---------------------------------------------------------------------------------
    //  Orbital-Bauschiff »Fabrica« · 146 m

    let fabricaDrives = [| for x in [-8.0;8.0] do for y in [-5.0;4.0] -> v x y 74.0, 3.8 |]
    let fabricaLights = [| for s in sides -> v (s*24.4) 0. -70. |]
    let private builder = { Deck = ivory; Flank = plate; Worn = rust; Band = yellow }

    let fabricaCrane = v 0. 18.42 -46.
    let fabricaWelds = [|v 3. -8.2 -24.;v 6. 5.6 -20.;v -6.2 6.2 -40.|]

    /// Achteckiges Montagegerüst um ein halb beplanktes Stationsmodul, Kräne, Roboterarme und Sonnensegel.
    let fabrica () =
        let b = MeshBuilder()
        let l = builder
        let corner k z =
            let a = Math.PI*float k/4.0
            v (cos a*17.0) (sin a*17.0) z
        let frames = [| -70.0;-46.0;-22.0;2.0;26.0 |]
        for f in 0..frames.Length-1 do
            let z = frames.[f]
            for k in 0..7 do
                let a,c = corner k z,corner (k+1) z
                beam b a c 1.23 frame
                for d in sides do
                    let h = Vec3.unitZ*(d*1.28)
                    beam b (a+h) (c+h) 0.36 gunmetal
                b.Box(corner k z, v 1.36 1.36 1.45, if k%2 = 0 then steel else yellow)
                if f < frames.Length-1 then
                    let z' = frames.[f+1]
                    beam b (corner k z) (corner k z') 0.6 frame
                    if f=0 && (k=1 || k=2 || k=3 || k=4) then ()
                    elif (k+f)%2 = 0 then beam b (corner k z) (corner (k+1) z') 0.4 (if k%4 = 0 then yellow else frame)
                    else beam b (corner (k+1) z) (corner k z') 0.4 frame
            if f%2 = 0 then
                for k in [1;5] do
                    let c = corner k z
                    b.Box(v (c.X*1.06) (c.Y*1.06) z, v 0.35 0.35 0.35, cabin)
        // Versorgungsleitungen entlang zweier Gurte.
        for k in [2;6] do
            let a = Math.PI*float k/4.0
            pipeRun b [| for z in frames -> v (cos a*15.6) (sin a*15.6) z |] 0.6 rust
        // Werkstück: Stationsmodul mit offenen Spanten, ersten Blechen und Schweißpunkten.
        collar b (v 0. 0. -30.) -Vec3.unitZ 8. 0.51 16. ivory
        for z in [-46.;-42.;-34.] do collar b (v 0. 0. z) Vec3.unitZ 8.39 1. 0.88 gunmetal
        for z in [-26.0;-18.0;-10.0] do
            collar b (v 0. 0. z) Vec3.unitZ 8.12 0.74 1.12 steel
        for k in 0..7 do
            let a = Math.PI*float k/4.0
            let p r z = v (cos a*r) (sin a*r) z
            beam b (p 7.8 -30.0) (p 7.8 -10.0) 0.3 steel
            if k%3 <> 1 then
                ProceduralMeshes.armorPanel b [| p 8.0 -29.0; p 8.0 -21.0; v (cos (a+0.6)*8.0) (sin (a+0.6)*8.0) -21.0
                                                 v (cos (a+0.6)*8.0) (sin (a+0.6)*8.0) -29.0 |]
                    (Vec3.normalize (v (cos (a+0.3)) (sin (a+0.3)) 0.0)) 0.25 (if k = 4 then bone else ivory) steel
            beam b (v (cos a*8.0) (sin a*8.0) -46.0) (corner k -46.0) 0.3 steel
        // Seitliche Peilmarken begrenzen die Einfahrt für das Montageteam.
        for s in sides do
            let p = v (s*23.6) 0. -70.
            beam b (v (s*17.) 0. -70.) p 0.87 gunmetal
            beam b (v (s*17.) 0. -59.) p 0.62 yellow
            b.Box(p,v 0.98 1.28 1.68,frame)
            searchlight b (p+v 0. 0. -1.72) 0.81
        // Vier nach innen gerichtete Spannbacken am offenen Bugring.
        for k in [1;3;5;7] do
            let p = corner k -70.
            let inward = Vec3.normalize (v -p.X -p.Y 0.)
            let a = p+inward*6.
            tube b p a 1.52 12 steel
            tube b (p+inward*1.3) (p+inward*4.8) 1.69 12 yellow
            b.Box(a,v 1.35 1.34 1.68,gunmetal)
            b.Box(a+inward*1.41,v 0.63 0.62 1.77,rubber)
        // Roboterarme am Gerüst, die Werkzeuge glühen am Werkstück.
        for i,(root,elbow) in Array.indexed [|v 0. -17. -34.,v 4. -12. -28.;
                                               v 12. 12. -10.,v 9. 8. -16.;
                                               v -12. 12. -50.,v -9. 9. -44.|] do
            let tool = fabricaWelds.[i]
            tube b root (Vec3.lerp root elbow 0.15) 1.0 10 steel
            beam b root elbow 0.45 yellow
            beam b elbow tool 0.35 yellow
            pin b elbow (Vec3.normalize (Vec3.cross (elbow-root) (tool-elbow))) 0.6
            b.Box(tool, v 0.3 0.3 0.3, weld)
        // Kräne: einer auf dem Scheitel, zwei an den Flanken.
        tube b (v 0. 16.8 -46.) fabricaCrane 2.66 12 steel
        // Außenliegende Montagezange.
        let shoulder,elbow,hand = v -17. 0. -22.,v -26. -7. -30.,v -23. -13. -40.
        beam b shoulder elbow 1.12 yellow
        beam b elbow hand 0.89 yellow
        ram b shoulder (Vec3.lerp elbow hand 0.3 + Vec3.up) 0.51
        for p in [shoulder;elbow;hand] do pin b p -Vec3.unitX 1.54
        for s in sides do
            let knuckle = hand+v (s*2.3) 0. -2.
            beam b hand knuckle 0.54 steel
            beam b knuckle (knuckle+v (-s*1.58) 0. -2.61) 0.51 gunmetal
        latticeCrane b (v 12.6 12.6 2.0) (v 4.0 18.0 -18.0) 0.8 yellow
        // Sonnensegel an Steuerbord, ein kleines an Backbord.
        let wing side (root: Vec3) span =
            beam b root (root + v (side*6.0) -1.0 0.0) 0.5 steel
            pin b (root + v (side*6.0) -1.0 0.0) Vec3.unitX 0.9
            beam b root (root+v (side*(span+5.4)) -1. 0.) 0.28 steel
            for i in 0..2 do
                let x0 = root.X + side*(6.0 + float i*span/3.0)
                let x1 = x0 + side*(span/3.0 - 0.6)
                let y = root.Y-1.0
                b.Slab([| v x0 y (root.Z-7.0); v x1 y (root.Z-7.0); v x1 y (root.Z+7.0); v x0 y (root.Z+7.0) |], [|0.15;0.15;0.15;0.15|], Vec3.up, solar)
                for z in [-7.0;7.0] do b.Box(v ((x0+x1)*0.5) y (root.Z+z), v (abs (x1-x0)*0.5) 0.2 0.15, alloy)
                for x in [x0;x1] do b.Box(v x y root.Z, v 0.15 0.2 7.0, alloy)
                for z in [-3.5;0.0;3.5] do b.Box(v ((x0+x1)*0.5) (y+0.16) (root.Z+z), v (abs (x1-x0)*0.5) 0.03 0.05, steel)
                b.Box(v ((x0+x1)*0.5) (y+0.16) root.Z, v 0.05 0.03 7.0, steel)
        wing 1.0 (v 17. 0. 14.) 20.
        wing -1.0 (v -17. 0. 14.) 20.
        // Steuerstand und Maschinen.
        plated b 0.0 [| 26.0,12.0,-9.0,9.0; 30.0,14.0,-10.0,10.0; 43.0,14.0,-10.0,10.0; 56.0,14.0,-10.0,10.0; 60.0,12.0,-9.0,8.0 |] l 1 true
        bridge b 0.0 10.6 36.0 0.85 l
        dish b -8.0 10.0 50.0 1.8
        vent b (v 7.0 10.1 50.0) 2.0 2.6
        for s in sides do
            searchlight b (v (s*12.0) 9.8 27.0) 0.9
            radiator b (s*14.1) -4.0 34.0 54.0 4.0 0.9 9
        engines b fabricaDrives plate yellow
        navLights b fabricaLights 0.42
        b.Build()

    // ---------------------------------------------------------------------------------
    //  Schwerlast-Schlepper »Kraken« · 84 m

    let krakenDrives = [| for x in [-7.5;7.5] do for y in [-4.6;4.6] -> v x y 43.0, 3.6 |]
    let krakenLights = [| v -15.68 5.0 -24.0; v 15.68 5.0 -24.0 |]
    let private pusher = { Deck = orange; Flank = orange; Worn = rust; Band = dull }
    let krakenLamps = [|for s in sides -> v (s*10.4) 8.19 -18.|]

    /// Zwei getrennte Schubteller nehmen die Last über gedämpfte Kolben auf.
    /// Die Schleppleine läuft vom Spill durch eine Rolle oberhalb der Düsen.
    let kraken () =
        let b = MeshBuilder()
        let l = pusher
        for s in sides do
            let x = s*8.15
            plated b x [|-32.,5.72,-6.8,5.25;-26.,6.72,-7.95,7.;-19.,6.9,-8.,7.45;
                        3.,7.2,-8.,7.45;14.,6.9,-8.,7.45;24.,5.74,-6.9,6.6|] l 2 false
            let p z = v x -0.5 z
            tube b (p -30.) (p -39.) 5.79 16 gunmetal
            for z in [-32.2;-34.;-35.8] do
                tube b (p z) (p (z-0.84)) 6.32 16 (if z= -34. then orange else steel)
            tube b (p -36.8) (p -38.46) 6.81 16 bone
            collar b (p -38.4) -Vec3.unitZ 6.91 1.94 2.67 rubber
            collar b (p -39.01) -Vec3.unitZ 4.65 0.58 0.88 alloy
            tube b (p -38.5) (p -39.4) 3.63 16 furnace
            for dx in [-1.6;0.;1.6] do
                let h = sqrt (3.85*3.85-dx*dx)
                beam b (p -39.6+v dx h 0.) (p -39.6+v dx -h 0.) 0.13 steel
            for y in [-4.;3.] do
                ram b (v (s*13.4) y -24.) (v (s*13.4) y -37.4) 0.85
            // Seitliche Manöverdüsen in abgesetzten Gondeln.
            let side = s*15.28
            plated b side [|-14.,2.,-5.,4.;-10.,3.9,-6.1,5.1;7.,4.1,-6.,5.;12.,2.9,-4.,3.7|] l 1 false
            for z in [-6.;3.] do
                for y in [-2.4;1.4] do socket b (v (s*19.69) y z) (Vec3.unitX*s) 1.6 dull ion
            radiator b (s*14.75) -0.6 -25. -15. 6.3 1.45 8
            radiator b (s*14.75) -0.6 12. 18. 5.6 1.13 5
            vent b (v x 7.79 0.) 2.48 6.17
            socket b (v x -8.13 -11.) -Vec3.up 3.48 gunmetal black
            socket b (v x -8.13 10.) -Vec3.up 3.48 gunmetal black
            b.Box(v (s*14.67) 5. -24.,v 0.94 0.77 1.18,dull)
            pipeRun b [|v (s*12.) 3.5 -27.;v (s*12.) 6.8 -15.;v (s*12.) 6.8 12.;v (s*10.) 5.8 20.|] 0.52 gunmetal
        for p in krakenLamps do tube b (p-Vec3.up*1.98) p 1.78 14 steel
        // Hochliegende Fahrerkabine mit Frontvisier, Blick zwischen den Schubtellern.
        shell b [|rib 0. -32. 4.65 -4.7 5.;rib 0. -28. 5.69 -5.8 10.1
                  rib 0. -18. 6.65 -6. 11.6;rib 0. -8. 6.9 -6. 9.;rib 0. 22. 4.67 -6. 7.|] orange orange rust steel
        let windshield z w y h = rib 0. z w y h
        let a,c,d = windshield -31.8 4.38 4.72 7.31,windshield -26. 5.62 6.3 12.43,windshield -18. 5.95 6.6 12.55
        b.Loft([|a;c;d|],true,true,glass)
        for f in [a;c;d] do
            for i in [6;7;0;1;2] do beam b f.[i] f.[(i+1)%8] 0.24 gunmetal
        for i in [0;1;2;3;6;7] do
            beam b a.[i] c.[i] 0.29 bone
            beam b c.[i] d.[i] 0.29 orange
        beam b (v 0. 7.32 -31.8) (v 0. 12.43 -26.) 0.24 steel
        b.Box(v 0. 12.62 -22.,v 4.33 0.34 4.12,orange)
        vent b (v 0. 13.  -22.) 2.18 2.48
        bridge b 0. 10.6 -11. 0.83 l
        for x in [-4.6;4.6] do
            b.Box(v x 10. 9.,v 0.57 3.52 2.72,rust)
            socket b (v x 11.7 9.) (Vec3.unitX*float (sign x)) 1.75 steel yellow
        tube b (v -4.64 11.7 9.) (v 4.64 11.7 9.) 2.79 12 rubber
        for x in -3.2 .. 0.8 .. 3.2 do tube b (v (x-0.25) 11.7 9.) (v (x+0.25) 11.7 9.) 2.94 12 alloy
        for s in sides do
            let x = s*3.69
            tube b (v (x-0.29) 11.7 9.) (v (x+0.29) 11.7 9.) 3.61 12 steel
            beam b (v (s*2.) 6. 19.) (v (s*2.) 11.5 21.) 0.61 gunmetal
        tube b (v -2. 11.5 21.) (v 2. 11.5 21.) 0.92 12 steel
        beam b (v 0. 14.56 9.) (v 0. 12.44 21.) 0.27 alloy
        beam b (v 0. 12.44 21.) (v 0. 9. 22.) 0.27 alloy
        collar b (v -0.42 8. 22.) Vec3.unitX 1.57 0.58 0.84 yellow
        engines b krakenDrives orange dull
        navLights b krakenLights 0.42
        b.Build()

    // ---------------------------------------------------------------------------------
    //  Industrie-Wartungsdrohne »Mantis-IV« · 7 m

    let mantisDrives = [| v -0.55 0.0 3.5,0.38; v 0.55 0.0 3.5,0.38 |]
    let mantisLights = [|for s in sides -> v (s*1.35) 0.44 -1.51|]
    let mantisProbe = v 0. -0.92 -3.51

    /// Stereooptik über zwei Koaxialwerkzeugen. Die Flaschen sitzen in der
    /// Heckhalterung, die Magnetfüße unter der Drohne bleiben frei.
    let mantis () =
        let b = MeshBuilder()
        let l = {Deck=olive;Flank=olive;Worn=dull;Band=yellow}
        plated b 0. [|-2.32,0.93,-0.73,0.54;-1.57,1.34,-0.9,0.96;0.17,1.48,-1.,1.16;
                     1.65,1.36,-1.,0.92;2.21,1.12,-0.84,0.7|] l 4 false
        b.Loft([|rib 0. -2.56 0.93 -0.51 0.42;rib 0. -2.24 1.08 -0.61 0.62|],true,true,gunmetal)
        b.PolygonOutward(rib 0. -2.57 0.8 -0.41 0.31,Vec3.zero,black)
        for s in sides do
            let lens = v (s*0.43) -0.03 -2.58
            socket b lens -Vec3.unitZ 0.293 steel glass
            tube b (lens-Vec3.unitZ*0.068) (lens-Vec3.unitZ*0.085) 0.083 10 cold
            beam b (v (s*0.69) 0.54 -2.31) (v (s*0.69) 1.  -1.57) 0.083 yellow
            beam b (v (s*0.69) 1. -1.57) (v (s*0.69) 1.21 0.14) 0.083 yellow
            let x = s*1.94
            let p y = v x y 1.04
            tube b (p -0.84) (p 0.95) 0.51 12 olive
            dome b (p 0.91) 0.51 olive
            for h in [-0.71;0.64] do
                beam b (v (s*1.11) h 1.04) (p h) 0.16 gunmetal
                tube b (p (h-0.09)) (p (h+0.09)) 0.56 12 (if h>0. then steel else yellow)
            tube b (p -1.01) (p -0.8) 0.42 12 steel
            pipeRun b [|p -0.98;v x -0.98 0.22;v (s*1.19) -0.52 -0.47|] 0.094 alloy
            // Gelenkarme mit einwärts gerichteten Fingern.
            let shoulder = v (s*1.24) -0.17 -1.45
            let elbow = v (s*2.39) -0.45 -2.16
            let wrist = v (s*1.95) -0.73 -3.03
            tube b (shoulder-Vec3.unitX*(s*0.2)) (shoulder+Vec3.unitX*(s*0.28)) 0.34 12 steel
            beam b shoulder elbow 0.168 gunmetal
            beam b elbow wrist 0.161 yellow
            ram b (shoulder+Vec3.up*0.18) (Vec3.lerp elbow wrist 0.47+Vec3.up*0.14) 0.077
            pin b elbow Vec3.up 0.225
            pin b wrist Vec3.unitX 0.175
            for d in sides do
                let tip = wrist+v (-s*0.26) (d*0.26) -0.34
                beam b wrist tip 0.084 steel
                beam b tip (tip+v (-s*0.19) (-d*0.14) -0.25) 0.062 alloy
            let foot = v (s*1.34) -1.32 0.26
            beam b (v (s*1.06) -0.73 0.6) foot 0.132 gunmetal
            tube b foot (foot-Vec3.up*0.12) 0.35 12 rubber
            // Ein Paar geschützter Kontaktspitzen statt eines freibrennenden Lichtbogens.
            let basePos = v (s*0.33) -0.79 -2.
            let point = mantisProbe+v (s*0.22) 0. 0.
            tube b basePos (Vec3.lerp basePos point 0.68) 0.185 10 gunmetal
            tube b (Vec3.lerp basePos point 0.6) point 0.092 10 alloy
            tube b (point+Vec3.unitZ*0.05) (point-Vec3.unitZ*0.05) 0.084 10 cold
        vent b (v 0. 1.125 0.59) 0.64 0.63
        tube b (v 0. 0.87 -0.55) (v 0. 1.29 -0.55) 0.44 12 steel
        dome b (v 0. 1.28 -0.55) 0.36 frame
        beam b (v 0. 1.35 -0.55) (v 0. 2.37 -0.3) 0.041 steel
        b.Box(v 0. 2.37 -0.3,v 0.064 0.064 0.064,cabin)
        engines b mantisDrives olive yellow
        navLights b mantisLights 0.11
        b.Build()
