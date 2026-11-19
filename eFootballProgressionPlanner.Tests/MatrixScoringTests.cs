using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Option B: auto S/A/B weights, under-target penalty, skill term.</summary>
public class MatrixScoringTests
{
    static Player Blank(string name = "Test")
    {
        var p = new Player { Name = name, ProgressionPoints = 60 };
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
            p.SetAttr(key, 70);
        return p;
    }

    [Fact]
    public void Weights_sum_near_100_and_exclude_stamina()
    {
        foreach (var m in ProgressionEngine.AllMethodologies)
        {
            var w = ProgressionEngine.GetWeights(m);
            Assert.False(w.ContainsKey("stamina"));
            double sum = w.Values.Sum();
            Assert.InRange(sum, 95.0, 110.0);
            Assert.True(w.Count > 0, m);
        }
    }

    [Fact]
    public void Under_target_scores_lower_than_at_target_for_S_attr()
    {
        var low = Blank();
        low.SetAttr("def_awareness", 80);
        var high = Blank();
        high.SetAttr("def_awareness", 95);
        foreach (var a in new[] { "def_engagement", "tackling", "speed", "acceleration", "heading", "physical_contact" })
        {
            low.SetAttr(a, 90);
            high.SetAttr(a, 90);
        }
        double sLow = ProgressionEngine.Score(low, "CB");
        double sHigh = ProgressionEngine.Score(high, "CB");
        Assert.True(sHigh > sLow, $"expected {sHigh} > {sLow}");
    }

    [Fact]
    public void Over_cap_on_S_attr_gives_small_gain()
    {
        var at = Blank();
        at.SetAttr("def_awareness", 95);
        var over = Blank();
        over.SetAttr("def_awareness", 99);
        foreach (var a in new[] { "def_engagement", "tackling", "speed", "acceleration", "heading", "physical_contact" })
        {
            at.SetAttr(a, 90);
            over.SetAttr(a, 90);
        }
        double sAt = ProgressionEngine.Score(at, "CB");
        double sOver = ProgressionEngine.Score(over, "CB");
        double gain = sOver - sAt;
        Assert.True(gain > 0 && gain < 3.0, $"over-cap gain should be small, was {gain}");
    }

    [Fact]
    public void Required_skill_term_rewards_owned_and_penalises_missing()
    {
        var missing = Blank();
        missing.Skills = new List<string>();
        var owned = Blank();
        owned.Skills = new List<string> { "Interception", "Blocker", "Aerial Superiority" };
        double tMiss = ProgressionEngine.ComputeRequiredSkillTerm(missing, "CB");
        double tOwn = ProgressionEngine.ComputeRequiredSkillTerm(owned, "CB");
        Assert.True(tOwn > tMiss);
        Assert.InRange(tOwn, -2.0, 2.0);
        Assert.InRange(tMiss, -2.0, 2.0);
    }

    [Fact]
    public void ScoreDetailed_total_equals_base_plus_skill()
    {
        var p = Blank();
        p.Skills = new List<string> { "Interception", "Blocker" };
        foreach (var a in new[] { "def_awareness", "def_engagement", "tackling", "speed", "acceleration" })
            p.SetAttr(a, 92);
        var bd = ProgressionEngine.ScoreDetailed(p, "CB");
        double expected = Math.Round(bd.BaseWeightedScore + bd.SkillBonus, 2);
        Assert.Equal(expected, bd.TotalFinalScore);
    }

    [Fact]
    public void Complete_profile_beats_peaky_incomplete()
    {
        // Near-complete CB vs peaky but soft on A/B
        var complete = Blank();
        foreach (var (a, v) in new[] {
            ("def_awareness", 94), ("def_engagement", 89), ("tackling", 89),
            ("speed", 89), ("acceleration", 87), ("heading", 88), ("physical_contact", 84) })
            complete.SetAttr(a, v);

        var peaky = Blank();
        foreach (var (a, v) in new[] {
            ("def_awareness", 99), ("def_engagement", 99), ("tackling", 99),
            ("speed", 63), ("acceleration", 63), ("heading", 62), ("physical_contact", 60) })
            peaky.SetAttr(a, v);

        double sC = ProgressionEngine.Score(complete, "CB");
        double sP = ProgressionEngine.Score(peaky, "CB");
        Assert.True(sC > sP, $"complete {sC} should beat peaky {sP}");
    }
}
