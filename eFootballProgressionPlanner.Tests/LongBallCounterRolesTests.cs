using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Long Ball Counter tuning agreed 2026-11-07 (Docs/TEAM_PLAYSTYLES.md): deep-block CB, stay-at-home
/// full-backs, DMF-Launch as the long-ball engine, and the new LWF/RWF-Inside forwards.
/// </summary>
public class LongBallCounterRolesTests
{
    static string Band(string role, string attr) => ProgressionEngine.GetAttrBand(role, attr) ?? "-";

    [Theory]
    [InlineData("CB")]
    [InlineData("CB-Sub")]
    public void Cb_Wins_Lobs_And_Stays_With_Dribblers(string role)
    {
        Assert.Equal("S", Band(role, "def_awareness"));
        Assert.Equal("S", Band(role, "tackling"));
        Assert.Equal("A", Band(role, "heading"));
        Assert.Equal(89, ProgressionEngine.GetPriorityFloors(role, "A")["heading"]);
        Assert.Equal("A", Band(role, "physical_contact"));
        Assert.Equal("A", Band(role, "acceleration"));
        Assert.Equal("B", Band(role, "speed"));
        Assert.Equal("B", Band(role, "aggression"));
        Assert.Equal("jumping", RoleRegistry.Get(role)!.ResidualSinks[0]);
    }

    [Theory]
    [InlineData("LB-Def")]
    [InlineData("RB-Def-Sub")]
    public void Full_Backs_Stay_Home(string role)
    {
        Assert.Equal("A", Band(role, "acceleration"));
        Assert.Equal("A", Band(role, "def_engagement"));
        Assert.Equal("B", Band(role, "heading"));
        Assert.Equal("B", Band(role, "speed"));
        Assert.Contains("Defensive Full-back", RoleRegistry.Get(role)!.PreferredPlaystyles);
    }

    [Fact]
    public void Defensive_Full_Back_Cards_Get_A_Fit_Bonus()
    {
        var defensive = new Player { Name = "D", Playstyle = "Defensive Full-back" };
        var attacking = new Player { Name = "A", Playstyle = "Attacking Full-back" };
        Assert.Equal(ProgressionEngine.PreferredPlaystyleFitBonus,
            ProgressionEngine.BodyFitBonus(defensive, "LB-Def") - ProgressionEngine.BodyFitBonus(attacking, "LB-Def"));
    }

    [Theory]
    [InlineData("DMF-Launch")]
    [InlineData("DMF-Launch-Sub")]
    public void Dmf_Launch_Puts_Lofted_Pass_In_S_And_Receives_Under_Press(string role)
    {
        Assert.Equal("S", Band(role, "lofted_pass"));
        // Ball Control 82 in B: clean first touch when Quick Counter presses the launcher
        Assert.Equal("B", Band(role, "ball_control"));
        Assert.Equal(82, ProgressionEngine.GetPriorityFloors(role, "B")["ball_control"]);
    }

    [Theory]
    [InlineData("LWF-Inside", "Right", true)]
    [InlineData("LWF-Inside", "Left", false)]
    [InlineData("RWF-Inside", "Left", true)]
    [InlineData("RWF-Inside-Sub", "Left", true)]
    [InlineData("LWF-Cut", "Right", false)]     // only roles that ask for it
    public void Inside_Forwards_Prefer_Inverted_Cards(string role, string foot, bool bonus)
    {
        var card = new Player { Name = "W", StrongFoot = foot, Height = 185 };   // 185: no Dribbler height bonus
        Assert.Equal(bonus ? ProgressionEngine.InvertedFootFitBonus : 0, ProgressionEngine.BodyFitBonus(card, role));
    }

    [Theory]
    [InlineData("CF-Pace")]
    [InlineData("CF-Pace-Sub")]
    public void Cf_Pace_Controls_Carries_And_Holds_Off(string role)
    {
        Assert.Equal("S", Band(role, "att_awareness"));
        Assert.Equal("A", Band(role, "ball_control"));
        Assert.Equal(86, ProgressionEngine.GetPriorityFloors(role, "A")["ball_control"]);
        Assert.Equal("A", Band(role, "dribbling"));
        Assert.Equal("B", Band(role, "physical_contact"));
    }

    [Theory]
    [InlineData("CF-Drib")]
    [InlineData("CF-Drib-Sub")]
    public void Cf_Drib_Slaloms_Through_A_Defence(string role)
    {
        // Owner decisions 2026-11-08: carrying and turning first, finishing close behind
        foreach (var a in new[] { "dribbling", "tight_possession", "acceleration" }) Assert.Equal("S", Band(role, a));
        foreach (var a in new[] { "finishing", "balance", "speed", "ball_control" }) Assert.Equal("A", Band(role, a));
        foreach (var a in new[] { "physical_contact", "att_awareness", "curl" }) Assert.Equal("B", Band(role, a));
        var req = RoleRegistry.Get(role)!.RequiredSkills;
        Assert.Contains("Double Touch", req);
        Assert.Contains("Sole Control", req);
        Assert.Contains("First-time Shot", req);
        if (role == "CF-Drib") Assert.Contains("Long Range Curler", req);
        else Assert.Equal("Super-Sub", req[0]);
    }

    [Fact]
    public void Cf_Trgt_Holds_Up_Long_Balls()
    {
        Assert.Equal("A", Band("CF-Trgt", "ball_control"));
        Assert.Equal("B", Band("CF-Trgt", "balance"));
        Assert.Equal("S", Band("CF-Trgt", "heading"));
    }

    [Theory]
    [InlineData("DMF-Pivot", "Anchor Man")]
    [InlineData("DMF-Def", "The Destroyer")]
    [InlineData("DMF-Def-Sub", "The Destroyer")]
    public void Dmf_Screen_Engages_Sooner(string role, string style)
    {
        Assert.Equal("A", Band(role, "def_engagement"));
        Assert.Contains(style, RoleRegistry.Get(role)!.PreferredPlaystyles);
        if (role.StartsWith("DMF-Def")) Assert.Equal("A", Band(role, "aggression"));
        // the defensive playing style (second column) counts too
        var card = new Player { Name = "D", Playstyle = "Box-to-Box", PlaystyleD = style };
        Assert.True(ProgressionEngine.BodyFitBonus(card, role) >= ProgressionEngine.PreferredPlaystyleFitBonus);
    }

    [Theory]
    [InlineData("GK")]
    [InlineData("GK-Sub")]
    public void Gk_Reach_Is_Core_For_Long_Range_Shots(string role)
    {
        // Diving range decides long-range curlers (GK Reach, eF2027 code read); Jump doesn't help normal saves
        Assert.Equal("S", Band(role, "gk_reach"));
        Assert.Equal("S", Band(role, "gk_awareness"));
        Assert.Equal("-", Band(role, "jumping"));
    }

    [Fact]
    public void Amf_Speed_Wins_Second_Balls() =>
        Assert.Equal("B", Band("AMF-Speed", "physical_contact"));

    [Fact]
    public void Inside_Forward_Build()
    {
        var r = RoleRegistry.Get("LWF-Inside")!;
        Assert.Equal("LWF", r.Position);
        Assert.Equal("S", Band("LWF-Inside", "dribbling"));
        Assert.Equal("A", Band("LWF-Inside", "finishing"));
        Assert.Equal("A", Band("LWF-Inside", "curl"));
        Assert.Contains("Long Range Curler", r.RequiredSkills);
        Assert.True(r.HasSkillRule(SkillRuleCatalog.LongRangeShooting));
        Assert.Equal("LWF-Inside", RoleRegistry.Get("LWF-Inside-Sub")!.SubOf);
        Assert.Equal("Super-Sub", RoleRegistry.Get("LWF-Inside-Sub")!.RequiredSkills[0]);
    }
}
