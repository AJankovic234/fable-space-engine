namespace SpaceEngine

/// Zeichnet einen Bolt in seiner Bildsprache (CombatVfx.Look*) in den additiven
/// Laser-Batch. Das Netz ist die Kometen-Spindel aus ProceduralMeshes.energyBolt:
/// Kopf vorn bei -Z, der Schweif laeuft nach +Z dunkel aus. Allokationsfrei: Lage
/// und Drehung kommen als Skalare wie in Main.pushLasers.
[<RequireQualifiedAccess>]
module BoltVisuals =

    /// Zeichnet Saum und, wenn eine Kernfarbe gesetzt ist, den Kern. Gibt den Faktor
    /// zurueck, mit dem der Aufrufer Lichthof und Muendungsstern skaliert; 0 heisst:
    /// weder Lichthof noch Muendungsstern noch Licht.
    let push
        (laser: InstanceBatch)
        (look: int)
        (seed: float)
        (time: float)
        (x: float) (y: float) (z: float)
        (qx: float) (qy: float) (qz: float) (qw: float)
        (length: float) (thickness: float)
        (r: float) (g: float) (b: float)
        (cr: float) (cg: float) (cb: float)
        : float =
        let core = cr + cg + cb > 0.0

        let spindle px py pz len k =
            InstanceBatch.pushTRS laser px py pz qx qy qz qw thickness thickness len (r * k) (g * k) (b * k) 1.0
            if core then
                let w = thickness * 0.42
                InstanceBatch.pushTRS laser px py pz qx qy qz qw w w (len * 0.86) (cr * k) (cg * k) (cb * k) 1.0

        // Vorwaerts-, Rechts- und Hochachse des Bolts, wie Quat.forward, Quat.right und Quat.up.
        let fx = -2.0 * (qx * qz + qw * qy)
        let fy = -2.0 * (qy * qz - qw * qx)
        let fz = -(1.0 - 2.0 * (qx * qx + qy * qy))

        // Ein Stueck der Laenge `len` mit der Breite `w`, um `s` Meter entlang der Achse versetzt.
        let piece s w len red green blue =
            InstanceBatch.pushTRS laser (x + fx * s) (y + fy * s) (z + fz * s) qx qy qz qw w w len red green blue 1.0

        // Seitlich versetzte Teile laufen um die Schussachse. Der Seed bleibt
        // auch bei einem Platzwechsel im Laserpool am selben Geschoss.
        let satellite angle radius back w len red green blue =
            let c, s = cos angle * radius, sin angle * radius
            let dx = c * (1.0 - 2.0 * (qy*qy + qz*qz)) + s * 2.0 * (qx*qy - qw*qz)
            let dy = c * 2.0 * (qx*qy + qw*qz) + s * (1.0 - 2.0 * (qx*qx + qz*qz))
            let dz = c * 2.0 * (qx*qz - qw*qy) + s * 2.0 * (qy*qz + qw*qx)
            InstanceBatch.pushTRS laser (x+dx-fx*back) (y+dy-fy*back) (z+dz-fz*back)
                qx qy qz qw w w len red green blue 1.0

        match look with
        | CombatVfx.LookPackets ->
            let section = length / float CombatVfx.Packets
            let piece = section * CombatVfx.PacketFill

            for i in 0 .. CombatVfx.Packets - 1 do
                // Mitte des i-ten Pakets, vom Kopf aus gezaehlt.
                let s = length * 0.5 - section * (float i + 0.5)
                spindle (x + fx * s) (y + fy * s) (z + fz * s) piece 1.0

            1.0

        | CombatVfx.LookHollow ->
            // Rechts- und Hochachse des Bolts, wie Quat.right / Quat.up.
            let rx = 1.0 - 2.0 * (qy * qy + qz * qz)
            let ry = 2.0 * (qx * qy + qw * qz)
            let rz = 2.0 * (qx * qz - qw * qy)
            let ux = 2.0 * (qx * qy - qw * qz)
            let uy = 1.0 - 2.0 * (qx * qx + qz * qz)
            let uz = 2.0 * (qy * qz + qw * qx)
            let radius = thickness * CombatVfx.HollowRadius
            let w = thickness * CombatVfx.HollowStrandWidth
            let len = length * 0.96

            for i in 0 .. CombatVfx.HollowStrands - 1 do
                let a = time * CombatVfx.HollowSpin + seed + float i * (2.0 * System.Math.PI / float CombatVfx.HollowStrands)
                let c = cos a * radius
                let s = sin a * radius
                InstanceBatch.pushTRS laser (x + rx * c + ux * s) (y + ry * c + uy * s) (z + rz * c + uz * s) qx qy qz qw w w len r g b 1.0

            0.0

        | CombatVfx.LookPulse ->
            // Der Kopf pulsiert mit etwa 7 Hz, die Nadel dahinter bleibt ruhig.
            let k = 0.75 + 0.25 * sin (time * 42.0 + seed * 7.0)
            let head = length * 0.22
            spindle x y z length 1.0
            piece (length * 0.5 - head * 0.5) (thickness * (1.5 + 0.5 * k)) head (cr * k) (cg * k) (cb * k)
            k

        | CombatVfx.LookTracer ->
            // Vorn ein greller Kopf, die hinteren zwei Drittel sind eine schwache, duenne Spur.
            let head = length * 0.26
            let trail = length - head
            piece (length * 0.5 - head * 0.5) thickness head r g b
            piece (length * 0.5 - head * 0.5) (thickness * 0.45) (head * 0.86) cr cg cb
            piece (-head * 0.5) (thickness * 0.24) trail (r * 0.49) (g * 0.49) (b * 0.49)
            1.0

        | CombatVfx.LookOrb ->
            // Die Kugel atmet um 18 %, dahinter glueht ein kleinerer Klumpen nach.
            let k = 1.0 + 0.18 * sin (time * 31.0 + seed * 5.0)
            let w = thickness * (0.32 + 0.75 * k)
            piece 0.0 w length (r*0.68) (g*0.68) (b*0.85)
            piece (length * 0.08) (w * 0.5) (length * 0.6) cr cg cb
            // Rotierende Fackeln lösen sich aus der blauen Hülle und schrumpfen im Schweif.
            for i in 0 .. 3 do
                let phase = time * 6.0 + seed + float i * 0.25
                let u = phase - floor phase
                let a = phase * 6.2831853 - time * 18.0
                let h = 1.0 - u
                satellite a (w * (0.36 + u*0.37)) (length * (0.93*u - 0.13))
                    (w * (0.12 + h*0.32)) (length * (0.22 + h*0.33)) (0.16*h) (0.88*h) (2.1*h)
            k

        | CombatVfx.LookPellets ->
            spindle x y z length 1.0
            // Zwei Begleitkörner trennen sich sichtbar vom hellen Mittelpunkt.
            for i in 0 .. 1 do
                let a = seed * 2.3 + float i * System.Math.PI
                let o = min (thickness * 2.2) (length * 0.28)
                let back = length * 0.35 * float (i + 1)
                satellite a o back (thickness * 0.42) (length * 0.6) (r * 0.8) (g * 0.8) (b * 0.8)
            1.0

        | CombatVfx.LookFrost ->
            piece 0.0 (thickness * 0.45) length cr cg cb
            let radius = thickness * 0.9
            let w = thickness * 0.22
            for i in 0 .. CombatVfx.HollowStrands - 1 do
                let a = time * 14.0 + seed + float i * (2.0 * System.Math.PI / float CombatVfx.HollowStrands)
                satellite a radius 0.0 w (length * 0.9) r g b
            for i in 0 .. 1 do
                let phase = time * 5.0 + seed + float i * 0.5
                let u = phase - floor phase
                let h = 1.0 - u
                satellite (phase * 6.2831853) (radius * (1.0 + u*1.7)) ((0.39*u - 0.02)*length)
                    (thickness * 0.38) (length * 0.18) h (1.7*h) (2.2*h)
            1.0

        | CombatVfx.LookNeedle ->
            spindle x y z length 1.0
            piece (length * 0.05) (thickness * 3.8) (length * 0.9) (r * 0.18) (g * 0.18) (b * 0.18)
            piece (length * 0.30) (thickness * 0.55) (length * 0.40) 1.7 2.0 2.4
            1.0

        | CombatVfx.LookSlug ->
            // Stumpfer Kopf, massiver Kern und zwei kleiner werdende Glutreste.
            piece (length * 0.24) thickness (length * 0.52) r g b
            piece (length * 0.30) (thickness * 0.62) (length * 0.36) cr cg cb
            piece (-length * 0.19) (thickness * 0.58) (length * 0.21) (r * 0.85) (g * 0.6) (b * 0.55)
            piece (-length * 0.43) (thickness * 0.32) (length * 0.14) (r * 0.53) (g * 0.4) (b * 0.3)
            1.0

        | CombatVfx.LookSwarm ->
            // Heller Kopf mit kurzem Schweif, dahinter drei kreisende Körner in enger Spirale.
            let head = length * 0.40
            piece (length * 0.30) thickness head r g b
            piece (length * 0.31) (thickness * 0.46) (head * 0.82) cr cg cb
            piece (-length * 0.18) (thickness * 0.30) (length * 0.62) (r * 0.40) (g * 0.40) (b * 0.40)
            for i in 0 .. 2 do
                let k = float i
                satellite (time * 21.0 + seed + k * 2.0944) (thickness * (0.60 + 0.26 * k)) (length * (0.02 + 0.15 * k))
                    (thickness * (0.44 - 0.08 * k)) (length * (0.22 - 0.03 * k)) (r * 0.75) (g * 0.75) (b * 0.75)
            1.0

        | CombatVfx.LookLance ->
            // Weißer Kern in dunkler Hülle; zwei Plasmafäden winden sich um den Strahlkörper.
            piece 0.0 (thickness * 1.25) length (r * 0.34) (g * 0.34) (b * 0.34)
            piece (length * 0.05) (thickness * 0.44) (length * 0.88) cr cg cb
            piece (length * 0.40) (thickness * 1.40) (length * 0.17) r g b
            for i in 0 .. 1 do
                satellite (time * 15.0 + seed + float i * System.Math.PI) (thickness * 0.66) 0.0
                    (thickness * 0.25) (length * 0.84) (r * 0.85) (g * 0.85) (b * 0.85)
            1.0

        | CombatVfx.LookFlicker ->
            let k = CombatVfx.flicker seed time
            // Ein schwacher Bolt ist auch ein kurzer: die Laenge atmet mit.
            spindle x y z (length * (0.8 + 0.2 * min 1.0 k)) k
            k

        | _ ->
            spindle x y z length 1.0
            1.0
