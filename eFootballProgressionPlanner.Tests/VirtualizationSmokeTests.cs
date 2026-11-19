using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class VirtualizationSmokeTests
{
    private static Player MakePlayer(int i)
    {
        var attrs = new Dictionary<string, int>
        {
            ["finishing"] = 70 + (i % 20),
            ["acceleration"] = 75 + (i % 15),
            ["speed"] = 74 + (i % 16),
            ["dribbling"] = 72 + (i % 18),
            ["tight_possession"] = 70 + (i % 12),
            ["low_pass"] = 73 + (i % 14),
            ["lofted_pass"] = 70 + (i % 10),
            ["ball_control"] = 72 + (i % 11),
            ["stamina"] = 80 + (i % 10),
            ["def_awareness"] = 68 + (i % 20),
            ["tackling"] = 67 + (i % 18),
            ["physical_contact"] = 75 + (i % 12),
            ["jumping"] = 70 + (i % 15),
            ["heading"] = 71 + (i % 14),
            ["kicking_power"] = 76 + (i % 10),
            ["balance"] = 72 + (i % 13),
            ["att_awareness"] = 74 + (i % 12),
            ["aggression"] = 70 + (i % 10),
            ["def_engagement"] = 68 + (i % 10),
            ["set_piece"] = 65,
            ["curl"] = 68,
            ["gk_reflexes"] = 80,
            ["gk_reach"] = 78,
            ["gk_awareness"] = 77,
            ["gk_catching"] = 76,
            ["gk_parrying"] = 75,
        };
        var roles = new[] { "GK", "CB", "LB", "RB", "DMF", "CMF", "AMF", "LWF", "RWF", "SS", "CF" };
        var pos = roles[i % roles.Length];
        return new Player
        {
            Name = $"Smoke Player {i:D4}",
            PlayerId = $"smoke-{i}",
            Position = pos,
            Playstyle = "Box-to-Box",
            Nationality = "Testland",
            League = "Smoke League",
            Height = 170 + (i % 25),
            ProgressionPoints = i % 7 == 0 ? 0 : 12 + (i % 40),
            Affinities = new Dictionary<string, string> { [pos] = "N" },
            Attributes = attrs,
            Skills = new List<string> { "Through Passing", "Interception", "Fighting Spirit" }
        };
    }

    [Fact]
    public void Allocate_500_Players_Completes_Under_Budget()
    {
        var engine = new ProgressionEngine();
        var players = Enumerable.Range(0, 500).Select(MakePlayer).ToList();
        var roles = new[] { "CF", "CB", "CMF", "GK", "LB" };
        var sw = Stopwatch.StartNew();
        int done = 0;
        foreach (var p in players)
        {
            var r = engine.Allocate(p, roles[done % roles.Length]);
            Assert.True(r.ScoreAfter >= 0);
            done++;
        }
        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 30_000,
            $"500 allocates took {sw.ElapsedMilliseconds}ms");
    }

    [Fact]
    public void Materialize_600_PlayerRows_Under_Budget()
    {
        var engine = new ProgressionEngine();
        var players = Enumerable.Range(0, 600).Select(MakePlayer).ToList();
        var roles = ProgressionEngine.AllMethodologies.Where(m => !m.Contains("-Sub")).ToArray();
        var sw = Stopwatch.StartNew();
        var rows = new List<PlayerRow>(600);
        foreach (var p in players)
        {
            string meth = roles.Contains(p.Position) ? p.Position : "CMF";
            rows.Add(new PlayerRow
            {
                Player = p,
                Methodology = meth,
                Result = engine.Allocate(p, meth)
            });
        }
        sw.Stop();
        Assert.Equal(600, rows.Count);
        double sum = rows.Sum(r => r.ScoreAfter + r.RelevantSkillCount);
        Assert.True(sum > 0);
        Assert.True(sw.ElapsedMilliseconds < 45_000,
            $"600 row materialize took {sw.ElapsedMilliseconds}ms");
    }
}
