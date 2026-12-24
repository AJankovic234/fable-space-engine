namespace SpaceEngine

/// Lokale Hinterhalte im Handelsflug. Je Sektorbesuch gibt jede Gruppe ihr Versteck
/// nur einmal auf. Auch nach einer Flucht bleibt der Rückweg frei.
[<RequireQualifiedAccess>]
module Marauders =
    type Hideout =
        { Name: string
          Center: Vec3
          Roster: EnemyRole[]
          Berths: Vec3[] }

    // Bits und Index beziehen sich auf die Verstecke des aktuellen Sektors.
    type Log = { Spent: int; Active: int }
    let empty = { Spent = 0; Active = -1 }
    let engaged log = log.Active >= 0
    let engage log index = { Spent = log.Spent ||| (1 <<< index); Active = index }
    let finish log = { log with Active = -1 }

    let private hide name center roles =
        // Oben liegt der Blickfang, die Klammer oder sonst ein Maultier. Die anderen warten tief unter
        // dem Schrott und kommen von dort hoch.
        let bait =
            match Array.tryFindIndex ((=) EnemyRole.Clamp) roles with
            | Some i -> i
            | None -> Array.findIndex ((=) EnemyRole.Mule) roles
        let hidden = [| Vec3(-58., -62., 34.); Vec3(52., -70., -38.) |]
        let mutable next = 0
        let berths =
            Array.init roles.Length (fun i ->
                if i = bait then center + Vec3(18., 42., 20.)
                else
                    next <- next + 1
                    center + hidden.[next - 1])
        { Name = name; Center = center; Roster = roles; Berths = berths }

    let private groups =
        let fast, cargo, tug = EnemyRole.Splinter, EnemyRole.Mule, EnemyRole.Clamp
        let poi i offset roles =
            let site = SectorPoi.sites.[i]
            hide site.Name (site.Position + offset) roles
        // Reihenfolge je Sektor ist Teil des Spielstands. Die Außenband-Fundorte mit
        // eigenen Wachen, die Toranflüge und die Häfen bleiben außerhalb der Jagdgebiete.
        [| [| hide "Stille Schicht" ((SectorFields.planFor 0).Hotspots.[6] + Vec3(-182., -64., 169.)) [| fast; cargo |]
              hide "Bertas Schürze" ((SectorFields.planFor 0).Nests.[3].Center + Vec3(-236., 146., 65.)) [| cargo; fast |] |]
           [| hide "Pfandlager" (OfenSites.store.Site.Position + Vec3(-215., 113., 103.)) [| tug; fast |]
              hide "Flüsterblech" (OfenSites.radio.Site.Position + Vec3(191., -113., 141.)) [| cargo; fast |] |]
           [| hide "Schmugglerwinkel" (EchoLayout.passage + Vec3(231., 117., -102.)) [| fast; tug |]
              hide "Pfandfähre Doppelmarke" (EchoLayout.ferry + Vec3(164., -177., 93.)) [| fast; cargo |] |]
           [| poi 7 (Vec3(-227., 83., -112.)) [| tug; cargo |] |]
           [| poi 9 (Vec3(-204., -131., 106.)) [| fast; cargo; fast |] |]
           [| poi 11 (Vec3(-103., 89., 247.)) [| fast; tug; cargo |] |]
           [| poi 13 (Vec3(134., -178., 127.)) [| cargo; fast |] |]
           [| poi 15 (Vec3(-201., 106., -139.)) [| tug; fast; cargo |] |]
           [| poi 17 (Vec3(148., -64., -226.)) [| cargo; tug; fast |] |]
           [| hide "Ostplate" (NordermuendLayout.ostplate + Vec3(240., 120., -180.)) [| tug; fast; cargo |]
              hide "Westmole" (NordermuendLayout.altona + Vec3(-280., 140., 220.)) [| fast; cargo |] |]
           [| hide "Nordheide" (MuensterwallLayout.rieselfelder + Vec3(420., 180., -460.)) [| tug; fast |]
              hide "Westbruch" (MuensterwallLayout.baumberg + Vec3(-380., 160., 240.)) [| fast; cargo |] |] |]

    let sites sector = groups.[sector]
    let private near (p: Vec3) (site: Hideout) radius =
        Vec3.distanceSq p site.Center <= radius * radius

    /// Erst ein schwaches Arbeitslicht. Etwas Spielraum am Rand verhindert Funk-Spam.
    let lookout sector log previous position =
        let local = sites sector
        let mutable found = -1
        for i in 0 .. local.Length - 1 do
            if (log.Spent &&& (1 <<< i)) = 0 &&
               near position local.[i] (if previous = i then 980. else 840.) then
                found <- i
        found

    /// Wer das Feuer auf die stillen Rümpfe eröffnet, verrät sich schon vor der Falle.
    let triggers (site: Hideout) (player: Ship) =
        near player.Position site 360. ||
        (player.Controls.Fire && near player.Position site 700. &&
         Vec3.dot (Quat.forward player.Rotation) (Vec3.normalize (site.Center - player.Position)) > 0.94)

    let escaped sector log position =
        engaged log && not (near position (sites sector).[log.Active] 1000.)
