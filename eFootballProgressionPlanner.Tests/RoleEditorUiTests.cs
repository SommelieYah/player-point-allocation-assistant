using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

[assembly: AvaloniaTestApplication(typeof(eFootballProgressionPlanner.Tests.HeadlessAppBuilder))]

namespace eFootballProgressionPlanner.Tests;

/// <summary>Headless Avalonia app (real Skia rendering so screenshots can be captured).</summary>
public class HeadlessAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .WithInterFont() // same bundled font as the app, so text measurements match on every machine
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>
/// Drives the real role editor window headlessly: edit a built-in, save as override, create a custom role,
/// delete it, reset the override. Uses a temp roles.user.json; never touches the user's real file.
/// Screenshots go to Exports/debug/role_editor_*.png for visual review.
/// </summary>
[Collection("EngineGlobals")]
public class RoleEditorUiTests
{
    [AvaloniaFact]
    public void Edit_Save_Custom_Delete_Reset_RoundTrip()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"efp_roles_{Guid.NewGuid():N}.json");
        UserRolesStore.PathOverride = tmp;
        RoleRegistry.ClearUserRoles();
        int prevBoost = ProgressionEngine.ManagerBoost;
        ProgressionEngine.ManagerBoost = 3;
        RoleEditorWindow? window = null;
        // Render like the app's dark theme (headless defaults to Light)
        Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        try
        {
            var players = new CsvPlayerLoader().Load(Path.Combine(FixturesDir(), "players_invented.csv"));
            var vm = new RoleEditorViewModel(players, "CF-Bal");
            window = new RoleEditorWindow(vm) { Width = 1440, Height = 900 };
            window.Show();

            var cf = vm.PreviewPlayers.First(p => p.Player.Position == "CF" && p.Player.ProgressionPoints > 0);
            vm.PreviewPlayer = cf;
            Pump();
            Snap(window, "1_cf_bal_loaded");

            // Loaded the built-in correctly
            Assert.Equal("CF-Bal", vm.Name);
            Assert.False(vm.IsNameEditable);
            Assert.False(vm.IsDirty);
            Assert.Contains(vm.FloorsS, r => r.Attr == "balance" && r.Value == 95);
            Assert.NotEmpty(vm.PreviewSummary);
            Assert.NotEmpty(vm.PreviewFloors);

            // Edit: balance S 95 → 90, turn on Momentum Dribbling
            vm.FloorsS.First(r => r.Attr == "balance").Value = 90;
            vm.SkillRules.First(t => t.Id == SkillRuleCatalog.MomentumDribbling).IsOn = true;
            Assert.StartsWith("Strong, balanced striker", vm.Summary);
            vm.Summary = "My balanced striker";
            vm.RecheckNow();
            Pump();
            Assert.True(vm.IsDirty);
            Assert.True(vm.CanSave);
            // balance is S 90 + A 95 → one row, engine uses 95
            var bal = Assert.Single(vm.PreviewFloors, f => f.Attr == "balance");
            Assert.Equal("S+A", bal.Band);
            Assert.Equal(95, bal.BaseFloor);
            Snap(window, "2_cf_bal_edited");

            // Save → override
            vm.SaveCommand.Execute(null);
            Pump();
            Assert.False(vm.IsDirty);
            Assert.Equal(RoleOrigin.Modified, RoleRegistry.OriginOf("CF-Bal"));
            Assert.Equal(90, ProgressionEngine.GetPriorityFloors("CF-Bal", "S")["balance"]);
            Assert.True(RoleRegistry.Get("CF-Bal")!.HasSkillRule(SkillRuleCatalog.MomentumDribbling));
            Assert.Equal("My balanced striker", RoleRegistry.Get("CF-Bal")!.Summary);
            Assert.Equal("CF-Bal: My balanced striker", MainViewModel.RoleTip("CF-Bal"));
            Assert.True(File.Exists(tmp));
            Assert.Contains("\"CF-Bal\"", File.ReadAllText(tmp));

            // New custom role from it
            vm.NewFromCurrentCommand.Execute(null);
            Pump();
            Assert.True(vm.IsNameEditable);
            vm.Name = "CF-Poacher";
            vm.FloorsS.Clear();
            vm.AddFloorSCommand.Execute(null);
            vm.FloorsS[0].Attr = "finishing";
            vm.FloorsS[0].Value = 92;
            vm.RecheckNow();
            Pump();
            Assert.Empty(vm.Errors);
            vm.SaveCommand.Execute(null);
            Pump();
            Assert.Equal(RoleOrigin.Custom, RoleRegistry.OriginOf("CF-Poacher"));
            Assert.Contains("CF-Poacher", ProgressionEngine.AllMethodologies);
            Assert.Equal("ATT", RoleRegistry.Get("CF-Poacher")!.Line);
            var result = new ProgressionEngine().Allocate(cf.Player, "CF-Poacher", 60);
            Assert.True(result.PointsUsed > 0);
            Snap(window, "3_custom_saved");

            // Errors block saving: duplicate name
            vm.Name = "CF-Pace";
            vm.RecheckNow();
            Assert.Contains(vm.Errors, e => e.Contains("already called"));
            Assert.False(vm.CanSave);
            Snap(window, "4_duplicate_name_error");
            vm.RevertCommand.Execute(null);

            // Delete custom
            vm.DeleteOrResetCommand.Execute(null);
            Pump();
            Assert.False(RoleRegistry.Exists("CF-Poacher"));

            // Reset the override
            vm.RevealRole("CF-Bal");   // unfold its position
            vm.SelectedRole = vm.Roles.First(r => r.Name == "CF-Bal");
            Pump();
            Assert.Equal("Reset to built-in", vm.DeleteResetLabel);
            vm.DeleteOrResetCommand.Execute(null);
            Pump();
            Assert.Equal(RoleOrigin.BuiltIn, RoleRegistry.OriginOf("CF-Bal"));
            Assert.Equal(95, ProgressionEngine.GetPriorityFloors("CF-Bal", "S")["balance"]);
            Assert.Empty(RoleRegistry.UserRoles);
        }
        finally
        {
            window?.Close();
            RoleRegistry.ClearUserRoles();
            UserRolesStore.PathOverride = null;
            ProgressionEngine.ManagerBoost = prevBoost;
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    [AvaloniaFact]
    public void Unsaved_Changes_Block_Switching_Until_Resolved()
    {
        RoleRegistry.ClearUserRoles();
        var vm = new RoleEditorViewModel(Array.Empty<Player>(), "CB");
        vm.FloorsS[0].Value = 80;
        Assert.True(vm.IsDirty);
        vm.RevealRole("GK");   // unfold its position
        vm.SelectedRole = vm.Roles.First(r => r.Name == "GK");
        Pump();
        Assert.True(vm.ShowUnsavedBanner);
        Assert.Equal("CB", vm.Name);            // still on CB
        Assert.Equal(80, vm.FloorsS[0].Value);  // draft kept

        vm.DiscardAndContinueCommand.Execute(null);
        Pump();
        Assert.Equal("GK", vm.Name);            // moved on after discard
        Assert.False(vm.IsDirty);
        Assert.Empty(RoleRegistry.UserRoles);
        vm.Dispose();
    }

    static void Pump()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    static void Snap(Avalonia.Controls.Window w, string name)
    {
        Pump();
        var frame = w.CaptureRenderedFrame();
        if (frame == null) return;
        var dir = Path.Combine(CsvPlayerLoader.GetExportsDirectory(), "debug");
        Directory.CreateDirectory(dir);
        frame.Save(Path.Combine(dir, $"role_editor_{name}.png"));
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
