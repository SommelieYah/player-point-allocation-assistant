using System.Diagnostics;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// The Roles window (toolbar → Roles): one list grouped by position with Squad ticks, each role shown in
/// Plain words or Attributes, subs with Copy from starter, and "Same as LB" on right-hand roles.
/// </summary>
[Collection("EngineGlobals")]
public sealed class RolesWindowUiTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_roles_ui_" + Guid.NewGuid().ToString("N"));

    public RolesWindowUiTests()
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

    static void Pump(int ms)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
    }

    static (RoleEditorWindow Window, RoleEditorViewModel Vm) Open(string role, string showAs = "Plain words")
    {
        var vm = new RoleEditorViewModel(Array.Empty<Player>(), role, null, showAs);
        var w = new RoleEditorWindow(vm) { Width = 1440, Height = 1000 };
        w.Show();
        Pump(300);
        return (w, vm);
    }

    static void Select(RoleEditorViewModel vm, string role)
    {
        vm.RevealRole(role);                                                   // unfold its position (and starter)
        vm.SelectedRole = vm.Roles.Single(r => r.Name == role);
        Pump(100);
    }

    [AvaloniaFact]
    public void List_Folds_By_Position_With_Subs_Under_Their_Starter_And_Squad_Ticks()
    {
        var (w, vm) = Open("DMF-Def");
        // Every position is a heading; only the open role's position (DMF) is unfolded, subs folded
        Assert.Equal(RoleRegistry.KnownPositions.Where(p => RoleRegistry.All.Any(r => r.Position == p)),
            vm.Roles.Where(r => r.IsHeader).Select(r => r.HeaderPosition));
        Assert.Equal("GK", vm.Roles[0].HeaderPosition);
        Assert.Equal(new[] { "DMF-Def", "DMF-Pivot", "DMF-Launch", "DMF" }, vm.Roles.Where(r => r.IsRole).Select(r => r.Name));
        Assert.Equal("2 of 4 in squad", vm.Roles.Single(r => r.HeaderPosition == "DMF").Summary);
        Assert.True(Item(vm, "DMF-Def").IsSquad);
        Assert.True(Item(vm, "DMF-Launch").IsSquad);
        Assert.False(Item(vm, "DMF-Pivot").IsSquad);

        // ▸ shows a starter's subs, straight under it
        Assert.True(Item(vm, "DMF-Def").HasSubs);
        vm.ToggleSubsCommand.Execute(Item(vm, "DMF-Def"));
        var names = vm.Roles.Select(r => r.Name).ToList();
        Assert.Equal(names.IndexOf("DMF-Def") + 1, names.IndexOf("DMF-Def-Sub"));
        Assert.False(Item(vm, "DMF-Def-Sub").CanSquad);
        Assert.Equal("DMF-Def", vm.SelectedRole!.Name);                        // folding keeps the open role

        // Clicking a heading folds or unfolds it
        vm.ToggleGroupCommand.Execute(vm.Roles.Single(r => r.HeaderPosition == "CB"));
        Assert.Contains(vm.Roles, r => r.Name == "CB");
        vm.ToggleGroupCommand.Execute(vm.Roles.Single(r => r.HeaderPosition == "CB"));
        Assert.DoesNotContain(vm.Roles, r => r.Name == "CB");

        // The filter unfolds every match
        vm.RoleFilter = "Pivot";
        Assert.Equal(new[] { "DMF-Pivot", "DMF-Pivot-Sub" }, vm.Roles.Where(r => r.IsRole).Select(r => r.Name));
        vm.RoleFilter = "";
        Assert.True(Item(vm, "RB-Def").SquadLocked);                           // RB copies LB
        w.Close();
    }

    [AvaloniaFact]
    public void Plain_Words_And_Attributes_Show_The_Same_Targets()
    {
        var (w, vm) = Open("CB");
        Assert.True(vm.IsPlainWords);
        var first = vm.FloorsS[0];
        Assert.Equal("Reads the play", first.Ability!.Label);
        Assert.Equal("Elite", first.LevelName);
        Assert.StartsWith("Attributes: Defensive Awareness (Defending training also raises", first.AttributesText);

        first.Level = LevelOption.All.Single(l => l.Name == "Very strong");
        Assert.Equal(90, first.Value);
        vm.ShowAs = "Attributes";
        Assert.True(vm.IsAttributes);
        Assert.Equal("def_awareness", vm.FloorsS[0].Attr);
        Assert.Equal(90, vm.FloorsS[0].Value);                                 // same row, other view

        vm.SaveCommand.Execute(null);
        Assert.Equal(90, RoleRegistry.Get("CB")!.Floors.S["def_awareness"]);
        w.Close();
    }

    [AvaloniaFact]
    public void Squad_Ticks_Are_Saved_And_Limited_To_One_To_Three_Per_Position()
    {
        var (w, vm) = Open("DMF-Def");
        Item(vm, "DMF-Pivot").IsSquad = true;
        Assert.Equal(new[] { "DMF-Def", "DMF-Launch", "DMF-Pivot" },
            PositionLayoutStore.Load().Positions.Single(p => p.Position == "DMF").Builds.Select(b => b.Role));

        Item(vm, "DMF").IsSquad = true;                                        // a fourth: refused, tick put back
        Assert.False(Item(vm, "DMF").IsSquad);
        Assert.Contains("already has 3 squad roles", vm.StatusText);

        Item(vm, "CB").IsSquad = false;                                        // a position may have none
        Assert.False(Item(vm, "CB").IsSquad);
        Assert.Empty(PositionLayoutStore.Load().Positions.Single(p => p.Position == "CB").Builds);
        Assert.Null(PositionLayoutStore.LastLoadMessage);                      // still a valid squad file
        Assert.Equal("0 of 1 in squad", vm.Roles.Single(r => r.HeaderPosition == "CB").Summary);
        w.Close();
    }

    [AvaloniaFact]
    public void Squad_Roles_Have_A_Priority_Order_And_An_At_Most_Limit()
    {
        var (w, vm) = Open("DMF-Launch");
        Assert.True(vm.IsSquadRole);
        Assert.StartsWith("2nd of 2 DMF squad roles", vm.SquadPriorityText);
        Assert.Equal("2", Item(vm, "DMF-Launch").SquadRank);

        vm.MoveSquadEarlierCommand.Execute(null);                              // DMF-Launch first
        Assert.Equal(new[] { "DMF-Launch", "DMF-Def" },
            PositionLayoutStore.Load().Positions.Single(p => p.Position == "DMF").Builds.Select(b => b.Role));
        Assert.StartsWith("1st of 2", vm.SquadPriorityText);
        Assert.Equal("1", Item(vm, "DMF-Launch").SquadRank);

        vm.SquadMax = 1;
        Assert.Equal(1, Domain.Roles.Squad.MaxOf("DMF-Launch"));
        vm.SquadMax = null;                                                    // no limit again
        Assert.Null(Domain.Roles.Squad.MaxOf("DMF-Launch"));

        // A copying right-hand side follows its partner's order and limits, and can't be set on its own
        Select(vm, "LB-Def");
        Item(vm, "LB-Off").IsSquad = true;                                     // RB-Off joins RB (Same as LB)
        Select(vm, "LB-Off");
        vm.MoveSquadEarlierCommand.Execute(null);
        vm.SquadMax = 1;
        Assert.Equal(new[] { "RB-Off", "RB-Def" },
            PositionLayoutStore.Load().Positions.Single(p => p.Position == "RB").Builds.Select(b => b.Role));
        Assert.Equal(1, Domain.Roles.Squad.MaxOf("RB-Off"));
        Select(vm, "RB-Off");
        Assert.True(vm.SquadSettingsLocked);
        Assert.Contains("Set on LB", vm.SquadPriorityText);
        w.Close();
    }

    static RoleListItem Item(RoleEditorViewModel vm, string role)
    {
        vm.RevealRole(role);
        return vm.Roles.Single(r => r.Name == role);
    }

    [AvaloniaFact]
    public void Same_As_Lb_Copies_Lb_And_Can_Be_Unticked_To_Edit_Rb_On_Its_Own()
    {
        var (w, vm) = Open("LB-Def");
        vm.FloorsS[0].Value = 93;                                              // LB-Def Reads the play 90 → 93
        vm.SaveCommand.Execute(null);
        Assert.Equal(93, RoleRegistry.Get("RB-Def")!.Floors.S["def_awareness"]);   // RB follows

        Select(vm, "RB-Def");
        Assert.True(vm.HasCopyChoice);
        Assert.True(vm.CopiesPartner);
        vm.RecheckNow();
        Assert.Contains(vm.Errors, e => e.Contains("copies LB-Def"));
        Assert.False(vm.CanSave);

        vm.CopiesPartner = false;                                              // edit RB on its own
        Assert.False(vm.CopiesPartner);
        vm.FloorsS[0].Value = 88;
        vm.RecheckNow();
        Assert.Empty(vm.Errors);
        vm.SaveCommand.Execute(null);
        Assert.Equal(88, RoleRegistry.Get("RB-Def")!.Floors.S["def_awareness"]);
        Assert.Equal(93, RoleRegistry.Get("LB-Def")!.Floors.S["def_awareness"]);

        vm.CopiesPartner = true;                                               // ticking asks first
        Assert.True(vm.HasPendingCopy);
        vm.ConfirmCopyCommand.Execute(null);
        Assert.Equal(93, RoleRegistry.Get("RB-Def")!.Floors.S["def_awareness"]);
        Assert.Equal("RB", RoleRegistry.Get("RB-Def")!.Position);
        w.Close();
    }

    [AvaloniaFact]
    public void A_Sub_Can_Start_From_Its_Starter_And_Then_Differ()
    {
        var (w, vm) = Open("CF-Drib-Sub");
        Assert.True(vm.CanCopyFromStarter);
        vm.FloorsS.Clear();
        vm.CopyFromStarterCommand.Execute(null);
        Assert.Equal(new[] { "dribbling", "tight_possession" }, vm.FloorsS.Select(f => f.Attr));
        Assert.Equal("Super-Sub", vm.RequiredSkills[0].Text);                  // kept first
        vm.FloorsB.First(f => f.Attr == "speed").Value = 92;                   // quicker off the bench
        vm.SaveCommand.Execute(null);
        Assert.Equal(92, RoleRegistry.Get("CF-Drib-Sub")!.Floors.B["speed"]);
        Assert.Equal(88, RoleRegistry.Get("CF-Drib")!.Floors.B["speed"]);
        w.Close();
    }

    [AvaloniaFact]
    public void A_New_Cb_Who_Also_Plays_Rb_Gets_A_Sub_And_Can_Go_In_The_First_23()
    {
        var (w, vm) = Open("CB");
        vm.NewFromCurrentCommand.Execute(null);
        vm.Name = "CB-RB";
        vm.AlsoPlaysAt = "RB";
        vm.SaveCommand.Execute(null);

        var sub = RoleRegistry.Get("CB-RB-Sub");
        Assert.NotNull(sub);                                                   // saved with its own sub
        Assert.True(sub!.IsSub);
        Assert.Equal("CB-RB", sub.SubOf);
        Assert.Equal("CB", sub.Position);
        Assert.Equal("RB", sub.AlsoPlaysAt);
        Assert.Contains("Tick Squad on CB-RB", vm.StatusText);

        var item = Item(vm, "CB-RB");
        Assert.True(item.CanSquad);
        item.IsSquad = true;
        Assert.Equal(new[] { "CB", "CB-RB" },
            PositionLayoutStore.Load().Positions.Single(p => p.Position == "CB").Builds.Select(b => b.Role));

        // Two CB seats in the First 23 take one of each
        var allowed = new HashSet<string>(new[] { "GK", "GK-Sub", "CB", "CB-Sub", "CB-RB", "CB-RB-Sub", "LB-Def", "LB-Def-Sub",
            "RB-Def", "RB-Def-Sub", "DMF-Def", "DMF-Def-Sub", "AMF-Pass", "AMF-Pass-Sub", "CMF", "CMF-Sub", "LWF-Pass", "LWF-Pass-Sub",
            "RWF-Pass", "RWF-Pass-Sub", "CF-Drib", "CF-Drib-Sub" }, StringComparer.OrdinalIgnoreCase);
        var shapes = MainViewModel.EnumerateAutoBestShapes(5, 2, 3, 1, 2, 0, 2, allowed,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase), positions: true);
        Assert.NotEmpty(shapes);
        Assert.All(shapes, xi => Assert.Equal(new[] { "CB", "CB-RB" }, xi.Where(MainViewModel.F23IsCb).OrderBy(r => r)));

        // Deleting it takes it out of the squad and deletes its sub too
        Select(vm, "CB-RB");
        vm.DeleteOrResetCommand.Execute(null);
        Assert.False(RoleRegistry.Exists("CB-RB"));
        Assert.False(RoleRegistry.Exists("CB-RB-Sub"));
        Assert.Equal(new[] { "CB" }, PositionLayoutStore.Load().Positions.Single(p => p.Position == "CB").Builds.Select(b => b.Role));
        Assert.Null(PositionLayoutStore.LastLoadMessage);
        w.Close();
    }

    [AvaloniaFact]
    public void A_Starter_Without_A_Sub_Says_Why_And_Can_Create_One()
    {
        var cb = RoleRegistry.GetBuiltIn("CB")!;
        UserRolesStore.Save(new[] { new RoleDefinition
        {
            Name = "CB-Wide", Position = "CB", Family = cb.Family, Floors = cb.Floors, RequiredSkills = cb.RequiredSkills,
            ResidualSinks = cb.ResidualSinks, StageTargets = cb.StageTargets, CompletionWeights = cb.CompletionWeights, AbWeights = cb.AbWeights,
        } });
        var (w, vm) = Open("CB-Wide");
        var item = Item(vm, "CB-Wide");
        Assert.True(item.IsStarter);
        Assert.False(item.CanSquad);                                           // shown greyed out, with a reason
        Assert.Contains("Needs a sub role", item.SquadTip);
        Assert.True(vm.CanCreateSub);

        vm.CreateSubCommand.Execute(null);
        Assert.Equal("CB-Wide", RoleRegistry.Get("CB-Wide-Sub")!.SubOf);
        Assert.Equal("CB-Wide-Sub", vm.SelectedRole!.Name);                    // the new sub opens
        Assert.True(Item(vm, "CB-Wide").CanSquad);
        w.Close();
    }
}
