namespace SpaceEngine

open System

/// Geschlossener Felskörper mit einer großen Bucht vorne und einem schmalen
/// Wartungsstollen zur hinteren Schleuse. Lokale Achsen wie bei Hangar04.
module Hangar04Rock =
    // Das Gesteinsmaterial der Engine erwartet einen Einheitsradius.
    let scale = 72.0
    let private v x y z = Vec3(x,y,z)

    // Die Felslippe umfasst links den Steg, unten die Tanks und oben die
    // Quartiere. Am Funkmast und über dem Kran springt sie nach hinten zurück.
    let private lip =
        [| v 31. 1. 0.; v 30. 9. -1.; v 26. 13. -11.; v 17. 17. -17.
           v 8. 22. -21.; v -4. 25. -11.; v -14. 24. 1.; v -24. 21. 4.
           v -32. 14. 2.; v -42. 8. 6.; v -43. 0. 5.; v -39. -8. 7.
           v -29. -12. 4.; v -22. -15. 3.; v -13. -16. 1.; v -5. -18. 4.
           v 5. -15. 1.; v 13. -12. 0.; v 22. -10. 3.; v 29. -6. 2. |]

    let private outline =
        [| v 62. -3. -32.; v 66. 13. -38.; v 48. 28. -44.; v 29. 33. -52.
           v 13. 47. -41.; v -10. 54. -38.; v -32. 46. -26.; v -57. 48. -22.
           v -74. 28. -33.; v -96. 18. -37.; v -92. 4. -32.; v -65. -15. -20.
           v -73. -34. -24.; v -47. -41. -32.; v -31. -59. -42.; v -7. -52. -38.
           v 9. -40. -29.; v 37. -43. -38.; v 48. -29. -36.; v 54. -16. -31. |]

    let private profiles () =
        let rim t depth tilt =
            Array.map2 (fun (p: Vec3) (q: Vec3) ->
                let a = Vec3.lerp p q t
                v a.X a.Y (p.Z*(1.-t) + depth + tilt*a.X + 2.5*sin (a.Y*0.23+a.X*0.11))) lip outline
        let back diameter z =
            outline |> Array.map (fun p ->
                v (-7.+(p.X+7.)*diameter) (p.Y*diameter)
                  (z + 0.13*p.X + 0.23*p.Y + 2.3*sin (p.X*0.31)))
        let shaft width height z =
            Array.init lip.Length (fun i ->
                let a = float i * 2. * Math.PI / float lip.Length
                v (-2.+width*cos a) (1.5+height*sin a) z)
        [| lip
           rim 0.25 3.2 -0.035
           rim 0.49 1.6 -0.056
           rim 0.76 -7. -0.10
           rim 0.91 -18. -0.05
           outline
           back 0.93 -53.
           back 0.71 -69.
           back 0.46 -79.
           shaft 13. 10. -83.
           shaft 10. 7.6 -73.
           shaft 10. 7.8 -53.
           shaft 11. 8.2 -33.
           lip |> Array.map (fun p -> v p.X p.Y -31.)
           lip |> Array.map (fun p -> v p.X p.Y (min -19. (p.Z-7.))) |]

    // Je Kante nur ein neuer Punkt, auch an den beiden Nähten. So kann der
    // Spieler ganz um den Fels herumfliegen, ohne durch Risse den Himmel zu sehen.
    let private fracture (rng: Rng) roughness (grid: Vec3[][]) =
        let m,n = grid.Length, grid.[0].Length
        Array.init (2*m) (fun row ->
            let a,b = grid.[row/2], grid.[((row+1)/2)%m]
            Array.init (2*n) (fun col ->
                let i,j = col/2, ((col+1)/2)%n
                if row%2=0 && col%2=0 then a.[i]
                else
                    let center = (a.[i]+a.[j]+b.[i]+b.[j])*0.25
                    let span = min 18. (Vec3.length (a.[i]-b.[j]))
                    center + rng.UnitVector() * (roughness*span*rng.Range(0.27,1.0))))

    // Zurückweichende Flanke am Kran. Dieselbe Verschiebung für jede
    // Tiefenschicht erhält die Wandstärke hinter der Aussparung.
    let private carve (p: Vec3) =
        let ramp t = min 1. (max 0. t)
        let setback = 22. * ramp ((p.X-21.)/11.) * ramp ((p.Y+14.)/18.)
        v p.X p.Y (p.Z-setback)

    // Nur an der Außenhaut und am breiten linken Hang enger unterteilen.
    // Durchgehende Reihen behalten gemeinsame Kanten auch an der Tunnelmündung.
    let private refine (grid: Vec3[][]) =
        let rows,cols = grid.Length,grid.[0].Length
        let dense = ResizeArray<Vec3[]>()
        for i in 0..rows-1 do
            let a,b = grid.[i],grid.[(i+1)%rows]
            for h in 0..(if i<9*4 then 1 else 0) do
                let point j = if h=0 then a.[j] else (a.[j]+b.[j])*0.5
                dense.Add [| for j in 0..cols-1 do
                                 yield point j
                                 if j>=7*4 && j<14*4 then yield (point j + point (j+1))*0.5 |]
        dense.ToArray()

    let private ramp x = min 1. (max 0. x)

    /// Radius relativ zum brüchigen Wall. Eine ausgesprengte Scharte unterbricht
    /// den Rand, die Mitte bleibt tiefer als der umliegende Fels.
    let private impact x y radius notch =
        let dx,dy = x/radius, y/radius
        let r = sqrt (dx*dx+dy*dy) + 0.054*sin (dy*9.+dx*3.) + 0.032*cos (dx*13.-dy*5.)
        let bowl = ramp (1. - (r/0.93)**2.)
        let wall = ramp (1.5 - notch*dx*1.25 + 0.86*dy)
        let rim = ramp (1.-abs (r-1.)*3.4)*wall
        let debris = ramp (1.-abs (r-1.04)*2.65)*wall*(0.77+0.23*sin (dx*12.+dy*18.))
        struct (radius*(0.24*rim-0.51*bowl), debris-0.16*bowl)

    // Die Verformung klingt vor dem Tor und am Fuß des Masts aus. Die
    // vorhandenen Befestigungen sitzen weiterhin auf ihren ursprünglichen Punkten.
    let private relief (p: Vec3) =
        let left = ramp ((-p.X-43.)/12.)
        let face = ramp ((p.Z+25.)/18.)
        let back = ramp ((-p.Z-48.)/18.) * ramp ((p.X-11.)/11.)
        let struct (large,majorRim) = impact (p.X+63.) (p.Y-9.) 13. 1.
        let struct (small,minorRim) = impact (p.X+53.) (p.Y+11.) 5.2 -1.
        let struct (rear,aftRim) = impact (p.X-30.) (p.Y+14.) 12. -1.
        let fault = p.Y - 0.46*p.X - 49. + 1.6*sin (0.32*p.X+0.12*p.Z)
        let shelf = left * (ramp (fault+0.5)-0.5)
        let dz = left*face*(large+small) - back*rear + 4.3*shelf
        let debris = left*face*(majorRim+minorRim) + back*aftRim
        struct (v (p.X-7.5*shelf) p.Y (p.Z+dz), debris)

    let private stone (p: Vec3) debris =
        let shelf = p.Y + 0.24*p.X - 0.12*p.Z + 1.7*sin (p.X*0.16+p.Z*0.11)
        let bed = 0.76 + 0.15*sin (shelf*0.71) + 0.10*cos (shelf*1.17)
        let ore = max 0. (cos (shelf*0.35)-0.84)
        let shade = bed*(0.89+0.11*sin (p.X*0.44+p.Z*0.31))
        // Heller Bruchstein am Wall, dunkler Staub in der Mulde.
        let baseTone = shade*(1.+min 0. debris*2.7)
        let chips = max 0. debris
        MeshColor.rgb (0.18*baseTone+ore*0.56+0.38*chips)
            (0.154*baseTone+ore*0.21+0.32*chips) (0.147*baseTone+0.24*chips)

    let build () =
        let rng = Rng(40774)
        let rings = profiles () |> fracture rng 0.17 |> fracture rng 0.21 |> refine
        let m,n = rings.Length, rings.[0].Length
        let colors = Array.init m (fun i ->
            Array.init n (fun j ->
                let struct (p,debris) = relief (carve rings.[i].[j])
                rings.[i].[j] <- p
                stone p debris))
        let normals = Array.init m (fun i ->
            Array.init n (fun j ->
                let along = rings.[(i+1)%m].[j] - rings.[(i+m-1)%m].[j]
                let across = rings.[i].[(j+1)%n] - rings.[i].[(j+n-1)%n]
                Vec3.normalize (Vec3.cross along across)))
        let b = MeshBuilder()
        // Sanfte Rundungen im Krater, scharfe Lichtkanten an den Bruchflächen.
        let vertex i j normal =
            let soft = normals.[i].[j]
            let blend = 0.76 * ramp ((Vec3.dot normal soft - 0.59)/0.38)
            let shade = Vec3.normalize (Vec3.lerp normal soft blend)
            b.Vertex(rings.[i].[j]/scale,shade,colors.[i].[j])
        let tri i j k l u w =
            let a = rings.[i].[j]
            let normal = Vec3.normalize (Vec3.cross (rings.[k].[l]-a) (rings.[u].[w]-a))
            vertex i j normal
            vertex k l normal
            vertex u w normal
        for i in 0..rings.Length-1 do
            let k = (i+1)%rings.Length
            let front, back = rings.[i], rings.[k]
            for j in 0..front.Length-1 do
                let l = (j+1)%front.Length
                if Vec3.lengthSq (front.[j]-back.[l]) < Vec3.lengthSq (back.[j]-front.[l]) then
                    tri i j k j k l
                    tri i j k l i l
                else
                    tri i j k j i l
                    tri i l k j k l
        b.Build()
