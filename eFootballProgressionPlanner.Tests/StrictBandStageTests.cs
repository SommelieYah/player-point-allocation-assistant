using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Phase 1–3: strict S then A then B floor closure (no % stage gate).</summary>
public class StrictBandStageTests
{
    static Player MakeCfPaceShell()
    {
        var p = new Player
        {
            Name = "Strict Test",
            PlayerId = "strict-1",
            ProgressionPoints = 40,
        };
        p.SetAttr("acceleration", 70);
        p.SetAttr("att_awareness", 70);
        p.SetAttr("finishing", 70);
        p.SetAttr("speed", 70);
        p.SetAttr("ball_control", 70);
        p.SetAttr("tight_possession", 70);
        return p;
    }

    [Fact]
    public void Stage_is_S_while_buyable_S_floors_remain()
    {
        var p = MakeCfPaceShell();
        string stage = ProgressionEngine.GetProfileStage(p, p, "CF-Pace");
        Assert.Equal("S", stage);
        var credit = ProgressionEngine.GetCreditBands(p, p, "CF-Pace");
        Assert.Contains("S", credit);
        Assert.DoesNotContain("A", credit);
        Assert.DoesNotContain("B", credit);
    }

    [Fact]
    public void Stage_A_only_after_S_floors_closed()
    {
        var p = MakeCfPaceShell();
        p.SetAttr("acceleration", 91);
        p.SetAttr("att_awareness", 90);
        p.SetAttr("finishing", 90);
        p.SetAttr("speed", 90);            // S since 2026-11-25
        p.SetAttr("ball_control", 70);     // A open
        string stage = ProgressionEngine.GetProfileStage(p, p, "CF-Pace");
        Assert.Equal("A", stage);
        var credit = ProgressionEngine.GetCreditBands(p, p, "CF-Pace");
        Assert.Contains("A", credit);
        Assert.DoesNotContain("S", credit);
        Assert.DoesNotContain("B", credit);
    }

    [Fact]
    public void Stage_B_only_after_A_floors_closed()
    {
        var p = MakeCfPaceShell();
        p.SetAttr("acceleration", 91);
        p.SetAttr("att_awareness", 90);
        p.SetAttr("finishing", 90);
        p.SetAttr("speed", 90);
        // CF-Pace S: awareness, finishing, acceleration, speed 90 (speed A → S 2026-11-25);
        // A: Ball Control 86, Dribbling 85 — closed; B (PC 80) open
        p.SetAttr("ball_control", 88);
        p.SetAttr("dribbling", 88);
        p.SetAttr("physical_contact", 70);
        p.SetAttr("tight_possession", 70);
        string stage = ProgressionEngine.GetProfileStage(p, p, "CF-Pace");
        Assert.Equal("B", stage);
        var credit = ProgressionEngine.GetCreditBands(p, p, "CF-Pace");
        Assert.Contains("B", credit);
        Assert.DoesNotContain("S", credit);
        Assert.DoesNotContain("A", credit);
    }

    [Fact]
    public void StageSCategoryBias_is_neutral()
    {
        var p = MakeCfPaceShell();
        double b = ProgressionEngine.StageSCategoryBias(p, "CF-Pace", "Dexterity");
        Assert.Equal(1.0, b);
    }

    [Fact]
    public void OpenFloorCount_tracks_S()
    {
        var p = MakeCfPaceShell();
        int n = ProgressionEngine.OpenFloorCount(p, "CF-Pace", "S");
        Assert.True(n >= 1);
        p.SetAttr("acceleration", 91);
        p.SetAttr("att_awareness", 90);
        p.SetAttr("finishing", 90);
        Assert.Equal(1, ProgressionEngine.OpenFloorCount(p, "CF-Pace", "S"));   // speed still open
        p.SetAttr("speed", 90);
        Assert.Equal(0, ProgressionEngine.OpenFloorCount(p, "CF-Pace", "S"));
    }

    [Fact]
    public void CategoryProfileGapClosed_S_stage_ignores_A_floors()
    {
        var p = MakeCfPaceShell();
        // Only S open — Dexterity should get positive closed for accel/awareness
        double closed = ProgressionEngine.CategoryProfileGapClosed(p, "CF-Pace", "Dexterity", p);
        Assert.True(closed > 0, "Dexterity should close S floors");
        // Dribbling only helps Ball Control / Dribbling (A) — should be 0 while stage is S
        double drib = ProgressionEngine.CategoryProfileGapClosed(p, "CF-Pace", "Dribbling", p);
        Assert.True(drib <= 1e-12, "Dribbling must not earn yield for A-band floors during strict S");
    }
}
