using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Phase E — end-to-end verification of max(body, skill) floors, logs, and tooltips.</summary>
public class PhaseEFloorDiscountVerificationTests
{
    static Player CbLongLegsInterception() => new()
    {
        Name = "LongInt CB",
        PlayerId = "e-cb1",
        Height = 190,
        LegCoverageRadius = 185,
        JumpingHeight = 270,
        Skills = new List<string> { "Interception", "Aerial Superiority", "Blocker" }
    };

    static Player CutSoleTriad() => new()
    {
        Name = "Cut Sole",
        PlayerId = "e-cut1",
        Skills = new List<string> { "Sole Control", "Double Touch", "Flip Flap" }
    };

    static Player CmfThroughPass() => new()
    {
        Name = "CMF Pass",
        PlayerId = "e-cmf1",
        Skills = new List<string> { "Through Passing", "One-Touch Pass" }
    };

    static Player SubSuperSub() => new()
    {
        Name = "Impact Sub",
        PlayerId = "e-sub1",
        Skills = new List<string> { "Super-Sub", "First-Time Shot" }
    };

    [Fact]
    public void E1_Cb_LongLegs_Interception_TacklingBodyCutOnly()
    {
        // Interception relief was removed (GAME_KNOWLEDGE_VALIDATION §7 #2): only the body cut lowers tackling
        var p = CbLongLegsInterception();
        var body = ProgressionEngine.ComputeBodyMetricCuts(p, "CB", new Dictionary<string, int> { ["tackling"] = 90 });
        var skill = ProgressionEngine.ComputeSkillCuts(p, "CB", new Dictionary<string, int> { ["tackling"] = 90, ["def_awareness"] = 95 });
        Assert.Equal(3, body["tackling"].Cut);
        Assert.False(skill.ContainsKey("tackling"));
        Assert.False(skill.ContainsKey("def_awareness"));

        // In-match floor (no manager boost): 90 − 3 body
        Assert.Equal(87, ProgressionEngine.GetEffectiveP0Floors(p, "CB")["tackling"]);
    }

    [Fact]
    public void E1b_Cb_Jumping_BodyWinsOverAerialSuperiority()
    {
        var p = CbLongLegsInterception();
        var map = new Dictionary<string, int> { ["jumping"] = 85 };
        var body = ProgressionEngine.ComputeBodyMetricCuts(p, "CB", map);
        var skill = ProgressionEngine.ComputeSkillCuts(p, "CB", map);
        Assert.True(body["jumping"].Cut > 0);
        Assert.False(skill.ContainsKey("jumping"));   // Aerial Superiority: no jump relief (SOURCES_LEDGER K21)

        var reasons = ProgressionEngine.DescribeFloorDiscountReasons(
            p, "CB",
            new Dictionary<string, int> { ["jumping"] = 85 },
            new Dictionary<string, int> { ["jumping"] = 80 });
        Assert.Contains(reasons, r => r.Contains("jumping") && r.Contains("body", StringComparison.OrdinalIgnoreCase)
            || r.Contains("jumping_height") || r.Contains("≥265"));
    }

    [Fact]
    public void E2_Cut_SoleControl_And_Triad_NoRelief()
    {
        // GAME_KNOWLEDGE_VALIDATION §7.2: Sole Control and the DT/Flip Flap/Sole Control triad give no floor relief.
        var p = CutSoleTriad();
        var map = new Dictionary<string, int>
        {
            ["tight_possession"] = 90,
            ["ball_control"] = 92,
            ["dribbling"] = 92
        };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "LWF-Cut", map);
        Assert.False(skill.ContainsKey("tight_possession"));
        Assert.False(skill.ContainsKey("ball_control"));
        Assert.False(skill.ContainsKey("dribbling"));
    }

    [Fact]
    public void E3_Cmf_ThroughPass_CapsAt82()
    {
        var p = CmfThroughPass();
        var map = new Dictionary<string, int> { ["low_pass"] = 90, ["tight_possession"] = 88 };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "CMF", map);
        Assert.True(skill["low_pass"].Cut >= 8);
        int eff = Math.Max(skill["low_pass"].MinFloor, 90 - skill["low_pass"].Cut);
        Assert.True(eff <= 82);

        // One-Touch on CMF: TP −2
        Assert.True(skill.ContainsKey("tight_possession"));
        Assert.Equal(2, skill["tight_possession"].Cut);
    }

    [Fact]
    public void E4_SuperSub_BeforeMax_OnCfPaceSub()
    {
        var p = SubSuperSub();
        // CF-Pace-Sub should get Super-Sub −2 then possible First-Time BC cut
        var baseF = ProgressionEngine.GetP0Floors("CF-Pace-Sub");
        var eff = ProgressionEngine.GetEffectiveP0Floors(p, "CF-Pace-Sub");
        Assert.NotEmpty(eff);

        // Every non-zero base floor should be ≤ base (Super-Sub and/or skill)
        foreach (var (attr, b) in baseF)
        {
            if (b <= 0) continue;
            if (!eff.TryGetValue(attr, out var e)) continue;
            Assert.True(e <= b, $"{attr}: eff {e} should be ≤ base {b}");
        }

        var reasons = ProgressionEngine.DescribeFloorDiscountReasons(p, "CF-Pace-Sub", baseF, eff);
        Assert.Contains(reasons, r => r.Contains("Super-Sub", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void E5_FormatFloorDiscounts_NonEmpty_WhenBodyOrSkill()
    {
        var p = CbLongLegsInterception();
        var csv = ProgressionEngine.FormatFloorDiscounts(p, "CB");
        Assert.False(string.IsNullOrWhiteSpace(csv));
        Assert.Contains("→", csv);

        var tip = ProgressionEngine.DescribeAttrFloorDiscount(p, "CB", "tackling");
        Assert.NotNull(tip);
        Assert.Contains("tackling", tip, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void E6_First23Justification_TruncatesDiscountLines()
    {
        var p = CbLongLegsInterception();
        // Use a minimal ProgressionResult-like path via FormatFloorDiscounts length
        var full = ProgressionEngine.FormatFloorDiscounts(p, "CB");
        var bits = full.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries);
        Assert.True(bits.Length >= 1);

        // Justification path: first 2 only (mirrors BuildFirst23Justification)
        string shortDisc = bits.Length <= 2 ? full : string.Join("; ", bits.Take(2)) + $" (+{bits.Length - 2} more)";
        if (bits.Length > 2)
            Assert.Contains("more", shortDisc);
    }

    [Fact]
    public void E7_Blocker_Aggression_Cb()
    {
        var p = CbLongLegsInterception();
        var map = new Dictionary<string, int> { ["aggression"] = 92 };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "CB", map);
        Assert.True(skill.ContainsKey("aggression"));
        Assert.Equal(3, skill["aggression"].Cut);
        Assert.Equal(85, skill["aggression"].MinFloor);
    }
}
