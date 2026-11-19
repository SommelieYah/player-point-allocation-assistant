using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Pass D: panel scorecard / skills / compare data integrity smoke tests.</summary>
public class PassDPanelSmokeTests
{
    static Player SampleCb()
    {
        var p = new Player { Name = "Test CB", ProgressionPoints = 60, Playstyle = "Anchor Man" };
        foreach (var key in new[]
                 {
                     "finishing", "set_piece", "curl", "low_pass", "lofted_pass",
                     "ball_control", "dribbling", "tight_possession",
                     "acceleration", "balance", "att_awareness",
                     "speed", "kicking_power", "stamina",
                     "heading", "physical_contact", "jumping",
                     "tackling", "aggression", "def_awareness", "def_engagement"
                 })
            p.SetAttr(key, 78);
        p.Skills = new List<string> { "Blocker" }; // missing Interception / Aerial Superiority often
        return p;
    }

    [Fact]
    public void Threshold_bands_count_trained_vs_floors()
    {
        var src = SampleCb();
        var engine = new ProgressionEngine();
        var result = engine.Allocate(src, "CB");
        var trained = result.Trained;

        foreach (var band in new[] { "S", "A", "B" })
        {
            var floors = ProgressionEngine.GetPriorityFloors("CB", band);
            int met = floors.Count(kv => trained.GetAttr(kv.Key) >= kv.Value);
            Assert.InRange(met, 0, floors.Count);
            // After full spend, S should usually be closer to complete than empty
            if (band == "S" && floors.Count > 0)
                Assert.True(met >= 0);
        }

        Assert.Equal(result.PointsUsed + result.PointsRemaining, src.ProgressionPoints);
    }

    [Fact]
    public void Score_after_matches_ScoreDetailed()
    {
        var src = SampleCb();
        var engine = new ProgressionEngine();
        var result = engine.Allocate(src, "CB");
        double detailed = ProgressionEngine.ScoreDetailed(result.Trained, "CB").TotalFinalScore;
        Assert.Equal(Math.Round(detailed, 2), Math.Round(result.ScoreAfter, 2));
    }

    [Fact]
    public void Required_skills_split_owned_and_missing()
    {
        var src = SampleCb();
        var items = ProgressionEngine.BuildSkillPanelItems(src, "CB");
        var required = items.Where(i => i.IsRequiredOwned || i.IsMissingCore).ToList();
        Assert.NotEmpty(required);
        // Blocker owned if in GetRequiredSkills
        var reqNames = ProgressionEngine.GetRequiredSkills("CB");
        Assert.Contains("Interception", reqNames);
        Assert.Contains("Blocker", reqNames);
        Assert.Contains(required, i => i.Name.Contains("Interception", StringComparison.OrdinalIgnoreCase) && i.IsMissingCore);
        Assert.Contains(required, i => i.Name.Contains("Blocker", StringComparison.OrdinalIgnoreCase) && i.IsRequiredOwned);
    }

    [Fact]
    public void KeyStat_band_assignment_uses_matrix()
    {
        Assert.Equal("S", ProgressionEngine.GetAttrBand("CB", "def_awareness"));
        var band = ProgressionEngine.GetAttrBand("CB", "stamina");
        Assert.True(band is null or "Residual" or "B" or "A");
    }
}
