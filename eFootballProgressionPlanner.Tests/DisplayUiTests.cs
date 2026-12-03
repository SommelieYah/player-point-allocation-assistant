using System.Diagnostics;
using System.Runtime.CompilerServices;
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
/// Settings → Display…: text size, row height and font apply live to the grid; a preset changed by hand
/// becomes Custom; rows can't go below what the text needs; columns fit their content at every size, and a
/// dragged width is kept until Reset column widths.
/// </summary>
[Collection("EngineGlobals")]
public class DisplayUiTests
{
    [AvaloniaFact]
    public void Display_Window_Sets_Text_Rows_And_Font_And_Columns_Fit()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_disp_" + Guid.NewGuid().ToString("N"), "efp");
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
            w.OpenDisplay();
            WaitIdle(vm);
            var dw = w.OpenDisplayWindow!;
            Assert.Equal(4, dw.GetVisualDescendants().OfType<ItemsControl>().Single(i => i.Name == "Preview").ItemCount);

            double CellText() => grid.GetVisualDescendants().OfType<TextBlock>()
                .Where(t => t.Classes.Contains("text-cell") && t.IsEffectivelyVisible).Select(t => t.FontSize).Distinct().Single();

            // Extra large: 14 px text; Normal rows stay Normal (23 + 10); the preset becomes Custom
            vm.GridTextSizeName = "Extra large";
            WaitIdle(vm);
            Assert.Equal(14, CellText());
            Assert.Equal(33, grid.RowHeight);
            Assert.Equal("Custom", vm.Density);
            Assert.Equal("Normal", vm.GridRowHeightName);

            // Rows can't go below what the text needs
            vm.GridRowHeight = 10;
            WaitIdle(vm);
            Assert.Equal(23, grid.RowHeight);
            Assert.Equal("Tight", vm.GridRowHeightName);

            // Columns fit at this size: no number, role or position clips
            NoClipping(w, root, "extra-large");
            Snap(w, "display_extra_large_tight");
            Snap(dw, "display_window");

            // Font: the operating system's own
            vm.GridFont = "System";
            WaitIdle(vm);
            Assert.Equal("$Default", grid.FontFamily.Name);
            vm.GridFont = "Inter";

            // Presets set both numbers
            vm.SetDensityCommand.Execute("Comfortable");
            WaitIdle(vm);
            Assert.Equal((13.0, 36.0), (CellText(), grid.RowHeight));
            Assert.Equal("Comfortable", vm.Density);
            NoClipping(w, root, "comfortable");

            // A dragged width is kept; Reset column widths fits it again
            int team = 18;                                                   // League (Team starts hidden)
            double fitted = grid.Columns[team].Width.Value;
            grid.Columns[team].Width = new DataGridLength(fitted + 40);
            WaitIdle(vm);
            Assert.Equal(fitted + 40, vm.SavedColumnWidth("League"));
            vm.SetDensityCommand.Execute("Compact");
            WaitIdle(vm);
            Assert.Equal(fitted + 40, grid.Columns[team].Width.Value);
            vm.ResetColumnWidthsCommand.Execute(null);
            WaitIdle(vm);
            Assert.Null(vm.SavedColumnWidth("League"));
            Assert.Equal(w.FitColumnWidth("League"), grid.Columns[team].Width.Value);

            // Saved and restored with the settings
            var again = AppSettings.Load();
            Assert.Equal(("Compact", 12.0, 30.0, "Inter"), (again.Density, again.GridTextSize, again.GridRowHeight, again.GridFont));
            dw.Close();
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

    /// <summary>
    /// A role view with a forced target (the "F" chip beside the role) and mixed positions: Role and Pos
    /// fit too (the README screenshot showed "LWF-…" and "R…" before the cell's own padding was counted).
    /// </summary>
    [AvaloniaFact]
    public void Role_View_With_A_Forced_Target_Fits_Role_And_Position()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_disp_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        File.Copy(Path.Combine(FixturesDir(), "..", "..", "Docs", "screenshots-data", "sample_players.csv"),
            Path.Combine(root, "Imports", "sample_players.csv"));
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
            vm.SelectedMethodology = "LWF-Cut";
            WaitIdle(vm);
            vm.SelectedRow = vm.Rows.First(r => r.Player.ProgressionPoints > 0);
            vm.CustomiseForcedTargetsCommand.Execute(null);
            vm.NewForcedAttribute = "speed";
            vm.NewForcedValue = 92;
            vm.AddForcedTargetCommand.Execute(null);
            WaitIdle(vm);
            Assert.Contains(vm.Rows, r => r.UsedForcedTargets);
            NoClipping(w, root, "role-view");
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

    /// <summary>The grid dump's cell-fit section: numbers, roles and positions never clip.</summary>
    static void NoClipping(MainWindow w, string root, string label)
    {
        w.DumpGridColumns(label);
        var lines = File.ReadAllLines(Path.Combine(root, "Exports", "debug", "grid_columns_latest.txt"));
        int start = Array.FindIndex(lines, l => l.StartsWith("cell fit", StringComparison.Ordinal));
        Assert.True(start >= 0, "cell fit section missing");
        var mustFit = new[] { "Role", "Rank", "Gap", "Aff", "After", "AllSk", "Fit", "FitSk", "Spark", "Gain",
                              "Def", "Pts", "Pos", "RSk", "RSkW", "H" };
        int checkedCols = 0;
        foreach (var line in lines.Skip(start + 2))
        {
            var parts = line.Split('\t');
            if (parts.Length < 7 || !mustFit.Contains(parts[0])) continue;
            checkedCols++;
            Assert.True(parts[6] == "0", $"{label}: column {parts[0]} clips '{parts[2]}' (needs {parts[3]}px, has {parts[4]}px)");
        }
        Assert.True(checkedCols >= 10, $"{label}: only {checkedCols} columns measured");
    }

    static void Snap(Window w, string name)
    {
        for (int i = 0; i < 3; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
        var frame = w.CaptureRenderedFrame();
        if (frame == null) return;
        var dir = Path.Combine(CsvPlayerLoader.GetExportsDirectory(), "debug");
        Directory.CreateDirectory(dir);
        frame.Save(Path.Combine(dir, $"{name}.png"));
    }

    static void WaitIdle(MainViewModel vm)
    {
        UiWait.Idle(vm, TimeSpan.FromMinutes(3));
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
