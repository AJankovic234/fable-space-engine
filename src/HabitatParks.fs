namespace SpaceEngine

open System

/// Freiflächen innerhalb der Druckkuppeln. Die Wege und Ufer folgen dem Radius,
/// Sitzhöhe, Laternen, Geländer und die Breite der Stege bleiben in Metern.
[<RequireQualifiedAccess>]
module HabitatParks =
    let private v x y z = Vec3(x,y,z)
    let private tau = Math.PI*2.
    let private up = Vec3.up
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private cylinder = CivilStations.cylinder
    let private steel = MeshColor.metal 0.23 0.268 0.27
    let private stone = MeshColor.rgb 0.64 0.568 0.407
    let private sand = MeshColor.rgb 0.39 0.279 0.157
    let private bark = MeshColor.rgb 0.153 0.064 0.026
    let private wood = MeshColor.rgb 0.51 0.226 0.084
    let private lamp = MeshColor.glow 1. 0.715 0.295 0.89
    let private water = MeshColor.glow 0.015 0.257 0.409 0.39
    let private shallows = MeshColor.glow 0.04 0.525 0.459 0.36
    let private foliage =
        [| MeshColor.glow 0.026 0.23 0.082 0.2; MeshColor.glow 0.11 0.395 0.049 0.17
           MeshColor.glow 0.36 0.566 0.069 0.17; MeshColor.glow 0.036 0.315 0.114 0.21 |]
    let private flowers =
        [| MeshColor.glow 0.92 0.11 0.207 0.33; MeshColor.glow 0.98 0.575 0.033 0.24
           MeshColor.glow 0.545 0.18 0.663 0.39; MeshColor.glow 1. 0.661 0.628 0.24 |]

    let private polar a d = v (d*cos a) 0. (d*sin a)
    let private flat (b: MeshBuilder) a c d color =
        b.TriangleOutward(a,c,d,a-up,color)

    /// Geschlossener Fleck mit frei geformtem Rand, etwa Insel, Teich oder Rasen.
    let private patch b count center edge paint =
        for i in 0..count-1 do
            let a = tau*float i/float count
            let c = tau*float (i+1)/float count
            flat b center (center+edge a) (center+edge c) paint

    let private strip b count path width y color =
        let section t =
            let center = path t + up*y
            let tangent = path (t+0.001) - path (t-0.001)
            let side = Vec3.normalize (Vec3.cross up tangent) * (width*0.5)
            center-side,center+side
        let mutable a,c = section 0.
        for i in 1..count do
            let p,q = section (float i/float count)
            flat b a c q color
            flat b a q p color
            a <- p
            c <- q

    let private trail b n path width =
        strip b n path (width+0.32) 0.322 sand
        strip b n path width 0.347 stone

    // Mehrere versetzte Kronen je Stamm. Die untere Hälfte liegt im Schatten.
    let private crown (b: MeshBuilder) (p: Vec3) r h seed paint =
        let ring i =
            let a = float seed + tau*float i/6.
            p + polar a (r*(0.93+0.11*sin (a*3.))) + up*(0.09*h*sin (a*2.))
        let top = p + v (0.17*r) (0.74*h) (-0.11*r)
        for i in 0..5 do
            let a,c = ring i,ring (i+1)
            b.TriangleOutward(a,c,top,p,paint)
            b.TriangleOutward(c,a,p-up*(0.62*h),p,foliage.[seed%4])

    let internal tree b basePos size seed =
        let top = basePos+up*(size*0.67)
        tube b basePos top (size*0.045) 6 bark
        if seed%5=0 then
            for i in 0..2 do
                let t = float i*0.14
                crown b (top+up*(size*(t-0.19))) (size*(0.266-t*0.42)) (size*0.42) i foliage.[i]
        else
            let color i =
                if seed%4=1 then flowers.[if i%3=0 then 0 else 3] else foliage.[(seed+i)%4]
            for i in 0..2 do
                let p = top+polar (float seed+tau*float i/3.) (size*0.172) - up*(size*0.082)
                beam b (basePos+up*(size*0.24)) p (size*0.032) bark
                crown b p (size*0.237) (size*0.246) (seed+i) (color i)
            crown b (top+up*(size*0.116)) (size*0.287) (size*0.325) seed (color 1)

    /// Pflanzrinnen als geschwungene Inseln mit dunklem Rand und hellem Wasserzulauf.
    let private bed b path length width seed =
        let n = max 5 (int (length/0.6))
        strip b n path (width+0.32) 0.39 steel
        strip b n path (width+0.16) 0.423 shallows
        strip b n path width 0.451 foliage.[0]
        for j in 0..n-1 do
            let t = (float j+0.5)/float n
            let center = path t
            let cross = Vec3.normalize (Vec3.cross up (path (t+0.01)-path (t-0.01)))
            for side in [-1.;1.] do
                let p = center + cross*(side*width*0.235) + up*(0.61+0.1*sin (27.*t))
                let radius = min 0.51 (width*0.32)
                crown b p radius 0.46 (seed+j) foliage.[(seed+j)%4]
                if (seed+j)%5<>0 then
                    crown b (p+up*0.281) (radius*0.67) 0.244 j flowers.[(seed+int (t*2.))%4]

    let private seat (b: MeshBuilder) point direction =
        let side = Vec3.cross up direction
        for sign in [-1.;1.] do
            let leg = point+side*(sign*0.77)
            beam b leg (leg+up*0.52) 0.077 steel
            beam b (leg-direction*0.22+up*0.45) (leg-direction*0.29+up*1.03) 0.062 steel
        for d,h in [0.14,0.49;-0.11,0.49;-0.24,0.87] do
            let p = point+up*h+direction*d
            beam b (p-side) (p+side) 0.115 wood

    let private light (b: MeshBuilder) point =
        let p = point+up*1.87
        beam b point p 0.051 steel
        b.Box(p,v 0.112 0.23 0.112,lamp)
        b.Box(p+up*0.25,v 0.16 0.046 0.16,steel)

    /// Über dem Westufer steht ein offener Pavillon. Der Steg schließt am inneren Weg an.
    let private pavilion (b: MeshBuilder) r =
        let x,z = -r*0.266,-r*0.026
        let p a d h = v x h z + polar a d
        let verdigris = MeshColor.metal 0.089 0.383 0.327
        let roof = MeshColor.metal 0.566 0.217 0.072
        tube b (v x 0.31 z) (v x 0.68 z) 2.46 8 bark
        tube b (v x 0.66 z) (v x 0.78 z) 2.53 8 wood
        let start = -r*0.491
        for i in 0..11 do
            let t = (float i+0.5)/12.
            b.Box(v (start+(x-start)*t) (0.32+0.38*t) z,v ((x-start)/24.) 0.063 0.816,if i%3=0 then sand else wood)
        for i in 0..7 do
            let a = tau*(float i+0.5)/8.
            let next = a+tau/8.
            beam b (p a 2.11 0.76) (p a 2.11 3.32) 0.116 stone
            beam b (p a 2.86 3.34) (p next 2.86 3.34) 0.106 roof
            b.TriangleOutward(p a 2.91 3.37,p next 2.91 3.37,v x 4.93 z,v x 3. z,verdigris)
            beam b (p a 2.91 3.38) (v x 4.94 z) 0.07 roof
        tube b (v x 4.72 z) (v x 5.24 z) 0.235 8 lamp

    let private lake b r =
        let center = v (-0.048*r) 0.278 (0.025*r)
        let shore a =
            let d = r*(1.+0.102*sin (3.*a+0.5)+0.085*cos (5.*a))
            v (0.379*d*cos a) 0. (0.265*d*sin a)
        for size,y,paint in [1.11,0.,sand;1.047,0.012,shallows;0.94,0.023,water] do
            patch b 44 (center+up*y) (fun a -> shore a*size) paint
        for i in 0..15 do
            let a = 0.36+float i*2.39
            let p = center+shore a*(0.74+0.106*sin (a*3.))
            if abs p.X>2. && (r<25. || p.X>0. || abs p.Z>3.1) then
                patch b 7 (p+up*0.044) (fun t -> polar t 0.38) foliage.[2]
                if i%2=0 then crown b (p+up*0.166) 0.18 0.22 i flowers.[3]
        // Kurze Gruppen aus Schilf und Ufersteinen lassen zwischen sich Zugänge frei.
        for a in [-2.49;-1.06;-0.4;0.14;1.16;2.26] do
            for j in 0..4 do
                let t = a+float j*0.057
                let p = center+shore t*(1.+0.056*cos (7.*t))
                if abs p.X>1.8 then
                    if j%2=0 then
                        let h = 0.23+0.08*float j
                        tube b p (p+h*up) (h*1.1) 6 sand
                    else
                        for k in -2..2 do
                            let foot = p+polar (float k) 0.219
                            let tip = foot+polar (float k) 0.228+up*(0.95+0.28*cos (float k))
                            beam b foot tip 0.069 foliage.[2]
        if r>25. then pavilion b r
        // Holzsteg mit flach gewölbtem Deck und zwei durchgehenden Handläufen.
        let plankCount = int (r*1.16)
        let at i x h =
            let u = 2.*float i/float plankCount-1.
            v x (0.385+h+(1.-u*u)*0.94) (u*r*0.41)
        for i in 0..plankCount-1 do
            let slab = [|at i -1. 0.;at i 1. 0.;at (i+1) 1. 0.;at (i+1) -1. 0.|]
            b.Slab(slab,[|0.08;0.08;0.08;0.08|],up,if i%3=0 then sand else wood)
            for s in [-1.;1.] do
                beam b (at i s 1.) (at (i+1) s 1.) 0.061 stone
                if i%3=0 then beam b (at i s -0.07) (at i s 1.) 0.076 bark
        for s in [-1.;1.] do
            beam b (at plankCount s -0.07) (at plankCount s 1.) 0.076 bark
            for i in [0;plankCount] do b.Box(at i s 1.14,v 0.118 0.14 0.118,lamp)

    /// Große Promenade am Wasser, in den kleinen Kuppeln Obsthaine mit Kräuterspiralen.
    let build r = CivilStations.mesh (fun b ->
        let large = r>15.
        let city = r>25.
        let width = min 1.72 (r*0.102)
        cylinder b 0. 0. -1.6 0. r steel
        cylinder b 0. 0. -0.67 0.12 (r+0.22) stone
        cylinder b 0. 0. 0.1 0.25 (r-0.42) (MeshColor.glow 0.123 0.318 0.054 0.15)
        IndustryMeshes.collar b (v 0. 0.23 0.) up r 0.68 0.44 steel
        let outer a = polar a (r*(0.695+0.041*cos (3.*a+1.6)))
        let inner a = v (r*0.493*cos a) 0. (r*0.394*sin a)
        let count = if city then 23 elif large then 14 else 9
        for i in 0..count-1 do
            let a = (float i+0.3)*tau/float count
            let p = polar a (r*0.824)
            if abs p.X>width*1.25 then
                let h = min (r*0.327) (5.62+1.26*sin (a*8.))
                patch b 10 (p+up*0.269) (fun t -> polar t (h*(0.395+0.041*sin (t*3.)))) foliage.[1]
                tree b (p+up*0.27) h (i+1)
        trail b 64 (fun t -> outer (t*tau)) width
        for s in [-1.;1.] do
            let entry t =
                let z = if large then 0.381+0.57*t else 0.95*t
                v (s*r*0.079*sin (tau*t)) 0. (s*r*z)
            trail b 22 entry width
        if large then
            lake b r
            trail b 56 (fun t -> inner (t*tau)) (width*0.84)
        else
            patch b 18 (up*0.375) (fun a -> polar a 1.26) stone
            tube b (up*0.38) (up*0.64) 0.81 16 steel
            tube b (up*0.63) (up*0.72) 0.736 16 shallows
        // Unterbrechungen in den Beeten verbinden die beiden Rundwege.
        for half in 0..1 do
            let offset = Math.PI*float half
            let bend = offset+0.24
            if large then
                let path t = Vec3.lerp (inner bend) (outer (bend+0.25)) t
                trail b 8 path (width*0.8)
            for j in 0..1 do
                let start,finish = if j=0 then -1.24,0.09 else 0.66,1.3
                let path t =
                    let a = offset+start+(finish-start)*t
                    let d = if large then 0.55 else 0.366
                    let p = Vec3.lerp (inner a) (outer a) 0.46
                    p*(d/0.55 + 0.037*sin (tau*t))
                bed b path (r*0.54*(finish-start)) (min 1.67 (r*0.08)) (1+j+2*half)
            if large then
                for a in [offset-0.46;offset+0.91] do
                    let point = inner a
                    let facing = Vec3.normalize -point
                    seat b (point+facing*(width*0.54)+up*0.26) facing
                    light b (point+facing*(width*0.54)+Vec3.cross up facing*1.41+up*0.26)
            if city then
                // Inseln zwischen Rundweg und Ufer.
                for j in 0..2 do
                    let a = offset - 0.97 + float j*0.46
                    let p = inner a * 0.821
                    if half=0 || j<>2 then tree b (p+up*0.27) (3.4+float j*0.6) (half*5+j+1))
