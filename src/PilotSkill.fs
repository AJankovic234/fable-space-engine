namespace SpaceEngine

/// Freies Training und Labor wählen eine Stufe. Die Kampagne behält
/// das individuelle Können jedes Piloten auf der Skala von 0 bis 1.
module PilotSkill =
    [<Literal>]
    let Regular = 0.35

    [<Literal>]
    let Ace = 0.8

    let proficiency = function 0 -> 0.08 | 2 -> 0.97 | _ -> 0.5

    /// Sekunden sichtbaren Flugs bis zur Entscheidung. Das Gedächtnis
    /// gilt nur bei ununterbrochenem Sichtkontakt zum selben Ziel.
    type Timing =
        { Pursuit: float
          Break: float
          TurnMemory: float
          Wait: float }

    let private recruit = { Pursuit = 1.20; Break = 0.70; TurnMemory = 6.0; Wait = 0.30 }
    let private pilot = { Pursuit = 1.00; Break = 0.50; TurnMemory = 12.0; Wait = 0.65 }
    let private ace = { Pursuit = 0.70; Break = 0.35; TurnMemory = 12.0; Wait = 0.65 }

    let timing skill =
        if skill >= Ace then ace
        elif skill < Regular then recruit
        else pilot
