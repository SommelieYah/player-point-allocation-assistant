using System;
using System.Collections.Generic;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class PhaseB2SkillOverrideTests
{
    [Fact]
    public void SuperSub_LowersEveryFloorByOne()
    {
        // SOURCES_LEDGER K1 (eF2027): Super-sub = +1 to every stat except stamina from the second half.
        var p = new Player
        {
            Name = "Sub",
            PlayerId = "b2-sub",
            Skills = new List<string> { "Super-sub" } // dataset hyphen form
        };
        var plain = new Player { Name = "Plain", PlayerId = "b2-plain", Skills = new List<string>() };
        var baseF = ProgressionEngine.GetP0Floors("CF-Pace-Sub");
        var eff = ProgressionEngine.GetEffectiveP0Floors(p, "CF-Pace-Sub");
        var without = ProgressionEngine.GetEffectiveP0Floors(plain, "CF-Pace-Sub");
        foreach (var (attr, e) in eff)
            Assert.True(e < without[attr], attr);
        var reasons = ProgressionEngine.DescribeFloorDiscountReasons(p, "CF-Pace-Sub", baseF, eff);
        Assert.Contains(reasons, r => r.Contains("Super-Sub") && r.Contains("+1"));
    }

    [Fact]
    public void Gamesmanship_NoRelief()
    {
        // SOURCES_LEDGER K4 (eF2027): wider trip distance on tackles; no stat change.
        var p = new Player { Name = "Gm", PlayerId = "b2-gm", Skills = new List<string> { "Gamesmanship" } };
        var map = new Dictionary<string, int> { ["physical_contact"] = 85 };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "LWF-Cut", map);
        Assert.False(skill.ContainsKey("physical_contact"));
    }

    [Fact]
    public void EdgedCrossing_CapsLofted()
    {
        var p = new Player { Name = "Test Full-back", PlayerId = "b2-ec", Skills = new List<string> { "Edged Crossing" } };
        var map = new Dictionary<string, int> { ["lofted_pass"] = 90, ["curl"] = 85 };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "RB-Def", map);
        Assert.True(skill.ContainsKey("lofted_pass"));
        int eff = Math.Max(skill["lofted_pass"].MinFloor, 90 - skill["lofted_pass"].Cut);
        Assert.True(eff <= 85);
        Assert.Equal(3, skill["curl"].Cut);
    }

    [Fact]
    public void TrackBack_OnlyOnForwards()
    {
        var p = new Player { Name = "Test Striker", PlayerId = "b2-tb", Skills = new List<string> { "Track Back" } };
        var map = new Dictionary<string, int> { ["def_engagement"] = 80 };
        var cf = ProgressionEngine.ComputeSkillCuts(p, "CF-Pace", map);
        Assert.True(cf.ContainsKey("def_engagement"));
        Assert.Equal(5, cf["def_engagement"].Cut);

        var cb = ProgressionEngine.ComputeSkillCuts(p, "CB", map);
        Assert.False(cb.ContainsKey("def_engagement"));
    }

    [Fact]
    public void Willpower_FinishingNotStamina()
    {
        // GAME_KNOWLEDGE_VALIDATION §7.6: Willpower ramps Finishing/KP (+1 per shot, up to +8) → finishing −3, min 80.
        var p = new Player { Name = "Test Forward", PlayerId = "b2-wp", Skills = new List<string> { "Willpower" } };
        var map = new Dictionary<string, int> { ["stamina"] = 85, ["finishing"] = 90 };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "CF-Pace", map);
        Assert.False(skill.ContainsKey("stamina"));
        Assert.Equal(3, skill["finishing"].Cut);
        Assert.Equal(80, skill["finishing"].MinFloor);

        // Sub role: no Willpower stamina cut (subs handled separately)
        var sub = ProgressionEngine.ComputeSkillCuts(p, "CF-Pace-Sub", map);
        Assert.False(sub.ContainsKey("stamina"));
    }

    [Fact]
    public void PhenomenalPass_NoBalanceRelief()
    {
        // SOURCES_LEDGER K10 (eF2027): +6 passing on awkward-body passes only; no Balance effect.
        var p = new Player { Name = "KDB", PlayerId = "b2-pp", Skills = new List<string> { "Phenomenal Pass" } };
        var map = new Dictionary<string, int> { ["balance"] = 88 };
        var skill = ProgressionEngine.ComputeSkillCuts(p, "AMF", map);
        Assert.False(skill.ContainsKey("balance"));
    }

    [Fact]
    public void HasSkill_NormalizesHyphenDatasetForms()
    {
        var p = new Player
        {
            Name = "Hyphen",
            PlayerId = "b2-hy",
            Skills = new List<string> { "First-time Shot", "Long-range Shooting", "One-touch Pass" }
        };
        var map = new Dictionary<string, int>
        {
            ["ball_control"] = 92,
            ["finishing"] = 90,
            ["tight_possession"] = 88
        };
        // AMF family gets Long-Range; CMF gets One-Touch. (First-time Shot gives no relief since eF2027.)
        var pace = ProgressionEngine.ComputeSkillCuts(p, "CF-Pace", map);
        Assert.False(pace.ContainsKey("ball_control"));

        var amf = ProgressionEngine.ComputeSkillCuts(p, "AMF", map);
        Assert.True(amf.ContainsKey("finishing"));

        var cmf = ProgressionEngine.ComputeSkillCuts(p, "CMF", map);
        Assert.True(cmf.ContainsKey("tight_possession"));
    }
}
