namespace SpaceEngine

// =====================================================================================
//  StealthSkin.fs  -  Tarnhaut der Geheimflotte »Die Unbekannten«
//
//  Alle zehn Schiffe tragen dieselbe Oberfläche: Absorbertafeln mit Sägezahnstößen, deren
//  Maß mit dem Rumpf wächst, und eingebackenes Licht aus den Fugen (HullLight). Die Bauer
//  in StealthWingMeshes und StealthFleetMeshes liefern den Rumpf ohne dieses Licht, damit
//  Blender seine Schatten selbst werfen kann.
// =====================================================================================

[<RequireQualifiedAccess>]
module StealthSkin =
    /// Tafelmaß gegenüber einem Jäger, aus der halben Länge des Rumpfs in Metern.
    let plating reach = if reach < 12.0 then 1.0 elif reach < 70.0 then 3.0 else 6.5

    /// Kennzahl im Shader: -(4 + Tafelmaß). Serienschiffe belegen -4.
    let material reach = -(4.0 + plating reach)

    /// Batch mit eingebackenem Licht und Tarnhaut.
    let batch (renderer: Renderer) (drives: (Vec3 * float)[]) (reach: float) capacity (mesh: MeshData) =
        let lit = HullLight.bake [| StealthLivery.seam |] drives mesh
        let batch = Renderer.createBatch renderer (Renderer.createMesh renderer lit) capacity Opaque
        batch.Shininess <- 56.0
        batch.Specular <- 0.42
        batch.Material <- material reach
        batch
