using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Domain.Roles;

public enum ThresholdKind
{
    /// <summary>Full value up to Value − 1, much less per point above.</summary>
    Breakpoint,
    /// <summary>Something unlocks at Value.</summary>
    Step,
}

/// <summary>A game threshold adopted in Docs/SOURCES_LEDGER.md (in-match value, like role targets).</summary>
public sealed class GameThreshold
{
    public string Attribute { get; init; } = "";
    public int Value { get; init; }
    public ThresholdKind Kind { get; init; }
    public int ShortWindow { get; init; } = 2;
    public bool FlagAbove { get; init; }
    public string Source { get; init; } = "";
    public string Grade { get; init; } = "";
    public string Note { get; init; } = "";
}

/// <summary>A role target that sits just off a <see cref="GameThreshold"/>.</summary>
public sealed record ThresholdFinding(string Role, bool IsSub, string Band, string Attribute, int Value, int Suggested, GameThreshold Threshold)
{
    public bool IsAbove => Value > Threshold.Value;

    /// <summary>Plain-English reason, e.g. "Acceleration 88 is 2 short of 90 (S1, S2): …".</summary>
    public string Message
    {
        get
        {
            string attr = AttributeRules.DisplayName(Attribute);
            string head = IsAbove
                ? $"{attr} {Value} is past the breakpoint at {Threshold.Value}"
                : $"{attr} {Value} is {Threshold.Value - Value} short of {(Threshold.Kind == ThresholdKind.Step ? "the step at " : "")}{Threshold.Value}";
            return $"{head} ({Threshold.Source}): {Threshold.Note}";
        }
    }
}

/// <summary>
/// Game thresholds from the embedded Data/thresholds.builtin.json, and the check that flags role targets
/// just short of a threshold (or past a breakpoint). Findings are advice: a target off a threshold can be
/// a deliberate choice.
/// </summary>
public static class GameThresholds
{
    public const string ResourceName = "eFootballProgressionPlanner.Data.thresholds.builtin.json";

    sealed class ThresholdFile
    {
        public int Version { get; init; } = 1;
        public List<GameThreshold> Thresholds { get; init; } = new();
    }

    static IReadOnlyList<GameThreshold>? _all;

    public static IReadOnlyList<GameThreshold> All => _all ??= Parse(ReadEmbedded());

    public static IReadOnlyList<GameThreshold> Parse(string json)
    {
        var file = JsonSerializer.Deserialize<ThresholdFile>(json, RoleRegistry.JsonOptions)
                   ?? throw new InvalidDataException("thresholds: empty file");
        var known = ProgressionEngine.Categories.Values.SelectMany(a => a).ToHashSet(StringComparer.Ordinal);
        foreach (var t in file.Thresholds)
        {
            if (!known.Contains(t.Attribute)) throw new InvalidDataException($"thresholds: unknown attribute '{t.Attribute}'");
            if (t.Value < 2 || t.Value > 99) throw new InvalidDataException($"thresholds: {t.Attribute} value {t.Value} outside 2–99");
            if (t.ShortWindow < 0 || t.ShortWindow > 5) throw new InvalidDataException($"thresholds: {t.Attribute} window {t.ShortWindow} outside 0–5");
        }
        return file.Thresholds;
    }

    /// <summary>Findings for one role (every band). At most one finding per target: the nearest threshold wins.</summary>
    public static List<ThresholdFinding> Check(RoleDefinition role, IReadOnlyList<GameThreshold>? thresholds = null)
    {
        thresholds ??= All;
        var found = new List<ThresholdFinding>();
        foreach (var band in new[] { "S", "A", "B" })
        {
            foreach (var (attr, value) in role.Floors.ForBand(band)!)
            {
                ThresholdFinding? best = null;
                foreach (var t in thresholds.Where(t => string.Equals(t.Attribute, attr, StringComparison.Ordinal)))
                {
                    bool shortOf = value < t.Value && value >= t.Value - t.ShortWindow;
                    bool above = t.Kind == ThresholdKind.Breakpoint && t.FlagAbove && value > t.Value;
                    if (!shortOf && !above) continue;
                    var f = new ThresholdFinding(role.Name, role.IsSub, band, attr, value, t.Value, t);
                    if (best == null || Math.Abs(t.Value - value) < Math.Abs(best.Suggested - best.Value)) best = f;
                }
                if (best != null) found.Add(best);
            }
        }
        return found;
    }

    public static List<ThresholdFinding> CheckAll(IEnumerable<RoleDefinition> roles, IReadOnlyList<GameThreshold>? thresholds = null) =>
        roles.SelectMany(r => Check(r, thresholds)).ToList();

    static string ReadEmbedded()
    {
        using var stream = typeof(GameThresholds).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
