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
            let observe () =
                // Aus der Deckung sieht man nur den Verband und die einschlagenden Salven.
                let drift = sin (s.TotalTime * 0.39)
                let eye = w.Position + v (drift * 4.0) (34.0 + drift) 92.0
                lookAtCamera cam eye (w.Position + v 0.0 -24.0 -110.0) 0.75
            if t < OpeningPing then
                // Mit der getarnten Staffel durch das Geröll. Die Merian bleibt im Blick,
                // während der Verband aus den fernen Positionslichtern hervortritt.
                let u = smooth (t / OpeningPing)
                let eye = w.Position + Vec3.lerp (v -14.0 6.0 43.0) (v 5.0 20.0 87.0) u
                lookAtCamera cam eye (v 18.0 -10.0 -260.0) 0.75
            elif t < OpeningAmbush then
                // Über die Backbordflanke der Bollwerk. Der unbekannte Kontakt bleibt
                // außerhalb der Einstellung, nur sein kurzer Funkimpuls kommt an.
                let u = smooth ((t - OpeningPing + 1.33) / 5.42)
                let eye = Vec3.lerp (v 53.0 14.0 -360.0) (v 123.0 32.0 -533.0) u
                let mark = Vec3.lerp (v 199.0 -7.0 -327.0) (v 189.0 -4.0 -401.0) u
                lookAtCamera cam eye mark 0.56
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
            elif t <= OpeningLaunch then observe ()
            else
                // Von schräg oben bleiben alle drei Rümpfe bis zur Zündung im Bild.
                // Erst im Anflug sinkt die Kamera dicht ans Heck der Führungsmaschine.
                let drift = (t - OpeningLaunch) / (launchAt - OpeningLaunch)
                let chase = smooth ((t - launchAt) / (OpeningDuration - launchAt))
                cam.ChaseOffset <- launchChase
                cam.CockpitOffset <- Vec3(0.0, 1.05, -3.35)
                Camera.snap cam w.Position w.Rotation
                let eye = w.Position + v (-21.0 + 5.0 * drift) (38.0 - 2.0 * drift) 50.0
                let target = w.Position + v 1.8 -1.5 11.0
                let wide = Quat.lookRotation (Vec3.normalize (target - eye)) Vec3.unitY
                cam.Position <- Vec3.lerp eye cam.Position chase
                cam.Rotation <- Quat.slerp wide cam.Rotation chase
                cam.Fov <- 0.9 + (cam.Fov - 0.9) * chase
        | Battle ->
            let w = s.Wraith
            // Die Eröffnung endet dicht am Heck der Wraith: Von dort fährt die Kamera in die Verfolgerposition zurück.
            let ease = if s.FromFilm then smooth (s.PhaseTime / battleEaseIn) else 1.0
            cam.ChaseOffset <- Vec3.lerp launchChase battleChase ease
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
            if reel < 2.5 then
                // Aus der Verfolgerposition um die getroffene Maschine herum bis dicht vor
                // die Kanzel. Dort übernimmt der Film mit dem Blick ins Cockpit.
                let u = smooth (t / jumpReelAt)
                let angle = 1.84 * u + 0.05 * max 0.0 reel
                let radius = battleChase.Z + (16.0 - battleChase.Z) * u
                let p = w.Position + Quat.rotateVec3 w.Rotation (v (-sin angle * radius) (battleChase.Y + (3.0 - battleChase.Y) * u) (cos angle * radius))
                lookAtCamera cam p (w.Position + Quat.rotateVec3 w.Rotation (v 0.0 u (-2.5 * u))) (0.96 - 0.2 * u)
            else
                // Außenansicht des Films: dicht hinter dem Heck, der Riss öffnet sich voraus.
                let k = reel - 2.5
                let fwd = Quat.forward w.Rotation
                let p = w.Position - fwd * (13.0 + k * 2.6) + Vec3.unitY * (4.2 + k * 0.2)
                lookAtCamera cam p (w.Position + fwd * 14.0) (min 1.5 (0.96 + max 0.0 (k - 1.5) * 0.12))
            cam.Jolt <- if s.Shake > 0.01 then Camera.shakeRotation s.Shake s.TotalTime else Quat.identity
        | GuetselEject ->
            let t = s.PhaseTime
            let w = s.Wraith
            // Gleiche Handlung ohne Videodecoder. Erst dicht am beschädigten
            // Triebwerk, dann in die Totale, damit der Auswurf im Bild bleibt.
            let advance = smooth (t / memoryAt)
            let pull = smooth ((t - memoryAt) / (ejectAt - memoryAt))
            let camP = w.Position + Vec3.lerp (Vec3.lerp (v 1.5 7.0 40.0) (v 5.0 4.5 16.0) advance) (v 9.0 7.0 30.0) pull
            let target =
                if s.WraithImploded then Vec3.lerp w.Position s.CapsulePos (smooth ((t - implodeAt) / 1.4) * 0.5 + 0.5)
                elif s.EjectEmitted then Vec3.lerp w.Position s.CapsulePos (0.5 * smooth ((t - ejectAt) / 1.2))
                else w.Position
            cam.Jolt <- if s.Shake > 0.01 then Camera.shakeRotation s.Shake s.TotalTime else Quat.identity
            lookAtCamera cam camP target 0.9
        | SalvagePickup ->
            let t = s.PhaseTime
            cam.Jolt <- if s.Shake > 0.01 then Camera.shakeRotation s.Shake s.TotalTime else Quat.identity
            let orbitUntil = anomalyAt - 2.6
            let closeAt = winchAt - 2.4
            if t < orbitUntil then
                // Gegen die dunkle Seite der Kapsel. Die beiden Suchlichter wandern
                // hinter ihr ins Bild, kurz bevor Voss nach der Kennung fragt.
                let u = t / orbitUntil
                let a = -0.91 + 1.24 * u
                let r = 18.5 - 8.5 * smooth u
                let eye = v (r * sin a) (5.0 - 4.0 * u) (r * cos a)
                lookAtCamera cam eye (v (1.45 - 2.1 * u) (0.5 + 0.6 * u) 0.0) 0.53
            elif t < closeAt then
                // Die Kapsel im Vordergrund, unter den Suchscheinwerfern hindurch.
                let u = (t - orbitUntil) / (closeAt - orbitUntil)
                lookAtCamera cam (Vec3.lerp (v -3.4 -0.6 8.5) (v -2.2 -1.6 13.0) u)
                    (Vec3.lerp s.CapsulePos s.TugPos 0.28 + v 0.0 0.65 0.0) 0.73
            elif t < clampAt + 1.6 then
                // Die Greifschuhe schließen im Profil. Beim Schlag gibt die Kamera nach.
                let u = smooth ((t - closeAt) / (clampAt - closeAt))
                lookAtCamera cam (Vec3.lerp (v 3.0 6.5 10.8) (v 1.2 4.6 8.7) u) s.CapsulePos 0.69
            else
                // Abflug, von achtern gegen das Licht.
                let u = smooth ((t - clampAt - 1.6) / 6.5)
                let eye = Vec3.lerp (v -32.0 11.0 -38.0) (v -26.0 8.0 -34.0) u
                lookAtCamera cam eye (s.TugPos + v 0.0 1.1 3.0) (0.72 - 0.19 * u)
        | Done -> ()

    let updateCamera s cam dt = updateCameraWithLook s cam dt false 0.0 0.0
