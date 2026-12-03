using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

public class SkillAwareP0Tests
{
    private readonly ITestOutputHelper _out;
    public SkillAwareP0Tests(ITestOutputHelper output) => _out = output;

    static Player P(string name, Action<Player> t)
    {
        var p = new Player
        {
            Name = name,
            Skills = new List<string>(),
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 70;
        t(p);
        return p;
    }

    [Fact]
    public void SkillDiscounts_Pinpoint_Through_OutsideCurler()
    {
        var p = P("Skills", pl =>
        {
            pl.Skills.AddRange(new[] { "Pinpoint Crossing", "Through Passing", "Outside Curler" });
        });
        // Ungated rules (SkillRuleCatalog.UngatedTargets): Pinpoint −4 lofted (min 80). Through Passing and
        // Outside Curler give no relief since 2026-11-29 (SOURCES_LEDGER K12, K19). DMF-Pass/LWF were retired names.
        Assert.Equal(85, ProgressionEngine.GetP0Floors("CMF")["lofted_pass"]);
        Assert.Equal(81, ProgressionEngine.GetEffectiveP0Floors(p, "CMF")["lofted_pass"]);
        Assert.Equal(85, ProgressionEngine.GetP0Floors("CMF")["low_pass"]);
        Assert.Equal(85, ProgressionEngine.GetEffectiveP0Floors(p, "CMF")["low_pass"]);
        Assert.Equal(85, ProgressionEngine.GetP0Floors("LWF-Cut")["curl"]);
        Assert.Equal(85, ProgressionEngine.GetEffectiveP0Floors(p, "LWF-Cut")["curl"]);
        Assert.Equal(ProgressionEngine.GetP0Floors("LMF-Drib")["low_pass"],
            ProgressionEngine.GetEffectiveP0Floors(p, "LMF-Drib")["low_pass"]);

        // Crossing roles get no Pinpoint relief (PinpointCrossingCross)
        Assert.Equal(90, ProgressionEngine.GetEffectiveP0Floors(p, "LWF-Cross")["lofted_pass"]);
    }

    [Fact]
    public void SkillFlags_DoubleTouchNearMiss_And_CoreMissing()
    {
        var p = P("Almost", pl =>
        {
            pl.Skills.Add("Double Touch");
            pl.Skills.Add("Sole Control");
            // missing Flip Flap + First-time Shot
        });
        // "CF-Pchr" is a retired name (PROGRESSION_RULES_REFERENCE §9 #5); CF-Pace is the current pace striker
        var flags = ProgressionEngine.ScanSkillDiagnostics(p, "CF-Pace");
        _out.WriteLine(string.Join(" || ", flags));

        Assert.Contains(flags, f => f.Contains("Special Double Touch") && f.Contains("Flip Flap"));
        Assert.Contains(flags, f => f.Contains("Missing Core Skill") && f.Contains("First-time Shot"));
    }

    [Fact]
    public void Allocate_AttachesSkillFlags_ToResult()
    {
        var engine = new ProgressionEngine();
        var p = P("Flagged", pl =>
        {
            pl.Skills.Add("Double Touch");
            pl.Skills.Add("Flip Flap");
            pl.ProgressionPoints = 5;
            foreach (var m in ProgressionEngine.Categories.Values)
                foreach (var a in m) pl.Attributes[a] = 90;
        });
        var r = engine.Allocate(p, "CB", 5);
        _out.WriteLine(string.Join(" || ", r.SkillFlags));
        Assert.NotEmpty(r.SkillFlags);
        Assert.Contains(r.SkillFlags, f => f.Contains("Sole Control") || f.Contains("Interception") || f.Contains("Blocker"));
        Assert.Contains(r.AllocationLog, l => l.Contains("Warning:") || l.Contains("Notice:"));
    }
}
