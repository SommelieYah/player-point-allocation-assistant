using System;
using System.Globalization;
using Avalonia.Data.Converters;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Converters;

/// <summary>Attribute key → friendly name for display ("def_awareness" → "Defensive Awareness"). One-way.</summary>
public sealed class AttributeDisplayNameConverter : IValueConverter
{
    public static readonly AttributeDisplayNameConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s && !string.IsNullOrWhiteSpace(s) ? AttributeRules.DisplayName(s) : value;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
