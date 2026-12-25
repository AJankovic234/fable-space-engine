namespace SpaceEngine

// =====================================================================================
//  SilexFigure.fs  -  Claire als bewegliche Figur
//
//  Siebzehn starre Teile hängen an Gelenken. Stoff und Panzer überlappen sich dort, darum
//  braucht die Figur keine verformten Netze: Pro Bild wandern nur die Lagen der Teile.
// =====================================================================================

[<RequireQualifiedAccess>]
module SilexFigure =
    /// Winkel eines Arms oder Beins im Bogenmaß. `Swing` nach vorn, `Spread` vom Körper weg,
    /// `Twist` um die eigene Achse nach außen, `Bend` beugt Ellbogen oder Knie, `Tip` hebt Hand oder Fußspitze.
    type Limb =
        { Swing: float
          Spread: float
          Twist: float
          Bend: float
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
          Grip: float[] }   // 0 offene, 1 greifende Hand

    let limb swing spread twist bend tip =
        { Swing = swing; Spread = spread; Twist = twist; Bend = bend; Tip = tip }

    let private mix a b t = a + (b - a) * t

    let blend (a: Pose) (b: Pose) t =
        let limbs (p: Limb[]) (q: Limb[]) =
            Array.map2 (fun p q ->
                { Swing = mix p.Swing q.Swing t; Spread = mix p.Spread q.Spread t; Twist = mix p.Twist q.Twist t
                  Bend = mix p.Bend q.Bend t; Tip = mix p.Tip q.Tip t }) p q
        { Bow = mix a.Bow b.Bow t; Turn = mix a.Turn b.Turn t; Look = mix a.Look b.Look t
          Side = mix a.Side b.Side t; Tilt = mix a.Tilt b.Tilt t
          Arms = limbs a.Arms b.Arms; Legs = limbs a.Legs b.Legs
          Grip = Array.map2 (fun p q -> mix p q t) a.Grip b.Grip }

    // Teile im Feld der Netze. Paare: rechts, links.
    let pelvis, chest, head = 0, 1, 2
    let upperArm, foreArm, openHand, grippingHand = 3, 5, 7, 9
    let thigh, knee, shin, boot = 11, 13, 15, 17
    let parts = 19

    // Gelenke im Maß des übergeordneten Teils (Rumpfteile: Becken).
    let private waist = Vec3(0., 0.10, 0.)
    let private neck = Vec3(0., 0.40, 0.)
    let private shoulder side = Vec3(side * 0.176, 0.325, 0.004)
    let private hip side = Vec3(side * 0.086, -0.030, 0.)
    let upperArmLength, foreArmLength, thighLength, shinLength = 0.275, 0.262, 0.435, 0.415

    let private about axis angle = Quat.fromAxisAngle axis angle

    /// Lage des Oberkörpers, an ihm hängt das Rückengerät mit den Kaltgasdüsen.
    let trunk (pose: Pose) (root: Vec3) (turn: Quat) =
        root + Quat.rotateVec3 turn waist, turn * about Vec3.unitY pose.Turn * about Vec3.unitX -pose.Bow

    /// Lage jedes Teils. `place` bekommt Nummer, Ort und Drehung; `root` liegt zwischen den Hüften.
    let assemble (pose: Pose) (root: Vec3) (turn: Quat) (place: int -> Vec3 -> Quat -> unit) =
        let at p q (local: Vec3) = p + Quat.rotateVec3 q local
        place pelvis root turn
        let trunk, trunkTurn = trunk pose root turn
        place chest trunk trunkTurn
        place head (at trunk trunkTurn neck)
            (trunkTurn * about Vec3.unitY pose.Side * about Vec3.unitX pose.Look * about Vec3.unitZ pose.Tilt)
        for i in 0 .. 1 do
            let s = if i = 0 then 1.0 else -1.0
            let joint (l: Limb) = about Vec3.unitZ (s * l.Spread) * about Vec3.unitX l.Swing * about Vec3.unitY (s * l.Twist)
            let arm = pose.Arms.[i]
            let p = at trunk trunkTurn (shoulder s)
            let q = trunkTurn * joint arm
            place (upperArm + i) p q
            let p = at p q (Vec3(0., -upperArmLength, 0.))
            let q = q * about Vec3.unitX arm.Bend
            place (foreArm + i) p q
            let p = at p q (Vec3(0., -foreArmLength, 0.))
            place ((if pose.Grip.[i] < 0.5 then openHand else grippingHand) + i) p (q * about Vec3.unitX arm.Tip)
            let leg = pose.Legs.[i]
            let p = at root turn (hip s)
            let q = turn * joint leg
            place (thigh + i) p q
            let p = at p q (Vec3(0., -thighLength, 0.))
            place (knee + i) p (q * about Vec3.unitX (-0.5 * leg.Bend))
            let q = q * about Vec3.unitX -leg.Bend
            place (shin + i) p q
            place (boot + i) (at p q (Vec3(0., -shinLength, 0.))) (q * about Vec3.unitX leg.Tip)

    /// Netze in der Reihenfolge der Teile.
    let meshes () : MeshData[] =
        Array.concat
            [| [| SilexSuit.pelvis (); SilexSuit.chest (); SilexHead.helmet () |]
               SilexSuit.upperArms (); SilexSuit.foreArms (); SilexSuit.gloves 0.16; SilexSuit.gloves 0.62
               SilexSuit.thighs (); SilexSuit.knees (); SilexSuit.shins (); SilexSuit.boots () |]

    type Body =
        { Solid: InstanceBatch[]
          Visor: InstanceBatch }

    /// Stapel mit dem Anzugmaterial: Stoff, Gummi, Panzerlack, Stahl und Haut.
    let suitBatch (renderer: Renderer) mesh count =
        let b = Renderer.createBatch renderer (Renderer.createMesh renderer mesh) count Opaque
        b.Shininess <- 46.0
        b.Specular <- 0.55
        b.Material <- 0.25
        b

    let create (renderer: Renderer) : Body =
        let visor = Renderer.createBatch renderer (Renderer.createMesh renderer (SilexHead.visor ())) 1 Alpha
        visor.Shininess <- 46.0
        visor.Specular <- 0.55
        visor.Material <- -1.0
        { Solid = meshes () |> Array.map (fun mesh -> suitBatch renderer mesh 1)
          Visor = visor }

    let clear (body: Body) =
        for b in body.Solid do InstanceBatch.clear b
        InstanceBatch.clear body.Visor

    let show (body: Body) pose root turn =
        assemble pose root turn (fun part p q ->
            InstanceBatch.push body.Solid.[part] p q Vec3.one 1. 1. 1. 0.
            if part = head then InstanceBatch.push body.Visor p q Vec3.one 1. 1. 1. 0.)
