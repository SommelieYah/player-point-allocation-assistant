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
    public void S_Band_Curve_Stats_Keep_75_Percent_Past_The_Floor()
    {
        // Dribbling 96 vs a 90 S floor: 6 points at 40% game value, kept at 75% (not halved again)
        double over = ProgressionEngine.CurveAttrValue("dribbling", 96, 90, "S") - ProgressionEngine.GameValue("dribbling", 90);
        double gained = ProgressionEngine.GameValue("dribbling", 96) - ProgressionEngine.GameValue("dribbling", 90);
        Assert.Equal(0.75, over / gained, 6);
    }

    [Theory]
    [InlineData("dribbling", "A")]   // curve stat, not S
    [InlineData("balance", "S")]     // S, but linear
    [InlineData("ball_control", null)]
    public void Other_Stats_Keep_Half_Past_The_Floor(string attr, string? band)
    {
        double over = ProgressionEngine.CurveAttrValue(attr, 95, 88, band) - ProgressionEngine.GameValue(attr, 88);
        double gained = ProgressionEngine.GameValue(attr, 95) - ProgressionEngine.GameValue(attr, 88);
        Assert.Equal(0.5, over / gained, 6);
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

    static Models.Player Winger(int physicalContact) => new()
    {
        Name = "Drib", StrongFoot = "Right", WfAccuracy = "High", ProgressionPoints = 60, Height = 175,
        Attributes = new()
        {
            ["att_awareness"] = 78, ["ball_control"] = 82, ["dribbling"] = 80, ["tight_possession"] = 78,
            ["low_pass"] = 70, ["lofted_pass"] = 65, ["finishing"] = 74, ["heading"] = 55, ["set_piece"] = 60,
            ["curl"] = 72, ["def_awareness"] = 40, ["def_engagement"] = 40, ["tackling"] = 40, ["aggression"] = 45,
            ["speed"] = 80, ["acceleration"] = 82, ["kicking_power"] = 72, ["jumping"] = 60,
            ["physical_contact"] = physicalContact, ["balance"] = 80, ["stamina"] = 75,
        },
    };

    [Fact]
    public void Scored_Not_Trained_Stats_Rank_Strong_Cards_Higher()
    {
        // LWF-Drib rates Physical Contact at the A weight, point for point: a stronger card ranks higher
        var eng = new ProgressionEngine();
        double weak = eng.Allocate(Winger(60), "LWF-Drib").ScoreAfter;
        double strong = eng.Allocate(Winger(80), "LWF-Drib").ScoreAfter;
        Assert.True(strong > weak + 1.0, $"strong {strong} vs weak {weak}");
        Assert.Equal(ProgressionEngine.CurveTierWeight["A"] / ProgressionEngine.CurveTierWeight["S"],
            ProgressionEngine.GetWeights("LWF-Drib")["physical_contact"] / ProgressionEngine.GetWeights("LWF-Drib")["dribbling"], 6);
    }

    [Fact]
    public void Scored_Not_Trained_Stats_Are_Never_Bought()
    {
        // No Aerial levels: Physical Contact isn't a floor or a leftover sink
        var r = new ProgressionEngine().Allocate(Winger(60), "LWF-Drib");
        Assert.Equal(0, r.LevelsGained.GetValueOrDefault("Aerial"));
        Assert.Equal(60, r.FinalAttributes["physical_contact"]);
    }

    [Theory]
    [InlineData(70)]
    [InlineData(95)]
    public void Scored_Not_Trained_Value_Is_Point_For_Point(int v)
    {
        // No target: no shortfall penalty and nothing halved
        Assert.Equal(v, ProgressionEngine.CurveAttrValue("physical_contact", v, 80, ProgressionEngine.RatedBand), 6);
        Assert.True(ProgressionEngine.IsRatedOnly("LWF-Drib", "physical_contact"));
        Assert.False(ProgressionEngine.IsRatedOnly("LWF-Drib", "balance"));   // a floor counts at its band
    }

    [Fact]
    public void Scored_Not_Trained_Attributes_Are_Validated()
    {
        var bad = new Domain.Roles.RoleDefinition { Name = "X", Position = "LWF", RatedStats = new[] { "strength", "stamina" } };
        var errors = Domain.Roles.RoleRegistry.Validate(new[] { bad });
        Assert.Contains(errors, e => e.Contains("'strength'"));
        Assert.Contains(errors, e => e.Contains("stamina cannot be scored"));
    }
}
