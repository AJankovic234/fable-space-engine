namespace SpaceEngine

open System

/// Geführte Flüge im Simulator. Nur die Späher folgen einem Übungskurs.
/// Pilot, Wingman, Vorhalt und Treffer verwenden die normale Gefechtsphysik.
module DuelExercises =
    type Lesson = Maneuvers = 0 | Gunnery = 1 | Wing = 2 | Counter = 3 | Rockets = 4
    type Goal = Boost | Turn | Strafe | Drift | MatchSpeed | Hits | SwitchTarget | Attack | Intercept | Cover | Recall
              | FindAttacker | FaceAttacker | LockOn | MissileHit | Decoy

    type State =
        { Lesson: Lesson
          Goals: Goal[]
          mutable Index: int
          mutable Progress: float
          mutable Heading: Vec3
          mutable InitialHits: int }

    let name = function
        | Lesson.Maneuvers -> "Flugmanöver"
        | Lesson.Gunnery -> "Zielanflug"
        | Lesson.Wing -> "Wingman"
        | Lesson.Counter -> "Konter"
        | _ -> "Raketen"

    let create (world: World) brains lesson =
        world.DamageEnabled <- false
        let goals =
            match lesson with
            | Lesson.Maneuvers ->
                world.Enemies.[0].Alive <- false
                [| Boost; Turn; Strafe; Drift |]
            | Lesson.Counter ->
                // Einstieg unmittelbar nach dem Schildbruch. Die Ablösung bleibt für
                // die ganze Übung bestehen, damit der Pilot in Ruhe reagieren kann.
                let lead, pursuer = world.Enemies.[0], world.Enemies.[1]
                Ship.reset lead (world.Player.Position + Vec3(20.0, 0.0, -135.0)) Quat.identity
                lead.Shield <- 0.0
                lead.ShieldDelay <- infinity
                Ship.reset pursuer (world.Player.Position + Vec3(46.0, 0.0, 205.0)) Quat.identity
                pursuer.Velocity <- world.Player.Velocity
                AI.requestCover world brains 0 Team.Player infinity
                [| FindAttacker; Attack; FaceAttacker |]
            | Lesson.Rockets ->
                // Rechts außerhalb des Suchkegels starten. Die erste Aufschaltung
                // soll erst mit einer bewussten Kurskorrektur beginnen.
                let p, scout = world.Player, world.Enemies.[0]
                p.Velocity <- Vec3.zero
                p.Controls.Throttle <- 0.0
                let offset = Vec3(102.0, 0.0, -310.0)
                Ship.reset scout (p.Position + offset) (Quat.lookRotation (Vec3.zero - offset) Vec3.unitY)
                scout.Velocity <- Vec3.zero
                scout.Controls.Throttle <- 0.0
                [| LockOn; MissileHit; Decoy |]
            | _ ->
                world.Enemies |> Array.iteri (fun i target ->
                    let offset = if i = 0 then Vec3(26.0, 0.0, -235.0) else Vec3(-84.0, 12.0, -270.0)
                    Ship.reset target (world.Player.Position + offset) Quat.identity
                    target.Velocity <- world.Player.Velocity
                    target.Controls.Throttle <- 36.0 / target.CruiseSpeed)
                if lesson = Lesson.Gunnery then [| MatchSpeed; Hits |]
                else [| SwitchTarget; Attack; Intercept; Cover; Recall |]
        { Lesson = lesson; Goals = goals; Index = 0; Progress = 0.0; Heading = Vec3.forward; InitialHits = 0 }

    /// Leichter Slalom für die Vorhaltemarke. Bei zu großem Abstand kehrt der Späher um.
    let flyTargets s (world: World) (brains: AiBrain[]) =
        for i in 0 .. world.Enemies.Length - 1 do
            let target = world.Enemies.[i]
            target.Controls.Brake <- false
            if s.Lesson = Lesson.Counter then
                let delta = world.Player.Position - target.Position
                let distance = Vec3.length delta
                if i = 0 then
                    AI.steerTowards target brains.[i].EvadeDirection 1.0
                    target.Controls.Throttle <- if distance > 350.0 then 0.0 else 1.0
                else
                    let line = Vec3.normalize delta
                    AI.steerTowards target line 1.0
                    let speed = Vec3.dot world.Player.Velocity line + (distance - 170.0) * 0.55
                    target.Controls.Throttle <- min 1.0 (max 0.0 (speed / target.CruiseSpeed))
                    target.Controls.Boost <- distance > 320.0
                    brains.[i].Maneuver <-
                        if distance < 320.0 && Vec3.dot line (Quat.forward world.Player.Rotation) > 0.35 then AiManeuver.Tail
                        else AiManeuver.Standard
            elif s.Lesson = Lesson.Rockets then
                let delta = world.Player.Position - target.Position
                let distance = Vec3.length delta
                let retreat = distance < 240.0 || (distance < 310.0 && brains.[i].Maneuver = AiManeuver.Withdrawal)
                brains.[i].Maneuver <- if retreat then AiManeuver.Withdrawal else AiManeuver.Standard
                AI.steerTowards target (Vec3.normalize delta * (if retreat then -1.0 else 1.0)) 1.0
                target.Controls.Throttle <- if retreat || distance > 380.0 then 1.0 else 0.0
            elif target.Alive then
                let delta = world.Player.Position - target.Position
                let direction =
                    if Vec3.lengthSq delta > 400.0 * 400.0 then Vec3.normalize delta
                    else Vec3(0.26 * cos (0.46 * world.Time), 0.0, -1.0)
                AI.steerTowards target direction 1.0
            if target.Alive then AI.avoidShips world target

    let completed s = s.Index = s.Goals.Length

    let acquiredAttacker s =
        if not (completed s) && s.Goals.[s.Index] = FindAttacker then s.Index <- s.Index + 1

    let update s (world: World) (wing: Wingman.State option) (weapons: DuelWeapons.State) target matched drifting strafing dt =
        let p = world.Player
        let heading = Quat.forward p.Rotation
        let hold active = if active then s.Progress + dt / 0.6 else 0.0
        let turn active angle =
            if active then
                acos (max -1.0 (min 1.0 (Vec3.dot s.Heading heading))) * (180.0 / Math.PI) / angle
            else
                s.Heading <- heading
                0.0
        let order expected = wing |> Option.exists (fun w -> w.Order = expected)
        let doneIf ok = if ok then 1.0 else 0.0
        s.Progress <-
            match s.Goals.[s.Index] with
            | Boost -> hold p.Controls.Boost
            | Turn -> turn (abs (p.Controls.Throttle - DuelFlight.Optimum) < 0.03 && not p.Controls.Boost && not drifting) 60.0
            | Strafe -> hold (strafing && not p.Controls.Brake)
            | Drift -> turn (drifting && Vec3.lengthSq p.Velocity > 25.0) 45.0
            | MatchSpeed -> doneIf matched
            | Hits -> float (world.PlayerLaserHits - s.InitialHits) / 3.0
            | SwitchTarget -> doneIf (target = 1)
            | Attack -> doneIf (order Wingman.Order.Attack && wing.Value.Target = target && (s.Lesson <> Lesson.Counter || target = 1))
            | Intercept -> doneIf (order Wingman.Order.Intercept && wing.Value.Target >= 0 && wing.Value.Target <> target)
            | Cover -> doneIf (order Wingman.Order.Cover)
            | Recall -> doneIf (order Wingman.Order.FormUp)
            | FindAttacker -> 0.0 // Nur die Angreifererfassung zählt, nicht das Durchschalten mit T.
            | FaceAttacker ->
                let line = Vec3.normalize (world.Enemies.[1].Position - p.Position)
                hold (target = 1 && Vec3.dot heading line > 0.96)
            | LockOn -> if weapons.Fired > 0 then 1.0 else weapons.Lock
            | MissileHit -> doneIf (weapons.Hits > 0)
            | Decoy -> doneIf (weapons.Deflected > 0)
        if s.Progress >= 1.0 - 1e-8 then
            s.Index <- s.Index + 1
            s.Progress <- 0.0
            s.Heading <- heading
            s.InitialHits <- world.PlayerLaserHits

    let instruction s =
        if completed s then "Übung geschafft", "Alle Aufgaben erfüllt."
        else
            match s.Goals.[s.Index] with
            | Boost -> "Halte [Shift] für den Nachbrenner.", "Beschleunige, um zu einem Gegner aufzuschließen."
            | Turn -> "[Shift] loslassen, [2] drücken und mit Maus oder WASD wenden.",
                      sprintf "Mit 33 %% Schub drehst du enger.   %d° / 60°" (int (s.Progress * 60.0))
            | Strafe -> "Halte eine Pfeiltaste für die Manöverdüsen.", "So weichst du aus, ohne das Ziel aus dem Visier zu verlieren."
            | Drift -> "Halte [V] und drehe die Nase mit Maus oder WASD.",
                       sprintf "Dein Jäger fliegt auf dem alten Kurs weiter.   %d° / 45°" (int (s.Progress * 45.0))
            | MatchSpeed -> "Drücke [L], um das Tempo des Spähers zu übernehmen.", "Eigener Schub, Boost oder Bremsen lösen die Kopplung."
            | Hits -> sprintf "Ziele auf den kleinen Vorhaltekreis.   Treffer  %d / 3" (int (round (3.0 * s.Progress))),
                      "Wird der Kreis grün, feuere mit Linksklick oder Leertaste."
            | SwitchTarget -> "Wähle Späher 2 mit [T] oder Rechtsklick.", "Der Zielmonitor zeigt dir den markierten Gegner."
            | Attack when s.Lesson = Lesson.Counter -> "[F2] Schick Falke 2 auf Späher 2.", "Mit [B] erfasst du den Angreifer erneut."
            | Attack -> "[F2] Schick Falke 2 auf dein markiertes Ziel.", "Er bleibt am Ziel, auch wenn du ein anderes markierst."
            | Intercept -> "[F3] Lass Falke 2 den anderen Späher abfangen.", "So könnt ihr die Gegner unter euch aufteilen."
            | Cover -> "[F1] Fordere Deckung an.", "Falke 2 sichert dein Heck und bleibt in deiner Nähe."
            | Recall -> "[F4] Ruf Falke 2 in Formation zurück.", "Er bricht den Angriff ab und stellt das Feuer ein."
            | FindAttacker -> "Späher 1 dreht ab. Erfasse seinen Partner mit [B].", "Späher 2 greift von hinten an. [N] wählt nur das nächste Ziel."
            | FaceAttacker when s.Progress > 0.0 -> "Späher 2 im Visier · Kurs halten!", "Jetzt könnt ihr gemeinsam feuern."
            | FaceAttacker -> "Dreh dich zu Späher 2 und halte ihn kurz im Visier.", "Folge dem Zielpfeil. Mit [V] kannst du im Drift wenden."
            | LockOn -> "Dreh zum Späher und halte ihn eine Sekunde im Visier.", "Mit Maus oder WASD zielen. Bis 440 m schließt sich der Zielring."
            | MissileHit -> "Triff den Späher mit einer Lenkrakete [J].", "Nach dem Start verfolgt die Rakete ihr Ziel selbstständig."
            | Decoy -> "Bei roter Raketenwarnung warten, bis JETZT erscheint, dann [1] für Täuschkörper drücken.", "Zu früh geworfen brennt die Fackel aus, und die Rakete schaltet wieder auf."
