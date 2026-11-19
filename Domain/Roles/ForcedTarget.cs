using System;
using System.Collections.Generic;
using System.Linq;

namespace eFootballProgressionPlanner.Domain.Roles;

/// <summary>
/// A forced attribute target: before normal planning, train the category containing
/// <see cref="Attribute"/> until its IN-MATCH value (manager boost + boosters) reaches
/// <see cref="Target"/>, or as close as caps/points allow. Lists are ordered (first is trained first).
/// </summary>
public sealed class ForcedTarget
{
    public string Attribute { get; set; } = "";
    public int Target { get; set; }

    public ForcedTarget() { }
    public ForcedTarget(string attribute, int target) { Attribute = attribute; Target = target; }

    public ForcedTarget Clone() => new(Attribute, Target);

    public override string ToString() => $"{Attribute} {Target}";

    /// <summary>Lowest/highest accepted in-match target (99 + booster can read 100).</summary>
    public const int MinTarget = 40;
    public const int MaxTarget = 100;

    /// <summary>
    /// Drops entries with unknown/untrainable attributes and clamps targets; keeps order and the
    /// first entry per attribute.
    /// </summary>
    public static ForcedTarget[] Normalize(IEnumerable<ForcedTarget>? list, Func<string, bool> isTrainable)
    {
        if (list == null) return Array.Empty<ForcedTarget>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var outList = new List<ForcedTarget>();
        foreach (var t in list)
        {
            var attr = (t?.Attribute ?? "").Trim().ToLowerInvariant();
            if (attr.Length == 0 || !isTrainable(attr) || !seen.Add(attr)) continue;
            outList.Add(new ForcedTarget(attr, Math.Clamp(t!.Target, MinTarget, MaxTarget)));
        }
        return outList.ToArray();
    }
}
