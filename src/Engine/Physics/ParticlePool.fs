namespace SpaceEngine

open System
open Fable.Core

/// Art eines Partikels (bestimmt Mesh und Batch beim Rendern).
module ParticleKind =
    /// Additiver Leuchtpunkt (Funken, Feuerball), zur Kamera ausgerichtet.
    [<Literal>]
    let Glow = 0

    /// Beleuchtetes, taumelndes Truemmerstueck.
    [<Literal>]
    let Debris = 1

    /// Additiver Leuchtstrich entlang der Flugrichtung (Funken, gluehende Splitter).
    [<Literal>]
    let Streak = 2

    /// Sich ausdehnender Leuchtring (Stosswelle, Schildtreffer). Die Achse ist die
    /// Ringnormale; ohne Achse schaut der Ring zur Kamera. Groesse = Endradius.
    [<Literal>]
    let Ring = 3

    /// Nachgluehende Wolke: waechst langsam und verglimmt spaet.
    [<Literal>]
    let Smoke = 4

    /// Unsichtbarer Zuender einer Folgeexplosion (Groesse = Explosionsgroesse,
    /// r = Stufe, g = Zerstoerungsklasse, b = Waffenwirkung). Zuendet am Lebensende.
    [<Literal>]
    let Fuse = 5

    /// Ruhendes Spursegment. Die Achse enthält Richtung und Länge.
    [<Literal>]
    let MissileTrail = 6

/// Partikel. Pro Partikel:
/// [x, y, z, vx, vy, vz, Restleben, Gesamtleben, Groesse, r, g, b, Achse x, Achse y, Achse z]
type ParticlePool =
    { Data: JS.Float32Array
      Kind: JS.Uint8Array
      Capacity: int
      mutable Count: int }

[<RequireQualifiedAccess>]
module ParticlePool =

    [<Literal>]
    let Stride = 15

    /// Abbremsung pro Sekunde (Funken und Truemmer kommen langsam zur Ruhe).
    [<Literal>]
    let private Drag = 1.3

    let create (capacity: int) : ParticlePool =
        { Data = JS.Constructors.Float32Array.Create(capacity * Stride)
          Kind = JS.Constructors.Uint8Array.Create capacity
          Capacity = capacity
          Count = 0 }

    /// Ist der Pool voll, wird der Partikel verworfen.
    let spawnAxis
        (pool: ParticlePool)
        (kind: int)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (life: float)
        (size: float)
        (r: float)
        (g: float)
        (b: float)
        (ax: float)
        (ay: float)
        (az: float)
        =
        if pool.Count < pool.Capacity then
            let o = pool.Count * Stride
            let d = pool.Data
            d.[o] <- float32 x
            d.[o + 1] <- float32 y
            d.[o + 2] <- float32 z
            d.[o + 3] <- float32 vx
            d.[o + 4] <- float32 vy
            d.[o + 5] <- float32 vz
            d.[o + 6] <- float32 life
            d.[o + 7] <- float32 life
            d.[o + 8] <- float32 size
            d.[o + 9] <- float32 r
            d.[o + 10] <- float32 g
            d.[o + 11] <- float32 b
            d.[o + 12] <- float32 ax
            d.[o + 13] <- float32 ay
            d.[o + 14] <- float32 az
            pool.Kind.[pool.Count] <- byte kind
            pool.Count <- pool.Count + 1

    let spawn pool kind x y z vx vy vz life size r g b =
        spawnAxis pool kind x y z vx vy vz life size r g b 0.0 0.0 0.0

    /// Bewegt alle Partikel und entfernt abgelaufene (swap-remove).
    let update (pool: ParticlePool) (dt: float) =
        let d = pool.Data
        let damping = exp (-Drag * dt)
        let mutable i = 0

        while i < pool.Count do
            let o = i * Stride
            let life = float d.[o + 6] - dt

            if life <= 0.0 then
                let last = pool.Count - 1

                if i <> last then
                    let src = last * Stride

                    for k in 0 .. Stride - 1 do
                        d.[o + k] <- d.[src + k]

                    pool.Kind.[i] <- pool.Kind.[last]

                pool.Count <- last
            // i bleibt stehen: auf dem Platz liegt jetzt ein anderer Partikel
            else
                d.[o + 6] <- float32 life
                let vx = float d.[o + 3] * damping
                let vy = float d.[o + 4] * damping
                let vz = float d.[o + 5] * damping
                d.[o + 3] <- float32 vx
                d.[o + 4] <- float32 vy
                d.[o + 5] <- float32 vz
                d.[o] <- float32 (float d.[o] + vx * dt)
                d.[o + 1] <- float32 (float d.[o + 1] + vy * dt)
                d.[o + 2] <- float32 (float d.[o + 2] + vz * dt)
                i <- i + 1
