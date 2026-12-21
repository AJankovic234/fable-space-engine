namespace SpaceEngine

open System
open FighterParts

/// Entwürfe der freien Werften. Wie bei der FTA in Metern, Bug -Z, Deck +Y.
/// Die Länge über alles schließt feste Ausleger ein, den Abgasstrahl nicht.
[<RequireQualifiedAccess>]
module CorvetteStudies =
    type Study =
        { Model: FighterStudies.Study; Credits: int; LengthMeters: int
          Armor: string; Armament: string; Turrets: Vec3[]; FixedGuns: Vec3[] }

    let private graphite = paint 0.095 0.123 0.148
    let private gunmetal = metal 0.195 0.224 0.254
    let private slate = paint 0.293 0.355 0.427
    let private alloy = paint 0.489 0.509 0.52
    let private bone = paint 0.875 0.867 0.816
    let private brass = metal 0.915 0.687 0.323
    let private indigo = paint 0.213 0.181 0.334
    let private lilac = light 0.63 0.28 1. 0.86
    let private cyan = hot ion
    let private rib = ProceduralMeshes.hullSection
    let private seam = metal 0.049 0.066 0.078
    let private nickel = metal 0.524 0.579 0.592

    // Abgesetzter Deckel mit umlaufender Fuge, zwei Schnellverschlüssen
    // und einem eingelassenen Griff. Die Achsen folgen der jeweiligen Platte.
    let private cover (b: MeshBuilder) (p: Vec3) (across: Vec3) (along: Vec3) outward color trim =
        let n = Vec3.normalize (Vec3.cross along across)
        let n = if Vec3.dot n outward < 0. then -n else n
        let at x z t = p+across*x+along*z+n*t
        let outline r h =
            [|for x,z in [-0.73,-1.;0.73,-1.;1.,-0.77;1.,0.82;0.82,1.;-0.82,1.;-1.,0.82;-1.,-0.77] ->
                  at (r*x) (r*z) h|]
        b.Loft([|outline 1. -0.084;outline 1. 0.041|],false,true,seam)
        b.Loft([|outline 0.922 0.039;outline 0.852 0.112|],false,true,color)
        for s in sides do
            let slot u = at (s*u) 0.59 0.123
            stripe b (slot 0.39) (slot 0.69) n 0.112 seam
            stripe b (slot 0.44+n*0.012) (slot 0.64+n*0.012) n 0.053 nickel
        stripe b (at -0.32 -0.59 0.12) (at 0.32 -0.59 0.12) n 0.117 iron
        stripe b (at -0.21 -0.59 0.13) (at 0.21 -0.59 0.13) n 0.051 trim

    // Wartungsmarke mit zwei Strichen unterschiedlicher Länge.
    let private datum b (p: Vec3) (axis: Vec3) (across: Vec3) n paint =
        for dz,len in [0.,1.;0.23,0.58] do
            let a = p+axis*dz
            stripe b a (a+across*len) n 0.065 paint

    // Ein Blech je Spantenfeld. Auch verwundene Flächen folgen der Diagonale
    // des Rumpfs, die dunkle Fase sitzt nur auf dem äußeren Umfang.
    let private cladding (b: MeshBuilder) (a: Vec3) (c: Vec3) (d: Vec3) (e: Vec3) coat =
        let n = Vec3.normalize (Vec3.cross (e-c) (d-a))
        let center = (a+c+d+e)*0.25
        let skin =
            [|a;c;d;e|] |> Array.map (fun p ->
                Vec3.lerp p center (min 0.038 (0.079 / Vec3.length (center-p))))
        let top = skin |> Array.map (fun p -> Vec3.lerp p center 0.037+n*0.105)
        b.PolygonOutward(top,center-n*8.,coat)
        for i in 0..3 do
            let j = (i+1)%4
            b.PolygonOutward([|skin.[i];skin.[j];top.[j];top.[i]|],center,seam)
        if Vec3.length (c-a)>2.9 && Vec3.length (e-a)>5.5 then
            for i,j in [0,3;1,2] do
                let point t = Vec3.lerp top.[i] top.[j] t+n*0.013
                stripe b (point 0.07) (point 0.84) n 0.036 steel
                stripe b (point 0.866) (point 0.932) n 0.061 nickel

    // Aus der Spantentabelle entstehen die Außenhaut und einzeln gefaste Bleche.
    // Die Endspanten bestimmen die tatsächliche Länge, ohne nachträgliche Skalierung.
    let private shell (b: MeshBuilder) x color stations =
        let rows = stations |> Array.map (fun (z,w,lo,hi) -> rib x z w lo hi)
        b.Loft(rows,true,true,tar)
        for a,c in Array.pairwise rows do
            for j in 0..7 do
                let k = (j+1)%8
                let coat = if j=4 then gunmetal elif j=3 || j=5 then iron else color
                cladding b a.[j] a.[k] c.[k] c.[j] coat

    let private panel b normal color pts =
        ProceduralMeshes.armorPanel b pts normal 0.09 color iron

    // Obere und untere Kante der seitlich versetzten Längsspanten. Die
    // Mittelnaht und die schmalen Randfelder folgen auch gekrümmten Auslegern.
    let private blade (b: MeshBuilder) s skin edge underside stations =
        let row (z,x0,x1,y,h) u dy =
            v (s*(x0+(x1-x0)*u)) (y+dy*h) z
        for a,c in Array.pairwise stations do
            let face u w dy = [|row a u dy;row c u dy;row c w dy;row a w dy|]
            b.Hexahedron(Array.append (face 0. 1. -1.) (face 0. 1. 1.),gunmetal)
            for u,w,tint in [0.,0.15,edge;0.15,0.87,skin;0.87,1.,skin] do
                panel b Vec3.up tint (face u w 1.)
            panel b (-Vec3.up) underside (face 0. 1. -1.)
            for u,d in [0.,-s;1.,s] do
                let side = [|row a u 0.83;row c u 0.83;row c u -0.83;row a u -0.83|]
                panel b (v d 0. 0.) underside side

    let private louvres (b: MeshBuilder) (p: Vec3) w l count trim =
        b.Box(p,v w 0.14 l,iron)
        b.Box(p+v 0. 0.15 0.,v (w*0.91) 0.039 (l*0.91),tar)
        let dz = 1.68*l/float count
        for i in 0..count-1 do
            let z = (float i+0.5)*dz-l*0.84
            b.Box(p+v 0. 0.215 z,v (0.87*w) 0.074 (dz*0.262),if i=0 then trim else gunmetal)

    let private lamps (b: MeshBuilder) (p: Vec3) s count interval tint =
        for i in 0..count-1 do
            b.Box(p+v 0. 0. (float i*interval),v 0.09 0.105 (0.31*interval),
                  if i%5=3 then smoke else tint)
        b.Box(p+v (0.08*s) -0.245 (float (count-1)*interval*0.5),v 0.095 0.054 (float count*interval*0.53),iron)

    // Die Luken haben auf allen vier Schiffen dieselben Maße und geben
    // zusammen mit den Fenstern einen Größenbezug für die Decks.
    let private manhole (b: MeshBuilder) (p: Vec3) color trim =
        let at t = p+Vec3.up*t
        tube b (at -0.18) (at 0.091) 1.01 10 iron
        tube b (at 0.09) (at 0.153) 0.846 10 color
        for s in sides do
            b.Box(at 0.164+v (s*0.594) 0. 0.,v 0.096 0.08 0.28,gunmetal)
        b.Box(at 0.168,v 0.267 0.025 0.063,trim)
        b.Box(at 0.17+v 0. 0. 0.167,v 0.154 0.025 0.041,trim)

    let private radiator (b: MeshBuilder) y z w h tint =
        let mid = v 0. y z
        b.Box(mid,v w h 0.41,gunmetal)
        b.Box(mid+v 0. 0. 0.44,v (w*0.88) (h*0.84) 0.14,tar)
        for i in -4..4 do
            let p = mid+v 0. (float i*h*0.17) 0.62
            b.Box(p,v (w*0.83) (h*0.049) 0.107,steel)
        for s in sides do
            b.Box(mid+v (s*w*0.931) 0. 0.439,v 0.073 (h*0.5) 0.104,tint)

    let private aerial b (p: Vec3) height =
        let at t = p+Vec3.up*(t*height)
        for a,c,w,col in [0.,0.24,0.19,iron;0.24,0.66,0.096,steel;0.66,1.,0.047,silver] do
            tube b (at a) (at c) w 6 col
        b.Box(at 1.,v 0.066 0.078 0.066,ruby)

    // Umlaufende Brückenfenster unter dem vorspringenden Dach.
    let private bridge (b: MeshBuilder) (p: Vec3) w l height color trim glow =
        let deckAt y r =
            [|for x,z in [-0.55,-1.;0.55,-1.;1.,-0.44;1.,0.6;0.61,1.;-0.61,1.;-1.,0.6;-1.,-0.44] ->
                  p+v (x*w*r) (height*y) (z*l*r)|]
        let layer a c r t mat = b.Loft([|deckAt a r;deckAt c t|],true,true,mat)
        layer 0. 0.25 0.86 1.02 iron
        layer 0.25 0.35 1.02 1.02 trim
        layer 0.35 0.76 0.94 1. smoke
        layer 0.76 0.83 1.04 1.04 gunmetal
        layer 0.83 1. 1.04 0.86 color
        let low,high = deckAt 0.436 0.957,deckAt 0.688 0.994
        for i in [0;1;2;6;7] do
            let j = (i+1)%8
            let n = if i=0 then 7 elif i=2 || i=6 then 4 else 3
            let pt (row: Vec3[]) k = Vec3.lerp row.[i] row.[j] (k/float n)
            for k in 0..n-1 do
                let a,c = float k+0.044,float k+0.956
                b.PolygonOutward([|pt low a;pt high a;pt high c;pt low c|],p,glow)
        for i in [0;1;2;3;6;7] do beam b low.[i] high.[i] 0.103 steel
        if w>3. then
            let rim,inner = deckAt 1.003 0.796,deckAt 1.003 0.759
            for i in 0..7 do
                let j = (i+1)%8
                stripe b rim.[i] rim.[j] Vec3.up 0.061 seam
                stripe b inner.[i] inner.[j] Vec3.up 0.032 nickel
            // Lichtschlitze unter der Brüstung, mit separatem Mittelsteg.
            let rail = deckAt 0.285 1.025
            for i in [1;7] do
                let at t = Vec3.lerp rail.[i] rail.[(i+1)%8] t
                beam b (at 0.08) (at 0.92) 0.111 seam
                for a,c in [0.14,0.42;0.58,0.86] do beam b (at a) (at c) 0.126 trim

    // Die letzte Düsenlippe liegt auf dem Austrittspunkt des Triebwerks.
    let private nozzle (b: MeshBuilder) tint color (p: Vec3,r) =
        let at t = p+v 0. 0. (r*t)
        let annulus z0 z1 r0 r1 mat =
            b.Loft([|ring 16 (at z0) (r0*r) (r0*r);ring 16 (at z1) (r1*r) (r1*r)|],true,true,mat)
        annulus -3.4 -1.5 0.98 1.24 color
        annulus -1.52 -1.29 1.29 1.29 iron
        annulus -1.3 -0.94 1.19 0.99 steel
        annulus -0.95 -0.82 1.02 1.08 (hot tint)
        annulus -0.83 -0.09 1.07 1.18 gunmetal
        annulus -0.11 -0.067 1.19 1.19 steel
        // Gestaffelte Leuchtringe mit dunkler Trennfuge.
        let lip t radius = ring 16 (at t) (r*radius) (r*radius)
        let disc z rad mat = b.PolygonOutward(lip z rad,at -1.,mat)
        disc -0.061 1.082 tar
        disc -0.044 0.98 (hot tint)
        disc -0.027 0.72 iron
        disc -0.014 0.49 (hot tint)
        disc 0. 0.26 (light 0.98 0.96 1. 1.)
        for i in 0..15 do
            let a = tau*float i/16.
            let offset d = v (cos (a+d)) (sin (a+d)) 0.
            let blade t d radius = at t+offset d*(r*radius)
            let pts = [|blade -0.78 -0.17 1.09;blade -0.78 0.17 1.09
                        blade -0.15 0.142 1.18;blade -0.15 -0.142 1.18|]
            b.Slab(pts,Array.create 4 (0.04*r),offset 0.,if i%2=0 then iron else steel)
            // Schubvektorsteller an den Lamellen und radiale Zähne im Düsenring.
            if i%2=0 then
                let strut t rad = blade t 0. rad
                beam b (strut -1.42 1.276) (strut -0.47 1.166) (0.064*r) gunmetal
                beam b (strut -1.12 1.249) (strut -0.59 1.182) (0.069*r) nickel
            stripe b (blade -0.02 0. 0.72) (blade -0.02 0. 0.971) (-face) (r*0.031) gunmetal

    // Drehkranz und Doppelrohr der Korvetten. Die Sockelposition ist
    // zugleich der spätere Drehpunkt auf dem horizontalen Geschützdeck.
    let private turret (b: MeshBuilder) tint (p: Vec3) =
        let at t = p+Vec3.up*t
        tube b (at -0.19) (at 0.42) 2.32 12 iron
        tube b (at 0.41) (at 0.64) 2.09 12 steel
        let section z w h = rib p.X (p.Z+z) w (p.Y+0.63) (p.Y+h)
        b.Loft([|section -2. 1.47 2.15;section -0.27 2.14 2.88;section 1.52 2.14 2.88;section 2.2 1.52 2.39|],true,true,tint)
        b.Box(p+v 0. 1.58 -2.,v 1.22 0.553 0.217,tar)
        for s in sides do
            let axis z = p+v (s*0.718) 1.63 z
            for a,c,r,mat in [-3.61,-1.89,0.402,iron;-7.15,-3.6,0.219,steel;-7.46,-6.8,0.298,gunmetal;-7.51,-7.45,0.19,tar] do
                tube b (axis a) (axis c) r 8 mat
            tube b (axis -4.18) (axis -3.48) 0.321 8 gunmetal
            tube b (axis -3.72) (axis -3.48) 0.434 8 nickel
            beam b (axis -3.03+v 0. 0.394 0.) (axis -2.32+v 0. 0.394 0.) 0.065 signal
            let q = p+v (s*2.08) 1.73 0.45
            b.Box(q,v 0.19 0.55 0.96,iron)
            b.Box(q+v (s*0.19) 0. 0.,v 0.076 0.415 0.63,steel)
            tube b (q+v (s*0.23) 0. 0.) (q+v (s*0.39) 0. 0.) 0.355 8 gunmetal
            b.Box(q+v (s*0.405) 0. 0.,v 0.046 0.142 0.142,nickel)
            let slope z = p+v (s*1.04) (2.172+(z+2.)*0.422) z
            stripe b (slope -1.77) (slope -0.43) Vec3.up 0.097 gunmetal
        louvres b (p+v 0. 2.84 0.59) 0.89 0.71 4 steel
        b.Box(p+v -1.06 2.81 0.57,v 0.31 0.31 0.61,iron)
        b.Box(p+v -1.06 2.84 -0.05,v 0.207 0.117 0.06,ruby)

    let private cells (b: MeshBuilder) (p: Vec3) rows trim =
        let half = float rows*1.04
        b.Box(p,v 2.32 0.25 (half+0.26),gunmetal)
        b.Box(p+v 0. 0.246 0.,v 2.13 0.12 half,tar)
        for s in sides do
            for i in 0..rows-1 do
                let q = p+v (1.01*s) 0.357 ((float i+0.5)*2.08-half)
                b.Box(q,v 0.91 0.145 0.929,steel)
                b.Box(q+v 0. 0.164 0.,v 0.741 0.078 0.766,ash)
                b.Box(q+v (s*0.8) 0.201 0.,v 0.091 0.087 0.391,trim)
                b.Box(q+v (-s*0.46) 0.248 -0.489,v 0.12 0.025 0.106,amber)

    // CRV-01. Geteilter, hoher Bug mit Messlanzen und einer seitlichen
    // Kennung auf der ebenen Wange des oberen Kiefers.
    let private sulacoMark b s =
        let at i x y = v (s*4.226) (1.346+1.54*y) (-19.415-s*((float i-2.5)*1.36+0.91*(x-0.5)))
        for i,strokes in Array.indexed [|"acdfg";"bcdef";"def";"abcefg";"adef";"abcdef"|] do
            let line (key: string) a c =
                if strokes.Contains key then stripe b a c (v s 0. 0.) 0.106 bone
            for key,y in ["a",1.;"g",0.5;"d",0.] do line key (at i 0. y) (at i 1. y)
            for x,upper,lower in [0.,"f","e";1.,"b","c"] do
                line upper (at i x 0.56) (at i x 1.)
                line lower (at i x 0.) (at i x 0.44)

    // Außenliegendes Hydraulikpaket zwischen Turmausleger und Maschinenblock.
    let private manifold (b: MeshBuilder) s =
        let at x y z = v (s*x) y z
        b.Box(at 5.26 -0.29 11.91,v 0.76 1.81 3.64,gunmetal)
        for i in -1..1 do
            let y = float i*0.94-0.18
            let run z = at 6.27 y z
            let pipe = if i=0 then bronze else steel
            tube b (run 7.72) (run 16.27) 0.266 8 pipe
            for z in [7.73;10.84;14.43;15.91] do
                tube b (run z) (run (z+0.382)) 0.396 8 iron
            tube b (run 16.21) (at 7.3 y 18.41) 0.265 8 pipe
        for z in [8.11;14.26] do
            b.Box(at 6.48 -0.21 z,v 0.314 1.61 0.222,ash)
            for y in [-1.52;1.07] do
                b.Box(at 6.84 y z,v 0.072 0.154 0.154,nickel)
        for y in [-1.75;1.42] do
            beam b (at 5.61 y 14.19) (at 8.46 y 19.97) 0.31 iron
            beam b (at 5.93 y 14.67) (at 7.88 y 18.51) 0.343 alloy

    let private sulaco (b: MeshBuilder) =
        shell b 0. ash [|-29.,2.1,-3.3,2.4;-15.,3.2,-4.1,3.8;-6.,4.1,-4.15,4.4
                         2.,4.1,-4.15,4.4;10.,4.4,-4.5,4.4;20.,5.,-4.9,4.2;34.,4.,-4.,3.2|]
        shell b 0. alloy [|-30.,2.8,-0.64,4.4;-26.,4.1,-0.7,5.75;-13.,4.1,-0.7,5.75
                           -8.,3.67,-0.7,5.64;-4.,3.17,-0.7,4.56|]
        shell b 0. alloy [|-28.,2.66,-4.82,-1.37;-24.,3.87,-5.24,-1.1;-13.,3.87,-5.24,-1.1;-7.,3.5,-4.2,-1.1|]
        for y,z in [1.73,-30.;-3.1,-28.] do
            b.Box(v 0. y z,v 2.45 1.38 0.28,gunmetal)
            b.Box(v 0. y (z-0.31),v 2.08 1.03 0.13,tar)
            for s in sides do
                let lan t = v (s*1.52) y t
                tube b (lan z) (lan (z-3.07)) 0.43 8 steel
                tube b (lan (z-3.05)) (lan (z-5.22)) 0.253 8 iron
                tube b (lan (z-5.21)) (lan (if y>0. then -40. else -37.8)) 0.093 7 silver
                tube b (lan (z-2.17)) (lan (z-2.48)) 0.488 8 gunmetal
                tube b (lan (z-1.21)) (lan (z-1.54)) 0.465 8 bronze
                tube b (lan (z-4.81)) (lan (z-5.22)) 0.314 8 steel
            optic b (v 0. y (z-0.43)) face 0.54 (if y>0. then amber else ruby)
        aerial b (v -1.31 4.65 -28.15) 5.
        aerial b (v 1.43 4.65 -28.15) 3.68
        stencil b (v 0. 5.87 -20.1) 0. 1.55 1 pale
        louvres b (v 0. 5.86 -15.8) 1.83 1.38 6 iron
        bridge b (v 0. 5.14 -11.1) 2.76 2.15 1.78 alloy iron amber
        manhole b (v 0. 6.93 -11.1) ash pale
        radiator b -0.25 34. 2.48 2.24 amber
        cells b (v 0. 4.42 1.3) 4 bronze
        shell b 0. grey [|11.,3.9,-5.,4.1;14.,5.6,-5.6,4.94;17.,5.6,-5.6,4.94;22.,4.7,-5.1,4.61|]
        for s in sides do
            sulacoMark b s
            manifold b s
            let outer = v s 0. 0.
            let sidePlate y z = v (s*4.227) y z
            // Durchlaufende Wangenleiste, Riegel am Oberkiefer und Bugscanner.
            beam b (sidePlate 0.912 -24.91) (sidePlate 0.912 -13.91) 0.107 gunmetal
            datum b (sidePlate 3.39 -23.23) (-Vec3.up) (-face*1.87) outer pale
            for z in [-22.16;-20.08;-18.;-15.92] do
                b.Box(sidePlate 0.914 z,v 0.176 0.146 0.273,nickel)
            let shoulder z = v (s*(4.1+(z+26.)*0.325)) 2.45 z
            cover b (shoulder -27.82+outer*0.112) Vec3.up (v (s*0.466) 0. 1.43) outer ash signal
            cover b (v (s*3.984) -3.09 -14.41) (Vec3.up*0.872) (v 0. 0. 1.06) outer ash nickel
            let chamfer u z = v (s*(3.46+u)) (5.124-1.392*u) z
            let edge u z = chamfer u z+v (s*0.112) 0.081 0.
            for z in [-24.42;-21.82;-19.22;-16.62;-14.02] do
                cover b (edge 0. z) (v (s*0.371) -0.516 0.) (v 0. 0. 1.066) outer alloy steel
            lamps b (v (s*4.193) 3.86 -23.76) s 9 0.81 amber
            for z in [-24.19;-14.64] do
                b.Box(v (s*4.25) 2.19 z,v 0.135 1.33 0.213,ash)
                for y in [1.32;2.15;2.98] do b.Box(v (s*4.394) y z,v 0.074 0.147 0.265,steel)
            b.Box(v (s*2.39) 5.896 -20.,v 0.22 0.081 5.29,ash)
            for z in [-24.;-21.;-18.;-15.6] do
                b.Box(v (s*2.39) 6.01 z,v 0.29 0.082 0.21,steel)
            for z in [-25.33;-23.69;-22.05] do
                b.Box(v (s*1.41) 5.88 z,v 0.356 0.067 0.5,ash)
            b.Box(v (s*3.93) -3.15 -19.65,v 0.115 0.44 3.91,gunmetal)
            for z in [-22.26;-19.65;-17.04] do
                b.Box(v (s*4.09) -3.15 z,v 0.092 0.37 1.14,steel)
            // Gepanzerte Waffenausleger mit offenem Leitungskanal.
            shell b (s*5.11) ash [|-8.,1.,-1.,1.;-3.7,2.92,-2.16,2.25;4.8,2.92,-2.16,2.25;10.,1.24,-1.4,1.58|]
            b.Box(v (s*8.14) 0. 0.51,v 0.13 0.854 3.89,iron)
            for j in -5..5 do
                let z = 0.51+float j*0.653
                b.Box(v (s*8.32) 0. z,v 0.107 0.712 0.179,if j< -3 then alloy else gunmetal)
            for z in [3.47;9.5] do manhole b (v (s*3.06) 4.505 z) ash signal
            for y in [-0.88;0.;0.88] do
                let at z = v (s*4.56) y z
                tube b (at -7.5) (at 14.2) 0.25 7 iron
                for z in [6.8;9.2;11.6] do tube b (at z) (at (z+0.35)) 0.34 7 steel
            for z in [-3.1;2.86;6.02] do
                aerial b (v (s*5.96) -1.5 z) (if z<0. then -6.73 else -4.25)
            let x = s*5.48
            shell b x alloy [|16.5,2.09,-3.38,2.86;20.,4.25,-5.45,5.73;24.,4.25,-5.45,5.73
                              31.,4.25,-5.45,5.73;33.2,3.85,-5.14,5.15;35.4,3.6,-4.62,4.6|]
            for z in [21.;30.15;31.3] do
                b.Loft([|for t in [z;z+0.62] -> rib x t 4.42 -5.67 5.94|],true,true,if z=30.15 then red else gunmetal)
            louvres b (v x 5.87 26.) 1.87 2.33 9 steel
            for y in [-1.46;1.46] do
                b.Box(v (s*9.85) y 26.,v 0.18 1.29 3.42,ash)
                b.Box(v (s*10.016) y 26.,v 0.07 1.11 3.18,alloy)
                cover b (v (s*10.088) y 26.) (Vec3.up*0.89) (v 0. 0. 2.75) outer ash nickel
            for z in [22.56;24.89;27.22;29.15] do
                let c = v (s*9.23) 4.52 z
                let d = v (s*0.42) -0.976 0.
                beam b (c-d) (c+d) 0.137 gunmetal
                b.Box(c,v 0.219 0.223 0.248,steel)
            for y in [-1.27;1.27] do
                let lamp = v (s*8.46) y 18.72
                b.Box(lamp,v 0.56 0.55 0.89,gunmetal)
                optic b (lamp+face*0.88) face 0.422 (if y>0. then amber else iron)
            lamps b (v (s*9.91) 0. 22.8) s 7 0.81 amber
        b.Box(v 0. 3.76 26.,v 1.49 0.43 5.26,ash)
        louvres b (v 0. 4.21 26.) 1.27 4.9 13 silver
        b.Box(v 0. -4.7 24.,v 1.59 0.85 7.,iron)

    // CRV-04. Breites Vorschiff, zwei VLS-Bänke neben dem Brückenturm
    // und zwei Paare gestaffelter Lafetten mit freiem Schussfeld nach vorn.
    let private watchdog (b: MeshBuilder) =
        shell b 0. slate [|-42.,5.84,-2.96,2.06;-38.,7.08,-3.68,3.38;-29.,8.78,-4.12,4.6
                           -20.,10.1,-4.59,4.6;-8.,11.1,-5.,4.6;5.,11.1,-5.4,4.6
                           15.,10.6,-5.6,4.6;25.,10.2,-5.1,4.4;36.,6.4,-3.8,3.83|]
        b.Box(v 0. -0.45 -42.14,v 4.08 1.39 0.23,iron)
        b.Box(v 0. -0.45 -42.37,v 3.57 1.04 0.06,tar)
        for i in -5..5 do b.Box(v (float i*0.62) -0.45 -42.44,v 0.08 0.96 0.04,gunmetal)
        // Geneigter Bugpanzer und nummerierte Ladeluke.
        let slope = (4.6-3.38)/9.
        let bow x z = v x (4.73+slope*(z+29.)) z
        panel b Vec3.up ash [|bow -2.72 -36.8;bow 2.72 -36.8;bow 3.17 -30.3;bow -3.17 -30.3|]
        stencil b (bow 0. -33.45+v 0. 0.115 0.) slope 1.86 4 pale
        shell b 0. ash [|-5.,4.62,4.2,5.;-1.,5.04,4.2,7.27;6.,5.04,4.2,7.27;13.,4.56,4.2,6.1;18.,3.72,4.2,5.44|]
        shell b 0. slate [|-2.,3.31,5.,6.9;1.24,4.09,5.,11.5;7.2,4.09,5.,11.5;11.,3.21,5.,7.72|]
        bridge b (v 0. 10.36 4.) 5.54 5.21 3.67 slate steel (light 1. 0.344 0.083 0.8)
        radiator b 0. 36. 4.46 2.59 ice
        shell b 0. ash [|23.,2.94,3.8,4.76;26.,3.91,3.7,5.63;32.,3.91,3.6,5.63;35.,2.56,3.52,4.08|]
        louvres b (v 0. 5.73 28.97) 2.68 2.41 9 gunmetal
        louvres b (v 0. 4.72 -10.6) 1.61 2.54 7 steel
        manhole b (v 0. 4.74 -18.) slate signal
        louvres b (v 0. 14.08 5.62) 2.08 1.27 4 steel
        let mast y = v 0. y 5.21
        tube b (mast 14.) (mast 17.75) 0.84 8 gunmetal
        tube b (mast 17.74) (mast 21.) 0.36 8 steel
        for y,w in [16.4,3.63;18.8,2.55] do
            b.Box(mast y,v w 0.179 0.46,iron)
            for s in sides do
                b.Box(mast y+v (s*w) 0. 0.,v 0.32 0.34 0.54,alloy)
                b.Box(mast y+v (s*w) 0. -0.54,v 0.18 0.15 0.063,ruby)
                beam b (mast (y-1.53)) (mast y+v (s*w*0.78) -0.19 0.) 0.121 steel
        // Querliegendes Radar mit geneigtem Reflektor und Speisearm.
        let scan = v 0. 17.86 4.48
        b.Box(scan,v 2.41 0.57 0.24,iron)
        for i in -5..5 do
            let x = float i*0.406
            beam b (scan+v x -0.484 -0.33) (scan+v x 0.484 -0.46) 0.155 slate
        for s in sides do
            beam b (scan+v (s*1.44) 0. -0.33) (scan+v 0. 0. -1.51) 0.082 nickel
        b.Box(scan+v 0. 0. -1.47,v 0.33 0.16 0.24,steel)
        IndustryMeshes.globe b (mast 21.23) 0.94 pale
        aerial b (v 1.18 13.95 2.33) 9.02
        aerial b (v -1.06 13.95 2.31) 4.21
        for s in sides do
            b.Box(v (s*4.16) -0.46 -42.22,v 0.46 1.61 0.28,steel)
            // Zweiteilige Bugschulter und Leitmarkierungen zum Waffenstand.
            let flank = v s 0. 0.
            cover b (v (s*10.587) 0. -15.74) (Vec3.up*1.66) (v (s*0.263) 0. 3.16) flank ash signal
            for z in [-31.13;-37.03] do
                let a = bow (s*1.27) z
                stripe b a (a+v (s*2.99) 0. 0.) Vec3.up 0.067 nickel
            let line x z = v (s*x) 4.73 z
            stripe b (line 1.05 -28.48) (line 1.05 -19.94) Vec3.up 0.075 steel
            cover b (line 2.11 -12.06) (v 1.26 0. 0.) (v 0. 0. 1.61) Vec3.up ash signal
            // Optische Zielverfolgung an den äußeren Brückenecken.
            let eye = v (s*4.37) 10.11 1.64
            b.Box(eye,v 0.84 0.58 0.947,gunmetal)
            optic b (eye+face*0.94) face 0.466 ice
            b.Box(v (s*2.8) 14.11 1.85,v 0.72 0.095 0.43,iron)
            for i in -1..1 do
                b.Box(v (s*2.8+float i*0.44) 14.21 1.85,v 0.103 0.08 0.34,nickel)
            manhole b (v (s*3.09) 14.053 4.34) steel signal
            lamps b (v (s*4.204) 8.93 2.01) s 7 0.681 amber
            manhole b (v (s*3.61) 4.74 -27.) slate signal
            // Streifen, Wartungsklappen und Rückstoßdüsen folgen der Bugschräge.
            let cheek z y t = v (s*(8.78+(z+29.)*1.32/9.+t)) y z
            let hatch z0 z1 h offset col =
                panel b (v s 0. -0.147) col
                    [|cheek z0 -h offset;cheek z1 -h offset;cheek z1 h offset;cheek z0 h offset|]
            hatch -28.42 -20.71 1.65 0.115 gunmetal
            hatch -27.91 -21.21 1.31 0.224 slate
            hatch -26.96 -26.07 1.28 0.34 signal
            for z in [-24.45;-22.66] do optic b (cheek z 0. 0.313) (v s 0. -0.147) 0.605 tar
            for z in [-32.21;-31.16;-30.11] do
                let q = v (s*(7.08+(z+38.)*1.7/9.+0.119)) -0.14 z
                b.Box(q,v 0.135 1.39 0.23,gunmetal)
            louvres b (v (s*10.86) 4.941 11.74) 1.79 1.57 6 steel
            for z in [-38.;-35.3;-32.6] do
                let a = bow (s*4.15) z
                stripe b a (a+v (s*1.12) 0. 0.) Vec3.up 0.39 signal
            shell b (s*4.61) slate [|-25.,2.12,4.05,4.91;-22.,3.15,4.05,5.44;-14.,3.15,4.05,5.44;-11.,2.82,4.05,4.82|]
            // Die Außenwangen schützen die Schächte und tragen das zweite Turmpaar.
            shell b (s*10.84) slate [|-15.,1.2,-1.98,2.06;-10.,3.82,-3.28,4.81;-2.,3.82,-3.28,4.81
                                      6.46,3.82,-3.28,4.81;14.,4.17,-3.49,4.81;20.,3.46,-3.,3.81|]
            cells b (v (s*10.81) 4.96 -5.36) 4 signal
            let strip x z = v (s*x) 4.947 z
            stripe b (strip 13.41 -9.49) (strip 13.41 -1.22) Vec3.up 0.104 signal
            for z in [-9.94;-0.77] do
                caution b (strip 10.81 z) 0. 0.54 signal
                for d in sides do
                    b.Box(strip (10.81+d*1.98) z,v 0.184 0.125 0.16,steel)
            louvres b (v (s*6.79) 4.74 -5.47) 0.86 3.48 9 signal
            lamps b (v (s*14.77) 1.5 -8.49) s 12 0.76 amber
            for z in [-6.;1.86;9.73] do
                b.Box(v (s*14.86) -0.566 z,v 0.215 1.26 3.59,gunmetal)
                b.Box(v (s*15.09) -0.566 z,v 0.094 1.085 3.36,slate)
                b.Box(v (s*15.2) -0.566 (z+2.01),v 0.046 1.09 0.34,signal)
            for z in [-12.;-3.;6.;15.] do
                b.Box(v (s*5.4) -4.97 z,v 1.56 0.63 3.48,iron)
                b.Box(v (s*5.4) -5.58 z,v 1.28 0.21 3.24,ash)
            let x = s*11.54
            for y in [-3.89;3.89] do
                shell b x slate [|15.,3.28,y-2.22,y+2.26;18.7,4.67,y-3.61,y+3.61
                                  27.,4.67,y-3.61,y+3.61;33.,4.31,y-3.41,y+3.41;36.,3.51,y-3.23,y+3.23|]
                for z in [20.14;29.62] do
                    b.Loft([|for t in [z;z+0.85] -> rib x t 4.79 (y-3.83) (y+3.83)|],true,true,
                           if z<25. then signal else gunmetal)
                b.Box(v (s*16.27) y 24.36,v 0.16 1.31 2.68,iron)
                for i in -3..3 do b.Box(v (s*16.45) y (24.36+float i*0.68),v 0.13 1.04 0.14,steel)
            louvres b (v x 7.61 24.36) 2.51 2.37 7 steel
            cover b (v x 7.62 28.12) (v 2.64 0. 0.) (v 0. 0. 1.068) Vec3.up slate signal
            for y in [-3.89;3.89] do
                datum b (v (s*16.317) (y+1.07) 27.64) (-face) (-Vec3.up*1.75) flank pale
            louvres b (v (s*3.48) 4.6 21.35) 1.9 3.19 8 signal
        shell b 0. ash [|-35.,1.59,-4.34,-2.;-25.,2.56,-6.29,-3.;10.,2.56,-6.59,-4.;26.,2.1,-4.8,-3.1|]

    // Nach außen geneigte Stabilisatoren mit verstärkter Vorderkante.
    let private vane (b: MeshBuilder) s (x,y,z) height lean length color trim =
        let at u t = v (s*(x+lean*t)) (y+t*height) (z+length*(u+(1.24-0.77*u)*t))
        let band a c paint =
            b.Slab([|at a 0.;at c 0.;at c 1.;at a 1.|],[|0.62;0.62;0.164;0.164|],Vec3.unitX,paint)
        band 0. 0.14 trim
        band 0.14 0.83 color
        band 0.83 1. gunmetal
        for d in sides do
            let pt u t = at u t+v (d*(0.66-0.45*t)) 0. 0.
            stripe b (pt 0.27 0.22) (pt 0.27 0.81) (v d 0. 0.) 0.092 trim
            if height>9. then
                let n = v d 0. 0.
                let field a c lo hi dy mat =
                    let q u t = pt u t+n*dy
                    b.PolygonOutward([|q a lo;q c lo;q c hi;q a hi|],at 0.5 0.5,mat)
                field 0.36 0.748 0.14 0.78 0.014 seam
                field 0.383 0.725 0.158 0.749 0.037 color
                field 0.383 0.725 0.588 0.648 0.056 trim
                field 0.383 0.725 0.527 0.551 0.056 trim
                for u in [0.46;0.55;0.64] do
                    stripe b (pt u 0.204+n*0.058) (pt u 0.374+n*0.058) n 0.115 gunmetal

    // CRV-08. Die schrägen Facetten des Deltas laufen in zwei schmale,
    // nach achtern gepfeilte Spitzen aus. Tief liegende Schienen statt Türmen.
    let private nightstalker (b: MeshBuilder) =
        let basalt = paint 0.158 0.186 0.206
        shell b 0. graphite [|-45.,1.53,-1.23,0.28;-38.,4.11,-2.14,1.66;-26.,6.96,-2.96,2.77
                              -14.,9.1,-3.35,3.8;0.,10.8,-4.52,4.76;13.,12.6,-4.52,4.76
                              25.,11.1,-4.21,4.76;35.,8.21,-3.72,4.03;41.,4.44,-2.9,3.22|]
        // Dunkler optischer Bugstreifen, dahinter der flache Kommandorücken.
        shell b 0. basalt [|-38.,1.82,0.81,1.78;-30.,3.1,1.15,3.06;-21.,3.3,1.42,3.88
                            -10.,3.19,3.12,4.64;-3.,4.1,3.48,5.84;11.,5.92,4.22,7.86
                            23.,5.62,4.04,7.38;35.,2.81,2.98,4.33|]
        let glassAt x z = v x (3.22+(z+30.)*0.16) z
        panel b Vec3.up smoke [|glassAt -1.32 -37.;glassAt 1.32 -37.;glassAt 2.11 -30.;glassAt -2.11 -30.|]
        stripe b (glassAt -1.86 -31.3+v 0. 0.105 0.) (glassAt 1.86 -31.3+v 0. 0.105 0.) Vec3.up 0.076 cyan
        bridge b (v 0. 5.19 2.39) 4.93 6.37 3.37 basalt gunmetal cyan
        shell b 0. graphite [|8.,3.54,5.95,8.29;13.,3.13,5.87,10.;17.,2.91,5.8,10.;21.,1.84,5.7,7.6|]
        louvres b (v 0. 10.105 14.82) 1.43 1.42 6 iron
        aerial b (v -1.04 9.84 16.66) 5.48
        stencil b (v 0. 8.608 3.) 0. 1.19 8 steel
        radiator b 0. 41. 3.17 1.75 cyan
        manhole b (v 0. 4.293 -16.84) graphite steel
        // Vorderes Sensorfeld im flachen Kiel, mit einer Stufe zwischen
        // den abgedeckten Optiken und dem Radarfenster.
        let ridge x z = v x (4.013+(z+21.)*0.76/11.) z
        cover b (ridge 0. -12.33) (v 1.96 0. 0.) (v 0. 0.117 1.7) Vec3.up graphite steel
        let sensor x z = v x (3.191+(z+30.)*0.82/9.) z
        panel b Vec3.up seam [|sensor -2.05 -29.49;sensor 2.05 -29.49;sensor 1.47 -23.86;sensor -1.47 -23.86|]
        for i in 0..5 do
            let z = -28.81+float i*0.771
            let w = 1.73-float i*0.093
            beam b (sensor -w z+v 0. 0.14 0.) (sensor w z+v 0. 0.14 0.) 0.195 basalt
        for x in [-0.69;0.;0.69] do
            let eye = v x -0.41 -44.61
            b.Box(eye,v 0.29 0.214 0.377,iron)
            b.Box(eye+face*0.374,v 0.195 0.106 0.009,if x=0. then smoke else cyan)
        for s in sides do
            // Ein gemeinsamer Spant für Ober- und Unterseite. Die Knicklinie
            // wandert in Richtung Heck von der Wurzel bis zur Außenkante.
            let p x y z = v (s*x) y z
            // Die feine Signaturleiste folgt den drei Winkeln der Bugwange.
            let chine =
                [|p 4.23 -0.36 -38.;p 7.08 -0.36 -26.;p 9.22 -0.36 -14.|]
            for a,c in Array.pairwise chine do
                beam b a c 0.179 seam
                let start = Vec3.lerp a c 0.08
                let stop = Vec3.lerp a c 0.89
                beam b start stop 0.193 gunmetal
            for i in 0..2 do
                let t = 0.24+float i*0.128
                let lightAt k = Vec3.lerp chine.[0] chine.[1] k+p 0.207 0. 0.
                beam b (lightAt t) (lightAt (t+0.091)) 0.088 cyan
            let deckLine x z = p x (4.013+(z+21.)*0.76/11.) z
            for x in [1.71;1.98] do
                stripe b (deckLine x -20.48) (deckLine x -14.41) Vec3.up 0.061 gunmetal
            datum b (deckLine 0.49 -20.34) (-face) (v (s*0.89) 0. 0.) Vec3.up steel
            cover b (p 2.89 8.604 2.84) (v 0.685 0. 0.) (v 0. 0. 1.82) Vec3.up basalt cyan
            let shoulder z x h ridge rise tip edge =
                [|p x h z;p ridge rise z;p tip edge z;p tip -edge z;p ridge -rise z;p x -h z|]
            let wing =
                [|shoulder -26. 4.7 2.24 5.86 1.77 6.98 0.71
                  shoulder -12. 6.07 3.75 8.19 3.03 11.24 1.73
                  shoulder -4. 7.14 4.33 9.17 3.91 14.2 2.15
                  shoulder 8. 7.78 4.63 12.22 3.86 24.5 1.38
                  shoulder 15. 7.98 4.69 17.24 3.44 25.9 1.03
                  shoulder 24. 7.51 4.62 17.81 2.84 21. 1.48
                  shoulder 32. 6.1 3.72 12.87 2.43 14.4 1.29
                  shoulder 37. 5.2 2.94 7.03 1.93 8.56 0.76|]
            b.Loft(wing,true,true,tar)
            for a,c in Array.pairwise wing do
                for j in [0;1;3;4] do
                    let col = if j=0 || j=4 then graphite else basalt
                    if s>0. then cladding b a.[j] a.[j+1] c.[j+1] c.[j] col
                    else cladding b a.[j] c.[j] c.[j+1] a.[j+1] col
                // Lang durchgezogene Falz auf der Knicklinie statt eines
                // auf die Draufsicht projizierten, unterbrochenen Streifens.
                for j in [1;4] do
                    let dy = if j=1 then 0.112 else -0.112
                    beam b (a.[j]+v 0. dy 0.) (c.[j]+v 0. dy 0.) 0.082 gunmetal
            // Versenkte Dreiecksfelder parallel zur Pfeilung. Die drei
            // Eckpunkte liegen immer im selben Dreieck der Tragfläche.
            let arrayPanel (a: Vec3) c d tint =
                let raw = Vec3.normalize (Vec3.cross (c-a) (d-a))
                let n = if raw.Y<0. then -raw else raw
                let pt x y h = a+(c-a)*x+(d-a)*y+n*h
                let patch r h col =
                    b.PolygonOutward([|pt r r h;pt (1.-2.*r) r h;pt r (1.-2.*r) h|],a-n,col)
                patch 0.084 0.138 seam
                patch 0.107 0.157 graphite
                for i in 0..4 do
                    let y = 0.16+float i*0.078
                    stripe b (pt 0.151 y 0.181) (pt (0.826-y) y 0.181) n 0.146 gunmetal
                stripe b (pt 0.151 0.556 0.183) (pt 0.258 0.556 0.183) n 0.086 tint
            arrayPanel wing.[3].[2] wing.[3].[1] wing.[2].[1] cyan
            arrayPanel wing.[4].[2] wing.[4].[1] wing.[3].[1] steel
            arrayPanel wing.[5].[2] wing.[5].[1] wing.[4].[1] cyan
            for i in 0..5 do
                let t = 0.127+float i*0.136
                let line h = p (11.32+2.96*t) h (-12.+8.*t)
                beam b (line -1.26) (line 1.37) 0.246 gunmetal
                beam b (line -0.91+p 0.228 0. 0.) (line 0.77+p 0.228 0. 0.) 0.073 steel
            let inlet t k = p (14.2+10.3*t+0.12) (k*(2.15-0.77*t)) (-4.+12.*t-0.11)
            for i in 0..10 do
                let t = (float i+0.5)/11.
                beam b (inlet (t-0.034) -0.93) (inlet t 0.94) 0.195 gunmetal
            for h in [-0.88;0.84] do beam b (inlet 0. h) (inlet 1. h) 0.19 basalt
            beam b (inlet 0.06 -0.64+p 0.18 0. -0.21) (inlet 0.92 -0.64+p 0.18 0. -0.21) 0.112 cyan
            beam b (p 24.96 0. 9.79) (p 25.86 0. 14.05) 0.138 cyan
            // Aufliegende Sensorfelder und Strahler an der Abrisskante.
            for d in sides do
                let at x z = p x (d*(4.68-0.164*(x-8.)-0.026*(z-15.))) z
                let patch w l dy col =
                    let pts = [|at (14.-w) (18.7-l);at (14.+w) (18.7-l)
                                at (14.+w) (18.7+l);at (14.-w) (18.7+l)|]
                    b.Slab(pts |> Array.map (fun q -> q+v 0. (d*dy) 0.),Array.create 4 0.14,Vec3.up,col)
                patch 2.31 3.14 0.16 gunmetal
                patch 2.03 2.85 0.28 graphite
                for i in 0..5 do
                    let z = 16.74+float i*0.71
                    let raised x = at x z+v 0. (d*0.455) 0.
                    beam b (raised 12.46) (raised 15.54) 0.082 (if i=5 then cyan else iron)
            for i in 0..5 do
                let z = 16.81+float i*1.19
                let x = 25.9-4.9*(z-15.)/9.
                beam b (p x -0.84 z) (p x 0.84 z) 0.176 gunmetal
            vane b s (6.7,4.4,15.7) 10.04 4.19 10.88 graphite gunmetal
            // Triebwerkswurzeln und Abluftschächte neben dem Heckradar.
            let spine z = p 1.42 (7.51-(z-23.)*3.05/12.) z
            cover b (spine 26.16) (v 1.07 0. 0.) (v 0. -0.608 2.39) Vec3.up graphite steel
            shell b (s*7.84) graphite [|23.,3.24,-3.21,3.54;30.,4.22,-4.,4.06;
                                         37.,4.22,-4.,4.06;40.,3.63,-3.48,3.42|]
            louvres b (p 7.84 4.21 33.89) 2.51 2.45 7 cyan
            cover b (p 12.178 0. 33.47) (v 0. 1.42 0.) (v 0. 0. 2.95) (v s 0. 0.) graphite cyan
            for i in 0..4 do
                let z = 26.84+float i*0.57
                let y = 3.54+(z-23.)*0.52/7.+0.119
                beam b (p 7.42 y z) (p 9.97 y z) 0.112 gunmetal
            b.Box(p 5.91 -4.46 8.,v 1.29 0.51 7.68,gunmetal)
            for i in 0..5 do b.Box(p 5.91 -4.99 (2.+float i*2.34),v 1.19 0.14 0.76,graphite)

    let private railgun (b: MeshBuilder) (p: Vec3) =
        let at x y z = p+v x y z
        shell b p.X gunmetal [|p.Z+10.,1.1,p.Y-0.88,p.Y+0.88;p.Z+13.,1.89,p.Y-1.42,p.Y+1.79
                               p.Z+20.,1.89,p.Y-1.42,p.Y+1.79;p.Z+23.,1.06,p.Y-0.84,p.Y+1.16|]
        for d in sides do
            b.Box(at 0. (d*0.421) 5.68,v 0.63 0.218 5.68,steel)
            b.Box(at 0. (d*0.176) 5.68,v 0.58 0.047 5.68,cyan)
            for i in 0..2 do
                let z = 2.21+float i*3.31
                let run y = at 0. (d*y) z
                b.Box(run 0.617,v 0.55 0.118 1.151,gunmetal)
                b.Box(run 0.735,v 0.127 0.025 0.943,seam)
                for edge in sides do
                    b.Box(run 0.748+v (edge*0.363) 0. 0.,v 0.061 0.048 0.882,nickel)
            // Sichtbare Kondensatorbank hinter den beiden Schienen.
            let basePt z = at (d*1.382) 0. z
            tube b (basePt 9.47) (basePt 13.87) 0.392 8 gunmetal
            for i in 0..4 do
                let z = 9.66+float i*0.76
                tube b (basePt z) (basePt (z+0.334)) 0.475 8 steel
                tube b (basePt (z+0.341)) (basePt (z+0.43)) 0.442 8 cyan
            beam b (at (d*0.526) 0. 8.73) (basePt 9.82) 0.216 gunmetal
        for z in [0.46;4.;7.55;10.16] do
            b.Box(at 0. 0. z,v 0.727 0.759 0.29,iron)
            b.Box(at 0. 0.761 z,v 0.51 0.071 0.17,gunmetal)
        for d in sides do
            for i in 0..6 do
                let accent = if i=6 then cyan else steel
                b.Box(at (d*1.996) 0.21 (13.77+float i*0.883),v 0.089 0.65 0.143,accent)
        b.Box(at 0. 0. 0.11,v 0.43 0.11 0.11,cyan)
        louvres b (at 0. 1.918 16.2) 1.15 2.36 7 steel

    // CRV-X1. Zwei freistehende Lanzen umschließen den kürzeren Mittelrumpf.
    // Die goldenen Innenkanten folgen dem gesamten geschwungenen Bug.
    let private phoenix (b: MeshBuilder) =
        shell b 0. bone [|-33.,1.55,-1.09,0.61;-29.,2.66,-1.91,1.92;-18.,4.42,-3.1,3.51
                          -7.,5.41,-3.57,4.18;5.,7.86,-4.1,5.18;15.,10.84,-5.17,5.48
                          27.,11.43,-5.17,5.48;39.,8.72,-4.62,4.76;46.,5.2,-3.51,3.84|]
        let brow x z = v x (3.67+(z+18.)*0.1445) z
        panel b Vec3.up brass [|brow -0.49 -28.;brow 0.49 -28.;brow 2.64 -18.;brow -2.64 -18.|]
        panel b Vec3.up smoke ([|brow -0.42 -26.9;brow 0.42 -26.9;brow 2.24 -18.4;brow -2.24 -18.4|]
                               |> Array.map (fun a -> a+Vec3.up*0.113))
        shell b 0. bone [|-4.,3.33,3.2,4.56;6.,5.09,3.75,7.68;19.,6.42,4.,7.68;31.,4.63,3.39,6.88;40.,2.35,2.9,4.99|]
        shell b 0. indigo [|7.,3.69,6.71,8.18;12.,5.19,6.71,9.86;21.,5.19,6.71,9.86;26.,3.64,6.71,7.82|]
        bridge b (v 0. 9.11 15.92) 6.52 7.41 4.75 bone brass ice
        bridge b (v 0. 13.72 17.73) 3.08 4.29 1.52 bone indigo smoke
        louvres b (v 0. 7.426 24.97) 2.44 2.74 9 brass
        radiator b 0. 46. 3.64 2.41 lilac
        manhole b (v 0. 15.26 16.) bone brass
        // Vergoldetes Flottenzeichen zwischen der Bugkanzel und dem Leitstand.
        let crest x z = v x (4.693+(z+4.)*0.312) z
        let diamond w l dy col =
            let at x z = crest (x*w) (z*l+1.23)+v 0. dy 0.
            b.PolygonOutward([|at 0. -1.;at 1. 0.;at 0. 1.;at -1. 0.|],at 0. 0.-Vec3.up,col)
        diamond 1.64 3.64 0. indigo
        diamond 1.48 3.36 0.019 brass
        diamond 0.97 2.44 0.032 bone
        diamond 0.39 1.69 0.046 smoke
        diamond 0.17 1.28 0.059 ice
        b.Box(v 0. -4.87 15.,v 3.65 0.74 12.91,indigo)
        for s in sides do
            let p x y z = v (s*x) y z
            let prong =
                [|-52.5,5.26,5.79,-1.6,0.23;-46.,6.,9.66,-1.44,0.93;
                   -35.,7.68,13.63,-1.19,1.39;-22.,9.14,15.61,-0.83,1.84;
                   -13.,8.69,15.51,-0.42,2.07;-5.,4.37,14.6,0.,2.39;
                   2.,3.41,14.89,0.,2.67;11.,4.82,20.12,0.,2.77|]
            blade b s bone brass indigo prong
            let ridge (z,x0,x1,y,h) u dy = p (x0+(x1-x0)*u) (y+dy*h) z
            for a,c in Array.pairwise prong do
                let z,_,_,_,_ = a
                if z>= -46. then
                    let line u t col =
                        beam b (ridge a u t) (ridge c u t) 0.122 col
                    line 1.016 0.24 (if z< -35. then lilac else ice)
                    line -0.012 0.12 cyan
                    // Eingefasste Energieleitung. Der Abstand zum Deck bleibt
                    // konstant, auch wo die beiden Buglanzen dünn auslaufen.
                    let trace u t dy = Vec3.lerp (ridge a u 1.) (ridge c u 1.) t+v 0. dy 0.
                    stripe b (trace 0.206 0. 0.115) (trace 0.206 1. 0.115) Vec3.up 0.076 brass
                    stripe b (trace 0.841 0. 0.115) (trace 0.841 1. 0.115) Vec3.up 0.069 indigo
                    if z< -13. then
                        let field lo hi u0 u1 h col =
                            b.PolygonOutward([|trace u0 lo h;trace u1 (lo+0.125) h
                                               trace u1 hi h;trace u0 (hi-0.125) h|],ridge a 0.5 0.,col)
                        field 0.046 0.953 0.586 0.78 0.123 indigo
                        field 0.091 0.906 0.615 0.758 0.143 brass
                        field 0.146 0.864 0.643 0.732 0.167 gunmetal
                        for k in 0..3 do
                            let t = 0.291+float k*0.121
                            stripe b (trace 0.687 t 0.18) (trace 0.687 (t+0.079) 0.18) Vec3.up 0.068 ice
                    if z>= -35. && z< -5. then
                        for d in [0.092;0.145] do
                            stripe b (trace 0.288 d 0.132) (trace 0.483 (d+0.048) 0.132) Vec3.up 0.076 brass
                else
                    panel b Vec3.up indigo
                        ([|ridge a 0. 1.;ridge a 1. 1.;ridge c 1. 1.;ridge c 0. 1.|]
                         |> Array.map (fun pt -> pt+v 0. 0.14 0.))
            // Hochgezogene Flügel mit Schildprojektoren in der Flankenbucht.
            blade b s bone brass indigo
                [|11.,4.82,20.12,0.,2.77;
                   15.,7.84,27.17,0.,2.82;20.,8.73,28.28,0.,2.97;
                   29.,8.8,25.37,0.,2.86;37.,7.23,18.42,0.,2.38;42.,6.06,14.24,0.,1.87|]
            for d in sides do
                let pts = [|p 11.6 (d*2.72) 10.;p 19.94 (d*2.77) 11.;p 27.12 (d*2.82) 15.;p 18.81 (d*2.84) 15.6|]
                b.Slab(pts,Array.create 4 0.277,Vec3.up,brass)
                let edge z x = p x (d*1.69) z
                beam b (edge 15. 27.21) (edge 20. 28.32) 0.17 brass
                beam b (edge 20. 28.32) (edge 29. 25.43) 0.17 brass
            let flank = v s 0. 0.
            let collar = p 22.22 2.997 24.36
            cover b collar (v 2.21 0. 0.) (v (-s*0.78) -0.032 2.64) Vec3.up bone brass
            cover b (p 15.7 5.534 30.15) (v 2.47 0. 0.) (v 0. -0.051 1.36) Vec3.up bone brass
            cover b (p 4.12 13.899 16.56) (v 0.937 0. 0.) (v 0. 0. 2.23) Vec3.up bone indigo
            // Kühlschlitze in den violetten Seitenteilen.
            let channel z = p (28.39-(z-20.)*2.91/9.) 0. z
            for h in [-0.636;0.636] do
                let at z = channel z+v 0. h 0.
                beam b (at 20.55) (at 28.31) 0.124 gunmetal
            for y in [-1.34;1.34] do
                let point z = channel z+v 0. y 0.
                datum b (point 21.76) Vec3.up (point 24.83-point 21.76) flank brass
            beam b (p 27.63 0. 16.8) (p 28.16 0. 19.31) 0.142 lilac
            for i in 0..5 do
                let z = 21.3+float i*1.21
                let x = 28.39-(z-20.)*2.91/9.
                b.Box(p x 0. z,v 0.124 0.235 0.38,if i=3 then indigo else ice)
            shell b (s*15.65) bone [|14.,2.81,-2.75,3.46;19.,5.37,-4.36,5.41;28.,5.6,-5.23,5.41;
                                       37.,5.25,-5.23,5.09;43.,4.67,-4.95,4.92;46.,3.78,-3.77,3.9|]
            for z in [21.;39.8] do
                b.Loft([|for t in [z;z+0.67] -> rib (s*15.65) t 5.58 -5.57 5.58|],true,true,brass)
            vane b s (10.4,4.35,18.76) 13.52 5.48 12.16 bone brass
            vane b s (1.51,14.39,17.4) 6.96 1.71 3.48 pearl brass
            louvres b (p 16.63 5.55 26.1) 2.31 2.66 9 brass
            lamps b (p 21.23 1.74 28.1) s 7 0.61 ice
            manhole b (p 12.57 5.542 24.95) bone brass
            manhole b (p 10.77 0.752 -27.82) bone brass
            louvres b (p 15.57 5.39 34.14) 2.18 1.29 6 brass
            for z in [23.;24.69;26.38;28.07;29.76] do
                let y = 7.79-(z-19.)/15.
                b.Box(p 3.14 y z,v 0.45 0.19 0.54,indigo)
                b.Box(p 3.14 (y+0.2) z,v 0.28 0.056 0.35,brass)
            // Zwei leuchtende Projektorbögen in der Wurzel jeder Lanze.
            for offset in [-1.;1.] do
                let center = p (14.11+offset*0.38) 0. (1.08+offset*1.32)
                let arc radius i =
                    let a = float i*Math.PI/14.
                    center+p (cos a*radius) (sin a*radius) (cos a*1.54)
                for i in -8..7 do
                    beam b (arc 4.18 i) (arc 4.18 (i+1)) 0.374 indigo
                    beam b (arc 4.57 i) (arc 4.57 (i+1)) 0.138 (if offset<0. then ice else lilac)
                    beam b (arc 3.86 i) (arc 3.86 (i+1)) 0.111 brass
                for i in -6..2..6 do
                    let radial = Vec3.normalize (arc 4.18 i-center)
                    let point = arc 4.18 i
                    let a = point+face*0.314
                    beam b (a-radial*0.246) (a+radial*0.246) 0.158 brass
                    b.Box(a+face*0.187,v 0.107 0.107 0.061,if i=0 then ice else nickel)
                for d in sides do
                    let anchor = arc 4.18 (int d*8)
                    let foot = anchor+v (-s*1.38) (-d*1.94) 0.
                    beam b anchor foot 0.421 brass
                    b.Box(foot,v 0.87 0.72 0.78,indigo)
                    b.Box(anchor,v 0.47 0.39 0.45,gunmetal)
                    b.Box(anchor+v 0. 0. -0.472,v 0.23 0.231 0.051,ice)
            for z in [7.;11.;15.;19.;23.] do
                b.Box(p 2.53 -5.62 z,v 0.364 0.136 1.53,brass)
            beam b (p 1.33 4.69 -3.71) (p 2.69 7.89 6.51) 0.181 brass
            beam b (p 1.33 -5.62 3.) (p 1.33 -5.62 26.) 0.157 lilac
            // Farblich abgesetzte Knicklinie entlang der verjüngten Gondel.
            for z in [22.62;24.84;27.06;29.28;31.5;33.72;35.94] do
                let x = 20.57-max 0. (z-28.)*0.038
                let start = p x 3.49 z
                beam b start (start+p -0.856 1.67 0.45) 0.128 indigo
                beam b start (start+p -0.24 0.464 0.125) 0.157 brass

    let private particleGun (b: MeshBuilder) (p: Vec3) =
        let at z = p+v 0. 0. z
        for z0,z1,r,col in [0.,1.62,1.17,gunmetal;1.62,6.94,1.01,indigo;6.94,9.35,1.61,brass;9.35,15.,1.74,iron] do
            tube b (at z0) (at z1) r 12 col
        for z in [0.18;2.;3.68;5.36] do tube b (at z) (at (z+0.36)) 1.26 12 steel
        for d in sides do beam b (at 1.13+v 0. (d*1.16) 0.) (at 7.42+v 0. (d*1.16) 0.) 0.17 lilac
        for i in 0..7 do
            let a = (float i+0.5)*tau/8.
            let axis = v (cos a) (sin a) 0.
            let fin z r = at z+axis*r
            beam b (fin 1.47 1.069) (fin 6.93 1.063) 0.093 nickel
            beam b (fin 0.26 1.21) (fin 1.45 1.21) 0.134 indigo
            beam b (fin 7.13 1.619) (fin 8.19 1.619) 0.151 gunmetal
        louvres b (p+v 0. 2.64 13.42) 1.422 1.733 6 brass
        shell b p.X bone [|p.Z+8.22,2.07,p.Y-1.76,p.Y+1.74;p.Z+11.,2.94,p.Y-2.61,p.Y+2.51
                           p.Z+16.29,2.78,p.Y-2.62,p.Y+2.59;p.Z+20.,2.36,p.Y-1.38,p.Y+1.62|]
        optic b (at -0.02) face 0.84 ice

    let private twins x y z = [|for s in sides -> v (s*x) y z|]
    let private quad x y z r = Array.append (pair x y z r) (pair x -y z r)

    let private study code name role credits length armor armament detail
                      hull color tint jets turrets cannons =
        let mesh () =
            let b = MeshBuilder()
            hull b
            for mount in turrets do turret b color mount
            for gun,position in cannons do gun b position
            for jet in jets do nozzle b tint color jet
            b.Build()
        { Model={ Code=code;Name=name;Role=role;Detail=detail;Mesh=mesh;Jets=jets;Light=tint }
          Credits=credits;LengthMeters=length;Armor=armor;Armament=armament
          Turrets=turrets;FixedGuns=Array.map snd cannons }

    let studies =
        [| study "CRV-01" "Sulaco-Typ" "Leichte Angriffskorvette" 420000 80
               "Militärpanzerung" "3 Türme · Raketen"
               "Die vier Messlanzen ragen über den geteilten Bug hinaus. Zwei seitliche Zwillingstürme flankieren die Raketenbank, der dritte sitzt auf dem erhöhten Achterdeck."
               sulaco alloy (v 1. 0.52 0.17) (quad 5.48 2.74 40. 2.09)
               (Array.append (twins 5.28 2.34 0.) [|v 0. 5.03 15.26|]) [||]
           study "CRV-04" "Watchdog" "Schwere Patrouillen- und Raketenkorvette" 780000 85
               "Verstärkt" "4 Türme · VLS"
               "Die Hochbrücke überblickt vier Zwillingstürme und zwei Bänke mit je acht senkrechten Raketenstartschächten. Vier blaue Antriebe sitzen paarweise in den Heckgondeln."
               watchdog slate frost (quad 11.54 3.89 42.5 2.95)
               (Array.append (twins 4.61 5.53 -18.) (twins 10.84 4.9 6.32)) [||]
           study "CRV-08" "Nightstalker" "Tarn- und Jagdkorvette" 1350000 90
               "Mittel" "2 Railguns · Tarnsystem"
               "Die beiden Railguns liegen parallel zum Kiel. Hinter ihnen laufen die Flanken in flache, gepfeilte Kühlflächen aus. Die Tarnhülle kommt ohne Geschütztürme aus."
               nightstalker graphite ion (pair 7.84 0. 45. 3.21)
               [||] [|for p in twins 9.84 -0.35 -29. -> railgun,p|]
           study "CRV-X1" "Aegis-Phoenix" "Elite-Flottenkorvette · Prototyp" 2200000 105
               "Elite-Schilde" "2 Partikelkanonen"
               "Die goldenen Innenkanten der Buglanzen führen zu den blauvioletten Schildprojektoren. Zwei Partikelkanonen sitzen vor den äußeren Triebwerksgondeln."
               phoenix bone violet (quad 15.65 3.42 52.5 2.69)
               [||] [|for p in twins 22.27 1.01 4. -> particleGun,p|] |]
