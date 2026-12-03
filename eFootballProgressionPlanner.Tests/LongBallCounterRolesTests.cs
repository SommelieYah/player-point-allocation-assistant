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
    [InlineData("LWF-Inside", "Right", "Low", 0, 0)]          // inverted: shoots on his strong foot
    [InlineData("RWF-Inside-Sub", "Left", "Low", 0, 0)]
    [InlineData("LWF-Inside", "Left", "Low", 7.5, 12)]        // natural side: half of 15 / 24
    [InlineData("RWF-Inside", "Right", "Medium", 5.5, 8.5)]
    [InlineData("RWF-Inside", "Right", "High", 3.5, 5)]
    [InlineData("LWF-Inside", "Left", "Very High", 1.5, 1.5)]
    [InlineData("LWF-Inside", "Left", "", 3.5, 5)]            // blank: assumed High
    [InlineData("LWF-Inside", "", "Low", 0, 0)]               // foot unknown: no penalty
    [InlineData("LWF-Cut", "Left", "Low", 0, 0)]              // only roles that prefer inverted cards
    public void Inside_Forwards_On_Their_Natural_Side_Lose_Weak_Foot_Points(
        string role, string foot, string wfa, double finishing, double curl)
    {
        var card = new Player { Name = "W", StrongFoot = foot, WfAccuracy = wfa };
        Assert.Equal(finishing, ProgressionEngine.WeakFootPenalty(card, role, "finishing"), 6);
        Assert.Equal(curl, ProgressionEngine.WeakFootPenalty(card, role, "curl"), 6);
        Assert.Equal(0, ProgressionEngine.WeakFootPenalty(card, role, "dribbling"), 6);
    }

    [Theory]
    [InlineData("LWF-Inside", "Right")]
    [InlineData("LWF-Inside", "Left")]
    public void Inverted_Foot_Gives_No_Fit_Bonus(string role, string foot)
    {
        var card = new Player { Name = "W", StrongFoot = foot, Height = 185 };   // 185: no Dribbler height bonus
        Assert.Equal(0, ProgressionEngine.BodyFitBonus(card, role));
    }

    [Fact]
    public void Weak_Foot_Penalty_Lowers_After_Only_On_The_Natural_Side()
    {
        Player Card(string foot)
        {
            var p = new Player { Name = foot, StrongFoot = foot, WfAccuracy = "Medium", Height = 185, ProgressionPoints = 40 };
            foreach (var a in ProgressionEngine.Categories.Values.SelectMany(x => x)) p.SetAttr(a, 80);
            return p;
        }
        var engine = new ProgressionEngine();
        var inverted = engine.Allocate(Card("Right"), "LWF-Inside", 40);
        var natural = engine.Allocate(Card("Left"), "LWF-Inside", 40);
        // Same build either way; only the score sees the weak foot
        Assert.Equal(inverted.LevelsGained, natural.LevelsGained);
        Assert.True(natural.ScoreAfter < inverted.ScoreAfter - 0.5,
            $"natural {natural.ScoreAfter} vs inverted {inverted.ScoreAfter}");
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
    [InlineData("CF-Pace")]
    [InlineData("CF-Pace-Sub")]
    public void Cf_Pace_Ranks_On_Pace_Not_Physique(string role)
    {
        // Top speed is core since 2026-11-25, and no body-fit bonus: the pace-frame bonus (short legs,
        // low centre of gravity) rests on a refuted claim (SOURCES_LEDGER S14) and was settling close calls
        Assert.Equal("S", Band(role, "speed"));
        Assert.Equal("S", Band(role, "acceleration"));
        var shortLegs = new Player { Name = "Short", Height = 170, LegLength = 3, LegLengthBasedHeight = 166, TorsoCollision = 47 };
        Assert.True(ProgressionEngine.PaceAttackerFrameBonus(shortLegs) > 0);   // would score under PaceAttacker
        Assert.Equal(0, ProgressionEngine.BodyFitBonus(shortLegs, role));
    }

    [Theory]
    [InlineData("AMF-Touch")]
    [InlineData("LWF-Touch")]
    [InlineData("RWF-Touch-Sub")]
    [InlineData("SS-Touch")]
    [InlineData("CF-Touch")]
    public void Touch_Roles_Put_First_Touch_With_Pace(string role)
    {
        // Ball Control 95 core next to Acceleration; no body-fit bonus; weak-foot first touch scored
        Assert.Equal("S", Band(role, "ball_control"));
        Assert.Equal(95, ProgressionEngine.GetPriorityFloors(role, "S")["ball_control"]);
        Assert.Equal("S", Band(role, "acceleration"));
        var def = RoleRegistry.Get(role)!;
        Assert.True(def.ScoreWeakFootTouch);
        Assert.Equal("None", def.BodyFitProfile);
        var shortLegs = new Player { Name = "Short", Height = 168, LegLength = 3, LegLengthBasedHeight = 164, TorsoCollision = 47 };
        Assert.Equal(0, ProgressionEngine.BodyFitBonus(shortLegs, role));
    }

    [Fact]
    public void Cf_Touch_Keeps_Finishing_And_Curl_Below_Core()
    {
        // Finishing 90 is the curve breakpoint (ledger S1); curl has no breakpoint. Both A, not S.
        Assert.Equal("S", Band("CF-Touch", "speed"));
        Assert.Equal("A", Band("CF-Touch", "finishing"));
        Assert.Equal(90, ProgressionEngine.GetPriorityFloors("CF-Touch", "A")["finishing"]);
        Assert.Equal("A", Band("CF-Touch", "curl"));
    }

    [Theory]
    [InlineData("Low", 10)]          // half of 20
    [InlineData("Medium", 6.5)]
    [InlineData("High", 3)]
    [InlineData("Very High", 0)]
    [InlineData("", 3)]              // blank: assumed High
    public void Touch_Roles_Score_The_Weak_Foot_First_Touch(string wfa, double expected)
    {
        var card = new Player { Name = "W", StrongFoot = "Right", WfAccuracy = wfa };
        Assert.Equal(expected, ProgressionEngine.WeakFootPenalty(card, "LWF-Touch", "ball_control"), 6);
        Assert.Equal(expected, ProgressionEngine.WeakFootTouchPenalty(card, "CF-Touch-Sub"), 6);
        Assert.Equal(0, ProgressionEngine.WeakFootPenalty(card, "LWF-Cut", "ball_control"), 6);   // only Touch roles
        Assert.Equal(0, ProgressionEngine.WeakFootPenalty(card, "LWF-Touch", "finishing"), 6);    // no kick penalty here
    }

    [Theory]
    [InlineData("CF-Drib")]
    [InlineData("CF-Drib-Sub")]
    public void Cf_Drib_Slaloms_Through_A_Defence(string role)
    {
        // Owner decision 2026-11-26 (v1.0.11): close control core, then balance, acceleration, finishing and
        // first touch; Physical Contact scored, not trained
        foreach (var a in new[] { "dribbling", "tight_possession" }) Assert.Equal("S", Band(role, a));
        foreach (var a in new[] { "finishing", "balance", "acceleration", "ball_control" }) Assert.Equal("A", Band(role, a));
        foreach (var a in new[] { "speed", "att_awareness", "curl" }) Assert.Equal("B", Band(role, a));
        Assert.Equal("-", Band(role, "physical_contact"));
        Assert.Contains("physical_contact", RoleRegistry.Get(role)!.RatedStats);
        var req = RoleRegistry.Get(role)!.RequiredSkills;
        Assert.Contains("Double Touch", req);
        Assert.Contains("Sole Control", req);
        Assert.Contains("First-time Shot", req);
        if (role == "CF-Drib") Assert.Contains("Long Range Curler", req);
        else Assert.Equal("Super-Sub", req[0]);
    }

    [Theory]
    [InlineData("LWF-Drib")]
    [InlineData("RWF-Drib-Sub")]
    [InlineData("LMF-Drib")]
    [InlineData("RMF-Drib-Sub")]
    [InlineData("AMF-Drib")]
    [InlineData("CF-Drib")]
    public void Drib_Roles_Keep_The_Ball_And_Their_Feet(string role)
    {
        // Close control core (Dribbling and Tight Possession flatten at 90). Ball Control 88 A: first touch and
        // feints, not ordinary dribbling; 85 trained unlocks every special first touch. Balance 89 (the
        // 75/83/89/95 recovery step) and Acceleration 90 A, Speed 88 B; Physical Contact counts in the score but
        // is never bought (Aerial would also buy Heading and Jumping) and isn't a leftover sink (v1.0.11)
        var s = ProgressionEngine.GetPriorityFloors(role, "S");
        Assert.False(s.ContainsKey("ball_control"));
        Assert.Equal(90, s["dribbling"]);
        Assert.Equal(90, s["tight_possession"]);
        var a = ProgressionEngine.GetPriorityFloors(role, "A");
        Assert.Equal(88, a["ball_control"]);
        Assert.Equal(89, a["balance"]);
        Assert.Equal(90, a["acceleration"]);
        Assert.Equal(88, ProgressionEngine.GetPriorityFloors(role, "B")["speed"]);
        var def = RoleRegistry.Get(role)!;
        Assert.Equal(new[] { "physical_contact" }, def.RatedStats);
        Assert.DoesNotContain("physical_contact", def.ResidualSinks);
        Assert.True(def.ScoreWeakFootTouch);
        Assert.Equal("Dribbler", def.BodyFitProfile);
    }

    [Theory]
    [InlineData("LWF-Drib", "LWF")]
    [InlineData("RWF-Drib", "RWF")]
    [InlineData("LWF-Drib-Sub", "LWF")]
    public void Winger_Drib_Roles_Are_Registered(string role, string position)
    {
        Assert.Contains(role, ProgressionEngine.AllMethodologies);
        Assert.Contains(role, ProgressionEngine.ShortlistMethodologies);
        Assert.Equal(position, RoleRegistry.Get(role)!.Position);
        Assert.True(ProgressionEngine.IsAttackingMethodology(role));
        if (role.EndsWith("-Sub")) Assert.Equal("LWF-Drib", RoleRegistry.Get(role)!.SubOf);
    }

    [Fact]
    public void Amf_Touch_Trains_Speed_Before_Finishing()
    {
        // 2026-11-26: Speed B 88 → A 90; it was the one Touch role whose pace waited until last
        Assert.Equal("A", Band("AMF-Touch", "speed"));
        Assert.Equal(90, ProgressionEngine.GetPriorityFloors("AMF-Touch-Sub", "A")["speed"]);
        Assert.Equal("B", Band("AMF-Touch", "finishing"));
        foreach (var r in new[] { "AMF-Touch", "LWF-Touch", "RWF-Touch", "SS-Touch", "CF-Touch", "CF-Touch-Sub" })
            Assert.Contains("speed", RoleRegistry.Get(r)!.ResidualSinks);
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
