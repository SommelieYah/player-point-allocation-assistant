using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Clicking around while shortlists build (v1.0.12): the banner says what's happening and what's safe,
/// actions that write First 23 profiles are greyed out, every rebuild request made meanwhile is queued and
/// run once afterwards (never silently dropped), and the view stays where the user moved it.
/// </summary>
[Collection("EngineGlobals")]
public class BuildWhileBusyUiTests
{
    [AvaloniaFact]
    public void Requests_During_A_Build_Are_Queued_And_Clashing_Actions_Wait()
    {
        RunWithWindow((w, vm) =>
        {
            var banner = w.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "BuildBanner");
            Assert.False(banner.IsVisible);
            Assert.True(vm.SaveFirst23EditorCommand.CanExecute(null));
            Assert.Null(vm.BuildBlockedTip);

            // Simulate a running build
            vm.IsBusy = true;
            Pump();
            Assert.True(banner.IsVisible);
            Assert.False(vm.SaveFirst23EditorCommand.CanExecute(null));
            Assert.False(vm.BuildAutoBestFirst23Command.CanExecute(null));
            Assert.False(vm.BuildFirst23Command.CanExecute(null));
            Assert.False(vm.ExportThreatCheckCommand.CanExecute(null));
            Assert.NotNull(vm.BuildBlockedTip);
            Assert.StartsWith("Wait for the current build", vm.AutoBestTip);

            // Build all again and a filter change: both queued, not dropped
            Assert.False(vm.RebuildQueued);
            First23BoxBuildUiTests.RunAsync(vm.BuildAllShortlistsCommand.ExecuteAsync(null));
            Assert.True(vm.RebuildQueued);
            vm.FilterNaturalOnly = !vm.FilterNaturalOnly;
            PumpFor(TimeSpan.FromMilliseconds(900));   // past the 450 ms filter debounce
            Assert.True(vm.RebuildQueued);

            // When the build ends, exactly the queued rebuild runs, then everything is available again
            int builds = 0;
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.IsBusy) && vm.IsBusy) builds++;
            };
            vm.IsBusy = false;
            First23BoxBuildUiTests.WaitIdle(vm);
            Assert.Equal(1, builds);
            Assert.False(vm.RebuildQueued);
            Assert.False(banner.IsVisible);
            Assert.True(vm.SaveFirst23EditorCommand.CanExecute(null));
            Assert.True(vm.ExportThreatCheckCommand.CanExecute(null));
        });
    }

    [AvaloniaFact]
    public void Build_Shows_Progress_And_Keeps_The_View_The_User_Moved_To()
    {
        RunWithWindow((w, vm) =>
        {
            vm.SelectedMethodology = "CB";
            Pump();
            var messages = new List<string>();
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.BusyMessage) && !string.IsNullOrEmpty(vm.BusyMessage))
                    messages.Add(vm.BusyMessage);
            };

            var build = vm.BuildAllShortlistsCommand.ExecuteAsync(null);
            Assert.True(vm.IsBusy);
            vm.SelectedMethodology = "LWF-Drib";   // the user moves on while it builds
            First23BoxBuildUiTests.RunAsync(build);
            First23BoxBuildUiTests.WaitIdle(vm);

            Assert.Equal("LWF-Drib", vm.SelectedMethodology);   // no jump back to CB
            int roles = ProgressionEngine.ShortlistMethodologies.Length;
            Assert.Contains(messages, m => m == $"Building shortlists — {roles} of {roles} roles…");
            Assert.Contains(messages, m => m.StartsWith("Building First 23 — profile 1 of "));
        });
    }

    static void RunWithWindow(Action<MainWindow, MainViewModel> body)
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_busy_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        File.Copy(Path.Combine(First23BoxBuildUiTests.FixturesDir(), "players_invented.csv"),
            Path.Combine(root, "Imports", "players.csv"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        int prevBoost = ProgressionEngine.ManagerBoost;
        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1600, Height = 900 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            First23BoxBuildUiTests.WaitIdle(vm);
            body(w, vm);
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

    static void Pump()
    {
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
    }

    static void PumpFor(TimeSpan span)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed < span) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
    }
}
