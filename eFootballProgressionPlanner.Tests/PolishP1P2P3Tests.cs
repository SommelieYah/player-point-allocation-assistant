using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class PolishP1P2P3Tests
{
    static Player GkBase(int pts = 50)
    {
        var p = new Player { Name = "G", ProgressionPoints = pts, Height = 188, Position = "GK" };
        foreach (var a in new[]
                 {
                     "gk_awareness", "gk_reflexes", "gk_reach", "gk_catching", "gk_parrying", "jumping", "stamina"
                 })
            p.SetAttr(a, 80);
        return p;
    }

    [Fact]
    public void R1_S_stage_ends_when_baseline_S_progress_hits_target()
    {
        var p = GkBase(0);
        p.SetAttr("gk_awareness", 80);
        p.SetAttr("gk_reflexes", 80);
        var b = p.Clone();
        // Simulate progress by raising vs baseline (GK S = Awareness, Reflexes, Reach since 2026-11-07)
        p.SetAttr("gk_awareness", 95);
        p.SetAttr("gk_reflexes", 90);
        p.SetAttr("gk_reach", 90);
        Assert.NotEqual("S", ProgressionEngine.GetProfileStage(p, b, "GK"));
    }

    [Fact]
    public void P2_late_S_bias_prefers_A_raising_category()
    {
        var p = GkBase(0);
        p.SetAttr("gk_awareness", 93); // small S gap
        p.SetAttr("gk_reflexes", 89);
        p.SetAttr("jumping", 76);
        p.SetAttr("gk_reach", 78);
        double aerial = ProgressionEngine.StageSCategoryBias(p, "GK", "Aerial");
        double gk3 = ProgressionEngine.StageSCategoryBias(p, "GK", "GK3");
        Assert.True(aerial >= gk3, $"Aerial bias {aerial} should be ≥ GK3 {gk3}");
    }

    [Fact]
    public void R1_S_not_done_on_absolute_alone_when_baseline_progress_low()
    {
        var p = GkBase(0);
        // Absolute ratios high-ish but floors still open and baseline = current → prog 0 until buys
        p.SetAttr("gk_awareness", 90);
        p.SetAttr("gk_reflexes", 86);
        p.SetAttr("gk_reach", 88);
        p.SetAttr("jumping", 84);
        p.SetAttr("gk_catching", 90);
        p.SetAttr("gk_parrying", 90);
        var b = p.Clone();
        // Baseline progress is 0% until we improve vs baseline; stage should still be S
        Assert.Equal("S", ProgressionEngine.GetProfileStage(p, b, "GK"));
    }

    [Fact]
    public void R3_residual_spends_when_points_remain()
    {
        var engine = new ProgressionEngine();
        var p = GkBase(56);
        p.SetAttr("gk_awareness", 88);
        p.SetAttr("gk_reflexes", 86);
        p.SetAttr("gk_reach", 84);
        p.SetAttr("jumping", 80);
        p.SetAttr("gk_catching", 84);
        p.SetAttr("gk_parrying", 84);
        var r = engine.Allocate(p, "GK");
        // Should not leave a large stranded pile when caps allow further buys
        Assert.True(r.PointsRemaining <= 8,
            $"Expected residual to spend most points, left {r.PointsRemaining}");
    }

    [Fact]
    public void Allocate_stage_log_includes_abs()
    {
        var engine = new ProgressionEngine();
        var r = engine.Allocate(GkBase(40), "GK");
        Assert.Contains(r.AllocationLog, l => l.Contains("abs S=", System.StringComparison.Ordinal));
    }
}
