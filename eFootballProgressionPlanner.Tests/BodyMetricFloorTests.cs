using System;
using System.Collections.Generic;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class BodyMetricFloorTests
{
    [Fact]
    public void Gk_HighArmCoverage_LowersReachFloor()
    {
        var p = new Player { Name = "TallGK", PlayerId = "gk1", ArmCoverageRadius = 175, ArmLength = 10 };
        var floors = new Dictionary<string, int> { ["gk_reach"] = 90, ["gk_awareness"] = 95 };
        ProgressionEngine.ApplyBodyMetricFloorDiscounts(p, "GK", floors);
        Assert.Equal(87, floors["gk_reach"]);
        Assert.Equal(95, floors["gk_awareness"]);
    }

    [Fact]
    public void Cb_EliteJumpHeight_LowersJumpingFloor()
    {
        var p = new Player { Name = "AerialCB", PlayerId = "cb1", JumpingHeight = 270, LegCoverageRadius = 185 };
        var floors = new Dictionary<string, int> { ["jumping"] = 85, ["tackling"] = 90 };
        ProgressionEngine.ApplyBodyMetricFloorDiscounts(p, "CB", floors);
        Assert.True(floors["jumping"] <= 80);
        Assert.True(floors["tackling"] <= 87);
    }

    [Fact]
    public void NoBodyData_LeavesFloorsUnchanged()
    {
        var p = new Player { Name = "Legacy", PlayerId = "x" };
        var floors = new Dictionary<string, int> { ["jumping"] = 85 };
        ProgressionEngine.ApplyBodyMetricFloorDiscounts(p, "CB", floors);
        Assert.Equal(85, floors["jumping"]);
    }

    [Fact]
    public void GetP0Floors_IncludesBBandAttrs()
    {
        var p0 = ProgressionEngine.GetP0Floors("CB");
        Assert.True(p0.ContainsKey("physical_contact"));
        Assert.True(p0.ContainsKey("heading"));
        Assert.True(p0.ContainsKey("def_awareness"));
    }

    [Fact]
    public void Cb_Torso_LowersPhysicalContact_OnABand()
    {
        // Physical Contact moved B → A for the Long Ball Counter deep-block CB (2026-11-07)
        var p = new Player
        {
            Name = "WideCB",
            PlayerId = "cb2",
            TorsoCollision = 55,
            LegCoverageRadius = 185,
            Height = 190
        };
        var effB = ProgressionEngine.GetEffectivePriorityFloors(p, "CB", "A");
        Assert.True(effB.ContainsKey("physical_contact"));
        Assert.True(effB["physical_contact"] < 85);
        Assert.True(effB["physical_contact"] >= 80);
    }

    [Fact]
    public void Cb_LegCoverage_LowersTackling_OnSBand()
    {
        // Assert the in-match floor: GetEffectivePriorityFloors returns trained values, which depend on the
        // shared static ManagerBoost (PROGRESSION_RULES_REFERENCE §9 #8)
        var p = new Player { Name = "LongLeg", PlayerId = "ll1", LegCoverageRadius = 185, Height = 190 };
        Assert.Equal(87, ProgressionEngine.GetEffectiveP0Floors(p, "CB")["tackling"]); // 90 − 3
    }

    [Fact]
    public void FbDef_Torso_LowersPhysicalContact_B()
    {
        var p = new Player { Name = "WideFB", PlayerId = "fb1", TorsoCollision = 54, LegCoverageRadius = 180 };
        var effB = ProgressionEngine.GetEffectivePriorityFloors(p, "LB-Def", "B");
        Assert.True(effB.TryGetValue("physical_contact", out var pc));
        Assert.True(pc < 85 && pc >= 80);
    }

    [Fact]
    public void CfTrgt_HasNoTightPossessionFloor()
    {
        // CF-Trgt's B band is balance only, so the TargetForward torso→tight_possession cut never fires
        // (dead rule, PROGRESSION_RULES_REFERENCE §9 #1)
        Assert.False(ProgressionEngine.GetP0Floors("CF-Trgt").ContainsKey("tight_possession"));
    }

    [Fact]
    public void CfTrgt_JumpHeight_LowersHeading_OnS()
    {
        var p = new Player { Name = "AerialCF", PlayerId = "cf2", JumpingHeight = 270 };
        var effS = ProgressionEngine.GetEffectivePriorityFloors(p, "CF-Trgt", "S");
        Assert.True(effS.TryGetValue("heading", out var h));
        Assert.True(h < 89 && h >= 84);
    }

    [Fact]
    public void EffectiveFloor_MetCountsAsComplete_SBand()
    {
        var p = new Player
        {
            Name = "LongLeg",
            PlayerId = "ll2",
            LegCoverageRadius = 185,
            Height = 190
        };
        var effS = ProgressionEngine.GetEffectivePriorityFloors(p, "CB", "S");
        foreach (var (attr, floor) in effS)
            p.SetAttr(attr, floor);

        double s = ProgressionEngine.BandAbsoluteCompletionPct(p, "CB", "S");
        Assert.True(s >= 0.99, $"expected ~100% S, got {s:P1}");
    }

    [Fact]
    public void PhaseA_MaxBodySkill_Jumping_BodyWins()
    {
        var p = new Player
        {
            Name = "JumpCB",
            PlayerId = "j1",
            JumpingHeight = 270,
            Skills = new List<string> { "Aerial Superiority" }
        };
        var map = new Dictionary<string, int> { ["jumping"] = 85 };
        var body = ProgressionEngine.ComputeBodyMetricCuts(p, "CB", map);
        var skill = ProgressionEngine.ComputeSkillCuts(p, "CB", map);
        Assert.Equal(5, body["jumping"].Cut);
        Assert.False(skill.ContainsKey("jumping"));   // Aerial Superiority: no jump relief (SOURCES_LEDGER K21)
        Assert.Equal(80, Math.Max(body["jumping"].MinFloor, 85 - body["jumping"].Cut));
    }

    [Fact]
    public void PhaseA_ComputeSkillCuts_Pinpoint_Only()
    {
        // GAME_KNOWLEDGE_VALIDATION §7.4: crossing roles keep Lofted 90 (no cut); other roles −4 (min 80).
        var p = new Player { Name = "Crosser", PlayerId = "c1", Skills = new List<string> { "Pinpoint Crossing" } };
        var map = new Dictionary<string, int> { ["lofted_pass"] = 90, ["low_pass"] = 85 };
        var cross = ProgressionEngine.ComputeSkillCuts(p, "LWF-Cross", map);
        Assert.False(cross.ContainsKey("lofted_pass"));
        Assert.False(cross.ContainsKey("low_pass"));

        var pass = ProgressionEngine.ComputeSkillCuts(p, "AMF-Pass", map);
        Assert.Equal(4, pass["lofted_pass"].Cut);
        Assert.Equal(80, pass["lofted_pass"].MinFloor);
        Assert.False(pass.ContainsKey("low_pass"));
    }

    [Fact]
    public void PhaseA_SkillOnly_NoBody_AppliesSkillCut()
    {
        var p = new Player
        {
            Name = "Shooter",
            PlayerId = "p1",
            Skills = new List<string> { "Willpower" }
        };
        // Willpower: ungated finishing −3, min 80 (Through Passing gave no relief from 2026-11-29, K12).
        var map = new Dictionary<string, int> { ["finishing"] = 85 };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "CF-Pace", map);
        Assert.Equal(3, skill["finishing"].Cut);
        int eff = Math.Max(skill["finishing"].MinFloor, 85 - skill["finishing"].Cut);
        Assert.Equal(82, eff);
    }

    [Fact]
    public void PhaseB_SoleControl_NoRelief()
    {
        // GAME_KNOWLEDGE_VALIDATION §7.2: Sole Control is an animation skill with no tested stat effect.
        var p = new Player { Name = "Sole", PlayerId = "s1", Skills = new List<string> { "Sole Control" } };
        var map = new Dictionary<string, int> { ["tight_possession"] = 90, ["ball_control"] = 92 };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "LWF-Cut", map);
        Assert.False(skill.ContainsKey("tight_possession"));
        Assert.False(skill.ContainsKey("ball_control"));
    }

    [Fact]
    public void PhaseB_DoubleTouch_Triad_NoDribblingRelief()
    {
        // §7.2: the DT + Flip Flap + Sole Control triad no longer lowers Dribbling.
        var p = new Player
        {
            Name = "Neymar",
            PlayerId = "n1",
            Skills = new List<string> { "Double Touch", "Flip Flap", "Sole Control" }
        };
        var map = new Dictionary<string, int> { ["dribbling"] = 92 };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "RWF-Cut", map);
        Assert.False(skill.ContainsKey("dribbling"));
    }

    [Fact]
    public void PhaseB_ThroughPass_NoLowPassRelief()
    {
        // SOURCES_LEDGER K12 (2026-11-29): +5 aim on through balls only; no Low Pass cut in any role.
        var p = new Player { Name = "Passer", PlayerId = "p2", Skills = new List<string> { "Through Passing" } };
        var map = new Dictionary<string, int> { ["low_pass"] = 90 };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "CMF", map);
        Assert.False(skill.ContainsKey("low_pass"));
    }

    [Fact]
    public void PhaseB_Interception_NoRelief()
    {
        // §7.2: Interception widens the interception window; it doesn't stand in for Tackling.
        var p = new Player { Name = "Int", PlayerId = "i1", Skills = new List<string> { "Interception" } };
        var map = new Dictionary<string, int> { ["tackling"] = 90, ["def_awareness"] = 95 };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "CB", map);
        Assert.False(skill.ContainsKey("tackling"));
        Assert.False(skill.ContainsKey("def_awareness"));
    }
}
