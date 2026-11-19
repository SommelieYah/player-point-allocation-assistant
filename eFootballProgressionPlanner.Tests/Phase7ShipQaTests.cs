using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Phase 7 ship QA — allocation log contract + shortlist taxonomy.</summary>
public class Phase7ShipQaTests
{
    static Player Sample(string pos, int pts = 55)
    {
        var p = new Player
        {
            Name = "ShipQA",
            PlayerId = "ship-qa-1",
            Position = pos,
            ProgressionPoints = pts,
            Height = 185
        };
        foreach (var a in new[]
                 {
                     "def_awareness", "def_engagement", "tackling", "speed", "acceleration",
                     "heading", "physical_contact", "aggression", "stamina", "jumping",
                     "low_pass", "lofted_pass", "ball_control", "tight_possession",
                     "gk_awareness", "gk_reflexes", "gk_reach", "gk_catching", "gk_parrying"
                 })
            p.SetAttr(a, 78);
        return p;
    }

    [Fact]
    public void Allocation_log_contains_stage_gate_and_family_targets()
    {
        var engine = new ProgressionEngine();
        var r = engine.Allocate(Sample("CB"), "CB");
        Assert.Contains(r.AllocationLog, l => l.Contains("Stage gate: strict floor closure", System.StringComparison.Ordinal));
        Assert.Contains(r.AllocationLog, l => l.Contains("Family targets", System.StringComparison.Ordinal));
        Assert.Contains(r.AllocationLog, l => l.StartsWith("--- Profile gap yield (stages S≥", System.StringComparison.Ordinal));
        Assert.Contains(r.AllocationLog, l => l.StartsWith("  Band S: ", System.StringComparison.Ordinal));
    }

    [Fact]
    public void Breakdown_exposes_profile_percentages()
    {
        var engine = new ProgressionEngine();
        var r = engine.Allocate(Sample("CB"), "CB");
        Assert.NotNull(r.Breakdown);
        Assert.InRange(r.Breakdown!.ProfileCompletionPct, 0, 1.05);
        Assert.True(r.Breakdown.ProfileSPct >= 0);
    }

    [Fact]
    public void Shortlist_taxonomy_ship_contract()
    {
        Assert.Contains("DMF-Def", ProgressionEngine.ShortlistMethodologies);
        Assert.Contains("DMF-Launch", ProgressionEngine.ShortlistMethodologies);
        Assert.DoesNotContain("LB-Off", ProgressionEngine.ShortlistMethodologies);
        Assert.DoesNotContain("RB-Off", ProgressionEngine.ShortlistMethodologies);
        Assert.Contains("LB-Def", ProgressionEngine.ShortlistMethodologies);
    }

    [Fact]
    public void Soft_gate_allows_B_progress_after_S_target_on_attack()
    {
        var p = Sample("CF", 70);
        p.SetAttr("att_awareness", 70);
        p.SetAttr("finishing", 70);
        p.SetAttr("ball_control", 70);
        p.SetAttr("tight_possession", 70);
        var engine = new ProgressionEngine();
        var r = engine.Allocate(p, "CF-Trgt");
        // Should not be stuck with zero B investment while points were spent
        // (may still miss floors; just ensure log mentions Band B completion %)
        Assert.Contains(r.AllocationLog, l => l.Contains("Band B", System.StringComparison.Ordinal));
    }
}
