namespace SpaceEngine

open System

/// Gemeinsame Bauteile der Jägerstudien der freien Werften.
module internal FighterParts =
    let v x y z = Vec3(x,y,z)
    let sides = [|-1.;1.|]
    let tau = Math.PI*2.
    let tube = IndustryMeshes.tube
    let beam = ProceduralMeshes.beam
    let ring n (p: Vec3) r h = ProceduralMeshes.ring(n,p.X,p.Y,p.Z,r,h)
    let paint = MeshColor.rgb
    let metal = MeshColor.metal
    let light = MeshColor.glow
    let tar = MeshColor.rubber 0.021 0.033 0.046
    let iron = metal 0.117 0.16 0.20
    let steel = metal 0.36 0.44 0.52
    let silver = metal 0.69 0.76 0.78
    let pearl = paint 0.81 0.826 0.79
    let ivory = paint 0.73 0.70 0.61
    let grey = paint 0.46 0.53 0.55
    let navy = paint 0.053 0.104 0.184
    let red = paint 0.65 0.064 0.04
    let ember = paint 0.95 0.34 0.062
    let gold = metal 0.89 0.52 0.174
    let amber = light 1. 0.46 0.039 0.91
    let ice = light 0.25 0.82 1. 0.96
    let blue = v 0.16 0.58 1.
    let ion = v 0.02 0.92 0.94
    let violet = v 0.61 0.28 1.
    let flame = v 1. 0.23 0.044
    let smoke = MeshColor.glass 0.042 0.113 0.153 0.06
    let hot (c: Vec3) = light c.X c.Y c.Z 0.98
    let pair x y z r = [|for s in sides -> v (x*s) y z,r|]

    // Außenliegende Leitungen mit geklemmten Kupplungen an den Übergängen.
    let conduit b (pts: Vec3[]) r jacket =
        for i in 1..pts.Length-1 do
            let a,c = pts.[i-1],pts.[i]
            tube b a c r 7 jacket
            tube b a (Vec3.lerp a c 0.12) (r*1.38) 8 steel
            tube b (Vec3.lerp a c 0.91) c (r*1.42) 8 iron

    let optic b (basePos: Vec3) (axis: Vec3) r lens =
        let at k = basePos+axis*(k*r)
        for a,z,w,c in [0.,0.46,1.14,iron;0.43,0.65,1.,silver;0.63,0.78,0.82,tar;0.77,0.85,0.59,lens] do
            tube b (at a) (at z) (r*w) 12 c
        tube b (at 0.86) (at 0.9) (0.193*r) 8 (light 0.92 1. 1. 1.)

    let grille (b: MeshBuilder) (p: Vec3) slope w length count color =
        let at x t = p+v x (t*slope*length) (length*t)
        let corners = [|at -w -0.5;at w -0.5;at w 0.5;at -w 0.5|]
        b.Slab(corners,Array.create 4 0.014,Vec3.up,tar)
        for i in 1..count do
            let z = float i / float (count+1) - 0.5
            let start x = at x z + v 0. 0.02 0.
            beam b (start (-0.89*w)) (start (0.89*w)) 0.014 (if i=1 then color else steel)

    // Blechtafeln mit schmalem Spalt, dunkler Fase und heller Deckfläche.
    let plate b (face: Vec3[]) normal color =
        let mid = Array.reduce (+) face / float face.Length
        let pts = face |> Array.map (fun p -> Vec3.lerp p mid 0.014)
        ProceduralMeshes.armorPanel b pts normal 0.009 color iron

    let body (b: MeshBuilder) x color stations =
        let skin = stations |> Array.map (fun (z,w,lo,hi) -> ProceduralMeshes.hullSection x z w lo hi)
        b.Loft(skin,true,true,iron)
        for i in 1..skin.Length-1 do
            let a,c = skin.[i-1],skin.[i]
            for j in 0..7 do
                let k = (j+1)%8
                let n = Vec3.normalize (Vec3.cross (c.[j]-a.[j]) (a.[k]-a.[j]))
                let tint =
                    if j=4 then iron
                    elif j=3 || j=5 then steel
                    elif (i=1 || i=skin.Length-1) && (j=2 || j=6) then grey
                    else color
                plate b [|a.[j];a.[k];c.[k];c.[j]|] n tint

    let glass (b: MeshBuilder) z len w y h tint rim =
        let sections =
            [| 0.,0.24,0.12; 0.15,0.74,0.53; 0.43,1.,0.97
               0.70,0.98,1.; 0.91,0.87,0.78; 1.,0.63,0.38 |]
        let hoop (d,width,height) =
            [|for i in 0..8 ->
                  let a = Math.PI*float i/8.
                  v (width*w*cos a) (y+height*h*sin a) (z+d*len)|]
        let ribs = Array.map hoop sections
        b.Loft(ribs,true,true,tint)
        // Glas liegt im Rahmen, die Schweller sitzen auf dem Rumpf.
        for i in [0;2;4;5] do
            for k in 0..7 do beam b ribs.[i].[k] ribs.[i].[k+1] (0.057*w) rim
        for k in [0;1;7;8] do
            for i in 0..4 do beam b ribs.[i].[k] ribs.[i+1].[k] (0.055*w) rim
        for s in sides do
            let p = v (s*w*0.94) y (z+len*0.59)
            b.Box(p,v 0.035 0.049 (len*0.18),iron)
            b.Box(p+v (s*0.036) 0. 0.,v 0.008 0.011 (len*0.076),amber)
            let hinge = v (s*0.878*w) (y+0.192*h) (z+0.891*len)
            optic b hinge (v s 0. 0.) (0.121*w) steel

    // Flügelstationen von innen nach außen. Jede hat eine eigene Pfeilung,
    // V-Stellung und Stärke. Dunkle Einläufe und austauschbare Ruder sitzen hinten.
    let foil (b: MeshBuilder) s main stripe points =
        let at (x,y,nose,tail,h) u dy = v (s*x) (y+h*dy) (nose+(tail-nose)*u)
        for i in 1..Array.length points-1 do
            let a,c = points.[i-1],points.[i]
            let pt u t dy = Vec3.lerp (at a u dy) (at c u dy) t
            let shape d = [|at a 0. d; at a 1. d; at c 1. d; at c 0. d|]
            b.Hexahedron(Array.append (shape -1.) (shape 1.),iron)
            for u,w,color in [0.,0.09,stripe;0.09,0.69,main;0.69,0.76,steel;0.76,1.,main] do
                let profile t k = [|pt u t k;pt w t k;pt w 1. k;pt u 1. k|]
                plate b (profile 0. 1.) Vec3.up color
                plate b (profile 0. -1.) (-Vec3.up) (if u>0.7 then iron else main)
            if i=Array.length points-1 then
                let band lo hi =
                    [|pt 0.11 lo 1.;pt 0.67 lo 1.;pt 0.67 hi 1.;pt 0.11 hi 1.|]
                    |> Array.map (fun p -> p+Vec3.up*0.013)
                plate b (band 0.69 0.85) Vec3.up stripe
                plate b (band 0.89 0.93) Vec3.up stripe
                b.Box(at c 0.73 0.,v 0.027 0.027 0.08,if s<0. then light 1. 0.025 0.01 1. else light 0.04 1. 0.38 1.)
            else
                for j in 1..4 do
                    let u = 0.77+float j*0.042
                    beam b (pt u 0.16 1.+v 0. 0.016 0.) (pt u 0.59 1.+v 0. 0.016 0.) 0.012 tar
            // Wartungsdeckel und zwei Verschlüsse auf den größeren Flügelfeldern.
            if Vec3.length (pt 0.42 0. 1. - pt 0.42 1. 1.) > 0.62 &&
               Vec3.length (pt 0. 0.5 1. - pt 1. 0.5 1.) > 0.69 then
                let top u t h = pt u t 1. + Vec3.up*h
                let hatch a d y color =
                    let face = [|top (0.46-a) (0.4-d) y; top (0.46+a) (0.4-d) y
                                 top (0.46+a) (0.4+d) y; top (0.46-a) (0.4+d) y|]
                    b.Slab(face,Array.create 4 0.004,Vec3.up,color)
                hatch 0.124 0.116 0.015 iron
                hatch 0.11 0.102 0.022 main
                for t in [0.341;0.459] do beam b (top 0.382 t 0.029) (top 0.427 t 0.029) 0.009 steel

    let fin (b: MeshBuilder) x y z h lean len color trim =
        let p a t = v (x+t*lean) (y+t*h) (z+len*(a+t*(0.62-0.44*a)))
        let band lo hi tint =
            b.Slab([|p 0. lo; p 1. lo; p 1. hi; p 0. hi|],[|0.048;0.048;0.031;0.031|],Vec3.unitX,tint)
        band 0. 0.18 iron
        band 0.18 0.78 color
        band 0.78 0.89 trim
        band 0.89 1. color

    let cannon (b: MeshBuilder) x y muzzle length r =
        let at t = v x y (muzzle+t*length)
        tube b (at 0.04) (at 1.) (0.66*r) 8 iron
        for a,c,width,tint in [0.,0.15,1.,steel;0.19,0.25,0.87,steel;0.62,0.85,1.08,steel;0.84,0.98,1.24,tar] do
            tube b (at a) (at c) (r*width) 10 tint
        tube b (at -0.003) (at 0.) (0.68*r) 10 tar
        b.Box(at 0.94,v (r*1.52) (r*1.54) (0.145*length),iron)
        b.Box(at 0.97+v 0. (r*1.55) 0.,v (r*0.51) 0.009 (0.08*length),amber)

    let drive (b: MeshBuilder) (p: Vec3,r) tint color =
        let at z = p + v 0. 0. (r*z)
        let shell z0 z1 r0 r1 c =
            b.Loft([|ring 12 (at z0) (r0*r) (r0*r);ring 12 (at z1) (r1*r) (r1*r)|],true,true,c)
        shell -3.72 -3.05 0.57 1.17 iron
        shell -3.05 -1.37 1.17 1.26 color
        shell -1.37 -0.89 1.24 1.02 iron
        shell -0.93 -0.11 1.02 1.13 steel
        for z in [-2.87;-1.62;-0.81;-0.46] do
            shell z (z+0.12) (if z< -1. then 1.27 else 1.14) (if z< -1. then 1.27 else 1.14) iron
        shell -0.22 -0.13 1.15 1.15 (hot tint)
        shell -0.12 -0.04 0.93 0.95 tar
        shell -0.045 0. 0.75 0.81 (hot tint)
        shell -0.015 0.012 0.503 0.435 iron
        shell 0.011 0.026 0.365 0.31 ice
        for j in 0..7 do
            let a = float j*tau/8.
            let radial = v (cos a) (sin a) 0.
            beam b (at -2.72+radial*(1.17*r)) (at -1.46+radial*(1.27*r)) (0.104*r) steel
            beam b (at -2.54+radial*(1.293*r)) (at -1.84+radial*(1.358*r)) (0.028*r) (hot tint)
        for j in 0..15 do
            let a = float j*tau/16.
            let blade angle t radius = at t + v (cos angle) (sin angle) 0. * (radius*r)
            let petal = [|blade (a-0.18) -0.88 1.14;blade (a+0.18) -0.88 1.14
                          blade (a+0.12) -0.269 1.175;blade (a-0.12) -0.269 1.175|]
            b.Slab(petal,Array.create 4 (0.034*r),v (cos a) (sin a) 0.,if j%2=0 then steel else silver)

    let intake (b: MeshBuilder) x y z w h rim =
        let at d = v x y (z+d)
        b.Box(at 0.,v w h 0.094,rim)
        b.Box(at -0.091,v (w*0.78) (h*0.75) 0.028,tar)
        for i in -1..1 do b.Box(at -0.123+v 0. (float i*h*0.4) 0.,v (w*0.68) 0.012 0.025,iron)

    let face = v 0. 0. -1.
    let bronze = metal 0.48 0.286 0.157
    let ash = paint 0.255 0.28 0.31
    let pale = paint 0.66 0.685 0.69
    let signal = paint 0.97 0.55 0.13
    let ruby = light 0.96 0.049 0.012 0.78
    let frost = v 0.24 0.65 1.

    // Lack und Beschläge folgen der Neigung der jeweiligen Panzerplatte.
    let deck (p: Vec3) slope x z height = p+v x (z*slope+height) z

    let stripe (b: MeshBuilder) (a: Vec3) (c: Vec3) (normal: Vec3) width color =
        let w = Vec3.normalize (Vec3.cross (c-a) normal)*width
        b.PolygonOutward([|a-w;a+w;c+w;c-w|],a-normal,color)

    // Aufgesprühte zweistellige Typnummer, von der Bugseite aus lesbar.
    let stencil b p slope size number color =
        let strokes = [|"abcdef";"bc";"abdeg";"abcdg";"bcfg";"acdfg";"acdefg";"abc";"abcdefg";"abcdfg"|]
        for offset,digit in [-0.73,number/10;0.73,number%10] do
            let pt x y = deck p slope (-(offset+x)*size) (y*size) 0.003
            let line key a c =
                if strokes.[digit].Contains(key:string) then stripe b a c Vec3.up (size*0.117) color
            for key,y in ["a",1.;"g",0.;"d",-1.] do line key (pt -0.452 y) (pt 0.452 y)
            for x,upper,lower in [0.47,"b","c";-0.47,"f","e"] do
                line upper (pt x 0.916) (pt x 0.088)
                line lower (pt x -0.088) (pt x -0.916)

    let caution b p slope step color =
        let at x z h = deck p slope (step*x) (step*z) h
        stripe b (at -2.63 0. 0.) (at 2.63 0. 0.) Vec3.up (step*0.62) tar
        for i in -2..2 do
            stripe b (at (float i-0.3) -0.46 0.003) (at (float i+0.3) 0.46 0.003) Vec3.up (step*0.235) color

    // Verschraubter Revisionsdeckel mit abgeschnittenen Ecken und zwei Scharnieren.
    let access (b: MeshBuilder) p slope w l color =
        let pt x z h = deck p slope (x*w) (z*l) h
        let edge r h =
            [|for x,z in [-0.77,-1.;0.77,-1.;1.,-0.69;1.,0.69;0.77,1.;-0.77,1.;-1.,0.69;-1.,-0.69] ->
                  pt (r*x) (r*z) h|]
        b.Loft([|edge 1. -0.023;edge 1. 0.009;edge 0.91 0.022|],true,true,iron)
        b.Loft([|edge 0.858 0.019;edge 0.827 0.03|],false,true,color)
        for s in sides do
            beam b (pt (s*0.29) 0.886 0.027) (pt (s*0.611) 0.886 0.027) 0.019 steel
            tube b (pt (s*0.605) -0.614 0.029) (pt (s*0.605) -0.614 0.037) 0.023 6 tar
        stripe b (pt -0.183 -0.559 0.034) (pt 0.183 -0.559 0.034) Vec3.up 0.014 iron

    let vent (b: MeshBuilder) (p: Vec3) side h l count rim =
        let at x y z = p+v (side*x) (h*y) (l*z)
        b.Box(at 0. 0. 0.,v 0.038 h l,rim)
        b.Box(at 0.039 0. 0.,v 0.012 (h*0.84) (l*0.914),tar)
        for i in 1..count do
            let z = 1.68*float i/float (count+1)-0.84
            beam b (at 0.06 -0.77 (z-0.064)) (at 0.06 0.77 (z+0.064)) 0.015 steel

    let jacket (b: MeshBuilder) (p: Vec3) r l color =
        let at t = p+v 0. 0. (l*t)
        tube b p (at 1.) (r*0.867) 12 tar
        for t in [0.;0.763] do tube b (at t) (at (t+0.217)) r 12 color
        for i in 0..7 do
            let a = tau*float i/8.
            let d = v (r*cos a) (r*sin a) 0.*0.897
            beam b (at 0.176+d) (at 0.824+d) (r*0.097) steel

    // Gepanzerter Sichtstand mit drei geneigten Frontscheiben und Dachstegen.
    let cabin (b: MeshBuilder) z len w y h tint rim =
        let ribs =
            [|for t,width,height in [0.,0.72,0.22;0.19,0.87,0.61;0.46,1.,1.;0.79,1.,1.;1.,0.88,0.68] ->
                let p x dy = v (x*width*w) (y+dy*h*height) (z+t*len)
                [|p -1. 0.;p -0.91 0.72;p -0.63 1.;p 0.63 1.;p 0.91 0.72;p 1. 0.|]|]
        b.Loft(ribs,true,true,tint)
        for i in 0..4 do
            for k in 0..4 do
                beam b ribs.[i].[k] ribs.[i].[k+1] (w*0.058) rim
            if i>0 then
                for k in 0..5 do
                    beam b ribs.[i-1].[k] ribs.[i].[k] (w*0.052) rim
            // Eingelassene Haltebolzen in den seitlichen Streben.
            for k in [1;4] do
                let d = if k=1 then -1. else 1.
                let at t = ribs.[i].[k]+v (d*t*w) (t*w*0.42) 0.
                tube b (at 0.031) (at 0.075) (w*0.041) 6 iron
        for s in sides do
            beam b (v (s*w*0.85) y (z+len*0.12)) (v (s*w) y (z+len*0.85)) 0.042 iron

    let hatch (b: MeshBuilder) (p: Vec3) w l color =
        b.Box(p,v w 0.016 l,iron)
        b.Box(p+v 0. 0.019 0.,v (w*0.91) 0.01 (l*0.92),color)
        for s in sides do
            b.Box(p+v (s*w*0.54) 0.031 (-l*0.54),v (w*0.127) 0.006 0.028,tar)
        b.Box(p+v 0. 0.031 (l*0.6),v (w*0.26) 0.008 0.017,steel)
