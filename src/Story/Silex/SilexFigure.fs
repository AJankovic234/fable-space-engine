namespace SpaceEngine

// =====================================================================================
//  SilexFigure.fs  -  Claire als bewegliche Figur
//
//  Starre Teile hängen an Gelenken. Stoff und Panzer überlappen sich dort, darum braucht
//  die Figur keine verformten Netze: Pro Bild wandern nur die Lagen der Teile. Arme, Hände
//  und Beine rechnen immer für die rechte Seite, links wird das Ergebnis gespiegelt.
// =====================================================================================

[<RequireQualifiedAccess>]
module SilexFigure =
    /// Arm oder Bein. `Root` dreht Oberarm oder Oberschenkel gegen den Rumpf, `Bend` beugt Ellbogen
    /// oder Knie. `Roll` dreht die Hand um den Unterarm (Handfläche nach hinten positiv), `Flex` knickt
    /// sie zur Handfläche, `Tip` zum Daumen hin. Am Fuß hebt `Tip` die Spitze.
    type Limb =
        { Root: Quat
          Bend: float
          Roll: float
          Flex: float
          Tip: float }

    /// Haltung. Arme und Beine: erst rechts, dann links.
    type Pose =
        { Bow: float        // Oberkörper nach vorn
          Turn: float       // Oberkörper nach links
          Look: float       // Kopf in den Nacken
          Side: float       // Kopf nach links
          Tilt: float       // Kopf auf die linke Schulter
          Arms: Limb[]
          Legs: Limb[]
          Grip: float[] }   // 0 offene Hand, 1 geschlossen um ein Rohr

    /// Miene: Lider von offen (0) bis zu (1), Mund von zu (0) bis weit offen (1).
    type Face = { Lids: float; Mouth: float }

    let private about axis angle = Quat.fromAxisAngle axis angle
    let private mix a b t = a + (b - a) * t
    let private within lo hi v = max lo (min hi v)

    /// `swing` nach vorn, `spread` vom Körper weg, `twist` um die eigene Achse nach innen.
    let limb swing spread twist bend tip =
        { Root = about Vec3.unitZ spread * about Vec3.unitX swing * about Vec3.unitY twist
          Bend = bend; Roll = 0.; Flex = 0.; Tip = tip }
    /// Arm mit gedrehtem Unterarm und geknicktem Handgelenk.
    let arm swing spread twist bend roll flex tip =
        { limb swing spread twist bend tip with Roll = roll; Flex = flex }

    let blendLimb (p: Limb) (q: Limb) t =
        { Root = Quat.slerp p.Root q.Root t; Bend = mix p.Bend q.Bend t
          Roll = mix p.Roll q.Roll t; Flex = mix p.Flex q.Flex t; Tip = mix p.Tip q.Tip t }

    let blend (a: Pose) (b: Pose) t =
        let limbs = Array.map2 (fun p q -> blendLimb p q t)
        { Bow = mix a.Bow b.Bow t; Turn = mix a.Turn b.Turn t; Look = mix a.Look b.Look t
          Side = mix a.Side b.Side t; Tilt = mix a.Tilt b.Tilt t
          Arms = limbs a.Arms b.Arms; Legs = limbs a.Legs b.Legs
          Grip = Array.map2 (fun p q -> mix p q t) a.Grip b.Grip }

    // Nummern der Teile. Paare: rechts, links. Danach je Hand vierzehn Fingerglieder und zehn Rückenschalen.
    let pelvis, chest, head = 0, 1, 2
    let upperArm, foreArm, hand = 3, 5, 7
    let thigh, knee, shin, boot = 9, 11, 13, 15
    let finger, guard = 17, 45
    let parts = 65
    /// Netz eines Teils: Alle Fingerglieder teilen sich eines, alle Schalen ein zweites.
    let meshOf part = if part >= guard then 18 elif part >= finger then 17 else part

    // Gelenke im Maß des übergeordneten Teils (Rumpfteile: Becken).
    let private waist = Vec3(0., 0.10, 0.)
    let private neck = Vec3(0., 0.40, 0.)
    let private shoulder = Vec3(0.176, 0.325, 0.004)
    let private hip = Vec3(0.086, -0.030, 0.)
    let upperArmLength, foreArmLength, thighLength, shinLength = 0.275, 0.262, 0.435, 0.415

    let private mirrored (p: Vec3) = Vec3(-p.X, p.Y, p.Z)
    let private reflected (q: Quat) = Quat(q.X, -q.Y, -q.Z, q.W)
    /// Drehung, deren Y- und Z-Achse vorgegeben sind.
    let private axes y (z: Vec3) = Quat.lookRotation -z y

    // ---------------------------------------------------------------------------------
    //  Hand
    // ---------------------------------------------------------------------------------

    /// Glieder der Finger im Maß der Hand: Finger, Glied, Gelenk, Drehung, Länge, Halbmesser.
    /// Entspannt hängen die Finger leicht gestaffelt, geschlossen liegen sie um ein Rohr von 34 mm.
    let private digits grip place =
        for i, z, long, slack in [| 0, -0.0300, 1.00, 0.; 1, -0.0102, 1.08, 0.05; 2, 0.0098, 1.02, 0.11; 3, 0.0285, 0.84, 0.18 |] do
            let mutable joint = Vec3(0.0005, -0.086, z)
            let mutable turn = about Vec3.unitX (-1.6 * z * (1.0 - grip))
            let relaxed = slack * (1.0 - grip)
            for k, length, opened, closed in [| 0, 0.036, 0.10, 0.85; 1, 0.024, 0.14, 1.05; 2, 0.021, 0.10, 0.77 |] do
                turn <- turn * about Vec3.unitZ -(mix opened closed grip + relaxed)
                place i k joint turn (length * long) (0.0107 - 0.0004 * float k - 0.0006 * float (i / 3))
                joint <- joint + Quat.rotateVec3 turn (Vec3(0., -length * long, 0.))
        // Der Daumen legt sich von vorn gegen die Finger.
        let toward (a: Vec3) (b: Vec3) = Vec3.normalize (Vec3.lerp a b grip)
        let back = toward (Vec3(0.55, 0.45, -0.70)) (Vec3(0.18, 0.92, -0.35))
        let mutable joint = Vec3(-0.001, -0.056, -0.042)
        for k, length, opened, closed in [| 0, 0.031, Vec3(-0.34, -0.70, -0.62), Vec3(-0.97, 0.20, -0.10)
                                            1, 0.024, Vec3(-0.46, -0.76, -0.45), Vec3(-0.88, -0.45, -0.05) |] do
            let along = toward opened closed
            let out = Vec3.normalize (back - along * Vec3.dot back along)
            place 4 k joint (axes -along (Vec3.cross out -along)) length (0.0118 - 0.0004 * float k)
            joint <- joint + along * length

    // ---------------------------------------------------------------------------------
    //  Greifen
    // ---------------------------------------------------------------------------------

    /// Weiter dreht kein Gelenk: Unterarm, Handgelenk zur Handfläche, Handgelenk zum Daumen, je kleinster und größter Winkel.
    let limits = [| -1.40, 1.45; -1.10, 1.20; -0.60, 0.45 |]
    /// Mitte eines umfassten Rohrs im Maß der Hand.
    let gripCentre = Vec3(-0.0315, -0.080, 0.)

    /// Arm, der das Handgelenk an `wrist` bringt und die Hand nach `palm` dreht, noch ohne Anschlag.
    /// `out` zeigt dorthin, wo der Ellbogen liegen soll. Zu weit Entferntes bleibt außer Reichweite.
    let private reach (wrist: Vec3) (palm: Quat) (out: Vec3) =
        let a, b = upperArmLength, foreArmLength
        let span = wrist - shoulder
        let far = within 0.14 (a + b - 0.003) (Vec3.length span)
        let ahead = Vec3.normalize span
        let side = Vec3.normalize (out - ahead * Vec3.dot out ahead)
        let along = (a * a - b * b + far * far) / (2.0 * far)
        let upper = Vec3.normalize (ahead * along + side * sqrt (max 0.0 (a * a - along * along)))
        let root = axes -upper (Vec3.normalize (side - upper * Vec3.dot side upper))
        let bend = acos (within -1.0 1.0 ((far * far - a * a - b * b) / (2.0 * a * b)))
        // Hand gegen Unterarm als Folge aus Unterarmdrehung, Beugung und Kippen zum Daumen
        let rest = Quat.conjugate (root * about Vec3.unitX bend) * palm
        let x, y, z = Quat.right rest, Quat.up rest, -(Quat.forward rest)
        { Root = root; Bend = bend; Roll = atan2 -x.Z x.X; Flex = -(asin (within -1.0 1.0 x.Y)); Tip = atan2 -z.Y y.Y }

    /// Arm und Hand um eine Stange, alles im Maß des Oberkörpers und für die rechte Seite. `along` läuft an der
    /// Stange zum Daumen, `press` von der Handfläche zur Stange, `out` zum Ellbogen. Wie ein Mensch dreht sie die
    /// Hand etwas um die Stange und legt sie schräg darüber, statt das Handgelenk zu verbiegen.
    let grasp (bar: Vec3) (along: Vec3) (press: Vec3) (out: Vec3) =
        let z = -(Vec3.normalize along)
        let x = Vec3.normalize (z * Vec3.dot press z - press)
        let square = axes (Vec3.cross z x) z
        let mutable roll, skew = 0., 0.
        let mutable result = limb 0. 0. 0. 0. 0.
        for _ in 0 .. 7 do
            let palm = square * about Vec3.unitZ roll * about Vec3.unitX skew
            result <- reach (bar - Quat.rotateVec3 palm gripCentre) palm out
            roll <- within -1.2 1.2 (roll + 0.45 * result.Flex)
            skew <- within -0.4 0.4 (skew - 0.45 * result.Tip)
        result

    let private bounded (l: Limb) =
        let at i v = within (fst limits.[i]) (snd limits.[i]) v
        { l with Roll = at 0 l.Roll; Flex = at 1 l.Flex; Tip = at 2 l.Tip }

    // ---------------------------------------------------------------------------------
    //  Zusammensetzen
    // ---------------------------------------------------------------------------------

    /// Lage des Oberkörpers, an ihm hängt das Rückengerät mit den Kaltgasdüsen.
    let trunk (pose: Pose) (root: Vec3) (turn: Quat) =
        root + Quat.rotateVec3 turn waist, turn * about Vec3.unitY pose.Turn * about Vec3.unitX -pose.Bow

    /// Punkt und Richtung der Umgebung im Maß des Oberkörpers, für die linke Seite gespiegelt.
    let toTrunk side (origin: Vec3, turn: Quat) =
        let back = Quat.conjugate turn
        let flip v = if side = 0 then v else mirrored v
        (fun (p: Vec3) -> flip (Quat.rotateVec3 back (p - origin))), (fun (d: Vec3) -> flip (Quat.rotateVec3 back d))

    /// Lage jedes Teils. `place` bekommt Nummer, Ort, Drehung und Maßstab; `root` liegt zwischen den Hüften.
    let assemble (pose: Pose) (root: Vec3) (turn: Quat) (place: int -> Vec3 -> Quat -> Vec3 -> unit) =
        let at p q (local: Vec3) = p + Quat.rotateVec3 q local
        let below p q length = at p q (Vec3(0., -length, 0.))
        let whole = Vec3.one
        place pelvis root turn whole
        let trunk, trunkTurn = trunk pose root turn
        place chest trunk trunkTurn whole
        place head (at trunk trunkTurn neck)
            (trunkTurn * about Vec3.unitY pose.Side * about Vec3.unitX pose.Look * about Vec3.unitZ pose.Tilt) whole
        for i in 0 .. 1 do
            let put origin frame part (p: Vec3) (q: Quat) size =
                let p, q = if i = 0 then p, q else mirrored p, reflected q
                place part (at origin frame p) (frame * q) size

            let arm = bounded pose.Arms.[i]
            put trunk trunkTurn (upperArm + i) shoulder arm.Root whole
            let elbow = below shoulder arm.Root upperArmLength
            let fore = arm.Root * about Vec3.unitX arm.Bend
            put trunk trunkTurn (foreArm + i) elbow (fore * about Vec3.unitY (0.5 * arm.Roll)) whole
            let wrist = below elbow fore foreArmLength
            let palm = fore * about Vec3.unitY arm.Roll * about Vec3.unitZ -arm.Flex * about Vec3.unitX arm.Tip
            put trunk trunkTurn (hand + i) wrist palm whole
            digits pose.Grip.[i] (fun digit k joint turn length radius ->
                // Glieder und Schalen gibt es nur einmal: Links bringt eine halbe Drehung den Rücken nach außen.
                let turn = if i = 0 then palm * turn else palm * turn * about Vec3.unitY System.Math.PI
                let size = Vec3(radius / 0.012, length / 0.030, radius / 0.012)
                let joint = at wrist palm joint
                put trunk trunkTurn (finger + 14 * i + 3 * digit + k) joint turn size
                if k < 2 then put trunk trunkTurn (guard + 10 * i + 2 * digit + k) joint turn size)

            let leg = pose.Legs.[i]
            put root turn (thigh + i) hip leg.Root whole
            let joint = below hip leg.Root thighLength
            put root turn (knee + i) joint (leg.Root * about Vec3.unitX (-0.5 * leg.Bend)) whole
            let lower = leg.Root * about Vec3.unitX -leg.Bend
            put root turn (shin + i) joint lower whole
            put root turn (boot + i) (below joint lower shinLength) (lower * about Vec3.unitX leg.Tip) whole

    /// Netze in der Reihenfolge von `meshOf`.
    let meshes () : MeshData[] =
        Array.concat
            [| [| SilexSuit.pelvis (); SilexSuit.chest (); SilexHead.helmet () |]
               SilexSuit.upperArms (); SilexSuit.foreArms (); SilexSuit.hands ()
               SilexSuit.thighs (); SilexSuit.knees (); SilexSuit.shins (); SilexSuit.boots ()
               [| SilexSuit.phalanx (); SilexSuit.phalanxGuard () |] |]

    type Body =
        { Solid: InstanceBatch[]
          Lids: InstanceBatch[]
          Mouths: InstanceBatch[]
          Visor: InstanceBatch }

    /// Alles Deckende. Von Augen und Mund liegt immer nur eine Fassung im Bild.
    let solids (body: Body) = Array.concat [| body.Solid; body.Lids; body.Mouths |]

    /// Stapel mit dem Anzugmaterial: Stoff, Gummi, Panzerlack, Stahl und Haut.
    let suitBatch (renderer: Renderer) mesh count =
        let b = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) count Opaque
        b.Shininess <- 46.0
        b.Specular <- 0.55
        b.Material <- 0.25
        b

    let create (renderer: Renderer) : Body =
        let visor = Renderer.createBatch renderer (Renderer.createMesh renderer (SilexHead.visor ())) 1 Alpha
        visor.Specular <- 0.55
        visor.Material <- -1.25
        let count mesh = if mesh = meshOf finger then guard - finger elif mesh = meshOf guard then parts - guard else 1
        let single mesh = suitBatch renderer mesh 1
        { Solid = meshes () |> Array.mapi (fun i mesh -> suitBatch renderer mesh (count i))
          Lids = SilexHead.lids () |> Array.map single
          Mouths = SilexHead.mouths () |> Array.map single
          Visor = visor }

    let clear (body: Body) =
        for b in solids body do InstanceBatch.clear b
        InstanceBatch.clear body.Visor

    let show (body: Body) pose (face: Face) root turn =
        assemble pose root turn (fun part p q size ->
            InstanceBatch.push body.Solid.[meshOf part] p q size 1. 1. 1. 0.
            if part = head then
                let nearest (steps: InstanceBatch[]) v = steps.[int (within 0. 1. v * float (steps.Length - 1) + 0.5)]
                for batch in [| nearest body.Lids face.Lids; nearest body.Mouths face.Mouth; body.Visor |] do
                    InstanceBatch.push batch p q Vec3.one 1. 1. 1. 0.)
