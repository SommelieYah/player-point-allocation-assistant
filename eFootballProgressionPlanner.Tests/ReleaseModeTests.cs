using System;
using System.IO;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Released (portable) builds keep their data beside the exe; source/dev layouts are unchanged.</summary>
[Collection("EngineGlobals")] // CsvPlayerLoader statics
public class ReleaseModeTests : IDisposable
{
    readonly string _tmp = Path.Combine(Path.GetTempPath(), "efp_rel_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_tmp, true); } catch { }
    }

    [Fact]
    public void Portable_Marker_Makes_The_Exe_Folder_The_Data_Root()
    {
        var app = Path.Combine(_tmp, "ProgressionPlanner");
        Directory.CreateDirectory(app);
        File.WriteAllText(Path.Combine(app, CsvPlayerLoader.PortableMarkerName), "portable");
        Assert.Equal(Path.GetFullPath(app), CsvPlayerLoader.AutoResolveEfpRoot(app));
        Assert.Equal(Path.GetFullPath(app), CsvPlayerLoader.PortableRootFor(app + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void Portable_Marker_Wins_Even_Inside_A_Folder_Named_efp()
    {
        var app = Path.Combine(_tmp, "efp", "Downloads", "ProgressionPlanner");
        Directory.CreateDirectory(app);
        File.WriteAllText(Path.Combine(app, CsvPlayerLoader.PortableMarkerName), "");
        Assert.Equal(Path.GetFullPath(app), CsvPlayerLoader.AutoResolveEfpRoot(app));
    }

    [Fact]
    public void Source_Checkout_Of_The_Project_Alone_Uses_The_Solution_Folder()
    {
        // <clone>/eFootballProgressionPlanner.sln + <clone>/bin/Release/net8.0 → <clone> (data stays inside it)
        var clone = Path.Combine(_tmp, "player-planner");
        var bin = Path.Combine(clone, "bin", "Release", "net8.0");
        Directory.CreateDirectory(bin);
        File.WriteAllText(Path.Combine(clone, CsvPlayerLoader.SolutionFileName), "");
        Assert.Equal(Path.GetFullPath(clone), CsvPlayerLoader.AutoResolveEfpRoot(bin));
    }

    [Fact]
    public void Test_Run_Is_Not_A_Portable_Build_And_Reports_Version()
    {
        Assert.False(CsvPlayerLoader.IsPortableBuild);
        // The version in the .csproj (so bumping it for a release never breaks this test)
        var csproj = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "eFootballProgressionPlanner.csproj"));
        var expected = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(csproj), @"<Version>([^<]+)</Version>").Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(expected), "No <Version> in " + csproj);
        Assert.Equal(expected, AppInfo.Version);
        Assert.EndsWith("(dev)", AppInfo.Title);
        Assert.Contains(expected, CrashLog.Format(new Exception("x"), "ctx"));
    }

    [Fact]
    public void Configured_Data_Folder_Still_Wins_Over_Automatic_Resolution()
    {
        var chosen = Path.Combine(_tmp, "chosen");
        Directory.CreateDirectory(chosen);
        var prevRoot = CsvPlayerLoader.RootOverride;
        var prevFolder = CsvPlayerLoader.DataFolder;
        try
        {
            CsvPlayerLoader.RootOverride = null;
            CsvPlayerLoader.DataFolder = chosen;
            Assert.Equal(Path.GetFullPath(chosen), CsvPlayerLoader.ResolveEfpRoot());
        }
        finally
        {
            CsvPlayerLoader.RootOverride = prevRoot;
            CsvPlayerLoader.DataFolder = prevFolder;
        }
    }
}
