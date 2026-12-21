namespace SpaceEngine

open System
open FighterParts

/// Entwürfe der freien Werften in denselben Modellkoordinaten wie der Sperber.
/// Keine Rumpf-IDs, Kaufpreise oder Spielwerte. Ein Eintrag beschreibt nur die
/// Form und die Austritte für die optische Triebwerksprobe.
[<RequireQualifiedAccess>]
module FighterStudies =
    type Study =
        { Code: string; Name: string; Role: string; Detail: string
          Mesh: unit -> MeshData; Jets: (Vec3*float)[]; Light: Vec3 }

    let gnatCouplingZ = 0.92
    let private gnats = [|for x in sides do for y in sides -> v (x*0.887) (y*0.70) 0.95,0.188|]
    let private gnat () =
        let b = MeshBuilder()
        let globe t radius = ring 12 (v 0. 0. (sin t*radius)) (cos t*radius) (cos t*radius)
        b.Loft([|for i in -5..5 -> globe (float i*0.286) 0.895|],true,true,smoke)
        b.Loft([|ring 12 (v 0. 0. 0.16) 0.92 0.92;ring 12 (v 0. 0. 0.6) 0.78 0.78;ring 12 (v 0. 0. gnatCouplingZ) 0.48 0.48|],true,true,iron)
        for t in [-1.12;-0.55;0.15;0.78;1.22] do
            let rim = globe t 0.954
            for j in 0..11 do beam b rim.[j] rim.[(j+1)%12] 0.037 (if t=0.15 then ember else silver)
        for j in 0..5 do
            for i in -2..2 do
                let step k = (globe (float k*0.506) 0.965).[2*j+1]
                beam b (step i) (step (i+1)) 0.046 steel
        for p,r in gnats do
            let a = v (p.X*0.99) (p.Y*0.97) -0.128
            tube b a (v p.X p.Y 0.33) r 10 steel
            tube b a (a-v 0. 0. 0.08) (0.94*r) 10 ivory
            tube b (a-v 0. 0. 0.08) (a-v 0. 0. 0.09) (0.65*r) 10 tar
            beam b (p*0.48) a 0.112 silver
            beam b (a*0.65) (p-v 0. 0. 0.36) 0.101 iron
            drive b (p,r) blue ivory
        for s in sides do
            tube b (v (s*0.79) 0. 0.) (v (s*0.96) 0. 0.) 0.324 12 steel
            tube b (v (s*0.96) 0. 0.) (v (s*0.99) 0. 0.) 0.247 12 iron
            tube b (v (s*0.99) 0. 0.) (v (s*1.01) 0. 0.) 0.171 12 ember
            b.Box(v (s*0.395) -0.65 -0.43,v 0.14 0.15 0.39,steel)
            cannon b (s*0.395) -0.65 -1.58 0.91 0.073
            optic b (v (s*0.994) 0. 0.) (v s 0. 0.) 0.123 ice
            for d in sides do
                conduit b [|v (s*0.97) (d*0.214) 0.09;v (s*1.06) (d*0.45) 0.12;v (s*0.935) (d*0.699) 0.226|] 0.029 ember
        b.Box(v 0. 0.805 -0.177,v 0.224 0.163 0.182,iron)
        b.Box(v 0. 0.976 -0.203,v 0.231 0.037 0.201,ivory)
        optic b (v -0.081 0.846 -0.324) (v 0. 0. -1.) 0.114 ice
        optic b (v 0.132 0.851 -0.346) (v 0. 0. -1.) 0.06 amber
        tube b (v 0.088 0.98 -0.13) (v 0.088 1.304 -0.014) 0.016 6 silver
        b.Box(v 0.088 1.301 -0.014,v 0.023 0.028 0.023,amber)
        intake b 0. -0.808 -0.44 0.191 0.082 ember
        b.Build()

    let private stingers = pair 1.52 0.07 2.13 0.208
    let private stinger () =
        let b = MeshBuilder()
        body b 0. ivory [|-1.93,0.16,-0.15,0.06;-1.34,0.39,-0.26,0.17;-0.52,0.47,-0.28,0.21;0.48,0.38,-0.18,0.13;0.91,0.20,-0.12,0.05|]
        glass b -1.64 1.82 0.341 0.158 0.405 smoke steel
        intake b 0. -0.077 -1.96 0.125 0.076 iron
        b.Box(v 0. 0.07 1.625,v 1.56 0.052 0.155,ivory)
        b.Box(v 0. 0.116 1.604,v 0.54 0.018 0.17,ember)
        grille b (v 0. 0.155 0.394) -0.08 0.174 0.327 4 ember
        for p,r in stingers do
            let x,s = p.X,float (sign p.X)
            let at dy z = v x (0.07+dy) z
            body b x pearl [|-1.42,0.165,-0.23,0.15;-1.20,0.255,-0.25,0.201;-0.36,0.24,-0.21,0.204;0.23,0.153,-0.094,0.115|]
            foil b s grey ember [|0.32,0.,-0.95,-0.08,0.084;1.41,0.,-0.81,-0.25,0.056;2.02,-0.09,-0.43,-0.12,0.03|]
            for h in [-0.122;0.122] do
                beam b (at h 0.) (at h 1.59) 0.045 iron
                cannon b x (h-0.04) -2.38 1.08 0.062
            b.Box(at 0.128 -1.07,v 0.251 0.081 0.11,ember)
            grille b (at 0.154 -0.643) 0. 0.147 0.446 5 ember
            for d in sides do
                let rail y z = at y z+v (d*0.115) 0. 0.
                conduit b [|rail 0.084 -0.29;rail 0.175 0.112;rail 0.175 0.806;rail 0.13 1.529|] 0.028 (if d=s then ember else silver)
                tube b (rail -0.069 0.18) (rail -0.069 1.42) 0.034 8 iron
            optic b (at 0.141 -1.396) (v 0. 0. -1.) 0.059 amber
            for j in 0..5 do
                let q i = at (if i%2=0 then 0.12 else -0.12) (0.04+float i*0.251)
                beam b (q j) (q (j+1)) 0.028 steel
            drive b (p,r) blue grey
            for dy in sides do fin b x 0.07 1.26 (dy*0.515) (s*0.09) 0.56 ivory ember
        b.Build()


    let private swifts = pair 0.425 0.27 1.94 0.31
    let private swift () =
        let b = MeshBuilder()
        body b 0. pearl [|-2.26,0.198,-0.226,0.02;-1.77,0.355,-0.31,0.21;-0.59,0.55,-0.41,0.28;0.32,0.82,-0.29,0.375;1.4,0.72,-0.19,0.235|]
        glass b -1.995 1.91 0.38 0.179 0.47 smoke silver
        for p,r in swifts do
            let s = float (sign p.X)
            foil b s pearl grey [|0.46,0.,-0.8,1.26,0.16;1.2,0.06,-0.36,1.17,0.112;2.26,-0.11,0.5,1.21,0.087|]
            body b p.X pearl [|-0.2,0.186,0.18,0.48;0.08,0.292,0.014,0.612;0.93,0.303,0.019,0.617|]
            intake b p.X 0.372 -0.164 0.186 0.122 steel
            grille b (v p.X 0.628 0.382) 0.009 0.146 0.457 5 ice
            drive b (p,r) blue grey
            let tip = s*2.235
            body b tip grey [|0.04,0.107,-0.28,0.056;0.52,0.128,-0.294,0.1;1.29,0.052,-0.178,0.003|]
            for d in sides do
                fin b tip -0.096 0.21 (d*0.96) (-s*0.28) 1.06 pearl steel
                cannon b tip (-0.108+d*0.105) -0.969 1.11 0.057
                let anchor y z = v (tip-s*y*0.28+s*0.043) (-0.096+d*y) z
                beam b (anchor 0.14 0.48) (anchor 0.716 0.856) 0.028 navy
                beam b (anchor 0.61 0.823) (anchor 0.61 1.285) 0.046 navy
                beam b (anchor 0.536 0.791) (anchor 0.536 1.21) 0.018 ice
            optic b (v (tip+s*0.085) -0.087 0.531) (v s 0. 0.) 0.135 ice
            cannon b (s*0.258) -0.255 -2.44 0.91 0.041
        optic b (v 0. -0.084 -2.241) (v 0. 0. -1.) 0.098 amber
        b.Build()

    let private darts = pair 0.592 0.236 2.19 0.263
    let private dart () =
        let b = MeshBuilder()
        body b 0. navy [|-3.63,0.028,-0.109,-0.06;-2.18,0.203,-0.185,0.121;-1.,0.334,-0.234,0.239;0.51,0.582,-0.22,0.35;1.66,0.42,-0.12,0.24|]
        glass b -1.87 1.78 0.274 0.165 0.329 smoke silver
        for p,r in darts do
            let s = float (sign p.X)
            foil b s pearl navy [|0.13,-0.068,-2.16,1.52,0.089;0.87,0.,0.01,1.64,0.103;1.98,-0.046,1.09,1.53,0.043|]
            foil b s navy pearl [|0.86,0.12,0.81,1.48,0.047;1.97,0.021,1.17,1.52,0.022|]
            body b p.X navy [|-0.54,0.168,-0.03,0.29;0.21,0.285,-0.096,0.466;1.62,0.269,-0.091,0.545|]
            intake b p.X 0.145 -0.55 0.162 0.124 navy
            drive b (p,r) blue navy
            fin b (p.X*1.16) 0.395 0.78 0.79 (s*0.22) 1.09 navy pearl
            grille b (v p.X 0.519 0.783) 0.055 0.103 0.478 6 ice
            let livery y z = v (p.X+s*0.193) y z
            beam b (livery 0.336 -0.22) (livery 0.474 0.344) 0.032 pearl
            beam b (livery 0.474 0.344) (livery 0.532 1.259) 0.033 pearl
            beam b (livery 0.509 0.393) (livery 0.534 0.863) 0.016 ice
            let tooth x z = v (s*x) -0.131 z
            b.Slab([|tooth 0.235 -3.49;tooth 0.373 -2.25;tooth 0.49 -1.16;tooth 0.138 -1.67|],[|0.012;0.052;0.113;0.089|],Vec3.up,pearl)
            cannon b (s*1.957) -0.04 0.082 1.19 0.048
            beam b (v (s*0.065) -0.006 -3.08) (v (s*0.131) 0.144 -2.083) 0.019 ice
            beam b (v (0.18*s) 0.241 -0.93) (v (0.313*s) 0.354 0.48) 0.038 silver
        b.Build()

    let private talons = pair 0.693 0.177 2.285 0.315
    let private talon () =
        let b = MeshBuilder()
        body b 0. grey [|-2.32,0.181,-0.224,0.07;-1.71,0.353,-0.324,0.215;-0.21,0.531,-0.343,0.298;1.88,0.351,-0.17,0.246|]
        glass b -1.98 1.86 0.359 0.163 0.493 smoke iron
        for p,r in talons do
            let s = float (sign p.X)
            body b (s*0.217) pearl [|-2.72,0.065,-0.221,-0.045;-2.04,0.126,-0.28,0.129;-1.46,0.173,-0.236,0.202|]
            foil b s pearl red [|0.64,0.,-0.86,1.42,0.202;1.45,0.106,-0.59,1.14,0.129;2.29,-0.113,-0.724,0.618,0.064;2.81,-0.35,0.128,0.64,0.034|]
            body b p.X pearl [|-1.02,0.255,-0.21,0.344;-0.72,0.345,-0.291,0.455;0.296,0.365,-0.239,0.573;1.53,0.338,-0.156,0.523|]
            intake b p.X 0.051 -1.036 0.291 0.303 red
            drive b (p,r) flame steel
            fin b (0.856*s) 0.398 0.317 0.845 (s*0.224) 1.373 pearl red
            let tip = s*2.29
            b.Box(v tip -0.09 -0.305,v 0.135 0.166 0.495,grey)
            for d in sides do
                let y = -0.096+d*0.104
                cannon b tip y -1.98 1.43 0.078
                tube b (v tip y -1.647) (v tip y -1.537) 0.076 10 red
                tube b (v tip y -1.395) (v tip y -1.338) 0.071 10 amber
            grille b (v p.X 0.579 0.686) -0.042 0.145 0.544 6 red
            b.Box(v tip 0.094 -0.338,v 0.14 0.04 0.319,red)
            optic b (v tip 0.103 -0.633) (v 0. 0. -1.) 0.064 amber
            let cheek x y z = v (s*x) y z
            conduit b [|cheek 0.916 0.341 -0.921;cheek 0.974 0.394 -0.67;cheek 1.015 0.39 0.282;cheek 1.004 0.274 1.185|] 0.052 red
            beam b (cheek 0.23 -0.027 -2.627) (cheek 0.218 0.143 -2.022) 0.032 red
        b.Box(v 0. 0.313 0.33,v 0.115 0.027 0.345,red)
        b.Build()

    let private whispers = pair 0.821 0.196 1.97 0.198
    let private whisper () =
        let b = MeshBuilder()
        let graphite = paint 0.081 0.102 0.125
        let carbon = paint 0.047 0.06 0.078
        let cyan = hot ion
        body b 0. carbon [|-2.77,0.042,-0.063,0.018;-1.33,0.496,-0.172,0.198;0.12,0.911,-0.263,0.382;1.74,0.312,-0.08,0.194|]
        glass b -1.87 1.845 0.32 0.177 0.265 (MeshColor.glass 0.016 0.041 0.06 0.) carbon
        for p,_ in whispers do
            let s = float (sign p.X)
            foil b s graphite carbon
                [|0.22,0.,-2.37,1.56,0.092;1.095,0.02,-0.758,1.14,0.161
                  1.804,0.056,-0.29,1.68,0.101;2.857,-0.216,0.238,0.374,0.034|]
            foil b s carbon graphite [|0.256,0.046,-2.698,0.43,0.039;0.78,0.184,-0.74,1.35,0.12;1.39,0.14,0.222,0.78,0.034|]
            body b p.X carbon [|-0.72,0.053,0.111,0.231;0.21,0.395,0.111,0.464;1.74,0.37,0.045,0.356;1.95,0.27,0.142,0.25|]
            b.Box(p,v 0.255 0.037 0.021,cyan)
            for d in sides do
                b.Box(p+v 0. (d*0.061) -0.013,v 0.286 0.019 0.081,graphite)
            for i in [0.;0.094] do
                let t = v 0. 0. i
                beam b (v (s*1.21) 0.197 0.481+t) (v (s*1.642) 0.178 0.762+t) 0.019 cyan
            grille b (v p.X 0.409 1.206) -0.071 0.182 0.566 6 cyan
            let ridge x y z = v (s*x) y z
            beam b (ridge 0.552 0.474 0.253) (ridge 0.558 0.383 1.62) 0.021 iron
            beam b (ridge 0.584 0.466 0.253) (ridge 0.585 0.421 0.838) 0.011 cyan
            beam b (ridge 0.375 0.096 -1.974) (ridge 0.616 0.241 -0.843) 0.026 graphite
            beam b (ridge 0.378 0.106 -1.927) (ridge 0.44 0.144 -1.641) 0.012 cyan
            beam b (v (s*0.49) 0.175 -1.324) (v (s*0.613) 0.234 -0.934) 0.021 cyan
            fin b (s*1.78) 0.067 0.494 0.41 (s*0.865) 0.88 carbon graphite
        b.Build()

    let private wasps = [|v 0. 0.096 2.094,0.443|]
    let private wasp () =
        let b = MeshBuilder()
        body b 0. pearl [|-2.172,0.193,-0.181,0.104;-1.57,0.421,-0.34,0.246;-0.328,0.581,-0.387,0.34;0.38,0.628,-0.44,0.571;1.28,0.519,-0.352,0.496|]
        glass b -1.91 2.07 0.405 0.199 0.523 smoke steel
        drive b wasps.[0] blue steel
        for s in sides do
            foil b s pearl gold [|0.443,0.,-1.11,1.33,0.149;1.16,0.199,-0.54,1.348,0.12;2.485,-0.268,1.01,1.63,0.041|]
            let x = s*0.722
            body b x pearl [|-3.035,0.048,-0.167,-0.109;-1.81,0.122,-0.21,0.027;-0.856,0.196,-0.261,0.172;0.58,0.224,-0.022,0.35;1.63,0.11,0.,0.219|]
            // Oben offene Führung mit einem Lichtkern zwischen den Schienen.
            for d in sides do
                let rail z y w = v (x+d*w) y z
                beam b (rail -3.09 -0.139 0.043) (rail -1.52 0.014 0.112) 0.032 steel
                beam b (rail -2.37 -0.056 0.076) (rail -2.27 -0.044 0.081) 0.039 gold
            beam b (v x -0.108 -3.18) (v x 0.034 -1.645) 0.029 ice
            fin b (s*1.044) 0.214 0.18 0.858 (s*0.107) 1.006 pearl gold
            tube b (v (s*2.477) -0.26 0.34) (v (s*2.477) -0.26 1.672) 0.028 8 steel
            intake b x 0.2 -0.139 0.134 0.084 gold
            grille b (v (s*0.381) 0.555 0.678) -0.085 0.093 0.303 3 ice
            let hotRail y z = v x y z
            conduit b [|hotRail 0.058 -1.415;hotRail 0.218 -0.764; hotRail 0.272 -0.139|] 0.044 gold
            for j in 0..4 do
                let y = 0.099+0.028*float j
                let z = -1.32+0.116*float j
                tube b (hotRail y z) (hotRail (y+0.011) (z+0.042)) 0.074 10 (if j%2=0 then ice else iron)
        // Freistehender Feldring um die einzelne Düse.
        let pt radius z i =
            let a = tau*float i/32.
            v (radius*cos a) (0.096+radius*sin a) (z+0.343)
        for i in 0..31 do
            let arc r z w c = tube b (pt r z i) (pt r z (i+1)) w 8 c
            arc 1.131 1.553 0.083 (if i%4=0 then iron else gold)
            arc 0.973 1.565 0.048 ice
            arc 1.12 1.622 0.029 amber
            arc 1.12 1.478 0.022 amber
            if i%4=0 then
                beam b (pt 0.403 1.017 i) (pt 1.14 1.546 i) 0.057 steel
                beam b (pt 0.954 1.56 i) (pt 1.166 1.56 i) 0.068 iron
                optic b (pt 1.129 1.515 i) (v 0. 0. -1.) 0.074 ice
                optic b (pt 1.129 1.591 i) (v 0. 0. 1.) 0.074 ice
        b.Build()

    let private phoenixes = pair 0.678 0.548 2.026 0.263
    let private phoenix () =
        let b = MeshBuilder()
        let opal = paint 0.865 0.785 0.946
        let plum = metal 0.248 0.12 0.397
        let lilac = hot violet
        body b 0. opal [|-2.844,0.051,-0.114,-0.033;-1.869,0.37,-0.231,0.158;-0.716,0.506,-0.321,0.268;0.46,0.467,-0.205,0.394;1.719,0.083,0.212,0.319|]
        glass b -2.265 2.218 0.365 0.164 0.452 (MeshColor.glass 0.308 0.079 0.542 0.18) gold
        for p,r in phoenixes do
            let s = float (sign p.X)
            // Geschwungener Holm. Die beiden Bögen berühren sich nur an den Enden.
            let curve i outer =
                let t = float i/12.
                let a = t*Math.PI
                let width = 0.081+0.236*(1.-t)+0.089*sin a
                let x = 0.321+2.335*t+0.32*sin a
                let y = 0.167+0.432*sin a-0.37*t
                let z = 0.014-0.846*t+outer*sin a
                x,y,z-width,z+width,0.042+0.106*(1.-t)
            for k in [0.62;1.793] do
                let pos i =
                    let x,y,z,_,h = curve i k
                    v (s*x) (y+h) (z+0.05)
                for i in 0..11 do
                    let x,y,z,w,h = curve i k
                    let u,j,q,f,g = curve (i+1) k
                    b.Slab([|v (s*x) y z;v (s*x) y w;v (s*u) j f;v (s*u) j q|],[|h;h;g;g|],Vec3.up,if i=9 then gold else opal)
                    beam b (pos i) (pos (i+1)) 0.027 (if k>1. then lilac else gold)
                    let line x y z w h = v (s*x) (y+h+0.009) (z+(w-z)*0.766)
                    beam b (line x y z w h) (line u j q f g) 0.015 (if k>1. then gold else plum)
                    if i=3 || i=7 || i=10 then
                        let jewel = v (s*x) (y+h) ((z+w)*0.5)
                        tube b jewel (jewel+v 0. 0.034 0.) 0.075 8 gold
                        tube b (jewel+v 0. 0.032 0.) (jewel+v 0. 0.048 0.) 0.051 8 lilac
            let x = s*2.608
            body b x opal [|-1.438,0.069,-0.247,-0.135;-0.866,0.161,-0.305,-0.065;-0.324,0.111,-0.214,-0.021|]
            for d in sides do cannon b (x+d*0.078) -0.182 -2.094 0.973 0.044
            foil b s opal gold [|0.242,0.046,-1.066,1.113,0.131;0.763,0.191,-0.178,1.44,0.112;1.163,0.367,0.413,1.282,0.069|]
            body b p.X opal [|-0.426,0.093,0.051,0.252;0.466,0.297,0.16,0.678;1.248,0.281,0.253,0.86|]
            drive b (p,r) violet gold
            fin b p.X 0.665 0.627 0.732 (s*0.397) 1.097 opal gold
            let crest t z = v (p.X+s*(0.043+0.397*t)) (0.665+0.732*t) z
            beam b (crest 0.099 0.826) (crest 0.766 1.266) 0.036 gold
            beam b (crest 0.112 0.964) (crest 0.655 1.306) 0.022 lilac
            optic b (v p.X 0.491 0.254) (v 0. 0. -1.) 0.152 lilac
            let talon = s*0.551
            body b talon opal [|-2.789,0.018,-0.171,-0.104;-1.73,0.136,-0.25,0.028;-1.18,0.187,-0.24,0.103;-0.54,0.102,-0.092,0.151|]
            beam b (v talon -0.104 -2.765) (v talon 0.044 -1.538) 0.041 lilac
            tube b (v p.X 0.491 0.143) (v p.X 0.492 0.318) 0.149 12 plum
        b.Build()

    let private study code name role detail mesh jets tint =
        { Code=code; Name=name; Role=role; Detail=detail; Mesh=mesh; Jets=jets; Light=tint }

    let nanoGnat =
        study "SC-01" "Nano-Gnat" "Kapselaufklärer"
            "Ein Stahlkäfig schützt die Glaskugel. Vier kleine Triebwerke sitzen direkt an den Streben." gnat gnats blue

    let studies =
        [| nanoGnat
           study "S-12" "Stinger" "Leichter Jäger"
               "Zwei offene Fachwerkträger verbinden die Waffen mit den Triebwerken. Die Kanzel hängt frei dazwischen." stinger stingers blue
           study "F-18" "Swift" "Patrouillenjäger"
               "Die breiten Flügel enden in hohen, nach innen geknickten Leitwerken. Die Kanonen liegen in deren Mitte." swift swifts blue
           study "F-24" "Dart" "Abfangjäger"
               "Der lange blaue Bug ragt weit vor die schmalen Deltaflügel. Zwei helle Klingen flankieren die Spitze." dart darts blue
           study "SF-05" "Talon" "Nahkampfjäger"
               "Rote Einlässe und ein geteilter Bug rahmen die Kanzel. An den abgesenkten Flügelenden sitzen Doppelkanonen." talon talons flame
           study "SR-07" "Whisper" "Tarnjäger"
               "Unter den gefalteten Graphitflächen verbergen sich zwei flache Düsen. Türkise Lichtschlitze zeichnen das Heck nach." whisper whispers ion
           study "K-09" "Pulse-Wasp" "Plasmajäger"
               "Zwei leuchtende Lanzen verlängern den Bug. Ein kupferner Ring umschließt den einzelnen Antrieb." wasp wasps blue
           study "X-02" "Aura-Phoenix" "Abfangjäger · Prototyp"
               "Perlmuttfarbene Bögen öffnen sich zu zwei Sicheln. Die goldenen Kanten laufen in schmalen Flügelspitzen aus." phoenix phoenixes violet |]

    let comparison =
        study "REF" "Sperber" "Leichte Eskorte" "Aktuelles Serienmodell der Werft."
            PlayerMeshes.sparrow PlayerMeshes.sparrowHull.Engines blue
