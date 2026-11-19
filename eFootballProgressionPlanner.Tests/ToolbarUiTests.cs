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
/// Toolbar layout: key actions visible, rank basis segment works, every role reachable from the nav.
/// Screenshots at 1750 and 1280 px go to Exports/debug/toolbar_*.png. Temp efp root/settings.
/// </summary>
[Collection("EngineGlobals")]
public class ToolbarUiTests
{
    [AvaloniaFact]
    public void Toolbar_Shows_Key_Actions_And_Nav_Lists_All_Roles()
    {
        var realExports = CsvPlayerLoader.GetExportsDirectory();
        var root = Path.Combine(Path.GetTempPath(), "efp_tb_" + Guid.NewGuid().ToString("N"), "efp");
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
            w = new MainWindow { Width = 1750, Height = 900 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            WaitIdle(vm);

            // Previously hidden actions are now toolbar buttons
            var labels = w.GetVisualDescendants().OfType<Button>()
                .Select(b => b.Content as string).Where(s => s != null).ToHashSet();
            foreach (var expected in new[] { "Build all", "Shortlist ▾", "First 23 ▾", "Roles", "Filters ▾", "After", "AllSk" })
                Assert.Contains(expected, labels);

            // Explicit filter pills on the second row, one per include/exclude option
            var pills = w.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>()
                .Where(t => t.Classes.Contains("pill"))
                .ToDictionary(t => (string)t.Content!, t => t);
            foreach (var expected in new[] { "Natural", "Trainable", "New", "Not New", "Pts>0", "Pts=0" })
                Assert.Contains(expected, pills.Keys);

            // Pills INCLUDE groups and combine freely: both of a pair = that pair's whole set
            int allRows = vm.Rows.Count;
            vm.FilterNewOnly = true;
            WaitIdle(vm);
            vm.FilterNotNew = true;
            WaitIdle(vm);
            Assert.True(vm.FilterNewOnly);
            Assert.True(vm.FilterNotNew);
            Assert.True(pills["New"].IsChecked);
            Assert.True(pills["Not New"].IsChecked);
            Assert.Equal(allRows, vm.Rows.Count);         // New + Not New = everyone
            vm.FilterHasPoints = true;
            vm.FilterNoPoints = true;
            WaitIdle(vm);
            Assert.True(vm.FilterHasPoints && vm.FilterNoPoints);
            Assert.Equal(allRows, vm.Rows.Count);         // Pts>0 + Pts=0 = everyone
            vm.FilterTrainableOnly = true;                 // Natural + Trainable = every usable card (N or T)
            WaitIdle(vm);
            Assert.True(vm.FilterNaturalOnly && vm.FilterTrainableOnly);
            Assert.True(vm.Rows.Count >= allRows);
            Assert.DoesNotContain("Not Natural", pills.Keys);
            Assert.DoesNotContain("Not Trainable", pills.Keys);
            Snap(w, realExports, "toolbar_pills_combined");
            vm.FilterNewOnly = vm.FilterNotNew = vm.FilterHasPoints = vm.FilterNoPoints = vm.FilterTrainableOnly = false;
            WaitIdle(vm);

            // Dense: adding a column keeps the Dense width table (doesn't revert to saved Compact widths)
            vm.SetDensityCommand.Execute("Dense");
            WaitIdle(vm);
            var grid = w.FindControl<DataGrid>("PlayerGrid")!;
            double afterDense = grid.Columns[5].Width.Value; // "After" column
            Assert.Equal(44, afterDense);
            // Remove then re-add the Team column (independent of which columns start visible)
            var team = vm.ColumnChoices.First(c => c.Key == "Team");
            vm.ToggleColumnChooserCommand.Execute(null);
            team.IsVisible = false;
            vm.ApplyColumnChooserCommand.Execute(null);   // fires ColumnsChanged
            WaitIdle(vm);
            Assert.Equal(44, grid.Columns[5].Width.Value);
            vm.ToggleColumnChooserCommand.Execute(null);
            team.IsVisible = true;
            vm.ApplyColumnChooserCommand.Execute(null);
            WaitIdle(vm);
            Assert.Equal(44, grid.Columns[5].Width.Value);  // After keeps its Dense width
            // Style / Nation / League / Team: same 10-widest-letter width, wide enough for ~10 chars
            double ten = grid.Columns[16].Width.Value;
            foreach (var i in new[] { 17, 18, 19 })
                Assert.Equal(ten, grid.Columns[i].Width.Value);
            Assert.InRange(ten, 60, 140);
            Snap(w, realExports, "toolbar_dense");
            // Keep the Dense grid dump (header + cell fit) from the temp root for review
            var dump = Path.Combine(root, "Exports", "debug", "grid_columns_latest.txt");
            Assert.True(File.Exists(dump), "Dense grid dump not written");
            File.Copy(dump, Path.Combine(realExports, "debug", "grid_columns_dense_test.txt"), overwrite: true);

            // Numbers and built-in role names never clip in Dense. Name may shorten with "…";
            // Style / Nation / League / Team are cut at ~10 characters by design.
            var lines = File.ReadAllLines(dump);
            int start = Array.FindIndex(lines, l => l.StartsWith("cell fit", StringComparison.Ordinal));
            Assert.True(start >= 0, "cell fit section missing");
            var mustFit = new[] { "Role", "Rank", "Gap", "After", "AllSk", "Fit", "FitSk", "Spark", "Gain",
                                  "Def", "Pts", "Pos", "RSk", "RSkW", "H" };
            foreach (var line in lines.Skip(start + 2))
            {
                var parts = line.Split('\t');
                if (parts.Length < 7 || !mustFit.Contains(parts[0])) continue;
                Assert.True(parts[6] == "0", $"Dense column {parts[0]} clips '{parts[2]}' (needs {parts[3]}px, has {parts[4]}px)");
            }
            vm.SetDensityCommand.Execute("Compact");
            WaitIdle(vm);

            // Rank basis segment drives the setting
            vm.SetRankBasisCommand.Execute("AllSk");
            Assert.True(vm.RankUsingAllSkills);
            Assert.True(vm.RankIsAllSk);
            vm.SetRankBasisCommand.Execute("After");
            Assert.False(vm.RankUsingAllSkills);
            WaitIdle(vm);

            // Every role is reachable from the nav position groups (incl. non-shortlist DMF / LB-Off)
            var navRoles = vm.RoleNavGroups.Where(g => g.Id is "nav:GK" or "nav:DEF" or "nav:MID" or "nav:ATT")
                .SelectMany(g => g.Children).Select(c => c.Id).ToHashSet();
            foreach (var m in ProgressionEngine.AllMethodologies)
                Assert.Contains(m, navRoles);

            Snap(w, realExports, "toolbar_1750");
            w.Width = 1280;
            w.Height = 800;
            Snap(w, realExports, "toolbar_1280");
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

    static void WaitIdle(MainViewModel vm)
    {
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
        while (vm.IsBusy && sw.Elapsed < TimeSpan.FromMinutes(3))
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(25);
        }
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
        Assert.False(vm.IsBusy);
    }

    static void Snap(Window w, string exports, string name)
    {
        for (int i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
        var frame = w.CaptureRenderedFrame();
        if (frame == null) return;
        var dir = Path.Combine(exports, "debug");
        Directory.CreateDirectory(dir);
        frame.Save(Path.Combine(dir, $"{name}.png"));
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
