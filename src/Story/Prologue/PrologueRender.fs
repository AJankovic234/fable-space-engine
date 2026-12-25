namespace SpaceEngine

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

module internal PrologueRender =
    open PrologueSimulation
    open PrologueBattleHud

    let private pushDrivePlume (exhaust: InstanceBatch) (halo: InstanceBatch) (camRot: Quat) (pos: Vec3) (rot: Quat) (nozzle: Vec3) (len: float) (w: float) (r: float) (g: float) (b: float) =
        let center = pos + Quat.rotateVec3 rot (v nozzle.X nozzle.Y (nozzle.Z + len * 0.5))
        if exhaust.Count < exhaust.Capacity then
            InstanceBatch.pushTRS exhaust center.X center.Y center.Z rot.X rot.Y rot.Z rot.W w w len r g b 1.0
        let hp = pos + Quat.rotateVec3 rot (v nozzle.X nozzle.Y (nozzle.Z + 0.15))
        if halo.Count < halo.Capacity then
            InstanceBatch.pushTRS halo hp.X hp.Y hp.Z camRot.X camRot.Y camRot.Z camRot.W (w * 2.2) (w * 2.2) (w * 2.2) r g b 1.0

    let private pushBoltMesh (laser: InstanceBatch) (glow: InstanceBatch) (camRot: Quat) (p: Vec3) (vel: Vec3) (len: float) (w: float) (r: float) (g: float) (b: float) =
        let dir = Vec3.normalize vel
        let q = Quat.lookRotation dir Vec3.unitY
        if laser.Count < laser.Capacity then
            InstanceBatch.push laser p q (v w w len) r g b 1.0
        if glow.Count < glow.Capacity then
            InstanceBatch.push glow p camRot (Vec3.one * (w * 4.5)) (r * 0.6) (g * 0.6) (b * 0.6) 1.0

    /// Wie pushBoltMesh, aber in der Bildsprache `look` (siehe BoltVisuals). Ohne Kern:
    /// Die Prolog-Bolzen tragen nur ihre Saumfarbe.
    let private pushBoltLook (laser: InstanceBatch) (glow: InstanceBatch) (camRot: Quat) look seed time (p: Vec3) (vel: Vec3) (len: float) (w: float) (r: float) (g: float) (b: float) =
        let q = Quat.lookRotation (Vec3.normalize vel) Vec3.unitY
        let lit = BoltVisuals.push laser look seed time p.X p.Y p.Z q.X q.Y q.Z q.W len w r g b 0.0 0.0 0.0
        if lit > 0.0 && glow.Count < glow.Capacity then
            let k = 0.6 * lit
            InstanceBatch.push glow p camRot (Vec3.one * (w * 4.5)) (r * k) (g * k) (b * k) 1.0


    /// Totes Gestein am Außenrand von Gütsel: dicht und dunkel wie in den Filmen. Der Weg
    /// der Wraith, des Schürfers und der Kameras bleibt frei.
    let private rockField =
        lazy (
            let mutable seed = 7919
            let next () =
                seed <- (seed * 1103515245 + 12345) &&& 0x7fffffff
                float (seed % 100000) / 100000.0
            // Abstand eines Punkts zur Strecke a-b.
            let toSegment (p: Vec3) (a: Vec3) (b: Vec3) =
                let ab = b - a
                let u = clamp 0.0 1.0 (Vec3.dot (p - a) ab / max 1e-6 (Vec3.lengthSq ab))
                Vec3.distance p (a + ab * u)
            let lanes =
                [| v 0.0 0.0 70.0, v 0.0 0.0 -16.0, 14.0     // Ankunft der Wraith
                   tugFar, tugHold, 20.0                      // Anflug des Schürfers
                   tugHold, v 0.0 0.0 -14.6, 18.0
                   v 0.0 0.0 -14.6, v 0.0 30.0 170.0, 18.0    // Abflug mit der Kapsel
                   v 14.0 2.0 2.0, v 34.0 -2.0 10.0, 6.0 |]   // Weg der Kapsel nach dem Auswurf
            let cameras =
                [| v -4.0 8.0 62.0; v -7.0 11.0 24.0; v -9.5 12.0 18.5; v -3.0 9.0 37.0
                   v -30.0 10.0 38.0; v -20.0 7.5 28.0; v 6.5 1.4 15.0; v 5.0 2.2 12.5
                   v -6.8 5.6 8.8; v 3.4 -2.0 14.0 |]
            let rocks = ResizeArray<struct (Vec3 * float * Vec3 * float)>()
            let mutable tries = 0
            while rocks.Count < 170 && tries < 4000 do
                tries <- tries + 1
                let p = v ((next () - 0.5) * 560.0) ((next () - 0.5) * 260.0) ((next () - 0.5) * 660.0 - 30.0)
                let kind = next ()
                let radius =
                    if kind > 0.94 then 16.0 + next () * 22.0
                    elif kind > 0.62 then 3.5 + next () * 7.5
                    else 0.5 + next () * 2.0
                let axis = Vec3.normalize (v (next () - 0.5) (0.2 + next ()) (next () - 0.5))
                let spin = (next () - 0.5) * 0.12
                let centre = Vec3.length p
                let free =
                    centre > (if radius < 3.0 then 13.0 else 42.0 + radius)
                    && lanes |> Array.forall (fun (a, b, gap) -> toSegment p a b > gap + radius)
                    && cameras |> Array.forall (fun c -> Vec3.distance p c > 7.0 + radius * 2.2)
                if free then rocks.Add(struct (p, radius, axis, spin))
            rocks.ToArray())

    // Dieselben Felsen wie in anflug-ferne.py. Der Korridor für alle drei Maschinen
    // bleibt offen, und vor der Warteposition endet das Geröllfeld.
    let private approachRocks =
        [| v -74.0 91.0 1590.0, 43.0; v 85.0 65.0 1530.0, 48.0
           v -91.0 32.0 1320.0, 51.0; v -136.0 88.0 1230.0, 28.0
           v 147.0 32.0 978.0, 67.0; v 53.0 134.0 815.0, 16.0
           v -125.0 35.0 632.0, 37.0; v -210.0 105.0 584.0, 56.0
           v 232.0 48.0 532.0, 74.0 |]
        |> Array.map (fun (p, r) -> struct (p, r, Vec3.unitY, 0.008))

    let private dustMotes =
        lazy (
            let mutable seed = 4201
            let next () =
                seed <- (seed * 1103515245 + 12345) &&& 0x7fffffff
                float (seed % 100000) / 100000.0
            Array.init 110 (fun _ ->
                struct (v ((next () - 0.5) * 120.0) ((next () - 0.5) * 60.0) ((next () - 0.5) * 140.0 + 10.0), 0.10 + next () * 0.22)))


    // Die Wraith reicht lokal von -8 m bis +8 m. Der leuchtende Saum
    // verlässt die Düsen vollständig, bevor der Schub einsetzt.
    let private sweepWidth = 1.6
    let private sweepFront reveal = -8.0 + (16.0 + sweepWidth) * reveal

    /// Das Sprungfeld lädt an den Flügelkanten.
    let private pushJumpEdges (halo: InstanceBatch) (camRot: Quat) (position: Vec3) (rotation: Quat) charge flicker =
        for side in [ -1.0; 1.0 ] do
            for along in [ 0.45; 0.75; 1.0 ] do
                let edge = position + Quat.rotateVec3 rotation (v (side * 7.6 * along) 0.2 (1.0 + 2.2 * along))
                InstanceBatch.push halo edge camRot (Vec3.one * ((2.0 + 3.5 * charge) * flicker)) (0.2 * charge) (1.1 * charge) (1.4 * charge) 1.0

    /// Voraus reißt der Raum auf.
    let private pushRift (rings: InstanceBatch) (glow: InstanceBatch) (camRot: Quat) (rift: Vec3) scale charge =
        let size = (8.0 + 48.0 * charge * charge) * scale
        InstanceBatch.push rings rift camRot (Vec3.one * size) (0.16 * charge) (0.92 * charge) charge 1.0
        InstanceBatch.push glow rift camRot (Vec3.one * (size * 0.5)) (0.1 * charge) (0.6 * charge) (0.75 * charge) 1.0

    /// Hauptbatterie: über zwei Kilometer sichtbar, darum breiter als ein Turmstrahl.
    let private pushBattery (beams: InstanceBatch) (glow: InstanceBatch) lights (camRot: Quat) time (from: Vec3) (hit: Vec3) (width: float) (flare: float) =
        let pulse = 0.92 + 0.08 * sin (time * 37.0)
        let axis = hit - from
        let rotation = Quat.lookRotation axis Vec3.up
        let length = Vec3.length axis
        let layer (across: float) r g b =
            let d = across * width * pulse
            InstanceBatch.push beams from rotation (Vec3(d, d, length)) r g b 1.0
        layer 7.5 0.22 0.006 0.03
        layer 3.2 1.9 0.12 0.24
        layer 1.1 2.4 1.5 1.3
        InstanceBatch.push glow hit camRot (Vec3.one * (flare * pulse)) 2.4 0.5 0.4 1.0
        Lights.addPoint lights hit.X hit.Y hit.Z 120.0 1.0 0.22 0.2 (3.2 * pulse)

    /// SCHLEIER-0 bei Zwei und Drei, wie es bei der eigenen Maschine in EmergencyJump aussieht.
    let private pushVeils (s: PrologueState) (camera: Camera) halo rings glow beams lights flicker =
        for slot in 0 .. s.Strike.Veils.Length - 1 do
            let veil = s.Strike.Veils.[slot]
            let ship = s.Allies.[PrologueWing.firstWraith + slot]
            if veil.Age >= 0.0 && ship.Alive && veil.Charge > 0.0 then
                // Unter den Strahlen fällt Dreis Feld immer wieder zusammen.
                let hold = if slot = 0 then 1.0 else 0.3 + 0.7 * smooth ((sin (veil.Age * 19.0) + sin (veil.Age * 31.0) + 0.9) / 0.8)
                let charge = veil.Charge * hold
                pushJumpEdges halo camera.Rotation ship.Position ship.Rotation charge flicker
                // Der Riss bleibt stehen, während er Zwei hineinzieht.
                let away = PrologueStrike.riftDistance * (1.0 - PrologueStrike.pull s (PrologueWing.firstWraith + slot))
                let rift = ship.Position + Quat.forward ship.Rotation * away
                // Kleiner als der eigene Riss, damit er ganz ins Bild passt.
                pushRift rings glow camera.Rotation rift 0.7 charge
                Lights.addPoint lights rift.X rift.Y rift.Z 160.0 0.2 0.9 1.0 (3.0 * charge)
            for n in 0 .. veil.Beams.Count - 1 do
                let e = s.Enemies.[veil.Beams.[n]]
                match e.BeamMount with
                | Some (mount, _) when e.Alive && PrologueStrike.beaming veil n ->
                    let from = e.Position + Quat.rotateVec3 e.Rotation mount
                    pushBattery beams glow lights camera.Rotation s.TotalTime from ship.Position 0.62 11.0
                | _ -> ()

    let pushWraiths (s: PrologueState) (camera: Camera) hulls exhaust halo lights flicker =
        let reveal = wraithReveal s
        if reveal > 0.0 then
            let w = s.Wraith
            let opening = s.Phase = Opening
            let ignition = if opening then smooth ((s.PhaseTime - launchAt) / 0.14) else 1.0
            let push position rotation flash burn stretch =
                let tint = 1.0 + flash * 0.45
                let scale = v (1.0 - 0.5 * stretch) (1.0 - 0.5 * stretch) (1.0 + 2.6 * stretch)
                InstanceBatch.push hulls position rotation scale tint tint tint (flash * 0.25 + stretch * 0.8)
                if reveal < 1.0 then
                    let scan = position + Quat.rotateVec3 rotation (v 0.0 2.2 (sweepFront reveal))
                    Lights.addPoint lights scan.X scan.Y scan.Z 10.0 0.12 0.76 1.0 (2.4 * sin (Math.PI * reveal))
                elif ignition > 0.0 then
                    for nz, rad in StealthWingMeshes.wraithDrives do
                        pushDrivePlume exhaust halo camera.Rotation position rotation nz (burn * flicker * ignition) (rad * 0.95 * ignition) 0.18 0.88 1.0

            let burn = 5.2 + w.Boost * 10.5
            if not (s.Phase = Battle && camera.Mode = Cockpit) then
                push w.Position w.Rotation w.HitFlash burn 0.0
            for i = PrologueWing.firstWraith to s.Allies.Length - 1 do
                let a = s.Allies.[i]
                if a.Alive then
                    let thrust =
                        if opening then burn
                        elif PrologueWing.veiled s i then 3.0 + 12.0 * s.Strike.Veils.[i - PrologueWing.firstWraith].Charge
                        else 5.0
                    push a.Position a.Rotation a.HitFlash thrust (PrologueStrike.pull s i)
            if ignition > 0.0 then
                Lights.addPoint lights w.Position.X w.Position.Y w.Position.Z 48.0 0.16 0.85 1.0 (1.4 * ignition)

    let render
        (renderer: Renderer)
        (camera: Camera)
        (sky: SkyBackdrop)
        (hud: Hud)
        (input: InputState)
        (batches: PrologueModels.Batches)
        (asteroids: InstanceBatch[])
        (exhaust: InstanceBatch)
        (halo: InstanceBatch)
        (laser: InstanceBatch)
        (beams: InstanceBatch)
        (rings: InstanceBatch)
        (glow: InstanceBatch)
        (plates: InstanceBatch)
        (streaks: InstanceBatch)
        (dust: InstanceBatch)
        (gpuParticles: GpuParticleSystem)
        (s: PrologueState)
        =
        if Renderer.resize renderer then
            let ratio = min 2.0 (max 1.0 window.devicePixelRatio)
            let w = max 1 (int (hud.Canvas.clientWidth * ratio))
            let h = max 1 (int (hud.Canvas.clientHeight * ratio))
            if hud.Canvas.width <> float w || hud.Canvas.height <> float h || hud.Ratio <> ratio then
                Hud.resize hud w h ratio

        Camera.updateMatrices camera (Renderer.aspect renderer)
        GpuParticles.setClock gpuParticles s.TotalTime
        Lights.clearPoints renderer.Lights

        let inGuetsel = s.Phase = GuetselEject || s.Phase = SalvagePickup
        // Der Sektor hat kein Register und keinen Planeten, der Außenrand von Gütsel liegt
        // im Dunkeln: So zeigen es die Filme, und so bleibt der Schnitt unauffällig.
        sky.BodyGain <- 0.0
        sky.Gain <- if inGuetsel then 0.42 else 0.85
        if inGuetsel then
            Lights.setSun renderer.Lights -0.52 0.62 0.58 0.50 0.56 0.68
            Lights.setAmbient renderer.Lights 0.030 0.038 0.052
            renderer.ClearColor.[0] <- 0.003f
            renderer.ClearColor.[1] <- 0.005f
            renderer.ClearColor.[2] <- 0.012f
        else
            Lights.setSun renderer.Lights -0.45 0.58 -0.68 0.82 0.90 1.05
            Lights.setAmbient renderer.Lights 0.09 0.12 0.18
            renderer.ClearColor.[0] <- 0.002f
            renderer.ClearColor.[1] <- 0.004f
            renderer.ClearColor.[2] <- 0.011f

        // Leeren der gemeinsamen Additiv-Batches
        InstanceBatch.clear exhaust
        InstanceBatch.clear halo
        InstanceBatch.clear laser
        InstanceBatch.clear beams
        InstanceBatch.clear rings
        InstanceBatch.clear streaks
        InstanceBatch.clear glow
        InstanceBatch.clear dust

        InstanceBatch.clear batches.Wraith
        InstanceBatch.clear batches.Spectre
        InstanceBatch.clear batches.Capsule
        InstanceBatch.clear batches.Tug
        InstanceBatch.clear batches.Shoes
        InstanceBatch.clear batches.Guides
        for b in batches.Allies do InstanceBatch.clear b
        for b in batches.Enemies do InstanceBatch.clear b

        let flicker = 0.92 + 0.08 * sin (s.TotalTime * 68.0)

        if not inGuetsel then
            pushWraiths s camera batches.Wraith exhaust halo renderer.Lights flicker
            let w = s.Wraith
            if s.Phase = EmergencyJump then
                // Die getroffene Maschine zieht Rauch und Funken nach, bis das Sprungfeld lädt.
                let reel = s.PhaseTime - jumpReelAt
                let wound = w.Position + Quat.rotateVec3 w.Rotation (v 3.6 0.7 1.5)
                let ember = 0.5 + 0.5 * sin (s.TotalTime * 31.0)
                InstanceBatch.push halo wound camera.Rotation (Vec3.one * (0.9 + 1.1 * ember)) 1.2 0.45 0.1 1.0
                Lights.addPoint renderer.Lights wound.X wound.Y wound.Z 14.0 1.0 0.36 0.10 (0.7 + 0.7 * ember)
                if s.TotalTime - s.LastSmoke >= 0.04 then
                    s.LastSmoke <- s.TotalTime
                    // Grauer Rauch bleibt hinter der Maschine zurück, Funken stieben quer heraus.
                    let back = w.Velocity * 0.3
                    let phase = s.TotalTime * 43.0
                    let spark = Quat.rotateVec3 w.Rotation (v (sin phase * 5.0) (2.0 + cos (phase * 1.3) * 4.0) (6.0 + cos phase * 5.0))
                    GpuParticles.emit gpuParticles ParticleRecipes.rockDust s.TotalTime wound.X wound.Y wound.Z back.X (back.Y + 0.8) back.Z 2.6 4.2 0.4 0.41 0.45
                    if sin (phase * 0.7) > 0.2 then
                        GpuParticles.emit gpuParticles ParticleRecipes.spark s.TotalTime wound.X wound.Y wound.Z (w.Velocity.X * 0.6 + spark.X) (w.Velocity.Y * 0.6 + spark.Y) (w.Velocity.Z * 0.6 + spark.Z) 0.5 1.0 1.0 0.7 0.3
                if reel > 2.5 then
                    let charge = smooth ((reel - 2.5) / 2.0)
                    pushJumpEdges halo camera.Rotation w.Position w.Rotation charge flicker
                    let rift = w.Position + Quat.forward w.Rotation * PrologueStrike.riftDistance
                    if not s.JumpSnapEmitted then pushRift rings glow camera.Rotation rift 1.0 charge
                    Lights.addPoint renderer.Lights rift.X rift.Y rift.Z 160.0 0.2 0.9 1.0 (3.0 * charge)

            // Ferne Spectre-Silhouette (Opening)
            if s.Phase = Opening && s.SpectreAlpha > 0.02 then
                let a = s.SpectreAlpha
                InstanceBatch.push batches.Spectre s.SpectrePos (Quat.fromAxisAngle Vec3.unitY -0.6) (Vec3.one * 2.5) a a a (a * 0.25)
            if s.Phase = Opening && s.BurstPingEmitted then
                let u = smooth ((s.PhaseTime - 5.5) / 1.1)
                if u < 1.0 then
                    let origin = v 519.0 95.0 -941.0
                    let fade = 1.0 - u
                    InstanceBatch.push rings origin camera.Rotation (Vec3.one * (8.0 + 240.0 * u)) (0.25 * fade) (0.80 * fade) fade 1.0
                    InstanceBatch.push halo origin camera.Rotation (Vec3.one * (22.0 * fade)) 0.36 0.94 1.35 1.0

            // FTA-Verband
            let smokeDue = s.TotalTime - s.LastSmoke >= 0.03
            // Angeschlagene Wraith ziehen Rauch nach. Nach dem tödlichen Treffer brennt das ganze Heck.
            for i = PrologueWing.firstWraith to s.Allies.Length - 1 do
                let a = s.Allies.[i]
                let veiled = PrologueWing.veiled s i
                // Zweis Brand geht aus, sobald SCHLEIER-0 lädt. Drei brennt bis zuletzt.
                let blaze = if veiled && i = PrologueWing.firstWraith then 1.0 - 1.7 * s.Strike.Veils.[0].Charge else 1.0
                if (s.Phase = Battle || veiled) && a.Alive && a.Hull < 0.55 * a.MaxHull && blaze > 0.05 then
                    let burning = veiled || (PrologueWing.stricken s i && s.Strike.Mode = StrikeMode.Burning)
                    let wound = a.Position + Quat.rotateVec3 a.Rotation (if burning then v 0.6 0.5 5.2 else v (if i % 2 = 0 then -2.4 else 2.4) 0.6 3.4)
                    let size = if burning then blaze else 0.32
                    InstanceBatch.push halo wound camera.Rotation (Vec3.one * (11.0 * size * flicker)) 1.3 0.34 0.06 1.0
                    InstanceBatch.push halo wound camera.Rotation (Vec3.one * (4.6 * size * flicker)) 2.0 1.05 0.4 1.0
                    if burning then Lights.addPoint renderer.Lights wound.X wound.Y wound.Z 60.0 1.0 0.45 0.14 (3.0 * blaze * flicker)
                    if smokeDue then
                        // Die Maschine fliegt schnell: Der Rauch bekommt einen Teil ihrer Fahrt mit, sonst reißt die Fahne ab.
                        let pace = s.WingPairs.[i - 6].Velocity * (if burning then 0.72 else 0.6)
                        let phase = s.TotalTime * 41.0
                        GpuParticles.emit gpuParticles ParticleRecipes.smoke s.TotalTime wound.X wound.Y wound.Z pace.X (pace.Y + 2.0) pace.Z (if burning then 2.4 else 1.3) (6.5 * size) 0.9 1.05 1.5
                        if burning then
                            GpuParticles.emit gpuParticles ParticleRecipes.fire s.TotalTime wound.X wound.Y wound.Z (pace.X * 1.2) (pace.Y * 1.2) (pace.Z * 1.2) 0.5 (3.4 * blaze) 1.0 0.8 0.5
                            GpuParticles.emit gpuParticles ParticleRecipes.ember s.TotalTime wound.X wound.Y wound.Z (pace.X + 9.0 * sin phase) (pace.Y + 7.0 * cos (phase * 1.3)) (pace.Z + 9.0 * cos phase) 0.9 2.2 1.0 0.6 0.25
            for ally in s.Allies do
                if ally.Alive && ally.Kind <> AllyKind.AllyWraith then
                    let idx = int ally.Kind
                    let t = 1.0 + ally.HitFlash * 0.5
                    InstanceBatch.push batches.Allies.[idx] ally.Position ally.Rotation Vec3.one t t t (ally.HitFlash * 0.2)
                    let drives =
                        match ally.Kind with
                        | AllyKind.AllyOsmium -> FtaMeshes.osmiumDrives
                        | AllyKind.AllyWolfram -> FtaMeshes.wolframDrives
                        | AllyKind.AllyIridium -> FtaMeshes.iridiumDrives
                        | AllyKind.AllyRhodium -> FtaMeshes.rhodiumDrives
                        | AllyKind.AllyBeryllium -> FtaMeshes.berylliumDrives
                        | _ -> FtaMeshes.niobDrives
                    let damaged = ally.Kind = AllyKind.AllyBeryllium && ally.Hull < ally.MaxHull * 0.5
                    // Die Iridium verliert nach dem Tanktreffer Schub und treibt später ganz.
                    let tug = ally.Kind = AllyKind.AllyIridium
                    let drifting = (damaged && ally.Hull < ally.MaxHull * 0.2) || (tug && s.Beats &&& BeatTugDown <> 0)
                    for nz, rad in drives do
                        if damaged && nz.X > 0.0 then
                            let pos = ally.Position + Quat.rotateVec3 ally.Rotation nz
                            InstanceBatch.push halo pos camera.Rotation (Vec3.one * (4.5 * flicker)) 1.1 0.22 0.04 1.0
                            if smokeDue then
                                let jet = Quat.forward ally.Rotation * -9.0
                                GpuParticles.emit gpuParticles ParticleRecipes.smoke s.TotalTime pos.X pos.Y pos.Z jet.X jet.Y jet.Z 1.2 4.0 0.8 1.05 1.6
                                GpuParticles.emit gpuParticles ParticleRecipes.ember s.TotalTime pos.X pos.Y pos.Z jet.X jet.Y jet.Z 0.45 1.8 1.0 0.55 0.25
                        elif not drifting then
                            let power = if damaged then 0.35 elif tug && s.Beats &&& BeatTankHit <> 0 then 0.5 else 1.0
                            pushDrivePlume exhaust halo camera.Rotation ally.Position ally.Rotation nz (rad * 3.4 * flicker * power) (rad * 0.9) 1.0 0.66 0.28
                    // Brände dort, wo der Funk die Treffer meldet.
                    let fire (spot: Vec3) (size: float) =
                        let pos = ally.Position + Quat.rotateVec3 ally.Rotation spot
                        InstanceBatch.push halo pos camera.Rotation (Vec3.one * (16.0 * size * flicker)) 1.1 0.22 0.04 1.0
                        InstanceBatch.push halo pos camera.Rotation (Vec3.one * (6.5 * size * flicker)) 1.7 0.85 0.28 1.0
                        Lights.addPoint renderer.Lights pos.X pos.Y pos.Z (70.0 * size) 1.0 0.42 0.12 (2.4 * flicker)
                        if smokeDue then
                            // Funken stieben in wechselnde Richtungen, der Rauch zieht nach achtern ab.
                            let phase = s.TotalTime * 37.0
                            let spark = Vec3(sin phase, 0.6 + cos (phase * 1.7), cos phase) * (7.0 * size)
                            let drift = Quat.forward ally.Rotation * -6.0 + Vec3.unitY * 3.0
                            GpuParticles.emit gpuParticles ParticleRecipes.smoke s.TotalTime pos.X pos.Y pos.Z drift.X drift.Y drift.Z 2.6 (7.0 * size) 0.8 1.05 1.6
                            GpuParticles.emit gpuParticles ParticleRecipes.ember s.TotalTime pos.X pos.Y pos.Z spark.X spark.Y spark.Z 0.9 (3.0 * size) 1.0 0.55 0.25
                            GpuParticles.emit gpuParticles ParticleRecipes.ember s.TotalTime pos.X pos.Y pos.Z -spark.Z spark.Y spark.X 0.7 (2.2 * size) 1.0 0.7 0.3
                    match ally.Kind with
                    | AllyKind.AllyWolfram when s.Beats &&& BeatBowCut <> 0 -> fire (v 0.0 10.0 -104.0) 3.0
                    | AllyKind.AllyIridium when s.Beats &&& BeatTankHit <> 0 ->
                        fire (v -23.5 5.0 22.0) (if s.Beats &&& BeatTugDown <> 0 then 2.2 else 1.4)
                    | _ -> ()
            if smokeDue then s.LastSmoke <- s.TotalTime
            pushVeils s camera halo rings glow beams renderer.Lights flicker

            // AETHER-Verband
            for e in s.Enemies do
                if e.Alive then
                    let idx = int e.Kind
                    let t = 1.0 + e.HitFlash * 0.8
                    InstanceBatch.push batches.Enemies.[idx] e.Position e.Rotation Vec3.one t t t (e.HitFlash * 0.4)
                    for part in e.Systems do
                        if part.Integrity <= 0.0 then
                            let pos = systemPosition e part
                            InstanceBatch.push halo pos camera.Rotation (Vec3.one * (part.Radius * 1.5 * flicker)) 1.2 0.28 0.04 1.0
                            if smokeDue then
                                let drift = e.Velocity + Vec3.unitY * 4.0
                                GpuParticles.emit gpuParticles ParticleRecipes.smoke s.TotalTime pos.X pos.Y pos.Z drift.X drift.Y drift.Z 2.2 part.Radius 0.85 1.05 1.6
                    match e.BeamMount with
                    | Some (_, beam) when s.Phase = Battle && beam.Charge > 0.0 ->
                        BeamVisuals.push beams glow renderer.Lights camera.Rotation s.TotalTime beam beam.Emitter beam.Impact (if e.IsCapital then 2.5 else 1.4)
                    | _ -> ()
                    match e.MainBattery with
                    | Some beam when s.Phase = Battle && beam.Charge > 0.0 ->
                        let charge = beam.Charge / beam.Profile.ChargeTime
                        let pulse = 0.92 + 0.08 * sin (s.TotalTime * 37.0)
                        InstanceBatch.push glow beam.Emitter camera.Rotation (Vec3.one * (46.0 * charge * pulse)) (2.4 * charge) (0.35 * charge) (0.55 * charge) 1.0
                        // Der Zielstrahl auf Zwei oder Drei wird enger und heller, bis die Batterie zündet.
                        if s.Strike.Mode = StrikeMode.Locked && obj.ReferenceEquals(e, s.Enemies.[s.Strike.Battery]) then
                            let axis = beam.Impact - beam.Emitter
                            let blink = if charge > 0.7 && sin (s.TotalTime * 34.0) < 0.0 then 0.45 else 1.0
                            InstanceBatch.push beams beam.Emitter (Quat.lookRotation axis Vec3.up) (Vec3(0.8, 0.8, Vec3.length axis)) (2.2 * blink) (0.10 * blink) (0.14 * blink) 1.0
                            InstanceBatch.push rings beam.Impact camera.Rotation (Vec3.one * (13.0 + 26.0 * (1.0 - charge))) (1.9 * blink) (0.16 * blink) (0.14 * blink) 1.0
                        if beam.Firing then
                            // Auf Drei bleibt der Einschlag klein genug, dass man Maschine und Sprungfeld noch sieht.
                            let onWing = s.Strike.Battery >= 0 && obj.ReferenceEquals(e, s.Enemies.[s.Strike.Battery])
                            pushBattery beams glow renderer.Lights camera.Rotation s.TotalTime beam.Emitter beam.Impact 1.0 (if onWing then 15.0 else 70.0)
                    | _ -> ()
                    let drives =
                        match e.Kind with
                        | AetherKind.KindMargay -> AetherWingMeshes.margayDrives
                        | AetherKind.KindOcelot -> AetherWingMeshes.ocelotDrives
                        | AetherKind.KindCaracal -> AetherWingMeshes.caracalDrives
                        | AetherKind.KindServal -> AetherFleetMeshes.servalDrives
                        | AetherKind.KindGepard -> AetherFleetMeshes.gepardDrives
                        | AetherKind.KindPanther -> AetherFleetMeshes.pantherDrives
                        | _ -> AetherFleetMeshes.smilodonDrives
                    if not (disabled e CapitalPart.Drive) then
                        for nz, rad in drives do
                            pushDrivePlume exhaust halo camera.Rotation e.Position e.Rotation nz (rad * 3.6 * flicker) (rad * 0.9) 1.0 0.24 0.30

            if s.Phase = Battle && w.Arc.SinceShot < 0.22 then
                let muzzle = w.Position + Quat.rotateVec3 w.Rotation (v 0.0 0.0 -8.0)
                ArcVisuals.push beams glow renderer.Lights camera.Rotation w.Arc muzzle (fun i -> s.Enemies.[i].Position)

            if s.Phase = Battle && s.Support.InFlight >= 0 then
                let torp = s.Support
                let direction = Vec3.normalize torp.Velocity
                let burn = clamp 0.0 1.0 ((16.0 - torp.Life - 0.06)*11.0)
                let range = Vec3.distance torp.Position s.Enemies.[torp.InFlight].Position
                let close = clamp 0.0 1.0 (1.0-range/220.0)
                pushBoltMesh laser glow camera.Rotation torp.Position torp.Velocity 3.8 1.2 1.0 0.65 0.28
                if burn > 0.0 then
                    let length = burn*(18.0+1.6*sin(s.TotalTime*37.0))
                    pushBoltMesh laser glow camera.Rotation (torp.Position-direction*(1.7+length*0.5))
                        torp.Velocity length 0.86 1.7 0.48 0.08
                if close > 0.0 then
                    InstanceBatch.push glow (torp.Position+direction*1.9) camera.Rotation
                        (Vec3.one*(1.2+3.0*close)) (2.2*close) (0.54*close) 0.1 1.0
                Lights.addPoint renderer.Lights torp.Position.X torp.Position.Y torp.Position.Z 24.0 1.0 0.50 0.12 2.5

            // FTA-Punktabwehr: kurzer Bernsteinstrahl von der Besatzung zum abgefangenen Bolzen.
            if s.Phase = Battle && s.CoverFlash > 0.0 then
                let axis = s.CoverImpact - s.CoverOrigin
                let fade = s.CoverFlash / 0.16
                InstanceBatch.push beams s.CoverOrigin (Quat.lookRotation axis Vec3.up) (Vec3(0.32, 0.32, Vec3.length axis)) (2.4 * fade) (1.3 * fade) (0.25 * fade) 1.0
                InstanceBatch.push glow s.CoverImpact camera.Rotation (Vec3.one * 4.0) (2.2 * fade) (1.25 * fade) (0.3 * fade) 1.0

            // Bolzen
            // In der Eröffnung fallen die Salven aus über einem Kilometer: Ferne Bolzen werden als
            // Leuchtspur gezeichnet. Im Gefecht geht das in drei Sekunden auf das normale Maß zurück.
            let tracer =
                if s.Phase = Opening then 1.0
                elif s.Phase = Battle && s.FromFilm then 1.0 - smooth (s.PhaseTime / 3.0)
                else 0.0
            // Jede Seite hat ihre Bildsprache (CombatVfx.Look*): Die Wraith schießt hohle
            // Randfäden ohne Lichthof, die FTA rauscht analog, AETHER feuert ruhige Pakete.
            let mutable n = 0
            for b in s.Bolts do
                if b.Alive then
                    n <- n + 1
                    let far =
                        if tracer <= 0.0 then 1.0
                        else 1.0 + tracer * clamp 0.0 9.0 (Vec3.distance camera.Position b.Position / 140.0 - 1.0)
                    let seed = float n * 0.618
                    match b.Team with
                    | 0 -> pushBoltLook laser glow camera.Rotation CombatVfx.LookHollow seed s.TotalTime b.Position b.Velocity 10.5 0.6 0.3 1.7 1.9
                    | 3 -> pushBoltLook laser glow camera.Rotation CombatVfx.LookHollow seed s.TotalTime b.Position b.Velocity (10.0 * far) (0.32 * far) 0.15 1.3 1.7
                    | 1 -> pushBoltLook laser glow camera.Rotation CombatVfx.LookFlicker seed s.TotalTime b.Position b.Velocity (9.0 * far) (0.34 * far) 1.0 0.72 0.28
                    | _ when b.Bomb ->
                        pushBoltLook laser glow camera.Rotation CombatVfx.LookPackets seed s.TotalTime b.Position b.Velocity (22.0 * far) (1.5 * far) 1.0 0.38 0.14
                        InstanceBatch.push halo b.Position camera.Rotation (Vec3.one * (4.0 * far)) 1.5 0.32 0.07 1.0
                    | _ -> pushBoltLook laser glow camera.Rotation CombatVfx.LookPackets seed s.TotalTime b.Position b.Velocity (12.5 * far) (0.42 * far) 1.0 0.22 0.32
        else
            // Außenrand Gütsel (Phase 4 & 5)
            let w = s.Wraith
            if s.Phase = GuetselEject && not s.WraithImploded then
                let t = s.PhaseTime
                InstanceBatch.push batches.Wraith w.Position w.Rotation Vec3.one 1.0 1.0 1.0 (if t > ejectAt then 0.65 else 0.15)
                // Schaden am Steuerbordtriebwerk: Funken und grauer Rauch nach steuerbord, wie im Film.
                let wound = w.Position + Quat.rotateVec3 w.Rotation (v 3.0 0.8 2.6)
                let ember = 0.5 + 0.5 * sin (s.TotalTime * 27.0)
                InstanceBatch.push halo wound camera.Rotation (Vec3.one * (0.7 + 0.9 * ember)) 1.3 0.6 0.16 1.0
                Lights.addPoint renderer.Lights wound.X wound.Y wound.Z 12.0 1.0 0.45 0.12 (0.6 + 0.8 * ember)
                if s.TotalTime - s.LastSmoke >= 0.07 then
                    s.LastSmoke <- s.TotalTime
                    let phase = s.TotalTime * 39.0
                    // Die Partikel addieren sich auf: einzeln fast schwarz, erst die Fahne wird grau.
                    GpuParticles.emit gpuParticles ParticleRecipes.rockDust s.TotalTime wound.X wound.Y wound.Z (4.2 + sin phase) (0.7 + 0.5 * cos (phase * 0.7)) 3.4 3.2 2.4 0.085 0.09 0.1
                    if sin (phase * 0.6) > 0.1 then
                        GpuParticles.emit gpuParticles ParticleRecipes.spark s.TotalTime wound.X wound.Y wound.Z (4.0 + sin phase * 5.0) (2.0 + cos (phase * 1.3) * 4.0) (2.0 + cos phase * 5.0) 0.5 1.0 1.0 0.7 0.3
                // Vor der Spurenvernichtung laufen die Triebwerke ein letztes Mal hoch.
                let surge = clamp 0.0 1.0 ((t - ejectAt - 1.9) / (implodeAt - ejectAt - 1.9))
                if surge > 0.0 then
                    for nz, rad in StealthWingMeshes.wraithDrives do
                        let pos = w.Position + Quat.rotateVec3 w.Rotation nz
                        InstanceBatch.push halo pos camera.Rotation (Vec3.one * ((2.0 + 13.0 * surge * surge) * flicker)) (0.3 * surge) (1.5 * surge) (1.9 * surge) 1.0
                    Lights.addPoint renderer.Lights w.Position.X w.Position.Y (w.Position.Z + 6.0) 90.0 0.2 0.9 1.0 (4.0 * surge)
            if s.Phase = SalvagePickup || s.EjectEmitted then
                // Inzwischen hat sich Reif auf der Kapsel gebildet.
                let frost = if s.Phase = SalvagePickup then 2.3 else 1.0
                InstanceBatch.push batches.Capsule s.CapsulePos s.CapsuleRot Vec3.one frost frost (frost * 1.06) 0.0
                let strobeOn =
                    s.Phase = SalvagePickup && s.PhaseTime < beaconOff &&
                    (s.PhaseTime < clampAt || s.PhaseTime >= clampAt + BeaconPeriod) && beaconActive s.BeaconTimer
                if strobeOn then
                    let sp = s.CapsulePos + Quat.rotateVec3 s.CapsuleRot (v 0.0 1.38 0.18)
                    InstanceBatch.push halo sp camera.Rotation (Vec3.one * 0.62) 2.3 0.55 0.42 1.0
                    InstanceBatch.push halo sp camera.Rotation (Vec3.one * 3.4) 1.25 0.12 0.08 1.0
                    Lights.addPoint renderer.Lights sp.X sp.Y sp.Z 32.0 1.0 0.14 0.10 1.8
            if s.Phase = SalvagePickup then
                InstanceBatch.push batches.Tug s.TugPos s.TugRot Vec3.one 0.88 0.79 0.67 0.0
                let close = smooth ((s.PhaseTime - winchAt) / (clampAt - winchAt))
                for side in [-1.0; 1.0] do
                    let rot = if side > 0.0 then s.TugRot else Quat.multiply s.TugRot (Quat.fromAxisAngle Vec3.unitY Math.PI)
                    let at x = s.TugPos + Quat.rotateVec3 s.TugRot (v (side * x) 0.0 -14.6)
                    InstanceBatch.push batches.Guides (at 5.28) rot Vec3.one 1.0 1.0 1.0 0.0
                    InstanceBatch.push batches.Shoes (at (3.15 - close * 1.82)) rot Vec3.one 1.0 1.0 1.0 0.0
                let thrust = 0.2 + 0.8 * smooth ((s.PhaseTime - clampAt - 0.8) / 0.68)
                for nz, rad in CivilTrafficMeshes.tugDrives do
                    pushDrivePlume exhaust halo camera.Rotation s.TugPos s.TugRot nz (rad * 6.4 * flicker * thrust) (rad * 0.85) 0.28 0.78 1.0
                // Warme gelbe Natrium-Scheinwerfer des Rand-Schürfers „Kalte Ader“. Aus der Ferne
                // sind es zwei Lichtpunkte, erst über der Kapsel fällt ihr Kegel auf das Gestein.
                let range = Vec3.distance s.TugPos s.CapsulePos
                let near = clamp 0.0 1.0 ((150.0 - range) / 110.0)
                for sx in [ -4.25; 4.25 ] do
                    let lampPos = s.TugPos + Quat.rotateVec3 s.TugRot (v sx 2.42 -6.2)
                    let glint = 4.8 + Vec3.distance lampPos camera.Position * 0.035
                    InstanceBatch.push halo lampPos camera.Rotation (Vec3.one * glint) 1.5 1.05 0.36 1.0
                    InstanceBatch.push halo lampPos camera.Rotation (Vec3.one * (glint * 0.42)) 2.2 1.9 1.2 1.0
                    if near > 0.0 then
                        // Im Eisstaub streut das Licht zwischen den Lampen und der Kapsel.
                        let samples = min 60 (max 6 (int (Vec3.distance lampPos s.CapsulePos * 0.8)))
                        for j in 1 .. samples do
                            let u = float j / float samples
                            let sweep = sin (s.PhaseTime * 1.8) * (1.0 - near) * 13.0
                            let p = Vec3.lerp lampPos (s.CapsulePos + v sweep 0.0 0.0) u
                            let power = 0.011 * near * (1.0 - 0.85 * u)
                            InstanceBatch.push halo p camera.Rotation (Vec3.one * (3.8 + u * 5.0)) power (power * 0.64) (power * 0.18) 1.0
                Lights.addPoint renderer.Lights s.CapsulePos.X (s.CapsulePos.Y + 4.0) (s.CapsulePos.Z - 5.0) 42.0 1.0 0.63 0.28 (3.0 * near)
                Lights.addPoint renderer.Lights (s.CapsulePos.X - 5.0) (s.CapsulePos.Y + 3.0) (s.CapsulePos.Z + 4.0) 24.0 0.40 0.55 0.85 1.3
            // Schwebender Eisstaub fängt das wenige Licht.
            let motes = dustMotes.Force()
            for i in 0 .. motes.Length - 1 do
                let struct (p, size) = motes.[i]
                let twinkle = 0.55 + 0.45 * sin (s.TotalTime * 0.9 + float i * 1.7)
                let c = 0.10 * twinkle
                InstanceBatch.push halo p camera.Rotation (Vec3.one * size) c (c * 1.1) (c * 1.3) 1.0

        ShipBreakup.push s.Breakups s.TotalTime camera.Rotation plates streaks glow rings renderer.Lights

        // Explosionen & Cyan-Phasenringe
        for bl in s.Blasts do
            let u = clamp 0.0 1.0 (bl.Age / bl.Duration)
            let fade = 1.0 - u
            let size = bl.MaxScale * (0.2 + u * 0.8)
            let r, g, b =
                if bl.Kind = 6 then 1.0, 0.19, 0.42
                elif bl.Kind = 1 then 0.16, 0.92, 1.0
                elif bl.Kind = 2 then 0.35, 0.78, 1.0
                elif bl.Kind = 3 then 1.0, 0.25, 0.32
                else 1.0, 0.58, 0.20
            if bl.Kind = 6 then
                // Die Sprungnaht klappt quer zum Anflug auf und zieht sich hinter dem Schiff zu.
                let width = bl.MaxScale * sin (Math.PI * sqrt u)
                InstanceBatch.push rings bl.Position Quat.identity (v width (width * 0.64) width) (1.6 * fade) (0.32 * fade) (0.56 * fade) 1.0
                InstanceBatch.push halo bl.Position camera.Rotation (v (width * 3.6) (width * 0.11) width) (2.5 * fade) (1.6 * fade) (2.4 * fade) 1.0
            if bl.Kind = 5 && u > 0.15 then
                InstanceBatch.push rings bl.Position camera.Rotation (Vec3.one * ((u-0.15)*bl.MaxScale*1.7))
                    (1.8*fade) (0.58*fade) (0.18*fade) 1.0
            if (bl.Kind < 3 || bl.Kind = 5) && rings.Count < rings.Capacity then
                InstanceBatch.push rings bl.Position camera.Rotation (Vec3.one * size) (r * fade) (g * fade) (b * fade) 1.0
            if glow.Count < glow.Capacity then
                InstanceBatch.push glow bl.Position camera.Rotation (Vec3.one * (size * 0.65)) (r * fade) (g * fade) (b * fade) 1.0
            Lights.addPoint renderer.Lights bl.Position.X bl.Position.Y bl.Position.Z (size * 2.2) r g b (fade * 3.0)

        renderer.VeilDensity <- if inGuetsel then 0.38 else 0.0
        renderer.HazeNear <- if inGuetsel then 180.0 else 900.0
        renderer.HazeFar <- if inGuetsel then 1800.0 else 8000.0

        Renderer.beginFrame renderer camera.View camera.Projection camera.Position
        SkyBackdrop.draw renderer sky camera (if inGuetsel then 0 else -1)

        let approaching = s.Phase = Opening && s.PhaseTime < OpeningPing
        if inGuetsel || approaching then
            for ab in asteroids do
                InstanceBatch.clear ab
            if asteroids.Length > 0 then
                let rocks = if approaching then approachRocks else rockField.Force()
                for i in 0 .. rocks.Length - 1 do
                    let struct (pos, rad, axis, spin) = rocks.[i]
                    let batch = asteroids.[i % asteroids.Length]
                    let shade = 0.17 + 0.05 * float (i % 4)
                    InstanceBatch.push batch pos (Quat.fromAxisAngle axis (float i * 0.9 + s.TotalTime * spin)) (Vec3.one * rad) shade (shade * 1.04) (shade * 1.14) 0.0
                for ab in asteroids do
                    if ab.Count > 0 then Renderer.draw renderer ab

        let reveal = wraithReveal s
        if reveal > 0.0 && reveal < 1.0 then
            Renderer.drawSweep renderer batches.Wraith (sweepFront reveal) sweepWidth
        else
            Renderer.draw renderer batches.Wraith
        Renderer.draw renderer batches.Spectre
        Renderer.draw renderer batches.Capsule
        Renderer.draw renderer batches.Tug
        Renderer.draw renderer batches.Guides
        Renderer.draw renderer batches.Shoes
        for b in batches.Allies do Renderer.draw renderer b
        for b in batches.Enemies do Renderer.draw renderer b
        Renderer.draw renderer plates

        Renderer.draw renderer exhaust
        Renderer.draw renderer halo
        Renderer.draw renderer laser
        if beams.Count > 0 then Renderer.draw renderer beams
        Renderer.draw renderer rings
        Renderer.draw renderer streaks
        Renderer.draw renderer glow
        GpuParticles.draw renderer gpuParticles camera.View camera.Fov 0.0 0.0 0.0
        Renderer.setEffects renderer s.Wraith.Boost s.Wraith.DamageFlash
        Renderer.endFrame renderer
        Hud.clear hud

        if s.Phase = Battle && hud.Width > 0.0 && hud.Height > 0.0 then
            drawBattleHud s hud camera input renderer batches
