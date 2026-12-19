namespace SpaceEngine

open System

/// Civilian services and AETHER patrols follow local timetables on the saved world clock.
[<RequireQualifiedAccess>]
module Traffic =
    let private v x y z = Vec3(x,y,z)
    let private engine = v 0.0 -0.29 6.45
    let private portLight = v -3.86 0.80 1.9
    let private starboardLight = v 3.86 0.80 1.9

    let launch () =
        let b = MeshBuilder()
        // Port launches are as worn as the rest of the belt: grimy white, faded signal paint, blacked-out glass.
        let steel = MeshColor.rgb 0.095 0.115 0.13
        let ivory = MeshColor.rgb 0.40 0.39 0.345
        let orange = MeshColor.rgb 0.50 0.195 0.04
        let glass = MeshColor.glass 0.035 0.045 0.052 0.08
        let shell x profile color =
            b.Loft(profile |> Array.map (fun (z,w,lo,hi) -> ProceduralMeshes.hullSection x z w lo hi), true, true, color)
        // Pushed-out wheelhouse, short keel and two detachable service containers.
        shell 0.0 [|-7.1,0.9,-0.8,-0.2; -4.3,1.76,-1.1,0.84; 0.3,1.95,-1.2,1.0; 5.2,1.3,-0.9,0.76|] ivory
        shell 0.0 [|-5.6,1.15,0.06,0.32; -3.8,1.49,0.55,1.7; -1.2,1.53,0.72,1.85|] glass
        shell 0.0 [|-3.82,1.5,1.62,1.8; -1.25,1.61,1.60,2.03; -0.7,1.48,0.88,1.8|] ivory
        for side in [-1.0;1.0] do
            let x = side*2.6
            shell x [|-2.8,0.75,-0.57,0.58; -1.8,1.27,-1.0,1.1; 3.8,1.27,-1.0,1.1; 4.8,0.88,-0.72,0.68|] orange
            for z in [-0.85;2.95] do
                shell x [|z,1.31,-1.06,1.17; z+0.32,1.31,-1.06,1.17|] steel
            b.Box(v (side*3.88) 0.06 0.98, v 0.045 0.24 0.92, ivory)
            ProceduralMeshes.beam b (v (side*0.8) 1.02 3.8) (v x 1.18 3.1) 0.16 steel
        let nozzle z r = ProceduralMeshes.ring(10,engine.X,engine.Y,z,r,r)
        b.Loft([|nozzle 3.7 1.32; nozzle 5.4 1.20; nozzle engine.Z 0.91|],true,true,steel)
        b.Loft([|nozzle engine.Z 0.71; nozzle (engine.Z+0.03) 0.69|],false,true,MeshColor.glow 0.26 0.78 1.0 0.97)
        b.Box(portLight, v 0.15 0.19 0.49, MeshColor.glow 1.0 0.03 0.02 1.0)
        b.Box(starboardLight, v 0.15 0.19 0.49, MeshColor.glow 0.06 1.0 0.37 1.0)
        b.Build()

    type Route =
        { Points: Vec3[]
          Tangents: Vec3[]
          Ends: float[]
          Period: float
          Offset: float }

    let private timetable (points: Vec3[]) speed phase =
        let n = points.Length
        let tangents = points |> Array.mapi (fun i p ->
            let a,b = points.[(i+n-1)%n], points.[(i+1)%n]
            Vec3.normalize (b-a) * min (Vec3.distance a p) (Vec3.distance p b))
        let mutable duration = 0.0
        let ends = points |> Array.mapi (fun i p ->
            duration <- duration + Vec3.distance p points.[(i+1)%n] / speed
            duration)
        { Points=points; Tangents=tangents; Ends=ends; Period=duration; Offset=phase*duration }

    let routes (sector: SectorDef) =
        let port = sector.Outpost.Position
        let feeders = sector.Gates |> Array.mapi (fun i gate ->
            let delta = gate.Position - port
            let side = if delta.X < 0.0 then -1.0 else 1.0
            let at x y z = port + v (side*x) (y + float i*13.0) z
            // The Kepler feeder at Helios crosses above the customs cruiser's mast.
            let rise =
                if sector.Id = "slag-refinery" && gate.TargetSectorId = "kepler-yard" then CapitalFlight.crown + 26.0
                else 0.0
            let nearGate = gate.Position - Vec3.normalize delta * (gate.TriggerRadius+12.0) + v 0.0 rise 0.0
            let across = Vec3.normalize (Vec3.cross Vec3.up delta) * 52.0
            let points =
                [| yield at 70.0 6.0 49.0
                   yield at 235.0 36.0 57.0
                   yield nearGate+across
                   yield nearGate+v 0.0 40.0 0.0
                   yield nearGate-across
                   // The return leg from Morgenlicht passes outside Kepler's construction gantry.
                   if sector.Id = "kepler-yard" && gate.TargetSectorId = "morgenlicht-bastion" then
                       yield port + v 218.0 76.0 -262.0
                   yield at 259.0 82.0 105.0
                   yield at 113.0 58.0 182.0 |]
            // Long feeder lines fly faster, so a lap still takes minutes on a kilometre-scale sector.
            let pace = min 2.4 (max 1.0 (Vec3.length delta / 1400.0))
            timetable points ((18.0+float i*2.5)*pace) (0.04+float i*0.37))
        let local =
            [| v -84.0 8.0 63.0; v -147.0 19.0 127.0; v -92.0 51.0 209.0
               v 66.0 48.0 169.0; v 82.0 32.0 70.0; v -28.0 43.0 93.0 |]
            |> Array.map ((+) port)
        Array.append feeders [|timetable local 11.0 0.31|]

    /// Cubic Hermite interpolation with an analytic tangent, including the wrap
    /// through the first stop. No integration or changing a waypoint on a frame.
    let pose (route: Route) time =
        let t = (time + route.Offset) % route.Period
        let i = route.Ends |> Array.findIndex (fun finish -> t < finish)
        let start = if i = 0 then 0.0 else route.Ends.[i-1]
        let u = (t-start) / (route.Ends.[i]-start)
        let u2 = u*u
        let j = (i+1) % route.Points.Length
        let a,b = route.Points.[i], route.Points.[j]
        let m,n = route.Tangents.[i], route.Tangents.[j]
        let position = a + (b-a)*(u2*(3.0-2.0*u)) + m*(u*(1.0-u)*(1.0-u)) + n*(u2*(u-1.0))
        let heading = (b-a)*(6.0*u*(1.0-u)) + m*(3.0*u2-4.0*u+1.0) + n*(3.0*u2-2.0*u)
        position, Quat.lookRotation heading Vec3.up

    type ShipClass =
        | Shuttle = 0 | Tug = 1 | Liner = 2 | Frigate = 3 | Escort = 4 | Registrar = 5
        | Smilodon = 6 | Jaguar = 7 | Panther = 8 | Cougar = 9 | Luchs = 10
        | Gepard = 11 | Serval = 12 | Margay = 13 | Ocelot = 14 | Caracal = 15
        | Palladium = 16 | Osmium = 17 | Wolfram = 18 | Iridium = 19
        | Rhodium = 20 | Niob = 21 | Beryllium = 22 | Tantal = 23
        | Mantis = 24 | Libelle = 25 | Heuschrecke = 26 | Bremse = 27 | Skarabaeus = 28
        | Hornisse = 29 | Wespe = 30 | Zikade = 31 | Moskito = 32 | Termite = 33 | Muecke = 34
        | Phantom = 35 | Mirage = 36 | Spectre = 37 | Nightshade = 38 | Revenant = 39
        | Void = 40 | Wraith = 41 | Eclipse = 42 | Ghost = 43 | Nexus = 44

    type ShipModel =
        { Name: string; Aether: bool; Corsair: bool; Stealth: bool; FleetRole: string; Radius: float; Mesh: unit -> MeshData
          Drives: (Vec3 * float)[]; Lamps: Vec3[] }

    let isFta (model: ShipModel) = not model.Aether && not model.Corsair && not model.Stealth && model.FleetRole <> ""
    let isNox (model: ShipModel) = model.Corsair && model.FleetRole <> ""
    let isStealth (model: ShipModel) = model.Stealth && model.FleetRole <> ""

    /// Offensive Tarnschiffe tragen die Lanze. Aufklärer, Träger und Tarndrohnen
    /// bleiben auf ihre Unterstützungsrollen spezialisiert.
    let carriesArcLance = function
        | ShipClass.Wraith | ShipClass.Void | ShipClass.Nightshade
        | ShipClass.Spectre | ShipClass.Phantom -> true
        | _ -> false
    let private fleetTag model =
        if isStealth model then "TARN"
        elif isNox model then "NOX"
        elif isFta model then "FTA"
        else "AETHER"

    let models =
        let combatant aether corsair stealth name role radius mesh drives lamps =
            { Name=name; Aether=aether; Corsair=corsair; Stealth=stealth; FleetRole=role; Radius=radius; Mesh=mesh; Drives=drives; Lamps=lamps }
        let warship = combatant true false false
        let conversion = combatant false false false
        let raider = combatant false true false
        let shadow = combatant false false true
        [| { Name="Hafenshuttle"; Aether=false; Corsair=false; Stealth=false; FleetRole=""; Radius=7.2; Mesh=launch
             Drives=[|engine,0.85|]; Lamps=[|portLight;starboardLight|] }
           { Name="Bergungsschlepper"; Aether=false; Corsair=false; Stealth=false; FleetRole=""; Radius=18.9; Mesh=CivilTrafficMeshes.tug
             Drives=CivilTrafficMeshes.tugDrives; Lamps=CivilTrafficMeshes.tugLights }
           { Name="Passagierliner"; Aether=false; Corsair=false; Stealth=false; FleetRole=""; Radius=24.1; Mesh=CivilTrafficMeshes.liner
             Drives=CivilTrafficMeshes.linerDrives; Lamps=CivilTrafficMeshes.linerLights }
           { Name="Patrouillenfregatte"; Aether=true; Corsair=false; Stealth=false; FleetRole=""; Radius=41.1; Mesh=AetherTrafficMeshes.frigate
             Drives=AetherTrafficMeshes.frigateDrives
             Lamps=AetherTrafficMeshes.frigateLights }
           { Name="Eskortkorvette"; Aether=true; Corsair=false; Stealth=false; FleetRole=""; Radius=16.9; Mesh=AetherTrafficMeshes.escort
             Drives=AetherTrafficMeshes.escortDrives; Lamps=AetherTrafficMeshes.escortLights }
           { Name="D/AA · Doppel-A"; Aether=false; Corsair=false; Stealth=false; FleetRole=""; Radius=AttendanceMeshes.radius; Mesh=AttendanceMeshes.cruiser
             Drives=AttendanceMeshes.drives; Lamps=AttendanceMeshes.lamps }
           warship "Dreadnought »Smilodon«" "Flottenkommando" 320.7
               AetherFleetMeshes.smilodon AetherFleetMeshes.smilodonDrives AetherFleetMeshes.smilodonLights
           warship "Schnellstart-Träger »Jaguar«" "Jäger- und Drohnenträger" 235.8
               AetherFleetMeshes.jaguar AetherFleetMeshes.jaguarDrives AetherFleetMeshes.jaguarLights
           warship "Schlachtkreuzer »Panther«" "Schwere Artillerie" 157.1
               AetherFleetMeshes.panther AetherFleetMeshes.pantherDrives AetherFleetMeshes.pantherLights
           warship "Belagerungskreuzer »Cougar«" "Raketenbombardement" 113.5
               AetherFleetMeshes.cougar AetherFleetMeshes.cougarDrives AetherFleetMeshes.cougarLights
           warship "Zerstörer »Luchs«" "Geleit und Torpedoangriff" 80.2
               AetherFleetMeshes.luchs AetherFleetMeshes.luchsDrives AetherFleetMeshes.luchsLights
           warship "Aufklärungsfregatte »Gepard«" "Elektronische Kampfführung" 47.1
               AetherFleetMeshes.gepard AetherFleetMeshes.gepardDrives AetherFleetMeshes.gepardLights
           warship "Sturmkorvette »Serval«" "Flankenangriff" 25.3
               AetherFleetMeshes.serval AetherFleetMeshes.servalDrives AetherFleetMeshes.servalLights
           warship "Schwerer Jäger »Margay«" "Schwere Eskorte" 9.1
               AetherWingMeshes.margay AetherWingMeshes.margayDrives AetherWingMeshes.margayLights
           warship "Leichter Jäger »Ocelot«" "Abfangjäger" 6.6
               AetherWingMeshes.ocelot AetherWingMeshes.ocelotDrives AetherWingMeshes.ocelotLights
           warship "Autonome Drohne »Caracal«" "Schwarmangriff" 3.6
               AetherWingMeshes.caracal AetherWingMeshes.caracalDrives AetherWingMeshes.caracalLights
           conversion "Behelfsträger »Palladium«" "Jäger- und Drohnenträger" 147.6
               FtaMeshes.palladium FtaMeshes.palladiumDrives FtaMeshes.palladiumLights
           conversion "Flaggschiff »Osmium«" "Flottenkommando" 162.1
               FtaMeshes.osmium FtaMeshes.osmiumDrives FtaMeshes.osmiumLights
           conversion "Behelfskreuzer »Wolfram«" "Artillerie und Rammbock" 102.7
               FtaMeshes.wolfram FtaMeshes.wolframDrives FtaMeshes.wolframLights
           conversion "Geleitzerstörer »Iridium«" "Geleit und Raketenabwehr" 70.5
               FtaMeshes.iridium FtaMeshes.iridiumDrives FtaMeshes.iridiumLights
           conversion "Patrouillenkorvette »Rhodium«" "Aufklärung und Patrouille" 24.2
               FtaMeshes.rhodium FtaMeshes.rhodiumDrives FtaMeshes.rhodiumLights
           conversion "Schwerer Jäger »Niob«" "Schwere Eskorte" 8.6
               FtaMeshes.niob FtaMeshes.niobDrives FtaMeshes.niobLights
           conversion "Abfangjäger »Beryllium«" "Abfangstaffel" 7.1
               FtaMeshes.beryllium FtaMeshes.berylliumDrives FtaMeshes.berylliumLights
           conversion "Behelfsdrohne »Tantal«" "Minensuche und Reparatur" 2.9
               FtaMeshes.tantal FtaMeshes.tantalDrives FtaMeshes.tantalLights
           raider "Raubkreuzer »Mantis«" "Flottenführung" 109.0
               NoxFleetMeshes.mantis NoxFleetMeshes.mantisDrives NoxFleetMeshes.mantisLights
           raider "Schwarmträger »Libelle«" "Jäger- und Drohnenträger" 87.5
               NoxFleetMeshes.libelle NoxFleetMeshes.libelleDrives NoxFleetMeshes.libelleLights
           raider "Kaperzerstörer »Heuschrecke«" "Schnelle Beutejagd" 64.5
               NoxFleetMeshes.heuschrecke NoxFleetMeshes.heuschreckeDrives NoxFleetMeshes.heuschreckeLights
           raider "Enterkorvette »Bremse«" "Sturm- und Enterangriff" 23.2
               NoxFleetMeshes.bremse NoxFleetMeshes.bremseDrives NoxFleetMeshes.bremseLights
           raider "Kaper-Kanonenboot »Skarabäus«" "Feuerunterstützung" 18.4
               NoxFleetMeshes.skarabaeus NoxFleetMeshes.skarabaeusDrives NoxFleetMeshes.skarabaeusLights
           raider "Leichter Jäger »Hornisse«" "Abfangjäger" 7.9
               NoxWingMeshes.hornisse NoxWingMeshes.hornisseDrives NoxWingMeshes.hornisseLights
           raider "Leichter Jäger »Wespe«" "Leichter Angriffsjäger" 6.6
               NoxWingMeshes.wespe NoxWingMeshes.wespeDrives NoxWingMeshes.wespeLights
           raider "Schwarmjäger »Zikade«" "Späh- und ECM-Jäger" 6.1
               NoxWingMeshes.zikade NoxWingMeshes.zikadeDrives NoxWingMeshes.zikadeLights
           raider "Leichter Jäger »Moskito«" "Schwarm-Abfangjäger" 5.1
               NoxWingMeshes.moskito NoxWingMeshes.moskitoDrives NoxWingMeshes.moskitoLights
           raider "Enterdrohne »Termite«" "Enter- und Schneiddrohne" 3.2
               NoxWingMeshes.termite NoxWingMeshes.termiteDrives NoxWingMeshes.termiteLights
           raider "Sabotagedrohne »Mücke«" "EMP-Sabotage und Spionage" 3.2
               NoxWingMeshes.muecke NoxWingMeshes.mueckeDrives NoxWingMeshes.mueckeLights
           shadow "Tarn-Dreadnought »Phantom«" "Flottenführung, Tarnfeld und schwere Energiewaffen" 174.3
               StealthFleetMeshes.phantom StealthFleetMeshes.phantomDrives StealthFleetMeshes.phantomLights
           shadow "Tarn-Trägerschiff »Mirage«" "Verdeckte Jäger- und Drohnenverlegung" 136.1
               StealthFleetMeshes.mirage StealthFleetMeshes.mirageDrives StealthFleetMeshes.mirageLights
           shadow "Schwerer Schattenkreuzer »Spectre«" "Verdeckter Erstschlag und ECM" 101.2
               StealthFleetMeshes.spectre StealthFleetMeshes.spectreDrives StealthFleetMeshes.spectreLights
           shadow "Tarn-Zerstörer »Nightshade«" "Flottenschutz und Sensor-Verschleierung" 65.3
               StealthFleetMeshes.nightshade StealthFleetMeshes.nightshadeDrives StealthFleetMeshes.nightshadeLights
           shadow "Aufklärungs-Fregatte »Revenant«" "Spionage und elektronische Kampfführung" 48.4
               StealthFleetMeshes.revenant StealthFleetMeshes.revenantDrives StealthFleetMeshes.revenantLights
           shadow "Schatten-Korvette »Void«" "Schnelle Infiltration und Hit-and-Run" 25.3
               StealthFleetMeshes.voidCorvette StealthFleetMeshes.voidDrives StealthFleetMeshes.voidLights
           shadow "Schwerer Tarnjäger »Wraith«" "Abfangen und Eskorte" 9.3
               StealthWingMeshes.wraith StealthWingMeshes.wraithDrives StealthWingMeshes.wraithLights
           shadow "Leichter Tarnjäger »Eclipse«" "Aufklärung und Schwarm-Tarnung" 8.1
               StealthWingMeshes.eclipse StealthWingMeshes.eclipseDrives StealthWingMeshes.eclipseLights
           shadow "Spähjäger »Ghost«" "Zielerfassung und verdeckte Aufklärung" 7.3
               StealthWingMeshes.ghost StealthWingMeshes.ghostDrives StealthWingMeshes.ghostLights
           shadow "Autonome Tarndrohne »Nexus«" "Unsichtbare Sensornetze und Sabotage" 3.0
               StealthWingMeshes.nexus StealthWingMeshes.nexusDrives StealthWingMeshes.nexusLights |]

    /// Callsign and Duty name a single ship on the contact marker; empty means the model's generic name.
    type Flight = { Class: ShipClass; Lane: Route; WingOffset: Vec3; Callsign: string; Duty: string }

    /// An ore run from the port down under the dock traffic, out to the rim of an ore nest
    /// and back on a deeper return track that stays clear of the port's work machinery.
    /// The ships turn at the nest edge to load ore. `drop` lowers the return leg near the
    /// port further where a work site sits below the default track; `rise` lifts the whole
    /// run where a work site sits right under the track, so the ship works its target from above.
    let private oreRunAt drop rise (port: Vec3) (nest: Vec3) speed phase =
        let reach = nest - port
        let dir = Vec3.normalize reach
        let side = Vec3.normalize (Vec3.cross dir Vec3.up)
        let length = Vec3.length reach
        let at d s y = port + dir*d + side*s + Vec3.up*(y+rise)
        let rim = length - 190.0
        timetable [| at 170.0 45.0 -90.0; at (length*0.5) 60.0 -50.0; at (rim-60.0) 45.0 (reach.Y-20.0)
                     at rim 0.0 (reach.Y-10.0); at (rim-60.0) -40.0 (reach.Y-40.0); at (length*0.5) -35.0 (-120.0-drop)
                     at 170.0 -25.0 (-165.0-drop); at 110.0 15.0 (-140.0-drop*0.5) |] speed phase

    let private oreRun port nest speed phase = oreRunAt 0.0 0.0 port nest speed phase

    /// A long-haul ore run to a nest kilometres out in any direction, including steeply above
    /// or below the port. Offsets are measured across the line of flight instead of along world up.
    let private oreHaul (port: Vec3) (nest: Vec3) speed phase =
        let reach = nest - port
        let dir = Vec3.normalize reach
        let side = Vec3.normalize (Vec3.cross dir (if abs dir.Y > 0.85 then Vec3.unitX else Vec3.up))
        let lift = Vec3.cross side dir
        let length = Vec3.length reach
        let at d s y = port + dir*d + side*s + lift*y
        let rim = length - 190.0
        timetable [| at 170.0 45.0 -90.0; at (length*0.5) 60.0 -50.0; at (rim-60.0) 45.0 -20.0
                     at rim 0.0 -10.0; at (rim-60.0) -40.0 -40.0; at (length*0.5) -35.0 -120.0
                     at 170.0 -25.0 -165.0; at 110.0 15.0 -140.0 |] speed phase

    /// Callsign and duty of each regular flight, in manifest order: the gate shuttles in
    /// gate order, the dock launch, the tug, the liner, the patrol and any local extras.
    let private callsigns sectorId =
        match sectorId with
        | "outer-belt" ->
            [| "Pendel »Rußkehle«", "Schichtpendel · Kestrel ⇄ Helios-IV"
               "Postbarkasse »Flaschenpost«", "Post und Ersatzteile · Kestrel ⇄ Drift-9"
               "Hafenbarkasse »Steiger«", "Dockdienst · Depot Kestrel"
               "Bergungsschlepper »Grubenhunt«", "Bergt Bruchstücke am Depot"
               "Liner »Sankt Barbara«", "Schichtwechsel · Linie Helios"
               "AETHER AUDIT-04", "AETHER · Kennungsstreife"
               "Erzschlepper »Graue Liese«", "Erzzug · Kestrel-Ader ⇄ Depot"
               "Erzschlepper »Lange Grete«", "Erzzug · Haldenkamm ⇄ Depot"
               "Erzschlepper »Hohe Hanne«", "Erzzug · Firstenstock ⇄ Depot"
               "Schwerschlepper »Dicke Lippe«", "Schwerzug · Bertas Schürze ⇄ Depot"
               "Bergungstender »Kehraus«", "Wrackdienst · Stille Schicht ⇄ Zeche Null"
               "Vermesser »Lot und Lage«", "Vermessung · Alte Hoffnung ⇄ Grubenlampe ⇄ Letzte Schicht"
               "AETHER AUDIT-07", "AETHER · Gürtelstreife" |]
        | "slag-refinery" ->
            // The same shift shuttle flies the Kestrel line on both ends.
            [| "Pendel »Rußkehle«", "Schichtpendel · Helios-IV ⇄ Kestrel"
               "Brammenfrachter »Gasometer«", "Stahlbrammen · Helios-IV ⇄ Kepler-07"
               "Zellenpendel »Kalter Kaffee«", "Kühlzellen · Raureif ⇄ Helios-IV"
               "Werksbarkasse »Henkelmann«", "Schichtbrote und Ersatzfilter · Hütte"
               "Schlackeschlepper »Abstich«", "Zieht Schlackekuchen vom Ofen"
               "AETHER CLAIM-11", "AETHER · Quotenaufsicht Helios"
               "AETHER CLAIM-14", "AETHER · Begleitschutz"
               "Schlackezug »Glutkuchen«", "Kippt Glut · Hütte ⇄ Schlackenzunge"
               "Erzzug »Kühle Blonde«", "Erzzug · Kühlhalde ⇄ Hütte" |]
        | "frontier-drift" ->
            // The Kestrel post launch is the same ship as on the Gütsel side.
            [| "Postbarkasse »Flaschenpost«", "Post und Ersatzteile · Drift-9 ⇄ Kestrel"
               "Datenkurier »Bandsalat«", "NavData und Archivbänder · Drift-9 ⇄ Theta"
               "Teilependel »Zweite Hand«", "Gebrauchtteile · Drift-9 ⇄ Kepler-07"
               "Bergungspendel »Strandgut«", "Bergegut · Letzte Leine ⇄ Drift-9"
               "Hafenbarkasse »Ohne Fragen«", "Liegeplatzdienst · Freihafen Drift-9"
               "Liner »Hansekogge«", "Fernlinie ohne Kennungsprüfung"
               "Bojenwart »Nachhall«", "Bojendienst · Stimmennest ⇄ Freihafen"
               "Schürfkutter »Eselsohr«", "Erzzug · Schürfergrab ⇄ Freihafen" |]
        | "kepler-yard" ->
            // Helios and Drift-9 shuttles are the same ships that fly those lines from the other side.
            [| "Brammenfrachter »Gasometer«", "Stahlbrammen · Kepler-07 ⇄ Helios-IV"
               "Teilependel »Zweite Hand«", "Gebrauchtteile · Kepler-07 ⇄ Drift-9"
               "Lieferpendel »Vorkasse«", "Neubauteile für Morgenlicht · nur gegen Platin-Kennung"
               "Werftbarkasse »Nietenzähler«", "Dockdienst · Helling und Kai Ost"
               "Werftschlepper »Zebra«", "Schleppt Rumpfsegmente zur Helling"
               "Liner »Rheinorange«", "Werkslinie · Schichtwechsel der Werft"
               "AETHER UNDERWRITER-04", "AETHER · Schleusenaufsicht Werft"
               "Schleppverband »Langer Kerl«", "Rumpfsegment · Kai Ost ⇄ Rumpf Jahrnull"
               "Montageschlepper »Nietenlotte«", "Spanten · Kai Ost ⇄ Kiellegung 0412" |]
        | "aether-relay" ->
            [| "Datenkurier »Bandsalat«", "NavData und Archivbänder · Theta ⇄ Drift-9"
               "Registerpendel »Schreibschutz«", "Versiegelte Akten für Morgenlicht"
               "Kühlpendel »Gänsehaut«", "Kühlmittel für die Bandkammern · Raureif ⇄ Theta"
               "Relaisbarkasse »Rückkopplung«", "Dockdienst · Relais Theta"
               "Liner »Ruhrkurve«", "Forscherlinie · Schichtwechsel im Relais"
               "AETHER CENSOR-01", "AETHER · Frequenzaufsicht"
               "AETHER CENSOR-02", "AETHER · Begleitschutz"
               "Messfähre »Planetarium«", "Eicht die Schüsseln · Relais ⇄ Antennenwald"
               "Bandkurier »Tief im Westen«", "Holt Bänder · Relais ⇄ Bermudadreieck" |]
        | "morgenlicht-bastion" ->
            // The Kepler and Theta shuttles are the same ships as on the far side of those gates.
            [| "Lieferpendel »Vorkasse«", "Neubauteile aus Kepler-07 · nur gegen Platin-Kennung"
               "Registerpendel »Schreibschutz«", "Versiegelte Akten aus Theta"
               "Gefangenenfähre »Bewährung«", "Sperrkorridor · Letzte Leine ⇄ Bastion"
               "Bastionsbarkasse »Jawohl«", "Dockdienst · nur mit Platin-Kennung"
               "Liner »Warm-Sleeve«", "Orbital-Linie · Platin-Kennungen erste Klasse"
               "AETHER GRACE-07", "AETHER · Sperrzonenstreife"
               "AETHER GRACE-08", "AETHER · Flankenschutz backbord"
               "AETHER GRACE-09", "AETHER · Flankenschutz steuerbord"
               "Erzzug »Zehnter«", "Abgabe · Wallader ⇄ Bastion"
               "Munitionsleichter »Nachschub«", "Munition · Bastion ⇄ Plattform Herrschaftszeiten" |]
        | "kaltstrom" ->
            // The Helios and Theta shuttles are the same ships as on the far side of those gates.
            [| "Zellenpendel »Kalter Kaffee«", "Kühlzellen · Raureif ⇄ Helios-IV"
               "Kühlpendel »Gänsehaut«", "Kühlmittel · Raureif ⇄ Theta"
               "Nebelpendel »Frostbeule«", "Kryo-Erz · Raureif ⇄ Graue Wacht"
               "Destillenbarkasse »Waffeltüte«", "Dockdienst · Destille Raureif"
               "Eisschlepper »Grubenkälte«", "Schleppt Eisblöcke zur Destille"
               "AETHER LEDGER-06", "AETHER · Zellenzählung"
               "Eisernter »Spaghettieis«", "Eisernte · Reifnest ⇄ Destille"
               "Eisernter »Stracciatella«", "Eisernte · Glasbruch ⇄ Destille" |]
        | "wracksaum" ->
            // The Drift-9 and Morgenlicht shuttles are the same ships as on the far side of those gates.
            [| "Bergungspendel »Strandgut«", "Bergegut · Letzte Leine ⇄ Drift-9"
               "Gefangenenfähre »Bewährung«", "Sperrkorridor · Letzte Leine ⇄ Bastion"
               "Zollpendel »Pöhler«", "Plasmakerne zur Verzollung · Letzte Leine ⇄ Graue Wacht"
               "Dockbarkasse »Borsigplatz«", "Dockdienst · Schlepperdock Letzte Leine"
               "Schlepper »Gelbe Wand«", "Zieht Wrackteile zur Netzwinde"
               "Bergungsschlepper »Phoenix«", "Bergung · Lange Leine ⇄ Schlepperdock"
               "Erzschlepper »U-Turm«", "Erzzug · Konvoierz ⇄ Schlepperdock" |]
        | "schleierpass" ->
            // The Raureif and Letzte Leine shuttles are the same ships as on the far side of those gates.
            [| "Nebelpendel »Frostbeule«", "Kryo-Erz · Graue Wacht ⇄ Raureif"
               "Zollpendel »Pöhler«", "Plasmakerne zur Verzollung · Letzte Leine ⇄ Graue Wacht"
               "Lotsenbarkasse »Wackelpudding«", "Lotsendienst · Baken eins bis sechs"
               "Bakenschlepper »Leineweber«", "Setzt Baken nach · Zollfeuer ⇄ Bakenreihen"
               "Bakenwart »Kein Anschluss«", "Bakendienst · Zollfeuer ⇄ Sparrenburger Reihe"
               "Erzschlepper »Arminia«", "Erzzug · Zollschatten ⇄ Zollfeuer" |]
        | _ -> [||]

    let private schedules (sector: SectorDef) =
        let port = sector.Outpost.Position
        let flight kind lane offset = { Class=kind; Lane=lane; WingOffset=offset; Callsign=""; Duty="" }
        let single kind lane = flight kind lane Vec3.zero
        let local points speed phase = timetable (points |> Array.map ((+) port)) speed phase
        let tugLane () =
            local [|v -110.0 -38.0 166.0; v -215.0 -52.0 90.0; v -295.0 -64.0 -40.0
                    v -200.0 -69.0 -40.0; v -108.0 -62.0 22.0; v -80.0 -44.0 96.0|] 12.5 0.02
        let linerLane () =
            // An express bypass above the shuttle feeders, turning back short of the first gate.
            let gate = sector.Gates.[0].Position
            let delta = gate-port
            let along = Vec3.normalize (v delta.X 0.0 delta.Z)
            let across = Vec3.cross along Vec3.up
            let length = sqrt (delta.X*delta.X + delta.Z*delta.Z)
            let at d x y = along*d + across*x + Vec3.up*y
            local [|at -55.0 88.0 151.0; at 80.0 138.0 161.0; at (length*0.66) 98.0 175.0
                    at (length*0.78) 8.0 177.0; at (length*0.65) -100.0 188.0
                    at 55.0 -128.0 173.0; at -98.0 -40.0 159.0|] 26.0 0.05
        let patrolLane () =
            local [|v -175.0 256.0 274.0; v -385.0 276.0 45.0; v -297.0 293.0 -223.0
                    v 35.0 310.0 -354.0; v 351.0 287.0 -182.0; v 308.0 264.0 101.0
                    v 95.0 246.0 295.0|] 32.0 0.015
        [| for lane in routes sector do yield single ShipClass.Shuttle lane
           match sector.Outpost.Kind with
           | MiningDepot | Refinery | OrbitalYard -> yield single ShipClass.Tug (tugLane ())
           | _ -> ()
           match sector.Id with
           | "outer-belt" | "frontier-drift" | "kepler-yard" | "aether-relay" | "morgenlicht-bastion" ->
               yield single ShipClass.Liner (linerLane ())
           | "schleierpass" -> yield single ShipClass.Tug (tugLane ())
           | _ -> ()
           match sector.Id with
           | "morgenlicht-bastion" | "aether-relay" | "slag-refinery" ->
               let patrol = patrolLane ()
               yield single ShipClass.Frigate patrol
               yield flight ShipClass.Escort patrol (v -64.0 8.0 66.0)
               if sector.Id = "morgenlicht-bastion" then
                   yield flight ShipClass.Escort patrol (v 64.0 8.0 66.0)
           | "outer-belt" | "kepler-yard" | "kaltstrom" ->
               yield single ShipClass.Escort (patrolLane ())
           | _ -> ()
           // Gütsel: ore tugs between the depot and its three nests, kilometres out (SectorFields: Kestrel-Ader, Haldenkamm, Firstenstock).
           if sector.Id = "outer-belt" then
               yield single ShipClass.Tug (oreHaul port (v -2040.0 724.0 380.0) 34.0 0.12)
               yield single ShipClass.Tug (oreHaul port (v 1960.0 -876.0 1380.0) 32.0 0.61)
               yield single ShipClass.Tug (oreHaul port (v 560.0 2424.0 -1020.0) 30.0 0.37)
               // Long-distance traffic keeps the space between the sites alive: a heavy ore train
               // to the far nest at Dicke Berta, a salvage tender between the wreck sites, a survey
               // launch on a high tour of the landmarks and a patrol circling in the belt plane.
               yield single ShipClass.Tug (oreHaul port (v -4190.0 -146.0 2280.0) 44.0 0.83)
               yield single ShipClass.Tug
                   (timetable [| v 780.0 -1100.0 -5050.0; v 700.0 -640.0 -3700.0; v 2300.0 -1500.0 -3200.0
                                 v 3900.0 -2250.0 -2500.0; v 3300.0 -2300.0 -4300.0 |] 40.0 0.21)
               yield single ShipClass.Shuttle
                   (timetable [| v -420.0 2180.0 420.0; v 420.0 2700.0 -760.0; v 2500.0 3400.0 600.0
                                 v 3660.0 3460.0 1560.0; v 3080.0 240.0 380.0; v 900.0 620.0 2300.0
                                 v -560.0 640.0 2560.0 |] 55.0 0.48)
               yield single ShipClass.Escort
                   (timetable [| for k in 0 .. 7 do
                                     let a = float k * Math.PI / 4.0
                                     // Tilted like the belt, well outside the nests and inside the outer ring.
                                     yield port + v (cos a * 3900.0) (sin a * 1350.0 + cos a * 500.0) (sin a * 3900.0) |] 48.0 0.66)
           // Ofenhausen: a slag train to the slag tongue and an ore train from the cooling heap.
           if sector.Id = "slag-refinery" then
               yield single ShipClass.Tug (oreRun port (v -800.0 -40.0 260.0) 12.0 0.27)
               yield single ShipClass.Tug (oreRun port (v 420.0 -20.0 -180.0) 13.5 0.74)
           // Echo Wesel: the buoy keeper and a prospector cutter work the two drift nests.
           if sector.Id = "frontier-drift" then
               // Both return legs dive under the free sick bay below the port.
               yield single ShipClass.Tug (oreRunAt 45.0 0.0 port (v -560.0 20.0 -480.0) 12.5 0.43)
               yield single ShipClass.Tug (oreRunAt 30.0 0.0 port (v 120.0 -60.0 120.0) 13.0 0.88)
           // Docksburg: two tows haul hull parts out to the slipways (SectorFields hotspots).
           if sector.Id = "kepler-yard" then
               yield single ShipClass.Tug (oreRun port (v 0.0 -40.0 60.0) 10.5 0.19)
               yield single ShipClass.Tug (oreRun port (v -650.0 30.0 -650.0) 11.0 0.66)
           // Bochummen: a survey ferry to the antenna field and a tape courier to the barrier buoys.
           if sector.Id = "aether-relay" then
               yield single ShipClass.Shuttle (oreRun port (v 100.0 -30.0 -100.0) 15.0 0.35)
               // The courier flies its whole run above the far direction finder, which sits right below it.
               yield single ShipClass.Shuttle (oreRunAt -50.0 120.0 port (v -750.0 40.0 -500.0) 16.0 0.81)
           // Herrfort: the tithe ore train to the rampart vein and an ammunition lighter to the north platform.
           if sector.Id = "morgenlicht-bastion" then
               yield single ShipClass.Tug (oreRun port (v -760.0 0.0 -560.0) 12.0 0.52)
               yield single ShipClass.Shuttle (oreRun port (v 500.0 -30.0 -1000.0) 15.0 0.09)
           // Eissen: two ice harvesters work the frost nest and the glass break.
           if sector.Id = "kaltstrom" then
               yield single ShipClass.Tug (oreRun port (v -520.0 0.0 -420.0) 12.0 0.28)
               yield single ShipClass.Tug (oreRun port (v -150.0 -40.0 120.0) 12.5 0.71)
           // Dortmond: a salvage tug cuts up the Lange Leine, an ore tug works the convoy ore.
           if sector.Id = "wracksaum" then
               yield single ShipClass.Tug (oreRun port (v -300.0 -20.0 80.0) 11.5 0.33)
               yield single ShipClass.Tug (oreRun port (v -620.0 -30.0 -850.0) 12.5 0.76)
           // Bielefehlt: a beacon tender checks the Sparrenburg row, an ore tug works the toll shadow.
           if sector.Id = "schleierpass" then
               yield single ShipClass.Shuttle (oreRun port (v -600.0 -20.0 -700.0) 13.0 0.24)
               yield single ShipClass.Tug (oreRun port (v 350.0 -80.0 -950.0) 12.0 0.68) |]
        |> Array.mapi (fun i flight ->
            match Array.tryItem i (callsigns sector.Id) with
            | Some (callsign, duty) -> { flight with Callsign=callsign; Duty=duty }
            | None -> flight)

    // The squadron runs below the high patrol and boarding corridor. Wing offsets
    // stay in the lead ship's frame, including through the turn at the dock.
    let private deployment (sector: SectorDef) =
        // A tight change of heading would swing the inside escort backwards.
        // Broad turns keep the complete squadron moving forward.
        let orbit radius depth =
            Array.init 12 (fun i ->
                let a = float (i-1)*Math.PI/6.
                v (sin a*radius) -depth (cos a*radius))
        let formation unitName points speed lead wings =
            let lane = timetable (Array.map ((+) sector.Outpost.Position) points) speed 0.
            let tag = fleetTag models.[int lead]
            (lead, Vec3.zero) :: wings
            |> List.mapi (fun i (kind,offset) ->
                { Class=kind; Lane=lane; WingOffset=offset
                  Callsign=sprintf "%s %s-%02d" tag unitName (i+1)
                  Duty=models.[int kind].FleetRole })
            |> List.toArray
        let corsairOrbit =
            match sector.Id with
            | "frontier-drift" ->
                formation "KAPER" (orbit 420. 750.) 25. ShipClass.Heuschrecke
                    [ ShipClass.Bremse,v -125. 16. 95.; ShipClass.Skarabaeus,v 125. 16. 95.
                      ShipClass.Zikade,v -95. -12. -105.; ShipClass.Zikade,v 95. -12. -105.
                      ShipClass.Termite,v 0. -28. -115.
                      ShipClass.Muecke,v -115. 24. -15.; ShipClass.Muecke,v 115. 24. -15. ]
            | "wracksaum" ->
                formation "SCHWARM" (orbit 470. 760.) 19. ShipClass.Libelle
                    [ for s in [-1.;1.] do
                          yield ShipClass.Wespe,v (s*135.) 18. -110.
                          yield ShipClass.Moskito,v (s*155.) -14. 95.
                          yield ShipClass.Termite,v (s*115.) -22. -30.
                          yield ShipClass.Muecke,v (s*130.) 26. 20. ]
            | "schleierpass" ->
                formation "STACHEL" (orbit 460. -340.) 20. ShipClass.Mantis
                    [ ShipClass.Heuschrecke,v -210. 34. 195.
                      ShipClass.Bremse,v 190. 22. 145.; ShipClass.Skarabaeus,v 170. -26. -135.
                      ShipClass.Hornisse,v -135. -18. -155.; ShipClass.Hornisse,v -95. -24. -180. ]
            | _ -> [||]
        let fleetOrbit =
            match sector.Id with
            | "outer-belt" ->
                // Climb over Seilwinde Vier, keeping the inner Ocelot clear of the buoy line.
                let pass = [|v 32. -66. 98.;v 65. -76. 406.;v 358. 38. 108.;v 316. -284. -210.
                             v 0. -302. -330.;v -325. -252. -172.;v -320. -240. 420.|]
                formation "KLAUE" pass 41. ShipClass.Serval
                    [ ShipClass.Ocelot,v -28. 5. 33.; ShipClass.Ocelot,v 28. 5. 33. ]
            | "slag-refinery" ->
                formation "AMBOSS" (orbit 420. 385.) 22. ShipClass.Panther
                    [ ShipClass.Luchs,v -184. 27. 168.; ShipClass.Luchs,v 184. 27. 168. ]
            | "kepler-yard" ->
                formation "SPRUNG" (orbit 485. 454.) 24. ShipClass.Jaguar
                    [ for side in [-1.;1.] do
                          yield ShipClass.Margay,v (side*150.) 32. 205.
                          yield ShipClass.Ocelot,v (side*102.) 21. -232.
                          yield ShipClass.Caracal,v (side*233.) 12. -80.
                          yield ShipClass.Caracal,v (side*253.) 19. -56. ]
            | "aether-relay" ->
                formation "ECHO" (orbit 350. 286.) 35. ShipClass.Gepard
                    [ ShipClass.Caracal,v -38. -6. -49.; ShipClass.Caracal,v 38. -6. -49.
                      ShipClass.Serval,v 0. 18. 86. ]
            | "morgenlicht-bastion" ->
                formation "KRONE" (orbit 555. 526.) 18. ShipClass.Smilodon
                    [ ShipClass.Panther,v -355. 48. 348.; ShipClass.Cougar,v 325. 35. 306.
                      ShipClass.Margay,v -112. -24. -329.; ShipClass.Margay,v 112. -24. -329. ]
            | "frontier-drift" ->
                formation "KOMPASS" (orbit 446. 425.) 21. ShipClass.Osmium
                    [ ShipClass.Iridium,v -202. 19. 158.; ShipClass.Rhodium,v 161. 38. 121.
                      ShipClass.Niob,v -88. -20. -162.; ShipClass.Niob,v 88. -20. -162. ]
            | "kaltstrom" ->
                formation "FUNKE" (orbit 380. 359.) 23. ShipClass.Wolfram
                    [ ShipClass.Iridium,v 143. 22. 122.
                      ShipClass.Tantal,v -109. 8. -34.; ShipClass.Tantal,v -128. 3. -12. ]
            | "wracksaum" ->
                formation "BERGUNG" (orbit 432. 418.) 20. ShipClass.Palladium
                    [ for s in [-1.;1.] do
                          yield ShipClass.Niob,v (s*115.) 20. 121.
                          yield ShipClass.Beryllium,v (s*89.) 11. -143.
                          yield ShipClass.Tantal,v (s*158.) -10. -18. ]
            | "schleierpass" ->
                formation "LOTSE" (orbit 340. 335.) 38. ShipClass.Rhodium
                    [ ShipClass.Beryllium,v -38. 7. 36.; ShipClass.Beryllium,v 38. 7. 36.
                      ShipClass.Tantal,v 0. -11. -43. ]
            | _ -> [||]
        let stealthOrbit =
            match sector.Id with
            | "kaltstrom" ->
                formation "SCHATTEN" (orbit 580. 860.) 19. ShipClass.Phantom
                    [ ShipClass.Spectre,v -360. 45. 290.
                      ShipClass.Nightshade,v 340. -25. 260.
                      ShipClass.Wraith,v -210. 30. -260.; ShipClass.Wraith,v 210. 30. -260.
                      ShipClass.Ghost,v -110. -35. -310.; ShipClass.Ghost,v 110. -35. -310. ]
            | "aether-relay" ->
                formation "SCHLEIER" (orbit 540. 760.) 20. ShipClass.Mirage
                    [ ShipClass.Revenant,v -290. 35. 210.
                      ShipClass.Void,v 270. -20. 180.
                      ShipClass.Eclipse,v -210. -28. -180.; ShipClass.Eclipse,v 210. -28. -180.
                      ShipClass.Nexus,v -130. 32. -240.; ShipClass.Nexus,v 130. 32. -240. ]
            | "schleierpass" ->
                formation "GEIST" (orbit 500. 780.) 23. ShipClass.Spectre
                    [ ShipClass.Nightshade,v -260. 30. 210.
                      ShipClass.Revenant,v 250. -20. 190.
                      ShipClass.Void,v -185. -35. -195.
                      ShipClass.Wraith,v 180. 28. -185.
                      ShipClass.Eclipse,v -145. 42. -245.
                      ShipClass.Ghost,v 145. -38. -235.
                      ShipClass.Nexus,v -85. -26. 260.; ShipClass.Nexus,v 85. -26. 260. ]
            | _ -> [||]
        Array.concat [| fleetOrbit; corsairOrbit; stealthOrbit |]

    let manifests = Universe.sectors |> Array.map (fun sector -> Array.append (schedules sector) (deployment sector))
    let private encounterClass = function
        | Seizure.Liner -> ShipClass.Liner
        | Seizure.Frigate -> ShipClass.Frigate
        | Seizure.Corvette -> ShipClass.Escort

    let private rosterLimits = manifests |> Array.mapi (fun i flights ->
        let regular = flights |> Array.map (fun f -> f.Class)
        [| yield! regular
           if Seizure.sites.[i].IsSome then yield! Array.map encounterClass Seizure.roles
           if Array.contains i Attendance.sectors then yield ShipClass.Registrar |])

    let capacity = rosterLimits |> Array.map Array.length |> Array.max
    let driveCapacity =
        rosterLimits |> Array.map (Array.sumBy (fun kind -> models.[int kind].Drives.Length)) |> Array.max
    let lampCapacity = driveCapacity + 2*capacity + 1

    let shipPose flight time =
        let p,q = pose flight.Lane time
        if flight.WingOffset = Vec3.zero then p,q
        else p + Quat.rotateVec3 q flight.WingOffset,q

    // Sample each swept hull only when its sector is first populated. Half a
    // second of travel fits within the extra clearance on either side of a sample.
    let private clearances = manifests |> Array.mapi (fun sector flights -> lazy (
        let regular = flights |> Array.map (fun flight ->
            let count = int (ceil (flight.Lane.Period*2.0))
            let points = Array.init count (fun i -> fst (shipPose flight (float i*flight.Lane.Period/float count)))
            models.[int flight.Class].Radius + 17.0, points)
        match Seizure.sites.[sector] with
        | None -> regular
        | Some site ->
            let crossing = Seizure.roles |> Array.map (fun role ->
                let points = [| for i in 0..int (Seizure.period*4.) do
                                    match Seizure.actor site (float i*0.25) role with
                                    | Some actor -> yield actor.Position
                                    | None -> () |]
                let scale = if role = Seizure.Liner then Seizure.linerScale else 1.0
                models.[int (encounterClass role)].Radius * scale + 22.0, points)
            Array.append regular crossing))

    let inShippingLane sector point rockRadius =
        clearances.[sector].Value |> Array.exists (fun (radius,points) ->
            let clearance = radius + rockRadius
            points |> Array.exists (fun p -> Vec3.distanceSq point p <= clearance*clearance))
        || Attendance.inLane sector point rockRadius

    type Contact =
        { Class: ShipClass; Position: Vec3; Rotation: Quat; Scale: float; Thrust: float
          Name: string; Detail: string; Claimed: bool; Broadcast: bool }

    type Fleet =
        { Hulls: InstanceBatch[]; Bridge: InstanceBatch; Optic: InstanceBatch
          Scan: InstanceBatch; Contacts: Contact option[] }

    let private scanTrace () =
        let b = MeshBuilder()
        let phosphor = MeshColor.glow 0.26 0.58 0.46 1.0
        for i in 0..12 do
            let z = -(0.035 + 0.076*float i)
            b.Box(v 0. 0. z, v 0.25 0.25 0.014, phosphor)
        b.Build()

    let private bridgeMesh () =
        let b = MeshBuilder()
        let ring z r = ProceduralMeshes.ring(8,0.,0.,z,r,r)
        let dark = MeshColor.rubber 0.06 0.07 0.075
        let rim = MeshColor.metal 0.48 0.43 0.33
        b.Loft([|ring 0. 0.83;ring 1. 0.83|],true,true,dark)
        for i in 0..8 do
            let z = float i / 8.
            b.Loft([|ring (max 0. (z-0.014)) 1.;ring (min 1. (z+0.014)) 1.|],false,false,rim)
        b.Box(v 0. 0.84 0.5,v 0.17 0.10 0.5,MeshColor.glow 1.0 0.28 0.06 0.75)
        b.Build()

    let create renderer =
        let hulls = models |> Array.mapi (fun i model ->
            let count = rosterLimits |> Array.map (Array.sumBy (fun kind -> if int kind = i then 1 else 0)) |> Array.max
            let batch = Renderer.createBatch renderer (Renderer.createMesh renderer (model.Mesh ())) count Opaque
            batch.Shininess <- if model.Aether then 50.0 elif isStealth model then 56.0 else 36.0
            batch.Specular <- if model.Aether then 0.39 elif isStealth model then 0.42 else 0.26
            batch)
        { Hulls=hulls; Bridge=Renderer.createBatch renderer (Renderer.createMesh renderer (bridgeMesh ())) 1 Opaque
          Optic=Renderer.createBatch renderer (Renderer.createMesh renderer (AttendanceMeshes.head ())) 1 Opaque
          Scan=Renderer.createBatch renderer (Renderer.createMesh renderer (scanTrace ())) 1 Additive
          Contacts=Array.create capacity None }

    let private stageEncounter fleet slot site t =
        let phase = Seizure.phase t
        let claimed = phase = Seizure.Reflagged || phase = Seizure.Leaving
        Seizure.roles |> Array.iteri (fun i role ->
            match Seizure.actor site t role with
            | None -> ()
            | Some actor ->
                let kind = encounterClass role
                let liner = role = Seizure.Liner
                fleet.Contacts.[slot+i] <- Some {
                    Class=kind; Position=actor.Position; Rotation=actor.Rotation; Thrust=actor.Thrust
                    Scale=(if liner then Seizure.linerScale else 1.0)
                    Name=(if liner then site.Name else models.[int kind].Name)
                    Detail=(if liner then Seizure.status phase else "AETHER · Beschlagnahmekommando")
                    Claimed=liner && claimed; Broadcast=liner && phase <> Seizure.Arriving })
        let extension = Seizure.bridgeExtension t
        if extension > 0.001 then
            match fleet.Contacts.[slot],fleet.Contacts.[slot+2] with
            | Some liner,Some escort ->
                let hatch = (CivilTrafficMeshes.boardingHatchCenter -1.0 + v -0.53 0. 0.) * liner.Scale
                let target = liner.Position + Quat.rotateVec3 liner.Rotation hatch
                let origin = escort.Position + Quat.rotateVec3 escort.Rotation AetherTrafficMeshes.boardingCollar
                let span = target-origin
                InstanceBatch.push fleet.Bridge origin (Quat.lookRotation -span Vec3.up)
                    (v 1.28 1.28 (Vec3.length span * extension)) 1. 1. 1. 0.
            | _ -> ()

    let private stageRegistrar fleet sector (watch: Attendance.Watch) player eye halo =
        let ship = Attendance.actor sector watch.Elapsed
        // Last traffic slot is reserved for the one ship on the public duty roster.
        let slot = fleet.Contacts.Length-1
        let subject = Attendance.subject watch.Elapsed ship player
        fleet.Contacts.[slot] <- Some { Class=ShipClass.Registrar; Position=ship.Position; Rotation=ship.Rotation; Scale=1.
                                        Thrust=0.48; Name=models.[int ShipClass.Registrar].Name
                                        Detail=Attendance.caption subject; Claimed=false; Broadcast=true }
        if Vec3.distanceSq ship.Position eye < 1600.*1600. then
            let port = Universe.sectors.[sector]
            let target =
                match subject with
                | Attendance.Gate -> port.Gates.[0].Position
                | Attendance.Pilot -> player
                | Attendance.Dock -> port.Outpost.Position + v -24. 18. -95.
                | Attendance.Liner ->
                    let index = manifests.[sector] |> Array.tryFindIndex (fun flight -> flight.Class = ShipClass.Liner)
                    fleet.Contacts.[defaultArg index 0].Value.Position
            let pivot = ship.Position + Quat.rotateVec3 ship.Rotation AttendanceMeshes.pivot
            let delta = target-pivot
            let axis = Vec3.normalize delta
            let head = Quat.lookRotation axis (if abs axis.Y > 0.98 then Vec3.unitZ else Vec3.up)
            InstanceBatch.push fleet.Optic pivot head Vec3.one 1. 1. 1. 0.
            let sweep = watch.Elapsed % 6.
            if sweep < 1.8 && watch.Elapsed > 12. && watch.Elapsed < 91. then
                let lens = pivot + Quat.rotateVec3 head AttendanceMeshes.headLens
                let length = max 0. (Vec3.distance lens target - (if subject = Attendance.Pilot then 16. else 2.))
                if length > 1. then
                    InstanceBatch.push fleet.Scan lens head (v 1. 1. length) 0.52 0.8 0.66 1.
                halo pivot head AttendanceMeshes.headLens 4.8 0.46 1.05 0.72

    // Let large silhouettes recede into the sector haze before dropping their batch.
    let private visible eye (ship: Contact) =
        let radius = models.[int ship.Class].Radius * ship.Scale
        let reach = max 1600. (min 2600. (radius*18.))
        Vec3.distanceSq eye ship.Position < reach*reach

    let push fleet sector seed time player eye flame halo =
        for hull in fleet.Hulls do InstanceBatch.clear hull
        InstanceBatch.clear fleet.Bridge
        InstanceBatch.clear fleet.Optic
        InstanceBatch.clear fleet.Scan
        Array.fill fleet.Contacts 0 fleet.Contacts.Length None
        if sector >= 0 then
            let flights = manifests.[sector]
            for i in 0..flights.Length-1 do
                let flight = flights.[i]
                let p,q = shipPose flight time
                let model = models.[int flight.Class]
                let name, detail =
                    if carriesArcLance flight.Class then
                        model.Name, flight.Callsign + " · Kettenblitz-Lanze · " + flight.Duty
                    elif model.FleetRole <> "" then
                        model.Name, flight.Callsign + " · " + flight.Duty
                    elif flight.Callsign <> "" then flight.Callsign, flight.Duty
                    else model.Name, (if model.Aether then "AETHER" else "Zivil")
                fleet.Contacts.[i] <- Some { Class=flight.Class; Position=p; Rotation=q; Scale=1.; Thrust=1.
                                             Name=name; Detail=detail
                                             Claimed=false; Broadcast=false }
            match Seizure.sites.[sector] with
            | Some site -> stageEncounter fleet flights.Length site (Seizure.clock site time)
            | None -> ()
            let watch = Attendance.watch seed time
            if sector = watch.Sector then stageRegistrar fleet sector watch player eye halo
            for i in 0..fleet.Contacts.Length-1 do
                match fleet.Contacts.[i] with
                | Some ship when visible eye ship ->
                    let p,q = ship.Position,ship.Rotation
                    let model = models.[int ship.Class]
                    InstanceBatch.push fleet.Hulls.[int ship.Class] p q (Vec3.one*ship.Scale) 1.0 1.0 1.0 0.0
                    let flare = 1.0 + 0.08*sin (time*3.2 + float i)
                    let lampLimit = if model.FleetRole <> "" then min 2.8 (model.Radius*0.18) else 2.8
                    let lamp = min lampLimit (1.1 + Vec3.distance eye p*0.002) * ship.Scale
                    let red,green,blue =
                        if isStealth model then 0.18,0.85,1.42
                        elif isNox model then 1.38,0.36,0.08
                        elif isFta model then 1.38,0.61,0.23
                        elif model.FleetRole <> "" then 0.71,0.29,1.3
                        elif model.Aether then 1.2,0.53,0.16 else 0.20,0.64,1.15
                    if ship.Thrust > 0.03 then
                        for socket,size in model.Drives do
                            let nozzle,radius = socket*ship.Scale,size*ship.Scale
                            flame p q nozzle (radius*5.4*flare*ship.Thrust) (radius*1.3) red green blue
                            halo p q nozzle (max lamp (radius*1.8) * ship.Thrust) red green blue
                    if ship.Class = ShipClass.Registrar then
                        for light in model.Lamps do halo p q light (lamp*1.25) 0.89 0.53 0.18
                    elif isStealth model then
                        let phase = (time*0.85 + float i*0.43) % 1.0
                        let pulse = if phase < 0.06 || (phase > 0.13 && phase < 0.18) then 1.0 else 0.08
                        for light in model.Lamps do halo p q (light*ship.Scale) (lamp*1.25) (0.16*pulse) (0.95*pulse) (1.45*pulse)
                    elif isNox model then
                        let phase = (time*0.9 + float i*0.41) % 1.0
                        let pulse = if phase < 0.08 || (phase > 0.16 && phase < 0.22) then 1.0 else 0.14
                        for light in model.Lamps do halo p q (light*ship.Scale) (lamp*1.40) (1.40*pulse) (0.10*pulse) (0.05*pulse)
                    elif isFta model then
                        for light in model.Lamps do halo p q (light*ship.Scale) lamp 1.15 0.58 0.15
                    elif model.Aether || ship.Claimed then
                        let phase = (time*0.8 + float i*0.37) % 1.0
                        let pulse = if phase < 0.07 || (phase > 0.14 && phase < 0.20) then 1.0 else 0.12
                        let r,g,b = if model.FleetRole <> "" then 0.8,0.26,1.4 else 1.4,0.05,0.025
                        for light in model.Lamps do halo p q (light*ship.Scale) (lamp*1.45) (r*pulse) (g*pulse) (b*pulse)
                    else
                        halo p q (model.Lamps.[0]*ship.Scale) lamp 0.93 0.035 0.02
                        halo p q (model.Lamps.[1]*ship.Scale) lamp 0.035 0.84 0.22
                | _ -> ()
