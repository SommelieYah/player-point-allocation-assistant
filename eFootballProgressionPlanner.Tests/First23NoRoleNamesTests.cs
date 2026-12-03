using System.Text.Json.Nodes;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// The First 23 and the squad go by each role's position, never its name: custom keepers and centre-backs
/// reach the XI in every-role mode, the bench and pitch grid place them, and "Same as LB" makes a missing
/// right-hand partner.
/// </summary>
[Collection("EngineGlobals")]
public sealed class First23NoRoleNamesTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_names_" + Guid.NewGuid().ToString("N"));

    public First23NoRoleNamesTests()
    {
        Directory.CreateDirectory(_dir);
        UserRolesStore.PathOverride = Path.Combine(_dir, "roles.user.json");
        PositionLayoutStore.PathOverride = Path.Combine(_dir, "positions.user.json");
        RoleRegistry.ClearUserRoles();
    }

    public void Dispose()
    {
        RoleRegistry.ClearUserRoles();
        UserRolesStore.PathOverride = null;
        PositionLayoutStore.PathOverride = null;
        try { Directory.Delete(_dir, true); } catch { /* temp */ }
    }

    /// <summary>A custom role (and its sub) copied from a built-in one, as "New role from this one" makes.</summary>
    static void AddCopy(string from, string name, string? alsoPlaysAt = null)
    {
        var file = JsonNode.Parse(RoleRegistry.Serialize(new[] { RoleRegistry.Get(from)!, RoleRegistry.SubVariantOf(from)! }))!;
        foreach (var node in file["Roles"]!.AsArray())
        {
            var o = node!.AsObject();
            bool isSub = o["IsSub"]?.GetValue<bool>() == true;
            o["Name"] = isSub ? name + "-Sub" : name;
            if (isSub) o["SubOf"] = name;
            if (alsoPlaysAt != null && !isSub) o["AlsoPlaysAt"] = alsoPlaysAt;
        }
        UserRolesStore.Save(RoleRegistry.UserRoles.Concat(RoleRegistry.Parse(file.ToJsonString(), "test")));
    }

    static HashSet<string> WithSubs(params string[] roles)
    {
        var set = new HashSet<string>(roles, StringComparer.OrdinalIgnoreCase);
        foreach (var r in roles) set.Add(r + "-Sub");
        return set;
    }

    static readonly HashSet<string> NoXi = new(StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Every_Role_Mode_Seats_A_Custom_Centre_Back_And_Keeper()
    {
        AddCopy("CB", "CB-RB", alsoPlaysAt: "RB");
        AddCopy("GK", "GK-Sweep");
        var allowed = WithSubs("GK", "GK-Sweep", "CB", "CB-RB", "LB-Def", "RB-Def", "CMF", "AMF", "LWF-Cut", "RWF-Cut", "CF-Pace");
        var shapes = MainViewModel.EnumerateAutoBestShapes(4, 3, 3, 0, 2, 0, 2, allowed, NoXi, positions: false);
        Assert.Contains(shapes, xi => xi.Contains("CB-RB"));
        Assert.Contains(shapes, xi => xi[0] == "GK-Sweep");

        // No centre-back ticked Allow: no XI, and the fix names every CB role
        allowed.ExceptWith(WithSubs("CB", "CB-RB"));
        Assert.Empty(MainViewModel.EnumerateAutoBestShapes(4, 3, 3, 0, 2, 0, 2, allowed, NoXi, positions: false));
        var issues = MainViewModel.DiagnoseAutoBestShape(4, 3, 3, 0, 2, 0, 2, allowed, NoXi);
        Assert.Contains(issues, i => i.Box == "DEF" && i.Message.Contains("CB is 2") && i.Fixes.Contains("CB-RB") && i.Fixes.Contains("CB"));
    }

    [Fact]
    public void The_Bench_And_Pitch_Place_Custom_Roles_By_Position()
    {
        AddCopy("CB", "CB-RB", alsoPlaysAt: "RB");
        AddCopy("GK", "GK-Sweep");
        var starters = new List<string> { "GK-Sweep", "CB", "CB-RB", "LB-Def", "RB-Def", "DMF-Def", "CMF", "AMF", "CF-Pace", "CF-Pace", "SS" };
        var allowed = WithSubs(starters.Concat(new[] { "RWF-Cut" }).Distinct().ToArray());
        var subs = MainViewModel.BuildAutoBestSubRoles(starters, allowed,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CF-Pace" });

        Assert.Equal("GK-Sweep-Sub", subs[0]);                               // the starting keeper's own sub
        Assert.Contains("CB-RB-Sub", subs);
        Assert.Contains("CB-Sub", subs);
        Assert.Contains("RWF-Cut-Sub", subs);                                // at least one winger sub
        Assert.Equal(12, subs.Count);

        var cells = MainViewModel.BuildAutoBestFormationSnapshot(starters, subs);
        string At(int r, int c) => cells.Single(x => x.Row == r && x.Col == c).Position;
        Assert.Equal("GK-Sweep", At(4, 2));
        Assert.Equal("LB-Def", At(3, 0));
        Assert.Equal("RB-Def", At(3, 4));
        Assert.Contains("CB-RB", new[] { At(3, 1), At(3, 2), At(3, 3) });
        Assert.Equal("CF-Pace", At(0, 2));
    }

    [Fact]
    public void Same_As_Lb_Makes_A_Missing_Right_Hand_Partner()
    {
        AddCopy("LB-Def", "LB-Wide");
        AddCopy("LB-Def", "Overlap");                                        // no position in front of the name
        Assert.Null(Squad.SetSquad("LB-Wide", true));
        Assert.Null(Squad.SetSquad("Overlap", true));

        foreach (var right in new[] { "RB-Wide", "RB-Overlap" })
        {
            Assert.Equal("RB", RoleRegistry.Get(right)!.Position);
            Assert.Equal("RB", RoleRegistry.SubVariantOf(right)!.Position);
        }
        var rb = PositionLayoutStore.Load().Positions.Single(p => p.Position == "RB").Builds.Select(b => b.Role).ToList();
        Assert.Contains("RB-Wide", rb);
        Assert.Contains("RB-Overlap", rb);
    }
}
