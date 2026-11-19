using System.Linq;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class First23SlotsTests
{
    [Fact]
    public void First23_Has_Exactly_23_Seats()
    {
        int n = ProgressionEngine.First23Slots.Sum(s => s.Count);
        Assert.Equal(23, n);
    }

    [Fact]
    public void First23_Includes_Expected_Roles()
    {
        var roles = ProgressionEngine.First23Slots.Select(s => s.Role).ToHashSet();
        Assert.Contains("GK", roles);
        Assert.Contains("CB", roles);
        Assert.Contains("LB-Def", roles);
        Assert.Contains("DMF-Def", roles);
        Assert.Contains("DMF-Launch", roles);
        Assert.Contains("CF-Pace", roles);
        Assert.Equal(2, ProgressionEngine.First23Slots.First(s => s.Role == "CB").Count);
    }


    [Fact]
    public void DefaultPreferAlso_DmfDefSub_IncludesCb()
    {
        Assert.True(First23SlotsStore.DefaultPreferAlso.ContainsKey("DMF-Def-Sub"));
        var (also, boost) = First23SlotsStore.DefaultPreferAlso["DMF-Def-Sub"];
        Assert.Contains("CB", also);
        Assert.True(boost >= 10);
    }
}
