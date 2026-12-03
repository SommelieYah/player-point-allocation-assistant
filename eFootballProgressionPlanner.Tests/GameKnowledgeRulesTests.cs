using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Behaviour agreed in Docs/GAME_KNOWLEDGE_VALIDATION.md §7 (tested skill effects and thresholds).
/// Runs in EngineGlobals because effective floors depend on the static ManagerBoost.
/// </summary>
[Collection("EngineGlobals")]
public class GameKnowledgeRulesTests : IDisposable
{
    readonly int _prevBoost = ProgressionEngine.ManagerBoost;
    public GameKnowledgeRulesTests() => ProgressionEngine.ManagerBoost = 0; // compare in-match floors directly
    public void Dispose() => ProgressionEngine.ManagerBoost = _prevBoost;

    static Player Card(params string[] skills) => new() { Name = "T", Skills = skills.ToList() };

    [Theory]
    [InlineData(90, 85)]   // 85 × 1.05 = 89.25 → rounds up to 90
    [InlineData(95, 90)]   // 90 × 1.05 = 94.5 → 95
    [InlineData(84, 80)]   // 80 × 1.05 = 84
    public void SuperSub_Base_Reaches_Target_After_Rounding_Up(int target, int expected)
    {
        int b = ProgressionEngine.BaseForBoostedTarget(target, 1.05);
        Assert.Equal(expected, b);
        Assert.True(Math.Ceiling(b * 1.05 - 1e-9) >= target);
        Assert.True(Math.Ceiling((b - 1) * 1.05 - 1e-9) < target);   // and it's the lowest such base
    }

    [Theory]
    [InlineData("CF-Pace-Sub")]
    [InlineData("CB-Sub")]
    public void SuperSub_Lowers_Every_Floor_By_One(string role)
    {
        // eF2027: Super-sub = +1 to 25 stats (all but stamina) from the second half (SOURCES_LEDGER K1)
        var eff = ProgressionEngine.GetEffectiveP0Floors(Card("Super-Sub"), role);
        var base_ = ProgressionEngine.GetP0Floors(role);
        foreach (var (attr, f) in base_)
            Assert.Equal(f - 1, eff[attr]);

        // Starters: no effect
        Assert.Equal(ProgressionEngine.GetP0Floors("CF-Pace"), ProgressionEngine.GetEffectiveP0Floors(Card("Super-Sub"), "CF-Pace"));
    }

    [Theory]
    [InlineData("AMF-Drib", "Sole Control")]
    [InlineData("AMF-Drib", "Double Touch", "Flip Flap", "Sole Control")]
    [InlineData("CF-Bal", "Acrobatic Finishing")]
    [InlineData("CF-Bal", "Cut Behind & Turn")]
    [InlineData("LWF-Cut", "Acceleration Burst")]
    [InlineData("LWF-Cut", "Blitz Curler")]
    [InlineData("AMF-Speed", "Rising Shot")]
    [InlineData("CB", "Interception")]
    [InlineData("LB-Def", "Man Marking")]
    [InlineData("CB", "Fighting Spirit")]
    [InlineData("AMF-Drib", "Visionary Pass")]
    [InlineData("CB", "Bullet Header")]
    [InlineData("LWF-Cross", "Pinpoint Crossing")]
    // eF2027 code reads (SOURCES_LEDGER K4, K10, K15, K16, K18, K21)
    [InlineData("LWF-Cut", "Gamesmanship")]
    [InlineData("CF-Pace", "First-time Shot")]
    [InlineData("SS", "First-time Shot")]
    [InlineData("CMF", "Weighted Pass")]
    [InlineData("DMF-Launch", "Low Lofted Pass")]
    [InlineData("AMF-Pass", "Phenomenal Pass")]
    [InlineData("CB", "Aerial Superiority")]
    public void Untested_Or_Animation_Skills_Give_No_Relief(string role, params string[] skills)
    {
        Assert.Equal(ProgressionEngine.GetP0Floors(role), ProgressionEngine.GetEffectiveP0Floors(Card(skills), role));
    }

    [Fact]
    public void Willpower_Gives_Finishing_Relief_Pinpoint_Still_Helps_NonCrossers()
    {
        var eff = ProgressionEngine.GetEffectiveP0Floors(Card("Willpower"), "CF-Drib");
        Assert.Equal(ProgressionEngine.GetP0Floors("CF-Drib")["finishing"] - 3, eff["finishing"]);

        // AMF-Pass is not a crossing role: Pinpoint keeps its −4 (min 80)
        var amf = ProgressionEngine.GetEffectiveP0Floors(Card("Pinpoint Crossing"), "AMF-Pass");
        Assert.Equal(ProgressionEngine.GetP0Floors("AMF-Pass")["lofted_pass"] - 4, amf["lofted_pass"]);
    }

    [Fact]
    public void Floors_Follow_Tested_Thresholds()
    {
        foreach (var r in new[] { "LWF-Cut", "SS", "CF-Pace", "AMF" })
        {
            Assert.Equal(90, ProgressionEngine.GetPriorityFloors(r, "S")["acceleration"]);   // eF2027 breakpoint (ledger S2)
            Assert.Equal("S", ProgressionEngine.GetAttrBand(r, "acceleration"));
        }
        // Every acceleration target sits on the eF2027 breakpoint: above 90 each point is worth ~40% (S1),
        // and the old 88 stride step is gone (S2), so 88 and 91+ have no basis. Raised 88 → 90 on 2026-11-29.
        Assert.All(RoleRegistry.All, r =>
            Assert.All(new[] { "S", "A", "B" }, b =>
            {
                var f = ProgressionEngine.GetPriorityFloors(r.Name, b);
                if (f.TryGetValue("acceleration", out var v)) Assert.True(v == 90, $"{r.Name} {b}: acceleration {v}");
            }));
        foreach (var r in new[] { "LWF-Cut", "SS", "AMF" })        // BC moved S → A (CF-Pace's BC was already B)
            Assert.Equal("A", ProgressionEngine.GetAttrBand(r, "ball_control"));
        // CF-Pace BC 86 in A since the Long Ball Counter tuning (first touch on long balls, 2026-11-07)
        Assert.Equal("A", ProgressionEngine.GetAttrBand("CF-Pace", "ball_control"));
        Assert.Equal(86, ProgressionEngine.GetPriorityFloors("CF-Pace", "A")["ball_control"]);
        foreach (var r in new[] { "LWF-Cut", "SS" })
            Assert.Equal(90, ProgressionEngine.GetPriorityFloors(r, "A")["speed"]);
        // CF-Pace: a runner in behind lives on top speed, so Speed 90 is core (A → S, 2026-11-25)
        foreach (var r in new[] { "CF-Pace", "CF-Pace-Sub" })
            Assert.Equal(90, ProgressionEngine.GetPriorityFloors(r, "S")["speed"]);
        foreach (var r in new[] { "CF-Pace-Sub", "CF-Trgt-Sub", "CF-Drib-Sub", "CF-Bal-Sub" })
            Assert.Equal(90, ProgressionEngine.GetP0Floors(r)["att_awareness"]);
        Assert.False(ProgressionEngine.GetP0Floors("GK").ContainsKey("jumping"));
    }

    [Theory]
    [InlineData(170, false, 3.0)]
    [InlineData(175, false, 1.5)]
    [InlineData(175, true, 3.0)]
    [InlineData(182, false, 0.0)]
    [InlineData(182, true, 1.5)]
    public void Dribbler_Fit_Uses_Height(int height, bool momentum, double expected)
    {
        var p = new Player { Name = "D", Height = height, Skills = momentum ? new List<string> { "Momentum Dribbling" } : new() };
        Assert.Equal(expected, ProgressionEngine.BodyFitBonus(p, "CF-Drib"));
    }

    [Fact]
    public void Required_Skills_Follow_Position_Musts()
    {
        Assert.DoesNotContain(RoleRegistry.All.SelectMany(r => r.RequiredSkills),
            s => s is "Flip Flap" or "Cut Behind & Turn" or "Fighting Spirit" or "Gamesmanship");
        // Sole Control only on the slalom-dribbler CF (owner decision 2026-11-08: faster basic cut, eF2027 code read).
        // Taken back off the dribbling wingers 2026-11-26: Amadeusz measured no effect (SOURCES_LEDGER K23)
        Assert.All(RoleRegistry.All.Where(r => r.RequiredSkills.Contains("Sole Control")),
            r => Assert.StartsWith("CF-Drib", r.Name));
        Assert.All(RoleRegistry.All, r => Assert.InRange(r.RequiredSkills.Length, 0, 4));
        Assert.DoesNotContain("Super-Sub", ProgressionEngine.GetRequiredSkills("CB-Sub"));
        Assert.Contains("Super-Sub", ProgressionEngine.GetRequiredSkills("CF-Pace-Sub"));
        Assert.Contains("First-time Shot", ProgressionEngine.GetRequiredSkills("CF-Bal"));
    }
}
