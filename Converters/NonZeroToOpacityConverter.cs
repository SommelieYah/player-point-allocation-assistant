using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace eFootballProgressionPlanner.Converters;

/// <summary>Maps numeric level (or bool invested) to opacity: invested → 1.0, zero → 0.30.</summary>
public sealed class NonZeroToOpacityConverter : IValueConverter
{
    public static readonly NonZeroToOpacityConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int i) return i > 0 ? 1.0 : 0.30;
        if (value is bool b) return b ? 1.0 : 0.30;
        if (value is double d) return d > 0 ? 1.0 : 0.30;
        return 0.30;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
