using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Real header clicks on the player grid: every column is sortable and cycles
/// descending → ascending → no sort; Nation/League headers stay on one line in every density.
/// </summary>
[Collection("EngineGlobals")]
public class HeaderSortUiTests
{
    [AvaloniaFact]
    public void Header_Clicks_Sort_Desc_Asc_Off()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_hsort_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), Path.Combine(root, "Imports", "players.csv"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1900, Height = 900 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            WaitIdle(vm);
            vm.SelectedMethodology = "All";
            WaitIdle(vm);
            var grid = w.FindControl<DataGrid>("PlayerGrid")!;
            Assert.All(grid.Columns, c => Assert.True(c.CanUserSort, $"{(c.Header as TextBlock)?.Tag} should be sortable"));
            var natural = vm.Rows.Select(r => r.Player.PlayerId + r.Methodology).ToList();
            Assert.True(natural.Count > 20);

            ClickHeader(w, vm, "Fit");
            Assert.Equal("Fit", vm.LastSortColumn);
            Assert.False(vm.LastSortAscending);
            var fits = vm.Rows.Select(r => r.FitScore).ToList();
            Assert.Equal(fits.OrderByDescending(x => x).ToList(), fits);

            ClickHeader(w, vm, "Fit");
            Assert.True(vm.LastSortAscending);
            fits = vm.Rows.Select(r => r.FitScore).ToList();
            Assert.Equal(fits.OrderBy(x => x).ToList(), fits);

            ClickHeader(w, vm, "Fit");
            Assert.Equal("", vm.LastSortColumn);
            Assert.Equal(natural, vm.Rows.Select(r => r.PlayerId() ).ToList());

            ClickHeader(w, vm, "Style");            // text column (visible by default): also starts descending
            Assert.Equal("Style", vm.LastSortColumn);
            Assert.False(vm.LastSortAscending);
            Assert.True(vm.Rows.Count > 20);

            foreach (var density in new[] { "Compact", "Comfortable", "Dense" })
            {
                vm.SetDensityCommand.Execute(density);
                Pump(400);
                foreach (var tag in new[] { "Nation", "League" })
                {
                    var tb = HeaderText(w, tag);
                    Assert.Equal(tag, tb.Text);
                    Assert.True(tb.Bounds.Height < 20, $"{tag} header should be one line in {density} (h={tb.Bounds.Height})");
                }
            }
        }
        finally
        {
            w?.Close();
            CsvPlayerLoader.RootOverride = null;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
        }
    }

    static TextBlock HeaderText(Window w, string tag) =>
        w.GetVisualDescendants().OfType<DataGridColumnHeader>()
            .Select(h => h.Content as TextBlock).First(t => t?.Tag as string == tag)!;

    static void ClickHeader(Window w, MainViewModel vm, string tag)
    {
        var grid = w.FindControl<DataGrid>("PlayerGrid")!;
        var col = grid.Columns.First(c => (c.Header as TextBlock)?.Tag as string == tag);
        if (vm.Rows.Count > 0) grid.ScrollIntoView(vm.Rows[0], col);   // off-screen columns: scroll first
        Pump(300);
        var hdr = w.GetVisualDescendants().OfType<DataGridColumnHeader>()
            .First(h => (h.Content as TextBlock)?.Tag as string == tag);
        var p = hdr.TranslatePoint(new Point(hdr.Bounds.Width / 2, hdr.Bounds.Height / 2), w)!.Value;
        w.MouseDown(p, MouseButton.Left);
        w.MouseUp(p, MouseButton.Left);
        WaitIdle(vm);
    }

    static void WaitIdle(MainViewModel vm)
    {
        var sw = Stopwatch.StartNew();
        Pump(200);
        while (vm.IsBusy && sw.Elapsed < TimeSpan.FromMinutes(3)) Pump(25);
        Pump(200);
    }

    static void Pump(int ms)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}

static class RowIdExt
{
    public static string PlayerId(this PlayerRow r) => r.Player.PlayerId + r.Methodology;
}
