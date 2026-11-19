using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;

namespace eFootballProgressionPlanner.Services;

/// <summary>Blue booster definition: +<see cref="BoosterService.BonusPerAttribute"/> to each listed attribute.</summary>
public sealed class BoosterDefinition
{
    public string Name { get; init; } = "";
    public string[] Attributes { get; init; } = Array.Empty<string>();
}

/// <summary>Ranked suggestion for a player + methodology (no allocation change).</summary>
public sealed class BoosterRankItem
{
    public int Rank { get; init; }
    public string Name { get; init; } = "";
    /// <summary>Fit_AfterScore if this booster (or pair) is applied after current allocation.</summary>
    public double Score { get; init; }
    public string ScoreLabel => Score.ToString("0.00");
    /// <summary>ScoreAfter (or AllSkills) with booster applied.</summary>
    public double AfterScore { get; init; }
    /// <summary>Fit gain vs the same role planned with no booster.</summary>
    public double FitDelta { get; init; }
    public string FitDeltaLabel => FitDelta.ToString("+0.00;-0.00;0.00");
    /// <summary>Training points the S→A→B floor stage no longer needs (go to other stats instead).</summary>
    public int PointsFreed { get; init; }
    public string PointsFreedLabel => PointsFreed > 0 ? $"frees {PointsFreed} pt{(PointsFreed == 1 ? "" : "s")}" : "";
    /// <summary>True when the score comes from re-running the allocation with this booster.</summary>
    public bool Replanned { get; init; }
    /// <summary>The card's current booster (ranked alongside its replacements).</summary>
    public bool IsCurrent { get; init; }
    public string Detail { get; init; } = "";
    public string DisplayLine => $"#{Rank} {Name}  Fit {ScoreLabel}";
}

/// <summary>
/// Blue booster definitions, card-booster parsing/bonuses, and ranking of boosters by the
/// Fit_AfterScore you would get if the booster were added after the current progression
/// allocation (on top of any booster the card already has). Ranking does not change allocation.
/// Game rule (Docs/SOURCES_LEDGER.md S11): boosters add <see cref="BonusPerAttribute"/> to each of
/// their four attributes AFTER the manager boost and the 99 cap, unscaled (99 → 100).
/// 2026-11-13: owner confirmed boosters are +1 per attribute in-game (previous notes said +2).
/// </summary>
public static class BoosterService
{
    /// <summary>In-match bonus each booster adds to each of its attributes (the only place this lives).</summary>
    public const int BonusPerAttribute = 1;

    public static readonly BoosterDefinition[] All = new[]
    {
        B("Accuracy", "low_pass", "lofted_pass", "finishing", "kicking_power"),
        B("Aerial", "finishing", "heading", "jumping", "physical_contact"),
        B("Aerial Block", "heading", "def_awareness", "jumping", "physical_contact"),
        B("Agility", "speed", "acceleration", "balance", "stamina"),
        B("Balancer", "att_awareness", "def_awareness", "acceleration", "stamina"),
        B("Ball Protection", "ball_control", "tight_possession", "physical_contact", "balance"),
        B("Ball-carrying", "dribbling", "tight_possession", "speed", "balance"),
        B("Breakthrough", "dribbling", "speed", "kicking_power", "physical_contact"),
        B("Counter", "low_pass", "tackling", "def_engagement", "physical_contact"),
        B("Crossing", "lofted_pass", "curl", "speed", "stamina"),
        B("Defending", "def_awareness", "tackling", "acceleration", "jumping"),
        B("Duelling", "def_awareness", "tackling", "speed", "stamina"),
        B("Fantasista", "ball_control", "dribbling", "finishing", "balance"),
        B("Free-kick Taking", "finishing", "set_piece", "curl", "kicking_power"),
        B("Goalkeeping", "gk_awareness", "gk_catching", "gk_parrying", "gk_reflexes"),
        B("Hard Worker", "aggression", "acceleration", "physical_contact", "stamina"),
        B("Off the Ball", "att_awareness", "speed", "acceleration", "stamina"),
        B("Offence Creator", "att_awareness", "ball_control", "low_pass", "kicking_power"),
        B("Passing", "low_pass", "lofted_pass", "curl", "kicking_power"),
        B("Physicality", "jumping", "physical_contact", "balance", "stamina"),
        B("Rebuilding", "low_pass", "def_awareness", "aggression", "def_engagement"),
        B("Regista", "tight_possession", "low_pass", "def_awareness", "tackling"),
        B("Saving", "gk_awareness", "gk_parrying", "gk_reflexes", "gk_reach"),
        B("Shooting", "ball_control", "finishing", "kicking_power", "physical_contact"),
        B("Shutdown", "def_awareness", "tackling", "def_engagement", "speed"),
        B("Stealing", "tackling", "aggression", "acceleration", "physical_contact"),
        B("Strength", "speed", "kicking_power", "jumping", "physical_contact"),
        B("Striker's Instinct", "att_awareness", "ball_control", "finishing", "acceleration"),
        B("Technique", "ball_control", "dribbling", "tight_possession", "low_pass"),
    };

    static BoosterDefinition B(string name, params string[] attrs) =>
        new() { Name = name, Attributes = attrs };

    // ---- Card boosters (import column) ----

    static string Key(string name) =>
        new string((name ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    static readonly Dictionary<string, BoosterDefinition> ByKey =
        All.ToDictionary(b => Key(b.Name), b => b);

    /// <summary>Definition for a booster name, matched ignoring case, spaces and punctuation ("aerialblock").</summary>
    public static BoosterDefinition? Find(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : ByKey.GetValueOrDefault(Key(name));

    static readonly System.Text.RegularExpressions.Regex Separators =
        new(@"\s*(?:[,;/+]|\s&\s)\s*", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// Splits an import cell ("Regista", "Regista, Duelling", "regista / aerial block") into canonical
    /// names; anything unrecognised is returned in <paramref name="unknown"/>.
    /// </summary>
    public static List<string> ParseNames(string? cell, List<string>? unknown = null)
    {
        var names = new List<string>();
        if (string.IsNullOrWhiteSpace(cell)) return names;
        foreach (var raw in Separators.Split(cell.Trim()))
        {
            var part = raw.Trim();
            if (part.Length == 0) continue;
            var def = Find(part);
            if (def == null) unknown?.Add(part);
            else if (!names.Contains(def.Name)) names.Add(def.Name);
        }
        return names;
    }

    /// <summary>In-match bonus the player's card boosters add to <paramref name="attr"/> (0 if none).</summary>
    public static int BonusFor(Player? player, string attr)
    {
        if (player?.Boosters == null || player.Boosters.Count == 0) return 0;
        int bonus = 0;
        foreach (var name in player.Boosters)
        {
            var def = Find(name);
            if (def != null && def.Attributes.Contains(attr, StringComparer.OrdinalIgnoreCase))
                bonus += BonusPerAttribute;
        }
        return bonus;
    }

    /// <summary>attr → total bonus for the player's card boosters.</summary>
    public static Dictionary<string, int> BonusMap(Player? player)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (player?.Boosters == null) return map;
        foreach (var name in player.Boosters)
            if (Find(name) is { } def)
                foreach (var a in def.Attributes)
                    map[a] = map.GetValueOrDefault(a) + BonusPerAttribute;
        return map;
    }

    /// <summary>"Regista (+1 Tight Possession · Low Pass · Defensive Awareness · Tackling)" per booster.</summary>
    public static string Describe(Player? player)
    {
        if (player?.Boosters == null || player.Boosters.Count == 0) return "";
        return string.Join("; ", player.Boosters.Select(n => Find(n) is { } d
            ? $"{d.Name} (+{BonusPerAttribute} {string.Join(" · ", d.Attributes.Select(AttributeRules.DisplayName))})"
            : n));
    }

    static bool IsGkRole(string methodology) =>
        methodology.StartsWith("GK", StringComparison.OrdinalIgnoreCase);

    static bool IsGkBooster(BoosterDefinition b) =>
        b.Attributes.Any(a => a.StartsWith("gk_", StringComparison.OrdinalIgnoreCase));

    static IEnumerable<BoosterDefinition> Eligible(string methodology) =>
        All.Where(b => IsGkBooster(b) == IsGkRole(methodology));

    static Dictionary<string, int> BoostMap(params BoosterDefinition[] boosters)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var b in boosters)
        {
            foreach (var a in b.Attributes)
                map[a] = map.GetValueOrDefault(a) + BonusPerAttribute;
        }
        return map;
    }

    /// <summary>
    /// Copy of the post-allocation card with extra boosters equipped (attributes unchanged — boosters
    /// count in-match via <see cref="ProgressionEngine.InMatchValue"/>, after the 99 cap).
    /// </summary>
    public static Player WithBoosters(Player trained, IEnumerable<BoosterDefinition> extra)
    {
        var copy = trained.Clone();
        foreach (var b in extra)
            if (!copy.Boosters.Contains(b.Name)) copy.Boosters.Add(b.Name);
        return copy;
    }

    /// <summary>
    /// Fit_AfterScore with <paramref name="extra"/> boosters equipped on top of the card's own:
    /// same formula as First23RoleFit (profile from in-match attrs + body from original frame + After×0.12).
    /// </summary>
    public static (double Fit, double After, string Detail) EvaluateBoostedFit(
        Player trainedPostAllocation,
        Player? original,
        string methodology,
        IReadOnlyCollection<BoosterDefinition> extra,
        bool useAllSkillsScore)
    {
        var boosted = WithBoosters(trainedPostAllocation, extra);
        var bodySrc = original ?? trainedPostAllocation;

        double after = useAllSkillsScore
            ? ProgressionEngine.ScoreWithAllRequiredSkills(boosted, methodology, bodySrc)
            : ProgressionEngine.Score(boosted, methodology);

        var (wS, wA, wB) = ProgressionEngine.GetProfileCompletionWeights(methodology);
        double wSum = wS + wA + wB;
        if (wSum < 1e-9) wSum = 1;
        double s = ProgressionEngine.BandAbsoluteCompletionPct(boosted, methodology, "S");
        double a = ProgressionEngine.BandAbsoluteCompletionPct(boosted, methodology, "A");
        double b = ProgressionEngine.BandAbsoluteCompletionPct(boosted, methodology, "B");
        double profile = 100.0 * (s * wS + a * wA + b * wB) / wSum;
        double body = ProgressionEngine.BodyFitBonus(bodySrc, methodology);
        // Same formula as ProgressionEngine.First23RoleFitBreakdown, so estimates compare with re-plans
        double fit = ProgressionEngine.Scoring == ScoringModel.Curve
            ? after + body * ProgressionEngine.CurveBodyFitScale
            : profile + body + after * 0.12;

        var bits = new List<string>();
        foreach (var attr in BoostMap(extra.ToArray()).Keys.OrderBy(k => k))
        {
            int trained = trainedPostAllocation.GetAttr(attr);
            int before = ProgressionEngine.InMatchValue(trainedPostAllocation, attr, trained);
            int end = ProgressionEngine.InMatchValue(boosted, attr, trained);
            bits.Add($"{attr.Replace('_', ' ')} {before}→{end}");
        }
        bits.Add($"After {after:0.00}");
        bits.Add($"Fit {fit:0.00}");
        return (Math.Round(fit, 2), Math.Round(after, 2), string.Join(" · ", bits));
    }

    /// <summary>Fit with only the card's own boosters (the ranking baseline).</summary>
    public static double BaselineFit(
        Player trainedPostAllocation,
        Player? original,
        string methodology,
        bool useAllSkillsScore)
    {
        return EvaluateBoostedFit(
            trainedPostAllocation, original, methodology,
            Array.Empty<BoosterDefinition>(), useAllSkillsScore).Fit;
    }

    // ---- Re-planning recommender ----
    // Each candidate booster is evaluated by re-running the allocation on the ORIGINAL (pre-training)
    // card with that booster equipped, so training points it frees are spent elsewhere. Candidates
    // REPLACE the card's own booster (the current one is ranked alongside them, marked IsCurrent).

    /// <summary>Allocations run by the recommender (cache misses); for tests and timings.</summary>
    public static int AllocationsRun => _allocationsRun;
    static int _allocationsRun;

    /// <summary>Pairs re-planned after the cheap ranking (the rest keep the cheap score).</summary>
    public const int PairsReplanned = 10;

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (double Fit, double After, ProgressionResult Result)> Cache = new();
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> FloorCostCache = new();

    /// <summary>Forget cached re-plans (role data, scoring or player data changed).</summary>
    public static void ClearCache()
    {
        Cache.Clear();
        FloorCostCache.Clear();
    }

    /// <summary>Training points needed to close the role's floors with exactly these boosters (cached).</summary>
    public static int FloorCost(Player original, string methodology, IReadOnlyCollection<string> boosters)
    {
        var key = CacheKey(original, methodology, boosters, false);
        if (FloorCostCache.TryGetValue(key, out var hit)) return hit;
        var card = original.Clone();
        card.Boosters = boosters.ToList();
        int cost = new ProgressionEngine().PointsToCloseFloors(card, methodology);
        FloorCostCache[key] = cost;
        return cost;
    }

    static string CacheKey(Player original, string methodology, IEnumerable<string> boosters, bool useAllSk) =>
        string.Join("|", original.PlayerId, original.Name, original.ProgressionPoints, methodology,
            ProgressionEngine.ManagerBoost, ProgressionEngine.Scoring, useAllSk,
            string.Join("+", boosters.OrderBy(b => b, StringComparer.OrdinalIgnoreCase)),
            string.Join(",", original.Attributes.OrderBy(kv => kv.Key).Select(kv => kv.Value)),
            string.Join(",", original.Skills),
            ForcedTargetStore.Describe(ForcedTargetStore.Effective(original.PlayerId, methodology)));

    /// <summary>Fit/After of <paramref name="original"/> planned for the role with exactly these boosters.</summary>
    public static (double Fit, double After, ProgressionResult Result) Replan(
        Player original, string methodology, IReadOnlyCollection<string> boosters, bool useAllSk)
    {
        var key = CacheKey(original, methodology, boosters, useAllSk);
        if (Cache.TryGetValue(key, out var hit)) return hit;
        var card = original.Clone();
        card.Boosters = boosters.ToList();
        var result = new ProgressionEngine().Allocate(card, methodology,
            forcedTargets: ForcedTargetStore.TryGet(original.PlayerId, methodology));
        System.Threading.Interlocked.Increment(ref _allocationsRun);
        double fit = ProgressionEngine.First23RoleFit(card, methodology, result, useAllSk);
        double after = useAllSk && result.ScoreAfterAllSkills > 0 ? result.ScoreAfterAllSkills : result.ScoreAfter;
        var value = (Math.Round(fit, 2), Math.Round(after, 2), result);
        Cache[key] = value;
        return value;
    }

    static string AttrChanges(ProgressionResult none, ProgressionResult with, Player noneCard, Player withCard)
    {
        var bits = new List<string>();
        foreach (var a in with.FinalAttributes.Keys.OrderBy(k => k))
        {
            int x = ProgressionEngine.InMatchValue(noneCard, a, none.FinalAttributes.GetValueOrDefault(a, noneCard.GetAttr(a)));
            int y = ProgressionEngine.InMatchValue(withCard, a, with.FinalAttributes[a]);
            if (x != y) bits.Add($"{a.Replace('_', ' ')} {x}→{y}");
        }
        return bits.Count == 0 ? "no in-match changes" : string.Join(" · ", bits);
    }

    /// <summary>
    /// Ranks every eligible single booster by the Fit of a re-planned build with it equipped
    /// (replacing the card's own booster). FitDelta = gain vs the same role with no booster.
    /// </summary>
    public static IReadOnlyList<BoosterRankItem> RankFor(
        Player original, string methodology, bool useAllSkillsScore = false, int take = 12)
    {
        if (original?.Attributes == null || string.IsNullOrWhiteSpace(methodology))
            return Array.Empty<BoosterRankItem>();
        var noneCard = original.Clone(); noneCard.Boosters = new List<string>();
        var none = Replan(original, methodology, Array.Empty<string>(), useAllSkillsScore);
        var current = new HashSet<string>(original.Boosters ?? new List<string>(), StringComparer.OrdinalIgnoreCase);

        var candidates = Eligible(methodology).ToList();
        var replans = new (double Fit, double After, ProgressionResult Result)[candidates.Count];
        System.Threading.Tasks.Parallel.For(0, candidates.Count,
            i => replans[i] = Replan(original, methodology, new[] { candidates[i].Name }, useAllSkillsScore));

        // Points freed are measured only for the boosters that will be shown
        var shown = Enumerable.Range(0, candidates.Count)
            .OrderByDescending(i => replans[i].Fit).ThenBy(i => candidates[i].Name).Take(take).ToList();
        int noneCost = FloorCost(original, methodology, Array.Empty<string>());
        var costs = new int[candidates.Count];
        System.Threading.Tasks.Parallel.ForEach(shown,
            i => costs[i] = FloorCost(original, methodology, new[] { candidates[i].Name }));

        var scored = new List<BoosterRankItem>();
        foreach (int i in shown)
        {
            var b = candidates[i];
            var r = replans[i];
            var withCard = original.Clone(); withCard.Boosters = new List<string> { b.Name };
            int freed = Math.Max(0, noneCost - costs[i]);
            scored.Add(new BoosterRankItem
            {
                Name = current.Contains(b.Name) ? b.Name + " (current)" : b.Name,
                Score = r.Fit,
                AfterScore = r.After,
                FitDelta = Math.Round(r.Fit - none.Fit, 2),
                PointsFreed = freed,
                Replanned = true,
                IsCurrent = current.Contains(b.Name),
                Detail = $"Re-planned with {b.Name}: {AttrChanges(none.Result, r.Result, noneCard, withCard)} · " +
                         $"After {r.After:0.00} · Fit {r.Fit:0.00} ({r.Fit - none.Fit:+0.00;-0.00} vs no booster)" +
                         (freed > 0 ? $" · frees {freed} pt{(freed == 1 ? "" : "s")} from floors" : "")
            });
        }
        return Ranked(scored, take);
    }

    /// <summary>
    /// Ranks booster pairs: every pair cheaply (boost added to the no-booster build, no re-plan),
    /// then the top <see cref="PairsReplanned"/> are re-planned and reordered by the re-planned Fit.
    /// </summary>
    public static IReadOnlyList<BoosterRankItem> RankPairsFor(
        Player original, string methodology, bool useAllSkillsScore = false, int take = 24)
    {
        if (original?.Attributes == null || string.IsNullOrWhiteSpace(methodology))
            return Array.Empty<BoosterRankItem>();
        var none = Replan(original, methodology, Array.Empty<string>(), useAllSkillsScore);
        var noneCard = original.Clone(); noneCard.Boosters = new List<string>();
        var trainedNone = none.Result.Trained.Clone(); trainedNone.Boosters = new List<string>();
        var list = Eligible(methodology).ToList();

        var cheap = new List<(BoosterDefinition A, BoosterDefinition B, double Fit, double After, string Detail)>();
        for (int i = 0; i < list.Count; i++)
            for (int j = i + 1; j < list.Count; j++)
            {
                var (fit, after, detail) = EvaluateBoostedFit(
                    trainedNone, noneCard, methodology, new[] { list[i], list[j] }, useAllSkillsScore);
                cheap.Add((list[i], list[j], fit, after, detail));
            }
        cheap = cheap.OrderByDescending(x => x.Fit).ThenBy(x => x.A.Name).ThenBy(x => x.B.Name).ToList();

        int top = Math.Min(PairsReplanned, cheap.Count);
        var pairPlans = new (double Fit, double After, ProgressionResult Result)[top];
        var pairCosts = new int[top];
        int noneCost = FloorCost(original, methodology, Array.Empty<string>());
        System.Threading.Tasks.Parallel.For(0, top, k =>
        {
            var names = new[] { cheap[k].A.Name, cheap[k].B.Name };
            pairPlans[k] = Replan(original, methodology, names, useAllSkillsScore);
            pairCosts[k] = FloorCost(original, methodology, names);
        });

        var items = new List<BoosterRankItem>();
        for (int k = 0; k < cheap.Count; k++)
        {
            var (a, b, fit, after, detail) = cheap[k];
            if (k < top)
            {
                var r = pairPlans[k];
                var withCard = original.Clone(); withCard.Boosters = new List<string> { a.Name, b.Name };
                int freed = Math.Max(0, noneCost - pairCosts[k]);
                items.Add(new BoosterRankItem
                {
                    Name = $"{a.Name} + {b.Name}",
                    Score = r.Fit,
                    AfterScore = r.After,
                    FitDelta = Math.Round(r.Fit - none.Fit, 2),
                    PointsFreed = freed,
                    Replanned = true,
                    Detail = $"Re-planned with {a.Name} + {b.Name}: {AttrChanges(none.Result, r.Result, noneCard, withCard)} · " +
                             $"After {r.After:0.00} · Fit {r.Fit:0.00} ({r.Fit - none.Fit:+0.00;-0.00} vs no booster)" +
                             (freed > 0 ? $" · frees {freed} pts from floors" : "")
                });
            }
            else
            {
                items.Add(new BoosterRankItem
                {
                    Name = $"{a.Name} + {b.Name}",
                    Score = fit,
                    AfterScore = after,
                    FitDelta = Math.Round(fit - none.Fit, 2),
                    Detail = "Estimate (not re-planned): " + detail + $" · ΔFit {fit - none.Fit:+0.00;-0.00}"
                });
            }
        }
        // Re-planned pairs are reordered among themselves by re-planned Fit; estimates follow
        var ordered = items.Where(x => x.Replanned).OrderByDescending(x => x.Score).ThenBy(x => x.Name)
            .Concat(items.Where(x => !x.Replanned));
        return ordered.Take(take).Select((x, i) => With(x, i + 1)).ToList();
    }

    static BoosterRankItem With(BoosterRankItem x, int rank) => new()
    {
        Rank = rank,
        Name = x.Name,
        Score = x.Score,
        AfterScore = x.AfterScore,
        FitDelta = x.FitDelta,
        PointsFreed = x.PointsFreed,
        Replanned = x.Replanned,
        IsCurrent = x.IsCurrent,
        Detail = x.Detail
    };

    static IReadOnlyList<BoosterRankItem> Ranked(List<BoosterRankItem> scored, int take) =>
        scored
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Name)
            .Take(take)
            .Select((x, i) => With(x, i + 1))
            .ToList();
}
