namespace SpaceEngine

/// Nahaufnahme in der Kanzel. Die Sensorfläche liegt auf Y = 0, die Finger zeigen nach -Z.
[<RequireQualifiedAccess>]
module RescueConsole =
    type Batches =
        { Console: InstanceBatch
          Glove: InstanceBatch
          Finger: InstanceBatch
          Signal: InstanceBatch }

    // Schnittmaße der Bauteile in Millimetern, Szene und Kamera in Metern.
    let private mm x y z = Vec3(x*0.001,y*0.001,z*0.001)
    let private ivory = MeshColor.rgb 0.83 0.79 0.68
    let private orange = MeshColor.rgb 0.97 0.22 0.022
    let private cloth = MeshColor.rgb 0.31 0.34 0.35
    let private rubber = MeshColor.rubber 0.025 0.032 0.044
    let private carbon = MeshColor.rgb 0.046 0.062 0.085
    let private alloy = MeshColor.metal 0.28 0.32 0.36
    let private brass = MeshColor.metal 0.54 0.32 0.11
    let private ring z x y w h =
        ProceduralMeshes.ring (16,x*0.001,y*0.001,z*0.001,w*0.001,h*0.001)

    let private consoleMesh () =
        let b = MeshBuilder()
        let box x y z w h d color = b.Box(mm x y z,mm w h d,color)
        let plate x y z w d bevel thick color edge =
            let outline =
                [| -w+bevel,-d; w-bevel,-d; w,-d+bevel; w,d-bevel
                   w-bevel,d; -w+bevel,d; -w,d-bevel; -w,-d+bevel |]
                |> Array.map (fun (u,v) -> mm (x+u) y (z+v))
            ProceduralMeshes.armorPanel b outline Vec3.unitY (0.001*thick) color edge
        let cold = MeshColor.glow 0.28 0.65 0.96 0.68
        box 0. -80. 0. 900. 46. 800. rubber
        plate 0. -36. 0. 151. 202. 34. 23. carbon alloy
        plate 0. -14. 0. 128. 173. 29. 10. alloy rubber
        plate 0. -5. 0. 117. 159. 26. 4. rubber brass
        plate 0. -2. 0. 102. 142. 18. 2. (MeshColor.glass 0.021 0.071 0.084 0.07) carbon
        for side in [| -1.; 1. |] do
            // Eichstriche, versenkte Verschlüsse und die beiden Bedienfelder im Anschnitt.
            for i = -10 to 10 do
                let width = if i % 5 = 0 then 4. else 1.6
                box (side*(93.-width)) 0.26 (float i*11.) width 0.16 0.52 alloy
            for z in [| -160.; 160. |] do
                plate (side*121.) -14. z 8. 8. 4. 3. rubber carbon
                plate (side*121.) -11. z 5. 5. 2. 1.8 alloy carbon
                box (side*121.) -9.1 z 3. 0.3 0.75 rubber
            let x = side*209.
            plate x -35. 0. 56. 221. 18. 28. carbon alloy
            for i = 0 to 8 do
                let z = -147.+float i*14.
                box x -5. z 39. 2. 5. rubber
                box x -2. z 37. 2. 1.7 alloy
            for i = 0 to 3 do
                let z = 9.+float i*43.
                plate x -8. z 41. 20. 6. 6. rubber alloy
                plate x -3. z 33. 16. 5. 10. (if i=2 then brass else carbon) alloy
                box (x-side*20.) 7.3 z 3. 0.65 8. (if i=2 then orange else cold)
            for i = 0 to 4 do
                box (side*(288.+float i*14.)) -27. 0. 4. 10. 260. alloy
        // Kontakte für Handballen und Fingerkuppen bleiben nach dem Abheben sichtbar.
        for x,z,w in [| -81.,-21.,11.; -49.,-104.,11.; -15.,-114.,11.
                        20.,-105.,11.; 51.,-84.,10.; 0.,22.,32. |] do
            plate x 0.05 z w (w*1.14) (w*0.52) 0.4 alloy carbon
            plate x 0.5 z (w-1.6) (w*1.14-1.6) (w*0.48) 0.4 carbon alloy
            for j = -2 to 2 do
                box x 1. (z+float j*w*0.23) (w*0.54) 0.12 0.38 brass
        b.Build()

    let private gloveMesh () =
        let b = MeshBuilder()
        let tube rows color = b.Loft(rows,true,true,color)
        let cuff z y w h = ring z 0. y w h
        tube [| cuff 73. 2. 38. 22.; cuff 141. 26. 52. 39.; cuff 408. 144. 77. 64. |] cloth
        tube [| cuff 77. 4. 44. 26.; cuff 118. 17. 53. 34. |] rubber
        tube [| cuff 83. 6. 47. 28.; cuff 93. 10. 50. 31. |] alloy
        tube [| cuff 98. 12. 52. 32.; cuff 110. 15. 54. 34. |] orange
        tube [| cuff 117. 18. 53. 34.; cuff 154. 33. 59. 42.; cuff 385. 134. 76. 63. |] ivory
        // Das Daumengelenk liegt tiefer als der Knöchelschutz auf dem Handrücken.
        tube [| cuff -32. -3. 37. 12.; cuff -17. -2. 49. 19.
                cuff 21. 0. 48. 22.; cuff 63. 0. 39. 21.; cuff 85. 2. 37. 20. |] cloth
        tube [| ring -21. 0. 6. 44. 10.; ring 1. 0. 9. 47. 15.
                ring 45. 0. 10. 40. 14.; ring 66. 0. 9. 35. 11. |] ivory
        tube [| ring -2. -40. -5. 12. 10.; ring 21. -38. -3. 22. 16.
                ring 56. -27. -3. 14. 12. |] ivory
        for z in [| 62.; 68.; 74. |] do
            tube [| cuff z 1. 40. 23.; cuff (z+3.4) 1. 41. 23. |] rubber
        for i = 0 to 3 do
            let x = -34.5 + float i*23.
            tube [| ring -29. x 7. 8. 6.; ring -17. x 10. 11. 10.; ring 3. x 12. 9. 9. |] ivory
            b.Box(mm x 19. -14.,mm 6. 1.1 2.4,orange)
        let guard =
            [| -31.,5.; 31.,5.; 27.,39.; 18.,52.; -18.,52.; -27.,39. |]
            |> Array.map (fun (x,z) -> mm x 19. z)
        ProceduralMeshes.armorPanel b guard Vec3.unitY 0.007 cloth rubber
        b.Box(mm 0. 26.5 15.,mm 26. 1. 3.3,orange)
        for i = -1 to 1 do
            b.Box(mm (float i*10.) 26.3 34.,mm 2. 0.8 7.,rubber)
        b.Build()

    /// Ein Glied mit überlappender Dichtmanschette, heller Schale und dunkler Greiffläche.
    let private fingerMesh () =
        let b = MeshBuilder()
        let cross z y w h = ProceduralMeshes.ring (12,0.,y,-z,w,h)
        b.Loft([| cross -0.23 0. 0.68 0.68; cross 0.04 0. 0.96 0.96
                  cross 0.86 0. 0.91 0.95; cross 1.11 0. 0.62 0.66 |],true,true,rubber)
        b.Loft([| cross 0.08 0.11 0.96 0.87; cross 0.26 0.12 1.03 0.93
                  cross 0.82 0.12 0.98 0.92; cross 1.04 0.12 0.82 0.77
                  cross 1.17 0.12 0.48 0.46 |],true,true,ivory)
        for z in [| 0.29; 0.49; 0.69 |] do
            b.Box(Vec3(0.,-0.88,-z),Vec3(0.54,0.12,0.041),carbon)
        b.Build()

    let create (renderer: Renderer) : Batches =
        let batch mesh capacity =
            Renderer.createBatch renderer (Renderer.createMesh renderer mesh) capacity Opaque
        let signal = MeshBuilder()
        signal.Box(Vec3.zero,Vec3.one,MeshColor.glow 1. 1. 1. 1.)
        { Console = batch (consoleMesh ()) 1
          Glove = batch (gloveMesh ()) 1
          Finger = batch (fingerMesh ()) 14
          Signal = batch (signal.Build()) 32 }

    let private ramp a b time =
        let t = max 0. (min 1. ((time-a)/(b-a)))
        t*t*(3.-2.*t)

    let private pose (view: Batches) (origin: Vec3) time =
        let approach = 1.-ramp 0.05 2.12 time
        let correct = ramp 0.45 1.18 time - ramp 1.18 1.94 time
        let lift = ramp 6.24 7.02 time
        let pull = ramp 7.75 9.94 time
        let height = 88.*approach + 23.*lift + 66.*pull
        let pos = origin + mm (65.*approach-15.*correct+70.*pull) (22.5+height) (108.*approach+9.*lift+115.*pull)
        let yaw = Quat.fromAxisAngle Vec3.unitY (0.32*approach-0.15*correct+0.21*pull)
        let turn = yaw * Quat.fromAxisAngle Vec3.unitZ (0.27*approach-0.36*pull)
        InstanceBatch.push view.Glove pos turn Vec3.one 1. 1. 1. 0.
        let digit root yaw radius lengths delay =
            let curl = 0.56*(1.-ramp (0.55+delay) (1.72+delay) time) + 0.13*lift + 0.46*pull
            let mutable joint = pos + Quat.rotateVec3 turn root
            let mutable rot = turn * Quat.fromAxisAngle Vec3.unitY yaw
            for i,length in Array.indexed lengths do
                let bend = if i=0 then -0.062-0.22*curl elif i=1 then -0.70*curl else -0.36*curl
                rot <- rot * Quat.fromAxisAngle Vec3.unitX bend
                let r = radius-float i*0.68
                InstanceBatch.push view.Finger joint rot (mm r r length) 1. 1. 1. 0.
                joint <- joint + Quat.rotateVec3 rot (mm 0. 0. -length)
        digit (mm -47. -5. 21.) 0.72 14. [| 31.; 24. |] 0.
        digit (mm -34.5 -5. -22.) 0.17 12.2 [| 39.; 25.; 19. |] 0.03
        digit (mm -11.5 -5. -23.) 0.04 12.4 [| 43.; 28.; 20. |] 0.10
        digit (mm 11.5 -5. -22.) -0.10 11.9 [| 39.; 26.; 19. |] 0.17
        digit (mm 34.5 -6. -18.) -0.24 10.7 [| 31.; 20.; 16. |] 0.22

    let prepare (view: Batches) (lights: Lights) (origin: Vec3) (time: float) =
        InstanceBatch.clear view.Console
        InstanceBatch.clear view.Glove
        InstanceBatch.clear view.Finger
        InstanceBatch.clear view.Signal
        InstanceBatch.push view.Console origin Quat.identity Vec3.one 1. 1. 1. 0.
        pose view origin time
        Lights.clearPoints lights
        Lights.setSun lights -0.5 0.77 -0.41 1.14 1.03 0.9
        Lights.setAmbient lights 0.12 0.15 0.21
        let lamp x y z range (color: Vec3) power =
            let p = origin + mm x y z
            Lights.addPoint lights p.X p.Y p.Z range color.X color.Y color.Z power
        let bar x y z w d (color: Vec3) =
            InstanceBatch.push view.Signal (origin + mm x y z) Quat.identity (mm w 0.42 d) color.X color.Y color.Z 0.
        let scan = ramp 2.26 5.12 time
        let cyan = Vec3(0.09,0.74,1.)
        let status =
            if time >= SilexRescue.scanDuration then Vec3(0.12,1.,0.46)
            elif time >= 2.12 then cyan
            else Vec3(1.,0.36,0.055)*(0.72+0.22*sin (time*5.))
        lamp 183. 151. -119. 0.49 (Vec3(0.41,0.68,1.)) 2.6
        for s in [| -1.; 1. |] do
            bar 0. -0.25 (s*147.) 67. 1.8 status
            lamp (s*113.) 40. 0. 0.17 status 0.98
            for i = 0 to 11 do
                let active = time >= SilexRescue.scanDuration || float i < scan*12.
                bar (s*108.) -0.35 (110.-float i*20.) 3.2 7.8 (status*(if active then 1. else 0.19))
        if time >= 2.26 && time < 5.12 then
            let z = 122.-scan*250.
            bar 0. 1.75 z 99. 1.25 (cyan*2.)
            for i = -2 to 2 do
                lamp (float i*34.) 62. z 0.075 cyan 2.1

    let draw (view: Batches) (render: InstanceBatch -> unit) =
        render view.Console
        render view.Signal
        render view.Glove
        render view.Finger

    let camera (origin: Vec3) (time: float) (aspect: float) =
        let move = ramp 0. 9.9 time
        let arrive = ramp 0. 3.5 time
        let eye = origin + mm (-181.+94.*move) (432.-49.*arrive) (245.-25.*move)
        let target = origin + mm (20.-17.*arrive) 21. (26.-22.*arrive)
        let fov = 2.*atan ((0.38-0.025*arrive)*max 1. (0.98/max 0.3 aspect))
        eye,Quat.lookRotation (target-eye) Vec3.unitY,fov
