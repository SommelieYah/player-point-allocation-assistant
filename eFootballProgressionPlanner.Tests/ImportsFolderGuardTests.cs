using System;
using System.IO;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Choosing the Imports folder itself as the data folder uses its parent instead.</summary>
[Collection("EngineGlobals")] // CsvPlayerLoader.DataFolder / RootOverride are static
public class ImportsFolderGuardTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), "efp_guard_" + Guid.NewGuid().ToString("N"), "efpp");
    readonly string? _prevRootOverride = CsvPlayerLoader.RootOverride;
    readonly string? _prevDataFolder = CsvPlayerLoader.DataFolder;

    public ImportsFolderGuardTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Imports"));
        File.WriteAllText(Path.Combine(_root, "Imports", "players.csv"), "name\n");
        CsvPlayerLoader.RootOverride = null;
    }

    public void Dispose()
    {
        CsvPlayerLoader.RootOverride = _prevRootOverride;
        CsvPlayerLoader.DataFolder = _prevDataFolder;
        try { Directory.Delete(Path.GetDirectoryName(_root)!, true); } catch { }
    }

    [Fact]
    public void ImportsFolderParent_Detects_Imports_Folder()
    {
        var imports = Path.Combine(_root, "Imports");
        Assert.Equal(Path.GetFullPath(_root), CsvPlayerLoader.ImportsFolderParent(imports));
        Assert.Equal(Path.GetFullPath(_root), CsvPlayerLoader.ImportsFolderParent(imports + Path.DirectorySeparatorChar));
        Assert.Null(CsvPlayerLoader.ImportsFolderParent(_root));          // the real data folder
        Assert.Null(CsvPlayerLoader.ImportsFolderParent(null));
        Assert.Null(CsvPlayerLoader.ImportsFolderParent(""));
    }

    [Fact]
    public void Folder_Named_Imports_That_Has_Its_Own_Imports_Is_Left_Alone()
    {
        var odd = Path.Combine(_root, "Imports");
        Directory.CreateDirectory(Path.Combine(odd, "Imports"));
        Assert.Null(CsvPlayerLoader.ImportsFolderParent(odd));
    }

    [Fact]
    public void Resolver_Uses_Parent_When_Data_Folder_Is_Imports()
    {
        CsvPlayerLoader.DataFolder = Path.Combine(_root, "Imports");
        Assert.Equal(Path.GetFullPath(_root), CsvPlayerLoader.ResolveEfpRoot());
        Assert.Contains("is an Imports folder", CsvPlayerLoader.DataFolderNote);
        // Settings for First 23 therefore land in <root>/Settings, not Imports/Settings
        Assert.Equal(Path.Combine(Path.GetFullPath(_root), "Settings"), CsvPlayerLoader.GetSettingsDirectory());
        Assert.False(Directory.Exists(Path.Combine(_root, "Imports", "Settings")));
    }
}
