module SpaceEngine.FlightControls

open Fable.Core
open Fable.Core.JsInterop
open Browser.Types
open Browser.Dom
open SpaceEngine.SceneState
open SpaceEngine.MissionFlow

// Diese Einstellungen gehoeren zum Geraet, nicht zum Spielstand.
[<Literal>]
let internal ZoomKey = "space2601.camera-zoom"

[<Emit("(() => { try { const v = parseFloat(localStorage.getItem($0)); return Number.isFinite(v) ? v : $1; } catch { return $1; } })()")>]
let internal loadSetting (key: string) (fallback: float) : float = jsNative

[<Emit("(() => { try { localStorage.setItem($0, String($1)); } catch { } })()")>]
let internal saveSetting (key: string) (value: float) : unit = jsNative

// Nur die Zeit vor dem Physikschritt skalieren. So behalten Flugmodell, KI,
// Geschosse und Nachladezeiten denselben Takt von 120 Schritten je Spielsekunde.
let mutable private gameSpeed = 0.8

let internal simulationDelta inFlight dt =
    if inFlight then dt * gameSpeed else dt

let internal bindGameSpeed () =
    let key = "space2601.game-speed"
    let controls =
        [| for id in [| "menu-speed"; "duel-speed" |] do
               yield document.getElementById id :?> HTMLInputElement, document.getElementById (id + "-value") |]
    let setSpeed percent =
        let percent = round (max 60.0 (min 100.0 percent) / 5.0) * 5.0
        gameSpeed <- percent / 100.0
        for slider, output in controls do
            slider.value <- string percent
            output.textContent <- string percent + " %"
    setSpeed (loadSetting key (gameSpeed * 100.0))
    for slider, _ in controls do
        slider.addEventListener ("input", fun _ ->
            setSpeed (float slider.value)
            saveSetting key (gameSpeed * 100.0))

/// Ein voller Boost-Vorrat reicht fuer so viele Sekunden Dauerboost.
[<Literal>]
let private BoostDuration = 8.0

/// Sekunden, bis sich ein leerer Vorrat vollstaendig erholt hat.
[<Literal>]
let private BoostRecovery = 6.0

/// Uebertraegt die Eingabe in die Steuerbefehle des Spielerschiffs.
let internal applyPlayerInput (scene: Scene) (input: InputState) (ship: Ship) (dt: float) =
    let c = ship.Controls
    let struct (pitch, yaw, roll) = Input.flightAxes input (Camera.steeringGain scene.Camera) dt
    c.Pitch <- pitch
    c.Yaw <- yaw
    c.Roll <- roll
    let change = if tacticalFlight scene then Squadron.throttle input else Input.throttleChange input
    c.Throttle <- Flight.adjustThrottle c.Throttle change dt
    c.Brake <- Input.isDown input GameAction.Brake

    // Boost zehrt vom Vorrat. Ein leergeflogener Vorrat sperrt, bis 30 % zurueck sind,
    // damit der Antrieb an der Grenze nicht im Takt der Erholung stottert.
    if scene.BoostLocked && scene.BoostReserve >= 0.3 then
        scene.BoostLocked <- false

    let boosting = Input.isDown input GameAction.Boost && not c.Brake && not scene.BoostLocked

    if boosting then
        scene.BoostRest <- 0.0
        scene.BoostReserve <- scene.BoostReserve - dt / BoostDuration

        if scene.BoostReserve <= 0.0 then
            scene.BoostReserve <- 0.0
            scene.BoostLocked <- true
    else
        scene.BoostRest <- scene.BoostRest + dt

        if scene.BoostRest > 0.8 then
            scene.BoostReserve <- System.Math.Min(1.0, scene.BoostReserve + dt / BoostRecovery)

    c.Boost <- boosting
    c.Fire <- Input.fire input
