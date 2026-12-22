namespace SpaceEngine

open System

/// Die Wohnviertel in Gütsel. Lokale Maße in Metern, Anleger auf der -Z-Seite.
[<RequireQualifiedAccess>]
module Habitats =
    let private v x y z = Vec3(x,y,z)
    let private tau = 2.*Math.PI
    let private sides = [|-1.;1.|]
    let private beam = ProceduralMeshes.beam
    let private tube = IndustryMeshes.tube
    let private cylinder = CivilStations.cylinder
    let private tower = CivilStations.tower
    let private block = CivilStations.block
    let private frame = CivilStations.frame
    let private mesh = CivilStations.mesh
    let private part = CivilStations.part
    let private shell = MeshColor.rgb 0.55 0.526 0.436
    let private chalk = MeshColor.rgb 0.68 0.68 0.611
    let private steel = MeshColor.metal 0.174 0.215 0.25
    let private seam = MeshColor.rgb 0.048 0.066 0.077
    let private clay = MeshColor.rgb 0.52 0.154 0.059
    let private ochre = MeshColor.rgb 0.79 0.412 0.061
    let private teal = MeshColor.rgb 0.06 0.305 0.302
    let private panes = MeshColor.glass 0.026 0.095 0.139 0.09
    let private lit = MeshColor.glass 1. 0.563 0.18 0.84
    let private pearl = MeshColor.glass 0.76 0.904 0.94 0.74
    let private blue = MeshColor.glow 0.179 0.81 1. 0.88

    /// Die Stäbe und die Glashülle teilen exakt dieselben Knoten. Nur die
    /// Stäbe werfen Schatten, das Sonnendeck darunter bleibt durchleuchtet.
    let private canopy r glass = mesh (fun b ->
        let tint = MeshColor.glass 0.065 0.328 0.445 0.16
        let point i j =
            let a = tau*float i/24.
            let t = Math.PI*float j/16.
            v (r*cos t*cos a) (r*0.86*sin t+0.33) (r*cos t*sin a)
        for i in 0..23 do
            for j in 0..7 do
                let p,q,t,u = point i j,point (i+1) j,point i (j+1),point (i+1) (j+1)
                if glass then
                    b.TriangleOutward(p,q,t,Vec3.zero,tint)
                    if j<7 then b.TriangleOutward(q,u,t,Vec3.zero,tint)
                else
                    if j=2 || j=5 then beam b p q (r*0.0048) steel
                    if i%2=0 then beam b p t (r*0.0065) (if i%6=0 then shell else steel)
        if not glass then
            let y = r*0.86
            cylinder b 0. 0. (y-0.12) (y+0.56) (r*0.096) steel
            cylinder b 0. 0. (y+0.56) (y+0.69) (r*0.072) pearl)

    let private disk r lo hi =
        let h,y = (hi-lo)*0.5,(hi+lo)*0.5
        [|block 0. y 0. (r*0.96) h (r*0.37)
          block 0. y 0. (r*0.72) h (r*0.72)
          block 0. y 0. (r*0.37) h (r*0.96)|]

    let private domes r copies =
        // Beim flachen Seepark-Rumpf würde eine volle Kugel weit unter den Kiel reichen.
        let cover =
            if r<25. then [|CivilStations.Ball(v 0. (-r*0.14) 0.,r)|]
            else
                let y a = r*0.86*sin a+0.33
                [|for i in 0..6 do
                      let a = Math.PI*float i/14.
                      let next = Math.PI*float (i+1)/14.
                      yield! disk (r*cos (a+0.04)) (y a) (y next)|]
        [| part (HabitatParks.build r) copies [||]
           part (canopy r false) copies cover
           { part (canopy r true) copies [||] with Glazed=true } |]

    // Ortsfeste Fenstergruppen, dazwischen Treppenkerne. Die Fensterbänder
    // sitzen auf den Flächen des 24-Ecks und folgen dem Grundriss.
    let private window i =
        match (i*37+i/4*13)%17 with
        | 1 | 3 | 4 | 8 | 15 -> lit
        | 0 | 10 | 12 -> pearl
        | _ -> panes

    let private roundFloor (b: MeshBuilder) r y level trim =
        cylinder b 0. 0. y (y+3.46) r seam
        cylinder b 0. 0. y (y+0.74) (r+0.48) shell
        cylinder b 0. 0. (y+2.91) (y+3.56) (r+0.23) chalk
        for i in 0..23 do
            let a = tau*float i/24.
            let p u d h = v (d*cos a-u*sin a) (y+h) (d*sin a+u*cos a)
            let panel x w h0 h1 d c =
                let corners depth = [|p (x-w) depth h0;p (x+w) depth h0;p (x+w) depth h1;p (x-w) depth h1|]
                b.Hexahedron(Array.append (corners (r-0.42)) (corners (r+d)),c)
            let half = r*tan (Math.PI/24.)
            if i%6=0 then
                panel 0. (half*0.9) 0.25 3.38 0.62 trim
                panel 0. (half*0.42) 1.18 2.71 0.72 steel
                panel 0. (half*0.29) 1.97 2.16 0.77 blue
            else
                for j in -1..1 do
                    panel (float j*half*0.62) (half*0.262) 1.03 2.69 0.08 (window (i*3+j+level*5))
                if i%3=0 then panel 0. half 0.54 0.87 1.09 shell

    let private arrayWing (b: MeshBuilder) y z start finish =
        for s in sides do
            let p x d = v (s*x) y (z+d)
            beam b (p (start-7.) 0.) (p finish 0.) 0.45 steel
            tube b (p (start-4.) 0.) (p start 0.) 0.92 10 chalk
            let step = (finish-start)/3.
            for i in 0..2 do
                let x = start+step*(float i+0.5)
                for k in sides do
                    b.Box(p x (k*4.74),v (step*0.47) 0.132 4.38,MeshColor.metal 0.046 0.118 0.292)
                    for j in 1..5 do
                        let d = k*(0.37+float j*1.74)
                        beam b (p (x-step*0.48) d) (p (x+step*0.48) d) 0.14 steel
                    for a in sides do
                        let w = x+a*step*0.47
                        beam b (p w 0.) (p w (k*9.12)) 0.162 chalk

    /// Versorgungskiel mit grauem Wasserbehälter, Wärmetauscher und Zugang von unten.
    let private services (b: MeshBuilder) r bottom =
        let at x z h = v (x*r) (bottom+h) (z*r)
        tower b 0. 0. [|bottom-5.8,r*0.48;bottom-4.,r*0.65;bottom-2.,r*0.83;bottom,r|] steel
        for i in 0..7 do
            let a = tau*(float i+0.5)/8.
            let p d h = at (d*sin a) (d*cos a) h
            tube b (p 0.76 -0.5) (p 0.6 -6.1) (r*0.112) 10 shell
            tube b (p 0.67 -3.76) (p 0.65 -4.43) (r*0.12) 10 teal
            beam b (p 0.89 0.) (p 0.38 -6.5) 0.32 steel
        IndustryMeshes.socket b (at 0. 0. -5.7) -Vec3.up (r*0.32) ochre panes

    // Haus 1 · breiter Wohnhof unter einer durchgehenden Kuppel
    let private court = mesh (fun b ->
        services b 22. -9.6
        for i in 0..3 do roundFloor b 22. (-9.6+3.5*float i) i clay
        tower b 0. 0. [|4.32,22.2;5.17,23.21;6.33,21.94;6.63,20.|] shell
        cylinder b 0. 0. 4.57 5.13 23.28 clay
        arrayWing b -4.3 0. 26. 45.
        for s in sides do
            let p z y = v (s*5.7) y z
            IndustryMeshes.pipeRun b [|p -20. -10.; p -23. -8.;p -23. 3.;p -20. 5.6|] 0.59 steel
        IndustryMeshes.socket b (v 0. -4.1 -22.) -Vec3.unitZ 3.41 clay panes)

    // Haus 2 · zwei niedrige Wohnhäuser mit verglastem Verbindungsgang
    let private villa = mesh (fun b ->
        services b 13. -9.55
        for i in 0..2 do roundFloor b 13. (-9.55+3.5*float i) (i+1) teal
        cylinder b 0. 0. 0.9 1.52 13.71 teal
        cylinder b 0. 0. 1.49 2.56 13.33 shell
        for s in sides do
            IndustryMeshes.pipeRun b [|v (s*6.) -10. -10.;v (s*6.) -8. -12.;v (s*6.) 1. -12.;v (s*5.) 2.1 -10.|] 0.43 steel)

    let private bridge (b: MeshBuilder) (a: Vec3) (c: Vec3) r =
        let dir = Vec3.normalize (c-a)
        tube b a c r 12 panes
        let n = max 2 (int (Vec3.distance a c/4.5))
        for i in 0..n do
            let p = Vec3.lerp a c (float i/float n)
            tube b (p-dir*0.25) (p+dir*0.25) (r+0.21) 12 (if i%3=0 then teal else shell)
        for k in sides do
            let d = Vec3.up*(k*r*0.89)
            beam b (a+d) (c+d) (r*0.32) steel
            let side = Vec3.cross dir Vec3.up*(k*r)
            beam b (a+side) (c+side) 0.115 lit

    let private twins = mesh (fun b ->
        bridge b (v -11. -3.3 0.) (v 11. -3.3 0.) 2.3
        b.Box(v 0. -4. 0.,v 4.31 4.37 5.,teal)
        b.Box(v 0. 0.5 0.,v 4.86 0.42 5.5,shell)
        IndustryMeshes.dish b 0. 1. 0. 2.94
        IndustryMeshes.socket b (v 0. -4.1 -5.) -Vec3.unitZ 3.5 ochre panes
        let p x z = v x -6.8 z
        for k in sides do
            beam b (p (k*19.) 10.) (p (k*14.) 20.) 0.78 steel
            beam b (p 0. 0.) (p (k*14.) 20.) 0.67 steel
            beam b (p 0. 20.) (p (k*18.) 20.) 0.69 steel
        arrayWing b -6.8 20. 8. 31.)

    // Haus 3 · sieben gestaffelte Wohnetagen und ein niedriger Anbau.
    let private terraces = mesh (fun b ->
        let box x y z w h d c = b.Box(v x y z,v w h d,c)
        services b 16. -11.
        for i in 0..6 do
            let y = -11.+float i*3.82
            let w = 17.-float (i/2)*1.56
            let z = float (i/2)*2.1
            let d = 14.-float (i/2)*0.63
            box 0. (y+1.9) z w 1.91 d seam
            box 0. (y+0.44) z (w+0.56) 0.55 (d+0.57) shell
            box 0. (y+3.45) z (w+0.32) 0.45 (d+0.35) chalk
            for s in sides do
                for j in -4..4 do
                    let x = w*float j*0.211
                    box x (y+2.06) (z+s*d) (w*0.088) 0.87 0.12 (window (i*9+j+6))
                    if j%3=0 then box x (y+1.91) (z+s*d) 0.47 1.89 0.34 ochre
                for k in -3..3 do
                    box (s*w) (y+2.05) (z+float k*d*0.266) 0.12 0.84 (d*0.092) (window (i*4+k+7))
                if i%2=0 then
                    box 0. (y+0.84) (z+s*(d+0.73)) (w-1.) 0.24 0.98 teal
                    box 0. (y+1.44) (z+s*(d+1.57)) (w-1.) 0.51 0.14 shell
        cylinder b 0. 6.3 15.68 16.54 12.22 ochre
        tower b 0. -21. [|-10.,6.; -7.,9.; -0.5,9.;0.,8.81|] shell
        cylinder b 0. -21. -6.34 -4.7 9.16 teal
        IndustryMeshes.socket b (v 0. -4.1 -29.) -Vec3.unitZ 2.8 ochre panes
        IndustryMeshes.mast b (v -11. 15.4 15.) 7.7 0.49
        for s in sides do
            beam b (v 0. -7.5 10.) (v (s*12.) -7.5 24.) 0.92 steel
            beam b (v 0. -7.5 24.) (v (s*18.) -7.5 24.) 0.84 steel
        arrayWing b -7.5 24. 7. 26.)

    // Zwei getrennte Bahnsteige am Ende der Druckgänge.
    let busStop = v -22. -4. -70.
    let taxiStop = v 22. -4. -63.
    let platform bus = v (if bus then -15.52 else 21.27) -4. -53.1
    let private concourse = mesh (fun b ->
        let p x z = v x -4. (z-21.)
        bridge b (p -68. 0.) (p 51. 0.) 2.29
        bridge b (p 0. -27.) (p 0. 57.) 2.31
        tower b 0. -21. [|-11.,6.;-8.,9.;-1.,9.;0.,7.;2.,5.|] shell
        cylinder b 0. -21. -4.2 -1.6 9.25 panes
        cylinder b 0. -21. -1.71 -1.41 9.48 ochre
        IndustryMeshes.dish b 0. 2. -21. 3.18
        for x in [-16.;16.] do
            let at y z = v x y z
            b.Box(at -4. -48.,v 16. 3.41 4.77,shell)
            b.Box(at -4. -48.,v 16.1 1.38 4.92,panes)
            b.Box(at -0.48 -48.,v 15.6 0.36 4.3,(if x<0. then teal else ochre))
            for z in [-42.9;-53.1] do
                for i in -5..5 do
                    let p = v (x+float i*2.52) -4. z
                    b.Box(p,v 1.07 0.69 0.23,(if i%3=0 then lit else pearl))
            IndustryMeshes.socket b (platform (x<0.)) -Vec3.unitZ 2.79 steel blue
            for z in [-45.;-51.] do
                b.Box(at -0.04 z,v 14.46 0.14 0.096,pearl)
            for dx in [-10.;-5.;0.;5.;10.] do
                b.Box(v (x+dx) -0.064 -48.,v 2.18 0.107 1.76,steel)
                b.Box(v (x+dx) 0.046 -48.,v 1.96 0.052 1.51,panes)
                beam b (v (x+dx) 0.16 -49.75) (v (x+dx) 0.16 -46.25) 0.082 shell
        for x in [-31.;31.] do
            b.Box(v x -3.4 -48.,v 1.02 4.55 5.12,steel)
            b.Box(v x 1.23 -48.,v 0.77 0.33 0.77,lit))

    let private drum r lo hi =
        [|yield! disk r lo hi
          yield block 0. (lo-3.1) 0. (r*0.54) 3.25 (r*0.54)|]

    let private buildings =
        let at x y z = frame (v x y z) 0.
        let pair y = [|at 63. y -21.;at 101. y -21.|]
        [| yield part court [|at 0. 0. 56.|]
                    (Array.append (drum 22.5 -9.6 6.6) [|block 0. -4.3 0. 45. 0.5 9.3|])
           yield! domes 19.9 [|at 0. 6.63 56.|]
           yield part villa (pair 0.) (drum 13.5 -9.55 2.56)
           yield part twins [|at 82. 0. -21.|]
                    [|block 0. -3.8 0. 5. 5. 6.; block 0. -6.8 20. 31. 0.56 9.35|]
           yield! domes 11.9 (pair 2.56)
           yield part terraces [|at -82. 0. -21.|]
                    [|block 0. -5.2 0. 17. 5.9 14.; block 0. 4. 2. 15.7 4. 14.
                      block 0. 12. 5.2 14. 4. 13.; block 0. -14. 0. 10. 3.2 10.
                      block 0. -5. -21. 8.6 5. 8.6; block 0. -7.5 24. 26. 0.46 9.25|]
           yield! domes 11.9 [|at -82. 16.54 -14.7|]
           yield! domes 8.58 [|at -82. 0. -42.|]
           yield part concourse CivilStations.once
                    [|block -8. -4. -21. 60. 2.54 2.54;block 0. -4. -6. 2.56 2.56 43.
                      block 0. -4. -21. 8.8 6.81 8.8;block 0. -4. -48. 32. 4. 5.6|] |]

    // Seepark · zehn seitliche Wohnsegmente und ein höheres Mittelhaus bilden
    // zusammen einen Halbkreis. Die Fensterfronten staffeln sich zum Park hin.
    let private angle = Math.PI/10.
    let private apartments floors = mesh (fun b ->
        let p x y d = v (x*d*tan (angle*0.5)) y d
        let band left right lo hi near far color =
            let face d = [|p left lo d;p right lo d;p right hi d;p left hi d|]
            b.Hexahedron(Array.append (face near) (face far),color)
        let floorHeight = 3.34
        let roof = float floors*floorHeight
        band -1. 1. -10.6 -1. 31.7 49.5 steel
        band -0.982 0.982 -9.8 -2. 35.1 50.4 shell
        band -0.98 0.98 -7.3 -4. 34.9 50.8 teal
        band -1. 1. -2. 0. 32.8 51.3 chalk
        for s in sides do
            let x = s*0.88
            beam b (p x -9.1 50.3) (p x -2.1 51.1) 0.58 steel
            beam b (p x -10. 49.) (p x -14.2 29.) 0.62 steel
            beam b (p (x*0.58) -9.5 50.4) (p (x*0.58) -5.2 51.3) 0.31 ochre
        IndustryMeshes.socket b (p 0. -5.86 50.7) Vec3.unitZ 2.8 steel panes
        // Stufenweise zurückgesetzte Loggien mit durchlaufender Brüstung.
        for i in 0..floors-1 do
            let y = float i*floorHeight
            let d = 36.2+float (i/2)*1.06
            band -0.991 0.991 y (y+3.36) d 49.7 seam
            band -0.996 0.996 y (y+0.58) (d-1.42) 50.31 chalk
            band -0.995 0.995 (y+2.94) (y+3.36) (d-0.1) 50.03 shell
            for j in -2..2 do
                let x = float j*0.318
                let tint = window (floors+13*i+j+4)
                band (x-0.133) (x+0.133) (y+0.84) (y+2.75) (d-0.09) (d+0.08) tint
                band (x-0.134) (x+0.134) (y+1.11) (y+2.56) 49.62 49.83 (window (i+3*j+11))
            band -0.9 0.9 (y+0.55) (y+1.36) (d-1.41) (d-1.28) panes
            band -0.918 0.918 (y+1.36) (y+1.49) (d-1.47) (d-1.23) (if i%3=0 then ochre else shell)
            for s in sides do
                band (0.91*s-0.067) (0.91*s+0.067) y (y+3.36) (d-1.36) 50.26 (if floors%2=0 then teal else shell)
                // Die Stirnseiten bleiben auch an den Höhensprüngen bewohnt.
                for k in 0..2 do
                    let z = d+0.66+float k*2.9
                    band (s*0.968) (s*0.998) (y+0.99) (y+2.62) z (z+2.14) (window (i*3+k))
        let top = 35.1+float ((floors-1)/2)*1.06
        band -1. 1. roof (roof+0.66) top 50.74 teal
        band -0.947 0.947 (roof+0.66) (roof+1.1) (top+0.31) 50.46 chalk
        band -0.65 0.65 (roof+1.04) (roof+1.92) (top+1.4) 47.8 steel
        for j in -2..2 do
            let x = float j*0.248
            band (x-0.113) (x+0.113) (roof+1.91) (roof+2.04) (top+1.6) 47.51 panes
        if floors=9 then
            IndustryMeshes.mast b (v -3.2 (roof+1.92) 44.) 6.7 0.42
            IndustryMeshes.dish b 2.44 (roof+1.92) 44. 2.36)

    let parkPlatform = v 0. -4. -44.
    let private parkDeck = mesh (fun b ->
        // Abgestufter Druckkörper mit Wasseraufbereitung unter der Uferpromenade.
        tower b 0. 0. [|-21.,13.;-18.,24.;-12.4,32.4;-9.,35.2;-7.,35.2|] steel
        cylinder b 0. 0. -12. -10.84 33.7 teal
        cylinder b 0. 0. -10.48 -8.7 35.8 shell
        cylinder b 0. 0. -8.89 -7.04 36.32 teal
        for i in 0..1 do roundFloor b 35. (-7.16+3.5*float i) (i+2) teal
        cylinder b 0. 0. -0.47 0.16 35.83 ochre
        cylinder b 0. 0. 0.11 0.95 35.18 chalk
        for i in 0..11 do
            let a = tau*(float i+0.5)/12.
            let p d y = v (d*sin a) y (d*cos a)
            tube b (p 28.1 -12.) (p 21.3 -20.6) 2.31 12 shell
            tube b (p 23.8 -17.5) (p 22.8 -18.78) 2.42 12 teal
            beam b (p 33. -10.1) (p 11. -22.) 0.57 steel
        IndustryMeshes.socket b (v 0. -20.8 0.) -Vec3.up 8.6 ochre panes
        // Eingelassener Anleger, seitliche Treppenhäuser und Solarpaneele.
        for s in sides do
            let x = s*21.
            let at z y = v x y z
            IndustryMeshes.pipeRun b [|at -23. -13.;at -29. -10.;at -29. -1.;at -26. 0.|] 0.76 steel
            b.Box(v (s*6.2) -4.4 -38.,v 1.51 4.64 5.32,teal)
            b.Box(v (s*6.2) 0.27 -38.,v 1.61 0.364 5.28,shell)
            for z in [-42.;-39.;-36.] do b.Box(v (s*6.2) 0.76 z,v 1.21 0.162 0.19,pearl)
            beam b (v (s*8.) -7.9 -41.) (v (s*17.) -11.2 -24.) 0.83 steel
            beam b (v (s*43.) -7.9 11.) (v (s*55.) -4.4 15.) 0.81 shell
        arrayWing b -4.44 15. 55. 78.
        b.Box(v 0. -4.3 -38.,v 5.45 4.12 5.72,shell)
        b.Box(v 0. -4.2 -40.1,v 5.38 2.91 3.92,steel)
        IndustryMeshes.socket b parkPlatform -Vec3.unitZ 3.52 ochre blue
        for i in 0..8 do
            let x = float (i-4)*0.86
            b.Box(v x 0.136 -39.,v 0.316 0.21 2.81,panes))

    let private parkParts =
        [| yield part parkDeck CivilStations.once
                [|yield! disk 35.6 -11.2 1.4
                  yield! disk 30. -16. -11.2
                  yield! disk 21. -21. -16.
                  yield block 0. -22. 0. 8. 2. 8.
                  yield block 0. -4. -38. 7.7 4.6 6.7
                  for s in sides do yield block (66.5*s) -4.44 15. 11.7 0.54 9.3 |]
           for i in 0..5 do
               let floors = [|9;8;7;6;4;2|].[i]
               let height = float floors*3.34+2.
               let copies =
                   if i=0 then CivilStations.once
                   else sides |> Array.map (fun s -> frame Vec3.zero (s*angle*float i))
               yield part (apartments floors) copies
                         [|block 0. -5.1 41.5 6.98 5.4 9.6
                           block 0. (height*0.5) 43.1 6.94 (height*0.5) 7.2|]
           yield! domes 34. [|frame (v 0. 1. 0.) 0.|] |]

    let private sector = Universe.sectors |> Array.find (fun s -> s.Id="outer-belt")

    /// Dieselbe Platzierung für Stadtverkehr, Sichtprüfung, HUD und Kollision.
    let district =
        CivilStations.placement sector "Wohnviertel »Sonnengärten«" "Hydroponik · Wohnhöfe und Nahverkehr"
            (sector.Outpost.Position+v 200. -800. 0.) 138. (v 0.13 0.68 -1.) buildings
            [|v -31. 1.62 -48.;v 31. 1.62 -48.;v 0. 24.6 56.|]

    let worldPoint local = district.Position+Quat.rotateVec3 district.Rotation local

    let seepark =
        CivilStations.placement sector "Wohnquartier »Seepark«" "Wohnterrassen · Park und Promenade"
            (sector.Outpost.Position+v 100. 500. 800.) 86. (v 0.21 0.82 -1.) parkParts
            [|v -6.2 0.99 -42.;v 6.2 0.99 -42.;v -3.2 38.8 44.|]

    let facilities =
        Universe.sectors |> Array.mapi (fun i s ->
            [| match CivilStations.forSector i with Some station -> yield station | None -> ()
               if s.Id="outer-belt" then
                   yield district
                   yield seepark
               elif s.Id="slag-refinery" then
                   yield Kupferblock.site
                   yield OfenHabitats.taukranz
                   yield OfenHabitats.glockengrund
                   for work in OfenSites.all do yield work.Site
               elif s.Id="frontier-drift" then
                   yield! EchoSites.all
               elif s.Id="kepler-yard" then
                   yield! KeplerSites.all
               elif s.Id="aether-relay" then
                   yield! ThetaSites.all
                   yield! ThetaSignals.all
                   yield! ThetaFields.all
               elif s.Id="morgenlicht-bastion" then
                   yield! HerrfortSites.all
               elif s.Id="kaltstrom" then
                   yield! EissenSites.all
                   yield! EissenWorks.all
                   yield! EissenIce.all
               elif i = RimSites.dortmond then
                   yield! RimSites.salvage
                   yield! DortmondYard.all
                   yield! DortmondSites.all
                   yield! DortmondTransfer.all
                   yield! DortmondRefuge.all
               elif i = RimSites.bielefehlt then
                   yield! RimSites.pilotage
                   yield! BielefehltHarbor.all
                   yield! BielefehltSites.all
                   yield! VeilLife.all
                   yield! VeilSpace.all
               elif s.Id="nordermuend" then
                   yield! NordermuendHabitats.all
                   yield! NordermuendSites.all
               elif s.Id="muensterwall" then
                   yield! MuensterwallHabitats.all
                   yield! MuensterwallSites.all |])

    let inSector i = if i>=0 && i<facilities.Length then facilities.[i] else [||]

    // Geländemodelle teilen sich Sichtprüfung und Kollision mit den Bauwerken.
    // Sie erscheinen weder als Station im HUD noch als Vermessungsauftrag.
    let scenery =
        facilities |> Array.mapi (fun i sites ->
            if i = OfenTerrain.sector then Array.append sites OfenTerrain.all else sites)
