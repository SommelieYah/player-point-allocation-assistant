using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// DMF-Launch-Sub: the current impact/passing DMF sub role. "DMF-Imp" and "DMF-Pass" were retired
/// (PROGRESSION_RULES_REFERENCE §9 #5), and stamina is never weighted or a floor (§1).
/// </summary>
public class DmfLaunchSubTests
{
    [Fact]
    public void DmfLaunchSub_InShortlist_AndStaminaWeightZero()
    {
        Assert.Contains("DMF-Launch-Sub", ProgressionEngine.ShortlistMethodologies);
        Assert.Contains("DMF-Launch-Sub", ProgressionEngine.AllMethodologies);
        Assert.True(ProgressionEngine.IsSubMethodology("DMF-Launch-Sub"));
        Assert.Equal("DMF", ProgressionEngine.AffinityKey("DMF-Launch-Sub"));

        var w = ProgressionEngine.GetWeights("DMF-Launch-Sub");
        Assert.Equal(0, w.GetValueOrDefault("stamina"));
        Assert.True(w.GetValueOrDefault("lofted_pass") > 0);

        var p0 = ProgressionEngine.GetP0Floors("DMF-Launch-Sub");
        Assert.Equal(90, p0["lofted_pass"]);
        Assert.False(p0.ContainsKey("stamina"));
    }

    [Fact]
    public void DmfLaunchSub_Allocate_IsSubBuild()
    {
        var p = new Player
        {
            PlayerId = "dmf1",
            Name = "Test DMF",
            Height = 182,
            ProgressionPoints = 20,
            Skills = new List<string> { "Interception", "Blocker" },
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            Affinities = new Dictionary<string, string> { ["DMF"] = "N" }
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 80;
        p.Attributes["lofted_pass"] = 70;
        p.Attributes["low_pass"] = 70;
        p.Attributes["stamina"] = 70;

        var eng = new ProgressionEngine();
        var r = eng.Allocate(p, "DMF-Launch-Sub", 20);
        Assert.True(r.IsSubBuild);
        // LBS may still be bought for speed/KP; incidental stamina is fine
        Assert.True(r.ScoreAfter > 0);
    }
}
