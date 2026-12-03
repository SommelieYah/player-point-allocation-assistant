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
/// The First 23 team sheet follows the editor boxes end to end (Preview, then Auto Best/Save), and a
/// box conflict clears the sheet instead of showing a stale saved squad. Temp efp root/settings.
/// </summary>
[Collection("EngineGlobals")]
[Trait("Category", "TimingUi")] // mouse-hover/async timing: skipped on slow CI machines, run locally
public class First23BoxBuildUiTests
{
    [AvaloniaFact]
    public void Team_Sheet_Follows_The_Boxes()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_f23_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), Path.Combine(root, "Imports", "players.csv"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        int prevBoost = ProgressionEngine.ManagerBoost;

        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1750, Height = 900 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            WaitIdle(vm);
            vm.FilterNaturalOnly = true;
            vm.FilterTrainableOnly = true;          // enough cards for every seat in the small fixture
            WaitIdle(vm);

            vm.EditFirst23ProfileCommand.Execute(First23SlotsStore.GetActiveProfileId());
            WaitIdle(vm);

            // Every-role mode (the Positions mode has its own test): 4 at the back + 2 DMF, one AMF-Speed,
            // CF-Pace with two cut-in wingers
            vm.AutoBestUsePositions = false;
            var allow = new HashSet<string>(new[]
            {
                "CB", "LB-Def", "RB-Def", "DMF-Def", "DMF-Pivot", "DMF-Launch",
                "AMF", "AMF-Pass", "AMF-Drib", "AMF-Speed", "LMF-Def", "RMF-Def",
                "CF-Pace", "LWF-Cut", "RWF-Cut", "CF-Drib", "CF-Bal",
            }, StringComparer.OrdinalIgnoreCase);
            var xi = new HashSet<string>(new[]
            {
                "CB", "LB-Def", "RB-Def", "DMF-Def", "DMF-Pivot", "AMF-Speed", "CF-Pace", "LWF-Cut", "RWF-Cut",
            }, StringComparer.OrdinalIgnoreCase);
            foreach (var o in vm.AutoBestDefRoleOptions.Concat(vm.AutoBestMidRoleOptions).Concat(vm.AutoBestAttRoleOptions))
            {
                o.Allowed = allow.Contains(o.Role);
                o.ForceInXi = xi.Contains(o.Role);
            }
            vm.AutoBestDef = 6; vm.AutoBestDmfs = 2; vm.AutoBestDefWingers = 2;
            vm.AutoBestMid = 1; vm.AutoBestMidWingers = 0;
            vm.AutoBestAtt = 3; vm.AutoBestAttWingers = 2;
            Assert.False(vm.HasAutoBestShapeIssue, vm.AutoBestShapeIssue);

            // Preview builds from the boxes
            RunAsync(vm.RefreshFirst23EditorPreviewCommand.ExecuteAsync(null));
            var roles = vm.First23PreviewStarters.Select(s => s.Role).ToList();
            Assert.Equal(11, roles.Count);
            Assert.Equal(2, roles.Count(r => r.StartsWith("DMF")));
            Assert.Equal(new[] { "DMF-Def", "DMF-Pivot" }, roles.Where(r => r.StartsWith("DMF")).OrderBy(r => r));
            Assert.DoesNotContain("CMF", roles);
            Assert.All(xi, r => Assert.Contains(r, roles));
            Assert.Equal(12, vm.First23PreviewSubs.Count);

            // Auto Best saves the same shape
            RunAsync(vm.BuildAutoBestFirst23Command.ExecuteAsync(null));
            WaitIdle(vm);
            var saved = vm.First23PreviewStarters.Select(s => s.Role).ToList();
            Assert.Equal(2, saved.Count(r => r.StartsWith("DMF")));
            Assert.DoesNotContain("CMF", saved);

            // The reported mistake (MID 2 → 12 players): clear sheet + red note, never the old squad
            vm.AutoBestMid = 2;
            Assert.True(vm.HasAutoBestShapeIssue);
            Assert.Contains("12 players", vm.AutoBestShapeIssue);
            RunAsync(vm.RefreshFirst23EditorPreviewCommand.ExecuteAsync(null));
            Assert.Empty(vm.First23PreviewStarters);
            Assert.StartsWith("Fix the boxes first", vm.First23EditorStatus);
            Snap(w, "first23_boxes_conflict");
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

    internal static void RunAsync(Task t)
    {
        var sw = Stopwatch.StartNew();
        while (!t.IsCompleted && sw.Elapsed < TimeSpan.FromMinutes(3))
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(20);
        }
        Assert.True(t.IsCompleted, "First 23 build did not finish in 3 minutes");
        t.GetAwaiter().GetResult();
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
    }

    /// <summary>
    /// Idle = not busy for longer than the filter-change debounce (MainViewModel.AutoRebuildShortlistsAsync:
    /// 450 ms, +600 ms if a build is running); a single "not busy" check could pass before that rebuild started.
    /// </summary>
    internal static void WaitIdle(MainViewModel vm)
    {
        UiWait.Idle(vm, TimeSpan.FromMinutes(3));
    }

    static void Snap(Avalonia.Controls.Window w, string name)
    {
        for (int i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
        var frame = w.CaptureRenderedFrame();
        if (frame == null) return;
        var dir = Path.Combine(Path.GetTempPath(), "efp_f23_snaps");
        Directory.CreateDirectory(dir);
        frame.Save(Path.Combine(dir, $"{name}.png"));
    }

    internal static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
