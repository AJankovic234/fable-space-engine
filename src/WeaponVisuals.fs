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
          Barrels: InstanceBatch }

    let hardware renderer =
        let batch mesh count =
            Renderer.createBatch renderer (Renderer.createMesh renderer mesh) count Opaque
        { Rounds = batch (WeaponMeshes.diamond ()) 560
          Sockets = batch (ProceduralMeshes.autoTurretBase ()) 8
          Heads = batch (WeaponMeshes.defenseHead ()) 8
          Barrels = batch (WeaponMeshes.create CombatVfx.ChenEffect) 8 }

    let each action hardware =
        action hardware.Sockets
        action hardware.Heads
        action hardware.Barrels
        action hardware.Rounds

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
            data.[11] <- float32 ((ship.LastLaserGuns ||| (ship.LastLaserGuns >>> 2)) &&& 3)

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
                if visible then
                    InstanceBatch.push hardware.Sockets pivot rotation (Vec3(0.52,0.72,0.52)) 0.87 0.87 0.87 0.0
                    InstanceBatch.push hardware.Heads pivot q Vec3.one 1.0 1.0 1.0 0.0
                    InstanceBatch.push hardware.Barrels (muzzle-axis*0.045) q (Vec3.one*0.63) 1.0 1.0 1.0 0.0
                let k = CombatVfx.muzzleLight CombatVfx.chenStyle age
                if k > 0.0 then flash frame ShipBreakup.Cause.Chen muzzle q 0.93 k gold
                for r in g.Rounds do
                    diamond frame hardware r.Position r.Velocity (r.Age*Vec3.length r.Velocity) 0.63 true

    let mounts frame (ship: Ship) position rotation (outfit: OutfitVisuals) visible large upgraded =
        let fx = ship.WeaponFx
        for wake in fx.Wakes do
            ionWake frame wake.Tip wake.Velocity wake.Flight (max 0.0 (frame.Now - wake.At))
        if ship.Alive then
            let effect = int ship.ShotEffect
            let style = CombatVfx.styleOf CombatVfx.OwnerPlayer true (ship.Overdrive > 0.0) false 0 effect
            let c = Vec3(style.R,style.G,style.B)
            let barrels = if visible then Some (OutfitVisuals.barrels outfit effect) else None
            let forward = Quat.forward rotation
            let gun i (socket: Vec3) =
                // Die schmalen Außenlafetten der DAA tragen kleinere Mäntel.
                let scale =
                    if large then (if i < 2 then 0.69 else 0.58) * PlayerKit.classIIScale
                    elif ship.GunLeft.X = ShipHardpoints.wraithGunLeft.X then 1.08
                    else ShipHardpoints.lightGunScale * PlayerKit.classIScale
                let age = frame.Now - fx.Last.[i]
                let heat = WeaponFx.heat fx frame.Now i
                let recoil = WeaponFx.travel ship.ShotEffect age
                // Die optionale Verstärkerfassung ragt vor den Serienlauf.
                let offset = (if upgraded then (if large then 0.27 else 0.205) else 0.0) - scale * recoil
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
