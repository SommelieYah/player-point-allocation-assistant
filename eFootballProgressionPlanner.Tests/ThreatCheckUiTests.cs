using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// End to end: build a First 23 on the fixture, run the threat check command, get a report in Exports.
/// Optional: set THREATCHECK_REAL_ROOT to an efp folder to run it on COPIES of that folder's Imports + settings
/// (never the originals); the report is copied to THREATCHECK_OUT when set.
/// </summary>
[Collection("EngineGlobals")]
public class ThreatCheckUiTests
{
    [AvaloniaFact]
    public void Threat_Check_Writes_A_Report()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_tc_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        var realRoot = Environment.GetEnvironmentVariable("THREATCHECK_REAL_ROOT");
        var realSettings = Environment.GetEnvironmentVariable("THREATCHECK_REAL_SETTINGS");
        if (!string.IsNullOrEmpty(realRoot))
        {
            foreach (var f in Directory.GetFiles(Path.Combine(realRoot, "Imports"), "*.csv"))
                File.Copy(f, Path.Combine(root, "Imports", Path.GetFileName(f)));
            if (Directory.Exists(Path.Combine(realRoot, "Settings")))
            {
                Directory.CreateDirectory(Path.Combine(root, "Settings"));
                foreach (var f in Directory.GetFiles(Path.Combine(realRoot, "Settings"), "*.json"))
                    File.Copy(f, Path.Combine(root, "Settings", Path.GetFileName(f)));
            }
        }
        else
            File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), Path.Combine(root, "Imports", "players.csv"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        if (!string.IsNullOrEmpty(realSettings) && File.Exists(realSettings))
            File.Copy(realSettings, AppSettings.PathOverride);
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        int prevBoost = ProgressionEngine.ManagerBoost;
        MainViewModel.OpenExportedReports = false;   // never open the report in another app during tests

        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1600, Height = 900 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            WaitIdle(vm);

            if (string.IsNullOrEmpty(realRoot))
            {
                vm.FilterTrainableOnly = true;
                WaitIdle(vm);
                vm.EditFirst23ProfileCommand.Execute(First23SlotsStore.GetActiveProfileId());
                WaitIdle(vm);
                vm.AutoBestDef = 6; vm.AutoBestDmfs = 2; vm.AutoBestDefWingers = 2;
                vm.AutoBestMid = 1; vm.AutoBestMidWingers = 0;
                vm.AutoBestAtt = 3; vm.AutoBestAttWingers = 2;
                Run(vm.BuildAutoBestFirst23Command.ExecuteAsync(null));
                WaitIdle(vm);
            }

            var exports = CsvPlayerLoader.GetExportsDirectory();
            var before = Directory.Exists(exports) ? Directory.GetFiles(exports, "threat_check_*.md").ToHashSet() : new HashSet<string>();
            Run(vm.ExportThreatCheckCommand.ExecuteAsync(null));
            var report = Directory.GetFiles(exports, "threat_check_*.md").Single(f => !before.Contains(f));
            var md = File.ReadAllText(report);
            Assert.Contains("# Defensive threat check", md);
            Assert.Contains("## Summary (won–lost)", md);
            Assert.Contains("| CB |", md);
            var outPath = Environment.GetEnvironmentVariable("THREATCHECK_OUT");
            if (!string.IsNullOrEmpty(outPath)) File.Copy(report, outPath, overwrite: true);
        }
        finally
        {
            w?.Close();
            RoleRegistry.ClearUserRoles();
            CsvPlayerLoader.RootOverride = null;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
            ProgressionEngine.ManagerBoost = prevBoost;
            MainViewModel.OpenExportedReports = true;
            try { Directory.Delete(Path.GetDirectoryName(root)!, recursive: true); } catch { }
        }
    }

    static void Run(Task t)
    {
        var sw = Stopwatch.StartNew();
        while (!t.IsCompleted && sw.Elapsed < TimeSpan.FromMinutes(5)) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
        Assert.True(t.IsCompleted);
        t.GetAwaiter().GetResult();
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
    }

    /// <summary>
    /// Idle = not busy for longer than the filter-change debounce. Changing a filter schedules the shortlist
    /// rebuild after a delay (MainViewModel.AutoRebuildShortlistsAsync: 450 ms, plus 600 ms if a build is
    /// running), so a single "not busy" check can pass before that rebuild has even started.
    /// </summary>
    static void WaitIdle(MainViewModel vm)
    {
        UiWait.Idle(vm, TimeSpan.FromMinutes(5));
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
