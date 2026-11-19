using System.Reflection;

namespace eFootballProgressionPlanner.Services;

/// <summary>App name and version (from the csproj &lt;Version&gt;), for the title bar, gear menu and crash logs.</summary>
public static class AppInfo
{
    public const string ProductName = "Progression Planner for eFootball";

    /// <summary>e.g. "1.0.0".</summary>
    public static string Version { get; } = ReadVersion();

    public static string Title => $"{ProductName} {Version}" + (CsvPlayerLoader.IsPortableBuild ? "" : " (dev)");

    static string ReadVersion()
    {
        var asm = typeof(AppInfo).Assembly;
        var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            var plus = info.IndexOf('+');
            return plus > 0 ? info[..plus] : info;
        }
        return asm.GetName().Version?.ToString(3) ?? "0.0.0";
    }
}
