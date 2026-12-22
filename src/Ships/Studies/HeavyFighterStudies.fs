namespace SpaceEngine

open System
open FighterParts

/// Entwurfsdaten der freien Werften. Die Richtpreise und Klassenangaben der
/// Studie gehören nicht zum Spielerkatalog oder zu einem Spielstand.
[<RequireQualifiedAccess>]
module HeavyFighterStudies =
    type Mount = { Deck: Vec3; Scale: float; Ventral: bool }

    type Study =
        { Model: FighterStudies.Study; Credits: int; Speed: string; Armor: string
          Stealth: bool; Turrets: Mount[] }

    // Eine Tarnhülle hat konstruktiv keine Drehkränze. Feste Waffen und
    // Raketenmagazine bleiben von der Zahl der Türme unabhängig.
    type private Layout = Fixed | Stealth | Single of Mount | Twin of Mount * Mount

    let private mount y z scale = { Deck=v 0. y z; Scale=scale; Ventral=y<0. }

    // In der Studie steht der vorhandene Serienturm in Ruhelage. Der
    // Bauchstand blickt nach achtern (halbe Drehung um die Querachse).
    let private turret (b: MeshBuilder) m =
        let d = if m.Ventral then -1. else 1.
        for part in [ProceduralMeshes.autoTurretBase(); ProceduralMeshes.autoTurret()] do
            let a = part.Vertices
            let at i = float a.[i]
            let point i =
                m.Deck + v (at i) (d*(at (i+1)+0.46)) (d*at (i+2))*m.Scale
            for i in 0..30..a.length-1 do
                let color = { R=at (i+6); G=at (i+7); B=at (i+8); Emissive=at (i+9) }
                b.Triangle(point i,point (i+10),point (i+20),color)

    let private study code name role credits speed armor detail layout hull jets tint =
        let mounts =
            match layout with
            | Fixed | Stealth -> [||]
            | Single m -> [|m|]
            | Twin (a,b) -> [|a;b|]
        let mesh () =
            let b = MeshBuilder()
            hull b
            Array.iter (turret b) mounts
            b.Build()
        { Model={ Code=code; Name=name; Role=role; Detail=detail; Mesh=mesh; Jets=jets; Light=tint }
          Credits=credits; Speed=speed; Armor=armor; Stealth=(layout=Stealth); Turrets=mounts }

    // Offene Werferkassetten. Jede Zelle hat einen eigenen Hülsenrand.
    let private battery (b: MeshBuilder) (p: Vec3) nx ny step casing tip =
        let w,h = float nx*step*0.5,float ny*step*0.5
        b.Box(p+v 0. 0. 0.11,v (w+0.046) (h+0.046) 0.125,casing)
        b.Box(p,v w h 0.028,tar)
        for i in 0..nx-1 do
            for j in 0..ny-1 do
                let q = p+v ((float i+0.5)*step-w) ((float j+0.5)*step-h) -0.025
                for dist,r,c in [0.085,0.437,steel;0.10,0.347,tar;0.115,0.212,tip] do
                    tube b q (q+face*(step*dist)) (r*step) 8 c

    let private rocket (b: MeshBuilder) (p: Vec3) r len =
        let at t = p-face*(len*t)
        tube b (at 0.13) (at 1.) r 10 steel
        b.Loft([|ring 10 p (r*0.18) (r*0.18); ring 10 (at 0.15) r r|],true,true,red)
        for t in [0.16;0.61;0.89] do tube b (at t) (at (t+0.054)) (r*1.12) 10 iron
        b.Box(at 0.87,v (r*1.6) (r*0.18) (len*0.08),ash)

    // SC-21 · Nietenbänder und aufgeschnallte Kühler an einem gedrungenen Rumpf.
    let private anvils = pair 1.128 0.09 2.238 0.461
    let private anvil (b: MeshBuilder) =
        let ochre = paint 0.823 0.53 0.185
        let sand = paint 0.968 0.713 0.328
        let umber = paint 0.414 0.249 0.153
        body b 0. umber [|-2.36,0.458,-0.47,0.02;-1.75,0.683,-0.62,0.28;-0.38,0.93,-0.66,0.73;
                          0.93,0.922,-0.65,0.737;1.68,0.672,-0.465,0.49|]
        cabin b -2.396 2.155 0.464 0.004 0.819 (MeshColor.glass 0.082 0.13 0.15 0.02) bronze
        intake b 0. -0.202 -2.305 0.29 0.152 steel
        hatch b (v 0. 0.742 0.352) 0.367 0.421 grey
        access b (v 0. 0.773 0.352) 0. 0.208 0.191 ash
        caution b (v 0. 0.782 0.098) 0. 0.076 signal
        grille b (v 0. 0.677 1.174) -0.33 0.282 0.386 5 amber
        for p,r in anvils do
            let s = float (sign p.X)
            let x = s*0.919
            body b x ochre [|-2.16,0.367,-0.418,0.264;-1.31,0.422,-0.55,0.621;
                             -0.56,0.447,-0.557,0.683;0.46,0.508,-0.56,0.648;1.391,0.502,-0.433,0.521|]
            for y in [-0.245;0.064] do
                tube b (v x y -2.248) (v x y -2.119) 0.166 12 bronze
                cannon b x y -2.99 0.826 0.088
                jacket b (v x y -2.622) 0.117 0.349 bronze
            stencil b (v x 0.456 -1.736) 0.42 0.139 21 iron
            caution b (v x 0.315 -2.078) 0.42 0.081 signal
            access b (v x 0.664 -0.948) 0.083 0.259 0.256 sand
            for dx in [-0.134;0.134] do
                b.Box(v (x+dx) 0.676 -0.038,v 0.083 0.028 0.31,umber)
                b.Box(v (x+dx) 0.709 -0.038,v 0.055 0.011 0.272,bronze)
            for side in sides do
                for t in [0.12;0.82] do
                    let q = v (x+side*0.231) (0.28+t*0.357) (-2.16+0.85*t)
                    tube b q (q+v 0. 0.022 -0.009) 0.038 6 bronze
            b.Box(v (s*1.291) -0.121 -1.496,v 0.128 0.226 0.311,umber)
            vent b (v (s*1.417) -0.121 -1.496) s 0.174 0.236 5 bronze
            optic b (v (s*1.338) -0.113 -1.807) face 0.077 amber
            for z in [-0.54;0.45] do
                b.Box(v x 0.064 z,v 0.521 0.641 0.072,iron)
                b.Box(v x 0.709 z,v 0.373 0.027 0.061,bronze)
            conduit b [|v (s*0.584) 0.53 -1.25;v (s*0.642) 0.756 -0.48;v (s*0.638) 0.789 0.64|] 0.039 bronze
            let out = s*1.86
            body b out sand [|-0.967,0.354,-0.429,0.429;-0.607,0.511,-0.566,0.532;
                              0.426,0.511,-0.566,0.532;1.208,0.399,-0.42,0.404|]
            intake b out 0. -0.935 0.319 0.344 bronze
            for z in [-0.448;0.326] do
                let rib t = ProceduralMeshes.hullSection out (z+t) 0.529 -0.583 0.556
                b.Loft([|rib -0.064;rib 0.064|],false,false,umber)
            grille b (v out 0.544 -0.051) 0. 0.183 0.46 5 iron
            // Zwei offen geführte Wärmetauscher mit Spannschellen je Kühler.
            for d in sides do
                let pipe a h z = v (out+d*a) h z
                conduit b [|pipe 0.283 0.479 -0.752;pipe 0.296 0.624 -0.411
                            pipe 0.296 0.624 0.311;pipe 0.266 0.467 0.806|] 0.043 bronze
                b.Box(pipe 0.296 0.58 -0.052,v 0.064 0.081 0.028,iron)
            vent b (v (s*2.369) -0.053 -0.044) s 0.157 0.291 5 umber
            for z in [-0.448;0.326] do
                for y in [-0.206;0.164] do
                    let at dx = v (s*dx) y z
                    tube b (at 2.386) (at 2.423) 0.048 6 steel
                    tube b (at 2.42) (at 2.431) 0.023 6 tar
            caution b (v out 0.487 -0.812) 0.286 0.085 signal
            optic b (v out 0. 1.2) (-face) 0.298 amber
            drive b (p,r) (v 1. 0.49 0.13) umber
            body b p.X umber [|0.457,0.337,0.413,0.733;0.827,0.354,0.44,0.898;1.607,0.27,0.405,0.769|]
            hatch b (v p.X 0.861 1.038) 0.165 0.167 bronze

    // SF-32 · Breite, getrennte Panzerwangen, je zwei Außenlasten pro Seite.
    let private rhinos = pair 1.117 0.142 2.547 0.413
    let private rhino (b: MeshBuilder) =
        let olive = paint 0.389 0.418 0.244
        let moss = paint 0.265 0.29 0.184
        let khaki = paint 0.551 0.565 0.38
        body b 0. olive [|-2.264,0.249,-0.203,0.133;-1.42,0.437,-0.399,0.333;
                          -0.454,0.744,-0.463,0.615;1.154,0.85,-0.426,0.615;2.014,0.51,-0.311,0.38|]
        glass b -1.991 1.784 0.338 0.249 0.485 smoke moss
        optic b (v 0. 0. -2.263) face 0.089 amber
        grille b (v 0. 0.494 1.639) -0.273 0.284 0.524 6 khaki
        for p,r in rhinos do
            let s = float (sign p.X)
            let x = s*0.856
            body b x olive [|-2.829,0.288,-0.45,-0.014;-2.436,0.361,-0.471,0.193;
                             -1.775,0.428,-0.489,0.382;-0.776,0.447,-0.46,0.523;
                             0.32,0.514,-0.471,0.531;1.896,0.484,-0.336,0.473|]
            intake b x -0.221 -2.749 0.211 0.141 moss
            // Versetzte Zusatzpanzerung und ein geschützter Scheinwerfer.
            let lamp = x+s*0.193
            b.Box(v lamp 0.088 -2.54,v 0.089 0.075 0.126,moss)
            optic b (v lamp 0.088 -2.657) face 0.06 amber
            stencil b (v x 0.298 -2.117) 0.286 0.14 32 ivory
            for i in 0..3 do
                let z = -1.887+float i*0.308
                let edge x y t = v (s*(x+float i*0.012)) y (z+t)
                b.Slab([|edge 1.261 -0.272 -0.144;edge 1.261 -0.272 0.144
                         edge 1.34 0.159 0.134;edge 1.34 0.159 -0.121|],
                       Array.create 4 0.066,Vec3.unitX,if i%2=0 then moss else olive)
                beam b (edge 1.408 0.111 -0.072) (edge 1.408 0.111 0.082) 0.017 khaki
            for d in sides do
                beam b (v (x+d*0.234) 0.184 -2.414) (v (x+d*0.269) 0.393 -1.769) 0.023 khaki
            hatch b (v x 0.536 -0.174) 0.231 0.302 khaki
            for d in sides do
                let rail y z = v (x+d*0.276) y z
                conduit b [|rail 0.4 -1.627;rail 0.536 -1.389;rail 0.597 -0.727;rail 0.514 -0.528|] 0.027 moss
            caution b (v x 0.572 0.011) 0. 0.047 khaki
            grille b (v x 0.452 -1.346) 0.141 0.192 0.338 4 moss
            foil b s olive moss [|1.,0.045,-0.841,1.769,0.262;1.731,0.057,-0.537,1.734,0.199;
                                  3.045,0.032,0.139,1.343,0.102|]
            let pod = s*2.365
            body b pod moss [|-0.327,0.309,-0.576,0.039;0.459,0.328,-0.547,0.035;1.256,0.25,-0.39,0.037|]
            battery b (v pod -0.277 -0.36) 2 2 0.213 khaki bronze
            // Ladeklappe direkt über dem Magazin und zwei Sicherungsbügel.
            access b (v (s*1.978) 0.247 -0.036) -0.012 0.184 0.237 moss
            for z in [0.178;0.87] do
                b.Box(v pod -0.335 z,v 0.326 0.231 0.041,steel)
            for i in 0..2 do
                let dx = 2.47+0.108*float i
                let pt d z = v (s*(dx+d)) (0.27-(dx+d-1.73)*0.093) z
                stripe b (pt 0. -0.035) (pt 0.073 0.497) Vec3.up 0.026 ivory
            for z in [0.259;0.869] do
                b.Box(v (s*2.881) -0.212 z,v 0.064 0.253 0.093,moss)
            for y in [-0.194;-0.424] do
                rocket b (v (s*2.973) y -0.46) 0.098 1.7
            tube b (v (s*2.992) 0.101 -0.137) (v (s*2.992) 0.101 1.47) 0.099 8 moss
            body b p.X khaki [|0.672,0.408,-0.351,0.636;1.122,0.466,-0.383,0.76;1.79,0.452,-0.322,0.686|]
            grille b (v p.X 0.749 1.369) -0.11 0.247 0.341 4 iron
            vent b (v (s*1.57) 0.338 1.344) s 0.138 0.231 4 moss
            drive b (p,r) frost moss

    let private stack x y z r =
        [|for s in sides do
              yield v (s*x) y z,r
              yield v (s*x) (y-r*1.98) (z-0.123),r*0.815|]

    // H-14 · Durchgehende Stirnkante mit Werfern unter den breiten Deltaflächen.
    let private mastodons = stack 0.966 0.412 2.533 0.401
    let private mastodon (b: MeshBuilder) =
        let lead = paint 0.364 0.346 0.332
        let slate = paint 0.224 0.216 0.219
        body b 0. lead [|-2.943,0.27,-0.337,-0.058;-2.327,0.413,-0.404,0.196;
                         -0.93,0.513,-0.454,0.498;0.736,0.593,-0.5,0.566;2.021,0.48,-0.482,0.41|]
        cabin b -2.812 2.063 0.341 -0.044 0.735 smoke steel
        for z in [-0.411;0.203] do hatch b (v 0. (0.532+z*0.041) z) 0.23 0.238 ash
        grille b (v 0. 0.494 1.409) -0.121 0.279 0.829 8 ember
        for s in sides do
            let x = s*0.806
            body b x slate [|-2.55,0.321,-0.296,0.033;-1.553,0.514,-0.455,0.409;
                             -0.581,0.633,-0.463,0.49;0.529,0.672,-0.478,0.51;1.74,0.552,-0.461,0.494|]
            cannon b x -0.16 -3.272 0.847 0.113
            jacket b (v x -0.16 -2.942) 0.157 0.389 lead
            // Ein eigener Lademechanismus je Werferbank.
            access b (v x 0.456 -1.116) 0.083 0.277 0.298 lead
            stencil b (v x 0.487 -1.111) 0.083 0.111 14 pale
            vent b (v (s*1.287) -0.078 -1.771) s 0.127 0.189 4 bronze
            for dx in [-0.184;0.184] do
                let pipe y z = v (x+dx) y z
                conduit b [|pipe 0.467 -0.762;pipe 0.557 -0.633;pipe 0.582 -0.33
                            pipe 0.502 -0.106|] 0.028 bronze
            for t in [-0.17;0.21] do
                let a = v (x+s*t) 0.059 -2.492
                let c = v (x+s*(t+0.062)) 0.417 -1.538
                beam b a c 0.026 bronze
                beam b (Vec3.lerp a c 0.12) (Vec3.lerp a c 0.43) 0.033 signal
            let nose dx t = v (x+s*dx) (0.054+t*0.376) (-2.55+t*0.997)
            plate b [|nose -0.19 0.21;nose 0.21 0.58;nose 0.21 0.713;nose -0.19 0.344|] (v 0. 0.938 -0.35) signal
            foil b s lead bronze [|1.,0.033,-1.323,1.976,0.386;2.453,0.014,-0.894,1.359,0.28;
                                   2.916,-0.057,-0.748,0.112,0.185|]
            battery b (v (s*1.917) -0.015 -1.254) 5 3 0.166 slate ember
            for j in -2..2 do
                let dx = 1.917+float j*0.166
                let y = 0.437-(dx-1.)*0.086
                let a = v (s*dx) 0.278 -1.255
                let c = v (s*dx) y -0.776
                beam b a c 0.052 lead
                beam b (a+v 0. 0.061 0.003) (Vec3.lerp a c 0.401+v 0. 0.061 0.) 0.015 signal
            for z in [0.163;0.297;0.431] do
                let pt dx = v (s*dx) (0.434-(dx-1.)*0.086) (z+(dx-1.742)*0.324)
                stripe b (pt 1.742) (pt 2.343) Vec3.up 0.027 signal
            grille b (v (s*1.888) 0.365 0.958) 0. 0.178 0.332 4 ember
            optic b (v (s*2.664) -0.078 -0.848) face 0.079 ruby
            for y in [-0.168;0.027] do cannon b (s*2.675) y -1.568 0.871 0.064
            body b (s*0.967) lead [|-0.161,0.344,0.34,0.762;0.276,0.407,0.26,0.928;1.733,0.423,0.178,0.892|]
            intake b (s*0.967) 0.564 -0.111 0.251 0.152 bronze
            for j in -1..1 do
                b.Box(v (s*0.967) (0.556+float j*0.058) -0.262,v 0.152 0.009 0.01,amber)
            grille b (v (s*0.967) 0.921 1.154) -0.025 0.223 0.509 5 bronze
            for d in sides do
                let at y z = v (s*0.967+d*0.254) y z
                beam b (at 0.919 0.258) (at 0.935 0.897) 0.027 bronze
            caution b (v (s*0.967) 0.942 0.535) -0.025 0.083 signal
            vent b (v (s*1.377) 0.602 0.812) s 0.139 0.409 7 ash
        for jet in mastodons do drive b jet flame slate

    // HF-40 · Vier gekapselte Turbinen und hochkant montierte Sechsermagazine.
    let private titans = stack 0.932 0.39 2.498 0.374
    let private titan (b: MeshBuilder) =
        let storm = paint 0.308 0.398 0.508
        let mist = paint 0.51 0.602 0.684
        let deep = paint 0.178 0.239 0.333
        body b 0. storm [|-2.968,0.315,-0.362,0.008;-2.191,0.462,-0.517,0.262;
                          -0.857,0.602,-0.557,0.57;-0.231,0.733,-0.527,0.601;
                          0.884,0.712,-0.463,0.601;2.034,0.541,-0.396,0.405|]
        cabin b -2.779 1.987 0.356 0.037 0.638 (MeshColor.glass 0.039 0.079 0.122 0.) mist
        intake b 0. -0.16 -2.889 0.177 0.104 deep
        grille b (v 0. 0.504 1.504) -0.17 0.267 0.73 7 ice
        for s in sides do
            let x = s*0.821
            body b x storm [|-2.758,0.271,-0.246,0.092;-2.097,0.397,-0.36,0.29;
                             -0.846,0.609,-0.393,0.493;-0.412,0.683,-0.402,0.546;
                             0.689,0.672,-0.441,0.547;1.52,0.565,-0.41,0.362|]
            optic b (v x -0.062 -2.765) face 0.085 ice
            cannon b x -0.263 -3.417 1.069 0.062
            jacket b (v x -0.263 -2.964) 0.087 0.298 mist
            // Auswechselbare Zieloptik unter einer flachen Panzerblende.
            beam b (v (x-0.123) 0.042 -2.798) (v (x+0.123) 0.042 -2.798) 0.036 deep
            vent b (v (s*1.218) -0.018 -1.978) s 0.118 0.201 4 deep
            let p dx t = v (x+s*dx) (0.304+t*0.203) (-2.097+t*1.251)
            plate b [|p -0.164 0.161;p 0.172 0.161;p 0.31 0.724;p -0.194 0.946|] Vec3.up mist
            for t in [0.26;0.342] do beam b (p -0.112 t) (p 0.032 t) 0.023 deep
            stencil b (p 0.058 0.588+v 0. 0.01 0.) 0.162 0.117 40 navy
            access b (v x 0.556 -0.09) 0. 0.203 0.213 mist
            for dx in [1.052;1.124] do
                let rail y z = v (s*dx) y z
                beam b (rail 0.493 -0.913) (rail 0.556 -0.359) 0.023 deep
                beam b (rail 0.534 -0.807) (rail 0.565 -0.532) 0.013 ice
            foil b s storm deep [|1.073,-0.027,-1.312,1.585,0.344;1.64,-0.026,-0.853,1.75,0.386;
                                  2.257,-0.057,-0.155,1.251,0.229|]
            intake b (s*1.595) -0.04 -0.808 0.262 0.286 deep
            for dx in [1.451;1.639] do cannon b (s*dx) -0.397 -1.433 1.018 0.059
            let pod = s*2.341
            body b pod storm [|-0.489,0.294,-0.445,0.418;-0.126,0.331,-0.48,0.483;
                               0.716,0.329,-0.481,0.483;1.365,0.241,-0.361,0.347|]
            battery b (v pod -0.013 -0.555) 2 3 0.218 mist silver
            hatch b (v pod 0.495 0.249) 0.197 0.286 deep
            b.Box(v pod 0.498 -0.036,v 0.21 0.024 0.048,ivory)
            // Schienen der seitlich wechselbaren Sechserkassetten.
            for d in sides do
                let at y z = v (pod+d*0.323) y z
                for y in [-0.189;0.182] do
                    beam b (at y -0.434) (at y 0.737) 0.036 deep
                    beam b (at y -0.314) (at y -0.027) 0.041 mist
            vent b (v (s*2.671) 0. 0.333) s 0.123 0.303 6 mist
            for dx in [-0.105;0.105] do
                b.Box(v (pod+dx) 0.53 0.236,v 0.032 0.006 0.067,steel)
            for j in 0..2 do
                let y = float j*0.223-0.237
                b.Box(v (pod+s*0.25) y -0.582,v 0.013 0.033 0.013,ice)
            intake b pod -0.028 1.383 0.217 0.249 deep
            for y in [-0.142;0.;0.142] do
                b.Box(v pod y 1.482,v 0.139 0.021 0.019,iron)
            body b (s*0.935) deep [|0.263,0.35,0.284,0.677;0.677,0.432,0.243,0.847;1.683,0.455,0.144,0.813|]
            intake b (s*0.935) 0.549 0.266 0.237 0.127 storm
            grille b (v (s*0.935) 0.842 1.084) -0.034 0.201 0.473 5 ice
            for dz in [0.;0.112] do
                let pt dx = v (s*(0.935+dx)) (0.777+dz*0.411) (0.486+dz)
                beam b (pt -0.232) (pt 0.232) 0.023 mist
        for jet in titans do drive b jet frost storm

    let private rotary b (p: Vec3) =
        let at z = p+v 0. 0. z
        tube b (at 0.083) (at 0.78) 0.094 10 tar
        for z in [0.077;0.313;0.655] do tube b (at z) (at (z+0.064)) 0.193 12 steel
        for j in 0..5 do
            let a = tau*float j/6.
            let offset = v (0.128*cos a) (0.128*sin a) 0.
            tube b (p+offset) (at 0.718+offset) 0.051 8 iron
            tube b (p+offset+face*0.002) (at 0.049+offset) 0.039 8 tar

    // HB-06 · Tiefer Bombenschacht, vier Unterflügelbehälter und zwei Leitwerke.
    let private behemoths = stack 1.069 0.433 2.823 0.44
    let private behemoth (b: MeshBuilder) =
        let soot = paint 0.246 0.236 0.236
        let scarlet = paint 0.672 0.095 0.056
        body b 0. soot [|-2.79,0.284,-0.425,0.026;-1.635,0.523,-0.611,0.395;
                         -0.54,0.618,-0.637,0.65;0.698,0.709,-0.637,0.65;1.406,0.653,-0.637,0.583;
                         2.365,0.505,-0.378,0.357|]
        cabin b -2.598 1.823 0.302 0.056 0.591 (MeshColor.glass 0.341 0.102 0.038 0.19) ash
        grille b (v 0. 0.518 1.715) -0.235 0.264 0.548 6 scarlet
        for s in sides do
            let x = s*0.812
            body b x ash [|-3.042,0.287,-0.437,0.051;-2.591,0.364,-0.475,0.261;
                           -1.623,0.401,-0.549,0.448;-0.635,0.456,-0.588,0.558;
                           0.741,0.582,-0.559,0.568;1.895,0.591,-0.459,0.452|]
            rotary b (v x -0.209 -3.618)
            // Verstärkter Mantel am Laufansatz und Verriegelung am Bombenschacht.
            jacket b (v x -0.209 -3.226) 0.218 0.238 soot
            caution b (v x 0.177 -2.801) 0.466 0.071 pale
            stencil b (v x 0.408 -1.894) 0.193 0.134 6 ivory
            vent b (v (s*1.224) -0.102 -1.508) s 0.146 0.29 6 soot
            for z in [-0.085;-0.52;-0.955;-1.39] do
                b.Box(v (s*0.335) -0.643 z,v 0.281 0.038 0.194,iron)
                b.Box(v (s*0.33) -0.681 z,v 0.226 0.012 0.156,soot)
                for t in [-0.096;0.096] do
                    b.Box(v (s*0.544) -0.697 (z+t),v 0.067 0.021 0.033,steel)
                b.Box(v (s*0.137) -0.698 z,v 0.019 0.011 0.064,scarlet)
            for t in [0.259;0.39] do
                let p k d = v (x+d) (0.279+0.187*k) (-2.591+k*0.968)
                b.Slab([|p t -0.265;p t 0.265;p (t+0.074) 0.265;p (t+0.074) -0.265|],Array.create 4 0.006,Vec3.up,scarlet)
            grille b (v x 0.509 -1.161) 0.111 0.152 0.257 3 scarlet
            body b (s*1.072) soot [|-0.873,0.297,0.26,0.714;-0.442,0.378,0.24,0.928;
                                    0.532,0.43,0.213,0.926;1.942,0.47,0.117,0.85|]
            intake b (s*1.072) 0.565 -0.817 0.238 0.137 scarlet
            hatch b (v (s*1.072) 0.937 0.064) 0.222 0.327 ash
            for d in sides do
                let at z = v (s*1.072+d*0.257) 0.943 z
                beam b (at -0.316) (at 0.513) 0.031 steel
                beam b (at 0.153) (at 0.274) 0.038 scarlet
            vent b (v (s*1.487) 0.605 0.368) s 0.136 0.377 6 ash
            fin b (s*1.186) 0.729 0.814 0.983 (s*0.355) 1.126 soot scarlet
            foil b s soot scarlet [|1.177,0.054,-1.047,1.906,0.291;2.178,0.026,-0.723,1.824,0.199;
                                    3.17,-0.041,-0.513,1.284,0.132|]
            for dx in [1.985;2.638] do
                let at z = v (s*dx) -0.389 z
                tube b (at -0.868) (at 1.363) 0.322 12 ash
                for z in [-0.862;-0.529;0.689;1.116] do tube b (at z) (at (z+0.087)) 0.341 12 iron
                optic b (at -0.855) face 0.254 bronze
                tube b (at 1.345) (at 1.393) 0.289 10 iron
                tube b (at 1.39) (at 1.397) 0.177 10 soot
                tube b (at -0.713) (at -0.652) 0.329 12 scarlet
                for y in [-0.126;0.126] do
                    beam b (at 0.792+v (s*0.292) y 0.) (at 1.277+v (s*0.292) y 0.) 0.023 steel
                for j in 0..5 do
                    let a = tau*float j/6.
                    let q = at -1.038+v (0.129*cos a) (0.129*sin a) 0.
                    tube b q (q+face*0.029) 0.041 8 amber
            for z in [-0.128;0.614] do
                b.Box(v (s*3.014) -0.216 z,v 0.066 0.165 0.073,iron)
            for y in [-0.306;-0.105] do rocket b (v (s*3.097) y -1.076) 0.081 1.976
        for jet in behemoths do drive b jet flame soot

    // HR-08 · Keine sichtbaren Drehkränze, Antennen oder offenen Werfer.
    let private dragons = pair 1.074 0.223 2.439 0.283
    let private dragon (b: MeshBuilder) =
        let black = paint 0.056 0.065 0.079
        let carbon = paint 0.106 0.122 0.14
        let basalt = paint 0.145 0.168 0.187
        let cyan = hot ion
        body b 0. black [|-2.951,0.104,-0.116,0.008;-1.489,0.511,-0.225,0.281;
                          0.293,0.781,-0.325,0.515;1.168,0.595,-0.274,0.453;2.313,0.161,-0.133,0.207|]
        cabin b -2.467 2.166 0.344 0.068 0.435 (MeshColor.glass 0.012 0.032 0.045 0.) black
        for p,_ in dragons do
            let s = float (sign p.X)
            let at x y z = v (s*x) y z
            let blade lo hi c = plate b [|at 0.031 (0.532-lo*0.137) (0.161+lo);
                                           at 0.433 (0.423-lo*0.137) (0.66+lo);
                                           at 0.408 (0.423-hi*0.137) (0.66+hi);
                                           at 0.031 (0.532-hi*0.137) (0.161+hi)|] Vec3.up c
            blade 0. 0.634 carbon
            blade 0.643 1.442 basalt
            // Die Außenkante knickt am Flügelende nach unten, die Hinterkante stufenweise vor.
            foil b s carbon black [|0.382,-0.041,-2.636,1.774,0.157;1.214,0.032,-1.415,2.284,0.288;
                                    1.858,0.004,-0.834,1.247,0.196;2.951,-0.072,0.001,1.607,0.107;
                                    3.19,-0.381,0.149,0.468,0.039|]
            let cheek t x y = at (0.747+x*t) y (-3.309+t*2.892)
            b.Loft([|ProceduralMeshes.hullSection (s*0.73) -3.318 0.163 -0.164 -0.022
                     ProceduralMeshes.hullSection (s*0.798) -1.561 0.331 -0.214 0.219
                     ProceduralMeshes.hullSection (s*0.978) -0.366 0.518 -0.242 0.399
                     ProceduralMeshes.hullSection (s*1.024) 1.669 0.483 -0.208 0.393|],true,true,black)
            let ridge t = cheek t 0.165 (-0.014+0.531*t)
            for a,c in [0.,0.46;0.464,0.72;0.724,1.] do
                let edge t = cheek t 0.532 (-0.017+0.303*t)+v (s*0.115) 0. 0.
                let inner t = cheek t -0.139 (-0.012+0.327*t)-v (s*0.139) 0. 0.
                plate b [|ridge a;ridge c;edge c;edge a|] Vec3.up basalt
                plate b [|ridge a;inner a;inner c;ridge c|] Vec3.up carbon
                // Rautenförmige Sensorfelder sitzen unter der Außenhaut.
                let lens u t h =
                    let k = a+(c-a)*t
                    Vec3.lerp (ridge k) (edge k) u+Vec3.up*h
                let facet w l y tint =
                    let pts = [|lens 0.47 (0.5-l) y;lens (0.47-w) 0.49 y
                                lens 0.47 (0.5+l) y;lens (0.47+w) 0.586 y|]
                    b.PolygonOutward(pts,pts.[0]-Vec3.up,tint)
                facet 0.372 0.452 0.016 black
                facet 0.319 0.399 0.019 (if a=0. then smoke else carbon)
                stripe b (lens 0.471 0.278 0.023) (lens 0.471 0.494 0.023) Vec3.up 0.008 (if a=0. then cyan else black)
            b.Box(at 0.73 -0.093 -3.32,v 0.121 0.022 0.005,tar)
            body b p.X black [|-0.81,0.309,0.219,0.508;-0.387,0.388,0.185,0.661;
                               0.96,0.427,0.156,0.642;2.135,0.359,0.045,0.473;2.421,0.321,0.101,0.361|]
            intake b p.X 0.397 -0.747 0.247 0.108 carbon
            grille b (at 1.074 0.626 1.137) -0.144 0.19 0.365 5 black
            // Strahlungsarme, gezackte Klappen über dem Ansaugkanal.
            for j in 0..3 do
                let z = -0.274+float j*0.273
                let pt x t = at x (0.676-0.014*(z+t+0.387)) (z+t)
                for d in sides do
                    let flap t = pt (1.074+d*0.262) t
                    let panel h = [|pt 1.074 (0.013+h);flap (0.165+h);flap (0.383-h);pt 1.074 (0.231-h)|]
                    plate b (panel 0.) Vec3.up (if j=2 then basalt else carbon)
                    beam b (pt 1.074 0.018) (flap 0.169) 0.011 black
            stencil b (at 1.069 0.579 1.472) -0.144 0.102 8 ash
            for j in 0..4 do
                let dx = 0.839+float j*0.118
                b.Box(at dx 0.223 2.48,v 0.013 0.067 0.024,black)
            for dz in [0.;0.127] do
                let skin x z = at x (0.214-(x-1.858)*0.153) (z+dz)
                stripe b (skin 2.18 -0.201) (skin 2.612 0.324) Vec3.up 0.018 basalt
                stripe b (skin 2.612 0.324) (skin 2.212 0.394) Vec3.up 0.018 basalt
            fin b (s*1.163) 0.495 1.048 0.824 (s*0.559) 0.938 carbon basalt
            for y in sides do
                b.Box(p+v 0. (0.103*y) -0.049,v 0.361 0.039 0.113,black)
            b.Box(p,v 0.302 0.054 0.036,cyan)
            b.Box(at 1.91 -0.182 -0.072,v 0.203 0.072 0.245,carbon)
            for dx in [1.804;2.016] do cannon b (s*dx) -0.253 -1.142 1.086 0.06
            // Positionslicht bündig in der äußeren Bugfase.
            beam b (at 1.113 0.062 -1.693) (at 1.173 0.083 -1.409) 0.021 cyan

    // HK-12 · Offene Kupferspulen um die beiden Antriebe, mit gekühlten Felgen.
    let private storms = pair 0.998 0.181 2.712 0.558
    let private coil (b: MeshBuilder) (p: Vec3) =
        let at r z i =
            let a = tau*float i/24.
            p+v (cos a*r) (sin a*r) z
        let band r0 r1 z0 z1 c =
            for i in 0..23 do
                let edge j = [|at r0 z0 j; at r0 z1 j; at r1 z1 j; at r1 z0 j|]
                let a,b' = edge i,edge (i+1)
                let inside = (a.[0]+a.[2]+b'.[0]+b'.[2])/4.
                for k in 0..3 do
                    let n = (k+1)%4
                    b.PolygonOutward([|a.[k];a.[n];b'.[n];b'.[k]|],inside,c)
        band 0.801 0.919 -0.942 -0.115 bronze
        for z in [-0.996;-0.72;-0.409;-0.16] do
            band 0.778 0.946 z (z+0.086) iron
            band 0.812 0.954 (z+0.029) (z+0.052) gold
        for z in [-0.887;-0.561;-0.285] do band 0.766 0.921 z (z+0.089) amber
        for i in 0..3..21 do
            beam b (at 0.58 -0.857 i) (at 0.928 -0.821 i) 0.063 steel
            beam b (at 0.82 -0.94 i) (at 0.656 -1.752 i) 0.048 iron
            beam b (at 0.923 -0.879 i) (at 0.923 -0.167 i) 0.053 ash
            beam b (at 0.979 -0.77 i) (at 0.979 -0.331 i) 0.018 ice

    let private stormForge (b: MeshBuilder) =
        let indigo = paint 0.2 0.209 0.352
        let denim = paint 0.316 0.346 0.498
        let plasma = light 0.113 0.663 1. 1.
        body b 0. indigo [|-2.933,0.188,-0.131,0.016;-1.773,0.424,-0.252,0.302;
                           -0.627,0.554,-0.396,0.546;0.553,0.633,-0.418,0.613;1.881,0.419,-0.255,0.427|]
        glass b -2.85 2.242 0.367 0.153 0.528 (MeshColor.glass 0.601 0.245 0.055 0.38) denim
        grille b (v 0. 0.607 0.231) 0.057 0.292 0.64 6 ice
        for p,r in storms do
            let s = float (sign p.X)
            let x = s*0.783
            body b x denim [|-3.335,0.161,-0.217,-0.066;-2.29,0.301,-0.264,0.236;
                             -1.167,0.453,-0.294,0.418;0.193,0.508,-0.359,0.491;1.394,0.536,-0.277,0.402|]
            b.Box(v x -0.137 -3.286,v 0.113 0.047 0.146,plasma)
            for d in sides do
                let pos a y z = v (x+a*d) y z
                beam b (pos 0.137 -0.152 -3.386) (pos 0.311 0.12 -2.193) 0.046 indigo
                beam b (pos 0.166 -0.151 -3.32) (pos 0.319 0.029 -2.201) 0.014 plasma
                beam b (pos 0.318 0.063 -2.177) (pos 0.438 0.141 -1.264) 0.031 bronze
                beam b (pos 0.328 0.086 -2.09) (pos 0.361 0.115 -1.762) 0.026 amber
            // Segmentierte Beschleunigerschiene, isolierte Spulen und Kühlleitungen.
            let rail dx z h = v (x+dx) (0.249+(z+2.29)*0.162+h) z
            for d in sides do
                let bus z h = rail (d*0.167) z h
                conduit b [|bus -2.221 0.;bus -2.064 0.066;bus -1.388 0.066;bus -1.24 0.|] 0.035 gold
            for j in 0..5 do
                let z = -2.081+float j*0.133
                let across dx h = rail dx z h
                beam b (across -0.122 0.029) (across 0.122 0.029) 0.047 iron
                beam b (across -0.082 0.081) (across 0.082 0.081) 0.022 (if j=0 then amber else plasma)
                for d in sides do
                    tube b (rail (d*0.167) z 0.066) (rail (d*0.167) (z+0.053) 0.066) 0.053 8 bronze
            for d in sides do
                let conductor z h = v (x+d*0.087) (-0.051+(z+3.335)*0.289+h) z
                beam b (conductor -3.286 0.) (conductor -2.337 0.) 0.019 gold
                beam b (conductor -3.287 0.018) (conductor -2.841 0.018) 0.01 plasma
            stencil b (v x 0.444 -0.914) 0.054 0.117 12 ivory
            foil b s indigo denim [|1.,0.018,-1.23,1.325,0.269;1.65,0.101,-0.891,1.576,0.242;
                                    2.698,-0.086,-0.206,1.319,0.117|]
            let pod = s*2.623
            body b pod denim [|-0.381,0.185,-0.329,0.025;0.103,0.224,-0.384,0.221;1.131,0.201,-0.167,0.137|]
            for y in [-0.258;-0.068] do cannon b pod y -1.405 1.23 0.079
            optic b (v (s*1.937) -0.119 -0.431) face 0.293 plasma
            let charger z = v (s*1.937) -0.119 z
            tube b (charger -0.437) (charger 0.645) 0.31 12 indigo
            for z in [-0.39;-0.266;0.356] do
                tube b (charger z) (charger (z+0.083)) 0.339 12 gold
            for d in sides do
                let pt dx y z = v (s*(dx+d*0.057)) y z
                let path = [|pt 1.28 0.609 0.815;pt 1.542 0.436 0.649;pt 1.886 0.32 0.537;pt 2.22 0.161 0.51|]
                conduit b path 0.033 bronze
                for k in 1..2 do
                    let t = v 0. 0.035 0.
                    beam b (path.[k]+t) (path.[k+1]+t) 0.011 plasma
            body b p.X indigo [|-0.626,0.302,0.224,0.642;-0.116,0.413,0.185,0.787;1.495,0.481,0.121,0.691|]
            intake b p.X 0.514 -0.58 0.221 0.136 denim
            grille b (v p.X 0.761 0.584) -0.06 0.224 0.624 5 plasma
            drive b (p,r) frost denim
            coil b p

    // HX-01 · Zusammenhängende Sichel vom Bugsporn bis zur Flügelspitze.
    let private lilac = paint 0.536 0.453 0.72
    let private plum = metal 0.255 0.148 0.393
    let private halo (b: MeshBuilder) (p: Vec3) (normal: Vec3) radius =
        let at t = p+normal*(t*radius)
        let layer a z r c = tube b (at a) (at z) (r*radius) 24 c
        layer -0.22 0.106 1. plum
        layer 0.087 0.143 0.946 gold
        layer 0.135 0.185 0.884 lilac
        layer 0.172 0.209 0.815 iron
        layer 0.196 0.215 0.761 ice
        layer 0.209 0.229 0.692 plum
        layer 0.218 0.237 0.601 (hot ion)
        layer 0.229 0.255 0.532 navy
        layer 0.238 0.281 0.442 (MeshColor.glass 0.19 0.275 0.548 0.34)
        // Acht goldene Fassungen mit abgesetztem Leuchtkern.
        layer 0.279 0.316 0.236 plum
        layer 0.315 0.337 0.203 gold
        layer 0.336 0.354 0.151 (hot violet)
        layer 0.353 0.36 0.084 ice
        for i in 0..7 do
            let a = tau*float i/8.
            let d = v (cos a) 0. (sin a)
            beam b (at 0.176+d*(radius*0.79)) (at 0.163+d*(radius*0.957)) (radius*0.043) pearl
            let pt r k = at k+d*(r*radius)
            beam b (pt 0.69 0.213) (pt 0.393 0.295) (radius*0.026) gold
            tube b (pt 0.866 0.19) (pt 0.866 0.232) (radius*0.032) 6 plum
            let middle = a+tau/16.
            let facet r = at 0.291+v (cos middle) 0. (sin middle)*(radius*r)
            stripe b (facet 0.296) (facet 0.393) normal (radius*0.013) ice

    let private leviathans = stack 1.111 0.363 2.612 0.383
    let private leviathan (b: MeshBuilder) =
        let amethyst = MeshColor.glass 0.238 0.067 0.451 0.392
        let beamColor = hot violet
        body b 0. pearl [|-2.974,0.154,-0.151,-0.002;-2.134,0.396,-0.281,0.176;
                          -1.328,0.547,-0.32,0.373;-0.48,0.943,-0.316,0.572;
                          0.843,0.922,-0.311,0.572;1.732,0.566,-0.195,0.338;2.307,0.162,-0.096,0.126|]
        glass b -2.866 2.137 0.332 0.109 0.498 amethyst gold
        halo b (v 0. 0.577 0.188) Vec3.up 0.642
        grille b (v 0. 0.454 1.338) -0.264 0.199 0.426 5 beamColor
        for s in sides do
            let at x y z = v (s*x) y z
            let sections =
                [|1.116,1.15,-3.501,-0.257,0.033;0.806,1.294,-2.719,-0.092,0.151
                  0.598,1.285,-1.906,0.044,0.211;0.372,1.324,-1.349,0.106,0.258
                  0.307,1.656,-0.873,0.127,0.276;0.384,2.489,-0.394,0.089,0.287
                  0.398,2.848,0.195,0.046,0.268;0.458,2.715,0.831,0.053,0.207
                  0.499,1.913,1.459,0.086,0.174;0.657,1.358,1.83,0.128,0.154|]
            let point (lo,hi,z,y,h) t k =
                at (lo+(hi-lo)*t) (y+h*k-0.085*t) z
            for i in 1..sections.Length-1 do
                let strip a c k =
                    let f = point sections.[i-1]
                    let g = point sections.[i]
                    [|f a k;f c k;g c k;g a k|]
                b.Hexahedron(Array.append (strip 0. 1. -1.) (strip 0. 1. 1.),plum)
                for a,c,color in [0.,0.116,lilac;0.116,0.817,pearl;0.817,0.885,gold;0.885,1.,ivory] do
                    plate b (strip a c 1.) Vec3.up (if i=1 then gold else color)
                plate b (strip 0. 1. -1.) (-Vec3.up) lilac
                let edge t = point sections.[t] 1. 0.016
                beam b (edge (i-1)) (edge i) 0.019 (if i<5 then gold else beamColor)
                // Goldene Einlage folgt der tatsächlichen Wölbung jeder Flügelzelle.
                let top j t = point sections.[j] t 1.+v 0. 0.021 0.
                if i>=2 && i<=8 then
                    let a = top (i-1) 0.706
                    let c = top i 0.706
                    let mid = Vec3.lerp (top (i-1) 0.438) (top i 0.438) 0.5
                    beam b a c 0.013 plum
                    beam b a mid 0.009 gold
                    beam b mid c 0.009 gold
                    if i>=4 then
                        let jewel = Vec3.lerp a c 0.5
                        tube b (jewel-Vec3.up*0.032) (jewel+Vec3.up*0.022) 0.057 8 gold
                        tube b (jewel+Vec3.up*0.021) (jewel+Vec3.up*0.031) 0.039 8 plum
                        tube b (jewel+Vec3.up*0.03) (jewel+Vec3.up*0.038) 0.022 8 ice
                if i<=5 then
                    let lower j = point sections.[j] 0.998 -0.413
                    beam b (lower (i-1)) (lower i) 0.012 (if i<=2 then gold else beamColor)
            halo b (at 1.502 -0.269 -0.071) (-Vec3.up) 0.579
            let x = s*1.133
            body b x lilac [|-0.47,0.273,0.181,0.511;0.107,0.373,0.192,0.723;
                             0.985,0.431,0.188,0.773;1.924,0.374,0.103,0.698|]
            intake b x 0.416 -0.395 0.197 0.099 gold
            beam b (at 1.153 0.747 0.218) (at 1.153 0.79 0.963) 0.049 pearl
            for d in sides do
                let spine a z = at (1.133+d*a) (0.736+0.056*(z-0.107)) z
                beam b (spine 0.093 0.153) (spine 0.247 0.922) 0.022 gold
                for j in 0..3 do
                    let z = 0.243+float j*0.113
                    beam b (spine 0.156 z) (spine 0.264 (z+0.071)) 0.023 plum
            for y in [-0.198;-0.038] do
                jacket b (at 2.817 y -0.855) 0.074 0.39 gold
            fin b (s*1.256) 0.593 0.617 0.848 (s*0.376) 1.267 pearl gold
            body b (s*2.817) lilac [|-0.437,0.116,-0.264,-0.014;0.287,0.237,-0.318,0.179;
                                     0.899,0.182,-0.174,0.187;1.264,0.053,-0.009,0.103|]
            fin b (s*2.86) 0.014 0.328 0.466 (s*0.248) 0.753 pearl gold
            for y in [-0.198;-0.038] do
                cannon b (s*2.817) y -1.291 1.056 0.057
                tube b (at 2.817 y -1.305) (at 2.817 y -1.254) 0.038 8 beamColor
        for jet in leviathans do drive b jet violet plum

    let studies =
        [| study "SC-21" "Anvil" "Schwerer Starter-Jäger" 35000 "Moderat" "Massiv"
               "Vier feste Kanonen flankieren die Frontkanzel. Breite Stahlbänder halten die ockerfarbenen Kühler an den Flanken."
               Fixed anvil anvils (v 1. 0.49 0.13)
           study "SF-32" "Rhino" "Schwerer Panzer-Jäger" 65000 "Standard" "Verstärkt"
               "Zwei Panzerwangen schützen das Cockpit. Ein Zwillingsturm sitzt auf dem Rücken, Raketen hängen unter beiden Flügeln."
               (Single (mount 0.614 0.382 0.736)) rhino rhinos frost
           study "H-14" "Mastodon" "Schwerer Sturmjäger" 95000 "Gut" "Sehr hoch"
               "Unter den Deltaflügeln liegen zwei Bänke mit je 15 Werferzellen. Die festen Bugkanonen reichen über die Kanzel hinaus."
               Fixed mastodon mastodons flame
           study "HF-40" "Titan" "Schwerer Standard-Kampfjäger" 135000 "Hoch" "Massiv"
               "Ein flacher Zwillingsturm deckt den Bug. An den kurzen Tragflächen sitzen zwei hochkant montierte Sechsermagazine."
               (Single (mount 0.601 0.26 0.625)) titan titans frost
           study "HB-06" "Behemoth" "Schwerer Bomber-Jäger" 190000 "Stabil" "Extrem"
               "Zwei Rotationskanonen und vier Bombenbehälter prägen den Bug. Ein Turm sitzt oben, der zweite sichert das Heck von unten."
               (Twin (mount 0.65 0.103 0.654, mount -0.636 0.768 0.564)) behemoth behemoths flame
           study "HR-08" "Black-Dragon" "Schwerer Tarn-Sturmjäger" 270000 "Hoch" "Verstärkt"
               "Die Tarnhülle schließt Geschütztürme aus. Fest montierte Kanonen liegen unter den geknickten Flügeln, die Düsen hinter flachen Blenden."
               Stealth dragon dragons ion
           study "HK-12" "Storm-Forge" "Schwerer Plasma-Jäger" 380000 "Sehr hoch" "Energieverstärkt"
               "Zwei Plasmalanzen bilden den gegabelten Bug. Offene Kupferspulen umschließen die Antriebe hinter der bernsteinfarbenen Kanzel."
               Fixed stormForge storms frost
           study "HX-01" "Leviathan" "Elite-Schwerjäger · Prototyp" 520000 "Maximal" "Maximal-Schilde"
               "Ein Schildring liegt hinter der violetten Kanzel. Zwei weitere sitzen unter den sichelförmigen Flügeln mit goldenen Vorderkanten."
               Fixed leviathan leviathans violet |]
