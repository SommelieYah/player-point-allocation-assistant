using System;
using System.Collections.Generic;
using System.Globalization;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

public class ScoreBreakdownTests
{
    private readonly ITestOutputHelper _out;
    public ScoreBreakdownTests(ITestOutputHelper output) => _out = output;

    static Player Make()
    {
        var p = new Player
        {
            Name = "BD",
            Height = 188,
            Skills = new List<string> { "Interception", "Blocker", "Sliding Tackle" },
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            Playstyle = "Anchor Man",
            StrongFoot = "Right"
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 85;
        p.Attributes["tackling"] = 90;
        p.Attributes["physical_contact"] = 88;
        p.Attributes["def_awareness"] = 90;
        p.Attributes["speed"] = 82;
        p.Attributes["acceleration"] = 83;
        p.Attributes["finishing"] = 70;
        p.Attributes["kicking_power"] = 86;
        p.Attributes["curl"] = 84;
        return p;
    }

    [Fact]
    public void BaseCategories_SumToScoreBase()
    {
        var bd = ProgressionEngine.ScoreDetailed(Make(), "CB");
        double catSum = bd.BaseCategorySum;
        _out.WriteLine($"Sh={bd.BaseShooting:F2} Pa={bd.BasePassing:F2} Dr={bd.BaseDribbling:F2}");
        _out.WriteLine($"De={bd.BaseDefending:F2} Ph={bd.BasePhysical:F2} GK={bd.BaseGk:F2}");
        _out.WriteLine($"CatSum={catSum:F2} Score_Base={bd.BaseWeightedScore:F2}");
        // Category parts are each rounded to 2 dp, so their sum may differ by a rounding step or two
        Assert.InRange(Math.Abs(bd.BaseWeightedScore - catSum), 0, 0.03);
    }

    [Fact]
    public void AdditiveSum_EqualsTotalFinal()
    {
        var bd = ProgressionEngine.ScoreDetailed(Make(), "CB");
        Assert.True(bd.DiminishingReturnsDeduction <= 0);
        Assert.InRange(Math.Abs(bd.TotalFinalScore - bd.AdditiveSum()), 0, 0.015);
        Assert.True(bd.ActiveSkillCount > 0);
    }
}
