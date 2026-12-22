namespace SpaceEngine

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

module internal HudWarnings =
    open HudDrawing

    let drawFlightWarning (hud: HudState) left baseY critical alive shield overdrive =
        let ctx = hud.Ctx
        let warning text color =
            fill ctx "rgba(10, 13, 23, 0.94)"
            ctx.fillRect (left - 12.0, baseY - 44.0, 140.0, 22.0)
            fill ctx color
            ctx.fillRect (left - 12.0, baseY - 44.0, 3.0, 22.0)
            ctx.font <- FontLabel
            ctx.fillText (text, left, baseY - 38.0)
        // Bei kritischer Hülle bleibt der Hinweis auch zwischen den Pulsen lesbar.
        if critical && alive then
            warning "HÜLLE KRITISCH" (if sin (hud.Time * 6.0) > 0.0 then "#ffae91" else Red)
        elif hud.Heat >= 80.0 && alive then
            warning "ÜBERHITZUNG · KÜHLEN" (if sin (hud.Time * 8.0) > 0.0 then "#ffb870" else Red)
        elif hud.Impacts.ShieldDown > 0.0 && shield <= 0.0 && alive then
            warning "SCHILD AUS" Amber
        elif overdrive && alive then
            ctx.font <- FontLabel
            fill ctx Amber
            ctx.fillText ("WAFFEN-OVERDRIVE AKTIV", left, baseY - 38.0)

    let drawObjective (hud: HudState) (title: string) (objective: string) (status: string) progress warning =
        let ctx, w = hud.Ctx, hud.Width
        let missionWidth = if w < 680.0 then w-32.0 else min 560.0 (w-268.0)
        fill ctx "rgba(3, 12, 23, 0.78)"
        ctx.fillRect (16.0, 38.0, missionWidth, 80.0)
        hud.Reserved.Add(HudLayout.rect 16.0 38.0 missionWidth 80.0)
        ctx.textAlign <- "left"
        ctx.font <- FontLabel
        fill ctx Cyan
        ctx.fillText (title, 28.0, 49.0, missionWidth - 24.0)
        ctx.font <- FontSmall
        fill ctx TextColor
        ctx.fillText (objective, 28.0, 69.0, missionWidth - 24.0)
        fill ctx (if warning then Red else TextDim)
        ctx.fillText (status, 28.0, 88.0, missionWidth - 24.0)
        bar ctx 28.0 109.0 (missionWidth - 24.0) 3.0 progress Cyan
