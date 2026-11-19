using System;
using System.IO;
using Avalonia.Headless.XUnit;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Header clicks cycle a column: descending → ascending → no sort (the view's natural order).</summary>
[Collection("EngineGlobals")]
public class SortCycleTests
{
    [AvaloniaFact]
    public void Header_Click_Cycles_Descending_Ascending_Off()
    {
        var dir = Path.Combine(Path.GetTempPath(), "efp_sort_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        AppSettings.PathOverride = Path.Combine(dir, "settings.json");
        try
        {
            var vm = new MainViewModel(new NullFilePickerService());
            Assert.Equal("", vm.LastSortColumn); // fresh settings: natural order

            vm.SetSortCommand.Execute("Fit");
            Assert.Equal("Fit", vm.LastSortColumn);
            Assert.False(vm.LastSortAscending);      // 1st click: descending (highest first)

            vm.SetSortCommand.Execute("Fit");
            Assert.Equal("Fit", vm.LastSortColumn);
            Assert.True(vm.LastSortAscending);       // 2nd click: ascending

            vm.SetSortCommand.Execute("Fit");
            Assert.Equal("", vm.LastSortColumn);     // 3rd click: sort cleared
            Assert.False(vm.LastSortAscending);

            vm.SetSortCommand.Execute("Name");
            Assert.Equal("Name", vm.LastSortColumn);
            Assert.False(vm.LastSortAscending);      // every column starts descending

            vm.SetSortCommand.Execute("After");      // switching column restarts at descending
            Assert.Equal("After", vm.LastSortColumn);
            Assert.False(vm.LastSortAscending);

            var saved = AppSettings.Load();
            Assert.Equal("After", saved.LastSortColumn);
            Assert.False(saved.LastSortAscending);
        }
        finally
        {
            AppSettings.PathOverride = null;
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [AvaloniaFact]
    public void Old_Default_After_Descending_Loads_As_No_Sort()
    {
        var dir = Path.Combine(Path.GetTempPath(), "efp_sort_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        AppSettings.PathOverride = Path.Combine(dir, "settings.json");
        try
        {
            new AppSettings { LastSortColumn = "After", LastSortAscending = false }.Save();
            Assert.Equal("", new MainViewModel(new NullFilePickerService()).LastSortColumn);

            new AppSettings { LastSortColumn = "Fit", LastSortAscending = true }.Save();
            var vm = new MainViewModel(new NullFilePickerService());
            Assert.Equal("Fit", vm.LastSortColumn);
            Assert.True(vm.LastSortAscending);
        }
        finally
        {
            AppSettings.PathOverride = null;
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
