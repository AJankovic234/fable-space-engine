module internal SpaceEngine.CrewHangar

open SpaceEngine
open SpaceEngine.SceneState

// Vor dem normalen Dockbild einmal in den bestehenden WebGL-Puffer
// zeichnen. Die Kamera im Flug und die Position der Schiffe bleiben erhalten.
let capture (scene: Scene) angle =
    let r = scene.Renderer
    let cam = Camera.create ()
    let point local = DuelArena.hangarPosition + Quat.rotateVec3 DuelArena.hangarRotation local
    let center = point Hangar04.berth02
    let rotation = DuelArena.hangarRotation * Hangar04.facing02
    // Die zweite Kamera sitzt über dem Schweißarm an der Werkbank.
    let eye = point (if angle = 0 then Vec3(-4.9,2.25,-1.7) else Vec3(15.3,4.35,-10.4))
    cam.Position <- eye
    cam.Rotation <- Quat.lookRotation (point (Vec3(4.,-2.08,-11.35))-eye) Vec3.unitY
    cam.Near <- 0.1
    cam.Far <- 90.
    cam.Fov <- if angle = 0 then 0.48 else 0.51
    Camera.updateMatrices cam (960./420.)

    let fighter,stand = scene.Ocelot.Value,scene.OcelotStand.Value
    InstanceBatch.clear fighter
    InstanceBatch.push fighter center rotation Vec3.one 1. 1. 1. 0.
    let draw render =
        render scene.TrainingHangar.Value.[0]
        render stand
        render fighter
    let sun = Quat.rotateVec3 DuelArena.hangarRotation (Vec3(-0.2,0.52,1.))
    Lights.clearPoints r.Lights
    Lights.setSun r.Lights sun.X sun.Y sun.Z 1.15 1.04 0.92
    Lights.setAmbient r.Lights 0.17 0.2 0.26
    let lamp x y z red green blue power =
        let p = point (Vec3(x,y,z))
        Lights.addPoint r.Lights p.X p.Y p.Z 13. red green blue power
    lamp 2. 4.7 -8. 0.7 0.88 1. 3.4
    lamp 8. 2. -16. 1. 0.45 0.13 4.1
    lamp -2. 1.8 -15. 0.42 0.73 1. 3.4
    lamp 4. -1.2 -20. 0.51 0.76 1. 1.7
    Renderer.beginFrame r cam.View cam.Projection eye
    Renderer.beginShadows r center 14.
    draw (Renderer.drawShadow r)
    Renderer.endShadows r
    draw (Renderer.draw r)
    Renderer.setEffects r 0. 0.
    Renderer.endFrame r
    InstanceBatch.clear fighter
    let env = (FlightState.currentSector scene).Atmosphere
    Lights.setSun r.Lights env.SunDir.X env.SunDir.Y env.SunDir.Z env.SunColor.X env.SunColor.Y env.SunColor.Z
    Lights.setAmbient r.Lights env.Ambient.X env.Ambient.Y env.Ambient.Z
    SkyLight.apply r.Lights scene.Sector
    r.Canvas
