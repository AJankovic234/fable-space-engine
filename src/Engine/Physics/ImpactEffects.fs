namespace SpaceEngine

open System
open Fable.Core

// -------------------------------------------------------------------------------------
//  Effekte: Partikel-Explosionen und Lichtblitze (alles aus den Pools)
// -------------------------------------------------------------------------------------

module Effects =

    let private direction = JS.Constructors.Float32Array.Create 3

    /// Gleichverteilte Zufallsrichtung nach direction[0..2] (ohne Vec3-Objekt).
    let private randomDirection (rng: Rng) =
        let z = rng.Range(-1.0, 1.0)
        let angle = rng.Range(0.0, 2.0 * Math.PI)
        let r = sqrt (1.0 - z * z)
        direction.[0] <- float32 (r * cos angle)
        direction.[1] <- float32 (r * sin angle)
        direction.[2] <- float32 z

    /// Wirft `count` Partikel aus einem Punkt (mit `spread` als Streuradius) in
    /// zufaellige Richtungen; (vx, vy, vz) ist die mitgegebene Grundgeschwindigkeit.
    let burst
        (world: World)
        (kind: int)
        (count: int)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (spread: float)
        (speedMin: float)
        (speedMax: float)
        (lifeMin: float)
        (lifeMax: float)
        (sizeMin: float)
        (sizeMax: float)
        (r: float)
        (g: float)
        (b: float)
        =
        let rng = world.Rng

        for _ in 1..count do
            randomDirection rng
            let dx = float direction.[0]
            let dy = float direction.[1]
            let dz = float direction.[2]
            let speed = rng.Range(speedMin, speedMax)
            let offset = spread * rng.NextFloat()

            ParticlePool.spawn
                world.Particles
                kind
                (x + dx * offset)
                (y + dy * offset)
                (z + dz * offset)
                (vx + dx * speed)
                (vy + dy * speed)
                (vz + dz * speed)
                (rng.Range(lifeMin, lifeMax))
                (rng.Range(sizeMin, sizeMax))
                r
                g
                b

    /// Setzt einen Lichtblitz in den schwaechsten der festen Licht-Plaetze.
    let flash
        (world: World)
        (x: float)
        (y: float)
        (z: float)
        (range: float)
        (r: float)
        (g: float)
        (b: float)
        (intensity: float)
        =
        let f = world.Flashes
        let mutable slot = 0
        let mutable weakest = Double.MaxValue

        for i in 0 .. Flashes.Slots - 1 do
            let current = float f.[i * Flashes.Stride + 7]

            if current < weakest then
                weakest <- current
                slot <- i

        if intensity > weakest then
            let o = slot * Flashes.Stride
            f.[o] <- float32 x
            f.[o + 1] <- float32 y
            f.[o + 2] <- float32 z
            f.[o + 3] <- float32 range
            f.[o + 4] <- float32 r
            f.[o + 5] <- float32 g
            f.[o + 6] <- float32 b
            f.[o + 7] <- float32 intensity

    /// Lichtblitze klingen exponentiell ab.
    let updateFlashes (world: World) (dt: float) =
        let f = world.Flashes
        let decay = exp (-5.0 * dt)

        for i in 0 .. Flashes.Slots - 1 do
            let o = i * Flashes.Stride + 7
            let v = float f.[o] * decay
            f.[o] <- float32 (if v < 0.02 then 0.0 else v)

    /// Wie burst, aber als Kegel um die Richtung (nx, ny, nz): spread 0 ist ein Strahl,
    /// 1 etwa ein Halbraum, groessere Werte naehern sich der Kugel.
    let cone
        (world: World)
        (kind: int)
        (count: int)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (nx: float)
        (ny: float)
        (nz: float)
        (spread: float)
        (speedMin: float)
        (speedMax: float)
        (lifeMin: float)
        (lifeMax: float)
        (sizeMin: float)
        (sizeMax: float)
        (r: float)
        (g: float)
        (b: float)
        =
        let rng = world.Rng

        for _ in 1..count do
            randomDirection rng
            let mutable dx = nx + float direction.[0] * spread
            let mutable dy = ny + float direction.[1] * spread
            let mutable dz = nz + float direction.[2] * spread
            let length = sqrt (dx * dx + dy * dy + dz * dz)

            if length > 1e-4 then
                dx <- dx / length
                dy <- dy / length
                dz <- dz / length
            else
                dx <- nx
                dy <- ny
                dz <- nz

            let speed = rng.Range(speedMin, speedMax)

            ParticlePool.spawn
                world.Particles
                kind
                x
                y
                z
                (vx + dx * speed)
                (vy + dy * speed)
                (vz + dz * speed)
                (rng.Range(lifeMin, lifeMax))
                (rng.Range(sizeMin, sizeMax))
                r
                g
                b

    /// Drosselfaktor fuer kosmetische Partikel (siehe CombatVfx.throttle).
    let private thrift (world: World) =
        CombatVfx.throttle world.Particles.Count world.Particles.Capacity

    /// Kleiner Funkenregen an einem Einschlagpunkt.
    let sparks (world: World) (x: float) (y: float) (z: float) (count: int) (r: float) (g: float) (b: float) =
        let n = CombatVfx.scaled count (thrift world)
        burst world ParticleKind.Streak n x y z 0.0 0.0 0.0 0.2 10.0 38.0 0.15 0.45 0.10 0.22 r g b
        ParticleRecipes.sparks world.Time x y z count r g b

    /// Stossring. Normale (0, 0, 0) richtet ihn zur Kamera aus.
    let ring (world: World) x y z vx vy vz nx ny nz (life: float) (size: float) (r: float) (g: float) (b: float) =
        ParticlePool.spawnAxis world.Particles ParticleKind.Ring x y z vx vy vz life size r g b nx ny nz

    /// Stossring in einer zufaelligen Ebene.
    let private tiltedRing (world: World) x y z vx vy vz life size r g b =
        randomDirection world.Rng
        ring world x y z vx vy vz (float direction.[0]) (float direction.[1]) (float direction.[2]) life size r g b

    /// Stossring in einer schraegen Ebene, die aus dem Ort folgt statt aus dem Zufall der
    /// Welt: die Zufallsfolge der Simulation bleibt, wie sie ohne den Ring waere.
    let private slantedRing (world: World) x y z vx vy vz life size r g b =
        let turn = x * 0.731 + y * 1.337 + z * 0.519
        let nz = sin (x * 1.113 - y * 0.417 + z * 0.893)
        let flat = sqrt (Math.Max(0.0, 1.0 - nz * nz))
        ring world x y z vx vy vz (flat * cos turn) (flat * sin turn) nz life size r g b

    /// Huellentreffer: Funkenfaecher von der Oberflaeche weg, gluehende Splitter, Einschlagblitz.
    /// (nx, ny, nz) ist die Oberflaechennormale, (vx, vy, vz) die Geschwindigkeit des Ziels.
    let hullHit (world: World) x y z nx ny nz vx vy vz (radius: float) (damage: float) =
        let scale = CombatVfx.hitScale radius
        let count = CombatVfx.scaled (CombatVfx.hitSparks radius damage) (thrift world)
        let thick = sqrt scale
        cone world ParticleKind.Streak count x y z vx vy vz nx ny nz 0.9 18.0 (48.0 + 10.0 * scale) 0.15 0.5 (0.10 * thick) (0.20 * thick) 1.6 0.9 0.35
        // Gluehende Splitter: langsamer, groesser, kuehlen lange nach
        cone world ParticleKind.Streak (1 + count / 4) x y z vx vy vz nx ny nz 0.7 6.0 22.0 0.5 1.1 (0.16 * thick) (0.28 * thick) 1.5 0.5 0.12
        ParticlePool.spawn world.Particles ParticleKind.Debris x y z (vx + nx * 9.0) (vy + ny * 9.0) (vz + nz * 9.0) 1.4 (0.14 * scale) 0.30 0.30 0.34
        ParticlePool.spawn world.Particles ParticleKind.Glow x y z vx vy vz 0.11 (1.3 * scale) 1.7 1.1 0.55
        flash world x y z (10.0 + 4.0 * scale) 1.0 0.7 0.4 1.6
        ParticleRecipes.hullHit world.Time x y z nx ny nz vx vy vz radius damage

    /// Schildtreffer: die Blase leuchtet an der Trefferstelle auf - zwei Ringe laufen
    /// ueber die Schildflaeche, dazu ein kurzer Kern und wenige blaue Funken.
    let shieldHit (world: World) x y z nx ny nz vx vy vz (radius: float) (strength: float) =
        let scale = CombatVfx.hitScale radius
        let px = x + nx * 0.25
        let py = y + ny * 0.25
        let pz = z + nz * 0.25
        ring world px py pz vx vy vz nx ny nz 0.26 (1.5 * scale) (0.45*strength) (1.05*strength) (1.9*strength)
        ring world px py pz vx vy vz nx ny nz 0.42 (2.9 * scale) (0.16*strength) (0.50*strength) (1.05*strength)
        ParticlePool.spawn world.Particles ParticleKind.Glow px py pz vx vy vz 0.13 (1.5 * scale) 0.55 1.1 1.9
        cone world ParticleKind.Streak (CombatVfx.scaled 5 (thrift world)) px py pz vx vy vz nx ny nz 1.6 10.0 30.0 0.12 0.32 0.09 0.16 0.4 0.85 1.6
        flash world x y z (10.0 + 4.0 * scale) 0.3 0.7 1.0 1.6
        ParticleRecipes.shieldHit world.Time x y z nx ny nz vx vy vz radius

    /// Lichtblitz an einer Rohrmuendung. Den farbigen Muendungsstern zeichnet Main
    /// aus dem jungen Bolt (Farbe der Quelle).
    let muzzleFlash (world: World) x y z (size: float) (player: bool) =
        if player then flash world x y z (8.0 + size * 5.0) 0.45 1.0 0.85 1.1
        else flash world x y z (8.0 + size * 5.0) 1.0 0.42 0.2 0.9

    /// Feuerball-Baustein mit Radius `s`: Feuer, heisser Kern, kurzer Lichtpuls.
    let private fireball (world: World) x y z vx vy vz (s: float) (fire: int) (core: int) =
        // Grosse Feuerbaelle stehen laenger; viele ueberlagerte Scheiben werden gedimmt,
        // damit Struktur bleibt statt einer weissen Flaeche.
        let slow = 0.8 + Math.Min(1.6, s * 0.04)
        let dim = if fire > 30 then 0.7 else 1.0
        burst world ParticleKind.Glow fire x y z vx vy vz (s * 0.5) (1.0 + s * 0.3) (4.0 + s * 1.4) (0.4 * slow) (1.0 * slow) (s * 0.45) s dim (0.5 * dim) (0.14 * dim)
        burst world ParticleKind.Glow core x y z vx vy vz (s * 0.2) 0.5 (2.0 + s * 0.4) (0.22 * slow) (0.45 * slow) (s * 0.8) (s * 1.4) 1.6 1.4 1.0
        ParticlePool.spawn world.Particles ParticleKind.Glow x y z vx vy vz (0.16 * slow) (s * 3.0) 1.2 1.05 0.8

    /// Funken (schnell, kurz) und gluehende Splitter (langsam, lang) einer Explosion.
    let private shrapnel (world: World) x y z vx vy vz (s: float) (sparkCount: int) (shards: int) =
        let thick = 1.0 + Math.Min(2.0, s * 0.05)
        burst world ParticleKind.Streak sparkCount x y z vx vy vz (s * 0.3) 25.0 (70.0 + s * 3.0) 0.4 (1.0 + thick * 0.3) (0.10 * thick) (0.24 * thick) 1.5 1.0 0.45
        burst world ParticleKind.Streak shards x y z vx vy vz (s * 0.4) 8.0 (30.0 + s * 1.5) 0.8 (1.4 + thick * 0.5) (0.16 * thick) (0.32 * thick) 1.5 0.55 0.12

    /// Kleine Wrackteile und grosse, traege Rumpfbrocken.
    let private wreckage (world: World) x y z vx vy vz (s: float) (debris: int) (chunks: int) =
        let grow = 1.0 + Math.Min(3.0, s * 0.08)
        burst world ParticleKind.Debris debris x y z vx vy vz (s * 0.4) 8.0 (36.0 + s) 1.5 3.5 (0.2 * grow) (0.6 * grow) 0.32 0.32 0.36
        burst world ParticleKind.Debris chunks x y z vx vy vz (s * 0.5) 2.0 (8.0 + s * 0.5) 3.5 6.0 (s * 0.12) (s * 0.28) 0.24 0.25 0.29

    /// Nachgluehende Wolken.
    let private afterglow (world: World) x y z vx vy vz (s: float) (count: int) =
        let slow = 0.8 + Math.Min(1.2, s * 0.03)
        burst world ParticleKind.Smoke count x y z vx vy vz (s * 0.6) 1.0 (3.0 + s * 0.5) (1.6 * slow) (3.2 * slow) (s * 0.5) s 0.36 0.13 0.05

    /// Kleine Schiffe: ein schneller Feuerball mit Funken und Truemmern.
    let private blastLight (world: World) x y z vx vy vz (s: float) =
        let r = CombatVfx.recipe CombatVfx.TierLight
        fireball world x y z vx vy vz (s * 1.25) r.Fire r.Core
        shrapnel world x y z vx vy vz s r.Sparks r.Shards
        wreckage world x y z vx vy vz s r.Debris r.Chunks
        ring world x y z vx vy vz 0.0 0.0 0.0 0.24 (s * 4.5) 0.09 0.045 0.016
        // Zweite, langsamere Druckwelle in einer eigenen Ebene: gibt der Explosion Tiefe
        slantedRing world x y z vx vy vz 0.48 (s * 6.0) 0.065 0.029 0.013
        flash world x y z (s * r.FlashRange) 1.0 0.62 0.25 r.FlashIntensity
        ParticleRecipes.blast world.Time CombatVfx.TierLight x y z vx vy vz s 1.0

    /// Folgeexplosion (CombatVfx.SecondaryParticles Partikel).
    let private secondary (world: World) x y z vx vy vz (s: float) =
        fireball world x y z vx vy vz s 9 3
        shrapnel world x y z vx vy vz s 12 5
        flash world x y z (12.0 + s * 14.0) 1.0 0.66 0.3 3.5
        ParticleRecipes.secondary world.Time x y z vx vy vz s

    /// Hauptexplosion schwerer Schiffe und Kernbruch der Grossschiffe
    /// (CombatVfx.finaleParticles Partikel).
    let private finale (world: World) (tier: int) x y z vx vy vz (s: float) =
        ParticleRecipes.finale world.Time tier x y z vx vy vz s

        if tier >= CombatVfx.TierCruiser then
            fireball world x y z vx vy vz (s * 0.8) 90 20
            shrapnel world x y z vx vy vz s 140 50
            wreckage world x y z vx vy vz s 40 0
            afterglow world x y z vx vy vz s 40
            tiltedRing world x y z vx vy vz 1.7 (s * 8.0) 1.0 0.62 0.3
            tiltedRing world x y z vx vy vz 2.2 (s * 5.5) 0.5 0.25 0.12
            ring world x y z vx vy vz 0.0 0.0 0.0 0.45 (s * 3.5) 0.8 0.74 0.6
            flash world x y z (s * 14.0) 1.0 0.8 0.55 12.0
        elif tier = CombatVfx.TierCapital then
            fireball world x y z vx vy vz (s * 1.15) 44 10
            shrapnel world x y z vx vy vz s 90 30
            wreckage world x y z vx vy vz s 20 0
            afterglow world x y z vx vy vz s 22
            tiltedRing world x y z vx vy vz 1.1 (s * 7.0) 1.0 0.62 0.3
            tiltedRing world x y z vx vy vz 1.5 (s * 4.5) 0.5 0.25 0.12
            ring world x y z vx vy vz 0.0 0.0 0.0 0.35 (s * 3.5) 0.8 0.74 0.6
            flash world x y z (s * 22.0) 1.0 0.8 0.55 11.0
        else
            fireball world x y z vx vy vz (s * 1.15) 26 7
            shrapnel world x y z vx vy vz s 44 14
            wreckage world x y z vx vy vz s 10 0
            afterglow world x y z vx vy vz s 10
            tiltedRing world x y z vx vy vz 0.7 (s * 6.5) 0.32 0.17 0.08
            ring world x y z vx vy vz 0.0 0.0 0.0 0.3 (s * 5.0) 0.18 0.1 0.05
            flash world x y z (s * 26.0) 1.0 0.68 0.32 9.0

    /// Mehrstufige Zerstoerung. Die erste Stufe verdeckt das verschwindende Modell
    /// (Feuerbaelle entlang der Rumpfachse von `aft` bis `fore`, Radius `girth`),
    /// Zuender loesen danach Folgeexplosionen und die Hauptexplosion (Groesse `size`) aus.
    let private breakup (world: World) (tier: int) x y z vx vy vz ax ay az (aft: float) (fore: float) (girth: float) (size: float) =
        let r = CombatVfx.recipe tier
        let rng = world.Rng
        let points = CombatVfx.blastPoints tier
        // Grossschiffe verschwinden auf ganzer Laenge: groessere Baelle schliessen die Luecken
        let swell = if tier >= CombatVfx.TierCapital then 1.4 else 1.0

        for k in 0 .. points - 1 do
            let t = aft + (fore - aft) * (float k + 0.5) / float points
            let px = x + ax * t
            let py = y + ay * t
            let pz = z + az * t
            fireball world px py pz vx vy vz (girth * swell) (r.Fire / points) (Math.Max(1, r.Core / points))
            shrapnel world px py pz vx vy vz girth (r.Sparks / points) (r.Shards / points)
            wreckage world px py pz vx vy vz girth (r.Debris / points) (r.Chunks / points)
            afterglow world px py pz vx vy vz girth (r.Smoke / points)
            ParticleRecipes.blast world.Time tier px py pz vx vy vz girth (1.0 / float points)

        // Erst beim Kernbruch wird die Druckfront hell. Davor bleibt der Rumpf sichtbar.
        ring world x y z vx vy vz 0.0 0.0 0.0 0.3 (girth * 5.0) 0.10 0.058 0.022
        slantedRing world x y z vx vy vz 0.62 (girth * 6.5) 0.085 0.039 0.016
        flash world x y z (size * r.FlashRange) 1.0 0.62 0.25 r.FlashIntensity

        for i in 0 .. r.Secondaries - 1 do
            let t = rng.Range(aft, fore)
            randomDirection rng
            let offset = girth * 0.7 * rng.NextFloat()
            let dx = float direction.[0]
            let dy = float direction.[1]
            let dz = float direction.[2]

            ParticlePool.spawn
                world.Particles
                ParticleKind.Fuse
                (x + ax * t + dx * offset)
                (y + ay * t + dy * offset)
                (z + az * t + dz * offset)
                (vx + dx * 3.0)
                (vy + dy * 3.0)
                (vz + dz * 3.0)
                (CombatVfx.secondaryTime tier i)
                (girth * swell * rng.Range(0.55, 0.9))
                0.0
                (float tier)
                0.0

        if r.Finale > 0.0 then
            ParticlePool.spawn world.Particles ParticleKind.Fuse x y z vx vy vz r.Finale size 1.0 (float tier) 0.0

    /// Gleiche Rezepte und Zufallsfolge für alle Waffen. Auch spätere Zündungen
    /// behalten den Farbverlauf, ohne andere, bereits aktive Explosionen zu färben.
    let weaponHeat (world: World) cause emit =
        let tint = ShipBreakup.heatTint cause
        let pool = world.Particles
        let first = pool.Count
        GpuParticles.withHeatTint tint emit
        if tint.X > 0.0 then
            for i = first to pool.Count - 1 do
                let o = i * ParticlePool.Stride
                match int pool.Kind.[i] with
                | ParticleKind.Fuse -> pool.Data.[o + 11] <- float32 (int cause)
                | ParticleKind.Debris -> ()
                | _ -> GpuParticles.tintHeat tint pool.Data (o + 9)

    /// Zuendet abgelaufene Zuender. Muss vor ParticlePool.update laufen (das entfernt sie).
    let updateFuses (world: World) (dt: float) =
        let pool = world.Particles
        let d = pool.Data
        // Neue Partikel haengen hinten an; nur den Bestand von vorher pruefen.
        let count = pool.Count

        for i in 0 .. count - 1 do
            if int pool.Kind.[i] = ParticleKind.Fuse then
                let o = i * ParticlePool.Stride

                if float d.[o + 6] <= dt then
                    let x = float d.[o]
                    let y = float d.[o + 1]
                    let z = float d.[o + 2]
                    let vx = float d.[o + 3]
                    let vy = float d.[o + 4]
                    let vz = float d.[o + 5]
                    let size = float d.[o + 8]

                    weaponHeat world (enum<ShipBreakup.Cause> (int d.[o + 11])) (fun () ->
                        if d.[o + 9] > 0.5f then
                            let tier = int d.[o + 10]
                            finale world tier x y z vx vy vz size
                            world.Events.Add(BlastWave(Vec3(x, y, z), size, tier))
                        else
                            secondary world x y z vx vy vz size)

    /// Explosion ohne Rumpfbezug (Geschuetz, Torpedotreffer): bis Groesse 6,5 ein
    /// schneller Feuerball, darueber mit Folgeexplosionen und Stossring.
    let shipExplosion (world: World) (x: float) (y: float) (z: float) (vx: float) (vy: float) (vz: float) (size: float) =
        if CombatVfx.tier size = CombatVfx.TierLight then blastLight world x y z vx vy vz size
        else breakup world CombatVfx.TierHeavy x y z vx vy vz 0.0 0.0 1.0 0.0 0.0 (size * 0.8) size

    /// Zerstoerung eines Schiffs, gestaffelt nach Huellradius. Der Spieler bekommt
    /// unabhaengig von der Groesse die schwere Variante.
    let shipDestruction (world: World) (ship: Ship) =
        let p = ship.Position
        let v = ship.Velocity * 0.5
        let player = ship.Team = Team.Player
        let size = if player then ship.Radius * 0.8 else ship.Radius
        let tier = if player then CombatVfx.TierHeavy else CombatVfx.tier ship.Radius

        if tier = CombatVfx.TierLight then
            blastLight world p.X p.Y p.Z v.X v.Y v.Z size
        else
            // Rumpfachse: +Z zeigt zum Heck. Der Guertel folgt der Rumpfbreite.
            let axis = Quat.rotateVec3 ship.Rotation Vec3.unitZ
            let c = p + Quat.rotateVec3 ship.Rotation ship.ObbCenter
            let half = ship.ObbHalf.Z * 0.8
            let girth = if tier = CombatVfx.TierHeavy then size * 0.8 else Math.Max(ship.ObbHalf.X, ship.ObbHalf.Y * 2.0)
            breakup world tier c.X c.Y c.Z v.X v.Y v.Z axis.X axis.Y axis.Z (-half) half girth size

    let weaponDestruction (world: World) (ship: Ship) cause direction =
        weaponHeat world cause (fun () -> shipDestruction world ship)
        let hull =
            match CombatVfx.tier ship.Radius with
            | CombatVfx.TierLight when ship.Team = Team.Enemy && ship.Radius < 4.0 -> ShipBreakup.Hull.Drone
            | CombatVfx.TierLight -> ShipBreakup.Hull.Fighter
            | CombatVfx.TierHeavy -> ShipBreakup.Hull.Heavy
            | _ -> ShipBreakup.Hull.Capital
        ShipBreakup.start world.Breakups world.Time ship.Position ship.Velocity ship.Rotation ship.Radius hull cause direction
        |> ignore

    /// Grossexplosion des Zollkreuzers: Rumpf von `aft` bis `fore` entlang `axis`.
    let cruiserBreakup (world: World) (center: Vec3) (axis: Vec3) (aft: float) (fore: float) (girth: float) =
        breakup world CombatVfx.TierCruiser center.X center.Y center.Z 0.0 0.0 0.0 axis.X axis.Y axis.Z aft fore girth (girth * 1.5)

    /// Kleine Vorexplosion auf der Huelle eines schwer angeschlagenen Schiffs.
    let hullPop (world: World) x y z vx vy vz (s: float) =
        fireball world x y z vx vy vz s 4 1
        burst world ParticleKind.Streak 6 x y z vx vy vz 0.2 12.0 40.0 0.2 0.6 0.10 0.2 1.5 0.9 0.4
        flash world x y z (8.0 + s * 10.0) 1.0 0.6 0.3 1.8
        ParticleRecipes.hullPop world.Time x y z vx vy vz s

    /// Zerplatzen eines Asteroiden: Staubwolke, Gesteinssplitter, schwacher Blitz.
    let rockBurst
        (world: World)
        (x: float)
        (y: float)
        (z: float)
        (vx: float)
        (vy: float)
        (vz: float)
        (radius: float)
        (r: float)
        (g: float)
        (b: float)
        =
        let scale = Math.Min(radius, 30.0)
        let dust = 8 + int (scale * 1.2)
        let chips = 6 + int (scale * 1.5)

        burst
            world
            ParticleKind.Glow
            dust
            x
            y
            z
            vx
            vy
            vz
            (radius * 0.7)
            1.0
            (6.0 + scale * 0.6)
            0.6
            1.5
            (radius * 0.25)
            (radius * 0.6)
            (r * 0.4)
            (g * 0.36)
            (b * 0.32)

        burst world ParticleKind.Glow 14 x y z vx vy vz (radius * 0.3) 15.0 50.0 0.3 0.8 0.10 0.26 1.3 0.8 0.35

        burst
            world
            ParticleKind.Debris
            chips
            x
            y
            z
            vx
            vy
            vz
            (radius * 0.6)
            5.0
            (16.0 + scale)
            1.5
            3.5
            (0.15 + radius * 0.04)
            (0.35 + radius * 0.10)
            r
            g
            b

        flash world x y z (20.0 + radius * 4.0) 1.0 0.7 0.4 (1.5 + scale * 0.12)
        ParticleRecipes.rockBurst world.Time x y z vx vy vz radius r g b
