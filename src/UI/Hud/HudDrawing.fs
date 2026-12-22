namespace SpaceEngine

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

module internal HudDrawing =

    [<Literal>]
    let Cyan = "rgba(120, 230, 255, 0.92)"

    [<Literal>]
    let CyanDim = "rgba(120, 230, 255, 0.16)"

    [<Literal>]
    let TextColor = "rgba(205, 220, 240, 0.85)"

    [<Literal>]
    let TextDim = "rgba(205, 220, 240, 0.5)"

    [<Literal>]
    let Red = HudContacts.HostileTint

    [<Literal>]
    let RedSoft = "rgba(255, 90, 70, 0.62)"

    [<Literal>]
    let Amber = "rgba(255, 200, 100, 0.95)"

    [<Literal>]
    let Green = HudContacts.FriendTint

    [<Literal>]
    let ShieldBlue = "rgba(90, 170, 255, 0.95)"

    [<Literal>]
    let FontSmall = "12px ui-monospace, Consolas, monospace"

    [<Literal>]
    let FontLabel = "600 12px ui-monospace, Consolas, monospace"

    [<Literal>]
    let FontValue = "600 22px ui-monospace, Consolas, monospace"

    [<Literal>]
    let FontReadout = "600 17px ui-monospace, Consolas, monospace"

    [<Literal>]
    let FontBanner = "600 30px ui-monospace, Consolas, monospace"

    [<Literal>]
    let FontTitle = "600 46px ui-monospace, Consolas, monospace"

    /// Abstand der Randpfeile vom Bildschirmrand (CSS-Pixel).
    [<Literal>]
    let EdgeMargin = 46.0

    /// Bis zu dieser Entfernung wird eine Vorhaltemarke angezeigt (Laser-Reichweite).
    [<Literal>]
    let LeadRange = SubsystemTarget.Range

    /// Gleichzeitig angezeigte Trefferrichtungen.
    [<Literal>]
    let DamageSlots = 4

    [<Literal>]
    let HitMarkerTime = 0.22

    [<Literal>]
    let KillMarkerTime = 0.6

    /// Hoechstzahl gesammelter Entfernungsangaben je Frame.
    [<Literal>]
    let RangeSlots = 24

    [<Literal>]
    let TargetRank = -1.0

    [<Literal>]
    let FriendRank = -0.5

    let inline fill (ctx: CanvasRenderingContext2D) (color: string) = ctx.fillStyle <- U3.Case1 color
    let inline stroke (ctx: CanvasRenderingContext2D) (color: string) = ctx.strokeStyle <- U3.Case1 color

    /// String fuer eine Zahl aus der Tabelle (auf 0..999 begrenzt).
    let number (hud: HudState) (value: float) : string =
        let n = int (value + 0.5)
        hud.Numbers.[(if n < 0 then 0 elif n > 999 then 999 else n)]

    /// Beschrifteter Balken: Hintergrund plus gefuellter Anteil 0..1.
    let bar
        (ctx: CanvasRenderingContext2D)
        (x: float)
        (y: float)
        (width: float)
        (height: float)
        (fraction: float)
        (color: string)
        =
        fill ctx CyanDim
        ctx.fillRect (x, y, width, height)
        fill ctx color
        ctx.fillRect (x, y, width * Math.Max(0.0, Math.Min(1.0, fraction)), height)
