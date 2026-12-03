using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Phase 6: strict S→A→B allocate integration checks.</summary>
public class Phase6StrictAllocateTests
{
    static Player CfPaceBase()
    {
        var p = new Player
        {
            Name = "Phase6 CF",
            PlayerId = "p6-cf",
            ProgressionPoints = 50,
        };
        p.SetAttr("acceleration", 80);
        p.SetAttr("att_awareness", 80);
        p.SetAttr("finishing", 80);
        p.SetAttr("speed", 80);
        p.SetAttr("ball_control", 75);
        p.SetAttr("tight_possession", 75);
        p.SetAttr("balance", 70);
        p.SetAttr("physical_contact", 70);
        p.SetAttr("kicking_power", 70);
        p.SetAttr("dribbling", 70);
        return p;
    }

    static bool LogHasAFloorBuyWhileSOpen(IReadOnlyList<string> log)
    {
        // Heuristic: after a Stage → S line and before Stage → A, no floors [...] containing [A]
        bool inS = false;
        foreach (var line in log)
        {
            if (line.Contains("Stage → S", StringComparison.Ordinal))
                inS = true;
            if (line.Contains("Stage → A", StringComparison.Ordinal))
                inS = false;
            if (!inS) continue;
            // Buy lines during S should not list only-A floors as the motive; [A] in floors means A credit
            if (line.Contains("+1", StringComparison.Ordinal) && line.Contains("[A]", StringComparison.Ordinal)
                && !line.Contains("[S]", StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    [Fact]
    public void Allocate_CF_Pace_no_A_only_buys_during_stage_S()
    {
        var p = CfPaceBase();
        var engine = new ProgressionEngine();
        var r = engine.Allocate(p, "CF-Pace");
        Assert.False(LogHasAFloorBuyWhileSOpen(r.AllocationLog),
            "Must not close A-only floors while Stage S is active:\n" +
            string.Join("\n", r.AllocationLog.Where(l => l.Contains("Stage") || l.Contains("+1")).Take(40)));
    }

    [Fact]
    public void Allocate_closes_S_before_stage_A_appears()
    {
        var p = CfPaceBase();
        p.ProgressionPoints = 80;
        var engine = new ProgressionEngine();
        var r = engine.Allocate(p, "CF-Pace");
        var logs = r.AllocationLog;
        int idxA = logs.FindIndex(l => l.Contains("Stage → A", StringComparison.Ordinal));
        if (idxA < 0)
            return; // never reached A (budget) — ok
        // Immediately at Stage → A, open S should be 0 in the stage line
        Assert.Contains("open S=0", logs[idxA], StringComparison.Ordinal);
    }

    [Fact]
    public void Shared_Dexterity_can_run_in_S_for_accel_and_awareness()
    {
        var p = CfPaceBase();
        p.ProgressionPoints = 30;
        var engine = new ProgressionEngine();
        var r = engine.Allocate(p, "CF-Pace");
        bool dexInS = false;
        bool inS = false;
        foreach (var line in r.AllocationLog)
        {
            if (line.Contains("Stage → S", StringComparison.Ordinal)) inS = true;
            if (line.Contains("Stage → A", StringComparison.Ordinal)) inS = false;
            if (inS && line.Contains("Dexterity +1", StringComparison.Ordinal))
                dexInS = true;
        }
        Assert.True(dexInS || r.LevelsGained.GetValueOrDefault("Dexterity") > 0);
    }

    [Fact]
    public void Summary_checkmark_only_when_floors_fully_met()
    {
        var p = CfPaceBase();
        p.ProgressionPoints = 5; // will not finish S
        var engine = new ProgressionEngine();
        var r = engine.Allocate(p, "CF-Pace");
        var bandS = r.AllocationLog.FirstOrDefault(l => l.Contains("Band S:", StringComparison.Ordinal));
        Assert.NotNull(bandS);
        // With incomplete S, must not show complete check for floors
        if (ProgressionEngine.OpenFloorCount(r.Trained, "CF-Pace", "S") > 0)
            Assert.DoesNotContain("✓ — complete", bandS);
    }

    [Fact]
    public void Stage_lines_include_strict_and_floor_counts()
    {
        var p = CfPaceBase();
        var engine = new ProgressionEngine();
        var r = engine.Allocate(p, "CF-Pace");
        var stage = r.AllocationLog.FirstOrDefault(l => l.Contains("Stage →", StringComparison.Ordinal));
        Assert.NotNull(stage);
        Assert.Contains("strict", stage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("closed", stage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("open S=", stage, StringComparison.Ordinal);
    }

    [Fact]
    public void Dribbling_yield_zero_during_strict_S_for_CF_Pace()
    {
        var p = CfPaceBase();
        // Ball Control and Dribbling are A-band for CF-Pace: Dribbling must not earn profile yield in stage S.
        // (Speed moved A → S on 2026-11-25, so LBS now does earn S yield.)
        double drib = ProgressionEngine.CategoryProfileGapClosed(p, "CF-Pace", "Dribbling", p);
        Assert.True(drib <= 1e-12);
        Assert.True(ProgressionEngine.CategoryProfileGapClosed(p, "CF-Pace", "LBS", p) > 0);
        Assert.Equal("S", ProgressionEngine.GetProfileStage(p, p, "CF-Pace"));
    }
}
