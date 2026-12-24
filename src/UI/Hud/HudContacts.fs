[<RequireQualifiedAccess>]
module SpaceEngine.HudContacts

open System
open Browser.Types
open Fable.Core
open SpaceEngine

/// Delta ist die Form der Verbündeten: auch ohne Farbe von Eckwinkeln (Gegner),
/// Quadrat, Raute und Kreis (Navigation, Zivil) zu unterscheiden.
type Glyph = Square | Diamond | Circle | Bearing of dx: float * dy: float | CargoCrate | Delta
type Marker =
    { X: float; Y: float; Radius: float; Glyph: Glyph; Tint: string
      Title: string; Detail: string; Priority: int; Quiet: bool }

/// Eine Farbsprache für alle Gefechte: Gegner rot, Verbündete grün, gewähltes Ziel gold.
[<Literal>]
let HostileTint = "rgba(255, 90, 70, 0.95)"
[<Literal>]
let FriendTint = "rgba(130, 240, 150, 0.95)"
[<Literal>]
let TargetTint = "#ffce79"
/// Unbewaffnete Übungsziele tragen den Zielrahmen ohne Freund- oder Feindfarbe.
[<Literal>]
let PracticeTint = "rgba(205, 220, 240, 0.85)"

// Fertige Texte, damit Marker je Frame keine Entfernungsangabe zusammensetzen.
let private metres = Array.init 1000 (fun i -> string i + " m")
let private kilometres = Array.init 990 (fun i -> string (i / 10 + 1) + "," + string (i % 10) + " km")

/// "420 m", ab einem Kilometer "1,2 km".
let distanceText (distance: float) =
    let m = if distance > 0.0 then int (distance + 0.5) else 0
    if m < 1000 then metres.[m]
    else
        let tenths = int (distance / 100.0 + 0.5)
        if tenths < 1000 then kilometres.[tenths - 10] else string (tenths / 10) + " km"

let friendTitle (name: string) distance = name + " · " + distanceText distance

/// So viele der nächsten Gegner tragen immer eine Entfernung, Angreifer bis zum zweiten Rang.
[<Literal>]
let NearestShown = 3
[<Literal>]
let AttackersShown = 6

let resetNearest (slots: float[]) =
    for i in 0 .. slots.Length - 1 do slots.[i] <- infinity

/// Hält die kleinsten Entfernungen aufsteigend. Freie Plätze bleiben unendlich.
let offerNearest (slots: float[]) (distance: float) =
    let mutable i = slots.Length - 1
    if distance < slots.[i] then
        while i > 0 && slots.[i - 1] > distance do
            slots.[i] <- slots.[i - 1]
            i <- i - 1
        slots.[i] <- distance

/// Entfernung am Marker: Ziel, die nächsten Kontakte und nahe Angreifer immer,
/// alle anderen nur neben dem Visier. So bleibt ein volles Gefecht lesbar.
let showsRange (nearest: float[]) isTarget attacking nearAim (distance: float) =
    isTarget || nearAim || distance <= nearest.[NearestShown - 1]
    || (attacking && distance <= nearest.[AttackersShown - 1])

let private fill (ctx: CanvasRenderingContext2D) color = ctx.fillStyle <- U3.Case1 color
let private stroke (ctx: CanvasRenderingContext2D) color = ctx.strokeStyle <- U3.Case1 color
let private labelFont = "600 12px ui-monospace, Consolas, monospace"
let private smallFont = "12px ui-monospace, Consolas, monospace"

let symbol (ctx: CanvasRenderingContext2D) glyph x y r =
    ctx.beginPath ()
    match glyph with
    | Square -> ctx.rect (x-r,y-r,r*2.0,r*2.0)
    | Circle -> ctx.arc (x,y,r,0.0,2.0*Math.PI)
    | Diamond ->
        ctx.moveTo (x,y-r)
        ctx.lineTo (x+r,y)
        ctx.lineTo (x,y+r)
        ctx.lineTo (x-r,y)
        ctx.closePath ()
    | CargoCrate ->
        ctx.rect (x-r,y-r*0.8,r*2.0,r*1.6)
        ctx.moveTo (x-r*0.35,y-r*0.8)
        ctx.lineTo (x-r*0.35,y-r*0.1)
        ctx.lineTo (x+r*0.35,y-r*0.1)
        ctx.lineTo (x+r*0.35,y-r*0.8)
    | Bearing (dx,dy) ->
        ctx.moveTo (x-dx*r-dy*r*0.7,y-dy*r+dx*r*0.7)
        ctx.lineTo (x+dx*r,y+dy*r)
        ctx.lineTo (x-dx*r+dy*r*0.7,y-dy*r-dx*r*0.7)
    | Delta ->
        ctx.moveTo (x,y-r)
        ctx.lineTo (x+r*0.92,y+r*0.78)
        ctx.lineTo (x-r*0.92,y+r*0.78)
        ctx.closePath ()
    ctx.stroke ()

let draw (ctx: CanvasRenderingContext2D) width height (reserved: ResizeArray<HudLayout.Rect>) (markers: ResizeArray<Marker>) =
    if markers.Count > 0 then
        ctx.save ()
        ctx.font <- labelFont
        ctx.textAlign <- "left"
        ctx.textBaseline <- "middle"
        let anchors: HudLayout.Anchor[] = Array.init markers.Count (fun i ->
            let m = markers.[i]
            let w =
                if m.Quiet || m.Title = "" then 0.0
                else ceil (max (ctx.measureText(m.Title).width) (ctx.measureText(m.Detail).width)) + 16.0
            { X = m.X; Y = m.Y; Radius = m.Radius; Width = w
              Height = if m.Detail = "" then 24.0 else 42.0
              Priority = m.Priority })
        for p in HudLayout.arrange width height (reserved.ToArray()) anchors do
            let m = markers.[p.Index]
            stroke ctx m.Tint
            if p.Symbol then
                ctx.globalAlpha <- if m.Quiet then 0.46 else 0.86
                ctx.lineWidth <- if m.Quiet then 1.25 else 1.7
                symbol ctx m.Glyph m.X m.Y m.Radius
            match p.Line with
            | Some l ->
                ctx.lineWidth <- 1.0
                ctx.globalAlpha <- 0.66
                ctx.beginPath ()
                ctx.moveTo (l.X1,l.Y1)
                ctx.lineTo (l.X2,l.Y2)
                ctx.stroke ()
            | None -> ()
            match p.Label with
            | Some r ->
                ctx.globalAlpha <- 1.0
                fill ctx "rgba(4,15,25,0.9)"
                ctx.fillRect (r.X,r.Y,r.W,r.H)
                fill ctx m.Tint
                ctx.fillRect (r.X,r.Y+3.0,2.0,r.H-6.0)
                ctx.font <- labelFont
                ctx.fillText (m.Title,r.X+8.0,r.Y+12.0)
                if m.Detail <> "" then
                    fill ctx "#c5d6dd"
                    ctx.font <- smallFont
                    ctx.fillText (m.Detail,r.X+8.0,r.Y+30.0)
            | None -> ()
        ctx.restore ()

let drawTargetHeader (ctx: CanvasRenderingContext2D) (box: HudLayout.Rect) (name: string) distance closing =
    let x,y,w = box.X,box.Y,box.W
    ctx.save ()
    ctx.textAlign <- "left"
    ctx.textBaseline <- "middle"
    fill ctx "rgba(5,16,26,0.95)"
    ctx.fillRect (x,y,w,box.H)
    fill ctx TargetTint
    ctx.fillRect (x,y,3.0,box.H)
    ctx.font <- labelFont
    ctx.fillText ("ZIEL",x+12.0,y+16.0)
    fill ctx "#f4f4e9"
    ctx.font <- "600 16px ui-monospace, Consolas, monospace"
    ctx.fillText (name,x+54.0,y+16.0,w-65.0)
    ctx.font <- smallFont
    ctx.fillText (distanceText distance,x+12.0,y+36.0)
    ctx.textAlign <- "right"
    let speed = int (round closing)
    ctx.fillText ("Ann. " + (if speed > 0 then "+" else "") + string speed + " m/s",x+w-10.0,y+36.0)
    ctx.restore ()

let drawTargetState (ctx: CanvasRenderingContext2D) (box: HudLayout.Rect) state urgent charge =
    let x,y,w = box.X,box.Y+box.H-24.0,box.W
    ctx.save ()
    fill ctx (if urgent then "#663620" else "#172934")
    ctx.fillRect (x+3.0,y,w-3.0,24.0)
    fill ctx (if urgent then "#ffdc96" else "#cbdae0")
    ctx.font <- labelFont
    ctx.textAlign <- "left"
    ctx.textBaseline <- "middle"
    ctx.fillText ((if urgent then "!  " else "") + state,x+12.0,y+12.0,w-20.0)
    if charge > 0.0 then
        fill ctx "#ffbc62"
        ctx.fillRect (x+4.0,y+21.0,(w-4.0)*min 1.0 charge,3.0)
    ctx.restore ()

let drawTargetPanel (ctx: CanvasRenderingContext2D) (box: HudLayout.Rect) (name: string) distance closing
                    shield maxShield hull maxHull state urgent charge =
    drawTargetHeader ctx box name distance closing
    let x,y,w = box.X,box.Y,box.W
    ctx.save ()
    ctx.font <- smallFont
    ctx.textBaseline <- "middle"
    let meter left title value maximum tint =
        let fraction = if maximum > 0.0 then max 0.0 (min 1.0 (value/maximum)) else 0.0
        let barWidth = w*0.5-18.0
        ctx.textAlign <- "left"
        fill ctx "#c7d6e3"
        ctx.fillText (title,left,y+57.0)
        ctx.textAlign <- "right"
        let percent = if maximum > 0.0 then string (int (round (fraction*100.0))) + "%" else "–"
        ctx.fillText (percent,left+barWidth,y+57.0)
        fill ctx "#273846"
        ctx.fillRect (left,y+67.0,barWidth,4.0)
        fill ctx tint
        ctx.fillRect (left,y+67.0,barWidth*fraction,4.0)
    meter (x+12.0) "Schild" shield maxShield "#72baff"
    meter (x+w*0.5+6.0) "Hülle" hull maxHull "#eb997e"
    ctx.restore ()
    drawTargetState ctx box state urgent charge

/// Eine feindliche Vrak-Ghulath fliegt mit der KI der Späher, heißt und leuchtet aber nach sich selbst.
let foeName (enemy: Ship) (brain: AiBrain) = if enemy.Vrak.IsSome then "Vrak-Ghulath" else (EnemyProfiles.profile brain.Role).Name
let foeColor (enemy: Ship) (brain: AiBrain) = if enemy.Vrak.IsSome then "#d8e56a" else (EnemyProfiles.profile brain.Role).Color

let targetPanelWithId (ctx: CanvasRenderingContext2D) (box: HudLayout.Rect) (enemy: Ship) (brain: AiBrain) distance closing training intercepted suffix followsPilot =
    // Asse unter den wendigen Jägern tragen ihren Rang im Namen.
    let name =
        if training then "Zieldrohne"
        elif intercepted then "NOX · " + (EnemyProfiles.pirateShip brain.Role).Name
        elif AI.nimble brain.Role && brain.Skill >= AI.AceSkill then foeName enemy brain + " · ASS"
        else foeName enemy brain
    let charging = not training && brain.WeaponCharge > 0.0
    let state =
        if training then "UNBEWAFFNET"
        elif enemy.Vrak |> Option.exists (fun hunter -> hunter.Stage = VrakSystems.Pulling) then "RÜSSEL SITZT"
        elif enemy.Vrak |> Option.exists (fun hunter -> hunter.Stage = VrakSystems.Leaping) then "SPRINGT"
        elif brain.FiringBurst then "FEUERSALVE"
        elif charging then "LÄDT AUF"
        elif brain.Maneuver = AiManeuver.Reserve then "RESERVE"
        elif brain.Maneuver = AiManeuver.Line then "FEUERLINIE"
        elif brain.Maneuver = AiManeuver.Leaderless then "WARTET AUF BEFEHL"
        elif brain.Maneuver = AiManeuver.Bait then "KÖDERT DICH"
        elif brain.Maneuver = AiManeuver.Stalk then "UMGEHT DICH"
        elif brain.Maneuver = AiManeuver.Trap then (if brain.Order.Quarter >= 0.0 then "VERSPERRT DEN WEG" else "LAUERT")
        elif brain.Maneuver = AiManeuver.Sneak then "SCHLEICHT SICH AN"
        elif brain.Maneuver = AiManeuver.Rise then "TAUCHT AB"
        elif brain.Maneuver = AiManeuver.Withdrawal then "RÜCKZUG"
        elif brain.Maneuver = AiManeuver.Regroup then "SAMMELT SICH"
        elif brain.Maneuver = AiManeuver.Shelter then "SUCHT DECKUNG"
        elif brain.Maneuver = AiManeuver.Guard then "SCHÜTZT SYSTEM"
        elif brain.Maneuver = AiManeuver.Breakaway || brain.Maneuver = AiManeuver.Extend then "BRICHT AUS"
        elif brain.Maneuver = AiManeuver.Jink then "WEICHT AUS"
        elif brain.EscortPost.IsSome then "BEGLEITSCHUTZ"
        elif brain.Personality.Move <> PilotPersonality.Kind.Standard then PilotPersonality.label brain.Personality.Move
        elif brain.Pair.Move = TeamTactics.Support then "GIBT DECKUNG"
        elif brain.Pair.Move = TeamTactics.Wait then "WARTET AUF PARTNER"
        elif brain.Pair.Move = TeamTactics.Strike then "PAARANGRIFF"
        elif brain.Tactics.Move = PilotTactics.Cross then "WEICHT FRÜH AUS"
        elif brain.Tactics.Move = PilotTactics.Intercept then "FÄNGT DICH AB"
        elif brain.Tactics.Move = PilotTactics.CloseGap then "SCHLIESST AUF"
        elif brain.Pair.Move = TeamTactics.Flank || brain.Maneuver = AiManeuver.Pincer then "ZANGE"
        elif brain.Tactics.Move = PilotTactics.Cut then "SCHNEIDET AB"
        elif brain.Tactics.Move = PilotTactics.OpenRange then "SCHAFFT ABSTAND"
        elif brain.Tactics.Move = PilotTactics.Pursue then "SETZT NACH"
        elif brain.Maneuver = AiManeuver.Tail then (if followsPilot then "IM HECK" else "JAGT FALKE 2")
        elif brain.Maneuver = AiManeuver.Advance then "DRÄNGT VOR"
        elif enemy.Systems.Power = CombatCore.Priority.Shields && enemy.ShieldDelay <= 0.0 && enemy.Shield < enemy.MaxShield then "SCHILD LÄDT"
        else
            match brain.State with
            | AiState.Attack -> "ANGRIFF" | AiState.Evade -> "MANÖVER"
            | AiState.Patrol -> "PATROUILLE" | AiState.Chase -> "ANFLUG"
    drawTargetPanel ctx box (name + suffix) distance closing enemy.Shield enemy.MaxShield enemy.Hull enemy.MaxHull
        state (charging || ((brain.FiringBurst || brain.Maneuver = AiManeuver.Tail) && followsPilot && not training)) (if charging then brain.WeaponCharge else 0.0)

/// Vrak-Ghulath: Der Strich auf dem Hüllenbalken zeigt, ab wann der Rüssel durchkommt. Er wandert
/// nach rechts, je weicher die Hülle wird. In Sprungweite ersetzt die Aufforderung das Manöver.
let ripeness (ctx: CanvasRenderingContext2D) (box: HudLayout.Rect) share ripe crewed near =
    let x,y,w = box.X,box.Y,box.W
    let mark = x+w*0.5+6.0+(w*0.5-18.0)*share
    ctx.save ()
    fill ctx (if ripe then "#e8f27a" else "#b9c95a")
    ctx.fillRect (mark-1.0,y+63.0,2.0,12.0)
    ctx.restore ()
    if ripe then
        drawTargetState ctx box
            (if not crewed then "MÜRBE · NIEMAND AN BORD" elif near then "MÜRBE · KAPSEL HOLEN [J]" else "MÜRBE · NÄHER HERAN") near 0.0

/// Eigene Zeile über dem Manöver, damit die Salvenwarnung sichtbar bleibt.
let subsystemRow (ctx: CanvasRenderingContext2D) (box: HudLayout.Rect) (enemy: Ship) piercing (part, view) =
    let remaining = enemy.Systems.Faults.[int part]
    let status, color =
        match view with
        | SubsystemTarget.Distant -> "ZU WEIT", "#ffcb79"
        | SubsystemTarget.Blocked -> "VERDECKT", "#ffcb79"
        | _ when remaining > 0.0 -> sprintf "AUS %.0f s" (ceil remaining), "#ff967e"
        | _ when FlightSystems.protectedCannon enemy.Systems part -> "GESICHERT", "#ffcb79"
        | SubsystemTarget.NoAngle -> SubsystemTarget.hint part, "#ffcb79"
        | SubsystemTarget.Exposed _ when enemy.Shield > 0.0 && not piercing -> "SCHILD", "#89caff"
        | SubsystemTarget.Exposed _ -> "ANGREIFBAR", "#8cebc8"
    let x,y,w = box.X,box.Y+90.0,box.W
    ctx.save ()
    fill ctx "#102735"
    ctx.fillRect (x+3.0,y-11.0,w-3.0,22.0)
    ctx.textBaseline <- "middle"
    ctx.textAlign <- "left"
    ctx.font <- labelFont
    fill ctx "#a8f3ec"
    ctx.fillText ("[Z] " + FlightSystems.names.[int part],x+12.0,y,w*0.49)
    ctx.font <- smallFont
    ctx.textAlign <- "right"
    fill ctx color
    ctx.fillText (status,x+w-10.0,y,w*0.41)
    ctx.restore ()

let targetPanel ctx box enemy brain distance closing training =
    targetPanelWithId ctx box enemy brain distance closing training false "" true
