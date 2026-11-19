using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Single-role tables default to rank order (#1, #2, …); rank follows Fit. Temp efp root.</summary>
[Collection("EngineGlobals")]
public class RoleTableSortUiTests
{
    [AvaloniaFact]
    public void Role_Table_Defaults_To_Rank_Order()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_rk_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), Path.Combine(root, "Imports", "players.csv"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        int prevBoost = ProgressionEngine.ManagerBoost;
        MainViewModel.OpenExportedReports = false;

        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1600, Height = 900 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            WaitIdle(vm);
            vm.FilterTrainableOnly = true;
            WaitIdle(vm);
            foreach (var role in new[] { "CB", "CF-Pace", "LWF-Inside" })
            {
                vm.SelectNavItemCommand.Execute(role);
                WaitIdle(vm);
                var ranks = vm.Rows.Select(r => r.RoleRank).ToList();
                Assert.True(ranks.Count > 1, role);
                Assert.Equal(ranks.OrderBy(x => x).ToList(), ranks);
                Assert.Equal(1, ranks[0]);
                // Rank follows Fit: #1 has the highest Fit in the table
                Assert.Equal(vm.Rows.Max(r => r.FitScore), vm.Rows[0].FitScore, 6);
            }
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

    static void WaitIdle(MainViewModel vm)
    {
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
        while (vm.IsBusy && sw.Elapsed < TimeSpan.FromMinutes(3)) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(25); }
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
        Assert.False(vm.IsBusy);
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
