using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using eFootballProgressionPlanner.Models;

namespace eFootballProgressionPlanner.Domain.Roles;

// Body profiles are data (Data/body_profiles.builtin.json + PlannerData/body_profiles.user.json).
// A role names one CUT profile (lowers attribute floors for cards with the right physique, so fewer
// training points are needed) and one FIT profile (body bonus added to First 23 Fit, not to points).
//
// Schema (both kinds share the condition shape):
//   condition  { "Metric": "torso_collision", "Op": ">=" | "<=", "Value": 52.5 }
//              { "Op": "has skill", "Skill": "Momentum Dribbling" }
//   cut rule   { "Attribute": "tackling", "Cut": 3, "Min": 85, "Match": "all"|"any", "When": [conditions] }
//              → when the conditions match, the attribute's floor drops by Cut (never below Min).
//   fit rule   { "Tiers": [ { "Points": 5, "Match": "all"|"any", "When": [conditions], "Text": "…" }, … ] }
//              → the FIRST tier whose conditions match adds its Points (later tiers are fallbacks).
//              { "Special": "PaceAttackerFrame" } → built-in formula (leg/height ratio, CoG, torso).
// A metric that's missing on the card (0) never matches. "Text" may use {label} {value} {threshold}.

/// <summary>One test on a card's body metric (or skill).</summary>
public sealed class BodyCondition
{
    public string Metric { get; set; } = "";
    /// <summary>"&gt;=", "&lt;=" or "has skill".</summary>
    public string Op { get; set; } = ">=";
    public double Value { get; set; }
    public string? Skill { get; set; }

    public bool IsSkill => string.Equals(Op, "has skill", StringComparison.OrdinalIgnoreCase);
    public BodyCondition Clone() => new() { Metric = Metric, Op = Op, Value = Value, Skill = Skill };
}

/// <summary>Lower an attribute's floor when the card's body matches.</summary>
public sealed class BodyCutRule
{
    public string Attribute { get; set; } = "";
    public int Cut { get; set; }
    public int Min { get; set; }
    /// <summary>"all" (default) or "any" of <see cref="When"/>.</summary>
    public string Match { get; set; } = "all";
    public List<BodyCondition> When { get; set; } = new();

    public BodyCutRule Clone() => new()
    {
        Attribute = Attribute, Cut = Cut, Min = Min, Match = Match, When = When.Select(c => c.Clone()).ToList(),
    };
}

public sealed class BodyCutProfileDef
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public List<BodyCutRule> Cuts { get; set; } = new();

    public BodyCutProfileDef Clone(string? name = null) => new()
    {
        Name = name ?? Name, Description = Description, Cuts = Cuts.Select(r => r.Clone()).ToList(),
    };
}

public sealed class BodyFitTier
{
    public double Points { get; set; }
    public string Match { get; set; } = "all";
    public List<BodyCondition> When { get; set; } = new();
    /// <summary>Reason text; {label} {value} {threshold} are filled from the first condition.</summary>
    public string? Text { get; set; }

    public BodyFitTier Clone() => new()
    {
        Points = Points, Match = Match, When = When.Select(c => c.Clone()).ToList(), Text = Text,
    };
}

public sealed class BodyFitRule
{
    public List<BodyFitTier> Tiers { get; set; } = new();
    /// <summary>Built-in formula instead of tiers (e.g. "PaceAttackerFrame").</summary>
    public string? Special { get; set; }

    public BodyFitRule Clone() => new() { Tiers = Tiers.Select(t => t.Clone()).ToList(), Special = Special };
}

public sealed class BodyFitProfileDef
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    /// <summary>When true (default) a card without body-metric columns gets no fit bonus at all.</summary>
    public bool NeedsBodyMetrics { get; set; } = true;
    public List<BodyFitRule> Rules { get; set; } = new();

    public BodyFitProfileDef Clone(string? name = null) => new()
    {
        Name = name ?? Name, Description = Description, NeedsBodyMetrics = NeedsBodyMetrics,
        Rules = Rules.Select(r => r.Clone()).ToList(),
    };
}

public sealed class BodyProfileFile
{
    public int Version { get; set; } = 1;
    public List<BodyCutProfileDef> CutProfiles { get; set; } = new();
    public List<BodyFitProfileDef> FitProfiles { get; set; } = new();
}

/// <summary>Body metrics a condition can test (CSV columns), with the labels used in logs and the UI.</summary>
public static class BodyMetrics
{
    public sealed record Metric(string Key, string Friendly, string CutLabel, string FitLabel, Func<Player, double> Get);

    public static readonly IReadOnlyList<Metric> All = new Metric[]
    {
        new("arm_coverage_radius", "Arm coverage radius", "arm_coverage", "arm_cov", p => p.ArmCoverageRadius),
        new("leg_coverage_radius", "Leg coverage radius", "leg_coverage", "leg_cov", p => p.LegCoverageRadius),
        new("jumping_height", "Jumping height", "jumping_height", "jumpH", p => p.JumpingHeight),
        new("torso_collision", "Torso collision", "torso_collision", "torso", p => p.TorsoCollision),
        new("height", "Height (cm)", "height", "height", p => p.Height),
        new("weight", "Weight (kg)", "weight", "weight", p => p.Weight),
        new("leg_length_based_height", "Leg-length-based height", "leg_length_based_height", "leg_h", p => p.LegLengthBasedHeight),
        new("arm_length", "Arm length", "arm_length", "arm_len", p => p.ArmLength),
        new("leg_length", "Leg length", "leg_length", "leg_len", p => p.LegLength),
        new("shoulder_width", "Shoulder width", "shoulder_width", "shoulder_w", p => p.ShoulderWidth),
        new("chest_measurement", "Chest measurement", "chest_measurement", "chest", p => p.ChestMeasurement),
        new("thigh_size", "Thigh size", "thigh_size", "thigh", p => p.ThighSize),
        new("waist_size", "Waist size", "waist_size", "waist", p => p.WaistSize),
        new("calf_size", "Calf size", "calf_size", "calf", p => p.CalfSize),
    };

    static readonly Dictionary<string, Metric> ByKey = All.ToDictionary(m => m.Key, StringComparer.OrdinalIgnoreCase);

    public static Metric? Find(string? key) => key != null && ByKey.TryGetValue(key, out var m) ? m : null;

    public static string FriendlyName(string key) => Find(key)?.Friendly ?? key;
}

/// <summary>
/// Built-in body profiles (embedded Data/body_profiles.builtin.json) plus user overrides / new profiles.
/// A user profile with a built-in's name overrides it. "None" always exists and does nothing.
/// </summary>
public static class BodyProfileRegistry
{
    public const string NoneName = "None";

    static readonly object Gate = new();
    static BodyProfileFile? _builtIn;
    static BodyProfileFile _user = new();
    static Dictionary<string, BodyCutProfileDef> _cut = new(StringComparer.OrdinalIgnoreCase);
    static Dictionary<string, BodyFitProfileDef> _fit = new(StringComparer.OrdinalIgnoreCase);
    static bool _built;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static BodyProfileFile BuiltIn
    {
        get
        {
            lock (Gate)
            {
                _builtIn ??= Parse(ReadBuiltInJson(), "built-in body profiles");
                return _builtIn;
            }
        }
    }

    /// <summary>User overrides + new profiles currently applied.</summary>
    public static BodyProfileFile User { get { lock (Gate) return _user; } }

    static void EnsureBuilt()
    {
        if (_built) return;
        lock (Gate)
        {
            if (_built) return;
            var cut = new Dictionary<string, BodyCutProfileDef>(StringComparer.OrdinalIgnoreCase);
            var fit = new Dictionary<string, BodyFitProfileDef>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in BuiltIn.CutProfiles) cut[p.Name] = p;
            foreach (var p in BuiltIn.FitProfiles) fit[p.Name] = p;
            foreach (var p in _user.CutProfiles) cut[p.Name] = p;
            foreach (var p in _user.FitProfiles) fit[p.Name] = p;
            cut[NoneName] = new BodyCutProfileDef { Name = NoneName, Description = "No body-based floor cuts." };
            fit[NoneName] = new BodyFitProfileDef { Name = NoneName, Description = "No body fit bonus." };
            _cut = cut;
            _fit = fit;
            _built = true;
        }
    }

    public static IReadOnlyList<string> CutNames
    {
        get
        {
            EnsureBuilt();
            return OrderNames(_cut.Keys, BuiltIn.CutProfiles.Select(p => p.Name));
        }
    }

    public static IReadOnlyList<string> FitNames
    {
        get
        {
            EnsureBuilt();
            return OrderNames(_fit.Keys, BuiltIn.FitProfiles.Select(p => p.Name));
        }
    }

    static IReadOnlyList<string> OrderNames(IEnumerable<string> keys, IEnumerable<string> builtInOrder)
    {
        var bi = builtInOrder.ToList();
        return new[] { NoneName }
            .Concat(bi)
            .Concat(keys.Where(k => !k.Equals(NoneName, StringComparison.OrdinalIgnoreCase)
                                    && !bi.Contains(k, StringComparer.OrdinalIgnoreCase))
                        .OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            .ToList();
    }

    public static BodyCutProfileDef? GetCut(string? name)
    {
        EnsureBuilt();
        return !string.IsNullOrWhiteSpace(name) && _cut.TryGetValue(name, out var p) ? p : null;
    }

    public static BodyFitProfileDef? GetFit(string? name)
    {
        EnsureBuilt();
        return !string.IsNullOrWhiteSpace(name) && _fit.TryGetValue(name, out var p) ? p : null;
    }

    public static bool IsBuiltInCut(string name) =>
        name.Equals(NoneName, StringComparison.OrdinalIgnoreCase)
        || BuiltIn.CutProfiles.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static bool IsBuiltInFit(string name) =>
        name.Equals(NoneName, StringComparison.OrdinalIgnoreCase)
        || BuiltIn.FitProfiles.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static bool IsOverriddenCut(string name) =>
        IsBuiltInCut(name) && User.CutProfiles.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static bool IsOverriddenFit(string name) =>
        IsBuiltInFit(name) && User.FitProfiles.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Attributes (with minimums) a cut profile can lower — used by RoleLint.</summary>
    public static (string Attr, int Min)[] CutTargets(string? name) =>
        GetCut(name)?.Cuts
            .GroupBy(r => r.Attribute, StringComparer.OrdinalIgnoreCase)
            .Select(g => (g.Key, g.First().Min))
            .ToArray()
        ?? Array.Empty<(string, int)>();

    /// <summary>Replace the user profiles (validated first) and recompute everything that uses them.</summary>
    public static void SetUserProfiles(BodyProfileFile user)
    {
        Validate(user, "user body profiles");
        lock (Gate)
        {
            _user = user;
            _built = false;
        }
        RoleRegistry.RaiseChanged();
    }

    public static void ClearUserProfiles() => SetUserProfiles(new BodyProfileFile());

    // ---------- Parse / serialize / validate ----------

    public static BodyProfileFile Parse(string json, string sourceLabel)
    {
        BodyProfileFile? file;
        try
        {
            file = JsonSerializer.Deserialize<BodyProfileFile>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{sourceLabel}: invalid JSON — {ex.Message}", ex);
        }
        if (file == null) throw new InvalidDataException($"{sourceLabel}: empty file");
        file.CutProfiles ??= new();
        file.FitProfiles ??= new();
        Validate(file, sourceLabel);
        return file;
    }

    public static string Serialize(BodyProfileFile file) =>
        JsonSerializer.Serialize(file, JsonOptions).Replace("\r\n", "\n") + "\n";

    public static void Validate(BodyProfileFile file, string sourceLabel)
    {
        var errors = new List<string>();
        void CheckNames(IEnumerable<string> names, string kind)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in names)
            {
                if (string.IsNullOrWhiteSpace(n)) errors.Add($"a {kind} profile has no name");
                else if (n.Equals(NoneName, StringComparison.OrdinalIgnoreCase)) errors.Add($"\"{NoneName}\" is reserved ({kind})");
                else if (!seen.Add(n.Trim())) errors.Add($"duplicate {kind} profile \"{n}\"");
            }
        }
        void CheckCondition(BodyCondition c, string where)
        {
            if (c.IsSkill)
            {
                if (string.IsNullOrWhiteSpace(c.Skill)) errors.Add($"{where}: skill condition without a skill");
                return;
            }
            if (BodyMetrics.Find(c.Metric) == null) errors.Add($"{where}: unknown metric \"{c.Metric}\"");
            if (c.Op != ">=" && c.Op != "<=") errors.Add($"{where}: operator must be >=, <= or \"has skill\"");
        }
        CheckNames(file.CutProfiles.Select(p => p.Name), "cut");
        CheckNames(file.FitProfiles.Select(p => p.Name), "fit");
        foreach (var p in file.CutProfiles)
            foreach (var r in p.Cuts ?? new())
            {
                var where = $"cut profile \"{p.Name}\"";
                if (string.IsNullOrWhiteSpace(r.Attribute)) errors.Add($"{where}: a rule has no attribute");
                if (r.Cut < 0 || r.Cut > 30) errors.Add($"{where}: cut {r.Cut} out of range 0–30");
                if (r.Min < 0 || r.Min > 99) errors.Add($"{where}: minimum {r.Min} out of range 0–99");
                if ((r.When ?? new()).Count == 0) errors.Add($"{where}: rule for {r.Attribute} has no conditions");
                foreach (var c in r.When ?? new()) CheckCondition(c, where);
            }
        foreach (var p in file.FitProfiles)
            foreach (var r in p.Rules ?? new())
            {
                var where = $"fit profile \"{p.Name}\"";
                if (r.Special != null && r.Special != "PaceAttackerFrame") errors.Add($"{where}: unknown special \"{r.Special}\"");
                foreach (var t in r.Tiers ?? new())
                {
                    if ((t.When ?? new()).Count == 0) errors.Add($"{where}: a tier has no conditions");
                    foreach (var c in t.When ?? new()) CheckCondition(c, where);
                }
            }
        if (errors.Count > 0)
            throw new InvalidDataException($"{sourceLabel}: " + string.Join("; ", errors));
    }

    static string ReadBuiltInJson()
    {
        var asm = typeof(BodyProfileRegistry).Assembly;
        using var s = asm.GetManifestResourceStream("eFootballProgressionPlanner.Data.body_profiles.builtin.json")
                      ?? throw new InvalidOperationException("Embedded body_profiles.builtin.json missing");
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    // ---------- Evaluation ----------

    internal static double Value(Player p, BodyCondition c) => BodyMetrics.Find(c.Metric)?.Get(p) ?? 0;

    /// <summary>A missing metric (0) never matches.</summary>
    internal static bool Matches(Player p, BodyCondition c, Func<Player, string, bool> hasSkill)
    {
        if (c.IsSkill) return !string.IsNullOrWhiteSpace(c.Skill) && hasSkill(p, c.Skill!);
        double v = Value(p, c);
        if (v <= 0) return false;
        return c.Op == "<=" ? v <= c.Value : v >= c.Value;
    }

    internal static bool MatchesAll(Player p, IReadOnlyList<BodyCondition> when, string match, Func<Player, string, bool> hasSkill) =>
        when.Count > 0 && (string.Equals(match, "any", StringComparison.OrdinalIgnoreCase)
            ? when.Any(c => Matches(p, c, hasSkill))
            : when.All(c => Matches(p, c, hasSkill)));

    static string Thr(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    static string ConditionText(Player p, BodyCondition c, bool cut)
    {
        if (c.IsSkill) return $"has {c.Skill}";
        var m = BodyMetrics.Find(c.Metric);
        var label = m == null ? c.Metric : (cut ? m.CutLabel : m.FitLabel);
        var sym = c.Op == "<=" ? "≤" : "≥";
        return $"{label} {Value(p, c):0.#}{sym}{Thr(c.Value)}";
    }

    /// <summary>Log text for a cut rule, e.g. "torso_collision 53.1≥52.5 → −3, min 80".</summary>
    internal static string CutReason(Player p, BodyCutRule r)
    {
        var join = string.Equals(r.Match, "any", StringComparison.OrdinalIgnoreCase) ? " or " : " and ";
        return string.Join(join, r.When.Select(c => ConditionText(p, c, cut: true))) + $" → −{r.Cut}, min {r.Min}";
    }

    /// <summary>Reason text for a fit tier (Text template, or the conditions).</summary>
    internal static string TierReason(Player p, BodyFitTier t)
    {
        if (string.IsNullOrWhiteSpace(t.Text))
        {
            var join = string.Equals(t.Match, "any", StringComparison.OrdinalIgnoreCase) ? " or " : " and ";
            return string.Join(join, t.When.Select(c => ConditionText(p, c, cut: false)));
        }
        var first = t.When.FirstOrDefault(c => !c.IsSkill);
        var m = first == null ? null : BodyMetrics.Find(first.Metric);
        return t.Text
            .Replace("{label}", m?.FitLabel ?? first?.Metric ?? "")
            .Replace("{value}", first == null ? "" : Value(p, first).ToString("0.#"))
            .Replace("{threshold}", first == null ? "" : Thr(first.Value));
    }
}

/// <summary>Reads role profile names written either as names or as the old enum numbers.</summary>
public sealed class ProfileNameConverter : JsonConverter<string>
{
    readonly string[] _byIndex;
    public ProfileNameConverter(params string[] byIndex) => _byIndex = byIndex;

    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString() ?? BodyProfileRegistry.NoneName,
            JsonTokenType.Number when reader.TryGetInt32(out var i) && i >= 0 && i < _byIndex.Length => _byIndex[i],
            JsonTokenType.Null => BodyProfileRegistry.NoneName,
            _ => throw new JsonException("Body profile must be a name"),
        };

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}

public sealed class CutProfileNameConverter : JsonConverter<string>
{
    static readonly ProfileNameConverter Inner =
        new("None", "Goalkeeper", "CentreBack", "DefensiveLine", "TargetForward");
    public override string Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Inner.Read(ref r, t, o);
    public override void Write(Utf8JsonWriter w, string v, JsonSerializerOptions o) => Inner.Write(w, v, o);
}

public sealed class FitProfileNameConverter : JsonConverter<string>
{
    static readonly ProfileNameConverter Inner =
        new("None", "Goalkeeper", "CentreBackFrame", "DefensiveLine", "TargetForward", "PaceAttacker", "Dribbler");
    public override string Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Inner.Read(ref r, t, o);
    public override void Write(Utf8JsonWriter w, string v, JsonSerializerOptions o) => Inner.Write(w, v, o);
}
