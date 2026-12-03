using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;

namespace eFootballProgressionPlanner.Services;

/// <summary>How a proposed role change moves the loaded squad's ranking in one role.</summary>
public sealed record RoleImpact(string Role, IReadOnlyList<string> TopIn, IReadOnlyList<string> TopOut, int TopReordered, int PositionsChanged, int Players)
{
    public string Describe()
    {
        if (TopIn.Count == 0 && TopReordered == 0)
            return PositionsChanged == 0 ? "no change in the ranking" : $"top {RuleImpact.Top} unchanged; {PositionsChanged} lower places move";
        string s = TopIn.Count == 0
            ? $"top {RuleImpact.Top} reordered ({TopReordered} places)"
            : $"top {RuleImpact.Top}: in {string.Join(", ", TopIn)} · out {string.Join(", ", TopOut)}";
        return s + $" · {PositionsChanged} of {Players} places move";
    }
}

/// <summary>
/// Ranks the loaded cards by Fit (as the role grids do) in each affected role, before and after a proposed
/// change, using registry previews so nothing is saved. Each role needs two allocations per card, so call
/// it off the UI thread.
/// </summary>
public static class RuleImpact
{
    public const int Top = 10;

    public static List<RoleImpact> Compute(IReadOnlyList<Player> players, IEnumerable<(string Role, RoleDefinition After)> changes,
        CancellationToken ct = default, IProgress<string>? progress = null)
    {
        var result = new List<RoleImpact>();
        foreach (var (role, after) in changes)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(role);
            var key = RoleRegistry.RegisterPreview(after);
            try
            {
                var before = Rank(players, role, ct);
                var now = Rank(players, key, ct);
                var b10 = before.Take(Top).ToList();
                var n10 = now.Take(Top).ToList();
                var posBefore = before.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => x.i, StringComparer.Ordinal);
                int moved = now.Select((n, i) => (n, i)).Count(x => posBefore.TryGetValue(x.n, out var j) && j != x.i);
                result.Add(new RoleImpact(role,
                    n10.Except(b10, StringComparer.Ordinal).ToList(),
                    b10.Except(n10, StringComparer.Ordinal).ToList(),
                    b10.Zip(n10).Count(p => p.First != p.Second),
                    moved, players.Count));
            }
            finally
            {
                RoleRegistry.RemovePreview(key);
            }
        }
        return result;
    }

    /// <summary>
    /// Card names ordered by Fit, best first (ties by name). Cards that share a name are told apart by load
    /// order ("Name (2)"), so the same card gets the same label in both rankings.
    /// </summary>
    public static List<string> Rank(IReadOnlyList<Player> players, string methodology, CancellationToken ct = default)
    {
        var labels = Labels(players);
        var fits = new double[players.Count];
        Parallel.For(0, players.Count, new ParallelOptions { CancellationToken = ct }, i =>
        {
            var p = players[i];
            var res = new ProgressionEngine().Allocate(p, methodology);
            fits[i] = ProgressionEngine.First23RoleFitBreakdown(p, methodology, res).Total;
        });
        return Enumerable.Range(0, players.Count)
            .OrderByDescending(i => fits[i]).ThenBy(i => labels[i], StringComparer.Ordinal)
            .Select(i => labels[i]).ToList();
    }

    static string[] Labels(IReadOnlyList<Player> players)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var labels = new string[players.Count];
        for (int i = 0; i < players.Count; i++)
        {
            string n = players[i].Name;
            int k = seen.TryGetValue(n, out var c) ? c + 1 : 1;
            seen[n] = k;
            labels[i] = k == 1 ? n : $"{n} ({k})";
        }
        return labels;
    }
}
