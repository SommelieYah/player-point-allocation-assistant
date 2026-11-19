using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class ProfileGapAllocatorTests
{
    static Player BasePlayer(int pts = 40)
    {
        var p = new Player { Name = "Gap Test", ProgressionPoints = pts };
        foreach (var key in new[]
                 {
                     "finishing", "set_piece", "curl", "low_pass", "lofted_pass",
                     "ball_control", "dribbling", "tight_possession",
                     "acceleration", "balance", "att_awareness",
                     "speed", "kicking_power", "stamina",
                     "heading", "physical_contact", "jumping",
                     "tackling", "aggression", "def_awareness", "def_engagement",
                     "gk_awareness", "gk_reflexes", "gk_reach", "gk_catching", "gk_parrying"
                 })
            p.SetAttr(key, 80);
        return p;
    }

    [Fact]
    public void Strict_zero_credit_when_attr_at_floor()
    {
        var p = BasePlayer();
        // CB S includes def_awareness 95 — set at floor
        p.SetAttr("def_awareness", 95);
        // All Defending members at/over floor → zero strict gap credit
        p.SetAttr("def_engagement", 95);
        p.SetAttr("tackling", 95);
        p.SetAttr("aggression", 95);
        double closed = ProgressionEngine.CategoryProfileGapClosed(p, "CB", "Defending");
        Assert.Equal(0, closed, 5);
    }

    [Fact]
    public void S_gap_outweighs_A_gap_in_yield_weight()
    {
        Assert.True(ProgressionEngine.BandYieldWeight("S") > ProgressionEngine.BandYieldWeight("A"));
        Assert.True(ProgressionEngine.BandYieldWeight("A") > ProgressionEngine.BandYieldWeight("B"));
        Assert.Equal(0, ProgressionEngine.BandYieldWeight(null));
    }

    [Fact]
    public void Allocator_spreads_across_unmet_S_before_overstacking()
    {
        var p = BasePlayer(30);
        // Two S gaps: def_awareness and def_engagement at 90, targets 95/90 etc.
        p.SetAttr("def_awareness", 90);
        p.SetAttr("def_engagement", 85);
        p.SetAttr("tackling", 90);
        p.SetAttr("speed", 90);
        p.SetAttr("acceleration", 88);
        var engine = new ProgressionEngine();
        var result = engine.Allocate(p, "CB");
        // Both should have moved toward floors more than one maxed far over
        int da = result.Trained.GetAttr("def_awareness");
        int de = result.Trained.GetAttr("def_engagement");
        Assert.True(da >= 90);
        Assert.True(de >= 85);
        // Should not leave large S gaps while dumping residual only
        Assert.Contains(result.AllocationLog, l => l.Contains("Profile gap yield", StringComparison.Ordinal));
    }

    [Fact]
    public void Residual_runs_after_profile_phase_in_log()
    {
        var p = BasePlayer(60);
        var engine = new ProgressionEngine();
        var result = engine.Allocate(p, "CB");
        int iProfile = result.AllocationLog.FindIndex(l => l.Contains("Profile gap yield", StringComparison.Ordinal));
        int iResidual = result.AllocationLog.FindIndex(l => l.Contains("Residual", StringComparison.Ordinal));
        Assert.True(iProfile >= 0);
        if (iResidual >= 0)
            Assert.True(iResidual > iProfile);
    }


    [Fact]
    public void Residual_never_buys_Defending_for_GK()
    {
        var p = BasePlayer(56);
        // High base so profile fills then residual runs
        p.SetAttr("gk_awareness", 88);
        p.SetAttr("gk_reflexes", 85);
        p.SetAttr("gk_reach", 85);
        p.SetAttr("jumping", 80);
        p.SetAttr("gk_catching", 80);
        p.SetAttr("gk_parrying", 80);
        var engine = new ProgressionEngine();
        var result = engine.Allocate(p, "GK");
        Assert.False(result.LevelsGained.GetValueOrDefault("Defending") > 0,
            "GK residual must not invest Defending");
        Assert.Contains(result.AllocationLog, l => l.Contains("Allocation summary", StringComparison.Ordinal));
    }

    [Fact]
    public void Summary_reports_band_completion()
    {
        var p = BasePlayer(40);
        var engine = new ProgressionEngine();
        var result = engine.Allocate(p, "CB");
        Assert.Contains(result.AllocationLog, l => l.Contains("Band S:", StringComparison.Ordinal));
        Assert.Contains(result.AllocationLog, l => l.Contains("Points left:", StringComparison.Ordinal));
    }


    [Fact]
    public void Residual_prefers_unmet_band_gaps()
    {
        // Simulate end of profile: S/A done-ish, B open, few points left for residual path
        // Full allocate should not leave Band B completely ignored if points can buy Dribbling
        var p = BasePlayer(60);
        p.SetAttr("att_awareness", 88);
        p.SetAttr("heading", 85);
        p.SetAttr("finishing", 88);
        p.SetAttr("physical_contact", 82);
        p.SetAttr("ball_control", 80);
        p.SetAttr("tight_possession", 78);
        var engine = new ProgressionEngine();
        var result = engine.Allocate(p, "CF-Trgt");
        // Should invest some Dribbling toward B floors when points allow
        Assert.True(result.LevelsGained.GetValueOrDefault("Dribbling") > 0
                    || result.Trained.GetAttr("ball_control") >= 86,
            "Expected progress toward Band B possession floors");
        Assert.Contains(result.AllocationLog, l => l.Contains("Allocation summary", StringComparison.Ordinal));
    }


    [Fact]
    public void Band_gating_active_band_is_S_until_complete()
    {
        var p = BasePlayer(0);
        p.SetAttr("def_awareness", 90); // below CB S floor
        Assert.Equal("S", ProgressionEngine.GetActiveProfileBand(p, "CB"));
        // Lift S floors for CB
        foreach (var (a, f) in ProgressionEngine.GetPriorityFloors("CB", "S"))
            p.SetAttr(a, f);
        Assert.True(ProgressionEngine.GetActiveProfileBand(p, "CB") is "A" or "B" or null);
    }

    [Fact]
    public void Gk1_earns_no_jumping_credit()
    {
        // GAME_KNOWLEDGE_VALIDATION §7.10: GK jumping floor removed; jumping is only a residual sink.
        Assert.False(ProgressionEngine.GetP0Floors("GK").ContainsKey("jumping"));
        var p = BasePlayer(0);
        p.SetAttr("gk_awareness", 90);
        p.SetAttr("gk_reflexes", 90);
        p.SetAttr("jumping", 70);
        // S incomplete → GK1 credits gk_awareness
        Assert.True(ProgressionEngine.CategoryProfileGapClosed(p, "GK", "GK1") > 0);
        // Awareness met → nothing left for GK1 to close (no jumping floor)
        p.SetAttr("gk_awareness", 95);
        Assert.Equal(0, ProgressionEngine.CategoryProfileGapClosed(p, "GK", "GK1"));
    }


    [Fact]
    public void Strict_gate_unlocks_A_only_after_S_floors_closed()
    {
        // Stage gate is strict floor closure: S, then A, then B — never mixed.
        var p = BasePlayer(0);
        foreach (var (a, f) in ProgressionEngine.GetPriorityFloors("CB", "S"))
            p.SetAttr(a, f);
        var baseline = p.Clone();
        p.SetAttr("heading", 80); // an A floor is open
        Assert.Equal(new[] { "A" }, ProgressionEngine.GetCreditBands(p, baseline, "CB").ToArray());

        foreach (var (a, f) in ProgressionEngine.GetPriorityFloors("CB", "A"))
            p.SetAttr(a, f);
        Assert.Equal(new[] { "B" }, ProgressionEngine.GetCreditBands(p, baseline, "CB").ToArray());
    }

    [Fact]
    public void Family_targets_attack_has_higher_B_than_defence()
    {
        var (_, _, bDef) = ProgressionEngine.GetFamilyTargets("CB");
        var (_, _, bAtk) = ProgressionEngine.GetFamilyTargets("CF-Trgt");
        Assert.True(bAtk > bDef);
    }

    [Fact]
    public void Shortlist_excludes_offensive_fullbacks()
    {
        Assert.DoesNotContain("LB-Off", ProgressionEngine.ShortlistMethodologies);
        Assert.Contains("DMF-Launch", ProgressionEngine.ShortlistMethodologies);
        Assert.Contains("DMF-Def", ProgressionEngine.ShortlistMethodologies);
    }
}
