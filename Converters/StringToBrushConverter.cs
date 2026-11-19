using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace eFootballProgressionPlanner.Converters;

/// <summary>Converts a hex colour string (e.g. #16A34A) to an IBrush for bindings.</summary>
public sealed class StringToBrushConverter : IValueConverter
{
    public static readonly StringToBrushConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string s && !string.IsNullOrWhiteSpace(s))
        {
            try
            {
                return Brush.Parse(s);
            }
            catch
            {
                return Brushes.Gray;
            }
        }
        return Brushes.Gray;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
