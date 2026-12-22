namespace SpaceEngine

/// Wechselaufsätze für die festen Lafetten. Ursprung am Mündungspunkt, Lauf nach +Z.
[<RequireQualifiedAccess>]
module WeaponMeshes =
    let private graphite = MeshColor.rubber 0.035 0.045 0.065
    let private steel = MeshColor.metal 0.22 0.28 0.36
    let private rim = MeshColor.metal 0.66 0.75 0.82
    let private copper = MeshColor.metal 0.86 0.42 0.16
    let private frost = MeshColor.rgb 0.68 0.83 0.91

    let create (effect: int) : MeshData =
        let b = MeshBuilder()
        let shot = CombatVfx.styleOf CombatVfx.OwnerPlayer true false false -1 effect
        let light =
            if effect = CombatVfx.ChenEffect then graphite
            else MeshColor.glow (shot.R * 0.5) (shot.G * 0.5) (shot.B * 0.5) 1.4
        let ring z rx ry = ProceduralMeshes.ring (8, 0.0, 0.0, z, rx, ry)

        // Die eingelassene Linse liegt auch bei 45 mm Rücklauf noch vor der festen Krone.
        // Das Mantelprofil beginnt am hinteren Rand der achteckigen Bohrung.
        let barrel radius profile =
            ProceduralMeshes.turretBore b 0.0 0.0 -0.072 radius 0.025 rim graphite light
            let mutable prev = ring -0.047 (radius * 1.06) (radius * 1.06)
            for z, rx, ry, color in profile do
                let next = ring z rx ry
                b.Loft([| prev; next |], false, false, color)
                prev <- next
            b.PolygonOutward(prev, Vec3.zero, graphite)

        let band z width radius color =
            b.Loft([| ring z radius radius; ring (z + width) radius radius |], true, true, color)

        // Radial aufgesetzte, an beiden Enden angeschrägte Lamellen.
        let vane angle z0 z1 root tip halfWidth color =
            let point r z = Vec3(r * cos angle, r * sin angle, z)
            let tangent = Vec3(-sin angle, cos angle, 0.0)
            let bevel = (z1 - z0) * 0.18
            b.Slab([| point root z0; point tip (z0 + bevel); point tip (z1 - bevel); point root z1 |],
                   [| halfWidth; halfWidth; halfWidth; halfWidth |], tangent, color)

        match effect with
        | CombatVfx.ChenEffect ->
            // Mündungsbremse mit drei Queröffnungen, gelochter Laufmantel,
            // messingfarbene Zuführung und ein seitlicher Rückholer.
            barrel 0.073
                [ -0.024,0.084,0.084,steel
                  0.108,0.084,0.084,steel
                  0.134,0.055,0.055,graphite
                  0.296,0.055,0.055,steel
                  0.321,0.113,0.108,rim
                  0.638,0.113,0.108,steel ]
            for z in [ -0.012;0.036;0.084 ] do band z 0.025 0.086 graphite
            for i in 0 .. 5 do
                vane (float i * System.Math.PI/3.0) 0.134 0.306 0.050 0.070 0.013 rim
            b.Box(Vec3(0.,0.099,0.472),Vec3(0.048,0.024,0.143),graphite)
            for side in [-1.;1.] do
                b.Box(Vec3(side*0.104,0.,0.481),Vec3(0.021,0.072,0.148),graphite)
                for i in 0 .. 3 do
                    b.Box(Vec3(side*0.127,0.,0.389+float i*0.060),Vec3(0.014,0.061,0.018),copper)
        | 4 -> // Impulsfokus – zwei vorspringende Backen um die schmale Optik
            barrel 0.066
                [ -0.025, 0.082, 0.082, light
                  0.090, 0.105, 0.105, steel
                  0.146, 0.125, 0.125, light
                  0.178, 0.130, 0.130, rim
                  0.460, 0.120, 0.120, steel
                  0.520, 0.096, 0.096, graphite ]
            for side in [ -1.0; 1.0 ] do
                let p x z = Vec3(side * x, 0.0, z)
                b.Slab([| p 0.098 -0.068; p 0.128 -0.048; p 0.148 0.385; p 0.084 0.450 |],
                       [| 0.012; 0.024; 0.046; 0.040 |], Vec3.unitY, rim)
            band 0.345 0.026 0.127 light

        | 5 -> // Repetierer – kurzer Feuerdämpfer und gestaffelte Kühlrippen
            barrel 0.091
                [ 0.012, 0.102, 0.102, steel
                  0.040, 0.094, 0.094, light
                  0.138, 0.120, 0.120, steel
                  0.510, 0.120, 0.120, graphite
                  0.570, 0.096, 0.096, steel ]
            for i in 0 .. 4 do
                let z = 0.140 + float i * 0.073
                band z 0.036 0.135 (if i % 2 = 0 then rim else steel)
            for side in [ -1.0; 1.0 ] do
                b.Box(Vec3(side * 0.135, 0.0, 0.298), Vec3(0.009, 0.013, 0.178), light)

        | 6 -> // Plasmakanone – bauchige Kammer unter vier Haltebügeln
            barrel 0.104
                [ 0.026, 0.119, 0.119, steel
                  0.070, 0.112, 0.112, copper
                  0.175, 0.134, 0.134, light
                  0.335, 0.134, 0.134, light
                  0.452, 0.120, 0.120, light
                  0.493, 0.127, 0.127, copper
                  0.585, 0.095, 0.095, steel ]
            for i in 0 .. 3 do
                vane ((float i + 0.5) * System.Math.PI / 2.0) 0.018 0.515 0.088 0.148 0.038 steel

        | 7 -> // Streulaser – breiter Verteiler mit zwei zurückgesetzten Nebenläufen
            barrel 0.060
                [ -0.009, 0.075, 0.084, steel
                  0.045, 0.150, 0.105, graphite
                  0.095, 0.150, 0.112, light
                  0.320, 0.146, 0.124, steel
                  0.410, 0.120, 0.120, rim
                  0.445, 0.092, 0.092, graphite ]
            for side in [ -1.0; 1.0 ] do
                ProceduralMeshes.turretBore b (side * 0.106) 0.0 -0.053 0.036 0.112 rim graphite light

        | 8 -> // Kryo-Disruptor – sechs helle Kälterippen über einem eisblauen Kern
            barrel 0.077
                [ -0.012, 0.099, 0.099, frost
                  0.048, 0.091, 0.091, steel
                  0.147, 0.122, 0.122, light
                  0.422, 0.122, 0.122, light
                  0.506, 0.124, 0.124, steel
                  0.612, 0.092, 0.092, frost ]
            for i in 0 .. 5 do
                vane (float i * System.Math.PI / 3.0) 0.022 0.556 0.077 0.144 0.018 frost

        | 9 -> // Phasen-Railgun – lange Stromschienen mit drei Kupferspulen
            barrel 0.076
                [ 0.025, 0.091, 0.091, graphite
                  0.143, 0.120, 0.120, steel
                  0.704, 0.120, 0.120, graphite
                  0.790, 0.090, 0.090, steel ]
            for z in [ 0.176; 0.355; 0.534 ] do
                band z 0.072 0.133 copper
                band (z + 0.023) 0.026 0.135 light
            for side in [ -1.0; 1.0 ] do
                b.Box(Vec3(side * 0.119, 0.0, 0.326), Vec3(0.026, 0.057, 0.398), rim)
                b.Box(Vec3(side * 0.144, 0.0, 0.326), Vec3(0.006, 0.018, 0.380), light)

        | _ -> // Bordlaser – konischer Lauf, Spannring und schmale Lichtleisten
            barrel 0.078
                [ 0.017, 0.088, 0.088, steel
                  0.048, 0.096, 0.096, light
                  0.150, 0.123, 0.123, steel
                  0.204, 0.126, 0.126, rim
                  0.418, 0.120, 0.120, steel
                  0.490, 0.096, 0.096, graphite ]
            for i in 0 .. 2 do
                vane (float i * 2.0 * System.Math.PI / 3.0) 0.205 0.415 0.109 0.133 0.012 light

        b.Build()

    /// Massiver, beidseitig geschliffener Rautenkörper mit kupfernem Führungsband.
    /// Spitze bei -0,5 wie beim Laser. Die Seiten spiegeln das Licht der Szene.
    let diamond () =
        let b = MeshBuilder()
        let section z width =
            [| Vec3(-width,0.,z); Vec3(0.,width,z); Vec3(width,0.,z); Vec3(0.,-width,z) |]
        let tip = section -0.5 0.018
        let a, d = section 0.028 0.5, section 0.115 0.44
        b.Loft([| tip; a |],true,false,rim)
        b.Loft([| a;d |],false,false,copper)
        b.Loft([| d;section 0.5 0.05 |],false,true,steel)
        b.Build()

    /// Kleine gepanzerte Wiege. Dieselbe Chen-Chen wie am Bug, im Maßstab
    /// der Nahabwehr und mit einem kugelförmigen Lager unter dem Verschluss.
    let defenseHead () =
        let b = MeshBuilder()
        let hoop z r = ProceduralMeshes.ring (12,0.,0.,z,r,r)
        b.Loft([| hoop -0.18 0.117;hoop -0.09 0.198;hoop 0.10 0.194;hoop 0.20 0.121 |],true,true,steel)
        for side in [-1.;1.] do
            b.Box(Vec3(side*0.16,0.,0.),Vec3(0.049,0.118,0.14),rim)
            b.Box(Vec3(side*0.21,0.,-0.034),Vec3(0.009,0.034,0.071),copper)
        b.Box(Vec3(0.,0.174,-0.072),Vec3(0.066,0.043,0.079),graphite)
        b.Box(Vec3(0.,0.176,-0.154),Vec3(0.041,0.012,0.006),MeshColor.glow 1.0 0.45 0.06 0.85)
        b.Build()
