namespace SpaceEngine

open System
open Fable.Core

// -------------------------------------------------------------------------------------
//  Object Pools
// -------------------------------------------------------------------------------------

/// Laser-Bolts. Pro Bolt: [x, y, z, vx, vy, vz, qx, qy, qz, qw, Restlebensdauer, Schaden]
type LaserPool =
    { Data: JS.Float32Array
      Team: JS.Uint8Array
      Piercing: JS.Uint8Array
      /// Waffenwirkung zum Schusszeitpunkt, unabhängig von späteren Kit-Wechseln.
      ShotEffect: JS.Uint8Array
      /// Quelle des Bolts (CombatVfx.Owner*), nur fuer die Darstellung. Wird nicht
      /// gespeichert: geladene Bolts zeigen die Standardfarbe ihres Teams.
      Owner: JS.Uint8Array
      /// Weg einer Klinge (ZhirSystems.Outbound, Homeward), 0 bei gewöhnlichen Bolzen.
      Leg: JS.Uint8Array
      /// Schiffe, die eine Klinge auf diesem Weg schon geschnitten hat. Ein Bit je Ziel.
      Cuts: JS.Int32Array
      /// Witterung einer Klinge: ihr zuletzt geschnittenes Ziel plus eins, 0 ohne Treffer.
      Prey: JS.Uint8Array
      Capacity: int
      mutable Count: int }

[<RequireQualifiedAccess>]
module LaserPool =

    [<Literal>]
    let Stride = 12

    let create (capacity: int) : LaserPool =
        { Data = JS.Constructors.Float32Array.Create(capacity * Stride)
          Team = JS.Constructors.Uint8Array.Create capacity
          Piercing = JS.Constructors.Uint8Array.Create capacity
          ShotEffect = JS.Constructors.Uint8Array.Create capacity
          Owner = JS.Constructors.Uint8Array.Create capacity
          Leg = JS.Constructors.Uint8Array.Create capacity
          Cuts = JS.Constructors.Int32Array.Create capacity
          Prey = JS.Constructors.Uint8Array.Create capacity
          Capacity = capacity
          Count = 0 }

    /// Belegt den naechsten freien Platz. Liefert false, wenn der Pool voll ist
    /// (der Schuss entfaellt dann einfach - es wird nie nachallokiert).
    let spawn
        (pool: LaserPool)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (qx: float)
        (qy: float)
        (qz: float)
        (qw: float)
        (damage: float)
        (team: Team)
        : bool =
        if pool.Count >= pool.Capacity then
            false
        else
            let o = pool.Count * Stride
            let d = pool.Data
            d.[o] <- float32 x
            d.[o + 1] <- float32 y
            d.[o + 2] <- float32 z
            d.[o + 3] <- float32 vx
            d.[o + 4] <- float32 vy
            d.[o + 5] <- float32 vz
            d.[o + 6] <- float32 qx
            d.[o + 7] <- float32 qy
            d.[o + 8] <- float32 qz
            d.[o + 9] <- float32 qw
            d.[o + 10] <- float32 Combat.LaserLife
            d.[o + 11] <- float32 damage
            pool.Team.[pool.Count] <- byte team
            pool.Piercing.[pool.Count] <- 0uy
            pool.ShotEffect.[pool.Count] <- byte (if team = Team.Enemy then ShipBreakup.Cause.Hostile else ShipBreakup.Cause.Laser)
            pool.Owner.[pool.Count] <- 0uy
            pool.Leg.[pool.Count] <- 0uy
            pool.Cuts.[pool.Count] <- 0
            pool.Prey.[pool.Count] <- 0uy
            pool.Count <- pool.Count + 1
            true

    /// Merkt die Quelle des zuletzt erzeugten Bolts (direkt nach einem erfolgreichen spawn).
    let tag (pool: LaserPool) (owner: int) =
        if pool.Count > 0 then pool.Owner.[pool.Count - 1] <- byte owner

    /// Gibt den Platz frei: das letzte aktive Element rueckt nach.
    let kill (pool: LaserPool) (index: int) =
        let last = pool.Count - 1

        if index <> last then
            let d = pool.Data
            let src = last * Stride
            let dst = index * Stride

            for k in 0 .. Stride - 1 do
                d.[dst + k] <- d.[src + k]

            pool.Team.[index] <- pool.Team.[last]
            pool.Piercing.[index] <- pool.Piercing.[last]
            pool.ShotEffect.[index] <- pool.ShotEffect.[last]
            pool.Owner.[index] <- pool.Owner.[last]
            pool.Leg.[index] <- pool.Leg.[last]
            pool.Cuts.[index] <- pool.Cuts.[last]
            pool.Prey.[index] <- pool.Prey.[last]

        pool.Count <- last

    /// Klingen dieser Quelle, die gerade unterwegs sind.
    let blades (pool: LaserPool) (owner: int) =
        let mutable count = 0
        for i in 0 .. pool.Count - 1 do
            if pool.Leg.[i] <> 0uy && int pool.Owner.[i] = owner then count <- count + 1
        count
