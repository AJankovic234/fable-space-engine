module internal SpaceEngine.CrewFlight

open SpaceEngine
open SpaceEngine.SceneState

let standDown (scene: Scene) =
    scene.Squadron.Wing <- None
    scene.World.Wingman <- None

let private attach (scene: Scene) ship =
    let wing = Wingman.create ship Crew.pilots.[scene.Crew.Wing].Call
    wing.Order <- Wingman.Order.Cover
    wing.Reply <- Crew.departure scene.Crew
    scene.World.Wingman <- Some ship
    scene.Squadron.Wing <- Some wing

let restore (scene: Scene) =
    match scene.World.Wingman with
    | Some ship when scene.Trading && scene.Crew.Wing >= 0 -> attach scene ship
    | _ -> Squadron.attach scene.Squadron scene.World

/// Ein Tor versetzt den Wingman neben den Piloten. Treffer bleiben erhalten.
let launch (scene: Scene) =
    if scene.Trading && (Crew.active scene.Crew).IsSome && scene.Sortie.Role = 0 && scene.School.Step = FlightSchool.Off then
        let leader = scene.World.Player
        let mate =
            match scene.World.Wingman with
            | Some ship ->
                Crew.equip scene.Crew.Wing scene.Crew.Members.[scene.Crew.Wing] ship
                let point = leader.Position + Quat.rotateVec3 leader.Rotation (Vec3(-38.,7.,32.))
                ship.Position <- point
                ship.PrevPosition <- point
                ship.Rotation <- leader.Rotation
                ship.PrevRotation <- leader.Rotation
                ship.Velocity <- leader.Velocity
                ship
            | None -> Crew.escort scene.Crew leader
        attach scene mate

/// Das Ende eines Überfalls löscht die Gegner und Geschosse. Der eigene
/// Pilot bleibt im Handelsflug mit seiner aktuellen Maschine draußen.
let clearEncounter (scene: Scene) =
    let wing = scene.Squadron.Wing
    Squadron.reset scene.Squadron scene.World
    match wing with
    | Some w when scene.Trading && scene.Crew.Wing >= 0 && w.Ship.Alive ->
        w.Target <- -1
        if w.Order = Wingman.Order.Attack then w.Order <- Wingman.Order.Cover
        scene.World.Wingman <- Some w.Ship
        scene.Squadron.Wing <- Some w
    | _ -> ()
