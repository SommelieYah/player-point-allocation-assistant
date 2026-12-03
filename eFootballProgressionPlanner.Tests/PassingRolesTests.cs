using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Passing roles for a Long Ball Counter team (owner decisions 2026-11-29): midfield passers who also get into
/// space, receiver-first passing wingers, weak-foot passing scored, and no Through Passing relief on Low Pass.
/// </summary>
public class PassingRolesTests
{
    static string Band(string role, string attr) => ProgressionEngine.GetAttrBand(role, attr) ?? "-";

    [Theory]
    [InlineData("AMF-Pass", "AMF")]
    [InlineData("CMF-Pass", "CMF")]
    [InlineData("LMF-Pass", "LMF")]
    [InlineData("RMF-Pass-Sub", "RMF")]
    public void Midfield_Passers_Pass_First_And_Get_Into_Space(string role, string position)
    {
        Assert.Equal(position, RoleRegistry.Get(role)!.Position);
        var s = ProgressionEngine.GetPriorityFloors(role, "S");
        Assert.Equal(90, s["low_pass"]);
        Assert.Equal(90, s["att_awareness"]);
        var a = ProgressionEngine.GetPriorityFloors(role, "A");
        Assert.Equal(88, a["lofted_pass"]);
        Assert.Equal(90, a["acceleration"]);
        Assert.Equal(85, a["ball_control"]);
        var def = RoleRegistry.Get(role)!;
        Assert.True(def.ScoreWeakFootPass);
        Assert.Equal("None", def.BodyFitProfile);
        Assert.Contains("Visionary Pass", def.RequiredSkills);
        Assert.Contains("Through Passing", def.RequiredSkills);
        Assert.Contains("One-touch Pass", def.RequiredSkills);
        Assert.Equal(role.EndsWith("-Sub"), def.RequiredSkills[0] == "Super-Sub");
    }

    [Theory]
    [InlineData("LWF-Pass", "LWF")]
    [InlineData("RWF-Pass", "RWF")]
    [InlineData("LWF-Pass-Sub", "LWF")]
    public void Passing_Wingers_Receive_First(string role, string position)
    {
        // Option M: be running when the ball is won and get there fast, then take it cleanly and combine
        var def = RoleRegistry.Get(role)!;
        Assert.Equal(position, def.Position);
        Assert.Equal("S", Band(role, "att_awareness"));
        Assert.Equal("S", Band(role, "acceleration"));
        Assert.Equal(88, ProgressionEngine.GetPriorityFloors(role, "A")["low_pass"]);
        Assert.Equal(85, ProgressionEngine.GetPriorityFloors(role, "A")["ball_control"]);
        Assert.Equal("B", Band(role, "lofted_pass"));
        Assert.Equal("B", Band(role, "speed"));
        Assert.True(def.ScoreWeakFootPass);
        Assert.True(ProgressionEngine.IsAttackingMethodology(role));
    }

    [Theory]
    [InlineData("Low", 7.5)]
    [InlineData("Medium", 5.5)]
    [InlineData("High", 3.5)]
    [InlineData("Very High", 1.5)]
    [InlineData("", 3.5)]            // blank: assumed High
    public void Passing_Roles_Score_The_Weak_Foot_Pass(string wfa, double expected)
    {
        var card = new Player { Name = "P", StrongFoot = "Right", WfAccuracy = wfa };
        Assert.Equal(expected, ProgressionEngine.WeakFootPenalty(card, "CMF-Pass", "low_pass"), 6);
        Assert.Equal(expected, ProgressionEngine.WeakFootPassPenalty(card, "LWF-Pass-Sub"), 6);
        Assert.Equal(0, ProgressionEngine.WeakFootPenalty(card, "CMF-Pass", "lofted_pass"), 6);   // Low Pass only
        Assert.Equal(0, ProgressionEngine.WeakFootPenalty(card, "CMF", "low_pass"), 6);           // passing roles only
    }

    [Fact]
    public void Through_Passing_Gives_No_Low_Pass_Relief_In_Any_Role()
    {
        // SOURCES_LEDGER K12 (2026-11-29): eF2027 gives +5 aim on through balls only, so no role cuts Low Pass.
        var p = new Player { Name = "TP", PlayerId = "tp", Skills = new List<string> { "Through Passing" } };
        foreach (var role in new[] { "AMF-Pass", "CMF-Pass", "LMF-Pass", "RWF-Pass", "CMF", "DMF-Launch" })
        {
            var floors = ProgressionEngine.GetP0Floors(role);
            if (!floors.ContainsKey("low_pass")) continue;
            Assert.Equal(floors["low_pass"], ProgressionEngine.GetEffectiveP0Floors(p, role)["low_pass"]);
        }
        // Saved role files that still list the old passing-role opt-out keep loading.
        Assert.Contains("ThroughPassingPasser", SkillRuleCatalog.Retired);
    }

    [Fact]
    public void Two_Footed_Passer_Ranks_Higher_All_Else_Equal()
    {
        Player Card(string wfa) => new()
        {
            Name = "Card", StrongFoot = "Right", WfAccuracy = wfa, ProgressionPoints = 0,
            Attributes = new()
            {
                ["low_pass"] = 90, ["lofted_pass"] = 88, ["att_awareness"] = 90, ["acceleration"] = 90,
                ["ball_control"] = 85, ["tight_possession"] = 85, ["balance"] = 80, ["speed"] = 80,
            },
        };
        var eng = new ProgressionEngine();
        double vh = eng.Allocate(Card("Very High"), "CMF-Pass").ScoreAfter;
        double med = eng.Allocate(Card("Medium"), "CMF-Pass").ScoreAfter;
        Assert.True(vh > med, $"Very High {vh} vs Medium {med}");
    }
}
