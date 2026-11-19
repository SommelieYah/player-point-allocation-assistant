using System.Collections.Generic;

using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Models;

public class Player
{
    public string Name { get; set; } = "";
    public string PlayerId { get; set; } = "";
    public string Position { get; set; } = "";
    public string Playstyle { get; set; } = "";
    /// <summary>Secondary playstyle (CSV playstyle_d).</summary>
    public string PlaystyleD { get; set; } = "";
    public string Nationality { get; set; } = "";
    public string League { get; set; } = "";
    public string Team { get; set; } = "";
    public int Height { get; set; }
    public int Weight { get; set; }
    public int Age { get; set; }
    public int ProgressionPoints { get; set; }
    public double Overall { get; set; }
    public string StrongFoot { get; set; } = "";
    public string CardType { get; set; } = "";
    public string Collection { get; set; } = "";
    public string Joined { get; set; } = ""; // blank = new
    public int Order { get; set; }

    // Position affinities: N = natural, T = trainable, blank = no
    public Dictionary<string, string> Affinities { get; set; } = new();

    // Core attributes (0-99)
    public Dictionary<string, int> Attributes { get; set; } = new();

    public List<string> Skills { get; set; } = new();

    /// <summary>
    /// Card boosters from the import file (canonical names, e.g. "Regista"). Each adds
    /// BoosterService.BonusPerAttribute to its four attributes in-match, after the 99 cap.
    /// Attributes above stay the base/trained values (boosters are never baked in).
    /// </summary>
    public List<string> Boosters { get; set; } = new();

    // Weak foot / form / injury
    public string WfUsage { get; set; } = "";
    public string WfAccuracy { get; set; } = "";
    public string Form { get; set; } = "";
    public string InjuryResistance { get; set; } = "";

    // Body / biomechanical dimensions (CSV 2026-09+)
    public int ArmLength { get; set; }
    public int ShoulderWidth { get; set; }
    public int NeckLength { get; set; }
    public int ChestMeasurement { get; set; }
    public int NeckSize { get; set; }
    public int ShoulderHeight { get; set; }
    public int LegLength { get; set; }
    public int ThighSize { get; set; }
    public int WaistSize { get; set; }
    public int ArmSize { get; set; }
    public int CalfSize { get; set; }
    public double LegCoverageRadius { get; set; }
    public double ArmCoverageRadius { get; set; }
    public double JumpingHeight { get; set; }
    public double TorsoCollision { get; set; }
    public int LegLengthBasedHeight { get; set; }

    /// <summary>height − leg_length_based_height; positive ⇒ proportionally shorter legs (lower CoG).</summary>
    public int CenterOfGravityIndex => Height - (LegLengthBasedHeight > 0 ? LegLengthBasedHeight : Height);

    public Player Clone()
    {
        var p = new Player
        {
            Name = Name,
            PlayerId = PlayerId,
            Position = Position,
            Playstyle = Playstyle,
            PlaystyleD = PlaystyleD,
            Nationality = Nationality,
            League = League,
            Team = Team,
            Height = Height,
            Weight = Weight,
            Age = Age,
            ProgressionPoints = ProgressionPoints,
            Overall = Overall,
            StrongFoot = StrongFoot,
            CardType = CardType,
            Collection = Collection,
            Joined = Joined,
            Order = Order,
            WfUsage = WfUsage,
            WfAccuracy = WfAccuracy,
            Form = Form,
            InjuryResistance = InjuryResistance,
            ArmLength = ArmLength,
            ShoulderWidth = ShoulderWidth,
            NeckLength = NeckLength,
            ChestMeasurement = ChestMeasurement,
            NeckSize = NeckSize,
            ShoulderHeight = ShoulderHeight,
            LegLength = LegLength,
            ThighSize = ThighSize,
            WaistSize = WaistSize,
            ArmSize = ArmSize,
            CalfSize = CalfSize,
            LegCoverageRadius = LegCoverageRadius,
            ArmCoverageRadius = ArmCoverageRadius,
            JumpingHeight = JumpingHeight,
            TorsoCollision = TorsoCollision,
            LegLengthBasedHeight = LegLengthBasedHeight,
            Affinities = new Dictionary<string, string>(Affinities),
            Attributes = new Dictionary<string, int>(Attributes),
            Skills = new List<string>(Skills),
            Boosters = new List<string>(Boosters)
        };
        return p;
    }

    public int GetAttr(string key)
    {
        return Attributes.TryGetValue(key, out var v) ? v : 40;
    }

    public void SetAttr(string key, int value)
    {
        Attributes[key] = Math.Clamp(value, 1, 99);
    }

    public bool IsNaturalOrTrainable(string methodology, bool includeTrainable)
    {
        // Pivot: must be usable at both CB and DMF in-match
        if (ProgressionEngine.RequiresDualCbDmfAffinity(methodology))
        {
            return IsNaturalOrTrainableAt("CB", includeTrainable)
                && IsNaturalOrTrainableAt("DMF", includeTrainable);
        }

        return IsNaturalOrTrainableAt(ProgressionEngine.AffinityKey(methodology), includeTrainable);
    }

    bool IsNaturalOrTrainableAt(string key, bool includeTrainable)
    {
        if (!Affinities.TryGetValue(key, out var aff) || string.IsNullOrWhiteSpace(aff))
            return false;
        aff = aff.Trim().ToUpperInvariant();
        if (aff == "N") return true;
        if (includeTrainable && aff == "T") return true;
        return false;
    }
}
