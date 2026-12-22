namespace SpaceEngine

open System

module internal HudTargeting =
    open HudDrawing
    open HudMarkers

    let flightPlayer (world: World) =
        match world.Wingman with
        | Some mate when not world.Player.Alive && mate.Alive -> mate
        | _ -> world.Player

    /// Waffenachse auf Zieltiefe projizieren, damit die Verfolgerkamera keinen Zielfehler erzeugt.
    let projectSight (hud: HudState) viewProj (muzzle: Vec3) (forward: Vec3) depth =
        let aimDistance = if depth > 5.0 then min 800.0 depth else 800.0
        let sight = muzzle + forward * aimDistance
        project hud viewProj sight.X sight.Y sight.Z
        let aimVisible = hud.ClipW > 1e-3
        let aimX = if aimVisible then hud.ScreenX else hud.Width * 0.5
        let aimY = if aimVisible then hud.ScreenY else hud.Height * 0.5
        hud.SightX <- aimX
        hud.SightY <- aimY
        hud.SightOn <- aimVisible
        struct (aimX, aimY, aimVisible)

    /// Aktualisiert die Zielwahl vor dem Zeichnen und liefert den zuvor bestimmten Visierpunkt.
    let prepareFlight (hud: HudState) (viewProj: Mat4) (world: World) alpha (playerPosition: Vec3) (playerRotation: Quat) sortie =
        let player = flightPlayer world
        let enemies = world.Enemies
        // ---- Zielpunkt des Schiffs (Fadenkreuz) ----
        let forward = Quat.forward playerRotation
        // In der Verfolgerkamera entsteht bei nahen Zielen Parallaxe. Das Visier
        // zeigt die Schussachse auf Zieltiefe, ohne die Geschosse zu lenken.
        let muzzle = playerPosition + Quat.rotateVec3 playerRotation ((player.GunLeft + player.GunRight) * 0.5)
        let focus = SubsystemTarget.resolve world hud.Target
        let depth =
            if hud.Target >= 0 && hud.Target < enemies.Length && enemies.[hud.Target].Alive && HudRadar.visibleContact hud hud.Target then
                Vec3.dot (enemies.[hud.Target].Position - muzzle) forward
            else 0.0
        let struct (aimX, aimY, aimVisible) =
            match focus with
            | Some (_, SubsystemTarget.Exposed aim) when aim.Depth > 10.0 ->
                projectSight hud viewProj playerPosition forward aim.Depth
            | _ -> projectSight hud viewProj muzzle forward depth

        // ---- Zielerfassung: manuell gewaehltes Ziel bleibt bestehen, solange es lebt;
        //      sonst der Gegner, der dem Fadenkreuz am naechsten liegt.
        let mutable target = -1

        if hud.ManualLock && hud.Target >= 0 && hud.Target < enemies.Length && enemies.[hud.Target].Alive then
            if HudRadar.visibleContact hud hud.Target then target <- hud.Target
        else
            hud.ManualLock <- false
            let mutable bestScore = Double.MaxValue

            for i in 0 .. enemies.Length - 1 do
                let enemy = enemies.[i]

                if enemy.Alive && HudRadar.visibleContact hud i then
                    let ex = enemy.PrevPosition.X + (enemy.Position.X - enemy.PrevPosition.X) * alpha
                    let ey = enemy.PrevPosition.Y + (enemy.Position.Y - enemy.PrevPosition.Y) * alpha
                    let ez = enemy.PrevPosition.Z + (enemy.Position.Z - enemy.PrevPosition.Z) * alpha
                    project hud viewProj ex ey ez
                    let dx = ex - playerPosition.X
                    let dy = ey - playerPosition.Y
                    let dz = ez - playerPosition.Z
                    let distance = sqrt (dx * dx + dy * dy + dz * dz)

                    let mutable candidate =
                        if onScreen hud then
                            let sx = hud.ScreenX - aimX
                            let sy = hud.ScreenY - aimY
                            sqrt (sx * sx + sy * sy)
                        else
                            10000.0 + distance

                    if i = hud.Target then
                        candidate <- candidate * 0.6

                    if candidate < bestScore then
                        bestScore <- candidate
                        target <- i

        hud.Target <- target

        hud.InCombat <- sortie || (target >= 0 && enemies |> Array.exists (fun e ->
            e.Alive && Vec3.distanceSq e.Position playerPosition <= LeadRange*LeadRange))
        struct (aimX, aimY, aimVisible, focus)
