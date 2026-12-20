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

        match look with
        | CombatVfx.LookPackets ->
            // Vorwaertsachse (-Z gedreht), wie Quat.forward.
            let fx = -2.0 * (qx * qz + qw * qy)
            let fy = -2.0 * (qy * qz - qw * qx)
            let fz = -(1.0 - 2.0 * (qx * qx + qy * qy))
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

        | CombatVfx.LookFlicker ->
            let k = CombatVfx.flicker seed time
            // Ein schwacher Bolt ist auch ein kurzer: die Laenge atmet mit.
            spindle x y z (length * (0.8 + 0.2 * min 1.0 k)) k
            k

        | _ ->
            spindle x y z length 1.0
            1.0
