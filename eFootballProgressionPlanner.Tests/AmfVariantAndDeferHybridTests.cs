using Xunit;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

public class AmfVariantAndDeferHybridTests
{
    [Theory]
    [InlineData("AMF-Pass")]
    [InlineData("AMF-Pass-Sub")]
    [InlineData("AMF-Drib")]
    [InlineData("AMF-Drib-Sub")]
    [InlineData("AMF-Speed")]
    [InlineData("AMF-Speed-Sub")]
    public void AmfVariants_AreRegisteredAndAttacking(string role)
    {
        Assert.Contains(role, ProgressionEngine.AllMethodologies);
        Assert.Contains(role, ProgressionEngine.ShortlistMethodologies);
        Assert.Equal("AMF", ProgressionEngine.AffinityKey(role));
        Assert.True(ProgressionEngine.IsAttackingMethodology(role));
        var s = ProgressionEngine.GetPriorityFloors(role, "S");
        Assert.NotEmpty(s);
    }

    [Fact]
    public void AmfPass_HasNoSpeedOnS()
    {
        var s = ProgressionEngine.GetPriorityFloors("AMF-Pass", "S");
        Assert.True(s.ContainsKey("low_pass"));
        Assert.True(ProgressionEngine.GetPriorityFloors("AMF-Pass", "A").ContainsKey("lofted_pass"));   // A since 2026-11-29
        Assert.False(s.ContainsKey("speed"));
        Assert.False(s.ContainsKey("acceleration"));
    }

    [Fact]
    public void First23_DefaultDeferHybrid_OnDmfLaunch()
    {
        Assert.True(First23SlotsStore.DefaultDeferHybrid.ContainsKey("DMF-Launch"));
        var (to, pen) = First23SlotsStore.DefaultDeferHybrid["DMF-Launch"];
        Assert.Contains("DMF-Def-Sub", to);
        Assert.True(pen >= 20);
    }
}
