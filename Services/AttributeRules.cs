using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using eFootballProgressionPlanner.Models;

namespace eFootballProgressionPlanner.Services;

/// <summary>One attribute filter rule, e.g. Speed ≥ 85 or "has Double Touch". Persisted in settings.json.</summary>
public sealed class AttributeRule
{
    /// <summary>Field key: an attribute key (e.g. "speed"), a card field ("height", "wf_usage"…), or "skill:&lt;name&gt;".</summary>
    public string Field { get; set; } = "";
    /// <summary>"&gt;=", "&lt;=" or "has".</summary>
    public string Op { get; set; } = ">=";
    public double Value { get; set; }

    public bool IsSkill => Field.StartsWith(AttributeRules.SkillPrefix, StringComparison.OrdinalIgnoreCase);
    public string SkillName => IsSkill ? Field[AttributeRules.SkillPrefix.Length..] : "";

    /// <summary>Chip text: "Speed ≥ 85", "Has Double Touch".</summary>
    public string Label
    {
        get
        {
            if (IsSkill) return "Has " + SkillName;
            var name = AttributeRules.TryGetField(Field, out var f) ? f.Display : Field;
            var sym = Op == "<=" ? "≤" : "≥";
            var val = AttributeRules.TryGetField(Field, out var fd) && fd.Kind == AttributeRuleFieldKind.Ordinal
                ? fd.OrdinalLabel((int)Value)
                : Value.ToString("0.#", CultureInfo.InvariantCulture);
            return $"{name} {sym} {val}";
        }
    }
}

public enum AttributeRuleFieldKind
{
    /// <summary>
    /// Trainable attribute: checked against the trained value for the row's role (no manager boost or
    /// card booster), the same numbers the Overview Key attrs panel shows.
    /// </summary>
    TrainedAttribute,
    /// <summary>Card value that training never changes (height, body metrics…).</summary>
    CardNumber,
    /// <summary>Text scale on the card mapped to 1..n (weak foot, form, injury resistance).</summary>
    Ordinal,
    /// <summary>"has &lt;skill&gt;".</summary>
    Skill,
}

/// <summary>A field the rules can check, for the Filters flyout.</summary>
public sealed class AttributeRuleField
{
    public string Key { get; init; } = "";
    public string Display { get; init; } = "";
    public string Group { get; init; } = "";
    public AttributeRuleFieldKind Kind { get; init; }
    /// <summary>Ordinal scale labels (index 0 = value 1).</summary>
    public string[] Scale { get; init; } = Array.Empty<string>();
    public string Tooltip { get; init; } = "";

    public bool IsSkill => Kind == AttributeRuleFieldKind.Skill;
    public string ComboText => $"{Group} · {Display}";
    public override string ToString() => ComboText;

    public string OrdinalLabel(int v) =>
        v >= 1 && v <= Scale.Length ? $"{v} ({Scale[v - 1]})" : v.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// Attribute filter rules: field catalogue, parsing and evaluation. All rules must pass (AND).
/// Attribute rules use the value after training for the row's role (the allocation result's
/// FinalAttributes); everything else is a card value.
/// </summary>
public static class AttributeRules
{
    public const string SkillPrefix = "skill:";

    // Game scales, lowest = 1 (same order as the game)
    public static readonly string[] WfUsageScale = { "Almost Never", "Rarely", "Occasionally", "Regularly" };
    public static readonly string[] WfAccuracyScale = { "Low", "Medium", "High", "Very High" };
    public static readonly string[] FormScale = { "Inconsistent", "Standard", "Unwavering" };
    public static readonly string[] InjuryScale = { "Low", "Medium", "High" };

    static readonly (string Key, string Display)[] AttributeNames =
    {
        ("att_awareness", "Attacking Awareness"), ("ball_control", "Ball Control"), ("dribbling", "Dribbling"),
        ("tight_possession", "Tight Possession"), ("low_pass", "Low Pass"), ("lofted_pass", "Lofted Pass"),
        ("finishing", "Finishing"), ("heading", "Heading"), ("set_piece", "Set Piece Taking"), ("curl", "Curl"),
        ("speed", "Speed"), ("acceleration", "Acceleration"), ("kicking_power", "Kicking Power"),
        ("jumping", "Jumping"), ("physical_contact", "Physical Contact"), ("balance", "Balance"), ("stamina", "Stamina"),
        ("def_awareness", "Defensive Awareness"), ("def_engagement", "Defensive Engagement"),
        ("tackling", "Tackling"), ("aggression", "Aggression"),
        ("gk_awareness", "GK Awareness"), ("gk_catching", "GK Catching"), ("gk_parrying", "GK Parrying"),
        ("gk_reflexes", "GK Reflexes"), ("gk_reach", "GK Reach"),
    };

    /// <summary>Friendly name for an attribute key ("def_awareness" → "Defensive Awareness").</summary>
    public static string DisplayName(string key)
    {
        foreach (var (k, d) in AttributeNames)
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) return d;
        return key.Replace('_', ' ');
    }

    static readonly (string Key, string Display, Func<Player, double> Get)[] CardNumbers =
    {
        ("height", "Height (cm)", p => p.Height),
        ("weight", "Weight (kg)", p => p.Weight),
        ("age", "Age", p => p.Age),
        ("leg_coverage_radius", "Leg coverage radius", p => p.LegCoverageRadius),
        ("arm_coverage_radius", "Arm coverage radius", p => p.ArmCoverageRadius),
        ("jumping_height", "Jumping height", p => p.JumpingHeight),
        ("torso_collision", "Torso collision", p => p.TorsoCollision),
        ("leg_length_based_height", "Leg-length-based height", p => p.LegLengthBasedHeight),
        ("arm_length", "Arm length", p => p.ArmLength),
        ("shoulder_width", "Shoulder width", p => p.ShoulderWidth),
        ("neck_length", "Neck length", p => p.NeckLength),
        ("chest_measurement", "Chest measurement", p => p.ChestMeasurement),
        ("neck_size", "Neck size", p => p.NeckSize),
        ("shoulder_height", "Shoulder height", p => p.ShoulderHeight),
        ("leg_length", "Leg length", p => p.LegLength),
        ("thigh_size", "Thigh size", p => p.ThighSize),
        ("waist_size", "Waist size", p => p.WaistSize),
        ("arm_size", "Arm size", p => p.ArmSize),
        ("calf_size", "Calf size", p => p.CalfSize),
    };

    static readonly (string Key, string Display, string[] Scale, Func<Player, string> Get)[] Ordinals =
    {
        ("wf_usage", "Weak foot usage", WfUsageScale, p => p.WfUsage),
        ("wf_accuracy", "Weak foot accuracy", WfAccuracyScale, p => p.WfAccuracy),
        ("form", "Form", FormScale, p => p.Form),
        ("injury_resistance", "Injury resistance", InjuryScale, p => p.InjuryResistance),
    };

    static readonly Dictionary<string, AttributeRuleField> Fixed = BuildFixed();

    static Dictionary<string, AttributeRuleField> BuildFixed()
    {
        var d = new Dictionary<string, AttributeRuleField>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, n) in AttributeNames)
            d[k] = new AttributeRuleField
            {
                Key = k, Display = n, Group = "Attributes", Kind = AttributeRuleFieldKind.TrainedAttribute,
                Tooltip = "Checked after training for the row's role (the value the build reaches).",
            };
        foreach (var (k, n, _) in CardNumbers)
            d[k] = new AttributeRuleField
            {
                Key = k, Display = n, Group = k is "height" or "weight" or "age" ? "Other" : "Body",
                Kind = AttributeRuleFieldKind.CardNumber, Tooltip = "Card value (training doesn't change it).",
            };
        foreach (var (k, n, scale, _) in Ordinals)
            d[k] = new AttributeRuleField
            {
                Key = k, Display = n, Group = "Other", Kind = AttributeRuleFieldKind.Ordinal, Scale = scale,
                Tooltip = "Scale: " + string.Join(", ", scale.Select((s, i) => $"{i + 1} = {s}")),
            };
        return d;
    }

    /// <summary>Fixed fields (attributes, body, other) in display order.</summary>
    public static IReadOnlyList<AttributeRuleField> FixedFields { get; } =
        AttributeNames.Select(a => Fixed[a.Key])
            .Concat(CardNumbers.Where(c => c.Key is "height" or "weight" or "age").Select(c => Fixed[c.Key]))
            .Concat(Ordinals.Select(o => Fixed[o.Key]))
            .Concat(CardNumbers.Where(c => c.Key is not ("height" or "weight" or "age")).Select(c => Fixed[c.Key]))
            .ToList();

    /// <summary>Fixed fields plus one "has skill" field per skill present in the data.</summary>
    public static List<AttributeRuleField> FieldsFor(IEnumerable<Player> players)
    {
        var skills = players.SelectMany(p => p.Skills)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase);
        return FixedFields.Concat(skills.Select(SkillField)).ToList();
    }

    public static AttributeRuleField SkillField(string skill) => new()
    {
        Key = SkillPrefix + skill, Display = skill, Group = "Skills", Kind = AttributeRuleFieldKind.Skill,
        Tooltip = "Player has this skill (card skills and added skills).",
    };

    public static bool TryGetField(string key, out AttributeRuleField field)
    {
        if (Fixed.TryGetValue(key ?? "", out field!)) return true;
        if ((key ?? "").StartsWith(SkillPrefix, StringComparison.OrdinalIgnoreCase) && key!.Length > SkillPrefix.Length)
        {
            field = SkillField(key[SkillPrefix.Length..]);
            return true;
        }
        field = null!;
        return false;
    }

    /// <summary>True for rules whose result depends on the role (trained attributes).</summary>
    public static bool IsRoleDependent(AttributeRule r) =>
        TryGetField(r.Field, out var f) && f.Kind == AttributeRuleFieldKind.TrainedAttribute;

    /// <summary>Drops rules with unknown fields or bad ops; fixes the op for skills. Returns the valid ones.</summary>
    public static List<AttributeRule> Normalize(IEnumerable<AttributeRule>? rules)
    {
        var list = new List<AttributeRule>();
        foreach (var r in rules ?? Enumerable.Empty<AttributeRule>())
        {
            if (r == null || !TryGetField(r.Field, out var f)) continue;
            if (f.IsSkill) { list.Add(new AttributeRule { Field = f.Key, Op = "has", Value = 0 }); continue; }
            var op = r.Op is "<=" or "≤" ? "<=" : r.Op is ">=" or "≥" ? ">=" : null;
            if (op == null || double.IsNaN(r.Value) || double.IsInfinity(r.Value)) continue;
            list.Add(new AttributeRule { Field = f.Key, Op = op, Value = r.Value });
        }
        return list;
    }

    /// <summary>Maps a card text value (e.g. "Occasionally") to 1..n; 0 if unknown/blank.</summary>
    public static int OrdinalValue(string? text, string[] scale)
    {
        var t = (text ?? "").Trim();
        for (int i = 0; i < scale.Length; i++)
            if (string.Equals(scale[i], t, StringComparison.OrdinalIgnoreCase)) return i + 1;
        return int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 1 && n <= scale.Length ? n : 0;
    }

    /// <summary>
    /// The value a rule compares, or null when the player has no value for it (blank in the CSV),
    /// which fails the rule. Attributes use <paramref name="result"/>.FinalAttributes when given.
    /// </summary>
    public static double? ValueOf(string field, Player p, ProgressionResult? result)
    {
        if (!TryGetField(field, out var f)) return null;
        switch (f.Kind)
        {
            case AttributeRuleFieldKind.TrainedAttribute:
                if (result?.FinalAttributes is { Count: > 0 } fa && fa.TryGetValue(f.Key, out var tv)) return tv;
                return p.Attributes.TryGetValue(f.Key, out var cv) ? cv : null;
            case AttributeRuleFieldKind.CardNumber:
                var v = CardNumbers.First(c => c.Key == f.Key).Get(p);
                return v > 0 ? v : null;
            case AttributeRuleFieldKind.Ordinal:
                var (_, _, scale, get) = Ordinals.First(o => o.Key == f.Key);
                var o = OrdinalValue(get(p), scale);
                return o > 0 ? o : null;
            default:
                return null;
        }
    }

    public static bool Passes(AttributeRule r, Player p, ProgressionResult? result)
    {
        if (r.IsSkill)
            return p.Skills.Any(s => string.Equals(s?.Trim(), r.SkillName, StringComparison.OrdinalIgnoreCase));
        var v = ValueOf(r.Field, p, result);
        if (v == null) return false;
        return r.Op == "<=" ? v.Value <= r.Value : v.Value >= r.Value;
    }

    /// <summary>All rules pass (empty = true).</summary>
    public static bool PassesAll(IEnumerable<AttributeRule> rules, Player p, ProgressionResult? result) =>
        rules.All(r => Passes(r, p, result));
}
