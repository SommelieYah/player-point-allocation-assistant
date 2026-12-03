using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Theme colours for code that builds brushes itself (converters, the radar chart), read from
/// Themes/AppTheme.axaml for the current theme variant. The fallback is used when no app is running
/// (unit tests without Avalonia) and is always the Dark value.
/// </summary>
public static class ThemeBrushes
{
    public static bool IsLight =>
        Application.Current?.ActualThemeVariant == ThemeVariant.Light;

    public static IBrush Get(string key, string darkFallback)
    {
        var app = Application.Current;
        if (app != null && app.TryGetResource(key, app.ActualThemeVariant, out var value) && value is IBrush brush)
            return brush;
        return SolidColorBrush.Parse(darkFallback);
    }

    /// <summary>The brush's colour as "#AARRGGBB" (for bindings that take a colour string).</summary>
    public static string Hex(string key, string darkFallback) =>
        Get(key, darkFallback) is ISolidColorBrush b ? b.Color.ToString() : darkFallback;
}
