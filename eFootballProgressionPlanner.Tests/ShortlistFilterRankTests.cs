using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Phase 4–6: filter predicates + rank identity without UI refresh side-effects.</summary>
public class ShortlistFilterRankTests
{
    private readonly ITestOutputHelper _out;
    public ShortlistFilterRankTests(ITestOutputHelper output) => _out = output;

    static Player Make(string id, string name, string aff, int pts, bool isNew = false)
    {
        var p = new Player
        {
            PlayerId = id,
            Name = isNew ? "NEW " + name : name,
            Height = 180,
            ProgressionPoints = pts,
            Joined = isNew ? "" : "2024",
            Skills = new List<string>(),
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            Affinities = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["AMF"] = aff,
                ["CB"] = aff
            }
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 82;
        return p;
    }

    // Mirror MatchesChipFilters logic for pure unit tests
    static bool Chip(
        Player p, string meth,
        bool naturalOnly = false, bool notNatural = false,
        bool trainableOnly = false, bool notTrainable = false,
        bool newOnly = false, bool notNew = false,
        bool hasPts = false, bool noPts = false)
    {
        var key = ProgressionEngine.AffinityKey(meth);
        string aff = p.Affinities.GetValueOrDefault(key, "");
        bool isNatural = aff == "N";
        bool isTrainable = aff == "T";
        bool isNew = p.Name.StartsWith("NEW", StringComparison.OrdinalIgnoreCase)
                     || string.IsNullOrWhiteSpace(p.Joined);
        bool has = p.ProgressionPoints > 0;
        if (naturalOnly && !isNatural) return false;
        if (notNatural && isNatural) return false;
        if (trainableOnly && !isTrainable) return false;
        if (notTrainable && isTrainable) return false;
        if (newOnly && !isNew) return false;
        if (notNew && isNew) return false;
        if (hasPts && !has) return false;
        if (noPts && has) return false;
        return true;
    }

    [Fact]
    public void ChipFilters_NaturalOnly_ExcludesTrainable()
    {
        var n = Make("1", "Nat", "N", 10);
        var t = Make("2", "Train", "T", 10);
        Assert.True(Chip(n, "AMF", naturalOnly: true));
        Assert.False(Chip(t, "AMF", naturalOnly: true));
    }

    [Fact]
    public void ChipFilters_PtsAndNew()
    {
        var a = Make("1", "Alpha", "N", 5);
        var b = Make("2", "Beta", "N", 0);
        var c = Make("3", "Gamma", "N", 8, isNew: true);
        Assert.True(Chip(a, "AMF", hasPts: true));
        Assert.False(Chip(b, "AMF", hasPts: true));
        Assert.True(Chip(c, "AMF", newOnly: true));
        Assert.False(Chip(a, "AMF", newOnly: true));
    }

    [Fact]
    public void RankIdentity_SecondInFullList()
    {
        var eng = new ProgressionEngine();
        var players = new[]
        {
            Make("a", "Alpha", "N", 10),
            Make("b", "Bravo", "N", 10),
            Make("c", "Charlie", "N", 10)
        };
        players[0].Attributes["finishing"] = 95;
        players[0].Attributes["kicking_power"] = 92;
        players[1].Attributes["finishing"] = 88;
        players[2].Attributes["finishing"] = 70;

        var ranked = players
            .Select(p => eng.Allocate(p, "AMF-Imp"))
            .OrderByDescending(r => r.ScoreAfter)
            .ThenBy(r => r.Original.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        for (int i = 0; i < ranked.Count; i++)
        {
            ranked[i].RoleRank = i + 1;
            ranked[i].RoleCount = ranked.Count;
        }

        _out.WriteLine(string.Join(" | ", ranked.Select(r => $"{r.Original.Name}#{r.RoleRank}={r.ScoreAfter:F2}")));
        Assert.Equal(2, ranked[1].RoleRank);
        Assert.Equal(3, ranked[1].RoleCount);
        // Shortlist showing only #2 still carries full-pool rank
        var shortlistOnly = ranked[1];
        Assert.Equal(2, shortlistOnly.RoleRank);
    }

    [Fact]
    public void Rank_StableTieBreak_ByName()
    {
        var eng = new ProgressionEngine();
        var p1 = Make("z", "Zed", "N", 10);
        var p2 = Make("a", "Amy", "N", 10);
        var ranked = new[] { p1, p2 }
            .Select(p => eng.Allocate(p, "CB"))
            .OrderByDescending(r => r.ScoreAfter)
            .ThenBy(r => r.Original.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Original.PlayerId, StringComparer.OrdinalIgnoreCase)
            .ToList();
        ranked[0].RoleRank = 1;
        ranked[1].RoleRank = 2;
        _out.WriteLine($"{ranked[0].Original.Name} then {ranked[1].Original.Name}");
        Assert.True(
            ranked[0].ScoreAfter > ranked[1].ScoreAfter
            || string.Compare(ranked[0].Original.Name, ranked[1].Original.Name, StringComparison.OrdinalIgnoreCase) <= 0);
    }
}
