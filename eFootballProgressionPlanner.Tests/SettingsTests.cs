using System;
using System.IO;
using System.Threading.Tasks;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Settings window back-end: persistence, data folder resolution, log retention.</summary>
[Collection("EngineGlobals")] // static paths/overrides
public class SettingsTests : IDisposable
{

    readonly string _tmp = Path.Combine(Path.GetTempPath(), "efp_settings_" + Guid.NewGuid().ToString("N"));

    public SettingsTests()
    {
        Directory.CreateDirectory(_tmp);
        AppSettings.PathOverride = Path.Combine(_tmp, "settings.json");
    }

    public void Dispose()
    {
        AppSettings.PathOverride = null;
        CsvPlayerLoader.RootOverride = null;
        CsvPlayerLoader.DataFolder = TestDataFolder.Path;
        CsvPlayerLoader.ImportFileTypes = CsvPlayerLoader.SupportedExtensions;
        try { Directory.Delete(_tmp, recursive: true); } catch { }
    }

    [Fact]
    public void File_Types_Need_One_Ticked_And_Save_Applies_Them()
    {
        // No auto-load: a loading view model keeps building shortlists in the background after the test
        File.WriteAllText(AppSettings.PathOverride!, """{ "AutoLoadNewestCsv": false }""");
        var main = new MainViewModel(new NullFilePickerService());
        try
        {
            var vm = new SettingsViewModel(main);
            Assert.True(vm.ImportCsv && vm.ImportXls && vm.ImportXlsx && vm.ImportOds);   // default: all four

            vm.ImportCsv = vm.ImportXls = vm.ImportXlsx = vm.ImportOds = false;
            Assert.True(vm.NoImportType);
            Assert.False(vm.SaveCommand.CanExecute(null));                           // at least one must stay ticked
            Assert.Contains("no file types ticked", vm.DataFolderStatus);

            vm.ImportXlsx = true;
            Assert.True(vm.SaveCommand.CanExecute(null));
            Assert.Contains("XLSX file(s) in Imports", vm.DataFolderStatus);
            vm.SaveCommand.Execute(null);

            Assert.Equal(new[] { ".xlsx" }, AppSettings.Load().ImportFileTypes);
            Assert.Equal(new[] { ".xlsx" }, CsvPlayerLoader.ImportFileTypes);       // applies to the next load
        }
        finally
        {
            // Otherwise a later RoleRegistry change makes this view model save its settings
            // (XLSX only) into the next test's settings file
            main.DetachFromRoleRegistry();
        }
    }

    [Fact]
    public void Old_Settings_File_Loads_With_Defaults_For_New_Fields()
    {
        File.WriteAllText(AppSettings.PathOverride!, """{ "ManagerBoost": 2, "Density": "Dense" }""");
        var s = AppSettings.Load();
        Assert.Equal(2, s.ManagerBoost);
        Assert.Null(s.DataFolder);
        Assert.True(s.AutoLoadNewestCsv);
        Assert.Equal("LastUsed", s.StartupView);
        Assert.Null(s.StartupManagerBoost);
        Assert.Null(s.StartupScoringModel);
        Assert.Equal(14, s.LogRetentionDays);
    }

    [Fact]
    public void New_Fields_Round_Trip()
    {
        var s = AppSettings.Load();
        s.DataFolder = @"D:\efp";
        s.AutoLoadNewestCsv = false;
        s.StartupView = "First23";
        s.StartupManagerBoost = 0;
        s.StartupScoringModel = "Legacy";
        s.LogRetentionDays = 30;
        s.Save();

        var r = AppSettings.Load();
        Assert.Equal(@"D:\efp", r.DataFolder);
        Assert.False(r.AutoLoadNewestCsv);
        Assert.Equal("First23", r.StartupView);
        Assert.Equal(0, r.StartupManagerBoost);
        Assert.Equal("Legacy", r.StartupScoringModel);
        Assert.Equal(30, r.LogRetentionDays);
        Assert.Equal(30, AppSettings.PeekLogRetentionDays());
    }

    [Fact]
    public void PeekLogRetentionDays_FallsBack_On_Missing_Or_Bad_File()
    {
        Assert.Equal(14, AppSettings.PeekLogRetentionDays()); // no file
        File.WriteAllText(AppSettings.PathOverride!, "not json");
        Assert.Equal(14, AppSettings.PeekLogRetentionDays());
    }

    [Fact]
    public void DataFolder_Is_Used_When_It_Exists_And_RootOverride_Wins()
    {
        var data = Directory.CreateDirectory(Path.Combine(_tmp, "mydata")).FullName;
        CsvPlayerLoader.DataFolder = data;
        Assert.Equal(data, CsvPlayerLoader.ResolveEfpRoot());
        Assert.Equal(Path.Combine(data, "Imports"), CsvPlayerLoader.GetImportsDirectory());
        Assert.Null(CsvPlayerLoader.DataFolderNote);

        var forced = Directory.CreateDirectory(Path.Combine(_tmp, "forced")).FullName;
        CsvPlayerLoader.RootOverride = forced;
        Assert.Equal(forced, CsvPlayerLoader.ResolveEfpRoot());
    }

    [Fact]
    public void Missing_DataFolder_Falls_Back_To_Automatic_With_A_Note()
    {
        CsvPlayerLoader.DataFolder = Path.Combine(_tmp, "does-not-exist");
        Assert.Equal(CsvPlayerLoader.AutoResolveEfpRoot(), CsvPlayerLoader.ResolveEfpRoot());
        Assert.Contains("not found", CsvPlayerLoader.DataFolderNote);
    }

    [Fact]
    public void Old_Logs_Are_Deleted_By_Retention_Days()
    {
        var logs = Directory.CreateDirectory(Path.Combine(_tmp, "logs")).FullName;
        var old = Path.Combine(logs, "ui_20200101.log");
        var recent = Path.Combine(logs, "crash_recent.txt");
        var other = Path.Combine(logs, "keep_me.txt");
        foreach (var f in new[] { old, recent, other }) File.WriteAllText(f, "x");
        File.SetLastWriteTime(old, DateTime.Now.AddDays(-10));
        File.SetLastWriteTime(other, DateTime.Now.AddDays(-10));

        Assert.Equal(0, UiLog.DeleteOldLogs(logs, 30));
        Assert.Equal(1, UiLog.DeleteOldLogs(logs, 7));
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(recent));
        Assert.True(File.Exists(other)); // only crash_*/ui_* are cleaned
    }

    [Theory]
    [InlineData("LastUsed", null)]
    [InlineData("Shortlist", "Shortlist")]
    [InlineData("All", "All")]
    [InlineData("First23", "First 23")]
    [InlineData("nonsense", null)]
    public void StartupView_Maps_To_Methodology(string setting, string? expected) =>
        Assert.Equal(expected, MainViewModel.StartupMethodology(setting));
}
