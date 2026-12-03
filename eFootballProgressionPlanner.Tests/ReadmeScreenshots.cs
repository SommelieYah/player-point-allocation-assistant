using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Opt-in tool, not a check: regenerates the README screenshots from the FICTIONAL cards in
/// Docs/screenshots-data/sample_players.csv. Does nothing unless
/// README_SCREENSHOTS=1. Raw frames go to $README_SCREENSHOTS_OUT (default /tmp/readme_shots);
/// Tools/crop_readme_screenshots.py then crops/compresses them into Docs/images/.
///   README_SCREENSHOTS=1 dotnet test eFootballProgressionPlanner.Tests -c Release --filter "FullyQualifiedName~ReadmeScreenshots"
/// </summary>
[Collection("EngineGlobals")]
[Trait("Category", "TimingUi")]
public class ReadmeScreenshots
{
    static bool Enabled => Environment.GetEnvironmentVariable("README_SCREENSHOTS") == "1";
    static string OutDir => Environment.GetEnvironmentVariable("README_SCREENSHOTS_OUT") is { Length: > 0 } d ? d : Path.Combine(Path.GetTempPath(), "readme_shots");

    [AvaloniaFact]
    public void Capture()
    {
        if (!Enabled) return;
        Directory.CreateDirectory(OutDir);

        // --- Welcome panel: empty data folder ---
        var empty = NewRoot(withData: false);
        var w0 = new MainWindow { Width = 1600, Height = 900 };
        w0.Show();
        WaitIdle((MainViewModel)w0.DataContext!);
        Save(w0, "welcome");
        ((MainViewModel)w0.DataContext!).DetachFromRoleRegistry();
        w0.Close();

        // --- Main window with fictional data ---
        NewRoot(withData: true);
        var w = new MainWindow { Width = 1600, Height = 900 };
        w.Show();
        var vm = (MainViewModel)w.DataContext!;
        WaitIdle(vm);
        vm.SelectedMethodology = "LWF-Cut";
        WaitIdle(vm);
        var row = vm.Rows.FirstOrDefault(r => r.Player.Boosters.Count > 0 && r.Player.ProgressionPoints > 0)
                  ?? vm.Rows.First(r => r.Player.ProgressionPoints > 0);
        vm.SelectedRow = row;
        Pump(400);
        vm.CustomiseForcedTargetsCommand.Execute(null);
        vm.NewForcedAttribute = "speed";
        vm.NewForcedValue = 92;
        vm.AddForcedTargetCommand.Execute(null);
        WaitIdle(vm);
        vm.SelectedMethodology = "All";
        WaitIdle(vm);
        var heroRow = vm.Rows.FirstOrDefault(r => r.Player.PlayerId == row.Player.PlayerId && r.Methodology == "LWF-Cut");
        if (heroRow == null)
        {
            // The All view lists one row per card; fall back to the role view that holds the forced target
            vm.SelectedMethodology = "LWF-Cut";
            WaitIdle(vm);
            heroRow = vm.Rows.First(r => r.Player.PlayerId == row.Player.PlayerId);
        }
        vm.SelectedRow = heroRow;
        Pump(7000);                      // let the "saved" toast fade
        Save(w, "main");

        // Boosters tab
        var tabs = w.GetVisualDescendants().OfType<TabControl>().First(t => t.Classes.Contains("inspector-tabs"));
        tabs.SelectedIndex = 1;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < TimeSpan.FromSeconds(20) && vm.IsBusy) Pump(100);
        Pump(4000);
        Save(w, "boosters");
        tabs.SelectedIndex = 0;

        // Filters flyout with an attribute rule
        vm.NewRuleField = vm.AttributeRuleFields.First(f => f.Key == "speed");
        vm.NewRuleOp = "≥";
        vm.NewRuleValueText = "85";
        vm.AddAttributeRuleCommand.Execute(null);
        WaitIdle(vm);
        var fb = w.FindControl<Button>("FiltersButton")!;
        fb.Flyout!.ShowAt(fb);
        Pump(800);
        Save(w, "filters");
        fb.Flyout.Hide();
        vm.ClearAttributeRulesCommand.Execute(null);
        WaitIdle(vm);

        // First 23 editor + preview
        vm.EditFirst23ProfileCommand.Execute(First23SlotsStore.GetActiveProfileId());
        sw.Restart();
        Pump(500);
        while (sw.Elapsed < TimeSpan.FromMinutes(2) && vm.IsBusy) Pump(100);
        Pump(1500);
        Save(w, "first23");
        vm.CloseFirst23EditorCommand.Execute(null);
        WaitIdle(vm);

        // Settings window
        var sWin = new SettingsWindow(new SettingsViewModel(vm)) { Width = 760, Height = 900 };
        sWin.Show(w);
        Pump(800);
        Save(sWin, "settings");
        sWin.Close();

        // Display window (gear → Display…)
        w.OpenDisplay();
        Pump(800);
        if (w.OpenDisplayWindow is { } dWin) { Save(dWin, "display"); dWin.Close(); }
        WaitIdle(vm);

        // Role editor: forced targets + body profiles
        var evm = new RoleEditorViewModel(vm.PlayersForTools, "LWF-Cut", vm.Log);
        var rWin = new RoleEditorWindow(evm) { Width = 1440, Height = 1000 };
        rWin.Show(w);
        Pump(800);
        var prev = evm.PreviewPlayers.FirstOrDefault(pp => pp.Player.PlayerId == row.Player.PlayerId);
        if (prev != null) evm.PreviewPlayer = prev;   // preview a winger, not the first card in the list
        evm.AddForcedTargetCommand.Execute(null);
        Pump(400);
        rWin.FindControl<Border>("ForcedTargetsSection")?.BringIntoView();
        Pump(600);
        Save(rWin, "role_editor_forced");
        var exp = rWin.FindControl<Expander>("BodyProfilesExpander");
        if (exp != null) { exp.IsExpanded = true; Pump(400); exp.BringIntoView(); }
        if (evm.BodyProfiles.ProfileNames.Contains("CentreBack")) evm.BodyProfiles.SelectedProfileName = "CentreBack";
        Pump(800);
        Save(rWin, "role_editor_body");
        rWin.Close();

        vm.DetachFromRoleRegistry();
        w.Close();
        ResetOverrides();
    }

    static string NewRoot(bool withData)
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_readme_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        if (withData)
            File.Copy(Path.Combine(ProjectDir(), "Docs", "screenshots-data", "sample_players.csv"),
                Path.Combine(root, "Imports", "sample_players.csv"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        return root;
    }

    static void ResetOverrides()
    {
        CsvPlayerLoader.RootOverride = null;
        AppSettings.PathOverride = null;
        UserRolesStore.PathOverride = null;
        RoleRegistry.ClearUserRoles();
    }

    static void Save(TopLevel t, string name)
    {
        Pump(200);
        t.CaptureRenderedFrame()?.Save(Path.Combine(OutDir, name + ".png"));
    }

    static void WaitIdle(MainViewModel vm)
    {
        UiWait.Idle(vm, TimeSpan.FromMinutes(3));
    }

    static void Pump(int ms)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
    }

    static string ProjectDir([CallerFilePath] string thisFile = "") =>
        Path.GetDirectoryName(Path.GetDirectoryName(thisFile)!)!;
}
