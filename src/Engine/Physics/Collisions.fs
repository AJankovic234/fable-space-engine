namespace SpaceEngine

open System
open Fable.Core

// -------------------------------------------------------------------------------------
//  Zielvorhalt
// -------------------------------------------------------------------------------------

module Ballistics =

    let interceptTime px py pz vx vy vz speed =
        CombatCore.interceptTime px py pz vx vy vz speed

// -------------------------------------------------------------------------------------
//  Kollisionstests (reine Skalar-Mathematik)
// -------------------------------------------------------------------------------------

module Collision =
    let shipImpactDamage speed = max 0.0 (speed - 5.0) * 0.8

    // Scratch-Speicher: einmal angelegt, von den Tests wiederverwendet.
    let private local = JS.Constructors.Float32Array.Create 6
    let private axesA = JS.Constructors.Float32Array.Create 9
    let private axesB = JS.Constructors.Float32Array.Create 9
    let private rot = JS.Constructors.Float32Array.Create 9
    let private absRot = JS.Constructors.Float32Array.Create 9

    let segmentSphere x0 y0 z0 x1 y1 z1 cx cy cz radius =
        CombatCore.segmentSphere x0 y0 z0 x1 y1 z1 cx cy cz radius

    /// Strecke gegen achsenparallele Box um den Ursprung (Slab-Test).
    /// Liefert t in [0, 1] des Eintritts oder -1.
    let segmentBox
        (x0: float)
        (y0: float)
        (z0: float)
        (x1: float)
        (y1: float)
        (z1: float)
        (hx: float)
        (hy: float)
        (hz: float)
        : float =
        let mutable tMin = 0.0
        let mutable tMax = 1.0
        let mutable hit = true

        // X-Slab
        let dx = x1 - x0

        if abs dx < 1e-9 then
            if abs x0 > hx then
                hit <- false
        else
            let inv = 1.0 / dx
            let ta = (-hx - x0) * inv
            let tb = (hx - x0) * inv
            tMin <- Math.Max(tMin, Math.Min(ta, tb))
            tMax <- Math.Min(tMax, Math.Max(ta, tb))

        // Y-Slab
        let dy = y1 - y0

        if abs dy < 1e-9 then
            if abs y0 > hy then
                hit <- false
        else
            let inv = 1.0 / dy
            let ta = (-hy - y0) * inv
            let tb = (hy - y0) * inv
            tMin <- Math.Max(tMin, Math.Min(ta, tb))
            tMax <- Math.Min(tMax, Math.Max(ta, tb))

        // Z-Slab
        let dz = z1 - z0

        if abs dz < 1e-9 then
            if abs z0 > hz then
                hit <- false
        else
            let inv = 1.0 / dz
            let ta = (-hz - z0) * inv
            let tb = (hz - z0) * inv
            tMin <- Math.Max(tMin, Math.Min(ta, tb))
            tMax <- Math.Min(tMax, Math.Max(ta, tb))

        if hit && tMin <= tMax then tMin else -1.0

    /// Rechnet einen Weltpunkt in das OBB-System eines Schiffs um (Ursprung =
    /// Boxmittelpunkt, Achsen = Schiffsachsen) und schreibt ihn nach out[offset..].
    let private toObbSpace (ship: Ship) (x: float) (y: float) (z: float) (out: JS.Float32Array) (offset: int) =
        let vx = x - ship.Position.X
        let vy = y - ship.Position.Y
        let vz = z - ship.Position.Z
        // Inverse Rotation = Rotation mit der konjugierten Quaternion
        let qx = -ship.Rotation.X
        let qy = -ship.Rotation.Y
        let qz = -ship.Rotation.Z
        let qw = ship.Rotation.W
        let tx = 2.0 * (qy * vz - qz * vy)
        let ty = 2.0 * (qz * vx - qx * vz)
        let tz = 2.0 * (qx * vy - qy * vx)
        out.[offset] <- float32 (vx + qw * tx + (qy * tz - qz * ty) - ship.ObbCenter.X)
        out.[offset + 1] <- float32 (vy + qw * ty + (qz * tx - qx * tz) - ship.ObbCenter.Y)
        out.[offset + 2] <- float32 (vz + qw * tz + (qx * ty - qy * tx) - ship.ObbCenter.Z)

    /// Strecke gegen die OBB eines Schiffs (um `padding` vergroessert).
    /// Liefert t in [0, 1] oder -1.
    let segmentObb
        (ship: Ship)
        (x0: float)
        (y0: float)
        (z0: float)
        (x1: float)
        (y1: float)
        (z1: float)
        (padding: float)
        : float =
        toObbSpace ship x0 y0 z0 local 0
        toObbSpace ship x1 y1 z1 local 3

        segmentBox
            (float local.[0])
            (float local.[1])
            (float local.[2])
            (float local.[3])
            (float local.[4])
            (float local.[5])
            (ship.ObbHalf.X + padding)
            (ship.ObbHalf.Y + padding)
            (ship.ObbHalf.Z + padding)

    /// Kugel gegen die OBB eines Schiffs. Liefert die Eindringtiefe (> 0 bei
    /// Ueberlappung, sonst -1) und schreibt die Stossnormale in Weltkoordinaten
    /// (von der Kugel zum Schiff) nach out[0..2].
    let sphereObb (ship: Ship) (cx: float) (cy: float) (cz: float) (radius: float) (out: JS.Float32Array) : float =
        toObbSpace ship cx cy cz local 0
        let lx = float local.[0]
        let ly = float local.[1]
        let lz = float local.[2]
        let hx = ship.ObbHalf.X
        let hy = ship.ObbHalf.Y
        let hz = ship.ObbHalf.Z
        // Naechster Punkt der Box zum Kugelmittelpunkt
        let qx = Math.Max(-hx, Math.Min(hx, lx))
        let qy = Math.Max(-hy, Math.Min(hy, ly))
        let qz = Math.Max(-hz, Math.Min(hz, lz))
        let dx = qx - lx
        let dy = qy - ly
        let dz = qz - lz
        let distSq = dx * dx + dy * dy + dz * dz

        if distSq >= radius * radius then
            -1.0
        else
            let dist = sqrt distSq
            let mutable nx = 0.0
            let mutable ny = 1.0
            let mutable nz = 0.0

            if dist > 1e-6 then
                nx <- dx / dist
                ny <- dy / dist
                nz <- dz / dist
            else
                // Kugelmittelpunkt liegt in der Box: vom Mittelpunkt weg zur Boxmitte
                let len = sqrt (lx * lx + ly * ly + lz * lz)

                if len > 1e-6 then
                    nx <- -lx / len
                    ny <- -ly / len
                    nz <- -lz / len

            // Normale zurueck in Weltkoordinaten drehen
            let rx = ship.Rotation.X
            let ry = ship.Rotation.Y
            let rz = ship.Rotation.Z
            let rw = ship.Rotation.W
            let tx = 2.0 * (ry * nz - rz * ny)
            let ty = 2.0 * (rz * nx - rx * nz)
            let tz = 2.0 * (rx * ny - ry * nx)
            out.[0] <- float32 (nx + rw * tx + (ry * tz - rz * ty))
            out.[1] <- float32 (ny + rw * ty + (rz * tx - rx * tz))
            out.[2] <- float32 (nz + rw * tz + (rx * ty - ry * tx))
            radius - dist

    /// Schreibt die drei Achsen einer Orientierung zeilenweise nach out[0..8].
    let private writeAxes (q: Quat) (out: JS.Float32Array) =
        let x = q.X
        let y = q.Y
        let z = q.Z
        let w = q.W
        out.[0] <- float32 (1.0 - 2.0 * (y * y + z * z))
        out.[1] <- float32 (2.0 * (x * y + w * z))
        out.[2] <- float32 (2.0 * (x * z - w * y))
        out.[3] <- float32 (2.0 * (x * y - w * z))
        out.[4] <- float32 (1.0 - 2.0 * (x * x + z * z))
        out.[5] <- float32 (2.0 * (y * z + w * x))
        out.[6] <- float32 (2.0 * (x * z + w * y))
        out.[7] <- float32 (2.0 * (y * z - w * x))
        out.[8] <- float32 (1.0 - 2.0 * (x * x + y * y))

    /// OBB gegen OBB nach dem Separating Axis Theorem: Zwei konvexe Koerper
    /// ueberlappen genau dann, wenn auf KEINER der 15 Kandidatenachsen (3 + 3
    /// Flaechennormalen, 9 Kantenkreuzprodukte) eine Luecke zwischen ihren
    /// Projektionen liegt.
    let obbObb (a: Ship) (b: Ship) : bool =
        writeAxes a.Rotation axesA
        writeAxes b.Rotation axesB
        let ea0 = a.ObbHalf.X
        let ea1 = a.ObbHalf.Y
        let ea2 = a.ObbHalf.Z
        let eb0 = b.ObbHalf.X
        let eb1 = b.ObbHalf.Y
        let eb2 = b.ObbHalf.Z

        // Boxmittelpunkte in Weltkoordinaten: Position + R * ObbCenter
        let acx =
            a.Position.X
            + float axesA.[0] * a.ObbCenter.X
            + float axesA.[3] * a.ObbCenter.Y
            + float axesA.[6] * a.ObbCenter.Z

        let acy =
            a.Position.Y
            + float axesA.[1] * a.ObbCenter.X
            + float axesA.[4] * a.ObbCenter.Y
            + float axesA.[7] * a.ObbCenter.Z

        let acz =
            a.Position.Z
            + float axesA.[2] * a.ObbCenter.X
            + float axesA.[5] * a.ObbCenter.Y
            + float axesA.[8] * a.ObbCenter.Z

        let bcx =
            b.Position.X
            + float axesB.[0] * b.ObbCenter.X
            + float axesB.[3] * b.ObbCenter.Y
            + float axesB.[6] * b.ObbCenter.Z

        let bcy =
            b.Position.Y
            + float axesB.[1] * b.ObbCenter.X
            + float axesB.[4] * b.ObbCenter.Y
            + float axesB.[7] * b.ObbCenter.Z

        let bcz =
            b.Position.Z
            + float axesB.[2] * b.ObbCenter.X
            + float axesB.[5] * b.ObbCenter.Y
            + float axesB.[8] * b.ObbCenter.Z

        // rot[i*3+j] = Achse i von A . Achse j von B  (B ausgedrueckt im System von A)
        for i in 0..2 do
            for j in 0..2 do
                let r =
                    float axesA.[i * 3] * float axesB.[j * 3]
                    + float axesA.[i * 3 + 1] * float axesB.[j * 3 + 1]
                    + float axesA.[i * 3 + 2] * float axesB.[j * 3 + 2]

                rot.[i * 3 + j] <- float32 r
                // Epsilon faengt nahezu parallele Kanten ab (Kreuzprodukt ~ 0)
                absRot.[i * 3 + j] <- float32 (abs r + 1e-5)

        // Verbindungsvektor der Mittelpunkte im System von A
        let dx = bcx - acx
        let dy = bcy - acy
        let dz = bcz - acz
        let t0 = dx * float axesA.[0] + dy * float axesA.[1] + dz * float axesA.[2]
        let t1 = dx * float axesA.[3] + dy * float axesA.[4] + dz * float axesA.[5]
        let t2 = dx * float axesA.[6] + dy * float axesA.[7] + dz * float axesA.[8]

        let r00 = float rot.[0]
        let r01 = float rot.[1]
        let r02 = float rot.[2]
        let r10 = float rot.[3]
        let r11 = float rot.[4]
        let r12 = float rot.[5]
        let r20 = float rot.[6]
        let r21 = float rot.[7]
        let r22 = float rot.[8]
        let a00 = float absRot.[0]
        let a01 = float absRot.[1]
        let a02 = float absRot.[2]
        let a10 = float absRot.[3]
        let a11 = float absRot.[4]
        let a12 = float absRot.[5]
        let a20 = float absRot.[6]
        let a21 = float absRot.[7]
        let a22 = float absRot.[8]

        // Achsen von A
        if abs t0 > ea0 + eb0 * a00 + eb1 * a01 + eb2 * a02 then false
        elif abs t1 > ea1 + eb0 * a10 + eb1 * a11 + eb2 * a12 then false
        elif abs t2 > ea2 + eb0 * a20 + eb1 * a21 + eb2 * a22 then false
        // Achsen von B
        elif abs (t0 * r00 + t1 * r10 + t2 * r20) > ea0 * a00 + ea1 * a10 + ea2 * a20 + eb0 then false
        elif abs (t0 * r01 + t1 * r11 + t2 * r21) > ea0 * a01 + ea1 * a11 + ea2 * a21 + eb1 then false
        elif abs (t0 * r02 + t1 * r12 + t2 * r22) > ea0 * a02 + ea1 * a12 + ea2 * a22 + eb2 then false
        // Kreuzprodukte A0 x B0, A0 x B1, A0 x B2
        elif abs (t2 * r10 - t1 * r20) > ea1 * a20 + ea2 * a10 + eb1 * a02 + eb2 * a01 then false
        elif abs (t2 * r11 - t1 * r21) > ea1 * a21 + ea2 * a11 + eb0 * a02 + eb2 * a00 then false
        elif abs (t2 * r12 - t1 * r22) > ea1 * a22 + ea2 * a12 + eb0 * a01 + eb1 * a00 then false
        // A1 x B0, A1 x B1, A1 x B2
        elif abs (t0 * r20 - t2 * r00) > ea0 * a20 + ea2 * a00 + eb1 * a12 + eb2 * a11 then false
        elif abs (t0 * r21 - t2 * r01) > ea0 * a21 + ea2 * a01 + eb0 * a12 + eb2 * a10 then false
        elif abs (t0 * r22 - t2 * r02) > ea0 * a22 + ea2 * a02 + eb0 * a11 + eb1 * a10 then false
        // A2 x B0, A2 x B1, A2 x B2
        elif abs (t1 * r00 - t0 * r10) > ea0 * a10 + ea1 * a00 + eb1 * a22 + eb2 * a21 then false
        elif abs (t1 * r01 - t0 * r11) > ea0 * a11 + ea1 * a01 + eb0 * a22 + eb2 * a20 then false
        elif abs (t1 * r02 - t0 * r12) > ea0 * a12 + ea1 * a02 + eb0 * a21 + eb1 * a20 then false
        else true
