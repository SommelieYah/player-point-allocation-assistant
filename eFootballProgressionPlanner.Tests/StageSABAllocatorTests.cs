using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class StageSABAllocatorTests
{
    static Player Base(int pts = 50)
    {
        var p = new Player { Name = "T", ProgressionPoints = pts, Height = 185, Position = "GK" };
        foreach (var a in new[]
                 {
                     "gk_awareness", "gk_reflexes", "gk_reach", "gk_catching", "gk_parrying",
                     "jumping", "stamina", "def_awareness", "def_engagement", "tackling",
                     "speed", "acceleration", "heading", "physical_contact", "aggression"
                 })
            p.SetAttr(a, 75);
        return p;
    }

    [Fact]
    public void Stage_S_when_S_incomplete()
    {
        var p = Base(0);
        p.SetAttr("def_awareness", 70);
        p.SetAttr("def_engagement", 70);
        var b = p.Clone();
        Assert.Equal("S", ProgressionEngine.GetProfileStage(p, b, "CB"));
        var credit = ProgressionEngine.GetCreditBands(p, b, "CB");
        Assert.Contains("S", credit);
        Assert.DoesNotContain("A", credit);
        Assert.DoesNotContain("B", credit);
    }

    [Fact]
    public void Stage_A_no_B_credit_until_A_target()
    {
        var p = Base(0);
        foreach (var (a, f) in ProgressionEngine.GetPriorityFloors("CB", "S"))
            p.SetAttr(a, f);
        // A still short (tackling is an S floor since the 2026-11-07 CB tuning, so leave it met)
        p.SetAttr("speed", 80);
        p.SetAttr("acceleration", 80);
        var b = p.Clone();
        // baseline with S already met → S% ~100
        Assert.Equal("A", ProgressionEngine.GetProfileStage(p, b, "CB"));
        var credit = ProgressionEngine.GetCreditBands(p, b, "CB");
        Assert.Contains("A", credit);
        Assert.DoesNotContain("B", credit);
    }

    [Fact]
    public void Stage_B_after_A_target()
    {
        var p = Base(0);
        foreach (var band in new[] { "S", "A" })
            foreach (var (a, f) in ProgressionEngine.GetPriorityFloors("CB", band))
                p.SetAttr(a, f);
        // Leave the B floors open (speed / aggression since the 2026-11-07 CB tuning)
        foreach (var a in ProgressionEngine.GetPriorityFloors("CB", "B").Keys)
            p.SetAttr(a, 70);
        var b = p.Clone();
        Assert.Equal("B", ProgressionEngine.GetProfileStage(p, b, "CB"));
        var credit = ProgressionEngine.GetCreditBands(p, b, "CB");
        Assert.Contains("B", credit);
    }

    [Fact]
    public void Absolute_pct_nonzero_for_partial_zero_point_card()
    {
        var p = Base(0);
        p.SetAttr("gk_awareness", 91);
        p.SetAttr("gk_reflexes", 88);
        p.SetAttr("gk_reach", 85);
        p.SetAttr("jumping", 64);
        p.SetAttr("gk_catching", 90);
        p.SetAttr("gk_parrying", 90);
        var (s, a, b, w) = ProgressionEngine.ComputeProfileCompletionPct(p, "GK");
        Assert.True(s > 0.9, $"S {s}");
        Assert.True(a > 0.3, $"A {a}"); // not 0
        Assert.True(b > 0.9, $"B {b}");
        Assert.True(w > 0.5, $"W {w}");
    }

    [Fact]
    public void Allocate_logs_stage_transitions()
    {
        var engine = new ProgressionEngine();
        var p = Base(56);
        var r = engine.Allocate(p, "GK");
        Assert.Contains(r.AllocationLog, l => l.Contains("Stage →", System.StringComparison.Ordinal));
        Assert.Contains(r.AllocationLog, l => l.Contains("stages S≥", System.StringComparison.OrdinalIgnoreCase)
            || l.Contains("S≥", System.StringComparison.Ordinal));
    }

    [Fact]
    public void Gk_allocate_prefers_A_before_finishing_B()
    {
        // Low reach/jump relative to catching: pressure on the aerial floors
        var p = Base(58);
        p.SetAttr("gk_awareness", 84);
        p.SetAttr("gk_reflexes", 82);
        p.SetAttr("gk_reach", 78);
        p.SetAttr("jumping", 76);
        p.SetAttr("gk_catching", 84);
        p.SetAttr("gk_parrying", 84);
        var engine = new ProgressionEngine();
        var r = engine.Allocate(p, "GK");
        double aPct = ProgressionEngine.BandAbsoluteCompletionPct(r.Trained, "GK", "A");
        double bPct = ProgressionEngine.BandAbsoluteCompletionPct(r.Trained, "GK", "B");
        // A should be pushed hard; at minimum not far behind B when both started short
        Assert.True(aPct >= 0.75 || aPct + 0.05 >= bPct,
            $"A={aPct:P0} B={bPct:P0} — expected A prioritised toward target");
    }
}
