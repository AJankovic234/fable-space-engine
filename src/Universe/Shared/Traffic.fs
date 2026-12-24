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

    type Platform = { Center: Vec3; Up: Vec3; Hatch: Vec3 }

    type Route =
        { Points: Vec3[]
          Tangents: Vec3[]
          Ends: float[]
          Stops: float[]
          Platform: Platform option
          Period: float
          Offset: float }

    let private schedule (points: Vec3[]) speed phase (stops: float[]) =
        let n = points.Length
        let tangents = points |> Array.mapi (fun i p ->
            let a,b = points.[(i+n-1)%n], points.[(i+1)%n]
            Vec3.normalize (b-a) * min (Vec3.distance a p) (Vec3.distance p b))
        let mutable duration = 0.0
        let ends = points |> Array.mapi (fun i p ->
            let wait = if stops.Length=0 then 0. else stops.[i]
            duration <- duration + wait + Vec3.distance p points.[(i+1)%n] / speed
            duration)
        { Points=points; Tangents=tangents; Ends=ends; Stops=stops; Platform=None; Period=duration; Offset=phase*duration }

    let private timetable points speed phase = schedule points speed phase [||]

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
            let nearGate =
                if rise > 0. then gate.Position + v 0. rise 145.
                else gate.Position - Vec3.normalize delta * (gate.TriggerRadius+12.0)
            let across = Vec3.normalize (Vec3.cross Vec3.up delta) * 52.0
            let points =
                [| yield at 70.0 6.0 49.0
                   yield at 235.0 36.0 57.0
                   if rise > 0. then yield nearGate + v 135. 0. 400.
                   yield nearGate+across
                   yield nearGate+v 0.0 40.0 0.0
                   yield nearGate-across
                   if rise > 0. then yield nearGate + v -135. 0. 400.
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
        let shuttle =
            if sector.Id = "frontier-drift" then
                // Die Barkasse kehrt vor der unteren Brücke um. Der Mittelgang
                // bleibt für den Spieler offen.
                let at p = EchoLayout.lippemund + p
                let route =
                    [|local.[0];local.[1];port + v -260. 450. 690.;at (v -430. 80. -510.)
                      at (v -185. 20. -340.);at (v -46. -34. -262.)
                      at (v 208. -62. -395.);port + v 790. 540. 900.;local.[3];local.[5]|]
                schedule route 40. 0.31 (Array.init route.Length (function 0 -> 9. | 5 -> 10. | _ -> 0.))
            elif sector.Id <> "slag-refinery" then timetable local 11.0 0.31
            else
                // Henkelmann wendet vor dem Südsteg und hält die Werksgasse frei.
                let at p = Kupferblock.site.Position + Quat.rotateVec3 Kupferblock.site.Rotation p
                let route =
                    [|local.[0];local.[1];port + v -410. 340. 60.;v 20. 860. -1720.
                      at (v -196. 15. 363.);at Kupferblock.bargeStop;at (v 10. -12. 340.)
                      v 1190. 852. -1770.;port + v 450. 310. 320.;local.[3];local.[5]|]
                schedule route 46. 0.31 (Array.init route.Length (function 0 -> 9. | 5 -> 12. | _ -> 0.))
        Array.append feeders [|shuttle|]

    /// Cubic Hermite interpolation with an analytic tangent, including the wrap
    /// through the first stop. No integration or changing a waypoint on a frame.
    let pose (route: Route) time =
        let t = (time + route.Offset) % route.Period
        let i = route.Ends |> Array.findIndex (fun finish -> t < finish)
        let start = if i = 0 then 0.0 else route.Ends.[i-1]
        let j = (i+1) % route.Points.Length
        let u =
            if route.Stops.Length=0 then (t-start) / (route.Ends.[i]-start)
            else
                // Die Richtung bleibt beim Halt erhalten. Vor und nach einem
                // Bahnsteig die Fahrt entlang derselben Kurve weich abbremsen.
                let leave = start+route.Stops.[i]
                let x = max 0. (t-leave) / (route.Ends.[i]-leave)
                let rise = if route.Stops.[i]>0. then x*(1.-x)*(1.-x) else 0.
                let fall = if route.Stops.[j]>0. then x*x*(1.-x) else 0.
                x-rise+fall
        let u2 = u*u
        let a,b = route.Points.[i], route.Points.[j]
        let m,n = route.Tangents.[i], route.Tangents.[j]
        let position = a + (b-a)*(u2*(3.0-2.0*u)) + m*(u*(1.0-u)*(1.0-u)) + n*(u2*(u-1.0))
        let heading = (b-a)*(6.0*u*(1.0-u)) + m*(3.0*u2-4.0*u+1.0) + n*(3.0*u2-2.0*u)
        let up =
            match route.Platform with
            | None -> Vec3.up
            | Some dock ->
                let proximity = max 0. (min 1. ((230.-Vec3.distance position dock.Center)/140.))
                Vec3.lerp Vec3.up dock.Up (proximity*proximity*(3.-2.*proximity))
        position, Quat.lookRotation heading up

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
        | Hephaistos = 45 | Vulcanus = 46 | Bergmesser = 47 | TitanGas = 48
        | Scrav = 49 | Fabrica = 50 | Kraken = 51 | MantisIV = 52
        | Aesculap = 53 | OrbitalSan = 54 | Justitia = 55 | Arkona = 56
        | Aquapura = 57 | Nothelfer = 58 | IgnisIV = 59 | Rescue3 = 60
        | Taxi = 61 | Sozialraupe = 62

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
        // Dieselbe Oberfläche dient beim Routenüberfall auch den Waffentreffern.
        let cached mesh =
            let surface = lazy (mesh ())
            fun () -> surface.Value
        let combatant aether corsair stealth name role radius mesh drives lamps =
            { Name=name; Aether=aether; Corsair=corsair; Stealth=stealth; FleetRole=role; Radius=radius; Mesh=mesh; Drives=drives; Lamps=lamps }
        let warship = combatant true false false
        let conversion = combatant false false false
        let raider = combatant false true false
        let shadow = combatant false false true
        // Zivile Industrieschiffe haben keine Flottenrolle: Positionslichter und HUD wie der übrige Linienverkehr.
        let civil name radius mesh drives lamps =
            { Name=name; Aether=false; Corsair=false; Stealth=false; FleetRole=""; Radius=radius; Mesh=mesh; Drives=drives; Lamps=lamps }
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
               (cached NoxWingMeshes.hornisse) NoxWingMeshes.hornisseDrives NoxWingMeshes.hornisseLights
           raider "Leichter Jäger »Wespe«" "Leichter Angriffsjäger" 6.6
               (cached NoxWingMeshes.wespe) NoxWingMeshes.wespeDrives NoxWingMeshes.wespeLights
           raider "Schwarmjäger »Zikade«" "Späh- und ECM-Jäger" 6.1
               (cached NoxWingMeshes.zikade) NoxWingMeshes.zikadeDrives NoxWingMeshes.zikadeLights
           raider "Leichter Jäger »Moskito«" "Schwarm-Abfangjäger" 5.1
               (cached NoxWingMeshes.moskito) NoxWingMeshes.moskitoDrives NoxWingMeshes.moskitoLights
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
               StealthWingMeshes.nexus StealthWingMeshes.nexusDrives StealthWingMeshes.nexusLights
           civil "Schwerlast-Erzfrachter »Hephaistos«" 131.5
               IndustryMeshes.hephaistos IndustryMeshes.hephaistosDrives IndustryMeshes.hephaistosLights
           civil "Raffinerieschiff »Vulcanus«" 151.9
               IndustryMeshes.vulcanus IndustryMeshes.vulcanusDrives IndustryMeshes.vulcanusLights
           civil "Bergbauschiff »Bergmesser«" 90.7
               IndustryMeshes.bergmesser IndustryMeshes.bergmesserDrives IndustryMeshes.bergmesserLights
           civil "Gastanker »Titan-Gas«" 101.4
               IndustryMeshes.titanGas IndustryMeshes.titanGasDrives IndustryMeshes.titanGasLights
           civil "Demontageschiff »Scrav-8«" 72.0
               IndustryMeshes.scrav IndustryMeshes.scravDrives IndustryMeshes.scravLights
           civil "Orbital-Bauschiff »Fabrica«" 76.5
               IndustryMeshes.fabrica IndustryMeshes.fabricaDrives IndustryMeshes.fabricaLights
           civil "Schwerlast-Schlepper »Kraken«" 45.0
               IndustryMeshes.kraken IndustryMeshes.krakenDrives IndustryMeshes.krakenLights
           civil "Wartungsdrohne »Mantis-IV«" 4.2
               IndustryMeshes.mantis IndustryMeshes.mantisDrives IndustryMeshes.mantisLights
           civil "Hospitalschiff »Aesculap«" 113.9
               CivicMeshes.aesculap CivicMeshes.aesculapDrives CivicMeshes.aesculapLights
           civil "Recyclingkomplex »Orbital-San«" 101.2
               CivicMeshes.orbitalSan CivicMeshes.orbitalSanDrives CivicMeshes.orbitalSanLights
           civil "Inspektionsschiff »Justitia«" 72.6
               CivicMeshes.justitia CivicMeshes.justitiaDrives CivicMeshes.justitiaLights
           civil "Rettungskreuzer »Arkona«" 60.4
               CivicMeshes.arkona CivicMeshes.arkonaDrives CivicMeshes.arkonaLights
           civil "Filterschiff »Aquapura«" 51.2
               CivicMeshes.aquapura CivicMeshes.aquapuraDrives CivicMeshes.aquapuraLights
           civil "Schnellretter »Nothelfer«" 25.0
               CivicMeshes.nothelfer CivicMeshes.nothelferDrives CivicMeshes.nothelferLights
           civil "Feuerwehrschiff »Ignis-IV«" 21.2
               CivicMeshes.ignis CivicMeshes.ignisDrives CivicMeshes.ignisLights
           civil "Rettungsdrohne »Rescue-3«" 4.2
               CivicMeshes.rescue3 CivicMeshes.rescue3Drives CivicMeshes.rescue3Lights
           civil "Raumtaxi »Goldkäfer«" NeighbourhoodMeshes.taxiRadius
               NeighbourhoodMeshes.taxi NeighbourhoodMeshes.taxiDrives NeighbourhoodMeshes.taxiLights
           civil "Linienbus »Sozialraupe«" NeighbourhoodMeshes.sozialraupeRadius
               NeighbourhoodMeshes.sozialraupe NeighbourhoodMeshes.sozialraupeDrives NeighbourhoodMeshes.sozialraupeLights |]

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
               "Vertragspendel »Westfalia«", "Westfalenlinie · Kestrel ⇄ Speicherstiege"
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
               "AETHER AUDIT-07", "AETHER · Gürtelstreife"
               "Erzfrachter »Zollverein«", "Hephaistos · nimmt Erz auf der Außenreede über"
               "Bergbauschiff »Glück auf«", "Bergmesser · bricht Brocken am Gürtelrand"
               "Wartungsdrohne »Kumpel Vier«", "Mantis-IV · flickt die Außenhaut von Kestrel"
               "Rettungskreuzer »Ruhralarm«", "Arkona · Havariebereitschaft am Gürtelrand"
               "Rettungsdrohne »Grubenhelfer«", "Rescue-3 · Wracksuche rund um Kestrel" |]
        | "slag-refinery" ->
            // The same shift shuttle flies the Kestrel line on both ends.
            [| "Pendel »Rußkehle«", "Schichtpendel · Helios-IV ⇄ Kestrel"
               "Brammenfrachter »Gasometer«", "Stahlbrammen · Helios-IV ⇄ Kepler-07"
               "Zellenpendel »Bering«", "Kühlzellen · Raureif ⇄ Helios-IV"
               "Werksbarkasse »Henkelmann«", "Schichtbrote und Ersatzfilter · Hütte ⇄ Kupferblock"
               "Schlackeschlepper »Abstich«", "Zieht Schlackekuchen vom Ofen"
               "AETHER CLAIM-11", "AETHER · Quotenaufsicht Helios"
               "AETHER CLAIM-14", "AETHER · Begleitschutz"
               "Schlackezug »Glutkuchen«", "Kippt Glut · Hütte ⇄ Schlackenzunge"
               "Erzzug »Kühle Blonde«", "Erzzug · Kühlhalde ⇄ Hütte"
               "Raffinerie »Hochofen Fünf«", "Vulcanus · schmilzt Erz auf der Außenreede"
               "Erzfrachter »Kokerei«", "Hephaistos · bringt Rohstahl von der Raffinerie"
               "Recycler »Schlackefresser«", "Orbital-San · kompaktiert Schlacke und Trümmer"
               "Werkfeuerwehr »Löschzug Neun«", "Ignis-IV · Brandschutz an den Öfen" |]
        | "frontier-drift" ->
            // The Kestrel post launch is the same ship as on the Gütsel side.
            [| "Postbarkasse »Flaschenpost«", "Post und Ersatzteile · Drift-9 ⇄ Kestrel"
               "Datenkurier »Bandsalat«", "NavData und Archivbänder · Drift-9 ⇄ Theta"
               "Teilependel »Zweite Hand«", "Gebrauchtteile · Drift-9 ⇄ Kepler-07"
               "Bergungspendel »Strandgut«", "Bergegut · Letzte Leine ⇄ Drift-9"
               "Hafenbarkasse »Lippe«", "Wohnschiffe ⇄ Freihafen Drift-9"
               "Liner »Hansekogge«", "Fernlinie ohne Kennungsprüfung"
               "Bojenwart »Nachhall«", "Bojendienst · Stimmennest ⇄ Freihafen"
               "Schürfkutter »Basalt«", "Erzzug · Schürfergrab ⇄ Freihafen"
               "Schrotter »Westkai«", "Scrav-8 · Altmetall für die Wohnschiffe"
               "Tanker »Helgoland«", "Titan-Gas · Treibstoff für den Freihafen"
               "Filtertanker »Klärwerk West«", "Aquapura · Frischwasser für den Freihafen"
               "Schnellretter »Notarzt Zwei«", "Nothelfer · Erstkontakt bei Havarien" |]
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
               "Montageschlepper »Nietenlotte«", "Spanten · Kai Ost ⇄ Kiellegung 0412"
               "Bauschiff »Helling Drei«", "Fabrica · Bau-Rundkurs 0412 ⇄ Nullmaß ⇄ Jahrnull"
               "Schubschlepper »Langer Heinrich«", "Kraken · Schwerzug Kepler-07 ⇄ Materialprahm Marga"
               "Wartungsdrohne »Schweißperle«", "Mantis-IV · schweißt an der Werftkante"
               "Zollkreuzer »Prüfbericht«", "Justitia · Hochpatrouille Trockendock B ⇄ Zählhof 412"
               "Rettungsdrohne »Nietenarzt«", "Rescue-3 · Erste Hilfe an den Trockendocks" |]
        | "aether-relay" ->
            [| "Datenkurier »Bandsalat«", "NavData und Archivbänder · Theta ⇄ Drift-9"
               "Registerpendel »Schreibschutz«", "Versiegelte Akten für Morgenlicht"
               "Kühlpendel »Weddell«", "Kühlmittel für die Bandkammern · Raureif ⇄ Theta"
               "Relaisbarkasse »Rückkopplung«", "Dockdienst · Relais Theta"
               "Liner »Ruhrkurve«", "Forscherlinie · Schichtwechsel im Relais"
               "AETHER CENSOR-01", "AETHER · Frequenzaufsicht"
               "AETHER CENSOR-02", "AETHER · Begleitschutz"
               "Messfähre »Planetarium«", "Eicht die Schüsseln · Relais ⇄ Antennenwald"
               "Bandkurier »Tief im Westen«", "Holt Bänder · Relais ⇄ Bermudadreieck"
               "Wartungsdrohne »Lötzinn«", "Mantis-IV · flickt die Relaisschüsseln"
               "Lazarett »St. Barbara Med«", "Aesculap · Evakuierung und Seuchenschutz"
               "Registerkreuzer »Aktenzeichen«", "Justitia · prüft Frequenzen und Frachtlisten" |]
        | "morgenlicht-bastion" ->
            // The Kepler and Theta shuttles are the same ships as on the far side of those gates.
            [| "Lieferpendel »Vorkasse«", "Neubauteile aus Kepler-07 · nur gegen Platin-Kennung"
               "Registerpendel »Schreibschutz«", "Versiegelte Akten aus Theta"
               "Gefangenenfähre »Bewährung«", "Sperrkorridor · Letzte Leine ⇄ Bastion"
               "Kontorpendel »Nordermünd«", "Hauptlinie · Morgenlicht ⇄ Hauptkai Kronwerk"
               "Bastionsbarkasse »Rigel«", "Dockdienst · nur mit Platin-Kennung"
               "Liner »Wega«", "Orbital-Linie · nur mit Platin-Kennung"
               "AETHER GRACE-07", "AETHER · Sperrzonenstreife"
               "AETHER GRACE-08", "AETHER · Flankenschutz backbord"
               "AETHER GRACE-09", "AETHER · Flankenschutz steuerbord"
               "Erzzug »Arktur«", "Erzabgabe · Wallader ⇄ Bastion"
               "Munitionsleichter »Deneb«", "Munition · Bastion ⇄ Plattform Nordwacht"
               "Erzfrachter »Antares«", "Hephaistos · Erzlieferung an die Flotte"
               "Grenzkreuzer »Altair«", "Justitia · prüft Kennungen an der Sperrzone"
               "Katastrophenschutz »Capella«", "Ignis-IV · Havariebereitschaft der Bastion" |]
        | "kaltstrom" ->
            // All three shuttles keep their callsigns on the far side of the gates.
            [| "Zellenpendel »Bering«", "Kühlzellen · Raureif ⇄ Helios-IV"
               "Kühlpendel »Weddell«", "Kühlmittel · Raureif ⇄ Theta"
               "Nebelpendel »Ross«", "Kryo-Erz · Raureif ⇄ Graue Wacht"
               "Destillenbarkasse »Fram«", "Dockdienst · Destille Raureif"
               "Eisschlepper »Belgica«", "Schleppt Eisblöcke zur Destille"
               "AETHER LEDGER-06", "AETHER · überwacht die Zellenquote"
               "Eisernter »Nansen«", "Eisernte · Reifnest ⇄ Destille"
               "Eisernter »Amundsen«", "Eisernte · Glasbruch ⇄ Destille"
               "Tanker »Svalbard«", "Titan-Gas · füllt Gas an der Destille"
               "Schubschlepper »Shackleton«", "Kraken · schiebt Eisblöcke zur Destille"
               "Klärschiff »Wilkes«", "Aquapura · bereitet Schmelzwasser auf"
               "Schnellretter »Larsen«", "Nothelfer · Rettung bei Druckverlust" |]
        | "wracksaum" ->
            // The Drift-9 and Morgenlicht shuttles are the same ships as on the far side of those gates.
            [| "Bergungspendel »Strandgut«", "Bergegut · Letzte Leine ⇄ Drift-9"
               "Gefangenenfähre »Bewährung«", "Sperrkorridor · Letzte Leine ⇄ Bastion"
               "Zollpendel »Pöhler«", "Plasmakerne zur Verzollung · Letzte Leine ⇄ Graue Wacht"
               "Dockbarkasse »Borsigplatz«", "Dockdienst · Schlepperdock Letzte Leine"
               "Schlepper »Gelbe Wand«", "Zieht Wrackteile zur Netzwinde"
               "Bergungsschlepper »Phoenix«", "Bergung · Lange Leine ⇄ Schlepperdock"
               "Erzschlepper »U-Turm«", "Erzzug · Konvoierz ⇄ Schlepperdock"
               "Demontageschiff »Rote Erde«", "Scrav-8 · zerlegt die Lange Leine"
               "Schubschlepper »Borussia«", "Kraken · zieht Wracks aus dem Strom"
               "Recycler »Presse Vier«", "Orbital-San · räumt Trümmer im Wracksaum"
               "Rettungskreuzer »Leinenwacht«", "Arkona · Großbergung an der Langen Leine"
               "Rettungsdrohne »Suchhund«", "Rescue-3 · durchkämmt Wrackspanten" |]
        | "schleierpass" ->
            // The Raureif and Letzte Leine shuttles are the same ships as on the far side of those gates.
            [| "Nebelpendel »Ross«", "Kryo-Erz · Graue Wacht ⇄ Raureif"
               "Zollpendel »Pöhler«", "Plasmakerne zur Verzollung · Letzte Leine ⇄ Graue Wacht"
               "Lotsenbarkasse »Wackelpudding«", "Lotsendienst · Baken eins bis sechs"
               "Bakenschlepper »Leineweber«", "Setzt Baken nach · Zollfeuer ⇄ Bakenreihen"
               "Bakenwart »Kein Anschluss«", "Bakendienst · Zollfeuer ⇄ Sparrenburger Reihe"
               "Erzschlepper »Arminia«", "Erzzug · Zollschatten ⇄ Zollfeuer"
               "Schubschlepper »Gibt es nicht«", "Kraken · schiebt Baken, die keiner kennt"
               "Wartungsdrohne »Teutoburger«", "Mantis-IV · putzt die Bakenlinsen"
               "Lazarett »Nebelstation«", "Aesculap · Lazarettdienst am Nebelrand"
               "Schnellretter »Sirene«", "Nothelfer · Schnellrettung im Schleier" |]
        | "nordermuend" ->
            [| "Kontorpendel »Nordermünd«", "Hauptlinie · Kronwerk ⇄ Morgenlicht"
               "Lotsenbarkasse »Kronwerk«", "Dockdienst · Hauptkai Kronwerk"
               "Reeder-Yacht »Hansa IV«", "Kontor-Linie · Akkreditierter Verkehr"
               "AETHER TARIFF-04", "AETHER · Zollstreife Hauptkai"
               "AETHER TARIFF-09", "AETHER · Flankenschutz backbord"
               "AETHER AUDIT-11", "AETHER · Flankenschutz steuerbord"
               "Kontorschlepper »Norderwall«", "Erzzug · Nordergrund ⇄ Kronwerk"
               "Kontorschlepper »Süderwall«", "Erzzug · Ostplate ⇄ Kronwerk"
               "Kranschiff »Reiherstieg«", "Fabrica · Wartung der Portalkräne"
               "Zollkreuzer »Zollamt II«", "Justitia · Konzessionsprüfung Hauptstrom"
               "Lotsenkreuzer »Lotse Eins«", "Arkona · Bergungsbereitschaft Kronwerk" |]
        | "muensterwall" ->
            [| "Vertragspendel »Westfalia«", "Westfalenlinie · Speicherstiege ⇄ Kestrel"
               "Hafenbarkasse »Aa-Wacht«", "Dockdienst · Kanalhafen Speicherstiege"
               "Liner »Domwacht«", "Neutralverkehr · Promenade Außenring"
               "Kalkschlepper »Baumberg I«", "Bruchzug · Baumberg-Terrasse ⇄ Speicherstiege"
               "Kalkschlepper »Baumberg II«", "Bruchzug · Baumberg-Süd ⇄ Speicherstiege"
               "Gilden-Frachter »Linden«", "Justitia · Schlichtung & Kanalprüfung" |]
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
            if sector.Id = "nordermuend" then
                // Reeder-Yacht »Hansa IV« loops wide north of Stromspanne and Nordmark towers.
                local [|at -60.0 165.0 158.0; at 360.0 420.0 176.0; at (length*0.44) 680.0 210.0
                        at (length*0.58) 640.0 220.0; at (length*0.50) 420.0 340.0
                        at 620.0 320.0 230.0; at -95.0 110.0 164.0|] 28.0 0.05
            else
                local [|at -55.0 88.0 151.0; at 80.0 138.0 161.0; at (length*0.66) 98.0 175.0
                        at (length*0.78) 8.0 177.0; at (length*0.65) -100.0 188.0
                        at 55.0 -128.0 173.0; at -98.0 -40.0 159.0|] 26.0 0.05
        // Industrieschiffe passen durch kein Sprungtor. Sie ziehen langsame Runden weit draußen,
        // über oder unter der Anflugachse des Hafens, außerhalb der Geleitverbände, Tore und Erznester
        // und neben der Hochstraße des Registrars. Zwei Schiffe eines Sektors teilen sich keine Höhe.
        let circuit radius y wobble speed phase =
            local [| for k in 0..11 ->
                       let a = float k * Math.PI / 6.0
                       v (cos a*radius) (y + sin (2.0*a)*wobble) (sin a*radius) |] speed phase
        // Wartungsdrohnen umrunden die Außenhaut des Hafens.
        let hullRound radius y phase =
            local [| for k in 0..7 ->
                       let a = float k * Math.PI / 4.0
                       v (cos a*radius) (y + sin (2.0*a)*8.0) (sin a*radius) |] 7.0 phase
        let patrolLane () =
            local [|v -175.0 256.0 274.0; v -385.0 276.0 45.0; v -297.0 293.0 -223.0
                    v 35.0 310.0 -354.0; v 351.0 287.0 -182.0; v 308.0 264.0 101.0
                    v 95.0 246.0 295.0|] 32.0 0.015
        [| for lane in routes sector do yield single ShipClass.Shuttle lane
           match sector.Outpost.Kind with
           | MiningDepot | Refinery | OrbitalYard -> yield single ShipClass.Tug (tugLane ())
           | _ -> ()
           match sector.Id with
           | "outer-belt" | "frontier-drift" | "kepler-yard" | "aether-relay" | "morgenlicht-bastion" | "nordermuend" | "muensterwall" ->
               yield single ShipClass.Liner (linerLane ())
           | "schleierpass" -> yield single ShipClass.Tug (tugLane ())
           | _ -> ()
           match sector.Id with
           | "morgenlicht-bastion" | "aether-relay" | "slag-refinery" | "nordermuend" ->
               let patrol = patrolLane ()
               yield single ShipClass.Frigate patrol
               yield flight ShipClass.Escort patrol (v -64.0 8.0 66.0)
               if sector.Id = "morgenlicht-bastion" || sector.Id = "nordermuend" then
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
               yield single ShipClass.Tug (oreRun port OfenLayout.schlackenZunge 12.0 0.27)
               yield single ShipClass.Tug (oreHaul port OfenLayout.kuehlHalde 32.0 0.74)
           // Echo Wesel: the buoy keeper and a prospector cutter work the two drift nests.
           if sector.Id = "frontier-drift" then
               // Both return legs dive under the free sick bay below the port.
               let driftRun (nest: Vec3) drop speed phase =
                   let dir = Vec3.normalize (nest-port)
                   let side = Vec3.normalize (Vec3.cross dir Vec3.up)
                   let turn = nest - dir*190.
                   let mid = Vec3.lerp port nest 0.5
                   timetable [|port + dir*170. + side*45. - Vec3.up*90.
                               mid + side*80.; turn - dir*60. + side*45.; turn
                               turn - dir*60. - side*52.; mid - side*85. - Vec3.up*drop
                               port + dir*160. - side*25. - Vec3.up*210.
                               port + dir*110. + side*15. - Vec3.up*165.|] speed phase
               yield single ShipClass.Tug (driftRun EchoLayout.nest 165. 21. 0.43)
               yield single ShipClass.Tug (driftRun EchoLayout.grave 150. 22. 0.88)
           // Docksburg: two tows haul hull parts out to the slipways (SectorFields hotspots).
           if sector.Id = "kepler-yard" then
               yield single ShipClass.Tug (oreRun port (v 0.0 -40.0 60.0) 10.5 0.19)
               yield single ShipClass.Tug (oreRun port (v -650.0 30.0 -650.0) 11.0 0.66)
           // Bochummen: a survey ferry to the antenna field and a tape courier to the barrier buoys.
           if sector.Id = "aether-relay" then
               yield single ShipClass.Shuttle (oreRun port ThetaLayout.array 15.0 0.35)
               // The courier flies its whole run above the far direction finder, which sits right below it.
               yield single ShipClass.Shuttle (oreRunAt -50.0 120.0 port ThetaLayout.bermuda 16.0 0.81)
           // Herrfort: an ore train to the rampart vein and an ammunition lighter to the north platform.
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
               yield single ShipClass.Tug (oreRun port (v 350.0 -80.0 -950.0) 12.0 0.68)
           // Nordermünd: Konzessionsschlepper zu Nordergrund und Ostplate.
           if sector.Id = "nordermuend" then
               yield single ShipClass.Tug (oreHaul port NordermuendLayout.nordergrund 36.0 0.25)
               yield single ShipClass.Tug (oreHaul port NordermuendLayout.ostplate 34.0 0.72)
           if sector.Id = "muensterwall" then
               yield single ShipClass.Tug (oreHaul (port + v 0. -145. 180.) MuensterwallLayout.baumberg 34.0 0.18)
               yield single ShipClass.Tug (oreHaul (port + v 0. -155. 180.) MuensterwallLayout.baumbergSued 32.0 0.66)
           // Zivile Industrieflotte: nicht jede Klasse in jedem Sektor, sondern dort, wo ihre Arbeit liegt.
           match sector.Id with
           | "outer-belt" ->
               // Gütsel ist kilometerweit: beide Rundkurse liegen außerhalb der treibenden Herde.
               yield single ShipClass.Hephaistos (circuit 2500.0 451.5 40.0 11.0 0.10)
               yield single ShipClass.Bergmesser (circuit 2650.0 -370.7 40.0 8.0 0.55)
               yield single ShipClass.MantisIV (hullRound 180.0 120.0 0.30)
           | "slag-refinery" ->
               yield single ShipClass.Vulcanus (circuit 1200.0 211.9 40.0 9.0 0.20)
               yield single ShipClass.Hephaistos (circuit 1200.0 -251.5 40.0 11.0 0.65)
           | "frontier-drift" ->
               yield single ShipClass.Scrav (circuit 1200.0 -192.0 40.0 10.0 0.40)
               yield single ShipClass.TitanGas (circuit 1200.0 261.4 40.0 11.0 0.85)
           | "kepler-yard" ->
               // Bauschiff »Helling Drei« zieht eine weite Baustellen-Runde unterhalb von 0412,
               // Nullmaß und Jahrnull (frei von Dock 00 und allen Verkehrsbahnen).
               yield single ShipClass.Fabrica
                   (timetable [| v -1120. -185. -1240.; v -1340. -160. -320.; v -760. -195. 520.
                                 v 480. -215. 560.; v 1180. -180. -220.; v 920. -170. -1280.
                                 v 0. -195. -1540. |] 11.5 0.15)
               // Schubschlepper »Langer Heinrich« pendelt schwer beladen zwischen Werft-Ost
               // und Materialprahm Marga / Bruchlinie (weit außerhalb von AETHER SPRUNG!).
               yield single ShipClass.Kraken
                   (timetable [| v 980. -310. -180.; v 1640. -350. 280.; v 2460. -410. 860.
                                 v 3060. -425. 1360.; v 2920. -365. 1840.; v 2180. -355. 1280.
                                 v 1420. -330. 680.; v 960. -310. 240. |] 17.0 0.60)
               yield single ShipClass.MantisIV (hullRound 160.0 100.0 0.70)
           | "aether-relay" ->
               yield single ShipClass.MantisIV (hullRound 160.0 120.0 0.45)
           | "morgenlicht-bastion" ->
               yield single ShipClass.Hephaistos (circuit 1200.0 231.5 40.0 11.0 0.35)
           | "kaltstrom" ->
               yield single ShipClass.TitanGas (circuit 1200.0 -161.4 40.0 11.0 0.25)
               yield single ShipClass.Kraken (circuit 1200.0 205.0 40.0 14.0 0.75)
           | "wracksaum" ->
               yield single ShipClass.Scrav (circuit 1200.0 -132.0 40.0 10.0 0.05)
               yield single ShipClass.Kraken (circuit 1200.0 105.0 40.0 14.0 0.50)
           | "schleierpass" ->
               yield single ShipClass.Kraken (circuit 1200.0 -105.0 40.0 14.0 0.90)
               yield single ShipClass.MantisIV (hullRound 340.0 200.0 0.20)
           | "nordermuend" ->
               yield single ShipClass.Fabrica (circuit 2100.0 620.0 40.0 11.0 0.35)
           | _ -> ()
           // Kommunal-, Medizin-, Verwaltungs- und Rettungsflotte (eigene Höhen und Radien).
           match sector.Id with
           | "outer-belt" ->
               yield single ShipClass.Arkona (circuit 2350.0 520.0 45.0 13.0 0.42)
               yield single ShipClass.Rescue3 (hullRound 210.0 152.0 0.12)
           | "slag-refinery" ->
               yield single ShipClass.OrbitalSan (circuit 1380.0 -355.0 35.0 9.0 0.30)
               yield single ShipClass.IgnisIV (circuit 480.0 185.0 20.0 18.0 0.80)
           | "frontier-drift" ->
               yield single ShipClass.Aquapura (circuit 1360.0 350.0 35.0 11.0 0.18)
               yield single ShipClass.Nothelfer (circuit 460.0 195.0 20.0 18.0 0.62)
           | "kepler-yard" ->
               // Zollkreuzer »Prüfbericht« fliegt eine hohe Inspektionsrunde über Trockendock B,
               // Zählhof 412, Rissprüfung 06 und nördlich über die Null-Achse zurück.
               yield single ShipClass.Justitia
                   (timetable [| v 460. 680. -1480.; v 1860. 700. -2520.; v 3680. 720. -3160.
                                 v 4620. 710. -2920.; v 3580. 700. -1420.; v 2280. 720. -880.
                                 v 820. 710. -640.; v -320. 690. -1040. |] 26.0 0.50)
               yield single ShipClass.Rescue3 (hullRound 195.0 -90.0 0.25)
           | "aether-relay" ->
               yield single ShipClass.Aesculap (circuit 1420.0 -260.0 40.0 10.0 0.38)
               yield single ShipClass.Justitia (circuit 1360.0 365.0 30.0 14.0 0.82)
           | "morgenlicht-bastion" ->
               yield single ShipClass.Justitia (circuit 1380.0 -240.0 30.0 14.0 0.15)
               yield single ShipClass.IgnisIV (hullRound 285.0 155.0 0.72)
           | "kaltstrom" ->
               yield single ShipClass.Aquapura (circuit 1360.0 345.0 35.0 11.0 0.55)
               yield single ShipClass.Nothelfer (circuit 460.0 -230.0 20.0 18.0 0.14)
           | "wracksaum" ->
               yield single ShipClass.OrbitalSan (circuit 1400.0 -310.0 35.0 9.0 0.22)
               yield single ShipClass.Arkona (circuit 1360.0 350.0 35.0 13.0 0.68)
               yield single ShipClass.Rescue3 (hullRound 170.0 -80.0 0.44)
           | "schleierpass" ->
               yield single ShipClass.Aesculap (circuit 1420.0 320.0 40.0 10.0 0.33)
               yield single ShipClass.Nothelfer (hullRound 265.0 -140.0 0.78)
           | "nordermuend" ->
               yield single ShipClass.Justitia (circuit 2200.0 -520.0 30.0 15.0 0.18)
               yield single ShipClass.Arkona (circuit 2050.0 740.0 35.0 13.0 0.65)
           | "muensterwall" ->
               yield single ShipClass.Justitia (circuit 2350.0 -420.0 30.0 14.0 0.24)
           | _ -> () |]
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
                formation "KOMPASS" (orbit 446. 1090.) 21. ShipClass.Osmium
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
            | "nordermuend" ->
                formation "STAMMGARDE" (orbit 720. -760.) 19. ShipClass.Smilodon
                    [ ShipClass.Jaguar,v -450. 55. 410.
                      ShipClass.Panther,v 420. 45. 370.
                      ShipClass.Cougar,v 0. -50. -470.
                      ShipClass.Luchs,v -290. -35. -340.
                      ShipClass.Gepard,v 280. -35. -330.
                      ShipClass.Ocelot,v -195. 60. 310.
                      ShipClass.Ocelot,v 195. 60. 310. ]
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

    /// Zwei versetzte Taxen am gelben Steig. Die Sozialraupe hat einen
    /// eigenen Anflug unterhalb der Taxispur und hält am türkisfarbenen Steig.
    let private commuters (sector: SectorDef) =
        let port x y z = sector.Outpost.Position+v x y z
        let line (site: CivilStations.Site) hatch speed hold (points: Vec3[]) =
            let stops = Array.zeroCreate points.Length
            stops.[0] <- hold
            stops.[6] <- hold
            let dock = { Center=site.Position; Up=Quat.up site.Rotation
                         Hatch=site.Position+Quat.rotateVec3 site.Rotation hatch }
            { schedule points speed 0. stops with Platform=Some dock }
        let ride kind lane phase name duty =
            { Class=kind; Lane={lane with Offset=phase*lane.Period}; WingOffset=Vec3.zero
              Callsign=name; Duty=duty }
        let service kind name duty speed phase hold (points:Vec3[]) =
            let waits = Array.init points.Length (fun i -> if i=0 || i=points.Length/2 then hold else 0.)
            ride kind (schedule points speed 0. waits) phase name duty
        if sector.Id = "outer-belt" then
            let home x y z = Habitats.worldPoint (v x y z)
            let bus = line Habitats.district (Habitats.platform true) 15. 12.
                          [|Habitats.worldPoint Habitats.busStop;home 5. -26. -93.;home 14. -31. -163.
                            port 40. -405. -12.;port 17. -221. -17.;port -5. -114. -30.
                            port -50. -103. -41.;port -86. -212. -66.;port -50. -424. -10.
                            home -103. 13. -135.;home -54. -26. -93.|]
            let cab = line Habitats.district (Habitats.platform false) 22. 6.
                          [|Habitats.worldPoint Habitats.taxiStop;home 6. 23. -81.;home 28. 66. -146.
                            port 181. -410. 18.;port 155. -172. 26.;port 140. -64. 58.
                            port 86. -60. 32.;port 72. -190. -23.;port 102. -488. -40.
                            home 105. 13. -123.;home 43. 23. -81.|]
            let park x y z = Habitats.seepark.Position+Quat.rotateVec3 Habitats.seepark.Rotation (v x y z)
            let lake = line Habitats.seepark Habitats.parkPlatform 22. 6.
                           [|park -NeighbourhoodMeshes.taxiDoor.Z -4. -54.;park -35. 14. -78.;park -86. 29. -129.
                             port -10. 448. 454.;port -27. 268. 237.;port -27. 122. 146.
                             port 49. 95. 80.;port 115. 118. 199.;port 188. 306. 395.
                             park 79. 24. -153.;park 33. 14. -78.|]
            [|ride ShipClass.Taxi cab 0. "Raumtaxi »Hummel«" "Goldkäfer · Sonnengärten ↔ Kestrel"
              ride ShipClass.Taxi cab 0.5 "Raumtaxi »Biene«" "Goldkäfer · Sonnengärten ↔ Kestrel"
              ride ShipClass.Sozialraupe bus 0. "Sozialraupe »Gartenlinie«" "Linie G1 · Sonnengärten ↔ Kestrel"
              ride ShipClass.Taxi lake 0. "Raumtaxi »Falter«" "Goldkäfer · Seepark ↔ Kestrel"|]
        elif sector.Id = "frontier-drift" then
            // Je ein Halt an den beiden Enden. Getrennte Hin- und Rückwege
            // lassen den Messkanal, das Dachlicht und die Havel frei.
            let home x y z = EchoLayout.shelter + v x y z
            let raft x y z = EchoLayout.lippemund + v x y z
            let farm x y z = EchoLayout.gardens + v x y z
            let tank x y z = EchoLayout.oxygen + v x y z
            let rescue x y z = EchoLayout.pier + v x y z
            let wreck x y z = EchoLayout.havel + v x y z
            let tower x y z = EchoLayout.watch + v x y z
            [| service ShipClass.Sozialraupe "Wohnfähre »Lena«" "Schulweg · Ufer 3 ⇄ Lippemund" 36. 0. 14.
                   [|home 263. 15. 75.;home 382. 70. 210.;v -540. 1380. 2590.;raft -480. 240. 355.
                     raft -222. 23. 143.;raft -408. -50. -18.;v -530. 785. 1820.;home 452. -69. -129.|]
               service ShipClass.TitanGas "Gastanker »Selma«" "Titan-Gas · Atemgärten Süd ⇄ Speicher Ost" 32. 0.5 22.
                   [|farm 407. 0. 0.;farm 560. -145. -760.;v 3340. -620. -680.;tank 731. 216. 320.
                     tank 420. 0. 25.;tank 410. -64. 725.;v 2670. -1100. -200.;farm 420. -454. -535.|]
               service ShipClass.Tug "Flaschenschlepper »Aue«" "Atemluft · Speicher Ost ⇄ Ufer 3" 46. 0.23 12.
                   [|tank -220. 0. 0.;tank -570. 150. 390.;v -1040. 940. -430.;home -185. -460. -818.
                     home -270. -30. -66.;home -509. 81. -711.;v -1640. 1140. -630.;tank -802. 1390. -117.|]
               service ShipClass.Nothelfer "Rettungskutter »Greif«" "Nothelfer · Bergesteg West ⇄ Havel" 43. 0.48 16.
                   [|rescue 15. -167. 40.;rescue 273. -136. 582.;v -2340. 174. 2140.;wreck -319. 319. -240.
                     wreck -128. 21. 35.;wreck -306. 40. 214.;v -2810. -40. 2490.;rescue -127. -101. 511.|]
               service ShipClass.Taxi "Messpendel »Vega«" "Funkdienst · Peilwarte Nord ⇄ Bergesteg West" 53. 0.12 8.
                   [|tower 0. -117. -109.;tower -416. -100. -293.;v -1870. 1830. -1510.;rescue -107. 451. -602.
                     rescue -149. 121. -65.;rescue 160. 253. -436.;v -1450. 1320. -950.;tower -276. -340. -154.|]
               service ShipClass.Shuttle "Gartenfähre »Iris«" "Kulturpflege · Lippemund ⇄ Atemgärten Süd" 34. 0.46 10.
                   [|raft 218. 15. 75.;raft 401. 127. 272.;v 1850. 648. 2170.;farm -566. 225. 219.
                     farm -279. 0. 0.;farm -452. -120. -245.;v 1820. 55. 1440.;raft 416. -175. -178.|]|]
        elif sector.Id = "wracksaum" then
            // Die Pendel warten querab der Anlagen, außerhalb der Mess- und Bremsachsen.
            let home x y z = DortmondRefuge.linden.Position + v x y z
            let plant x y z = DortmondRefuge.power.Position + v x y z
            let brake x y z = DortmondTransfer.brake.Position + v x y z
            let tug x y z = DortmondTransfer.tug.Position + v x y z
            let signal x y z = DortmondTransfer.beacon.Position + v x y z
            let span x y z = DortmondRefuge.bridge.Position + v x y z
            [| service ShipClass.Sozialraupe "Schichtfähre »Weide«" "Maschinisten · Linde ⇄ Notstromwerk" 48. 0. 18.
                   [|home 590. 80. 0.;home 890. 290. -440.;v -1410. 3010. -640.;plant -460. 290. 1140.
                     plant -620. 50. 50.;plant -1190. -440. 370.;v -2350. 1930. -1100.;home 520. -210. -780.|]
               service ShipClass.Tug "Lastschlepper »Kiepe«" "Leerbehälter · Bremsstrecke West ⇄ Alke" 42. 0.43 15.
                   [|brake 515. -235. 0.;brake 1240. -370. -170.;v -2180. -1040. -3420.;tug -210. 1040. -180.
                     tug -490. 30. -85.;tug -1070. 270. 560.;v -3380. -1690. -3120.;brake 190. -845. -395.|]
               service ShipClass.Shuttle "Netzdienst »Fink«" "Leitungsprüfung · Abwurfboje 8 ⇄ Brücke 12" 51. 0.7 12.
                   [|signal -515. -65. -115.;signal -1020. -180. 235.;v 2060. -250. 380.;span 430. 1160. -570.
                     span 670. 90. -165.;span 1360. 490. -475.;v 3840. 30. 1030.;signal -410. -600. 320.|]|]
        elif sector.Id = "aether-relay" then
            // Durch den Keller des Relais, unterhalb der Registerpatrouille.
            let home x y z = ThetaLayout.homes + v x y z
            let night = line ThetaSites.homes ThetaSites.hatch 48. 10.
                            [|home 0. -55. -175.; home 85. -55. -175.; home 395. -65. -260.
                              port -1760. -650. 860.; port -650. -488. 136.; port -337. -481. -61.
                              port -84. -169. -72.; port -47. -388. 178.; port -594. -468. 587.
                              port -1980. -770. 1170.; home -198. -116. -385.; home -91. -55. -175.|]
            [|ride ShipClass.Sozialraupe night 0.17 "Nachtbus »Pausenzeichen«" "Horchschicht · Nachtzeile ↔ Theta"|]
        elif sector.Id = "kepler-yard" then
            // Docksburg-Nahverkehr mit echten Steighalten und Fluggastbrücken:
            // 1. Werft-Shuttle »Stempelkarte«: Kepler-07 ↔ Wohnschiff »Nietstadt« (8 s Halt am Pier!)
            // 2. Schicht-Taxi »Eisläufer«: Kepler-07 ↔ Randstation »Eiswarte« über dem Eiswelt-Abgrund
            // 3. Werft-Taxi »Klarlack«: Nietstadt → durch die offene Waschanlage »Klarspüler«!
            let niet x y z = KeplerHabitats.nietstadt.Position + v x y z
            let warte x y z = KeplerHabitats.eiswarte.Position + v x y z
            let shuttle =
                line KeplerHabitats.nietstadt (v 112. -10. 0.) 26. 8.
                    [| niet 138. -10. 0.; niet 210. 32. -195.; v 1420. 475. -910.
                       v 660. 390. -720.; port 270. 265. -120.; port 188. 225. -80.
                       port 148. 220. -35.; port 218. 205. 88.; v 690. 285. -260.
                       v 1440. 270. -390.; niet 145. -125. 70. |]
            let iceCab =
                line KeplerHabitats.eiswarte (v 52. 22. -24.) 34. 6.
                    [| warte 84. 22. -42.; warte 158. 42. -148.; v -1200. -265. 1240.
                       v -650. -220. 540.; port -260. -175. 360.; port -185. -155. 210.
                       port -140. -145. 135.; port -240. -170. 150.; v -800. -235. 410.
                       v -1360. -290. 1080.; warte 46. 10. -148. |]
            let washCab =
                line KeplerHabitats.nietstadt (v 68. 52. -74.) 22. 6.
                    [| niet 92. 52. -96.; v 1900. 455. -600.; v 1980. 395. -480.
                       v 1980. 380. -395.; v 1980. 380. -320.; v 1980. 380. -245.
                       v 1980. 375. -158.; v 2090. 435. -182.; v 2130. 505. -380.
                       v 2040. 525. -645.; v 1810. 515. -730. |]
            [| ride ShipClass.Sozialraupe shuttle 0.0 "Werft-Shuttle »Stempelkarte«" "Werkslinie · Nietstadt ↔ Kepler-07"
               ride ShipClass.Taxi iceCab 0.25 "Schicht-Taxi »Eisläufer«" "Randlinie · Eiswarte ↔ Kepler-07"
               ride ShipClass.Taxi washCab 0.50 "Werft-Taxi »Klarlack«" "Pendel · Nietstadt → Waschanlage Klarspüler" |]
        else [||]

    let manifests = Universe.sectors |> Array.map (fun sector ->
        Array.concat [|schedules sector; deployment sector; commuters sector|])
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

    // Die Baugruppen werden pro Typ hochgeladen. Die Bewegung in lokalen
    // Schiffskoordinaten ist eine Funktion der gespeicherten Sektorzeit.
    type private Machine =
        { Batch: int; Size: float; Position: float -> Vec3; Rotation: float -> Quat }

    type private Signal =
        | NoSignal
        | LightBar of (Vec3 * float)
        | Flow of Vec3[]
        | Furnace
        | Welding
        | Probe

    let gearMeshes = Array.append CivicMeshes.heads [|IndustryMeshes.gantry; IndustryMeshes.crane|]

    let private equipment =
        let mounted (m: CivicMeshes.Mount) =
            { Batch=int m.Head; Size=m.Size; Position=(fun _ -> m.Pivot); Rotation=(fun t -> CivicMeshes.rotation t m) }
        let gantry =
            { Batch=CivicMeshes.heads.Length; Size=1.; Position=IndustryMeshes.gantryPosition; Rotation=(fun _ -> Quat.identity) }
        let crane pivot size arc =
            { Batch=CivicMeshes.heads.Length+1; Size=size; Position=(fun _ -> pivot)
              Rotation=(fun t -> Quat.fromAxisAngle Vec3.up (arc*sin (t*0.29))) }
        let pair head size pivots =
            pivots |> Array.map (fun p -> mounted {Head=head; Pivot=p; Size=size})
        let service mounts bar = Some (Array.map mounted mounts, LightBar bar)
        models |> Array.mapi (fun i _ ->
            match enum<ShipClass> i with
            | ShipClass.Hephaistos -> Some ([|gantry|], NoSignal)
            | ShipClass.Vulcanus -> Some ([||], Furnace)
            | ShipClass.Bergmesser ->
                Some (pair CivicMeshes.Head.Roller IndustryMeshes.bergmesserScale IndustryMeshes.bergmesserRollers, NoSignal)
            | ShipClass.TitanGas -> Some ([||], Flow IndustryMeshes.titanValves)
            | ShipClass.Scrav -> Some ([|crane IndustryMeshes.scravCrane 1.16 0.39|], NoSignal)
            | ShipClass.Fabrica -> Some ([|crane IndustryMeshes.fabricaCrane 1. 0.75|], Welding)
            | ShipClass.Kraken -> Some (pair CivicMeshes.Head.Lamp 1.31 IndustryMeshes.krakenLamps, NoSignal)
            | ShipClass.MantisIV -> Some ([||], Probe)
            | ShipClass.Aesculap -> service CivicMeshes.aesculapGear CivicMeshes.aesculapBar
            | ShipClass.OrbitalSan -> Some (Array.map mounted CivicMeshes.orbitalSanGear, NoSignal)
            | ShipClass.Justitia -> Some (Array.map mounted CivicMeshes.justitiaGear, NoSignal)
            | ShipClass.Arkona -> service CivicMeshes.arkonaGear CivicMeshes.arkonaBar
            | ShipClass.Aquapura -> Some ([||], Flow CivicMeshes.aquapuraFlow)
            | ShipClass.Nothelfer -> service CivicMeshes.nothelferGear CivicMeshes.nothelferBar
            | ShipClass.IgnisIV -> service CivicMeshes.ignisGear CivicMeshes.ignisBar
            | ShipClass.Rescue3 -> service CivicMeshes.rescue3Gear CivicMeshes.rescue3Bar
            | _ -> None)

    let private equipmentCapacity count =
        rosterLimits |> Array.map (Array.sumBy (fun kind ->
            match equipment.[int kind] with
            | Some (gear,signal) -> count gear signal
            | None -> 0)) |> Array.max

    let gearCapacity = gearMeshes |> Array.mapi (fun i _ ->
        equipmentCapacity (fun gear _ -> gear |> Array.sumBy (fun m -> if m.Batch = i then 1 else 0)))

    let lampCapacity =
        let workLights = equipmentCapacity (fun _ signal ->
            match signal with
            | NoSignal -> 0
            | Furnace -> IndustryMeshes.vulcanusFurnaces.Length
            | _ -> 1)
        driveCapacity + 2*capacity + 1 + workLights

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

    /// Torfrachter einer gesperrten Linie (WIRTSCHAFT_2601AE.md, Stufe 4). Er fliegt bis vor sein Tor,
    /// bremst weich ab und wartet; wird die Linie frei, fährt er weich wieder an. Phase 0 fährt nach Plan
    /// um Shift versetzt, Phase 1 hält bei der Fahrplanzeit Stop (Mark: Ende des Bremsens), Phase 2
    /// fährt ab Mark von Stop aus wieder an. Sector nennt den Sektor, für den der Stand gilt.
    type Holding =
        { mutable Sector: int; mutable Reason: string; mutable Phase: int
          mutable Shift: float; mutable Stop: float; mutable Mark: float }

    /// Brems- und Anfahrzeit eines Torfrachters in Sekunden.
    [<Literal>]
    let HoldEase = 8.0

    let holdings () =
        Array.init capacity (fun _ -> { Sector = -1; Reason = ""; Phase = 0; Shift = 0.0; Stop = 0.0; Mark = 0.0 })

    /// Wartepunkt vor dem Tor: der Anflugpunkt der Kehre, deren Scheitel 40 m über der Mitte ihrer
    /// beiden Nachbarpunkte liegt (siehe routes). -1, wenn die Bahn keine solche Kehre hat.
    let holdPoint (lane: Route) =
        let p = lane.Points
        seq { 1 .. p.Length - 3 }
        |> Seq.tryFind (fun k -> Vec3.distance ((p.[k] + p.[k+2]) * 0.5 + v 0.0 40.0 0.0) p.[k+1] < 0.01)
        |> Option.defaultValue -1

    let private laneTime (h: Holding) time =
        match h.Phase with
        | 1 ->
            let rest = h.Mark - time
            if rest >= HoldEase then time + h.Shift
            elif rest > 0.0 then h.Stop - rest * rest / (2.0 * HoldEase)
            else h.Stop
        | 2 ->
            let d = time - h.Mark
            if d <= 0.0 then h.Stop
            elif d < HoldEase then h.Stop + d * d / (2.0 * HoldEase)
            else h.Stop + d - HoldEase * 0.5
        | _ -> time + h.Shift

    let private pace (h: Holding) time =
        match h.Phase with
        | 1 -> max 0.0 (min 1.0 ((h.Mark - time) / HoldEase))
        | 2 -> max 0.0 (min 1.0 ((time - h.Mark) / HoldEase))
        | _ -> 1.0

    /// Je Tor des Sektors ein Grund, aus dem sein Torfrachter wartet (leer: er fährt). Mit arrived gilt
    /// der Stand neu, wie beim Sprung in den Sektor: Wartende stehen sofort am Tor, alle anderen fahren
    /// nach Fahrplan. Sonst bremsen neue Wartende vor dem Tor ab, und freigegebene fahren weich an.
    let hold (holds: Holding[]) sector time (reasons: string[]) arrived =
        if arrived || (holds.Length > 0 && holds.[0].Sector <> sector) then
            for h in holds do
                h.Sector <- sector
                h.Reason <- ""
                h.Phase <- 0
                h.Shift <- 0.0
                h.Stop <- 0.0
                h.Mark <- 0.0
        let flights = manifests.[sector]
        for i in 0 .. (min reasons.Length (min holds.Length flights.Length)) - 1 do
            let h = holds.[i]
            let lane = flights.[i].Lane
            let k = holdPoint lane
            if k < 1 then h.Reason <- ""
            else
                if h.Phase = 2 && time - h.Mark >= HoldEase then
                    h.Phase <- 0
                    h.Shift <- h.Stop - h.Mark - HoldEase * 0.5
                let now = laneTime h time
                let reason = reasons.[i]
                if reason <> "" && h.Phase <> 1 then
                    let period = lane.Period
                    let basis = ((lane.Ends.[k-1] - lane.Offset) % period + period) % period
                    if arrived then
                        // Steht schon am Tor, unabhängig von der Uhr, die nach dem Laden neu laufen kann.
                        h.Stop <- basis
                        h.Mark <- -1e9
                    else
                        // Mitten im Anfahren wieder anhalten: von der jetzigen Fahrplanzeit aus weiter.
                        if h.Phase = 2 then h.Shift <- now - time
                        let stop = basis + period * ceil ((now + HoldEase * 0.5 - basis) / period)
                        h.Stop <- stop
                        h.Mark <- stop - h.Shift + HoldEase * 0.5
                    h.Phase <- 1
                elif reason = "" && h.Phase = 1 then
                    if h.Mark - time >= HoldEase then h.Phase <- 0
                    else
                        h.Phase <- 2
                        h.Stop <- now
                        h.Mark <- time
                h.Reason <- reason

    /// Lage eines Flugs mit Halt am Tor und sein Schub von 0 bis 1.
    let heldPose (holds: Holding[]) sector i flight time =
        if i < holds.Length && holds.[i].Sector = sector then
            let h = holds.[i]
            let p, q = shipPose flight (laneTime h time)
            p, q, pace h time
        else
            let p, q = shipPose flight time
            p, q, 1.0

    type Fleet =
        { Hulls: InstanceBatch[]; Gear: InstanceBatch[]; Bridge: InstanceBatch; Optic: InstanceBatch
          Scan: InstanceBatch; Contacts: Contact option[]; Holds: Holding[] }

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

    /// Platz für leere Nox-Jäger, die eine Raubwanze zurücklässt (VrakSystems.Husks).
    let private huskRoom = 9

    let create renderer =
        let hulls = models |> Array.mapi (fun i model ->
            let count = rosterLimits |> Array.map (Array.sumBy (fun kind -> if int kind = i then 1 else 0)) |> Array.max
            let count = if i >= int ShipClass.Hornisse && i <= int ShipClass.Moskito then max 2 count + huskRoom else count
            if isStealth model then StealthSkin.batch renderer model.Drives model.Radius count (model.Mesh ())
            else
                let batch = Renderer.createBatch renderer (Renderer.createMesh renderer (model.Mesh ())) count Opaque
                batch.Shininess <- if model.Aether then 50.0 else 36.0
                batch.Specular <- if model.Aether then 0.39 else 0.26
                batch)
        let gear = gearMeshes |> Array.mapi (fun i mesh ->
            Renderer.createBatch renderer (Renderer.createMesh renderer (mesh ())) gearCapacity.[i] Opaque)
        { Hulls=hulls; Gear=gear; Bridge=Renderer.createBatch renderer (Renderer.createMesh renderer (bridgeMesh ())) 3 Opaque
          Optic=Renderer.createBatch renderer (Renderer.createMesh renderer (AttendanceMeshes.head ())) 1 Opaque
          Scan=Renderer.createBatch renderer (Renderer.createMesh renderer (scanTrace ())) 1 Additive
          Contacts=Array.create capacity None; Holds=holdings () }

    /// Die Schleuse folgt dem Fahrplan. Sie ist vor Abfahrt vollständig eingefahren.
    let private passengerBridge fleet flight (dock: Platform) time position rotation =
        let lane = flight.Lane
        let t = (time+lane.Offset)%lane.Period
        let u = min 1. (min t (lane.Stops.[0]-t)/1.4)
        if u>0. then
            let bus = flight.Class=ShipClass.Sozialraupe
            let door = if bus then NeighbourhoodMeshes.sozialraupeDoor else NeighbourhoodMeshes.taxiDoor
            let span = position+Quat.rotateVec3 rotation door-dock.Hatch
            let length = Vec3.length span * (u*u*(3.-2.*u))
            InstanceBatch.push fleet.Bridge dock.Hatch (Quat.lookRotation -span dock.Up)
                (v 1.24 1.24 length) 1. 1. 1. 0.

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

    let internal pushEquipment fleet (ship: Contact) time halo =
        match equipment.[int ship.Class] with
        | None -> ()
        | Some (gear,signal) ->
            let p,q,k = ship.Position,ship.Rotation,ship.Scale
            for m in gear do
                let pivot = p + Quat.rotateVec3 q (m.Position time*k)
                let rotation = q * m.Rotation time
                InstanceBatch.push fleet.Gear.[m.Batch] pivot rotation (Vec3.one*(k*m.Size)) 1. 1. 1. 0.
            match signal with
            | LightBar ((_,size) as lights) ->
                let phase = time % 1.2
                let flash = phase % 0.6
                if flash < 0.11 || (flash > 0.18 && flash < 0.26) then
                    let red = phase < 0.6
                    let lens = CivicMeshes.barLens lights (if red then -1. else 1.) + Vec3.up*(size*0.34)
                    let r,g,b = if red then 1.44,0.10,0.05 else 0.11,0.57,1.52
                    halo p q (lens*k) (size*k*3.1) r g b
            | Flow bank ->
                let active = int (abs time*2.5) % bank.Length
                halo p q (bank.[active]*k) (k*2.34) 0.12 0.92 1.18
            | Furnace ->
                for port in IndustryMeshes.vulcanusFurnaces do
                    let heat = 1. + 0.13*sin (time*2.4+port.X) + 0.04*sin (time*8.)
                    halo p q (port*k) (k*14.*heat) 1.32 0.41 0.07
            | Welding ->
                let tips = IndustryMeshes.fabricaWelds
                let t = abs time*0.85
                if t%1. < 0.64 then
                    let size = 2.8 + 0.65*sin (t*43.) + 0.41*sin (t*73.)
                    halo p q (tips.[int t%tips.Length]*k) (size*k) 0.52 0.86 1.42
            | Probe ->
                let pulse = 0.5 + 0.5*sin (time*3.1)
                halo p q (IndustryMeshes.mantisProbe*k) (k*(0.39+0.29*pulse)) 0.14 0.66 1.28
            | NoSignal -> ()

    let clear fleet =
        for hull in fleet.Hulls do InstanceBatch.clear hull
        for batch in fleet.Gear do InstanceBatch.clear batch
        InstanceBatch.clear fleet.Bridge
        InstanceBatch.clear fleet.Optic
        InstanceBatch.clear fleet.Scan
        Array.fill fleet.Contacts 0 fleet.Contacts.Length None

    let push fleet sector seed time player eye flame halo =
        clear fleet
        if sector >= 0 then
            let flights = manifests.[sector]
            for i in 0..flights.Length-1 do
                let flight = flights.[i]
                let p,q,pace = heldPose fleet.Holds sector i flight time
                let model = models.[int flight.Class]
                let name, detail =
                    if carriesArcLance flight.Class then
                        model.Name, flight.Callsign + " · Kettenblitz-Lanze · " + flight.Duty
                    elif model.FleetRole <> "" then
                        model.Name, flight.Callsign + " · " + flight.Duty
                    elif flight.Callsign <> "" then flight.Callsign, flight.Duty
                    else model.Name, (if model.Aether then "AETHER" else "Zivil")
                let thrust =
                    match flight.Lane.Platform with
                    | None -> pace
                    | Some dock ->
                        passengerBridge fleet flight dock time p q
                        let next,_ = shipPose flight (time+0.1)
                        min 1. (Vec3.distance p next/1.5)
                let waiting = if i < fleet.Holds.Length && fleet.Holds.[i].Sector = sector then fleet.Holds.[i].Reason else ""
                let detail =
                    if waiting = "" then (if thrust<0.03 then detail+" · Halt" else detail)
                    elif thrust<0.03 then detail + " · wartet am Tor · " + waiting
                    else detail + " · fliegt ans Tor · " + waiting
                fleet.Contacts.[i] <- Some { Class=flight.Class; Position=p; Rotation=q; Scale=1.; Thrust=thrust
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
                    pushEquipment fleet ship (time + float i*0.37) halo
                    let flare = 1.0 + 0.08*sin (time*3.2 + float i)
                    let lampLimit = if model.FleetRole <> "" || equipment.[int ship.Class].IsSome then min 2.8 (model.Radius*0.18) else 2.8
                    let lamp = min lampLimit (1.1 + Vec3.distance eye p*0.002) * ship.Scale
                    let red,green,blue =
                        if isStealth model then 0.18,0.85,1.42
                        elif isNox model then 1.38,0.36,0.08
                        elif isFta model then 1.38,0.61,0.23
                        elif equipment.[int ship.Class].IsSome && ship.Class <> ShipClass.Aquapura then 1.32,0.64,0.19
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
