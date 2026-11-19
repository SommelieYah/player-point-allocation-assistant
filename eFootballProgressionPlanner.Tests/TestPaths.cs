using System.IO;
using System.Runtime.CompilerServices;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Finds test data relative to the source tree, so tests run on any machine.</summary>
internal static class TestPaths
{
    /// <summary>
    /// Path to a CSV in an <c>Imports</c> folder, searching upward from the test project
    /// (project <c>Imports/</c> first, then the efp root's <c>Imports/</c>).
    /// </summary>
    public static string ImportCsv(string fileName, [CallerFilePath] string callerFile = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(callerFile)!);
        for (; dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "Imports", fileName);
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException($"Imports/{fileName} not found above {Path.GetDirectoryName(callerFile)}");
    }
}
