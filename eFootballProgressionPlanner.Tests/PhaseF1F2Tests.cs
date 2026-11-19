using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class PhaseF1F2Tests
{
    static Player Gk(int pts = 40)
    {
        var p = new Player { Name = "G", ProgressionPoints = pts, Height = 188, Position = "GK" };
        foreach (var a in new[]
                 {
                     "gk_awareness", "gk_reflexes", "gk_reach", "gk_catching", "gk_parrying", "jumping", "stamina"
                 })
            p.SetAttr(a, 82);
        return p;
    }

    [Fact]
    public void F1_high_abs_A_does_not_skip_to_B_without_prog()
    {
        var p = Gk(0);
        // S complete vs baseline
        p.SetAttr("gk_awareness", 80);
        p.SetAttr("gk_reflexes", 80);
        var b = p.Clone();
        p.SetAttr("gk_awareness", 95);
        p.SetAttr("gk_reflexes", 90);
        // A abs high but no progress vs baseline (baseline already mid)
        p.SetAttr("gk_reach", 88);
        p.SetAttr("jumping", 84);
        // Baseline has same A → prog A = 0 while abs A is high
        b.SetAttr("gk_reach", 88);
        b.SetAttr("jumping", 84);
        // After S done, should still be A if A floors remain (gap remaining)
        var stage = ProgressionEngine.GetProfileStage(p, b, "GK");
        Assert.Equal("A", stage);
    }

    [Fact]
    public void F2_gk_prefer_list_order()
    {
        var prefs = ProgressionEngine.GetResidualPreferAttrs("GK");
        Assert.Equal("gk_awareness", prefs[0]);
        Assert.Equal("gk_reflexes", prefs[1]);
        Assert.Equal("gk_reach", prefs[2]);
        Assert.Equal("jumping", prefs[3]);
        Assert.DoesNotContain("finishing", prefs);
        Assert.DoesNotContain("dribbling", prefs);
    }

    [Fact]
    public void F2_gk_residual_avoids_outfield_dump()
    {
        var engine = new ProgressionEngine();
        var p = Gk(56);
        p.SetAttr("gk_awareness", 90);
        p.SetAttr("gk_reflexes", 88);
        p.SetAttr("gk_reach", 88);
        p.SetAttr("jumping", 84);
        p.SetAttr("gk_catching", 86);
        p.SetAttr("gk_parrying", 86);
        var r = engine.Allocate(p, "GK");
        var bad = r.LevelsGained.Where(kv => kv.Value > 0 && kv.Key is "Shooting" or "Dribbling" or "Dexterity" or "LBS")
            .ToList();
        // Residual must not dump into pure outfield after profile
        Assert.True(bad.Count == 0,
            "Unexpected outfield residual: " + string.Join(", ", bad.Select(kv => $"{kv.Key}:{kv.Value}")));
    }
}
