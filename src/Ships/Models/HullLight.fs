namespace SpaceEngine

// =====================================================================================
//  HullLight.fs  -  eingebackenes Licht für die vier Serienschiffe
//
//  Dieselbe Rechnung wie bei den gewachsenen Rümpfen (XenoLight), aber für Lack und Stahl:
//  (a) Verdeckung: Unter Kränen, zwischen Gondeln und in Nischen wird die Farbe dunkel.
//  (b) Arbeitslicht: Scheinwerfer und Positionslichter färben das Blech daneben.
//  Beides hängt nur vom Rumpf ab und wird einmal beim Bauen gerechnet.
// =====================================================================================

open System
open Fable.Core

[<RequireQualifiedAccess>]
module HullLight =
    /// Dunkelster Rest an völlig verdeckten Stellen.
    let private floorShade = 0.26

    /// Backt Licht in Lack, Metall und Gummi. `keep` nennt Farben, die bleiben (Fugen, Rost und
    /// die Registermarke), `drives` die Düsen: Ihr Kern leuchtet nach hinten, nicht durchs Blech.
    let bake (keep: MeshColor[]) (drives: (Vec3 * float)[]) (mesh: MeshData) : MeshData =
        let data = mesh.Vertices
        let count = data.length / 10
        let at n k = float data.[n * 10 + k]
        let mutable reach = 0.0
        for n in 0 .. count - 1 do
            reach <- max reach (at n 0 * at n 0 + at n 1 * at n 1 + at n 2 * at n 2)
        let reach = sqrt reach
        let free = XenoLight.openness data count reach
        let lamp n =
            drives |> Array.forall (fun (exit, radius) ->
                let dx, dy = at n 0 - exit.X, at n 1 - exit.Y
                at n 2 < exit.Z - 2.2 * radius || dx * dx + dy * dy > radius * radius * 1.1)
        let light = XenoLight.spill data count reach lamp
        let glow = JS.Constructors.Float32Array.Create 3
        let lift = 0.022 * reach
        for n in 0 .. count - 1 do
            let channel = at n 9
            let surface = Materials.surface channel
            let kept () =
                keep |> Array.exists (fun c ->
                    abs (at n 6 - c.R) < 1e-4 && abs (at n 7 - c.G) < 1e-4 && abs (at n 8 - c.B) < 1e-4)
            let plain = (surface = Materials.Paint && channel = 0.0) || surface = Materials.Metal || surface = Materials.Rubber
            if plain && not (surface = Materials.Paint && kept ()) then
                let shade = floorShade + (1.0 - floorShade) * Math.Pow(float free.[n], 1.10)
                light (at n 0 + at n 3 * lift) (at n 1 + at n 4 * lift) (at n 2 + at n 5 * lift) glow
                let peak = max (float glow.[0]) (max (float glow.[1]) (float glow.[2]))
                let power = 1.0 - exp (-1.5 * peak)
                for c in 0 .. 2 do
                    // Das Lampenlicht trifft auf Lack: Der Farbton des Blechs bleibt zur Hälfte.
                    let own = at n (6 + c) * shade
                    let lit = float glow.[c] / max 1e-6 peak * (0.10 + 1.6 * at n (6 + c))
                    data.[n * 10 + 6 + c] <- float32 (own + lit * 0.55 * power)
                if surface = Materials.Paint then
                    data.[n * 10 + 9] <- float32 (0.42 * power * power)
        mesh
