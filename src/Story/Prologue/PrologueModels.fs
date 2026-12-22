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
        let ring z rx ry = ProceduralMeshes.ring(12, 0.0, 0.0, z, rx, ry)
        b.Loft([| ring -2.1 0.55 0.45; ring -1.2 1.28 1.06; ring 1.15 1.28 1.06; ring 2.1 0.72 0.62 |], true, true, StealthLivery.obsidian)
        // Panzerbänder in Tarn-Schiefergrau
        for z in [ -0.9; 0.75 ] do
            b.Loft([| ring z 1.33 1.11; ring (z + 0.34) 1.33 1.11 |], false, false, StealthLivery.slate)
        // Umlaufende matte Cyan-Signaturnaht
        b.Loft([| ring -0.16 1.35 1.13; ring -0.02 1.35 1.13 |], false, false, StealthLivery.cyanDim)
        // Rauchglas-Sichtluke vorn & seitliche Kufen
        b.Box(v 0.0 0.72 -1.25, v 0.62 0.24 0.42, StealthLivery.canopy)
        for sx in [ -1.0; 1.0 ] do
            b.Box(v (sx * 1.16) -0.58 0.0, v 0.16 0.18 1.55, StealthLivery.gunmetal)
            b.Box(v (sx * 1.31) 0.12 -0.25, v 0.05 0.06 0.95, StealthLivery.cyan)
        // Rotes Notbake-Lichtmodul oben
        b.Box(v 0.0 1.18 0.18, v 0.22 0.18 0.26, MeshColor.glow 1.0 0.14 0.10 0.95)
        b.Build()

    // ---------------------------------------------------------------------------------
    //  WebGL2-Batches, Kamera & Rendering
    // ---------------------------------------------------------------------------------

    type Batches =
        { Wraith: InstanceBatch
          Spectre: InstanceBatch
          Capsule: InstanceBatch
          Tug: InstanceBatch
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
            [| AetherWingMeshes.margay (), 24
               AetherWingMeshes.ocelot (), 28
               AetherWingMeshes.caracal (), 20
               AetherFleetMeshes.serval (), 6
               AetherFleetMeshes.gepard (), 4
               AetherFleetMeshes.panther (), 2
               AetherFleetMeshes.smilodon (), 2 |]
        { Wraith = mkBatch renderer (StealthWingMeshes.wraith ()) 1 56.0 0.42
          Spectre = mkBatch renderer (StealthFleetMeshes.spectre ()) 1 56.0 0.42
          Capsule = mkBatch renderer (obsidianCapsuleMesh ()) 1 52.0 0.40
          Tug = mkBatch renderer (CivilTrafficMeshes.tug ()) 1 32.0 0.26
          Allies =
            [| mkBatch renderer (FtaMeshes.osmium ()) 1 36.0 0.28
               mkBatch renderer (FtaMeshes.wolfram ()) 1 34.0 0.26
               mkBatch renderer (FtaMeshes.iridium ()) 1 34.0 0.26
               mkBatch renderer (FtaMeshes.rhodium ()) 1 38.0 0.30
               mkBatch renderer (FtaMeshes.beryllium ()) 1 42.0 0.32
               mkBatch renderer (FtaMeshes.niob ()) 1 42.0 0.32 |]
          Enemies = enemyModels |> Array.mapi (fun i (mesh, count) ->
              if i < 3 then mkBatch renderer mesh count 68.0 0.52
              elif i < 5 then mkBatch renderer mesh count 66.0 0.50
              else mkBatch renderer mesh count 64.0 0.48)
          Monitor = TargetMonitor.create renderer (enemyModels |> Array.map (fst >> TargetMonitor.bounds)) }
