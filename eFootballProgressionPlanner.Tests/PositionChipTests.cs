using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Overview "Positions" row: natural/trainable positions in pitch order, current + card marked.</summary>
public class PositionChipTests
{
    static Player TestCard() => new()
    {
        Name = "Malik Okafor",
        Position = "CB",
        Affinities = new Dictionary<string, string>
        {
            ["CB"] = "N", ["LB"] = "N", ["RB"] = "N", ["DMF"] = "T", ["LMF"] = "T", ["CF"] = "",
        },
    };

    [Fact]
    public void Lists_Natural_And_Trainable_In_Pitch_Order()
    {
        var chips = PositionChip.Build(TestCard(), new[] { "LB" });
        Assert.Equal(new[] { "CB", "LB", "RB", "DMF", "LMF" }, chips.Select(c => c.Position));
        Assert.True(chips.Single(c => c.Position == "CB").IsNatural);
        Assert.True(chips.Single(c => c.Position == "DMF").IsTrainable);
    }

    [Fact]
    public void Marks_Current_And_Card_Position()
    {
        var chips = PositionChip.Build(TestCard(), new[] { "LB" });
        Assert.Equal(new[] { "LB" }, chips.Where(c => c.IsCurrent).Select(c => c.Position));
        var cb = chips.Single(c => c.Position == "CB");
        Assert.True(cb.IsCardPosition);
        Assert.Equal("CB ★", cb.Label);
        Assert.Equal("CB · Natural · card position", cb.Tooltip);
        Assert.Equal("LB · Natural · viewing as this", chips.Single(c => c.Position == "LB").Tooltip);
    }

    [Fact]
    public void Current_Position_Shown_Even_When_Neither_Natural_Nor_Trainable()
    {
        var chips = PositionChip.Build(TestCard(), new[] { "CF" });
        var cf = chips.Single(c => c.Position == "CF");
        Assert.True(cf.IsCurrent);
        Assert.True(cf.IsNone);
        Assert.Contains("Not natural or trainable", cf.Tooltip);
    }

    [Fact]
    public void Dual_Role_Marks_Both_Positions()
    {
        var chips = PositionChip.Build(TestCard(), new[] { "CB", "DMF" });
        Assert.Equal(new[] { "CB", "DMF" }, chips.Where(c => c.IsCurrent).Select(c => c.Position));
    }

    [Fact]
    public void Lowercase_And_Spaces_In_Csv_Values_Are_Accepted()
    {
        var p = new Player { Position = "lwf", Affinities = new() { ["LWF"] = " n ", ["RWF"] = "t" } };
        var chips = PositionChip.Build(p, new[] { "LWF" });
        Assert.True(chips[0].IsNatural && chips[0].IsCardPosition && chips[0].IsCurrent);
        Assert.True(chips[1].IsTrainable);
    }
}
