using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>CB/CB-Sub LBC remap: S = DA + tackling only; engagement/aggression not S floors.</summary>
public class CbLbcFloorRemapTests
{
    [Theory]
    [InlineData("CB")]
    [InlineData("CB-Sub")]
    public void S_band_is_awareness_and_tackling_only(string role)
    {
        var s = ProgressionEngine.GetPriorityFloors(role, "S");
        Assert.Equal(2, s.Count);
        Assert.Equal(95, s["def_awareness"]);
        Assert.Equal(90, s["tackling"]);
        Assert.False(s.ContainsKey("def_engagement"));
        Assert.False(s.ContainsKey("aggression"));
    }

    [Theory]
    [InlineData("CB")]
    [InlineData("CB-Sub")]
    public void A_and_B_deep_block_shape(string role)
    {
        // Long Ball Counter deep block (2026-11-07): aerial + duels in A, top speed in B
        var a = ProgressionEngine.GetPriorityFloors(role, "A");
        Assert.Equal(89, a["heading"]);
        Assert.Equal(85, a["physical_contact"]);
        Assert.Equal(90, a["acceleration"]);   // eF2027 breakpoint (ledger S2); was the old 88 until 2026-11-29
        var b = ProgressionEngine.GetPriorityFloors(role, "B");
        Assert.Equal(90, b["speed"]);
        Assert.Equal(85, b["aggression"]);
    }

    [Theory]
    [InlineData("LB-Def")]
    [InlineData("RB-Def")]
    [InlineData("LMF-Def")]
    [InlineData("RMF-Def")]
    [InlineData("DMF-Def")]
    [InlineData("DMF-Launch")]
    public void Def_roles_S_has_no_engagement(string role)
    {
        var s = ProgressionEngine.GetPriorityFloors(role, "S");
        Assert.False(s.ContainsKey("def_engagement"));
        Assert.True(s.ContainsKey("def_awareness"));
    }

    [Fact]
    public void GetAttrBand_engagement_not_on_CB_S()
    {
        // Engagement no longer mapped to a CB priority band
        Assert.Null(ProgressionEngine.GetAttrBand("CB", "def_engagement"));
        Assert.Equal("S", ProgressionEngine.GetAttrBand("CB", "def_awareness"));
        Assert.Equal("S", ProgressionEngine.GetAttrBand("CB", "tackling"));
    }
}
