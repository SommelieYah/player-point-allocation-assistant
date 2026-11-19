using System;
using System.IO;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class CrashLogTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_crashlog_" + Guid.NewGuid().ToString("N"));

    public CrashLogTests()
    {
        CrashLog.DirectoryOverride = _dir;
        CrashLog.ShowDialogs = false;
    }

    public void Dispose()
    {
        CrashLog.DirectoryOverride = null;
        CrashLog.ShowDialogs = true;
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    static Exception Thrown()
    {
        try { throw new InvalidOperationException("outer", new FileNotFoundException("missing roles file")); }
        catch (Exception ex) { return ex; }
    }

    [Fact]
    public void Report_WritesFile_WithContextMessageInnerExceptionAndStack()
    {
        var path = CrashLog.Report(Thrown(), "Startup failed", fatal: true);

        Assert.NotNull(path);
        Assert.StartsWith(_dir, path);
        var text = File.ReadAllText(path!);
        Assert.Contains("Startup failed", text);
        Assert.Contains("InvalidOperationException: outer", text);
        Assert.Contains("missing roles file", text);   // inner exception
        Assert.Contains("BaseDir:", text);
        Assert.Contains(nameof(Thrown), text);           // stack trace
    }

    [Fact]
    public void Write_NeverThrows_WhenDirectoryIsUnusable()
    {
        // A file where the log directory should be makes CreateDirectory fail.
        Directory.CreateDirectory(Path.GetDirectoryName(_dir)!);
        File.WriteAllText(_dir, "not a directory");
        try
        {
            Assert.Null(CrashLog.Write(Thrown(), "x"));
        }
        finally
        {
            File.Delete(_dir);
        }
    }
}
