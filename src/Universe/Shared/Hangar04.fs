namespace SpaceEngine

open System

/// Der erste Seitenarm in der Felsbucht. Lokale Maße in Metern, Einflug von +Z.
/// Alle Baugruppen ergeben zusammen ein statisches Mesh.
module Hangar04 =
    let private v x y z = Vec3(x,y,z)
    let private paint = MeshColor.rgb
    let private iron = paint 0.105 0.135 0.155
    let private ash = paint 0.22 0.235 0.24
    let private dark = paint 0.038 0.05 0.062
    let private seam = MeshColor.rubber 0.015 0.022 0.028
    let private zinc = MeshColor.metal 0.54 0.57 0.61
    let private cream = paint 0.73 0.69 0.58
    let private bone = paint 0.52 0.48 0.405
    let private yellow = paint 0.95 0.405 0.025
    let private orange = paint 0.65 0.19 0.023
    let private red = paint 0.57 0.073 0.035
    let private brass = MeshColor.metal 0.59 0.31 0.14
    let private lamp = MeshColor.glow 0.65 0.92 1.0 1.0
    let private ice = MeshColor.glow 0.04 0.81 1.0 1.0
    let private amber = MeshColor.glow 1.0 0.51 0.085 0.98
    let private signal = MeshColor.glow 1.0 0.027 0.01 1.0
    let private box (b: MeshBuilder) x y z w h d c =
        b.Box(v x y z, v (w*0.5) (h*0.5) (d*0.5), c)
    let private bar = ProceduralMeshes.beam

    // Lackierung und Einbauten hinter Glas brauchen nur die sichtbare Seite.
    let private quad (b: MeshBuilder) p q r s lower upper =
        b.TriangleColors(p,q,r,lower,lower,upper)
        b.TriangleColors(p,r,s,lower,upper,upper)

    let private stripe b x y z w h slant c =
        let u,t = w*0.5,h*0.5
        quad b (v (x-u) (y-t) z) (v (x+u) (y-t) z)
            (v (x+u+slant) (y+t) z) (v (x-u+slant) (y+t) z) c c

    let private warning b x y z count scale =
        stripe b x y z (float count*scale) (0.82*scale) 0. yellow
        for i in 0..count-1 do
            let dx = float i - 0.5*float count + 0.32
            stripe b (x+dx*scale) y (z+0.028) (0.48*scale) (0.82*scale) (0.38*scale) seam

    // Die Scheiben liegen hinter den Rahmen. Innen sieht man die Lichtleiste,
    // schräg stehende Monitore und die Rückenlehnen am Fenster.
    let private windowBay b x y z width height index =
        let w,h = width*0.5,height*0.5
        let pane dx dy depth = v (x+dx*w) (y+dy*h) (z+depth)
        let lower, upper =
            match index%5 with
            | 1 -> MeshColor.glass 0.09 0.16 0.18 0.31, MeshColor.glass 0.44 0.72 0.81 0.71
            | 3 -> MeshColor.glass 0.2 0.063 0.018 0.56, MeshColor.glass 1. 0.39 0.07 0.95
            | _ -> MeshColor.glass 0.4 0.13 0.03 0.58, MeshColor.glass 1. 0.65 0.24 0.94
        quad b (pane -1. -1. 0.) (pane 1. -1. 0.) (pane 1. 1. 0.) (pane -1. 1. 0.) lower upper
        stripe b x (y+h*0.74) (z+0.035) (width*0.74) 0.08 0. (if index%5=1 then lamp else amber)
        for j in -1..1 do
            let offset = float j*0.64
            let p = pane offset -0.75 0.08
            let dy = if (index+j)%3=0 then 0.49 else 0.31
            stripe b p.X p.Y p.Z (width*0.19) (dy*height) 0. dark
            if (index+j)%2=0 then
                stripe b (p.X-0.09) (p.Y+0.29) (p.Z+0.035) (width*0.126) (dy*0.74) 0.06 iron
                stripe b (p.X-0.06) (p.Y+0.31) (p.Z+0.066) (width*0.095) 0.105 0.03 (MeshColor.glow 0.02 0.48 0.58 0.6)
        for s in [-1.;1.] do
            box b (x+s*w*0.33) y (z+0.12) 0.10 (height+0.05) 0.19 dark
            box b x (y+s*h) (z+0.15) (width+0.2) 0.14 0.36 iron

    // Ringe entlang der Achse, auch für schräge Kolben, Tanks und Gelenke.
    let private profile (b: MeshBuilder) n (a: Vec3) (z: Vec3) rings c =
        let axis = Vec3.normalize (z-a)
        let u = Vec3.normalize (Vec3.cross axis (if abs axis.Y > 0.9 then Vec3.unitX else Vec3.unitY))
        let w = Vec3.cross axis u
        let ring (t,r) =
            let p = a + (z-a)*t
            Array.init n (fun i ->
                let angle = float i * 2.0 * Math.PI / float n
                p + u*(r*cos angle) + w*(r*sin angle))
        b.Loft(Array.map ring rings, true, true, c)

    let private pipe b a z r c = profile b 10 a z [| 0.,r; 1.,r |] c

    // Eckabschnitte statt eines rechteckigen Tunnels. Jede Seite ist ein
    // eigener massiver Träger, damit man bis zur Rückwand fliegen kann.
    let private oct x y z w h k =
        [| v (x-w+k) (y-h) z; v (x+w-k) (y-h) z; v (x+w) (y-h+k) z; v (x+w) (y+h-k) z
           v (x+w-k) (y+h) z; v (x-w+k) (y+h) z; v (x-w) (y+h-k) z; v (x-w) (y-h+k) z |]

    let private frame (b: MeshBuilder) x y w h k width back front c =
        let inner = oct x y back w h k
        let outer = oct x y back (w+width) (h+width) (k+width*0.6)
        let dz = v 0. 0. (front-back)
        for i in 0..7 do
            let j = (i+1)%8
            let p = [| inner.[i]; inner.[j]; outer.[j]; outer.[i] |]
            b.Hexahedron(Array.append p (Array.map ((+) dz) p),c)

    let private rail b (a: Vec3) (z: Vec3) count =
        let up = v 0. 1.2 0.
        for i in 0..count do
            let p = Vec3.lerp a z (float i / float count)
            bar b p (p+up) 0.065 orange
        for t in [0.52;1.] do bar b (a+up*t) (z+up*t) 0.066 yellow

    let private crate b x y z size c =
        let block dx dy dz w h d = box b (x+dx*size) (y+dy*size) (z+dz*size) (w*size) (h*size) (d*size)
        block 0. 0. 0. 2. 1. 1. c
        for s in [-1.;1.] do
            block (s*0.82) 0. 0. 0.13 1.08 1.08 iron
            block 0. (s*0.44) 0. 2.04 0.12 1.03 dark
            block (s*0.46) 0. 0. 0.07 1.01 1.04 orange
        for side in [-1.;1.] do
            for i in 0..4 do
                let dx = float i*0.27 - 0.56
                let rib = 0.58 + 0.12*float (i%2)
                block dx -0.02 (side*0.505) 0.052 rib 0.046 iron
        stripe b (x+0.18*size) (y+0.12*size) (z+0.54*size) (size*0.3) (size*0.15) 0. cream
        for i in 0..3 do
            stripe b (x+(0.09+0.049*float i)*size) (y+0.12*size) (z+0.56*size) (size*0.026) (size*0.095) 0. dark

    // Werkbank an der Hallenrückwand. Lichtbogen und Kabel enden am selben Blech.
    let weldPoint = v 10.36 -1.92 -11.2

    let private workshop b =
        let panel = box b
        // Sektionaltor mit umlaufender Dichtung und Schließkeilen.
        frame b 4. 0.65 6.46 3.78 0.54 0.44 -23.2 -22.58 iron
        panel 4. 0.66 -22.87 0.21 7.39 0.12 seam
        for s in [-1.;1.] do
            let x = 4.+s*3.23
            warning b x -2.39 -22.69 7 0.86
            panel x 1.87 -22.78 3.6 1.08 0.31 seam
            panel x 1.89 -22.61 3.24 0.71 0.09 (MeshColor.glass 0.15 0.32 0.36 0.38)
            panel (4.+s*7.26) 1.0 -22.49 0.51 8.32 0.81 yellow
            for y in [-1.4;0.2;3.68] do panel (4.+s*6.28) y -22.36 1.05 0.61 0.4 zinc
        panel 4. 4.94 -22.21 3.61 0.42 0.52 dark
        for i in -1..1 do panel (4.+float i) 4.94 -21.91 0.79 0.18 0.17 amber
        // Kranbahn, Laufkatze und leere Zange an der linken Seite.
        for x in [-3.6;11.6] do
            panel x 5.41 -11.5 0.46 0.64 22.6 dark
            panel x 5.13 -11.5 0.81 0.14 22.6 zinc
        panel 4. 4.73 -14.5 16.23 0.84 1.01 orange
        warning b 4. 4.75 -13.96 17 0.84
        panel -2.46 4.21 -14.5 2.19 0.83 1.8 iron
        for s in [-1.;1.] do
            let x = -2.46+s*0.57
            panel x 2.29 -14.5 0.09 3.19 0.09 zinc
            bar b (v x 0.87 -14.5) (v (x+s*0.76) 0.12 -14.5) 0.15 yellow
            bar b (v (x+s*0.76) 0.12 -14.5) (v (x+s*0.52) -0.61 -14.5) 0.14 dark
        // Versorgungsleitungen, Schalttafeln und Werkzeugwagen.
        for s in [-1.;1.] do
            let x = 4.+s*12.23
            for dy in [2.4;2.94] do pipe b (v x dy -22.8) (v x dy -0.5) 0.18 (if dy<2.8 then brass else zinc)
            for i in 0..3 do
                let z = -4.-float i*4.65
                panel x 0.28 z 0.34 2.54 2.94 iron
                for j in 0..4 do panel (x-s*0.17) (0.86-float j*0.32) z 0.24 0.11 2.2 dark
                panel (x-s*0.27) 1.28 z 0.24 0.11 1.06 amber
        panel 12.64 -2.93 -11.6 5.21 1.76 2.41 iron
        panel 12.64 -3.81 -11.6 4.93 0.26 2.16 dark
        panel 12.64 -1.99 -11.6 5.52 0.17 2.63 zinc
        for j in 0..3 do panel 13.4 (-3.47+0.37*float j) -10.36 2.91 0.29 0.15 red
        let robot a z =
            bar b a z 0.24 yellow
            pipe b (z-v 0. 0. 0.44) (z+v 0. 0. 0.44) 0.39 dark
            pipe b (z+v 0. 0. 0.44) (z+v 0. 0. 0.51) 0.24 orange
        let elbow, wrist = v 13.5 1.13 -11.2, v 11.1 -0.26 -11.2
        robot (v 12.34 -1.97 -11.2) elbow
        robot elbow wrist
        pipe b wrist weldPoint 0.13 zinc
        panel weldPoint.X weldPoint.Y weldPoint.Z 0.14 0.12 0.13 lamp

    let private hangar b =
        let panel = box b
        // Deck, Decke und vier geschlossene Seiten des Gebäudes.
        panel -1.5 -4.85 -12. 49. 1.9 24. iron
        panel -1.5 8. -12. 49. 3.8 24. dark
        panel -17.5 1.1 -12. 17. 10.1 24. ash
        panel 20. 1.1 -12. 6. 10.1 24. iron
        panel 4. 1.1 -23.6 26. 10.1 0.8 dark
        for i in 0..5 do
            let x = -21.5 + 8.0*float i
            panel x 1.9 -24.13 7.8 14.7 0.29 (if i%3=0 then iron else ash)
            panel x -1.6 -24.35 7.8 0.65 0.18 orange
            panel x 9.91 -12. 7.8 0.23 23.8 ash
            for j in -2..2 do panel (x+float j*1.1) 3.4 -24.36 0.65 4.2 0.35 dark
        for x in [-26.;23.] do
            for i in 0..5 do
                let z = -2. - 4.*float i
                panel x 2.0 z 0.45 15.2 3.85 (if i=2 then orange else ash)
                panel x 2.0 (z-1.6) 1.0 15.9 0.38 dark
                panel x 7.6 z 0.66 0.35 2.6 cream
        // Luftschleuse, abgesetzte Dichtung und sichtbare Querrippen im Inneren.
        let arch = frame b 4. 1.1
        arch 13. 5. 1.5 0.6 -23.3 0.55 dark
        arch 13.4 5.4 1.72 1.5 -0.25 0.52 orange
        arch 13.45 5.45 1.75 1.36 0.52 0.81 yellow
        for i in 0..4 do
            let z = -1.7 - 4.65 * float i
            arch 12.64 4.92 1.6 0.46 (z-0.25) (z+0.25) ash
            for x in [-5.;4.;13.] do
                panel x 5.81 z 3.2 0.41 1.0 iron
                panel x 5.55 z 2.74 0.12 0.64 lamp
            for x in [-8.45;16.45] do
                panel x 0. z 0.4 2.6 0.8 orange
                panel x 0.65 z 0.44 0.28 0.82 ice
        for x in [-4.;12.] do
            panel x -3.84 -11. 0.24 0.1 22. yellow
        for i in 0..7 do
            panel 4. (float i-2.85) -23.1 13. 0.86 0.2 iron
        crate b -5.7 -2.76 -8. 2.1 orange
        crate b -5.4 -2.48 -14. 2.6 bone
        crate b 13. -2.62 -18. 2.35 red
        workshop b
        // Frontplatten, Lichtband der Kantine und Schablonennummer 04.
        panel -18.7 1.7 0.22 14.5 15.2 0.64 iron
        for i in 0..3 do
            let x = -24.1 + float i*3.58
            panel x 1.9 0.58 3.51 10.9 0.24 ash
            panel x -4.5 0.58 3.51 1.86 0.25 yellow
            panel x 8.26 0.58 3.51 1.63 0.25 dark
            for y in [-3.1;6.8] do panel (x-1.32) y 0.73 0.19 0.19 0.09 zinc
        frame b -21.3 1.95 1.22 2.58 0.56 1.03 0.74 0.82 cream
        for y in [-1.4;5.3] do panel -21.3 y 0.84 0.23 1.02 0.06 ash
        panel -14.82 1.95 0.79 1.13 7.2 0.14 cream
        panel -15.44 0.48 0.80 4.92 1.07 0.14 cream
        stripe b -17.34 3.17 0.85 1.15 4.52 2.01 cream
        panel 21. 1.4 0.3 3.8 14.1 0.71 ash
        panel 21. 1.4 0.68 3.04 6.6 0.24 yellow
        for i in 0..3 do
            let x = -4.6+float i*5.7
            panel x 8.6 0.25 5.4 2.3 0.64 iron
            windowBay b x 8.57 0.61 4.9 1.51 (i+2)
            panel x 9.69 0.65 5.48 0.15 0.97 bone
        for x in [-10.;18.] do
            for y in [-2.;0.;2.;4.] do panel x y 0.86 0.44 0.12 0.12 iron
        // Wartungsschleuse auf der Rückseite, mit Griffen und Warnstreifen.
        panel -2. 1.8 -24.9 9.4 10.1 1.1 dark
        frame b -2. 1.8 3.3 3.8 0.9 0.66 -26. -25.4 orange
        for s in [-1.;1.] do
            let x = -2.+s*1.63
            panel x 1.8 -25.53 3.14 7.24 0.2 ash
            panel x 3.1 -25.67 1.69 1.16 0.18 seam
            panel x 3.1 -25.8 1.35 0.81 0.12 amber
            panel (-2.+s*0.61) 0.8 -25.76 0.22 1.6 0.24 yellow
        panel -2. 6.56 -25.51 4.1 0.27 0.53 lamp
        for x in [-19.;15.] do
            // Die Leiter läuft außen vor den Leitungen und knickt oben zum Dach ab.
            for dx in [-0.69;0.69] do
                panel (x+dx) 3.64 -26.44 0.16 14.39 0.18 yellow
                bar b (v (x+dx) 10.8 -26.44) (v (x+dx) 10.8 -23.45) 0.09 yellow
                for y in [-3.35;2.5;9.65] do panel (x+dx) y -25.31 0.16 0.17 2.31 ash
            for i in 0..20 do panel x (float i*0.65-3.1) -26.46 1.4 0.11 0.19 zinc
        for s in [-1.;1.] do
            let x = -1.5+s*25.4
            for dy in [-2.;-0.8] do
                pipe b (v x dy -22.6) (v x dy -1.4) 0.38 brass
            for z in [-22.;-17.;-12.;-7.;-2.] do
                panel x -1.4 z 0.94 2.45 0.41 iron
            for z in [-18.;-10.;-3.] do
                panel x 3.1 z 0.84 4.2 4.4 dark
                for j in 0..5 do panel x (1.45+0.65*float j) z 1.05 0.24 3.7 ash
                panel x 5.55 z 0.78 0.18 2.3 lamp

    let private fittings b =
        let panel = box b
        let rod = bar b
        // Abgeschrägte Torwangen, Verriegelungen und bündige Warnstreifen.
        frame b 4. 1.1 13.04 5.04 1.54 0.28 0.58 0.96 seam
        for x in [-10.03;18.03] do
            panel x 1.1 0.89 0.54 4.86 0.15 dark
            for i in 0..6 do
                stripe b (x-0.18) (float i*0.66-0.98) 0.99 0.36 0.34 0.36 yellow
            for y in [-1.76;4.03] do
                panel x y 1.01 1.51 0.56 0.46 ash
                panel x y 1.25 0.71 0.26 0.11 zinc
        for i in 0..5 do
            let x = -6.63+float i*4.25
            panel x 6.97 0.88 0.5 1.41 0.19 iron
            panel x 7.03 1. 0.19 0.93 0.12 zinc
        for x in [-4.6;4.;12.6] do
            panel x 6.01 1.12 3.01 0.56 0.84 dark
            panel x 5.89 1.57 2.42 0.19 0.09 lamp
        warning b -18.64 -4.59 0.75 16 0.87
        // Strom- und Druckluftanschlüsse, Klemmen und Kabellauf am Tor.
        panel 21. 1.38 0.88 2.79 5.61 0.4 iron
        for i in 0..5 do panel 21. (float i*0.32+2.01) 1.19 2.38 0.16 0.22 zinc
        for i in 0..2 do
            let x = 20.25+float i*0.75
            let pin y z = v x y z
            pipe b (pin 0.88 1.05) (pin 0.88 1.46) 0.32 dark
            rod (pin 0.88 1.43) (pin 0.38 1.97) 0.16 brass
            rod (pin 0.38 1.97) (pin -3.2 1.97) 0.16 brass
            rod (pin -3.2 1.97) (pin -3.7 0.68) 0.16 brass
            panel x 1.56 1.15 0.43 0.12 0.16 (if i=1 then amber else ice)
        // Umlauf am Heck mit zwei Zugängen über die bestehenden Leitern.
        panel -2. -3.78 -26.39 36. 0.56 4.56 iron
        for s in [-1.;1.] do
            let x t = -2.+s*t
            rail b (v (x 4.) -3.54 -28.49) (v (x 17.76) -3.54 -28.49) 6
            for d in [5.;11.;17.] do
                rod (v (x d) -3.99 -28.5) (v (x d) -6.29 -23.6) 0.25 ash
                panel (x d) -3.75 -28.69 1.86 0.18 0.09 amber
            for j in 0..1 do
                let p t y = v (x t) y (-24.96-float j*0.65)
                let y = 7.42 + float j*0.7
                rod (p 7.1 -3.6) (p 7.1 (y-1.6)) 0.29 brass
                rod (p 7.1 (y-1.6)) (p 8.6 y) 0.29 brass
                rod (p 8.6 y) (p 21. y) 0.29 brass
            for d in [9.;12.;15.;20.] do panel (x d) 7.77 -25.14 0.32 1.51 1.92 dark
        // Austritt am oberen Ende der Treppe und eine kleine Inspektionsluke.
        panel -20.57 14.87 -6.92 3.42 0.29 3.42 dark
        panel -20.57 16.83 -9.05 3.23 3.65 2.28 iron
        panel -20.57 16.68 -7.87 2.46 3.34 0.18 bone
        panel -20.57 17.24 -7.74 1.52 0.91 0.14 dark
        panel -20.57 17.24 -7.63 1.21 0.64 0.11 amber
        panel -20.57 18.66 -7.75 3.26 0.24 1.16 ash
        rail b (v -22. 15. -5.31) (v -22. 15. -8.13) 2
        // Abgespannte Plane auf der Galerie, wie im ersten Seitenarm-Entwurf.
        let cloth = paint 0.61 0.164 0.047
        let pt i z = v (-18.8+float i*1.1) (15.58-0.78*sin (float i*Math.PI/8.)+0.15*z) z
        for i in 0..7 do
            let a,c,d,e = pt i -2.,pt (i+1) -2.,pt (i+1) -6.9,pt i -6.9
            quad b a c d e orange cloth
            quad b c a e d cloth orange
            rod a c 0.061 bone
        for i in [0;8] do
            let p = pt i -2.
            rod (v p.X 9.94 p.Z) p 0.093 zinc
            rod p (pt i -6.9) 0.075 dark
        crate b -15.9 10.74 -3.51 1.36 red
        crate b -12.64 10.59 -3.41 1.08 bone
        // Tragende Streben und zusätzliche Hydraulik an den Gelenken.
        for z in [-8.28;-4.72] do
            rod (v 16.8 13.62 z) (v 26.8 23.54 z) 0.27 orange
            rod (v 29.5 24.7 z) (v 43.21 22.16 z) 0.194 dark
        for x,y,r in [18.,14.,1.62;28.,24.,1.87;44.,21.,1.3] do
            for i in 0..5 do
                let a = Math.PI*float i/3.
                panel (x+r*0.58*cos a) (y+r*0.58*sin a) -4.34 0.19 0.19 0.2 bone
        warning b 44. 15.38 -5.06 5 0.58
        // Entlastungsventile und Inspektionsdeckel auf den beiden Tanks.
        for z in [-3.;-11.] do
            let endCap x = v x -10. z
            pipe b (endCap -24.24) (endCap -23.99) 1.52 dark
            pipe b (endCap -24.42) (endCap -24.22) 1.13 zinc
            pipe b (endCap -24.59) (endCap -24.36) 0.61 orange
            for i in 0..7 do
                let a = float i*Math.PI/4.
                panel -24.46 (-10.+cos a*1.29) (z+sin a*1.29) 0.24 0.16 0.16 cream

    let approachLamps =
        [| for s in [-1.;1.] do
               for j in 0..3 do yield v (4.+s*12.7) -3.22 (1.35+float j*6.25) |]

    let private apron b =
        let panel = box b
        panel 4. -4.78 10.0 25.8 1.38 21.0 dark
        for i in 0..5 do
            let x = -6.5+4.2*float i
            for j in 0..4 do
                let z = 2.45 + float j*4.
                panel x -4.05 z 4.14 0.27 3.91 (if (i+j*3)%5=0 then iron else ash)
                if i=0 || i=5 then
                    for dx in [-1.3;1.3] do panel (x+dx) -3.89 z 0.25 0.08 2.72 dark
            panel x -4.69 20.48 4.0 1.2 0.3 (if i%2=0 then yellow else iron)
            panel x -4.73 20.66 2.5 0.63 0.13 dark
        for side in [-1.;1.] do
            let x = 4.+side*12.7
            panel x -4.42 10.66 0.52 1.12 20.4 yellow
            let line = 4.+side*7.9
            panel line -3.895 10.7 0.68 0.12 19.8 dark
            panel line -3.8 10.7 0.28 0.09 19.8 ice
            for i in 0..8 do
                panel (4.+side*9.14) -3.86 (2.+float i*2.15) 0.27 0.08 1.2 cream
            for j in 0..2 do
                let z = 5.+float j*6.
                bar b (v x -5.48 z) (v x -4.0 (z+5.)) 0.14 ash
            bar b (v (4.+side*8.6) -8.9 -4.) (v (4.+side*8.6) -5.57 15.) 0.38 iron
            panel (4.+side*8.6) -5.75 7. 0.85 0.65 24. ash
        // Flache Markierungen und eingelassene Gitter beiderseits der Spur.
        let mark x z = v x -3.875 z
        for s in [-1.;1.] do
            for z in [6.;11.;16.] do
                let endX = 4.+s*1.82
                let a,c,d,e = mark 4. z,mark endX (z+1.15),mark endX (z+1.63),mark 4. (z+0.48)
                if s<0. then quad b a c d e cream bone else quad b e d c a bone cream
            for i in 0..4 do
                let x,z = 4.+s*10.51, 2.45 + float i*4.
                panel x -3.897 z 1.86 0.071 2.78 dark
                for j in 0..7 do
                    let a = z-1.24+0.33*float j
                    let p dx dz = v (x+dx) -3.831 (a+dz)
                    quad b (p -0.86 0.) (p -0.86 0.12) (p 0.86 0.12) (p 0.86 0.) ash iron
        for i in 0..5 do
            let x = -6.5+4.2*float i
            warning b x -4.72 20.76 6 0.61
        // Doppelbehälter mit Deckeln, Spannbändern und Sammelrohren.
        for z in [-3.;-11.] do
            let p x = v x -10. z
            profile b 20 (p -24.) (p 7.) [|0.,1.7;0.04,2.7;0.09,3.32;0.91,3.32;0.96,2.7;1.,1.7|] bone
            pipe b (p 6.9) (p 7.28) 1.46 iron
            pipe b (p 7.26) (p 7.49) 0.88 orange
            for x in [-20.;-14.;-3.;3.] do
                panel x -6.22 z 1.02 2.3 4. iron
                pipe b (p (x-0.4)) (p (x+0.4)) 3.59 dark
                pipe b (p (x-0.25)) (p (x+0.25)) 3.65 orange
        for z in [-16.;-18.;-20.] do
            pipe b (v -24. -7. z) (v 21. -7. z) 0.52 brass
            for x in [-22.;-6.;10.;20.] do panel x -6.64 z 0.56 2.14 1.37 iron
        for x in [9.;12.;15.;18.;21.] do
            panel x -7. -5. 0.74 1.25 18. iron
            panel x -7. 4. 0.42 0.76 0.15 seam
        for p in approachLamps do
            panel p.X -3.77 p.Z 0.89 0.61 1.12 iron
            panel p.X p.Y p.Z 0.48 0.63 0.56 ice
            panel p.X -2.89 p.Z 0.56 0.12 0.63 zinc

    let private summit = v -10. 54. -38.
    let beacon = summit + v 0. 23.15 0.

    let private roof b =
        let panel = box b
        let rod = bar b
        let cabin x y z w h =
            panel x y z w h 7.5 bone
            let top = y+h*0.5
            for dy in [top; y-h*0.5] do
                panel x dy z (w+0.4) 0.4 7.9 iron
            for s in [-1.;1.] do
                panel (x+s*(w*0.5-0.18)) y z 0.49 h 7.86 cream
                let cx = x+s*w*0.215
                panel cx y (z+3.78) (w*0.34) 2.45 0.32 dark
                windowBay b cx y (z+3.98) (w*0.29) 1.93 (int (y+s))
                panel cx (y+1.3) (z+4.) (w*0.38) 0.18 0.9 cream
            for dx in [-3.;0.;3.] do
                panel (x+dx) (top+0.3) z 2.7 0.24 4.2 ash
                panel (x+dx) y (z-3.8) 2.5 2.6 0.14 iron
                for i in -1..1 do
                    panel (x+dx) (y+0.69*float i) (z-3.94) 2.17 0.18 0.29 ash
                panel (x+dx) (y+1.4) (z-3.95) 1.46 0.11 0.16 (if dx=0. then amber else lamp)
        cabin -17. 12.62 -9.2 14. 5.2
        cabin -7. 13.1 -16.9 13. 6.2
        cabin -12. 17.45 -10.6 11.6 4.4
        rail b (v -25. 10. -18.) (v -25. 10. -2.) 6
        rail b (v -22. 10. -1.) (v -11. 10. -1.) 4
        rail b (v -17.5 20. -13.) (v -6.5 20. -13.) 4
        for i in 0..10 do
            let t = float i*0.47
            panel -20.6 (10.+t) (-0.65-t) 2.64 0.2 0.68 zinc
        for x in [-22.;-19.2] do
            rod (v x 9.85 -0.5) (v x 14.7 -5.5) 0.16 dark
            rod (v x 11.3 -0.5) (v x 16.15 -5.5) 0.09 yellow
            for y in [0.;2.4;4.8] do rod (v x (10.+y) (-0.5-y)) (v x (11.4+y) (-0.5-y)) 0.07 yellow
        for x in [-0.5;5.5;11.5] do
            panel x 10.85 -6.1 5.25 1.74 6.74 iron
            for i in 0..6 do panel x 11.78 (-8.7+float i*0.82) 4.65 0.21 0.26 zinc
        for z in [-21.;-18.] do
            pipe b (v -24. 11.3 z) (v -17. 11.3 z) 1.24 ash
            for x in [-23.;-18.] do panel x 11.15 z 0.42 2.69 2.57 orange
        // Auf der Felskuppe hat die Antenne freie Sicht über die Bucht.
        let post y = summit + v 0. y 0.
        pipe b (post -11.) (post 0.1) 3.54 iron
        pipe b (post -0.65) (post 0.25) 3.98 orange
        panel summit.X summit.Y summit.Z 7.81 0.59 7.81 ash
        for dx in [-3.6;3.6] do
            let corner dz = summit + v dx 0.27 dz
            rail b (corner -3.64) (corner 3.64) 3
            panel (summit.X+dx) (summit.Y+0.74) (summit.Z+3.6) 0.41 0.81 0.42 amber
        let mast i side depth =
            let r = 1.64 - float i*0.19
            summit + v (side*r) (0.25+float i*3.1) (depth*r)
        for s in [-1.;1.] do
            for d in [-1.;1.] do
                rod (mast 0 s d) (mast 6 s d) 0.145 red
                for i in 0..5 do
                    let p = mast i s d
                    rod p (mast (i+1) (if d=s then -s else s) (if d=s then d else -d)) 0.091 orange
                    if d=s then rod p (mast i -s d) 0.1 red
                    else rod p (mast i s -d) 0.1 red
        panel summit.X (summit.Y+18.9) summit.Z 1.45 0.56 1.45 zinc
        panel summit.X (summit.Y+20.9) summit.Z 0.27 4.1 0.27 iron
        panel beacon.X beacon.Y beacon.Z 0.58 0.67 0.58 signal
        let dish = summit + v 2.8 13.8 2.
        let normal = Vec3.normalize (v 0.72 0.6 0.97)
        rod (mast 4 1. 1.) dish 0.28 iron
        // Schüssel mit konkaver Schale, Speisearm und Empfangskopf.
        let u = Vec3.normalize (Vec3.cross normal Vec3.unitY)
        let w = Vec3.cross normal u
        let rim i =
            let a = Math.PI*float i/10.
            dish + normal*1.25 + u*(3.46*cos a) + w*(3.46*sin a)
        for i in 0..19 do
            let p,q = rim i,rim (i+1)
            b.Triangle(dish,p,q,MeshColor.metal 0.8 0.76 0.65)
            b.Triangle(dish,q,p,ash)
            rod p q 0.08 cream
            if i%5=0 then rod p (dish+normal*3.35) 0.052 dark
        pipe b (dish+normal*3.1) (dish+normal*3.61) 0.26 red

    let private crane b =
        let panel = box b
        let pivot x y r =
            let p z = v x y z
            pipe b (p -8.4) (p -4.6) r orange
            pipe b (p -8.6) (p -4.4) (r*0.73) iron
            pipe b (p -8.75) (p -4.25) (r*0.42) zinc
        let ram a z =
            let mid = Vec3.lerp a z 0.57
            pipe b a mid 0.46 dark
            pipe b mid z 0.29 zinc
        for y,r,c in [10.6,3.8,iron;11.5,3.55,yellow;12.4,3.0,dark;13.3,2.85,orange] do
            pipe b (v 18. y -6.5) (v 18. (y+0.93) -6.5) r c
        panel 18. 10.24 -6.5 8. 0.7 8.4 dark
        let a,e,h = v 18. 14. -6.5, v 28. 24. -6.5, v 44. 21. -6.5
        bar b a e 1.42 yellow
        bar b e h 1.2 yellow
        for z in [-8.;-5.] do
            ram (v 20.1 13.4 z) (v 25.8 21.4 z)
            ram (v 29.8 25.25 z) (v 41.4 23.13 z)
            bar b (v 29.1 23.74 z) (v 43.5 21.08 z) 0.18 orange
            bar b (v 19. 15. z) (v 26. 22. z) 0.14 orange
            for i in 0..11 do
                let p j =
                    let t = float j/12.
                    v (28.+16.*t) (23.3-3.*t-3.6*sin (t*Math.PI)) z
                bar b (p i) (p (i+1)) 0.075 seam
        pivot 18. 14. 1.62
        pivot 28. 24. 1.87
        pivot 44. 21. 1.3
        panel 44. 22.56 -6.5 0.48 0.5 0.52 signal
        for dx in [-0.6;0.6] do
            bar b (v (44.+dx) 20. -6.5) (v (44.+dx) 15.5 -6.5) 0.103 dark
        panel 44. 15.38 -6.5 3.1 1.42 2.8 orange
        for s in [-1.;1.] do
            let p dx y = v (44.+s*dx) y -6.5
            bar b (p 0.75 15.2) (p 5.85 12.4) 0.56 ash
            bar b (p 5.75 12.6) (p 5.75 8.4) 0.54 dark
            bar b (p 5.75 8.4) (p 4.7 7.6) 0.57 yellow
            pivot (44.+s*5.7) 12.5 0.85
        crate b 44. 9.4 -6.5 5.03 red
        panel 22. 2. -14. 10. 0.72 12. ash
        rail b (v 26.8 2.34 -19.8) (v 26.8 2.34 -8.2) 4

    let private pier b =
        let panel = box b
        let rod = bar b
        // Der Steg führt zur Versorgungsschleuse im linken Widerlager.
        panel -43.2 0. -10. 7.6 16.8 13.2 iron
        panel -39.3 6. -10. 0.64 5.4 4.21 dark
        panel -39. 7.8 -10. 0.56 0.25 3.36 lamp
        // Anker für die ausgefräste Felslippe. Je zwei Träger stehen im Fels.
        for x,y,h in [-34.,2.,32.; 26.,0.5,31.] do
            panel x y -3.2 2.2 h 2.48 dark
            for dx in [-0.87;0.87] do panel (x+dx) y -2. 0.48 h 0.68 orange
            for i in 0..7 do
                let dy = float i*3.-10.5
                let sign = if i%2=0 then 1. else -1.
                rod (v (x-sign*0.81) (y+dy-1.5) -1.86) (v (x+sign*0.81) (y+dy+1.5) -1.86) 0.19 yellow
            for dy in [-9.5;9.5] do
                panel x (y+dy) -2.6 3.1 1.58 3.36 ash
                panel x (y+dy) -0.83 2.7 0.34 0.32 amber
        // Am Kran steht der obere Anker weiter hinten in der Felswand.
        rod (v 26. 15. -3.2) (v 26. 15. -29.) 0.87 iron
        rod (v 26. 10. -3.2) (v 26. 15. -16.) 0.48 orange
        panel 26. 15. -3.2 2.88 1.7 3.31 ash
        for y in [-7.;7.] do
            rod (v 26. y -3.2) (v 33. y -27.) 0.48 iron
        for x in [-22.;-6.;12.;20.] do
            rod (v x -5.3 -15.) (v x -21. -9.) 0.84 iron
            rod (v x -5.3 -20.) (v x -18. -9.) 0.47 orange
        // Zwei Schutzrahmen und beidseitige Wegleuchten im Heckstollen.
        for z in [-76.;-49.] do
            frame b -2. 1.5 8.1 6.25 3.8 1.85 (z-0.8) (z+0.8) dark
            frame b -2. 1.5 8.12 6.27 3.8 0.61 (z-1.02) (z-0.8) orange
            for x in [-10.;6.] do
                panel x 1.5 (z-1.) 0.44 3.84 0.48 lamp
        for x in [-8.;4.] do
            panel x -4.4 -56. 0.55 0.44 56. iron
            for i in 0..6 do panel x -4.13 (-32.-float i*8.) 0.37 0.12 3.4 amber
        panel -36. 4. -10. 22. 0.67 10.8 ash
        panel -36. -1.6 -10. 22. 0.57 10.8 dark
        for z in [-15.;-5.] do
            rail b (v -46. 4.36 z) (v -26. 4.36 z) 7
            for i in 0..5 do
                let x = -46. + 4.*float i
                rod (v x 4. z) (v x -2. z) 0.24 iron
                if i<5 then
                    let y = if i%2=0 then 3.8 else -1.7
                    rod (v x y z) (v (x+4.) (2.1-y) z) 0.21 bone
                    panel (x+2.) 3.55 z 1.86 0.18 0.59 lamp
            pipe b (v -47. -3.2 z) (v -25. -3.2 z) 0.78 brass
            for x in [-45.;-38.;-31.;-26.] do panel x -2.98 z 0.55 2.29 1.73 iron
        for z in [-8.;-11.] do pipe b (v -47. 0.95 z) (v -25. 0.95 z) 1.47 ash

    // Flug, Montagebock und beide Hangaransichten teilen denselben Stellplatz.
    let berth02 = v 4. -2.2 -11.8
    let facing02 = Quat.fromAxisAngle Vec3.unitY System.Math.PI

    /// Stellplatz 02. Rumpfursprung 1,70 m über dem Hallenboden.
    let ocelotStand () =
        let b = MeshBuilder()
        let panel = box b
        for z in [-2.4;1.9] do
            let top = if z < 0. then -0.43 else -0.73
            panel 0. -1.59 z 3.04 0.19 0.64 iron
            panel 0. (top-0.09) z 1.18 0.18 0.64 seam
            for s in [-1.;1.] do
                let foot = v (s*1.22) -1.5 z
                let head = v (s*0.39) (top-0.13) z
                bar b foot head 0.088 zinc
                bar b foot (Vec3.lerp foot head 0.61) 0.145 yellow
                panel (s*1.34) -1.47 z 0.25 0.08 0.61 orange
                panel (s*1.42) -1.54 (z-0.33) 0.09 0.05 0.03 amber
        // Hocker unter der Backbordfläche.
        panel -2.72 -1.11 1.88 0.52 0.12 0.42 red
        for x in [-2.92;-2.52] do
            for z in [1.73;2.03] do panel x -1.42 z 0.048 0.56 0.048 zinc
        b.Build()

    let build () =
        let b = MeshBuilder()
        hangar b
        apron b
        roof b
        crane b
        pier b
        fittings b
        b.Build()
