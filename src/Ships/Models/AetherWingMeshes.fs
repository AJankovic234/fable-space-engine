namespace SpaceEngine

/// Die Einsatzflotte trägt denselben matten Graphitlack vom Jäger bis zum Träger.
/// Helle Kanten, Glas und blankes Metall reagieren getrennt auf das Sektorlicht.
module internal AetherLivery =
    let seam = MeshColor.rgb 0.006 0.009 0.016
    let slate = MeshColor.rgb 0.016 0.023 0.037
    let plate = MeshColor.rgb 0.037 0.049 0.072
    let titanium = MeshColor.rgb 0.092 0.116 0.153
    let steel = MeshColor.metal 0.235 0.275 0.34
    let glass = MeshColor.glass 0.009 0.015 0.033 0.045
    let red = AetherTrafficMeshes.carmine
    let gold = AetherTrafficMeshes.gold
    let violet = MeshColor.glow 0.49 0.14 1.0 0.92
    let guide = MeshColor.glow 0.27 0.52 0.95 0.65

/// AETHERs leichte Einheiten. Maße in Metern, Bug -Z, oben +Y.
[<RequireQualifiedAccess>]
module AetherWingMeshes =
    open AetherLivery
    let private chalk = MeshColor.rgb 0.34 0.38 0.42
    let private violetWall = MeshColor.glow 0.25 0.056 0.50 0.48
    let private sides = [| -1.; 1. |]
    let private pair x y z = sides |> Array.map (fun s -> Vec3(s*x,y,z))
    let private rib = ProceduralMeshes.hullSection

    let margayDrives = pair 1.60 0.04 7.55 |> Array.map (fun p -> p, 0.86)
    let margayLights = pair 6.90 0. 4.96
    let ocelotDrives = [| Vec3(0.,-0.02,5.50), 0.69 |]
    let ocelotLights = pair 4.42 0. 3.80
    let caracalDrives = pair 1.82 0. 1.78 |> Array.map (fun p -> p, 0.41)
    let caracalLights = pair 2.36 0. 0.10

    let private crest b p size =
        AetherTrafficMeshes.fleetShield b p (Vec3.unitX*size) (-Vec3.unitZ*size) Vec3.unitY

    /// Der gleiche Spant trägt sowohl die Rumpfpanzerung als auch die verspiegelte Kanzel.
    let private hull = AetherTrafficMeshes.shell

    let private cockpit b (hood: Vec3[][]) frame =
        hull b hood glass glass glass seam
        let beam = ProceduralMeshes.beam b
        for a,c in Array.pairwise hood do
            for i in [| 2; 7 |] do beam a.[i] c.[i] frame steel
        let arch = hood.[2]
        for i in [| 7; 0; 1 |] do beam arch.[i] arch.[(i+1)%8] frame gold

    let private finish (b: MeshBuilder) (drives: (Vec3*float)[]) (lamps: Vec3[]) size =
        for p,r in drives do
            let ring z w = ProceduralMeshes.ring(12,p.X,p.Y,p.Z+z*r,r*w,r*w)
            let rim, bore, core = ring 0. 1., ring 0. 0.80, ring -0.45 0.57
            b.Loft([| ring -1.55 0.96; ring -0.50 1.08; rim |],true,false,steel)
            for i in 0 .. 11 do
                let j = (i+1)%12
                b.PolygonOutward([| rim.[i]; rim.[j]; bore.[j]; bore.[i] |],p-Vec3.unitZ,seam)
                b.PolygonOutward([| bore.[i]; bore.[j]; core.[j]; core.[i] |],rim.[i],violetWall)
            b.PolygonOutward(core,p-Vec3.unitZ*r,violet)
        for p in lamps do
            b.Box(p,Vec3(size,size,size*2.35),steel)
            b.Box(p + Vec3.unitX*(size*float (sign p.X)),Vec3(size*0.42,size*0.78,size*1.72),violet)
        b.Build()

    /// Die Flügel verjüngen sich zur Spitze. Geteilte Deckplatten lassen die Klappenspalte frei.
    let private delta (b: MeshBuilder) side (x0,front0,rear0) (x1,front1,rear1) thick =
        let at t u =
            let edge a c = a + t*(c-a)
            let front = edge front0 front1
            Vec3(side*edge x0 x1,0.,front + u*(edge rear0 rear1-front))
        let height t = thick*(1.-0.68*t)
        let skin t u = at t u + Vec3.unitY*(height t)
        b.Slab([| at 0. 0.; at 1. 0.; at 1. 1.; at 0. 1. |],
               [| thick; height 1.; height 1.; thick |],Vec3.unitY,seam)
        let panel a c u v color =
            let corners = [| skin a u; skin c u; skin c v; skin a v |]
            ProceduralMeshes.armorPanel b corners Vec3.unitY (0.25*thick) color steel
        panel 0. 1. 0. 0.13 steel
        panel 0. 0.52 0.14 0.82 plate
        panel 0.53 0.56 0.14 0.98 gold
        panel 0.57 0.77 0.14 0.98 red
        panel 0.78 1. 0.14 0.82 titanium
        panel 0.02 0.52 0.84 1. steel
        panel 0.79 0.97 0.84 1. plate
        // Eingezogene, pfeilförmige Felder unterbrechen die breite Deltafläche.
        let mark t u = skin t u + Vec3.unitY*(thick*0.29)
        let inlay color points = b.PolygonOutward(points,at 0.34 0.52,color)
        inlay slate [|mark 0.21 0.33;mark 0.48 0.24;mark 0.48 0.69;mark 0.34 0.59|]
        inlay titanium [|mark 0.26 0.71;mark 0.34 0.62;mark 0.48 0.72;mark 0.48 0.76|]
        inlay guide [|mark 0.81 0.23;mark 0.93 0.23;mark 0.93 0.30;mark 0.81 0.30|]
        let under t u = at t u - Vec3.unitY*(height t)
        ProceduralMeshes.armorPanel b [|under 0.53 0.05;under 0.77 0.05;under 0.77 0.98;under 0.53 0.98|]
                                      (-Vec3.unitY) (thick*0.18) red steel
        let panelBelow a c color =
            ProceduralMeshes.armorPanel b [|under a 0.04;under c 0.04;under c 0.79;under a 0.79|]
                                          (-Vec3.unitY) (thick*0.24) color steel
        panelBelow 0.20 0.52 plate
        panelBelow 0.79 0.97 titanium
        ProceduralMeshes.beam b (at 0.30 1.) (at 0.87 1.) (thick*0.42) steel
        ProceduralMeshes.beam b (at 0.74 0.) (at 0.92 0.) (thick*0.27) violet

    let private fin (b: MeshBuilder) (root: Vec3) lean scale =
        let p h z = root + Vec3(lean*h,h,z)*scale
        let w = 0.15*scale
        b.Slab([| p 0. 0.; p 2.56 2.86; p 2.56 3.94; p 0. 3.30 |],
               [| w; w*0.33; w*0.33; w |],Vec3.unitX,plate)
        for side in sides do
            let at h z = p h z + Vec3.unitX*(side*w*(1.-0.67*h/2.56))
            let stripe = [|at 1.62 1.81;at 2.08 2.33;at 2.08 3.82;at 1.62 3.70|]
            ProceduralMeshes.armorPanel b stripe (Vec3.unitX*side) (w*0.18) red steel
        ProceduralMeshes.beam b (p 0. 0.) (p 2.56 2.86) (w*0.48) steel
        ProceduralMeshes.beam b (p 2.56 2.86) (p 2.56 3.94) (w*0.43) violet

    let private missile (b: MeshBuilder) x z =
        let ring dz r = ProceduralMeshes.ring(8,x,-0.65,z+dz,r,r)
        b.Box(Vec3(x,-0.36,z),Vec3(0.095,0.28,0.72),steel)
        b.Loft([| ring -1.86 0.024; ring -1.41 0.17; ring 1.21 0.17 |],true,false,chalk)
        b.Loft([| ring 1.21 0.17; ring 1.45 0.13 |],false,true,seam)
        let tail dx dz = Vec3(x+dx,-0.65,z+dz)
        for s in sides do
            b.Slab([| tail (s*0.11) 0.58; tail (s*0.38) 1.12; tail (s*0.38) 1.41; tail (s*0.11) 1.22 |],
                   [| 0.04; 0.02; 0.02; 0.04 |],Vec3.unitY,chalk)

    /// Schwerer Jäger mit hohen Schulterlufteinlässen und vier Unterflügelraketen.
    let margay () : MeshData =
        let b = MeshBuilder()
        let body = rib 0.
        hull b [| body -8.45 0.12 -0.22 0.04; body -5.15 0.83 -0.54 0.42
                  body -1.52 1.54 -0.85 0.72; body 2.72 1.95 -0.82 0.72
                  body 6.24 1.22 -0.48 0.45 |] plate titanium seam steel
        cockpit b [| body -6.68 0.12 0.08 0.26; body -3.58 0.79 0.30 1.38
                     body -1.84 0.83 0.49 1.57; body 0.78 0.48 0.60 0.86 |] 0.046
        hull b [| body -5.3 0.30 -0.81 -0.36;body -2.25 0.68 -1.18 -0.49
                  body 2.45 0.54 -1.11 -0.60;body 4.12 0.31 -0.84 -0.37 |] seam steel plate titanium
        for s in sides do
            let p x y z = Vec3(x*s,y,z)
            let gun z r = ProceduralMeshes.ring(8,s*0.21,-0.65,z,r,r)
            b.Loft([|gun -6.78 0.11;gun -6.49 0.12;gun -6.44 0.08;gun -4.78 0.08|],true,true,steel)
            ProceduralMeshes.beam b (p 0.35 -1.12 -2.2) (p 0.35 -1.07 2.21) 0.055 gold
            delta b s (0.76,-4.40,6.15) (6.90,4.14,5.78) 0.24
            missile b (3.45*s) 1.46
            missile b (4.72*s) 2.79
            let duct = rib (1.60*s)
            hull b [| duct -1.80 0.74 0.16 1.28; duct 0.14 1.00 -0.82 1.49
                      duct 3.56 1.06 -0.93 1.19; duct 6.68 0.89 -0.86 0.94 |] titanium plate seam steel
            // Umlaufende Lippe und zurückgesetzte Jalousien im Einlass.
            let outer, inner = duct -1.80 0.74 0.16 1.28, duct -1.99 0.60 0.29 1.15
            b.Loft([| outer; inner |],false,false,gold)
            for y in [| 0.43; 0.63; 0.83; 1.03 |] do
                b.Box(p 1.60 y -1.84,Vec3(0.55,0.035,0.055),steel)
            for i in 0..4 do
                let z = 0.6 + float i*0.42
                b.Box(p 1.6 (1.51-0.088*z) z,Vec3(0.52,0.038,0.11),seam)
            b.Box(p 2.61 0.12 1.92,Vec3(0.055,0.11,1.19),red)
            for z in [3.95;4.35;4.75] do
                let rail y dz = p (2.66-(z-3.56)*0.054) y (z+dz)
                ProceduralMeshes.beam b (rail -0.3 0.) (rail 0.39 0.18) 0.055 steel
            fin b (p 1.99 0.90 2.44) (s*0.50) 1.08
        crest b (Vec3(0.,0.734,1.76)) 0.56
        finish b margayDrives margayLights 0.106

    let private ocelotHull () =
        let body = rib 0.
        [| body -6.50 0.043 -0.12 -0.01; body -3.46 0.54 -0.35 0.28
           body -0.52 0.87 -0.57 0.54; body 2.23 1.14 -0.77 0.54
           body 4.78 0.74 -0.71 0.65 |]
    let private ocelotGlass () =
        let body = rib 0.
        [| body -4.69 0.10 0.06 0.23; body -2.53 0.45 0.24 0.92
           body -0.84 0.51 0.38 1.08; body 0.69 0.36 0.48 0.60 |]

    /// Weg der Haube beim Öffnen: anheben und auf Schienen über den Rumpfrücken.
    let ocelotHoodTravel = Vec3(0.,0.07,1.62)
    /// Hüfte der Pilotin im Sitz.
    let ocelotSeat = Vec3(0.,0.12,-1.33)

    /// Bewegliche Haube zwischen Frontscheibe und Rumpfrücken, von innen und außen sichtbar.
    let ocelotHood () : MeshData =
        let b = MeshBuilder()
        let beam = ProceduralMeshes.beam b
        let glazing = ocelotGlass ()
        let a, c = glazing.[1], glazing.[2]
        let inner (p: Vec3) = Vec3(p.X*0.95,p.Y-0.02,p.Z)
        for i in [| 6; 7; 0; 1; 2 |] do
            let j = (i+1)%8
            let pane = [| a.[i]; a.[j]; c.[j]; c.[i] |]
            let middle = (pane.[0]+pane.[2])*0.5
            let core = Vec3(0.,0.6,middle.Z)
            b.PolygonOutward(pane,core,glass)
            b.PolygonOutward(Array.map inner pane,middle+(middle-core)*2.,glass)
            for arch in [| a; c |] do beam arch.[i] arch.[j] 0.034 (if i = 0 then gold else steel)
        for i in [| 2; 7 |] do beam a.[i] c.[i] 0.026 steel
        for i in [| 3; 6 |] do beam a.[i] c.[i] 0.040 titanium
        b.Build()

    /// Rumpf ohne Haube: Wanne, Schleudersitz, Instrumente, Seitenpulte.
    let private ocelotCockpit (b: MeshBuilder) =
        let beam = ProceduralMeshes.beam b
        let ribs, glazing = ocelotHull (), ocelotGlass ()
        let cut z =
            let a, c = ribs.[1], ribs.[2]
            Array.map2 (fun p q -> Vec3.lerp p q ((z-a.[0].Z)/(c.[0].Z-a.[0].Z))) a c
        let front, back = cut -2.50, cut -0.82
        let core = Vec3(0.,0.,-1.7)
        hull b [| ribs.[0]; ribs.[1]; front |] titanium plate seam steel
        hull b [| back; ribs.[2]; ribs.[3]; ribs.[4] |] titanium plate seam steel
        for i in 1 .. 7 do
            let j = (i+1)%8
            let color = [| titanium; plate; seam; steel; steel; steel; seam; plate |].[i]
            b.PolygonOutward([| front.[i]; front.[j]; back.[j]; back.[i] |],core,color)
        // Feste Scheiben vor und hinter der Haube
        for a, c in [| glazing.[0],glazing.[1]; glazing.[2],glazing.[3] |] do
            hull b [| a; c |] glass glass glass seam
            for i in [| 2; 7 |] do beam a.[i] c.[i] 0.032 steel
        for i in [| 7; 0; 1 |] do beam glazing.[1].[i] glazing.[1].[i+1 &&& 7] 0.032 steel
        let bottom = -0.31
        let floor x z = Vec3(x,bottom,z)
        b.PolygonOutward([| floor -0.44 -2.5; floor 0.44 -2.5; floor 0.44 -0.82; floor -0.44 -0.82 |],Vec3(0.,-9.,-1.7),slate)
        for s in sides do
            let p x y z = Vec3(s*x,y,z)
            let edge = if s < 0. then 0 else 1
            let a, c = p 0.40 front.[0].Y -2.5, p 0.44 back.[0].Y -0.82
            b.PolygonOutward([| front.[edge]; a; c; back.[edge] |],core,titanium)
            b.PolygonOutward([| a; c; p 0.44 bottom -0.82; p 0.40 bottom -2.5 |],p 9. 0. -1.7,slate)
            beam a c 0.030 gold
            // Seitenpult mit Leuchtband und Schaltern
            b.Box(p 0.345 -0.06 -1.75,Vec3(0.075,0.17,0.60),plate)
            b.Box(p 0.285 0.114 -1.75,Vec3(0.008,0.006,0.55),guide)
            for i in 0 .. 6 do
                b.Box(p 0.36 0.118 (-2.22+0.13*float i),Vec3(0.022,0.010,0.018),if i%3 = 1 then red else steel)
            // Panzerwangen, Gurte und Schultergelenke des Sitzes
            b.Slab([| p 0.235 -0.12 -1.55; p 0.235 0.10 -1.50; p 0.235 0.62 -1.10; p 0.235 0.62 -0.93; p 0.235 -0.12 -1.05 |],
                   Array.create 5 0.014,Vec3.unitX,steel)
            b.Slab([| p 0.065 0.02 -1.225; p 0.105 0.02 -1.225; p 0.095 0.60 -1.045; p 0.055 0.60 -1.045 |],
                   Array.create 4 0.008,Vec3.unitZ,red)
            b.Box(p 0.085 0.33 -1.148,Vec3(0.030,0.022,0.012),gold)
            b.Box(p 0.075 0.905 -1.02,Vec3(0.012,0.030,0.012),gold)
        // Sitz
        b.Box(Vec3(0.,-0.17,-1.33),Vec3(0.20,0.11,0.25),seam)
        b.Box(Vec3(0.,-0.045,-1.36),Vec3(0.195,0.035,0.24),slate)
        b.Slab([| Vec3(-0.20,-0.02,-1.16); Vec3(0.20,-0.02,-1.16); Vec3(0.17,0.66,-0.96); Vec3(-0.17,0.66,-0.96) |],
               Array.create 4 0.045,Vec3(0.,0.28,-0.96),slate)
        b.Box(Vec3(0.,0.78,-0.95),Vec3(0.135,0.105,0.055),plate)
        b.Box(Vec3(0.,0.78,-1.012),Vec3(0.10,0.070,0.012),seam)
        b.Box(Vec3(0.,0.935,-1.02),Vec3(0.087,0.010,0.012),gold)
        // Instrumententräger mit drei Anzeigen und Blendschutz
        b.Slab([| Vec3(-0.38,-0.06,-2.33); Vec3(0.38,-0.06,-2.33); Vec3(0.38,0.33,-2.44); Vec3(-0.38,0.33,-2.44) |],
               Array.create 4 0.035,Vec3(0.,0.11,0.39),plate)
        let screen x y w h color =
            let z = -2.295-0.28*(y+0.06)
            b.Slab([| Vec3(x-w,y-h,z+0.28*h); Vec3(x+w,y-h,z+0.28*h); Vec3(x+w,y+h,z-0.28*h); Vec3(x-w,y+h,z-0.28*h) |],
                   Array.create 4 0.005,Vec3(0.,0.11,0.39),color)
        screen -0.225 0.155 0.105 0.085 guide
        screen 0. 0.115 0.090 0.110 violet
        screen 0.225 0.155 0.105 0.085 guide
        for i in 0 .. 5 do screen (-0.30+0.12*float i) 0.285 0.020 0.010 (if i = 4 then red else gold)
        b.Box(Vec3(0.,0.365,-2.40),Vec3(0.39,0.018,0.13),seam)
        // Steuerknüppel zwischen den Knien
        beam (Vec3(0.,-0.30,-1.78)) (Vec3(0.,0.06,-1.72)) 0.018 steel
        b.Box(Vec3(0.,0.10,-1.715),Vec3(0.024,0.050,0.030),seam)
        b.Box(Vec3(0.,0.152,-1.72),Vec3(0.014,0.006,0.014),red)

    let private ocelotWith vacant : MeshData =
        let b = MeshBuilder()
        let body = rib 0.
        if vacant then ocelotCockpit b
        else
            hull b (ocelotHull ()) titanium plate seam steel
            cockpit b (ocelotGlass ()) 0.032
        hull b [|body -3.22 0.19 -0.49 -0.28;body -0.92 0.34 -0.78 -0.38
                 body 2.62 0.49 -0.88 -0.52|] seam steel red plate
        for s in sides do
            let p x y z = Vec3(s*x,y,z)
            delta b s (0.47,-2.16,4.40) (4.37,3.06,4.15) 0.16
            // Zwei kleine Lufteinlässe an der Flügelwurzel.
            let scoop = rib (s*1.03)
            hull b [|scoop 0.15 0.31 -0.24 0.41;scoop 1.22 0.35 -0.26 0.49
                     scoop 3.86 0.12 -0.15 0.19|] titanium plate seam steel
            b.Box(p 1.03 0.18 0.13,Vec3(0.21,0.09,0.028),gold)
            b.Slab([| p 0.39 0.05 -3.34; p 1.96 0.14 -1.95; p 1.96 0.14 -1.53; p 0.40 0.05 -2.05 |],
                   [| 0.086; 0.04; 0.04; 0.086 |],Vec3.unitY,plate)
            ProceduralMeshes.beam b (p 0.39 0.05 -3.34) (p 1.96 0.14 -1.95) 0.038 steel
            let lance = rib (4.32*s)
            hull b [| lance 0.26 0.022 -0.026 0.026; lance 2.69 0.13 -0.15 0.15
                      lance 3.90 0.13 -0.15 0.15; lance 4.51 0.06 -0.07 0.07 |] titanium steel seam plate
            b.Box(p 4.32 0. 2.65,Vec3(0.135,0.155,0.064),violet)
        fin b (Vec3(0.,0.47,1.90)) 0. 0.74
        crest b (Vec3(0.,0.55,1.24)) 0.38
        finish b ocelotDrives ocelotLights 0.084

    /// Schlanker Canardjäger mit einer Düse und zwei vorgezogenen Spitzenlanzen.
    let ocelot () = ocelotWith false
    /// Derselbe Jäger ohne Haube, der Sitz ist leer.
    let ocelotOpen () = ocelotWith true

    /// Konzentrische, gewölbte Optik mit dunklem Blendenring und heller Pupille.
    let private lens (b: MeshBuilder) (p: Vec3) radius =
        let ring dz w = ProceduralMeshes.ring(12,p.X,p.Y,p.Z+dz*radius,w*radius,w*radius)
        b.Loft([| ring 0.22 1.12; ring -0.12 1.; ring -0.16 0.81 |],false,true,steel)
        b.Loft([| ring -0.16 0.79; ring -0.25 0.70 |],false,true,violet)
        b.Loft([| ring -0.25 0.62; ring -0.34 0.46 |],false,true,glass)
        b.Loft([| ring -0.34 0.44; ring -0.47 0.30 |],false,true,violetWall)
        b.PolygonOutward(ring -0.48 0.26,p,violet)

    /// Autonome Drohne. Kurze Tragarme halten die Motorgondeln vom Sensorkopf frei.
    let caracal () : MeshData =
        let b = MeshBuilder()
        let beam = ProceduralMeshes.beam b
        let head z r = ProceduralMeshes.ring(12,0.,0.,z,r,r*0.96)
        let brow, mid, back = head -0.93 1.01, head -0.28 1.17, head 0.45 1.10
        b.Loft([| head -1.58 0.68; head -1.47 0.77 |],true,false,gold)
        b.Loft([| head -1.47 0.77; brow |],false,false,plate)
        b.Loft([| brow; mid; back |],false,false,seam)
        b.Loft([| back; head 1.05 0.84; head 1.52 0.43 |],false,true,steel)
        b.Loft([|head 1.52 0.37;head 1.57 0.26|],false,true,seam)
        b.PolygonOutward(head 1.58 0.15,Vec3.zero,violet)
        for i in [| 1; 2; 3; 4; 7; 8; 9; 10 |] do
            for a,c in [| brow,mid; mid,back |] do
                let panel = [| a.[i]; a.[i+1]; c.[i+1]; c.[i] |]
                let normal = Vec3.normalize (panel.[0] + panel.[2])
                let paint = if a.[i].Z < -0.5 then red elif i%2=0 then plate else slate
                ProceduralMeshes.armorPanel b panel normal 0.068 paint steel
        lens b (Vec3(0.,0.,-1.61)) 0.67
        for s in sides do
            let p x y z = Vec3(s*x,y,z)
            beam (p 0.89 0. -0.38) (p 1.67 0. 0.23) 0.16 steel
            beam (p 0.85 0. 0.66) (p 1.65 0. 0.85) 0.11 seam
            let pod = rib (s*1.82)
            hull b [| pod -1.09 0.32 -0.33 0.33; pod -0.55 0.54 -0.51 0.55
                      pod 0.64 0.54 -0.51 0.55; pod 1.33 0.42 -0.44 0.44 |] plate titanium seam steel
            lens b (p 1.82 0. -1.12) 0.28
            for z in [-0.32;0.;0.32] do
                b.Box(p 1.82 -0.51 z,Vec3(0.28,0.08,0.062),steel)
            crest b (p 1.82 0.56 0.04) 0.27
            let barrel z r = ProceduralMeshes.ring(8,s*0.48,-0.83,z,r,r)
            b.Box(p 0.48 -0.78 -0.72,Vec3(0.18,0.22,0.43),seam)
            b.Loft([| barrel -1.90 0.13; barrel -1.68 0.13; barrel -1.61 0.09
                      barrel -1.0 0.09 |],true,true,steel)
            b.PolygonOutward(barrel -1.91 0.085,p 0.48 -0.83 -1.7,seam)
            beam (p 0.57 0.65 0.54) (p 0.76 1.03 1.51) 0.083 plate
            beam (p 0.76 1.03 1.51) (p 1.03 1.46 2.91) 0.033 steel
            b.Box(p 1.03 1.46 2.91,Vec3(0.043,0.043,0.068),violet)
        finish b caracalDrives caracalLights 0.070
