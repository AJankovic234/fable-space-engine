[<RequireQualifiedAccess>]
module SpaceEngine.WraithPower

open System
open Fable.Core
open SpaceEngine

type Priority =
    | Balanced = 0
    | Drive = 1
    | Weapons = 2
    | Shields = 3

/// Zwölf Einheiten. Bei Vorrang wandert je eine aus den beiden anderen Systemen.
let units priority system =
    if priority = Priority.Balanced then 4
    elif priority = system then 6
    else 3

let rate priority system = float (units priority system) / 4.0

let private blue = "#72baff"
let private cyan = "#78e6ff"
let private amber = "#ffca72"
let private red = "#ff7963"
let private fields = [| "BUG"; "STEUERBORD"; "HECK"; "BACKBORD" |]
let private arrows = [| "↑"; "→"; "↓"; "←" |]
let private systems = [| "NORMAL"; "ANTRIEB"; "WAFFEN"; "SCHILDE" |]

let draw (hud: Hud) (shields: float[]) sector flash (priority: Priority) redirect =
    let ctx = hud.Ctx
    let width = Hud.gaugeBarWidth hud.Width + 118.0
    let fill color = ctx.fillStyle <- U3.Case1 color
    let stroke color = ctx.strokeStyle <- U3.Case1 color
    let tint value =
        if value <= 7.5 then red elif value < 15.0 then amber
        elif value > 30.0 then cyan else blue
    let text value x y = ctx.fillText (string value,x,y)
    let points i = int (round shields.[i])
    ctx.save ()
    ctx.textBaseline <- "middle"
    ctx.textAlign <- "center"
    ctx.font <- "600 12px ui-monospace, Consolas, monospace"
    if hud.Height < 530.0 || width < 260.0 then
        // Auf niedrigen Bildschirmen bleibt der Funk oberhalb der Instrumente frei.
        let y = hud.Height - 164.0
        let cell = (width - 82.0) / 4.0
        for i in 0 .. 3 do
            fill (if sector = i && flash > 0.0 then "#fff2c9" else tint shields.[i])
            text (arrows.[i] + string (points i)) (18.0 + (float i+0.5)*cell) y
        fill cyan
        ctx.fillText (systems.[int priority],width-28.0,y,68.0)
    else
        let x,y = 12.0,hud.Height-299.0
        let cx,cy = x+59.0,y+59.0
        hud.Reserved.Add(HudLayout.rect x y width 118.0)
        fill "rgba(3,12,23,0.87)"
        ctx.fillRect (x,y,width,118.0)
        stroke "#204154"
        ctx.lineWidth <- 1.0
        ctx.strokeRect (x+0.5,y+0.5,width-1.0,117.0)
        fill "#204154"
        ctx.fillRect (x+117.0,y+10.0,1.0,98.0)

        // Die Pfeilspitze im Zentrum ist die Nase der Wraith. Das zweite Band
        // zeigt die zusätzliche Ladung über den regulären 30 Punkten.
        let arc radius thickness centre fraction color =
            let span = 0.705 * fraction
            stroke color
            ctx.lineWidth <- thickness
            ctx.beginPath ()
            ctx.arc (cx,cy,radius,centre-span,centre+span)
            ctx.stroke ()
        for i in 0 .. 3 do
            let angle = float (i-1) * Math.PI * 0.5
            let value = shields.[i]
            let hit = i = sector && flash > 0.0
            arc 30.0 6.0 angle 1.0 (if value <= 0.0 then "#723339" else "#233e51")
            if value > 0.0 then arc 30.0 6.0 angle (min 1.0 (value/30.0)) (tint value)
            if value > 30.0 then arc 36.0 3.0 angle ((value-30.0)/30.0) amber
            if hit then
                ctx.globalAlpha <- min 1.0 (flash*2.0)
                arc 23.0 3.0 angle 1.0 (if value <= 0.0 then red else "#ffede1")
                ctx.globalAlpha <- 1.0
            fill (if hit then "#fff1c8" else tint value)
            text (points i) (cx+cos angle*46.0) (cy+sin angle*46.0)
        fill cyan
        ctx.beginPath ()
        ctx.moveTo (cx,cy-16.0)
        ctx.lineTo (cx+14.0,cy+11.0)
        ctx.lineTo (cx+5.0,cy+7.0)
        ctx.lineTo (cx,cy+11.0)
        ctx.lineTo (cx-5.0,cy+7.0)
        ctx.lineTo (cx-14.0,cy+11.0)
        ctx.closePath ()
        ctx.fill ()

        let left,right = x+128.0,x+width-10.0
        ctx.textAlign <- "left"
        fill cyan
        text "REAKTOR" left (y+15.0)
        ctx.textAlign <- "right"
        fill (if priority = Priority.Balanced then cyan else "#94aab7")
        ctx.fillText ("[6] NORMAL",right,y+15.0,(right-left)*0.51)
        ctx.textAlign <- "left"
        let meter = left + min 90.0 ((right-left)*0.58)
        let unit = (right-meter)/6.0
        for i in 1 .. 3 do
            let system = enum<Priority> i
            let row = y+17.0+float i*19.0
            let color = if priority = system then amber else "#a5c9d9"
            fill color
            ctx.fillText (sprintf "[%d] %s" (i+2) systems.[i],left,row,meter-left-5.0)
            let level = units priority system
            for j in 0 .. 5 do
                fill (if j >= level then "#243948" elif priority = system then amber else blue)
                ctx.fillRect (meter+float j*unit,row-4.0,unit-2.0,8.0)
        let status =
            if redirect then "↑ → ↓ ←  VERSTÄRKEN"
            elif flash > 0.0 && sector >= 0 then
                fields.[sector] + (if shields.[sector] <= 0.0 then " OFFEN" else " GETROFFEN")
            else "[G] AUSGLEICH · G + ↕↔"
        fill (if redirect then cyan elif flash > 0.0 then red else "#9db4c5")
        ctx.fillText (status,left,y+100.0,right-left)
    ctx.restore ()
