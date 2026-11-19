using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Curve scoring prototype (ProgressionEngine.Scoring = Curve). Runs in EngineGlobals because the
/// scoring model is a static switch.
/// </summary>
[Collection("EngineGlobals")]
public class ScoringCurveTests : IDisposable
{
    readonly ScoringModel _prev = ProgressionEngine.Scoring;
    public ScoringCurveTests() => ProgressionEngine.Scoring = ScoringModel.Curve;
    public void Dispose() => ProgressionEngine.Scoring = _prev;

    [Theory]
    [InlineData("speed", 60, 40.0)]
    [InlineData("speed", 90, 90.0)]
    [InlineData("speed", 99, 96.0)]
    [InlineData("balance", 85, 85.0)]   // not on the shared curve → linear
    public void GameValue_Follows_60_90_Curve(string attr, int v, double expected) =>
        Assert.Equal(expected, ProgressionEngine.GameValue(attr, v), 6);

    [Fact]
    public void Points_Above_90_Are_Worth_40_Percent()
    {
        double below = ProgressionEngine.GameValue("finishing", 80) - ProgressionEngine.GameValue("finishing", 79);
        double above = ProgressionEngine.GameValue("finishing", 95) - ProgressionEngine.GameValue("finishing", 94);
        Assert.Equal(0.4, above / below, 6);
    }

    [Theory]
    [InlineData("S")]
    [InlineData("A")]
    [InlineData("B")]
    public void No_Step_At_The_Floor(string band)
    {
        // One point under a 90 floor costs a little, not the legacy ~15-point drop
        double at = ProgressionEngine.CurveAttrValue("acceleration", 90, 90, band);
        double under = ProgressionEngine.CurveAttrValue("acceleration", 89, 90, band);
        Assert.InRange(at - under, 0.1, 4.0);
    }

    [Fact]
    public void Weights_Do_Not_Depend_On_Tier_Size()
    {
        // LWF-Cut has acceleration alone in S; under legacy it took ~53% of the score
        var w = ProgressionEngine.GetWeights("LWF-Cut");
        Assert.Equal(100.0, w.Values.Sum(), 6);
        Assert.True(w["acceleration"] < 35, $"acceleration weight {w["acceleration"]:F1}%");
        // Every S attribute in any role weighs the same relative to an A attribute
        foreach (var role in new[] { "CB", "CF-Drib", "AMF" })
        {
            var rw = ProgressionEngine.GetWeights(role);
            var s = ProgressionEngine.GetPriorityFloors(role, "S").Keys.First();
            var a = ProgressionEngine.GetPriorityFloors(role, "A").Keys.First(k => !ProgressionEngine.GetPriorityFloors(role, "S").ContainsKey(k));
            Assert.Equal(4.5 / 2.5, rw[s] / rw[a], 6);
        }
    }

    [Fact]
    public void Fit_Is_After_Plus_Half_Body()
    {
        var p = new Models.Player { Name = "Short", Height = 168, ProgressionPoints = 20 };
        foreach (var a in ProgressionEngine.Categories.Values.SelectMany(x => x)) p.SetAttr(a, 80);
        var r = new ProgressionEngine().Allocate(p, "CF-Drib", 20);
        var fit = ProgressionEngine.First23RoleFitBreakdown(p, "CF-Drib", r);
        Assert.Equal(r.ScoreAfter + 0.5 * ProgressionEngine.BodyFitBonus(p, "CF-Drib"), fit.Total, 6);
    }
}
