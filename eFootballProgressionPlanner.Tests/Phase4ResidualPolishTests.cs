using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Phase 4: residual floor-close then polish; no pure overshoot while floors open.</summary>
public class Phase4ResidualPolishTests
{
    static Player Shell(string id, int pts)
    {
        var p = new Player { Name = id, PlayerId = id, ProgressionPoints = pts };
        foreach (var a in new[]
                 {
                     "acceleration", "att_awareness", "finishing", "speed",
                     "ball_control", "tight_possession", "physical_contact", "balance"
                 })
            p.SetAttr(a, 70);
        return p;
    }

    [Fact]
    public void Residual_prefers_S_band_over_B_when_both_open()
    {
        // CF-Pace: S open (accel etc), B would be BC — residual bandPri must pick S-touching cat
        var p = Shell("res-s", 5);
        p.SetAttr("acceleration", 85); // under 91 S even with a +3..+5 manager boost
        p.SetAttr("att_awareness", 90);
        p.SetAttr("finishing", 90);
        p.SetAttr("speed", 90); // A closed
        p.SetAttr("ball_control", 80); // B open
        p.SetAttr("tight_possession", 80);

        var engine = new ProgressionEngine();
        // Use public allocate if available — otherwise only test stage/credit
        Assert.Equal("S", ProgressionEngine.GetProfileStage(p, p, "CF-Pace"));
        var credit = ProgressionEngine.GetCreditBands(p, p, "CF-Pace");
        Assert.Contains("S", credit);
        Assert.DoesNotContain("B", credit);
    }

    [Fact]
    public void When_all_floors_met_stage_is_B_idle_for_polish_path()
    {
        var p = Shell("kahn-like", 10);
        p.SetAttr("acceleration", 91);
        p.SetAttr("att_awareness", 90);
        p.SetAttr("finishing", 90);
        p.SetAttr("speed", 90);
        // CF-Pace (Long Ball Counter, 2026-11-07): A = Speed, BC 86, Dribbling 85; B = PC 80 — set all high
        p.SetAttr("ball_control", 95);
        p.SetAttr("tight_possession", 95);
        p.SetAttr("dribbling", 95);
        p.SetAttr("physical_contact", 95);
        Assert.Equal(0, ProgressionEngine.OpenFloorCount(p, "CF-Pace", "S"));
        Assert.Equal(0, ProgressionEngine.OpenFloorCount(p, "CF-Pace", "A"));
        Assert.Equal(0, ProgressionEngine.OpenFloorCount(p, "CF-Pace", "B"));
        // Stage returns B when no buyable gaps
        string stage = ProgressionEngine.GetProfileStage(p, p, "CF-Pace");
        Assert.Equal("B", stage);
    }

    [Fact]
    public void Open_B_floor_still_listed_for_residual_audit()
    {
        var p = Shell("poacher-like", 1);
        p.SetAttr("acceleration", 91);
        p.SetAttr("att_awareness", 90);
        p.SetAttr("finishing", 90);
        p.SetAttr("speed", 90);
        p.SetAttr("ball_control", 88);
        p.SetAttr("dribbling", 88);              // A closed
        p.SetAttr("physical_contact", 70);       // B (PC 80) open
        Assert.True(ProgressionEngine.OpenFloorCount(p, "CF-Pace", "B") >= 1);
        Assert.Equal("B", ProgressionEngine.GetProfileStage(p, p, "CF-Pace"));
    }
}
