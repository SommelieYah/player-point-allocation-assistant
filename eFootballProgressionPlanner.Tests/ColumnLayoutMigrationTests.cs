using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Headless.XUnit;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Columns fit their content and settings keep only the widths the user drags. Older settings held every
/// column's width (defaults were written in), so they are re-fitted once; widths dragged after that stay.
/// </summary>
[Collection("EngineGlobals")]
public class ColumnLayoutMigrationTests
{
    [AvaloniaFact]
    public void Old_Saved_Widths_Are_Refitted_Once_Then_Dragged_Widths_Stay()
    {
        var dir = Path.Combine(Path.GetTempPath(), "efp_cols_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        AppSettings.PathOverride = Path.Combine(dir, "settings.json");
        try
        {
            new AppSettings
            {
                ColumnLayoutVersion = 2,
                ColumnWidths = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Fit"] = 64, ["Name"] = 200, ["Pos"] = 52,
                },
            }.Save();

            var vm = new MainViewModel(new NullFilePickerService());
            Assert.Null(vm.SavedColumnWidth("Fit"));
            Assert.Null(vm.SavedColumnWidth("Name"));
            Assert.Equal(MainViewModel.ColumnLayoutVersion, AppSettings.Load().ColumnLayoutVersion);

            // Runs once: a width dragged now is kept
            vm.SetColumnWidth("Name", 210);
            var again = new MainViewModel(new NullFilePickerService());
            Assert.Equal(210, again.SavedColumnWidth("Name"));
            again.ResetColumnWidthsCommand.Execute(null);
            Assert.Null(new MainViewModel(new NullFilePickerService()).SavedColumnWidth("Name"));
        }
        finally
        {
            AppSettings.PathOverride = null;
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
