using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

public class AdvancedMechanicsTests
{
    private readonly ProgressionEngine _engine = new();
    private readonly ITestOutputHelper _out;
    public AdvancedMechanicsTests(ITestOutputHelper output) => _out = output;

    static Player Make(Action<Player> t)
    {
        var p = new Player
        {
            Name = "Mech",
            Height = 180,
            Skills = new List<string>(),
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            StrongFoot = "Right",
            WfAccuracy = "Medium",
            WfUsage = "Occasionally"
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 80;
        t(p);
        return p;
    }

    [Fact]
    public void Test1_LongRange_DiscountsAmfFinishing_SoleControlNoRelief()
    {
        // Sole Control relief was removed and AMF has no tight_possession floor (GAME_KNOWLEDGE_VALIDATION §7);
        // Long-Range Shooting still lowers the finishing floor.
        var p = Make(pl =>
        {
            pl.Skills.Add("Sole Control");
            pl.Skills.Add("Long-Range Shooting");
        });
        var baseF = ProgressionEngine.GetP0Floors("AMF");
        var eff = ProgressionEngine.GetEffectiveP0Floors(p, "AMF");
        _out.WriteLine($"Fin base={baseF["finishing"]} eff={eff["finishing"]}");
        Assert.False(baseF.ContainsKey("tight_possession"));
        Assert.Equal(85, baseF["finishing"]);
        Assert.Equal(82, eff["finishing"]);
        foreach (var k in baseF.Keys.Where(k => k != "finishing"))
            Assert.Equal(baseF[k], eff[k]);
    }

    [Fact]
    public void Test3_Gk_Height_AffectsFitNotScore()
    {
        // Height scaling was taken out of Score (PROGRESSION_RULES_REFERENCE §11);
        // height now only feeds the Fit body bonus.
        void FillGk(Player pl)
        {
            pl.Attributes["gk_reflexes"] = 92;
            pl.Attributes["gk_reach"] = 88;
            pl.Attributes["gk_awareness"] = 90;
            pl.Attributes["gk_catching"] = 88;
            pl.Attributes["gk_parrying"] = 86;
            pl.Attributes["jumping"] = 85;
            pl.Skills.Add("Low Punt");
            pl.ArmCoverageRadius = 160;
        }
        var tall = Make(pl => { pl.Height = 196; FillGk(pl); });
        var shorty = Make(pl => { pl.Height = 180; FillGk(pl); });
        double sTall = ProgressionEngine.Score(tall, "GK");
        double sShort = ProgressionEngine.Score(shorty, "GK");
        double fitGap = ProgressionEngine.BodyFitBonus(tall, "GK") - ProgressionEngine.BodyFitBonus(shorty, "GK");
        _out.WriteLine($"Tall 196cm={sTall:F2}  Short 180cm={sShort:F2}  Fit body gap={fitGap:F2}");
        Assert.Equal(sShort, sTall);
        Assert.Equal(2.0, fitGap, 6);
    }

    [Fact]
    public void Test4_WeakFootMismatch_TacticalRecommendation()
    {
        var p = Make(pl =>
        {
            pl.WfAccuracy = "Very High";
            pl.WfUsage = "Rare";
            // no Outside Curler
        });
        var recs = ProgressionEngine.BuildSkillRecommendations(p, "CMF");
        _out.WriteLine(string.Join(" || ", recs.Select(r => $"{r.SkillName}/{r.Category}/{r.Reason}")));
        Assert.Contains(recs, r =>
            r.SkillName == "Outside Curler"
            && r.IsTactical
            && r.Reason.Contains("High Weak Foot Accuracy")
            && r.Reason.Contains("Outside Curler"));
    }
}
