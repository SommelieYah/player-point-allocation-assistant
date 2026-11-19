using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// The real main window reacts to role saves: new custom role appears in the dropdown and left nav,
/// its grid ranks cards, and deleting it while selected falls back to All.
/// Runs in a temp efp root (Imports/Settings/Exports) with temp settings + roles files.
/// </summary>
[Collection("EngineGlobals")]
public class MainWindowRolesUiTests
{
    [AvaloniaFact]
    public void Custom_Role_Appears_Ranks_And_Disappears()
    {
        _realExports = CsvPlayerLoader.GetExportsDirectory(); // before the root override
        var root = Path.Combine(Path.GetTempPath(), "efp_ui_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), Path.Combine(root, "Imports", "players.csv"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        int prevBoost = ProgressionEngine.ManagerBoost;
        Application.Current!.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;

        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1600, Height = 900 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            WaitIdle(vm);
            Assert.True(vm.PlayersForTools.Count > 100);
            Assert.DoesNotContain("CF-Poacher", vm.Methodologies);

            // Save a custom role (what the editor's Save does)
            var basis = RoleRegistry.Get("CF-Pace")!;
            var poacher = new RoleDefinition
            {
                Name = "CF-Poacher",
                Position = "CF",
                Family = ProgressionEngine.RoleFamily.Attack,
                Floors = new RoleBands
                {
                    S = new() { ["finishing"] = 92, ["att_awareness"] = 92 },
                    A = new() { ["acceleration"] = 90 },
                    B = new() { ["ball_control"] = 88 },
                },
                SkillRules = new[] { SkillRuleCatalog.LongRangeShooting, SkillRuleCatalog.PhenomenalFinishing },
                ResidualSinks = basis.ResidualSinks,
                StageTargets = basis.StageTargets,
                CompletionWeights = basis.CompletionWeights,
                AbWeights = basis.AbWeights,
                BodyFitProfile = "PaceAttacker",
            };
            UserRolesStore.Save(new[] { poacher });
            WaitIdle(vm);

            Assert.Contains("CF-Poacher", vm.Methodologies);
            var att = vm.RoleNavGroups.First(g => g.Id == "nav:ATT");
            Assert.Contains(att.Children, c => c.Id == "CF-Poacher");

            vm.SelectedMethodology = "CF-Poacher";
            WaitIdle(vm);
            Assert.NotEmpty(vm.Rows);
            Assert.All(vm.Rows.Take(5), r => Assert.Equal("CF-Poacher", r.Methodology));
            Snap(w, "main_custom_role_grid");

            // Delete while selected → falls back to All
            UserRolesStore.Save(Array.Empty<RoleDefinition>());
            WaitIdle(vm);
            Assert.DoesNotContain("CF-Poacher", vm.Methodologies);
            Assert.Equal("All", vm.SelectedMethodology);
        }
        finally
        {
            w?.Close();
            RoleRegistry.ClearUserRoles();
            CsvPlayerLoader.RootOverride = null;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
            ProgressionEngine.ManagerBoost = prevBoost;
            try { Directory.Delete(Path.GetDirectoryName(root)!, recursive: true); } catch { }
        }
    }

    /// <summary>Pump the UI dispatcher until the VM finishes background builds (or 3 min).</summary>
    static void WaitIdle(MainViewModel vm)
    {
        var sw = Stopwatch.StartNew();
        // Let posted work start (BuildAllShortlists sets IsBusy after the first await)
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
        while (vm.IsBusy && sw.Elapsed < TimeSpan.FromMinutes(3))
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(25);
        }
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
        Assert.False(vm.IsBusy, "main window still busy after 3 minutes");
    }

    string _realExports = "";

    void Snap(Avalonia.Controls.Window w, string name)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        var frame = w.CaptureRenderedFrame();
        if (frame == null) return;
        // The temp root is deleted afterwards; write next to the real debug dumps instead
        var dir = Path.Combine(_realExports, "debug");
        Directory.CreateDirectory(dir);
        frame.Save(Path.Combine(dir, $"role_editor_{name}.png"));
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
