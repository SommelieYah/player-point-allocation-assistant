using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>First 23 orders: paired (Role header) and XI then bench (default).</summary>
public class First23SortOrderTests
{
    [Fact]
    public void Paired_Order()
    {
        var shuffled = new[]
        {
            "CF-Pace-Sub", "RWF-Inside", "DMF-Launch-Sub", "GK-Sub", "AMF-Speed", "CB", "LB-Def-Sub", "CMF-Sub",
            "LWF-Cut-Sub", "RB-Def", "DMF-Pivot", "CF-Pace", "GK", "AMF-Drib-Sub", "CB-Sub", "LB-Def", "RWF-Cut-Sub",
            "CMF", "RB-Def-Sub", "LWF-Cut", "DMF-Launch",
        };
        var sorted = shuffled.OrderBy(MainViewModel.First23SortKey).Select(r => r).ToList();
        string[] lines =
        {
            "GK", "GK-Sub", "CB", "CB-Sub", "LB", "LB-Sub", "RB", "RB-Sub", "DMF", "DMF-Sub",
            "CMF", "CMF-Sub", "AMF", "AMF-Sub", "LWF", "LWF-Sub", "RWF", "RWF-Sub", "CF", "CF-Sub",
        };
        string Line(string role)
        {
            var r = Domain.Roles.RoleRegistry.Get(role)!;
            return r.IsSub ? r.Position + "-Sub" : r.Position;
        }
        var seen = sorted.Select(Line).Distinct().ToList();
        Assert.Equal(lines, seen);
    }

    [Fact]
    public void Default_Order_Is_Xi_Then_Bench()
    {
        var shuffled = new[]
        {
            "CF-Pace-Sub", "RWF-Inside", "DMF-Launch-Sub", "GK-Sub", "AMF-Speed", "CB", "LB-Def-Sub", "CMF-Sub",
            "LWF-Cut-Sub", "RB-Def", "DMF-Pivot", "CF-Pace", "GK", "AMF-Drib-Sub", "CB-Sub", "LB-Def", "RWF-Cut-Sub",
            "CMF", "RB-Def-Sub", "LWF-Cut", "DMF-Launch",
        };
        var sorted = shuffled.OrderBy(MainViewModel.First23XiThenBenchKey).ToList();
        string[] lines =
        {
            "GK", "CB", "LB", "RB", "DMF", "CMF", "AMF", "LWF", "RWF", "CF",
            "GK-Sub", "CB-Sub", "LB-Sub", "RB-Sub", "DMF-Sub", "CMF-Sub", "AMF-Sub", "LWF-Sub", "RWF-Sub", "CF-Sub",
        };
        string Line(string role)
        {
            var r = Domain.Roles.RoleRegistry.Get(role)!;
            return r.IsSub ? r.Position + "-Sub" : r.Position;
        }
        Assert.Equal(lines, sorted.Select(Line).Distinct().ToList());
        // Every XI role sorts before every bench role
        Assert.True(MainViewModel.First23XiThenBenchKey("CF-Pace") < MainViewModel.First23XiThenBenchKey("GK-Sub"));
    }
}
