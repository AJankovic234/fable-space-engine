namespace SpaceEngine

/// Gemeinsame Fixpunkte für Landschaft, Schiffswege, Wärme und Vermessung.
/// Die mittlere Hüttengasse bleibt kompakt, die Außenorte stehen auf zwei Diagonalen.
[<RequireQualifiedAccess>]
module OfenLayout =
    let kuehlHalde = Vec3(1660., 105., 1540.)
    let schlackenZunge = Vec3(-800., -40., 260.)
    let abstichFeld = Vec3(-520., 0., -900.)
    let glueckAuf = Vec3(220., -480., 180.)
    let brennkammer = Vec3(-2360., -1330., -720.)
    let alteKrone = Vec3(-1010., 1710., -640.)
    let dritteLunge = Vec3(-1170., 1120., -2340.)
    let kupferblock = Vec3(1240., 1050., -2940.)
    let taukranz = Vec3(4260., 1860., 1930.)
    let glockengrund = Vec3(-4370., -1680., 1300.)
