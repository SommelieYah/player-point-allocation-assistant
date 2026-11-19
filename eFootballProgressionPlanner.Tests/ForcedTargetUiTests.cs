using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Forced targets in the UI: Overview → Forced targets (card override) and Role editor → Forced targets
/// (role list). Temp efp root, roles file and forced_targets.json. Screenshots: %TEMP%/efp_forced_snaps.
/// </summary>
[Collection("EngineGlobals")]
public class ForcedTargetUiTests
{
    static readonly string SnapDir = Path.Combine(Path.GetTempPath(), "efp_forced_snaps");

    [AvaloniaFact]
    public void Overview_Customise_Add_Reorder_Remove_And_Back_To_Role()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_ftui_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), Path.Combine(root, "Imports", "players.csv"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        ForcedTargetStore.PathOverride = Path.Combine(root, "forced_targets.json");
        ForcedTargetStore.ClearCache();
        RoleRegistry.ClearUserRoles();
        int prevBoost = ProgressionEngine.ManagerBoost;
        Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;

        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1750, Height = 1400 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            WaitIdle(vm);
            vm.SelectNavItemCommand.Execute("CMF");
            WaitIdle(vm);
            var row = vm.Rows.First(r => r.Player.ProgressionPoints >= 40 && r.Player.GetAttr("speed") <= 85);
            var pid = row.Player.PlayerId;
            int speed = row.Player.GetAttr("speed");
            vm.SelectedRow = row;
            WaitIdle(vm);

            var box = w.GetVisualDescendants().OfType<Border>().First(b => b.Name == "OverviewForcedTargets");
            Assert.True(box.IsVisible);
            Assert.True(vm.SelectedForcedIsRole);
            Assert.Empty(vm.SelectedForcedTargets);
            Assert.Equal("None for CMF: normal planning", vm.SelectedForcedSourceText);
            Assert.False(row.Result!.UsedForcedTargets);

            // Customise: CMF has no role targets, so the card starts with an empty override
            vm.CustomiseForcedTargetsCommand.Execute(null);
            WaitIdle(vm);
            Assert.True(vm.SelectedForcedIsCustom);
            Assert.Equal("Customised for this card: none (normal planning)", vm.SelectedForcedSourceText);
            Assert.NotNull(ForcedTargetStore.TryGet(pid, "CMF"));

            // Add speed and acceleration
            vm.NewForcedAttribute = "speed";
            vm.NewForcedValue = speed + 8;
            vm.AddForcedTargetCommand.Execute(null);
            WaitIdle(vm);
            vm.NewForcedAttribute = "acceleration";
            vm.NewForcedValue = 90;
            vm.AddForcedTargetCommand.Execute(null);
            WaitIdle(vm);
            Assert.Equal(new[] { $"1. Speed {speed + 8}", "2. Acceleration 90" }, vm.SelectedForcedTargets.Select(t => t.Label));
            Assert.Equal(pid, vm.SelectedRow!.Player.PlayerId);   // still selected after the re-plan
            var res = vm.SelectedRow.Result!;
            Assert.Equal("card", res.ForcedTargetsSource);
            Assert.True(vm.SelectedRow.UsedForcedTargets);
            Assert.True(res.FinalAttributes["speed"] >= speed + 8);
            Assert.Contains(res.AllocationLog, l => l == "--- Forced targets (card) ---");
            Assert.Equal($"speed {speed + 8} → acceleration 90", ForcedTargetStore.Describe(ForcedTargetStore.TryGet(pid, "CMF")!));
            Assert.Contains(w.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("forced-chip") && b.IsVisible);
            Snap(w, box, "overview_forced_targets");

            // Reorder: acceleration first
            vm.MoveForcedTargetUpCommand.Execute(vm.SelectedForcedTargets[1]);
            WaitIdle(vm);
            Assert.Equal(new[] { "acceleration", "speed" }, vm.SelectedForcedTargets.Select(t => t.Attribute));
            Assert.Equal("acceleration", ForcedTargetStore.TryGet(pid, "CMF")![0].Attribute);

            // Adding an attribute already in the list replaces it (moves to the end)
            vm.NewForcedAttribute = "acceleration";
            vm.NewForcedValue = 88;
            vm.AddForcedTargetCommand.Execute(null);
            WaitIdle(vm);
            Assert.Equal(new[] { "speed", "acceleration" }, vm.SelectedForcedTargets.Select(t => t.Attribute));
            Assert.Equal(88, vm.SelectedForcedTargets[1].Target);

            // Remove one
            vm.RemoveForcedTargetCommand.Execute(vm.SelectedForcedTargets[0]);
            WaitIdle(vm);
            Assert.Equal("acceleration 88", Assert.Single(ForcedTargetStore.TryGet(pid, "CMF")!).ToString());

            // Back to the role's (none): override removed, plan back to normal
            vm.UseRoleForcedTargetsCommand.Execute(null);
            WaitIdle(vm);
            Assert.Null(ForcedTargetStore.TryGet(pid, "CMF"));
            Assert.True(vm.SelectedForcedIsRole);
            Assert.False(vm.SelectedRow!.Result!.UsedForcedTargets);
            var plain = new ProgressionEngine().Allocate(vm.SelectedRow.Player, "CMF");
            Assert.Equal(plain.ScoreAfter, vm.SelectedRow.Result.ScoreAfter);
            Assert.True(File.Exists(ForcedTargetStore.PathOverride));
        }
        finally
        {
            w?.Close();
            RoleRegistry.ClearUserRoles();
            CsvPlayerLoader.RootOverride = null;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
            ForcedTargetStore.PathOverride = null;
            ForcedTargetStore.ClearCache();
            ProgressionEngine.ManagerBoost = prevBoost;
            try { Directory.Delete(Path.GetDirectoryName(root)!, recursive: true); } catch { }
        }
    }

    [AvaloniaFact]
    public void Role_Editor_Adds_Orders_And_Saves_Forced_Targets()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"efp_roles_forced_{Guid.NewGuid():N}.json");
        UserRolesStore.PathOverride = tmp;
        RoleRegistry.ClearUserRoles();
        Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        RoleEditorWindow? window = null;
        try
        {
            var players = new CsvPlayerLoader().Load(Path.Combine(FixturesDir(), "players_invented.csv"));
            var vm = new RoleEditorViewModel(players, "CMF");
            window = new RoleEditorWindow(vm) { Width = 1440, Height = 1200 };
            window.Show();
            Pump();
            Assert.Empty(vm.ForcedTargets);
            Assert.False(vm.IsDirty);

            vm.AddForcedTargetCommand.Execute(null);
            vm.AddForcedTargetCommand.Execute(null);
            Assert.Equal(new[] { "speed", "acceleration" }, vm.ForcedTargets.Select(r => r.Attr));
            vm.ForcedTargets[0].Value = 92;
            vm.ForcedTargets[1].Value = 88;
            vm.ForcedTargets[1].MoveUpCommand.Execute(null);
            Assert.Equal(new[] { "acceleration", "speed" }, vm.ForcedTargets.Select(r => r.Attr));
            vm.RecheckNow();
            Pump();
            Assert.True(vm.IsDirty);
            var section = window.GetVisualDescendants().OfType<Border>().First(b => b.Name == "ForcedTargetsSection");
            Assert.True(section.IsVisible);
            Snap(window, section, "role_editor_forced_targets");

            vm.SaveCommand.Execute(null);
            Pump();
            Assert.False(vm.IsDirty);
            Assert.Equal(RoleOrigin.Modified, RoleRegistry.OriginOf("CMF"));
            Assert.Equal(new[] { "acceleration 88", "speed 92" },
                ProgressionEngine.GetRoleForcedTargets("CMF").Select(t => t.ToString()));
            Assert.Contains("\"ForcedTargets\"", File.ReadAllText(tmp));

            // Every card planned for CMF now uses them
            var card = players.First(p => p.ProgressionPoints >= 40);
            Assert.Equal("role", new ProgressionEngine().Allocate(card, "CMF").ForcedTargetsSource);

            // Removing them all saves the role without the property
            vm.ForcedTargets[0].RemoveRowCommand.Execute(null);
            vm.ForcedTargets[0].RemoveRowCommand.Execute(null);
            vm.RecheckNow();
            vm.SaveCommand.Execute(null);
            Pump();
            Assert.Empty(ProgressionEngine.GetRoleForcedTargets("CMF"));
            Assert.Null(RoleRegistry.Get("CMF")!.ForcedTargets);
            vm.Dispose();
        }
        finally
        {
            window?.Close();
            RoleRegistry.ClearUserRoles();
            UserRolesStore.PathOverride = null;
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    [AvaloniaFact]
    public void Role_Editor_Opens_Every_Built_In_Role_Unchanged()
    {
        RoleRegistry.ClearUserRoles();
        var vm = new RoleEditorViewModel(Array.Empty<Player>(), "CB");
        foreach (var r in vm.Roles.Select(x => x.Name).ToList())
        {
            vm.SelectedRole = vm.Roles.First(x => x.Name == r);
            Pump();
            Assert.Equal(r, vm.Name);
            Assert.Empty(vm.ForcedTargets);
            Assert.False(vm.IsDirty, $"{r} should open without changes");
        }
        vm.Dispose();
    }

    static void Snap(Window w, Control target, string name)
    {
        target.BringIntoView();
        Pump();
        var frame = w.CaptureRenderedFrame();
        if (frame == null) return;
        Directory.CreateDirectory(SnapDir);
        frame.Save(Path.Combine(SnapDir, name + ".png"));
    }

    static void Pump()
    {
        for (int i = 0; i < 4; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    static void WaitIdle(MainViewModel vm)
    {
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
        while (vm.IsBusy && sw.Elapsed < TimeSpan.FromMinutes(3))
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(25);
        }
        Pump();
        Assert.False(vm.IsBusy);
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
