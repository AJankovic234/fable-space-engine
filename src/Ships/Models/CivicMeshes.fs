namespace SpaceEngine

open System

/// Zivile Raumflotte: Verwaltung, Medizin, Kommunal- und Rettungsdienst.
/// Meter, Bug -Z, oben +Y. Größen und Detailgrad folgen den FTA-Umbauten, der
/// AETHER-Flotte und der zivilen Industrieflotte:
///   Aesculap 218 m (neben Cougar 222 m / über Wolfram 197 m),
///   Orbital-San 192 m (unter Titan-Gas 200 m / Wolfram 197 m),
///   Justitia 138 m (neben Iridium 135 m / unter Luchs 148 m),
///   Arkona 112 m (zwischen Gepard 90 m und Iridium 135 m),
///   Aquapura 96 m (neben Gepard 90 m / über Kraken 84 m),
///   Nothelfer 46 m (wie Rhodium 46 m / Serval 44 m),
///   Ignis-IV 38 m (kompaktes Einsatzschiff neben dem Hafenschlepper),
///   Rescue-3 6 m (zwischen Caracal 5 m / Tantal 4 m und Mantis-IV 7 m).
/// Farben sind bewusst verwittert und gedämpft (Lackkanal <= 0,60, mittlere Helligkeit < 0,32),
/// damit die Schiffe zum abgenutzten Gürtel passen.
[<RequireQualifiedAccess>]
module CivicMeshes =
    let private v x y z = Vec3(x,y,z)
    let private sides = [| -1.0; 1.0 |]
    let private beam = ProceduralMeshes.beam
    let private rib = ProceduralMeshes.hullSection
    let private shell = AetherTrafficMeshes.shell
    let private panel = AetherTrafficMeshes.panel

    // Gedämpfte Werkstoffe & Reederei-/Dienstfarben
    let private steel = MeshColor.rgb 0.105 0.118 0.128
    let private darkSteel = MeshColor.rgb 0.068 0.074 0.082
    let private black = MeshColor.rgb 0.030 0.031 0.035
    let private dull = MeshColor.rgb 0.145 0.142 0.136
    let private bone = MeshColor.rgb 0.300 0.288 0.258
    let private ivory = MeshColor.rgb 0.505 0.490 0.446
    let private whiteBand = MeshColor.rgb 0.567 0.550 0.51
    let private slate = MeshColor.rgb 0.135 0.155 0.175
    let private navy = MeshColor.rgb 0.055 0.128 0.245
    let private navyLight = MeshColor.rgb 0.085 0.180 0.320
    let private medRed = MeshColor.rgb 0.535 0.035 0.027
    let private fireRed = MeshColor.rgb 0.505 0.043 0.028
    let private sarOrange = MeshColor.rgb 0.570 0.153 0.026
    let private ochre = MeshColor.rgb 0.565 0.323 0.043
    let private goldTrim = MeshColor.rgb 0.475 0.350 0.092
    let private olive = MeshColor.rgb 0.148 0.205 0.112
    let private crateBrown = MeshColor.rgb 0.225 0.175 0.110
    let private rust = MeshColor.rgb 0.275 0.095 0.042
    let private teal = MeshColor.rgb 0.060 0.342 0.347
    let private tealDark = MeshColor.rgb 0.055 0.185 0.205
    let private rubble = MeshColor.rgb 0.155 0.140 0.122
    let private rubbleAlt = MeshColor.rgb 0.110 0.100 0.090
    let private rubber = MeshColor.rubber 0.028 0.034 0.040
    let private alloy = MeshColor.metal 0.34 0.36 0.37
    let private solar = MeshColor.metal 0.05 0.095 0.17
    let private glass = MeshColor.glass 0.025 0.072 0.10 0.08
    let private tealGlass = MeshColor.glass 0.038 0.124 0.170 0.13
    let private amber = MeshColor.glow 1.0 0.56 0.14 0.85
    let private warmWin = MeshColor.glow 0.96 0.62 0.24 0.72
    let private coldWin = MeshColor.glow 0.38 0.80 1.0 0.82
    let private beaconRed = MeshColor.glow 1.0 0.12 0.06 0.95
    let private beaconBlue = MeshColor.glow 0.16 0.64 1.0 0.95
    let private ionBlue = MeshColor.glow 0.28 0.80 1.0 1.0
    let private ionAmber = MeshColor.glow 1.0 0.52 0.12 0.95
    let private gunmetal = MeshColor.metal 0.14 0.16 0.19
    let private armor = ProceduralMeshes.armorPanel

    type private Livery = { Deck: MeshColor; Flank: MeshColor; Worn: MeshColor; Band: MeshColor }

    // ---------------------------------------------------------------------------------
    //  Gemeinsamer Baukasten

    let private frameAt (start: Vec3) (finish: Vec3) =
        let d = Vec3.normalize (finish - start)
        let reference = if abs d.Y > 0.9 then Vec3.unitZ else Vec3.up
        let across = Vec3.normalize (Vec3.cross d reference)
        across, Vec3.cross d across

    let private tube (b: MeshBuilder) (start: Vec3) (finish: Vec3) radius segs color =
        let across,up = frameAt start finish
        let section = ProceduralMeshes.ring(segs,0.0,0.0,0.0,radius,radius)
        let at (c: Vec3) = section |> Array.map (fun p -> c + across*p.X + up*p.Y)
        b.Loft([|at start; at finish|],true,true,color)

    let private dome (b: MeshBuilder) (c: Vec3) radius color =
        let rings =
            [| for k in 0..4 do
                   let a = Math.PI * float k / 8.
                   let r = radius * cos a
                   yield ProceduralMeshes.ring(16,c.X,c.Z,c.Y + radius*sin a,r,r)
                         |> Array.map (fun p -> v p.X p.Z p.Y) |]
        b.Loft(rings,false,false,color)
        for i in 0..2..15 do
            for a,d in Array.pairwise rings do beam b a.[i] d.[i] (radius*0.037) gunmetal
        for i in 0..15 do beam b rings.[1].[i] rings.[1].[(i+1)%16] (radius*0.025) alloy

    let private pin (b: MeshBuilder) (p: Vec3) (axis: Vec3) r =
        tube b (p - axis*r) (p + axis*r) (r*0.92) 10 steel
        tube b (p + axis*r) (p + axis*(r*1.28)) (r*0.50) 10 alloy

    let private ram (b: MeshBuilder) (a: Vec3) (c: Vec3) r =
        let seal = Vec3.lerp a c 0.56
        tube b a seal r 8 rubber
        tube b (Vec3.lerp a c 0.52) seal (r*1.12) 8 steel
        tube b seal c (r*0.55) 8 alloy

    let private pipeRun (b: MeshBuilder) (points: Vec3[]) r color =
        for a,c in Array.pairwise points do tube b a c r 8 color
        for p in points do tube b (p - Vec3.unitZ*(r*0.85)) (p + Vec3.unitZ*(r*0.85)) (r*1.4) 8 steel

    let private scars (b: MeshBuilder) (a: Vec3[]) (c: Vec3[]) depth n (worn: MeshColor) =
        let run = c.[0] - a.[0]
        if Vec3.lengthSq run > 1e-4 then
            let normal = Vec3.normalize (v 0. run.Z -run.Y)
            let p t u =
                Vec3.lerp (Vec3.lerp a.[0] a.[1] u) (Vec3.lerp c.[0] c.[1] u) t
                + normal * (depth + 0.025)
            let inside = p 0.5 0.5 - normal
            let paint corners color = b.PolygonOutward(corners,inside,color)
            for i in 0..n-1 do
                let t f = (float i + f) / float n
                let u = 0.14 + float ((i*11 + abs (int a.[0].Z)) % 9) * 0.072
                paint [|p (t 0.06) u; p (t 0.28) (u - 0.016); p (t 0.82) (u + 0.018); p (t 0.08) (u + 0.068)|] worn
                for edge in [0.09; 0.89] do
                    paint [|p (t 0.14) edge; p (t 0.82) edge; p (t 0.82) (edge + 0.022); p (t 0.14) (edge + 0.022)|] darkSteel

    // Die Platten folgen auch an den verjüngten Rumpfpartien exakt dem Spant.
    // Kennbänder laufen um den Kiel. Reparaturbleche bleiben im Farbton des Dienstes.
    let private plated (b: MeshBuilder) (profile: (float*float*float*float)[]) (l: Livery) bands windows =
        let sections = profile |> Array.map (fun (z,w,lo,hi) -> rib 0. z w lo hi)
        shell b sections darkSteel steel darkSteel black
        for i in 1..sections.Length-1 do
            let a,c = sections.[i-1],sections.[i]
            let span = c.[0].Z - a.[0].Z
            let d = min 0.28 (span * 0.032)
            let skin = panel b a c
            let n = 1 + min 5 (int (span / 10.))
            let band = List.contains i bands
            if span > 3. && not band then scars b a c d n l.Worn
            for face in 0..7 do
                let color =
                    if band then l.Band
                    elif face = 4 then slate
                    elif face = 3 || face = 5 then l.Worn
                    elif face = 2 || face = 6 then l.Flank
                    else l.Deck
                for j in 0..n-1 do
                    let lo,hi = (float j + 0.006)/float n, (float j + 0.994)/float n
                    let wear = (i*11 + face*3 + j*5) % 13
                    let f = if band then 1. elif wear = 0 then 0.70 elif wear % 4 = 1 then 0.88 else 1.
                    let paint = MeshColor.rgb (color.R*f) (color.G*f) (color.B*f)
                    skin face lo hi 0.005 0.995 d paint darkSteel
                    if not band && wear % 4 = 0 && span > 4. && face <> 0 then
                        let t u = lo + (hi-lo)*u
                        skin face (t 0.2) (t 0.58) 0.30 0.76 (d*1.25) l.Worn black
                        for q in [0.36;0.48;0.60] do
                            skin face (t 0.25) (t 0.53) q (q+0.055) (d*1.48) darkSteel black
            if windows && span > 8.5 && not band then
                for face in [2;6] do
                    let u = if face = 2 then 0.14 else 0.72
                    let count = min 10 (int (span / 3.5))
                    for j in 0..count-1 do
                        let t g = (float j + g)/float count
                        skin face (t 0.17) (t 0.82) u (u + 0.14) (d*1.62) (if j % 3 = 0 then warmWin else glass) black
        sections

    let private grille (b: MeshBuilder) (p: Vec3) w l count =
        let h = min w l * 0.12
        b.Box(p, v w h l, darkSteel)
        b.Box(p + Vec3.up*h, v (w*0.88) (h*0.3) (l*0.9), black)
        for i in 1..count do
            let z = l * (float i * 1.8 / float (count+1) - 0.9)
            beam b (p+v (-w*0.94) (h*1.5) z) (p+v (w*0.94) (h*1.5) z) (min h (l*0.44/float count)) gunmetal

    // Gerahmte, schräg ansteigende Kanzel mit abgesetzter Dichtung und Seitenfenstern.
    let private canopy (b: MeshBuilder) profile trim =
        let frames =
            profile |> Array.map (fun (z,w,low,high) ->
                [|v -w low z; v (-w*0.70) high z; v (w*0.70) high z; v w low z|])
        let k = (frames.[1].[3].X * 0.048)
        b.Loft(frames,true,true,glass)
        for a,c in Array.pairwise frames do
            for i in 0..3 do beam b a.[i] c.[i] k (if i=0 || i=3 then trim else gunmetal)
            beam b (Vec3.lerp a.[1] a.[2] 0.5) (Vec3.lerp c.[1] c.[2] 0.5) (k*0.72) gunmetal
        for frame in frames do
            for a,c in Array.pairwise frame do beam b a c k trim

    /// Erhabenes Kreuz-Abzeichen (Medizin/Rettung) auf beliebiger Fläche.
    let private crossBadge (b: MeshBuilder) (origin: Vec3) (across: Vec3) (up: Vec3) (normal: Vec3) size arm padColor crossColor =
        let quad x0 x1 y0 y1 lift =
            let p x y = origin + across*(x*size) + up*(y*size) + normal*(lift*size)
            [| p x0 y0; p x1 y0; p x1 y1; p x0 y1 |]
        armor b (quad -1. 1. -1. 1. 0.) normal (size*0.042) padColor darkSteel
        for x0,x1,y0,y1 in [-arm,arm,-0.83,0.83; -0.83,-arm,-arm,arm; arm,0.83,-arm,arm] do
            b.PolygonOutward(quad x0 x1 y0 y1 0.051, origin - normal, crossColor)

    let private aidSign = IndustryMeshes.aidSign

    /// Druckschleuse mit Dichtung, radialen Riegeln und austauschbarem Schott, noch ohne Zeichen.
    let private lock (b: MeshBuilder) (center: Vec3) side radius depth rimPaint facePaint =
        let out = Vec3.unitX * side
        let p d = center + out * (depth*d)
        for a,c,w,paint in [0.,0.43,1.,gunmetal;0.4,0.78,1.04,rimPaint;0.75,0.92,0.98,rubber
                            0.9,1.,0.89,alloy;0.95,1.03,0.80,facePaint] do
            tube b (p a) (p c) (radius*w) 16 paint
        for i in 0..7 do
            let a = float i * Math.PI / 4.
            let radial = v 0. (cos a) (sin a)
            beam b (p 0.59+radial*radius) (p 1.05+radial*(radius*0.88)) (radius*0.076) steel

    let private dockDrum (b: MeshBuilder) (center: Vec3) side radius depth rimPaint facePaint crossColor =
        lock b center side radius depth rimPaint facePaint
        let out = Vec3.unitX * side
        let p d = center + out * (depth*d)
        match crossColor with
        | Some cc -> crossBadge b (p 1.03) Vec3.unitZ Vec3.up out (radius*0.55) 0.32 ivory cc
        | None ->
            tube b (p 1.02) (p 1.06) (radius*0.65) 16 goldTrim
            tube b (p 1.05) (p 1.08) (radius*0.56) 16 navy
            let tip a r = p 1.09 + v 0. (cos a) (sin a) * (r*radius)
            for i in 0..7 do
                let a = float i * Math.PI / 4.
                b.PolygonOutward([|p 1.09; tip (a-0.60) 0.16; tip a (if i%2=0 then 0.5 else 0.32); tip (a+0.60) 0.16|],center,goldTrim)

    let private radiator (b: MeshBuilder) x y z0 z1 height depth count =
        let side = float (sign x)
        b.Box(v x y ((z0+z1)*0.5), v 0.2 (height*0.54) ((z1-z0)*0.5+0.3), darkSteel)
        for i in 0..count-1 do
            let z = z0 + (z1-z0)*float i/float (max 1 (count-1))
            b.Box(v (x + side*depth*0.5) y z, v (depth*0.5) (height*0.5) 0.14, if i % 5 = 2 then rust else dull)

    let private crate (b: MeshBuilder) (p: Vec3) w h l paint =
        b.Box(p, v w h l, paint)
        for i in -3..3 do
            b.Box(p + v (w*float i*0.24) h 0., v (w*0.018) (h*0.066) (l*0.93), steel)
        for s in sides do
            let x = s*(w*1.04)
            b.Box(p + v x (h*0.22) (-l*0.59), v (w*0.015) (h*0.42) (l*0.17), bone)
            for i in 0..3 do
                b.Box(p + v (x*1.02) (h*0.24) (l*(-0.69 + float i*0.06)), v 0.06 (h*0.24) 0.12, black)
        for s in sides do
            for t in sides do
                b.Box(p + v (s*w) (t*h) 0., v (w*0.05) (h*0.08) l, darkSteel)
            for i in -2..2 do
                b.Box(p + v (s*w) 0. (float i*l*0.33), v (w*0.04) h (l*0.04), steel)

    let private chevrons (b: MeshBuilder) (origin: Vec3) (along: Vec3) (up: Vec3) (normal: Vec3) count width height stripeColor =
        let inside = origin - normal
        let at a h lift = origin + along*a + up*h + normal*lift
        let total = float count * width
        b.PolygonOutward([|at 0. 0. 0.03; at total 0. 0.03; at total height 0.03; at 0. height 0.03|], inside, black)
        let lean = min (width*0.42) (height*0.58)
        for i in 0..count-1 do
            let t = float i * width
            if t + width*0.5 + lean <= total then
                b.PolygonOutward([|at t 0. 0.06; at (t+width*0.5) 0. 0.06; at (t+width*0.5+lean) height 0.06; at (t+lean) height 0.06|],
                                 inside, stripeColor)

    let private searchlight (b: MeshBuilder) (p: Vec3) k =
        b.Box(p, v (0.58*k) (0.48*k) (0.55*k), darkSteel)
        b.Box(p - Vec3.unitZ*(0.57*k), v (0.44*k) (0.34*k) (0.06*k), amber)

    let private mast (b: MeshBuilder) (foot: Vec3) height k =
        beam b foot (foot + Vec3.up*height) (0.19*k) steel
        for f in [0.52; 0.78] do
            let y = foot + Vec3.up*(height*f)
            beam b (y - Vec3.unitX*(1.6*k)) (y + Vec3.unitX*(1.6*k)) (0.10*k) steel
        b.Box(foot + Vec3.up*height, v (0.22*k) (0.28*k) (0.22*k), beaconRed)

    let private dish (b: MeshBuilder) x y z r =
        let p dx h dz = v (x+r*dx) (y+r*h) (z+r*dz)
        let ring d w =
            ProceduralMeshes.ring(14,0.,0.,d,w,w)
            |> Array.map (fun q -> p q.X (1.25 + q.Y*0.82 - q.Z*0.57) (q.Y*0.57 + q.Z*0.82))
        let lip,hub = ring -0.32 1., ring 0. 0.22
        beam b (p 0. -0.12 0.) (p 0. 1.25 0.) (0.12*r) steel
        b.Loft([|lip; hub|],false,true,dull)
        let tip = p 0. 1.80 -0.80
        for i in 0..13 do
            let j = (i+1)%14
            b.PolygonOutward([|lip.[i]; lip.[j]; hub.[j]; hub.[i]|], p 0. 0. 2., if i % 3 = 0 then bone else ivory)
            if i % 4 = 0 then beam b lip.[i] tip (r*0.025) steel
        b.Box(tip, v (r*0.08) (r*0.08) (r*0.09), coldWin)

    let private bridge (b: MeshBuilder) x y z k (l: Livery) =
        let p dx h dz = v (x+dx*k) (y+h*k) (z+dz*k)
        let deck h w d =
            [|-0.68,-1.;0.68,-1.;1.,-0.58;1.,0.7;0.7,1.;-0.7,1.;-1.,0.7;-1.,-0.58|]
            |> Array.map (fun (a,c) -> p (a*w) h (c*d))
        let foot,low,high = deck -1. 8.0 7.6, deck 3.6 6.6 6.0, deck 5.9 7.3 6.8
        b.Loft([|foot; low|],true,true,l.Deck)
        b.Loft([|low; high|],false,false,glass)
        b.Loft([|deck 5.9 7.8 7.2; deck 6.6 7.0 6.4|],true,true,l.Flank)
        for i in 0..7 do
            let j = (i+1)%8
            let wall u h = Vec3.lerp (Vec3.lerp foot.[i] foot.[j] u) (Vec3.lerp low.[i] low.[j] u) h
            beam b (wall 0. 0.80) (wall 1. 0.80) (0.11*k) darkSteel
            for u in [0.; 0.5] do
                beam b (Vec3.lerp low.[i] low.[j] u) (Vec3.lerp high.[i] high.[j] u) (0.16*k) darkSteel
        b.Loft([|deck 6.59 6.9 6.3; deck 6.98 6.0 5.6|],false,true,l.Deck)
        b.Box(p 0. 7.2 1.8, v (1.9*k) (0.95*k) (1.9*k), steel)
        for s in sides do
            grille b (p (s*3.7) 7.0 1.6) (1.14*k) (2.54*k) 5
            for i in -2..2 do
                b.Box(p (s*7.58) 1.4 (float i*1.48), v (k*0.16) (k*0.29) (k*0.44), if i = 1 then warmWin else glass)
            beam b (p (s*5.7) 6.6 -2.6) (p (s*5.7) 9. -2.6) (0.08*k) gunmetal
            b.Box(p (s*5.7) 9. -2.6, v (0.12*k) (0.16*k) (0.12*k), coldWin)
        tube b (p 0. 6.81 -3.) (p 0. 7.42 -3.) (1.45*k) 12 darkSteel
        dome b (p 0. 7.42 -3.) (1.24*k) ivory
        mast b (p 0. 7.4 1.8) (7.2*k) k
        for s in sides do
            beam b (p (s*6.2) 1.2 -5.5) (p (s*7.5) 1.2 -2.4) (k*0.26) l.Band

    let private nacelle (b: MeshBuilder) (socket: Vec3) r (paint: MeshColor) (band: MeshColor) (core: MeshColor) =
        let ring d w = ProceduralMeshes.ring(12,socket.X,socket.Y,socket.Z+d*r,w*r,w*r)
        let segment z0 w0 z1 w1 color = b.Loft([|ring z0 w0; ring z1 w1|],false,false,color)
        segment -5.4 0.90 -5.2 1.12 gunmetal
        segment -5.2 1.12 -4.92 1.20 bone
        segment -4.92 1.20 -4.30 1.20 band
        segment -4.30 1.20 -2.20 1.20 darkSteel
        segment -2.20 1.20 -2.06 1.21 band
        segment -2.06 1.21 -1.78 1.09 gunmetal
        segment -1.78 1.09 -1.54 0.85 rubber
        // Vordere Abdeckung, Leitschaufeln und austauschbare Hitzebleche.
        let hub = socket - Vec3.unitZ*(5.4*r)
        b.PolygonOutward(ring -5.4 0.90, socket, black)
        let inner,outer = ring -5.44 0.31,ring -5.41 0.78
        for i in 0..11 do
            let j = (i+1)%12
            b.PolygonOutward([|inner.[i]; outer.[j]; Vec3.lerp outer.[j] outer.[(j+1)%12] 0.54; inner.[j]|],socket,gunmetal)
        for z0,z1 in [-4.29,-3.15;-3.14,-2.21] do
            let a,c = ring z0 1.20,ring z1 1.20
            for i in 0..11 do
                let j = (i+1)%12
                let n = Vec3.normalize (a.[i]+a.[j]-socket*2. - Vec3.unitZ*(2.*z0*r))
                armor b [|a.[i]; a.[j]; c.[j]; c.[i]|] n (r*0.036) (if i%4=3 && z0 > -4. then bone else paint) steel
                if i%3=0 && z0 > -4. then
                    for t in [0.28;0.48;0.68] do
                        let p u = Vec3.lerp (Vec3.lerp a.[i] a.[j] u) (Vec3.lerp c.[i] c.[j] u) t + n*(r*0.04)
                        beam b (p 0.17) (p 0.83) (r*0.043) darkSteel
        tube b hub (hub-Vec3.unitZ*(r*0.12)) (r*0.33) 12 steel
        b.PolygonOutward(ring -5.53 0.21,socket,black)
        AetherTrafficMeshes.driveWith core (if core = ionBlue then teal else rust) b socket r

    let private engines (b: MeshBuilder) (sockets: (Vec3*float)[]) paint band core =
        for socket,r in sockets do nacelle b socket r paint band core

    let private navLights (b: MeshBuilder) (lamps: Vec3[]) size =
        b.Box(lamps.[0], v size size (size*1.45), beaconRed)
        b.Box(lamps.[1], v size size (size*1.45), MeshColor.glow 0.05 0.92 0.34 0.92)

    let private latticeCrane (b: MeshBuilder) (root: Vec3) (tip: Vec3) k color =
        tube b root (root + Vec3.up*(1.5*k)) (1.4*k) 10 steel
        let dir = Vec3.normalize (v (tip.X-root.X) 0. (tip.Z-root.Z))
        let cab = root + Vec3.up*(1.5*k)
        b.Box(cab + v 0. (1.1*k) 0., v (1.25*k) (1.05*k) (1.25*k), color)
        b.Box(cab + v 0. (1.45*k) 0. + dir*(1.2*k), v (0.72*k) (0.42*k) (0.72*k), glass)
        let heel = cab + Vec3.up*(2.3*k)
        let axis = tip - heel
        let across = Vec3.normalize (Vec3.cross axis Vec3.up) * (0.78*k)
        let lift = Vec3.normalize (Vec3.cross across axis) * (1.15*k)
        let at t (o: Vec3) = heel + axis*t + o*(1.0 - 0.58*t)
        for o in [across; -across; lift] do beam b (at 0. o) (at 1. o) (0.19*k) color
        beam b (at 0. Vec3.zero) (at 0. lift) (0.21*k) steel
        beam b (at 1. Vec3.zero) (at 1. lift) (0.17*k) steel
        for i in 0..6 do
            let t0,t1 = float i/7., float (i+1)/7.
            for o in [across; -across] do
                beam b (at t0 o) (at t1 lift) (0.11*k) color
                beam b (at t1 lift) (at t1 o) (0.09*k) darkSteel
        let drop = tip - Vec3.up*(4.8*k)
        beam b tip drop (0.08*k) alloy
        b.Box(drop, v (0.52*k) (0.45*k) (0.52*k), darkSteel)

    let private grappleArm (b: MeshBuilder) side (shoulder: Vec3) (elbow: Vec3) (wrist: Vec3) (tipZ: float) k paint =
        tube b (shoulder - v (side*1.1*k) 0. 0.) shoulder (1.4*k) 10 steel
        pin b shoulder Vec3.up (1.17*k)
        beam b shoulder elbow (0.90*k) darkSteel
        beam b (Vec3.lerp shoulder elbow 0.12) (Vec3.lerp shoulder elbow 0.78) (1.01*k) paint
        beam b elbow wrist (0.65*k) alloy
        beam b (Vec3.lerp elbow wrist 0.12) (Vec3.lerp elbow wrist 0.64) (0.78*k) paint
        pin b elbow Vec3.up (1.12*k)
        let heel = shoulder + v (-side*0.5*k) (1.03*k) 0.
        let rod = Vec3.lerp elbow wrist 0.44 + v 0. (0.84*k) 0.
        ram b heel rod (0.36*k)
        pin b rod Vec3.up (0.37*k)
        pin b wrist Vec3.up (0.81*k)
        for s in sides do
            let knuckle = v (wrist.X+s*1.50*k) wrist.Y (wrist.Z-1.42*k)
            let pad = v (wrist.X+s*1.02*k) wrist.Y (tipZ+0.32*k)
            beam b wrist knuckle (0.40*k) gunmetal
            beam b knuckle pad (0.36*k) alloy
            pin b knuckle Vec3.up (0.49*k)
            b.Box(pad, v (0.39*k) (0.5*k) (0.47*k), rubber)

    // Bewegliche Baugruppen haben ihren Ursprung im Lager. Jede Bauart wird nur
    // einmal hochgeladen, alle Schiffe teilen sich die Instanzen derselben Bauart.
    type Head = Dish = 0 | Roller = 1 | Lamp = 2 | Monitor = 3

    type Mount = { Head: Head; Pivot: Vec3; Size: float }
    let private mount head x y z size = { Head=head; Pivot=v x y z; Size=size }

    let private dishHead () =
        let b = MeshBuilder()
        tube b Vec3.zero (v 0. 0.17 0.) 0.40 12 gunmetal
        dish b 0. 0.14 0. 1.
        b.Build()

    let private roller () =
        let b = MeshBuilder()
        tube b (v -18.5 0. 0.) (v 18.5 0. 0.) 1.8 12 steel
        tube b (v -16.8 0. 0.) (v 16.8 0. 0.) 3.2 12 gunmetal
        for i in -5..5 do
            let x = float i * 2.90
            tube b (v (x-0.8) 0. 0.) (v (x+0.8) 0. 0.) 3.64 12 darkSteel
            for j in 0..5 do
                let a = (float j + float i * 0.25)*Math.PI/3.
                let radial = v 0. (cos a) (sin a)
                beam b (Vec3.unitX*x+radial*3.4) (Vec3.unitX*x+radial*4.25) 0.69 (if i%3=0 then rust else alloy)
        b.Build()

    let private lampHead () =
        let b = MeshBuilder()
        tube b Vec3.zero (v 0. 0.38 0.) 0.93 12 gunmetal
        tube b (v 0. 1.21 0.92) (v 0. 1.21 -0.78) 0.95 12 bone
        tube b (v 0. 1.21 -0.74) (v 0. 1.21 -1.08) 1.04 12 rubber
        tube b (v 0. 1.21 -1.05) (v 0. 1.21 -1.13) 0.80 12 alloy
        tube b (v 0. 1.21 -1.11) (v 0. 1.21 -1.17) 0.63 12 coldWin
        for s in sides do
            beam b (v (s*0.68) 0.2 0.) (v s 1.21 0.) 0.20 sarOrange
            pin b (v s 1.21 0.) (Vec3.unitX*s) 0.36
        b.Build()

    let private fireMonitor () =
        let b = MeshBuilder()
        // Ein einzelnes weites Strahlrohr mit Drehkupplung und Rücklaufbogen.
        tube b Vec3.zero (v 0. 0.33 0.) 1.04 14 gunmetal
        let elbow = v 0. 1.38 0.68
        pipeRun b [|v 0. 0.20 0.;v 0. 0.52 0.68;elbow|] 0.44 fireRed
        for s in sides do
            beam b (v (s*0.65) 0.28 0.) (v (s*0.65) 1.51 0.) 0.21 steel
            pin b (v (s*0.62) 1.51 0.) (Vec3.unitX*s) 0.41
        let p d = elbow + v 0. (d*0.24) -d
        for a,c,r,color in [0.,1.32,0.56,fireRed;1.22,2.52,0.43,alloy;2.49,3.15,0.56,ochre;3.12,3.37,0.58,gunmetal;3.36,3.38,0.42,black] do
            tube b (p a) (p c) r 12 color
        b.Build()

    let heads = [| dishHead; roller; lampHead; fireMonitor |]

    let rotation time (m: Mount) =
        match m.Head with
        | Head.Roller -> Quat.fromAxisAngle Vec3.unitX (-time * 0.92 * float (sign m.Pivot.Y))
        | Head.Dish -> Quat.fromAxisAngle Vec3.up (time * 0.38)
        | Head.Monitor -> Quat.fromAxisAngle Vec3.up (0.50 * sin (time*0.41))
        | _ ->
            let q = Quat.fromAxisAngle Vec3.up (0.80 * sin (time*0.93+m.Pivot.X*0.12))
            if m.Pivot.Y < 0. then q * Quat.fromAxisAngle Vec3.unitZ Math.PI else q

    let private pedestals (b: MeshBuilder) mounts =
        for m in mounts do
            if m.Head <> Head.Roller then
                let up = if m.Pivot.Y < 0. then -Vec3.up else Vec3.up
                let r = m.Size
                let w = if m.Head = Head.Dish then 0.61 else 1.26
                tube b (m.Pivot-up*(0.6*r)) (m.Pivot-up*(0.09*r)) (w*r) 14 steel
                tube b (m.Pivot-up*(0.18*r)) m.Pivot (w*r*0.9) 14 alloy

    let barLens ((p: Vec3),k) side = p+Vec3.unitX*(1.93*k*side)

    let private lightBar (b: MeshBuilder) ((p,k) as bar) =
        b.Box(p-Vec3.up*(k*0.39),v (3.03*k) (0.28*k) (0.52*k),steel)
        b.Box(p,v (0.62*k) (0.28*k) (0.37*k),amber)
        for s in sides do
            b.Box(barLens bar s, v (0.87*k) (0.30*k) (0.39*k),if s<0. then beaconRed else beaconBlue)

    // Gemeinsamer Schubrahmen mit Wartungszugängen am Heck.
    let private driveBlock (b: MeshBuilder) z0 z1 width h color =
        let section z k = rib 0. z (width*k) (-h*k) (h*k)
        b.Loft([|section z0 1.;section (z1-0.14*(z1-z0)) 0.97;section z1 0.79|],true,true,color)
        for s in sides do
            grille b (v (s*width*0.38) (h*0.988) (z0*0.54+z1*0.46)) (width*0.21) ((z1-z0)*0.32) 7
            let p = v (s*width*0.36) 0. z1
            tube b p (p+Vec3.unitZ*(h*0.05)) (h*0.49) 12 darkSteel
            tube b p (p+Vec3.unitZ*(h*0.08)) (h*0.34) 12 steel

    // 1. »Aesculap« · 218 m. Bugtriage, zwei Stationsdecks und isolierte Schleusen.
    let aesculapDrives =
        [| for x in [-23.5;23.5] do for y in [-8.2;8.2] -> v x y 109.,6.4 |]
    let aesculapLights = [| for s in sides -> v (s*34.7) -17.9 -4. |]
    let aesculapGear = [| mount Head.Dish 0. 14.6 -25. 6.5 |]
    let aesculapBar = v 0. 14.3 -40.,2.25

    let aesculap () =
        let b = MeshBuilder()
        let l = { Deck=ivory; Flank=bone; Worn=slate; Band=medRed }
        plated b
            [| -109.,5.2,-3.5,1.5; -98.,12.2,-7.8,6.2; -84.,16.8,-9.6,10.4
               -78.,18.,-10.5,11.8; -71.,19.,-10.9,12.7; -36.,21.,-12.,13.
               32.,21.,-12.,13.; 61.,18.8,-10.6,12.2; 76.,15.,-8.5,10. |] l [3] true |> ignore
        canopy b [|-105.,5.4,1.35,3.8; -98.,10.4,4.,8.4; -91.,11.4,6.2,9.3|] ivory
        crossBadge b (v 0. 12.98 -55.) Vec3.unitX Vec3.unitZ Vec3.up 11.6 0.32 whiteBand medRed
        for s in sides do
            let x = s*21.
            // Laibungen und zwei getrennte Reihen kleiner Kabinenfenster.
            b.Box(v x 0. -14.,v 0.91 6.6 19.8,ivory)
            b.Box(v (s*21.94) -0.5 -14.,v 0.13 0.52 19.7,medRed)
            for y in [-3.6;3.1] do
                b.Box(v (s*21.91) y -14.,v 0.25 1.97 18.7,gunmetal)
                for i in 0..9 do
                    let z = -30.65 + float i*3.7
                    b.Box(v (s*22.16) y z,v 0.14 1.51 1.58,glass)
                    if (i + int y)%3 <> 0 then b.Box(v (s*22.29) (y+0.92) z,v 0.05 0.22 1.23,warmWin)
            dockDrum b (v (s*19.6) 0.4 18.) s 11.1 7.5 ivory ivory (Some medRed)
            // Segmentierte Wärmetauscher an zwei durchgehenden Scharnieren.
            let p u z = v (s*(16.8+u*17.9)) (-9.3-u*8.6) z
            for z in [-22.;-4.;14.] do beam b (p 0. z) (p 1. z) 0.55 alloy
            for i in 0..5 do
                let z = float i*6. - 21.8
                for a,c in [0.09,0.54;0.56,0.99] do
                    let outline = [|p a z;p c z;p c (z+5.6);p a (z+5.6)|]
                    b.Slab(outline,[|0.26;0.26;0.26;0.26|],Vec3.up,solar)
                    beam b (p a z) (p c z) 0.25 gunmetal
            for u in [0.09;0.55;1.] do beam b (p u -22.) (p u 14.) 0.41 steel
            // Rettungskapseln mit Spannbügeln unterhalb der Seitenfenster.
            for z in [-55.;-40.;-25.] do
                let p dz = v (s*17.6) -8.7 (z+dz)
                tube b (p -6.5) (p 6.5) 2.45 10 bone
                for dz in [-4.;4.] do tube b (p (dz-0.7)) (p (dz+0.7)) 2.68 10 sarOrange
            for y in [-8.2;8.2] do
                beam b (v (s*14.) 0. 66.) (v (s*23.5) y 80.) 3.2 gunmetal
            grille b (v (s*11.9) 13.25 -10.) 2.7 8.6 7
        // Flaches Schott am Bug, Glaskuppel mit außenliegenden Bögen.
        b.Box(v 0. -1. -109.,v 3.2 1.89 0.12,steel)
        for x in [-1.4;1.4] do b.Box(v x -1. -109.15,v 1.29 1.65 0.06,bone)
        tube b (v 0. 12.8 4.) (v 0. 14.9 4.) 10.1 16 steel
        tube b (v 0. 14.4 4.) (v 0. 15.4 4.) 9.84 16 ivory
        dome b (v 0. 15.4 4.) 9.24 tealGlass
        lightBar b aesculapBar
        pedestals b aesculapGear
        bridge b 0. 13.4 43. 1.84 l
        driveBlock b 72. 96. 16.8 9.3 steel
        engines b aesculapDrives ivory medRed ionAmber
        navLights b aesculapLights 0.64
        b.Build()

    // »Martha« · 122 m. Kleines Sanitätsschiff aus Silex' Rettung, gleiche Bauart wie die Aesculap.
    // Die große Schleuse an Steuerbord setzt RescueModels an. Kein Teil ragt über X = 18 hinaus.
    let marthaDrives =
        [| for x in [-12.6;12.6] do for y in [-4.7;4.7] -> v x y 61.,3.4 |]
    let marthaLights = [| for s in sides -> v (s*12.4) 0.8 36.5 |]
    let marthaBar = v 0. 10.9 -15.,1.7

    let private marthaName = "MARTHA"
    /// Blockbuchstaben als Striche: von und bis, im Kasten 0,62 × 1.
    let private strokes letter =
        match letter with
        | 'M' -> [0.,0.,0.,1.;0.62,0.,0.62,1.;0.,1.,0.31,0.42;0.31,0.42,0.62,1.]
        | 'A' -> [0.,0.,0.,1.;0.62,0.,0.62,1.;0.,1.,0.62,1.;0.,0.46,0.62,0.46]
        | 'R' -> [0.,0.,0.,1.;0.,1.,0.62,1.;0.62,1.,0.62,0.5;0.,0.5,0.62,0.5;0.24,0.5,0.62,0.]
        | 'T' -> [0.31,0.,0.31,1.;0.,1.,0.62,1.]
        | _ -> [0.,0.,0.,1.;0.62,0.,0.62,1.;0.,0.5,0.62,0.5]

    let internal martha (b: MeshBuilder) =
        let l = { Deck=ivory; Flank=bone; Worn=slate; Band=medRed }
        plated b
            [| -61.,2.8,-2.2,0.9; -55.,7.1,-4.9,3.7; -46.,10.6,-6.9,7.2
               -41.,11.8,-7.7,8.4; -12.,12.9,-8.6,9.3; 14.,12.9,-8.6,9.3
               34.,12.2,-8.,8.8; 45.,9.4,-6.4,7.2 |] l [3;7] true |> ignore
        canopy b [|-59.3,3.1,0.85,2.4; -55.,6.1,2.5,5.2; -50.4,6.9,4.1,6.6|] ivory
        aidSign b (v 0. 9.42 -29.) Vec3.unitX Vec3.unitZ Vec3.up 6.6
        for s in sides do
            // Krankenzimmer zwischen dem roten Band und der Schleuse: glatte Bordwand, zwei Fensterreihen.
            let wall y z lift = v (s*(11.8+(z+41.)*0.0379+0.22+lift)) y z
            let cover = [|wall -5.4 -40.2 0.28;wall -5.4 -8.6 0.28;wall 5.05 -8.6 0.28;wall 5.05 -40.2 0.28|]
            b.PolygonOutward(cover,v 0. 0. -24.,ivory)
            for y in [-5.4;5.05] do beam b (wall y -40.2 0.18) (wall y -8.6 0.18) 0.22 darkSteel
            for z in [-40.2;-8.6] do beam b (wall -5.4 z 0.18) (wall 5.05 z 0.18) 0.22 darkSteel
            for y in [-3.1;0.3] do
                let p z lift dy = wall (y+dy) z lift
                b.PolygonOutward([|p -38. 0.34 -1.35;p -10.5 0.34 -1.35;p -10.5 0.34 1.35;p -38. 0.34 1.35|],v 0. 0. -24.,gunmetal)
                for i in 0..7 do
                    let z = -36.9 + float i*3.42
                    let pane dz dy lift color =
                        b.PolygonOutward([|p (z-dz) lift -dy;p (z+dz) lift -dy;p (z+dz) lift dy;p (z-dz) lift dy|],v 0. 0. -24.,color)
                    pane 1.32 1.04 0.40 (if (i*5+int y)%4 = 1 then glass else warmWin)
                    pane 0.07 1.04 0.44 gunmetal
            let stripe = [|wall -5.2 -38. 0.36;wall -5.2 -10.5 0.36;wall -4.72 -10.5 0.36;wall -4.72 -38. 0.36|]
            b.PolygonOutward(stripe,v 0. 0. -24.,medRed)
            // Name in Leserichtung, an Steuerbord also vom Heck zum Bug.
            let h = 2.15
            let first = if s > 0. then -17.6 else -31.8
            marthaName |> Seq.iteri (fun i letter ->
                let at x y = wall (2.45+y*h) (first-s*(float i*0.98+x)*h*1.12) 0.40
                for x0,y0,x1,y1 in strokes letter do
                    let a,c = Vec3(x0,y0,0.),Vec3(x1,y1,0.)
                    let along = Vec3.normalize (c-a)
                    let side = Vec3(-along.Y,along.X,0.)*0.085
                    let a,c = a-along*0.085,c+along*0.085
                    let corner (q: Vec3) = at q.X q.Y
                    b.PolygonOutward([|corner (a-side);corner (c-side);corner (c+side);corner (a+side)|],v 0. 0. -24.,medRed))
            // Rettungskapseln mit Spannbügeln unter den Krankenzimmern.
            for z in [-35.;-24.;-13.2] do
                let p dz = v (s*10.9) -7.15 (z+dz)
                tube b (p -4.4) (p 4.4) 1.55 10 bone
                for dz in [-2.7;2.7] do tube b (p (dz-0.5)) (p (dz+0.5)) 1.72 10 sarOrange
            aidSign b (v (s*13.32) 0.5 19.) (-Vec3.unitZ*s) Vec3.up (Vec3.unitX*s) 4.3
            for y in [-4.7;4.7] do beam b (v (s*8.2) (y*0.4) 37.) (v (s*12.6) y 47.) 2.1 gunmetal
            grille b (v (s*7.2) 9.72 -2.5) 1.5 5.2 6
        // An Backbord sitzt eine kleine zweite Schleuse, an Steuerbord der Sockel der großen.
        let hatch = v -12.8 0.4 0.
        lock b hatch -1. 5.9 4.3 ivory ivory
        aidSign b (hatch - Vec3.unitX*(4.3*1.03)) Vec3.unitZ Vec3.up -Vec3.unitX (5.9*0.55)
        tube b (v 7.5 0. 0.) (v 12.7 0. 0.) 7.25 20 bone
        tube b (v 0. 9.2 7.) (v 0. 10.6 7.) 6.3 16 steel
        tube b (v 0. 10.3 7.) (v 0. 10.9 7.) 6.1 16 ivory
        dome b (v 0. 10.9 7.) 5.7 tealGlass
        b.Box(v 0. 9.9 -15.,v 2.2 0.55 0.8,steel)
        lightBar b marthaBar
        bridge b 0. 9.7 27.5 0.66 l
        driveBlock b 43. 55. 9.6 5.6 steel
        engines b marthaDrives ivory medRed ionAmber
        navLights b marthaLights 0.42

    // 2. »Orbital-San« · 192 m. Durchgehender Weg von der Schaufel über das
    // gegenläufige Walzenpaar in die Presse und zu den sechs Wechselcontainern.
    let orbitalSanDrives =
        [| for x in [-22.5;22.5] do for y in [-8.2;8.2] -> v x y 96.,6.2 |]
    let orbitalSanLights = [| for s in sides -> v (s*23.42) 5. -88. |]
    let orbitalSanGear = [| for s in sides -> mount Head.Roller 0. (s*4.5) -54. 1. |]

    let orbitalSan () =
        let b = MeshBuilder()
        let l = { Deck=steel; Flank=olive; Worn=rust; Band=ochre }
        plated b [| -52.,17.5,-13.,-7.; 45.,17.5,-13.,-7.; 53.,17.5,-12.5,12.
                    72.,17.5,-11.,12.; 84.,14.,-9.5,10. |] l [] false |> ignore
        b.Slab([|v -20.5 -10. -95.7;v 20.5 -10. -95.7;v 17.5 -12.5 -50.;v -17.5 -12.5 -50.|],
               [|1.1;1.1;1.1;1.1|], Vec3.up, steel)
        for s in sides do
            let wall = [|v (s*20.5) -10. -95.7;v (s*22.5) 8.5 -86.;v (s*19.) 11.5 -50.;v (s*17.5) -12.5 -50.|]
            // Panzerplatten auch auf der Innenseite des Trichters.
            b.Slab(wall,[|0.84;0.84;0.84;0.84|],Vec3.unitX*s,olive)
            beam b wall.[1] wall.[2] 1.15 ochre
            beam b (wall.[0]+Vec3.unitZ*0.68) wall.[1] 0.86 gunmetal
            beam b (wall.[0]+Vec3.unitZ*0.68) wall.[3] 1.20 steel
            for t in [0.16;0.50;0.84] do
                let a = Vec3.lerp wall.[0] wall.[3] t
                let c = Vec3.lerp wall.[1] wall.[2] t
                beam b a c 1.08 steel
                beam b (Vec3.lerp a c 0.14) (Vec3.lerp a c 0.35) 1.16 ochre
            for m in orbitalSanGear do
                let p x = m.Pivot + v (s*x) 0. 0.
                tube b (p 17.) (p 21.6) 3.2 12 gunmetal
                tube b (p 21.) (p 22.) 2.25 12 ochre
            searchlight b (v (s*22.) 5. -88.) 2.2
        beam b (v -20.5 -9.5 -94.6) (v 20.5 -9.5 -94.6) 1.3 darkSteel
        chevrons b (v -18. -10.5 -95.91) Vec3.unitX Vec3.up -Vec3.unitZ 10 3.6 2. ochre
        b.Box(v 0. -0.3 -47., v 17.5 11.9 2.8, darkSteel)
        // Unregelmäßige Bruchstücke liegen vor den Walzen, nicht in deren Umlauf.
        let rng = Rng(712)
        for i in -2..2 do
            for j in 0..3 do
                let x = float i*6.6 + rng.Range(-1.,1.)
                let z = -65. - float j*6.1 + rng.Range(-0.9,0.9)
                let y = -9. - (z+95.)*0.055
                let w = rng.Range(2.6,4.6)
                let h = rng.Range(3.,7.8)
                let ring dy r =
                    [| for k in 0..5 do
                           let a = float k*Math.PI/3. + x
                           let q = r*rng.Range(0.74,1.09)
                           yield v (x+cos a*q) (y+dy+rng.Range(-0.5,0.5)) (z+sin a*q) |]
                b.Loft([|ring -0.8 (w*0.7);ring (h*0.41) w;ring h (w*0.54)|],false,true,
                       if j=2 && i%2=0 then rust elif (i+j)%2=0 then rubble else rubbleAlt)
        for z in [-48.;-16.;16.;48.] do
            b.Box(v 0. 13.5 z,v 18.5 2.4 2.4,ivory)
            for s in sides do
                b.Box(v (s*19.2) -1.2 z,v 2. 12.8 2.4,ivory)
                beam b (v (s*19.2) 10. z) (v (s*15.3) 14. z) 2.35 ivory
                b.Box(v (s*21.15) 2.8 z,v 0.34 6.5 1.37,steel)
                chevrons b (v (s*21.2) -11. (z-2.)) Vec3.unitZ Vec3.up (Vec3.unitX*s) 3 1.32 4. ochre
        let colors = [| olive;crateBrown;dull;crateBrown;olive;olive |]
        for i in 0..2 do
            let z = -32. + float i*32.
            crate b (v 0. -2. z) 14. 4.95 12.4 colors.[i*2]
            crate b (v 0. 6.84 z) 13.4 3.86 11.6 colors.[i*2+1]
        for s in sides do
            for y in [-6.4;3.] do
                b.Box(v (s*15.6) y 0.,v 2.3 0.59 48.,gunmetal)
                b.Box(v (s*17.8) y 0.,v 0.22 0.45 47.,ochre)
            radiator b (s*17.5) 0. 54. 68. 8.5 1.8 7
            for y in [-8.2;8.2] do beam b (v (s*14.) 0. 62.) (v (s*22.5) y 70.) 2.6 darkSteel
        latticeCrane b (v -12. 15.8 -48.) (v -11. 26. -78.) 1.65 ochre
        latticeCrane b (v 12. 15.8 -16.) (v 9. 25. -44.) 1.48 ochre
        bridge b 0. 12.7 63. 1.62 {l with Deck=bone;Flank=ivory}
        driveBlock b 81. 91. 14.4 7.4 steel
        engines b orbitalSanDrives bone ochre ionAmber
        navLights b orbitalSanLights 0.46
        b.Build()

    // 3. »Justitia« · 138 m. Scanbrücke, goldene Registerlinie und versiegelte Schleusen.
    let justitiaDrives =
        [| for x in [-16.;16.] do for y in [-5.2;5.2] -> v x y 69.,4.1 |]
    let justitiaLights = [|for s in sides -> v (s*30.6) -1.4 29.|]
    let justitiaGear = [|mount Head.Dish 0. 9.97 27. 3.65|]

    let justitia () =
        let b = MeshBuilder()
        let l = { Deck=ivory; Flank=whiteBand; Worn=slate; Band=navy }
        let sections =
            plated b [| -69.,2.6,-2.,1.; -50.,10.6,-5.8,3.6; -27.,13.9,-7.,6.
                        -22.,14.2,-7.2,6.2; 26.,14.6,-7.2,6.8; 50.,11.4,-6.,5.8 |] l [1;2] false
        for i in 1..sections.Length-1 do
            let skin = panel b sections.[i-1] sections.[i]
            for f in [2;6] do
                skin f 0. 1. 0.33 0.67 0.33 navyLight steel
                skin f 0. 1. 0.448 0.552 0.39 goldTrim steel
            if i=3 then
                for f in [0;1;2;6;7] do skin f 0.10 0.54 0. 1. 0.44 goldTrim steel
        for s in sides do
            let p x z = v (s*x) -1.52 z
            let wing = [|p 13. 13.8;p 30.5 23.;p 30.5 34.;p 13. 36.|]
            b.Slab(wing,[|1.22;0.64;0.64;1.22|],Vec3.up,ivory)
            let top x z = v (s*x) (-0.25-(x-13.)*0.033) z
            for x0,x1,color in [24.5,25.6,goldTrim;25.6,30.5,navy] do
                let strip x = top x (14.+(x-13.)*0.52),top x (36.-(x-13.)*0.12)
                let a,c = strip x0
                let d,e = strip x1
                armor b [|a;c;e;d|] Vec3.up 0.13 color steel
            beam b (p 15. 16.) (p 30.5 23.2) 0.63 gunmetal
            dockDrum b (v (s*13.8) 0. 7.) s 5.85 3.86 ivory navy None
            for y in [-5.2;5.2] do beam b (v (s*10.5) 0. 42.) (v (s*16.) y 49.) 1.75 darkSteel
            grille b (v (s*6.2) 6.72 32.) 2.4 5.4 7
            searchlight b (v (s*1.25) -0.5 -68.8) 0.68
        // Keilförmiges Steuerhaus geht in die erhöhte Brückengalerie über.
        shell b [|rib 0. -16. 7. 4. 7.;rib 0. -3. 10.4 4. 11.;rib 0. 21. 10.8 4. 10.5
                  rib 0. 32. 7. 4. 8.|] ivory bone ivory steel
        canopy b [|-13.,6.6,6.9,8.5;-7.,8.1,7.9,11.86;-3.,8.,8.8,12.1|] ivory
        bridge b 0. 11.6 8. 1.32 l
        tube b (v 0. 3.1 -39.) (v 0. 5.63 -39.) 4.1 16 gunmetal
        tube b (v 0. 5.62 -39.) (v 0. 6.16 -39.) 3.61 16 goldTrim
        dome b (v 0. 6.14 -39.) 2.9 glass
        pedestals b justitiaGear
        driveBlock b 46. 62. 10.8 5.3 navy
        engines b justitiaDrives navy goldTrim ionAmber
        navLights b justitiaLights 0.48
        b.Build()

    // 4. »Arkona« · 112 m. Freies Bergetor zwischen zwei unabhängig gelagerten Armen.
    let arkonaDrives =
        [| for x in [-15.8;15.8] do for y in [-5.6;5.6] -> v x y 56.,4.4 |]
    let arkonaLights = [|for s in sides -> v (s*20.52) -3.4 -4.|]
    let arkonaGear = [|for s in sides -> mount Head.Lamp (s*7.6) 7.45 -24. 1.71|]
    let arkonaBar = v 0. 8.35 -7.,2.2

    let arkona () =
        let b = MeshBuilder()
        let l = { Deck=sarOrange; Flank=sarOrange; Worn=rust; Band=whiteBand }
        plated b [| -36.,12.5,-6.,4.8; -22.,16.,-7.8,6.8; -15.,16.1,-7.8,6.95
                    -7.,16.2,-7.8,7.2; 8.,16.2,-7.8,7.2; 15.,16.2,-7.8,7.2; 38.,13.4,-6.6,6.4 |] l [3;5] true |> ignore
        let gate z w h = rib 0. z w (-h-0.58) (h-0.58)
        b.Loft([|gate -36. 10.25 5.27;gate -37.4 9.85 5.22;gate -37.45 8.58 4.29;gate -36.1 8.25 4.1|],false,true,gunmetal)
        b.Box(v 0. -0.5 -36.2,v 7.83 3.82 0.13,black)
        for i in -3..3 do b.Box(v 0. (float i-0.5) -36.47,v 7.24 0.40 0.22,slate)
        chevrons b (v -6.9 -5.7 -37.46) Vec3.unitX Vec3.up -Vec3.unitZ 9 1.52 0.81 ochre
        crossBadge b (v 0. 7.13 -15.) Vec3.unitX Vec3.unitZ Vec3.up 5.6 0.31 whiteBand medRed
        for s in sides do
            grappleArm b s (v (s*11.8) -0.5 -35.) (v (s*17.2) -0.5 -42.5) (v (s*13.5) -0.5 -49.3) -55.77 1.5 sarOrange
            dockDrum b (v (s*15.8) 0. -11.) s 4.94 1.63 ivory ivory (Some medRed)
            let p z = v (s*17.8) -3.4 z
            tube b (p -4.8) (p 20.) 3.2 12 ochre
            tube b (p -5.4) (p -4.) 2.65 12 gunmetal
            for z in [-2.;8.;18.] do
                tube b (p (z-0.63)) (p (z+0.63)) 3.55 12 darkSteel
                beam b (v (s*14.) 0. z) (v (s*17.7) -0.44 z) 0.69 steel
            pipeRun b [|p 19.;p 21.6;v (s*14.) -3.4 24.|] 0.79 alloy
            searchlight b (v (s*7.6) 3.77 -37.2) 1.3
            grille b (v (s*6.2) 6.96 27.) 3.4 5.6 7
            for y in [-5.6;5.6] do beam b (v (s*12.) 0. 30.) (v (s*15.8) y 36.) 1.9 darkSteel
        // Versenkbare Bergewinde unter dem Kiel, zwei Fangösen am Rahmen.
        b.Box(v 0. -7.94 -5.,v 6.6 0.62 7.6,gunmetal)
        tube b (v -4.7 -8.67 -5.) (v 4.7 -8.67 -5.) 2.61 12 steel
        for i in -4..4 do
            let x = float i*0.91
            tube b (v (x-0.39) -8.67 -5.) (v (x+0.39) -8.67 -5.) 2.8 12 alloy
        for s in sides do
            b.Box(v (s*5.2) -9.05 -5.,v 1.04 1.84 4.1,sarOrange)
            tube b (v (s*4.12) -8.67 -5.) (v (s*4.67) -8.67 -5.) 3.23 12 ochre
        pedestals b arkonaGear
        lightBar b arkonaBar
        bridge b 0. 8.1 8. 1.37 {l with Deck=ivory;Flank=bone;Band=sarOrange}
        driveBlock b 34. 50. 12. 6.3 steel
        engines b arkonaDrives whiteBand sarOrange ionAmber
        navLights b arkonaLights 0.45
        b.Build()

    // 5. »Aquapura« · 96 m. Getrennte Tanks, Ansaug- und Rücklaufleitung,
    // zentrale Filterbänke und Zugangsklappen an beiden Druckbehältern.
    let aquapuraDrives =
        [| for x in [-12.;12.] do for y in [-4.5;4.5] -> v x y 48.,3.6
           for y in [-5.;5.] -> v 0. y 48.,2.4 |]
    let aquapuraLights = [|for s in sides -> v (s*19.7) -3.1 -29.|]
    let aquapuraFlow = [|for i in 0..4 -> v 0. 9.66 (-14.+float i*7.)|]

    let aquapura () =
        let b = MeshBuilder()
        let l = { Deck=teal;Flank=tealDark;Worn=slate;Band=ivory }
        let ribs =
            plated b [| -48.,4.7,-3.6,2.4; -44.,7.6,-6.8,7.3; -37.,9.2,-8.1,10.4
                        -31.,9.6,-8.1,10.6; -27.,9.6,-8.1,10.5; -19.,7.9,-7.,7. |] l [4] false
        // Frontscheiben liegen auf dem gewölbten Druckkopf.
        for i in [1;2] do
            let skin = panel b ribs.[i-1] ribs.[i]
            for f in [0;1;7] do
                let n = if f=0 then 3 else 1
                for j in 0..n-1 do
                    let u a = (float j+a)/float n
                    skin f 0.01 0.98 (u 0.01) (u 0.99) 0.36 gunmetal black
                    skin f 0.06 0.92 (u 0.06) (u 0.94) 0.45 tealGlass gunmetal
            for f in [2;6] do skin f 0.08 0.90 0.1 0.9 0.38 glass steel
        for x in [-2.9;2.9] do
            b.Box(v x -0.5 -48.02,v 1.24 2.45 0.06,glass)
            searchlight b (v x -2.72 -47.56) 0.93
        grille b (v 0. 10.77 -34.) 3.2 2.4 4
        b.Box(v 0. 0. 4., v 4.6 7. 26., steel)
        for z in [-17.; -4.; 10.; 24.] do b.Box(v 0. 0. z,v 12.2 7.53 1.15,bone)
        for p in aquapuraFlow do
            b.Box(p-v 0. 1.64 0.,v 3.7 1.34 2.92,darkSteel)
            for s in sides do grille b (p+v (s*2.) -0.28 0.) 1.2 2.4 5
            b.Box(p-v 0. 0.16 0.,v 0.42 0.28 1.7,coldWin)
        for s in sides do
            let x = s*11.4
            let ring z r = ProceduralMeshes.ring(16,x,0.,z,r,r)
            b.Loft([|ring -25.3 2.1;ring -24.4 4.78;ring -22. 7.14;ring -19. 8.|],true,false,bone)
            b.Loft([|ring -19. 8.;ring 22. 8.|],false,false,teal)
            b.Loft([|ring 22. 8.;ring 25. 7.14;ring 27.2 4.6;ring 28. 2.1|],false,true,tealDark)
            for z in [-18.;-14.;15.;21.] do
                b.Loft([|ring (z-1.09) 8.;ring (z-0.8) 8.44;ring (z+0.8) 8.44;ring (z+1.09) 8.|],
                       false,false,(if z=15. || z= -14. then ivory else gunmetal))
            // Schottsitz und Überdruckventil.
            let p y = v x y 6.
            tube b (p 7.1) (p 8.7) 3.84 16 gunmetal
            tube b (p 8.6) (p 9.24) 3.37 16 bone
            tube b (p 9.1) (p 9.46) 2.66 16 alloy
            for dz in [-0.85;0.85] do beam b (p 9.5+v -1.6 0. dz) (p 9.5+v 1.6 0. dz) 0.22 steel
            // Helle Längsmarkierung entlang der Außenwand.
            for angle in [-0.09;0.07] do
                let point a z = v (x+s*cos a*8.15) (sin a*8.15) z
                armor b [|point angle -11.;point (angle+0.12) -11.;point (angle+0.12) 11.;point angle 11.|] (Vec3.unitX*s) 0.07 ivory teal
            pipeRun b [|v x 0. -25.;v x 0. -27.;v (s*8.) 0. -29.|] 1.19 alloy
            pipeRun b [|v (s*5.2) 6. -19.;v (s*5.2) 9.38 -15.;v (s*5.2) 9.38 21.;v (s*5.2) 4. 28.|] 1.07 alloy
            for z in [-14.;-4.;6.;16.] do
                beam b (v (s*5.2) 7. z) (v (s*5.2) 9.42 z) 0.79 gunmetal
            pipeRun b [|v (s*14.) -5. -20.;v (s*16.) -7.3 -17.;v (s*16.) -7.3 20.;v (s*12.) -4. 25.|] 1.11 gunmetal
            for z in [-10.;-3.;4.;11.] do
                tube b (v (s*16.) -7.3 z) (v (s*16.) -7.3 (z+1.24)) 1.33 10 bone
            let wing = [|v (s*8.) -3.1 -38.;v (s*19.7) -3.1 -31.;v (s*19.7) -3.1 -27.;v (s*8.) -3.1 -28.|]
            b.Slab(wing,[|0.85;0.36;0.36;0.85|],Vec3.up,ivory)
            beam b wing.[0] wing.[1] 0.42 alloy
            for y in [-4.5;4.5] do beam b (v (s*6.) 0. 26.) (v (s*12.) y 31.) 1.8 darkSteel
        driveBlock b 23. 39. 9.4 6.8 darkSteel
        engines b aquapuraDrives whiteBand teal ionBlue
        navLights b aquapuraLights 0.43
        b.Build()

    // Versorgungsbehälter an zwei Pylonen, mit Druckkappen und Spannbändern.
    let private pod (b: MeshBuilder) x y z length r paint band =
        let ring t w = ProceduralMeshes.ring(12,x,y,z+t*length,w*r,w*r)
        b.Loft([|ring 0. 0.24;ring 0.04 0.72;ring 0.12 1.;ring 0.88 1.;ring 0.97 0.75;ring 1. 0.42|],true,true,paint)
        for t in [0.24;0.76] do
            b.Loft([|ring (t-0.056) 1.;ring (t-0.048) 1.08;ring (t+0.048) 1.08;ring (t+0.056) 1.|],false,false,band)
            let p = v x y (z+t*length)
            beam b p (p+Vec3.up*(r*1.72)) (r*0.36) gunmetal

    // Die Zierleisten folgen dem Dickenverlauf der Flügel. Die Flossen sitzen
    // auf den Motorverkleidungen und lassen die Austritte frei.
    let private wing (b: MeshBuilder) s root tip y front leading trailing back paint =
        let p x z = v (s*x) y z
        let q = [|p root front;p tip leading;p tip trailing;p root back|]
        b.Slab(q,[|0.92;0.30;0.30;0.92|],Vec3.up,paint)
        let at u t =
            Vec3.lerp (Vec3.lerp q.[0] q.[1] u) (Vec3.lerp q.[3] q.[2] u) t + Vec3.up*(0.93-0.62*u)
        for u,w,t,z,c in [0.,1.,0.,0.061,bone;0.78,0.87,0.06,1.,whiteBand;0.14,0.76,0.72,0.98,paint
                          0.885,0.98,0.38,0.96,paint;0.03,0.75,0.94,1.,gunmetal] do
            armor b [|at u t;at w t;at w z;at u z|] Vec3.up 0.084 c darkSteel
        beam b q.[1] q.[2] 0.36 gunmetal
        let n = Vec3.normalize (v (s*0.62) (tip-root) 0.)
        crossBadge b (at 0.57 0.435) (v (s*n.Y) (-abs n.X) 0.) Vec3.unitZ n ((tip-root)*0.167) 0.31 whiteBand medRed

    let private fin (b: MeshBuilder) s x y z k paint =
        let p w h d = v (s*(x+w*k)) (y+h*k) (z+d*k)
        let q = [|p 0. 0. 0.;p 2.4 5.6 4.;p 2.4 5.6 7.4;p 0. 0. 6.9|]
        b.Slab(q,[|0.39;0.20;0.20;0.39|],Vec3.unitX*s,paint)
        for t,dt,color in [0.72,0.12,ivory;0.86,0.14,gunmetal] do
            let point a d = Vec3.lerp (Vec3.lerp q.[0] q.[1] a) (Vec3.lerp q.[3] q.[2] a) d + Vec3.unitX*(s*(0.4-a*0.19))
            let u = t+dt
            armor b [|point t 0.;point t 1.;point u 1.;point u 0.|] (Vec3.unitX*s) 0.055 color steel

    // 6. »Nothelfer« · 46 m. Freie Sicht über die Greifer, Suchoptik am Kinn.
    let nothelferDrives = [|for s in sides -> v (s*5.2) 2.6 23.,2.55|]
    let nothelferLights = [|for s in sides -> v (s*17.) -0.4 9.5|]
    let nothelferGear = [|mount Head.Lamp 0. -2.52 -12.4 0.82|]
    let nothelferBar = v 0. 3.42 2.9,0.9

    let nothelfer () =
        let b = MeshBuilder()
        let l = {Deck=sarOrange;Flank=sarOrange;Worn=rust;Band=whiteBand}
        plated b [| -16.5,2.38,-1.62,0.28; -12.,3.8,-2.36,1.58; -6.,5.,-2.6,2.6
                    -2.5,5.3,-2.6,2.72; 9.,5.6,-2.6,2.8; 18.,3.7,-2.2,2.4 |] l [3] false |> ignore
        canopy b [|-15.2,2.06,0.27,1.24;-11.2,3.18,1.,3.44;-7.4,3.63,1.41,4.78
                   -4.6,3.52,1.85,4.94; -1.6,3.06,2.06,3.58|] bone
        for s in sides do
            grappleArm b s (v (s*3.4) -0.4 -13.1) (v (s*6.66) -0.4 -16.7) (v (s*5.4) -0.4 -20.6) -22.91 0.64 sarOrange
            searchlight b (v (s*1.52) -0.51 -16.36) 0.69
            wing b s 4.5 16.8 -0.4 -4.5 6.5 13. 13.5 sarOrange
            pod b (s*10.2) -1.85 1.8 10.1 1.15 ivory sarOrange
            pod b (s*14.15) -1.57 5.4 7.72 0.83 steel bone
            fin b s 5.2 4.4 10.65 1. sarOrange
            // Seitenschott zur Übergabe der Kapsel.
            dockDrum b (v (s*4.99) 0.38 -5.7) s 1.69 0.58 bone whiteBand (Some medRed)
        pedestals b nothelferGear
        lightBar b nothelferBar
        grille b (v 0. 2.96 7.2) 1.48 2.3 5
        driveBlock b 14. 20. 3.9 2.52 darkSteel
        engines b nothelferDrives bone sarOrange ionAmber
        navLights b nothelferLights 0.32
        b.Build()

    // 7. »Ignis-IV« · 38 m. Löschmitteltanks, Pumpengruppe und schwenkbarer Werfer.
    let ignisDrives = [| for s in sides -> v (s*5.4) 1.2 19.,2.75 |]
    let ignisLights = [|for s in sides -> v (s*15.46) -0.4 8.2|]
    let ignisGear = [|mount Head.Monitor 0. 4.55 -2.26 1.43|]
    let ignisBar = v 0. 4.1 -8.54,1.03

    let ignis () =
        let b = MeshBuilder()
        let l = {Deck=fireRed;Flank=fireRed;Worn=rust;Band=whiteBand}
        plated b [| -19.,2.85,-2.1,0.4; -14.,4.7,-3.18,2.36; -9.,5.5,-3.4,3.35
                    -6.,6.2,-3.4,3.6; 5.,6.4,-3.4,3.8; 15.5,4.5,-2.8,2.7 |] l [3] false |> ignore
        canopy b [|-17.6,2.8,0.42,1.74;-14.,4.36,1.18,3.7;-11.9,4.4,1.86,4.2;-9.7,3.74,2.61,3.99|] fireRed
        chevrons b (v -2.09 -1.87 -19.) Vec3.unitX Vec3.up -Vec3.unitZ 5 0.835 0.76 whiteBand
        lightBar b ignisBar
        pedestals b ignisGear
        for s in sides do
            wing b s 5.3 15.26 -0.4 -3.2 4.5 11.2 12.2 fireRed
            pod b (s*10.25) -1.92 1.96 9.8 1.24 ivory fireRed
            pipeRun b [|v (s*10.25) -1.92 4.;v (s*6.7) -1.92 3.;v (s*5.) -1.35 -2.|] 0.40 gunmetal
            pipeRun b [|v (s*4.2) 2.2 -1.6;v (s*3.66) 3.92 -2.26;v (s*1.48) 3.92 -2.26|] 0.43 alloy
            fin b s 5.34 3.44 7.32 0.72 fireRed
            searchlight b (v (s*1.78) -0.46 -18.76) 0.72
            // Anschlüsse zum Befüllen im Hafen.
            for z in [-3.6;-1.54] do
                let p x = v (s*x) 0. z
                tube b (p 5.9) (p 6.73) 0.83 10 gunmetal
                tube b (p 6.6) (p 6.89) 0.60 10 ochre
                tube b (p 6.8) (p 6.94) 0.41 10 rubber
        grille b (v 0. 3.96 3.15) 1.98 2.54 7
        driveBlock b 12. 17. 4.28 2.88 steel
        engines b ignisDrives fireRed whiteBand ionAmber
        navLights b ignisLights 0.32
        b.Build()

    // 8. »Rescue-3« · 6 m. Stereokameras hinter dem Stoßrahmen und Scheinwerfer
    // unter dem Bug. Die Greifzangen lassen den Sichtkegel in der Mitte frei.
    let rescue3Drives =
        [| for x in [-0.95;0.95] do for y in [-0.45;0.45] -> v x y 3.,0.36 |]
    let rescue3Lights = [|for s in sides -> v (s*2.15) 0.42 -1.08|]
    let rescue3Gear = [|mount Head.Lamp 0. -1.08 -1.65 0.44|]
    let rescue3Bar = v 0. 1.29 -0.63,0.167

    let rescue3 () =
        let b = MeshBuilder()
        let l = {Deck=ochre;Flank=ochre;Worn=dull;Band=whiteBand}
        plated b [| -2.08,1.14,-0.8,0.76; -1.4,1.46,-1.,1.16; 0.47,1.54,-1.09,1.18
                    0.91,1.54,-1.09,1.18; 2.2,1.25,-0.95,0.95 |] l [3] false |> ignore
        let visor z w h = rib 0. z w (0.03-h) (0.03+h)
        b.Loft([|visor -2.04 1.11 0.68;visor -2.21 1.03 0.62;visor -2.22 0.95 0.52|],false,true,gunmetal)
        b.PolygonOutward(visor -2.23 0.95 0.52,Vec3.zero,black)
        for s in sides do
            let eye z = v (s*0.49) 0.09 z
            let r = if s < 0. then 0.33 else 0.234
            tube b (eye -2.22) (eye -2.32) r 14 steel
            tube b (eye -2.30) (eye -2.36) (r*0.80) 14 tealGlass
            tube b (eye -2.35) (eye -2.37) (r*0.40) 12 coldWin
            b.Box(v (s*0.54) -0.32 -2.24,v 0.19 0.044 0.035,amber)
            let x = s*1.96
            b.Loft([|rib x -1.13 0.32 -0.39 0.65;rib x -0.84 0.46 -0.59 0.82
                     rib x 1.21 0.46 -0.59 0.82;rib x 1.57 0.36 -0.44 0.69|],true,true,ivory)
            b.Box(v (s*2.41) 0.11 0.29,v 0.045 0.38 0.83,black)
            for i in -3..3 do
                b.Box(v (s*2.46) 0.11 (0.29+float i*0.218),v 0.05 0.325 0.048,gunmetal)
            grille b (v x 0.84 0.43) 0.24 0.63 6
            crossBadge b (v x -0.04 -1.14) Vec3.unitX Vec3.up -Vec3.unitZ 0.285 0.32 whiteBand medRed
            let shoulder = v (s*1.38) -0.45 -1.25
            let elbow = v (s*2.17) -1.06 -1.75
            let wrist = v (s*1.74) -1.32 -2.53
            grappleArm b s shoulder elbow wrist -2.979 0.135 ochre
            tube b (v (s*1.09) -0.45 -1.25) (v (s*1.62) -0.45 -1.25) 0.34 12 gunmetal
            beam b (v (s*0.66) 1.14 0.38) (v (s*0.66) 1.55 0.38) 0.069 steel
            b.Box(v (s*1.31) -0.81 1.61,v 0.18 0.18 0.28,rubber)
        beam b (v -0.7 1.55 0.38) (v 0.7 1.55 0.38) 0.075 gunmetal
        grille b (v 0. 1.2 1.03) 0.53 0.46 5
        lightBar b rescue3Bar
        pedestals b rescue3Gear
        beam b (v 0.87 1.08 0.9) (v 0.87 2.11 1.15) 0.03 steel
        b.Box(v 0.87 2.11 1.15,v 0.05 0.05 0.05,amber)
        engines b rescue3Drives darkSteel ochre ionAmber
        navLights b rescue3Lights 0.082
        b.Build()
