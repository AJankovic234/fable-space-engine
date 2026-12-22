namespace SpaceEngine

open Fable.Core

/// Zuschauersteuerung und Markierungen sind unabhängig vom simulierten Flug.
module CombatLabView =
    type Controls =
        { Mode: int; Yaw: float; Pitch: float; Zoom: float
          Forward: float; Side: float; Lift: float; Running: bool; mutable Wheel: float
          mutable FreeYaw: float; mutable FreePitch: float }

    [<Import("mountLab", "../../src/UI/lab-ui.js")>]
    let mount (load: CombatLab.State option -> unit) (exit: unit -> unit) : unit = jsNative

    [<Import("frameLab", "../../src/UI/lab-ui.js")>]
    let advance (elapsed: float) (afterStep: unit -> unit) : Controls = jsNative

    let private leader (side: CombatLab.Pilot[]) =
        let pilot = Array.tryFind (fun (p: CombatLab.Pilot) -> p.Ship.Alive) side
        (defaultArg pilot side.[0]).Ship

    let positionCamera (s: CombatLab.State) (camera: Camera) (c: Controls) aspect elapsed =
        let direction = Vec3(cos c.Pitch * sin c.Yaw, sin c.Pitch, cos c.Pitch * cos c.Yaw)
        let pilots = Array.append s.Blue s.Red
        let center = Array.fold (fun acc (p: CombatLab.Pilot) -> acc + p.Ship.Position) Vec3.zero pilots * (1.0 / float pilots.Length)
        camera.Fov <- 0.9
        match c.Mode with
        | 1 | 2 ->
            let ship = leader (if c.Mode = 1 then s.Blue else s.Red)
            let offset = Quat.rotateVec3 ship.Rotation direction
            camera.Position <- ship.Position + offset * (max 14.0 (ship.Radius * 4.0) * c.Zoom)
            camera.Rotation <- Quat.lookRotation (-offset) (Quat.up ship.Rotation)
        | 3 ->
            camera.Rotation <- Quat.lookRotation (-direction) Vec3.up
            let speed = elapsed * 120.0
            camera.Position <- camera.Position + Quat.right camera.Rotation * (c.Side * speed)
                                + Vec3.up * (c.Lift * speed) - direction * (c.Forward * speed + c.Wheel)
            c.Wheel <- 0.0
        | _ ->
            camera.Rotation <- Quat.lookRotation (-direction) Vec3.up
            let right, up = Quat.right camera.Rotation, Quat.up camera.Rotation
            let mutable distance = 28.0
            for p in pilots do
                let d = p.Ship.Position - center
                let width = (abs (Vec3.dot d right) + p.Ship.Radius) / (0.42 * aspect)
                let height = (abs (Vec3.dot d up) + p.Ship.Radius) / 0.25
                distance <- max distance (Vec3.dot d direction + max width height)
            camera.Position <- center + direction * (distance * c.Zoom)
        if c.Mode <> 3 then
            // Bei einem Wechsel zur freien Kamera bleiben Position und Blickziel erhalten.
            let back = -(Quat.forward camera.Rotation)
            c.FreeYaw <- atan2 back.X back.Z
            c.FreePitch <- asin (min 1.0 (max -1.0 back.Y))
        Camera.updateMatrices camera aspect
        center

    let drawMarkers (hud: Hud) viewProj (s: CombatLab.State) =
        Hud.clear hud
        let ctx = hud.Ctx
        ctx.save ()
        ctx.font <- "bold 12px ui-monospace, Consolas, monospace"
        ctx.textAlign <- "center"
        ctx.textBaseline <- "middle"
        let drawSide (pilots: CombatLab.Pilot[]) name color sign =
            for i in 0 .. pilots.Length - 1 do
                let ship = pilots.[i].Ship
                let pos = ship.Position
                Hud.project hud viewProj pos.X pos.Y pos.Z
                if ship.Alive && Hud.onScreen hud then
                    let offset = 15.0 + ship.Radius * hud.Height / hud.ClipW
                    let x, y = hud.ScreenX, hud.ScreenY + sign * offset
                    let suffix, half =
                        match ship.Systems.Power with
                        | CombatCore.Priority.Drive -> " · SCHUB", 42.0
                        | CombatCore.Priority.Shields -> " · SCHILD", 46.0
                        | _ -> "", 18.0
                    ctx.fillStyle <- U3.Case1 "rgba(2,10,20,0.82)"
                    ctx.fillRect (x-half,y-10.0,half*2.0,22.0)
                    ctx.fillStyle <- U3.Case1 color
                    ctx.fillText (name + string (i+1) + suffix,x,y-1.0)
                    ctx.fillRect (x-16.0,y+8.0,32.0 * ship.Hull / ship.MaxHull,2.0)
                    ctx.fillRect (x-1.0,y-sign*12.0,2.0,-sign*5.0)
        drawSide s.Blue "B" "#7ee1ff" -1.0
        drawSide s.Red "R" "#ff967d" 1.0
        ctx.restore ()
