using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

public class ScoreRebalanceTests
{
    private readonly ITestOutputHelper _out;
    public ScoreRebalanceTests(ITestOutputHelper output) => _out = output;

    static Player Make(string roleHint)
    {
        var p = new Player
        {
            Name = roleHint,
            Height = roleHint == "CB" ? 192 : 178,
            ProgressionPoints = 12,
            Playstyle = roleHint == "CB" ? "Anchor Man" : "Hole Player",
            Skills = new List<string> { "Interception", "Blocker", "First-time Shot", "One-touch Pass" },
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 84;
        p.Attributes["tackling"] = 88;
        p.Attributes["physical_contact"] = 86;
        p.Attributes["def_awareness"] = 88;
        p.Attributes["speed"] = 86;
        p.Attributes["acceleration"] = 87;
        p.Attributes["finishing"] = 88;
        p.Attributes["kicking_power"] = 86;
        p.Attributes["curl"] = 85;
        p.Attributes["balance"] = 84;
        p.Attributes["low_pass"] = 88;
        p.Attributes["lofted_pass"] = 86;
        return p;
    }

    [Fact]
    public void ZeroResidual_AfterRebalance()
    {
        foreach (var meth in new[] { "CB", "AMF", "LWF", "CF-Sub" })
        {
            var r = new ProgressionEngine().Allocate(Make(meth), meth, 10);
            var b = r.Breakdown!;
            double drift = Math.Round(b.AdditiveSum() - b.TotalFinalScore, 4);
            _out.WriteLine($"{meth}: Total={b.TotalFinalScore:F2} Sum={b.AdditiveSum():F2} drift={drift:F2} Frame={b.PhysicalFrameModifier:F2} Play={b.PlaystyleOverrideBonus:F2} Phys={b.BasePhysical:F2}");
            Assert.InRange(Math.Abs(drift), 0, 0.015); // terms are rounded to 2 dp
        }
    }

    [Fact]
    public void BatchSummary_ComponentStats()
    {
        var roles = new[] { "CB", "LB", "RB", "DMF-Def", "AMF", "LWF", "RWF", "CF-Pchr", "CF-Sub", "SS-Imp" };
        List<ScoreBreakdown> rows = new();
        foreach (var role in roles)
        {
            for (int i = 0; i < 3; i++)
            {
                var p = Make(role);
                p.Attributes["speed"] = 80 + i * 3;
                p.Attributes["finishing"] = 80 + i * 2;
                p.Height = 175 + i * 5;
                rows.Add(new ProgressionEngine().Allocate(p, role, 8 + i).Breakdown!);
            }
        }

        double Mean(Func<ScoreBreakdown, double> f) => rows.Average(f);
        double Std(Func<ScoreBreakdown, double> f)
        {
            double m = Mean(f);
            return Math.Sqrt(rows.Average(r => Math.Pow(f(r) - m, 2)));
        }
        double Corr(Func<ScoreBreakdown, double> f)
        {
            double mx = Mean(f), my = Mean(b => b.TotalFinalScore);
            double num = rows.Sum(r => (f(r) - mx) * (r.TotalFinalScore - my));
            double dx = Math.Sqrt(rows.Sum(r => Math.Pow(f(r) - mx, 2)));
            double dy = Math.Sqrt(rows.Sum(r => Math.Pow(r.TotalFinalScore - my, 2)));
            return dx * dy < 1e-9 ? 0 : num / (dx * dy);
        }

        void Report(string name, Func<ScoreBreakdown, double> f)
        {
            _out.WriteLine($"{name,-22} mean={Mean(f),8:F3}  std={Std(f),8:F3}  r(Total)={Corr(f),6:F3}");
        }

        _out.WriteLine($"Batch n={rows.Count}");
        Report("Score_Base", b => b.BaseWeightedScore);
        Report("Base_Physical", b => b.BasePhysical);
        Report("Score_FrameModifier", b => b.PhysicalFrameModifier);
        Report("Score_PlaystyleBonus", b => b.PlaystyleOverrideBonus);
        Report("Score_SkillBonus", b => b.SkillBonus);
        Report("Synergy_Burst", b => b.SynergyBurst);
        Report("Synergy_Finesse", b => b.SynergyFinesseCurler);
        Report("Synergy_Bulldozer", b => b.SynergyBulldozer);
        Report("Score_TotalFinal", b => b.TotalFinalScore);

        Assert.All(rows, b => Assert.InRange(Math.Abs(b.TotalFinalScore - b.AdditiveSum()), 0, 0.015));
    }
}
