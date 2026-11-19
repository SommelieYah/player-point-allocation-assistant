using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// First 23 is built only from the editor boxes: exact DEF / MID / ATT and "of which" counts,
/// Allow pools and XI ticks. (Regression: DEF 6 with DMF 2 produced a 1-DMF XI with an unticked CMF,
/// because the boxes totalled 12 and the sheet silently kept a stale saved squad.)
/// </summary>
public class First23BoxShapeTests
{
    static HashSet<string> Set(params string[] r) => new(r, StringComparer.OrdinalIgnoreCase);

    // The owner's ticks from the report (CMF, SS, CF-Trgt, Cross wingers and Drib wide mids not allowed)
    static readonly HashSet<string> Allowed = Set(
        "GK", "CB", "LB-Def", "RB-Def", "DMF-Def", "DMF-Pivot", "DMF-Launch",
        "AMF", "AMF-Pass", "AMF-Drib", "AMF-Speed", "LMF-Def", "RMF-Def",
        "CF-Pace", "LWF-Cut", "RWF-Cut", "CF-Drib", "CF-Bal");
    static readonly HashSet<string> Forced = Set(
        "CB", "LB-Def", "RB-Def", "DMF-Def", "DMF-Pivot", "AMF-Speed", "CF-Pace", "LWF-Cut", "RWF-Cut");

    [Fact]
    public void Reported_Boxes_Explain_Why_No_XI()
    {
        // DEF 6 (DMF 2, wing 1) + MID 2 + ATT 3 (wing 2) = 12 players, and LB + RB are both ticked XI
        var issue = MainViewModel.DescribeAutoBestShapeIssue(6, 2, 3, 2, 1, 0, 2, Allowed, Forced);
        Assert.Contains("12 players", issue);
        Assert.Contains("remove 1", issue);
        Assert.Contains("2 DEF wing roles ticked XI, but DEF wing is 1", issue);
        Assert.Empty(MainViewModel.EnumerateAutoBestShapes(6, 2, 3, 2, 1, 0, 2, Allowed, Forced));
    }

    [Fact]
    public void Valid_Boxes_Give_Exactly_What_Was_Asked()
    {
        // DEF 6 (DMF 2, wing 2 → 2 CB) + MID 1 + ATT 3 (wing 2)
        Assert.Equal("", MainViewModel.DescribeAutoBestShapeIssue(6, 1, 3, 2, 2, 0, 2, Allowed, Forced));
        var shapes = MainViewModel.EnumerateAutoBestShapes(6, 1, 3, 2, 2, 0, 2, Allowed, Forced);
        Assert.NotEmpty(shapes);
        foreach (var xi in shapes)
        {
            Assert.Equal(11, xi.Count);
            Assert.Equal(1, xi.Count(r => r == "GK"));
            Assert.Equal(2, xi.Count(r => r.StartsWith("DMF")));
            Assert.Equal(2, xi.Count(r => r == "CB"));
            Assert.Contains("LB-Def", xi);
            Assert.Contains("RB-Def", xi);
            Assert.Equal(new[] { "AMF-Speed" }, xi.Where(r => r.StartsWith("AMF") || r.StartsWith("CMF")).ToArray());
            Assert.Contains("LWF-Cut", xi);
            Assert.Contains("RWF-Cut", xi);
            Assert.Contains("CF-Pace", xi);
            Assert.All(xi, r => Assert.Contains(r, Allowed));   // never an unticked role (e.g. CMF)
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Of_Which_Counts_Are_Exact(int wing)
    {
        var allowed = Set("GK", "CB", "LB-Def", "RB-Def", "DMF-Def", "AMF", "CF-Pace", "LWF-Cut", "RWF-Cut");
        var shapes = MainViewModel.EnumerateAutoBestShapes(5, 2, 3, 1, wing, 0, 2, allowed, Set());
        Assert.NotEmpty(shapes);
        Assert.All(shapes, xi =>
        {
            Assert.Equal(wing, xi.Count(r => r is "LB-Def" or "RB-Def"));
            Assert.Equal(1, xi.Count(r => r.StartsWith("DMF")));
            Assert.Equal(4 - wing, xi.Count(r => r == "CB"));
            Assert.True(xi.Count(r => r.StartsWith("L")) <= 2);   // never two left backs or two left wingers
        });
    }

    [Fact]
    public void Any_Ticked_Winger_Or_Wide_Mid_Can_Be_Used()
    {
        // Previously only LWF/RWF-Cut and LMF/RMF-Def could fill wing seats
        var allowed = Set("GK", "CB", "DMF-Pivot", "LMF-Drib", "RMF-Drib", "CF-Bal", "LWF-Cross", "RWF-Cross");
        var shapes = MainViewModel.EnumerateAutoBestShapes(4, 2, 4, 1, 0, 2, 2, allowed, Set());
        Assert.NotEmpty(shapes);
        Assert.All(shapes, xi =>
        {
            Assert.Contains("LMF-Drib", xi);
            Assert.Contains("RMF-Drib", xi);
            Assert.Contains("LWF-Cross", xi);
            Assert.Contains("RWF-Cross", xi);
        });
    }

    [Fact]
    public void Missing_Allow_Is_Reported()
    {
        var issue = MainViewModel.DescribeAutoBestShapeIssue(5, 2, 3, 2, 0, 0, 2,
            Set("GK", "CB", "AMF", "CF-Pace", "LWF-Cut", "RWF-Cut"), Set());
        Assert.Contains("DMF is 2 but no DMF role is ticked Allow", issue);
    }
}
