namespace SpaceEngine

open System

/// Vier feste Landschaften zwischen den Außenorten von Helios. Die lokale
/// -Z-Achse zeigt jeweils durch den freien Durchflug zum nächsten Fundort.
module OfenTerrain =
    let private part = CivilStations.part
    let private mesh = CivilStations.mesh
    let private block = CivilStations.block
    let sector = 1
    let private v x y z = Vec3(x,y,z)
    let private tau = 2.*Math.PI
    let private site name role position radius (target: OfenSites.Work) parts : CivilStations.Site =
        { Name=name; Role=role; Position=position; Radius=radius
          Rotation=Quat.lookRotation (target.Site.Position-position) Vec3.up
          Parts=parts; Lamps=[||] }
    let world (site: CivilStations.Site) local = site.Position + Quat.rotateVec3 site.Rotation local
    let private local (site: CivilStations.Site) p = Quat.rotateVec3 (Quat.conjugate site.Rotation) (p-site.Position)
    let private roll a = Quat.fromAxisAngle Vec3.unitZ a
    let private frame p q : CivilStations.Frame = {Offset=p; Attitude=q}

    // Dual des Ikosaedernetzes. Jede Krustenplatte hat eine eigene Höhe.
    // Aufgebrochene Kanten teilen die gezackte, weißglühende Sohle mit der
    // Nachbarplatte. Zur Oberfläche hin erstarrt die Schmelze über Rot zu Basalt.
    let private slag seed radius detail = mesh (fun b ->
        let rng = Rng(seed)
        let nodes,faces = ProceduralMeshes.icosphere detail
        let cells = Array.init nodes.Length (fun _ -> ResizeArray<Vec3>())
        let axis = rng.UnitVector()
        let shell (d: Vec3) =
            let lobe = 0.058*sin (5.3*Vec3.dot axis d) + 0.042*sin (7.*d.Y + 3.*d.Z)
            d*(radius*(0.925 + lobe + rng.Range(-0.063,0.043)))
        for k in 0..3..faces.Length-1 do
            let i,j,m = faces.[k],faces.[k+1],faces.[k+2]
            let point = shell (Vec3.normalize (nodes.[i]+nodes.[j]+nodes.[m]+rng.UnitVector()*0.26))
            for n in [i;j;m] do cells.[n].Add point
        let strip (a: Vec3) c d e ca cd =
            b.TriangleColors(a,c,d,ca,ca,cd)
            b.TriangleColors(a,d,e,ca,cd,cd)
        for i in 0..nodes.Length-1 do
            let n = nodes.[i]
            let u = Vec3.normalize (Vec3.cross n (if abs n.Y > 0.9 then Vec3.right else Vec3.up))
            let w = Vec3.cross n u
            let loop = cells.[i].ToArray() |> Array.sortBy (fun p -> atan2 (Vec3.dot p w) (Vec3.dot p u))
            let centre = shell n * rng.Range(1.02,1.14)
            let gap = 0.008 + 0.21 * (rng.NextFloat() ** 2.)
            let height = rng.Range(1.015,1.098)
            let shade = rng.Range(0.044,0.163)
            let cap = MeshColor.rgb shade (shade*0.76) (shade*0.69)
            let rim = MeshColor.rgb (shade*0.54) (shade*0.33) (shade*0.31)
            let cracks = loop |> Array.mapi (fun j p ->
                let q = loop.[(j+1)%loop.Length]
                // Symmetrisch in p und q, damit beide Platten dieselbe Bruchlinie haben.
                let mid = (p+q)*0.5
                let h = sin (mid.X*0.85+mid.Y*3.1)
                [|p;mid*(1.025+h*0.04) + axis*(radius*0.052*h)|]) |> Array.concat
            let ledge = cracks |> Array.map (fun p ->
                let g = gap * rng.Range(0.14,1.55)
                let edge = Vec3.lerp p centre g
                edge, edge*height, Vec3.lerp (edge*height) centre (rng.Range(0.10,0.24)))
            for j in 0..cracks.Length-1 do
                let k = (j+1)%cracks.Length
                let a,c,d = ledge.[j]
                let e,f,g = ledge.[k]
                let heat = 0.5+0.5*sin (0.046*a.Y+0.032*a.X+0.026*a.Z)
                let lava = MeshColor.glow 1. (0.09+heat*0.71) 0.018 1.
                let red = MeshColor.glow (0.44+heat*0.56) (0.016+heat*0.095) 0.004 0.91
                strip cracks.[j] cracks.[k] e a lava red
                strip a e f c red (MeshColor.glow 0.36 0.035 0.01 0.44)
                strip c f g d rim cap
                b.TriangleColors(d,g,centre,cap,rim,cap))

    // Zwei versetzte Ketten anstelle einer geschlossenen Wand.
    let private boulders =
        [| 157., [|v -266. -58. 92.;v 320. 51. -285.|]
           116., [|v 195. -80. 186.;v -166. 135. -370.;v -302. 87. 479.|]
           72., [|v 165. 142. 417.;v 44. -217. -126.;v -211. -63. -590.;v -511. -8. 102.|]
           39., [|v 323. -168. 358.;v -130. -174. 402.;v 31. 191. -231.;v 515. 90. -379.
                  v -208. 172. 204.;v -318. 231. -447.;v 285. -90. -589.|] |]
    let fire =
        let parts = boulders |> Array.mapi (fun i (r,points) ->
            let copies = points |> Array.mapi (fun j offset ->
                frame offset (roll (float j*2.39) * Quat.fromAxisAngle Vec3.up (float j*1.17)))
            part (slag (1475+i*53) r (if i<2 then 1 else 0)) copies [|CivilStations.Ball(Vec3.zero,r*0.94)|])
        site "Feuerbruch" "Die Risse strahlen Hitze ab. Gerade durch die Lücke geht es zum Werksbad."
             (v -290. -160. 2560.) 770. OfenSites.baths parts
    let hotRocks =
        [| for r,points in boulders do
               for p in points do yield world fire p,r |]

    /// Nur die nächsten Schmelzflächen zählen. Keine Addition an Engstellen.
    let radiation p =
        let mutable intensity = 0.
        if Vec3.distanceSq fire.Position p < 940.*940. then
            for centre,r in hotRocks do
                let gap = Vec3.distance p centre - r
                intensity <- max intensity (1. - gap/(100.+r*0.82))
        min 1. intensity

    // Ein schräg aufgebrochener Lavakanal. Eine durchgehende Innenwand
    // verbindet die beiden ungleichen Mündungen, mit Kupferadern im Anschnitt.
    let private walls = 36
    let private angle j = tau * float j / float walls
    let private section a =
        let bore = 161. + 33.*sin (a*3.) + 22.*cos (a*5.) + 26.*sin a
        let width = 187. + 76.*cos (2.*a+0.48) + 51.*sin (a*5.-0.7) + 128.*max 0. (cos (a+0.6))**6.
        let depth = 102. + 38.*sin (3.*a+1.) + 25.*cos (6.*a)
        let z = 45.*sin (2.*a+0.3)
        bore,width,depth,z
    let private archMesh = mesh (fun b ->
        let rng = Rng(78231)
        let basalt = MeshColor.rgb 0.185 0.154 0.147
        let iron = MeshColor.rgb 0.32 0.193 0.131
        let copper = MeshColor.metal 0.82 0.38 0.139
        let band = MeshColor.rgb 0.41 0.275 0.205
        let coal = MeshColor.rgb 0.077 0.07 0.073
        // Umfang des Querschnitts, von der inneren Lippe über den Rücken und zurück.
        let profile =
            [| 0.,0.74,basalt;0.11,1.,iron;0.31,1.08,basalt;0.37,1.04,copper
               0.40,1.05,band;0.46,0.96,coal;0.54,1.02,basalt;0.77,0.95,iron
               0.96,0.56,basalt;1.,0.21,coal;0.98,0.03,iron;1.02,-0.41,basalt
               0.89,-0.82,iron;0.69,-1.,coal;0.57,-1.03,band;0.49,-1.,basalt
               0.29,-1.1,copper;0.26,-1.09,iron;0.11,-0.98,basalt;0.,-0.8,coal
               0.08,-0.64,basalt;0.03,-0.31,iron;0.05,-0.26,copper;0.03,-0.21,coal
               0.,0.13,basalt;0.05,0.36,band;0.05,0.43,coal |]
        let n = walls*3
        let rings = Array.init n (fun i ->
            let a = angle i/3.
            let r,w,h,z = section a
            let rough = rng.Range(-13.,17.)
            let shear = rng.Range(-11.,12.)
            profile |> Array.map (fun (t,k,_) ->
                let d = r+w*t+rough+rng.Range(-4.,4.)
                let off = a + rng.Range(-0.009,0.009)
                v (d*cos off) (d*sin off) (z+h*k+shear+rng.Range(-5.,5.))))
        for i in 0..n-1 do
            let a,c = rings.[i],rings.[(i+1)%n]
            for j in 0..profile.Length-1 do
                let k = (j+1)%profile.Length
                let _,_,paint = profile.[j]
                let tint = rng.Range(0.69,1.19)
                let color = {paint with R=paint.R*tint;G=paint.G*tint;B=paint.B*tint}
                b.Triangle(a.[j],a.[k],c.[j],color)
                b.Triangle(c.[j],a.[k],c.[k],color))
    let arch =
        let segments = Array.init walls (fun j ->
            let a = angle j
            let r,w,h,z = section a
            // Tangentiale Kollisionen halten auch den engen Hals des Bogens frei.
            let mid = r+w*0.49
            let centre = v (mid*cos a) (mid*sin a) z
            CivilStations.OrientedBlock(centre,v (w*0.46) ((r+w)*Math.PI/float walls) (h*0.91),roll a))
        site "Kupferauge" "Ein alter Lavakanal. Durch die kupferne Kehle siehst du die Grubenlampen von Platz 38."
             (v -3100. 550. 180.) 710. OfenSites.memorial [|part archMesh CivilStations.once segments|]

    // Schräg gewachsene Glasnadeln. Helle Bruchkanten, dunkler Fuß und
    // ungleiche Endflächen zeigen von weitem die Richtung der kalten Rinne.
    let private needle seed r length = mesh (fun b ->
        let rng = Rng(seed)
        let face = MeshColor.glow 0.051 0.45 0.49 0.39
        let tip = MeshColor.glow 0.48 0.94 0.91 0.66
        let root = MeshColor.rgb 0.08 0.115 0.15
        let prism (offset: Vec3) tilt radius h =
            let q = roll tilt
            let point x y z = offset + Quat.rotateVec3 q (v x y z)
            let sides = 6
            let ring frac width slant =
                Array.init sides (fun i ->
                    let a = tau*float i/float sides
                    point (radius*width*cos a) (h*(frac+slant*sin a)) (radius*width*sin a))
            let baseRing = ring 0. 0.88 0.
            let foot = ring 0.23 1. 0.048
            let lip = ring 0.85 0.8 0.085
            let top = point (radius*0.45) h (radius*0.13)
            for i in 0..sides-1 do
                let j = (i+1)%sides
                let wall (a: Vec3[]) (c: Vec3[]) dark light =
                    b.TriangleColors(a.[i],c.[i],c.[j],dark,light,light)
                    b.TriangleColors(a.[i],c.[j],a.[j],dark,light,dark)
                let deep = MeshColor.glow 0.026 (rng.Range(0.13,0.31)) 0.31 0.16
                let pale = if i%3=0 then tip else face
                wall baseRing foot root deep
                wall foot lip deep pale
                b.TriangleColors(lip.[i],top,lip.[j],pale,tip,tip)
                b.Triangle(baseRing.[i],baseRing.[j],offset,root)
                if i%2=0 then ProceduralMeshes.beam b foot.[i] lip.[i] (radius*0.016) tip
        prism Vec3.zero 0. r length
        for i in 0..6 do
            let a = float i*2.39
            let x = cos a
            prism (v (x*r*0.75) (-r*0.22) (sin a*r*0.75)) (-0.42*x)
                  (rng.Range(0.27,0.6)*r) (length*rng.Range(0.23,0.66)))
    let reef =
        let blades = [|for i in 0..2 do
                           let h = [|318.;215.;141.|].[i]
                           let r = [|54.;45.;32.|].[i]
                           let copies =
                               [| for j in 0..7 do
                                      let f = float j
                                      let s = if j%2=0 then 1. else -1.
                                      let z = -525. + f*143. + float i*39.
                                      let x = s*(221. + 106.*sin (f*1.83) + float i*66.)
                                      let y = -s*(238. + 73.*cos (f*1.23))
                                      let a = (if s>0. then 0. else Math.PI) - 0.41 + sin (f*3.7+float i)*0.46
                                      yield frame (v x y z) (roll a*Quat.fromAxisAngle Vec3.right (0.32*cos (f+float i))) |]
                           yield part (needle (731+i) r h) copies
                               [|block 0. (h*0.45) 0. (r*0.81) (h*0.45) (r*0.81)
                                 block 0. (h*0.17) 0. (r*1.45) (h*0.21) (r*1.05)|] |]
        site "Glasriff" "Kondensat zwischen den türkisfarbenen Nadeln kühlt den Rumpf. Die Rinne führt zum Pfandlager."
             (v 3990. 950. 50.) 920. OfenSites.store blades
    let scrap =
        site "Walzenfriedhof" "Ein Walzwerk ist auseinandergeflogen. Zwischen den gerissenen Spanten liegt der Kurs zum Schwarzsender."
             (v -2680. 1280. -3290.) 825. OfenSites.radio OfenScrap.parts

    let all = [|fire;arch;reef;scrap|]

    let inChannel p =
        if Vec3.distanceSq p reef.Position > 660.*660. then false
        else
            let d = local reef p
            abs d.Z <= 590. && d.X*d.X + d.Y*d.Y < 146.*146.

    /// Die Ortsmeldung gilt dem Gelände. Der Wärmestreifen zeigt die
    /// tatsächliche lokale Wirkung erst innerhalb des jeweiligen Bereichs.
    let approach p =
        all |> Array.tryFind (fun s -> Vec3.distanceSq p s.Position < s.Radius*s.Radius)
