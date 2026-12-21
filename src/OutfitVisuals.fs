namespace SpaceEngine

type OutfitVisuals =
    { Modules: Lazy<InstanceBatch>[][]
      Barrels: Lazy<InstanceBatch>[]
      Relay: Lazy<InstanceBatch>
      Visible: ResizeArray<InstanceBatch> }

[<RequireQualifiedAccess>]
module OutfitVisuals =
    let create renderer =
        let batch geometry = lazy (
            let item = Renderer.createBatch renderer (Renderer.createMesh renderer (geometry ())) 16 Opaque
            item.Shininess <- 72.0
            item.Specular <- 0.55
            item)
        let tiers build = Array.init 3 (fun i -> batch (fun () -> build (i + 1)))
        { Modules = [| tiers UpgradeMeshes.laser; tiers UpgradeMeshes.shield; tiers UpgradeMeshes.armour |]
          Barrels = [|1;4;5;6;7;8;9;CombatVfx.ChenEffect|] |> Array.map (fun effect -> batch (fun () -> WeaponMeshes.create effect))
          Relay = batch UpgradeMeshes.relay
          Visible = ResizeArray<InstanceBatch>(5) }

    let private guns index =
        (if index = ShipCatalog.Daa then
            [| ShipHardpoints.daaMainLeft; ShipHardpoints.daaMainRight; ShipHardpoints.daaGunLeft; ShipHardpoints.daaGunRight |]
         elif index = ShipCatalog.Raupe then [| ShipHardpoints.raupeGunLeft; ShipHardpoints.raupeGunRight |]
         else [| ShipHardpoints.playerGunLeft; ShipHardpoints.playerGunRight |])
        |> Array.map (fun gun -> gun + Vec3(0.0, -0.18, -0.19))

    // Each row follows the skin of one hull (PlayerMeshes). The turret flange and freight bays stay clear.
    let private mounts =
        PlayerMeshes.hulls |> Array.mapi (fun i hull -> [| guns i; hull.Shield; hull.Armour; [| hull.Relay |] |])

    let clear outfit =
        for batch in outfit.Visible do InstanceBatch.clear batch
        outfit.Visible.Clear()

    let barrels outfit effect =
        let index = if effect = CombatVfx.ChenEffect then 7 else CombatVfx.weapon effect + 1
        let b = outfit.Barrels.[index].Value
        if b.Count = 0 then outfit.Visible.Add b
        b

    let push outfit fleet (levels: int[]) position rotation flash =
        let sockets = mounts.[fleet.Active]
        let tint = 1.0 + flash * 0.5
        let fit family (batch: InstanceBatch) =
            for socket in sockets.[family] do
                let shrink = family = 0 && fleet.Active <> ShipCatalog.Daa && fleet.Active <> ShipCatalog.Raupe
                let scale = if shrink then 0.76 else 1.0
                let pivot = if shrink then socket + Vec3(0.0,0.18,0.19)*(1.0-scale) else socket
                let mounted = position + Quat.rotateVec3 rotation pivot
                InstanceBatch.push batch mounted rotation (Vec3.one*scale) tint tint tint (flash * 0.25)
            outfit.Visible.Add batch
        for family in 0 .. 2 do
            let rank = levels.[family]
            if rank > 0 then fit family outfit.Modules.[family].[rank - 1].Value
        if fleet.Kit = ShipCatalog.ShieldRelay then fit 3 outfit.Relay.Value
