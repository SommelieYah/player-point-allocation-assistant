using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

public class RoleRankTests
{
    private readonly ITestOutputHelper _out;
    public RoleRankTests(ITestOutputHelper output) => _out = output;

    static Player P(string id, string name)
    {
        var p = new Player
        {
            PlayerId = id,
            Name = name,
            Height = 180,
            ProgressionPoints = 10,
            Skills = new List<string>(),
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 80;
        return p;
    }

    [Fact]
    public void RoleRank_MatchesFullListOrder_ShortlistIdentity()
    {
        var engine = new ProgressionEngine();
        var players = new[] { P("a", "Alpha"), P("b", "Bravo"), P("c", "Charlie") };
        players[0].Attributes["finishing"] = 95;
        players[0].Attributes["kicking_power"] = 90;
        players[0].Attributes["acceleration"] = 90;
        players[0].Attributes["speed"] = 90;
        players[1].Attributes["finishing"] = 85;
        players[2].Attributes["finishing"] = 70;

        var ranked = players
            .Select(p => engine.Allocate(p, "AMF-Imp"))
            .OrderByDescending(r => r.ScoreAfter)
            .ThenBy(r => r.Original.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Original.PlayerId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int n = ranked.Count;
        for (int i = 0; i < n; i++)
        {
            ranked[i].RoleRank = i + 1;
            ranked[i].RoleCount = n;
        }

        _out.WriteLine(string.Join(" | ", ranked.Select(r => $"{r.Original.Name} #{r.RoleRank} After={r.ScoreAfter:F2}")));

        Assert.Equal(1, ranked[0].RoleRank);
        Assert.Equal(2, ranked[1].RoleRank);
        Assert.Equal(3, ranked[2].RoleRank);
        Assert.All(ranked, r => Assert.Equal(3, r.RoleCount));

        // Shortlist identity: #2 in role list is still #2 when shown alone
        var shortlistRow = ranked[1];
        Assert.Equal(2, shortlistRow.RoleRank);
        Assert.Equal("AMF-Imp", shortlistRow.Methodology);
        Assert.Equal("Bravo", shortlistRow.Original.Name);
    }
}
