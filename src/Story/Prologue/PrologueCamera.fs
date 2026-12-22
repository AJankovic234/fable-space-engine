namespace SpaceEngine

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

module internal PrologueCamera =
    open PrologueSimulation

    let private lookAtCamera (cam: Camera) (pos: Vec3) (target: Vec3) (fov: float) =
        cam.Position <- pos
        let dir = target - pos
        if Vec3.lengthSq dir > 1e-6 then
            cam.Rotation <- Quat.lookRotation (Vec3.normalize dir) Vec3.unitY
        cam.Fov <- fov


    let updateCameraWithLook (s: PrologueState) (cam: Camera) (dt: float) lookBack lookX lookY =
        match s.Phase with
        | Opening ->
            let t = s.PhaseTime
            let w = s.Wraith
            cam.Bank <- 0.0
            cam.Jolt <- Quat.identity
            if t < OpeningPing then
                // Totale: der ganze Verband in seiner Gefechtsformation, die Wraith wartet achtern.
                let u = t / OpeningPing
                lookAtCamera cam (Vec3.lerp (v -400.0 190.0 300.0) (v -330.0 160.0 235.0) u) (v 70.0 42.0 -170.0) 0.62
            elif t < OpeningAmbush then
                // Am Sektorrand taucht die Spectre ab.
                let u = (t - OpeningPing) / (OpeningAmbush - OpeningPing)
                lookAtCamera cam (Vec3.lerp (v 150.0 118.0 100.0) (v 158.0 120.0 84.0) u) s.SpectrePos (0.46 - 0.06 * u)
            elif t < OpeningImpact && s.Enemies.Count > 0 then
                // Von hinten durch den Angriffsverband: über die Ocelots hinweg zu den Jägerrotten,
                // weit voraus die Lichter des Verbands.
                let lead = s.Enemies.[0]
                let fwd, right, up = Quat.forward lead.Rotation, Quat.right lead.Rotation, Quat.up lead.Rotation
                let u = smooth ((t - OpeningAmbush) / (OpeningImpact - OpeningAmbush))
                let p = lead.Position + right * (-10.0 + 14.0 * u) + up * (6.0 + 1.0 * u) - fwd * (190.0 - 105.0 * u)
                lookAtCamera cam p (lead.Position + fwd * 800.0 + right * 25.0 - up * 30.0) 0.7
            elif t < OpeningLaunch then
                // Vom Verband aus: Die Salven kommen an.
                let u = (t - OpeningImpact) / (OpeningLaunch - OpeningImpact)
                lookAtCamera cam (Vec3.lerp (v -122.0 119.0 -525.0) (v -106.0 112.0 -500.0) u) (v 40.0 0.0 -250.0) 0.8
            else
                // Start: um die Wraith herum bis in die Verfolgerposition, mit der das Gefecht beginnt.
                let u = clamp 0.0 1.0 ((t - OpeningLaunch) / (OpeningDuration - OpeningLaunch))
                cam.ChaseOffset <- launchChase
                cam.CockpitOffset <- Vec3(0.0, 1.05, -3.35)
                Camera.snap cam w.Position w.Rotation
                let endPos, endRot, endFov = cam.Position, cam.Rotation, cam.Fov
                let k = smooth u
                let angle = 2.25 * (1.0 - k) + 0.06
                let radius = 27.0 - 12.0 * k
                let orbit = w.Position + v (sin angle * radius) (2.0 + 2.4 * k) (cos angle * radius)
                let pos = Vec3.lerp orbit endPos (smooth ((u - 0.6) / 0.4))
                let target = w.Position + v 0.0 1.0 (-40.0 * smooth ((u - 0.6) / 0.4))
                cam.Position <- pos
                cam.Rotation <- Quat.slerp (Quat.lookRotation (Vec3.normalize (target - pos)) Vec3.unitY) endRot (smooth ((u - 0.6) / 0.4))
                cam.Fov <- 0.75 + (endFov - 0.75) * k
        | Battle ->
            let w = s.Wraith
            // Die Eröffnung endet dicht am Heck der Wraith: Von dort fährt die Kamera in die Verfolgerposition zurück.
            let ease = if s.FromFilm then smooth (s.PhaseTime / battleEaseIn) else 1.0
            cam.ChaseOffset <- Vec3.lerp launchChase (Vec3(0.0, 5.4, 21.0)) ease
            cam.CockpitOffset <- Vec3(0.0, 1.05, -3.35)
            let reset = not s.BattleCameraSnapped || lookBack <> s.LookBack
            s.BattleCameraSnapped <- true
            s.LookBack <- lookBack
            let fwdSpeed = Vec3.dot w.Velocity (Quat.forward w.Rotation)
            let turn = w.YawRate / MaxYawRate
            Camera.followPilot cam w.Position w.Rotation (fwdSpeed / CruiseSpeed) turn w.Boost lookBack lookX lookY reset dt
            cam.Jolt <- if s.Shake > 0.01 then Camera.shakeRotation s.Shake s.TotalTime else Quat.identity
        | EmergencyJump ->
            let t = s.PhaseTime
            let w = s.Wraith
            let reel = t - jumpReelAt
            if reel < 3.5 then
                // Aus der Verfolgerposition um die getroffene Maschine herum bis dicht vor
                // die Kanzel. Dort übernimmt der Film mit dem Blick ins Cockpit.
                let u = smooth (t / jumpReelAt)
                let angle = 2.72 * u + 0.05 * max 0.0 reel
                let radius = 21.0 - 5.0 * u
                let p = w.Position + Quat.rotateVec3 w.Rotation (v (-sin angle * radius) (5.4 - 2.4 * u) (cos angle * radius))
                lookAtCamera cam p (w.Position + Quat.rotateVec3 w.Rotation (v 0.0 u (-2.5 * u))) (0.96 - 0.2 * u)
            else
                // Außenansicht des Films: dicht hinter dem Heck, der Riss öffnet sich voraus.
                let k = reel - 3.5
                let fwd = Quat.forward w.Rotation
                let p = w.Position - fwd * (13.0 + k * 2.6) + Vec3.unitY * (4.2 + k * 0.2)
                lookAtCamera cam p (w.Position + fwd * 14.0) (min 1.5 (0.96 + max 0.0 (k - 1.5) * 0.12))
            cam.Jolt <- if s.Shake > 0.01 then Camera.shakeRotation s.Shake s.TotalTime else Quat.identity
        | GuetselEject ->
            let t = s.PhaseTime
            let w = s.Wraith
            // Wie im Film: dicht achtern, leicht erhöht. Zwischen Ankunft und Auswurf hält die
            // Engine genau dieses Bild, wandert einmal nach steuerbord aus und kehrt zurück,
            // damit beide Schnitte zum Film auf derselben Einstellung liegen.
            let aft = v 1.5 4.5 17.0
            let camP =
                if t < arrivalEnd then w.Position + Vec3.lerp (v 1.5 7.0 40.0) aft (smooth (t / arrivalEnd))
                elif t < ejectReelAt then
                    let swing = sin (Math.PI * (t - arrivalEnd) / (ejectReelAt - arrivalEnd))
                    let angle = 0.5 * swing
                    let radius = 17.0 + 6.0 * swing
                    w.Position + v (1.5 + sin angle * radius) (4.5 + 2.5 * swing) (cos angle * radius)
                else w.Position + Vec3.lerp aft (v 7.0 5.5 27.0) (smooth ((t - ejectReelAt) / 2.2))
            let target =
                if s.WraithImploded then Vec3.lerp w.Position s.CapsulePos (smooth ((t - implodeAt) / 1.4) * 0.5 + 0.5)
                elif s.EjectEmitted then Vec3.lerp w.Position s.CapsulePos (0.5 * smooth ((t - ejectAt) / 1.2))
                else w.Position
            cam.Jolt <- if s.Shake > 0.01 then Camera.shakeRotation s.Shake s.TotalTime else Quat.identity
            lookAtCamera cam camP target 0.9
        | SalvagePickup ->
            let t = s.PhaseTime
            cam.Jolt <- Quat.identity
            if t < 10.0 then
                // Totale: die Kapsel allein im toten Gestein.
                lookAtCamera cam (Vec3.lerp (v -30.0 10.0 38.0) (v -20.0 7.5 28.0) (t / 10.0)) (v 0.0 0.0 0.0) 0.62
            elif t < 18.5 then
                // Gegenschuss über die Kapsel: fern suchen zwei Natriumlichter das Signal.
                let u = (t - 10.0) / 8.5
                lookAtCamera cam (Vec3.lerp (v 6.5 1.4 15.0) (v 5.0 2.2 12.5) u) (v -6.0 9.0 -30.0) 0.8
            elif t < salvageReelAt then
                // Nah an der Kapsel, wie die erste Einstellung des Bergungsfilms.
                let u = (t - 18.5) / (salvageReelAt - 18.5)
                lookAtCamera cam (Vec3.lerp (v -6.8 5.6 8.8) (v -5.6 4.8 7.6) u) (v 0.3 0.1 0.0) 0.7
            else
                // Von vorn unten: Der Schürfer senkt sich auf die Kapsel, greift und zieht über die Kamera ab.
                let reel = t - salvageReelAt
                if reel < 16.0 then
                    let u = smooth (reel / 16.0)
                    lookAtCamera cam (Vec3.lerp (v 3.4 -2.0 14.0) (v 3.2 -2.4 12.5) u) (Vec3.lerp s.CapsulePos s.TugPos 0.35 + v 0.0 1.5 0.0) 0.85
                else
                    // Nach dem Film: Totale von achtern. Der Schürfer zieht mit der Kapsel ins Dunkel ab.
                    let u = smooth ((reel - 16.0) / 14.0)
                    lookAtCamera cam (Vec3.lerp (v -24.0 9.0 -64.0) (v -20.0 7.0 -58.0) u) (s.TugPos + v 0.0 1.0 0.0) (0.72 - 0.2 * u)
        | Done -> ()

    let updateCamera s cam dt = updateCameraWithLook s cam dt false 0.0 0.0
