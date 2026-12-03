using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Positions screen saving (step 2): builds are read back from the roles, and saving writes role overrides
/// (roles.user.json) plus the layout (positions.user.json).
/// </summary>
[Collection("EngineGlobals")]
public sealed class PositionsApplyTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_positions_" + Guid.NewGuid().ToString("N"));

    public PositionsApplyTests()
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

    [Fact]
    public void Every_Built_In_Role_Pair_Reads_Back_Exactly()
    {
        foreach (var starter in RoleRegistry.BuiltIns.Where(r => !r.IsSub))
        {
            var sub = RoleRegistry.BuiltIns.Single(r => r.SubOf == starter.Name);
            var build = PositionSetups.FromRoles(starter, sub, starter.Name, out bool exact);
            Assert.True(exact, starter.Name);
            var (s, b) = PositionSetups.BuildRoles(build, starter, sub, starter.Name, sub.Name);
            Assert.Equal(RoleRegistry.Serialize(new[] { starter, sub }), RoleRegistry.Serialize(new[] { s, b }));
        }
    }

    [Fact]
    public void Built_In_Layout_Reads_Back_As_The_Built_In_Positions()
    {
        var edits = PositionsApply.Read(PositionLayout.BuiltIn(), out var inexact);
        Assert.Empty(inexact);
        Assert.Equal(PositionSetups.BuiltIns.Select(p => p.Position), edits.Select(e => e.Position));
        Assert.Equal(new[] { "DMF-Def", "DMF-Launch" }, edits.Single(e => e.Position == "DMF").Builds.Select(b => b.Build.Name));
        var roles = PositionsApply.Roles(edits, out var errors);
        Assert.Empty(errors);
        foreach (var r in roles)
            Assert.Equal(RoleRegistry.Serialize(new[] { RoleRegistry.GetBuiltIn(r.Name)! }), RoleRegistry.Serialize(new[] { r }));
    }

    static PositionBuild WithFirstPick(PositionBuild b, int value) => new()
    {
        Name = b.Name, Preset = b.Preset, Skills = b.Skills, Body = b.Body, PreferredPlaystyles = b.PreferredPlaystyles,
        AlsoRated = b.AlsoRated, RateWeakFootPass = b.RateWeakFootPass, RateWeakFootTouch = b.RateWeakFootTouch,
        PreferInvertedFoot = b.PreferInvertedFoot, Bench = b.Bench,
        Ranks = b.Ranks.Select((r, i) => r.Select((p, j) => i == 0 && j == 0
            ? new AbilityPick { Ability = p.Ability, Value = value } : p).ToList()).ToList(),
    };

    static void Replace(List<PositionEdit> edits, string position, int buildIndex, Func<PositionBuild, PositionBuild> change)
    {
        var e = edits.Single(x => x.Position == position);
        var be = e.Builds[buildIndex];
        e.Builds[buildIndex] = new BuildEdit { Build = change(be.Build), StarterRole = be.StarterRole, SubRole = be.SubRole };
    }

    [Fact]
    public void Saving_A_Change_Writes_Overrides_Only_For_That_Build_And_Undoing_It_Removes_Them()
    {
        var edits = PositionsApply.Read(PositionLayout.BuiltIn(), out _);
        Replace(edits, "CB", 0, b => WithFirstPick(b, 90));
        PositionsApply.Save(edits);

        Assert.Equal(90, RoleRegistry.Get("CB")!.Floors.S["def_awareness"]);
        Assert.Equal(90, RoleRegistry.Get("CB-Sub")!.Floors.S["def_awareness"]);
        Assert.Equal(new[] { "CB", "CB-Sub" }, RoleRegistry.UserRoles.Select(r => r.Name).OrderBy(n => n));
        Assert.True(File.Exists(PositionLayoutStore.DefaultPath));

        var again = PositionsApply.Read(PositionLayoutStore.Load(), out _);
        Replace(again, "CB", 0, b => WithFirstPick(b, 95));
        PositionsApply.Save(again);
        Assert.Empty(RoleRegistry.UserRoles);
    }

    [Fact]
    public void Same_Both_Sides_Saves_The_Left_Hand_Build_To_The_Right_Hand_Roles()
    {
        var edits = PositionsApply.Read(PositionLayout.BuiltIn(), out _);
        Replace(edits, "LB", 0, b => WithFirstPick(b, 93));
        PositionsApply.Save(edits);
        Assert.Equal(93, RoleRegistry.Get("LB-Def")!.Floors.S["def_awareness"]);
        Assert.Equal(93, RoleRegistry.Get("RB-Def")!.Floors.S["def_awareness"]);
        Assert.Equal("RB", RoleRegistry.Get("RB-Def")!.Position);
    }

    [Fact]
    public void Unticking_Same_Both_Sides_Lets_The_Right_Hand_Side_Differ()
    {
        var edits = PositionsApply.Read(PositionLayout.BuiltIn(), out _);
        int i = edits.FindIndex(e => e.Position == "RB");
        edits[i] = new PositionEdit { Position = "RB", SameAs = null, Builds = edits[i].Builds };
        Replace(edits, "RB", 0, b => WithFirstPick(b, 88));
        PositionsApply.Save(edits);
        Assert.Equal(88, RoleRegistry.Get("RB-Def")!.Floors.S["def_awareness"]);
        Assert.Equal(90, RoleRegistry.Get("LB-Def")!.Floors.S["def_awareness"]);
        Assert.Null(PositionLayoutStore.Load().Positions.Single(p => p.Position == "RB").SameAs);
    }

    [Fact]
    public void A_New_Build_Creates_A_Starter_And_Sub_Role_At_That_Position()
    {
        var edits = PositionsApply.Read(PositionLayout.BuiltIn(), out _);
        var cb = edits.Single(e => e.Position == "CB");
        var (starter, sub) = PositionsApply.NewRoleNames("CB", Array.Empty<string>());
        Assert.Equal(("CB Build 2", "CB Build 2-Sub"), (starter, sub));
        cb.Builds.Add(new BuildEdit { Build = WithFirstPick(cb.Builds[0].Build, 92), StarterRole = starter, SubRole = sub });
        PositionsApply.Save(edits);

        var s = RoleRegistry.Get("CB Build 2")!;
        Assert.Equal("CB", s.Position);
        Assert.Equal(92, s.Floors.S["def_awareness"]);
        Assert.Equal("CB Build 2", RoleRegistry.Get("CB Build 2-Sub")!.SubOf);
        Assert.Equal(new[] { "CB", "CB Build 2" },
            PositionLayoutStore.Load().Positions.Single(p => p.Position == "CB").Builds.Select(b => b.Role));
        Assert.Null(PositionLayoutStore.LastLoadMessage);
    }

    [Fact]
    public void Invalid_Edits_Are_Not_Saved()
    {
        var edits = PositionsApply.Read(PositionLayout.BuiltIn(), out _);
        Replace(edits, "CB", 0, b => WithFirstPick(b, 150));
        var ex = Assert.Throws<InvalidDataException>(() => PositionsApply.Save(edits));
        Assert.Contains("outside 1–99", ex.Message);
        Assert.Empty(RoleRegistry.UserRoles);
        Assert.False(File.Exists(PositionLayoutStore.DefaultPath));
    }

    [Fact]
    public void A_Layout_Naming_A_Missing_Role_Falls_Back_To_The_Built_In_Layout()
    {
        File.WriteAllText(PositionLayoutStore.DefaultPath,
            """{ "Positions": [{ "Position": "CB", "Builds": [{ "Name": "x", "Role": "No Such Role" }] }] }""");
        var layout = PositionLayoutStore.Load();
        Assert.Contains("No Such Role", PositionLayoutStore.LastLoadMessage);
        Assert.Equal(PositionLayout.BuiltIn().Positions.Count, layout.Positions.Count);
    }
}
