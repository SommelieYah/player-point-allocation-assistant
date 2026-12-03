using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Position-relevant skills ordered by importance (1 = most important).
/// Alternates on the same rank (e.g. "A / B") are treated as any-of.
/// </summary>
public static class SkillRankService
{
    public static readonly Dictionary<string, string[][]> PreferredSkillsRanked = new()
    {
        ["GK"] = new[]
        {
            new[] { "GK Penalty Saver" },
            new[] { "GK Directing Defense" },
            new[] { "Fighting Spirit" },
            new[] { "GK High Punt", "GK Low Punt" },
            new[] { "GK Spirit Roar" },
            new[] { "GK Long Throw", "GK Long Throws" },
            new[] { "Low Lofted Pass", "Through Passing", "One Touch Pass" },
        },
        ["CB"] = new[]
        {
            new[] { "Interception" },
            new[] { "Blocker" },
            new[] { "Aerial Superiority" },
            new[] { "Aerial Fort", "Aerial Forte", "Bullet Header" },
            new[] { "Heading" },
            new[] { "Man Marking" },
            new[] { "Long Reach Tackle" },
            new[] { "Sliding Tackle" },
            new[] { "Acrobatic Clearance" },
            new[] { "Fortress" },
            new[] { "Fighting Spirit" },
            new[] { "Track Back" },
        },
        ["LB"] = new[]
        {
            new[] { "Pinpoint Crossing" },
            new[] { "Edged Crossing" },
            new[] { "Track Back" },
            new[] { "Interception" },
            new[] { "Acceleration Burst" },
            new[] { "Momentum Dribbling" },
            new[] { "Outside Curler" },
            new[] { "Sliding Tackle" },
            new[] { "Double Touch", "Sole Control" },
            new[] { "Fighting Spirit" },
        },
        ["RB"] = new[]
        {
            new[] { "Pinpoint Crossing" },
            new[] { "Edged Crossing" },
            new[] { "Track Back" },
            new[] { "Interception" },
            new[] { "Acceleration Burst" },
            new[] { "Momentum Dribbling" },
            new[] { "Outside Curler" },
            new[] { "Sliding Tackle" },
            new[] { "Double Touch", "Sole Control" },
            new[] { "Fighting Spirit" },
        },
        ["DMF"] = new[]
        {
            new[] { "Interception" },
            new[] { "Blocker" },
            new[] { "Track Back" },
            new[] { "Man Marking" },
            new[] { "Through Passing" },
            new[] { "One Touch Pass" },
            new[] { "Fighting Spirit" },
            new[] { "Fortress" },
            new[] { "Long Reach Tackle" },
            new[] { "Phenomenal Pass", "Game-Changing Pass" },
            new[] { "Sliding Tackle" },
        },
        ["DMFv2"] = new[]
        {
            new[] { "Through Passing" },
            new[] { "One Touch Pass" },
            new[] { "Phenomenal Pass", "Game-Changing Pass" },
            new[] { "Interception" },
            new[] { "Track Back" },
            new[] { "Fighting Spirit" },
            new[] { "Weighted Pass" },
            new[] { "Blocker" },
            new[] { "Man Marking" },
            new[] { "Sliding Tackle" },
        },
        ["CMF"] = new[]
        {
            new[] { "One Touch Pass" },
            new[] { "Through Passing" },
            new[] { "Visionary Pass" },
            new[] { "Phenomenal Pass" },
            new[] { "Interception" },
            new[] { "Fighting Spirit" },
            new[] { "Weighted Pass" },
            new[] { "Track Back" },
            new[] { "Game-Changing Pass" },
            new[] { "Attack Trigger" },
        },
        ["LMF"] = new[]
        {
            new[] { "Pinpoint Crossing", "Edged Crossing" },
            new[] { "Acceleration Burst" },
            new[] { "Momentum Dribbling" },
            new[] { "Double Touch" },
            new[] { "Sole Control" },
            new[] { "Outside Curler" },
            new[] { "Through Passing" },
            new[] { "Long Range Curler", "Long-Range Curler" },
            new[] { "Phenomenal Pass" },
            new[] { "Fighting Spirit" },
        },
        ["RMF"] = new[]
        {
            new[] { "Pinpoint Crossing", "Edged Crossing" },
            new[] { "Acceleration Burst" },
            new[] { "Momentum Dribbling" },
            new[] { "Double Touch" },
            new[] { "Sole Control" },
            new[] { "Outside Curler" },
            new[] { "Through Passing" },
            new[] { "Long Range Curler", "Long-Range Curler" },
            new[] { "Phenomenal Pass" },
            new[] { "Fighting Spirit" },
        },
        ["AMF"] = new[]
        {
            new[] { "Through Passing" },
            new[] { "One Touch Pass" },
            new[] { "Visionary Pass" },
            new[] { "Phenomenal Finishing" },
            new[] { "One-time Shot", "First Time Shot" },
            new[] { "Phenomenal Pass" },
            new[] { "Double Touch" },
            new[] { "Long Range Curler", "Long-Range Curler", "Blitz Curler" },
            new[] { "Sole Control" },
            new[] { "Willpower", "Attack Trigger" },
        },
        ["LWF"] = new[]
        {
            new[] { "Phenomenal Finishing" },
            new[] { "Acceleration Burst" },
            new[] { "Momentum Dribbling" },
            new[] { "Double Touch" },
            new[] { "Sole Control" },
            new[] { "Long Range Curler", "Long-Range Curler", "Blitz Curler" },
            new[] { "One-time Shot", "First Time Shot" },
            new[] { "Pinpoint Crossing", "Edged Crossing" },
            new[] { "Magnetic Feet" },
            new[] { "Outside Curler" },
            new[] { "Gamesmanship" },
        },
        ["RWF"] = new[]
        {
            new[] { "Phenomenal Finishing" },
            new[] { "Acceleration Burst" },
            new[] { "Momentum Dribbling" },
            new[] { "Double Touch" },
            new[] { "Sole Control" },
            new[] { "Long Range Curler", "Long-Range Curler", "Blitz Curler" },
            new[] { "One-time Shot", "First Time Shot" },
            new[] { "Pinpoint Crossing", "Edged Crossing" },
            new[] { "Magnetic Feet" },
            new[] { "Outside Curler" },
            new[] { "Gamesmanship" },
        },
        ["SS"] = new[]
        {
            new[] { "Phenomenal Finishing" },
            new[] { "One-time Shot", "First Time Shot" },
            new[] { "First Time Shot" },
            new[] { "Acrobatic Finishing" },
            new[] { "Willpower" },
            new[] { "Double Touch" },
            new[] { "Long Range Shooting", "Long Range Curler", "Long-Range Curler" },
            new[] { "Chip Shot Control" },
            new[] { "Through Passing" },
            new[] { "Super-Sub", "Super Sub" },
        },
        ["CF"] = new[]
        {
            new[] { "Phenomenal Finishing" },
            new[] { "One-time Shot", "First Time Shot" },
            new[] { "Heading", "Bullet Header" },
            new[] { "Aerial Superiority", "Aerial Fort", "Aerial Forte" },
            new[] { "Acrobatic Finishing" },
            new[] { "Willpower" },
            new[] { "First Time Shot" },
            new[] { "Long Range Shooting" },
            new[] { "Chip Shot Control" },
            new[] { "Super-Sub", "Super Sub" },
            new[] { "Fighting Spirit" },
        },
        ["CF-Sub"] = new[]
        {
            new[] { "Phenomenal Finishing" },
            new[] { "One-time Shot", "First Time Shot" },
            new[] { "Super-Sub", "Super Sub" },
            new[] { "Heading", "Bullet Header" },
            new[] { "Acrobatic Finishing" },
            new[] { "Willpower" },
            new[] { "Long Range Shooting" },
            new[] { "Chip Shot Control" },
            new[] { "Fighting Spirit" },
        },
    };

    private static string Normalize(string s) =>
        s.Trim().Replace("–", "-").Replace("—", "-");

    private static string RoleKey(string methodology)
    {
        if (string.IsNullOrEmpty(methodology)) return methodology;
        // A registered role (built-in or custom, starter or sub) uses its position's table
        if (Domain.Roles.RoleRegistry.Get(methodology)?.Position is { Length: > 0 } pos
            && PreferredSkillsRanked.ContainsKey(pos))
            return pos;
        // Names the registry doesn't know: the old fixed mapping
        return methodology switch
        {
            "GK" or "GK-Sub" => "GK",

            "CB" or "CB-Sub" => "CB",

            "LB" or "LB-Def" or "LB-Def-Sub" or "LB-Off" or "LB-Off-Sub" => "LB",
            "RB" or "RB-Def" or "RB-Def-Sub" or "RB-Off" or "RB-Off-Sub" => "RB",

            "DMF" or "DMF-Def" or "DMF-Def-Sub" or "DMF-Pass" or "DMF-Pivot"
                or "DMF-Pivot-Sub" or "DMF-Launch" or "DMF-Launch-Sub" or "DMFv2" => "DMF",

            "CMF" or "CMF-Sub" => "CMF",
            "AMF" or "AMF-Sub" or "AMF-Pass" or "AMF-Pass-Sub"
                or "AMF-Drib" or "AMF-Drib-Sub" or "AMF-Speed" or "AMF-Speed-Sub"
                or "AMF-Imp" => "AMF",

            "LMF" or "LMF-Def" or "LMF-Def-Sub" or "LMF-Imp" => "LMF",
            "RMF" or "RMF-Def" or "RMF-Def-Sub" or "RMF-Imp" => "RMF",

            "LWF" or "LWF-Cut" or "LWF-Cut-Sub" or "LWF-Cross" or "LWF-Cross-Sub"
                or "LWF-Sub" or "LWF-Imp" => "LWF",
            "RWF" or "RWF-Cut" or "RWF-Cut-Sub" or "RWF-Cross" or "RWF-Cross-Sub"
                or "RWF-Sub" or "RWF-Imp" => "RWF",

            "SS" or "SS-Sub" or "SS-Imp" => "SS",

            "CF" or "CF-Pace" or "CF-Pace-Sub" or "CF-Trgt" or "CF-Trgt-Sub"
                or "CF-Pchr" or "CF-Sub" => "CF",

            _ => methodology
        };
    }

    private static bool PlayerHasAny(Player p, string[] alts)
    {
        var skills = p.Skills;
        foreach (var alt in alts)
        {
            var n = Normalize(alt);
            foreach (var sk in skills)
            {
                if (string.Equals(Normalize(sk), n, StringComparison.OrdinalIgnoreCase))
                    return true;
                // soft contains for minor naming drift
                if (Normalize(sk).Contains(n, StringComparison.OrdinalIgnoreCase) ||
                    n.Contains(Normalize(sk), StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }

    /// <summary>Count of ranked relevant skills the player has for the role.</summary>
    public static int CountRelevant(Player p, string methodology)
    {
        var key = RoleKey(methodology);
        if (!PreferredSkillsRanked.TryGetValue(key, out var ranks))
            return 0;
        int n = 0;
        foreach (var alts in ranks)
        {
            if (PlayerHasAny(p, alts)) n++;
        }
        return n;
    }

    /// <summary>True if the player has all of the top 3 ranked skill groups for the role.</summary>
    public static bool HasTop3(Player p, string methodology)
    {
        var key = RoleKey(methodology);
        if (!PreferredSkillsRanked.TryGetValue(key, out var ranks))
            return false;
        int need = Math.Min(3, ranks.Length);
        for (int i = 0; i < need; i++)
        {
            if (!PlayerHasAny(p, ranks[i])) return false;
        }
        return true;
    }


    /// <summary>
    /// Linear rank weight: rank 1 = ranks.Length, rank N = 1.
    /// Alternates in the same rank share one weight (awarded at most once).
    /// </summary>
    public static double RankWeight(int rank1Based, int totalRanks) =>
        Math.Max(1.0, totalRanks - rank1Based + 1);

    /// <summary>Sum of weights for relevant skills the player owns.</summary>
    public static double SkillScore(Player p, string methodology)
    {
        var key = RoleKey(methodology);
        if (!PreferredSkillsRanked.TryGetValue(key, out var ranks) || ranks.Length == 0)
            return 0;
        double sum = 0;
        for (int i = 0; i < ranks.Length; i++)
        {
            if (PlayerHasAny(p, ranks[i]))
                sum += RankWeight(i + 1, ranks.Length);
        }
        return sum;
    }

    /// <summary>Max possible skill score if the player owned every rank group.</summary>
    public static double MaxSkillScore(string methodology)
    {
        var key = RoleKey(methodology);
        if (!PreferredSkillsRanked.TryGetValue(key, out var ranks) || ranks.Length == 0)
            return 0;
        double sum = 0;
        for (int i = 0; i < ranks.Length; i++)
            sum += RankWeight(i + 1, ranks.Length);
        return sum;
    }

    /// <summary>0..1 fraction of max position skill weight owned.</summary>
    public static double SkillFactor(Player p, string methodology)
    {
        double max = MaxSkillScore(methodology);
        if (max <= 0) return 0;
        return SkillScore(p, methodology) / max;
    }

    /// <summary>
    /// 1-based rank of this skill for the role, or 0 if not on the preferred list.
    /// Alternates in the same rank group share the same rank number.
    /// </summary>
    public static int GetSkillRank(string skillName, string methodology)
    {
        if (string.IsNullOrWhiteSpace(skillName)) return 0;
        var key = RoleKey(methodology);
        if (!PreferredSkillsRanked.TryGetValue(key, out var ranks)) return 0;
        var n = Normalize(skillName);
        for (int i = 0; i < ranks.Length; i++)
        {
            foreach (var alt in ranks[i])
            {
                var a = Normalize(alt);
                if (string.Equals(n, a, StringComparison.OrdinalIgnoreCase))
                    return i + 1;
                if (n.Contains(a, StringComparison.OrdinalIgnoreCase) ||
                    a.Contains(n, StringComparison.OrdinalIgnoreCase))
                    return i + 1;
            }
        }
        return 0;
    }

    /// <summary>All ranked skill groups for the role (display label, rank 1..n).</summary>
    public static IReadOnlyList<(int Rank, string Label, string[] Alts)> GetRankedSkillGroups(string methodology)
    {
        var key = RoleKey(methodology);
        if (!PreferredSkillsRanked.TryGetValue(key, out var ranks))
            return Array.Empty<(int, string, string[])>();
        var list = new List<(int, string, string[])>();
        for (int i = 0; i < ranks.Length; i++)
            list.Add((i + 1, string.Join(" / ", ranks[i]), ranks[i]));
        return list;
    }

    public static IReadOnlyList<string> TopSkillsFor(string methodology, int take = 3)
    {
        var key = RoleKey(methodology);
        if (!PreferredSkillsRanked.TryGetValue(key, out var ranks))
            return Array.Empty<string>();
        return ranks.Take(take).Select(a => string.Join(" / ", a)).ToList();
    }
}
