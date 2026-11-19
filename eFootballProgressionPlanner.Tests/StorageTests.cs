using System;
using System.IO;
using Avalonia.Headless.XUnit;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Storage next to Imports (&lt;efp&gt;/PlannerData), the location.json pointer, first-run migration from
/// the old per-user folders, and the settings.json safeguards for hand edits. Temp folders only.
/// </summary>
[Collection("EngineGlobals")] // static path overrides
public class StorageTests : IDisposable
{
    readonly string _tmp = Path.Combine(Path.GetTempPath(), "efp_storage_" + Guid.NewGuid().ToString("N"));
    readonly string _root;
    readonly string _roaming;
    readonly string _local;
    readonly string? _prevRoaming = DataPaths.LegacyRoamingDirOverride;
    readonly string? _prevLocal = DataPaths.LegacyLocalDirOverride;
    readonly string? _prevLogs = CrashLog.DirectoryOverride;

    public StorageTests()
    {
        _root = Path.Combine(_tmp, "efp");
        _roaming = Path.Combine(_tmp, "roaming");
        _local = Path.Combine(_tmp, "local");
        Directory.CreateDirectory(Path.Combine(_root, "Imports"));
        CsvPlayerLoader.RootOverride = _root;
        AppSettings.PathOverride = null;
        UserRolesStore.PathOverride = null;
        CrashLog.DirectoryOverride = null;
        DataPaths.LegacyRoamingDirOverride = _roaming;
        DataPaths.LegacyLocalDirOverride = _local;
    }

    public void Dispose()
    {
        CsvPlayerLoader.RootOverride = null;
        AppSettings.PathOverride = null;
        UserRolesStore.PathOverride = null;
        CrashLog.DirectoryOverride = _prevLogs;
        DataPaths.LegacyRoamingDirOverride = _prevRoaming;
        DataPaths.LegacyLocalDirOverride = _prevLocal;
        DataPaths.ResetCache();
        try { Directory.Delete(_tmp, true); } catch { }
    }

    string Planner => Path.Combine(_root, DataPaths.FolderName);

    [Fact]
    public void Everything_Lives_In_PlannerData_Next_To_Imports()
    {
        Assert.Equal(Path.Combine(Planner, "settings.json"), AppSettings.SettingsPath);
        Assert.Equal(Path.Combine(Planner, "roles.user.json"), UserRolesStore.DefaultPath);
        Assert.Equal(Path.Combine(Planner, "logs"), CrashLog.LogDirectory);
        Assert.Equal(Planner, DataPaths.StorageDir);

        new AppSettings { LogRetentionDays = 7 }.Save();
        Assert.True(File.Exists(Path.Combine(Planner, "settings.json")));
        Assert.Equal(7, AppSettings.Load().LogRetentionDays);
    }

    [Fact]
    public void Falls_Back_To_Old_Folders_When_PlannerData_Cannot_Be_Written()
    {
        // A file where the efp root's parent should be makes PlannerData impossible to create
        var blocker = Path.Combine(_tmp, "not-a-folder");
        File.WriteAllText(blocker, "x");
        CsvPlayerLoader.RootOverride = Path.Combine(blocker, "efp");

        Assert.Null(DataPaths.PlannerDataDir);
        Assert.Equal(Path.Combine(_roaming, "settings.json"), AppSettings.SettingsPath);
        Assert.Equal(Path.Combine(_roaming, "roles.user.json"), UserRolesStore.DefaultPath);
        Assert.Equal(Path.Combine(_local, "logs"), CrashLog.LogDirectory);

        new AppSettings { LogRetentionDays = 30 }.Save();
        Assert.Equal(30, AppSettings.Load().LogRetentionDays);
    }

    [Fact]
    public void Migration_Copies_Old_Files_Once_And_Keeps_Originals()
    {
        Directory.CreateDirectory(Path.Combine(_local, "logs"));
        Directory.CreateDirectory(_roaming);
        File.WriteAllText(Path.Combine(_roaming, "settings.json"), "{ \"LogRetentionDays\": 9 }");
        File.WriteAllText(Path.Combine(_roaming, "roles.user.json"), "[]");
        File.WriteAllText(Path.Combine(_local, "logs", "ui_20261101.log"), "log");
        File.WriteAllText(Path.Combine(_local, "logs", "ui_20261102.log"), "old-log-2");
        // A file already in the new place is kept, not overwritten
        Directory.CreateDirectory(Path.Combine(Planner, "logs"));
        File.WriteAllText(Path.Combine(Planner, "logs", "ui_20261102.log"), "new-log-2");

        var msg = DataPaths.MigrateFromLegacy();

        Assert.NotNull(msg);
        Assert.Contains("settings", msg);
        Assert.Equal(9, AppSettings.Load().LogRetentionDays);
        Assert.Equal("[]", File.ReadAllText(Path.Combine(Planner, "roles.user.json")));
        Assert.Equal("log", File.ReadAllText(Path.Combine(Planner, "logs", "ui_20261101.log")));
        Assert.Equal("new-log-2", File.ReadAllText(Path.Combine(Planner, "logs", "ui_20261102.log")));
        // Originals kept as a backup
        Assert.True(File.Exists(Path.Combine(_roaming, "settings.json")));
        Assert.True(File.Exists(Path.Combine(_local, "logs", "ui_20261101.log")));

        // Idempotent: once PlannerData has settings.json nothing happens again
        File.WriteAllText(Path.Combine(_roaming, "settings.json"), "{ \"LogRetentionDays\": 1 }");
        Assert.Null(DataPaths.MigrateFromLegacy());
        Assert.Equal(9, AppSettings.Load().LogRetentionDays);
    }

    [Fact]
    public void No_Migration_Without_Old_Settings()
    {
        Assert.Null(DataPaths.MigrateFromLegacy());
        Assert.False(File.Exists(Path.Combine(Planner, "settings.json")));
    }

    [Fact]
    public void Pointer_File_Holds_The_Data_Folder_With_Old_Install_Fallback()
    {
        Assert.Null(DataPaths.ReadPointerDataFolder()); // nothing anywhere = automatic

        // Old install: no location.json yet, but the old settings.json had a DataFolder
        Directory.CreateDirectory(_roaming);
        File.WriteAllText(Path.Combine(_roaming, "settings.json"), "{ \"DataFolder\": \"D:\\\\efp\" }");
        Assert.Equal(@"D:\efp", DataPaths.ReadPointerDataFolder());

        // location.json wins once it exists
        Assert.True(DataPaths.WritePointer(@"E:\games\efp"));
        Assert.Equal(@"E:\games\efp", DataPaths.ReadPointerDataFolder());
        Assert.True(DataPaths.WritePointer(null));
        Assert.Null(DataPaths.ReadPointerDataFolder());
        Assert.Contains("\"DataFolder\": null", File.ReadAllText(DataPaths.LocationFile));
    }

    [Fact]
    public void CopySettingsTo_New_Root_Brings_Settings_And_Roles_Without_Overwriting()
    {
        new AppSettings { LogRetentionDays = 12 }.Save();
        File.WriteAllText(UserRolesStore.DefaultPath, "[]");
        var other = Path.Combine(_tmp, "other");
        Directory.CreateDirectory(other);

        Assert.True(DataPaths.CopySettingsTo(other));
        Assert.Contains("\"LogRetentionDays\": 12", File.ReadAllText(Path.Combine(other, "PlannerData", "settings.json")));
        Assert.True(File.Exists(Path.Combine(other, "PlannerData", "roles.user.json")));
        Assert.False(DataPaths.CopySettingsTo(other)); // already there: kept
    }

    [Fact]
    public void Hand_Edits_With_Trailing_Commas_Comments_And_Any_Case_Load()
    {
        Directory.CreateDirectory(Planner);
        File.WriteAllText(AppSettings.SettingsPath, """
            {
              // the manager's boost used for planning
              "managerBoost": 8,
              "LogRetentionDays": 30, /* a month */
              "ImportFileTypes": [".xlsx", ".ods",],
            }
            """);
        var s = AppSettings.Load();
        Assert.Null(AppSettings.LastLoadNotice);
        Assert.Equal(8, s.ManagerBoost);
        Assert.Equal(30, s.LogRetentionDays);
        Assert.Equal(new[] { ".xlsx", ".ods" }, s.ImportFileTypes);
        Assert.Equal(30, AppSettings.PeekLogRetentionDays());
    }

    [Fact]
    public void Broken_File_Is_Backed_Up_Defaults_Used_And_User_Told()
    {
        Directory.CreateDirectory(Planner);
        const string broken = "{ \"LogRetentionDays\": 8 \"Shortlist\": [ ] }"; // missing comma
        File.WriteAllText(AppSettings.SettingsPath, broken);

        var s = AppSettings.Load();

        Assert.Equal(14, s.LogRetentionDays); // defaults
        var notice = AppSettings.LastLoadNotice;
        Assert.NotNull(notice);
        Assert.Contains("couldn't be read", notice);
        Assert.Contains("line 1", notice);
        var backups = Directory.GetFiles(Planner, "settings.broken-*.json");
        Assert.Single(backups);
        Assert.Equal(broken, File.ReadAllText(backups[0]));
        Assert.Contains(Path.GetFileName(backups[0]), notice);

        // Saving afterwards replaces settings.json but the backup stays
        s.Save();
        Assert.NotEqual(broken, File.ReadAllText(AppSettings.SettingsPath));
        Assert.Equal(broken, File.ReadAllText(backups[0]));
    }

    [AvaloniaFact]
    public void Main_Window_Shows_A_Dismissable_Notice_For_A_Broken_Settings_File()
    {
        Directory.CreateDirectory(Planner);
        File.WriteAllText(AppSettings.SettingsPath, "{ not json");
        var vm = new MainViewModel(new NullFilePickerService());
        try
        {
            Assert.True(vm.HasStartupNotice);
            Assert.Contains("settings.json couldn't be read", vm.StartupNotice);
            vm.DismissStartupNoticeCommand.Execute(null);
            Assert.False(vm.HasStartupNotice);
        }
        finally
        {
            vm.DetachFromRoleRegistry();
        }
    }

    [Fact]
    public void Out_Of_Range_Values_Are_Clamped_And_Reported()
    {
        Directory.CreateDirectory(Planner);
        File.WriteAllText(AppSettings.SettingsPath, """
            { "LogRetentionDays": 0,
              "ManagerBoost": 42, "StartupManagerBoost": -1, "ImportFileTypes": [".pdf"] }
            """);
        var s = AppSettings.Load();
        Assert.Equal(1, s.LogRetentionDays);
        Assert.Equal(10, s.ManagerBoost);
        Assert.Equal(0, s.StartupManagerBoost);
        Assert.Equal(new[] { ".csv", ".xls", ".xlsx", ".ods" }, s.ImportFileTypes);
        Assert.Contains("LogRetentionDays 0→1", AppSettings.LastLoadNotice);
        Assert.Contains("ImportFileTypes", AppSettings.LastLoadNotice);
    }

    [Fact]
    public void Save_Only_Rewrites_When_Content_Changes()
    {
        var s = new AppSettings();
        s.Save();
        var path = AppSettings.SettingsPath;
        var text = File.ReadAllText(path);
        Assert.EndsWith("}\n", text);
        Assert.DoesNotContain("\r\n", text);

        var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, old);
        s.Save(); // nothing changed
        Assert.Equal(old, File.GetLastWriteTimeUtc(path));

        s.LogRetentionDays = 6;
        s.Save();
        Assert.NotEqual(old, File.GetLastWriteTimeUtc(path));
    }
}
