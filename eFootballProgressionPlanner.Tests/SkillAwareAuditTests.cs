using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Verification audit for skill-aware P0 floors and diagnostic flags.</summary>
public class SkillAwareAuditTests
{
    private readonly ProgressionEngine _engine = new();
    private readonly ITestOutputHelper _out;
    public SkillAwareAuditTests(ITestOutputHelper output) => _out = output;

    static Player Make(string name, Action<Player> tweak)
    {
        var p = new Player
        {
            Name = name,
            PlayerId = name,
            Height = 180,
            ProgressionPoints = 10,
            Skills = new List<string>(),
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        };
        foreach (var members in ProgressionEngine.Categories.Values)
            foreach (var a in members)
                p.Attributes[a] = 85;
        tweak(p);
        return p;
    }

    [Fact]
    public void Pipeline_EffectiveFloors_Before_PhaseA_And_Flags_After_Polish()
    {
        var p = Make("Pipe", pl =>
        {
            pl.Skills.Add("Super-Sub");
            pl.Skills.Add("Double Touch");
            pl.Skills.Add("Sole Control");
            // high stats so allocate still runs all phases
            foreach (var members in ProgressionEngine.Categories.Values)
                foreach (var a in members)
                    pl.Attributes[a] = 90;
            pl.Attributes["finishing"] = 88;
            pl.Attributes["acceleration"] = 88;
        });
        var r = _engine.Allocate(p, "CF-Sub", 8);
        var log = r.AllocationLog;
        _out.WriteLine(string.Join("\n", log));

        int iFloors = log.FindIndex(l => l.Contains("Effective P0 Floors (pre-Phase A)"));
        int iPolish = log.FindIndex(l => l.Contains("Polish remaining"));
        int iFlag = log.FindIndex(l => l.StartsWith("Notice:") || l.StartsWith("Warning:"));

        Assert.True(iFloors >= 0, "Effective floors must be logged before Phase A");
        // Flags appended after allocation completes (after polish section if present)
        Assert.True(iFlag >= 0, "Skill diagnostic flags must appear in log");
        if (iPolish >= 0)
            Assert.True(iFlag > iPolish, "Flags must appear after Phase B Polish section");
        Assert.True(iFlag > iFloors, "Flags must appear after floor setup");
    }

    [Fact]
    public void Test1_SuperSub_CfPaceSub_Floors_FinishingAndAccel_Minus1()
    {
        // Super-Sub now lowers every floor by 1 (PROGRESSION_RULES_REFERENCE §4); "CF-Sub" was retired for CF-Pace-Sub
        var p = Make("SuperSubCF", pl => pl.Skills.Add("Super-Sub"));
        var baseF = ProgressionEngine.GetP0Floors("CF-Pace-Sub");
        var eff = ProgressionEngine.GetEffectiveP0Floors(p, "CF-Pace-Sub");

        _out.WriteLine($"Base finishing={baseF["finishing"]} accel={baseF["acceleration"]}");
        _out.WriteLine($"Eff  finishing={eff["finishing"]} accel={eff["acceleration"]}");

        Assert.Equal(90, baseF["finishing"]);
        Assert.Equal(89, eff["finishing"]);
        Assert.Equal(baseF["acceleration"] - 1, eff["acceleration"]);

        // Allocation log must show the reduced in-match floor
        foreach (var members in ProgressionEngine.Categories.Values)
            foreach (var a in members)
                p.Attributes[a] = 88;
        var r = _engine.Allocate(p, "CF-Pace-Sub", 5);
        _out.WriteLine(string.Join("\n", r.AllocationLog.Take(12)));
        Assert.Contains(r.AllocationLog, l => l.Contains("T[finishing]=") && l.Contains("base 90→eff 89"));
        Assert.Contains(r.AllocationLog, l => l.Contains("T[acceleration]=")
            && l.Contains($"base {baseF["acceleration"]}→eff {eff["acceleration"]}"));
    }

    [Fact]
    public void Test2_PinpointCrossing_Discount_And_MinFloor80()
    {
        // "AMF-Imp" and "DMFv2" were retired (PROGRESSION_RULES_REFERENCE §9 #5); same rule on current roles
        var p = Make("Pinpoint", pl => pl.Skills.Add("Pinpoint Crossing"));

        // Setup A: AMF-Pass lofted_pass base 88 → 84
        var baseA = ProgressionEngine.GetP0Floors("AMF-Pass");
        var effA = ProgressionEngine.GetEffectiveP0Floors(p, "AMF-Pass");
        _out.WriteLine($"AMF-Pass lofted base={baseA["lofted_pass"]} eff={effA["lofted_pass"]}");
        Assert.Equal(88, baseA["lofted_pass"]);
        Assert.Equal(84, effA["lofted_pass"]);

        // Setup B: LMF-Drib lofted_pass base 82 → clamp to 80 (not 78)
        var baseB = ProgressionEngine.GetP0Floors("LMF-Drib");
        var effB = ProgressionEngine.GetEffectiveP0Floors(p, "LMF-Drib");
        _out.WriteLine($"LMF-Drib lofted base={baseB["lofted_pass"]} eff={effB["lofted_pass"]}");
        Assert.Equal(82, baseB["lofted_pass"]);
        Assert.Equal(80, effB["lofted_pass"]);
    }

    [Fact]
    public void Test3_SpecialDoubleTouch_Notice_MissingFlipFlap()
    {
        var p = Make("SDT", pl =>
        {
            pl.Skills.Add("Double Touch");
            pl.Skills.Add("Sole Control");
        });
        var flags = ProgressionEngine.ScanSkillDiagnostics(p, "LWF");
        _out.WriteLine(string.Join(" || ", flags));
        Assert.Contains(flags, f =>
            f == "Notice: 1 Skill Away from Special Double Touch (Missing: Flip Flap)");

        var r = _engine.Allocate(p, "LWF", 3);
        Assert.Contains(r.SkillFlags, f => f.Contains("Flip Flap"));
        Assert.Contains(r.AllocationLog, l => l.Contains("Flip Flap"));
    }

    [Fact]
    public void Test4_CoreSkill_Warning_CB_MissingInterception()
    {
        var p = Make("NoIntercept", pl =>
        {
            pl.Skills.Add("Blocker"); // has one core, missing Interception
            pl.Attributes["def_awareness"] = 92;
            pl.Attributes["tackling"] = 92;
            pl.Attributes["physical_contact"] = 90;
        });
        var flags = ProgressionEngine.ScanSkillDiagnostics(p, "CB");
        _out.WriteLine(string.Join(" || ", flags));
        Assert.Contains(flags, f =>
            f == "Warning: Missing Core Skill (Interception) — Recommend Skill Token");

        var r = _engine.Allocate(p, "CB", 5);
        Assert.Contains(r.SkillFlags, f => f.Contains("Interception") && f.Contains("Skill Token"));
        Assert.Contains(r.AllocationLog, l => l.Contains("Missing Core Skill (Interception)"));
    }
}
