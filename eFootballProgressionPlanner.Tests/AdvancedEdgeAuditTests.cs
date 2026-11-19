using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Verification audit: pipeline order (floors first, flags last) and Inverted Winger.
/// </summary>
public class AdvancedEdgeAuditTests
{
    private readonly ProgressionEngine _engine = new();
    private readonly ITestOutputHelper _out;
    public AdvancedEdgeAuditTests(ITestOutputHelper output) => _out = output;

    static Player Make(Action<Player> t)
    {
        var p = new Player
        {
            Name = "Audit",
            Skills = new List<string>(),
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            StrongFoot = "Right",
            WfAccuracy = "Medium"
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 88;
        t(p);
        return p;
    }

    [Fact]
    public void Pipeline_Offsets_Before_PhaseA_Flags_After_Polish()
    {
        var p = Make(pl =>
        {
            // Skill relief (Fighting Spirit, Aerial Superiority) was removed (GAME_KNOWLEDGE_VALIDATION §7);
            // a long-legged CB still gets a body cut on tackling, logged in the pre-Phase A floor block.
            pl.LegCoverageRadius = 185;
            pl.StrongFoot = "Left";
            pl.WfAccuracy = "Low";
        });
        var r = _engine.Allocate(p, "CB", 6);
        var log = r.AllocationLog;
        _out.WriteLine(string.Join("\n", log));

        int iFloors = log.FindIndex(l => l.Contains("Effective P0 Floors (pre-Phase A)"));
        int iPolish = log.FindIndex(l => l.Contains("Polish budget"));
        int iFlag = log.FindIndex(l => l.StartsWith("Warning:") || l.StartsWith("Notice:"));

        Assert.True(iFloors >= 0, "pre-Phase A floor block required");
        Assert.Contains(log, l => l.Contains("T[tackling]=") && l.Contains("base 90→eff 87"));
        Assert.True(iFlag >= 0, "diagnostic flags required");
        if (iPolish >= 0)
            Assert.True(iFlag > iPolish, "flags must come after Polish");
    }

    [Fact]
    public void Test4_InvertedWinger_Flag_And_OutsideCurler_Suppresses()
    {
        var a = Make(pl =>
        {
            pl.StrongFoot = "Left";
            pl.WfAccuracy = "Medium";
        });
        var flagsA = ProgressionEngine.ScanSkillDiagnostics(a, "RWF");
        _out.WriteLine("Setup A: " + string.Join(" || ", flagsA));
        Assert.Contains(flagsA, f =>
            f.Contains("Inverted winger") && f.Contains("Outside Curler"));

        var b = Make(pl =>
        {
            pl.StrongFoot = "Left";
            pl.WfAccuracy = "Medium";
            pl.Skills.Add("Outside Curler");
        });
        var flagsB = ProgressionEngine.ScanSkillDiagnostics(b, "RWF");
        _out.WriteLine("Setup B: " + string.Join(" || ", flagsB));
        Assert.DoesNotContain(flagsB, f => f.Contains("Inverted winger"));
    }
}
