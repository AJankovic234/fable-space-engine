namespace SpaceEngine

/// AETHER-Einsatzflotte. Alle Aufbauten, Decks und Düsen liegen in Metern, Bug -Z.
[<RequireQualifiedAccess>]
module AetherFleetMeshes =
    open AetherLivery
    let private v x y z = Vec3(x,y,z)
    let private sides = [|-1.;1.|]
    let private pair x y z = sides |> Array.map (fun s -> v (s*x) y z)
    let private engines x y z r = pair x y z |> Array.map (fun p -> p,r)
    let private rib = ProceduralMeshes.hullSection
    let private beam = ProceduralMeshes.beam
    let private shell = AetherTrafficMeshes.shell
    let private shield = AetherTrafficMeshes.fleetShield
    let private ice = MeshColor.glow 0.60 0.84 1.0 0.85
    let private core = MeshColor.glow 0.89 0.66 1.0 1.0

    // Ein Fenster bleibt auf dem Dreadnought so hoch wie auf der Fregatte.
    // Die Scheiben liegen direkt auf dem schrägen Gürtel, ohne einzelne Kästen.
    let private windows (b: MeshBuilder) (a: Vec3[]) (c: Vec3[]) face =
        let span = c.[face].Z - a.[face].Z
        let height = min (abs (a.[face].Y-a.[face+1].Y)) (abs (c.[face].Y-c.[face+1].Y))
        let count = int (span/3.6)
        if count >= 4 && height > 2.2 then
            let side = if face = 2 then 1. else -1.
            let at t dy =
                let p = Vec3.lerp a.[face] c.[face] t
                let q = Vec3.lerp a.[face+1] c.[face+1] t
                (p+q)*0.5 + v (0.075*side) dy 0.
            let rows = min 3 (1 + int ((height-2.)/3.8))
            for row in 0..rows-1 do
                let y = (float row - 0.5*float (rows-1))*3.35
                for j in 0..count-1 do
                    if (j+row*2)%7 < 5 then
                        let l,r = (float j+0.23)/float count,(float j+0.77)/float count
                        let color = if (j*3+row)%7 < 2 then steel else ice
                        b.PolygonOutward([|at l (y-0.37);at r (y-0.37);at r (y+0.37);at l (y+0.37)|],
                                         at l y - Vec3.unitX*side,color)

    // Lack und eingelassene Leisten auf den geneigten Decks. Die beiden Außenfelder
    // folgen der Verjüngung des Bugs und halten die Mittellinie für Aufbauten frei.
    let private deckInlays (b: MeshBuilder) (a: Vec3[]) (c: Vec3[]) depth =
        let run = c.[0]-a.[0]
        let normal = Vec3.normalize (v 0. run.Z -run.Y)
        let at t u =
            Vec3.lerp (Vec3.lerp a.[0] a.[1] u) (Vec3.lerp c.[0] c.[1] u) t
            + normal*(depth+0.032)
        let inside = at 0.5 0.5 - normal
        let wide = Vec3.distance a.[0] a.[1] > 14. && Vec3.distance c.[0] c.[1] > 14.
        for s in sides do
            let p t u = at t (0.5 + s*u)
            let paint color corners = b.PolygonOutward(corners,inside,color)
            paint slate [|p 0.08 0.44;p 0.28 0.28;p 0.70 0.28;p 0.92 0.44|]
            paint titanium [|p 0.11 0.46;p 0.24 0.43;p 0.78 0.43;p 0.89 0.46|]
            if wide then
                paint seam [|p 0.29 0.268;p 0.315 0.238;p 0.68 0.238;p 0.71 0.268|]
                for t in [0.76;0.82] do
                    paint steel [|p t 0.24;p (t+0.03) 0.24;p (t+0.10) 0.36;p (t+0.07) 0.36|]

    /// Dunkler Kiel, abgesetzte Schulterplatten, durchgehender Gürtel.
    /// Die markierte Sektion trägt die karminrote Bugbinde.
    let private armour b band (ribs: Vec3[][]) =
        shell b ribs slate seam seam seam
        for i in 1..ribs.Length-1 do
            let a,c = ribs.[i-1],ribs.[i]
            let span = c.[0].Z-a.[0].Z
            let d = min 0.52 (span*0.037)
            let skin = AetherTrafficMeshes.panel b a c
            let top = if i%3=1 then slate else plate
            for face in [0;1;7] do
                let color = if face = 0 then top elif i%3=2 then plate else titanium
                if i = band then
                    skin face 0.01 0.095 0.01 0.99 d gold steel
                    skin face 0.11 0.87 0.01 0.99 d red seam
                    skin face 0.89 0.99 0.01 0.99 d gold steel
                else
                    skin face 0.01 0.99 0.01 0.99 d color steel
            if i<>band && span>=10. then deckInlays b a c d
            for face in [2;6] do
                windows b a c face
                if span > 9. then
                    let u = if face=2 then 0.82 else 0.05
                    skin face 0.06 0.94 u (u+0.13) d plate steel
                    if span>22. && i%2=0 then
                        let u = if face=2 then 0.055 else 0.88
                        skin face 0.12 0.38 u (u+0.064) (d*0.6) guide seam
            if span > 12. then
                skin 4 0.03 0.97 0.15 0.85 d slate steel
                for face in [3;5] do skin face 0.03 0.97 0.08 0.92 d plate slate

    let private body b band x profile =
        armour b band (profile |> Array.map (fun (z,w,lo,hi) -> rib x z w lo hi))

    let private grille (b: MeshBuilder) x y z w length =
        b.Box(v x y z,v w 0.17 length,seam)
        let n = max 3 (int (length*1.25))
        for i in 0..n-1 do
            let dz = length*((2.*float i+1.)/float n-1.)
            b.Box(v x (y+0.23) (z+dz),v (w*0.88) 0.18 (0.51*length/float n),steel)

    let private barrel (b: MeshBuilder) x y z length r =
        let tube t size = ProceduralMeshes.ring(8,x,y,z-length*t,r*size,r*size)
        b.Loft([|tube 0. 1.24; tube 0.4 1.12; tube 0.46 0.69; tube 1. 0.63|],true,false,steel)
        b.Loft([|tube 0.78 0.77; tube 0.96 0.9; tube 1. 0.82|],true,true,slate)
        b.PolygonOutward(tube 1.004 0.54,v x y z,seam)

    let private turret (b: MeshBuilder) x y z k triple =
        let k = k * ShipHardpoints.fleetTurretScale
        let p dx h dz = v (x+dx*k) (y+h*k) (z+dz*k)
        let level h r = ProceduralMeshes.ring(10,0.,0.,h,r,r) |> Array.map (fun a -> p a.X h a.Y)
        b.Loft([|level -0.75 4.1; level 0.8 3.8;level 1.2 3.1|],true,true,seam)
        let cap dz w lo hi = rib x (z+dz*k) (w*k) (y+lo*k) (y+hi*k)
        shell b [|cap -3.4 2.8 0.9 2.9;cap -0.8 3.9 0.8 4.;cap 3.5 3.1 1. 3.5|] plate titanium slate steel
        for s in sides do
            let at dx dz = p (s*dx) (4.02-(dz+0.8)*0.5/4.3) dz
            b.PolygonOutward([|at 0.35 -0.65;at 1.36 -0.65;at 0.92 2.5;at 0.35 1.3|],p 0. 2. 0.,red)
            beam b (p (s*3.86) 2. -0.8) (p (s*3.58) 2. 0.72) (0.11*k) guide
        for dx in (if triple then [-1.76;0.;1.76] else [-1.18;1.18]) do
            barrel b (x+dx*k) (y+1.94*k) (z-3.*k) (8.5*k) (0.64*k)

    // Nach vorn auskragende Brücke mit zurückgesetztem Fensterband und gepaarten Antennen.
    let private bridge (b: MeshBuilder) x y z k =
        let p dx h dz = v (x+dx*k) (y+h*k) (z+dz*k)
        let deck h w l dz =
            [|-0.68,-1.;0.68,-1.;1.,-0.45;0.81,0.65;0.44,1.;-0.44,1.;-0.81,0.65;-1.,-0.45|]
            |> Array.map (fun (a,c) -> p (a*w) h (dz+c*l))
        b.Loft([|deck -1. 6. 8. 1.;deck 2. 4.5 5.5 1.;deck 5.6 3.2 4. 2.|],true,true,slate)
        b.Loft([|deck 3.5 4.4 5. 1.;deck 5.4 8. 5.5 0.|],true,true,plate)
        b.Loft([|deck 5.4 7.3 5. 0.;deck 6.7 7.9 5.5 0.|],false,false,glass)
        b.Loft([|deck 5.9 7.65 5.35 0.;deck 6.22 7.8 5.45 0.|],false,false,violet)
        b.Loft([|deck 6.7 8.45 6. 0.;deck 6.92 8.05 5.8 0.|],true,false,titanium)
        b.Loft([|deck 6.92 8.05 5.8 0.;deck 7.55 6. 4.5 0.|],false,true,plate)
        b.Loft([|deck 7.5 3. 3. 1.;deck 8.6 2. 2.5 1.5|],true,true,steel)
        for s in sides do
            beam b (p (s*2.) 7.4 2.) (p (s*3.1) 11. 3.) (0.48*k) slate
            beam b (p (s*3.1) 11. 3.) (p (s*3.1) 13. 3.) (0.12*k) gold
            beam b (p (s*2.7) 9.8 2.6) (p (s*5.4) 9.8 3.5) (0.22*k) plate

    let private optic (b: MeshBuilder) x y z r =
        let ring dz size = ProceduralMeshes.ring(16,x,y,z+dz*r,r*size,r*size)
        b.Loft([|ring 2. 1.24; ring 0.24 1.18; ring 0. 1.|],true,true,steel)
        b.Loft([|ring 0. 0.94; ring -0.04 0.90|],false,true,gold)
        b.Loft([|ring -0.04 0.83; ring -0.09 0.8|],false,true,seam)
        b.Loft([|ring -0.1 0.65; ring -0.23 0.53|],false,true,violet)
        b.PolygonOutward(ring -0.24 0.30,v x y z,core)

    let private finish (b: MeshBuilder) (drives: (Vec3*float)[]) lights =
        for socket,r in drives do
            let ring d w = ProceduralMeshes.ring(12,socket.X,socket.Y,socket.Z+d*r,w*r,w*r)
            b.Loft([|ring -2.55 1.08;ring -1.55 1.16;ring -1.05 0.89|],true,true,slate)
            b.Loft([|ring -1.43 1.14;ring -1.32 1.08|],false,false,red)
            AetherTrafficMeshes.driveWith core violet b socket r
            // Sechs einzeln gefasste Kühlbacken mit freiem Blick in den Düsenhals.
            let root,lip,radial = ring -1.95 1.08,ring -0.5 0.92,ring 0. 1.
            for i in 0..2..10 do
                let normal = Vec3.normalize (radial.[i]+radial.[i+1]-socket*2.)
                ProceduralMeshes.armorPanel b [|root.[i];root.[i+1];lip.[i+1];lip.[i]|] normal
                                              (0.15*r) (if i%4=0 then plate else steel) seam
            let throat = ring -0.49 0.36
            b.PolygonOutward(throat,socket-Vec3.unitZ*r,ice)
        for lamp in lights do
            b.Box(lamp,v 0.32 0.28 0.72,violet)
        b.Build()

    /// Gepanzerter Kiel mit versenkter Wartungsgasse, Querträgern und Lichtschienen.
    let private keel (b: MeshBuilder) x y z w depth length =
        let p dx dy dz = v (x+dx*w) (y+dy*depth) (z+dz*length)
        let section dz width low = rib x (z+dz*length) (w*width) (y+depth*low) (y+depth*0.68)
        shell b [|section -0.50 0.32 -0.05;section -0.31 0.92 -0.92;section 0.19 1. -1.
                  section 0.39 0.87 -0.84;section 0.50 0.42 -0.13|] slate steel slate seam
        for s in sides do
            let edge dz offset low = rib (x+s*offset*w) (z+dz*length) (0.24*w) (y-low*depth) y
            shell b [|edge -0.33 0.49 0.63;edge -0.19 0.65 1.17;edge 0.24 0.65 1.17
                      edge 0.33 0.47 0.71|] slate plate plate titanium
            beam b (p (s*0.39) -1.04 -0.19) (p (s*0.39) -1.04 0.23) (w*0.033) violet
            beam b (p (s*0.48) -0.63 -0.33) (p (s*0.65) -1.18 -0.19) (w*0.039) gold
        for i in -3..3 do
            let dz = float i*0.05
            beam b (p -0.31 -0.99 dz) (p 0.31 -0.99 dz) (min (w*0.065) (length*0.015)) steel

    /// Freiliegende Kühlflächen. Beide Seiten der auskragenden Lamellen bleiben sichtbar.
    let private radiator (b: MeshBuilder) (root: Vec3) span rise sweep chord =
        let p t u = root + v (span*t) (rise*t) (sweep*t+chord*u*(1.-0.57*t))
        let normal = Vec3.normalize (v (-rise/span) 1. 0.)
        let h = min (abs span*0.06) (chord*0.042)
        let strip a c width paint =
            b.Slab([|p 0. a;p 1. a;p 1. c;p 0. c|],[|width;width*0.53;width*0.53;width|],normal,paint)
        strip 0. 1. h seam
        strip 0. 0.12 (h*1.35) titanium
        strip 0.86 1. (h*1.35) red
        for i in 0..5 do
            let u = 0.17+float i*0.115
            strip u (u+0.053) (h*1.16) steel
        beam b (p 1. 0.) (p 1. 1.) (h*0.68) gold
        beam b (p 1. 0.18) (p 1. 0.7) (h*0.75) violet

    /// Ein aufgesetzter Seitenschacht, dessen hintere Hälfte das Wappen trägt.
    let private broadside (b: MeshBuilder) s x y z h length =
        let p dx dy dz = v (s*(x+dx*h)) (y+dy*h) (z+dz*length)
        let ribAt dz width =
            rib (s*(x-0.44*h)) (z+dz*length) (width*h) (y-h) (y+h)
        shell b [|ribAt -0.5 0.23;ribAt -0.34 0.85;ribAt 0.36 0.85;ribAt 0.50 0.22|] plate titanium seam slate
        for i in 0..4 do
            let d = float i*0.073-0.32
            beam b (p 0.42 -0.47 d) (p 0.42 0.48 (d+0.034)) (h*0.08) steel
        beam b (p 0.43 0.54 -0.32) (p 0.43 0.54 0.05) (h*0.047) violet
        shield b (p 0.42 0. 0.2) (Vec3.unitZ*(-s*h*0.81)) (Vec3.unitY*(h*0.7)) (Vec3.unitX*s)

    /// Smilodon. Die beiden langen Zähne schützen die freiliegende Strahlführung.
    let smilodonDrives =
        Array.concat [engines 22. -3. 316. 16.;engines 60. -5. 272. 12.;engines 92. 1. 209. 9.]
    let smilodonLights = pair 146. -14. 190.
    let smilodon () =
        let b = MeshBuilder()
        body b 0 0. [|-142.,19.,-12.,7.;-76.,48.,-21.,13.;-14.,63.,-29.,21.
                      62.,81.,-33.,30.;140.,86.,-33.,30.;194.,77.,-29.,25.;248.,71.,-23.,21.|]
        keel b 0. -30. 71. 34. 19. 268.
        shield b (v 0. -31.10 173.) (Vec3.unitX*14.) (v 0. -1.26 -17.) (Vec3.normalize (v 0. -1. 0.074))
        for s in sides do
            let p x y z = v (s*x) y z
            shell b [|rib (s*22.) 227. 23. -24. 20.;rib (s*22.) 268. 21. -23. 20.
                      rib (s*22.) 289. 19. -20. 16.|] plate titanium seam slate
            grille b (s*22.) 20. 257. 8. 9.
            radiator b (p 102. -5. 115.) (s*44.) -9. 61. 62.
            broadside b s 116. 0. 88. 12. 78.
            keel b (s*89.) -18. 89. 13. 9. 118.
            // Schmale Spitzen vor den innenliegenden violetten Führungsschienen.
            shell b [|rib (s*17.) -320. 2.4 -3. -0.5;rib (s*24.) -267. 6.2 -7.2 1.3|] gold plate seam steel
            beam b (p 15. -2. -314.) (p 18. -2. -248.) 1.1 violet
            armour b 3 [|rib (s*24.) -268. 6. -7. 1.;rib (s*29.) -220. 12. -11. 5.
                         rib (s*33.) -187. 16. -14. 8.;rib (s*36.) -165. 18. -16. 11.
                         rib (s*43.) -107. 24. -19. 17.;rib (s*51.) -41. 28. -21. 17.
                         rib (s*60.) 21. 29. -24. 19.;rib (s*64.) 56. 24. -21. 18.|]
            // Innenschienen, seitliche Panzerburgen und zwei gestaffelte Batterien.
            beam b (p 18. -2. -248.) (p 19. -2. -132.) 1.4 violet
            beam b (p 24. 0.4 -266.) (p 29. 5.35 -220.) 1.0 gold
            body b 2 (s*89.) [|-34.,4.,-7.,3.;20.,17.,-17.,16.;37.,21.,-18.,20.
                               92.,27.,-20.,20.;143.,25.,-19.,20.;191.,15.,-12.,13.|]
            turret b (s*43.) 17.4 -99. 2.65 true
            body b 0 (s*55.) [|-75.,9.,14.,18.;-63.,16.,14.,26.;-31.,16.,14.,26.;-11.,10.,14.,19.|]
            turret b (s*55.) 26.55 -48. 2.95 true
            turret b (s*89.) 20.4 54. 2.45 false
            turret b (s*90.) 20.4 115. 2.75 false
            shield b (p 89. 20.55 83.) (Vec3.unitX*11.) (-Vec3.unitZ*13.) Vec3.up
            grille b (s*44.) 30.55 114. 7. 14.
            // Leitrippen mit freier Hinterkante über den äußeren Triebwerken.
            b.Slab([|p 78. 13. 126.;p 101. 45. 184.;p 103. 45. 197.;p 82. 10. 184.|],
                   [|4.;1.1;1.1;4.|],Vec3.unitX,slate)
            beam b (p 78. 13. 126.) (p 101. 45. 184.) 1.45 gold
            beam b (p 101. 45. 184.) (p 103. 45. 197.) 1.15 violet
        body b 0 0. [|-82.,16.,3.,24.;-21.,30.,10.,37.;42.,39.,16.,44.
                      96.,36.,20.,44.;155.,29.,17.,37.;170.,25.,16.,31.;202.,22.,14.,31.;207.,21.,13.,25.|]
        optic b 0. 11. -114. 17.
        turret b 0. 39. -8. 3.45 true
        body b 1 0. [|24.,13.,38.,48.;40.,23.,39.,53.;78.,24.,39.,53.;111.,13.,38.,43.|]
        bridge b 0. 53. 60. 2.65
        for s in sides do
            // Gespreizte Kommandokrone mit zwei frei stehenden Sensormasten.
            let p x y z = v (s*x) y z
            b.Slab([|p 19. 40. 81.;p 31. 99. 105.;p 31. 99. 114.;p 19. 39. 132.|],
                   [|7.;2.;2.;7.|],Vec3.unitX,slate)
            beam b (p 19. 40. 81.) (p 31. 99. 105.) 1.8 titanium
            beam b (p 31. 99. 105.) (p 31. 99. 114.) 2.2 gold
            beam b (p 31. 100. 110.) (p 31. 114. 110.) 0.71 steel
            beam b (p 31. 114. 110.) (p 31. 117. 110.) 0.8 violet
            for h in [60.;68.;76.] do
                let x = 26. + (h-40.)*0.12
                beam b (p x h (90.+(h-50.)*0.4)) (p x h (125.-(h-50.)*0.3)) 1.5 red
            grille b (s*10.) 31.55 186. 5.5 13.
        finish b smilodonDrives smilodonLights

    // Die lichte Öffnung reicht von den Schienen bis zum Sturz. Die Bucht ist
    // tief genug für eine Margay quer zur Flugrichtung des Trägers.
    let private hangar (b: MeshBuilder) s z =
        let p x y dz = v (s*x) y (z+dz)
        b.Box(p 41.8 0. 0.,v 1. 9. 19.,seam)
        b.Box(p 55. -8.5 0.,v 17. 1. 19.,steel)
        b.Box(p 51. 8.5 0.,v 11. 1. 19.,seam)
        for t in sides do
            b.Box(p 51. 0. (t*17.5),v 11. 8. 1.5,slate)
            b.Box(p 62. 0. (t*16.),v 0.36 7.6 0.42,violet)
            b.Box(p 57. -7.42 (t*11.),v 14.5 0.1 0.35,ice)
            for i in 0..3 do
                b.Box(p (63.+float i*2.35) -7.37 (t*14.),v 0.59 0.14 1.4,gold)
        b.Box(p 62. 7.3 0.,v 0.34 0.34 16.3,core)
        b.Box(p 42.95 1. 0.,v 0.24 0.45 13.,violet)
        for i in -2..2 do
            let d = float i*5.8
            b.Box(p 43. -0.5 d,v 0.38 6.7 0.32,steel)
            b.Box(p 55. 7.25 d,v 4.5 0.26 0.24,ice)
        for i in 0..2 do
            let dx = 49.+float i*7.
            for t in sides do beam b (p dx -7.34 (t*3.1)) (p (dx+2.7) -7.34 0.) 0.18 titanium
        body b 0 (s*51.) [|z-18.9,10.,8.,12.;z-13.,14.,8.,18.;z+18.9,13.,8.,16.|]

    // Zwei fest verzurrte Reservejäger. Gleiche Geometrie und Größe wie im Flug,
    // aber Bestandteil des Trägers, ohne zusätzliche Kontakte oder Triebwerksfeuer.
    let private flightLine (b: MeshBuilder) =
        let fighter = AetherWingMeshes.ocelot()
        let data = fighter.Vertices
        let triple i = v (float data.[i]) (float data.[i+1]) (float data.[i+2])
        for s in sides do
            let apron = v (s*28.) 14.6 -57.
            b.Box(apron,v 7. 0.35 13.,seam)
            for t in sides do
                b.Box(apron+v (t*6.) 0.38 0.,v 0.14 0.04 12.,gold)
                b.Box(apron+v (t*1.6) 0.75 2.,v 0.4 0.42 1.5,steel)
            b.Box(apron+v 0. 0.72 -2.5,v 0.3 0.42 0.7,steel)
            let offset = apron + v 0. 1.28 0.
            for j in 0..fighter.Indices.length-1 do
                let i = int fighter.Indices.[j]*10
                b.Vertex(offset+triple i,triple (i+3),
                         {R=float data.[i+6];G=float data.[i+7];B=float data.[i+8];Emissive=float data.[i+9]})

    let jaguarDrives = Array.append (engines 16. -1. 234. 12.) (engines 48. 0. 188. 9.)
    let jaguarLights = pair 91. 5. 142.
    let jaguar () =
        let b = MeshBuilder()
        body b 0 0. [|-214.,18.,-7.,8.;-167.,27.,-10.,8.;-112.,34.,-16.,9.;-62.,42.,-18.,9.
                      60.,42.,-18.,9.;114.,45.,-19.,9.;164.,36.,-15.,8.;212.,32.,-14.,8.|]
        keel b 0. -17. 5. 18. 12. 236.
        for s in sides do
            body b 3 (s*28.) [|-230.,5.,-4.,4.;-185.,8.,-6.,6.;-150.,10.,-9.,11.;-135.,11.,-12.,13.
                               -85.,15.,-14.,14.;-55.,15.,-15.,14.;65.,15.,-15.,14.;142.,12.,-14.,12.|]
            body b 2 (s*50.) [|57.,6.,-9.,6.;80.,18.,-14.,15.;94.,20.,-15.,16.;116.,18.,-14.,15.;171.,13.,-11.,11.|]
            radiator b (v (s*59.) 1. 112.) (s*32.) 4. 26. 37.
            broadside b s 69. 0. 93. 9. 42.
            optic b (s*28.) 0. -230. 2.2
            // Strebewerk unter den drei überhängenden Startbuchten.
            for z in [-56.;-19.;19.;56.] do
                beam b (v (s*28.) -17. z) (v (s*68.) -8.7 z) 1.35 steel
                beam b (v (s*50.) -12. z) (v (s*50.) -8.7 z) 1.1 gold
            keel b (s*28.) -13. -127. 7. 5. 73.
            for z in [-38.;0.;38.] do hangar b s z
            turret b (s*28.) 14. -94. 1.95 false
            turret b (s*51.) 15.8 108. 1.68 false
            grille b (s*27.) 14.6 16. 4.5 11.
            shield b (v (s*28.) 14.57 -26.) (Vec3.unitX*8.) (-Vec3.unitZ*10.) Vec3.up
        // Freies Flugdeck zwischen den Schulterträgern, Kommandoturm an Steuerbord.
        flightLine b
        b.Box(v 0. 9. 0.,v 17. 1. 213.,slate)
        for s in sides do
            b.Box(v (s*14.5) 10.08 0.,v 0.25 0.1 212.,gold)
            b.Box(v (s*10.8) 10.04 0.,v 0.36 0.07 211.,seam)
            for i in -14..14 do
                b.Box(v (s*12.) 10.08 (float i*14.),v 0.27 0.1 1.9,ice)
            for i in 0..3 do
                beam b (v 0. 10.1 (159.+float i*9.)) (v (s*9.) 10.1 (165.+float i*9.)) 0.64 titanium
                b.Box(v (s*(2.+float i*2.7)) 10.1 -200.,v 0.66 0.12 8.,titanium)
        for i in -13..10 do b.Box(v 0. 10.08 (float i*14.),v 0.34 0.1 4.,titanium)
        body b 1 35. [|42.,7.,11.,18.;53.,11.,10.,24.;87.,15.,10.,25.;107.,9.,10.,18.|]
        bridge b 35. 25. 71. 1.7
        beam b (v 39. 23. 88.) (v 39. 53. 88.) 0.84 steel
        for y in [42.;48.] do beam b (v 33. y 88.) (v 45. y 88.) 0.62 plate
        finish b jaguarDrives jaguarLights

    let pantherDrives = Array.append (engines 15. 0. 153. 11.) (engines 47. -1. 113. 7.)
    let pantherLights = pair 82. 15. 111.
    let panther () =
        let b = MeshBuilder()
        body b 4 0. [|-157.,1.4,-3.,-1.;-135.,3.,-4.,1.;-108.,11.,-8.,6.;-96.,14.,-10.,8.;-83.,17.,-11.,9.
                      -46.,24.,-13.,9.;-32.,27.,-15.,16.;4.,34.,-18.,16.;37.,43.,-19.,19.
                      81.,42.,-17.,19.;113.,34.,-14.,12.;134.,29.,-13.,12.|]
        // Der untere Geschützstand setzt sich nach hinten als schmale Panzerflosse fort.
        shell b [|rib 0. -51. 6. -14. -9.;rib 0. 1. 12. -26. -12.
                  rib 0. 62. 10. -31. -13.;rib 0. 100. 4. -21. -9.|] steel plate slate titanium
        shield b (v 0. -28.64 33.) (Vec3.unitX*6.) (v 0. 0.66 -8.) (Vec3.normalize (v 0. -1. -0.082))
        for s in sides do
            let p x y z = v (s*x) y z
            // Schräge Wärmetauscher hinter den Flankentürmen und Zwillingslafette am Kiel.
            radiator b (p 51. 3. 71.) (s*31.) 12. 35. 30.
            broadside b s 65. 0. 61. 7. 36.
            shell b [|rib (s*9.) -86. 2.5 -13. -8.;rib (s*11.) -59. 5. -18. -7.
                      rib (s*12.) -14. 6. -19. -8.|] steel slate plate titanium
            barrel b (s*9.) -11. -81. 24. 1.72
            beam b (p 7. -25.8 1.) (p 6. -30.8 62.) 0.76 gold
            grille b (s*14.) 12.55 123. 5. 7.
            armour b 0 [|rib (s*17.) -87. 1.6 -6. -2.;rib (s*28.) -31. 6. -11. 4.
                         rib (s*37.) 19. 10. -12. 9.;rib (s*46.) 67. 12. -11. 9.|]
            body b 2 (s*48.) [|-6.,2.,-3.,3.;35.,14.,-11.,12.;47.,17.,-12.,13.
                               65.,18.,-12.,13.;100.,11.,-10.,9.|]
            turret b (s*49.) 13.45 57. 1.95 false
            grille b (s*20.) 19.5 65. 4.5 9.
            beam b (p 3. 0. -132.) (p 11. 5. -108.) 0.78 gold
        turret b 0. 9.55 -63. 2.55 true
        turret b 0. 16.5 -15. 3.28 true
        shield b (v 0. 17.92 17.) (Vec3.unitX*8.) (v 0. -0.91 -10.) (Vec3.normalize (v 0. 1. -0.091))
        bridge b 0. 19.5 53. 1.74
        finish b pantherDrives pantherLights

    let cougarDrives = Array.append (engines 10. 0. 112. 8.) (engines 33. 0. 79. 6.)
    let cougarLights = pair 45. 1. 45.
    let cougar () =
        let b = MeshBuilder()
        body b 2 0. [|-107.,9.,-7.,5.;-87.,15.,-10.,10.;-76.,16.,-11.,12.;-61.,18.,-13.,12.
                      6.,20.,-13.,12.;34.,24.,-16.,16.;58.,24.,-16.,16.;83.,21.,-12.,10.;98.,19.,-11.,10.|]
        keel b 0. -14. 29. 15. 12. 90.
        for s in sides do
            broadside b s 44. 0. 37. 7. 29.
            // An den unteren Magazinklappen zeigen die gelben Sperrbügel zur Raketenachse.
            for z in [-56.;-39.;-22.;-5.] do
                let p x y dz = v (s*x) y (z+dz)
                b.Box(p 21. -13.5 1.,v 5. 1.1 4.7,slate)
                b.Box(p 21. -14.6 1.,v 3.8 0.2 3.6,red)
                for d in [-1.;1.] do
                    beam b (p (21.+d*3.) -14.98 2.5) (p 21. -14.98 -0.5) 0.28 gold
            radiator b (v (s*16.) 4. 67.) (s*9.) 17. 12. 29.
            body b 0 (s*32.) [|5.,4.,-6.,4.;23.,12.,-12.,11.;45.,13.,-11.,11.;68.,9.,-9.,8.|]
            // Seitliche Magazine hängen tiefer als die Rückenbatterie.
            for z in [-56.;-39.;-22.;-5.] do
                body b 0 (s*21.) [|z-8.,4.,-7.,5.;z-4.,8.,-13.,9.;z+7.,8.,-13.,9.|]
                grille b (s*21.) 9.4 (z+1.5) 3.8 4.
            shield b (v (s*32.) 11.55 34.) (Vec3.unitX*6.) (-Vec3.unitZ*8.) Vec3.up
        // Zwei Batterien aus je acht gepanzerten Vertikalstartern.
        b.Box(v 0. 12. -28.,v 11. 1. 33.,seam)
        for x in [-5.2;5.2] do
            for i in 0..7 do
                let z = -56. + float i*8.
                let rim h r = ProceduralMeshes.ring(8,x,z,h,r,r) |> Array.map (fun p -> v p.X p.Z p.Y)
                b.Loft([|rim 12.9 3.94;rim 14.5 3.44;rim 14.8 2.92|],false,true,steel)
                b.Loft([|rim 14.82 2.64;rim 15.1 2.32|],false,true,red)
                b.Box(v x 15.18 z,v 1.6 0.12 0.22,gold)
        optic b 0. -1. -109. 4.2
        bridge b 0. 16.5 45. 1.48
        finish b cougarDrives cougarLights

    let luchsDrives = engines 11. 0. 68. 6.8
    let luchsLights = pair 23. 0. 35.
    let luchs () =
        let b = MeshBuilder()
        body b 2 0. [|-80.,2.,-3.,0.;-55.,6.,-6.,3.;-48.,8.,-6.,4.;-24.,11.,-7.,6.
                      0.,15.,-8.,8.;26.,15.,-8.,8.;48.,9.,-6.,6.|]
        shell b [|rib 0. -33. 1.3 -8. -4.;rib 0. -7. 4. -11. -5.
                  rib 0. 26. 4. -11. -6.;rib 0. 39. 2. -7. -3.|] steel slate plate seam
        for z in [-3.;3.;9.;15.;21.] do b.Box(v 0. -11. z,v 2.4 0.16 0.44,steel)
        for s in sides do
            // Doppeltes Leitwerk und seitlich offene Rohre vor der Torpedokammer.
            let p x y z = v (s*x) y z
            radiator b (p 15. 6. 30.) (s*9.) 13. 13. 22.
            broadside b s 22.7 0. 33. 4.2 18.
            beam b (p 3. -2. -51.) (p 2. -2. -78.) 0.52 gold
            body b 0 (s*12.) [|8.,3.,-4.,4.;24.,10.,-7.,8.;35.,11.,-8.,9.;43.,10.,-8.,8.;56.,9.,-8.,8.|]
            // Gepaarte Torpedorohre vor den achtern auseinanderlaufenden Gondeln.
            body b 0 (s*13.) [|-33.,3.,-6.,1.;-21.,5.,-7.,3.;4.,5.,-7.,3.;16.,3.,-5.,2.|]
            for y in [-4.;-0.8] do
                let tube z r = ProceduralMeshes.ring(10,s*13.,y,z,r,r)
                b.Loft([|tube -43. 1.46;tube -39. 1.52;tube -32. 1.27|],true,true,steel)
                optic b (s*13.) y -43.3 1.21
            grille b (s*12.) 8.5 50. 3.4 4.5
        turret b 0. 5.6 -32. 1.29 false
        turret b 0. 7.7 -10. 1.53 false
        bridge b 0. 8.4 16. 0.98
        shield b (v 0. 8.55 4.) (Vec3.unitX*3.5) (-Vec3.unitZ*4.) Vec3.up
        finish b luchsDrives luchsLights

    let gepardDrives = engines 6. 0. 43. 4.
    let gepardLights = pair 26. 0. 19.
    let gepard () =
        let b = MeshBuilder()
        body b 2 0. [|-47.,1.4,-1.,0.; -34.,4.,-2.,1.;-29.,5.,-3.,2.;-9.,9.,-4.,4.
                      9.,12.,-5.,5.;26.,12.,-5.,5.;36.,10.,-4.,4.|]
        shell b [|rib 0. -5. 2. -6. -3.;rib 0. 10. 4. -7.6 -3.;rib 0. 26. 2. -5. -3.|] slate steel plate seam
        optic b 0. -4.7 -7. 2.3
        for s in sides do
            radiator b (v (s*19.) -1. 9.) (s*10.) -6. 8. 14.
            armour b 0 [|rib (s*7.) -11. 1. -1. 1.;rib (s*15.) 9. 7. -2. 2.
                         rib (s*18.) 19. 8. -1.8 1.8;rib (s*17.) 24. 3. -1. 1.|]
            body b 0 (s*20.) [|-3.,0.9,-1.,1.;12.,2.2,-2.5,2.5;24.,1.6,-2.,2.|]
            beam b (v (s*20.) 0. -3.) (v (s*20.) 0. -16.) 0.33 steel
            beam b (v (s*20.) 0. -16.) (v (s*20.) 0. -18.) 0.36 violet
        turret b 0. 3.3 -17. 0.77 false
        // Offener Spiegel mit konkaven Facetten, Außenring und freiem Empfänger.
        beam b (v 0. 4. 17.) (v 0. 12. 17.) 1.4 steel
        let dish z r =
            ProceduralMeshes.ring(20,0.,0.,z,r,r*0.68)
            |> Array.map (fun p -> v p.X (13.+p.Y) (17.+p.Z+0.54*p.Y))
        let lip,mid,hub = dish -3. 11.,dish -0.5 6.,dish 0.4 1.65
        b.Loft([|lip;mid;hub|],false,true,slate)
        let back = v 0. 12. 19.7
        beam b (v 0. 13. 17.) back 1.16 steel
        for i in 0..19 do
            let j = (i+1)%20
            let color = if i%5=0 then steel else plate
            let behind = v 0. 5. 33.
            b.PolygonOutward([|lip.[i];lip.[j];mid.[j];mid.[i]|],behind,color)
            b.PolygonOutward([|mid.[i];mid.[j];hub.[j];hub.[i]|],behind,slate)
            beam b lip.[i] lip.[j] 0.29 titanium
            if i%2=0 then beam b lip.[i] back 0.15 plate
            if i%5=0 then beam b lip.[i] (v 0. 17. 8.) 0.13 gold
        optic b 0. 17. 6.8 1.28
        finish b gepardDrives gepardLights

    let servalDrives = engines 8. 0. 19. 2.35
    let servalLights = pair 13. 0. 8.
    let serval () =
        let b = MeshBuilder()
        body b 2 0. [|-18.,1.5,-1.2,0.;-14.,2.8,-1.6,1.;-11.,4.,-2.,1.5;-3.,5.8,-2.5,2.
                      6.,6.5,-2.5,2.6;14.,4.,-1.,1.|]
        shell b [|rib 0. -9. 1. -3.1 -1.;rib 0. -2. 2. -4. -1.5;rib 0. 8. 1. -2.7 -1.6|] slate plate steel seam
        optic b 0. -2.4 -10. 1.25
        let hood = rib 0.
        shell b [|hood -10. 1.1 1. 1.8;hood -5. 3. 1. 3.7;hood 1. 2.7 2. 3.7|] glass glass glass seam
        shell b [|hood -5. 3.3 3.4 3.9;hood 0. 3. 3.4 4.2;hood 5. 2. 2. 3.|] titanium plate slate seam
        for s in sides do
            let p x y z = v (s*x) y z
            armour b 0 [|rib (s*3.) -15. 0.8 -1.5 0.;rib (s*7.) -3. 3. -1. 1.
                         rib (s*9.) 8. 4. -1. 1.;rib (s*8.) 12. 3. -0.7 0.7|]
            body b 2 (s*8.) [|-4.,1.4,-1.5,1.3;1.,3.,-3.,2.8;4.,3.4,-3.,3.;10.,3.4,-3.,3.;15.,3.,-2.6,2.6|]
            barrel b (s*3.) -0.72 -13. 11.95 0.53
            beam b (p 2.2 -0.65 -15.) (p 3. -0.65 -19.) 0.31 steel
            grille b (s*8.) 3.2 6.8 1.35 2.3
            broadside b s 11.3 0. 6.7 1.85 6.
            b.Slab([|p 6. 2. 6.;p 9. 6.8 12.;p 9. 6.8 14.;p 6. 2. 14.|],
                   [|0.56;0.14;0.14;0.56|],Vec3.unitX,slate)
            beam b (p 9. 6.8 12.) (p 9. 6.8 14.) 0.17 violet
            beam b (p 1. 1.75 -10.) (p 2.6 3.65 -5.) 0.12 gold
        turret b 0. 2.4 9. 0.56 false
        finish b servalDrives servalLights
