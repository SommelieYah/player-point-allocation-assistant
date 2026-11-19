using System;
using System.IO;
using Avalonia.Logging;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class UiLogTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_uilog_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void Format_FillsPlaceholdersInOrder()
    {
        Assert.Equal("An error binding Text to Foo: boom",
            UiLog.Format("An error binding {Property} to {Expression}: {Message}", new object?[] { "Text", "Foo", "boom" }));
    }

    [Fact]
    public void Writes_WarningsOnce_AndSkipsLowerLevels()
    {
        var log = new UiLog(LogEventLevel.Warning, _dir);
        log.Log(LogEventLevel.Information, "Binding", null, "ignored");
        log.Log(LogEventLevel.Warning, "Binding", this, "Bad {Path}", "Foo");
        log.Log(LogEventLevel.Warning, "Binding", this, "Bad {Path}", "Foo"); // duplicate
        log.Log(LogEventLevel.Error, "Layout", null, "Broken");

        var lines = File.ReadAllLines(log.CurrentPath);
        Assert.Equal(2, lines.Length);
        Assert.Contains("Warning [Binding] (UiLogTests) Bad Foo", lines[0]);
        Assert.Contains("Error [Layout] Broken", lines[1]);
        Assert.DoesNotContain("ignored", File.ReadAllText(log.CurrentPath));
        Assert.NotEqual(0xEF, File.ReadAllBytes(log.CurrentPath)[0]); // no BOM
    }
}
