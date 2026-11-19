using System;
using System.Collections.Generic;
using System.Linq;

namespace eFootballProgressionPlanner.Models;

/// <summary>One position a player can play, for the Overview "Positions" row.</summary>
public sealed class PositionChip
{
    /// <summary>Pitch order used for the row.</summary>
    public static readonly string[] PitchOrder =
        { "GK", "CB", "LB", "RB", "DMF", "CMF", "LMF", "RMF", "AMF", "LWF", "RWF", "SS", "CF" };

    public string Position { get; init; } = "";
    public bool IsNatural { get; init; }
    public bool IsTrainable { get; init; }
    public bool IsNone => !IsNatural && !IsTrainable;
    /// <summary>The position the current role is being judged at (lime outline).</summary>
    public bool IsCurrent { get; init; }
    /// <summary>The position printed on the card.</summary>
    public bool IsCardPosition { get; init; }

    public string Label => IsCardPosition ? Position + " ★" : Position;

    public string Tooltip
    {
        get
        {
            var parts = new List<string> { Position, IsNatural ? "Natural" : IsTrainable ? "Trainable" : "Not natural or trainable" };
            if (IsCardPosition) parts.Add("card position");
            if (IsCurrent) parts.Add("viewing as this");
            return string.Join(" · ", parts);
        }
    }

    /// <summary>
    /// Chips for every natural/trainable position, in pitch order. The current position(s) are
    /// always included (marked "not natural or trainable" if the player has neither there).
    /// </summary>
    public static IReadOnlyList<PositionChip> Build(Player player, IEnumerable<string> currentPositions)
    {
        var current = new HashSet<string>(currentPositions.Where(p => !string.IsNullOrWhiteSpace(p)),
            StringComparer.OrdinalIgnoreCase);
        var card = (player.Position ?? "").Trim();
        var chips = new List<PositionChip>();
        foreach (var pos in PitchOrder)
        {
            player.Affinities.TryGetValue(pos, out var raw);
            var aff = (raw ?? "").Trim().ToUpperInvariant();
            bool n = aff == "N", t = aff == "T";
            bool isCurrent = current.Contains(pos);
            if (!n && !t && !isCurrent) continue;
            chips.Add(new PositionChip
            {
                Position = pos,
                IsNatural = n,
                IsTrainable = t,
                IsCurrent = isCurrent,
                IsCardPosition = string.Equals(card, pos, StringComparison.OrdinalIgnoreCase),
            });
        }
        return chips;
    }
}
