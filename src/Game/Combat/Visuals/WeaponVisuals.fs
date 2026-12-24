namespace SpaceEngine

/// Gemeinsame Batches für Bordwaffen, auch im Jägertraining. Die zusätzlichen
/// Linien und Ringe belegen keine Simulationspartikel oder eigenen Draw-Calls.
[<RequireQualifiedAccess>]
module WeaponVisuals =
    type Frame =
        { Streaks: InstanceBatch
          Rings: InstanceBatch
          Glow: InstanceBatch
          Lights: Lights
          Eye: Vec3
          View: Quat
          Now: float
          Detail: bool }

    type Hardware =
        { Rounds: InstanceBatch
          Sockets: InstanceBatch
          Heads: InstanceBatch
          Barrels: InstanceBatch
          /// Klingen des Zhir-Ikath, im Kiefer und im Flug.
          Blades: InstanceBatch
          /// Augentürme und Brut der Mhor-Ghalath.
          Eyes: InstanceBatch
          Young: InstanceBatch
          /// Stachel und Sehnenglieder des Skir-Uzath.
          Barbs: InstanceBatch
          Links: InstanceBatch
          /// Dornen, Netze, Kokons und Fäden der Nesh-Arakath.
          Thorns: InstanceBatch
          Nets: InstanceBatch
          Snares: InstanceBatch
          Cocoons: InstanceBatch
          Filaments: InstanceBatch
          /// Speichel, Rüssel, Harz und Rettungskapseln der Vrak-Ghulath, dazu was über die wächst.
          Gobs: InstanceBatch
          Rostra: InstanceBatch
          Resin: InstanceBatch
          Pods: InstanceBatch
          Grafts: InstanceBatch
          /// Säule des Schlunds. Additiv und deshalb nicht in `each`: nach den Leuchtspuren zeichnen.
          Column: InstanceBatch }

    /// So viele Glieder hat die Sehne des Skir-Uzath in voller Länge.
    [<Literal>]
    let private SinewLinks = 48

    let hardware renderer =
        let batch mesh count =
            Renderer.createBatch renderer (Renderer.createMesh renderer mesh) count Opaque
        { Rounds = batch (WeaponMeshes.diamond ()) 560
          Sockets = batch (ProceduralMeshes.autoTurretBase ()) 8
          Heads = batch (WeaponMeshes.defenseHead ()) 8
          Barrels = batch (WeaponMeshes.create CombatVfx.ChenEffect) 8
          Blades = batch (ZhirMesh.blade ()) (4 * ZhirSystems.Blades)
          Eyes = batch (MhorMesh.eye ()) (4 * MhorSystems.Eyes)
          Young = batch (MhorMesh.drone ()) (4 * MhorSystems.Young)
          Barbs = batch (SkirMesh.barb ()) 8
          Links = batch (SkirMesh.link ()) (4 * SinewLinks)
          Thorns = batch (NeshMesh.thorn ()) 320
          Nets = batch (NeshMesh.net ()) (4 * (NeshSystems.Spread + 1))
          Snares = batch (NeshMesh.snare ()) (4 * NeshSystems.Spread)
          Cocoons = batch (NeshMesh.cocoon ()) 20
          Filaments = batch (NeshMesh.filament ()) 96
          Gobs = batch (VrakMesh.gob ()) 320
          Rostra = batch (VrakMesh.rostrum ()) 8
          Resin = batch (VrakMesh.resin ()) 64
          Pods = batch (VrakMesh.pod ()) (4 * VrakSystems.Pods)
          Grafts = batch (VrakMesh.graft ()) (4 * VrakSystems.Pods)
          Column = Renderer.createBatch renderer (Renderer.createMesh renderer (ProceduralMeshes.beamColumn ())) 16 Additive }

    let each action hardware =
        action hardware.Sockets
        action hardware.Heads
        action hardware.Barrels
        action hardware.Rounds
        action hardware.Blades
        action hardware.Eyes
        action hardware.Young
        action hardware.Barbs
        action hardware.Links
        action hardware.Thorns
        action hardware.Nets
        action hardware.Snares
        action hardware.Cocoons
        action hardware.Filaments
        action hardware.Gobs
        action hardware.Rostra
        action hardware.Resin
        action hardware.Pods
        action hardware.Grafts

    let private line frame (a: Vec3) (b: Vec3) width (color: Vec3) power =
        let d = b - a
        let length = Vec3.length d
        if length > 0.0001 && power > 0.001 then
            InstanceBatch.push frame.Streaks ((a+b)*0.5) (Quat.lookRotation d Vec3.up)
                (Vec3(width,width,length)) (color.X*power) (color.Y*power) (color.Z*power) 1.0

    let private ring frame p q radius (color: Vec3) power =
        if radius > 0.001 && power > 0.001 then
            InstanceBatch.push frame.Rings p q (Vec3.one * radius)
                (color.X*power) (color.Y*power) (color.Z*power) 1.0

    let private glow frame p size (color: Vec3) power =
        if power > 0.001 then
            InstanceBatch.push frame.Glow p frame.View (Vec3.one * size)
                (color.X*power) (color.Y*power) (color.Z*power) 1.0

    let private gold = Vec3(2.4,1.08,0.22)
    let private ice = Vec3(0.52,1.6,2.4)
    let private violet = Vec3(1.34,0.54,2.5)
    let private electric = Vec3(0.32,0.64,2.65)
    let private arcWhite = Vec3(1.95,2.2,2.5)
    let private jade = Vec3(0.26,1.80,1.12)

    /// Nur die zwei größten sichtbaren Plasmakerne erhalten eine lokale
    /// Hitzeschliere. Der Effekt bleibt auf den bestehenden Composite-Pass begrenzt.
    let refraction (renderer: Renderer) (camera: Camera) point phase =
        let view = Quat.rotateVec3 (Quat.conjugate (Camera.viewRotation camera)) (point - camera.Position)
        if view.Z < -1.0 && view.Z > -125.0 then
            let projection = camera.Projection.Data
            let k = -0.5/view.Z
            let u = 0.5 + view.X * float projection.[0] * k
            let v = 0.5 + view.Y * float projection.[5] * k
            let radius = min 76.0 (2.05 * float renderer.Height * float projection.[5] * k)
            let data = renderer.Post.Weapon
            let j = if data.[2] < data.[6] then 0 else 4
            if u > 0.0 && u < 1.0 && v > 0.0 && v < 1.0 && radius > max 6.0 (float data.[j+2]) then
                data.[j] <- float32 u
                data.[j+1] <- float32 v
                data.[j+2] <- float32 radius
                data.[j+3] <- float32 (phase % 628.3185307)

    let canopy (renderer: Renderer) (ship: Ship) now =
        let c = CombatVfx.styleOf CombatVfx.OwnerPlayer true (ship.Overdrive > 0.0) false 0 (int ship.ShotEffect)
        let k = CombatVfx.muzzleLight c (now - ship.LastLaserAt)
        if ship.Alive && k > 0.0 then
            let data = renderer.Post.Weapon
            data.[8] <- float32 (k*c.R)
            data.[9] <- float32 (k*c.G)
            data.[10] <- float32 (k*c.B)
            data.[11] <- float32 ((ship.LastLaserGuns ||| (ship.LastLaserGuns >>> 2) ||| (ship.LastLaserGuns >>> 4)) &&& 3)

    let private mixed (a: float) (b: float) t = a + (b - a) * t

    let private radial (right: Vec3) (up: Vec3) angle =
        right * cos angle + up * sin angle

    /// Alter der Ionisation hängt vom jeweiligen Ort auf der Strecke ab. Nach
    /// dem Einschlag bleibt die Spitze stehen und die Spur zerfällt von hinten.
    let private ionWake frame (tip: Vec3) (velocity: Vec3) flight age =
        let duration = min flight (WeaponFx.WakeTime - age)
        if frame.Detail && duration > 0.0 then
            let span = velocity * duration
            for i in 0 .. 5 do
                let f = float i / 6.0
                let s = 1.0 - (age + duration*f) / WeaponFx.WakeTime
                let k = 0.10 + 0.14*s
                line frame (tip - span*(f+0.16)) (tip - span*f) (0.22 + 0.39*(1.0-s)) electric (k*s*s)

    let projectile frame look seed (tip: Vec3) (velocity: Vec3) length flight =
        if length > 0.01 && frame.Detail then
            if look = CombatVfx.LookNeedle then
                ionWake frame tip velocity flight 0.0
            elif (look = CombatVfx.LookPulse || look = CombatVfx.LookOrb)
                 && Vec3.lengthSq (tip - frame.Eye) < 360.0*360.0 then
                let forward = Vec3.normalize velocity
                let plane = Quat.lookRotation forward Vec3.up
                let right, up = Quat.right plane, Quat.up plane
                let phase = seed + frame.Now * 17.0
                if look = CombatVfx.LookPulse then
                    for j in 0 .. 1 do
                        let f = float j
                        let tilt = radial right up (phase + f*3.14)
                        let q = Quat.lookRotation (forward + tilt*0.46) up
                        ring frame (tip-forward*(length*(0.23+f*0.37))) q
                            (min (length*0.22) (0.87-0.18*f)) violet 0.68
                else
                    // Kurze Entladungen zwischen Kern und Plasmafäden.
                    let center = tip-forward*(length*0.42)
                    for j in 0 .. 2 do
                        let a = phase + float j * 2.094
                        let d = radial right up a
                        let h = radial right up (a + 0.56)
                        let bend = center + d*(0.99 + 0.18*sin (a*5.0))
                        line frame (center + forward*(length*0.24)) bend 0.12 ice 0.85
                        line frame bend (center + h*0.68 - forward*(length*0.32)) 0.10 electric 0.9

    let private flash frame effect p q size k (color: Vec3) =
        let forward, right, up = Quat.forward q, Quat.right q, Quat.up q
        let u = 1.0 - k
        let r = size * (0.12 + u*0.20)
        let stem length width c = line frame p (p + forward*(size*length)) (size*width) c k
        glow frame p (size * (0.23 + 0.19*k)) color (0.65*k)
        glow frame p (size * 0.13) arcWhite (k*k)
        match effect with
        | ShipBreakup.Cause.Chen ->
            // Zwei kurze seitliche Gasaustritte der Mündungsbremse.
            for sign in [-1.0;1.0] do
                line frame p (p + right*(sign*r*1.35) + forward*0.13) 0.103 gold k
            stem 0.48 0.088 gold
        | ShipBreakup.Cause.Focus ->
            ring frame (p+forward*u) q (r*0.87) violet k
            stem 0.92 0.065 violet
        | ShipBreakup.Cause.Repeater ->
            stem 0.92 0.15 color
            line frame (p-right*r) (p+right*r) 0.095 gold k
        | ShipBreakup.Cause.Plasma ->
            ring frame (p+forward*(u*0.62)) q (r*0.64) ice (0.64*k)
            glow frame (p+forward*(u*0.9)) (r*0.91) ice (0.68*k)
        | ShipBreakup.Cause.Scatter ->
            for j in -1 .. 1 do
                line frame p (p + (forward+right*(float j*0.38))*(r*2.7)) 0.14 color k
        | ShipBreakup.Cause.Cryo ->
            for j in 0 .. 5 do
                let axis = radial right up (float j*1.047)
                line frame (p+axis*(r*0.32)) (p+axis*r+forward*0.24) 0.09 ice k
        | ShipBreakup.Cause.Rail ->
            ring frame (p+forward*(0.12+u*1.4)) q r electric (0.86*k)
            ring frame (p+forward*(u*2.3)) q (r*0.58) ice (0.51*k)
            stem 1.15 0.041 arcWhite
        | ShipBreakup.Cause.Particle ->
            // Drei gedrehte Sporenzungen aus dem Kranz der Fangzähne.
            for j in 0 .. 2 do
                let axis = radial right up (float j*2.094 + u*1.8)
                line frame (p+axis*(r*0.35)) (p+axis*(r*0.80)+forward*(r*2.1)) 0.075 color k
            stem 0.62 0.09 color
        | ShipBreakup.Cause.Lance ->
            // Zwei Feldringe laufen dem Strahl voraus, vier Fäden schließen sich um ihn.
            ring frame (p+forward*(0.2+u*2.4)) q (r*0.95) violet k
            ring frame (p+forward*(u*4.2)) q (r*0.55) color (0.7*k)
            for j in 0 .. 3 do
                let axis = radial right up (float j*1.571 + u*2.4)
                line frame (p+axis*(r*1.1)) (p+axis*(r*0.18)+forward*(r*2.6)) 0.10 color k
            stem 1.1 0.055 arcWhite
        | ShipBreakup.Cause.Sickle ->
            // Zwei Halbbögen schnappen um die Klinge auseinander.
            for sign in [-1.0;1.0] do
                line frame (p+right*(sign*r*0.5)) (p+right*(sign*r*2.4)+forward*(r*1.5)) 0.10 color k
            glow frame (p+forward*(u*1.2)) (r*1.3) color (0.55*k)
        | _ ->
            stem 0.78 0.13 color
            for j in 0 .. 2 do
                let axis = radial right up (float j*2.094 + u)
                line frame (p+axis*r) (p+axis*r*1.3+forward*r) 0.085 color k

    let diamond frame hardware (tip: Vec3) (velocity: Vec3) travel size tracer =
        let length = min travel (CombatVfx.chenStyle.Length * size)
        if length > 0.001 then
            let axis = Vec3.normalize velocity
            let q = Quat.lookRotation axis Vec3.up
            let width = CombatVfx.chenStyle.Thickness * size
            InstanceBatch.push hardware.Rounds (tip-axis*(length*0.5)) q (Vec3(width*1.35,width,length))
                1.28 1.23 1.14 0.35
            let tail = tip-axis*length
            if tracer && travel > length then
                line frame (tip-axis*(min travel (length+size*3.4))) tail (size*0.085) gold 0.73
                glow frame tail (size*0.32) gold 0.48

    /// Klingen im Kiefer. Die vorderen fliegen zuerst, Heimkehrer füllen von hinten auf.
    let blades hardware position rotation held =
        for i in ZhirMesh.bladeSlots.Length - held .. ZhirMesh.bladeSlots.Length - 1 do
            InstanceBatch.push hardware.Blades (position + Quat.rotateVec3 rotation ZhirMesh.bladeSlots.[i]) rotation
                (Vec3.one * ZhirMesh.bladeRest) 1.0 1.0 1.0 0.0

    /// Eine fliegende Klinge: kreisende Schneide, Drehscheibe und Spur. `grown` wächst beim
    /// Wurf von 0 auf 1 und schrumpft vor dem Fang zurück auf das Maß im Kiefer.
    let sickle frame hardware (p: Vec3) (velocity: Vec3) (throwRotation: Quat) homeward grown phase =
        let speed = max 1.0 (Vec3.length velocity)
        let course = velocity * (1.0 / speed)
        // Auf dem Heimweg legt sich die Klinge in die Kurve.
        let up = Quat.up throwRotation + Quat.right throwRotation * (if homeward then 0.55 * sin phase else 0.18 * sin phase)
        let plane = Quat.lookRotation course up
        let size = ZhirMesh.bladeRest + (1.15 - ZhirMesh.bladeRest) * grown
        let spin = Quat.fromAxisAngle Vec3.unitY (frame.Now * 41.0 + phase)
        InstanceBatch.push hardware.Blades p (plane * spin) (Vec3.one * size) 1.0 1.0 1.0 0.35
        let k = 0.35 + 0.65 * grown
        // Die Ringe des Effektpools stehen quer zu -Z, die Klinge kreist um ihre Hochachse.
        ring frame p (plane * Quat.fromAxisAngle Vec3.unitX (System.Math.PI * 0.5)) (size * 1.04) jade (0.85 * k)
        let tail = min 15.0 (speed * 0.034) * grown
        let side = Quat.right plane * (size * 0.86)
        line frame (p + side) (p + side * 0.35 - course * tail) 0.16 jade (0.62 * k)
        line frame (p - side) (p - side * 0.35 - course * tail) 0.16 jade (0.62 * k)
        glow frame p (size * 2.1) jade (0.20 * k)

    let defense frame hardware (ship: Ship) position rotation visible (guns: PointDefense.Gun[]) =
        let sockets = PointDefense.sockets ship
        if ship.Alive then
            for i in 0 .. sockets.Length-1 do
                let g = guns.[i]
                let pivot = position + Quat.rotateVec3 rotation sockets.[i]
                let q = rotation * g.Aim
                let axis = Quat.forward q
                let age = frame.Now - g.LastShot
                let recoil = WeaponFx.travel ShipBreakup.Cause.Chen age
                let muzzle = pivot + axis*(PointDefense.Barrel - recoil)
                // Die Mhor-Ghalath wehrt mit Nesselwimpern ab, die schon am Rumpf wachsen.
                if visible && ship.Mhor.IsNone then
                    InstanceBatch.push hardware.Sockets pivot rotation (Vec3(0.52,0.72,0.52)) 0.87 0.87 0.87 0.0
                    InstanceBatch.push hardware.Heads pivot q Vec3.one 1.0 1.0 1.0 0.0
                    InstanceBatch.push hardware.Barrels (muzzle-axis*0.045) q (Vec3.one*0.63) 1.0 1.0 1.0 0.0
                let k = CombatVfx.muzzleLight CombatVfx.chenStyle age
                if k > 0.0 then flash frame ShipBreakup.Cause.Chen muzzle q 0.93 k gold
                for r in g.Rounds do
                    diamond frame hardware r.Position r.Velocity (r.Age*Vec3.length r.Velocity) 0.63 true

    /// Die Plasma-Lanzen des Khar-Vulkath glühen mit jeder Salve heller, bis sie feuern.
    let private lances frame (ship: Ship) position rotation visible =
        let style = CombatVfx.lanceStyle
        let c = Vec3(style.R,style.G,style.B)
        let charge = KharSystems.lanceCharge ship.LanceSalvos
        let lance i (socket: Vec3) =
            let tip = position + Quat.rotateVec3 rotation socket
            if visible && charge > 0.0 then
                let beat = 1.0 + 0.14*charge*sin (frame.Now*34.0 + float i)
                glow frame tip (0.14+0.34*charge) c (0.62*charge*charge*beat)
                if charge >= 1.0 then ring frame tip rotation (0.19*beat) violet 0.7
            let k = CombatVfx.muzzleLight style (frame.Now - ship.WeaponFx.Last.[i])
            if k > 0.0 then
                flash frame ShipBreakup.Cause.Lance tip rotation style.Muzzle k c
                Lights.addPoint frame.Lights tip.X tip.Y tip.Z 9.0 c.X c.Y c.Z (1.1*k)
        lance 4 ShipHardpoints.kharLanceLeft
        lance 5 ShipHardpoints.kharLanceRight

    let mounts frame (ship: Ship) position rotation (outfit: OutfitVisuals) visible large upgraded =
        let fx = ship.WeaponFx
        for wake in fx.Wakes do
            ionWake frame wake.Tip wake.Velocity wake.Flight (max 0.0 (frame.Now - wake.At))
        if ship.Alive then
            let effect = int ship.ShotEffect
            let style = CombatVfx.styleOf CombatVfx.OwnerPlayer true (ship.Overdrive > 0.0) false 0 effect
            let c = Vec3(style.R,style.G,style.B)
            // Die Werfer der Alien-Jäger sind gewachsen: ohne Rohr, nur mit Glut im Schlund.
            let grown = ship.ShotEffect = ShipBreakup.Cause.Particle || ship.ShotEffect = ShipBreakup.Cause.Sickle || ship.ShotEffect = ShipBreakup.Cause.Thorn || ship.ShotEffect = ShipBreakup.Cause.Spit
            let barrels = if visible && not grown then Some (OutfitVisuals.barrels outfit effect) else None
            let forward = Quat.forward rotation
            let gun i (socket: Vec3) =
                // Die schmalen Außenlafetten der DAA tragen kleinere Mäntel.
                let scale =
                    if large then (if i < 2 then 0.69 else 0.58) * PlayerKit.classIIScale
                    elif ship.GunLeft.X = ShipHardpoints.wraithGunLeft.X then 1.08
                    elif ship.IsKhar then (if i < 2 then 0.86 else 0.62) * ShipHardpoints.lightGunScale * PlayerKit.classIScale
                    else ShipHardpoints.lightGunScale * PlayerKit.classIScale
                let age = frame.Now - fx.Last.[i]
                let heat = WeaponFx.heat fx frame.Now i
                let recoil = WeaponFx.travel ship.ShotEffect age
                // Die optionale Verstärkerfassung ragt vor den Serienlauf.
                let sleeve = if not upgraded || (ship.IsKhar && i >= 2) then 0.0 elif large then 0.27 else 0.205
                let offset = sleeve - scale * recoil
                let origin = position + Quat.rotateVec3 rotation socket + forward*offset
                match barrels with
                | Some batch ->
                    InstanceBatch.push batch origin rotation (Vec3.one*scale) 1.0 1.0 1.0 (heat*0.25)
                    if heat > 0.045 then
                        let hot = if ship.ShotEffect = ShipBreakup.Cause.Repeater || ship.ShotEffect = ShipBreakup.Cause.Chen then gold else c
                        let chamber = origin - forward*(scale*0.22)
                        glow frame chamber (scale*(0.23+0.23*heat)) hot (0.85*heat)
                        if ship.ShotEffect = ShipBreakup.Cause.Cryo then
                            ring frame chamber rotation (0.16*scale) ice heat
                | None when visible && heat > 0.045 ->
                    glow frame (origin - forward*(scale*0.30)) (scale*(0.26+0.24*heat)) c (0.75*heat)
                | None -> ()
                let k = CombatVfx.muzzleLight style age
                if k > 0.0 && ship.LastLaserGuns &&& (1 <<< i) <> 0 then
                    let p = origin + forward*(scale*0.072)
                    flash frame ship.ShotEffect p rotation style.Muzzle k c
                    Lights.addPoint frame.Lights p.X p.Y p.Z (4.0+style.Muzzle) c.X c.Y c.Z (0.8*k)
            gun 0 ship.GunLeft
            gun 1 ship.GunRight
            if ship.IsDaaFrigate then
                gun 2 ShipHardpoints.daaGunLeft
                gun 3 ShipHardpoints.daaGunRight
            elif ship.IsKhar then
                gun 2 ShipHardpoints.kharLowerLeft
                gun 3 ShipHardpoints.kharLowerRight
                lances frame ship position rotation visible

    let private amber = Vec3(2.5, 1.15, 0.22)
    let private ember = Vec3(1.9, 0.62, 0.08)
    let private white = Vec3(2.6, 2.2, 1.5)

    /// Der Strahl aus dem Schlund: Kern, zwei Säume, drei gedrehte Fäden und Ringe, die nach vorn laufen.
    let private maw frame hardware (state: MhorSystems.State) (ship: Ship) (position: Vec3) (rotation: Quat) =
        let beam = state.Lance
        let charge = min 1.0 (beam.Charge / beam.Profile.ChargeTime)
        if charge > 0.0 then
            let muzzle = position + Quat.rotateVec3 rotation ShipHardpoints.mhorMaw
            let forward, right, up = Quat.forward rotation, Quat.right rotation, Quat.up rotation
            let pulse = 0.92 + 0.08 * sin (frame.Now * 47.0)
            glow frame muzzle (1.8 + 2.4 * charge) amber (0.75 * charge * pulse)
            glow frame muzzle (0.7 + 0.8 * charge) white (0.65 * charge * charge)
            Lights.addPoint frame.Lights muzzle.X muzzle.Y muzzle.Z 22.0 1.0 0.55 0.12 (2.0 * charge)
            // Sammeln: Fäden aus dem Kranz ziehen in die Kehle.
            for j in 0 .. 5 do
                let axis = radial right up (float j * 1.0472 + frame.Now * 3.0)
                line frame (muzzle + axis * (2.7 - 1.3 * charge) + forward * 1.8) (muzzle + forward * 0.2) 0.14 amber (0.6 * charge)
            if beam.Firing then
                let finish = beam.Impact + (position - ship.Position)
                let axis = finish - muzzle
                let length = Vec3.length axis
                if length > 0.5 then
                    let course = axis * (1.0 / length)
                    let turn = Quat.lookRotation axis Vec3.up
                    let layer width (color: Vec3) k =
                        InstanceBatch.push hardware.Column muzzle turn (Vec3(width, width, length))
                            (color.X * k) (color.Y * k) (color.Z * k) 1.0
                    layer (3.6 * pulse) violet 0.07
                    layer (1.9 * pulse) amber 0.30
                    layer (0.62 * pulse) white 0.85
                    let side, lift = Quat.right turn, Quat.up turn
                    if frame.Detail then
                        // Drei Fäden winden sich um die ersten hundert Meter.
                        let span = min length 120.0
                        for strand in 0 .. 2 do
                            let at i =
                                let d = span * float i / 22.0
                                let a = float strand * 2.0944 + d * 0.11 - frame.Now * 14.0
                                muzzle + course * d + radial side lift a * (1.55 * min 1.0 (d / 9.0))
                            for i in 0 .. 21 do
                                line frame (at i) (at (i + 1)) 0.20 violet (0.75 * (1.0 - float i / 24.0))
                        for i in 0 .. 5 do
                            let d = (frame.Now * 260.0 + float i * length / 6.0) % length
                            ring frame (muzzle + course * d) turn 1.7 amber 0.45
                    glow frame finish (5.0 * pulse) amber 0.9
                    glow frame finish (2.0 * pulse) white 0.9
                    Lights.addPoint frame.Lights finish.X finish.Y finish.Z 26.0 1.0 0.55 0.15 (2.6 * pulse)

    /// Schlund, Augentürme und Brut der Mhor-Ghalath. `alpha` interpoliert die Jungen,
    /// `eyes` blendet die Türme in der eigenen Cockpitsicht aus.
    let mother frame hardware (ship: Ship) (position: Vec3) (rotation: Quat) alpha eyes =
        match ship.Mhor with
        | Some state when ship.Alive ->
            if eyes then
                for i in 0 .. state.Eyes.Length - 1 do
                    let eye = state.Eyes.[i]
                    let pivot = position + Quat.rotateVec3 rotation ShipHardpoints.mhorEyes.[i]
                    // Vor dem ersten Schritt (Einweisung) schauen alle geradeaus.
                    let aim = if eye.Aim = Quat.identity then rotation else eye.Aim
                    InstanceBatch.push hardware.Eyes pivot aim Vec3.one 1.0 1.0 1.0 (0.4 * eye.Flash)
                    if eye.Flash > 0.05 then
                        let tip = pivot + Quat.forward aim * 0.8
                        flash frame ShipBreakup.Cause.Particle tip aim 0.9 eye.Flash violet
                        Lights.addPoint frame.Lights tip.X tip.Y tip.Z 9.0 0.6 0.25 1.0 (1.4 * eye.Flash)
            for drone in state.Brood do
                if drone.Stage <> MhorSystems.Nested then
                    let p = Vec3.lerp drone.PrevPosition drone.Position alpha
                    let v = drone.Velocity
                    let heading = if Vec3.lengthSq v > 1.0 then Quat.lookRotation v (Quat.up rotation) else rotation
                    InstanceBatch.push hardware.Young p heading Vec3.one 1.0 1.0 1.0 0.3
                    let tail = p - Quat.forward heading * 1.1
                    glow frame tail 1.9 ember 0.55
                    if frame.Detail && Vec3.lengthSq v > 1.0 then
                        line frame tail (tail - Vec3.normalize v * 5.0) 0.32 amber 0.5
            maw frame hardware state ship position rotation
        | _ -> ()

    let private coral = Vec3(2.3, 0.36, 0.20)
    let private shieldBlue = Vec3(0.36, 1.45, 2.5)

    /// Stachel und Sehne des Skir-Uzath. `sheath` zeigt den ruhenden Stachel am Schwanz,
    /// in der eigenen Cockpitsicht fehlt er.
    let stinger frame hardware (ship: Ship) (position: Vec3) (rotation: Quat) alpha sheath =
        match ship.Skir with
        | Some state when ship.Alive ->
            let tip = position + Quat.rotateVec3 rotation ShipHardpoints.skirSting
            let forward = Quat.forward rotation
            let barb (root: Vec3) turn size glowing =
                InstanceBatch.push hardware.Barbs root turn (Vec3.one * size) 1.0 1.0 1.0 glowing
            if state.Stage = SkirSystems.Ready then
                if sheath then barb tip rotation SkirMesh.barbRest 0.0
            else
                let p = Vec3.lerp state.PrevPosition state.Position alpha
                let cable = p - tip
                let length = Vec3.length cable
                let axis = if length > 0.01 then cable * (1.0 / length) else forward
                let up = Quat.up rotation
                let seated = state.Stage = SkirSystems.Hooked
                // Auf den ersten Metern spreizt der Stachel seine Haken, vor dem Köcher legt er sie an.
                let grown = min 1.0 (length / 14.0)
                let size = SkirMesh.barbRest + (1.7 - SkirMesh.barbRest) * grown
                let course = if Vec3.lengthSq state.Course > 0.5 then state.Course else axis
                let root = p - course * (size * (if seated then 0.62 else 0.95))
                barb root (Quat.lookRotation course up) size (if seated then 0.5 else 0.3)

                // Die Sehne: gespannt fast gerade, sonst wellt sie sich.
                let span = root - tip
                let reach = Vec3.length span
                if reach > 0.3 then
                    let along = span * (1.0 / reach)
                    let frameTurn = Quat.lookRotation along up
                    let side, lift = Quat.right frameTurn, Quat.up frameTurn
                    let slack = if seated then 0.16 + 0.55 * (1.0 - min 1.0 (state.Strain * 6.0)) else 1.0
                    let swing = slack * min 1.9 (reach * 0.018)
                    let pace = if state.Stage = SkirSystems.Reeling then -26.0 else 17.0
                    let at t =
                        // Zum Stachel hin läuft die Welle aus: Er zieht die Sehne hinter sich glatt.
                        let envelope = sin (System.Math.PI * t) * (1.0 - t) * 1.7 * swing
                        let phase = t * reach * 0.07 - frame.Now * pace
                        tip + span * t + side * (envelope * sin phase) + lift * (envelope * 0.8 * cos (phase * 0.83 + 0.6))
                    let count = max 3 (min SinewLinks (int (reach / 3.2) + 3))
                    let thick = 0.085 + 0.045 * (1.0 - min 1.0 (state.Strain * 2.0))
                    let mutable a = at 0.0
                    for i in 1 .. count do
                        let b = at (float i / float count)
                        let d = b - a
                        let long = Vec3.length d
                        if long > 1e-4 then
                            // Zum Stachel hin wird die Sehne dicker, damit sie auch in der Ferne zu sehen ist.
                            let width = thick * (1.0 + 0.012 * reach * float i / float count)
                            InstanceBatch.push hardware.Links a (Quat.lookRotation d up) (Vec3(width, width, long)) 1.0 1.0 1.0 0.18
                            line frame a b (width * 3.4) coral (0.16 + 0.22 * state.Strain + 0.20 * state.Flow)
                        a <- b
                    // Zehren: Perlen aus Schildenergie oder Blut laufen zum Jäger.
                    if seated && state.Catch <> SkirSystems.Rock then
                        let c = if state.Rich then shieldBlue else coral
                        let beads = if frame.Detail then 7 else 4
                        for i in 0 .. beads - 1 do
                            let s = float i / float beads + frame.Now * 1.5
                            let t = 1.0 - (s - floor s)
                            let q = at t
                            glow frame q (0.9 + 0.8 * t) c 0.85
                            line frame q (at (min 1.0 (t + 2.2 / max 6.0 reach))) 0.34 c 0.75
                        // Das Gift sammelt sich an der Wunde.
                        glow frame p (1.6 + 3.4 * state.Venom) coral (0.35 + 0.55 * state.Venom)
                        Lights.addPoint frame.Lights p.X p.Y p.Z 14.0 1.0 0.18 0.10 (0.6 + 1.8 * state.Venom)
                        // Am Schwanz kommt an, was der Stachel saugt.
                        glow frame tip (0.7 + 0.7 * state.Flow) c (0.5 + 0.5 * state.Flow)
                        Lights.addPoint frame.Lights tip.X tip.Y tip.Z 7.0 (c.X * 0.4) (c.Y * 0.4) (c.Z * 0.4) (0.5 + 0.8 * state.Flow)
                    elif state.Stage = SkirSystems.Flying then
                        line frame root (root - course * 7.0) 0.40 coral 0.55
                        glow frame p 1.5 coral 0.5
            let k = CombatVfx.muzzleLight CombatVfx.barbStyle (frame.Now - ship.LastLaserAt)
            if k > 0.0 && ship.ShotEffect = ShipBreakup.Cause.Barb then
                flash frame ShipBreakup.Cause.Barb tip rotation 1.2 k coral
                Lights.addPoint frame.Lights tip.X tip.Y tip.Z 9.0 1.0 0.22 0.12 (1.4 * k)
        | _ -> ()

    let private silver = Vec3(1.15, 1.55, 2.5)
    let private frostWhite = Vec3(2.1, 2.4, 2.9)

    /// Ein fliegender Giftdorn. Die Spitze liegt am Ort des Bolzens, dahinter weht ein Silberfaden.
    let thorn frame hardware (tip: Vec3) (velocity: Vec3) flown =
        let speed = max 1.0 (Vec3.length velocity)
        let course = velocity * (1.0 / speed)
        let size = 1.9 * min 1.0 (0.35 + flown * 9.0)
        let root = tip - course * size
        InstanceBatch.push hardware.Thorns root (Quat.lookRotation course Vec3.up) (Vec3(size * 1.25, size * 1.25, size)) 1.0 1.0 1.0 0.45
        let tail = min 9.0 (speed * flown)
        if tail > size then line frame root (tip - course * tail) 0.17 silver 0.62
        glow frame root 0.85 silver 0.42

    /// Ein Faden zwischen zwei Punkten, in der Mitte `sag` tief durchhängend.
    let private strand hardware (a: Vec3) (b: Vec3) (drop: Vec3) thick pieces =
        let at t = Vec3.lerp a b t + drop * (4.0 * t * (1.0 - t))
        let mutable from = at 0.0
        for i in 1 .. pieces do
            let till = at (float i / float pieces)
            let d = till - from
            let length = Vec3.length d
            if length > 1e-4 then
                InstanceBatch.push hardware.Filaments from (Quat.lookRotation d Vec3.up) (Vec3(thick, thick, length)) 1.0 1.0 1.0 0.5
            from <- till

    /// Dornen in den Knien, gespanntes Netz und alle Netze draußen. `outside` zeigt, was am
    /// Rumpf sitzt; in der eigenen Cockpitsicht fehlt es.
    let weaver frame hardware (ship: Ship) (position: Vec3) (rotation: Quat) alpha outside =
        match ship.Nesh with
        | Some state when ship.Alive ->
            let at socket = position + Quat.rotateVec3 rotation socket
            let armed = Ship.bristles ship
            for leg in 0 .. NeshSystems.Legs - 1 do
                let spent = state.Spent.[leg]
                let muzzle = at ShipHardpoints.neshThorns.[leg]
                if outside then
                    // Der nächste Dorn schiebt sich aus der Scheide nach.
                    let grown = 1.0 - spent * spent
                    if grown > 0.04 then
                        let root = at (ShipHardpoints.neshThorns.[leg] + Vec3(0.0, 0.0, 0.30))
                        let size = NeshMesh.thornRest * grown
                        InstanceBatch.push hardware.Thorns root rotation (Vec3.one * size) 1.0 1.0 1.0 0.0
                let k = max 0.0 ((spent - 0.90) / 0.10)
                if armed && k > 0.0 then
                    glow frame muzzle (0.6 + 0.9 * k) silver (0.9 * k)
                    line frame muzzle (muzzle + Quat.forward rotation * (1.6 * k)) 0.22 frostWhite (0.7 * k)
                    Lights.addPoint frame.Lights muzzle.X muzzle.Y muzzle.Z 7.0 0.55 0.75 1.2 (0.9 * k)
            if outside && state.Stock > 0 then
                // Das nächste Netz spannt sich zwischen den Vorderbeinen auf.
                let ready = 1.0 - state.Pause / NeshSystems.throwPause
                let size = NeshMesh.netRest * (0.15 + 0.85 * ready)
                InstanceBatch.push hardware.Nets (at ShipHardpoints.neshSilk) rotation (Vec3(size, size * 0.62, size)) 1.0 1.0 1.0 0.0
            for net in state.Nets do
                if net.Stage <> NeshSystems.Folded then
                    let p = Vec3.lerp net.PrevPosition net.Position alpha
                    let flying = net.Stage = NeshSystems.Flying
                    let spin = Quat.fromAxisAngle Vec3.unitZ (net.Clock * (if flying then 2.4 else 0.22))
                    let q = Quat.lookRotation net.Course (Quat.up rotation) * spin
                    let size =
                        if flying then NeshSystems.spread net.Clock
                        else
                            let open' = min 1.0 (net.Clock / NeshSystems.netOpening)
                            // In den letzten Sekunden fällt die Falle in sich zusammen.
                            let left = min 1.0 ((NeshSystems.trapLife - net.Clock) / 1.5)
                            NeshSystems.trapSize * open' * left * (1.0 + 0.015 * sin (frame.Now * 2.1))
                    InstanceBatch.push (if flying then hardware.Nets else hardware.Snares) p q (Vec3(size, size, size * (if flying then 1.0 else 0.45))) 1.0 1.0 1.0 0.4
                    glow frame p (size * 0.20) silver (if flying then 0.55 else 0.35)
                    Lights.addPoint frame.Lights p.X p.Y p.Z (size * 1.5) 0.45 0.65 1.0 0.7
                    let beads = if frame.Detail then 12 else 6
                    for i in 0 .. beads - 1 do
                        let a = 6.2831853 * float i / float beads
                        let rim = p + Quat.rotateVec3 q (Vec3(cos a * size, sin a * size, 0.0))
                        // Am Rand sitzen die Klebtropfen, im Flug ziehen sie Fäden nach.
                        let beat = if flying then 1.0 else 0.55 + 0.45 * sin (frame.Now * 3.0 + float i * 2.1)
                        glow frame rim (0.9 + 0.02 * size) silver (0.8 * beat)
                        if flying then line frame rim (rim - net.Course * (3.0 + 0.30 * size)) 0.16 silver 0.5
                    if flying && net.Flown < 46.0 then
                        let silk = at ShipHardpoints.neshSilk
                        line frame silk p 0.12 silver (0.8 * (1.0 - net.Flown / 46.0))
        | _ -> ()

    /// Was an der Beute hängt: steckende Dornen, das berstende Gift und der Kokon.
    let webbed frame hardware (ship: Ship) (position: Vec3) (rotation: Quat) =
        let web = ship.Web
        if ship.Alive && (web.Thorns > 0 || web.Held > 0.0 || web.Burst > 0.0) then
            let at local = position + Quat.rotateVec3 rotation local
            // Mit jedem Dorn pulst das Gift schneller.
            let dose = float web.Thorns / float NeshSystems.Legs
            for i in 0 .. web.Thorns - 1 do
                let course = Quat.rotateVec3 rotation web.Courses.[i]
                let seat = at web.Seats.[i]
                InstanceBatch.push hardware.Thorns (seat - course * 1.15) (Quat.lookRotation course (Quat.up rotation)) (Vec3(2.0, 2.0, 1.6)) 1.0 1.0 1.0 0.35
                let beat = 0.5 + 0.5 * sin (frame.Now * (6.0 + 16.0 * dose) + float i)
                glow frame (seat - course * 1.0) (0.7 + 0.9 * dose) silver (0.25 + 0.55 * dose * beat)
            if web.Burst > 0.0 then
                let center = at ship.ObbCenter
                let k = web.Burst * web.Burst
                glow frame center (ship.Radius * (1.5 + 1.8 * (1.0 - web.Burst))) frostWhite (0.7 * k)
                Lights.addPoint frame.Lights center.X center.Y center.Z (ship.Radius * 5.0) 0.7 0.9 1.4 (3.0 * k)
            if web.Held > 0.0 then
                let age = web.Span - web.Held
                let torn = min 1.0 (web.Torn / NeshSystems.tearRoll)
                // Es schlägt zusammen, zieht sich fest und platzt beim Aufreißen auf.
                let size = 1.28 + 1.5 * max 0.0 (1.0 - age / 0.22) + 0.35 * torn * torn + 0.25 * max 0.0 (1.0 - web.Held / 0.25)
                let half = ship.ObbHalf
                // Flache Rümpfe bekommen einen etwas volleren Kokon.
                let full = 0.34 * max half.X half.Z
                let scale = Vec3(max half.X full, max half.Y full, max half.Z full) * size
                let q = rotation * Quat.fromAxisAngle Vec3.unitZ (0.30 * torn)
                InstanceBatch.push hardware.Cocoons (at ship.ObbCenter) q scale 1.0 1.0 1.0 0.35
                let center = at ship.ObbCenter
                Lights.addPoint frame.Lights center.X center.Y center.Z (ship.Radius * 3.0) 0.5 0.7 1.1 0.9

    /// Die Naht zwischen zwei Schiffen aus demselben Netz: drei hängende Fäden.
    let seam frame hardware (a: Ship) (pa: Vec3) (b: Ship) (pb: Vec3) =
        let gap = Vec3.length (pb - pa)
        if gap > 1.0 then
            let along = (pb - pa) * (1.0 / gap)
            let turn = Quat.lookRotation along Vec3.up
            for i in 0 .. 2 do
                let out = radial (Quat.right turn) (Quat.up turn) (float i * 2.094 + 0.5)
                let sag = out * (1.2 + 0.05 * gap + 0.4 * sin (frame.Now * 5.0 + float i * 2.0))
                let thick = 0.055 + 0.0006 * gap
                strand hardware (pa + out * (a.Radius * 0.45)) (pb + out * (b.Radius * 0.45)) sag thick 6
            line frame pa pb 0.34 silver (0.22 + 0.12 * sin (frame.Now * 9.0))

    // ---------------------------------------------------------------------------------
    //  Vrak-Ghulath: Speichel, Rüssel, Kapseln und leere Schiffe
    // ---------------------------------------------------------------------------------

    /// So groß ist eine Rettungskapsel gegenüber ihrem Modell: knapp 1,8 m.
    let private podSize = 0.75

    let private bile = Vec3(1.55, 1.85, 0.16)
    let private hotBile = Vec3(2.3, 2.5, 0.75)

    /// Ein fliegender Klumpen. Er wabbelt und zieht zwei Tropfen und einen dünnen Faden nach.
    let spit frame hardware seed (tip: Vec3) (velocity: Vec3) flown =
        let speed = max 1.0 (Vec3.length velocity)
        let course = velocity * (1.0 / speed)
        let size = 0.40 * min 1.0 (0.35 + flown * 7.0)
        let sway = 0.16 * sin (frame.Now * 31.0 + seed)
        let q = Quat.lookRotation course Vec3.up
        InstanceBatch.push hardware.Gobs (tip - course * size) q (Vec3(size * (1.0 + sway), size * (1.0 - sway), size * 1.55)) 1.0 1.0 1.0 0.35
        let tail = speed * flown
        if frame.Detail && tail > 3.0 then
            let side = radial (Quat.right q) (Quat.up q) seed
            for i in 1 .. 2 do
                let back = 1.6 * float i + 0.4 * sin (seed * 3.0 + float i)
                InstanceBatch.push hardware.Gobs (tip - course * back + side * (0.16 * float i)) q (Vec3.one * (size * (0.46 - 0.12 * float i))) 1.0 1.0 1.0 0.3
        if tail > size then line frame tip (tip - course * min 5.5 tail) 0.20 bile 0.30
        glow frame (tip - course * size) 1.1 bile 0.34

    /// Was der Raubwanze gehört, aber nicht an ihr hängen muss: Kapseln auf dem Rücken und im Freien
    /// und die leeren Schiffe. `hull` nennt zu einem Modell seinen Batch und seinen Maßstab.
    let private haul frame hardware (state: VrakSystems.State) (at: Vec3 -> Vec3) rotation alpha outside (hull: int -> (InstanceBatch * float) option) =
        let ease x = let x = max 0.0 (min 1.0 x) in x * x * (3.0 - 2.0 * x)
        let place seat =
            let yaw = [| 0.0; 0.20; -0.20 |].[seat]
            at ShipHardpoints.vrakBack.[seat],
            rotation * Quat.fromAxisAngle Vec3.unitY yaw * Quat.fromAxisAngle Vec3.unitX (if seat = 0 then 0.06 else 0.03) * Quat.fromAxisAngle Vec3.unitZ (-0.32 * float (sign yaw))
        let capsule p q size =
            InstanceBatch.push hardware.Pods p q (Vec3.one * (podSize * size)) 1.0 1.0 1.0 0.0
            // Der Peilsender blinkt weiter, auch wenn keiner mehr kommt.
            if frame.Now * 0.9 % 1.0 < 0.14 then glow frame (p + Quat.rotateVec3 q (Vec3(0.0, 0.54, 0.67) * podSize)) 0.7 (Vec3(2.2, 0.36, 0.10)) 0.8
        for pod in state.Pod do
            let free = Vec3.lerp pod.PrevPosition pod.Position alpha
            match pod.Stage with
            | VrakSystems.Gone -> ()
            | VrakSystems.Worn ->
                if outside then
                    let p, q = place pod.Seat
                    capsule p q 1.0
                    // In der ersten Viertelminute wächst alles darüber. Dünnes Harz wird dunkel.
                    let grown = ease ((pod.Clock - VrakSystems.fetchTime) / 14.0)
                    let kept = pod.Strength / max 1.0 pod.Full
                    let tone = 0.35 + 0.65 * kept
                    InstanceBatch.push hardware.Grafts p q (Vec3.one * (podSize * mixed 0.90 1.0 (max 0.35 grown))) tone tone tone 0.0
            | VrakSystems.Fetched ->
                let k = ease (pod.Clock / VrakSystems.fetchTime)
                let spot, turn = place pod.Seat
                let p = Vec3.lerp free spot k
                if outside || k < 0.7 then
                    capsule p (Quat.slerp pod.Rotation turn k) 1.0
                    // Klebfäden ziehen sie heran.
                    for x in [ -0.9; 0.0; 0.9 ] do line frame (at (Vec3(x, 0.45, 1.3))) p 0.12 bile (0.7 * (1.0 - k))
            | VrakSystems.Stowed ->
                // Im Rücken ist kein Platz mehr: Sie rutscht hinten in den Sack.
                let k = ease (pod.Clock / VrakSystems.stowTime)
                let sack = at (Vec3(0.0, 0.25, 3.1))
                let p = Vec3.lerp free sack k
                if outside then
                    capsule p (Quat.slerp pod.Rotation rotation k) (1.0 - 0.85 * k * k)
                    glow frame sack 2.6 bile (0.7 * sin (3.1415927 * k))
            | _ ->
                capsule free pod.Rotation 1.0
                // Weißes Blitzlicht wie bei jeder Rettungskapsel: Hier treibt jemand, den man holen kann.
                if frame.Now * 1.1 % 1.0 < 0.16 then
                    // Von nahem ein kleiner Blitz am Sender, auf Entfernung gleich groß im Bild und damit zu finden.
                    let lamp, far = free + Quat.rotateVec3 pod.Rotation (Vec3(0.0, 0.62, 0.67) * podSize), Vec3.distance frame.Eye free
                    glow frame lamp (max 0.45 (0.010 * far)) (Vec3(2.6, 2.7, 2.8)) 1.0
                    glow frame lamp (max 1.3 (0.028 * far)) (Vec3(0.75, 0.80, 0.90)) 0.6
                    Lights.addPoint frame.Lights free.X free.Y free.Z 16.0 0.95 0.97 1.0 1.4
        for husk in state.Husk do
            if husk.Stage <> VrakSystems.Gone then
                match hull husk.Skin with
                | Some (batch: InstanceBatch, scale) when batch.Count < batch.Capacity ->
                    let p = Vec3.lerp husk.PrevPosition husk.Position alpha
                    let q = husk.Rotation
                    // Ohne Strom ist das Schiff dunkel. Nur ein Notlicht im aufgebrochenen Cockpit blinkt noch.
                    let dim = mixed 1.0 0.50 (ease (husk.Clock / 0.8))
                    let tone = if husk.Stage = VrakSystems.Adrift then dim else 0.62
                    InstanceBatch.push batch p q (Vec3.one * scale) tone (tone * 0.95) (tone * 0.88) 0.0
                    let hole = p + Quat.rotateVec3 q husk.Wound
                    let size = 0.10 * husk.Span
                    for x, z, part in [ 0.30, 0.15, 0.42; -0.34, -0.10, 0.36; 0.05, 0.42, 0.30 ] do
                        InstanceBatch.push hardware.Resin (hole + Quat.rotateVec3 q (Vec3(x * size, -0.10 * size, z * size))) q (Vec3(part, 0.6 * part, part) * size) 0.8 0.8 0.8 0.0
                    if (frame.Now * 1.3 + 0.17 * husk.Span) % 1.0 < 0.22 then glow frame hole (0.9 * size + 0.5) (Vec3(2.4, 0.22, 0.06)) 0.75
                    match husk.Stage with
                    | VrakSystems.Fetched ->
                        for x in [ -1.1; 1.1 ] do line frame (at (Vec3(x, 0.45, -1.2))) p 0.16 bile 0.75
                        glow frame p (0.6 * husk.Span) bile 0.25
                    | VrakSystems.Flung ->
                        line frame p (p - Vec3.normalize husk.Velocity * min 16.0 husk.Flown) 0.34 bile 0.40
                        glow frame p (0.6 * husk.Span) bile 0.30
                    | _ -> ()
                | _ -> ()

    /// Der Rüssel zeigt in Ruhe nach vorn. Im Sprung streckt er sich, am Rücken der Beute klappt er
    /// nach unten und zieht die Kapsel aus dem Cockpit. Dazu alles aus `haul`.
    let sucker frame hardware (ship: Ship) (position: Vec3) (rotation: Quat) alpha outside hull =
        let at socket = position + Quat.rotateVec3 rotation socket
        // Kapseln und leere Schiffe treiben weiter, auch wenn sie selbst schon tot ist.
        ship.Vrak |> Option.iter (fun state -> haul frame hardware state at rotation alpha (outside && ship.Alive) hull)
        match ship.Vrak with
        | Some state when ship.Alive ->
            let forward = Quat.forward rotation
            let ease x = let x = max 0.0 (min 1.0 x) in x * x * (3.0 - 2.0 * x)
            let since = frame.Now - ship.LastLaserAt
            let spat = if Ship.drools ship then CombatVfx.muzzleLight CombatVfx.spitStyle since else 0.0
            let pulling = state.Stage = VrakSystems.Pulling
            let pump = if pulling then sin (frame.Now * 15.0) else 0.0
            let pitch, length =
                match state.Stage with
                | VrakSystems.Leaping -> mixed ShipHardpoints.vrakDroop -0.05 (ease (state.Clock / 0.18)), mixed ShipHardpoints.vrakBeak 2.5 (ease (state.Clock / 0.25))
                | VrakSystems.Pulling -> mixed -0.05 -1.10 (ease (state.Clock / 0.20)), 1.85 + 0.10 * pump
                | _ ->
                    // Nach dem Fang klappt er langsam zurück, beim Speien zuckt er.
                    let back = ease (state.Rest / 0.8 - 0.4)
                    ShipHardpoints.vrakDroop - 0.35 * back + 0.015 * sin (frame.Now * 1.7), ShipHardpoints.vrakBeak * (1.0 - 0.07 * spat)
            let turn = rotation * Quat.fromAxisAngle Vec3.unitX pitch
            let along = Quat.forward turn
            let jaw = at ShipHardpoints.vrakJaw
            let tip = jaw + along * length
            if outside then
                let thick = 1.62 * (1.0 + 0.10 * pump + 0.06 * spat)
                InstanceBatch.push hardware.Rostra jaw turn (Vec3(thick, thick, length)) 1.0 1.0 1.0 (if pulling then 0.30 else 0.0)
            if spat > 0.0 then
                flash frame ShipBreakup.Cause.Spit tip rotation 1.1 spat bile
                Lights.addPoint frame.Lights tip.X tip.Y tip.Z 8.0 0.85 1.0 0.12 (0.9 * spat)
            if state.Stage = VrakSystems.Leaping then
                // Im Sprung brennen die Fangarme an den Klebtropfen, dahinter reißt die Spur auf.
                let k = ease (state.Clock / 0.15)
                for side in [ -1.0; 1.0 ] do
                    let paw = at (Vec3(side * 1.62, -0.05, -3.95))
                    glow frame paw 1.3 bile (0.9 * k)
                    line frame paw (paw - forward * (9.0 * k)) 0.18 bile (0.5 * k)
                glow frame tip 1.0 hotBile (0.8 * k)
                Lights.addPoint frame.Lights tip.X tip.Y tip.Z 14.0 0.85 1.0 0.12 (1.6 * k)
            if pulling then
                let k = min 1.0 (state.Clock / 0.25)
                // Zuerst bricht das Cockpit auf, dann hebt sich die Kapsel heraus.
                let up = Quat.up rotation
                let out = ease ((state.Clock / max 0.1 state.Span - 0.45) / 0.55)
                if out > 0.0 then
                    InstanceBatch.push hardware.Pods (tip + up * mixed -0.95 0.30 out) (rotation * Quat.fromAxisAngle Vec3.unitZ (0.10 * pump)) (Vec3.one * podSize) 1.0 1.0 1.0 0.0
                // Treibstoff und Kühlmittel laufen in Schüben den Rüssel hinauf.
                for i in 0 .. 4 do
                    let f = (frame.Now * 2.3 + float i / 5.0) % 1.0
                    let bead = tip + (jaw - tip) * f
                    glow frame bead (0.55 + 0.35 * sin (3.1415927 * f)) hotBile (0.75 * k * sin (3.1415927 * f))
                glow frame tip (1.6 + 0.3 * pump) bile (0.8 * k)
                Lights.addPoint frame.Lights tip.X tip.Y tip.Z 12.0 0.95 1.0 0.14 (1.8 * k * (0.8 + 0.2 * pump))
        | _ -> ()

    /// Speichel auf der Beute: Klumpen, die an der Hülle kleben und sie anfressen.
    let soaked frame hardware (ship: Ship) (position: Vec3) (rotation: Quat) =
        let juice = ship.Juice
        if ship.Alive && (juice.Soft > 0.0 || juice.Acid > 0.0) then
            let size = 0.26 + 0.035 * min 12.0 ship.Radius
            let bite = min 1.0 (juice.Acid / 40.0)
            for i in 0 .. VrakSystems.Blobs - 1 do
                let left = juice.Sizes.[i]
                if left > 0.02 then
                    let local = juice.Spots.[i]
                    let out = Vec3.normalize (local - ship.ObbCenter + Vec3(0.0, 0.001, 0.0))
                    let p = position + Quat.rotateVec3 rotation (local * 0.94)
                    let q = rotation * Quat.lookRotation out (if abs out.Y > 0.9 then Vec3.unitX else Vec3.unitY)
                    let beat = 1.0 + 0.10 * sin (frame.Now * 6.0 + float i * 1.9)
                    let s = size * left * beat
                    // Flach auf der Haut, vom Fahrtwind nach hinten gezogen.
                    InstanceBatch.push hardware.Gobs p q (Vec3(s * 1.25, s * 1.25, s * 0.45)) 1.0 1.0 1.0 (0.2 + 0.3 * bite)
                    if bite > 0.05 then glow frame p (1.2 + 0.6 * juice.Soft) bile (0.30 * bite * left * beat)
            if bite > 0.1 then
                let c = position + Quat.rotateVec3 rotation ship.ObbCenter
                Lights.addPoint frame.Lights c.X c.Y c.Z (ship.Radius * 2.5) 0.85 1.0 0.12 (0.8 * bite)

    /// Verzweigte Entladung oder ortsfeste, nach außen wachsende Eiskristalle.
    let private branches frame p right up radius seed frost power =
        let count = if frost then 6 else 4
        let c = if frost then ice else violet
        for j in 0 .. count-1 do
            let a = seed + float j * (6.2831853/float count)
            let dir = radial right up a
            let side = radial right up (a+1.5708)
            let bend = if frost then 0.0 else 0.26 * sin (a*12.7)
            let mid = p + (dir*0.48 + side*bend)*radius
            line frame p mid 0.16 c power
            line frame mid (p+dir*radius) 0.13 c power
            line frame mid (mid+(dir+side)*(radius*0.23)) 0.085 c (power*0.85)
            if frost then line frame mid (mid+(dir-side)*(radius*0.23)) 0.085 c (power*0.85)

    /// Die Trefferhilfe reicht über die sichtbare Hülle hinaus. Nur das
    /// Nachglühen einmal auf das nächstgelegene Dreieck setzen. Die Physik
    /// behält den Kontakt der Kollisionsbox und ihre bisherige Trefferzeit.
    let surface (mesh: MeshData) scale (point: Vec3) =
        let p = point * (1.0/scale)
        let v = mesh.Vertices
        let mutable nearest = p
        let mutable best = infinity
        let consider (x: Vec3) =
            let d = Vec3.lengthSq (x-p)
            if d < best then
                nearest <- x
                best <- d
        let edge (a: Vec3) (b: Vec3) =
            let d = b-a
            let t = Vec3.dot (p-a) d / max 1e-12 (Vec3.lengthSq d)
            consider (a + d * max 0.0 (min 1.0 t))
        let vertex i =
            let j = int mesh.Indices.[i] * Layout.VertexFloats
            Vec3(float v.[j],float v.[j+1],float v.[j+2])
        for i in 0 .. 3 .. mesh.Indices.length-3 do
            let a,b,c = vertex i, vertex (i+1), vertex (i+2)
            let ab, ac = b-a, c-a
            let n = Vec3.cross ab ac
            let area = Vec3.lengthSq n
            let side = Vec3.dot (p-a) n
            if area > 1e-12 && side*side < best*area then
                let foot = p - n*(side/area)
                let s = Vec3.dot (Vec3.cross (foot-a) ac) n
                let t = Vec3.dot (Vec3.cross ab (foot-a)) n
                if s >= 0.0 && t >= 0.0 && s+t <= area then consider foot
                else
                    if s < 0.0 then edge a c
                    if t < 0.0 then edge a b
                    if s+t > area then edge b c
        nearest * scale

    let contacts frame (ship: Ship) alpha mesh modelScale =
        let marks = ship.WeaponFx.Contacts
        if ship.Alive && marks.Count > 0 then
            let pos = Vec3.lerp ship.PrevPosition ship.Position alpha
            let rotation = Quat.slerp ship.PrevRotation ship.Rotation alpha
            let scale = CombatVfx.hitScale ship.Radius
            for i in 0 .. marks.Count-1 do
                let hit = marks.[i]
                let age = max 0.0 (frame.Now - hit.At)
                let duration =
                    match hit.Cause with
                    | ShipBreakup.Cause.Cryo -> 1.25
                    | ShipBreakup.Cause.Plasma -> 0.86
                    | ShipBreakup.Cause.Rail -> 0.67
                    | ShipBreakup.Cause.Lance -> 0.62
                    | ShipBreakup.Cause.Sickle -> 0.46
                    | ShipBreakup.Cause.Repeater -> 0.23
                    | _ -> 0.38
                if age < duration && (hit.Shield || hit.Hull) then
                    let t = age/duration
                    let k = (1.0-t)*(if frame.Detail then 1.0 else 0.52)
                    let reach = min 1.0 (t*4.0+0.12)
                    let local =
                        match hit.Surface with
                        | Some pt -> pt
                        | None when hit.Hull && frame.Detail ->
                            let pt = surface mesh modelScale hit.Local
                            hit.Surface <- Some pt
                            pt
                        | None -> hit.Local
                    let outward = Quat.rotateVec3 rotation (Vec3.normalize (local-ship.ObbCenter))
                    let p = pos + Quat.rotateVec3 rotation local + outward*0.045
                    let q = Quat.lookRotation outward (Quat.up rotation)
                    let right, up = Quat.right q, Quat.up q
                    let seed = hit.At*7.31 + hit.Local.X
                    let c = CombatVfx.styleOf CombatVfx.OwnerPlayer true false false 0 (int hit.Cause)
                    let color = Vec3(c.R,c.G,c.B)
                    let delta = hit.Local - ship.ObbCenter
                    let half = ship.ObbHalf
                    let ellipsoid = Vec3(delta.X/half.X,delta.Y/half.Y,delta.Z/half.Z)
                    let shell = ship.ObbCenter + delta * (1.2 / max 0.01 (Vec3.length ellipsoid))
                    let shield = pos + Quat.rotateVec3 rotation shell
                    if hit.Broken && age < 0.30 then
                        ring frame shield q (scale*(0.9 + age*13.0)) ice (1.0-age/0.30)
                    if hit.Shield then
                        let wave = if hit.Cause = ShipBreakup.Cause.Focus then 1.0-t else reach
                        let intensity = if hit.Cause = ShipBreakup.Cause.Scatter then 0.32 else 0.64
                        ring frame shield q (scale*(0.22+1.04*wave)) color (intensity*k*k)
                    if hit.Hull then
                        // Auch bei Durchschlag bleiben die helle Schildwelle und
                        // der heiße Einschlag auf der Hülle getrennt sichtbar.
                        let hot = if hit.Cause = ShipBreakup.Cause.Cryo then ice else gold
                        glow frame p (scale*(0.52+0.38*k)) hot (1.15*k)
                        if i >= marks.Count-2 then
                            let light = p+outward*(0.25*scale)
                            Lights.addPoint frame.Lights light.X light.Y light.Z (2.8*scale) hot.X hot.Y hot.Z (0.8*k*k)
                    if frame.Detail then
                        let at = if hit.Hull then p else shield
                        match hit.Cause with
                        | ShipBreakup.Cause.Focus ->
                            branches frame at right up (scale*(0.6+k)) (seed+floor(age*20.0)) false k
                        | ShipBreakup.Cause.Cryo ->
                            branches frame at right up (scale*1.85*reach) seed true k
                            glow frame at (scale*1.65*reach) ice (0.24*k)
                        | ShipBreakup.Cause.Plasma ->
                            if hit.Shield then
                                let tilt = Quat.lookRotation (outward + right*(0.48*sin(t*16.0))) up
                                ring frame shield tilt (scale*(1.3+0.42*sin(t*10.0))) ice (k*k)
                            if hit.Hull then
                                for j in 0 .. 4 do
                                    let d = radial right up (seed+float j*1.257)
                                    let endPt = p+d*(scale*(0.33+t*(0.4+0.12*float j)))
                                    line frame p endPt (0.24*scale*k) gold k
                                    glow frame endPt (0.28*scale) gold k
                        | ShipBreakup.Cause.Rail ->
                            if hit.Hull then ring frame p q (0.53*scale) gold (1.5*k)
                            if age < 0.16 then
                                line frame at (at+outward*(scale*3.6*k)) 0.21 arcWhite (1.0-age/0.16)
                        | ShipBreakup.Cause.Lance ->
                            // Die Ladung kriecht in Verästelungen über die Haut.
                            branches frame at right up (scale*(0.7+1.3*reach)) (seed+floor(age*22.0)) false k
                            ring frame at q (scale*(0.4+1.9*t)) color (k*k)
                            if age < 0.18 then
                                line frame at (at+outward*(scale*2.7*k)) 0.24 arcWhite (1.0-age/0.18)
                        | ShipBreakup.Cause.Particle ->
                            // Drei Sporen lösen sich drehend aus dem Einschlag.
                            for j in 0 .. 2 do
                                let d = radial right up (seed+float j*2.094+t*2.6)
                                glow frame (at+(d*(0.25+0.95*t)+outward*(0.5*t))*scale) (0.30*scale) color (0.8*k*k)
                        | ShipBreakup.Cause.Sickle ->
                            // Ein langer Schnitt reißt quer über die Haut auf, Splitter sprühen an seinem Ende.
                            let cut = radial right up seed
                            let half = cut*(scale*(0.6+1.5*reach))
                            line frame (at-half) (at+half) (0.30*scale*k) (if hit.Hull then gold else color) (1.3*k)
                            line frame (at-half*0.8) (at+half*0.8) (0.12*scale*k) arcWhite k
                            for j in 0 .. 2 do
                                let d = (cut*(1.2+0.5*float j) + outward*(0.5+0.4*float j))*scale
                                line frame (at+d*(0.4+2.2*t)) (at+d*(0.7+2.2*t)) 0.10 color (k*k)
                        | ShipBreakup.Cause.Scatter ->
                            for j in 0 .. 2 do
                                let d = radial right up (seed+float j*2.094)
                                let a = (d+outward*0.36)*scale
                                line frame (at+a*(t*3.1)) (at+a*(t*3.1+0.55)) 0.11 (if hit.Hull then gold else color) k
                        | ShipBreakup.Cause.Repeater ->
                            glow frame at (0.4*scale) arcWhite (k*k)
                        | ShipBreakup.Cause.Chen when hit.Hull ->
                            ring frame p q (scale*0.32*reach) gold (k*k)
                            for j in 0 .. 2 do
                                let d = radial right up (seed+float j*2.094)
                                let fragment = (outward*1.5 + d*0.8)*scale
                                line frame (at+fragment*t) (at+fragment*(t+0.23)) 0.105 arcWhite k
                        | _ ->
                            if hit.Shield then ring frame shield q (scale*(0.4+2.6*t)) ice (k*k)
