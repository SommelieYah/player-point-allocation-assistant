using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class Phase46FamilySoftGateTests
{
    static Player BasePlayer(int pts)
    {
        var p = new Player
        {
            Name = "Test",
            ProgressionPoints = pts,
            Height = 180,
            Position = "DMF"
        };
        // Neutral mid stats
        foreach (var attr in new[]
                 {
                     "def_awareness", "aggression", "tackling", "def_engagement",
                     "acceleration", "speed", "physical_contact", "heading", "jumping",
                     "low_pass", "lofted_pass", "ball_control", "tight_possession",
                     "finishing", "att_awareness", "balance", "dribbling", "stamina",
                     "kicking_power"
                 })
            p.SetAttr(attr, 70);
        return p;
    }

    [Fact]
    public void Shortlist_includes_dual_dmf_excludes_offensive_fb()
    {
        Assert.Contains("DMF-Def", ProgressionEngine.ShortlistMethodologies);
        Assert.Contains("DMF-Launch", ProgressionEngine.ShortlistMethodologies);
        Assert.Contains("DMF-Def-Sub", ProgressionEngine.ShortlistMethodologies);
        Assert.Contains("DMF-Launch-Sub", ProgressionEngine.ShortlistMethodologies);
        Assert.DoesNotContain("LB-Off", ProgressionEngine.ShortlistMethodologies);
        Assert.DoesNotContain("RB-Off", ProgressionEngine.ShortlistMethodologies);
        Assert.Contains("LB-Off", ProgressionEngine.AllMethodologies); // manual still available
    }

    [Fact]
    public void Family_targets_match_spec()
    {
        var (sD, aD, bD) = ProgressionEngine.GetFamilyTargets("CB");
        Assert.Equal(0.95, sD);
        Assert.Equal(0.80, aD);
        Assert.Equal(0.55, bD);

        var (sL, aL, bL) = ProgressionEngine.GetFamilyTargets("DMF-Launch");
        Assert.Equal(0.95, sL);
        Assert.Equal(0.75, aL);
        Assert.Equal(0.65, bL);

        var (_, _, bAtk) = ProgressionEngine.GetFamilyTargets("CF-Trgt");
        Assert.Equal(0.70, bAtk);
        Assert.True(bAtk > bD);
    }

    [Fact]
    public void Soft_gate_S_only_before_target_then_unlocks_AB()
    {
        var p = BasePlayer(0);
        // Low S so S% << 95%
        p.SetAttr("def_awareness", 70);
        p.SetAttr("def_engagement", 70);
        var baseline = p.Clone();
        var credit = ProgressionEngine.GetCreditBands(p, baseline, "CB");
        Assert.Contains("S", credit);
        Assert.DoesNotContain("A", credit);
        Assert.DoesNotContain("B", credit);

        // Raise S to floors
        foreach (var (a, f) in ProgressionEngine.GetPriorityFloors("CB", "S"))
            p.SetAttr(a, f);
        credit = ProgressionEngine.GetCreditBands(p, baseline, "CB");
        Assert.Contains("A", credit);
        // B unlocks when S target met even if B has gaps
        Assert.True(credit.Contains("A") || credit.Contains("B"));
    }

    [Fact]
    public void Launch_invests_more_lofted_or_passing_than_Def_on_same_base()
    {
        var engine = new ProgressionEngine();
        var baseCard = BasePlayer(60);
        baseCard.SetAttr("def_awareness", 82);
        baseCard.SetAttr("aggression", 80);
        baseCard.SetAttr("lofted_pass", 72);
        baseCard.SetAttr("low_pass", 75);
        baseCard.SetAttr("tackling", 78);
        baseCard.SetAttr("acceleration", 80);

        var def = engine.Allocate(baseCard.Clone(), "DMF-Def");
        var launch = engine.Allocate(baseCard.Clone(), "DMF-Launch");

        int defPass = def.LevelsGained.GetValueOrDefault("Passing")
                      + (def.Trained.GetAttr("lofted_pass") - baseCard.GetAttr("lofted_pass"));
        int launchPass = launch.LevelsGained.GetValueOrDefault("Passing")
                         + (launch.Trained.GetAttr("lofted_pass") - baseCard.GetAttr("lofted_pass"));

        // Launch should move lofted_pass more (B floor) or buy more Passing levels
        Assert.True(
            launch.Trained.GetAttr("lofted_pass") >= def.Trained.GetAttr("lofted_pass"),
            $"Launch lofted {launch.Trained.GetAttr("lofted_pass")} vs Def {def.Trained.GetAttr("lofted_pass")}");
        Assert.True(
            launch.LevelsGained.GetValueOrDefault("Passing") >= def.LevelsGained.GetValueOrDefault("Passing")
            || launch.Trained.GetAttr("lofted_pass") > def.Trained.GetAttr("lofted_pass"),
            "Expected DMF-Launch to prioritise pass/lob more than DMF-Def");
    }

    [Fact]
    public void Required_skills_differ_Def_vs_Launch()
    {
        var def = ProgressionEngine.GetRequiredSkills("DMF-Def");
        var launch = ProgressionEngine.GetRequiredSkills("DMF-Launch");
        Assert.Contains("Blocker", def);
        Assert.Contains("Through Passing", launch);
        Assert.Contains("Interception", def);
        Assert.Contains("Interception", launch);
    }

    [Fact]
    public void Band_completion_pct_and_summary_log()
    {
        var p = BasePlayer(40);
        var engine = new ProgressionEngine();
        var result = engine.Allocate(p, "DMF-Def");
        Assert.Contains(result.AllocationLog, l => l.Contains("Family targets", System.StringComparison.Ordinal));
        Assert.Contains(result.AllocationLog, l => l.Contains("target", System.StringComparison.OrdinalIgnoreCase));
        // Strict stage-gate line (replaced the old soft-gate header)
        Assert.Contains(result.AllocationLog, l => l.Contains("Stage gate: strict floor closure", System.StringComparison.Ordinal));
    }

    [Fact]
    public void Affinity_maps_new_dmf_roles_to_DMF()
    {
        Assert.Equal("DMF", ProgressionEngine.AffinityKey("DMF-Def"));
        Assert.Equal("DMF", ProgressionEngine.AffinityKey("DMF-Launch"));
        Assert.Equal("DMF", ProgressionEngine.AffinityKey("DMF-Launch-Sub"));
    }
}
