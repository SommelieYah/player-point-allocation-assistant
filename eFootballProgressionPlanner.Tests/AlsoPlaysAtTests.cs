using Avalonia.Headless.XUnit;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// "Card must also play [position]": a role can require a second position (DMF-Pivot: CB as well as DMF;
/// or e.g. an AMF who drops to CMF). Replaces the old CB+DMF tick, which older role files still load as.
/// </summary>
[Collection("EngineGlobals")]
public sealed class AlsoPlaysAtTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_also_" + Guid.NewGuid().ToString("N"));

    public AlsoPlaysAtTests()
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

    static Player Card(params (string Pos, string Aff)[] affinities) => new()
    {
        Name = "Test card",
        PlayerId = "t1",
        Affinities = affinities.ToDictionary(a => a.Pos, a => a.Aff),
    };

    [Fact]
    public void Dmf_Pivot_Needs_Cb_And_Dmf_In_Pitch_Order()
    {
        Assert.Equal("CB", RoleRegistry.Get("DMF-Pivot")!.AlsoPlaysAt);
        Assert.Equal(new[] { "CB", "DMF" }, ProgressionEngine.RolePositions("DMF-Pivot"));
        Assert.Equal(new[] { "DMF" }, ProgressionEngine.RolePositions("DMF-Def"));
        Assert.False(Card(("DMF", "N")).IsNaturalOrTrainable("DMF-Pivot", includeTrainable: true));
        Assert.True(Card(("DMF", "N"), ("CB", "T")).IsNaturalOrTrainable("DMF-Pivot", includeTrainable: true));
        Assert.False(Card(("DMF", "N"), ("CB", "T")).IsNaturalOrTrainable("DMF-Pivot", includeTrainable: false));
    }

    [Fact]
    public void Old_Role_Files_With_The_Cb_Dmf_Tick_Still_Load()
    {
        var roles = RoleRegistry.Parse("""
            { "Roles": [ { "Name": "Old Pivot", "Position": "DMF", "Family": "Defence", "RequiresDualCbDmfAffinity": true,
                           "Floors": { "S": { "def_awareness": 90 } } } ] }
            """, "test");
        Assert.Equal("CB", roles[0].SecondPosition);
        Assert.DoesNotContain("AlsoPlaysAt", RoleRegistry.Serialize(new[] { RoleRegistry.Get("DMF-Def")! }));
    }

    [AvaloniaFact]
    public void Any_Position_Can_Be_Required_From_The_Roles_Window()
    {
        var vm = new RoleEditorViewModel(Array.Empty<Player>(), "DMF-Pivot");
        Assert.Equal("CB", vm.AlsoPlaysAt);
        Assert.Equal(RoleRegistry.KnownPositions.Length + 1, vm.AlsoPlaysAtOptions.Count);
        vm.RevealRole("AMF-Pass");   // unfold its position
        vm.SelectedRole = vm.Roles.Single(r => r.Name == "AMF-Pass");
        Assert.Equal(RoleEditorViewModel.AlsoPlaysAtNone, vm.AlsoPlaysAt);
        vm.AlsoPlaysAt = "CMF";                                               // an AMF who drops to CMF
        vm.SaveCommand.Execute(null);
        Assert.Equal("CMF", RoleRegistry.Get("AMF-Pass")!.AlsoPlaysAt);
        Assert.Equal(new[] { "CMF", "AMF" }, ProgressionEngine.RolePositions("AMF-Pass"));
        Assert.False(Card(("AMF", "N")).IsNaturalOrTrainable("AMF-Pass", includeTrainable: true));
        Assert.True(Card(("AMF", "N"), ("CMF", "N")).IsNaturalOrTrainable("AMF-Pass", includeTrainable: false));
        vm.Dispose();
    }
}
