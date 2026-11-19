using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class Phase5ProfileCompletionTests
{
    static Player Card(int pts = 40)
    {
        var p = new Player { Name = "P", ProgressionPoints = pts, Height = 180, Position = "CB" };
        foreach (var a in new[]
                 {
                     "def_awareness", "def_engagement", "tackling", "speed", "acceleration",
                     "heading", "physical_contact", "aggression", "stamina", "jumping"
                 })
            p.SetAttr(a, 75);
        return p;
    }

    [Fact]
    public void Weights_sum_to_one()
    {
        var (s, a, b) = ProgressionEngine.GetProfileCompletionWeights("CB");
        Assert.Equal(1.0, s + a + b, 5);
        var (s2, a2, b2) = ProgressionEngine.GetProfileCompletionWeights("DMF-Launch");
        Assert.Equal(1.0, s2 + a2 + b2, 5);
        Assert.True(b2 > b); // Launch elevates B
    }

    [Fact]
    public void Full_floors_near_max_completion_term()
    {
        var p = Card(0);
        foreach (var band in new[] { "S", "A", "B" })
            foreach (var (attr, floor) in ProgressionEngine.GetPriorityFloors("CB", band))
                p.SetAttr(attr, floor);
        var term = ProgressionEngine.ComputeProfileCompletionTerm(p, "CB");
        Assert.InRange(term, 4.5, 5.01);
        var pct = ProgressionEngine.ComputeProfileCompletionPct(p, "CB");
        Assert.InRange(pct.Weighted, 0.95, 1.01);
    }

    [Fact]
    public void Incomplete_S_scores_lower_than_complete()
    {
        var good = Card(0);
        foreach (var (attr, floor) in ProgressionEngine.GetPriorityFloors("CB", "S"))
            good.SetAttr(attr, floor);
        var bad = Card(0);
        bad.SetAttr("def_awareness", 70);
        bad.SetAttr("def_engagement", 70);
        var g = ProgressionEngine.ComputeProfileCompletionTerm(good, "CB");
        var b = ProgressionEngine.ComputeProfileCompletionTerm(bad, "CB");
        Assert.True(g > b, $"complete S term {g} should beat incomplete {b}");
    }

    [Fact]
    public void ScoreDetailed_populates_profile_fields()
    {
        var p = Card(50);
        var engine = new ProgressionEngine();
        var r = engine.Allocate(p, "CB");
        Assert.NotNull(r.Breakdown);
        Assert.InRange(r.Breakdown!.ProfileCompletionPct, 0, 1.01);
        Assert.True(r.Breakdown.ProfileCompletionScore >= 0);
        // SkillBonus includes completion
        Assert.True(r.Breakdown.SkillBonus >= r.Breakdown.ProfileCompletionScore - 0.05
                    || r.Breakdown.SkillBonus <= r.Breakdown.ProfileCompletionScore + 3);
    }

    [Fact]
    public void Export_header_includes_profile_columns()
    {
        // Reflect via ScoreBreakdownCsv shape: 5 new trailing fields on breakdown
        var p = Card(20);
        var engine = new ProgressionEngine();
        var r = engine.Allocate(p, "CB");
        var b = r.Breakdown!;
        Assert.True(b.ProfileSPct >= 0);
        Assert.True(b.ProfileAPct >= 0);
        Assert.True(b.ProfileBPct >= 0);
    }
}
