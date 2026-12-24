namespace SpaceEngine

open System
open Fable.Core
open Fable.Core.JsInterop
open Browser.Dom
open Browser.Types

module internal HudMarkers =
    open HudDrawing

    let queueMarker (hud: HudState) glyph x y radius tint priority quiet title detail =
        hud.Markers.Add
            { Glyph = glyph; X = x; Y = y; Radius = if quiet then min 5.0 radius else radius
              Tint = tint; Priority = priority; Quiet = quiet; Title = title; Detail = detail }

    /// Ab diesem Abstand zum Rand eines Ortes zeigt das HUD nur noch sein Symbol. Von außen
    /// liegt fast der ganze Sektor in derselben Blickrichtung; Text auf Kilometer verdeckt ihn.
    [<Literal>]
    let FarPlace = 1200.0

    /// Entfernung an einer Ortsmarke: nah in Metern, fern kurz in Kilometern.
    let range (far: bool) (distance: float) =
        if far then HudContacts.distanceText distance else string (int distance) + " m"

    /// Abstand des Punkts zum Visier im Quadrat, unendlich außerhalb davon.
    let underSight (hud: HudState) (x: float) (y: float) =
        let dx = x - (if hud.SightOn then hud.SightX else hud.Width * 0.5)
        let dy = y - (if hud.SightOn then hud.SightY else hud.Height * 0.5)
        let reach = Math.Max(70.0, hud.Height * 0.14)
        let square = dx * dx + dy * dy
        if square <= reach * reach then square else infinity

    /// Depot, Signale, Kurs und Spur behalten auch fern ihren Namen. Die zweite Zeile
    /// bekommen sie dann erst unter dem Visier.
    let kept (hud: HudState) x y (distance: float) (detail: string) =
        if distance <= FarPlace || underSight hud x y < infinity then detail else ""

    /// Nimmt einem fernen Ort den Text. Sprungtore behalten dabei ihre volle Raute, sonst
    /// ginge sie im eigenen Torlicht unter.
    let unlabelled (hud: HudState) (marker: HudContacts.Marker) =
        if marker.Glyph = HudContacts.Diamond then { marker with Title = ""; Quiet = hud.InCombat }
        else { marker with Quiet = true; Radius = min 5.0 marker.Radius }

    /// Ferner Ort: nur Symbol. Text bekommt allein der, der dem Visier am nächsten liegt,
    /// im Gefecht keiner.
    let queueFar (hud: HudState) glyph x y radius tint priority title detail =
        let score = if hud.InCombat then infinity else underSight hud x y
        let aimed = score < hud.AimScore
        if aimed then
            if hud.AimMarker >= 0 && hud.AimMarker < hud.Markers.Count then
                hud.Markers.[hud.AimMarker] <- unlabelled hud hud.Markers.[hud.AimMarker]
            hud.AimScore <- score
            hud.AimMarker <- hud.Markers.Count
        queueMarker hud glyph x y radius tint priority false title detail
        if not aimed then
            let last = hud.Markers.Count - 1
            hud.Markers.[last] <- unlabelled hud hud.Markers.[last]

    /// Meldet einen lebenden Gegner fuer Lagezeile und Entfernungsangaben. Vor den Markern aufrufen.
    let noteHostile (hud: HudState) (distance: float) =
        hud.Hostiles <- hud.Hostiles + 1
        HudContacts.offerNearest hud.Nearest distance

    /// Gehoert der Kontakt zu den naechsten Gegnern des Frames?
    let isNearest (hud: HudState) (distance: float) = distance <= hud.Nearest.[HudContacts.NearestShown - 1]


    /// Projiziert einen Weltpunkt: Clip-Koordinaten und (falls vor der Kamera)
    /// Bildschirmkoordinaten landen in den Scratch-Feldern des HUD.
    let project (hud: HudState) (viewProj: Mat4) (x: float) (y: float) (z: float) =
        let m = viewProj.Data
        let cx = float m.[0] * x + float m.[4] * y + float m.[8] * z + float m.[12]
        let cy = float m.[1] * x + float m.[5] * y + float m.[9] * z + float m.[13]
        let cw = float m.[3] * x + float m.[7] * y + float m.[11] * z + float m.[15]
        hud.ClipX <- cx
        hud.ClipY <- cy
        hud.ClipW <- cw

        if cw > 1e-3 then
            hud.ScreenX <- (cx / cw * 0.5 + 0.5) * hud.Width
            hud.ScreenY <- (0.5 - cy / cw * 0.5) * hud.Height

    /// Liegt der zuletzt projizierte Punkt sichtbar im Bild?
    let onScreen (hud: HudState) : bool =
        hud.ClipW > 1e-3
        && hud.ScreenX >= 0.0
        && hud.ScreenX <= hud.Width
        && hud.ScreenY >= 0.0
        && hud.ScreenY <= hud.Height

    /// Vier Eckwinkel um (x, y).
    let bracket (ctx: CanvasRenderingContext2D) (x: float) (y: float) (size: float) (corner: float) =
        ctx.beginPath ()
        ctx.moveTo (x - size, y - size + corner)
        ctx.lineTo (x - size, y - size)
        ctx.lineTo (x - size + corner, y - size)
        ctx.moveTo (x + size - corner, y - size)
        ctx.lineTo (x + size, y - size)
        ctx.lineTo (x + size, y - size + corner)
        ctx.moveTo (x + size, y + size - corner)
        ctx.lineTo (x + size, y + size)
        ctx.lineTo (x + size - corner, y + size)
        ctx.moveTo (x - size + corner, y + size)
        ctx.lineTo (x - size, y + size)
        ctx.lineTo (x - size, y + size - corner)
        ctx.stroke ()

    /// Gefuelltes Dreieck bei (x, y), Spitze in Richtung (dx, dy) (normalisiert).
    let arrow (ctx: CanvasRenderingContext2D) (x: float) (y: float) (dx: float) (dy: float) (size: float) =
        // Senkrechte zur Pfeilrichtung
        let px = -dy
        let py = dx
        ctx.beginPath ()
        ctx.moveTo (x + dx * size, y + dy * size)
        ctx.lineTo (x - dx * size * 0.6 + px * size * 0.75, y - dy * size * 0.6 + py * size * 0.75)
        ctx.lineTo (x - dx * size * 0.6 - px * size * 0.75, y - dy * size * 0.6 - py * size * 0.75)
        ctx.closePath ()
        ctx.fill ()

    /// Randpunkt und Richtung fuer den zuletzt projizierten Punkt ausserhalb des Bilds;
    /// das Ergebnis steht in den Edge-Feldern.
    let edge (hud: HudState) (aspect: float) =
        let centerX, centerY = hud.Width * 0.5, hud.Height * 0.5
        // Bildschirmrichtung zum Kontakt. Die Clip-Koordinaten VOR der Division
        // durch w zeigen auch fuer Ziele hinter der Kamera in die richtige
        // Richtung; aspect entzerrt die Projektion.
        let mutable sx = hud.ClipX * aspect
        let mutable sy = -hud.ClipY
        let len = sqrt (sx * sx + sy * sy)

        if len > 1e-6 then
            sx <- sx / len
            sy <- sy / len
        else
            // Genau hinter dem Spieler: nach unten zeigen
            sx <- 0.0
            sy <- 1.0

        // Vom Bildmittelpunkt in Pfeilrichtung bis an den (eingerueckten) Rand
        let limitX = centerX - EdgeMargin
        // Nach unten frueher stoppen: dort stehen Statusblock, Radar und Wertung.
        let limitY = if sy > 0.0 then Math.Max(60.0, centerY - 186.0) else centerY - EdgeMargin

        let scale =
            Math.Min(
                (if abs sx > 1e-6 then limitX / abs sx else Double.MaxValue),
                (if abs sy > 1e-6 then limitY / abs sy else Double.MaxValue)
            )

        hud.EdgeX <- centerX + sx * scale
        hud.EdgeY <- centerY + sy * scale
        hud.EdgeDX <- sx
        hud.EdgeDY <- sy

    /// Kurzer Markertext mit dunklem Saum, lesbar vor Sonne, Planet und Explosion.
    let haloText (ctx: CanvasRenderingContext2D) (text: string) (x: float) (y: float) =
        ctx.font <- FontSmall
        ctx.textAlign <- "center"
        ctx.textBaseline <- "middle"
        ctx.lineJoin <- "round"
        ctx.lineWidth <- 3.0
        stroke ctx "rgba(3, 10, 18, 0.88)"
        ctx.strokeText (text, x, y)
        ctx.lineJoin <- "miter"
        ctx.fillText (text, x, y)

    /// Merkt eine Entfernungsangabe vor; flushRanges setzt sie nach Rang.
    /// rank: kleiner ist wichtiger (TargetRank, FriendRank, sonst die Entfernung).
    let queueRange (hud: HudState) (x: float) (y: float) (alt: float) (distance: float) (rank: float) (tag: string) (tint: string) =
        let i = hud.RangeCount
        if i < RangeSlots then
            let range = HudContacts.distanceText distance
            let text = if tag = "" then range else tag + " · " + range
            hud.RangeX.[i] <- x
            hud.RangeY.[i] <- y
            hud.RangeAlt.[i] <- alt
            hud.RangeHalf.[i] <- 4.0 + 3.7 * float text.Length
            hud.RangeRank.[i] <- rank
            hud.RangeText.[i] <- text
            hud.RangeTint.[i] <- tint
            hud.RangeCount <- i + 1

    let private swapRange (hud: HudState) a b =
        if a <> b then
            let x = hud.RangeX.[a]
            let y = hud.RangeY.[a]
            let alt = hud.RangeAlt.[a]
            let half = hud.RangeHalf.[a]
            let rank = hud.RangeRank.[a]
            let text = hud.RangeText.[a]
            let tint = hud.RangeTint.[a]
            hud.RangeX.[a] <- hud.RangeX.[b]
            hud.RangeY.[a] <- hud.RangeY.[b]
            hud.RangeAlt.[a] <- hud.RangeAlt.[b]
            hud.RangeHalf.[a] <- hud.RangeHalf.[b]
            hud.RangeRank.[a] <- hud.RangeRank.[b]
            hud.RangeText.[a] <- hud.RangeText.[b]
            hud.RangeTint.[a] <- hud.RangeTint.[b]
            hud.RangeX.[b] <- x
            hud.RangeY.[b] <- y
            hud.RangeAlt.[b] <- alt
            hud.RangeHalf.[b] <- half
            hud.RangeRank.[b] <- rank
            hud.RangeText.[b] <- text
            hud.RangeTint.[b] <- tint

    /// Ist der Platz (x, y) fuer die Angabe k frei von Visier, Zielrahmen und gesetzten Angaben?
    let private rangeFree (hud: HudState) k placed (x: float) (y: float) =
        let half = hud.RangeHalf.[k]
        let rank = hud.RangeRank.[k]
        let mutable free =
            not hud.SightOn || abs (x - hud.SightX) >= half + 15.0 || abs (y - hud.SightY) >= 23.0
        // Nur Gegner weichen dem Zielrahmen; ein Verbuendeter darf darin stehen.
        if rank >= 0.0 && hud.TargetHalf > 0.0 && abs (x - hud.TargetX) < half + hud.TargetHalf && abs (y - hud.TargetY) < 8.0 + hud.TargetHalf then
            free <- false
        if free && rank <> TargetRank then
            for j in 0 .. placed - 1 do
                if abs (x - hud.RangeX.[j]) < half + hud.RangeHalf.[j] + 3.0 && abs (y - hud.RangeY.[j]) < 15.0 then free <- false
        free

    /// Setzt die gesammelten Entfernungsangaben: das Ziel zuerst, dann die naeheren Gegner.
    /// Ist der Platz unter dem Rahmen belegt, steht die Angabe darueber. Was auch dort das
    /// Visier, den Zielrahmen oder eine gesetzte Angabe ueberdecken wuerde, entfaellt.
    let flushRanges (hud: HudState) =
        let n = hud.RangeCount
        if n > hud.RangePlaced then
            let ctx = hud.Ctx
            let xs, ys, halves, ranks = hud.RangeX, hud.RangeY, hud.RangeHalf, hud.RangeRank
            let mutable placed = hud.RangePlaced
            for k in placed .. n - 1 do
                let mutable best = k
                for j in k + 1 .. n - 1 do
                    if ranks.[j] < ranks.[best] then best <- j
                swapRange hud k best
                let x = xs.[k]
                let half = halves.[k]
                let mutable y = ys.[k]
                let mutable free = rangeFree hud k placed x y
                if not free then
                    let alt = hud.RangeAlt.[k]
                    if rangeFree hud k placed x alt then
                        y <- alt
                        free <- true
                    // Die Angabe des Ziels steht immer.
                    elif ranks.[k] = TargetRank then free <- true
                if free then
                    ys.[k] <- y
                    fill ctx hud.RangeTint.[k]
                    haloText ctx hud.RangeText.[k] x y
                    hud.Reserved.Add(HudLayout.rect (x - half) (y - 8.0) (2.0 * half) 16.0)
                    swapRange hud k placed
                    placed <- placed + 1
            hud.RangePlaced <- placed
            hud.RangeCount <- placed

    let private CapsuleTint = "#ffe9b0"

    /// Eine frei treibende Rettungskapsel: Raute mit Entfernung und den Sekunden, die sie noch zu
    /// orten ist. Außerhalb des Bilds zeigt nur die nächste einen offenen Winkel am Rand.
    let drawCapsule (hud: HudState) (viewProj: Mat4) (viewer: Vec3) (p: Vec3) (left: float) nearest =
        project hud viewProj p.X p.Y p.Z
        let distance = Vec3.distance viewer p
        if onScreen hud then
            queueMarker hud HudContacts.Diamond hud.ScreenX hud.ScreenY (if nearest then 9.0 else 7.0) CapsuleTint 105 false
                ("Kapsel · " + HudContacts.distanceText distance) (if left < 30.0 then sprintf "noch %.0f s" (ceil left) else "")
        elif nearest then
            edge hud (hud.Width / hud.Height)
            // Oben links liegen im Training die Tafeln für Auftrag und Waffen.
            let x, dx, dy = hud.EdgeX, hud.EdgeDX, hud.EdgeDY
            let y = if hud.DuelStatus <> "" && x < 600.0 then max 200.0 hud.EdgeY else hud.EdgeY
            fill hud.Ctx CapsuleTint
            arrow hud.Ctx x y dx dy 10.0
            hud.Reserved.Add(HudLayout.around x y 12.0)
            let ty = y - dy * 21.0
            queueRange hud (x - dx * 74.0) ty (ty + (if dy > 0.0 then -16.0 else 16.0)) distance FriendRank "Kapsel" CapsuleTint

    /// Verbuendeter Kontakt: gruenes Delta mit Name und Entfernung im Beschriftungslayout.
    /// Wichtige Verbuendete ausserhalb des Bilds behalten einen gruenen Randwinkel.
    /// hull 0..1; unter 35 % steht die Huelle als Warnung in der zweiten Zeile.
    let drawFriend (hud: HudState) (viewProj: Mat4) (viewer: Vec3) (p: Vec3) (name: string) (hull: float) priority key quiet =
        project hud viewProj p.X p.Y p.Z
        hud.Friends <- hud.Friends + 1
        let weak = hull < 0.35
        if onScreen hud then
            if quiet then queueMarker hud HudContacts.Delta hud.ScreenX hud.ScreenY 5.0 Green priority true "" ""
            else
                let detail = if weak then "! HÜLLE " + number hud (hull * 100.0) + " %" else ""
                queueMarker hud HudContacts.Delta hud.ScreenX hud.ScreenY 7.0 Green priority false
                    (HudContacts.friendTitle name (Vec3.distance viewer p)) detail
        elif key then
            // Offener Winkel statt des gefuellten Gegnerpfeils; Name und Entfernung bildeinwaerts.
            edge hud (hud.Width / hud.Height)
            let ctx = hud.Ctx
            let x, y, dx, dy = hud.EdgeX, hud.EdgeY, hud.EdgeDX, hud.EdgeDY
            let r = 9.0
            stroke ctx Green
            ctx.lineWidth <- 2.2
            ctx.beginPath ()
            ctx.moveTo (x - dx * r - dy * r * 0.8, y - dy * r + dx * r * 0.8)
            ctx.lineTo (x + dx * r, y + dy * r)
            ctx.lineTo (x - dx * r + dy * r * 0.8, y - dy * r - dx * r * 0.8)
            ctx.stroke ()
            hud.Reserved.Add(HudLayout.around x y (r + 2.0))
            let tag = if weak then "! " + name else name
            let reach = 20.0 + 3.7 * float (tag.Length + 9)
            let ty = y - dy * 21.0
            queueRange hud (x - dx * reach) ty (ty + (if dy > 0.0 then -16.0 else 16.0)) (Vec3.distance viewer p) FriendRank tag Green
