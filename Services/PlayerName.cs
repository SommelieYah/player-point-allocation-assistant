using System;
using System.Text.RegularExpressions;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Normalize player names so "Tiago Ferreira", "Tiago Ferreira 1st", "Tiago Ferreira 2nd"
/// compete as one identity when shortlisting by After score.
/// </summary>
public static class PlayerName
{
    // "… 1st" / "2nd" / "3rd" / "4th" / "21st" etc. at end
    private static readonly Regex OrdinalSuffix = new(
        @"\s+\d+(st|nd|rd|th)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // trailing Jr / Jr.
    private static readonly Regex JrSuffix = new(
        @"\s+Jr\.?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string BaseName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        var s = name.Trim();
        // Strip NEW prefix used for unjoined cards (keep identity of underlying name)
        if (s.StartsWith("NEW", StringComparison.OrdinalIgnoreCase) && s.Length > 3
            && !char.IsWhiteSpace(s[3]))
        {
            // "NEWJules" style — do not strip; real NEW prefix with space:
        }
        if (s.StartsWith("NEW ", StringComparison.OrdinalIgnoreCase))
            s = s[4..].Trim();

        s = OrdinalSuffix.Replace(s, "");
        s = JrSuffix.Replace(s, "");
        // Collapse internal whitespace
        s = Regex.Replace(s, @"\s+", " ").Trim();
        return s;
    }
}
