namespace SpaceEngine

/// Die fremde Technik des Khar-Vulkath: Chitinpanzer, Plasma-Lanzen und Bio-Reaktor.
/// Reine Regeln ohne Welt, Eingabe oder Darstellung. Zeiten in Spielsekunden.
[<RequireQualifiedAccess>]
module KharSystems =

    // ---------------------------------------------------------------------------------
    //  Adaptiver Panzer
    // ---------------------------------------------------------------------------------

    /// So viel Wirkung verliert eine Waffe an der Hülle mit jedem weiteren Treffer.
    let hardenStep = 0.06

    /// Nach so vielen Treffern ist der Panzer ganz auf die Waffe eingestellt.
    [<Literal>]
    let HardenLayers = 6

    /// Schneller wächst keine neue Schicht nach. Ein Strahl trifft in jedem Physikschritt und
    /// wäre sonst sofort gelernt.
    let hardenPace = 0.1

    /// Ohne Hüllentreffer vergisst der Panzer die Waffe nach dieser Zeit.
    let hardenMemory = 4.0

    type Hide =
        { mutable Cause: ShipBreakup.Cause
          mutable Layers: int
          /// Ab dann kann die nächste Schicht wachsen.
          mutable Next: float
          mutable Until: float }

    let createHide () = { Cause = ShipBreakup.Cause.Impact; Layers = 0; Next = 0.0; Until = 0.0 }

    let reset hide =
        hide.Cause <- ShipBreakup.Cause.Impact
        hide.Layers <- 0
        hide.Next <- 0.0
        hide.Until <- 0.0

    /// Schutz vor der zuletzt gelernten Waffe, 0 bis 0,36.
    let resistance hide now =
        if now < hide.Until then hardenStep * float hide.Layers else 0.0

    /// Anteil des Hüllenschadens, der durchkommt. Der Treffer selbst zählt erst für den
    /// nächsten. Eine andere Waffe beginnt von vorn. Rammstöße haben keine Signatur.
    let admit hide now cause =
        if cause = ShipBreakup.Cause.Impact then 1.0
        else
            let learned = if hide.Cause = cause && now < hide.Until then hide.Layers else 0
            if learned = 0 || now >= hide.Next then
                hide.Layers <- min HardenLayers (learned + 1)
                hide.Next <- now + hardenPace
            hide.Cause <- cause
            hide.Until <- now + hardenMemory
            1.0 - hardenStep * float learned

    // ---------------------------------------------------------------------------------
    //  Plasma-Lanzen
    // ---------------------------------------------------------------------------------

    /// Jede sechste Salve der Partikelwerfer löst beide Lanzen aus.
    [<Literal>]
    let LanceSalvos = 6

    /// Schaden einer Lanze in Bolzen der Partikelwerfer. Ein Viertel davon geht durch Schilde.
    let lanceDamage = 3.5

    /// Ladung 0 bis 1. Bei 1 feuern die Lanzen mit der nächsten Salve.
    let lanceCharge salvos = min 1.0 (float salvos / float (LanceSalvos - 1))

    // ---------------------------------------------------------------------------------
    //  Bio-Reaktor
    // ---------------------------------------------------------------------------------

    /// Der Reaktor verkürzt die Ladepause des Schilds um ein Drittel.
    let reactorDelay = 2.0 / 3.0
