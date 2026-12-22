namespace SpaceEngine

open System
open FighterParts

/// Frachterstudien der freien Werften. Die Kupplung sitzt am Lastträger.
/// Die Gnat behält ihr eigenes Mesh und wird nur für die Vorschau angelegt.
[<RequireQualifiedAccess>]
module FreighterStudies =
    type Dock =
        { Craft: FighterStudies.Study; Position: Vec3; Release: Vec3 }

    type Study =
        { Model: FighterStudies.Study; Credits: int; ClassName: string
          Capacity: string; Range: string; Dock: Dock option }

    let private study code name role credits size capacity range detail hull jets tint dock =
        let mesh () =
            let b = MeshBuilder()
            hull b
            b.Build()
        { Model={ Code=code;Name=name;Role=role;Detail=detail;Mesh=mesh;Jets=jets;Light=tint }
          Credits=credits; ClassName=size; Capacity=capacity; Range=range; Dock=dock }

    let private ochre = paint 0.879 0.546 0.172
    let private brick = paint 0.59 0.197 0.118
    let private sage = paint 0.345 0.413 0.294
    let private marine = paint 0.132 0.341 0.403
    let private deep = paint 0.152 0.223 0.291
    let private chalk = paint 0.785 0.801 0.792
    let private night = MeshColor.glass 0.032 0.102 0.143 0.16
    let private aft = v 0. 0. 1.
    let private aqua = light 0.12 0.83 0.88 0.84

    // Versenkte Anschlussbuchse mit beleuchtetem Sicherungsring.
    let private socket b (p: Vec3) (axis: Vec3) r caseColor lamp =
        let at t = p+axis*(r*t)
        for a,z,w,c in [-0.16,0.1,1.,iron;0.09,0.19,0.91,caseColor;0.18,0.21,0.694,tar
                        0.207,0.241,0.522,lamp;0.239,0.263,0.369,iron] do
            tube b (at a) (at z) (r*w) 12 c

    // Greifbügel mit zwei Füßen. Die Grifffläche bleibt über dem Blech frei.
    let private handle b (p: Vec3) (across: Vec3) (outward: Vec3) tint =
        let top = p+outward
        for s in sides do
            let foot = p+across*s
            beam b (foot-outward*0.19) (foot+outward) 0.031 iron
        beam b (top-across) (top+across) 0.023 tint

    let private berth z =
        { Craft=FighterStudies.nanoGnat; Position=v 0. 0. (z-FighterStudies.gnatCouplingZ)
          Release=face*2.35 }

    // Gemeinsamer Druckring mit verriegelbarer Schleuse. Die vier Gondeln
    // der Gnat stehen etwas über die Kontaktfläche hinaus. Der Rand weitet
    // sich deshalb erst hinter den Düsen zur tragenden Traverse auf.
    let private collar (b: MeshBuilder) dock width h color =
        let z = dock.Position.Z+FighterStudies.gnatCouplingZ
        let at d = v 0. 0. (z+d)
        let layer a c r tint = tube b (at a) (at c) r 16 tint
        layer 0.32 0.71 0.73 iron
        layer 0.291 0.329 0.739 silver
        layer 0.171 0.294 0.67 color
        layer 0.14 0.206 0.594 steel
        layer 0.131 0.152 0.573 ember
        layer 0.127 0.136 0.473 tar
        // Der Außenring berührt die Heckplatte. Die sechs Streben der
        // Glaskugel laufen in der mittigen Aussparung vor dem Schott aus.
        let lip i =
            let a = tau*float i/16.
            let point r t = at t+v (cos a*r) (sin a*r) 0.
            [|point 0.409 0.;point 0.461 0.;point 0.551 0.134;point 0.409 0.134|]
        for i in 0..15 do
            b.Hexahedron(Array.append (lip i) (lip (i+1)),if i%4=0 then bronze else steel)
        // Zwei Schotthälften und Leuchten bleiben auch ohne Kapsel sichtbar.
        for s in sides do
            b.Box(v (s*0.142) 0. (z+0.122),v 0.134 0.244 0.006,ash)
            b.Box(v (s*0.143) 0. (z+0.115),v 0.094 0.026 0.002,signal)
            let pt x y d = v (s*x) y (z+d)
            for d in sides do
                beam b (pt 0.355 (d*0.341) 0.439) (pt width (d*h) 0.923) 0.094 steel
                beam b (pt 0.42 (d*0.394) 0.47) (pt (width*0.94) (d*h) 0.849) 0.041 color
            for y in [-0.214;0.214] do
                let basePt = pt 0.492 y 0.132
                b.Box(basePt,v 0.071 0.064 0.09,ember)
                b.Box(basePt+face*0.096,v 0.044 0.02 0.011,ice)
        for i in 0..7 do
            let a = tau*float i/8.
            let d = v (cos a) (sin a) 0.
            beam b (at 0.192+d*0.644) (at 0.511+d*0.748) 0.055 bronze
            let q = at 0.087+d*0.656
            tube b q (q+aft*0.252) 0.066 8 iron
            tube b q (q+face*0.024) 0.048 8 (if i%2=0 then ice else signal)
            beam b (at 0.13+d*0.54) (at 0.13+d*0.656) 0.049 steel

    // Die Zellen haben Rahmen, Sicken, Eckbeschläge und eine Frachtkennung.
    let private load (b: MeshBuilder) (p: Vec3) w h l color =
        let at x y z = p+v (w*x) (h*y) (l*z)
        b.Box(p,v w h l,color)
        for s in sides do
            for d in sides do
                beam b (at s d -1.) (at s d 1.) 0.034 iron
                beam b (at s -1. d) (at s 1. d) 0.034 steel
                beam b (at -1. s d) (at 1. s d) 0.034 steel
                for t in sides do b.Box(at s d t,v 0.056 0.056 0.056,bronze)
            for j in -2..2 do
                let z = float j*0.306
                b.Box(at s 0. z,v 0.018 (0.826*h) (0.056*l),color)
                b.Box(at 0. s z,v (0.86*w) 0.016 (0.056*l),color)
            b.Box(at s 0.49 -0.544,v 0.022 (h*0.228) (l*0.239),iron)
            b.Box(at s 0.49 -0.544+v (s*0.024) 0. 0.,v 0.005 (h*0.187) (l*0.19),ivory)
            // Nur die zugängliche Außenseite trägt die diagonale Stapelmarke.
            if p.X*s>=0. then
                let decal y z = at s y z+v (s*0.024) 0. 0.
                for z in [0.286;0.488] do
                    stripe b (decal -0.79 z) (decal -0.431 (z+0.192)) (v s 0. 0.) 0.035 ivory
                b.Box(at s 0.732 0.612,v 0.026 0.047 0.121,iron)
                b.Box(at s 0.732 0.612+v (s*0.029) 0. 0.,v 0.008 0.019 0.068,aqua)
            for j in 0..2 do
                b.Box(at s (0.39+float j*0.095) -0.536+v (s*0.031) 0. 0.,v 0.003 0.012 (l*0.119),iron)

    let private mast (b: MeshBuilder) (p: Vec3) height =
        tube b p (p+v 0. 0.095 0.) 0.083 8 steel
        tube b p (p+v 0. height 0.) 0.017 6 iron
        b.Box(p+v 0. height 0.,v 0.027 0.035 0.027,ruby)

    let private bridge (b: MeshBuilder) (p: Vec3) w color =
        let section z a lo hi = ProceduralMeshes.hullSection p.X (p.Z+z*w) (a*w) (p.Y+lo*w) (p.Y+hi*w)
        b.Loft([|section -0.61 0.79 -0.39 0.;section 0.474 0.845 -0.421 0.|],true,true,steel)
        b.Loft([|section -0.72 0.827 0. 0.282;section 0.571 0.918 0. 0.282|],true,true,night)
        for i in -3..3 do
            let x = w*float i*0.198
            beam b (p+v x 0. (-w*0.724)) (p+v x (0.289*w) (-w*0.724)) 0.02 iron
        for s in sides do
            for i in 0..3 do
                let t = float i*0.29
                let at y = p+v (s*w*(0.841+0.07*t)) (y*w) ((t-0.534)*w)
                beam b (at 0.) (at 0.28) 0.021 iron
        b.Loft([|section -0.808 0.895 0.283 0.442;section 0.648 0.974 0.283 0.442|],true,true,color)
        access b (p+v 0. (w*0.443) 0.) 0. (w*0.31) (w*0.37) pale
        for s in sides do
            let at x y z = p+v (s*x*w) (y*w) (z*w)
            grille b (at 0.568 0.451 -0.162) 0. (w*0.144) (w*0.551) 5 steel
            b.Box(at 0.609 0.341 -0.807,v (w*0.116) 0.019 0.023,if s<0. then ruby else ice)
            beam b (at 0.835 0.238 -0.618) (at 0.91 0.238 0.495) 0.018 steel
            beam b (at 0.241 0.004 -0.734) (at 0.577 0.004 -0.734) 0.012 aqua
            b.Box(at 0.587 -0.128 -0.615,v (w*0.094) (w*0.054) 0.041,iron)
            b.Box(at 0.587 -0.128 -0.615+face*0.044,v (w*0.068) (w*0.027) 0.01,amber)
        socket b (p+v 0. (w*0.476) 0.) Vec3.up (w*0.159) steel aqua
        mast b (p+v (-w*0.491) (w*0.436) (w*0.239)) (w*0.628)
        mast b (p+v (w*0.543) (w*0.436) (w*0.377)) (w*0.446)

    // SC-01 · Ein einziger Frachtwürfel in einer diagonal verspannten Wiege.
    let private nanoDock = berth -1.557
    let private nanos = Array.append (pair 1.645 0.043 1.523 0.351) (pair 0.692 0.052 2.586 0.486)
    let private nano (b: MeshBuilder) =
        collar b nanoDock 0.941 0.82 ochre
        load b (v 0. 0. 0.21) 0.94 0.793 0.824 ochre
        body b 0. ivory [|1.027,1.176,-0.87,0.872;1.422,1.127,-0.82,0.864;1.883,0.911,-0.598,0.586|]
        stencil b (v 0. 0.884 1.229) -0.02 0.134 1 iron
        // Zentrales Spannschloss an der Kreuzung der oberen Diagonalen.
        socket b (v 0. 0.913 0.209) Vec3.up 0.199 bronze amber
        for s in sides do
            let at x y z = v (s*x) y z
            for d in sides do
                let edge z = at 1.009 (d*0.867) z
                beam b (edge -0.676) (edge 1.11) 0.068 steel
                beam b (edge -0.62) (at 1.009 (-d*0.867) 1.07) 0.046 iron
                beam b (edge -0.662) (v (-s*1.009) (d*0.867) 1.081) 0.043 steel
                b.Box(edge -0.652,v 0.11 0.103 0.133,ivory)
                let diagonal = at 1.009 (-d*0.867) 1.07
                for t in [0.186;0.749] do
                    let point k = Vec3.lerp (edge -0.62) diagonal (t+k)
                    beam b (point 0.) (point 0.077) 0.066 bronze
                socket b (edge -0.652+face*0.134) face 0.084 steel amber
                b.Box(edge -0.152,v 0.084 0.084 0.137,ochre)
                b.Box(edge 0.589,v 0.084 0.084 0.081,bronze)
            b.Box(at 1.028 0. 0.223,v 0.067 0.141 0.128,bronze)
            optic b (at 1.089 0. 0.223) (v s 0. 0.) 0.081 amber
            let x = s*1.645
            b.Box(at 1.193 0. 0.441,v 0.343 0.203 0.435,iron)
            body b x ivory [|-0.477,0.295,-0.386,0.397;-0.106,0.413,-0.457,0.488;0.821,0.397,-0.388,0.49|]
            intake b x 0. -0.441 0.257 0.339 steel
            vent b (at 2.039 0.064 0.372) s 0.176 0.264 5 bronze
            caution b (at 1.645 0.46 -0.291) 0.245 0.081 ochre
            grille b (at 1.645 0.503 0.337) 0. 0.182 0.518 5 amber
            handle b (at 1.645 0.495 0.738) (v 0.128 0. 0.) (v 0. 0.069 0.) ochre
            for dx in [1.399;1.891] do
                conduit b [|at dx 0.462 -0.174;at dx 0.559 0.037
                            at dx 0.557 0.571;at dx 0.439 0.785|] 0.031 bronze
            caution b (at 0.499 0.885 1.223) -0.02 0.069 ochre
            b.Box(at 1.986 -0.044 -0.222,v 0.038 0.082 0.093,iron)
            optic b (at 1.981 -0.044 -0.307) face 0.069 amber
            fin b x -0.23 0.078 -0.599 (s*0.516) 0.698 ivory ochre
            fin b (s*0.742) 0.601 1.106 0.949 (s*0.471) 0.831 ivory ochre
        for jet in nanos do drive b jet blue ash

    // TR-05 · Geschlossener Lastblock zwischen langen Triebwerksholmen.
    let private mules = pair 1.784 0.074 3.058 0.397
    let private mule (b: MeshBuilder) =
        let olive = paint 0.457 0.491 0.317
        body b 0. sage [|-3.224,0.268,-0.348,-0.034;-2.254,0.527,-0.477,0.294;-1.252,0.689,-0.521,0.579;
                         -0.817,0.798,-0.644,0.709;1.267,0.803,-0.649,0.708;2.424,0.619,-0.492,0.43|]
        cabin b -3.067 1.956 0.413 -0.016 0.663 night olive
        stencil b (v 0. 0.723 -0.474) 0. 0.181 5 ivory
        access b (v 0. 0.72 0.528) 0. 0.414 0.452 olive
        socket b (v 0. 0.751 0.567) Vec3.up 0.214 steel amber
        intake b 0. -0.186 -3.155 0.171 0.123 steel
        caution b (v 0. 0.72 -0.177) 0. 0.079 ivory
        for z in [-0.823;0.;1.119] do
            let rib t = ProceduralMeshes.hullSection 0. (z+t) 0.844 -0.697 0.756
            b.Loft([|rib -0.063;rib 0.063|],false,false,iron)
        let hub = v 0. 1.013 1.726
        tube b (v 0. 0.51 1.726) hub 0.104 10 steel
        let axis = Vec3.normalize (v -0.52 0.73 -0.45)
        let u = Vec3.normalize (Vec3.cross axis Vec3.up)
        let w = Vec3.cross axis u
        let rim r i =
            let a = tau*float i/16.
            hub+u*(r*cos a)+w*(r*sin a)+axis*(r*r*1.03)
        for i in 0..15 do
            let strip r t = [|rim r i;rim t i;rim t (i+1);rim r (i+1)|]
            for r,t in [0.048,0.225;0.225,0.408] do
                b.Slab(strip r t,Array.create 4 0.014,axis,if i%4=0 then pale else ivory)
            beam b (rim 0.408 i) (rim 0.408 (i+1)) 0.019 steel
            if i%4=0 then beam b (rim 0.397 i) (hub+axis*0.324) 0.012 iron
        tube b hub (hub+axis*0.348) 0.055 8 steel
        optic b (hub+axis*0.342) axis 0.047 ice
        for i in 0..15 do
            beam b (rim 0.224 i+axis*0.016) (rim 0.224 (i+1)+axis*0.016) 0.008 bronze
        for i in [2;6;10;14] do
            b.Box(rim 0.409 i,v 0.026 0.026 0.026,ochre)
        for p,r in mules do
            let x,s = p.X,float(sign p.X)
            // Beschlagene Leitungen und Druckstempel über beiden Querträgern.
            let pt dx y z = v (s*dx) y z
            conduit b [|pt 0.485 0.621 -1.032;pt 0.516 0.804 -0.704
                        pt 0.516 0.801 0.894;pt 0.476 0.633 1.297|] 0.04 bronze
            for z in [-0.499;0.339;0.831] do
                b.Box(pt 0.516 0.779 z,v 0.069 0.071 0.029,steel)
            optic b (pt 0.361 -0.119 -2.876) face 0.076 amber
            for z in [-1.132;1.032] do
                b.Box(v (s*1.011) -0.021 z,v 0.577 0.204 0.3,steel)
                b.Box(v (s*1.011) 0.185 z,v 0.29 0.031 0.231,olive)
                for dz in [-0.176;0.176] do
                    let at dx = pt dx 0.284 (z+dz)
                    tube b (at 0.528) (at 1.565) 0.068 8 steel
                    tube b (at 0.764) (at 1.104) 0.086 8 bronze
                    tube b (at 1.224) (at 1.441) 0.091 8 iron
            body b x olive [|-2.047,0.306,-0.29,0.357;-1.617,0.426,-0.414,0.486;
                             -0.519,0.447,-0.421,0.521;0.973,0.452,-0.423,0.527;2.297,0.402,-0.336,0.436|]
            intake b x 0.041 -1.989 0.252 0.264 iron
            grille b (v x 0.519 -1.113) 0.032 0.189 0.472 5 sage
            access b (v x 0.533 0.164) 0. 0.24 0.406 sage
            for z in [-0.442;0.822] do
                handle b (v x 0.531 z) (v 0.164 0. 0.) (v 0. 0.078 0.) ochre
            caution b (v x 0.45 -1.765) 0.3 0.089 ivory
            socket b (v x 0.502 1.482) Vec3.up 0.221 sage aqua
            vent b (pt 2.192 0.019 1.343) s 0.129 0.327 5 sage
            vent b (v (s*2.221) 0. -0.663) s 0.163 0.365 6 steel
            foil b s sage olive [|2.,0.015,0.233,1.799,0.126;2.882,-0.144,1.17,1.473,0.041|]
            beam b (v (s*0.233) -0.227 -2.943) (v (s*0.233) -0.282 -3.604) 0.024 steel
            drive b (p,r) blue sage

    // FC-12 · Flacher Kurier mit Unterflurfächern und gepfeiltem Leitwerk.
    let private packs = pair 0.884 0.199 2.608 0.357
    let private swiftPack (b: MeshBuilder) =
        body b 0. pearl [|-3.535,0.124,-0.18,-0.039;-2.648,0.543,-0.31,0.244;-1.522,0.705,-0.356,0.449;
                          -0.215,0.883,-0.464,0.559;1.319,0.737,-0.419,0.492;2.117,0.473,-0.254,0.235|]
        glass b -3.095 2.186 0.372 0.175 0.455 smoke steel
        grille b (v 0. 0.534 0.704) -0.043 0.245 0.574 6 ember
        access b (v 0. 0.557 -0.356) 0.084 0.269 0.291 ivory
        for p,r in packs do
            let x,s = p.X,float(sign p.X)
            foil b s pearl ember [|0.337,-0.02,-2.783,1.773,0.178;1.13,0.045,-1.363,1.379,0.237;
                                   2.617,0.04,0.149,1.156,0.111;3.091,-0.071,0.62,0.873,0.045|]
            let pt dx y z = v (s*dx) y z
            // Durchgehendes Kurierband über der Rumpffase und am Flügelansatz.
            let belt z =
                let t = (z+2.648)/1.126
                let w = 0.543+0.162*t
                let hi = 0.244+0.205*t
                let shoulder = hi+0.017
                let edge = hi-0.23*(hi+0.31+0.046*t)
                [|pt 0.302 shoulder z;pt (w*0.74) shoulder z
                  pt (w+0.013) (edge+0.012) z|]
            for z,len in [-1.987,0.189;-1.743,0.043] do
                let a,c = belt z,belt (z+len)
                for j in 0..1 do
                    let outline = [|a.[j];a.[j+1];c.[j+1];c.[j]|]
                    b.PolygonOutward(outline,a.[j]-Vec3.up,if len>0.1 then ember else iron)
            for dx in [0.421;0.473] do
                let at z = pt dx (0.462+0.084*(z+1.522)) z
                beam b (at -1.368) (at -0.721) 0.018 grey
                beam b (at -1.122) (at -0.961) 0.021 ice
            let top dx z = pt dx (0.294-(dx-1.13)*0.088) z
            for dx in [1.874;1.961] do
                stripe b (top dx -0.486) (top (dx+0.125) 0.444) Vec3.up 0.023 steel
            let sweep u t =
                let dx = 2.163+0.295*u
                let front = -1.363+(dx-1.13)*1.017
                top dx (front+0.19+t*0.851)
            for lo,hi,c in [0.,0.183,iron;0.278,1.,ember] do
                b.PolygonOutward([|sweep lo 0.;sweep hi 0.;sweep hi 1.;sweep lo 1.|],pt 2.243 -0.11 0.324,c)
            grille b (top 1.587 0.693) 0. 0.158 0.376 4 ember
            optic b (pt 3.08 -0.068 0.49) face 0.055 (if s<0. then ruby else aqua)
            body b x pearl [|-0.469,0.254,0.146,0.533;0.039,0.368,0.077,0.701;
                             0.961,0.423,0.028,0.683;1.819,0.386,-0.15,0.542|]
            intake b x 0.364 -0.395 0.214 0.132 ember
            stencil b (pt 0.872 0.709 0.429) -0.021 0.132 12 iron
            vent b (pt 1.281 0.391 0.536) s 0.093 0.261 5 steel
            for dx in [0.772;0.962] do
                let at z = pt dx (0.693-0.163*(z-0.961)) z
                beam b (at 1.243) (at 1.636) 0.028 ember
            fin b x 0.473 0.462 1.112 (s*0.531) 1.292 pearl ember
            beam b (pt 3.08 -0.068 0.49) (pt 3.08 -0.068 1.02) 0.049 steel
            for z in [-0.795;0.386] do
                b.Box(pt 0.563 -0.349 z,v 0.323 0.144 0.51,iron)
                b.Box(pt 0.563 -0.492 z,v 0.277 0.019 0.462,ivory)
                b.Box(pt 0.563 -0.515 (z-0.32),v 0.28 0.012 0.049,ember)
                socket b (pt 0.563 -0.515 z) (-Vec3.up) 0.118 steel aqua
            drive b (p,r) frost chalk

    // FR-18 · Drei Doppelstellplätze hängen frei unter einem Längsträger.
    let private dartDock = berth -3.591
    let private darts = Array.append (pair 0.756 0.093 4.163 0.494) (pair 3.113 0.022 3.488 0.448)
    let private dartHauler (b: MeshBuilder) =
        collar b dartDock 0.813 0.68 ivory
        for d in sides do
            beam b (v -1.187 (d*0.653) -2.633) (v 1.187 (d*0.653) -2.633) 0.054 steel
        let loads = [|sage;grey;ochre;brick;brick;marine|]
        for j in 0..2 do
            let z = -1.939+float j*1.472
            let slope,y = if j=2 then 0.026,0.929 else 0.,0.905
            access b (v 0. y (z+0.303)) slope 0.164 0.181 ash
            stencil b (v 0. (y+0.033) (z+0.303)) slope 0.078 (j+1) ivory
            handle b (v 0. y (z-0.393)) (v 0.107 0. 0.) (v 0. 0.072 0.) ochre
            for i in 0..1 do
                let s = sides.[i]
                load b (v (s*0.638) 0. z) 0.557 0.589 0.661 loads.[2*j+i]
                for d in sides do
                    let q = v (s*0.663) 0.703 (z+d*0.549)
                    b.Box(q,v 0.441 0.059 0.061,steel)
                    b.Box(q+v (s*0.384) 0.007 0.,v 0.069 0.069 0.081,signal)
                    // Gelbe Schieber schließen die Greifer an den Containerösen.
                    let at x = q+v (s*x) 0.089 0.
                    tube b (at -0.353) (at 0.347) 0.038 8 silver
                    tube b (at -0.326) (at -0.035) 0.055 8 bronze
                    b.Box(at 0.384,v 0.043 0.022 0.052,iron)
                    b.Box(at 0.384+v 0. 0.025 0.,v 0.018 0.008 0.039,aqua)
                for d in sides do
                    let at y = v (s*1.231) y (z+d*0.477)
                    beam b (at -0.492) (at 0.503) 0.025 steel
                    beam b (at -0.131) (at 0.031) 0.041 bronze
        body b 0. steel [|-3.097,0.131,0.318,0.682;-2.505,0.291,0.616,0.892;
                          0.083,0.294,0.621,0.896;1.863,0.362,0.46,0.943|]
        for s in sides do
            beam b (v (s*0.213) 0.906 -2.568) (v (s*0.213) 0.906 1.673) 0.037 ivory
            beam b (v (s*0.188) -0.678 -2.629) (v (s*0.188) -0.678 1.737) 0.052 iron
            foil b s grey steel [|0.904,-0.039,1.729,3.535,0.281;1.909,0.032,1.842,3.099,0.167;
                                   3.033,0.035,1.994,2.904,0.11|]
            let x = s*3.113
            let at z = v x 0.022 z
            tube b (at 0.887) (at 2.464) 0.478 12 chalk
            for z in [0.913;1.22;2.087] do tube b (at z) (at (z+0.073)) 0.498 12 steel
            optic b (at 0.887) face 0.414 ice
            for j in 0..7 do
                let a = tau*(float j+0.5)/8.
                let d = v (cos a) (sin a) 0.
                let ridge z = at z+d*0.47
                beam b (ridge 0.991) (ridge 1.206) 0.037 bronze
                beam b (ridge 1.312) (ridge 2.092) 0.022 steel
                beam b (ridge 1.461+d*0.022) (ridge 1.647+d*0.022) 0.011 ice
            grille b (v x 0.504 1.668) 0. 0.169 0.512 5 steel
            conduit b [|v (s*0.837) 0.624 1.991;v (s*1.368) 0.414 2.071
                        v (s*1.891) 0.212 2.306;v (s*2.821) 0.158 2.484|] 0.057 bronze
        body b 0. grey [|1.645,1.041,-0.609,0.757;1.992,1.371,-0.665,0.803;
                         2.961,1.407,-0.634,0.691;3.426,1.108,-0.42,0.457|]
        bridge b (v 0. 0.949 2.41) 0.714 ivory
        for z in [-1.992;-0.514;0.971] do
            caution b (v 0. (if z>0. then 0.934 else 0.911) z) 0. 0.059 ochre
        for jet in darts do drive b jet frost chalk

    // CM-03 · Hermetischer Systemfrachter mit drei gepanzerten Drucksektionen.
    let private vanguards = Array.append (pair 2.395 -0.086 3.632 0.463) (pair 0.692 0.026 4.45 0.476)
    let private vanguard (b: MeshBuilder) =
        let slate = paint 0.314 0.407 0.528
        let pearlGrey = paint 0.521 0.599 0.668
        body b 0. deep [|-4.53,0.219,-0.457,-0.124;-3.772,0.593,-0.683,0.299;-2.623,1.203,-0.85,0.834;
                         -1.821,1.341,-0.899,1.047;1.453,1.355,-0.917,1.019;
                         2.946,1.294,-0.79,0.889;3.774,1.055,-0.545,0.604|]
        cabin b -4.327 2.143 0.597 -0.087 0.969 night steel
        for z in [-1.797;-0.704;0.396] do
            let rib dz = ProceduralMeshes.hullSection 0. (z+dz) 1.406 -0.949 1.087
            b.Loft([|rib 0.;rib 0.102;rib 0.981|],true,true,slate)
            b.Loft([|rib 0.046;rib 0.12|],false,false,steel)
            access b (v 0. 1.093 (z+0.547)) 0. 0.634 0.328 pearlGrey
            // Jeder Druckabschnitt besitzt eigene Manometer und einen Laufsteg.
            for j in 0..2 do
                let y = 0.779+float j*0.091
                let p = v 0. 1.104 (z+y)
                beam b (p-v 0.29 0. 0.) (p+v 0.29 0. 0.) 0.014 steel
            for s in sides do
                let x = s*1.411
                let pt dx y dz = v (s*dx) y (z+dz)
                grille b (pt 0.799 1.102 0.482) 0. 0.128 0.517 6 bronze
                handle b (pt 0.812 1.089 0.86) (v 0.09 0. 0.) (v 0. 0.065 0.) ivory
                for dz in [0.161;0.887] do
                    beam b (pt 1.003 1.077 dz) (pt 1.403 0.576 dz) 0.032 steel
                    beam b (pt 1.143 0.913 dz) (pt 1.232 0.794 dz) 0.039 bronze
                let slope = v (s*0.788) 0.615 0.
                socket b (pt 1.231 0.853 0.501) slope 0.141 deep amber
                b.Box(v x 0. (z+0.519),v 0.022 0.373 0.379,deep)
                b.Box(v (s*1.44) 0. (z+0.519),v 0.019 0.331 0.335,slate)
                b.Box(v (s*1.461) 0.231 (z+0.525),v 0.009 0.028 0.276,bronze)
                for dz in [0.333;0.674] do
                    b.Box(v (s*1.469) -0.271 (z+dz),v 0.026 0.046 0.071,steel)
                b.Box(v (s*1.47) -0.014 (z+0.526),v 0.017 0.056 0.133,iron)
                b.Box(pt 1.49 0. 0.529,v 0.009 0.016 0.074,aqua)
                handle b (pt 1.46 -0.044 0.283) (v 0. 0.082 0.) (v (s*0.064) 0. 0.) ivory
                optic b (v (s*1.367) -0.427 (z+0.153)) (v s 0. 0.) 0.071 amber
        bridge b (v 0. 1.161 2.234) 0.857 slate
        stencil b (v 0. 1.126 -0.157) 0. 0.216 3 navy
        for s in sides do
            let x = s*2.395
            let pt dx y z = v (s*dx) y z
            beam b (pt 0.418 0.626 -3.085) (pt 0.649 0.919 -2.303) 0.033 steel
            beam b (pt 0.28 -0.479 -3.861) (pt 0.28 -0.558 -4.928) 0.026 steel
            body b (s*0.895) slate [|-3.129,0.196,-0.516,0.383;-2.28,0.362,-0.739,0.756;-1.814,0.357,-0.685,0.759|]
            b.Box(pt 1.618 0. 2.214,v 0.569 0.228 0.56,steel)
            body b x slate [|1.074,0.393,-0.556,0.399;1.419,0.523,-0.653,0.533;2.793,0.501,-0.587,0.449|]
            intake b x -0.082 1.133 0.341 0.405 bronze
            caution b (pt 2.395 0.482 1.247) 0.387 0.102 ochre
            for d in sides do
                let pipe y z = pt (2.395+d*0.32) y z
                conduit b [|pipe 0.452 1.25;pipe 0.596 1.549;pipe 0.542 2.565;pipe 0.391 2.849|] 0.04 bronze
                b.Box(pipe 0.525 2.051,v 0.059 0.087 0.035,deep)
            vent b (pt 2.901 0.076 1.978) s 0.181 0.412 6 deep
            grille b (pt 2.395 0.497 2.177) -0.061 0.246 0.708 6 amber
            foil b s slate deep [|2.651,-0.207,1.532,2.851,0.118;3.419,-0.443,2.346,2.724,0.064|]
        for jet in vanguards do drive b jet blue deep

    // MC-08 · Drei Spantenfelder, je zwei Container nebeneinander und übereinander.
    let private orionDock = berth -4.203
    let private orions =
        [|for s in sides do
              yield v (s*2.514) 0.43 4.77,0.417
              yield v (s*2.514) -0.472 4.77,0.417
              yield v (s*0.834) -0.063 5.231,0.593|]
    let private orion (b: MeshBuilder) =
        collar b orionDock 1.348 1.186 chalk
        let paintwork = [|marine;brick;ochre;sage;brick;marine;deep;ochre;grey;brick;sage;marine|]
        let rib i = -3.251+float i*1.683
        for i in 0..2 do
            for j in 0..3 do
                let p = v (sides.[j%2]*0.694) (sides.[j/2]*0.583) (rib i+0.842)
                load b p 0.613 0.502 0.744 paintwork.[i*4+j]
        for s in sides do
            let at x y z = v (s*x) y z
            for d in sides do
                let corner i = at 1.419 (d*1.207) (rib i)
                beam b (corner 0) (corner 3) 0.089 steel
                beam b (at 0. (d*1.212) (rib 0)) (at 0. (d*1.212) (rib 3)) 0.06 steel
                beam b (at 1.416 0. (rib 0)) (at 1.416 0. (rib 3)) 0.055 steel
                for i in 0..3 do
                    let z = rib i
                    beam b (corner i) (at 1.419 0. z) 0.074 pale
                    beam b (corner i) (at 0. (d*1.207) z) 0.076 pale
                    b.Box(corner i,v 0.109 0.111 0.113,iron)
                    b.Box(at 1.53 (d*1.207) z,v 0.026 0.063 0.063,if i=0 then ice else ochre)
                    if d>0. then
                        let saddle = at 1.419 1.329 z
                        b.Box(saddle,v 0.073 0.019 0.071,bronze)
                        b.Box(saddle+v 0. 0.021 0.,v 0.041 0.009 0.039,tar)
                    if i<3 then
                        let a,c = if i%2=0 then i,i+1 else i+1,i
                        beam b (corner a) (at 0. (d*1.207) (rib c)) 0.054 silver
                        beam b (corner c) (at 1.419 0. (rib a)) 0.051 silver
                        let stripeAt z = at 1.419 (d*1.207) z
                        beam b (stripeAt (z+0.176)) (stripeAt (z+0.32)) 0.096 ochre
                        beam b (stripeAt (z+0.358)) (stripeAt (z+0.41)) 0.096 ochre
            for i in 0..3 do
                let q = at 1.479 0. (rib i)
                b.Box(q,v 0.055 0.132 0.131,steel)
                b.Box(q+v (s*0.059) 0. 0.,v 0.012 0.096 0.084,iron)
                b.Box(q+v (s*0.074) 0. 0.,v 0.009 0.039 0.051,aqua)
            b.Box(at 1.849 -0.023 3.302,v 0.566 0.357 0.813,iron)
            let x = s*2.514
            body b x chalk [|1.824,0.491,-0.831,0.841;2.223,0.609,-1.03,1.052;3.954,0.582,-1.047,0.996|]
            for y in [-0.413;0.413] do
                optic b (v x y 1.818) face 0.367 ice
                vent b (at 3.109 y 2.935) s 0.197 0.418 7 steel
            grille b (at 2.514 1.036 3.128) -0.032 0.266 0.881 7 ice
            stencil b (at 2.514 1.024 2.081) 0.552 0.137 8 iron
            for d in sides do
                beam b (at (2.514+d*0.369) 1.061 2.392) (at (2.514+d*0.369) 1.021 3.735) 0.038 bronze
            for z in [2.347;3.646] do
                let band dz = ProceduralMeshes.hullSection x (z+dz) 0.632 -1.071 1.087
                b.Loft([|band -0.069;band 0.069|],false,false,steel)
        body b 0. grey [|1.841,1.434,-1.188,1.244;2.342,1.629,-1.261,1.336;
                         3.607,1.647,-1.166,1.301;4.276,1.426,-0.933,0.959|]
        bridge b (v 0. 1.669 3.032) 1.242 chalk
        for jet in orions do drive b jet frost grey

    // CM-14 · Gewölbter, durchgehender Frachtraum mit vier warmen Schubdüsen.
    let private honey = v 1. 0.433 0.091
    let private whales =
        [|for s in sides do for y in sides -> v (s*2.864) (y*0.622) 4.039,0.587|]
    let private skyWhale (b: MeshBuilder) =
        let stone = paint 0.442 0.444 0.417
        let hull = [|-5.36,0.457,-0.38,0.138;-4.871,0.968,-0.731,0.619;-3.768,1.683,-0.946,1.036;
                      -2.569,2.097,-1.193,1.295;-1.854,2.225,-1.213,1.395;-1.518,2.264,-1.223,1.428;
                      0.182,2.352,-1.302,1.483;1.928,2.154,-1.179,1.38;
                      3.382,1.941,-0.947,1.126;4.441,1.307,-0.559,0.793|]
        let arc (z,w,lo,hi) =
            [|for i in 0..15 ->
                let a = tau*float i/16.
                let round t = float(sign t)*Math.Pow(abs t,0.733)
                v (w*round(cos a)) ((hi+lo+(hi-lo)*round(sin a))*0.5) z|]
        let ribs = Array.map arc hull
        b.Loft(ribs,true,true,iron)
        for i in 1..ribs.Length-1 do
            for k in 0..15 do
                let n = (k+1)%16
                let a,c = ribs.[i-1],ribs.[i]
                let mid = tau*(float k+0.5)/16.
                let color = if i=5 then ochre elif k>7 then ash elif k=2 || k=5 then grey else stone
                let normal = v (cos mid) (sin mid) 0.
                plate b [|a.[k];a.[n];c.[n];c.[k]|] normal color
                // In die gekrümmte Außenhaut eingelassene Kiemen und Wartungsfelder.
                let pt t u =
                    Vec3.lerp (Vec3.lerp a.[k] a.[n] t) (Vec3.lerp c.[k] c.[n] t) u+normal*0.026
                if (k=2 || k=5) && (i=3 || i=6 || i=7) then
                    let outline l h f r = [|pt l f;pt h f;pt h r;pt l r|]
                    b.Slab(outline 0.168 0.832 0.14 0.86,Array.create 4 0.028,normal,steel)
                    if i=6 then
                        let top = outline 0.238 0.762 0.199 0.773 |> Array.map (fun p -> p+normal*0.033)
                        b.Slab(top,Array.create 4 0.014,normal,stone)
                        for t in [0.318;0.682] do
                            beam b (pt t 0.31+normal*0.052) (pt t 0.451+normal*0.052) 0.022 iron
                    else
                        for j in 0..5 do
                            let u = 0.222+float j*0.109
                            let endAt t = pt t u+normal*0.053
                            beam b (endAt 0.237) (endAt 0.763) 0.027 (if j=5 then bronze else iron)
                if i=4 && k>=1 && k<=6 then
                    stripe b (pt 0.026 0.769) (pt 0.974 0.769) normal 0.031 ochre
                if i=7 && (k=1 || k=6) then
                    for j in 0..5 do
                        let u = 0.186+float j*0.123
                        beam b (pt 0.432 u) (pt 0.598 u) 0.055 deep
                        stripe b (pt 0.449 u+normal*0.061) (pt 0.581 u+normal*0.061) normal 0.023 amber
        cabin b -5.313 1.938 0.702 0.093 0.968 night deep
        access b (v 0. 1.271 -2.794) 0.215 0.427 0.401 steel
        stencil b (v 0. 1.306 -2.836) 0.215 0.164 14 ivory
        caution b (v 0. 1.353 -2.296) 0.14 0.134 ochre
        // Heckrampe für Sperrgut mit seitlichen Hubzylindern.
        b.Box(v 0. 0.108 4.446,v 0.986 0.481 0.059,steel)
        b.Box(v 0. 0.108 4.509,v 0.913 0.432 0.035,iron)
        for j in 0..4 do
            b.Box(v 0. (float j*0.163-0.218) 4.552,v 0.828 0.063 0.029,stone)
        for s in sides do
            let pt y = v (s*0.944) y 4.536
            tube b (pt -0.332) (pt 0.552) 0.046 8 silver
            tube b (pt 0.107) (pt 0.589) 0.067 8 bronze
            optic b (pt 0.42) aft 0.079 ruby
        intake b 0. -0.158 -5.283 0.297 0.144 bronze
        grille b (v 0. 1.492 -0.556) 0.032 0.435 0.664 7 bronze
        for y,r,tint in [1.476,0.513,iron;1.563,0.449,steel;1.636,0.347,grey] do
            tube b (v 0. (y-0.144) 1.142) (v 0. y 1.142) r 16 tint
        socket b (v 0. 1.641 1.142) Vec3.up 0.233 bronze aqua
        for i in 0..7 do
            let a = tau*float i/8.
            let pt r y = v (r*cos a) y (1.142+r*sin a)
            beam b (pt 0.314 1.608) (pt 0.512 1.453) 0.034 (if i%2=0 then bronze else steel)
        for s in sides do
            let at x y z = v (s*x) y z
            body b (s*1.501) ash [|-3.982,0.177,-0.206,0.209;-2.756,0.592,-0.549,0.581;
                                   -1.152,0.79,-0.657,0.659;0.809,0.803,-0.688,0.621|]
            vent b (at 2.191 -0.007 -1.998) s 0.224 0.39 5 iron
            optic b (at 0.791 -0.159 -4.991) face 0.089 amber
            b.Box(at 2.161 -0.052 1.901,v 0.667 0.415 1.129,steel)
            for d in sides do
                let pt z = at 2.864 (d*0.622) z
                tube b (pt 0.632) (pt 2.983) 0.659 14 stone
                for z in [0.715;0.911;2.623] do
                    tube b (pt z) (pt (z+0.109)) 0.696 14 (if z=0.911 then ochre else iron)
                optic b (pt 0.636) face 0.552 amber
                // Jeder Schubtopf bekommt einen separaten Wärmeschild.
                for j in 0..6 do
                    let a = tau*(float j+0.25)/7.
                    let rib z radius = pt z+v (radius*cos a) (radius*sin a) 0.
                    beam b (rib 1.016 0.644) (rib 2.682 0.644) 0.049 steel
                    beam b (rib 1.212 0.692) (rib 1.416 0.692) 0.021 ochre
                for z in [1.498;2.363] do
                    tube b (pt z) (pt (z+0.071)) 0.696 14 steel
                vent b (at 3.522 (d*0.622) 1.951) s 0.184 0.352 6 bronze
                let feed z y = pt z+v (s*0.248) (d*y) 0.
                conduit b [|feed 1.109 0.571;feed 1.361 0.681;feed 2.378 0.681
                            feed 2.697 0.532|] 0.036 bronze
            fin b (s*1.267) 0.84 1.133 1.464 (s*0.767) 1.918 stone ochre
            grille b (at 0.783 1.244 2.481) -0.174 0.309 0.872 7 bronze
        for jet in whales do drive b jet honey ash

    // MX-02 · Heller Bogenrumpf. Die seitlichen Frachtkammern folgen den Tragflächen.
    let private apexes = pair 3.387 0.263 4.187 0.546
    let private apex (b: MeshBuilder) =
        let amethyst = metal 0.253 0.193 0.359
        let lavender = paint 0.57 0.534 0.668
        body b 0. pearl [|-5.304,0.208,-0.113,0.016;-4.134,0.617,-0.434,0.286;-2.648,0.857,-0.61,0.565;
                          -0.537,1.136,-0.747,0.832;1.114,1.48,-0.812,0.991;2.743,1.311,-0.69,0.849;
                          3.912,0.677,-0.399,0.553;4.493,0.214,-0.119,0.19|]
        glass b -5.058 2.548 0.551 0.15 0.517 (MeshColor.glass 0.053 0.071 0.143 0.34) gold
        let window a y r c = tube b (v 0. a 1.384) (v 0. y 1.384) r 24 c
        window 0.793 1.055 0.977 amethyst
        window 1.054 1.092 0.969 gold
        window 1.09 1.314 0.911 night
        window 1.311 1.349 0.97 gold
        window 1.348 1.511 0.939 pearl
        window 1.509 1.567 0.378 steel
        let lilac = light 0.634 0.324 1. 0.927
        window 1.567 1.581 0.353 gold
        window 1.581 1.598 0.269 amethyst
        for i in 0..11 do
            let a = tau*float i/12.
            let pt y = v (0.911*cos a) y (1.384+0.911*sin a)
            beam b (pt 1.083) (pt 1.325) 0.02 amethyst
            let radial t r y = v (r*cos (a+t)) y (1.384+r*sin (a+t))
            beam b (radial 0. 0.379 1.521) (radial 0. 0.816 1.521) 0.012 gold
            for j in 0..2 do
                let arc k = radial (float k*tau/36.) 0.824 1.523
                beam b (arc j) (arc (j+1)) 0.017 (if i%3=0 && j=1 then lilac else amethyst)
            let glow t = radial t 0.916 1.14
            beam b (glow 0.047) (glow 0.248) 0.009 aqua
            beam b (glow 0.248) (glow 0.473) 0.009 aqua
        socket b (v 0. 1.518 0.813) Vec3.up 0.123 gold lilac
        access b (v 0. 0.733 -1.41) 0.126 0.278 0.411 ivory
        fin b 0. 1.464 1.089 0.864 0. 0.829 ivory gold
        for p,r in apexes do
            let x,s = p.X,float(sign p.X)
            let path =
                [|0.557,-0.067,-4.846,0.076,0.083;0.939,0.062,-3.767,0.365,0.244;
                  1.09,0.102,-2.841,0.488,0.399;1.108,0.074,-1.672,0.446,0.472;
                  1.371,0.102,-0.476,0.613,0.568;1.889,0.142,0.239,0.783,0.511;
                  2.489,0.199,0.786,0.939,0.438;2.623,0.193,1.536,0.876,0.402;
                  2.176,0.211,2.514,1.024,0.319;1.549,0.103,3.349,0.906,0.22|]
            let pt (dx,y,z,w,h) t k = v (s*(dx+t*w)) (y+k*h-0.124*t) z
            for i in 1..path.Length-1 do
                let a,c = pt path.[i-1],pt path.[i]
                let surface lo hi k = [|a lo k;a hi k;c hi k;c lo k|]
                b.Hexahedron(Array.append (surface -1. 1. -1.) (surface -1. 1. 1.),amethyst)
                for lo,hi,tint in [-1.,-0.712,ivory;-0.712,-0.618,gold;-0.618,0.784,pearl;0.784,1.,lavender] do
                    plate b (surface lo hi 1.) Vec3.up (if i=1 then amethyst else tint)
                plate b (surface -1. 1. -1.) (-Vec3.up) lavender
                beam b (a 1. 0.4) (c 1. 0.4) 0.023 (if i<5 then gold else hot violet)
                // Schmale Einlagen verbinden die Ladeklappen zu einem durchgehenden Bogen.
                let top f t = f t 1.+v 0. 0.021 0.
                if i>1 then
                    beam b (top a 0.631) (top c 0.631) 0.019 gold
                    beam b (a 1. -0.371) (c 1. -0.371) 0.028 lavender
                    let inset t u = Vec3.lerp (top a t) (top c t) u
                    if i=3 || i=4 || i=6 || i=8 then
                        let panel h lo hi =
                            [|inset -h lo;inset h lo;inset h hi;inset -h hi|]
                        b.Slab(panel 0.401 0.13 0.836,Array.create 4 0.025,Vec3.up,amethyst)
                        let lid = panel 0.335 0.177 0.791 |> Array.map (fun q -> q+Vec3.up*0.032)
                        plate b lid Vec3.up ivory
                        let catch = inset 0. 0.509+Vec3.up*0.044
                        socket b catch Vec3.up (if i=3 then 0.105 else 0.133) gold lilac
                    if i>=3 && i<=7 then
                        for j in 0..2 do
                            let f d = Vec3.lerp (a 1. 0.04) (c 1. 0.04) (float j*0.239+d)
                            beam b (f 0.147) (f 0.326) 0.017 lilac
            body b x chalk [|-0.251,0.298,-0.151,0.304;0.436,0.512,-0.31,0.538;
                             1.671,0.669,-0.43,0.779;3.138,0.556,-0.321,0.703|]
            optic b (v x 0.084 -0.258) face 0.292 (hot violet)
            stencil b (v x 0.672 1.02) 0.195 0.173 2 amethyst
            vent b (v (s*4.006) 0.263 1.427) s 0.147 0.345 6 amethyst
            for d in sides do
                let pt t = v (x+d*0.359) (0.778-t*0.052) (1.907+t)
                beam b (pt 0.) (pt 0.874) 0.025 gold
                beam b (pt 0.209+Vec3.up*0.026) (pt 0.583+Vec3.up*0.026) 0.011 lilac
            for d in sides do
                let pt dx y z = v (x+d*dx) y z
                beam b (pt 0.198 0.324 -0.214) (pt 0.356 0.562 0.464) 0.024 gold
                beam b (pt 0.356 0.562 0.464) (pt 0.419 0.785 1.644) 0.024 gold
            grille b (v x 0.761 2.31) -0.052 0.257 0.763 7 gold
            foil b s pearl gold [|3.728,-0.054,0.829,2.903,0.143;4.45,0.085,1.931,2.124,0.044|]
            fin b (s*1.553) 0.346 1.101 1.132 (s*0.869) 1.659 pearl gold
            beam b (v (s*0.565) -0.147 -4.824) (v (s*0.548) -0.247 -5.648) 0.024 amethyst
            drive b (p,r) violet amethyst

    let studies =
        let small,medium = "Kleiner Frachter","Mittlerer Frachter"
        [| study "SC-01" "Nano-Hauler" "Kleinst-Frachtshuttle" 8000 small "Minimal" "Lokal"
               "Die Nano-Gnat ist zugleich das Cockpit. Beim Abkoppeln bleiben der Frachtwürfel und die vier Antriebe in ihrer eigenen Wiege zurück."
               nano nanos blue (Some nanoDock)
           study "TR-05" "Mule" "Leichter Nutzfrachter" 16000 small "Gering" "Sektor"
               "Zwei lange Motorgondeln schützen den geschlossenen Laderaum. Hinter der Zugangsplatte sitzt die schwenkbare Funkantenne."
               mule mules blue None
           study "FC-12" "Swift-Pack" "Schneller Kurierfrachter" 28000 small "Kompakt" "Sektor"
               "Vier flache Frachtfächer liegen unter den orange markierten Flügelwurzeln. Die beiden Antriebe sitzen dicht am Rumpf."
               swiftPack packs frost None
           study "FR-18" "Dart-Hauler" "Modularer Leichtfrachter" 48000 small "Standard" "System"
               "Sechs Container hängen paarweise am Träger. Bei einem Überfall könnte der Pilot die Nano-Gnat nach vorn lösen. Die Heckbrücke bleibt beim Frachter."
               dartHauler darts frost (Some dartDock)
           study "CM-03" "Vanguard" "Mittlerer Systemfrachter" 75000 medium "Gut" "System"
               "Drei gepanzerte Drucksektionen mit eigenen Zugangsluken bilden den Mittelrumpf. Die erhöhte Brücke überblickt das gesamte Frachtdeck."
               vanguard vanguards blue None
           study "MC-08" "Orion-Carrier" "Mittlerer Containerfrachter" 125000 medium "Hoch" "Interstellar"
               "Zwölf Container reisen im Gitterrahmen. Vor dem ersten Spant sitzt die Nano-Gnat. Von der Hochbrücke aus bleibt die Ladung auch nach dem Abkoppeln im Blick."
               orion orions frost (Some orionDock)
           study "CM-14" "Sky-Whale" "Mittlerer Schwerfrachter" 195000 medium "Sehr hoch" "Interstellar"
               "Unter dem gewölbten Rücken liegt ein durchgehender Frachtraum für Sperrgut. Vier große Düsen sitzen paarweise an den Flanken."
               skyWhale whales honey None
           study "MX-02" "Apex-Logistics" "Gehobener Mittelfrachter" 280000 medium "Maximal" "Interstellar+"
               "Die geschwungenen Frachtkammern reichen bis in die Flügel. Über der weißen Hülle sitzt die runde Panoramabrücke."
               apex apexes violet None |]
