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
         elif index = ShipCatalog.Khar then [| ShipHardpoints.kharGunLeft; ShipHardpoints.kharGunRight |]
         elif index = ShipCatalog.Zhir then [| ShipHardpoints.zhirGunLeft; ShipHardpoints.zhirGunRight |]
         elif index = ShipCatalog.Mhor then [| ShipHardpoints.mhorGunLeft; ShipHardpoints.mhorGunRight |]
         elif index = ShipCatalog.Skir then [| ShipHardpoints.skirGunLeft; ShipHardpoints.skirGunRight |]
         elif index = ShipCatalog.Nesh then [| ShipHardpoints.neshGunLeft; ShipHardpoints.neshGunRight |]
         elif index = ShipCatalog.Vrak then [| ShipHardpoints.vrakGunLeft; ShipHardpoints.vrakGunRight |]
         else [| ShipHardpoints.playerGunLeft; ShipHardpoints.playerGunRight |])
        |> Array.map (fun gun -> gun + Vec3(0.0, -0.18, -0.19))

    /// Der Chitinrücken der Alien-Schiffe ist gewölbt. Dort neigt sich jedes Modul mit der Haut:
    /// `outward` ist ihre Steigung zur Flügelspitze, `aft` die zum Heck. Gebaute Rümpfe sind an
    /// ihren Fassungen eben.
    let private lean index family (socket: Vec3) =
        let tilt outward aft =
            let n = Vec3.normalize (Vec3(-outward * float (sign socket.X), 1.0, -aft))
            Quat.fromAxisAngle (Vec3.normalize (Vec3(n.Z, 0.0, -n.X))) (acos n.Y)
        match family with
        | 1 when index = ShipCatalog.Khar -> tilt -0.013 0.170
        | 2 when index = ShipCatalog.Khar -> tilt -0.275 0.105
        | 3 when index = ShipCatalog.Khar -> tilt 0.0 -0.136
        | 1 when index = ShipCatalog.Zhir -> tilt -0.45 0.22
        | 2 when index = ShipCatalog.Zhir -> tilt -0.88 0.40
        | 3 when index = ShipCatalog.Zhir -> tilt 0.0 -0.30
        | 1 when index = ShipCatalog.Mhor -> tilt -0.275 0.133
        | 2 when index = ShipCatalog.Mhor -> tilt -0.35 -0.27
        | 3 when index = ShipCatalog.Mhor -> tilt 0.0 0.37
        | 1 when index = ShipCatalog.Skir -> tilt -0.334 0.109
        | 2 when index = ShipCatalog.Skir -> tilt -0.048 -0.006
        | 3 when index = ShipCatalog.Skir -> tilt 0.0 -0.102
        | 1 when index = ShipCatalog.Nesh -> tilt -0.443 0.382
        | 2 when index = ShipCatalog.Nesh -> tilt -0.320 -0.048
        | 3 when index = ShipCatalog.Nesh -> tilt 0.0 0.017
        | 1 when index = ShipCatalog.Vrak -> tilt 0.309 0.093
        | 2 when index = ShipCatalog.Vrak -> tilt 0.347 0.064
        | 3 when index = ShipCatalog.Vrak -> tilt 0.0 0.226
        | _ -> Quat.identity

    // Each row follows the skin of one hull (PlayerMeshes). The turret flange and freight bays stay clear.
    let private mounts =
        PlayerMeshes.hulls |> Array.mapi (fun i hull ->
            [| guns i; hull.Shield; hull.Armour; [| hull.Relay |] |]
            |> Array.mapi (fun family sockets -> sockets |> Array.map (fun socket -> socket, lean i family socket)))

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
            for socket, lean in sockets.[family] do
                let shrink = family = 0 && fleet.Active <> ShipCatalog.Daa && fleet.Active <> ShipCatalog.Raupe
                // Die leichten Jäger der Schen tragen alle Module eine Nummer kleiner.
                let scale =
                    if shrink then 0.76
                    elif fleet.Active = ShipCatalog.Zhir || fleet.Active = ShipCatalog.Skir then 0.72
                    elif fleet.Active = ShipCatalog.Nesh || fleet.Active = ShipCatalog.Vrak then 0.80
                    else 1.0
                let pivot = if shrink then socket + Vec3(0.0,0.18,0.19)*(1.0-scale) else socket
                let mounted = position + Quat.rotateVec3 rotation pivot
                InstanceBatch.push batch mounted (rotation * lean) (Vec3.one*scale) tint tint tint (flash * 0.25)
            outfit.Visible.Add batch
        for family in 0 .. 2 do
            let rank = levels.[family]
            if rank > 0 then fit family outfit.Modules.[family].[rank - 1].Value
        if fleet.Kit = ShipCatalog.ShieldRelay then fit 3 outfit.Relay.Value
