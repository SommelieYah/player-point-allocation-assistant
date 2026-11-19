using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace eFootballProgressionPlanner.Converters;

/// <summary>
/// Maps a signed numeric delta to a muted brush for DataGrid scanning:
/// positive → muted green, negative → muted red, zero/near-zero → muted gray.
/// Used by Gap (ScoreAfter − leader) and Gain (After − Before).
/// </summary>
public sealed class SignedDeltaBrushConverter : IValueConverter
{
    public static readonly SignedDeltaBrushConverter Instance = new();

    private static readonly IBrush Positive = SolidColorBrush.Parse("#4ADE80"); // good (palette)
    private static readonly IBrush Negative = SolidColorBrush.Parse("#F87171"); // bad (palette)
    private static readonly IBrush Neutral = SolidColorBrush.Parse("#A1A1AA");  // muted text (palette)

    private const double Epsilon = 0.05;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        double n;
        switch (value)
        {
            case double d:
                n = d;
                break;
            case float f:
                n = f;
                break;
            case int i:
                n = i;
                break;
            case string s when double.TryParse(s, NumberStyles.Float, culture, out var parsed):
                n = parsed;
                break;
            case string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var inv):
                n = inv;
                break;
            default:
                return Neutral;
        }

        if (n > Epsilon) return Positive;
        if (n < -Epsilon) return Negative;
        return Neutral;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
