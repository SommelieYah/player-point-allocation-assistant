using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// The three densities differ in what the cells actually render, not just in row height. Until 2026-11-30
/// the base TextBlock.text-cell / num-cell styles (12 px, declared later, so they win in Avalonia)
/// overrode every density's font: Comfortable showed Compact's 12 px text in taller rows, and Dense put
/// 12 px text in 18 px rows.
/// </summary>
[Collection("EngineGlobals")]
public class DensityUiTests
{
    [AvaloniaFact]
    public void Each_Density_Renders_Its_Own_Cell_Text_And_Rows()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_den_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), Path.Combine(root, "Imports", "players.csv"));
        var prevRoot = CsvPlayerLoader.RootOverride;
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1600, Height = 900 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            WaitIdle(vm);
            var grid = w.FindControl<DataGrid>("PlayerGrid")!;

            (double Text, double Num, double Row) Measure(string density)
            {
                vm.SetDensityCommand.Execute(density);
                WaitIdle(vm);
                double Size(string cls) => grid.GetVisualDescendants().OfType<TextBlock>()
                    .Where(t => t.Classes.Contains(cls) && t.IsEffectivelyVisible).Select(t => t.FontSize).Distinct().Single();
                return (Size("text-cell"), Size("num-cell"), grid.RowHeight);
            }

            var compact = Measure("Compact");
            var comfortable = Measure("Comfortable");
            var dense = Measure("Dense");
            Assert.Equal((12, 12, 30), compact);
            Assert.Equal((13, 13, 36), comfortable);      // bigger text to match the taller rows
            Assert.Equal((12, 12, 20), dense);            // 12 px text needs 20 px rows to clear the edges
            vm.DetachFromRoleRegistry();
        }
        finally
        {
            w?.Close();
            CsvPlayerLoader.RootOverride = prevRoot;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
        }
    }

    static void WaitIdle(MainViewModel vm)
    {
        UiWait.Idle(vm, TimeSpan.FromMinutes(3));
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
