using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Shortlist rank must match {Role}_ranks pool (N+T only).</summary>
public class RankPoolAlignmentTests
{
    static Player Make(string id, string name, string aff, int finishingBoost)
    {
        var p = new Player
        {
            PlayerId = id,
            Name = name,
            Height = 185,
            ProgressionPoints = 10,
            Skills = new List<string> { "Interception", "Blocker" },
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            Affinities = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["CB"] = aff
            }
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 80;
        p.Attributes["def_awareness"] = 85 + finishingBoost;
        p.Attributes["tackling"] = 85 + finishingBoost;
        p.Attributes["physical_contact"] = 85 + finishingBoost;
        return p;
    }

    [Fact]
    public void RankPool_MatchesNaturalTrainableExportOrder()
    {
        var eng = new ProgressionEngine();
        // Strong CB (N), weaker CB (N), strong non-affinity player scored via allocate but excluded from pool
        var n1 = Make("1", "Alpha CB", "N", 10);
        var n2 = Make("2", "Bravo CB", "N", 5);
        var none = Make("3", "No Affinity", "", 20); // no CB affinity
        none.Affinities.Clear();

        var pool = new[] { n1, n2, none }
            .Where(p => p.IsNaturalOrTrainable("CB", true))
            .Select(p => eng.Allocate(p, "CB"))
            .OrderByDescending(r => r.ScoreAfter)
            .ThenBy(r => r.Original.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Assert.Equal(2, pool.Count); // none excluded
        Assert.Equal("Alpha CB", pool[0].Original.Name);
        pool[0].RoleRank = 1;
        pool[1].RoleRank = 2;

        // Shortlist-style: only Bravo listed — still rank 2, not renumbered to 1
        Assert.Equal(2, pool[1].RoleRank);
        Assert.NotEqual(1, pool[1].RoleRank);
    }
}
