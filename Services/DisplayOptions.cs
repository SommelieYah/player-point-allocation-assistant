using System;
using System.Collections.Generic;
using System.Linq;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Grid display rules (Settings → Display…): text size, row height and font, and the Compact /
/// Comfortable / Dense presets as combinations of them. Pure numbers, no UI.
/// </summary>
public static class DisplayOptions
{
    public const double MinTextSize = 9, MaxTextSize = 18, MaxRowHeight = 60;

    /// <summary>The named text sizes; any whole size from 9 to 18 can be typed instead.</summary>
    public static readonly IReadOnlyList<(string Name, double Size)> TextSizes = new[]
    {
        ("Small", 11.0), ("Medium", 12.0), ("Large", 13.0), ("Extra large", 14.0),
    };

    /// <summary>The fonts on offer: Inter (bundled) or the operating system's own.</summary>
    public static readonly IReadOnlyList<string> Fonts = new[] { "Inter", "System" };

    public static string FontFamilyFor(string font) =>
        string.Equals(font, "System", StringComparison.OrdinalIgnoreCase) ? "$Default" : "Inter, Segoe UI, sans-serif";

    /// <summary>The smallest row that fits text of this size with a little room above and below (12 → 20).</summary>
    public static double MinRowHeight(double textSize) => Math.Ceiling(ClampText(textSize) * 1.4) + 3;

    /// <summary>Row heights by name, relative to the text: Tight = the minimum, Normal +10, Roomy +14.</summary>
    public static readonly IReadOnlyList<(string Name, double Extra)> RowChoices = new[]
    {
        ("Tight", 0.0), ("Normal", 10.0), ("Roomy", 14.0),
    };

    public static double RowHeightFor(string choice, double textSize) =>
        MinRowHeight(textSize) + RowChoices.FirstOrDefault(c => c.Name == choice).Extra;

    /// <summary>The named row height this is for this text size, or "" for an exact height.</summary>
    public static string RowChoiceOf(double rowHeight, double textSize) =>
        RowChoices.FirstOrDefault(c => Math.Abs(MinRowHeight(textSize) + c.Extra - rowHeight) < 0.5).Name ?? "";

    /// <summary>The presets: Compact = Medium text, Normal rows; Comfortable = Large, Roomy; Dense = Medium, Tight.</summary>
    public static readonly IReadOnlyList<(string Name, double Text, string Rows)> Presets = new[]
    {
        ("Compact", 12.0, "Normal"), ("Comfortable", 13.0, "Roomy"), ("Dense", 12.0, "Tight"),
    };

    /// <summary>The preset these numbers make, or "Custom".</summary>
    public static string PresetOf(double textSize, double rowHeight) =>
        Presets.FirstOrDefault(p => Math.Abs(p.Text - textSize) < 0.01
                                    && Math.Abs(RowHeightFor(p.Rows, p.Text) - rowHeight) < 0.5).Name ?? "Custom";

    public static (double Text, double Row)? PresetValues(string preset) =>
        Presets.Where(p => string.Equals(p.Name, preset, StringComparison.OrdinalIgnoreCase))
            .Select(p => ((double, double)?)(p.Text, RowHeightFor(p.Rows, p.Text))).FirstOrDefault();

    public static double ClampText(double size) => Math.Clamp(Math.Round(size), MinTextSize, MaxTextSize);

    /// <summary>Row height kept between the text's minimum and 60.</summary>
    public static double ClampRow(double rowHeight, double textSize) =>
        Math.Clamp(Math.Round(rowHeight), MinRowHeight(textSize), MaxRowHeight);

    /// <summary>Tight rows use the packed cell spacing (the grid's "dense" look).</summary>
    public static bool IsTight(double rowHeight, double textSize) => rowHeight < MinRowHeight(textSize) + 5;
}
