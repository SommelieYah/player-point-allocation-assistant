using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Score breakdown identity and untouched vs invested CB scenarios.</summary>
public class ScoreScenarioAuditTests
{
    private readonly ITestOutputHelper _out;
    public ScoreScenarioAuditTests(ITestOutputHelper output) => _out = output;

    static Player MakeShell()
    {
        var p = new Player
        {
            Name = "Audit",
            Height = 188,
            ProgressionPoints = 30,
            Playstyle = "Anchor Man",
            Skills = new List<string> { "Interception", "Blocker", "Sliding Tackle" },
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            StrongFoot = "Right"
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 78;
        // Intentionally below typical CB P0 floors on key attrs
        p.Attributes["tackling"] = 78;
        p.Attributes["def_awareness"] = 78;
        p.Attributes["physical_contact"] = 80;
        p.Attributes["jumping"] = 78;
        p.Attributes["heading"] = 76;
        p.Attributes["stamina"] = 80;
        p.Attributes["speed"] = 72;
        p.Attributes["acceleration"] = 72;
        p.Attributes["balance"] = 74;
        p.Attributes["finishing"] = 55;
        p.Attributes["kicking_power"] = 70;
        return p;
    }

    // ── Breakdown identity ───────────────────────────────────────────

    [Fact]
    public void BreakdownColumns_SumToTotal()
    {
        var src = MakeShell();
        var r = new ProgressionEngine().Allocate(src, "CB", 18);
        var b = r.Breakdown!;
        double sum =
            b.BaseWeightedScore // Penalties/Dim are diagnostics already inside Score_Base
            + b.PhysicalFrameModifier
            + b.SkillBonus
            + b.SynergyBurst + b.SynergyShotLethality + b.SynergyDuelResistance
            + b.SynergyFinesseCurler + b.SynergyBulldozer
            + b.PlaystyleOverrideBonus;
        double drift = Math.Round(sum - b.TotalFinalScore, 4);
        _out.WriteLine($"Base={b.BaseWeightedScore:F2} Pen={b.SubTargetPenalties:F2} Dim={b.DiminishingReturnsDeduction:F2}");
        _out.WriteLine($"Frame={b.PhysicalFrameModifier:F2} Skill={b.SkillBonus:F2} Play={b.PlaystyleOverrideBonus:F2}");
        _out.WriteLine($"Sum={sum:F2} Total={b.TotalFinalScore:F2} drift={drift:F2}");
        Assert.InRange(Math.Abs(drift), 0, 0.015); // terms are rounded to 2 dp
        Assert.InRange(Math.Abs(b.TotalFinalScore - b.AdditiveSum()), 0, 0.015);
        Assert.Equal(Math.Round(b.TotalFinalScore, 2), Math.Round(r.ScoreAfter, 2));
        // Base_* sum
        Assert.Equal(Math.Round(b.BaseWeightedScore, 2), Math.Round(b.BaseCategorySum, 2));
        // Diagnostic columns are losses, never gains
        Assert.True(b.SubTargetPenalties <= 0);
        Assert.True(b.DiminishingReturnsDeduction <= 0);
    }

    // ── Step 2: Scenarios A / B / C ───────────────────────────────────

    [Fact]
    public void ScenarioA_Untouched_ShowsSubTargetPenalty()
    {
        var p = MakeShell();
        var r = new ProgressionEngine().Allocate(p, "CB", 0);
        var b = r.Breakdown!;
        _out.WriteLine("=== Scenario A (untouched) ===");
        _out.WriteLine($"ScoreAfter={r.ScoreAfter:F2}");
        _out.WriteLine($"Pen={b.SubTargetPenalties:F2} Dim={b.DiminishingReturnsDeduction:F2}");

        // Below-floor attrs show up as a non-trivial (negative) diagnostic penalty
        Assert.True(b.SubTargetPenalties < -0.01);
        Assert.InRange(Math.Abs(b.TotalFinalScore - b.AdditiveSum()), 0, 0.015);
    }

    [Fact]
    public void ScenarioB_FullyOptimized_BeatsUntouched()
    {
        var untouched = MakeShell();
        var optimized = MakeShell();
        var ra = new ProgressionEngine().Allocate(untouched, "CB", 0);
        var rb = new ProgressionEngine().Allocate(optimized, "CB", 24);
        var ba = ra.Breakdown!;
        var bb = rb.Breakdown!;

        _out.WriteLine("=== Scenario B (fully optimized) vs A ===");
        _out.WriteLine($"A Score={ra.ScoreAfter:F2} Pen={ba.SubTargetPenalties:F2}");
        _out.WriteLine($"B Score={rb.ScoreAfter:F2} Pen={bb.SubTargetPenalties:F2} Dim={bb.DiminishingReturnsDeduction:F2}");
        _out.WriteLine($"B Levels: {string.Join(", ", rb.LevelsGained.Where(kv => kv.Value > 0).Select(kv => $"{kv.Key}={kv.Value}"))}");

        // Progression paradox resolved: optimized must beat or match untouched
        Assert.True(rb.ScoreAfter >= ra.ScoreAfter - 0.01,
            $"Paradox: optimized {rb.ScoreAfter:F2} < untouched {ra.ScoreAfter:F2}");
        Assert.True(rb.PointsUsed > 0);
        Assert.InRange(Math.Abs(bb.TotalFinalScore - bb.AdditiveSum()), 0, 0.015);
    }

    [Fact]
    public void ScenarioABC_Ordering_B_Beats_A()
    {
        var a = new ProgressionEngine().Allocate(MakeShell(), "CB", 0);
        var b = new ProgressionEngine().Allocate(MakeShell(), "CB", 20);
        var c = new ProgressionEngine().Allocate(MakeShell(), "CB", 6);
        _out.WriteLine($"A={a.ScoreAfter:F2}  B={b.ScoreAfter:F2}  C={c.ScoreAfter:F2}");
        Assert.True(b.ScoreAfter >= a.ScoreAfter - 0.01);
        Assert.True(c.ScoreAfter >= a.ScoreAfter - 0.01 || c.PointsUsed > 0);
    }
}
