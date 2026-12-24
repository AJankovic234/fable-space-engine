module internal SpaceEngine.HangarLighting

open SpaceEngine
open SpaceEngine.SceneState

let private hangarPoint local = DuelArena.hangarPosition + Quat.rotateVec3 DuelArena.hangarRotation local
let private apronLights = Hangar04.approachLamps |> Array.map hangarPoint
let private mastLight = hangarPoint Hangar04.beacon
let private weldLight = hangarPoint Hangar04.weldPoint

let push (view: Scene) time =
    let workLight x y z radius r g blue power =
        let p = hangarPoint (Vec3(x,y,z))
        Lights.addPoint view.Renderer.Lights p.X p.Y p.Z radius r g blue power
    workLight 4. 4.6 -9. 21. 0.5 0.8 1.0 4.1
    workLight 4. 3. 1.8 15. 0.5 0.77 1.0 2.1
    workLight -16. 13. -2. 12. 1. 0.46 0.12 2.7
    workLight -2. 4.3 -28. 13. 0.58 0.86 1.0 3.2
    workLight -4. 1. -19. 10. 1. 0.39 0.12 3.6
    workLight -19. 7.7 2.3 11. 1. 0.73 0.4 1.5
    workLight -33. 10. 0. 18. 1. 0.49 0.18 3.6
    workLight 24. -6. 2. 17. 0.42 0.71 1. 2.4
    workLight -2. 3. -77. 21. 0.62 0.76 1. 2.8
    // Ein kurzer Schweißvorgang in der Werkstatt, ohne Ereignisse im Kampfsystem.
    // Funken fliegen in der Schwerelosigkeit geradlinig und glühen dabei aus.
    let cycle = time % 5.4
    if cycle < 2.35 && Vec3.lengthSq (view.Camera.Position-weldLight) < 280.*280. then
        let arc = min 1. (cycle*5.) * min 1. (max 0. ((1.85-cycle)*6.)) * (0.87+0.13*sin (time*19.))
        workLight 10.3 -1.42 -10.9 9.5 0.32 0.65 1. (arc*9.)
        InstanceBatch.push view.GlowBatch weldLight view.Camera.Rotation (Vec3.one*(1.6*arc+0.05)) (arc*1.6) (arc*4.) (arc*7.) 1.
        for i in 0..15 do
            let t = cycle - float i*0.115
            if t > 0. && t < 0.6 then
                let angle = float i*2.4
                let velocity = Vec3(-2.8+1.9*sin angle, 1.2+2.6*cos angle, 3.1+1.8*sin (angle*2.))
                let heat = 1.-t/0.6
                let p = hangarPoint (Hangar04.weldPoint + velocity*t)
                InstanceBatch.push view.GlowBatch p view.Camera.Rotation (Vec3.one*0.16) (heat*6.) (heat*2.4) (heat*0.5) 1.
    // Einlauflicht von außen nach innen. Auch im Countdown sichtbar.
    for i in 0..apronLights.Length-1 do
        let t = (time*3. + float (i%4))%4.
        let pulse = 0.37 + exp (-t*2.7)
        InstanceBatch.push view.GlowBatch apronLights.[i] view.Camera.Rotation (Vec3.one*1.35)
            (0.08*pulse) (1.7*pulse) (2.5*pulse) 1.
    let red = 0.4 + 3.2*exp (-9.*(time%1.6))
    InstanceBatch.push view.GlowBatch mastLight view.Camera.Rotation (Vec3.one*2.1) red 0.05 0.01 1.
