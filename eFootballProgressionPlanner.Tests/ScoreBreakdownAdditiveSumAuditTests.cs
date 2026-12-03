using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

public class ScoreBreakdownAdditiveSumAuditTests
{
    private readonly ITestOutputHelper _out;
    public ScoreBreakdownAdditiveSumAuditTests(ITestOutputHelper output) => _out = output;

    static Player MakeCb()
    {
        var p = new Player
        {
            Name = "Sum CB",
            Height = 196,
            ProgressionPoints = 10,
            Playstyle = "Anchor Man",
            Skills = new List<string> { "Interception", "Blocker", "Sliding Tackle" },
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            StrongFoot = "Right"
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 85;
        p.Attributes["tackling"] = 92;
        p.Attributes["physical_contact"] = 90;
        p.Attributes["def_awareness"] = 90;
        p.Attributes["speed"] = 80;
        p.Attributes["acceleration"] = 78;
        p.Attributes["finishing"] = 55;
        p.Attributes["kicking_power"] = 84;
        p.Attributes["curl"] = 70;
        p.Attributes["balance"] = 82;
        return p;
    }

    [Fact]
    public void Test1_BaseCategoriesEqualScoreBase()
    {
        var b = ProgressionEngine.ScoreDetailed(MakeCb(), "CB");
        // Each of the six Base_* categories is rounded to 2 dp before summing, so the sum may drift
        // from the (separately rounded) total by up to 6 × 0.005. Exact equality only held by luck.
        Assert.InRange(Math.Abs(b.BaseWeightedScore - b.BaseCategorySum), 0, 0.03 + 1e-9);
    }

    [Fact]
    public void Test2_AdditiveWithoutDoubleCountingBase()
    {
        var b = new ProgressionEngine().Allocate(MakeCb(), "CB", 8).Breakdown!;
        // Native sum using Score_Base (not Base_*)
        double sum =
            b.BaseWeightedScore // Penalties/Dim are diagnostics already inside Score_Base
            + b.PhysicalFrameModifier
            + b.SkillBonus
            + b.SynergyBurst + b.SynergyShotLethality + b.SynergyDuelResistance
            + b.SynergyFinesseCurler + b.SynergyBulldozer
            + b.PlaystyleOverrideBonus;
        _out.WriteLine($"sum={sum:F2} total={b.TotalFinalScore:F2} skills={b.ActiveSkillCount}");
        Assert.InRange(Math.Abs(b.TotalFinalScore - sum), 0, 0.015);
        Assert.True(b.DiminishingReturnsDeduction <= 0);
    }

    [Fact]
    public void Test3_HeaderSchema_BaseCategoriesAndSkillCount()
    {
        string h =
            "Base_Shooting,Base_Passing,Base_Dribbling,Base_Defending,Base_Physical,Base_GK,"
            + "Score_Base,Score_Penalties,Score_DiminishingDeduction,Score_FrameModifier,"
            + "Score_SkillBonus,Active_Skill_Count,"
            + "Synergy_Burst,Synergy_ShotLethality,Synergy_DuelResist,Synergy_Finesse,Synergy_Bulldozer,"
            + "Score_PlaystyleBonus,Score_TotalFinal";
        var cols = h.Split(',');
        Assert.Equal("Base_Shooting", cols[0]);
        Assert.Equal("Score_Base", cols[6]);
        Assert.Equal("Score_SkillBonus", cols[10]);
        Assert.Equal("Active_Skill_Count", cols[11]);
        Assert.Equal("Synergy_Burst", cols[12]);
    }

    [Fact]
    public void Test4_CsvFile_CategoriesAndIdentity()
    {
        var exports = CsvPlayerLoader.GetExportsDirectory();
        Directory.CreateDirectory(exports);
        var folder = Path.Combine(exports, "basecat_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(folder);

        var r = new ProgressionEngine().Allocate(MakeCb(), "CB", 8);
        var b = r.Breakdown!;
        string F(double x) => x.ToString("F2", CultureInfo.InvariantCulture);
        var header =
            "Name,Role,ScoreAfter,"
            + "Base_Shooting,Base_Passing,Base_Dribbling,Base_Defending,Base_Physical,Base_GK,"
            + "Score_Base,Score_Penalties,Score_DiminishingDeduction,Score_FrameModifier,"
            + "Score_SkillBonus,Active_Skill_Count,"
            + "Synergy_Burst,Synergy_ShotLethality,Synergy_DuelResist,Synergy_Finesse,Synergy_Bulldozer,"
            + "Score_PlaystyleBonus,Score_TotalFinal";
        var row = string.Join(",", "Sum CB", "CB", F(r.ScoreAfter),
            F(b.BaseShooting), F(b.BasePassing), F(b.BaseDribbling),
            F(b.BaseDefending), F(b.BasePhysical), F(b.BaseGk),
            F(b.BaseWeightedScore), F(b.SubTargetPenalties), F(b.DiminishingReturnsDeduction),
            F(b.PhysicalFrameModifier), F(b.SkillBonus), b.ActiveSkillCount,
            F(b.SynergyBurst), F(b.SynergyShotLethality), F(b.SynergyDuelResistance),
            F(b.SynergyFinesseCurler), F(b.SynergyBulldozer), F(b.PlaystyleOverrideBonus),
            F(b.TotalFinalScore));

        var path = Path.Combine(folder, "base_categories.csv");
        File.WriteAllLines(path, new[] { header, row }, Encoding.UTF8);
        _out.WriteLine(header);
        _out.WriteLine(row);

        var headers = header.Split(',');
        var cols = row.Split(',');
        Assert.Equal(headers.Length, cols.Length);

        double Parse(string name) => double.Parse(cols[Array.IndexOf(headers, name)], CultureInfo.InvariantCulture);
        double catSum = Parse("Base_Shooting") + Parse("Base_Passing") + Parse("Base_Dribbling")
            + Parse("Base_Defending") + Parse("Base_Physical") + Parse("Base_GK");
        Assert.Equal(Parse("Score_Base"), Math.Round(catSum, 2));

        // Additive path skips Base_*, the diagnostic Penalties/Diminishing columns and Active_Skill_Count
        double add =
            Parse("Score_Base")
            + Parse("Score_FrameModifier") + Parse("Score_SkillBonus")
            + Parse("Synergy_Burst") + Parse("Synergy_ShotLethality") + Parse("Synergy_DuelResist")
            + Parse("Synergy_Finesse") + Parse("Synergy_Bulldozer") + Parse("Score_PlaystyleBonus");
        Assert.InRange(Math.Abs(Parse("Score_TotalFinal") - add), 0, 0.015);
        Assert.True(int.Parse(cols[Array.IndexOf(headers, "Active_Skill_Count")]) > 0);
    }
}
