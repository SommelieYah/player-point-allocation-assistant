using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace eFootballProgressionPlanner.Converters;

/// <summary>True/Visible when numeric level &gt; 0 (or bool true); else collapses the control.</summary>
public sealed class NonZeroToVisibilityConverter : IValueConverter
{
    public static readonly NonZeroToVisibilityConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int i) return i > 0;
        if (value is bool b) return b;
        if (value is double d) return d > 0;
        return false;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
