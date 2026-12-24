namespace SpaceEngine

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

[<RequireQualifiedAccess>]
module HudGauges =
    open HudDrawing

    [<Struct>]
    type FlightReadings =
        { Shield: float; Hull: float; Speed: float; Throttle: float; Brake: bool
          Boost: float; BoostLocked: bool; MatchSpeed: bool; Alive: bool; Overdrive: bool }

    let keplerScanText scan iced pass =
        let badges = (if iced then " · EIS" else "") + (if pass then " · PASS" else "")
        sprintf "SCAN %.0f" scan + " %" + badges

    let gaugeBarWidth w =
        if w >= 760.0 then min 190.0 (w * 0.5 - 230.0) else min 190.0 (max 84.0 (w - 380.0))

    let private rechargeLabel tenths =
        "LÄDT IN " + string (tenths / 10) + "," + string (tenths % 10) + " s"

    let private rechargeLabels = Array.init 100 rechargeLabel

    let private hideLabels =
        Array.init (KharSystems.HardenLayers + 1) (fun layers ->
            sprintf "PANZER −%.0f %%" (100.0 * KharSystems.hardenStep * float layers))

    let private drawGaugesCore (hud: HudState) (input: InputState) scanRange turnThrottle (values: FlightReadings) shieldDelay =
        let ctx, w, h = hud.Ctx, hud.Width, hud.Height
        // ---- Unten links: Schild, Huelle, Tempo, Schub, Boost ----
        let left = 24.0
        let barX = left + 62.0
        // Neben dem mittigen Gravidar genügend Platz für die Zahlen lassen.
        let barW = gaugeBarWidth w
        let baseY = h - 156.0
        let hullFraction = values.Hull
        let critical = hullFraction < Damage.CriticalHull
        fill ctx "rgba(3, 12, 23, 0.72)"
        ctx.fillRect (left - 12.0, baseY - 18.0, barW + 118.0, 164.0)
        hud.Reserved.Add(HudLayout.rect (left-12.0) (baseY-18.0) (barW+118.0) 164.0)
        fill ctx Cyan
        ctx.fillRect (left - 12.0, baseY - 18.0, 34.0, 2.0)
        stroke ctx CyanDim
        ctx.strokeRect (left - 12.0, baseY - 18.0, barW + 118.0, 164.0)
        ctx.textAlign <- "left"
        ctx.textBaseline <- "top"
        ctx.font <- FontLabel
        if w < 760.0 && scanRange > 0.0 && values.Alive then
            fill ctx "#deabf3"
            let labelWidth = if w < 680.0 then max 64.0 (w - 242.0) else 200.0
            ctx.fillText ("[G] Scan " + number hud scanRange + " m", left, baseY - 15.0, labelWidth)
        fill ctx TextColor
        ctx.fillText ("SCHILD", left, baseY)
        ctx.fillText ("HÜLLE", left, baseY + 22.0)
        ctx.fillText ("TEMPO", left, baseY + 54.0)
        ctx.fillText ("SCHUB", left, baseY + 84.0)
        ctx.fillText ("BOOST", left, baseY + 102.0)
        bar ctx barX (baseY + 1.0) barW 10.0 values.Shield ShieldBlue
        bar ctx barX (baseY + 23.0) barW 10.0 hullFraction (if critical then Red else Green)
        let loss y remaining lost color =
            let width = barW * min lost (1.0 - remaining)
            if width >= 0.5 then
                fill ctx color
                // Der volle Balken bleibt der verfügbaren Energie vorbehalten.
                ctx.fillRect (barX + barW * remaining, y + 3.5, width, 3.0)
        loss (baseY + 1.0) values.Shield hud.Impacts.ShieldLoss "#bbeaff"
        loss (baseY + 23.0) hullFraction hud.Impacts.HullLoss "#ffb27e"
        // Die zwölf Pixel zwischen den Balken bleiben auch bei schmalem HUD frei.
        match shieldDelay with
        | ValueSome delay when values.Alive && values.Shield < 1.0 ->
            ctx.font <- "600 11px ui-monospace, Consolas, monospace"
            fill ctx (if delay > 0.0 then Amber else Cyan)
            let label =
                if Double.IsInfinity delay then "GESPERRT"
                elif delay <= 0.0 then "LÄDT"
                else
                    let tenths = int (ceil (delay * 10.0))
                    if tenths < rechargeLabels.Length then rechargeLabels.[tenths] else rechargeLabel tenths
            ctx.fillText (label, barX, baseY + 11.0, barW)
        | _ -> ()
        // Khar-Vulkath: links der angepasste Panzer, rechts die Ladung der Plasma-Lanzen.
        if hud.LanceCharge >= 0.0 && values.Alive then
            let pips = KharSystems.LanceSalvos - 1
            let cell = if barW < 130.0 then 5.0 else 9.0
            let first = barX + barW - float pips * cell
            let lit = int (Math.Round (hud.LanceCharge * float pips))
            for i in 0 .. pips - 1 do
                fill ctx (if lit = pips then "#f2d9ff" elif i < lit then "#b46cff" else "rgba(150, 110, 200, 0.28)")
                ctx.fillRect (first + float i * cell, baseY + 37.0, cell - 2.0, 4.0)
            if hud.HideLayers > 0 then
                ctx.font <- "600 11px ui-monospace, Consolas, monospace"
                fill ctx "#c9a4ff"
                ctx.fillText (hideLabels.[hud.HideLayers], barX, baseY + 33.0, first - barX - 6.0)
        // Zhir-Ikath: rechts neben dem Tempo die Klingen im Kiefer, darunter die Sprungdrüsen.
        if hud.DartCharge >= 0.0 && values.Alive then
            let cell = if barW < 130.0 then 5.0 else 9.0
            let first = barX + barW - float ZhirSystems.Blades * cell + 2.0
            if hud.BladesHeld >= 0 then
                for i in 0 .. ZhirSystems.Blades - 1 do
                    fill ctx (if i < hud.BladesHeld then "#58f2b8" else "rgba(88, 242, 184, 0.20)")
                    ctx.fillRect (first + float i * cell, baseY + 37.0, cell - 2.0, 4.0)
            let ready = hud.DartCharge >= 1.0
            let width = barX + barW - first
            ctx.font <- "600 11px ui-monospace, Consolas, monospace"
            fill ctx (if ready then "#a8ffdc" else "rgba(168, 255, 220, 0.42)")
            ctx.fillText ("HAKEN", first, baseY + 43.0, width)
            fill ctx (if ready then "#58f2b8" else "rgba(88, 242, 184, 0.20)")
            ctx.fillRect (first, baseY + 54.0, width, 2.0)
            if not ready then
                fill ctx "#58f2b8"
                ctx.fillRect (first, baseY + 54.0, width * hud.DartCharge, 2.0)
        // Mhor-Ghalath: rechts neben dem Tempo die Brut (hell daheim, Rahmen auf Jagd), darunter der Schlund.
        if hud.MawHeat >= 0.0 && values.Alive then
            let cell = if barW < 130.0 then 8.0 else 12.0
            let first = barX + barW - float MhorSystems.Young * cell + 2.0
            for i in 0 .. MhorSystems.Young - 1 do
                let x = first + float i * cell
                if i < hud.YoungReady then
                    fill ctx "#ffb347"
                    ctx.fillRect (x, baseY + 36.0, cell - 2.0, 6.0)
                elif i < hud.YoungReady + hud.YoungOut then
                    fill ctx "#c58cff"
                    ctx.fillRect (x, baseY + 36.0, cell - 2.0, 2.0)
                    ctx.fillRect (x, baseY + 40.0, cell - 2.0, 2.0)
                else
                    fill ctx "rgba(255, 179, 71, 0.20)"
                    ctx.fillRect (x, baseY + 36.0, cell - 2.0, 6.0)
            let width = barX + barW - first
            ctx.font <- "600 11px ui-monospace, Consolas, monospace"
            fill ctx (if hud.MawLocked then Red else "#ffcf8a")
            ctx.fillText ((if hud.MawLocked then "SCHLUND HEISS" else "SCHLUND"), first, baseY + 44.0, width)
            fill ctx "rgba(255, 179, 71, 0.20)"
            ctx.fillRect (first, baseY + 55.0, width, 4.0)
            fill ctx (if hud.MawLocked || hud.MawHeat > 0.8 then Red else "#ffb347")
            ctx.fillRect (first, baseY + 55.0, width * min 1.0 hud.MawHeat, 4.0)
        // Skir-Uzath: rechts neben dem Tempo der Stachel, darunter das Gift. Rot heißt: Die Sehne reißt gleich.
        if hud.StingStage >= 0 && values.Alive then
            let width = if barW < 130.0 then 46.0 else 72.0
            let first = barX + barW - width
            let seated = hud.StingStage = SkirSystems.Hooked
            let failing = seated && (hud.StingRange > 0.85 * SkirSystems.snapLength || hud.StingStrain > 0.92)
            ctx.font <- "600 11px ui-monospace, Consolas, monospace"
            fill ctx (if failing then Red elif hud.StingStage = SkirSystems.Ready then "#ffb09c" else "#ff7a5c")
            let label =
                if seated then sprintf "%.0f M" hud.StingRange
                elif hud.StingStage = SkirSystems.Flying then "FLIEGT"
                elif hud.StingStage = SkirSystems.Reeling then "HOLT EIN"
                else "STACHEL"
            ctx.fillText (label, first, baseY + 43.0, width)
            fill ctx "rgba(255, 122, 92, 0.22)"
            ctx.fillRect (first, baseY + 54.0, width, 4.0)
            if seated && hud.StingFeeds then
                fill ctx (if hud.StingVenom >= 1.0 then "#ffe0d2" else "#ff5a3c")
                ctx.fillRect (first, baseY + 54.0, width * hud.StingVenom, 4.0)
            elif hud.StingStage = SkirSystems.Ready then
                fill ctx "#ff7a5c"
                ctx.fillRect (first, baseY + 54.0, width, 1.5)
        // Nesh-Arakath: rechts neben dem Tempo die Dornen im Ziel, darunter die Netze im Vorrat.
        if hud.ThornsSet >= 0 && values.Alive then
            let cell = if barW < 130.0 then 5.0 else 9.0
            let width = float NeshSystems.Legs * cell - 2.0
            let first = barX + barW - width
            for i in 0 .. NeshSystems.Legs - 1 do
                // Fehlt nur noch einer, leuchtet die Reihe weiß.
                fill ctx (if i >= hud.ThornsSet then "rgba(150, 180, 235, 0.22)" elif hud.ThornsSet = NeshSystems.Legs - 1 then "#ffffff" else "#9fc0ff")
                ctx.fillRect (first + float i * cell, baseY + 36.0, cell - 2.0, 6.0)
            ctx.font <- "600 11px ui-monospace, Consolas, monospace"
            fill ctx (if hud.NetsReady > 0 then "#dfe9ff" else "rgba(223, 233, 255, 0.45)")
            ctx.fillText ("NETZE", first, baseY + 45.0, width)
            let part = width / float (max 1 hud.NetsMax)
            for i in 0 .. hud.NetsMax - 1 do
                let x = first + float i * part
                fill ctx "rgba(150, 180, 235, 0.22)"
                ctx.fillRect (x, baseY + 56.0, part - 2.0, 4.0)
                let share = if i < hud.NetsReady then 1.0 elif i = hud.NetsReady then hud.NetGrowth else 0.0
                fill ctx (if share >= 1.0 then "#dfe9ff" else "#7f9ad0")
                ctx.fillRect (x, baseY + 56.0, (part - 2.0) * share, 4.0)
        // Vrak-Ghulath: rechts neben dem Tempo die Kapseln auf dem Rücken, darunter der Rüssel.
        if hud.SuckerReady >= 0.0 && values.Alive then
            let cell = if barW < 130.0 then 16.0 else 24.0
            let width = float VrakSystems.Seats * cell - 3.0
            let first = barX + barW - width
            for seat in 0 .. VrakSystems.Seats - 1 do
                let x = first + float seat * cell
                let share = hud.PodShares.[seat]
                fill ctx "rgba(190, 200, 120, 0.20)"
                ctx.fillRect (x, baseY + 35.0, cell - 3.0, 8.0)
                if share > 0.0 then
                    fill ctx (if share < 0.35 then Red else "#dfe8ec")
                    ctx.fillRect (x, baseY + 35.0, (cell - 3.0) * share, 8.0)
            ctx.font <- "600 11px ui-monospace, Consolas, monospace"
            let ready = hud.SuckerReady >= 1.0
            fill ctx (if hud.SuckerStage <> VrakSystems.Ready then "#f4ffa0" elif ready then "#d8e86a" else "rgba(216, 232, 106, 0.50)")
            ctx.fillText ((if hud.SuckerStage = VrakSystems.Pulling then "ZIEHT" elif hud.SuckerStage = VrakSystems.Leaping then "SPRUNG" else "RÜSSEL"), first, baseY + 46.0, width)
            fill ctx "rgba(190, 200, 120, 0.20)"
            ctx.fillRect (first, baseY + 57.0, width, 4.0)
            fill ctx (if ready then "#d8e86a" else "#94a040")
            ctx.fillRect (first, baseY + 57.0, width * hud.SuckerReady, 4.0)
        bar ctx barX (baseY + 86.0) barW 6.0 values.Throttle (if values.Brake then Red else Cyan)
        bar ctx barX (baseY + 104.0) barW 6.0 values.Boost (if values.BoostLocked then Red else Amber)
        if turnThrottle > 0.0 then
            let middle = barX + turnThrottle * barW
            fill ctx (if abs (values.Throttle - turnThrottle) <= 0.08 then Green else Amber)
            ctx.fillRect (middle - 0.08 * barW, baseY + 82.0, 0.16 * barW, 2.0)
            ctx.fillRect (middle - 1.0, baseY + 82.0, 2.0, 12.0)
            ctx.font <- FontSmall
            ctx.fillText (number hud (values.Throttle * 100.0), barX + barW + 8.0, baseY + 82.0)
        ctx.font <- FontSmall
        fill ctx TextColor
        ctx.fillText (number hud (values.Shield * 100.0), barX + barW + 8.0, baseY)
        ctx.fillText (number hud (hullFraction * 100.0), barX + barW + 8.0, baseY + 22.0)
        ctx.font <- FontValue
        fill ctx Cyan
        ctx.fillText (number hud values.Speed + " m/s", barX, baseY + 46.0)
        if values.MatchSpeed then
            ctx.font <- FontSmall
            fill ctx Amber
            ctx.textAlign <- "right"
            ctx.fillText ("= ZIELTEMPO", barX + barW + 30.0, baseY + 56.0)
            ctx.textAlign <- "left"
        let keyWidth = (barW + 88.0) / 3.0
        let key index label action =
            let x = left + float index * (keyWidth + 3.0)
            let pressed =
                if turnThrottle > 0.0 && index < 2 then input.HeldCodes.Contains (if index = 0 then "KeyR" else "KeyF")
                else Input.isDown input action
            fill ctx (if pressed then "#87e5d7" else "#1d3642")
            ctx.fillRect (x, baseY+118.0, keyWidth, 21.0)
            ctx.font <- FontLabel
            fill ctx (if pressed then "#08232b" else "#d9f4ee")
            ctx.fillText (label, x+5.0, baseY+122.0, keyWidth-8.0)
        key 0 (if turnThrottle > 0.0 then "R Schub +" else "↑ Schub +") GameAction.ThrottleUp
        key 1 (if turnThrottle > 0.0 then "F Schub −" else "↓ Schub −") GameAction.ThrottleDown
        key 2 "X Bremse" GameAction.Brake

        HudWarnings.drawFlightWarning hud left baseY critical values.Alive values.Shield values.Overdrive

        // Das Hafenband bleibt auch ohne Ton lesbar. Die zwölf Segmente
        // rücken synchron zur roten Bojenkette vor.
        if values.Alive && hud.EchoActive then
            let t = hud.EchoTime
            let slot = EchoCycle.slot t
            let free = EchoCycle.openBand t
            let color = if hud.EchoWarning then Red elif free then Cyan else Amber
            let y = baseY - (if critical || values.Overdrive || (hud.Impacts.ShieldDown > 0. && values.Shield <= 0.) then 82. else 58.)
            let width = min 354. (hud.Width * 0.42)
            fill ctx "rgba(2, 15, 21, 0.84)"
            ctx.fillRect (left-9.,y-4.,width+18.,if hud.EchoNote = "" then 21. else 41.)
            ctx.font <- FontLabel
            fill ctx color
            let label =
                if EchoCycle.dropout t then "SENDEAUSFALL"
                elif slot=12 then "FUNKPAUSE"
                elif free then "BAND FREI"
                elif EchoCycle.pulse t then "SPITZE"
                else "SENDUNG"
            let seconds =
                if EchoCycle.quiet t then EchoCycle.period - EchoCycle.phase t
                elif free then 3. - t%6.
                elif EchoCycle.pulse t then 6. - t%6.
                else 4.5 - t%6.
            ctx.fillText (sprintf "%s  %.1f s" label seconds,left,y,width*0.52)
            let step = width*0.036
            for i in 0..11 do
                let active = i = slot && not (EchoCycle.dropout t)
                fill ctx (if active then color else "rgba(113,200,198,0.34)")
                ctx.fillRect (left+width*0.565+float i*step,y+(if active then 0. else 4.),max 1. (step-2.),if active then 11. else 5.)
            if hud.EchoNote <> "" then
                fill ctx (if hud.EchoWarning then Red else "#e1fbff")
                ctx.font <- FontSmall
                ctx.fillText (hud.EchoNote,left,y+19.,width)

        // Kompakter Docksburg-Streifen (Werfttakt mit 4 Segmenten, Restzeit, Scan-Stress, Eis/Pass & Zonennotiz).
        match hud.Theta with
        | Some fx when values.Alive ->
            let t = hud.ThetaTime
            let color =
                if fx.Warning || ThetaCycle.warning t then Red
                elif ThetaCycle.listening t then Cyan else Amber
            let label =
                if ThetaCycle.freeRun t then "FREILAUF"
                elif ThetaCycle.listening t then "HORCHFENSTER"
                elif ThetaCycle.surge t then "RÜCKLAUF"
                elif ThetaCycle.warning t then "VORWARNUNG"
                else "AUFNAHME"
            let y = baseY - (if critical || values.Overdrive || (hud.Impacts.ShieldDown > 0. && values.Shield <= 0.) then 82. else 58.)
            let width = min 382. (hud.Width * 0.45)
            fill ctx "rgba(8, 10, 28, 0.86)"
            ctx.fillRect (left-9.,y-4.,width+18.,if fx.Note="" then 21. else 41.)
            ctx.font <- FontLabel
            fill ctx color
            ctx.fillText (sprintf "THETA  ·  %s  %.1f s" label (ThetaCycle.remaining t),left,y,width*0.65)
            let step = width*0.0195
            for i in 0..15 do
                let active = int (ThetaCycle.phase t/2.) = i
                let tint = if i<6 then Amber elif i<10 then Red else Cyan
                fill ctx (if active then "#ffffff" elif ThetaCycle.freeRun t then Cyan else tint)
                ctx.fillRect (left + width*0.69 + float i*step,y+(if active then 0. else 4.),max 1. (step-2.),if active then 12. else 5.)
            if fx.Note <> "" then
                fill ctx (if fx.Warning then Red else "#e1fbff")
                ctx.font <- FontSmall
                ctx.fillText (fx.Note,left,y+19.,width)
        | _ -> ()

        if values.Alive && hud.KeplerActive then
            let ky = baseY - (if critical || values.Overdrive || (hud.Impacts.ShieldDown > 0.0 && values.Shield <= 0.0) then 88.0 else 64.0)
            let kc = if hud.KeplerWarning || hud.KeplerScan >= 80.0 then Red elif hud.KeplerScan > 45.0 then Amber else Cyan
            let width = min 396.0 (hud.Width * 0.46)
            let kt = hud.KeplerTime
            let kphase = KeplerCycle.phase kt
            let pt = KeplerCycle.phaseTime kt
            let kleft =
                match kphase with
                | KeplerPhase.Kranschicht -> 85.0 - pt
                | KeplerPhase.PruefIntervall -> 145.0 - pt
                | KeplerPhase.Schweissfenster -> 205.0 - pt
                | _ -> 240.0 - pt
            let pc =
                if KeplerCycle.isBlackout kt then Cyan
                elif kphase = KeplerPhase.PruefIntervall then Red
                elif kphase = KeplerPhase.Schweissfenster then Amber
                else Cyan
            fill ctx "rgba(4, 14, 24, 0.86)"
            ctx.fillRect (left - 9.0, ky - 6.0, width + 18.0, if hud.KeplerNote = "" then 38.0 else 56.0)
            ctx.font <- FontLabel
            fill ctx pc
            let phaseText =
                if KeplerCycle.isBlackout kt then "STROMAUSFALL"
                else KeplerCycle.phaseLabel kphase
            ctx.fillText (sprintf "%s  %.0f s" phaseText (max 0.0 kleft), left, ky - 2.0, width * 0.62)
            // 4 Takt-Segmente rechts oben
            let segW = max 10.0 (width * 0.075)
            let activeIdx = int kphase
            for i in 0..3 do
                fill ctx (if i = activeIdx then pc else "rgba(130, 195, 225, 0.25)")
                ctx.fillRect (left + width * 0.65 + float i * (segW + 3.0), ky + (if i = activeIdx then 0.0 else 3.0), segW, if i = activeIdx then 9.0 else 4.0)
            // Zweite Zeile: Scan-Balken + EIS / PASS Badges
            fill ctx kc
            ctx.fillText (keplerScanText hud.KeplerScan hud.KeplerIced hud.KeplerPass, left, ky + 14.0, 146.0)
            let bw = max 48.0 (width - 158.0)
            bar ctx (left + 150.0) (ky + 17.0) bw 7.0 (min 1.0 (hud.KeplerScan / 100.0)) kc
            if hud.KeplerNote <> "" then
                fill ctx (if hud.KeplerWarning then Red else "#e1f4ff")
                ctx.font <- FontSmall
                ctx.fillText (hud.KeplerNote, left, ky + 34.0, width)

        if values.Alive && hud.NordermuendActive then
            let extraNote = if hud.NordermuendNote <> "" then 18.0 else 0.0
            let extraContract = if hud.NordermuendContractTitle <> "" then 16.0 else 0.0
            let panelH = 40.0 + extraNote + extraContract
            let ny = baseY - (if critical || values.Overdrive || (hud.Impacts.ShieldDown > 0.0 && values.Shield <= 0.0) then 88.0 else 64.0) - (panelH - 38.0)
            let width = min 416.0 (hud.Width * 0.48)
            let nt = hud.NordermuendTime
            let ph = NordermuendCycle.phase nt
            let outl = NordermuendCycle.outlier nt
            let outlName = NordermuendCycle.outlierName outl
            let phLeft = NordermuendCycle.remaining nt
            let gold = "rgba(232, 198, 126, 0.96)"
            let pc =
                match outl with
                | NordermuendOutlier.Sturmflut -> Red
                | NordermuendOutlier.DunklesLot -> "rgba(195, 130, 255, 0.96)"
                | NordermuendOutlier.Nippzeit -> Cyan
                | _ ->
                    match ph with
                    | TidePhase.Ebbe -> Cyan
                    | TidePhase.Stauwasser -> gold
                    | TidePhase.Flut -> Amber
                    | _ -> Red
            let sc =
                match hud.NordermuendStatusColor with
                | 1 -> Green
                | 2 -> Red
                | _ -> gold
            fill ctx "rgba(6, 14, 22, 0.88)"
            ctx.fillRect (left - 9.0, ny - 6.0, width + 18.0, panelH)
            stroke ctx (if hud.NordermuendWarning then Red else "rgba(212, 180, 114, 0.42)")
            ctx.lineWidth <- 1.0
            ctx.strokeRect (left - 9.0, ny - 6.0, width + 18.0, panelH)
            ctx.font <- FontLabel
            fill ctx pc
            let head =
                if outlName <> "" then sprintf "%s  %.0f s  ·  %s" (NordermuendCycle.phaseName ph) (max 0.0 phLeft) outlName
                else sprintf "%s  %.0f s" (NordermuendCycle.phaseName ph) (max 0.0 phLeft)
            ctx.fillText (head, left, ny - 1.0, width * 0.66)
            let segW = max 10.0 (width * 0.068)
            let activeIdx = int ph
            for i in 0 .. 3 do
                fill ctx (if i = activeIdx then pc else "rgba(170, 190, 210, 0.24)")
                ctx.fillRect (left + width * 0.68 + float i * (segW + 3.0), ny + (if i = activeIdx then 1.0 else 4.0), segW, if i = activeIdx then 9.0 else 4.0)
            fill ctx sc
            ctx.fillText (hud.NordermuendStatus, left, ny + 16.0, width * 0.72)
            // Handlot-Strömungsvektor (Kompasspfeil nach Freischaltung am Lotshaus)
            if hud.NordermuendHandlot then
                let dx, dz = hud.NordermuendDrift.X, hud.NordermuendDrift.Z
                let mag = sqrt (dx * dx + dz * dz)
                let ax = left + width - 58.0
                let ay = ny + 21.0
                fill ctx Cyan
                ctx.font <- FontSmall
                ctx.fillText (sprintf "LOT %.0f" mag, ax + 14.0, ay - 5.0, 52.0)
                stroke ctx Cyan
                ctx.lineWidth <- 1.5
                ctx.beginPath ()
                ctx.arc (ax, ay, 8.0, 0.0, 2.0 * Math.PI)
                ctx.stroke ()
                if mag > 0.2 then
                    let nx, nyDir = dx / mag, dz / mag
                    ctx.beginPath ()
                    ctx.moveTo (ax - nx * 4.0, ay - nyDir * 4.0)
                    ctx.lineTo (ax + nx * 7.0, ay + nyDir * 7.0)
                    ctx.stroke ()
            let mutable rowY = ny + 33.0
            if hud.NordermuendNote <> "" then
                fill ctx (if hud.NordermuendWarning then Red else "#e8f2f7")
                ctx.font <- FontSmall
                ctx.fillText (hud.NordermuendNote, left, rowY, width)
                rowY <- rowY + 18.0
            if hud.NordermuendContractTitle <> "" then
                fill ctx gold
                ctx.font <- FontSmall
                ctx.fillText (sprintf "%s · %.0f s" hud.NordermuendContractTitle (max 0.0 hud.NordermuendContractLeft), left, rowY, width)

        if values.Alive && hud.MuensterwallActive then
            let extraNote = if hud.MuensterwallNote <> "" then 18.0 else 0.0
            let extraContract = if hud.MuensterwallContractTitle <> "" then 16.0 else 0.0
            let panelH = 40.0 + extraNote + extraContract
            let my = baseY - (if critical || values.Overdrive || (hud.Impacts.ShieldDown > 0.0 && values.Shield <= 0.0) then 88.0 else 64.0) - (panelH - 38.0)
            let width = min 416.0 (hud.Width * 0.48)
            let mt = hud.MuensterwallTime
            let ph = MuensterwallCycle.phase mt
            let outl = MuensterwallCycle.outlier mt
            let outlName = MuensterwallCycle.outlierName outl
            let phLeft = MuensterwallCycle.remaining mt
            let sand = "rgba(218, 194, 146, 0.96)"
            let moss = "rgba(128, 196, 134, 0.96)"
            let rainCol = "rgba(156, 198, 218, 0.96)"
            let pc =
                match outl with
                | MuensterwallOutlier.Landregen -> rainCol
                | MuensterwallOutlier.Altweibersommer -> sand
                | MuensterwallOutlier.StummesGelaeut -> Cyan
                | _ ->
                    match ph with
                    | WeatherPhase.KlareStunde -> sand
                    | WeatherPhase.Aufzug -> Amber
                    | WeatherPhase.Schauer -> rainCol
                    | _ -> moss
            let sc =
                match hud.MuensterwallStatusColor with
                | 1 -> Green
                | 2 -> Red
                | _ -> sand
            fill ctx "rgba(14, 16, 13, 0.88)"
            ctx.fillRect (left - 9.0, my - 6.0, width + 18.0, panelH)
            stroke ctx (if hud.MuensterwallWarning then Red else "rgba(202, 178, 130, 0.45)")
            ctx.lineWidth <- 1.0
            ctx.strokeRect (left - 9.0, my - 6.0, width + 18.0, panelH)
            ctx.font <- FontLabel
            fill ctx pc
            let head =
                if outlName <> "" then sprintf "%s  %.0f s  ·  %s" (MuensterwallCycle.phaseName ph) (max 0.0 phLeft) outlName
                else sprintf "%s  %.0f s" (MuensterwallCycle.phaseName ph) (max 0.0 phLeft)
            ctx.fillText (head, left, my - 1.0, width * 0.66)
            let segW = max 10.0 (width * 0.068)
            let activeIdx = int ph
            for i in 0 .. 3 do
                fill ctx (if i = activeIdx then pc else "rgba(190, 184, 166, 0.24)")
                ctx.fillRect (left + width * 0.68 + float i * (segW + 3.0), my + (if i = activeIdx then 1.0 else 4.0), segW, if i = activeIdx then 9.0 else 4.0)
            fill ctx sc
            ctx.fillText (hud.MuensterwallStatus, left, my + 16.0, width * 0.62)
            if hud.MuensterwallForecast <> "" then
                fill ctx Cyan
                ctx.font <- FontSmall
                ctx.fillText (hud.MuensterwallForecast, left + width * 0.62, my + 16.0, width * 0.38)
            let mutable rowY = my + 33.0
            if hud.MuensterwallNote <> "" then
                fill ctx (if hud.MuensterwallWarning then Red else "#f0ece0")
                ctx.font <- FontSmall
                ctx.fillText (hud.MuensterwallNote, left, rowY, width)
                rowY <- rowY + 18.0
            if hud.MuensterwallContractTitle <> "" then
                fill ctx sand
                ctx.font <- FontSmall
                ctx.fillText (sprintf "%s · %.0f s" hud.MuensterwallContractTitle (max 0.0 hud.MuensterwallContractLeft), left, rowY, width)

        // Kompakter Wärmestreifen (nur in Ofenhausen sichtbar, sobald Hitze oder Zonennotiz aktiv ist).
        if values.Alive && (hud.Heat > 1.0 || hud.HeatNote <> "") then
            let hy = baseY - (if critical || hud.Heat >= 80.0 || (hud.Impacts.ShieldDown > 0.0 && values.Shield <= 0.0) || values.Overdrive then 62.0 else 38.0)
            let hc =
                if hud.Heat >= 80.0 then Red
                elif hud.Heat > 50.0 then Amber
                elif hud.HeatNote = "KÜHLSEGEL" || hud.HeatNote = "KÜHLFAHNE" || hud.HeatNote = "TIEGELSCHATTEN" || hud.HeatNote = "SCHATTENARM" || hud.HeatNote = "OBERDECK" then Cyan
                else Amber
            fill ctx "rgba(3, 12, 23, 0.78)"
            ctx.fillRect (left - 12.0, hy - 3.0, barW + 118.0, 18.0)
            ctx.font <- FontLabel
            fill ctx hc
            let tag = if hud.HeatNote <> "" then "HITZE · " + hud.HeatNote else "HITZE"
            ctx.fillText (tag, left - 6.0, hy, 114.0)
            let hw = max 28.0 (barW - 50.0)
            bar ctx (left + 112.0) (hy + 2.0) hw 7.0 (min 1.0 (hud.Heat / 100.0)) hc
            ctx.font <- FontSmall
            ctx.fillText (number hud hud.Heat + " %", left + barW + 76.0, hy - 1.0)

    let drawGauges hud input scanRange turnThrottle values =
        drawGaugesCore hud input scanRange turnThrottle values ValueNone

    let drawPlayerGauges (hud: HudState) input scanRange (player: Ship) =
        let hasShield = player.MaxShield > 0.0
        drawGaugesCore hud input scanRange hud.TurnThrottle
            { Shield = (if hasShield then player.Shield / player.MaxShield else 0.0)
              Hull = player.Hull / player.MaxHull
              Speed = Vec3.length player.Velocity; Throttle = player.Controls.Throttle; Brake = player.Controls.Brake
              Boost = hud.BoostReserve; BoostLocked = hud.BoostLocked; MatchSpeed = hud.MatchSpeed
              Alive = player.Alive; Overdrive = player.Overdrive > 0.0 }
            (if hasShield then ValueSome player.ShieldDelay else ValueNone)
