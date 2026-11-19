using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Headless.XUnit;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Default widths are written into settings, so changing a default needs a migration: saved widths
/// still equal to an old default (never resized) take the new default; user-resized widths stay.
/// </summary>
[Collection("EngineGlobals")]
public class ColumnLayoutMigrationTests
{
    [AvaloniaFact]
    public void Untouched_Old_Defaults_Migrate_User_Widths_Stay()
    {
        var dir = Path.Combine(Path.GetTempPath(), "efp_cols_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        AppSettings.PathOverride = Path.Combine(dir, "settings.json");
        try
        {
            new AppSettings
            {
                ColumnWidths = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Fit"] = 52,     // old default → new default (64; "100.92" clipped at 52)
                    ["FitSk"] = 70,   // resized by the user → kept
                    ["Pos"] = 96,     // old default → new default (52)
                    ["Name"] = 200,   // resized by the user → kept
                },
            }.Save();

            var vm = new MainViewModel(new NullFilePickerService());
            Assert.Equal(MainViewModel.DefaultColumnWidths["Fit"], vm.GetColumnWidth("Fit"));
            Assert.Equal(70, vm.GetColumnWidth("FitSk"));
            Assert.Equal(MainViewModel.DefaultColumnWidths["Pos"], vm.GetColumnWidth("Pos"));
            Assert.Equal(200, vm.GetColumnWidth("Name"));
            Assert.Equal(MainViewModel.ColumnLayoutVersion, AppSettings.Load().ColumnLayoutVersion);

            // Runs once: a width that later equals an old default is the user's choice now
            vm.SetColumnWidth("Pos", 96);
            var again = new MainViewModel(new NullFilePickerService());
            Assert.Equal(96, again.GetColumnWidth("Pos"));
        }
        finally
        {
            AppSettings.PathOverride = null;
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
