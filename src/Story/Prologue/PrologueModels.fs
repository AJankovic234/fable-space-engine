namespace SpaceEngine

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

[<RequireQualifiedAccess>]
module PrologueModels =
    open PrologueSimulation

    // Kompakte, dunkel-obsidiane Piloten-Kapsel mit matter Cyan-Naht & rotem Notlicht (~4,2 m).
    // Passt sauber zwischen die hydraulischen Greifarme von CivilTrafficMeshes.tug.
    let obsidianCapsuleMesh () : MeshData =
        let b = MeshBuilder()
        let ring z rx ry = ProceduralMeshes.ring(24, 0.0, 0.0, z, rx, ry)
        b.Loft([| ring -2.1 0.55 0.45; ring -2.0 0.77 0.62; ring -1.42 1.17 0.96
                  ring -1.2 1.28 1.06; ring 1.15 1.28 1.06; ring 1.86 0.97 0.83
                  ring 2.1 0.72 0.62 |], true, true, StealthLivery.obsidian)
        let alloy = MeshColor.rgb 0.26 0.29 0.33
        let rim z r = ring z r (0.82 * r)
        b.Loft([| rim -2.12 0.57; rim -2.01 0.77 |], false, false, alloy)
        b.Loft([| rim -2.14 0.49; rim -2.11 0.55 |], true, false, StealthLivery.canopy)
        // Gefaste Schalen zwischen den Spannbändern, mit Fugen und Wartungsdeckeln.
        let point a z = v (1.28 * cos a) (1.06 * sin a) z
        for i in 0 .. 11 do
            let a = Math.PI * float i / 6.0
            let n = v (cos a) (sin a) 0.0
            for z0, z1 in [-0.54, -0.15; 0.01, 0.73] do
                let arc z = [|for offset in [-0.24; 0.0; 0.24] -> point (a + offset) z |]
                let panel = Array.append (arc z0) (Array.rev (arc z1))
                let color = if i % 3 = 0 then StealthLivery.gunmetal else StealthLivery.slate
                ProceduralMeshes.armorPanel b panel n 0.035 color StealthLivery.obsidian
        // Panzerbänder in Tarn-Schiefergrau
        for z in [ -0.9; 0.75 ] do
            b.Loft([| ring z 1.33 1.11; ring (z + 0.34) 1.33 1.11 |], false, false, StealthLivery.slate)
            for edge in [z; z + 0.29] do
                b.Loft([| ring edge 1.35 1.13; ring (edge + 0.05) 1.35 1.13 |], false, false, StealthLivery.gunmetal)
            for i in 0 .. 11 do
                let a = Math.PI * float i / 6.0
                b.Box(v (1.33 * cos a) (1.11 * sin a) (z + 0.16), v 0.045 0.045 0.06, MeshColor.rgb 0.46 0.42 0.34)
        // Umlaufende matte Cyan-Signaturnaht
        b.Loft([| ring -0.10 1.33 1.11; ring -0.045 1.33 1.11 |], false, false, StealthLivery.cyanDim)
        // Rauchglas-Sichtluke vorn & seitliche Kufen
        b.Loft([| ProceduralMeshes.ring(12, 0.0, 0.63, -1.84, 0.38, 0.16)
                  ProceduralMeshes.ring(12, 0.0, 0.84, -1.38, 0.65, 0.21)
                  ProceduralMeshes.ring(12, 0.0, 0.91, -1.10, 0.58, 0.20) |], true, true, StealthLivery.canopy)
        b.Box(v 0.0 0.0 2.12, v 0.38 0.28 0.045, StealthLivery.gunmetal)
        for i in -2 .. 2 do
            b.Box(v 0.0 (float i * 0.09) 2.18, v 0.32 0.019 0.03, StealthLivery.obsidian)
        for sx in [ -1.0; 1.0 ] do
            b.Box(v (sx * 1.16) -0.58 0.0, v 0.16 0.18 1.55, StealthLivery.gunmetal)
            for z in [ -1.06; -0.37; 0.34 ] do
                b.Box(v (sx * 1.32) 0.12 z, v 0.026 0.021 0.21, StealthLivery.cyanDim)
            for z in [-0.62; 0.50] do
                b.Box(v (sx * 0.45) 1.00 z, v 0.09 0.09 0.06, StealthLivery.gunmetal)
            b.Box(v (sx * 0.45) 1.10 -0.06, v 0.044 0.045 0.62, MeshColor.rgb 0.78 0.32 0.045)
        // Die dunkle Glaslinse leuchtet nur mit dem Doppelpuls im Renderer.
        let lens y r = ProceduralMeshes.ring(16, 0.0, 0.0, y, r, r) |> Array.map (fun p -> v p.X p.Z (0.18 - p.Y))
        b.Loft([| lens 1.04 0.29; lens 1.16 0.29; lens 1.20 0.22 |], true, true, alloy)
        b.Loft([| lens 1.2 0.19; lens 1.30 0.19; lens 1.36 0.11 |], false, true, MeshColor.rgb 0.38 0.008 0.006)
        b.Build()

    // Zwei gespiegelte Schlitten in den Gabeln der Kalten Ader. Lokaler Ursprung
    // ist die Gummikante am Druckkörper, die Kolben verschwinden im Führungsblock.
    let private grappleShoe () =
        let b = MeshBuilder()
        let steel = MeshColor.rgb 0.31 0.34 0.36
        let yellow = MeshColor.rgb 0.72 0.29 0.045
        let rubber = MeshColor.rgb 0.023 0.025 0.029
        b.Box(v 0.32 0.0 0.0, v 0.22 0.62 1.01, yellow)
        for z in [-0.68; 0.68] do
            b.Box(v 0.09 0.0 z, v 0.09 0.52 0.32, rubber)
            b.Box(v 0.62 0.0 z, v 0.18 0.44 0.33, StealthLivery.gunmetal)
            let shaft x r = ProceduralMeshes.ring(12, 0.0, 0.0, x, r, r) |> Array.map (fun p -> v p.Z p.X (z + p.Y))
            b.Loft([| shaft 0.64 0.21; shaft 4.12 0.21 |], true, true, steel)
            for x in [0.95; 1.18; 1.41] do
                b.Loft([| shaft x 0.24; shaft (x + 0.08) 0.24 |], true, true, rubber)
            b.Box(v 0.75 0.0 z, v 0.09 0.33 0.31, yellow)
        for i in -1 .. 1 do
            b.Box(v 0.32 0.62 (0.28 * float i), v 0.22 0.016 0.07, rubber)
        b.Build()

    let private grappleGuide () =
        let b = MeshBuilder()
        for z in [-0.68; 0.68] do
            b.Box(v 0.0 0.0 z, v 1.42 0.38 0.39, StealthLivery.gunmetal)
            for x in [-1.25; 0.0; 1.25] do
                b.Box(v x 0.0 z, v 0.10 0.43 0.44, MeshColor.rgb 0.56 0.22 0.025)
        b.Box(v 0.34 0.0 0.0, v 0.33 0.50 0.88, StealthLivery.slate)
        b.Build()

    // ---------------------------------------------------------------------------------
    //  WebGL2-Batches, Kamera & Rendering
    // ---------------------------------------------------------------------------------

    type Batches =
        { Wraith: InstanceBatch
          Spectre: InstanceBatch
          Capsule: InstanceBatch
          Tug: InstanceBatch
          Shoes: InstanceBatch
          Guides: InstanceBatch
          Allies: InstanceBatch[]
          Enemies: InstanceBatch[]
          Monitor: TargetMonitor.Monitor }

    let private mkBatch (renderer: Renderer) (mesh: MeshData) cap shine spec =
        let b = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) cap Opaque
        b.Shininess <- shine
        b.Specular <- spec
        b

    let createBatches (renderer: Renderer) : Batches =
        let enemyModels =
            [| AetherWingMeshes.margay (), 32
               AetherWingMeshes.ocelot (), 28
               AetherWingMeshes.caracal (), 32
               AetherFleetMeshes.serval (), 14
               AetherFleetMeshes.gepard (), 4
               AetherFleetMeshes.panther (), 8
               AetherFleetMeshes.smilodon (), 2 |]
        { Wraith = StealthSkin.batch renderer StealthWingMeshes.wraithDrives 9.3 3 (StealthWingMeshes.wraith ())
          Spectre = StealthSkin.batch renderer StealthFleetMeshes.spectreDrives 101.2 1 (StealthFleetMeshes.spectre ())
          Capsule = mkBatch renderer (obsidianCapsuleMesh ()) 1 52.0 0.40
          Tug = mkBatch renderer (CivilTrafficMeshes.tug ()) 1 32.0 0.26
          Shoes = mkBatch renderer (grappleShoe ()) 2 42.0 0.45
          Guides = mkBatch renderer (grappleGuide ()) 2 32.0 0.32
          Allies =
            [| mkBatch renderer (FtaMeshes.osmium ()) 1 36.0 0.28
               mkBatch renderer (FtaMeshes.wolfram ()) 1 34.0 0.26
               mkBatch renderer (FtaMeshes.iridium ()) 1 34.0 0.26
               mkBatch renderer (FtaMeshes.rhodium ()) 1 38.0 0.30
               mkBatch renderer (FtaMeshes.beryllium ()) 5 42.0 0.32
               mkBatch renderer (FtaMeshes.niob ()) 1 42.0 0.32 |]
          Enemies = enemyModels |> Array.mapi (fun i (mesh, count) ->
              if i < 3 then mkBatch renderer mesh count 68.0 0.52
              elif i < 5 then mkBatch renderer mesh count 66.0 0.50
              else mkBatch renderer mesh count 64.0 0.48)
          Monitor = TargetMonitor.create renderer (enemyModels |> Array.map (fst >> TargetMonitor.bounds)) }
