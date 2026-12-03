using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class Priority123FloorTests
{
    [Fact]
    public void P1_CMF_S_is_DA_and_tackling_not_engagement()
    {
        var s = ProgressionEngine.GetPriorityFloors("CMF", "S");
        Assert.Equal(88, s["def_awareness"]);
        Assert.Equal(85, s["tackling"]);
        Assert.False(s.ContainsKey("def_engagement"));
        Assert.False(s.ContainsKey("aggression"));
    }

    [Fact]
    public void P2_Off_FB_B_has_no_DA()
    {
        var b = ProgressionEngine.GetPriorityFloors("LB-Off", "B");
        Assert.Equal(86, b["tight_possession"]);
        Assert.False(b.ContainsKey("def_awareness"));
        Assert.False(ProgressionEngine.GetPriorityFloors("RB-Off-Sub", "B").ContainsKey("def_awareness"));
    }

    [Fact]
    public void P3_one_dribbling_primary_on_AMF_Cut_SS()
    {
        // Ball Control moved from S to A on AMF and SS; the Drib roles keep dribbling in S (GAME_KNOWLEDGE_VALIDATION §7 #8)
        Assert.Equal(new[] { "acceleration" },
            ProgressionEngine.GetPriorityFloors("AMF", "S").Keys.OrderBy(x => x).ToArray());
        Assert.True(ProgressionEngine.GetPriorityFloors("AMF", "A").ContainsKey("ball_control"));
        Assert.True(ProgressionEngine.GetPriorityFloors("AMF-Drib", "S").ContainsKey("dribbling"));
        Assert.False(ProgressionEngine.GetPriorityFloors("RWF-Cut", "S").ContainsKey("tight_possession"));
        Assert.False(ProgressionEngine.GetPriorityFloors("SS", "S").ContainsKey("tight_possession"));
        Assert.False(ProgressionEngine.GetPriorityFloors("SS", "S").ContainsKey("ball_control"));
        Assert.True(ProgressionEngine.GetPriorityFloors("SS", "S").ContainsKey("acceleration"));
    }

    [Fact]
    public void P4_AMF_Pass_S_is_passing_and_awareness()
    {
        // Owner decision 2026-11-29: a passer who also gets into space (Offensive Awareness drives AI runs)
        var s = ProgressionEngine.GetPriorityFloors("AMF-Pass", "S");
        Assert.Equal(90, s["low_pass"]);
        Assert.Equal(90, s["att_awareness"]);
        Assert.Equal(88, ProgressionEngine.GetPriorityFloors("AMF-Pass", "A")["lofted_pass"]);
        Assert.Equal(90, ProgressionEngine.GetPriorityFloors("AMF-Pass-Sub", "S")["att_awareness"]);
    }

    [Fact]
    public void P5_DMF_Launch_S_is_DA_and_Lofted()
    {
        // Long Ball Counter: the launcher's long pass joins DA in S (2026-11-07)
        var s = ProgressionEngine.GetPriorityFloors("DMF-Launch", "S");
        Assert.Equal(90, s["def_awareness"]);
        Assert.Equal(88, s["lofted_pass"]);
        Assert.Equal(2, s.Count);
        var sub = ProgressionEngine.GetPriorityFloors("DMF-Launch-Sub", "S");
        Assert.Equal(95, sub["def_awareness"]);
        Assert.Equal(90, sub["lofted_pass"]);
    }
}
