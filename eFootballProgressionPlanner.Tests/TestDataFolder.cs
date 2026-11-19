using System.IO;
using System.Runtime.CompilerServices;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Safety net: before any test runs, point the data folder at a temp efp root, so a test that
/// forgets RootOverride writes First 23 / manual-level settings there instead of the real
/// efp/Settings (the automatic search finds the repo root), and PlannerData (settings.json, roles,
/// logs) lands in the temp folder too. Tests that set DataFolder restore
/// <see cref="Path"/> afterwards.
/// </summary>
internal static class TestDataFolder
{
    public static string Path { get; private set; } = "";

    [ModuleInitializer]
    internal static void Init()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "efp_tests_data_" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(System.IO.Path.Combine(Path, "Imports"));
        CsvPlayerLoader.DataFolder = Path;
        // Pointer file, old settings/roles/logs folders: temp too, so tests never read or
        // write the real %APPDATA% / %LOCALAPPDATA% (settings.json etc. follow the data folder).
        DataPaths.LegacyRoamingDirOverride = System.IO.Path.Combine(Path, "_legacy_roaming");
        DataPaths.LegacyLocalDirOverride = System.IO.Path.Combine(Path, "_legacy_local");
    }
}
