namespace SpaceEngine

// =====================================================================================
//  RescueHunter.fs  -  Der Käfer im Gefecht an der Martha
//
//  Er kämpft in drei Anflügen. Hat er genug abbekommen, taucht er hinter der Martha weg, lädt
//  dort seinen Schild und greift von einer anderen Seite wieder an: erst die Schleuse, dann
//  Vier, dann Silex. Nach dem dritten Anflug flieht er schwer beschädigt.
// =====================================================================================

[<RequireQualifiedAccess>]
module RescueHunter =
    module R = SilexRescue

    /// Rest der Hülle, bei dem er den Anflug abbricht. Beim letzten flieht er.
    let gates = [| 0.68; 0.40; 0.16 |]
    /// Solange er in Deckung fliegt, frisst sein Schild die Treffer. Erst der nächste Anflug zählt wieder.
    let private floorOf (s: R.State) (bug: Ship) =
        let h = s.Hunt
        gates.[max 0 (min (gates.Length-1) (if h.Hide > 0. then h.Round-1 else h.Round))] * bug.MaxHull
    let beaten (s: R.State) = s.Hunt.Round >= gates.Length

    let hideTime = 6.5
    let private shelterCharge = 0.85

    let arm (bug: Ship) =
        EnemyProfiles.configure bug EnemyRole.Gunship 1
        bug.ObbHalf <- ShipHardpoints.kharObbHalf
        bug.ObbCenter <- ShipHardpoints.kharObbCenter
        bug.Radius <- ShipHardpoints.kharRadius
        bug.GunLeft <- ShipHardpoints.kharGunLeft
        bug.GunRight <- ShipHardpoints.kharGunRight
        bug.MaxHull <- 680.
        bug.MaxShield <- 120.
        bug.CruiseSpeed <- 84.
        bug.BoostSpeed <- 58.
        bug.MaxPitchRate <- 1.7
        bug.MaxYawRate <- 1.45
        bug.MaxRollRate <- 1.8
        bug.LaserDamage <- 14.
        bug.FireInterval <- 0.22
        // Im Gefecht lädt er langsam. Den Schild füllt er hinter der Martha auf.
        bug.ShieldRate <- 5.

    let private coldDamage, coldInterval = 0.6, 1.4

    /// Silex' Jäger lag Stunden kalt. Seine Lanzen haben noch nicht die volle Leistung, also macht
    /// Vier am Anfang die Arbeit.
    let coldStart (s: R.State) (mate: Ship) =
        s.Hunt.Cold <- true
        mate.LaserDamage <- mate.LaserDamage*coldDamage
        mate.FireInterval <- mate.FireInterval*coldInterval

    /// Zieht sich das Gefecht, hilft sie mit voller Leistung.
    let warmUp (s: R.State) (mate: Ship) =
        if s.Hunt.Cold then
            s.Hunt.Cold <- false
            mate.LaserDamage <- mate.LaserDamage/coldDamage
            mate.FireInterval <- mate.FireInterval/coldInterval

    let engage (s: R.State) =
        let h = s.Hunt
        h.Round <- 0
        h.Prey <- R.Hatch
        h.Patience <- 12.
        h.Hide <- 0.
        h.BreakAway <- 0.
        h.Marked <- 0.
        h.Jink <- 0.
        h.Decoyed <- false
        h.Toll <- 0.
        h.Aim <- 0.

    let private center = fst R.clinicHull

    /// Führt der direkte Weg durch den Rumpf der Martha, geht es außen herum.
    let private detour (from: Vec3) (goal: Vec3) =
        let a,b = from-center, goal-center
        let span = Vec3.length (b-a)
        let mutable closest = 36.
        let mutable way = goal
        for i = 1 to 12 do
            let t = float i / 12.
            // Kurz vor dem Ziel gilt das Ziel selbst, auch wenn es an der Schleuse liegt.
            if (1.-t)*span > 24. then
                let p = Vec3.lerp a b t
                let axis = Vec3(0.,0.,max -50. (min 50. p.Z))
                let out = p-axis
                let d = Vec3.length out
                if d < closest then
                    closest <- d
                    way <- center + axis + (if d > 0.5 then out*(1./d) else Vec3.up)*56.
        way

    /// Vom Spieler aus gesehen hinter der Martha.
    let private shelter (player: Vec3) (bug: Vec3) =
        let d = center-player
        let flat = Vec3(d.X,d.Y,0.)
        let side = if Vec3.length flat > 6. then Vec3.normalize flat else Vec3.up
        center + side*70. + Vec3.unitZ*max -36. (min 36. (bug.Z-center.Z))

    /// Trifft er von hier aus sein Ziel, oder liegt eines der großen Schiffe dazwischen?
    let private clearShot (from: Vec3) (goal: Vec3) =
        let mutable free = true
        for i = 1 to 11 do
            if R.solid (Vec3.lerp from goal (float i/12.)) then free <- false
        free

    /// Wen er als Nächstes jagt, wenn er die Geduld verliert.
    let private turnOn (h: R.Hunt) prey patience =
        h.Prey <- prey
        h.Patience <- patience
        h.Toll <- 0.

    /// Mehr als dieses Stück von Schild und Hülle holt er sich in einem Anflug nicht. Danach dreht er ab.
    let bite = 0.42
    let private sated (h: R.Hunt) (ship: Ship) =
        let strength = ship.Hull+ship.Shield
        h.Toll <- max h.Toll strength
        h.Toll-strength > bite*(ship.MaxHull+ship.MaxShield)

    /// Wo die Beute gerade ist, wie schnell sie fliegt und wie nah er an ihr vorbeizieht.
    let private quarry (h: R.Hunt) (player: Ship) (mate: Ship option) =
        match h.Prey,mate with
        | R.Hatch,_ -> R.clinic+Vec3(27.,4.,0.),Vec3.zero,56.
        | R.Mate,Some ship -> ship.Position,ship.Velocity,50.
        | _ -> player.Position,player.Velocity,58.

    let steer (s: R.State) (world: World) dt =
        let player,wing,bug = world.Player,world.Wingman,world.Enemies.[0]
        let h,c = s.Hunt,bug.Controls
        let forward = Quat.forward bug.Rotation
        c.Fire <- false
        c.Brake <- false
        if s.Phase = R.Withdraw || s.Time > 75. then wing |> Option.iter (warmUp s)
        let drive throttle boost =
            c.Throttle <- throttle
            c.Boost <- boost
        let head (direction: Vec3) reach gain =
            // Liegt die Martha im Weg, geht es um sie herum.
            let ahead = bug.Position+direction*reach
            let way = detour bug.Position ahead
            if Vec3.distanceSq way ahead < 1. then AI.steerTowards bug direction gain
            else AI.steerTowards bug (Vec3.normalize (way-bug.Position)) 2.2
        if s.Phase = R.Withdraw then
            // Hinaus in den tiefen Raum, weg von Kestrel.
            head (Vec3.normalize (Vec3(260.,300.,-700.))) 150. 1.7
            drive 1. true
        elif h.Hide > 0. then
            h.Hide <- h.Hide-dt
            let spot = shelter player.Position bug.Position
            let left = Vec3.distance spot bug.Position
            AI.steerTowards bug (Vec3.normalize (detour bug.Position spot-bug.Position)) 2.2
            drive (if left > 34. then 1. else 0.45) (left > 60.)
            bug.Shield <- min (shelterCharge*bug.MaxShield) (bug.Shield + shelterCharge*bug.MaxShield/hideTime*dt)
            if h.Hide <= 0. then
                if h.Round = 1 then turnOn h R.Pilot 17. else turnOn h R.Mate 14.
        else
            h.Patience <- h.Patience-dt
            h.BreakAway <- max 0. (h.BreakAway-dt)
            h.Jink <- max 0. (h.Jink-dt)
            // Wer ihn von der Schleuse schießt, hat ihn selbst am Hals.
            if h.Prey = R.Hatch && bug.Hull < 0.9*bug.MaxHull then h.Patience <- min h.Patience 1.
            // Qualmt Silex, drängt Vier ihn ab: Er lässt von ihr ab und geht auf Vier los.
            let mate = wing |> Option.filter (fun ship -> ship.Alive && ship.Hull > 0.6*ship.MaxHull)
            if h.Prey = R.Mate && mate.IsNone then turnOn h R.Pilot 14.
            // Qualmt Vier, lockt Silex ihn einmal weg. In der Zeit kommt der Schild wieder hoch.
            if h.Prey = R.Pilot && mate.IsSome && not h.Decoyed && R.smoking player then
                h.Decoyed <- true
                turnOn h R.Mate 14.
            if h.Patience <= 0. && h.BreakAway > 0. then
                match h.Round,h.Prey with
                | 0,R.Hatch -> turnOn h R.Pilot 17.
                | 0,_ -> turnOn h R.Hatch 11.
                | _,R.Pilot when mate.IsSome -> turnOn h R.Mate 9.
                | _ -> turnOn h R.Pilot 14.
            let point,velocity,passAt = quarry h player mate
            let offset = point-bug.Position
            let distance = Vec3.length offset
            let flight =
                let v = velocity-bug.Velocity
                Ballistics.interceptTime offset.X offset.Y offset.Z v.X v.Y v.Z (Combat.LaserSpeed*bug.BoltSpeedScale)
            let lead = Vec3.normalize (offset+(velocity-bug.Velocity)*max 0. flight)
            let facing = Vec3.dot forward lead
            // Liegt er im Umdrehen zu lange vor deinen Rohren, schlägt er einen Haken.
            let toBug = bug.Position-player.Position
            let range = Vec3.length toBug
            let sighted = range < 330. && Vec3.dot (Quat.forward player.Rotation) toBug > 0.9965*range
            h.Marked <- if sighted then h.Marked+dt elif h.Marked > 0. then max 0. (h.Marked-2.*dt) else min 0. (h.Marked+dt)
            if h.Marked > 1. && h.Jink <= 0. && facing < 0.7 then
                h.Jink <- 0.6
                h.JinkSide <- -h.JinkSide
                h.Marked <- -3.
            let full =
                match h.Prey,mate with
                | R.Pilot,_ -> sated h player
                | R.Mate,Some ship -> sated h ship
                | _ -> false
            if h.BreakAway <= 0. && (full || distance < passAt || (distance < 120. && facing < 0.)) then
                // Vorbei. Erst Abstand holen, dann der nächste Anflug.
                h.BreakAway <- 3.3
                h.Toll <- 0.
                h.Aim <- 0.
                h.JinkSide <- -h.JinkSide
                let out = bug.Position-center
                h.BreakTo <- Vec3.normalize (forward + Vec3.normalize (Vec3(out.X,out.Y,0.01))*0.45 + Vec3.up*(0.28*h.JinkSide))
            elif h.BreakAway > 0. && distance > 290. then h.BreakAway <- 0.
            if h.Jink > 0. then
                head (Vec3.normalize (forward+Quat.right bug.Rotation*(0.95*h.JinkSide)+Quat.up bug.Rotation*0.4)) 150. 1.7
                drive 1. true
            elif h.BreakAway > 0. then
                head h.BreakTo 150. 1.7
                drive 1. (h.BreakAway > 0.9)
            else
                // Auf den letzten Metern zieht er daneben vorbei, statt zu rammen.
                let side = Quat.right bug.Rotation*(17.*h.JinkSide)
                let near = distance < passAt+16.
                head (if near then Vec3.normalize (offset+side) else lead) (max 30. (min 150. (distance-24.))) 3.
                // Gewendet wird langsam und auf der Stelle, angeflogen mit vollem Schub.
                drive (if facing < 0.4 then 0.2 elif facing < 0.85 then 0.5 elif distance > 190. then 1. else 0.8) (facing > 0.95 && distance > 330.)
                c.Brake <- facing < 0.4 && Vec3.length bug.Velocity > 34.
                bug.Convergence <- distance
                // Kurze Stöße. Dazwischen bleibt Zeit, aus der Schusslinie zu rollen.
                if s.Time >= 1.35 && distance < 310. && facing > 0.9945 && clearShot bug.Position point then
                    c.Fire <- h.Aim % 1.6 < 1.2
                    h.Aim <- h.Aim+dt
        // Er will sie abschießen, nicht rammen. Erst kurz davor weicht er aus, bis dahin hält er drauf.
        let close (ship: Ship) = Vec3.distance ship.Position bug.Position < 80.
        if close player || (wing |> Option.exists close) then AI.avoidShips world bug

    /// Nach jedem Physikschritt. An der Schwelle endet ein Anflug, die Hülle fällt nicht darunter.
    let settle (s: R.State) (bug: Ship) =
        let h = s.Hunt
        let floor = floorOf s bug
        if not bug.Alive then h.Round <- gates.Length
        elif bug.Hull <= floor then
            bug.Hull <- floor
            if not (beaten s) && h.Hide <= 0. then
                h.Round <- h.Round+1
                h.BreakAway <- 0.
                h.Jink <- 0.
                if not (beaten s) then
                    h.Hide <- hideTime
                    bug.Shield <- max bug.Shield (0.35*bug.MaxShield)

    /// Schüsse enden am Rumpf der beiden großen Schiffe. Dahinter ist man sicher, auch der Käfer.
    let absorb (world: World) =
        let pool = world.Lasers
        let mutable i = 0
        while i < pool.Count do
            let o = i*LaserPool.Stride
            let at k = float pool.Data.[o+k]
            let p = Vec3(at 0,at 1,at 2)
            if R.solid p then
                Effects.burst world ParticleKind.Glow 2 p.X p.Y p.Z 0. 0. 0. 0.3 3. 11. 0.10 0.32 0.2 0.5 1.2 0.7 0.25
                LaserPool.kill pool i
            else i <- i+1
