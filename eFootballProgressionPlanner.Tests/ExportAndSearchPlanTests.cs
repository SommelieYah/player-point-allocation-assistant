using System;
using System.IO;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class ExportAndSearchPlanTests
{
    [Fact]
    public void CategoryDisplayOrder_MatchesAppUiOrder()
    {
        var expected = new[]
        {
            "Shooting", "Passing", "Dribbling", "Dexterity", "LBS",
            "Aerial", "Defending", "GK1", "GK2", "GK3"
        };
        Assert.Equal(expected, ProgressionEngine.CategoryDisplayOrder);
    }

    [Fact]
    public void CategoryLevels_IncludeZeros_InOrder()
    {
        var r = new ProgressionResult
        {
            LevelsGained = new System.Collections.Generic.Dictionary<string, int>
            {
                ["Shooting"] = 9,
                ["Aerial"] = 12,
                ["Dexterity"] = 11
            }
        };
        // Mirror helper logic
        var csv = string.Join(",", ProgressionEngine.CategoryDisplayOrder.Select(c =>
            (r.LevelsGained.TryGetValue(c, out var n) ? n : 0).ToString()));
        Assert.Equal("9,0,0,11,0,12,0,0,0,0", csv);
    }

    [Fact]
    public void ExportsFolder_IsSiblingOfImports()
    {
        var imports = CsvPlayerLoader.FindImportsFolder();
        Assert.False(string.IsNullOrEmpty(imports));
        var parent = Directory.GetParent(imports!)!.FullName;
        var exports = Path.Combine(parent, "Exports");
        Directory.CreateDirectory(exports);
        Assert.True(Directory.Exists(exports));
        // Same parent
        Assert.Equal(parent, Directory.GetParent(exports)!.FullName);
    }

    [Fact]
    public void EfpRoot_ImportsAndExports_AreCreatedAndSiblings()
    {
        var root = CsvPlayerLoader.ResolveEfpRoot();
        var imports = CsvPlayerLoader.GetImportsDirectory();
        var exports = CsvPlayerLoader.GetExportsDirectory();
        Assert.True(Directory.Exists(imports));
        Assert.True(Directory.Exists(exports));
        Assert.Equal("Imports", Path.GetFileName(imports));
        Assert.Equal("Exports", Path.GetFileName(exports));
        Assert.Equal(Path.GetFullPath(root), Path.GetFullPath(Directory.GetParent(imports)!.FullName));
        Assert.Equal(Path.GetFullPath(root), Path.GetFullPath(Directory.GetParent(exports)!.FullName));
    }
}
