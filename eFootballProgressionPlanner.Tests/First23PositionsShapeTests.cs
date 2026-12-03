using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// First 23 in Positions mode: the XI is picked from the squad roles. A position fills its seats down its
/// squad roles in priority order, skipping roles at their At most limit, and round again; a single winger
/// can be either side; the keeper and centre-backs come from their squad roles too.
/// </summary>
[Collection("EngineGlobals")]
public class First23PositionsShapeTests
{
    // The owner's positions: one build each, two DMF builds (Screen = DMF-Def, Launcher = DMF-Launch)
    static HashSet<string> Builds(params string[] extra)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "GK", "CB", "LB-Def", "RB-Def", "DMF-Def", "DMF-Launch", "LMF-Def", "RMF-Def", "CMF", "AMF-Pass",
            "SS", "LWF-Pass", "RWF-Pass", "CF-Drib",
        };
        foreach (var e in extra) set.Add(e);
        foreach (var r in set.ToList()) set.Add(r + "-Sub");
        return set;
    }

    static readonly HashSet<string> NoXi = new(StringComparer.OrdinalIgnoreCase);

    // The built-in squad in priority order (DMF-Def before DMF-Launch), no limits
    static Dictionary<string, List<(string Role, int? Max)>> BuiltInSquad() =>
        Domain.Roles.PositionLayout.BuiltIn().Positions.ToDictionary(
            p => p.Position, p => p.Builds.Select(b => (b.Role, (int?)null)).ToList(), StringComparer.OrdinalIgnoreCase);

    static List<List<string>> Shapes(int def, int dmf, int defW, int mid, int midW, int att, int attW, HashSet<string>? allowed = null,
        Dictionary<string, List<(string Role, int? Max)>>? squad = null) =>
        MainViewModel.EnumerateAutoBestShapes(def, mid, att, dmf, defW, midW, attW, allowed ?? Builds(), NoXi, positions: true,
            squad ?? BuiltInSquad());

    [Fact]
    public void Two_Dmf_Seats_Take_One_Of_Each_Build()
    {
        var shapes = Shapes(def: 6, dmf: 2, defW: 2, mid: 1, midW: 0, att: 3, attW: 2);
        Assert.NotEmpty(shapes);
        Assert.All(shapes, xi =>
            Assert.Equal(new[] { "DMF-Def", "DMF-Launch" }, xi.Where(MainViewModel.F23IsDmf).OrderBy(r => r)));
        Assert.All(shapes, xi => Assert.Equal(11, xi.Count));
        Assert.All(shapes, xi => Assert.Equal("GK", xi[0]));
    }

    [Fact]
    public void A_Third_Dmf_Seat_Follows_The_Priority_Order()
    {
        var shapes = Shapes(def: 6, dmf: 3, defW: 2, mid: 1, midW: 0, att: 3, attW: 2);
        var dmfLines = shapes.Select(xi => string.Join("+", xi.Where(MainViewModel.F23IsDmf).OrderBy(r => r))).Distinct().ToList();
        Assert.Equal(new[] { "DMF-Def+DMF-Def+DMF-Launch" }, dmfLines);       // DMF-Def, DMF-Launch, then DMF-Def again
    }

    [Fact]
    public void One_Dmf_Seat_Takes_The_First_Priority()
    {
        var shapes = Shapes(def: 5, dmf: 1, defW: 2, mid: 2, midW: 0, att: 3, attW: 2);
        Assert.Equal(new[] { "DMF-Def" }, shapes.SelectMany(xi => xi.Where(MainViewModel.F23IsDmf)).Distinct());
    }

    [Fact]
    public void Seats_Go_Down_The_Priority_List_Skipping_Roles_At_Their_Limit()
    {
        var squad = new List<(string Role, int? Max)> { ("CB", null), ("CB-RB", 1) };
        Assert.Equal(new[] { "CB", "CB-RB" }, Domain.Roles.Squad.Fill(squad, 2));
        Assert.Equal(new[] { "CB", "CB-RB", "CB" }, Domain.Roles.Squad.Fill(squad, 3));
        Assert.Equal(new[] { "CB" }, Domain.Roles.Squad.Fill(squad, 1));
        Assert.Null(Domain.Roles.Squad.Fill(new List<(string Role, int? Max)> { ("CB", 1), ("CB-RB", 1) }, 3));   // room for 2 only
    }

    [Fact]
    public void A_Limit_Changes_The_Lineup_And_Too_Tight_Limits_Are_Explained()
    {
        // DMF-Launch first, at most 1: two DMF seats get DMF-Launch + DMF-Def; three get DMF-Def twice
        var squad = BuiltInSquad();
        squad["DMF"] = new() { ("DMF-Launch", 1), ("DMF-Def", null) };
        var two = Shapes(def: 6, dmf: 2, defW: 2, mid: 1, midW: 0, att: 3, attW: 2, squad: squad);
        Assert.All(two, xi => Assert.Equal(new[] { "DMF-Def", "DMF-Launch" }, xi.Where(MainViewModel.F23IsDmf).OrderBy(r => r)));
        var three = Shapes(def: 6, dmf: 3, defW: 2, mid: 1, midW: 0, att: 2, attW: 2, squad: squad);
        Assert.All(three, xi => Assert.Equal(new[] { "DMF-Def", "DMF-Def", "DMF-Launch" }, xi.Where(MainViewModel.F23IsDmf).OrderBy(r => r)));

        squad["DMF"] = new() { ("DMF-Launch", 1), ("DMF-Def", 1) };
        Assert.Empty(Shapes(def: 6, dmf: 3, defW: 2, mid: 1, midW: 0, att: 2, attW: 2, squad: squad));
    }

    [Fact]
    public void A_Single_Winger_Can_Be_Either_Side()
    {
        var shapes = Shapes(def: 4, dmf: 0, defW: 2, mid: 3, midW: 0, att: 3, attW: 1);
        var wingers = shapes.Select(xi => xi.Single(MainViewModel.F23IsAttWing)).Distinct().OrderBy(r => r);
        Assert.Equal(new[] { "LWF-Pass", "RWF-Pass" }, wingers);
    }

    [Fact]
    public void Centre_Backs_Come_From_The_Cb_Builds_And_Not_Allowed_Ones_Are_Reported()
    {
        var shapes = Shapes(def: 4, dmf: 0, defW: 2, mid: 3, midW: 0, att: 3, attW: 2);
        Assert.All(shapes, xi => Assert.Equal(2, xi.Count(r => r == "CB")));

        var noCb = Builds();
        noCb.Remove("CB");
        noCb.Remove("CB-Sub");
        Assert.Empty(Shapes(def: 4, dmf: 0, defW: 2, mid: 3, midW: 0, att: 3, attW: 2, noCb));
        var issues = MainViewModel.DiagnoseAutoBestShape(4, 3, 3, 0, 2, 0, 2, noCb, NoXi,
            Builds().Where(r => !r.EndsWith("-Sub")), positions: true);
        Assert.Contains(issues, i => i.Box == "DEF" && i.Message.Contains("CB is 2") && i.Fixes.Contains("CB"));
    }

    [Fact]
    public void Every_Role_Mode_Is_Unchanged()
    {
        // Off: GK and CB are the literal roles and DMFs may repeat, as before
        var shapes = MainViewModel.EnumerateAutoBestShapes(6, 1, 3, 2, 2, 0, 2, Builds(), NoXi, positions: false);
        Assert.Contains(shapes, xi => xi.Count(r => r == "DMF-Def") == 2);
        Assert.All(shapes, xi => Assert.Equal(new[] { "GK", "CB", "CB" }, xi.Take(3)));
    }

    [Fact]
    public void Fast_Subs_Covers_The_Cf_And_Winger_Builds()
    {
        Domain.Roles.PositionLayoutStore.PathOverride = Path.Combine(Path.GetTempPath(), "efp_none_" + Guid.NewGuid().ToString("N"), "p.json");
        try
        {
            var fast = Assert.Single(First23SlotsStore.DefaultBenchRules());
            Assert.Equal(new[] { "CF-Pace", "LWF-Cut", "RWF-Cut", "LWF-Inside", "RWF-Inside", "LWF-Pass", "RWF-Pass", "CF-Drib" }, fast.Roles);

            // A rule saved as shipped gains the builds once; an edited or renamed rule is left alone
            First23SlotsStore.BenchRuleDto Saved(string name, params string[] roles) =>
                new() { Name = name, Roles = roles.ToList(), Stats = new() { "speed", "acceleration" }, BestTo = "Sub", FitWindow = 3 };
            var shipped = Saved("Fast subs", "CF-Pace", "LWF-Cut", "RWF-Cut", "LWF-Inside", "RWF-Inside");
            Assert.True(First23SlotsStore.AddBuildsToOriginalFastSubs(shipped));
            Assert.Equal(fast.Roles, shipped.Roles);
            Assert.False(First23SlotsStore.AddBuildsToOriginalFastSubs(shipped));
            var edited = Saved("Fast subs", "CF-Pace");
            Assert.False(First23SlotsStore.AddBuildsToOriginalFastSubs(edited));
            Assert.Equal(new[] { "CF-Pace" }, edited.Roles);
            Assert.False(First23SlotsStore.AddBuildsToOriginalFastSubs(Saved("My subs", "CF-Pace", "LWF-Cut", "RWF-Cut", "LWF-Inside", "RWF-Inside")));
        }
        finally { Domain.Roles.PositionLayoutStore.PathOverride = null; }
    }
}
