using Avalonia.Controls;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.ViewModels;

public partial class KeyStatItem : ObservableObject
{
    public string Label { get; set; } = "";
    public string ValueText { get; set; } = "";
    public string Display { get; set; } = "";
    /// <summary>Below | Met | Over | None — vs effective P0 floor.</summary>
    public string Status { get; set; } = "None";
    /// <summary>S | A | B | Residual (matrix band).</summary>
    public string Band { get; set; } = "Residual";
    public int Before { get; set; }
    public int After { get; set; }
    /// <summary>Effective P0 floor (after skill/body discounts).</summary>
    public int Floor { get; set; }
    /// <summary>Base role floor before discounts (0 if none).</summary>
    public int BaseFloor { get; set; }
    public bool HasFloor => Floor > 0;
    public bool FloorDiscounted => BaseFloor > 0 && Floor > 0 && Floor < BaseFloor;
    public string FloorTooltip { get; set; } = "";
    public bool IsBelow => Status == "Below" && !IsUnallocatedPenalty;
    public bool IsMet => Status == "Met";
    public bool IsOver => Status == "Over" && !IsAgcCapped;
    public bool IsNone => Status == "None";
    /// <summary>NPPD: 0 points invested but still below P0 — full raw penalty (red).</summary>
    public bool IsUnallocatedPenalty { get; set; }
    /// <summary>NPPD: penalty shielded by 40% asymptotic gain ceiling (amber).</summary>
    public bool IsAgcCapped { get; set; }
}

/// <summary>Overview scorecard: S/A/B threshold completion.</summary>
public partial class ThresholdBandStatus : ObservableObject
{
    public string Band { get; set; } = "";
    public int Met { get; set; }
    public int Total { get; set; }
    public string Label => Total <= 0 ? $"{Band} —" : $"{Band} {Met}/{Total}";
    public bool IsComplete => Total > 0 && Met >= Total;
    public bool IsPartial => Total > 0 && Met > 0 && Met < Total;
    public bool IsEmpty => Total == 0;
    public bool IsFail => Total > 0 && Met == 0;
}

public partial class SkillPillItem : ObservableObject
{
    public string Name { get; set; } = "";
    /// <summary>1-based rank on position list; 0 = not relevant.</summary>
    public int Rank { get; set; }
    public bool IsTop3 => Rank is >= 1 and <= 3;
    public bool IsRelevant => Rank > 0 && Rank > 3;
    public bool IsOther => Rank <= 0;
}

public partial class CategoryLevelItem : ObservableObject
{
    public string Name { get; set; } = "";
    [ObservableProperty] private int _levels;
    /// <summary>True when levels &gt; 0 — drives invested (amber badge) styling.</summary>
    public bool IsInvested => Levels > 0;
    /// <summary>True when levels == 0 — drives muted zero styling.</summary>
    public bool IsNotInvested => Levels <= 0;
    public string Display => Levels > 0 ? $"{Name}: {Levels}" : $"{Name}: 0 (none recommended)";
    partial void OnLevelsChanged(int value)
    {
        OnPropertyChanged(nameof(IsInvested));
        OnPropertyChanged(nameof(IsNotInvested));
        OnPropertyChanged(nameof(Display));
    }
}

/// <summary>An invented row for the Display window's preview.</summary>
public sealed record DisplayPreviewRow(string Name, string Role, string Fit, string Team, bool Stripe);

public partial class PlayerRow : ObservableObject
{
    public Player Player { get; set; } = null!;
    public string Methodology { get; set; } = "";
    public ProgressionResult? Result { get; set; }

    /// <summary>First 23 selection narrative (empty outside First 23 view).</summary>
    public string SelectionReason { get; set; } = "";
    public double FitScore { get; set; }
    public double FitGapToNext { get; set; }
    public bool HasSelectionReason => !string.IsNullOrWhiteSpace(SelectionReason);
    /// <summary>Display Fit next to After (not used for rank sort).</summary>
    public string FitScoreDisplay => FitScore > 0 ? FitScore.ToString("0.00") : "—";
    /// <summary>Fit using ScoreAfterAllSkills (required skills assumed owned).</summary>
    public double FitScoreAllSkills { get; set; }
    public string FitScoreAllSkillsDisplay => FitScoreAllSkills > 0 ? FitScoreAllSkills.ToString("0.00") : "—";

    public double ScoreAfter => Result?.ScoreAfter ?? 0;
    /// <summary>After score if every required role skill were owned (same trained attrs).</summary>
    public double ScoreAfterAllSkills => Result?.ScoreAfterAllSkills ?? ScoreAfter;
    public double SkillGapUplift => Result?.SkillGapUplift ?? 0;
    public double ProfileCompletionPct => Result?.Breakdown?.ProfileCompletionPct ?? 0;
    public string ProfileCompletionLabel =>
        Result?.Breakdown == null ? "—"
        : $"{Result.Breakdown.ProfileSPct:P0}/{Result.Breakdown.ProfileAPct:P0}/{Result.Breakdown.ProfileBPct:P0}";

    /// <summary>Percentage points short of 100% in each band (0–100 scale).</summary>
    public int ProfileSGapPct => GapPct(Result?.Breakdown?.ProfileSPct);
    public int ProfileAGapPct => GapPct(Result?.Breakdown?.ProfileAPct);
    public int ProfileBGapPct => GapPct(Result?.Breakdown?.ProfileBPct);
    public int ProfileGapTotalPct => ProfileSGapPct + ProfileAGapPct + ProfileBGapPct;
    public string ProfileGapLabel =>
        Result?.Breakdown == null ? ""
        : $"gaps S−{ProfileSGapPct} A−{ProfileAGapPct} B−{ProfileBGapPct} (Σ−{ProfileGapTotalPct})";

    static int GapPct(double? fraction01)
    {
        if (fraction01 == null) return 0;
        int pct = (int)Math.Round(Math.Clamp(fraction01.Value, 0, 1) * 100.0);
        return Math.Max(0, 100 - pct);
    }

    public int RoleRank => Result?.RoleRank ?? 0;
    public int RoleCount => Result?.RoleCount ?? 0;
    public string RoleRankLabel => RoleRank > 0 ? $"#{RoleRank}" : "—";
    public string RoleRankTooltip => RoleRank > 0
        ? $"Rank {RoleRank} of {RoleCount} for {Methodology}, by Fit (targets met: {ProfileCompletionLabel})"
        : "Rank not computed yet";
    public double GapToLeader => Result?.GapToLeader ?? 0;
    public double LeaderScoreAfter => Result?.LeaderScoreAfter ?? 0;
    /// <summary>Δ vs the role's #1 in Fit; "0.0" for the leader, "—" when unknown.</summary>
    public string GapToLeaderLabel =>
        RoleRank <= 0 ? "—"
        : RoleRank == 1 ? "0.0"
        : GapToLeader.ToString("0.0");
    public string GapToLeaderTooltip =>
        RoleRank <= 0 ? "Gap not computed"
        : RoleRank == 1 ? $"Fit leader for {Methodology} (After {ScoreAfter:F1})"
        : $"{Math.Abs(GapToLeader):F1} Fit behind #1 (leader After {LeaderScoreAfter:F1})";
    public double Gain => Result?.Gain ?? 0;
    public double Deficit => Result?.Deficit ?? 0;
    public double GainPerPt => Result?.GainPerPoint ?? 0;
    public double ScoreBefore => Result?.ScoreBefore ?? 0;
    public string SkillsSummary
    {
        get
        {
            var list = Player.Skills;
            if (list.Count == 0) return "";
            if (list.Count <= 3) return string.Join(" · ", list);
            return string.Join(" · ", list.Take(2)) + " · …+" + (list.Count - 2);
        }
    }

    /// <summary>Grid cell text with ellipsis-style truncation for long skill lists.</summary>
    public string SkillsOverflow => SkillsSummary;

    /// <summary>All training categories in fixed order, including zeros.</summary>
    public IReadOnlyList<CategoryLevelItem> CategoryLevels
    {
        get
        {
            var levels = Result?.LevelsGained;
            var list = new List<CategoryLevelItem>();
            foreach (var cat in ProgressionEngine.CategoryDisplayOrder)
            {
                int lv = 0;
                levels?.TryGetValue(cat, out lv);
                list.Add(new CategoryLevelItem { Name = cat, Levels = lv });
            }
            return list;
        }
    }

    public IReadOnlyList<string> CategoryLevelLines =>
        CategoryLevels.Select(c => c.Display).ToList();

    /// <summary>Full skill list for detail card tags.</summary>
    public IReadOnlyList<string> SkillPills => Player.Skills;

    public IReadOnlyList<string> SkillsList => Player.Skills;

    public bool IsNew =>
        Player.Name.StartsWith("NEW", StringComparison.OrdinalIgnoreCase)
        || (MainViewModel.JoinedDataPresent && string.IsNullOrWhiteSpace(Player.Joined));

    public bool IsTrainable => Affinity == "T";
    public bool IsNatural => Affinity == "N";
    public bool HasPoints => Player.ProgressionPoints > 0;

    public string HighlightKind =>
        IsNew ? "New" : IsTrainable ? "Trainable" : "None";

    public int MethodSortOrder => MainViewModel.MethodOrderIndex(Methodology);

    /// <summary>Compact tooltip: key attrs before → after.</summary>
    public string AttrTooltip
    {
        get
        {
            if (Result == null) return Player.Name;
            var r = Result;
            var sb = new StringBuilder();
            sb.AppendLine($"{Player.Name} · {Methodology} · After {ScoreAfter:F1}");
            sb.AppendLine($"Gain {Gain:F1} · Def {Deficit:F0} · Pts {Player.ProgressionPoints}");
            foreach (var attr in new[]
                     {
                         "finishing", "acceleration", "speed", "dribbling", "tight_possession",
                         "low_pass", "stamina", "def_awareness", "tackling", "physical_contact",
                         "jumping", "heading", "kicking_power", "balance", "att_awareness",
                         "gk_reflexes", "gk_reach"
                     })
            {
                int a = r.Original.GetAttr(attr);
                int b = r.Trained.GetAttr(attr);
                if (a != b || a >= 80)
                    sb.AppendLine($"{attr}: {a}→{b}");
            }
            return sb.ToString().TrimEnd();
        }
    }

    /// <summary>Simple sparkline-ish text for Before→After.</summary>
    public string Spark => Result == null ? "" : $"{ScoreBefore:F0}→{ScoreAfter:F0}";

    /// <summary>
    /// Abbreviate multi-word given names: "Kofi Adeyemi 2nd" → "K Adeyemi 2nd";
    /// single-token names stay full: "Davi 1st" → "Davi 1st".
    /// </summary>
    public string DisplayName => AbbreviatePlayerName(Player.Name);

    /// <summary>True when forced attribute targets were trained first for this plan (Role column "F").</summary>
    public bool UsedForcedTargets => Result?.UsedForcedTargets == true;
    public string ForcedTargetsTooltip => Result?.ForcedTargetsSource switch
    {
        "card" => "Forced targets (customised for this card) were trained first — see the allocation log.",
        "role" => "Forced targets (from the role) were trained first — see the allocation log.",
        _ => "",
    };

    public static string AbbreviatePlayerName(string? full)
    {
        if (string.IsNullOrWhiteSpace(full)) return "";
        var parts = full.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length <= 1) return full.Trim();

        static bool IsSuffix(string s)
        {
            var u = s.TrimEnd('.');
            if (u.Equals("1st", StringComparison.OrdinalIgnoreCase)) return true;
            if (u.Equals("2nd", StringComparison.OrdinalIgnoreCase)) return true;
            if (u.Equals("3rd", StringComparison.OrdinalIgnoreCase)) return true;
            if (u.Equals("4th", StringComparison.OrdinalIgnoreCase)) return true;
            if (u.Equals("Jr", StringComparison.OrdinalIgnoreCase) || u.Equals("Jr.", StringComparison.OrdinalIgnoreCase)) return true;
            if (u.Equals("Sr", StringComparison.OrdinalIgnoreCase) || u.Equals("Sr.", StringComparison.OrdinalIgnoreCase)) return true;
            // short edition tags like "1s"
            if (u.Length <= 3 && u.Any(char.IsDigit) && u.Any(char.IsLetter)) return true;
            if (u.Length <= 3 && u.All(char.IsDigit)) return true;
            return false;
        }

        // Trailing suffixes (1st, 2nd, …)
        var suffixes = new List<string>();
        int end = parts.Length - 1;
        while (end >= 1 && IsSuffix(parts[end]))
        {
            suffixes.Insert(0, parts[end]);
            end--;
        }

        // Name tokens: parts[0..end]
        // Single given name (e.g. Davi + 1st): keep full
        if (end <= 0)
            return full.Trim();

        // Multiple name tokens: initial of FIRST only, rest of name intact
        // "Kofi Adeyemi 2nd" → "K Adeyemi 2nd"
        // "Bram van Rydberg" → "B van Rydberg"
        var sb = new System.Text.StringBuilder();
        sb.Append(char.ToUpperInvariant(parts[0][0]));
        for (int i = 1; i <= end; i++)
        {
            sb.Append(' ');
            sb.Append(parts[i]);
        }
        foreach (var s in suffixes)
        {
            sb.Append(' ');
            sb.Append(s);
        }
        return sb.ToString();
    }

    public int RelevantSkillCount => SkillRankService.CountRelevant(Player, Methodology);
    public double RelevantSkillWeight => Math.Round(SkillRankService.SkillScore(Player, Methodology), 1);
    public double SkillFactor => Math.Round(SkillRankService.SkillFactor(Player, Methodology), 3);
    public bool HasTop3Skills => SkillRankService.HasTop3(Player, Methodology);

    /// <summary>Skills with position relevance for detail-panel highlighting.</summary>
    public IReadOnlyList<SkillPillItem> SkillHighlightPills
    {
        get
        {
            var list = new List<SkillPillItem>();
            foreach (var sk in Player.Skills)
            {
                int rank = SkillRankService.GetSkillRank(sk, Methodology);
                list.Add(new SkillPillItem { Name = sk, Rank = rank });
            }
            // Top-3 first, then other relevant, then rest
            return list
                .OrderBy(x => x.IsTop3 ? 0 : x.IsRelevant ? 1 : 2)
                .ThenBy(x => x.Rank == 0 ? 999 : x.Rank)
                .ThenBy(x => x.Name)
                .ToList();
        }
    }

    /// <summary>Unified Skills panel (gaps + owned).</summary>
    public IReadOnlyList<SkillPanelItem> SkillPanelItems
    {
        get
        {
            if (Player == null || string.IsNullOrEmpty(Methodology))
                return Array.Empty<SkillPanelItem>();
            return ProgressionEngine.BuildSkillPanelItems(Player, Methodology);
        }
    }

    /// <summary>Skill token / training recommendations from diagnostic scanner.</summary>
    public IReadOnlyList<SkillRecommendation> SkillRecommendations
    {
        get
        {
            if (Player == null || string.IsNullOrEmpty(Methodology))
                return Array.Empty<SkillRecommendation>();
            return ProgressionEngine.BuildSkillRecommendations(Player, Methodology);
        }
    }

    public IReadOnlyList<SkillRecommendation> MissingSkillRecommendations =>
        SkillRecommendations.Where(r => r.IsMissing).ToList();
    public IReadOnlyList<SkillRecommendation> OwnedSkillRecommendations =>
        SkillRecommendations.Where(r => r.HasSkill).ToList();
    public bool HasSkillRecommendations => SkillRecommendations.Count > 0;

    /// <summary>
    /// Skills a token is recommended for: missing diagnostic recommendations plus role-required
    /// skills the panel marks red (MissingCore), so the badge always agrees with the panel.
    /// </summary>
    public IReadOnlyList<string> MissingTokenSkills =>
        MissingSkillRecommendations.Select(r => r.SkillName)
            .Concat(SkillPanelItems.Where(i => i.IsMissingCore).Select(i => i.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public bool HasMissingSkillRecommendations => MissingTokenSkills.Count > 0;
    public bool AllCoreSkillsPresent => !SkillRecommendations.Any(r => r.IsCore);
    public string SkillRecommendationBadge
    {
        get
        {
            int n = MissingTokenSkills.Count;
            if (n > 0) return n == 1 ? "1 token" : $"{n} tokens";
            return "0 tokens";
        }
    }

    /// <summary>Semicolon-separated missing skill names for export.</summary>
    public string SkillGapsCsv =>
        string.Join("; ", SkillPanelItems.Where(i => !i.IsOwned).Select(i => i.Name));


    /// <summary>
    /// Role-relevant stats (weighted and/or P0), plus any invested attrs.
    /// 0-point players still show relevant current values colour-coded vs P0.
    /// </summary>
    public IReadOnlyList<KeyStatItem> KeyStatItems
    {
        get
        {
            if (Result == null) return Array.Empty<KeyStatItem>();
            var r = Result;
            // Effective floors (S∪A∪B + skill/body); base map for tooltip deltas
            var baseFloors = ProgressionEngine.GetP0Floors(Methodology);
            var floors = ProgressionEngine.GetEffectiveP0Floors(Player, Methodology);
            var weights = ProgressionEngine.GetWeights(Methodology);
            if (weights.Count == 0)
            {
                var parent = Methodology.Replace("-Sub", "");
                if (parent != Methodology)
                    weights = ProgressionEngine.GetWeights(parent);
            }

            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var k in r.Original.Attributes.Keys) keys.Add(k);
            foreach (var k in r.Trained.Attributes.Keys) keys.Add(k);
            foreach (var k in weights.Keys) keys.Add(k);
            foreach (var k in floors.Keys) keys.Add(k);

            var list = new List<(KeyStatItem item, double priority, int gain, bool invested)>();
            foreach (var attr in keys)
            {
                int before = r.Original.GetAttr(attr);
                int after = r.Trained.GetAttr(attr);
                bool invested = after != before;
                bool hasWeight = weights.TryGetValue(attr, out var w) && w > 0;

                string? band = ProgressionEngine.GetAttrBand(Methodology, attr);
                int baseFloor = 0;
                int floor = 0;
                bool hasFloor = false;

                if (band is "S" or "A" or "B")
                {
                    var baseBand = ProgressionEngine.GetPriorityFloors(Methodology, band);
                    if (baseBand.TryGetValue(attr, out int bfBase))
                    {
                        baseFloor = bfBase;
                        var effBand = ProgressionEngine.GetEffectivePriorityFloors(Player, Methodology, band);
                        floor = effBand.TryGetValue(attr, out int ef) ? ef : bfBase;
                        hasFloor = true;
                    }
                }
                if (!hasFloor && floors.TryGetValue(attr, out int effAny))
                {
                    floor = effAny;
                    baseFloor = baseFloors.TryGetValue(attr, out int bAny) ? bAny : effAny;
                    hasFloor = floor > 0;
                }

                if (!invested && !hasWeight && !hasFloor)
                    continue;

                string status = !hasFloor ? "None"
                    : after < floor ? "Below"
                    : after == floor ? "Met"
                    : "Over";

                string label = attr.Replace('_', ' ');
                string p0Label = hasFloor
                    ? (baseFloor > floor ? $"P0 {floor}*" : $"P0 {floor}")
                    : "";
                string value = invested
                    ? (hasFloor ? $"{before}→{after}  ({p0Label})" : $"{before}→{after}")
                    : (hasFloor ? $"{after}  ({p0Label})" : $"{after}");
                // Card booster: values/floors here are trained; the booster adds in-match on top
                int boosterBonus = BoosterService.BonusFor(Player, attr);
                if (boosterBonus > 0) value += $"  +{boosterBonus} booster";

                string tip;
                if (!hasFloor)
                    tip = label;
                else if (baseFloor > floor)
                {
                    tip = ProgressionEngine.DescribeAttrFloorDiscount(Player, Methodology, attr)
                          ?? $"Base {baseFloor} → effective {floor} (body/skill)";
                    if (!tip.Contains('→') && !tip.Contains("->"))
                        tip = $"Base {baseFloor} → effective {floor} · {tip}";
                }
                else
                    tip = $"Target floor {floor} (no body/skill discount)";
                if (boosterBonus > 0)
                    tip += $"\nBooster +{boosterBonus} in-match (after the 99 cap): " +
                           $"{after} trained → {ProgressionEngine.InMatchValue(Player, attr, after)} in-match";

                var item = new KeyStatItem
                {
                    Label = label,
                    ValueText = value,
                    Display = $"{label}  {value}",
                    Status = status,
                    Band = band ?? "Residual",
                    Before = before,
                    After = after,
                    Floor = hasFloor ? floor : 0,
                    BaseFloor = baseFloor,
                    FloorTooltip = tip
                };
                double pri = hasWeight ? w : (hasFloor ? 5.0 : 0);
                list.Add((item, pri, after - before, invested));
            }

            // Synergy pairs adjacent, then invested, then weight
            int SynergyGroup(string attrKey)
            {
                string a = attrKey.Replace(' ', '_').ToLowerInvariant();
                return a switch
                {
                    "speed" or "acceleration" => 1,           // Burst
                    "finishing" or "kicking_power" => 2,      // Shot (KP also finesse)
                    "curl" => 2,
                    "physical_contact" or "balance" => 3,     // Duel / also bulldozer with tackling
                    "tackling" => 3,
                    _ => 100
                };
            }
            int SynergyOrder(string attrKey)
            {
                string a = attrKey.Replace(' ', '_').ToLowerInvariant();
                return a switch
                {
                    "acceleration" => 0, "speed" => 1,
                    "finishing" => 0, "kicking_power" => 1, "curl" => 2,
                    "physical_contact" => 0, "balance" => 1, "tackling" => 2,
                    _ => 50
                };
            }
            return list
                .OrderBy(x => SynergyGroup(x.item.Label))
                .ThenBy(x => SynergyOrder(x.item.Label))
                .ThenByDescending(x => x.invested)
                .ThenByDescending(x => x.priority)
                .ThenByDescending(x => x.gain)
                .ThenBy(x => x.item.Label)
                .Select(x => x.item)
                .ToList();
        }
    }

    public IReadOnlyList<string> KeyStatLines =>
        KeyStatItems.Select(k => k.Display).ToList();


    public string Affinity
    {
        get
        {
            // Two positions (e.g. DMF-Pivot: CB and DMF): show both, in pitch order, e.g. "N/T"
            if (ProgressionEngine.RequiresSecondPosition(Methodology))
            {
                return string.Join("/", ProgressionEngine.RolePositions(Methodology).Select(p =>
                {
                    string a = (Player.Affinities.GetValueOrDefault(p, "") ?? "").Trim().ToUpperInvariant();
                    return string.IsNullOrEmpty(a) ? "—" : a;
                }));
            }
            var key = ProgressionEngine.AffinityKey(Methodology);
            var raw = Player.Affinities.GetValueOrDefault(key, "");
            if (string.IsNullOrWhiteSpace(raw)) return "";
            return raw.Trim().ToUpperInvariant();
        }
    }

    /// <summary>Short badge text for grid: N / T / — (Pivot: CB/DMF e.g. N/T).</summary>
    public string AffinityBadge =>
        ProgressionEngine.RequiresSecondPosition(Methodology)
            ? Affinity
            : Affinity == "N" ? "N" : Affinity == "T" ? "T" : "—";

    /// <summary>
    /// Every position this player can play (natural/trainable), in pitch order, with the role's
    /// own position(s) marked — the Overview "Positions" row.
    /// </summary>
    public IReadOnlyList<PositionChip> PositionChips =>
        Player == null ? Array.Empty<PositionChip>() :
        PositionChip.Build(Player, ProgressionEngine.RolePositions(Methodology));

    /// <summary>Readable label for overview / tooltips / export.</summary>
    public string AffinityLabel =>
        ProgressionEngine.RequiresSecondPosition(Methodology)
            ? string.Join(" · ", ProgressionEngine.RolePositions(Methodology)
                .Select((p, i) => p + " " + (Affinity.Split('/').ElementAtOrDefault(i) ?? "—")))
            : Affinity == "N" ? "Natural" : Affinity == "T" ? "Trainable" : "None";

    public bool HasNaturalAffinity =>
        ProgressionEngine.RequiresSecondPosition(Methodology)
            ? Affinity.StartsWith("N/", StringComparison.Ordinal)
            : Affinity == "N";
    public bool HasTrainableAffinity =>
        ProgressionEngine.RequiresSecondPosition(Methodology)
            ? Affinity.Contains('T')
            : Affinity == "T";
    public bool HasNoAffinity =>
        ProgressionEngine.RequiresSecondPosition(Methodology)
            ? !ProgressionEngine.MeetsRolePositions(Player, Methodology)
            : Affinity is not ("N" or "T");
}

public partial class CompareGapRow : ObservableObject
{
    public string Attr { get; set; } = "";
    public int ValueA { get; set; }
    public int ValueB { get; set; }
    public int Diff => ValueA - ValueB;
    public string DiffText => Diff > 0 ? $"+{Diff}" : Diff == 0 ? "=" : Diff.ToString();
    public string DiffKind => Diff > 0 ? "Up" : Diff < 0 ? "Down" : "Same";
    public string DiffColor => Diff > 0 ? ThemeBrushes.Hex("Brush.DiagGreen", "#4ADE80")
        : Diff < 0 ? ThemeBrushes.Hex("Brush.DiagRed", "#F87171") : ThemeBrushes.Hex("Brush.TextMuted", "#A1A1AA");
    public bool AWins => ValueA > ValueB;
    public bool BWins => ValueB > ValueA;

    /// <summary>A&#x27;s share of (A+B) as 0–100 for the duel bar.</summary>
    public double ShareAPercent
    {
        get
        {
            int sum = ValueA + ValueB;
            if (sum <= 0) return 50;
            return 100.0 * ValueA / sum;
        }
    }

    public double ShareBPercent => 100.0 - ShareAPercent;

    /// <summary>Star weights for Grid column widths (proportional duel).</summary>
    public double StarA => Math.Max(ValueA, 0.0001);
    public double StarB => Math.Max(ValueB, 0.0001);

    public string LabelA => $"{ValueA}";
    public string LabelB => $"{ValueB}";
    public string ShareLabel => $"{ShareAPercent:F0}% / {ShareBPercent:F0}%";
    public GridLength StarLengthA => new(StarA, GridUnitType.Star);
    public GridLength StarLengthB => new(StarB, GridUnitType.Star);
}

public partial class CompareSummary : ObservableObject
{
    public string Title { get; set; } = "";
    public int WinsA { get; set; }
    public int WinsB { get; set; }
    public int Ties { get; set; }
    public string ScoreLine { get; set; } = "";
    public string Verdict { get; set; } = "";
}


/// <summary>One spoke on the compare radar (role-relevant attribute).</summary>
public partial class RadarAxisItem : ObservableObject
{
    public string Label { get; set; } = "";
    public string AttrKey { get; set; } = "";
    /// <summary>Normalized 0–1 for chart geometry.</summary>
    public double NormA { get; set; }
    public double NormB { get; set; }
    public int RawA { get; set; }
    public int RawB { get; set; }
}

public partial class MainViewModel : ObservableObject
{
    private readonly ProgressionEngine _engine = new();
    private readonly IFilePickerService _filePicker;
    private List<Player> _allPlayers = new();
    private AppSettings _settings = AppSettings.Load();
    private readonly ConcurrentDictionary<(string, string), ProgressionResult> _cache = new();
    private readonly Dictionary<string, Dictionary<string, (int Rank, int Count, double Leader, double Gap)>> _roleRankCache = new(StringComparer.OrdinalIgnoreCase);

    public static bool JoinedDataPresent { get; private set; }

    public ObservableCollection<PlayerRow> Rows { get; } = new();
    public ObservableCollection<string> Methodologies { get; } = new();
    public ObservableCollection<string> StatusLog { get; } = new();
    public ObservableCollection<CompareGapRow> CompareGaps { get; } = new();
    public ObservableCollection<CompareGapRow> CompareRoleGaps { get; } = new();

    /// <summary>Role-specific radar spoke labels (same order as RadarValuesA/B).</summary>
    public IReadOnlyList<string> RadarLabels { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<double> RadarValuesA { get; private set; } = Array.Empty<double>();
    public IReadOnlyList<double> RadarValuesB { get; private set; } = Array.Empty<double>();
    /// <summary>Normalized P0 floors for same spokes (ghost target ring).</summary>
    public IReadOnlyList<double> RadarValuesP0 { get; private set; } = Array.Empty<double>();
    public bool RadarShowB => CompareRow != null && SelectedRow != null;
    public bool HasComparePair => SelectedRow?.Result != null && CompareRow?.Result != null;
    public bool HasCompareRoleGaps => CompareRoleGaps.Count > 0;
    public bool HasOtherDiffs => CompareGaps.Count > 0;
    public string OtherDiffHeader => OtherDiffExpanded ? "Hide other differences" : $"Other differences ({CompareGaps.Count})";
    public bool RadarHasData => RadarLabels.Count >= 3;
    public string RadarTitle =>
        SelectedRow == null ? "Select a player to chart"
        : CompareRow == null ? $"Shape — {SelectedRow.Methodology}"
        : $"Shape — {SelectedRow.Methodology}";

    [ObservableProperty] private string _compareSummaryText = "";
    [ObservableProperty] private string _compareVerdict = "";
    [ObservableProperty] private int _compareWinsA;
    [ObservableProperty] private int _compareWinsB;
    [ObservableProperty] private int _keyStatsSumA;
    [ObservableProperty] private int _keyStatsSumB;
    [ObservableProperty] private double _keyStatsShareA = 50;
    [ObservableProperty] private double _keyStatsShareB = 50;
    [ObservableProperty] private string _keyStatsDuelLabel = "";
    public GridLength KeyStarLengthA => new(Math.Max(KeyStatsSumA, 0.0001), GridUnitType.Star);
    public GridLength KeyStarLengthB => new(Math.Max(KeyStatsSumB, 0.0001), GridUnitType.Star);
    public ObservableCollection<RoleChipItem> RoleNav { get; } = new();

    /// <summary>Collapsible left nav: All / Shrtlst / First23 / GK / DEF / MID / ATT.</summary>
    public ObservableCollection<RoleNavNode> RoleNavGroups { get; } = new();

    /// <summary>5×5 formation cells for First 23 profile setup.</summary>
    public ObservableCollection<First23GridCell> First23GridCells { get; } = new();

    /// <summary>Live predicted squad for Overview while editing a First 23 profile.</summary>
    public ObservableCollection<First23PreviewSeat> First23PreviewSeats { get; } = new();
    public ObservableCollection<First23PreviewSeat> First23PreviewStarters { get; } = new();
    public ObservableCollection<First23PreviewSeat> First23PreviewSubs { get; } = new();

    /// <summary>Methodologies offered in cell dropdowns.</summary>
    public IReadOnlyList<string> First23PositionOptions { get; private set; } = Array.Empty<string>();

    /// <summary>Optional Nation / League / Team filters while configuring First 23 (also apply to Build).</summary>
    public ObservableCollection<string> First23NationOptions { get; } = new();
    public ObservableCollection<string> First23PlaystyleOptions { get; } = new();
    /// <summary>Toolbar dedicated playstyle filter (primary or playstyle_d).</summary>
    public ObservableCollection<string> ToolbarPlaystyleOptions { get; } = new();
    public ObservableCollection<string> First23LeagueOptions { get; } = new();
    public ObservableCollection<string> First23TeamOptions { get; } = new();
    [ObservableProperty] private string _first23FilterNation = "(All)";
    [ObservableProperty] private string _first23FilterPlaystyle = "(All)";
    [ObservableProperty] private string _toolbarPlaystyleFilter = "(All)";
    [ObservableProperty] private string _first23FilterLeague = "(All)";
    [ObservableProperty] private string _first23FilterTeam = "(All)";

    /// <summary>Auto Best: DEF block size in XI (2–6). Includes FB + CB + DMF.</summary>
    [ObservableProperty] private int _autoBestDef = 5;
    /// <summary>Auto Best: midfielders in XI (1–5).</summary>
    [ObservableProperty] private int _autoBestMid = 2;
    /// <summary>Auto Best: attackers in XI (1–5).</summary>
    [ObservableProperty] private int _autoBestAtt = 3;
    /// <summary>Auto Best: DMF seats counted inside DEF (0–Def).</summary>
    [ObservableProperty] private int _autoBestDmfs = 1;
    /// <summary>Auto Best: wing-backs / wide DEF seats inside DEF (LMF-Def/RMF-Def), 0–remaining DEF.</summary>
    [ObservableProperty] private int _autoBestDefWingers = 0;
    /// <summary>Auto Best: wide mids inside MID (LMF-Def/RMF-Def style), 0–Mid.</summary>
    [ObservableProperty] private int _autoBestMidWingers = 0;
    /// <summary>Auto Best: wingers inside ATT (LWF-Cut/RWF-Cut), 0–Att.</summary>
    [ObservableProperty] private int _autoBestAttWingers = 2;
    /// <summary>Auto Best objective uses ScoreAfterAllSkills Fit when true.</summary>
    [ObservableProperty] private bool _autoBestUseAllSkills = true;

    /// <summary>Why the First 23 boxes can't make a valid XI ("" when they can). Shown in red in the editor.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAutoBestShapeIssue))]
    private string _autoBestShapeIssue = "";
    public bool HasAutoBestShapeIssue => !string.IsNullOrEmpty(AutoBestShapeIssue);

    partial void OnAutoBestDefChanged(int value) => UpdateAutoBestShapeIssue();
    partial void OnAutoBestMidChanged(int value) => UpdateAutoBestShapeIssue();
    partial void OnAutoBestAttChanged(int value) => UpdateAutoBestShapeIssue();
    partial void OnAutoBestDmfsChanged(int value) => UpdateAutoBestShapeIssue();
    partial void OnAutoBestDefWingersChanged(int value) => UpdateAutoBestShapeIssue();
    partial void OnAutoBestMidWingersChanged(int value) => UpdateAutoBestShapeIssue();
    partial void OnAutoBestAttWingersChanged(int value) => UpdateAutoBestShapeIssue();

    /// <summary>First 23 editor bench rules (saved with the profile's Auto Best settings).</summary>
    public ObservableCollection<BenchRuleViewModel> BenchRules { get; } = new(
        First23SlotsStore.DefaultBenchRules().Select(BenchRuleViewModel.FromDto));

    /// <summary>Roles a bench rule can name: every starter role, GK included.</summary>
    public IReadOnlyList<string> BenchRuleRoleChoices =>
        Domain.Roles.RoleRegistry.All.Where(r => !r.IsSub).Select(r => r.Name).ToList();

    /// <summary>Stats a bench rule can add up: every attribute a training category raises (Stamina included, e.g. for a starters rule).</summary>
    public IReadOnlyList<string> BenchRuleStatChoices { get; } = ProgressionEngine.Categories.Values
        .SelectMany(x => x).Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(a => BenchRuleViewModel.StatLabel(a), StringComparer.OrdinalIgnoreCase).ToList();

    void LoadBenchRules(IEnumerable<First23SlotsStore.BenchRuleDto> rules)
    {
        BenchRules.Clear();
        foreach (var d in rules) BenchRules.Add(BenchRuleViewModel.FromDto(d));
    }

    [RelayCommand]
    private void AddBenchRule()
    {
        BenchRules.Add(new BenchRuleViewModel { Name = $"Rule {BenchRules.Count + 1}" });
    }

    [RelayCommand]
    private void RemoveBenchRule(BenchRuleViewModel? rule)
    {
        if (rule != null) BenchRules.Remove(rule);
    }

    [RelayCommand]
    private void ResetBenchRules() => LoadBenchRules(First23SlotsStore.DefaultBenchRules());

    public ObservableCollection<AutoBestRoleOption> AutoBestDefRoleOptions { get; } = new();
    public ObservableCollection<AutoBestRoleOption> AutoBestMidRoleOptions { get; } = new();
    public ObservableCollection<AutoBestRoleOption> AutoBestAttRoleOptions { get; } = new();

    /// <summary>
    /// First 23 editor: pick the XI from the Positions screen's builds (one of each build per position, extra
    /// seats take whichever build fits best) or, when off, from every role as before. Saved per profile.
    /// </summary>
    [ObservableProperty] private bool _autoBestUsePositions = true;

    partial void OnAutoBestUsePositionsChanged(bool value)
    {
        RefreshAutoBestRoleOptions();
        UpdateAutoBestShapeIssue();
    }

    /// <summary>Editor ticks per mode (false = every role, true = position builds), kept while switching modes.</summary>
    readonly Dictionary<bool, Dictionary<string, AutoBestRoleOption>> _autoBestOptionCache = new()
    {
        [false] = new(StringComparer.OrdinalIgnoreCase),
        [true] = new(StringComparer.OrdinalIgnoreCase),
    };

    /// <summary>The profile's saved First 23 editor settings (defaults for rows not shown yet).</summary>
    First23SlotsStore.AutoBestConfigDto? _autoBestLoaded;

    /// <summary>The squad roles (ticked Squad in the Roles window), by position: role → label ("" = the role name).</summary>
    static Dictionary<string, string> PositionBuildRoles()
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Domain.Roles.PositionLayoutStore.Load().Positions)
            foreach (var b in p.Builds)
                if (RoleExists(b.Role))
                    d[b.Role] = "";
        return d;
    }

    /// <summary>Roles window: show targets as "Plain words" or "Attributes" (remembered in settings).</summary>
    public string RolesShowAs
    {
        get => _settings.RolesShowAs;
        set
        {
            if (_settings.RolesShowAs == value) return;
            _settings.RolesShowAs = value;
            _settings.Save();
        }
    }

    static string SubNameOf(string starter) =>
        Domain.Roles.RoleRegistry.SubVariantOf(starter)?.Name ?? starter + "-Sub";

    [ObservableProperty] private bool _isFirst23EditorOpen;
    /// <summary>Exact left-nav node id last clicked (e.g. pool:AMF-Drib vs AMF-Drib).</summary>
    [ObservableProperty] private string _selectedNavId = "";
    /// <summary>Rules/help block in First 23 editor; persisted; default collapsed.</summary>
    [ObservableProperty] private bool _first23RulesExpanded;
    [ObservableProperty] private string _first23EditorProfileId = "";
    [ObservableProperty] private string _first23EditorProfileName = "";
    [ObservableProperty] private double _first23EditorTotalFit;
    [ObservableProperty] private string _first23EditorStatus = "";
    [ObservableProperty] private First23PreviewSeat? _selectedFirst23PreviewSeat;

    /// <summary>Segmented role family: All | DEF | MID | ATT | GK (legacy chip filter).</summary>
    [ObservableProperty] private string _roleFamily = "All";

    public IEnumerable<RoleChipItem> RoleNavFiltered =>
        RoleFamily == "All" ? RoleNav : RoleNav.Where(r => r.Family == RoleFamily);

    /// <summary>
    /// Map methodology → nav family.
    /// GK | DEF (CB/LB/RB/DMF*) | MID (CMF/AMF/LMF/RMF*) | ATT (SS/LWF/RWF/CF*).
    /// </summary>
    static string RoleFamilyOf(string m)
    {
        if (string.IsNullOrWhiteSpace(m)) return "MID";
        // Registered roles (built-in or user): squad line from the role's affinity position
        if (Domain.Roles.RoleRegistry.Get(m) is { } role) return role.Line;
        // Prefix-based so new -Sub / -Imp / -Pace variants stay grouped
        if (m.StartsWith("GK", StringComparison.OrdinalIgnoreCase))
            return "GK";
        if (m.StartsWith("CB", StringComparison.OrdinalIgnoreCase)
            || m.StartsWith("LB", StringComparison.OrdinalIgnoreCase)
            || m.StartsWith("RB", StringComparison.OrdinalIgnoreCase)
            || m.StartsWith("DMF", StringComparison.OrdinalIgnoreCase))
            return "DEF";
        if (m.StartsWith("CMF", StringComparison.OrdinalIgnoreCase)
            || m.StartsWith("AMF", StringComparison.OrdinalIgnoreCase)
            || m.StartsWith("LMF", StringComparison.OrdinalIgnoreCase)
            || m.StartsWith("RMF", StringComparison.OrdinalIgnoreCase))
            return "MID";
        if (m.StartsWith("SS", StringComparison.OrdinalIgnoreCase)
            || m.StartsWith("LWF", StringComparison.OrdinalIgnoreCase)
            || m.StartsWith("RWF", StringComparison.OrdinalIgnoreCase)
            || m.StartsWith("CF", StringComparison.OrdinalIgnoreCase))
            return "ATT";
        return "MID";
    }

    partial void OnRoleFamilyChanged(string value)
    {
        OnPropertyChanged(nameof(RoleNavFiltered));
    }

    /// <summary>"CF-Pace: Striker who runs in behind…" (the role's summary), or just the name.</summary>
    public static string RoleTip(string role)
    {
        var summary = Domain.Roles.RoleRegistry.Get(role)?.Summary;
        return string.IsNullOrWhiteSpace(summary) ? role : $"{role}: {summary}";
    }

    void BuildRoleNavGroups()
    {
        var wasExpanded = new HashSet<string>(
            RoleNavGroups.Where(n => n.IsExpanded).Select(n => n.Id),
            StringComparer.OrdinalIgnoreCase);

        RoleNavGroups.Clear();

        RoleNavNode Leaf(string id, string label, string tip = "") =>
            new() { Id = id, Label = label, IsSelected = false, Tip = tip.Length > 0 ? tip : label };

        RoleNavGroups.Add(Leaf("All", "All", "Every card in every role it can play."));
        RoleNavGroups.Add(Leaf("Shortlist", "Shrtlst", "The best cards for each role (Build All Shortlists)."));
        // First23 is a group of saved slot profiles (see below)

        var byFamily = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["GK"] = new(),
            ["DEF"] = new(),
            ["MID"] = new(),
            ["ATT"] = new(),
        };

        // Position groups list every role (the left nav is the only role picker);
        // the Pools group below stays shortlist-only.
        var archived = new HashSet<string>(_settings.ArchivedRoles ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        foreach (var m in ProgressionEngine.AllMethodologies)
        {
            if (m is "LMF-Imp" or "RMF-Imp") continue;
            if (archived.Contains(m)) continue;
            var fam = RoleFamilyOf(m);
            if (byFamily.TryGetValue(fam, out var list))
                list.Add(m);
        }

        // First23 profiles group (multi-config)
        var f23 = new RoleNavNode
        {
            Id = "nav:First23",
            Label = "First23",
            IsExpanded = false,
        };
        foreach (var (id, name) in First23SlotsStore.ListProfiles())
            f23.Children.Add(Leaf("f23:" + id, name, $"First 23 squad: {name}"));
        RoleNavGroups.Add(f23);

        // Position groups — Id must NOT collide with methodology names (e.g. "GK")
        foreach (var fam in new[] { "GK", "DEF", "MID", "ATT" })
        {
            var group = new RoleNavNode
            {
                Id = "nav:" + fam,
                Label = fam,
                IsExpanded = false,
            };
            foreach (var m in byFamily[fam])
            {
                var leaf = Leaf(m, m, RoleTip(m));
                leaf.CanArchive = true;
                group.Children.Add(leaf);
            }
            RoleNavGroups.Add(group);
        }

        // Ranked role pools used as First23 / shortlist sources (full methodology list)
        var pools = new RoleNavNode
        {
            Id = "nav:Pools",
            Label = "Pools",
            IsExpanded = false,
        };
        foreach (var m in ProgressionEngine.ShortlistMethodologies)
        {
            if (archived.Contains(m)) continue;
            var leaf = Leaf("pool:" + m, m, "Shortlist pool. " + RoleTip(m));
            leaf.CanArchive = true;
            pools.Children.Add(leaf);
        }
        RoleNavGroups.Add(pools);

        // Archived roles: moved out of their group and Pools, kept at the bottom (right-click → Restore)
        var archivedGroup = new RoleNavNode { Id = "nav:Archived", Label = "Archived", IsExpanded = false };
        foreach (var m in ProgressionEngine.AllMethodologies.Where(archived.Contains))
        {
            var leaf = Leaf(m, m, "Archived. " + RoleTip(m));
            leaf.IsArchived = true;
            archivedGroup.Children.Add(leaf);
        }
        if (archivedGroup.HasChildren) RoleNavGroups.Add(archivedGroup);

        foreach (var node in RoleNavGroups)
        {
            if (node.HasChildren)
                node.IsExpanded = wasExpanded.Contains(node.Id);
        }

        SyncRoleNavSelection(SelectedMethodology);
    }

    void SyncRoleNavSelection(string? methodology)
    {
        methodology ??= "";
        var activeF23 = "f23:" + First23SlotsStore.GetActiveProfileId();
        bool first23View = string.Equals(methodology, "First 23", StringComparison.OrdinalIgnoreCase);
        // Prefer exact nav id so Pools vs MID/ATT are independent highlights
        string navId = string.IsNullOrEmpty(SelectedNavId) ? methodology : SelectedNavId;

        foreach (var node in RoleNavGroups)
        {
            if (node.IsLeaf)
            {
                node.IsSelected = string.Equals(node.Id, navId, StringComparison.OrdinalIgnoreCase)
                    || (string.IsNullOrEmpty(SelectedNavId)
                        && string.Equals(node.Id, methodology, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                bool any = false;
                foreach (var child in node.Children)
                {
                    bool sel;
                    if (child.Id.StartsWith("f23:", StringComparison.OrdinalIgnoreCase))
                        sel = first23View && string.Equals(child.Id, activeF23, StringComparison.OrdinalIgnoreCase);
                    else if (!string.IsNullOrEmpty(SelectedNavId))
                        sel = string.Equals(child.Id, SelectedNavId, StringComparison.OrdinalIgnoreCase);
                    else
                        sel = string.Equals(child.Id, methodology, StringComparison.OrdinalIgnoreCase);
                    child.IsSelected = sel;
                    if (sel) any = true;
                    // Do NOT auto-expand other groups (Pools must not open MID/ATT)
                }
                node.IsSelected = any;
            }
        }
        foreach (var chip in RoleNav)
            chip.IsSelected = string.Equals(chip.Name, methodology, StringComparison.OrdinalIgnoreCase);
    }

    void LogNavDebug(string tag)
    {
        var lines = new List<string>();
        void L(string s)
        {
            lines.Add(s);
            try { Log(s); } catch { /* UI log may be busy */ }
        }
        try
        {
            var slots = First23SlotsStore.GetSlots().Where(s => s.Count > 0).ToArray();
            int slotSeats = slots.Sum(s => s.Count);
            var memList = _settings.First23 ?? new List<ShortlistEntry>();
            int memSeats = memList.Count;
            int profileBuilt = 0;
            if (!string.IsNullOrEmpty(First23EditorProfileId) &&
                _settings.First23ByProfile.TryGetValue(First23EditorProfileId, out var bld) &&
                bld != null)
                profileBuilt = bld.Count;
            int gridSeats = GridToRoleCounts().Sum(c => c.Count);
            var expanded = string.Join(",", RoleNavGroups.Where(n => n.IsExpanded).Select(n => n.Label));
            L($"[F23DBG] {tag} @ {DateTime.Now:HH:mm:ss}");
            L($"[F23DBG] profile={First23SlotsStore.GetActiveProfileName()} ({First23SlotsStore.GetActiveProfileId()}) editor={First23EditorProfileId}");
            L($"[F23DBG] slotSeats={slotSeats} mem={memSeats} editorBuilt={profileBuilt} grid={gridSeats} nav={SelectedNavId}");
            L($"[F23DBG] expanded=[{expanded}] meth={SelectedMethodology} AllSk={RankUsingAllSkills}");
            foreach (var s in slots.Take(24))
                L($"[F23DBG]   slot {s.Role}×{s.Count}");
            if (memSeats > 0 && memSeats <= 16)
            {
                foreach (var e in memList)
                    L($"[F23DBG]   mem {e.Methodology} ← {e.PlayerId}");
            }
            else if (memSeats > 16)
            {
                foreach (var g in memList.GroupBy(e => e.Methodology))
                    L($"[F23DBG]   mem {g.Key}×{g.Count()}");
            }

            // Always write a file the user can open / attach
            var folder = Path.Combine(CsvPlayerLoader.GetExportsDirectory(), "debug");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "f23_debug_latest.txt");
            var stampPath = Path.Combine(folder, $"f23_debug_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            var body = string.Join(Environment.NewLine, lines) + Environment.NewLine;
            File.WriteAllText(path, body);
            File.WriteAllText(stampPath, body);
            LastF23DebugPath = path;
            // Keep editor status useful without relying on toast
            if (IsFirst23EditorOpen)
            {
                First23EditorStatus =
                    $"DBG wrote {path} · slots={slotSeats} mem={memSeats} built={profileBuilt} grid={gridSeats} · {tag}";
            }
            L($"[F23DBG] wrote {path}");
        }
        catch (Exception ex)
        {
            try { Log($"[F23DBG] {ex.Message}"); } catch { }
        }
    }

    /// <summary>Last f23_debug_latest.txt path (Exports folder).</summary>
    [ObservableProperty] private string _lastF23DebugPath = "";

    [RelayCommand]
    private async Task CopyF23Debug()
    {
        try
        {
            var path = !string.IsNullOrEmpty(LastF23DebugPath) && File.Exists(LastF23DebugPath)
                ? LastF23DebugPath
                : Path.Combine(CsvPlayerLoader.GetExportsDirectory(), "debug", "f23_debug_latest.txt");
            if (!File.Exists(path))
            {
                LogNavDebug("manual dump");
                path = LastF23DebugPath;
            }
            if (File.Exists(path))
            {
                var text = await File.ReadAllTextAsync(path);
                TopLevel? top = null;
                if (Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                    top = desktop.MainWindow;
                if (top?.Clipboard != null)
                {
                    await top.Clipboard.SetTextAsync(text);
                    Log($"F23 debug copied to clipboard ({path}).");
                    First23EditorStatus = "Debug log copied to clipboard — paste here in chat.";
                }
                else
                    Log($"F23 debug at {path} (clipboard unavailable — open the file and paste).");
            }
            else
                Log("No F23 debug file yet — click a First23 profile or Save first.");
        }
        catch (Exception ex) { Log($"Copy F23 debug failed: {ex.Message}"); }
    }

    [RelayCommand]
    private void SelectNavItem(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;

        // Group headers only toggle expand (ids are nav:* so they never clash with roles like "GK")
        if (id.StartsWith("nav:", StringComparison.OrdinalIgnoreCase))
        {
            var g = RoleNavGroups.FirstOrDefault(n =>
                string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase));
            if (g != null) g.IsExpanded = !g.IsExpanded;
            return;
        }

        // First 23 profile leaf: f23:{profileId}
        if (id.StartsWith("f23:", StringComparison.OrdinalIgnoreCase))
        {
            SelectedNavId = id;
            var profileId = id["f23:".Length..];
            LogNavDebug($"click f23:{profileId}");
            if (First23SlotsStore.SetActiveProfile(profileId))
            {
                LoadActiveFirst23IntoView();
                int n = _settings.First23.Count;
                Log(n > 0
                    ? $"First 23 profile: {First23SlotsStore.GetActiveProfileName()} ({n} seats loaded)."
                    : $"First 23 profile: {First23SlotsStore.GetActiveProfileName()} — empty until Auto Best / Build First 23.");
                if (IsFirst23EditorOpen)
                {
                    First23EditorProfileId = profileId;
                    First23EditorProfileName = First23SlotsStore.GetActiveProfileName();
                    ApplyAutoBestConfig(First23SlotsStore.GetProfileAutoBest(profileId));
                }
                BuildRoleNavGroups();
                var f23 = RoleNavGroups.FirstOrDefault(x =>
                    string.Equals(x.Id, "nav:First23", StringComparison.OrdinalIgnoreCase));
                if (f23 != null) f23.IsExpanded = true;
                SelectedMethodology = "First 23";
                SyncRoleNavSelection(SelectedMethodology);
                RefreshGrid();
                LogNavDebug($"after f23 select mem={_settings.First23.Count}");
            }
            return;
        }

        // Pools leaf: pool:{methodology} — independent from position-group leaves
        SelectedNavId = id;
        if (id.StartsWith("pool:", StringComparison.OrdinalIgnoreCase))
        {
            SelectedMethodology = id["pool:".Length..];
            SyncRoleNavSelection(SelectedMethodology);
            return;
        }

        SelectedMethodology = id;
        SyncRoleNavSelection(SelectedMethodology);
    }

    [RelayCommand]
    private void ToggleNavGroup(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        var g = RoleNavGroups.FirstOrDefault(n =>
            string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase));
        if (g != null) g.IsExpanded = !g.IsExpanded;
    }

    /// <summary>Expand or collapse a position-menu group (keyboard: → / ←).</summary>
    public void SetNavGroupExpanded(string id, bool expanded)
    {
        var g = RoleNavGroups.FirstOrDefault(n => n.HasChildren && string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase));
        if (g != null) g.IsExpanded = expanded;
    }

    /// <summary>The group a position-menu pill belongs to (null for top-level pills).</summary>
    public RoleNavNode? NavGroupOf(RoleNavNode node) =>
        RoleNavGroups.FirstOrDefault(g => g.HasChildren && g.Children.Contains(node));

    /// <summary>Roles in the position menu's Archived group.</summary>
    public IReadOnlyList<string> ArchivedRoles => _settings.ArchivedRoles ?? new List<string>();

    static string NavRoleName(string id) =>
        id.StartsWith("pool:", StringComparison.OrdinalIgnoreCase) ? id["pool:".Length..] : id;

    /// <summary>Right-click a role pill → Move to Archived: it leaves its group (and Pools) for the Archived group at the bottom.</summary>
    [RelayCommand]
    private void ArchiveRole(string? id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.StartsWith("nav:", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("f23:", StringComparison.OrdinalIgnoreCase)) return;
        var role = NavRoleName(id);
        if (!ProgressionEngine.AllMethodologies.Contains(role, StringComparer.OrdinalIgnoreCase)) return;
        _settings.ArchivedRoles ??= new List<string>();
        if (_settings.ArchivedRoles.Contains(role, StringComparer.OrdinalIgnoreCase)) return;
        _settings.ArchivedRoles.Add(role);
        _settings.Save();
        if (string.Equals(SelectedNavId, "pool:" + role, StringComparison.OrdinalIgnoreCase)) SelectedNavId = role;
        BuildRoleNavGroups();
        RefreshAutoBestRoleOptions();
        Log($"Archived {role}: it's now in the Archived group at the bottom of the position menu.");
    }

    /// <summary>Right-click an archived role → Restore: it goes back to its group (and Pools).</summary>
    [RelayCommand]
    private void RestoreRole(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        var role = NavRoleName(id);
        int removed = _settings.ArchivedRoles?.RemoveAll(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase)) ?? 0;
        if (removed == 0) return;
        _settings.Save();
        BuildRoleNavGroups();
        RefreshAutoBestRoleOptions();
        Log($"Restored {role} to its group.");
    }

    [RelayCommand]
    private void NewFirst23Profile()
    {
        var name = First23SlotsStore.CreateProfileCopy($"Profile {DateTime.Now:HHmmss}");
        if (name == null)
        {
            Log("Could not create First 23 profile.");
            return;
        }
        Log($"Created First 23 profile: {name}. Edit slots JSON or rebuild when ready.");
        BuildRoleNavGroups();
        SelectedMethodology = "First 23";
    }

    [RelayCommand]
    private void DeleteActiveFirst23Profile()
    {
        var activeName = First23SlotsStore.GetActiveProfileName();
        if (!First23SlotsStore.DeleteActiveProfile(out var err))
        {
            Log(err ?? "Could not delete First 23 profile.");
            return;
        }
        Log($"Deleted First 23 profile: {activeName}. Active now: {First23SlotsStore.GetActiveProfileName()}");
        BuildRoleNavGroups();
        SelectedMethodology = "First 23";
    }

    static string DefaultSubFor(string position)
    {
        if (string.IsNullOrWhiteSpace(position)) return "";
        var sub = position.EndsWith("-Sub", StringComparison.OrdinalIgnoreCase)
            ? position
            : position + "-Sub";
        if (ProgressionEngine.AllMethodologies.Any(m =>
                string.Equals(m, sub, StringComparison.OrdinalIgnoreCase)))
            return sub;
        // The role's own sub (by SubOf), else the first sub at the same position
        if (Domain.Roles.RoleRegistry.SubVariantOf(position) is { } own) return own.Name;
        var pos = F23Position(position);
        return Domain.Roles.RoleRegistry.All.FirstOrDefault(r => r.IsSub && r.Position == pos && pos != "")?.Name ?? position;
    }

    /// <summary>Default 5×5 formation template (only GK included).</summary>
    void BuildDefaultFirst23Grid()
    {
        First23GridCells.Clear();
        // row, col, position, include, active
        // Pitch view: attack at top, GK at bottom
        var defaults = new (int R, int C, string Pos, bool Inc, bool Active)[]
        {
            (0,0,"LWF-Cut",false,true),(0,1,"CF-Pace",false,true),(0,2,"CF-Pace",false,true),(0,3,"CF-Pace",false,true),(0,4,"RWF-Cut",false,true),
            (1,0,"LMF-Def",false,true),(1,1,"AMF-Pass",false,true),(1,2,"AMF-Speed",false,true),(1,3,"AMF-Speed",false,true),(1,4,"RMF-Def",false,true),
            (2,0,"LMF-Def",false,true),(2,1,"DMF-Def",false,true),(2,2,"DMF-Def",false,true),(2,3,"DMF-Def",false,true),(2,4,"RMF-Def",false,true),
            (3,0,"LB-Def",false,true),(3,1,"CB",false,true),(3,2,"CB",false,true),(3,3,"CB",false,true),(3,4,"RB-Def",false,true),
            (4,0,"",false,true),(4,1,"",false,true),(4,2,"GK",true,true),(4,3,"",false,true),(4,4,"",false,true),
        };

        void OnCellChanged()
        {
            PersistFormationLayoutQuiet();
            _ = RefreshFirst23EditorPreviewAsync();
        }

        foreach (var (r, c, pos, inc, active) in defaults)
        {
            var cell = new First23GridCell
            {
                Row = r,
                Col = c,
                IsActive = active,
                Position = active ? pos : "",
                Include = active && inc,
                IncludeSub = false,
                SubPosition = active && !string.IsNullOrEmpty(pos) ? DefaultSubFor(pos) : "",
                Changed = OnCellChanged,
            };
            First23GridCells.Add(cell);
        }
    }

    /// <summary>Apply saved profile seat counts onto the default grid (fill matching roles L→R, T→B).</summary>
    void ApplyProfileCountsToGrid(List<First23SlotsStore.SlotDto> slots)
    {
        var remaining = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in slots)
        {
            if (string.IsNullOrWhiteSpace(s.Role) || s.Count <= 0) continue;
            remaining[s.Role.Trim()] = remaining.GetValueOrDefault(s.Role.Trim()) + s.Count;
        }

        foreach (var cell in First23GridCells.Where(c => c.IsActive))
        {
            cell.Include = false;
            cell.IncludeSub = false;
            if (string.IsNullOrEmpty(cell.Position)) continue;
            if (remaining.GetValueOrDefault(cell.Position) > 0)
            {
                cell.Include = true;
                remaining[cell.Position] = remaining[cell.Position] - 1;
            }
            var sub = cell.SubPosition;
            if (!string.IsNullOrEmpty(sub) && remaining.GetValueOrDefault(sub) > 0)
            {
                cell.IncludeSub = true;
                remaining[sub] = remaining[sub] - 1;
            }
        }

        // Leftover seats: attach to first matching empty active cell by changing position
        foreach (var kv in remaining.Where(k => k.Value > 0).ToList())
        {
            for (int n = 0; n < kv.Value; n++)
            {
                var cell = First23GridCells.FirstOrDefault(c => c.IsActive && !c.Include);
                if (cell == null) break;
                cell.Position = kv.Key;
                cell.SubPosition = DefaultSubFor(kv.Key);
                cell.Include = true;
            }
        }
    }

    /// <summary>Restore exact dropdowns/checkboxes into the same row/col boxes.</summary>
    bool ApplyFormationToGrid(List<First23SlotsStore.FormationCellDto>? formation)
    {
        if (formation == null || formation.Count == 0) return false;
        var byKey = formation.ToDictionary(c => (c.Row, c.Col));
        int applied = 0;
        foreach (var cell in First23GridCells)
        {
            if (!byKey.TryGetValue((cell.Row, cell.Col), out var dto)) continue;
            // Suppress live preview spam while hydrating
            var cb = cell.Changed;
            cell.Changed = null;
            cell.IsActive = dto.IsActive || !string.IsNullOrWhiteSpace(dto.Position);
            cell.Position = dto.Position ?? "";
            cell.Include = dto.Include;
            cell.IncludeSub = dto.IncludeSub;
            cell.SubPosition = string.IsNullOrWhiteSpace(dto.SubPosition)
                ? DefaultSubFor(cell.Position)
                : dto.SubPosition;
            cell.Changed = cb;
            applied++;
        }
        return applied > 0;
    }

    /// <summary>
    /// Persist 5×5 dropdown layout only. Does NOT rewrite seat counts —
    /// Auto Best / Build First 23 own the 11+12 role list; the grid is a visual aid.
    /// </summary>
    void PersistFormationLayoutQuiet()
    {
        if (string.IsNullOrWhiteSpace(First23EditorProfileId) || First23GridCells.Count == 0)
            return;
        try
        {
            First23SlotsStore.SaveProfileFormationOnly(
                First23EditorProfileId,
                CaptureFormationFromGrid(),
                out _);
        }
        catch
        {
            /* non-fatal */
        }
    }

    List<First23SlotsStore.FormationCellDto> CaptureFormationFromGrid()
    {
        return First23GridCells.Select(c => new First23SlotsStore.FormationCellDto
        {
            Row = c.Row,
            Col = c.Col,
            IsActive = c.IsActive,
            Position = c.Position ?? "",
            Include = c.Include,
            IncludeSub = c.IncludeSub,
            SubPosition = c.SubPosition ?? "",
        }).ToList();
    }

    List<(string Role, int Count)> GridToRoleCounts()
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        void Add(string role)
        {
            if (string.IsNullOrWhiteSpace(role)) return;
            map[role] = map.GetValueOrDefault(role) + 1;
        }
        foreach (var cell in First23GridCells.Where(c => c.IsActive))
        {
            if (cell.Include)
                Add(cell.Position);
            // Sub can be taken without the starter seat (mid-game plan changes)
            if (cell.IncludeSub)
                Add(cell.SubPosition);
        }
        return map.Select(kv => (kv.Key, kv.Value)).ToList();
    }

    [RelayCommand]
    private void EditFirst23Profile(string? profileId)
    {
        if (string.IsNullOrWhiteSpace(profileId))
            profileId = "f23:" + First23SlotsStore.GetActiveProfileId();
        if (profileId.StartsWith("f23:", StringComparison.OrdinalIgnoreCase))
            profileId = profileId["f23:".Length..];
        else
        {
            var known = First23SlotsStore.ListProfiles();
            if (!known.Any(p => string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase)))
            {
                Log("Right-click a First23 profile (under the First23 group) to edit seats.");
                return;
            }
        }

        var profiles = First23SlotsStore.ListProfiles();
        var hit = profiles.FirstOrDefault(p =>
            string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase));
        if (hit.Id == null)
        {
            Log("First 23 profile not found.");
            return;
        }

        First23SlotsStore.SetActiveProfile(hit.Id);
        First23EditorProfileId = hit.Id;
        First23EditorProfileName = hit.Name;

        First23PositionOptions = ProgressionEngine.AllMethodologies
            .OrderBy(m => m, StringComparer.OrdinalIgnoreCase)
            .ToList();
        OnPropertyChanged(nameof(First23PositionOptions));
        RebuildFirst23FilterOptions();

        BuildDefaultFirst23Grid();
        // Prefer exact cell layout so position/sub dropdowns stay in the same boxes
        if (!ApplyFormationToGrid(First23SlotsStore.GetProfileFormation(hit.Id)))
            ApplyProfileCountsToGrid(First23SlotsStore.GetProfileSlotDtos(hit.Id));
        ApplyAutoBestConfig(First23SlotsStore.GetProfileAutoBest(hit.Id));

        IsFirst23EditorOpen = true;
        First23EditorStatus = "Tick Include and/or Sub independently. Preview is sequential Fit (indicator).";
        _ = RefreshFirst23EditorPreviewAsync();
        Log($"Editing First 23 profile: {hit.Name}");
    }

    partial void OnIsFirst23EditorOpenChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowPlayerOverviewCard));
        OnPropertyChanged(nameof(ShowOverviewEmptyState));
        // Avoid stale dual overview: squad list only in editor mode
        if (value)
            OnPropertyChanged(nameof(SelectedSkillPanelItems));
    }

    [RelayCommand]
    private void CloseFirst23Editor()

    {
        IsFirst23EditorOpen = false;
        First23GridCells.Clear();
        First23PreviewSeats.Clear();
        First23PreviewStarters.Clear();
        First23PreviewSubs.Clear();
        First23EditorStatus = "";
        First23FilterNation = "(All)";
        First23FilterLeague = "(All)";
        First23FilterTeam = "(All)";
        First23FilterPlaystyle = "(All)";
    }

    void RebuildFirst23FilterOptions()
    {
        void Fill(ObservableCollection<string> target, IEnumerable<string> src)
        {
            target.Clear();
            target.Add("(All)");
            foreach (var v in src
                         .Where(s => !string.IsNullOrWhiteSpace(s))
                         .Select(s => s.Trim())
                         .Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
                target.Add(v);
        }
        Fill(First23NationOptions, _allPlayers.Select(p => p.Nationality));
        Fill(First23LeagueOptions, _allPlayers.Select(p => p.League));
        Fill(First23TeamOptions, _allPlayers.Select(p => p.Team));
        Fill(First23PlaystyleOptions, _allPlayers.Select(p => p.Playstyle)
            .Concat(_allPlayers.Select(p => p.PlaystyleD)));
        // Toolbar playstyle list (same union)
        ToolbarPlaystyleOptions.Clear();
        ToolbarPlaystyleOptions.Add("(All)");
        foreach (var v in _allPlayers.Select(p => p.Playstyle)
                     .Concat(_allPlayers.Select(p => p.PlaystyleD))
                     .Where(s => !string.IsNullOrWhiteSpace(s))
                     .Select(s => s.Trim())
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
            ToolbarPlaystyleOptions.Add(v);
    }

    partial void OnFirst23RulesExpandedChanged(bool value)
    {
        _settings.First23RulesExpanded = value;
        _settings.Save();
    }

    partial void OnFirst23FilterNationChanged(string value) => _ = RefreshFirst23EditorPreviewAsync();
    partial void OnFirst23FilterLeagueChanged(string value) => _ = RefreshFirst23EditorPreviewAsync();
    partial void OnFirst23FilterTeamChanged(string value) => _ = RefreshFirst23EditorPreviewAsync();
    partial void OnFirst23FilterPlaystyleChanged(string value) => _ = RefreshFirst23EditorPreviewAsync();
    partial void OnToolbarPlaystyleFilterChanged(string value)
    {
        ScheduleAutoRebuildShortlists("playstyle toolbar");
        RefreshGrid();
    }

    void PersistAutoBestConfigQuiet()
    {
        if (string.IsNullOrWhiteSpace(First23EditorProfileId)) return;
        try
        {
            var cfg = CaptureAutoBestConfig();
            First23SlotsStore.SaveProfileAutoBest(First23EditorProfileId, cfg, out _);
        }
        catch { /* non-fatal */ }
    }

    First23SlotsStore.AutoBestConfigDto CaptureAutoBestConfig()
    {
        var cfg = new First23SlotsStore.AutoBestConfigDto
        {
            Def = AutoBestDef,
            Mid = AutoBestMid,
            Att = AutoBestAtt,
            Dmfs = AutoBestDmfs,
            DefWingers = AutoBestDefWingers,
            MidWingers = AutoBestMidWingers,
            AttWingers = AutoBestAttWingers,
            UseAllSkills = AutoBestUseAllSkills,
            AllowedRoles = new List<string>(),
            ForcedXiRoles = new List<string>(),
            BenchRules = BenchRules.Select(r => r.ToDto()).ToList(),
            UsePositions = AutoBestUsePositions,
        };
        // Each mode keeps its own ticks: from its rows when shown this session, else as loaded
        var shown = AutoBestDefRoleOptions.Concat(AutoBestMidRoleOptions).Concat(AutoBestAttRoleOptions).ToList();
        IReadOnlyCollection<AutoBestRoleOption>? Rows(bool mode) =>
            mode == AutoBestUsePositions ? shown
            : _autoBestOptionCache[mode].Count > 0 ? _autoBestOptionCache[mode].Values : null;

        if (Rows(false) is { } legacy)
        {
            foreach (var o in legacy)
            {
                if (o.Allowed) cfg.AllowedRoles.Add(o.Role);
                if (o.ForceInXi) cfg.ForcedXiRoles.Add(o.Role);
                if (o.UseAsFill) cfg.FillRoles.Add(o.Role);
            }
        }
        else if (_autoBestLoaded != null)
        {
            cfg.AllowedRoles = _autoBestLoaded.AllowedRoles?.ToList() ?? new List<string>();
            cfg.ForcedXiRoles = _autoBestLoaded.ForcedXiRoles?.ToList() ?? new List<string>();
            cfg.FillRoles = _autoBestLoaded.FillRoles?.ToList() ?? new List<string>();
        }

        if (Rows(true) is { } builds)
        {
            cfg.Positions = new First23SlotsStore.PositionPicksDto
            {
                NotAllowedRoles = builds.Where(o => !o.Allowed).Select(o => o.Role).ToList(),
                ForcedXiRoles = builds.Where(o => o.ForceInXi).Select(o => o.Role).ToList(),
                FillRoles = builds.Where(o => o.UseAsFill).Select(o => o.Role).ToList(),
            };
        }
        else cfg.Positions = _autoBestLoaded?.Positions?.Copy();
        return cfg;
    }

    void ApplyAutoBestConfig(First23SlotsStore.AutoBestConfigDto? cfg)
    {
        if (cfg == null) return;
        AutoBestDef = Math.Clamp(cfg.Def, 2, 6);
        AutoBestMid = Math.Clamp(cfg.Mid, 0, 5);
        AutoBestAtt = Math.Clamp(cfg.Att, 1, 5);
        AutoBestDmfs = Math.Clamp(cfg.Dmfs, 0, 4);
        AutoBestDefWingers = Math.Clamp(cfg.DefWingers, 0, 4);
        AutoBestMidWingers = Math.Clamp(cfg.MidWingers, 0, 4);
        AutoBestAttWingers = Math.Clamp(cfg.AttWingers, 0, 4);
        AutoBestUseAllSkills = cfg.UseAllSkills;
        ClampAutoBestSubCounts();
        Log($"Auto Best config loaded: DEF={AutoBestDef} (DMF={AutoBestDmfs}, wing={AutoBestDefWingers}) MID={AutoBestMid} (wing={AutoBestMidWingers}) ATT={AutoBestAtt} (wing={AutoBestAttWingers})");

        var benchRules = cfg.BenchRules?.Select(r => r.Copy()).ToList() ?? First23SlotsStore.DefaultBenchRules();
        foreach (var rule in benchRules.Where(First23SlotsStore.AddBuildsToOriginalFastSubs))
            Log($"Bench rule '{rule.Name}' now also covers your Positions builds: {string.Join(", ", rule.Roles)}");
        LoadBenchRules(benchRules);

        // Rows are rebuilt from this profile's ticks (see NewAutoBestOption)
        _autoBestLoaded = cfg;
        foreach (var cache in _autoBestOptionCache.Values) cache.Clear();
        AutoBestDefRoleOptions.Clear();
        AutoBestMidRoleOptions.Clear();
        AutoBestAttRoleOptions.Clear();
        bool usePositions = cfg.UsePositions ?? true;
        if (AutoBestUsePositions != usePositions) AutoBestUsePositions = usePositions;   // refreshes the rows
        else RefreshAutoBestRoleOptions();
        UpdateAutoBestShapeIssue();
    }

    /// <summary>
    /// A First 23 editor row with the profile's saved ticks. Every-role mode: Allow from the saved list (or the
    /// original default list when none was saved), Fill from the saved list (or CF builds). Positions mode:
    /// every build is allowed unless saved as left out; Fill defaults to CF builds.
    /// </summary>
    AutoBestRoleOption NewAutoBestOption(string role, bool positions, string label)
    {
        var cfg = _autoBestLoaded;
        bool Has(IEnumerable<string>? list) => list != null && list.Contains(role, StringComparer.OrdinalIgnoreCase);
        if (positions)
        {
            var pp = cfg?.Positions;
            bool forcedP = Has(pp?.ForcedXiRoles);
            bool allowedP = !Has(pp?.NotAllowedRoles);
            bool? fillP = pp?.FillRoles == null ? null : Has(pp.FillRoles);
            return new AutoBestRoleOption(role, allowedP, forcedP, fillP) { Label = label };
        }
        bool hasAllow = cfg?.AllowedRoles is { Count: > 0 };
        bool hasFill = cfg?.FillRoles is { Count: > 0 };
        bool orig = AutoBestOriginalRoles.Contains(role);
        bool allowed = hasAllow ? Has(cfg!.AllowedRoles) : AutoBestDefaultAllowed.Contains(role);
        bool forced = Has(cfg?.ForcedXiRoles);
        bool? fill = hasFill ? Has(cfg!.FillRoles) : orig ? null : false;
        return new AutoBestRoleOption(role, allowed, forced, fill);
    }

    /// <summary>
    /// Save = persist the boxes and rebuild the squad from them (same builder as Auto Best).
    /// Boxes that can't make an XI are saved as pins only, and the sheet says why.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanStartBuild))]
    private async Task SaveFirst23Editor()
    {
        if (string.IsNullOrWhiteSpace(First23EditorProfileId)) return;
        PersistAutoBestConfigQuiet();
        await RunBoxBuildAsync(save: true);
    }
    /// <summary>
    /// Build First 23 profile: fixed family shape with controllable
    /// CB / DMF / winger counts, 11 starters + 12 subs, max Σ Fit (or Fit AllSkills).
    /// </summary>
    [RelayCommand]
    private void ToggleAutoBestUseAllSkills()
    {
        AutoBestUseAllSkills = !AutoBestUseAllSkills;
        Log($"Auto Best objective: {(AutoBestUseAllSkills ? "Fit(AllSkills)" : "Fit")}.");
    }

    /// <summary>spec: def|mid|att|dmf|defw|midw|attw and + or - (e.g. "def+").</summary>
    [RelayCommand]
    private void NudgeAutoBest(string? spec)
    {
        if (string.IsNullOrWhiteSpace(spec) || spec.Length < 2) return;
        char dir = spec[^1];
        int delta = dir == '+' ? 1 : dir == '-' ? -1 : 0;
        if (delta == 0) return;
        string key = spec[..^1].ToLowerInvariant();
        switch (key)
        {
            case "def": AutoBestDef = Math.Clamp(AutoBestDef + delta, 2, 6); break;
            case "mid": AutoBestMid = Math.Clamp(AutoBestMid + delta, 1, 5); break;
            case "att": AutoBestAtt = Math.Clamp(AutoBestAtt + delta, 1, 5); break;
            case "dmf": AutoBestDmfs = Math.Clamp(AutoBestDmfs + delta, 0, 4); break;
            case "defw": AutoBestDefWingers = Math.Clamp(AutoBestDefWingers + delta, 0, 4); break;
            case "midw": AutoBestMidWingers = Math.Clamp(AutoBestMidWingers + delta, 0, 4); break;
            case "attw": AutoBestAttWingers = Math.Clamp(AutoBestAttWingers + delta, 0, 4); break;
        }
        ClampAutoBestSubCounts();
        PersistAutoBestConfigQuiet();
    }

    void ClampAutoBestSubCounts()
    {
        // DMF + DEF-wingers cannot exceed DEF block
        if (AutoBestDmfs > AutoBestDef) AutoBestDmfs = AutoBestDef;
        int defRest = AutoBestDef - AutoBestDmfs;
        if (AutoBestDefWingers > defRest) AutoBestDefWingers = defRest;
        if (AutoBestMidWingers > AutoBestMid) AutoBestMidWingers = AutoBestMid;
        if (AutoBestAttWingers > AutoBestAtt) AutoBestAttWingers = AutoBestAtt;
    }

    /// <summary>
    /// Build “Auto best” First 23 by searching role combinations under family constraints,
    /// then running full max-Σ player assignment on the winning shape.
    /// DMF / wings are of-which counts inside DEF / MID / ATT — not extra seats.
    /// Grid Include ticks are ignored; only Auto Best steppers drive the search.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanStartBuild))]
    private Task BuildAutoBestFirst23() => RunBoxBuildAsync(save: true);

    /// <summary>Clear the team sheet and say why the boxes can't make an XI (never show a stale squad).</summary>
    void ShowBoxIssue(string issue)
    {
        First23PreviewSeats.Clear();
        First23PreviewStarters.Clear();
        First23PreviewSubs.Clear();
        First23EditorTotalFit = 0;
        First23EditorStatus = "Fix the boxes first: " + issue;
        Log("First 23 boxes: " + issue);
    }

    /// <summary>
    /// The one First 23 builder. Everything comes from the editor boxes: DEF/MID/ATT counts with exact
    /// "of which" DMF and wing counts, Allow (role pools), XI (must start) and Fill (bench padding).
    /// <paramref name="save"/> false = Preview (team sheet only); true = Save / Auto Best (persist + rebuild).
    /// </summary>
    async Task RunBoxBuildAsync(bool save, int previewVersion = 0)
    {
        // A newer preview started while this one was computing: drop this result
        bool Stale() => !save && previewVersion != 0 && previewVersion != _boxPreviewVersion;
        if (save && IsBusy)
        {
            ShowToast("Wait for the current build to finish, then save");
            return;
        }
        if (_allPlayers.Count == 0)
        {
            Log("Load a CSV before building First 23.");
            return;
        }

        UpdateAutoBestShapeIssue();
        if (HasAutoBestShapeIssue)
        {
            if (save) PersistAutoBestConfigQuiet();
            if (Stale()) return;
            ShowBoxIssue(AutoBestShapeIssue);
            if (save) ShowToast("First 23 not built — fix the boxes (see the red note)");
            return;
        }

        int defN = AutoBestDef, midN = AutoBestMid, attN = AutoBestAtt;
        int dmfs = AutoBestDmfs, defW = AutoBestDefWingers, midW = AutoBestMidWingers, attW = AutoBestAttWingers;

        var players = _allPlayers.Where(MatchesSearchFilters).ToList();
        bool useAllSk = AutoBestUseAllSkills;
        bool prevRank = RankUsingAllSkills;
        if (save) RankUsingAllSkills = useAllSk;

        try
        {
            if (save) IsBusy = true;
            BusyMessage = "First 23 — enumerating shapes from the boxes…";
            First23EditorStatus = save ? "Building First 23 from the boxes…" : "Previewing First 23 from the boxes…";

            var allowed = AllowedAutoBestRoles();
            bool positions = AutoBestUsePositions;

            Log($"First 23 {(save ? "build" : "preview")} from boxes:");
            Log($"  Shape: GK + DEF={defN} (DMF={dmfs}, wing={defW}, CB={defN - dmfs - defW}) + MID={midN} (wing={midW}) + ATT={attN} (wing={attW})");
            Log($"  Picking from: {(positions ? "squad roles (priority order)" : "every role")}");
            Log($"  Allowed: {string.Join(", ", allowed.OrderBy(x => x))}");

            var forced = ForcedXiRoles();
            Log($"  XI ticks: {(forced.Count == 0 ? "(none)" : string.Join(", ", forced.OrderBy(x => x)))}");
            var candidates = EnumerateAutoBestShapes(defN, midN, attN, dmfs, defW, midW, attW, allowed, forced, positions);
            Log($"  {candidates.Count} possible XIs.");
            if (candidates.Count == 0)
            {
                UpdateAutoBestShapeIssue();
                ShowBoxIssue(HasAutoBestShapeIssue
                    ? AutoBestShapeIssue
                    : "no starting XI fits these boxes — check the Allow and XI ticks against the DEF / MID / ATT counts.");
                return;
            }

            // Log a sample of shapes for debugging
            foreach (var s in candidates.Take(5))
                Log($"  shape: {string.Join(", ", s)}");

            BusyMessage = "Auto Best — scoring shapes…";
            var scored = await Task.Run(() =>
            {
                var results = new List<(List<string> Starters, double Greedy, double Full, List<ShortlistEntry> Entries)>();
                int fullBudget = Math.Min(candidates.Count, 48);
                // Greedy pre-rank
                var ranked = candidates
                    .Select(shape => (Shape: shape, G: ScoreShapeSequential(players, shape, useAllSk)))
                    .OrderByDescending(x => x.G)
                    .Take(fullBudget)
                    .ToList();

                foreach (var (shape, g) in ranked)
                {
                    var entries = AssignFirst23MaxSum(players, shape, useAllSk);
                    double full = entries.Sum(e => e.FitScore);
                    results.Add((shape, g, full, entries));
                }
                // A shape whose seats can all be filled beats a higher-Σ shape with an empty seat
                return results.OrderByDescending(r => r.Entries.Count).ThenByDescending(r => r.Full).ToList();
            });

            if (scored.Count == 0)
            {
                Log("Auto Best: scoring produced nothing.");
                return;
            }

            foreach (var row in scored.Take(8))
                Log($"  full={row.Full:0.00} greedy={row.Greedy:0.00} · {string.Join(", ", row.Starters)}");

            List<string> bestStarters = scored[0].Starters;
            double bestFull = scored[0].Full;
            List<ShortlistEntry>? bestEntries = scored[0].Entries;

            if (bestEntries == null || bestEntries.Count == 0)
            {
                Log("Auto Best: assignment produced no seats.");
                return;
            }

            // Verify DMF / mid constraints on winner
            int dmfInXi = bestStarters.Count(F23IsDmf);
            int midInXi = bestStarters.Count(r => F23IsMidCentral(r) || F23IsMidWing(r));
            Log($"Auto Best winner check: DMF seats={dmfInXi} (want {dmfs}), MID seats={midInXi} (want {midN})");

            var fillSet = new HashSet<string>(
                AutoBestDefRoleOptions.Concat(AutoBestMidRoleOptions).Concat(AutoBestAttRoleOptions)
                    .Where(o => o.UseAsFill).Select(o => o.Role),
                StringComparer.OrdinalIgnoreCase);
            var subRoles = BuildAutoBestSubRoles(bestStarters, allowed, fillSet,
                positions ? r => Domain.Roles.Squad.PriorityOf(r) is var i && i >= 0 ? i : int.MaxValue : null);
            if (subRoles.Count < 12)
                Log($"Auto Best WARNING: only {subRoles.Count} sub role seats planned (want 12).");
            int cfSubs = subRoles.Count(r => F23Position(r) == "CF");
            int wingSubs = subRoles.Count(F23IsAttWing);
            Log($"Auto Best sub plan ({subRoles.Count}): CF-subs={cfSubs} winger-subs={wingSubs} · {string.Join(", ", subRoles)}");

            var idToBase = players.ToDictionary(
                p => p.PlayerId,
                p => PlayerName.BaseName(p.Name),
                StringComparer.OrdinalIgnoreCase);
            var usedNames = new HashSet<string>(
                bestEntries.Select(e => idToBase.GetValueOrDefault(e.PlayerId, e.PlayerId)),
                StringComparer.OrdinalIgnoreCase);
            var subEntries = await Task.Run(() =>
                AssignFirst23MaxSum(
                    players.Where(p => !usedNames.Contains(PlayerName.BaseName(p.Name))).ToList(),
                    subRoles,
                    useAllSk));
            if (subEntries.Count < subRoles.Count)
                Log($"Auto Best: filled {subEntries.Count}/{subRoles.Count} sub seats.");

            var benchRules = BenchRules.Select(r => r.ToDto()).ToList();
            var allEntries = await Task.Run(() =>
                ApplyBenchRules(players, bestEntries, subEntries, useAllSk, benchRules));

            // Seats the boxes asked for but no eligible card could fill (e.g. affinity filters)
            var emptyXi = bestStarters.GroupBy(r => r, StringComparer.OrdinalIgnoreCase)
                .Select(g => (Role: g.Key, Missing: g.Count() - bestEntries.Count(e =>
                    string.Equals(e.Methodology, g.Key, StringComparison.OrdinalIgnoreCase))))
                .Where(x => x.Missing > 0)
                .Select(x => x.Missing > 1 ? $"{x.Role}×{x.Missing}" : x.Role)
                .ToList();
            string emptyNote = emptyXi.Count == 0 ? ""
                : $" · Empty XI seat{(emptyXi.Count == 1 ? "" : "s")}: {string.Join(", ", emptyXi)} (no eligible card — check Natural/Trainable and filters)";

            if (!save)
            {
                if (Stale()) return;
                PopulatePreviewFromEntries(allEntries);
                First23EditorStatus =
                    $"Preview from boxes · XI Σ Fit {First23EditorTotalFit:0.00} · DMF {dmfInXi}/{dmfs} · {allEntries.Count}/{bestStarters.Count + subRoles.Count} seats{emptyNote}";
                return;
            }

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in bestStarters.Concat(subRoles))
                counts[r] = counts.GetValueOrDefault(r) + 1;

            string profileId;
            var profiles = First23SlotsStore.ListProfiles();
            if (!string.IsNullOrWhiteSpace(First23EditorProfileId) &&
                profiles.Any(p => string.Equals(p.Id, First23EditorProfileId, StringComparison.OrdinalIgnoreCase)))
            {
                profileId = First23EditorProfileId;
            }
            else
            {
                var created = First23SlotsStore.CreateProfileCopy("Auto best");
                if (created == null)
                {
                    Log("Auto Best: could not create profile.");
                    return;
                }
                profileId = First23SlotsStore.GetActiveProfileId();
                First23EditorProfileId = profileId;
                First23EditorProfileName = created;
            }

            var existing = First23SlotsStore.GetProfileSlotDtos(profileId)
                .ToDictionary(s => s.Role, s => s, StringComparer.OrdinalIgnoreCase);
            var list = First23SlotsStore.ExpandToAllMethodologies(existing.Values);
            foreach (var s in list) s.Count = 0;
            foreach (var (role, count) in counts)
            {
                var hit = list.FirstOrDefault(s =>
                    string.Equals(s.Role, role, StringComparison.OrdinalIgnoreCase));
                if (hit != null) hit.Count = Math.Clamp(count, 0, 8);
                else list.Add(new First23SlotsStore.SlotDto { Role = role, Count = Math.Clamp(count, 0, 8) });
            }

            // Persist seat counts + Auto Best pins/steppers with this profile
            var formation = new List<First23SlotsStore.FormationCellDto>();
            var autoBestCfg = CaptureAutoBestConfig();
            if (!First23SlotsStore.SaveProfileSlots(profileId, First23EditorProfileName, list, out var err, formation, autoBestCfg))
            {
                Log(err ?? "Auto Best save failed.");
                return;
            }
            Log($"Auto Best pins saved: DEF={autoBestCfg.Def} DMF={autoBestCfg.Dmfs} DefW={autoBestCfg.DefWingers} MID={autoBestCfg.Mid} MidW={autoBestCfg.MidWingers} ATT={autoBestCfg.Att} AttW={autoBestCfg.AttWingers} Allow={autoBestCfg.AllowedRoles.Count} ForceXI=[{string.Join(",", autoBestCfg.ForcedXiRoles)}] Fill=[{string.Join(",", autoBestCfg.FillRoles)}]");

            // Store built squad under profile
            _settings.First23ByProfile[profileId] = allEntries.Select(e => new ShortlistEntry
            {
                PlayerId = e.PlayerId,
                Methodology = e.Methodology,
                FitScore = e.FitScore,
                FitGapToNext = e.FitGapToNext,
                SelectionReason = e.SelectionReason,
            }).ToList();
            _settings.First23 = _settings.First23ByProfile[profileId].ToList();
            _settings.Save();

            Log($"Auto Best winner XI ΣFit={bestFull:0.00}: {string.Join(", ", bestStarters)}");
            Log($"  + {subEntries.Count} subs · total seats {allEntries.Count}");
            await BuildFirst23ForProfile(profileId, switchView: true, manageBusy: false);
            BuildRoleNavGroups();
            if (IsFirst23EditorOpen &&
                string.Equals(First23EditorProfileId, profileId, StringComparison.OrdinalIgnoreCase))
            {
                BuildDefaultFirst23Grid();
                ApplyFormationToGrid(First23SlotsStore.GetProfileFormation(profileId));
            }
            if (_settings.First23.Count > 0)
                PopulatePreviewFromFirst23Entries();
            else
                await RefreshFirst23EditorPreviewAsync();

            First23EditorStatus =
                $"Built from boxes · XI Σ Fit {bestFull:0.00} · DMF {dmfInXi}/{dmfs} · MID {midInXi}/{midN} · seats {_settings.First23.Count}{emptyNote}";
            Log($"First 23 stored seats: {_settings.First23.Count} (want 23).");
        }
        finally
        {
            if (save)
            {
                RankUsingAllSkills = prevRank;
                IsBusy = false;
            }
            BusyMessage = "";
        }
    }

    /// <summary>Roles that start allowed in Auto Best (the original fixed list); every other role starts unticked.</summary>
    static readonly HashSet<string> AutoBestDefaultAllowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "CB", "LB-Def", "RB-Def", "DMF-Def", "DMF-Pivot", "DMF-Launch",
        "AMF", "AMF-Pass", "AMF-Drib", "AMF-Speed", "CMF", "LMF-Def", "RMF-Def",
        "CF-Pace", "LWF-Cut", "RWF-Cut", "SS",
    };

    /// <summary>Roles of the original fixed list (their Fill default stays "CF builds on").</summary>
    static readonly HashSet<string> AutoBestOriginalRoles = new(AutoBestDefaultAllowed, StringComparer.OrdinalIgnoreCase)
    {
        "LMF-Drib", "RMF-Drib", "CF-Trgt", "CF-Drib", "CF-Bal", "LWF-Cross", "RWF-Cross", "LWF-Inside", "RWF-Inside",
    };

    void InitAutoBestRoleOptions() => RefreshAutoBestRoleOptions();

    /// <summary>
    /// First 23 editor role lists: every starter role the box builder can seat (built-in and custom),
    /// sorted into DEF / MID / ATT by the role's position and grouped under sub-headings. Roles in the
    /// position menu's Archived group go to an "Archived" section at the bottom of their box. Existing
    /// ticks are kept; new roles start unticked.
    /// </summary>
    void RefreshAutoBestRoleOptions()
    {
        bool positions = AutoBestUsePositions;
        var cache = _autoBestOptionCache[positions];
        var builds = positions ? PositionBuildRoles() : new Dictionary<string, string>();
        // Positions mode lists the builds and ignores the menu's Archived group
        var archived = positions
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(_settings.ArchivedRoles ?? new List<string>(), StringComparer.OrdinalIgnoreCase);

        AutoBestRoleOption Opt(string role)
        {
            if (cache.TryGetValue(role, out var o)) return o;
            o = NewAutoBestOption(role, positions, builds.GetValueOrDefault(role, ""));
            o.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(AutoBestRoleOption.Allowed) or nameof(AutoBestRoleOption.ForceInXi)
                    or nameof(AutoBestRoleOption.UseAsFill))
                    UpdateAutoBestShapeIssue();
            };
            cache[role] = o;
            return o;
        }

        var starters = positions
            ? builds.Keys.Where(r => !F23IsGk(r)).ToList()
            : Domain.Roles.RoleRegistry.All
                .Where(r => !r.IsSub && r.Position != "GK")
                .Select(r => r.Name)
                .ToList();

        void Fill(ObservableCollection<AutoBestRoleOption> col, params (string Header, Func<string, bool> Is)[] groups)
        {
            var rows = new List<(string Header, string Role)>();
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (header, isIn) in groups)
                foreach (var r in starters.Where(r => !archived.Contains(r) && isIn(r) && taken.Add(r)))
                    rows.Add((header, r));
            foreach (var (_, isIn) in groups)
                foreach (var r in starters.Where(r => archived.Contains(r) && isIn(r) && taken.Add(r)))
                    rows.Add(("Archived", r));

            // Same row objects in the same order: keep them (a mode switch gives different objects)
            var wanted = rows.Select(x => Opt(x.Role)).ToList();
            if (!col.SequenceEqual(wanted))
            {
                col.Clear();
                foreach (var o in wanted) col.Add(o);
            }
            string prev = "";
            for (int k = 0; k < rows.Count; k++)
            {
                col[k].Header = rows[k].Header != prev ? rows[k].Header : "";
                prev = rows[k].Header;
            }
        }

        Fill(AutoBestDefRoleOptions,
            ("Centre-backs", F23IsCb),
            ("Full-backs", F23IsFullBack),
            ("DMF", F23IsDmf));
        Fill(AutoBestMidRoleOptions,
            ("Central", F23IsMidCentral),
            ("Wide", F23IsMidWing));
        Fill(AutoBestAttRoleOptions,
            ("Central", F23IsAttCentral),
            ("Wing", F23IsAttWing));
    }

    HashSet<string> AllowedAutoBestRoles()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // The keeper isn't in the boxes: the GK squad roles, or every GK role when picking from every role
        var keepers = AutoBestUsePositions
            ? PositionBuildRoles().Keys.Where(F23IsGk).ToList()
            : Domain.Roles.RoleRegistry.All.Where(r => !r.IsSub && r.Position == "GK").Select(r => r.Name).ToList();
        foreach (var gk in keepers) { set.Add(gk); set.Add(SubNameOf(gk)); }
        foreach (var col in new[] { AutoBestDefRoleOptions, AutoBestMidRoleOptions, AutoBestAttRoleOptions })
        {
            foreach (var o in col.Where(x => x.Allowed))
            {
                set.Add(o.Role);
                var sub = o.Role.EndsWith("-Sub", StringComparison.OrdinalIgnoreCase) ? o.Role : SubNameOf(o.Role);
                set.Add(sub);
            }
        }
        return set;
    }

    /// <summary>Roles the user forced into the starting XI (preset pins).</summary>
    HashSet<string> ForcedXiRoles()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var col in new[] { AutoBestDefRoleOptions, AutoBestMidRoleOptions, AutoBestAttRoleOptions })
        {
            foreach (var o in col.Where(x => x.ForceInXi))
                set.Add(o.Role);
        }
        return set;
    }

    // ---- First 23 box families: by the role's position (RoleDefinition.Position), so custom roles work;
    // name prefixes only for names the registry doesn't know. -Sub variants are excluded from XI pools. ----
    static string F23Position(string r)
    {
        var pos = Domain.Roles.RoleRegistry.Get(r)?.Position;
        if (!string.IsNullOrEmpty(pos)) return pos;
        foreach (var p in new[] { "DMF", "CMF", "AMF", "LMF", "RMF", "LWF", "RWF", "LB", "RB", "CB", "CF", "SS", "GK" })
            if (r.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return p;
        return "";
    }
    public static bool F23IsGk(string r) => F23Position(r) == "GK";
    public static bool F23IsCb(string r) => F23Position(r) == "CB";
    public static bool F23IsDmf(string r) => F23Position(r) == "DMF";
    public static bool F23IsFullBack(string r) => F23Position(r) is "LB" or "RB";
    public static bool F23IsMidWing(string r) => F23Position(r) is "LMF" or "RMF";
    public static bool F23IsMidCentral(string r) => F23Position(r) is "CMF" or "AMF";
    public static bool F23IsAttWing(string r) => F23Position(r) is "LWF" or "RWF";
    public static bool F23IsAttCentral(string r) => F23Position(r) is "CF" or "SS";
    static bool F23IsLeft(string r) => F23Position(r) is "LB" or "LMF" or "LWF";
    static bool F23IsStarterRole(string r) => !r.EndsWith("-Sub", StringComparison.OrdinalIgnoreCase);

    void UpdateAutoBestShapeIssue()
    {
        var issues = DiagnoseAutoBestShape(
            AutoBestDef, AutoBestMid, AutoBestAtt, AutoBestDmfs,
            AutoBestDefWingers, AutoBestMidWingers, AutoBestAttWingers,
            AllowedAutoBestRoles(), ForcedXiRoles(),
            AutoBestUsePositions ? PositionBuildRoles().Keys : null, AutoBestUsePositions);
        AutoBestShapeIssue = string.Join(" ", issues.Select(i => i.Message));
        AutoBestDefHasIssue = issues.Any(i => i.Box is "DEF" or "ALL");
        AutoBestMidHasIssue = issues.Any(i => i.Box is "MID" or "ALL");
        AutoBestAttHasIssue = issues.Any(i => i.Box is "ATT" or "ALL");
        var culprits = new HashSet<string>(issues.SelectMany(i => i.Culprits), StringComparer.OrdinalIgnoreCase);
        var fixes = new HashSet<string>(issues.SelectMany(i => i.Fixes), StringComparer.OrdinalIgnoreCase);
        foreach (var o in AutoBestDefRoleOptions.Concat(AutoBestMidRoleOptions).Concat(AutoBestAttRoleOptions))
        {
            o.IsIssueCulprit = culprits.Contains(o.Role);
            o.IsIssueFix = !o.IsIssueCulprit && fixes.Contains(o.Role);
        }
    }

    [ObservableProperty] private bool _autoBestDefHasIssue;
    [ObservableProperty] private bool _autoBestMidHasIssue;
    [ObservableProperty] private bool _autoBestAttHasIssue;

    /// <summary>
    /// One reason the First 23 boxes can't make an XI: the box it belongs to (DEF / MID / ATT, or ALL for the
    /// player count), a plain-language message saying what to change, the ticked roles that cause it
    /// (highlighted red) and the roles that would fix it if ticked Allow (highlighted amber).
    /// </summary>
    public sealed record ShapeIssue(string Box, string Message, IReadOnlyList<string> Culprits, IReadOnlyList<string> Fixes);

    /// <summary>Plain-language reasons the First 23 boxes can't produce an XI ("" when they can).</summary>
    public static string DescribeAutoBestShapeIssue(
        int def, int mid, int att, int dmfs, int defW, int midW, int attW,
        HashSet<string> allowed, HashSet<string> forced) =>
        string.Join(" ", DiagnoseAutoBestShape(def, mid, att, dmfs, defW, midW, attW, allowed, forced).Select(i => i.Message));

    /// <summary>
    /// Every reason the boxes can't make an XI, with what to change. The "of which" counts are exact:
    /// DEF = CB + full-backs (wing) + DMF; MID = central + wide (wing); ATT = central + wingers (wing).
    /// XI ticks must fit inside those counts; a wing group takes at most half (rounded up) from one side,
    /// so 2 needs one left and one right. <paramref name="roleNames"/> = the roles a fix may suggest
    /// (default: every registered starter role).
    /// </summary>
    public static List<ShapeIssue> DiagnoseAutoBestShape(
        int def, int mid, int att, int dmfs, int defW, int midW, int attW,
        HashSet<string> allowed, HashSet<string> forced, IEnumerable<string>? roleNames = null, bool positions = false)
    {
        var issues = new List<ShapeIssue>();
        IReadOnlyList<string> none = Array.Empty<string>();
        var names = (roleNames ?? eFootballProgressionPlanner.Domain.Roles.RoleRegistry.AllNames).Where(F23IsStarterRole)
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(r => r, StringComparer.OrdinalIgnoreCase).ToList();
        string List(IEnumerable<string> roles) => string.Join(", ", roles);
        string Or(IReadOnlyList<string> roles) => roles.Count <= 1 ? List(roles)
            : string.Join(", ", roles.Take(roles.Count - 1)) + " or " + roles[^1];

        int outfield = def + mid + att;
        if (outfield != 10)
            issues.Add(new("ALL", $"The boxes make {outfield + 1} players (GK + DEF {def} + MID {mid} + ATT {att}); a team is 11 — " +
                       $"{(outfield > 10 ? "remove" : "add")} {Math.Abs(outfield - 10)}.", none, none));

        int cbs = def - dmfs - defW;
        if (cbs < 0)
            issues.Add(new("DEF", $"DEF {def} can't hold DMF {dmfs} + wing {defW} — raise DEF or lower the \"of which\" counts.", none, none));
        if (defW > 2)
            issues.Add(new("DEF", "DEF wing is at most 2 (one left back, one right back).", none, none));

        List<string> AllowedIn(Func<string, bool> fam) => allowed.Where(r => F23IsStarterRole(r) && fam(r))
            .OrderBy(r => r, StringComparer.OrdinalIgnoreCase).ToList();
        List<string> ForcedIn(Func<string, bool> fam) => forced.Where(fam)
            .OrderBy(r => r, StringComparer.OrdinalIgnoreCase).ToList();
        List<string> RolesIn(Func<string, bool> fam) => names.Where(fam).ToList();

        void NeedAllowed(int n, Func<string, bool> fam, string what, string box)
        {
            if (n <= 0 || AllowedIn(fam).Count > 0) return;
            var fix = RolesIn(fam);
            issues.Add(new(box, fix.Count == 0 && positions
                ? $"{what} is {n}, but no {what} role is in your squad — tick Squad on one in the Roles window."
                : $"{what} is {n}, but no {what} role is ticked Allow — tick Allow on {Or(fix)}.", none, fix));
        }
        void ForcedFits(Func<string, bool> fam, int n, string what, string box)
        {
            var f = ForcedIn(fam);
            if (f.Count <= n) return;
            issues.Add(new(box, $"{f.Count} {what} role{(f.Count == 1 ? "" : "s")} ticked XI ({List(f)}), but {what} is {n} — " +
                       $"untick XI on {f.Count - n} of them or raise {what}.", f, none));
        }
        // Wing groups: at most half (rounded up) on one side, so each side needs n − that
        void Sided(Func<string, bool> fam, int n, string what, string box, string noun)
        {
            if (n <= 0) return;
            int perSide = (n + 1) / 2, eachSide = n - perSide;
            string need = n == 2 ? $"one left and one right {noun}" : $"at least {eachSide} {noun} on each side";
            var allowedFam = AllowedIn(fam);
            if (eachSide > 0 && allowedFam.Count > 0)
            {
                foreach (var (left, side) in new[] { (true, "left"), (false, "right") })
                {
                    if (allowedFam.Any(r => F23IsLeft(r) == left)) continue;
                    var fix = RolesIn(r => fam(r) && F23IsLeft(r) == left);
                    issues.Add(new(box, $"{what} is {n}, so it needs {need}, but no {side}-side role is ticked Allow — " +
                               $"tick Allow on {Or(fix)}.", none, fix));
                }
            }
            foreach (var (left, side) in new[] { (true, "left"), (false, "right") })
            {
                var f = ForcedIn(r => fam(r) && F23IsLeft(r) == left);
                if (f.Count <= perSide) continue;
                issues.Add(new(box, $"{f.Count} {side}-side roles ticked XI ({List(f)}), but {what} {n} takes at most " +
                           $"{perSide} per side — untick XI on {f.Count - perSide} of them.", f, none));
            }
        }

        NeedAllowed(cbs, F23IsCb, "CB", "DEF");
        ForcedFits(F23IsCb, Math.Max(cbs, 0), "CB", "DEF");
        if (positions)
        {
            // "At most N" limits that leave fewer places than seats (one position per box line)
            var order = Domain.Roles.Squad.Order();
            foreach (var (pos, n, box) in new[] { ("CB", cbs, "DEF"), ("DMF", dmfs, "DEF") })
            {
                if (n <= 0 || !order.TryGetValue(pos, out var list)) continue;
                var usable = list.Where(b => allowed.Contains(b.Role)).ToList();
                if (usable.Count == 0 || usable.Any(b => b.Max == null)) continue;
                int room = usable.Sum(b => b.Max!.Value);
                if (room >= n) continue;
                issues.Add(new(box, $"{pos} is {n}, but your {pos} squad roles allow only {room} in the XI " +
                    $"({string.Join(", ", usable.Select(b => $"{b.Role} at most {b.Max}"))}) — raise a limit in the Roles window or lower {pos}.",
                    usable.Select(b => b.Role).ToList(), none));
            }
        }
        NeedAllowed(dmfs, F23IsDmf, "DMF", "DEF");
        NeedAllowed(defW, F23IsFullBack, "DEF wing", "DEF");
        NeedAllowed(midW, F23IsMidWing, "MID wing", "MID");
        NeedAllowed(mid - midW, F23IsMidCentral, "central MID", "MID");
        NeedAllowed(attW, F23IsAttWing, "ATT wing", "ATT");
        NeedAllowed(att - attW, F23IsAttCentral, "central ATT", "ATT");

        Sided(F23IsFullBack, Math.Min(defW, 2), "DEF wing", "DEF", "full-back");
        Sided(F23IsMidWing, midW, "MID wing", "MID", "wide midfielder");
        Sided(F23IsAttWing, attW, "ATT wing", "ATT", "winger");

        ForcedFits(F23IsDmf, dmfs, "DMF", "DEF");
        ForcedFits(F23IsFullBack, defW, "DEF wing", "DEF");
        ForcedFits(F23IsMidWing, midW, "MID wing", "MID");
        ForcedFits(F23IsMidCentral, mid - midW, "central MID", "MID");
        ForcedFits(F23IsAttWing, attW, "ATT wing", "ATT");
        ForcedFits(F23IsAttCentral, att - attW, "central ATT", "ATT");

        // Last resort: the checks above passed but some group still has no valid line-up; name it
        if (issues.Count == 0 && outfield == 10 && cbs >= 0
            && EnumerateAutoBestShapes(def, mid, att, dmfs, defW, midW, attW, allowed, forced, positions).Count == 0)
        {
            foreach (var (fam, n, what, box, sided) in new (Func<string, bool>, int, string, string, bool)[]
            {
                (F23IsCb, cbs, "CB", "DEF", false),
                (F23IsDmf, dmfs, "DMF", "DEF", false), (F23IsFullBack, defW, "DEF wing", "DEF", true),
                (F23IsMidWing, midW, "MID wing", "MID", true), (F23IsMidCentral, mid - midW, "central MID", "MID", false),
                (F23IsAttWing, attW, "ATT wing", "ATT", true), (F23IsAttCentral, att - attW, "central ATT", "ATT", false),
            })
            {
                if (GroupRows(fam, n, sided, allowed, forced).Count > 0) continue;
                var ticked = AllowedIn(fam);
                issues.Add(new(box, $"No {what} line-up of {n} fits the ticks (Allow: {(ticked.Count == 0 ? "none" : List(ticked))}" +
                           $"{(ForcedIn(fam).Count > 0 ? "; XI: " + List(ForcedIn(fam)) : "")}) — tick Allow on more {what} roles or change the count.",
                           ForcedIn(fam), RolesIn(fam).Except(ticked, StringComparer.OrdinalIgnoreCase).ToList()));
            }
        }
        return issues;
    }

    /// <summary>
    /// Every line-up of <paramref name="n"/> roles from one family's Allow pool that contains all its XI-ticked
    /// roles; for a wing group, at most half (rounded up) on one side.
    /// </summary>
    static List<List<string>> GroupRows(Func<string, bool> fam, int n, bool sided,
        HashSet<string> allowed, HashSet<string> forced)
    {
        var none = new List<List<string>>();
        var mustHave = forced.Where(fam).ToList();
        if (n <= 0)
            return mustHave.Count == 0 ? new List<List<string>> { new() } : none;
        var pool = allowed
            .Where(r => F23IsStarterRole(r) && fam(r) && RoleExists(r))
            .OrderBy(r => r, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (pool.Length == 0) return none;
        int perSide = (n + 1) / 2;
        return EnumerateMultiset(pool, n, pool.Length)
            .Where(row => mustHave.All(f => row.Contains(f, StringComparer.OrdinalIgnoreCase)))
            .Where(row => !sided || (row.Count(F23IsLeft) <= perSide && row.Count(r => !F23IsLeft(r)) <= perSide))
            .ToList();
    }

    /// <summary>
    /// Every starting XI the boxes allow: GK + CB×(DEF − DMF − wing) + full-backs×wing + DMF×n +
    /// MID (central + wing) + ATT (central + wing). Counts are exact; pools are the roles ticked Allow
    /// in that family; every XI-ticked role must appear; at most half (rounded up) of a wing group on
    /// one side. Returns no shapes when the boxes conflict (see <see cref="DescribeAutoBestShapeIssue"/>).
    /// </summary>
    public static List<List<string>> EnumerateAutoBestShapes(
        int defN, int midN, int attN, int dmfs, int defW, int midW, int attW,
        HashSet<string> allowed, HashSet<string>? forced = null, bool positions = false,
        IReadOnlyDictionary<string, List<(string Role, int? Max)>>? squad = null)
    {
        forced ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var none = new List<List<string>>();
        int cbs = defN - dmfs - defW;
        if (cbs < 0 || midW > midN || attW > attN) return none;

        var forcedSet = forced;
        List<List<string>> Rows(Func<string, bool> fam, int n, bool sided) => GroupRows(fam, n, sided, allowed, forcedSet);

        // The keeper and centre-backs come from the allowed GK and CB roles, like every other position
        var gkRows = Rows(F23IsGk, 1, sided: false);
        var cbRows = Rows(F23IsCb, cbs, sided: false);
        // Positions mode: each position's seats follow the squad's priority order and "at most" limits
        // (Squad.Fill: down the list, skipping roles at their limit, round and round)
        var order = positions ? squad ?? Domain.Roles.Squad.Order() : null;
        bool FollowsSquadOrder(List<string> xi)
        {
            if (order == null) return true;
            foreach (var g in xi.GroupBy(F23Position, StringComparer.OrdinalIgnoreCase))
            {
                var list = order.TryGetValue(g.Key, out var l)
                    ? l.Where(b => allowed.Contains(b.Role)).ToList()
                    : new List<(string Role, int? Max)>();
                if (list.Count == 0) continue;            // roles outside the squad: no order to follow
                var want = Domain.Roles.Squad.Fill(list, g.Count());
                if (want == null) return false;
                if (!want.OrderBy(r => r, StringComparer.OrdinalIgnoreCase)
                        .SequenceEqual(g.OrderBy(r => r, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase))
                    return false;
            }
            return true;
        }

        var dmfRows = Rows(F23IsDmf, dmfs, sided: false);
        var fbRows = Rows(F23IsFullBack, defW, sided: true);
        var midWingRows = Rows(F23IsMidWing, midW, sided: true);
        var midRows = Rows(F23IsMidCentral, midN - midW, sided: false);
        var attWingRows = Rows(F23IsAttWing, attW, sided: true);
        var attRows = Rows(F23IsAttCentral, attN - attW, sided: false);

        var shapes = new List<List<string>>();
        foreach (var gk in gkRows)
        foreach (var cb in cbRows)
        foreach (var fb in fbRows)
        foreach (var dmf in dmfRows)
        foreach (var mw in midWingRows)
        foreach (var mc in midRows)
        foreach (var aw in attWingRows)
        foreach (var ac in attRows)
        {
            var xi = new List<string>(gk);
            xi.AddRange(cb);
            xi.AddRange(fb);
            xi.AddRange(dmf);
            xi.AddRange(mw);
            xi.AddRange(mc);
            xi.AddRange(aw);
            xi.AddRange(ac);
            if (xi.Count != 11) continue;
            if (!forced.All(f => xi.Contains(f, StringComparer.OrdinalIgnoreCase))) continue;
            if (!FollowsSquadOrder(xi)) continue;
            shapes.Add(xi);
            if (shapes.Count >= 400) return shapes;
        }
        return shapes;
    }

    /// <summary>Unordered multisets of size n from pool (small n; allows repeats).</summary>
    static List<List<string>> EnumerateMultiset(string[] pool, int n, int maxDistinct)
    {
        var results = new List<List<string>>();
        if (n <= 0) { results.Add(new List<string>()); return results; }
        void Recurse(int start, List<string> cur)
        {
            if (cur.Count == n)
            {
                results.Add(cur.ToList());
                return;
            }
            for (int i = start; i < pool.Length; i++)
            {
                cur.Add(pool[i]);
                Recurse(i, cur);
                cur.RemoveAt(cur.Count - 1);
            }
        }
        Recurse(0, new List<string>());
        return results;
    }

    double ScoreShapeSequential(List<Player> players, List<string> starterRoles, bool useAllSk)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        double sum = 0;
        foreach (var role in starterRoles)
        {
            double best = 0;
            string? bestName = null;
            foreach (var p in players)
            {
                var bn = PlayerName.BaseName(p.Name);
                if (used.Contains(bn)) continue;
                if (!MatchesShortlistBuildFilters(p, role)) continue;
                var res = GetOrAllocate(p, role);
                double fit = ProgressionEngine.First23RoleFit(p, role, res, useAllSk);
                if (fit > best)
                {
                    best = fit;
                    bestName = bn;
                }
            }
            if (bestName != null) used.Add(bestName);
            sum += best;
        }
        return sum;
    }

    /// <summary>Max-Σ assignment for a fixed list of role seats (one seat each).</summary>
    List<ShortlistEntry> AssignFirst23MaxSum(List<Player> players, List<string> roles, bool useAllSk)
    {
        // Group identical roles into counts
        var counts = roles.GroupBy(r => r, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Role: g.Key, Count: g.Count()))
            .ToArray();
        // Reuse existing First 23 assignment if available via reflection-free path:
        // build ranked pools then greedy gap assignment (same spirit as BuildFirst23ForProfile)
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<ShortlistEntry>();
        // Rank each role pool
        var pools = new Dictionary<string, List<(Player P, ProgressionResult Res, double Fit)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (role, _) in counts)
        {
            pools[role] = players
                .Where(p => MatchesShortlistBuildFilters(p, role))
                .Select(p =>
                {
                    var res = GetOrAllocate(p, role);
                    double fit = ProgressionEngine.First23RoleFit(p, role, res, useAllSk);
                    return (p, res, fit);
                })
                .GroupBy(x => PlayerName.BaseName(x.p.Name))
                .Select(g => g.OrderByDescending(x => x.fit).First())
                .OrderByDescending(x => x.fit)
                .ToList();
        }

        // Gap-style: repeatedly pick seat with largest (best available − 2nd available)
        var remaining = counts.ToDictionary(c => c.Role, c => c.Count, StringComparer.OrdinalIgnoreCase);
        while (remaining.Values.Sum() > 0)
        {
            string? pickRole = null;
            double bestGap = double.NegativeInfinity;
            (Player P, ProgressionResult Res, double Fit)? pick = null;

            foreach (var kv in remaining.Where(x => x.Value > 0))
            {
                var pool = pools[kv.Key].Where(x => !used.Contains(PlayerName.BaseName(x.P.Name))).ToList();
                if (pool.Count == 0) continue;
                double top = pool[0].Fit;
                double second = pool.Count > 1 ? pool[1].Fit : 0;
                double gap = top - second;
                // Prefer higher top when gaps equal
                if (gap > bestGap + 1e-9 || (Math.Abs(gap - bestGap) < 1e-9 && (pick == null || top > pick.Value.Fit)))
                {
                    bestGap = gap;
                    pickRole = kv.Key;
                    pick = pool[0];
                }
            }
            if (pickRole == null || pick == null) break;
            var chosen = pick.Value;
            used.Add(PlayerName.BaseName(chosen.P.Name));
            remaining[pickRole]--;
            entries.Add(new ShortlistEntry
            {
                PlayerId = chosen.P.PlayerId,
                Methodology = pickRole,
                FitScore = chosen.Fit,
            });
        }
        return entries;
    }

    static bool RoleExists(string role) =>
        ProgressionEngine.AllMethodologies.Any(m =>
            string.Equals(m, role, StringComparison.OrdinalIgnoreCase));

    static string SubOf(string role)
    {
        if (role.EndsWith("-Sub", StringComparison.OrdinalIgnoreCase)) return role;
        var sub = role + "-Sub";
        return RoleExists(sub) ? sub : "";
    }

    /// <summary>
    /// The bench, by position (no role names): one sub for each distinct starter role (CF subs may repeat, one
    /// per CF starter), one keeper sub, at least one winger sub, then the Fill roles' subs (at least two CF
    /// subs when the pool has them) up to 12.
    /// </summary>
    public static List<string> BuildAutoBestSubRoles(List<string> starters, HashSet<string> allowed, HashSet<string>? fillRoles = null,
        Func<string, int>? priority = null)
    {
        bool Ok(string r) => allowed.Contains(r);
        bool IsSub(string r) => r.EndsWith("-Sub", StringComparison.OrdinalIgnoreCase);
        bool IsCfSub(string r) => IsSub(r) && F23Position(r) == "CF";
        int Priority(string sub) => priority == null ? 0 : priority(Domain.Roles.RoleRegistry.StarterOf(sub)?.Name ?? sub);

        var subs = new List<string>();
        void AddOnce(string? role)
        {
            if (string.IsNullOrEmpty(role) || !RoleExists(role) || !Ok(role)) return;
            // Non-CF roles: at most one seat
            if (!IsCfSub(role) && subs.Any(s => string.Equals(s, role, StringComparison.OrdinalIgnoreCase)))
                return;
            subs.Add(role);
        }

        // One matching sub per outfield starter, in XI order (back line first)
        foreach (var r in starters.Where(r => !F23IsGk(r)))
            AddOnce(SubOf(r));

        // One keeper on the bench: the starting keeper's own sub, else any keeper sub
        if (!subs.Any(F23IsGk))
        {
            var keeperSub = starters.Where(F23IsGk).Select(SubOf).FirstOrDefault(r => r != "")
                ?? Domain.Roles.RoleRegistry.All.Where(r => r.IsSub && r.Position == "GK").Select(r => r.Name).FirstOrDefault();
            if (keeperSub != null) subs.Insert(0, keeperSub);
        }

        // --- Pad policy ---
        // 1) At least one winger sub: prefer a side not already starting a winger
        if (!subs.Any(F23IsAttWing))
        {
            bool xiHasL = starters.Any(r => F23IsAttWing(r) && F23IsLeft(r));
            bool xiHasR = starters.Any(r => F23IsAttWing(r) && !F23IsLeft(r));
            var wingPad = allowed
                .Where(r => IsSub(r) && F23IsAttWing(r) && RoleExists(r))
                .OrderBy(r => F23IsLeft(r) ? (xiHasL ? 1 : 0) : (xiHasR ? 1 : 0))
                .ThenBy(Priority)
                .ThenBy(r => F23IsLeft(r) ? 0 : 1)
                .ThenBy(r => r, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            AddOnce(wingPad);
        }

        // 2) Pad pool from Fill checkboxes (default CF*). Prefer -Sub forms.
        fillRoles ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var padPool = new List<string>();
        foreach (var role in fillRoles)
        {
            if (string.IsNullOrWhiteSpace(role)) continue;
            var sub = role.EndsWith("-Sub", StringComparison.OrdinalIgnoreCase) ? role : role + "-Sub";
            if (RoleExists(sub)) padPool.Add(sub);
            else if (RoleExists(role)) padPool.Add(role);
        }
        // Squad mode: spare bench seats go to the higher-priority roles' subs first
        if (priority != null)
            padPool = padPool
                .OrderBy(r => Array.IndexOf(Domain.Roles.RoleRegistry.KnownPositions, F23Position(r)))
                .ThenBy(r => priority(Domain.Roles.RoleRegistry.StarterOf(r)?.Name ?? r))
                .ThenBy(r => r, StringComparer.OrdinalIgnoreCase)
                .ToList();
        // Fallback when nothing is ticked Fill: the allowed CF subs, else any CF sub
        if (padPool.Count == 0)
            padPool = allowed.Where(r => IsCfSub(r) && RoleExists(r))
                .OrderBy(Priority).ThenBy(r => r, StringComparer.OrdinalIgnoreCase).ToList();
        if (padPool.Count == 0)
            padPool = Domain.Roles.RoleRegistry.All.Where(r => r.IsSub && r.Position == "CF").Select(r => r.Name).ToList();

        // Prefer at least two CF-*-Sub when available in pool
        int cfCount = subs.Count(IsCfSub);
        int cfIdx = 0;
        var cfInPool = padPool.Where(IsCfSub).ToList();
        while (cfCount < 2 && cfInPool.Count > 0 && subs.Count < 12)
        {
            subs.Add(cfInPool[cfIdx % cfInPool.Count]);
            cfIdx++;
            cfCount++;
        }

        // 3) Remaining seats from fill pool (cycles)
        int guard = 0;
        int i = 0;
        while (subs.Count < 12 && padPool.Count > 0 && guard++ < 24)
        {
            subs.Add(padPool[i % padPool.Count]);
            i++;
        }

        while (subs.Count > 12) subs.RemoveAt(subs.Count - 1);
        return subs;
    }

    /// <summary>In-match value of a stat on a card's trained build (manager boost and booster included).</summary>
    static int InMatchStat(ProgressionResult r, string attr) =>
        ProgressionEngine.InMatchValue(r.Trained, attr, r.Trained.GetAttr(attr));

    /// <summary>
    /// Bench rules (First 23 editor, saved per profile; default = fast subs for CF-Pace and the Cut / Inside
    /// wingers). For each rule in order and each of its roles: among the cards within the rule's Fit window
    /// of the best card for that role, sorted by the total of the rule's stats (in-match, from the role's
    /// trained build), the highest go to the bench seats first ("Sub") or the starting seats first
    /// ("Starter"), then the next ones fill the other seats. A role handled by an earlier rule is skipped.
    /// One card per player (base name) is kept. Squad selection only: builds and scores are untouched.
    /// </summary>
    List<ShortlistEntry> ApplyBenchRules(
        List<Player> players,
        List<ShortlistEntry> starters,
        List<ShortlistEntry> subs,
        bool useAllSk,
        IReadOnlyList<First23SlotsStore.BenchRuleDto> rules)
    {
        var resultStarters = starters.ToList();
        var resultSubs = subs.ToList();
        var byId = players.ToDictionary(p => p.PlayerId, StringComparer.OrdinalIgnoreCase);
        string BaseOf(string id) => byId.TryGetValue(id, out var pl) ? PlayerName.BaseName(pl.Name) : id;
        var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rule in rules)
        {
            if (!rule.Enabled || rule.Roles.Count == 0 || rule.Stats.Count == 0) continue;
            bool bestToBench = !string.Equals(rule.BestTo, "Starter", StringComparison.OrdinalIgnoreCase);
            double window = Math.Max(0, rule.FitWindow);
            string ruleName = string.IsNullOrWhiteSpace(rule.Name) ? "Bench rule" : rule.Name.Trim();
            string statsLabel = string.Join("+", rule.Stats.Select(BenchRuleViewModel.StatLabel));

            foreach (var role in rule.Roles)
            {
                var fam = role.EndsWith("-Sub", StringComparison.OrdinalIgnoreCase) ? role[..^4] : role;
                if (!RoleExists(fam) || !done.Add(fam)) continue;
                string subRole = SubOf(fam);

                var starterSeats = resultStarters.Select((e, i) => (e, i))
                    .Where(x => string.Equals(x.e.Methodology, fam, StringComparison.OrdinalIgnoreCase)).ToList();
                var subSeats = subRole.Length == 0 ? new List<(ShortlistEntry e, int i)>()
                    : resultSubs.Select((e, i) => (e, i))
                        .Where(x => string.Equals(x.e.Methodology, subRole, StringComparison.OrdinalIgnoreCase)).ToList();
                if (starterSeats.Count + subSeats.Count == 0) continue;

                // Cards (and other versions of the same player) seated in other roles stay where they are
                var others = resultStarters.Concat(resultSubs)
                    .Where(e => !string.Equals(e.Methodology, fam, StringComparison.OrdinalIgnoreCase)
                             && !string.Equals(e.Methodology, subRole, StringComparison.OrdinalIgnoreCase))
                    .Select(e => e.PlayerId).ToList();
                var blockedIds = new HashSet<string>(others, StringComparer.OrdinalIgnoreCase);
                var blockedNames = new HashSet<string>(others.Select(BaseOf), StringComparer.OrdinalIgnoreCase);

                var candidates = new List<(Player P, double FitStarter, double FitSub, int Total)>();
                foreach (var p in players)
                {
                    if (blockedIds.Contains(p.PlayerId) || blockedNames.Contains(PlayerName.BaseName(p.Name))) continue;
                    if (!MatchesShortlistBuildFilters(p, fam) && (subRole.Length == 0 || !MatchesShortlistBuildFilters(p, subRole)))
                        continue;
                    var resS = GetOrAllocate(p, fam);
                    var resU = subRole.Length > 0 ? GetOrAllocate(p, subRole) : resS;
                    double fitS = ProgressionEngine.First23RoleFit(p, fam, resS, useAllSk);
                    double fitU = subRole.Length > 0 ? ProgressionEngine.First23RoleFit(p, subRole, resU, useAllSk) : fitS;
                    if (Math.Max(fitS, fitU) <= 0) continue;
                    int total = rule.Stats.Sum(a => InMatchStat(resS, a));
                    candidates.Add((p, fitS, fitU, total));
                }
                if (candidates.Count == 0) continue;

                double topFit = candidates.Max(c => Math.Max(c.FitStarter, c.FitSub));
                var band = candidates
                    .Where(c => Math.Max(c.FitStarter, c.FitSub) >= topFit - window)
                    .OrderByDescending(c => c.Total)
                    .ThenByDescending(c => Math.Max(c.FitStarter, c.FitSub))
                    .ToList();

                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int idx = 0;
                (Player P, double FitStarter, double FitSub, int Total)? Next()
                {
                    while (idx < band.Count)
                    {
                        var c = band[idx++];
                        if (usedNames.Add(PlayerName.BaseName(c.P.Name))) return c;
                    }
                    return null;
                }
                void FillBench(string order)
                {
                    foreach (var (_, i) in subSeats)
                    {
                        if (Next() is not { } c) break;
                        resultSubs[i] = new ShortlistEntry
                        {
                            PlayerId = c.P.PlayerId, Methodology = subRole, FitScore = c.FitSub,
                            SelectionReason = $"{ruleName}: {order} {statsLabel} {c.Total} → bench (Fit {c.FitSub:0.00})",
                        };
                    }
                }
                void FillXi(string order)
                {
                    foreach (var (_, i) in starterSeats)
                    {
                        if (Next() is not { } c) break;
                        resultStarters[i] = new ShortlistEntry
                        {
                            PlayerId = c.P.PlayerId, Methodology = fam, FitScore = c.FitStarter,
                            SelectionReason = $"{ruleName}: {order} {statsLabel} {c.Total} → First XI (Fit {c.FitStarter:0.00})",
                        };
                    }
                }
                if (bestToBench) { FillBench("highest"); FillXi("next"); }
                else { FillXi("highest"); FillBench("next"); }
            }
        }

        return resultStarters.Concat(resultSubs).ToList();
    }

    /// <summary>Place starter roles on the pitch grid for the Auto best profile (display only).</summary>
    public static List<First23SlotsStore.FormationCellDto> BuildAutoBestFormationSnapshot(
        List<string> starters, List<string> subs)
    {
        // Default 5×5 template coordinates
        var cells = new List<First23SlotsStore.FormationCellDto>();
        for (int r = 0; r < 5; r++)
        for (int c = 0; c < 5; c++)
            cells.Add(new First23SlotsStore.FormationCellDto
            {
                Row = r, Col = c, IsActive = true, Position = "", Include = false,
                IncludeSub = false, SubPosition = ""
            });

        void SetCell(int r, int c, string pos, bool include = true)
        {
            var cell = cells.First(x => x.Row == r && x.Col == c);
            cell.Position = pos;
            cell.Include = include;
            cell.SubPosition = pos.EndsWith("-Sub", StringComparison.OrdinalIgnoreCase)
                ? pos
                : pos + "-Sub";
        }

        // Rough placement by each role's position (any role name works)
        void Line(IEnumerable<string> roles, int row, int[] cols)
        {
            int i = 0;
            foreach (var r in roles)
            {
                if (i >= cols.Length) break;
                SetCell(row, cols[i++], r);
            }
        }
        Line(starters.Where(F23IsGk), 4, new[] { 2 });
        Line(starters.Where(r => F23Position(r) == "LB"), 3, new[] { 0 });
        Line(starters.Where(r => F23Position(r) == "RB"), 3, new[] { 4 });
        Line(starters.Where(F23IsCb), 3, new[] { 1, 2, 3 });
        Line(starters.Where(r => F23Position(r) == "LMF"), 2, new[] { 0 });
        Line(starters.Where(r => F23Position(r) == "RMF"), 2, new[] { 4 });
        Line(starters.Where(F23IsDmf), 2, new[] { 1, 2, 3 });
        Line(starters.Where(r => F23Position(r) is "CMF" or "AMF" or "SS"), 1, new[] { 1, 2, 3 });
        Line(starters.Where(r => F23Position(r) == "LWF"), 0, new[] { 0 });
        Line(starters.Where(r => F23Position(r) == "RWF"), 0, new[] { 4 });
        Line(starters.Where(r => F23Position(r) == "CF"), 0, new[] { 2, 1, 3 });

        // Mark subs on cells that match parent role
        foreach (var sub in subs)
        {
            var parent = sub.EndsWith("-Sub", StringComparison.OrdinalIgnoreCase)
                ? sub[..^4]
                : sub;
            var cell = cells.FirstOrDefault(c =>
                c.Include && string.Equals(c.Position, parent, StringComparison.OrdinalIgnoreCase)
                && !c.IncludeSub);
            if (cell != null)
            {
                cell.IncludeSub = true;
                cell.SubPosition = sub;
            }
        }
        return cells;
    }

    /// <summary>Fill Overview XI/Subs lists from the last built First23 entries (numbered).</summary>
    void PopulatePreviewFromFirst23Entries() => PopulatePreviewFromEntries(_settings.First23);

    /// <summary>Fill the team sheet (XI then subs, GK → DEF → MID → ATT) from built seats.</summary>
    void PopulatePreviewFromEntries(IReadOnlyCollection<ShortlistEntry> entries)
    {
        First23PreviewSeats.Clear();
        First23PreviewStarters.Clear();
        First23PreviewSubs.Clear();
        double totalAll = 0, totalXi = 0;
        int xiNo = 0, subNo = 0;
        // XI first, then subs; within each block GK → DEF → MID → ATT
        static int FamOrder(string role)
        {
            return RoleFamilyOf(role) switch
            {
                "GK" => 0,
                "DEF" => 1,
                "MID" => 2,
                "ATT" => 3,
                _ => 4
            };
        }
        // CF* always last among XI (and among ATT): seat 11 / 10… depending on CF count
        static int CfLastOrder(string role)
        {
            return F23Position(role) == "CF" ? 1 : 0;
        }
        var ordered = entries
            .Select(e => (E: e, IsSub: ProgressionEngine.IsSubMethodology(e.Methodology)))
            .OrderBy(x => x.IsSub ? 1 : 0)
            .ThenBy(x => FamOrder(x.E.Methodology))
            .ThenBy(x => x.IsSub ? 0 : CfLastOrder(x.E.Methodology))
            .ThenBy(x => x.E.Methodology, StringComparer.OrdinalIgnoreCase)
            .ToList();
        foreach (var (e, isSub) in ordered)
        {
            var p = _allPlayers.FirstOrDefault(x =>
                string.Equals(x.PlayerId, e.PlayerId, StringComparison.OrdinalIgnoreCase));
            string name = p?.Name ?? e.PlayerId;
            int no = isSub ? ++subNo : ++xiNo;
            var seat = new First23PreviewSeat
            {
                SeatNo = no,
                Role = e.Methodology,
                PlayerId = e.PlayerId,
                PlayerName = name,
                Fit = e.FitScore,
                IsSub = isSub,
            };
            First23PreviewSeats.Add(seat);
            if (isSub) First23PreviewSubs.Add(seat);
            else
            {
                First23PreviewStarters.Add(seat);
                totalXi += e.FitScore;
            }
            totalAll += e.FitScore;
        }
        // Primary total is starting-11 only Fit_AfterScore sum
        First23EditorTotalFit = Math.Round(totalXi, 2);
        First23EditorStatus =
            $"XI Σ Fit {First23EditorTotalFit:0.00} · full squad {totalAll:0.00} · {entries.Count} seats (XI {xiNo} · Subs {subNo}).";
    }

    /// <summary>
    /// Preview = build the team sheet from the current boxes without saving. (Never from stale saved
    /// slot counts: if the boxes can't make an XI the sheet is cleared and the reason shown.)
    /// </summary>
    [RelayCommand]
    private async Task RefreshFirst23EditorPreviewAsync()
    {
        if (!IsFirst23EditorOpen || _allPlayers.Count == 0) return;
        int version = ++_boxPreviewVersion;
        try
        {
            await RunBoxBuildAsync(save: false, previewVersion: version);
        }
        catch (Exception ex)
        {
            First23EditorStatus = "Preview failed: " + ex.Message;
            Log(First23EditorStatus);
        }
    }

    int _boxPreviewVersion;
    partial void OnSelectedFirst23PreviewSeatChanged(First23PreviewSeat? value)
    {
        if (value == null || string.IsNullOrEmpty(value.PlayerId) || _allPlayers.Count == 0) return;
        var p = _allPlayers.FirstOrDefault(x =>
            string.Equals(x.PlayerId, value.PlayerId, StringComparison.OrdinalIgnoreCase));
        if (p == null) return;
        var res = GetOrAllocate(p, value.Role);
        SelectedRow = new PlayerRow
        {
            Player = p,
            Methodology = value.Role,
            Result = res,
            FitScore = ProgressionEngine.First23RoleFit(p, value.Role, res, RankUsingAllSkills),
        };
        HasSelection = true;
        OnPropertyChanged(nameof(HasSelectedPlayer));
        OnPropertyChanged(nameof(ShowPlayerOverviewCard));
        OnPropertyChanged(nameof(ShowOverviewEmptyState));
    }

    public ObservableCollection<ColumnChoice> ColumnChoices { get; } = new();

    public static readonly (string Key, string Header)[] AllGridColumns =
    {
        ("Name", "Name"), ("Role", "Role"), ("Rank", "#"), ("Gap", "Δ#1"), ("Aff", "Aff"),
        ("After", "After"), ("AllSk", "AllSk"), ("Fit", "Fit"), ("FitSk", "FitSk"), ("Spark", "Spark"), ("Gain", "Gain"), ("Def", "Def"),
        ("Pts", "Pts"), ("Pos", "Pos"), ("RSk", "RSk"), ("RSkW", "RSkW"),
        ("Style", "Style"), ("Nation", "Nation"), ("League", "League"), ("Team", "Team"), ("H", "H")
    };

    // --- bound filters / view state ---
    [ObservableProperty] private string _selectedMethodology = "Shortlist";
    [ObservableProperty] private bool _includeTrainable = true;
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private string _playstyleFilter = "";

    /// <summary>First-stage meta filter: which column to filter on (empty = off).</summary>
    [ObservableProperty] private string _metaFilterField = MetaFilterAll;
    /// <summary>Second-stage: exact value from the loaded CSV for the selected field.</summary>
    [ObservableProperty] private string _metaFilterValue = MetaFilterAll;
    /// <summary>Distinct values for the selected meta field (starts with blank = All).</summary>
    public ObservableCollection<string> MetaFilterValues { get; } = new();

    /// <summary>Fixed list of filterable metadata columns for the cascade dropdown.</summary>
    public const string MetaFilterAll = "(All)";

    public IReadOnlyList<string> MetaFilterFields { get; } = new[]
    {
        MetaFilterAll,
        "Playstyle",   // both playstyle + playstyle_d values
        "Nationality",
        "League",
        "Team",
        "Strong Foot",
    };

    [ObservableProperty] private PlayerRow? _selectedRow;
    [ObservableProperty] private PlayerRow? _compareRow;
    [ObservableProperty] private string _statusSummary = "";
    [ObservableProperty] private string _statusCounts = "";
    [ObservableProperty] private string _statusPillPlayers = "";
    [ObservableProperty] private string _statusPillShown = "";
    [ObservableProperty] private string _statusPillShortlist = "";
    [ObservableProperty] private string _statusPillShortlistVisible = "";
    /// <summary>When true (default), chip filters hide shortlist rows without removing entries.</summary>
    [ObservableProperty] private bool _filterShortlistSoft = true;

    /// <summary>Editable training levels for Overview +/- then Calculate.</summary>
    public ObservableCollection<CategoryLevelItem> SelectedCategoryLevels { get; } = new();
    public ObservableCollection<BoosterRankItem> BoosterRankings { get; } = new();
    public ObservableCollection<BoosterRankItem> BoosterPairRankings { get; } = new();
    public bool HasBoosterRankings => BoosterRankings.Count > 0;
    public bool HasBoosterPairRankings => BoosterPairRankings.Count > 0;
    public string TopBoosterSummary =>
        BoosterRankings.Count == 0 ? "" : $"Best single Fit: {BoosterRankings[0].Name} ({BoosterRankings[0].ScoreLabel})";
    public string TopBoosterPairSummary =>
        BoosterPairRankings.Count == 0 ? "" : $"Best pair Fit: {BoosterPairRankings[0].Name} ({BoosterPairRankings[0].ScoreLabel})";


    [ObservableProperty] private string _statusPillNew = "";
    [ObservableProperty] private string _statusPillFirst23Xi = "";
    [ObservableProperty] private string _statusPillFirst23Subs = "";
    [ObservableProperty] private string _statusPillFirst23Total = "";
    [ObservableProperty] private bool _showFirst23FitPills;
    [ObservableProperty] private string _statusTimestamp = "";
    [ObservableProperty] private bool _hasSelection;
    [ObservableProperty] private string _emptyStateText = "";
    [ObservableProperty] private bool _showEmptyState;
    // Filter pills each INCLUDE a group and can be combined freely (see PassesAffinityFilter / MatchesChipFilters).
    // Affinity: a role only ever lists Natural or Trainable cards, so two pills cover every case.
    [ObservableProperty] private bool _filterNaturalOnly = true;
    [ObservableProperty] private bool _filterTrainableOnly;
    [ObservableProperty] private bool _filterNewOnly;
    [ObservableProperty] private bool _filterNotNew;
    [ObservableProperty] private bool _filterHasPoints;
    [ObservableProperty] private bool _filterNoPoints;
    [ObservableProperty] private string _themeVariant = "Default";
    [ObservableProperty] private string _density = "Compact";
    /// <summary>Manager boost (+N at ≥83). Wired to ProgressionEngine.ManagerBoost.</summary>
    [ObservableProperty] private int _managerBoost = 3;
    [ObservableProperty] private string _toastMessage = "";
    [ObservableProperty] private bool _toastVisible;
    [ObservableProperty] private double _toastOpacity;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BuildBlockedTip))]
    [NotifyPropertyChangedFor(nameof(AutoBestTip))]
    [NotifyCanExecuteChangedFor(nameof(SaveFirst23EditorCommand))]
    [NotifyCanExecuteChangedFor(nameof(BuildAutoBestFirst23Command))]
    [NotifyCanExecuteChangedFor(nameof(BuildFirst23Command))]
    [NotifyCanExecuteChangedFor(nameof(ExportThreatCheckCommand))]
    private bool _isBusy;

    /// <summary>
    /// A change arrived while a build was running (filters, player file, roles, manager boost, scoring, or
    /// Build all clicked again). One more full rebuild runs when the current one finishes.
    /// </summary>
    [ObservableProperty] private bool _rebuildQueued;

    /// <summary>Actions that would clash with a running build (they write First 23 profiles) wait for it.</summary>
    bool CanStartBuild() => !IsBusy;

    /// <summary>Tooltip for build actions greyed out while a build runs; null (no tooltip) when idle.</summary>
    public string? BuildBlockedTip => IsBusy ? "Wait for the current build to finish (see the blue bar above the list)" : null;

    /// <summary>Auto Best tooltip: what it does, or why it's greyed out while a build runs.</summary>
    public string AutoBestTip => BuildBlockedTip
        ?? "Build and save the best First 23 the boxes allow: exact DEF / MID / ATT and 'of which' counts, Allow pools, XI ticks; then 12 subs (Fill pads the bench)";

    /// <summary>Remember that a full rebuild is needed once the running build finishes (never silently skip it).</summary>
    void RequestRebuildWhenIdle(string reason)
    {
        if (!RebuildQueued) Log($"{reason} while a build is running — rebuilding again when it finishes.");
        RebuildQueued = true;
    }
    [ObservableProperty] private string _busyMessage = "";
    /// <summary>Sorted column; "" = no sort (the view's natural order).</summary>
    [ObservableProperty] private string _lastSortColumn = "";
    [ObservableProperty] private bool _lastSortAscending;
    [ObservableProperty] private bool _showHelpOverlay;
    [ObservableProperty] private bool _showColumnChooser;
    /// <summary>
    /// When true, Fit and role ranks use ScoreAfterAllSkills (as if all required skills owned).
    /// When false (default), use real ScoreAfter.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RankIsAfter))]
    [NotifyPropertyChangedFor(nameof(RankIsAllSk))]
    private bool _rankUsingAllSkills;

    /// <summary>Toolbar "Rank by" segment: After (actual skills).</summary>
    public bool RankIsAfter => !RankUsingAllSkills;
    /// <summary>Toolbar "Rank by" segment: AllSk (all required skills assumed).</summary>
    public bool RankIsAllSk => RankUsingAllSkills;

    /// <summary>Toolbar "Rank by" segment: "After" or "AllSk".</summary>
    [RelayCommand]
    private void SetRankBasis(string? basis) =>
        RankUsingAllSkills = string.Equals(basis, "AllSk", StringComparison.OrdinalIgnoreCase);

    /// <summary>Toolbar "Score" segment: Curve on (default) or Legacy.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScoringIsLegacy))]
    private bool _scoringIsCurve = true;
    public bool ScoringIsLegacy => !ScoringIsCurve;
    bool _restoringScoring;

    /// <summary>Toolbar "Score" segment: "Legacy" or "Curve".</summary>
    [RelayCommand]
    private void SetScoringModel(string? model)
    {
        _settings.ScoringModelChosen = true;
        ScoringIsCurve = string.Equals(model, "Curve", StringComparison.OrdinalIgnoreCase);
        _settings.ScoringModel = ScoringIsCurve ? "Curve" : "Legacy";
        _settings.Save();
    }

    partial void OnScoringIsCurveChanged(bool value)
    {
        ProgressionEngine.Scoring = value ? ScoringModel.Curve : ScoringModel.Legacy;
        if (_restoringScoring) return;
        _settings.ScoringModel = value ? "Curve" : "Legacy";
        _settings.Save();
        _cache.Clear();
        InvalidateRoleRanks();
        if (IsBusy) RequestRebuildWhenIdle("Scoring model changed");
        if (_allPlayers.Count > 0)
        {
            Log($"Scoring model: {(value ? "Curve (prototype)" : "Legacy")}. Reallocating…");
            ShowToast(value ? "Scoring: Curve (prototype)" : "Scoring: Legacy");
            RefreshGrid();
            RebuildBoosterRankings();
        }
    }

    /// <summary>True while a compare (B) card is pinned.</summary>
    public bool HasCompareRow => CompareRow != null;

    partial void OnRankUsingAllSkillsChanged(bool value)
    {
        InvalidateRoleRanks();
        RefreshGrid();
        Log(value
            ? "Ranking mode: Fit + ranks use AllSk (assume all required skills)."
            : "Ranking mode: Fit + ranks use After (actual skills).");
        ShowToast(value ? "Ranks: AllSk mode" : "Ranks: After mode");
            RebuildBoosterRankings();
    }

    public string DetailText
    {
        get
        {
            if (SelectedRow?.Result == null) return "Select a player.";
            var r = SelectedRow.Result;
            var sb = new StringBuilder();
            sb.AppendLine($"{r.Original.Name}  |  {r.Methodology}  |  Pts: {r.Original.ProgressionPoints}");
            sb.AppendLine($"Before: {r.ScoreBefore:F2}   After: {r.ScoreAfter:F2}   Gain: {r.Gain:F2}   Gain/pt: {r.GainPerPoint:F4}");
            sb.AppendLine($"Deficit before: {r.DeficitBefore:F1}   after: {r.Deficit:F1}   Used: {r.PointsUsed}  Left: {r.PointsRemaining}");
            if (r.IsSubBuild)
                sb.AppendLine($"Stamina soft-cap: {r.StaminaSoftCap}  (final stamina={r.Trained.GetAttr("stamina")})");
            sb.AppendLine("--- Levels (all categories) ---");
            foreach (var cat in ProgressionEngine.CategoryDisplayOrder)
            {
                int lv = r.LevelsGained.TryGetValue(cat, out var v) ? v : 0;
                sb.AppendLine($"  {cat}: {lv}");
            }
            sb.AppendLine("--- Key attrs (after) ---");
            foreach (var attr in new[]
                     {
                         "finishing", "acceleration", "speed", "dribbling", "tight_possession",
                         "low_pass", "stamina", "def_awareness", "tackling", "physical_contact", "jumping",
                         "gk_reflexes", "gk_reach", "heading", "kicking_power", "balance", "att_awareness"
                     })
            {
                int a = r.Original.GetAttr(attr);
                int b = r.Trained.GetAttr(attr);
                if (a != b || a > 70)
                    sb.AppendLine($"  {attr}: {a} → {b}");
            }
            return sb.ToString();
        }
    }

    public IReadOnlyList<AllocationDetailItem> SelectedAllocationDetails
    {
        get
        {
            if (SelectedRow?.Result == null)
                return new[] { new AllocationDetailItem { Label = "Select a player.", IsHeader = true } };

            var r = SelectedRow.Result;
            var items = new List<AllocationDetailItem>
            {
                new() { Label = r.Original.Name, Value = r.Methodology, IsHeader = false },
                new() { Label = "Points", Value = r.Original.ProgressionPoints.ToString() },
                new() { Label = "Before", Value = r.ScoreBefore.ToString("F2") },
                new() { Label = "After", Value = r.ScoreAfter.ToString("F2") },
                new() { Label = "Gain", Value = r.Gain.ToString("F2") },
                new() { Label = "Gain / pt", Value = r.GainPerPoint.ToString("F4") },
                new() { Label = "Deficit", Value = $"{r.DeficitBefore:F1} → {r.Deficit:F1}" },
                new() { Label = "Used / left", Value = $"{r.PointsUsed} / {r.PointsRemaining}" },
            };
            if (r.IsSubBuild)
                items.Add(new AllocationDetailItem
                {
                    Label = "Stamina cap",
                    Value = $"{r.StaminaSoftCap} (final {r.Trained.GetAttr("stamina")})"
                });

            items.Add(new AllocationDetailItem { Label = "Levels", IsHeader = true });
            foreach (var cat in ProgressionEngine.CategoryDisplayOrder)
            {
                int lv = r.LevelsGained.TryGetValue(cat, out var v) ? v : 0;
                items.Add(new AllocationDetailItem { Label = cat, Value = lv.ToString() });
            }

            items.Add(new AllocationDetailItem { Label = "Key attrs", IsHeader = true });
            foreach (var attr in new[]
                     {
                         "finishing", "acceleration", "speed", "dribbling", "tight_possession",
                         "low_pass", "stamina", "def_awareness", "tackling", "physical_contact", "jumping",
                         "gk_reflexes", "gk_reach", "heading", "kicking_power", "balance", "att_awareness"
                     })
            {
                int a = r.Original.GetAttr(attr);
                int b = r.Trained.GetAttr(attr);
                if (a != b || a > 70)
                    items.Add(new AllocationDetailItem { Label = attr.Replace('_', ' '), Value = $"{a} → {b}" });
            }
            return items;
        }
    }

    public bool HasSelectedPlayer => SelectedRow != null;
    /// <summary>Player scorecard — hidden while First 23 editor owns the Overview tab.</summary>
    public bool ShowPlayerOverviewCard => !IsFirst23EditorOpen && SelectedRow != null;
    public bool ShowOverviewEmptyState => !IsFirst23EditorOpen && SelectedRow == null;


    public double SelectedScoreBefore => SelectedRow?.ScoreBefore ?? 0;
    public double SelectedScoreAfter => SelectedRow?.ScoreAfter ?? 0;
    public double SelectedGainValue => SelectedRow?.Gain ?? 0;
    public int SelectedPtsUsed => SelectedRow?.Result?.PointsUsed ?? 0;
    public int SelectedPtsLeft => SelectedRow?.Result?.PointsRemaining ?? 0;
    public string SelectedPtsStrip =>
        SelectedRow?.Result == null ? "—" : $"{SelectedPtsUsed} / {SelectedPtsLeft}";

    public IReadOnlyList<ThresholdBandStatus> SelectedThresholdBands
    {
        get
        {
            if (SelectedRow?.Result == null)
                return Array.Empty<ThresholdBandStatus>();
            var trained = SelectedRow.Result.Trained;
            var meth = SelectedRow.Methodology;
            var list = new List<ThresholdBandStatus>();
            var player = SelectedRow.Player;
            foreach (var band in new[] { "S", "A", "B" })
            {
                var floors = ProgressionEngine.GetEffectivePriorityFloors(player, meth, band);
                int total = floors.Count;
                int met = floors.Count(kv => trained.GetAttr(kv.Key) >= kv.Value);
                list.Add(new ThresholdBandStatus { Band = band, Met = met, Total = total });
            }
            return list;
        }
    }

    public IReadOnlyList<KeyStatItem> SelectedKeyStatsS =>
        InspectorKeyStatBand is "All" or "S"
            ? SelectedKeyStats.Where(k => k.Band == "S").ToList()
            : Array.Empty<KeyStatItem>();
    public IReadOnlyList<KeyStatItem> SelectedKeyStatsA =>
        InspectorKeyStatBand is "All" or "A"
            ? SelectedKeyStats.Where(k => k.Band == "A").ToList()
            : Array.Empty<KeyStatItem>();
    public IReadOnlyList<KeyStatItem> SelectedKeyStatsB =>
        InspectorKeyStatBand is "All" or "B"
            ? SelectedKeyStats.Where(k => k.Band == "B").ToList()
            : Array.Empty<KeyStatItem>();
    public IReadOnlyList<KeyStatItem> SelectedKeyStatsOther =>
        InspectorKeyStatBand is "All" or "Other"
            ? SelectedKeyStats.Where(k => k.Band is not ("S" or "A" or "B")).ToList()
            : Array.Empty<KeyStatItem>();

    public bool KeyStatBandIsAll => InspectorKeyStatBand == "All";
    public bool KeyStatBandIsS => InspectorKeyStatBand == "S";
    public bool KeyStatBandIsA => InspectorKeyStatBand == "A";
    public bool KeyStatBandIsB => InspectorKeyStatBand == "B";

    public bool SelectedHasKeyStatsS => SelectedKeyStatsS.Count > 0;
    public bool SelectedHasKeyStatsA => SelectedKeyStatsA.Count > 0;
    public bool SelectedHasKeyStatsB => SelectedKeyStatsB.Count > 0;
    public bool SelectedHasKeyStatsOther => SelectedKeyStatsOther.Count > 0;

    [ObservableProperty] private bool _allocationExpanded;
    [ObservableProperty] private bool _otherDiffExpanded;

    [RelayCommand]
    private void ToggleAllocationExpanded() => AllocationExpanded = !AllocationExpanded;

    [RelayCommand]
    private void ToggleOtherDiffExpanded() => OtherDiffExpanded = !OtherDiffExpanded;

    partial void OnOtherDiffExpandedChanged(bool value) =>
        OnPropertyChanged(nameof(OtherDiffHeader));

    
    public string SelectedName => SelectedRow?.Player.Name ?? "—";
    public IReadOnlyList<KeyStatItem> SelectedKeyStats
    {
        get
        {
            var all = SelectedRow?.KeyStatItems ?? Array.Empty<KeyStatItem>();
            if (string.IsNullOrWhiteSpace(InspectorStatSearch))
                return all is KeyStatItem[] arr ? arr : all.ToList();
            var q = InspectorStatSearch.Trim();
            return all.Where(k =>
                    (k.Label?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (k.ValueText?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (k.Band?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }
    }
    /// <summary>All | Gaps | Owned — filter for unified Skills panel.</summary>
    [ObservableProperty] private string _skillPanelFilter = "All";

    /// <summary>Local search in the Skills inspector (name/reason contains).</summary>
    [ObservableProperty] private string _inspectorSkillSearch = "";

    /// <summary>Overview key-stat band filter: All | S | A | B.</summary>
    [ObservableProperty] private string _inspectorKeyStatBand = "All";

    /// <summary>Local search in Overview key stats.</summary>
    [ObservableProperty] private string _inspectorStatSearch = "";

    static bool MatchesInspectorSkillSearch(SkillPanelItem i, string? q)
    {
        if (string.IsNullOrWhiteSpace(q)) return true;
        q = q.Trim();
        return (i.Name?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
            || (i.Display?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
            || (i.Reason?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
            || (i.Kind?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    public IReadOnlyList<SkillPanelItem> SelectedSkillPanelItems
    {
        get
        {
            var all = SelectedRow?.SkillPanelItems ?? Array.Empty<SkillPanelItem>();
            IEnumerable<SkillPanelItem> q = all;
            if (SkillPanelFilter == "Gaps")
                q = all.Where(i => !i.IsOwned);
            else if (SkillPanelFilter == "Owned")
                q = all.Where(i => i.IsOwned);
            q = q.Where(i => MatchesInspectorSkillSearch(i, InspectorSkillSearch));

            var list = q.ToList();
            // Cap owned pills: keep all gaps, then top 12 owned by rank priority
            var gaps = list.Where(i => !i.IsOwned).ToList();
            var owned = list.Where(i => i.IsOwned)
                .OrderBy(i => i.IsTop3Owned ? 0 : i.IsRelevantOwned ? 1 : 2)
                .ThenBy(i => i.Rank == 0 ? 999 : i.Rank)
                .ThenBy(i => i.Name)
                .ToList();
            const int ownedCap = 12;
            var shownOwned = owned.Take(ownedCap).ToList();
            int hidden = Math.Max(0, owned.Count - ownedCap);
            var result = new List<SkillPanelItem>();
            result.AddRange(gaps);
            result.AddRange(shownOwned);
            if (hidden > 0 && SkillPanelFilter != "Gaps")
            {
                result.Add(new SkillPanelItem
                {
                    Name = $"+{hidden} more",
                    Kind = "Owned",
                    Rank = 0,
                    Reason = $"{hidden} additional owned skills hidden"
                });
            }
            return result;
        }
    }

    /// <summary>Required role skills the player is missing (red).</summary>
    public IReadOnlyList<SkillPanelItem> SelectedRequiredMissingItems
    {
        get
        {
            var all = SelectedRow?.SkillPanelItems ?? Array.Empty<SkillPanelItem>();
            return all.Where(i => i.IsMissingCore)
                .Where(i => MatchesInspectorSkillSearch(i, InspectorSkillSearch))
                .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    /// <summary>Required role skills the player owns (green).</summary>
    public IReadOnlyList<SkillPanelItem> SelectedRequiredOwnedItems
    {
        get
        {
            var all = SelectedRow?.SkillPanelItems ?? Array.Empty<SkillPanelItem>();
            return all.Where(i => i.IsRequiredOwned)
                .Where(i => MatchesInspectorSkillSearch(i, InspectorSkillSearch))
                .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    /// <summary>Combo / tactical gaps (amber / violet).</summary>
    public IReadOnlyList<SkillPanelItem> SelectedGapOtherItems
    {
        get
        {
            var all = SelectedRow?.SkillPanelItems ?? Array.Empty<SkillPanelItem>();
            return all.Where(i => i.IsMissingCombo || i.IsMissingTactical)
                .Where(i => MatchesInspectorSkillSearch(i, InspectorSkillSearch))
                .OrderBy(i => i.IsMissingCombo ? 0 : 1)
                .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    /// <summary>Other skills on the card (blue) — not matrix-required.</summary>
    public IReadOnlyList<SkillPanelItem> SelectedOwnedOtherItems
    {
        get
        {
            var all = SelectedRow?.SkillPanelItems ?? Array.Empty<SkillPanelItem>();
            return all.Where(i => i.Kind == "Owned")
                .Where(i => MatchesInspectorSkillSearch(i, InspectorSkillSearch))
                .OrderBy(i => i.IsTop3Owned ? 0 : i.IsRelevantOwned ? 1 : 2)
                .ThenBy(i => i.Rank <= 0 ? 999 : i.Rank)
                .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    /// <summary>Legacy combined required list.</summary>
    public IReadOnlyList<SkillPanelItem> SelectedRequiredSkillItems
    {
        get
        {
            var all = SelectedRow?.SkillPanelItems ?? Array.Empty<SkillPanelItem>();
            return all.Where(i => i.IsRequiredOwned || i.IsMissingCore)
                .OrderBy(i => i.IsMissingCore ? 0 : 1)
                .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    public bool SelectedHasRequiredMissing => SelectedRequiredMissingItems.Count > 0;
    public bool SelectedHasRequiredOwned => SelectedRequiredOwnedItems.Count > 0;
    public bool SelectedHasRequiredSkills => SelectedRequiredSkillItems.Count > 0;
    public bool SelectedHasGapOther => SelectedGapOtherItems.Count > 0;
    public bool SelectedHasOwnedOther => SelectedOwnedOtherItems.Count > 0;

    /// <summary>Non-required skills under filter (legacy).</summary>
    public IReadOnlyList<SkillPanelItem> SelectedOtherSkillItems
    {
        get
        {
            var all = SelectedSkillPanelItems;
            return all.Where(i => !i.IsRequiredOwned && !i.IsMissingCore).ToList();
        }
    }

    public bool SelectedHasOtherSkills => SelectedOtherSkillItems.Count > 0;

    public bool SelectedHasMissingSkillRecommendations =>
        SelectedRow?.HasMissingSkillRecommendations == true;
    /// <summary>Green empty-state when no missing skill tokens needed.</summary>
    public bool SelectedShowAllSkillsOk =>
        SelectedRow != null && !SelectedHasMissingSkillRecommendations;
    public string SelectedSkillRecommendationBadge =>
        SelectedRow?.SkillRecommendationBadge ?? "";

    public bool SkillFilterIsAll => SkillPanelFilter == "All";
    public bool SkillFilterIsGaps => SkillPanelFilter == "Gaps";
    public bool SkillFilterIsOwned => SkillPanelFilter == "Owned";
    /// <summary>Gear menu line: "Version 1.0.0" (release) or "Version 1.0.0 (dev)".</summary>
    public string AppVersionLabel => $"Version {AppInfo.Version}" + (CsvPlayerLoader.IsPortableBuild ? "" : " (dev)");

    public IReadOnlyList<PositionChip> SelectedPositionChips =>
        SelectedRow?.PositionChips ?? Array.Empty<PositionChip>();
    public bool HasSelectedPositionChips => SelectedPositionChips.Count > 0;

    /// <summary>"Booster: Regista (+1 Tight Possession · …)" for the Overview header ("" if none).</summary>
    public string SelectedBoosterText =>
        SelectedRow?.Player is { Boosters.Count: > 0 } p ? "Booster: " + BoosterService.Describe(p) : "";
    public bool HasSelectedBooster => SelectedBoosterText.Length > 0;

    public string SelectedMeta =>
        SelectedRow == null ? "" :
        $"{SelectedRow.Methodology} · {SelectedRow.AffinityLabel} · {SelectedRow.Player.Playstyle} · {SelectedRow.Player.Nationality} · {SelectedRow.Player.Height}cm";

    public string SelectedFirst23Justification =>
        SelectedRow?.SelectionReason ?? "";
    public bool ShowFirst23Justification =>
        !string.IsNullOrWhiteSpace(SelectedFirst23Justification)
        && (SelectedMethodology == "First 23" || SelectedRow?.HasSelectionReason == true);
    public string SelectedScores =>
        SelectedRow?.Result == null ? "" :
        $"After {SelectedRow.ScoreAfter:F1}  ·  Gain {SelectedRow.Gain:F1}  ·  Def {SelectedRow.Deficit:F0}  ·  Pts {SelectedRow.Player.ProgressionPoints}";
    /// <summary>Gain / Def / Pts shown under training categories (After is above categories).</summary>
    public string SelectedScoresSecondary =>
        SelectedRow?.Result == null ? "" :
        $"Gain {SelectedRow.Gain:F1}  ·  Def {SelectedRow.Deficit:F0}  ·  Pts {SelectedRow.Player.ProgressionPoints}";
    public string SelectedProfilePctLabel =>
        SelectedRow?.Result?.Breakdown == null ? ""
        : $"Profile {SelectedRow.ProfileCompletionLabel}";
    public string SelectedProfileGapLabel =>
        SelectedRow?.Result?.Breakdown == null ? ""
        : SelectedRow.ProfileGapLabel;
    public IReadOnlyList<string> SelectedSkills =>
        (IReadOnlyList<string>)(SelectedRow?.Player.Skills ?? new List<string>());
    public string CompareHeadline =>
        SelectedRow == null && CompareRow == null ? "Select a player, pin another with Compare (P)"
        : SelectedRow == null ? $"B: {CompareRow!.DisplayName}"
        : CompareRow == null ? $"A: {SelectedRow.DisplayName}  —  pin B with P"
        : $"A: {SelectedRow.DisplayName}  vs  B: {CompareRow.DisplayName}";

    public string CompareLegacyHint =>
        CompareRow == null ? "Pin a player with Compare for A−B"
        : SelectedRow == null ? "Select a player (A)"
        : $"A: {SelectedRow.Player.Name}  vs  B: {CompareRow.Player.Name}";

    /// <summary>
    /// Stop listening to the global role registry. Called when the main window closes, so a closed window's
    /// view model can't keep rebuilding (and writing grid dumps) after it's gone, e.g. between UI tests.
    /// </summary>
    public void DetachFromRoleRegistry() => Domain.Roles.RoleRegistry.Changed -= OnRoleRegistryChanged;

    public MainViewModel(IFilePickerService? filePicker = null)
    {
        // Data folder must be known before anything resolves Imports/Exports/Settings. In the app the
        // pointer file (location.json) already set it at startup (DataPaths.Bootstrap) — that is the
        // authority, since settings.json itself lives inside the data folder. Without the bootstrap
        // (tests), the settings value is applied as before.
        if (!DataPaths.BootstrapRan && !string.IsNullOrWhiteSpace(_settings.DataFolder))
            CsvPlayerLoader.DataFolder = _settings.DataFolder;
        ApplyRuntimeSettings();
        InitAutoBestRoleOptions();
        _filePicker = filePicker ?? new NullFilePickerService();

        RebuildRoleLists();
        Domain.Roles.RoleRegistry.Changed += OnRoleRegistryChanged;
        if (Services.UserRolesStore.LastLoadMessage is { } rolesMsg)
            Log(rolesMsg);
        if (Services.BodyProfilesStore.LastLoadMessage is { } bodyMsg)
            Log(bodyMsg);
        if (Services.TargetRulesStore.LastLoadMessage is { } rulesMsg)
            Log(rulesMsg);
        foreach (var note in DataPaths.StartupNotes)
            Log(note);
        // Problems reading settings.json (broken hand edit, locked file, out-of-range values) are shown
        // in a banner as well as the log, so a reset to defaults is never silent
        var notices = new List<string>();
        if (AppSettings.LastLoadNotice is { } settingsNotice) { Log(settingsNotice); notices.Add(settingsNotice); }
        if (Services.UserRolesStore.LastLoadMessage is { } rm && rm.Contains("NOT loaded")) notices.Add(rm);
        if (Services.BodyProfilesStore.LastLoadMessage is { } bm && bm.Contains("NOT loaded")) notices.Add(bm);
        if (Services.TargetRulesStore.LastLoadMessage is { } tm && tm.Contains("NOT loaded")) notices.Add(tm);
        if (ForcedTargetStore.Preload() is { } fm) { Log(fm); notices.Add(fm); }
        StartupNotice = string.Join("\n", notices);

        InitColumnChoices();

        // Migrate legacy single First23 list into per-profile map (once)
        EnsureFirst23ProfileMap();
        var activeId = First23SlotsStore.GetActiveProfileId();
        if (_settings.First23.Count > 0
            && (!_settings.First23ByProfile.TryGetValue(activeId, out var existing) || existing == null || existing.Count == 0))
        {
            StoreFirst23ForProfile(activeId);
            _settings.Save();
        }
        LoadActiveFirst23IntoView();

        // Resolve & log default Import/Export paths (efp root)
        var efpRoot = CsvPlayerLoader.ResolveEfpRoot();
        var importsDir = CsvPlayerLoader.GetImportsDirectory();
        var exportsDir = CsvPlayerLoader.GetExportsDirectory();
        Log($"efp root: {efpRoot}");
        Log($"Imports:  {importsDir}");
        Log($"Exports:  {exportsDir}");
        Log($"Settings: {CsvPlayerLoader.GetSettingsDirectory()}");
        if (CsvPlayerLoader.DataFolderNote is { } dfNote) Log(dfNote);

        // restore settings
        IncludeTrainable = _settings.IncludeTrainable;
        SetAttributeRules(_settings.AttributeRules ?? new(), refresh: false);
        // Old settings may have "Not Natural" (= Trainable) / "Not Trainable" (= Natural) saved: fold them in.
        bool restoreNatural = _settings.FilterNaturalOnly || _settings.FilterNotTrainable;
        bool restoreTrainable = _settings.FilterTrainableOnly || _settings.FilterNotNatural;
        _settings.FilterNotNatural = _settings.FilterNotTrainable = false;
        FilterNaturalOnly = restoreNatural;
        First23RulesExpanded = _settings.First23RulesExpanded;
        FilterTrainableOnly = restoreTrainable;
        FilterNewOnly = _settings.FilterNewOnly;
        FilterNotNew = _settings.FilterNotNew;
        FilterHasPoints = _settings.FilterHasPoints;
        FilterNoPoints = _settings.FilterNoPoints;
        ThemeVariant = _settings.ThemeVariant;
        LoadDisplaySettings();
        // Startup defaults (Settings window) override "last used" when set
        ManagerBoost = Math.Clamp(_settings.StartupManagerBoost ?? _settings.ManagerBoost, 0, 10);
        ProgressionEngine.ManagerBoost = ManagerBoost;
        bool restoreCurve = _settings.StartupScoringModel is { Length: > 0 } startModel
            ? string.Equals(startModel, "Curve", StringComparison.OrdinalIgnoreCase)
            : !_settings.ScoringModelChosen
              || string.Equals(_settings.ScoringModel, "Curve", StringComparison.OrdinalIgnoreCase);
        _restoringScoring = true;
        ScoringIsCurve = restoreCurve;
        _restoringScoring = false;
        ProgressionEngine.Scoring = restoreCurve ? ScoringModel.Curve : ScoringModel.Legacy;
        MigrateColumnWidths();
        // Older settings stored "After ↓" as the default; that now means "no sort" (natural order)
        LastSortColumn = _settings.LastSortColumn is null || (_settings.LastSortColumn == "After" && !_settings.LastSortAscending)
            ? "" : _settings.LastSortColumn;
        LastSortAscending = _settings.LastSortAscending;
        var startView = StartupMethodology(_settings.StartupView);
        if (startView != null)
            SelectedMethodology = startView;
        else if (!string.IsNullOrEmpty(_settings.ActiveMethodology))
            SelectedMethodology = _settings.ActiveMethodology;
        else
            SelectedMethodology = "First 23";

        var newest = _settings.AutoLoadNewestCsv ? CsvPlayerLoader.FindNewestPlayerFile() : null;
        if (newest != null)
            LoadFromPath(newest, autoShortlist: true);
        else if (!_settings.AutoLoadNewestCsv)
        {
            ShowEmptyState = true;
            EmptyStateText = "Auto-load is off (Settings), so no player file was loaded. Click Reload or Load a file….";
            Log("Auto-load newest player file is off — use Load file.");
        }
        else
        {
            var types = string.Join("/", CsvPlayerLoader.ImportFileTypes.Select(t => t.TrimStart('.').ToUpperInvariant()));
            ShowEmptyState = true;
            EmptyStateText = $"No player file ({types}) found in your Imports folder yet.";
            Log($"No player file ({types}) found in {CsvPlayerLoader.GetImportsDirectory()}. Use the Welcome panel or Load file.");
        }
    }

    /// <summary>Loaded cards, for tools such as the role editor preview (read-only use).</summary>
    public IReadOnlyList<Player> PlayersForTools => _allPlayers;

    // ---- Settings window ----

    /// <summary>The live settings object (the Settings window edits a copy and saves through <see cref="SaveSettings"/>).</summary>
    public AppSettings CurrentSettings => _settings;

    /// <summary>Push the settings that apply while running.</summary>
    public void ApplyRuntimeSettings()
    {
        CsvPlayerLoader.ImportFileTypes = CsvPlayerLoader.NormalizeFileTypes(_settings.ImportFileTypes);
    }

    /// <summary>Copy edited values into the live settings, save, and apply what can change live.</summary>
    public void SaveSettings(Action<AppSettings> edit)
    {
        edit(_settings);
        _settings.Save();
        ApplyRuntimeSettings();
        Log("Settings saved.");
    }

    /// <summary>StartupView setting → methodology name (null = last used).</summary>
    public static string? StartupMethodology(string? startupView) => startupView switch
    {
        "Shortlist" => "Shortlist",
        "All" => "All",
        "First23" => "First 23",
        _ => null,
    };

    /// <summary>Fill methodology dropdown, role chips and left nav from the role registry.</summary>
    void RebuildRoleLists()
    {
        // Sync in place (no Clear) so the bound dropdown never loses a selection that still exists
        var desired = new List<string> { "All", "Shortlist", "First 23" };
        desired.AddRange(ProgressionEngine.AllMethodologies);
        for (int i = 0; i < desired.Count; i++)
        {
            if (i < Methodologies.Count && Methodologies[i] == desired[i]) continue;
            int at = Methodologies.IndexOf(desired[i]);
            if (at > i) Methodologies.Move(at, i);
            else Methodologies.Insert(i, desired[i]);
        }
        while (Methodologies.Count > desired.Count)
            Methodologies.RemoveAt(Methodologies.Count - 1);

        // Role chips: shortlist methodologies minus wide-mid Imp (still in Methodologies dropdown / Build All)
        RoleNav.Clear();
        foreach (var m in ProgressionEngine.ShortlistMethodologies)
        {
            if (m is "LMF-Imp" or "RMF-Imp") continue;
            RoleNav.Add(new RoleChipItem { Name = m, IsSelected = false, Family = RoleFamilyOf(m) });
        }
        OnPropertyChanged(nameof(RoleNavFiltered));
        BuildRoleNavGroups();
    }

    void OnRoleRegistryChanged(object? sender, EventArgs e)
    {
        if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
            ApplyRoleRegistryChange();
        else
            Avalonia.Threading.Dispatcher.UIThread.Post(ApplyRoleRegistryChange);
    }

    /// <summary>
    /// Roles were edited (role editor save/reset): drop cached allocations and ranks, refresh role
    /// lists/nav, give new roles a build depth, and rebuild shortlists + First 23 like a CSV reload.
    /// </summary>
    void ApplyRoleRegistryChange()
    {
        var keep = SelectedMethodology;
        _cache.Clear();
        BoosterService.ClearCache(); // re-plans depend on role data
        InvalidateRoleRanks();
        RebuildRoleLists();
        RefreshAutoBestRoleOptions();   // new / renamed / deleted roles in the First 23 editor

        foreach (var m in ProgressionEngine.AllMethodologies)
        {
            if (!_settings.BuildDepth.ContainsKey(m))
                _settings.BuildDepth[m] = RoleFamilyOf(m) == "GK" ? 2 : 4;
        }
        _settings.Save();

        if (!string.IsNullOrEmpty(keep)
            && !Methodologies.Contains(keep))
        {
            Log($"Role '{keep}' no longer exists — showing All.");
            SelectedMethodology = "All";
        }

        Log($"Roles updated ({ProgressionEngine.AllMethodologies.Length} roles) — recalculating.");
        if (IsBusy)
        {
            // A build is running on the old role set; rebuild again once it finishes
            RequestRebuildWhenIdle("Roles changed");
            return;
        }
        if (_allPlayers.Count > 0)
            _ = BuildAllShortlists();
        else
            RefreshGrid();
    }

    partial void OnIsBusyChanged(bool value)
    {
        if (value || !RebuildQueued) return;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (IsBusy || !RebuildQueued) return;
            RebuildQueued = false;
            // Results computed during the last build may mix old and new settings: start clean
            _cache.Clear();
            InvalidateRoleRanks();
            if (_allPlayers.Count == 0) { RefreshGrid(); return; }
            Log("Applying changes made during the last build — rebuilding shortlists.");
            _ = BuildAllShortlists();
        });
    }

    partial void OnSelectedMethodologyChanged(string value)
    {
        _settings.ActiveMethodology = value;
        _settings.Save();
        SyncRoleNavSelection(value);
        RefreshGrid();
        OnPropertyChanged(nameof(SelectedSkillPanelItems));
        OnPropertyChanged(nameof(SelectedRequiredSkillItems));
        OnPropertyChanged(nameof(SelectedHasRequiredSkills));
        OnPropertyChanged(nameof(SelectedOtherSkillItems));
        OnPropertyChanged(nameof(SelectedHasOtherSkills));
        OnPropertyChanged(nameof(SelectedHasMissingSkillRecommendations));
        OnPropertyChanged(nameof(SelectedShowAllSkillsOk));
        OnPropertyChanged(nameof(SelectedSkillRecommendationBadge));
    }
    partial void OnIncludeTrainableChanged(bool value)
    {
        _settings.IncludeTrainable = value;
        _settings.Save();
        InvalidateRoleRanks();
        ScheduleAutoRebuildShortlists("include trainable");
    }
    partial void OnSearchTextChanged(string value)
    {
        RefreshGrid();
        ScheduleAutoRebuildShortlists("search");
    }
    partial void OnPlaystyleFilterChanged(string value)
    {
        RefreshGrid();
        ScheduleAutoRebuildShortlists("playstyle");
    }

    partial void OnMetaFilterFieldChanged(string value)
    {
        RebuildMetaFilterValues();
        // Reset value when field changes so we don't keep a stale option
        MetaFilterValue = MetaFilterAll;
        RefreshGrid();
        ScheduleAutoRebuildShortlists("meta field");
    }

    partial void OnMetaFilterValueChanged(string value)
    {
        RefreshGrid();
        ScheduleAutoRebuildShortlists("meta value");
    }

    /// <summary>
    /// Populate second dropdown with distinct non-empty values for the selected meta field
    /// from the currently loaded player set.
    /// </summary>
    // ---- Attribute rules (Filters ▾ → ATTRIBUTE RULES). All must pass. ----

    /// <summary>Active rules, e.g. Speed ≥ 85 (shown as removable chips).</summary>
    public ObservableCollection<AttributeRule> ActiveAttributeRules { get; } = new();
    public bool HasAttributeRules => ActiveAttributeRules.Count > 0;
    string RulesEmptyHint => HasAttributeRules
        ? $"\nAttribute rules active ({string.Join(", ", ActiveAttributeRules.Select(r => r.Label))}) — Filters ▾ → Clear rules."
        : "";
    public string FiltersButtonLabel => HasAttributeRules ? $"Filters ({ActiveAttributeRules.Count}) ▾" : "Filters ▾";

    /// <summary>Fields for the rule builder: attributes, other, body, then skills found in the loaded data.</summary>
    [ObservableProperty] private List<AttributeRuleField> _attributeRuleFields = AttributeRules.FieldsFor(Array.Empty<Player>());
    [ObservableProperty] private AttributeRuleField? _newRuleField;
    public string[] RuleOpOptions { get; } = { "≥", "≤" };
    [ObservableProperty] private string _newRuleOp = "≥";
    [ObservableProperty] private string _newRuleValueText = "";

    public bool NewRuleIsSkill => NewRuleField?.IsSkill == true;
    public bool NewRuleNeedsValue => NewRuleField != null && !NewRuleIsSkill;
    public string NewRuleHint => NewRuleField?.Tooltip ?? "Pick an attribute, body measurement, other field or skill.";
    public bool CanAddRule =>
        NewRuleField != null && (NewRuleIsSkill || TryParseRuleValue(NewRuleValueText, out _));

    static bool TryParseRuleValue(string? text, out double value) =>
        double.TryParse((text ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out value)
        && !double.IsNaN(value) && !double.IsInfinity(value);

    partial void OnNewRuleFieldChanged(AttributeRuleField? value)
    {
        OnPropertyChanged(nameof(NewRuleIsSkill));
        OnPropertyChanged(nameof(NewRuleNeedsValue));
        OnPropertyChanged(nameof(NewRuleHint));
        OnPropertyChanged(nameof(CanAddRule));
        AddAttributeRuleCommand.NotifyCanExecuteChanged();
    }

    partial void OnNewRuleValueTextChanged(string value)
    {
        OnPropertyChanged(nameof(CanAddRule));
        AddAttributeRuleCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanAddRule))]
    private void AddAttributeRule()
    {
        if (NewRuleField == null) return;
        var rule = NewRuleIsSkill
            ? new AttributeRule { Field = NewRuleField.Key, Op = "has" }
            : TryParseRuleValue(NewRuleValueText, out var v)
                ? new AttributeRule { Field = NewRuleField.Key, Op = NewRuleOp == "≤" ? "<=" : ">=", Value = v }
                : null;
        if (rule == null) return;
        // Same field + op replaces the old value instead of stacking
        var dup = ActiveAttributeRules.FirstOrDefault(r =>
            string.Equals(r.Field, rule.Field, StringComparison.OrdinalIgnoreCase) && r.Op == rule.Op);
        if (dup != null) ActiveAttributeRules.Remove(dup);
        ActiveAttributeRules.Add(rule);
        NewRuleValueText = "";
        OnAttributeRulesChanged($"rule added: {rule.Label}");
    }

    [RelayCommand]
    private void RemoveAttributeRule(AttributeRule? rule)
    {
        if (rule == null || !ActiveAttributeRules.Remove(rule)) return;
        OnAttributeRulesChanged($"rule removed: {rule.Label}");
    }

    [RelayCommand]
    private void ClearAttributeRules()
    {
        if (ActiveAttributeRules.Count == 0) return;
        ActiveAttributeRules.Clear();
        OnAttributeRulesChanged("rules cleared");
    }

    /// <summary>Replace all rules (settings load, tests).</summary>
    public void SetAttributeRules(IEnumerable<AttributeRule> rules, bool refresh = true)
    {
        ActiveAttributeRules.Clear();
        foreach (var r in AttributeRules.Normalize(rules)) ActiveAttributeRules.Add(r);
        if (refresh) OnAttributeRulesChanged("rules set");
        else NotifyAttributeRuleState();
    }

    void NotifyAttributeRuleState()
    {
        OnPropertyChanged(nameof(HasAttributeRules));
        OnPropertyChanged(nameof(FiltersButtonLabel));
    }

    void OnAttributeRulesChanged(string reason)
    {
        NotifyAttributeRuleState();
        _settings.AttributeRules = ActiveAttributeRules.Select(r => new AttributeRule { Field = r.Field, Op = r.Op, Value = r.Value }).ToList();
        _settings.Save();
        Log($"Attribute rules: {reason}");
        RefreshGrid();
        ScheduleAutoRebuildShortlists("attribute rules");
    }

    /// <summary>Card-only rules (body, other, skills) — same for every role.</summary>
    bool MatchesCardAttributeRules(Player p)
    {
        foreach (var r in ActiveAttributeRules)
            if (!AttributeRules.IsRoleDependent(r) && !AttributeRules.Passes(r, p, null)) return false;
        return true;
    }

    /// <summary>
    /// Attribute rules that depend on the role: checked against the value after training for
    /// <paramref name="methodology"/> (allocates via the cache if <paramref name="result"/> isn't given).
    /// </summary>
    public bool MatchesRoleAttributeRules(Player p, string methodology, ProgressionResult? result = null)
    {
        bool any = false;
        foreach (var r in ActiveAttributeRules)
        {
            if (!AttributeRules.IsRoleDependent(r)) continue;
            if (!any) { result ??= GetOrAllocate(p, methodology); any = true; }
            if (!AttributeRules.Passes(r, p, result)) return false;
        }
        return true;
    }

    /// <summary>Reset META field/value and toolbar playstyle dropdowns to (All).</summary>
    [RelayCommand]
    private void ClearMetaFilters()
    {
        MetaFilterField = MetaFilterAll;
        MetaFilterValue = MetaFilterAll;
        ToolbarPlaystyleFilter = "(All)";
        // First23 setup meta mirrors when used as global pool filters
        if (!string.IsNullOrWhiteSpace(First23FilterNation) && First23FilterNation != "(All)")
            First23FilterNation = "(All)";
        if (!string.IsNullOrWhiteSpace(First23FilterLeague) && First23FilterLeague != "(All)")
            First23FilterLeague = "(All)";
        if (!string.IsNullOrWhiteSpace(First23FilterTeam) && First23FilterTeam != "(All)")
            First23FilterTeam = "(All)";
        if (!string.IsNullOrWhiteSpace(First23FilterPlaystyle) && First23FilterPlaystyle != "(All)")
            First23FilterPlaystyle = "(All)";
        Log("Meta filters cleared → (All)");
        RefreshGrid();
        ScheduleAutoRebuildShortlists("clear meta");
    }

    public void RebuildMetaFilterValues()
    {
        MetaFilterValues.Clear();
        MetaFilterValues.Add(MetaFilterAll);
        string field = MetaFilterField ?? "";
        if (!(string.IsNullOrWhiteSpace(field) || field == MetaFilterAll || _allPlayers.Count == 0))
        {
            IEnumerable<string> values = field switch
            {
                // Union of primary + secondary playstyle columns
                "Playstyle" => _allPlayers.Select(p => p.Playstyle)
                    .Concat(_allPlayers.Select(p => p.PlaystyleD)),
                "Nationality" => _allPlayers.Select(p => p.Nationality),
                "League" => _allPlayers.Select(p => p.League),
                "Team" => _allPlayers.Select(p => p.Team),
                "Strong Foot" => _allPlayers.Select(p => p.StrongFoot),
                _ => Enumerable.Empty<string>(),
            };

            foreach (var metaVal in values
                         .Where(s => !string.IsNullOrWhiteSpace(s))
                         .Select(s => s.Trim())
                         .Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
            {
                MetaFilterValues.Add(metaVal);
            }
        }

        // Keep dedicated toolbar playstyle list in sync
        ToolbarPlaystyleOptions.Clear();
        ToolbarPlaystyleOptions.Add("(All)");
        if (_allPlayers.Count > 0)
        {
            foreach (var psVal in _allPlayers.Select(p => p.Playstyle)
                         .Concat(_allPlayers.Select(p => p.PlaystyleD))
                         .Where(s => !string.IsNullOrWhiteSpace(s))
                         .Select(s => s.Trim())
                         .Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
                ToolbarPlaystyleOptions.Add(psVal);
        }
    }

    static string GetMetaFieldValue(Player p, string field) => field switch
    {
        "Playstyle" => p.Playstyle ?? "",
        "Nationality" => p.Nationality ?? "",
        "League" => p.League ?? "",
        "Team" => p.Team ?? "",
        "Strong Foot" => p.StrongFoot ?? "",
        _ => "",
    };

    /// <summary>
    /// True if the player matches the selected meta filter.
    /// Playstyle matches when either primary playstyle or playstyle_d equals the value.
    /// </summary>
    static bool MatchesMetaField(Player p, string field, string value)
    {
        if (string.IsNullOrWhiteSpace(field) || string.IsNullOrWhiteSpace(value))
            return true;
        if (string.Equals(field, "Playstyle", StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals((p.Playstyle ?? "").Trim(), value, StringComparison.OrdinalIgnoreCase)
                || string.Equals((p.PlaystyleD ?? "").Trim(), value, StringComparison.OrdinalIgnoreCase);
        }
        return string.Equals(GetMetaFieldValue(p, field).Trim(), value, StringComparison.OrdinalIgnoreCase);
    }
    partial void OnFilterNaturalOnlyChanged(bool value)
    {
        _settings.FilterNaturalOnly = value;
        _settings.Save();
        InvalidateRoleRanks();
        ScheduleAutoRebuildShortlists("natural");
        RefreshGrid();
    }
    partial void OnFilterTrainableOnlyChanged(bool value)
    {
        InvalidateRoleRanks();
        _settings.FilterTrainableOnly = value;
        _settings.Save();
        ScheduleAutoRebuildShortlists("trainable");
        RefreshGrid();
    }
    partial void OnFilterNewOnlyChanged(bool value)
    {
        _settings.FilterNewOnly = value;
        _settings.Save();
        ScheduleAutoRebuildShortlists("new");
        RefreshGrid();
    }
    partial void OnFilterNotNewChanged(bool value)
    {
        _settings.FilterNotNew = value;
        _settings.Save();
        ScheduleAutoRebuildShortlists("not new");
        RefreshGrid();
    }
    partial void OnFilterHasPointsChanged(bool value)
    {
        _settings.FilterHasPoints = value;
        _settings.Save();
        ScheduleAutoRebuildShortlists("pts>0");
        RefreshGrid();
    }
    partial void OnFilterNoPointsChanged(bool value)
    {
        _settings.FilterNoPoints = value;
        _settings.Save();
        ScheduleAutoRebuildShortlists("pts=0");
        RefreshGrid();
    }


    partial void OnInspectorSkillSearchChanged(string value) => NotifyInspectorSkillLists();
    partial void OnInspectorStatSearchChanged(string value) => NotifyInspectorKeyStats();
    partial void OnInspectorKeyStatBandChanged(string value) => NotifyInspectorKeyStats();

    void NotifyInspectorSkillLists()
    {
        OnPropertyChanged(nameof(SelectedSkillPanelItems));
        OnPropertyChanged(nameof(SelectedOtherSkillItems));
        OnPropertyChanged(nameof(SelectedHasOtherSkills));
        OnPropertyChanged(nameof(SelectedRequiredMissingItems));
        OnPropertyChanged(nameof(SelectedRequiredOwnedItems));
        OnPropertyChanged(nameof(SelectedGapOtherItems));
        OnPropertyChanged(nameof(SelectedOwnedOtherItems));
        OnPropertyChanged(nameof(SelectedHasRequiredMissing));
        OnPropertyChanged(nameof(SelectedHasRequiredOwned));
        OnPropertyChanged(nameof(SelectedHasGapOther));
        OnPropertyChanged(nameof(SelectedHasOwnedOther));
        OnPropertyChanged(nameof(SkillFilterIsAll));
        OnPropertyChanged(nameof(SkillFilterIsGaps));
        OnPropertyChanged(nameof(SkillFilterIsOwned));
    }

    void NotifyInspectorKeyStats()
    {
        OnPropertyChanged(nameof(SelectedKeyStats));
        OnPropertyChanged(nameof(SelectedKeyStatsS));
        OnPropertyChanged(nameof(SelectedKeyStatsA));
        OnPropertyChanged(nameof(SelectedKeyStatsB));
        OnPropertyChanged(nameof(SelectedKeyStatsOther));
        OnPropertyChanged(nameof(SelectedHasKeyStatsS));
        OnPropertyChanged(nameof(SelectedHasKeyStatsA));
        OnPropertyChanged(nameof(SelectedHasKeyStatsB));
        OnPropertyChanged(nameof(SelectedHasKeyStatsOther));
        OnPropertyChanged(nameof(KeyStatBandIsAll));
        OnPropertyChanged(nameof(KeyStatBandIsS));
        OnPropertyChanged(nameof(KeyStatBandIsA));
        OnPropertyChanged(nameof(KeyStatBandIsB));
    }

    partial void OnSkillPanelFilterChanged(string value)
    {
        OnPropertyChanged(nameof(SelectedSkillPanelItems));
        OnPropertyChanged(nameof(SelectedOtherSkillItems));
        OnPropertyChanged(nameof(SelectedHasOtherSkills));
        OnPropertyChanged(nameof(SelectedRequiredMissingItems));
        OnPropertyChanged(nameof(SelectedRequiredOwnedItems));
        OnPropertyChanged(nameof(SelectedGapOtherItems));
        OnPropertyChanged(nameof(SelectedOwnedOtherItems));
        OnPropertyChanged(nameof(SelectedHasRequiredMissing));
        OnPropertyChanged(nameof(SelectedHasRequiredOwned));
        OnPropertyChanged(nameof(SelectedHasGapOther));
        OnPropertyChanged(nameof(SelectedHasOwnedOther));
        OnPropertyChanged(nameof(SkillFilterIsAll));
        OnPropertyChanged(nameof(SkillFilterIsGaps));
        OnPropertyChanged(nameof(SkillFilterIsOwned));
    }

    [RelayCommand]
    private void SetInspectorKeyStatBand(string? band)
    {
        if (string.IsNullOrWhiteSpace(band)) return;
        InspectorKeyStatBand = band;
    }

    [RelayCommand]
    private void SetSkillPanelFilter(string? mode)
    {
        if (string.IsNullOrEmpty(mode)) return;
        SkillPanelFilter = mode;
    }

    partial void OnSelectedRowChanged(PlayerRow? value)
    {
        HasSelection = value != null;
        RebuildSelectedForcedTargets();
        OnPropertyChanged(nameof(DetailText));
        OnPropertyChanged(nameof(SelectedAllocationDetails));
        OnPropertyChanged(nameof(HasSelectedPlayer));
        OnPropertyChanged(nameof(ShowPlayerOverviewCard));
        OnPropertyChanged(nameof(ShowOverviewEmptyState));
        OnPropertyChanged(nameof(SelectedScoreBefore));
        OnPropertyChanged(nameof(SelectedScoreAfter));
        OnPropertyChanged(nameof(SelectedGainValue));
        OnPropertyChanged(nameof(SelectedPtsUsed));
        OnPropertyChanged(nameof(SelectedPtsLeft));
        OnPropertyChanged(nameof(SelectedPtsStrip));
        OnPropertyChanged(nameof(SelectedThresholdBands));
        OnPropertyChanged(nameof(SelectedKeyStatsS));
        OnPropertyChanged(nameof(SelectedKeyStatsA));
        OnPropertyChanged(nameof(SelectedKeyStatsB));
        OnPropertyChanged(nameof(SelectedKeyStatsOther));
        OnPropertyChanged(nameof(SelectedHasKeyStatsS));
        OnPropertyChanged(nameof(SelectedHasKeyStatsA));
        OnPropertyChanged(nameof(SelectedHasKeyStatsB));
        OnPropertyChanged(nameof(SelectedHasKeyStatsOther));
        OnPropertyChanged(nameof(SelectedName));
        OnPropertyChanged(nameof(SelectedKeyStats));
        OnPropertyChanged(nameof(SelectedSkillPanelItems));
        OnPropertyChanged(nameof(SelectedRequiredSkillItems));
        OnPropertyChanged(nameof(SelectedRequiredMissingItems));
        OnPropertyChanged(nameof(SelectedRequiredOwnedItems));
        OnPropertyChanged(nameof(SelectedGapOtherItems));
        OnPropertyChanged(nameof(SelectedOwnedOtherItems));
        OnPropertyChanged(nameof(SelectedHasRequiredSkills));
        OnPropertyChanged(nameof(SelectedHasRequiredMissing));
        OnPropertyChanged(nameof(SelectedHasRequiredOwned));
        OnPropertyChanged(nameof(SelectedHasGapOther));
        OnPropertyChanged(nameof(SelectedHasOwnedOther));
        OnPropertyChanged(nameof(SelectedOtherSkillItems));
        OnPropertyChanged(nameof(SelectedHasOtherSkills));
        OnPropertyChanged(nameof(SelectedHasMissingSkillRecommendations));
        OnPropertyChanged(nameof(SelectedShowAllSkillsOk));
        OnPropertyChanged(nameof(SelectedSkillRecommendationBadge));
        OnPropertyChanged(nameof(CompareHeadline));
        OnPropertyChanged(nameof(SelectedMeta));
        OnPropertyChanged(nameof(SelectedPositionChips));
        OnPropertyChanged(nameof(HasSelectedPositionChips));
        OnPropertyChanged(nameof(SelectedBoosterText));
        OnPropertyChanged(nameof(HasSelectedBooster));
        OnPropertyChanged(nameof(SelectedFirst23Justification));
        OnPropertyChanged(nameof(ShowFirst23Justification));
        OnPropertyChanged(nameof(SelectedScores));
        OnPropertyChanged(nameof(SelectedScoresSecondary));
        OnPropertyChanged(nameof(SelectedProfilePctLabel));
        OnPropertyChanged(nameof(SelectedProfileGapLabel));
        OnPropertyChanged(nameof(SelectedSkills));
        RebuildSelectedCategoryLevels();
        RebuildBoosterRankings();
        RebuildCompareGaps();
    }

    void RebuildSelectedCategoryLevels()
    {
        SelectedCategoryLevels.Clear();
        var row = SelectedRow;
        if (row?.Result == null) return;
        foreach (var cat in ProgressionEngine.CategoryDisplayOrder)
        {
            int lv = 0;
            row.Result.LevelsGained?.TryGetValue(cat, out lv);
            SelectedCategoryLevels.Add(new CategoryLevelItem { Name = cat, Levels = lv });
        }
    }

    int _boosterRankGen;

    /// <summary>True while the Boosters tab is re-planning builds for the selected player.</summary>
    [ObservableProperty] private bool _boosterRankingsBusy;

    /// <summary>
    /// Boosters tab: re-plans the selected card's build with each booster (off the UI thread; results
    /// cached per player + role + manager boost + scoring model in BoosterService).
    /// </summary>
    void RebuildBoosterRankings()
    {
        int gen = ++_boosterRankGen;
        BoosterRankings.Clear();
        BoosterPairRankings.Clear();
        void Notify()
        {
            OnPropertyChanged(nameof(HasBoosterRankings));
            OnPropertyChanged(nameof(HasBoosterPairRankings));
            OnPropertyChanged(nameof(TopBoosterSummary));
            OnPropertyChanged(nameof(TopBoosterPairSummary));
        }
        var row = SelectedRow;
        if (row?.Result == null || string.IsNullOrWhiteSpace(row.Methodology))
        {
            BoosterRankingsBusy = false;
            Notify();
            return;
        }
        var original = row.Result.Original ?? row.Player;
        var role = row.Methodology;
        bool useAllSk = RankUsingAllSkills;
        BoosterRankingsBusy = true;
        Notify();
        _ = Task.Run(() =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var singles = BoosterService.RankFor(original, role, useAllSk, take: 12);
            var pairs = BoosterService.RankPairsFor(original, role, useAllSk, take: 24);
            return (singles, pairs, sw.ElapsedMilliseconds);
        }).ContinueWith(t =>
        {
            if (gen != _boosterRankGen) return; // selection moved on
            BoosterRankingsBusy = false;
            if (t.IsFaulted)
            {
                Log("Booster ranking failed: " + t.Exception?.GetBaseException().Message);
                Notify();
                return;
            }
            var (singles, pairs, ms) = t.Result;
            foreach (var item in singles) BoosterRankings.Add(item);
            foreach (var item in pairs) BoosterPairRankings.Add(item);
            if (ms > 300) Log($"Boosters: re-planned {original.Name} ({role}) in {ms} ms");
            Notify();
        }, SynchronizationContext.Current != null
            ? TaskScheduler.FromCurrentSynchronizationContext()
            : TaskScheduler.Default);
    }

    [RelayCommand]
    private void CategoryLevelPlus(string? name) => AdjustCategoryLevelFromUi(name, +1);

    [RelayCommand]
    private void CategoryLevelMinus(string? name) => AdjustCategoryLevelFromUi(name, -1);

    /// <summary>UI code-behind entry for +/- (avoids Avalonia compiled-binding limits in templates).</summary>
    public void AdjustCategoryLevelFromUi(string? name, int delta)
    {
        if (string.IsNullOrEmpty(name) || SelectedRow == null) return;
        var item = SelectedCategoryLevels.FirstOrDefault(c => c.Name == name);
        if (item == null) return;
        item.Levels = Math.Clamp(item.Levels + delta, 0, 40);
    }

    /// <summary>
    /// Re-run allocation from the original card using Overview level pins,
    /// then spend remaining points on unmet S/A/B priorities (pinned cats not increased).
    /// </summary>
    [RelayCommand]
    private void RecalculateManualLevels()
    {
        var row = SelectedRow;
        if (row?.Player == null || string.IsNullOrEmpty(row.Methodology))
        {
            Log("Select a player to recalculate.");
            return;
        }

        var locks = SelectedCategoryLevels
            .Where(c => c.Levels > 0)
            .ToDictionary(c => c.Name, c => c.Levels, StringComparer.OrdinalIgnoreCase);
        // Pin every category shown (including 0) so reduced cats stay reduced
        var pinAll = SelectedCategoryLevels.ToDictionary(c => c.Name, c => c.Levels, StringComparer.OrdinalIgnoreCase);

        var result = _engine.Allocate(row.Player, row.Methodology, lockedLevels: pinAll,
            forcedTargets: ForcedTargetStore.TryGet(row.Player.PlayerId, row.Methodology));
        ManualLevelStore.Save(row.Player.PlayerId, row.Methodology, pinAll);

        // Drop every cached build for this card so First 23 / ranks / role views re-read Settings
        var pid = row.Player.PlayerId;
        foreach (var k in _cache.Keys.Where(k => k.Item1 == pid).ToList())
            _cache.TryRemove(k, out _);
        _cache[ (pid, row.Methodology) ] = result;

        row.Result = result;
        ApplyRank(result, row.Methodology);

        OnPropertyChanged(nameof(SelectedRow));
        RebuildSelectedCategoryLevels();
        OnSelectedRowChanged(row);
        InvalidateRoleRanks();
        RefreshGrid();
        SelectedRow = Rows.FirstOrDefault(r =>
            r.Player.PlayerId == pid && r.Methodology == row.Methodology) ?? row;

        Log($"Recalculated {row.Player.Name} ({row.Methodology}): After {result.ScoreAfter:F1}. Pins saved → Settings (used by shortlist, ranks, First 23, all role views).");
    }

    partial void OnCompareRowChanged(PlayerRow? value)
    {
        OnPropertyChanged(nameof(CompareHeadline));
        OnPropertyChanged(nameof(HasCompareRow));
        RebuildCompareGaps();
    }

    partial void OnThemeVariantChanged(string value)
    {
        _settings.ThemeVariant = value;
        _settings.Save();
        ApplyTheme(value);
        // Colours built in code (Gain/Gap deltas, compare diffs) are read when a row binds: rebuild the rows
        if (_allPlayers.Count > 0 && !IsBusy) RefreshGrid();
    }

    partial void OnDensityChanged(string value)
    {
        _settings.Density = value;
        _settings.Save();
        OnPropertyChanged(nameof(DensityIsCompact));
        OnPropertyChanged(nameof(DensityIsComfortable));
        OnPropertyChanged(nameof(DensityIsDense));
        OnPropertyChanged(nameof(DensityIsCustom));
    }

    // ---- Display (Settings → Display…): text size, row height, font; presets are combinations of them ----

    /// <summary>Grid cell text size in px (9–18).</summary>
    [ObservableProperty] private double _gridTextSize = 12;
    /// <summary>Grid row height in px (at least what the text needs, at most 60).</summary>
    [ObservableProperty] private double _gridRowHeight = 30;
    /// <summary>"Inter" or "System".</summary>
    [ObservableProperty] private string _gridFont = "Inter";
    bool _loadingDisplay;

    public bool DensityIsCustom => string.Equals(Density, "Custom", StringComparison.OrdinalIgnoreCase);
    public IReadOnlyList<string> TextSizeOptions { get; } = DisplayOptions.TextSizes.Select(t => t.Name).ToList();
    public IReadOnlyList<string> RowHeightOptions { get; } = DisplayOptions.RowChoices.Select(c => c.Name).ToList();
    public IReadOnlyList<string> GridFontOptions { get; } = DisplayOptions.Fonts;
    public string GridFontFamily => DisplayOptions.FontFamilyFor(GridFont);
    public double GridMinRowHeight => DisplayOptions.MinRowHeight(GridTextSize);

    /// <summary>The named text size ("Medium"), or null for an exact size.</summary>
    public string? GridTextSizeName
    {
        get => DisplayOptions.TextSizes.Where(t => Math.Abs(t.Size - GridTextSize) < 0.01).Select(t => t.Name).FirstOrDefault();
        set
        {
            if (value != null && DisplayOptions.TextSizes.Any(t => t.Name == value))
                GridTextSize = DisplayOptions.TextSizes.First(t => t.Name == value).Size;
        }
    }

    /// <summary>The named row height ("Normal"), or null for an exact height.</summary>
    public string? GridRowHeightName
    {
        get => DisplayOptions.RowChoiceOf(GridRowHeight, GridTextSize) is { Length: > 0 } n ? n : null;
        set
        {
            if (value != null && DisplayOptions.RowChoices.Any(c => c.Name == value))
                GridRowHeight = DisplayOptions.RowHeightFor(value, GridTextSize);
        }
    }

    /// <summary>A few invented rows for the Display window's live preview.</summary>
    public IReadOnlyList<DisplayPreviewRow> DisplayPreviewRows { get; } = new[]
    {
        new DisplayPreviewRow("A Example", "CF-Pace", "96.40", "Sample City", false),
        new DisplayPreviewRow("B Specimen", "DMF-Def", "91.25", "Model United", true),
        new DisplayPreviewRow("C Placeholder", "LWF-Cut-Sub", "88.70", "Invented Rovers", false),
        new DisplayPreviewRow("D Mockup", "GK", "84.05", "Test Athletic", true),
    };

    void LoadDisplaySettings()
    {
        _loadingDisplay = true;
        var preset = DisplayOptions.PresetValues(_settings.Density) ?? DisplayOptions.PresetValues("Compact")!.Value;
        double text = _settings.GridTextSize > 0 ? DisplayOptions.ClampText(_settings.GridTextSize) : preset.Text;
        double row = _settings.GridRowHeight > 0 ? DisplayOptions.ClampRow(_settings.GridRowHeight, text) : preset.Row;
        GridTextSize = text;
        GridRowHeight = row;
        GridFont = DisplayOptions.Fonts.FirstOrDefault(f => string.Equals(f, _settings.GridFont, StringComparison.OrdinalIgnoreCase)) ?? "Inter";
        Density = DisplayOptions.PresetOf(text, row);
        _loadingDisplay = false;
    }

    partial void OnGridTextSizeChanged(double oldValue, double newValue)
    {
        var clamped = DisplayOptions.ClampText(newValue);
        if (Math.Abs(clamped - newValue) > 0.001) { GridTextSize = clamped; return; }
        if (!_loadingDisplay)
        {
            // A named row height stays named (Normal at 12 → Normal at 14); an exact one only grows to fit the text
            var rowName = DisplayOptions.RowChoiceOf(GridRowHeight, oldValue);
            GridRowHeight = rowName.Length > 0 ? DisplayOptions.RowHeightFor(rowName, newValue)
                : DisplayOptions.ClampRow(GridRowHeight, newValue);
        }
        DisplayChangedSave();
        OnPropertyChanged(nameof(GridTextSizeName));
        OnPropertyChanged(nameof(GridMinRowHeight));
    }

    partial void OnGridRowHeightChanged(double value)
    {
        var clamped = DisplayOptions.ClampRow(value, GridTextSize);
        if (Math.Abs(clamped - value) > 0.001) { GridRowHeight = clamped; return; }
        DisplayChangedSave();
    }

    partial void OnGridFontChanged(string value)
    {
        OnPropertyChanged(nameof(GridFontFamily));
        DisplayChangedSave();
    }

    void DisplayChangedSave()
    {
        OnPropertyChanged(nameof(GridRowHeightName));
        if (_loadingDisplay) return;
        _settings.GridTextSize = GridTextSize;
        _settings.GridRowHeight = GridRowHeight;
        _settings.GridFont = GridFont;
        Density = DisplayOptions.PresetOf(GridTextSize, GridRowHeight);
        _settings.Save();
    }

    /// <summary>Forget every dragged column width: all columns fit their content again.</summary>
    [RelayCommand]
    private void ResetColumnWidths()
    {
        _settings.ColumnWidths?.Clear();
        _settings.Save();
        ColumnsChanged?.Invoke(this, EventArgs.Empty);
        Log("Column widths reset: every column fits its content.");
    }

    public bool DensityIsCompact =>
        string.Equals(Density, "Compact", StringComparison.OrdinalIgnoreCase);
    public bool DensityIsComfortable =>
        string.Equals(Density, "Comfortable", StringComparison.OrdinalIgnoreCase);
    public bool DensityIsDense =>
        string.Equals(Density, "Dense", StringComparison.OrdinalIgnoreCase);

    partial void OnManagerBoostChanged(int value)
    {
        int v = Math.Clamp(value, 0, 10);
        if (v != value)
        {
            ManagerBoost = v; // re-enter with clamped
            return;
        }
        _settings.ManagerBoost = v;
        ProgressionEngine.ManagerBoost = v;
        _settings.Save();
        _cache.Clear();
        InvalidateRoleRanks();
        if (IsBusy) RequestRebuildWhenIdle("Manager boost changed");
        if (_allPlayers.Count > 0)
        {
            Log($"Manager boost set to +{v} (threshold 83; SoftCap trained={ProgressionEngine.SoftCap}). Reallocating…");
            RefreshGrid();
        }
    }

    [RelayCommand]
    private void IncreaseManagerBoost()
    {
        if (ManagerBoost < 10)
            ManagerBoost++;
    }

    [RelayCommand]
    private void DecreaseManagerBoost()
    {
        if (ManagerBoost > 0)
            ManagerBoost--;
    }

    private void ApplyTheme(string variant)
    {
        if (Application.Current is null) return;
        // The app's palette (Themes/AppTheme.axaml) is dark, so "Default" uses the dark controls too;
        // following a light Windows theme put light Fluent controls on the dark chrome.
        Application.Current.RequestedThemeVariant = variant switch
        {
            "Light" => Avalonia.Styling.ThemeVariant.Light,
            _ => Avalonia.Styling.ThemeVariant.Dark
        };
    }

    public void InvalidateRoleRanks() => _roleRankCache.Clear();

    /// <summary>
    /// Rank players strictly within one methodology (not across LB/RB/DMF variants).
    /// Pool matches Natural/Trainable filters by default (Natural on → rank among naturals only).
    /// Pass includeTrainableOverride: true for full export ranks (N+T).
    /// </summary>
    public void EnsureRoleRanks(string methodology, bool force = false, bool? includeTrainableOverride = null)
    {
        if (string.IsNullOrEmpty(methodology) || methodology is "Shortlist" or "First 23" or "All")
            return;

        // Affinity pool: chips OR N+T toolbar (see PassesAffinityFilter)
        bool includeTrainable = includeTrainableOverride
            ?? (FilterTrainableOnly || (IncludeTrainable && !FilterNaturalOnly));
        string affKey =
            (FilterNaturalOnly ? "N" : "") +
            (FilterTrainableOnly ? "T" : "") +
            (includeTrainable && !FilterNaturalOnly && !FilterTrainableOnly ? "I" : "");
        if (string.IsNullOrEmpty(affKey)) affKey = includeTrainable ? "T" : "N";
        // Separate cache per After vs AllSk ranking mode
        string cacheKey = methodology + "|" + affKey + "|" + (RankUsingAllSkills ? "AllSk" : "After");

        if (!force && _roleRankCache.ContainsKey(cacheKey))
            return;

        // Rank by role Fit (P0 profile + body + light After or AllSk)
        bool useAllSk = RankUsingAllSkills;
        var ranked = _allPlayers
            .Where(p =>
            {
                if (ProgressionEngine.RequiresSecondPosition(methodology))
                    return PassesAllRolePositions(p, methodology);
                var key = ProgressionEngine.AffinityKey(methodology);
                var aff = p.Affinities.GetValueOrDefault(key, "");
                return PassesAffinityFilter(aff);
            })
            .Select(p => GetOrAllocate(p, methodology))
            .OrderByDescending(r => ProgressionEngine.First23RoleFit(r.Original, methodology, r, useAllSk))
            .ThenByDescending(r => useAllSk ? r.ScoreAfterAllSkills : r.ScoreAfter)
            .ThenBy(r => r.Original.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.Original.PlayerId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int n = ranked.Count;
        double leaderFit = n > 0
            ? ProgressionEngine.First23RoleFit(ranked[0].Original, methodology, ranked[0], useAllSk)
            : 0;
        double leaderAfter = n > 0
            ? (useAllSk ? ranked[0].ScoreAfterAllSkills : ranked[0].ScoreAfter)
            : 0;
        var map = new Dictionary<string, (int Rank, int Count, double Leader, double Gap)>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < n; i++)
        {
            int rank = i + 1;
            double fit = ProgressionEngine.First23RoleFit(ranked[i].Original, methodology, ranked[i], useAllSk);
            double gap = fit - leaderFit; // 0 for #1; negative when behind on Fit
            ranked[i].RoleRank = rank;
            ranked[i].RoleCount = n;
            ranked[i].LeaderScoreAfter = leaderAfter;
            ranked[i].GapToLeader = gap;
            map[ranked[i].Original.PlayerId] = (rank, n, leaderAfter, gap);
        }
        _roleRankCache[cacheKey] = map;
    }

    /// <summary>Fit using current ranking mode (After vs AllSk).</summary>
    public double ComputeRoleFit(Player p, string methodology, ProgressionResult res) =>
        ProgressionEngine.First23RoleFit(p, methodology, res, RankUsingAllSkills);

    void ApplyRank(ProgressionResult res, string methodology)
    {
        EnsureRoleRanks(methodology);
        bool includeTrainable = FilterTrainableOnly || (IncludeTrainable && !FilterNaturalOnly);
        string affKey =
            (FilterNaturalOnly ? "N" : "") +
            (FilterTrainableOnly ? "T" : "") +
            (includeTrainable && !FilterNaturalOnly && !FilterTrainableOnly ? "I" : "");
        if (string.IsNullOrEmpty(affKey)) affKey = includeTrainable ? "T" : "N";
        string cacheKey = methodology + "|" + affKey + "|" + (RankUsingAllSkills ? "AllSk" : "After");
        if (_roleRankCache.TryGetValue(cacheKey, out var map)
            && map.TryGetValue(res.Original.PlayerId, out var rc))
        {
            res.RoleRank = rc.Rank;
            res.RoleCount = rc.Count;
            res.LeaderScoreAfter = rc.Leader;
            res.GapToLeader = rc.Gap;
        }
    }

    /// <summary>
    /// Single allocation entry for shortlist, role ranks, First 23, exports, and grid views.
    /// Always applies efp/Settings/manual_levels.json pins for (PlayerId, methodology) when present.
    /// </summary>
    private ProgressionResult GetOrAllocate(Player p, string meth)
    {
        var key = (p.PlayerId, meth);
        return _cache.GetOrAdd(key, _ =>
        {
            var locked = ManualLevelStore.TryGet(p.PlayerId, meth);
            var forced = ForcedTargetStore.TryGet(p.PlayerId, meth); // null = role's targets
            if (locked == null && forced == null && SharedAllocations is { } shared)
                return AllocateShared(shared, _engine, p, meth);
            return locked != null
                ? _engine.Allocate(p, meth, lockedLevels: locked, forcedTargets: forced)
                : _engine.Allocate(p, meth, forcedTargets: forced);
        });
    }

    /// <summary>
    /// Tests only (null in the app): allocations shared between main windows, so each window test doesn't
    /// re-plan the same invented squad. Keyed by everything an allocation reads: the card's data, the role's
    /// definition (rules applied) and its body profile, the manager boost and the scoring model. Cards with
    /// manual levels or forced targets are never shared. Each window gets its own copy, made from the result
    /// as the engine returned it (windows write their own role ranks onto results).
    /// </summary>
    public static ConcurrentDictionary<string, ProgressionResult>? SharedAllocations { get; set; }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Player, string> _playerPrints = new();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Domain.Roles.RoleDefinition, string> _rolePrints = new();

    static string Print(string json) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json)))[..24];

    public static ProgressionResult AllocateShared(ConcurrentDictionary<string, ProgressionResult> shared,
        ProgressionEngine engine, Player p, string meth)
    {
        var role = Domain.Roles.RoleRegistry.Get(meth);
        string RolePrint(Domain.Roles.RoleDefinition r) =>
            _rolePrints.GetValue(r, d => Print(Domain.Roles.RoleRegistry.Serialize(new[] { d })));
        string body = role?.BodyCutProfile is { Length: > 0 } bp && Domain.Roles.BodyProfileRegistry.GetCut(bp) is { } cut
            ? Print(System.Text.Json.JsonSerializer.Serialize(cut)) : "";
        string starter = role?.SubOf is { Length: > 0 } so && Domain.Roles.RoleRegistry.Get(so) is { } st ? RolePrint(st) : "";
        var key = string.Join("|", _playerPrints.GetValue(p, x => Print(System.Text.Json.JsonSerializer.Serialize(x))),
            meth, role == null ? "" : RolePrint(role), starter, body, ProgressionEngine.ManagerBoost, ProgressionEngine.Scoring);
        var pristine = shared.GetOrAdd(key, _ => engine.Allocate(p, meth).Copy());
        var mine = pristine.Copy();
        mine.Original = p;
        return mine;
    }

    public void Log(string msg)
    {
        var ts = DateTime.Now.ToString("HH:mm:ss");
        StatusLog.Insert(0, $"[{ts}] {msg}");
        if (StatusLog.Count > 40) StatusLog.RemoveAt(StatusLog.Count - 1);
        StatusSummary = msg;
        StatusTimestamp = ts;
        ShowToast(msg);
    }


    public double EmptyStateOpacity => ShowEmptyState ? 1 : 0;
    public double ColumnChooserOpacity => ShowColumnChooser ? 1 : 0;
    public double HelpOverlayOpacity => ShowHelpOverlay ? 1 : 0;

    partial void OnShowEmptyStateChanged(bool value)
    {
        OnPropertyChanged(nameof(EmptyStateOpacity));
        NotifyWelcomeState();
    }

    // ---- Welcome / first run: no player file loaded yet ----

    /// <summary>True once a player file has been loaded (at least one card).</summary>
    public bool HasPlayers => _allPlayers.Count > 0;
    /// <summary>Empty state with no cards at all: show the Welcome / getting-started panel.</summary>
    public bool ShowWelcome => ShowEmptyState && !HasPlayers;
    /// <summary>Empty state while cards are loaded (filters/rules hide everything): the plain message.</summary>
    public bool ShowFilteredEmpty => ShowEmptyState && HasPlayers;

    void NotifyWelcomeState()
    {
        OnPropertyChanged(nameof(HasPlayers));
        OnPropertyChanged(nameof(ShowWelcome));
        OnPropertyChanged(nameof(ShowFilteredEmpty));
    }

    /// <summary>Feedback on the Welcome panel (e.g. "Created My players.xlsx …").</summary>
    [ObservableProperty] private string _welcomeNote = "";

    /// <summary>Tests only: use this template instead of the one shipped next to the app.</summary>
    public static string? TemplatePathOverride { get; set; }

    /// <summary>The blank player file shipped with the app (Templates/Player template.xlsx).</summary>
    public static string TemplatePath => TemplatePathOverride
        ?? Path.Combine(AppContext.BaseDirectory, "Templates", "Player template.xlsx");

    /// <summary>Tests only: use this sample file instead of the one shipped next to the app.</summary>
    public static string? SamplePlayersPathOverride { get; set; }

    /// <summary>Invented players shipped with the app (Templates/Sample players.csv), for trying it out.</summary>
    public static string SamplePlayersPath => SamplePlayersPathOverride
        ?? Path.Combine(AppContext.BaseDirectory, "Templates", "Sample players.csv");

    /// <summary>
    /// True while the invented sample players are loaded (Welcome → Try it with sample players). Shows a
    /// banner; the sample file is never remembered as the last player file, and the next start (or any
    /// real file) replaces it.
    /// </summary>
    [ObservableProperty] private bool _isSampleData;

    /// <summary>Welcome: load the invented sample players so the planner can be explored straight away.</summary>
    [RelayCommand]
    private void TrySamplePlayers()
    {
        if (!File.Exists(SamplePlayersPath))
        {
            WelcomeNote = "The sample players file is missing from the app's Templates folder. Reinstall the app to get it back.";
            return;
        }
        WelcomeNote = "";
        LoadFromPath(SamplePlayersPath, autoShortlist: true, sample: true);
    }

    /// <summary>Sample banner: leave the samples and go back to the Welcome screen.</summary>
    [RelayCommand]
    private void LeaveSamplePlayers()
    {
        SelectedRow = null;
        _allPlayers = new();
        IsSampleData = false;
        _cache.Clear();
        InvalidateRoleRanks();
        NotifyWelcomeState();
        RefreshGrid();
        Log("Sample players closed.");
    }

    /// <summary>Opens a file or folder with the system's default app (set by the window; null in tests).</summary>
    public Func<string, Task>? OpenPathAsync { get; set; }

    /// <summary>"My players.xlsx", or "My players (2).xlsx" … if taken.</summary>
    public static string NextFreeFileName(string folder, string baseName, string extension)
    {
        var path = Path.Combine(folder, baseName + extension);
        for (int n = 2; File.Exists(path); n++)
            path = Path.Combine(folder, $"{baseName} ({n}){extension}");
        return path;
    }

    /// <summary>Welcome: copy the template into Imports as "My players.xlsx" and open it.</summary>
    [RelayCommand]
    private async Task CreatePlayerFileFromTemplateAsync()
    {
        // From the sample banner: back to the Welcome screen, where the result is shown
        if (IsSampleData) LeaveSamplePlayers();
        try
        {
            if (!File.Exists(TemplatePath))
            {
                WelcomeNote = "The template file is missing from the app's Templates folder. Reinstall the app, or start your own file using the column list in the user guide.";
                return;
            }
            var imports = CsvPlayerLoader.GetImportsDirectory();
            var dest = NextFreeFileName(imports, "My players", ".xlsx");
            File.Copy(TemplatePath, dest);
            Log($"Created {dest} from the player template");
            WelcomeNote = $"Created \"{Path.GetFileName(dest)}\" in your Imports folder. Fill it in (replace the Sample rows), save it, then click Reload.";
            if (OpenPathAsync != null) await OpenPathAsync(dest);
        }
        catch (Exception ex)
        {
            WelcomeNote = $"Couldn't create the player file: {ex.Message}";
            Log($"Create player file failed: {ex.Message}");
        }
    }

    /// <summary>Welcome: open the Imports folder in the file manager.</summary>
    [RelayCommand]
    private async Task OpenImportsFolderAsync()
    {
        try
        {
            var imports = CsvPlayerLoader.GetImportsDirectory();
            if (OpenPathAsync != null) await OpenPathAsync(imports);
            else WelcomeNote = $"Imports folder: {imports}";
        }
        catch (Exception ex)
        {
            WelcomeNote = $"Couldn't open the Imports folder: {ex.Message}";
        }
    }

    /// <summary>Welcome / any time: load the newest player file in Imports again.</summary>
    [RelayCommand]
    private void ReloadPlayerFile()
    {
        var newest = CsvPlayerLoader.FindNewestPlayerFile();
        if (newest == null)
        {
            WelcomeNote = "No player file found in your Imports folder yet. Save your file there (as .xlsx, .ods or .csv) and click Reload.";
            Log("Reload: no player file found in Imports.");
            return;
        }
        WelcomeNote = "";
        LoadFromPath(newest, autoShortlist: true);
    }

    // ---- Getting started help (gear menu, Welcome panel) ----

    [ObservableProperty] private bool _showGettingStarted;
    public double GettingStartedOpacity => ShowGettingStarted ? 1 : 0;
    partial void OnShowGettingStartedChanged(bool value) => OnPropertyChanged(nameof(GettingStartedOpacity));

    [RelayCommand]
    private void ToggleGettingStarted()
    {
        ShowGettingStarted = !ShowGettingStarted;
        if (ShowGettingStarted) { ShowHelpOverlay = false; ShowColumnChooser = false; }
    }

    [RelayCommand]
    private void CloseGettingStarted() => ShowGettingStarted = false;
    partial void OnShowColumnChooserChanged(bool value) => OnPropertyChanged(nameof(ColumnChooserOpacity));
    partial void OnShowHelpOverlayChanged(bool value) => OnPropertyChanged(nameof(HelpOverlayOpacity));

    /// <summary>Startup problem with the user's files (settings/roles); shown in a dismissable banner.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStartupNotice))]
    private string _startupNotice = "";
    public bool HasStartupNotice => !string.IsNullOrWhiteSpace(StartupNotice);

    [RelayCommand]
    private void DismissStartupNotice() => StartupNotice = "";

    private async void ShowToast(string msg)
    {
        ToastMessage = msg;
        ToastVisible = true;
        ToastOpacity = 0;
        // Yield so the 0→1 opacity transition can run
        await Task.Yield();
        ToastOpacity = 1;
        try
        {
            await Task.Delay(2200);
        }
        catch { }
        if (ToastMessage != msg) return;
        ToastOpacity = 0;
        try { await Task.Delay(180); } catch { }
        if (ToastMessage == msg)
            ToastVisible = false;
    }

    private void UpdateStatusCounts(int visible)
    {
        int total = _allPlayers.Count;
        int sl = _settings.Shortlist.Count;
        int neu = _allPlayers.Count(p =>
            p.Name.StartsWith("NEW", StringComparison.OrdinalIgnoreCase)
            || (JoinedDataPresent && string.IsNullOrWhiteSpace(p.Joined)));
        int slVisible = SelectedMethodology == "Shortlist" ? visible : sl;
        int slHidden = SelectedMethodology == "Shortlist" ? Math.Max(0, sl - visible) : 0;
        StatusPillPlayers = $"{total} players";
        StatusPillShown = $"{visible} shown";
        StatusPillShortlist = slHidden > 0
            ? $"{sl} shortlisted · {slVisible} visible"
            : $"{sl} shortlisted";
        StatusPillShortlistVisible = slHidden > 0 ? $"{slHidden} filtered out" : "";
        StatusPillNew = $"{neu} new";

        // First 23 view (main pill or named profile stored in First23ByProfile)
        ShowFirst23FitPills = string.Equals(SelectedMethodology, "First 23", StringComparison.OrdinalIgnoreCase)
            || (SelectedMethodology != null && _settings.First23ByProfile.ContainsKey(SelectedMethodology));
        if (ShowFirst23FitPills)
        {
            double xi = 0, subs = 0;
            List<ShortlistEntry> entries;
            if (SelectedMethodology != null
                && _settings.First23ByProfile.TryGetValue(SelectedMethodology, out var prof)
                && prof.Count > 0)
                entries = prof;
            else if (_settings.First23.Count > 0)
                entries = _settings.First23;
            else
                entries = new List<ShortlistEntry>();

            if (entries.Count > 0)
            {
                foreach (var e in entries)
                {
                    if (ProgressionEngine.IsSubMethodology(e.Methodology))
                        subs += e.FitScore;
                    else
                        xi += e.FitScore;
                }
            }
            else
            {
                foreach (var r in Rows)
                {
                    double fit = r.FitScore;
                    if (ProgressionEngine.IsSubMethodology(r.Methodology))
                        subs += fit;
                    else
                        xi += fit;
                }
            }
            StatusPillFirst23Xi = $"XI Fit {xi:0.00}";
            StatusPillFirst23Subs = $"Subs Fit {subs:0.00}";
            StatusPillFirst23Total = $"Total Fit {xi + subs:0.00}";
        }
        else
        {
            StatusPillFirst23Xi = "";
            StatusPillFirst23Subs = "";
            StatusPillFirst23Total = "";
        }

        StatusCounts = slHidden > 0
            ? $"{total} players · {visible} shown · {sl} shortlisted · {slVisible} visible · {slHidden} filtered out · {neu} new"
            : $"{total} players · {visible} shown · {sl} shortlisted · {neu} new";
        if (ShowFirst23FitPills)
            StatusCounts += $" · {StatusPillFirst23Xi} · {StatusPillFirst23Subs} · {StatusPillFirst23Total}";
    }


    /// <summary>
    /// Role radar spokes: position P0 attributes first (true floors for the methodology),
    /// then top weighted attrs to fill up to 7 spokes. Combined PC+Balance keys skipped.
    /// </summary>
    public static string[] RadarSpokesFor(string methodology, Player? player = null)
    {
        string m = methodology ?? "";
        var floors = player != null
            ? ProgressionEngine.GetEffectiveP0Floors(player, m)
            : ProgressionEngine.GetP0Floors(m);
        var weights = ProgressionEngine.GetWeights(m);

        // Fallback shape seeds when a role has few/no scalar P0 keys
        string[] seed = m.StartsWith("GK", StringComparison.OrdinalIgnoreCase)
            ? new[] { "gk_awareness", "gk_reflexes", "gk_reach", "gk_catching", "gk_parrying", "jumping" }
            : m is "CB" ? new[] { "def_awareness", "tackling", "physical_contact", "jumping", "heading", "speed" }
            : m is "LB" or "RB" ? new[] { "speed", "acceleration", "def_awareness", "tackling", "stamina", "lofted_pass" }
            : m is "DMF-Def" or "DMFv2" ? new[] { "def_awareness", "tackling", "aggression", "physical_contact", "stamina" }
            : m is "DMF-Pass" or "DMF-Imp" or "DMF" ? new[] { "lofted_pass", "low_pass", "def_awareness", "physical_contact", "speed" }
            : m is "AMF" or "AMF-Imp" or "AMF-Sub" or "CMF" or "CMF-Sub" ? new[] { "low_pass", "lofted_pass", "finishing", "tight_possession", "acceleration" }
            : m is "LMF-Def" or "LMF-Def-Sub" or "RMF-Def" or "RMF-Def-Sub" ? new[] { "def_awareness", "tackling", "def_engagement", "speed", "acceleration", "physical_contact", "lofted_pass" }
            : m is "LMF" or "RMF" or "LMF-Imp" or "RMF-Imp" ? new[] { "speed", "acceleration", "dribbling", "finishing", "curl", "ball_control" }
            : m is "LWF" or "RWF" or "LWF-Imp" or "RWF-Imp" or "LWF-Sub" or "RWF-Sub" ? new[] { "speed", "acceleration", "dribbling", "finishing", "kicking_power" }
            : m is "SS" or "SS-Imp" ? new[] { "finishing", "acceleration", "tight_possession", "low_pass", "speed" }
            : m is "CF-Trgt" ? new[] { "heading", "physical_contact", "jumping", "finishing", "att_awareness" }
            : m is "CF-Pchr" or "CF-Sub" or "CF" ? new[] { "finishing", "acceleration", "speed", "att_awareness", "kicking_power" }
            : new[] { "speed", "acceleration", "finishing", "low_pass", "def_awareness", "physical_contact" };

        var ordered = new List<string>();
        // 1) Real P0 floors for this position (highest floor first)
        foreach (var kv in floors
                     .Where(kv => kv.Value > 0 && !kv.Key.Contains('+') && !kv.Key.Contains(' '))
                     .OrderByDescending(kv => kv.Value))
        {
            if (ordered.Count >= 7) break;
            if (!ordered.Any(x => x.Equals(kv.Key, StringComparison.OrdinalIgnoreCase)))
                ordered.Add(kv.Key);
        }
        // 2) Seed attrs that are weighted or already role-typical
        foreach (var a in seed)
        {
            if (ordered.Count >= 7) break;
            if (!ordered.Any(x => x.Equals(a, StringComparison.OrdinalIgnoreCase)))
                ordered.Add(a);
        }
        // 3) Fill from highest weights
        foreach (var kv in weights.OrderByDescending(kv => kv.Value))
        {
            if (ordered.Count >= 7) break;
            if (kv.Value <= 0) continue;
            if (!ordered.Any(x => x.Equals(kv.Key, StringComparison.OrdinalIgnoreCase)))
                ordered.Add(kv.Key);
        }
        return ordered.Count >= 3 ? ordered.ToArray() : seed;
    }

    static string RadarLabel(string attr) => attr switch
    {
        "def_awareness" => "Def awr",
        "def_engagement" => "Def eng",
        "physical_contact" => "Phys",
        "att_awareness" => "Att awr",
        "tight_possession" => "Tight pos",
        "ball_control" => "Ball ctrl",
        "kicking_power" => "Kick pwr",
        "lofted_pass" => "Lofted",
        "low_pass" => "Low pass",
        "gk_awareness" => "GK awr",
        "gk_reflexes" => "Reflexes",
        "gk_reach" => "Reach",
        "gk_catching" => "Handling",
        "gk_parrying" => "Parry",
        _ => attr.Replace('_', ' ')
    };

    /// <summary>Normalize raw 1–99 stat to 0–1 for radar geometry (floor 55, ceiling 99).</summary>
    static double RadarNorm(int v)
    {
        const double lo = 55, hi = 99;
        return Math.Clamp((v - lo) / (hi - lo), 0, 1);
    }

    int AttrAfter(ProgressionResult? res, string attr)
    {
        if (res?.Trained?.Attributes == null) return 0;
        return res.Trained.Attributes.TryGetValue(attr, out var v) ? v : 0;
    }

    void RebuildRadar()
    {
        if (SelectedRow?.Result == null)
        {
            RadarLabels = Array.Empty<string>();
            RadarValuesA = Array.Empty<double>();
            RadarValuesB = Array.Empty<double>();
            RadarValuesP0 = Array.Empty<double>();
        }
        else
        {
            var meth = SelectedRow.Methodology;
            var floors = ProgressionEngine.GetEffectiveP0Floors(SelectedRow.Player, meth);
            var spokes = RadarSpokesFor(meth, SelectedRow.Player);
            var labels = new List<string>(spokes.Length);
            var na = new List<double>(spokes.Length);
            var nb = new List<double>(spokes.Length);
            var np = new List<double>(spokes.Length);
            var resA = SelectedRow.Result;
            var resB = CompareRow?.Result;
            // Prefer B allocated on same methodology for fair shape compare
            if (CompareRow != null && !string.Equals(CompareRow.Methodology, meth, StringComparison.OrdinalIgnoreCase))
                resB = GetOrAllocate(CompareRow.Player, meth);

            foreach (var attr in spokes)
            {
                int a = AttrAfter(resA, attr);
                int b = resB != null ? AttrAfter(resB, attr) : 0;
                int p0 = floors.TryGetValue(attr, out var fl) ? fl : 0;
                labels.Add(RadarLabel(attr));
                na.Add(RadarNorm(a));
                nb.Add(RadarNorm(b));
                // Only position-relevant P0 floors (0 = no target mark on this spoke)
                np.Add(p0 > 0 ? RadarNorm(p0) : 0);
            }
            RadarLabels = labels;
            RadarValuesA = na;
            RadarValuesB = nb;
            RadarValuesP0 = np;
        }
        OnPropertyChanged(nameof(RadarLabels));
        OnPropertyChanged(nameof(RadarValuesA));
        OnPropertyChanged(nameof(RadarValuesB));
        OnPropertyChanged(nameof(RadarValuesP0));
        OnPropertyChanged(nameof(RadarShowB));
        OnPropertyChanged(nameof(RadarHasData));
        OnPropertyChanged(nameof(RadarTitle));
    }

    private void RebuildCompareGaps()
    {
        RebuildRadar();
        CompareGaps.Clear();
        CompareRoleGaps.Clear();
        CompareWinsA = 0;
        CompareWinsB = 0;
        KeyStatsSumA = 0;
        KeyStatsSumB = 0;
        KeyStatsShareA = 50;
        KeyStatsShareB = 50;
        KeyStatsDuelLabel = "";
        CompareSummaryText = "";
        CompareVerdict = "Pin a player with Compare (P), then select another.";

        if (SelectedRow?.Result == null || CompareRow?.Result == null)
        {
            OnPropertyChanged(nameof(HasComparePair));
            OnPropertyChanged(nameof(HasCompareRoleGaps));
            OnPropertyChanged(nameof(HasOtherDiffs));
            OnPropertyChanged(nameof(OtherDiffHeader));
            return;
        }

        var a = SelectedRow.Result.Trained;
        var b = CompareRow.Result.Trained;

        // Role for relevance: prefer selected player's methodology
        string role = SelectedRow.Methodology;
        if (string.IsNullOrEmpty(role) || role is "All" or "Shortlist")
            role = CompareRow.Methodology;
        var weights = ProgressionEngine.GetWeights(role);
        if (weights.Count == 0)
        {
            var parent = role.Replace("-Sub", "");
            if (parent != role) weights = ProgressionEngine.GetWeights(parent);
        }

        // Highest weight first — these are the position-critical stats
        var roleAttrs = weights
            .OrderByDescending(kv => kv.Value)
            .Select(kv => kv.Key)
            .ToList();

        int winsA = 0, winsB = 0, ties = 0;
        var roleSet = new HashSet<string>(roleAttrs, StringComparer.OrdinalIgnoreCase);

        foreach (var attr in roleAttrs)
        {
            int va = a.GetAttr(attr);
            int vb = b.GetAttr(attr);
            if (va > vb) winsA++;
            else if (vb > va) winsB++;
            else ties++;
            CompareRoleGaps.Add(new CompareGapRow
            {
                Attr = attr.Replace('_', ' '),
                ValueA = va,
                ValueB = vb
            });
        }

        // Other attributes that differ (not already in role list)
        foreach (var attr in a.Attributes.Keys.OrderBy(x => x))
        {
            if (roleSet.Contains(attr)) continue;
            int va = a.GetAttr(attr);
            int vb = b.GetAttr(attr);
            if (va == vb) continue;
            if (va > vb) winsA++;
            else winsB++;
            CompareGaps.Add(new CompareGapRow
            {
                Attr = attr.Replace('_', ' '),
                ValueA = va,
                ValueB = vb
            });
        }

        CompareWinsA = winsA;
        CompareWinsB = winsB;

        // Key-stats duel: sum of all position-weighted attrs for each player
        KeyStatsSumA = CompareRoleGaps.Sum(g => g.ValueA);
        KeyStatsSumB = CompareRoleGaps.Sum(g => g.ValueB);
        int keyTotal = KeyStatsSumA + KeyStatsSumB;
        if (keyTotal <= 0)
        {
            KeyStatsShareA = 50;
            KeyStatsShareB = 50;
        }
        else
        {
            KeyStatsShareA = 100.0 * KeyStatsSumA / keyTotal;
            KeyStatsShareB = 100.0 * KeyStatsSumB / keyTotal;
        }
        KeyStatsDuelLabel =
            $"A {KeyStatsSumA} ({KeyStatsShareA:F1}%)  ·  B {KeyStatsSumB} ({KeyStatsShareB:F1}%)";
        OnPropertyChanged(nameof(KeyStarLengthA));
        OnPropertyChanged(nameof(KeyStarLengthB));

        string nameA = SelectedRow.DisplayName;
        string nameB = CompareRow.DisplayName;
        string roleLabel = role;
        CompareSummaryText =
            $"Role {roleLabel}: A {CompareRoleGaps.Count(r => r.AWins)}–{CompareRoleGaps.Count(r => r.BWins)}  ·  " +
            $"All attrs A {winsA}–{winsB}  ·  After {SelectedRow.ScoreAfter:F1} vs {CompareRow.ScoreAfter:F1}";
        if (SelectedRow.ScoreAfter > CompareRow.ScoreAfter)
            CompareVerdict = $"{nameA} leads on After score ({roleLabel})";
        else if (CompareRow.ScoreAfter > SelectedRow.ScoreAfter)
            CompareVerdict = $"{nameB} leads on After score ({roleLabel})";
        else
            CompareVerdict = $"After scores tied ({roleLabel})";

        OnPropertyChanged(nameof(HasComparePair));
        OnPropertyChanged(nameof(HasCompareRoleGaps));
        OnPropertyChanged(nameof(HasOtherDiffs));
        OnPropertyChanged(nameof(OtherDiffHeader));
        OnPropertyChanged(nameof(KeyStarLengthA));
        OnPropertyChanged(nameof(KeyStarLengthB));
        OnPropertyChanged(nameof(RadarShowB));
        OnPropertyChanged(nameof(RadarHasData));
        OnPropertyChanged(nameof(RadarTitle));
    }

    [RelayCommand]
    private async Task LoadCsvAsync()
    {
        var path = await _filePicker.PickCsvAsync();
        if (string.IsNullOrEmpty(path))
        {
            path = _settings.LastCsvPath;
            if (path == null || !File.Exists(path))
                path = CsvPlayerLoader.FindNewestPlayerFile();
            if (path == null)
            {
                Log("No player file selected or available.");
                ShowEmptyState = true;
                EmptyStateText = "No player file loaded.\nClick Load file to choose a CSV, XLS, XLSX or ODS file.";
                return;
            }
            Log($"Dialog cancelled — reloading {Path.GetFileName(path)}");
        }
        LoadFromPath(path, autoShortlist: true);
    }

    [RelayCommand]
    private void Refresh() => RefreshGrid();

    public void LoadFromPath(string path, bool autoShortlist = false, bool sample = false)
    {
        try
        {
            var loader = new CsvPlayerLoader();
            _allPlayers = loader.Load(path);
            IsSampleData = sample && _allPlayers.Count > 0;
            NotifyWelcomeState();
            if (_allPlayers.Count > 0) WelcomeNote = "";
            _cache.Clear();
            InvalidateRoleRanks();
            RebuildMetaFilterValues();
            AttributeRuleFields = AttributeRules.FieldsFor(_allPlayers);
            JoinedDataPresent = _allPlayers.Any(p => !string.IsNullOrWhiteSpace(p.Joined));
            if (!sample)
            {
                _settings.LastCsvPath = path;
                _settings.Save();
            }
            ShowEmptyState = false;
            Log(sample
                ? $"Loaded {_allPlayers.Count} invented sample players (not your cards)"
                : $"Loaded {_allPlayers.Count} players from {Path.GetFileName(path)}");
            int boosted = _allPlayers.Count(p => p.Boosters.Count > 0);
            if (boosted > 0) Log($"Card boosters: {boosted} player(s) have a booster (+{BoosterService.BonusPerAttribute} in-match per boosted attribute)");
            foreach (var w in loader.Warnings) Log(w);
            if (autoShortlist)
            {
                // Precompute every role shortlist + rebuild First23 profiles on load
                Log("Player file loaded — building all shortlists and First 23…");
                _ = BuildAllShortlists();
            }
            else
                RefreshGrid();
        }
        catch (Exception ex)
        {
            Log($"Load error: {ex.Message}");
            ShowEmptyState = true;
            EmptyStateText = $"Load failed: {ex.Message}\nClick Load file to try again.";
        }
    }

    private void RefreshGrid()
    {
        Rows.Clear();
        if (_allPlayers.Count == 0)
        {
            ShowEmptyState = true;
            EmptyStateText = "No player file loaded.\nClick Load file to get started.";
            UpdateStatusCounts(0);
            return;
        }

        // Single source of truth: search + meta + playstyle + First23 setup filters
        IEnumerable<Player> filtered = _allPlayers.Where(MatchesSearchFilters);

        string meth = SelectedMethodology;
        var built = new List<PlayerRow>();

        if (meth == "Shortlist" || meth == "First 23")
        {
            if (meth == "First 23")
                PruneFirst23AgainstSlots();
            var list = meth == "First 23" ? _settings.First23 : _settings.Shortlist;
            var rankReady = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in list)
            {
                var p = _allPlayers.FirstOrDefault(x => x.PlayerId == entry.PlayerId);
                if (p == null) continue;
                if (!MatchesSearchFilters(p)) continue; // meta / playstyle / search apply to shortlist views too
                var res = GetOrAllocate(p, entry.Methodology);
                if (!MatchesRoleAttributeRules(p, entry.Methodology, res)) continue;
                if (rankReady.Add(entry.Methodology))
                    EnsureRoleRanks(entry.Methodology, force: true);
                ApplyRank(res, entry.Methodology);
                string reason = entry.SelectionReason;
                if (string.IsNullOrWhiteSpace(reason) && meth == "First 23")
                {
                    double fit = RankUsingAllSkills || entry.FitScore <= 0
                        ? ComputeRoleFit(p, entry.Methodology, res)
                        : entry.FitScore;
                    reason = ProgressionEngine.BuildFirst23Justification(
                        p, res.Trained ?? p, entry.Methodology, res, fit, entry.FitGapToNext);
                }
                built.Add(new PlayerRow
                {
                    Player = p,
                    Methodology = entry.Methodology,
                    Result = res,
                    SelectionReason = reason ?? "",
                    FitScore = Math.Round(
                        RankUsingAllSkills || entry.FitScore <= 0
                            ? ComputeRoleFit(p, entry.Methodology, res)
                            : entry.FitScore, 2),
                    FitScoreAllSkills = Math.Round(
                        ProgressionEngine.First23RoleFit(p, entry.Methodology, res, useAllSkillsScore: true), 2),
                    FitGapToNext = entry.FitGapToNext
                });
            }
            if (built.Count == 0)
            {
                ShowEmptyState = true;
                EmptyStateText = (meth == "First 23"
                    ? "First 23 is empty.\nUse Shortlist ▾ → Build First 23."
                    : "Shortlist is empty.\nClick Build All Shortlists for top 4 per role.") + RulesEmptyHint;
            }
            else ShowEmptyState = false;
        }
        else if (meth == "All")
        {
            foreach (var p in filtered)
            {
                string m = p.Position;
                if (string.IsNullOrWhiteSpace(m) || !ProgressionEngine.AllMethodologies.Contains(m))
                    m = "CMF";
                if (!MatchesChipFilters(p, m)) continue;
                var resAll = GetOrAllocate(p, m);
                if (!MatchesRoleAttributeRules(p, m, resAll)) continue;
                ApplyRank(resAll, m);
                built.Add(new PlayerRow
                {
                    Player = p,
                    Methodology = m,
                    Result = resAll,
                    FitScore = Math.Round(ComputeRoleFit(p, m, resAll), 2),
                    FitScoreAllSkills = Math.Round(
                        ProgressionEngine.First23RoleFit(p, m, resAll, useAllSkillsScore: true), 2)
                });
            }
            ShowEmptyState = built.Count == 0;
            if (ShowEmptyState) EmptyStateText = "No players match filters." + RulesEmptyHint;
        }
        else
        {
            foreach (var p in filtered)
            {
                if (!MatchesChipFilters(p, meth)) continue; // Natural/Trainable/New/Pts chips apply on role lists (e.g. LB-Def)
                {
                    var res = GetOrAllocate(p, meth);
                    if (!MatchesRoleAttributeRules(p, meth, res)) continue;
                    built.Add(new PlayerRow
                    {
                        Player = p,
                        Methodology = meth,
                        Result = res,
                        FitScore = Math.Round(ComputeRoleFit(p, meth, res), 2),
                        FitScoreAllSkills = Math.Round(
                            ProgressionEngine.First23RoleFit(p, meth, res, useAllSkillsScore: true), 2)
                    });
                }
            }
            EnsureRoleRanks(meth, force: true);
            foreach (var row in built)
                if (row.Result != null) ApplyRank(row.Result, meth);
            ShowEmptyState = built.Count == 0;
            if (ShowEmptyState) EmptyStateText = $"No players for {meth}.\nAdjust Natural/Trainable filters or clear search." + RulesEmptyHint;
        }

        // Chip filters always apply (incl. Shortlist / First 23) so Natural/Trainable work as labeled.
        IEnumerable<PlayerRow> rows = built;
        {
            rows = rows.Where(RowPassesAffinityChips);
            // New / Not New chips: OR when any selected; neither → no newness filter
            if (FilterNewOnly || FilterNotNew)
                rows = rows.Where(r => (FilterNewOnly && r.IsNew) || (FilterNotNew && !r.IsNew));
            if (FilterHasPoints || FilterNoPoints)
                rows = rows.Where(r => (FilterHasPoints && r.HasPoints) || (FilterNoPoints && !r.HasPoints));
        }

        // Sort: preferred column, else role order for Shortlist/All
        rows = ApplySort(rows, meth);

        foreach (var r in rows) Rows.Add(r);
        UpdateStatusCounts(Rows.Count);
        if (!ShowEmptyState)
            Log($"Grid: {Rows.Count} rows · {meth}");
    }

    private IEnumerable<PlayerRow> ApplySort(IEnumerable<PlayerRow> rows, string meth)
    {
        bool asc = LastSortAscending;
        IOrderedEnumerable<PlayerRow>? ordered = null;

        switch (LastSortColumn)
        {
            case "Name":
                ordered = asc ? rows.OrderBy(r => r.Player.Name) : rows.OrderByDescending(r => r.Player.Name);
                break;
            case "Gap":
                ordered = asc
                    ? rows.OrderBy(r => r.GapToLeader).ThenBy(r => r.RoleRank <= 0 ? int.MaxValue : r.RoleRank)
                    : rows.OrderByDescending(r => r.GapToLeader).ThenBy(r => r.RoleRank <= 0 ? int.MaxValue : r.RoleRank);
                break;
            case "Rank":
                ordered = asc
                    ? rows.OrderBy(r => r.RoleRank <= 0 ? int.MaxValue : r.RoleRank).ThenBy(r => MethodOrderIndex(r.Methodology))
                    : rows.OrderByDescending(r => r.RoleRank).ThenBy(r => MethodOrderIndex(r.Methodology));
                break;
            case "Role" when meth == "First 23":
                ordered = asc
                    ? rows.OrderBy(r => First23SortKey(r.Methodology)).ThenBy(r => MethodOrderIndex(r.Methodology)).ThenByDescending(r => r.FitScore)
                    : rows.OrderByDescending(r => First23SortKey(r.Methodology)).ThenBy(r => MethodOrderIndex(r.Methodology)).ThenByDescending(r => r.FitScore);
                break;
            case "Role":
                ordered = asc
                    ? rows.OrderBy(r => MethodOrderIndex(r.Methodology)).ThenBy(r => r.RoleRank <= 0 ? int.MaxValue : r.RoleRank)
                    : rows.OrderByDescending(r => MethodOrderIndex(r.Methodology)).ThenBy(r => r.RoleRank <= 0 ? int.MaxValue : r.RoleRank);
                break;
            case "Aff":
                ordered = asc ? rows.OrderBy(r => r.Affinity) : rows.OrderByDescending(r => r.Affinity);
                break;
            case "Spark":
                ordered = asc ? rows.OrderBy(r => r.ScoreBefore).ThenBy(r => r.ScoreAfter)
                              : rows.OrderByDescending(r => r.ScoreBefore).ThenByDescending(r => r.ScoreAfter);
                break;
            case "Gain":
                ordered = asc ? rows.OrderBy(r => r.Gain) : rows.OrderByDescending(r => r.Gain);
                break;
            case "Def":
                ordered = asc ? rows.OrderBy(r => r.Deficit) : rows.OrderByDescending(r => r.Deficit);
                break;
            case "Pts":
                ordered = asc ? rows.OrderBy(r => r.Player.ProgressionPoints) : rows.OrderByDescending(r => r.Player.ProgressionPoints);
                break;
            case "Pos":
                ordered = asc ? rows.OrderBy(r => r.Player.Position) : rows.OrderByDescending(r => r.Player.Position);
                break;
            case "RSk":
                ordered = asc ? rows.OrderBy(r => r.RelevantSkillCount) : rows.OrderByDescending(r => r.RelevantSkillCount);
                break;
            case "RSkW":
                ordered = asc ? rows.OrderBy(r => r.RelevantSkillWeight) : rows.OrderByDescending(r => r.RelevantSkillWeight);
                break;
            case "Style":
                ordered = asc ? rows.OrderBy(r => r.Player.Playstyle) : rows.OrderByDescending(r => r.Player.Playstyle);
                break;
            case "Nation":
                ordered = asc ? rows.OrderBy(r => r.Player.Nationality) : rows.OrderByDescending(r => r.Player.Nationality);
                break;
            case "League":
                ordered = asc ? rows.OrderBy(r => r.Player.League) : rows.OrderByDescending(r => r.Player.League);
                break;
            case "Team":
                ordered = asc ? rows.OrderBy(r => r.Player.Team ?? "") : rows.OrderByDescending(r => r.Player.Team ?? "");
                break;
            case "H":
                ordered = asc ? rows.OrderBy(r => r.Player.Height) : rows.OrderByDescending(r => r.Player.Height);
                break;
            case "Fit":
                // Optional column sort only — RoleRank is assigned by Fit (or FitSk) in EnsureRoleRanks
                ordered = asc ? rows.OrderBy(r => r.FitScore) : rows.OrderByDescending(r => r.FitScore);
                break;
            case "AllSk":
                ordered = asc ? rows.OrderBy(r => r.ScoreAfterAllSkills) : rows.OrderByDescending(r => r.ScoreAfterAllSkills);
                break;
            case "FitSk":
                ordered = asc ? rows.OrderBy(r => r.FitScoreAllSkills) : rows.OrderByDescending(r => r.FitScoreAllSkills);
                break;
            case "Skills":
                ordered = asc ? rows.OrderBy(r => r.SkillsSummary) : rows.OrderByDescending(r => r.SkillsSummary);
                break;
            case "After":
            default:
                // Shortlist/All default: role order then After desc (unless user chose explicit After + asc)
                // No sort column chosen (default, or third header click) → the view's natural order
                if (meth is "First 23" && string.IsNullOrEmpty(LastSortColumn))
                {
                    // XI then bench: GK, CB, LB, RB, DMF … CF, then GK-Sub, CB-Sub … CF-Sub
                    // (the Role header still gives the paired order, GK, GK-Sub, CB, CB-Sub …)
                    ordered = rows.OrderBy(r => First23XiThenBenchKey(r.Methodology))
                        .ThenBy(r => MethodOrderIndex(r.Methodology))
                        .ThenByDescending(r => r.FitScore);
                }
                else if (meth is not ("Shortlist" or "All" or "First 23") && string.IsNullOrEmpty(LastSortColumn))
                {
                    // Single-role table: default to rank order (#1 first). Rank = role Fit (see EnsureRoleRanks).
                    ordered = rows.OrderBy(r => r.RoleRank <= 0 ? int.MaxValue : r.RoleRank)
                        .ThenByDescending(r => r.ScoreAfter);
                }
                else if (meth is "Shortlist" && string.IsNullOrEmpty(LastSortColumn))
                {
                    ordered = rows.OrderBy(r => MethodOrderIndex(r.Methodology))
                        .ThenBy(r => r.RoleRank <= 0 ? int.MaxValue : r.RoleRank);
                }
                else if (meth is "All" && string.IsNullOrEmpty(LastSortColumn))
                {
                    ordered = rows.OrderBy(r => MethodOrderIndex(r.Methodology)).ThenByDescending(r => r.ScoreAfter);
                }
                else
                {
                    ordered = asc ? rows.OrderBy(r => r.ScoreAfter) : rows.OrderByDescending(r => r.ScoreAfter);
                }
                break;
        }
        return ordered ?? rows;
    }

    /// <summary>Header-strip label with optional ▲/▼ for the active sort column.</summary>
    public string SortHeaderLabel(string column)
    {
        if (!string.Equals(LastSortColumn, column, StringComparison.OrdinalIgnoreCase))
            return column;
        return LastSortAscending ? column + " ↑" : column + " ↓";
    }

    partial void OnLastSortColumnChanged(string value) => OnPropertyChanged(nameof(SortHeaderVersion));
    partial void OnLastSortAscendingChanged(bool value) => OnPropertyChanged(nameof(SortHeaderVersion));

    /// <summary>Bump to force header label refresh after sort.</summary>
    public int SortHeaderVersion =>
        (LastSortColumn?.GetHashCode() ?? 0) ^ (LastSortAscending ? 1 : 2);

    [RelayCommand]
    private void SetSort(string? column)
    {
        if (string.IsNullOrEmpty(column)) return;
        // Header clicks cycle: descending → ascending → no sort (the view's natural order)
        if (!string.Equals(LastSortColumn, column, StringComparison.OrdinalIgnoreCase))
        {
            LastSortColumn = column;
            LastSortAscending = false;
        }
        else if (!LastSortAscending)
            LastSortAscending = true;
        else
        {
            LastSortColumn = "";
            LastSortAscending = false;
        }
        _settings.LastSortColumn = LastSortColumn;
        _settings.LastSortAscending = LastSortAscending;
        _settings.Save();
        RefreshGrid();
    }

    [RelayCommand]
    private void JumpToRole(string? role)
    {
        if (string.IsNullOrEmpty(role)) return;
        SelectedMethodology = role;
    }

    [RelayCommand]
    private void AddToShortlist()
    {
        if (SelectedRow == null) return;
        AddRowToShortlist(SelectedRow);
    }

    private void AddRowToShortlist(PlayerRow row)
    {
        if (_settings.Shortlist.Any(x => x.PlayerId == row.Player.PlayerId && x.Methodology == row.Methodology))
        {
            Log("Already on shortlist.");
            return;
        }
        _settings.Shortlist.Add(new ShortlistEntry { PlayerId = row.Player.PlayerId, Methodology = row.Methodology });
        _settings.Save();
        Log($"Added {row.Player.Name} ({row.Methodology})");
        if (SelectedMethodology == "Shortlist") RefreshGrid();
        else UpdateStatusCounts(Rows.Count);
    }

    /// <summary>Bulk-add currently selected rows (passed from view).</summary>
    public void BulkAddToShortlist(IEnumerable<PlayerRow> rows)
    {
        int n = 0;
        foreach (var row in rows.Distinct())
        {
            if (_settings.Shortlist.Any(x => x.PlayerId == row.Player.PlayerId && x.Methodology == row.Methodology))
                continue;
            _settings.Shortlist.Add(new ShortlistEntry { PlayerId = row.Player.PlayerId, Methodology = row.Methodology });
            n++;
        }
        if (n > 0)
        {
            _settings.Save();
            Log($"Bulk-added {n} to shortlist");
            if (SelectedMethodology == "Shortlist") RefreshGrid();
            else UpdateStatusCounts(Rows.Count);
        }
        else Log("Nothing new to add.");
    }

    [RelayCommand]
    private void BuildShortlist()
    {
        if (SelectedMethodology is "All" or "Shortlist")
        {
            Log("Select a specific methodology, or use Build All.");
            return;
        }
        BuildShortlistFor(SelectedMethodology, switchToShortlist: true);
    }

    CancellationTokenSource? _autoRebuildCts;

    /// <summary>
    /// Debounced rebuild of all role shortlists + First23 when filters change.
    /// Allocation cache is reused so only membership/ranking work re-runs.
    /// </summary>
    void ScheduleAutoRebuildShortlists(string reason)
    {
        if (_allPlayers.Count == 0) return;
        _autoRebuildCts?.Cancel();
        _autoRebuildCts = new CancellationTokenSource();
        var token = _autoRebuildCts.Token;
        _ = AutoRebuildShortlistsAsync(token, reason);
    }

    /// <summary>Filter-change rebuilds still waiting out their delay (see <see cref="HasPendingWork"/>).</summary>
    int _pendingAutoRebuilds;

    /// <summary>
    /// True while anything is still to happen: a build running, a rebuild queued for when it ends, or a
    /// filter-change rebuild waiting out its 450 ms delay. Tests wait for this instead of a fixed pause.
    /// </summary>
    public bool HasPendingWork => IsBusy || RebuildQueued || _pendingAutoRebuilds > 0;

    async Task AutoRebuildShortlistsAsync(CancellationToken token, string reason)
    {
        _pendingAutoRebuilds++;
        try
        {
            await Task.Delay(450, token);
            if (token.IsCancellationRequested || _allPlayers.Count == 0) return;
            if (IsBusy)
            {
                // Never drop the change: rebuild once the running build finishes
                RequestRebuildWhenIdle($"Filters changed ({reason})");
                return;
            }
            Log($"Filters changed ({reason}) — rebuilding shortlists…");
            await BuildAllShortlists();
        }
        catch (TaskCanceledException) { }
        catch (Exception ex)
        {
            Log($"Auto-rebuild shortlists: {ex.Message}");
        }
        finally { _pendingAutoRebuilds--; }
    }

    [RelayCommand]
    private async Task BuildAllShortlists()
    {
        if (_allPlayers.Count == 0) return;
        if (IsBusy)
        {
            RequestRebuildWhenIdle("Build all requested");
            return;
        }

        IsBusy = true;
        BusyMessage = "Building shortlists…";
        try
        {
            await Task.Yield(); // let progress bar paint

            var includeTrainable = IncludeTrainable && !FilterNaturalOnly;
            // Full toolbar/meta/playstyle/search filters on the candidate pool
            var players = _allPlayers.Where(MatchesSearchFilters).ToList();
            if (players.Count == 0)
            {
                Log("Build all: no players match current filters — shortlist unchanged.");
                return;
            }
            Log($"Build all: candidate pool {players.Count} player(s) after filters");

            var depthMap = new Dictionary<string, int>(_settings.BuildDepth);
            var methodologies = ProgressionEngine.ShortlistMethodologies.ToArray();
            int rolesDone = 0, rolesShown = 0;
            bool shortlistStage = true;
            BusyMessage = $"Building shortlists — 0 of {methodologies.Length} roles…";
            // Reports arrive on the UI thread, possibly out of order; never step back or overwrite a later stage
            IProgress<int> progress = new Progress<int>(n =>
            {
                if (!shortlistStage || n <= rolesShown) return;
                rolesShown = n;
                BusyMessage = $"Building shortlists — {n} of {methodologies.Length} roles…";
            });

            var bag = await Task.Run(() =>
            {
                var local = new ConcurrentBag<(string pid, string meth)>();
                Parallel.ForEach(methodologies, meth =>
                {
                    int depth = depthMap.GetValueOrDefault(meth, 4);
                    var candidates = players.Where(p => MatchesShortlistBuildFilters(p, meth));
                    // Per base name keep the card with best After for this role (not highest Overall)
                    var scored = candidates
                        .Select(p => GetOrAllocate(p, meth))
                        .GroupBy(r => PlayerName.BaseName(r.Original.Name))
                        .Select(g => g
                            .OrderByDescending(r => r.ScoreAfter)
                            .ThenByDescending(r => r.Original.Overall)
                            .First())
                        .OrderByDescending(r => r.ScoreAfter)
                        .Take(depth);
                    foreach (var r in scored)
                        local.Add((r.Original.PlayerId, meth));
                    progress.Report(Interlocked.Increment(ref rolesDone));
                });
                return local;
            });
            shortlistStage = false;

            _settings.Shortlist.Clear();
            int total = 0;
            foreach (var item in bag.OrderBy(x => MethodOrderIndex(x.meth))
                                    .ThenByDescending(x =>
                                    {
                                        var p = _allPlayers.FirstOrDefault(pl => pl.PlayerId == x.pid);
                                        return p == null ? 0 : GetOrAllocate(p, x.meth).ScoreAfter;
                                    }))
            {
                if (!_settings.Shortlist.Any(s => s.PlayerId == item.pid && s.Methodology == item.meth))
                {
                    _settings.Shortlist.Add(new ShortlistEntry { PlayerId = item.pid, Methodology = item.meth });
                    total++;
                }
            }

            _settings.Save();
            InvalidateRoleRanks();
            Log($"Auto-shortlist: top 4 × {methodologies.Length} roles = {total} entries (filters applied)");

            // Each First 23 profile is an independent squad — rebuild all of them
            var profiles = First23SlotsStore.ListProfiles();
            Log($"Build all: rebuilding {profiles.Count} First 23 profile(s)…");
            int profileNo = 0;
            foreach (var (pid, pname) in profiles)
            {
                profileNo++;
                BusyMessage = $"Building First 23 — profile {profileNo} of {profiles.Count}: {pname}…";
                await BuildFirst23ForProfile(pid, switchView: false, manageBusy: false,
                    busyMessage: BusyMessage);
            }
            // Keep the view the user is on now (they may have moved during the build), not the one at the start;
            // filter-driven rebuilds must not jump to First 23
            var keepMeth = SelectedMethodology;
            var keepNav = SelectedNavId;
            LoadActiveFirst23IntoView();

            // Restore role view (AutoRebuild from toolbar filters) unless user was already on First 23
            if (!string.IsNullOrWhiteSpace(keepMeth))
                SelectedMethodology = keepMeth;
            if (!string.IsNullOrWhiteSpace(keepNav))
                SelectedNavId = keepNav;
            SyncRoleNavSelection(SelectedMethodology);
            RefreshGrid();
            Log($"Build all: First 23 profiles updated ({profiles.Count}). Active: {First23SlotsStore.GetActiveProfileName()}. Stayed on view: {SelectedMethodology}.");
        }
        finally
        {
            IsBusy = false;
            BusyMessage = "";
            // Always refresh the active view with current filters after a full rebuild
            RefreshGrid();
        }
    }

    /// <summary>
    /// At most one PlayerId per BaseName across First 23. When several versions of the same
    /// name hold seats, keep the seat with the largest Fit replacement gap (starters preferred).
    /// </summary>
    private void EnforceUniqueBaseNamesAcrossSquad(
        Dictionary<string, List<ProgressionResult>> pools,
        Dictionary<string, List<string>> assigned,
        First23SlotsStore.SlotSpec[] slots,
        First23SlotsStore.SlotSpec[] starterSlots)
    {
        string BaseOf(string pid)
        {
            foreach (var list in pools.Values)
            {
                var hit = list.FirstOrDefault(r =>
                    string.Equals(r.Original.PlayerId, pid, StringComparison.OrdinalIgnoreCase));
                if (hit != null)
                    return PlayerName.BaseName(hit.Original.Name);
            }
            return pid;
        }

        var preferMap = slots.ToDictionary(s => s.Role, s => s, StringComparer.OrdinalIgnoreCase);

        bool IsPreferAlsoHybrid(Player original, First23SlotsStore.SlotSpec spec)
        {
            if (spec.PreferAlsoRoles is not { Length: > 0 }) return false;
            var pid = original.PlayerId;
            foreach (var alt in spec.PreferAlsoRoles)
            {
                var altPool = pools.GetValueOrDefault(alt);
                if (altPool != null
                    && altPool.Any(x => string.Equals(x.Original.PlayerId, pid, StringComparison.OrdinalIgnoreCase)))
                    return true;
                var key = ProgressionEngine.AffinityKey(alt);
                var aff = original.Affinities.GetValueOrDefault(key, "");
                if (aff is "N" or "T")
                    return true;
            }
            return false;
        }

        double FitOf(string role, ProgressionResult r)
        {
            double fit = ProgressionEngine.First23RoleFit(r.Original, role, r, RankUsingAllSkills);
            if (!preferMap.TryGetValue(role, out var spec))
                return fit;
            if (spec.PreferAlsoRoles is { Length: > 0 }
                && spec.PreferAlsoBoost > 0
                && IsPreferAlsoHybrid(r.Original, spec))
            {
                fit += spec.PreferAlsoBoost;
            }
            if (spec.DeferHybridTo is { Length: > 0 } && spec.DeferHybridPenalty > 0)
            {
                bool isHybridReserved = false;
                foreach (var target in spec.DeferHybridTo)
                {
                    if (preferMap.TryGetValue(target, out var targetSpec)
                        && targetSpec.PreferAlsoRoles is { Length: > 0 }
                        && IsPreferAlsoHybrid(r.Original, targetSpec))
                    {
                        isHybridReserved = true;
                        break;
                    }
                    if (target.Contains("DMF-Def", StringComparison.OrdinalIgnoreCase)
                        || target.Contains("CB", StringComparison.OrdinalIgnoreCase))
                    {
                        var key = ProgressionEngine.AffinityKey("CB");
                        var aff = r.Original.Affinities.GetValueOrDefault(key, "");
                        if (aff is "N" or "T")
                        {
                            isHybridReserved = true;
                            break;
                        }
                    }
                }
                if (isHybridReserved)
                    fit -= spec.DeferHybridPenalty;
            }
            return fit;
        }

        double ScoreOf(string role, string pid)
        {
            var hit = pools.GetValueOrDefault(role)?.FirstOrDefault(r =>
                string.Equals(r.Original.PlayerId, pid, StringComparison.OrdinalIgnoreCase));
            return hit == null ? 0 : FitOf(role, hit);
        }

        double NextBest(string role, HashSet<string> excludeIds, HashSet<string> excludeNames)
        {
            var list = pools.GetValueOrDefault(role);
            if (list == null) return 0;
            foreach (var r in list)
            {
                var pid = r.Original.PlayerId;
                if (excludeIds.Contains(pid)) continue;
                if (excludeNames.Contains(PlayerName.BaseName(r.Original.Name))) continue;
                return FitOf(role, r);
            }
            return 0;
        }

        for (int iter = 0; iter < 24; iter++)
        {
            var seats = new List<(string Role, string Pid, string Base)>();
            foreach (var s in slots)
            {
                var role = s.Role;
                foreach (var pid in assigned.GetValueOrDefault(role, new List<string>()))
                    seats.Add((role, pid, BaseOf(pid)));
            }

            var byName = seats.GroupBy(s => s.Base, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Select(x => x.Pid).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
                .ToList();
            if (byName.Count == 0) break;

            foreach (var grp in byName)
            {
                var options = grp.ToList();
                string keepRole = options[0].Role;
                string keepPid = options[0].Pid;
                double bestKey = double.NegativeInfinity;

                foreach (var (role, pid, _) in options)
                {
                    var excludeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { pid };
                    foreach (var s in seats)
                        if (!string.Equals(s.Pid, pid, StringComparison.OrdinalIgnoreCase))
                            excludeIds.Add(s.Pid);

                    var excludeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var s in seats)
                    {
                        if (string.Equals(s.Base, grp.Key, StringComparison.OrdinalIgnoreCase)) continue;
                        excludeNames.Add(s.Base);
                    }

                    double gap = ScoreOf(role, pid) - NextBest(role, excludeIds, excludeNames);
                    bool isStarter = starterSlots.Any(s =>
                        string.Equals(s.Role, role, StringComparison.OrdinalIgnoreCase));
                    double key = gap + (isStarter ? 1000.0 : 0.0);
                    if (key > bestKey + 1e-9)
                    {
                        bestKey = key;
                        keepRole = role;
                        keepPid = pid;
                    }
                }

                foreach (var (role, pid, _) in options)
                {
                    if (string.Equals(role, keepRole, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(pid, keepPid, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (assigned.ContainsKey(role))
                        assigned[role].RemoveAll(x =>
                            string.Equals(x, pid, StringComparison.OrdinalIgnoreCase));
                }
            }

            var usedIds = new HashSet<string>(
                assigned.Values.SelectMany(v => v), StringComparer.OrdinalIgnoreCase);
            var usedNames = new HashSet<string>(
                usedIds.Select(BaseOf), StringComparer.OrdinalIgnoreCase);

            foreach (var s in slots)
            {
                var role = s.Role;
                int count = s.Count;
                if (!assigned.ContainsKey(role))
                    assigned[role] = new List<string>();
                var list = assigned[role];
                var pool = pools.GetValueOrDefault(role, new List<ProgressionResult>());
                foreach (var r in pool)
                {
                    if (list.Count >= count) break;
                    var pid = r.Original.PlayerId;
                    if (usedIds.Contains(pid)) continue;
                    var b = PlayerName.BaseName(r.Original.Name);
                    if (usedNames.Contains(b)) continue;
                    list.Add(pid);
                    usedIds.Add(pid);
                    usedNames.Add(b);
                }
            }
        }
    }

    private async Task BootstrapFirst23Async()
    {
        try
        {
            await BuildFirst23();
        }
        catch (Exception ex)
        {
            Log($"First 23 bootstrap: {ex.Message}");
            RefreshGrid();
        }
    }

    /// <summary>
    /// <summary>
    /// Drop saved First 23 seats for roles with count 0 (or omitted) in first23_slots.json.
    /// </summary>
    private void PruneFirst23AgainstSlots()
    {
        var counts = First23SlotsStore.GetRoleCounts();
        if (counts.Count == 0) return;

        int before = _settings.First23.Count;
        _settings.First23.RemoveAll(e =>
            !counts.TryGetValue(e.Methodology, out var n) || n <= 0);

        foreach (var g in _settings.First23
            .GroupBy(e => e.Methodology, StringComparer.OrdinalIgnoreCase)
            .ToList())
        {
            if (!counts.TryGetValue(g.Key, out var max) || max <= 0) continue;
            foreach (var e in g.Skip(max).ToList())
                _settings.First23.Remove(e);
        }

        if (_settings.First23.Count != before)
        {
            _settings.Save();
            Log($"First 23 pruned to match slots.json: {before} → {_settings.First23.Count}");
        }
    }

    void EnsureFirst23ProfileMap()
    {
        _settings.First23ByProfile ??= new Dictionary<string, List<ShortlistEntry>>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Load the active profile's last built squad into Settings.First23 for the grid.</summary>
    void LoadActiveFirst23IntoView()
    {
        EnsureFirst23ProfileMap();
        var id = First23SlotsStore.GetActiveProfileId();
        _settings.First23.Clear();
        if (_settings.First23ByProfile.TryGetValue(id, out var list) && list != null)
        {
            foreach (var e in list)
                _settings.First23.Add(e);
        }
    }

    void StoreFirst23ForProfile(string profileId)
    {
        EnsureFirst23ProfileMap();
        _settings.First23ByProfile[profileId] = _settings.First23
            .Select(e => new ShortlistEntry
            {
                PlayerId = e.PlayerId,
                Methodology = e.Methodology,
                FitScore = e.FitScore,
                FitGapToNext = e.FitGapToNext,
                SelectionReason = e.SelectionReason,
            })
            .ToList();
    }

    /// <summary>
    /// Build a 23-man squad from First23Slots using the same filters as shortlist build.
    /// Two-phase max Σ FitScore (profile + body + After/AllSk): (1) starters only, (2) subs
    /// from remainder. Within each phase: greedy highest Fit, pairwise swaps, steal passes.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanStartBuild))]
    private async Task BuildFirst23()
    {
        await BuildFirst23ForProfile(First23SlotsStore.GetActiveProfileId(), switchView: true, manageBusy: true);
    }

    private async Task BuildFirst23ForProfile(string profileId, bool switchView, bool manageBusy = true, string? busyMessage = null)
    {
        if (string.IsNullOrWhiteSpace(profileId))
            profileId = First23SlotsStore.GetActiveProfileId();

        var previousActive = First23SlotsStore.GetActiveProfileId();
        if (!First23SlotsStore.SetActiveProfile(profileId))
        {
            Log($"First 23: unknown profile '{profileId}'.");
            return;
        }
        var profileName = First23SlotsStore.GetActiveProfileName();

        if (_allPlayers.Count == 0)
        {
            Log("Load a CSV before building First 23.");
            if (previousActive != profileId)
                First23SlotsStore.SetActiveProfile(previousActive);
            return;
        }
        if (manageBusy)
        {
            IsBusy = true;
            BusyMessage = $"Building First 23 — {profileName}…";
        }
        else
        {
            BusyMessage = busyMessage ?? $"Building First 23 — {profileName}…";
        }
        try
        {
            var players = _allPlayers.Where(MatchesSearchFilters).ToList();
            if (players.Count == 0)
            {
                Log("First 23: no players match current search — unchanged.");
                return;
            }

            // Honour count:0 from JSON (and drop any zero-seat roles that slipped through)
            var roleCounts = First23SlotsStore.GetRoleCounts();
            foreach (var kv in roleCounts.Where(kv => kv.Value <= 0))
                Log($"First 23 skip: {kv.Key} (count=0)");

            var slots = First23SlotsStore.GetSlots()
                .Where(s => s.Count > 0)
                .ToArray();
            Log($"First 23 profile: {profileName} ({profileId})");
            Log($"First 23 slots from Settings: {First23SlotsStore.GetStorePath()} ({slots.Length} role groups with seats).");
            foreach (var s in slots)
                Log($"  seat {s.Role} × {s.Count}");
            foreach (var s in slots.Where(x => x.PreferAlsoRoles is { Length: > 0 }))
            {
                Log($"First 23 preferAlso: {s.Role} ← [{string.Join(", ", s.PreferAlsoRoles)}] boost={s.PreferAlsoBoost:0.##}");
            }

            // Build ordered pools per role (extra depth for replacements)
            Dictionary<string, List<ProgressionResult>> pools = await Task.Run(() =>
            {
                var dict = new Dictionary<string, List<ProgressionResult>>(StringComparer.OrdinalIgnoreCase);
                foreach (var slot in slots)
                {
                    var role = slot.Role;
                    // Deeper pools for dual-role roles so hybrids outside top-16 still qualify
                    int depth = Math.Max(slot.Count + 12, 16);
                    if (slot.PreferAlsoRoles is { Length: > 0 })
                        depth = Math.Max(depth, 40);
                    var scored = players
                        .Where(p => MatchesShortlistBuildFilters(p, role))
                        .Select(p => GetOrAllocate(p, role))
                        .GroupBy(r => PlayerName.BaseName(r.Original.Name))
                        .Select(g => g
                            .OrderByDescending(r => ProgressionEngine.First23RoleFit(r.Original, role, r, RankUsingAllSkills))
                            .ThenByDescending(r => RankUsingAllSkills ? r.ScoreAfterAllSkills : r.ScoreAfter)
                            .ThenByDescending(r => r.Original.Overall)
                            .First())
                        .OrderByDescending(r => ProgressionEngine.First23RoleFit(r.Original, role, r, RankUsingAllSkills))
                        .ThenByDescending(r => RankUsingAllSkills ? r.ScoreAfterAllSkills : r.ScoreAfter)
                        .ThenBy(r => r.Original.Name, StringComparer.OrdinalIgnoreCase)
                        .Take(depth)
                        .ToList();
                    dict[role] = scored;
                }
                return dict;
            });

            // Phase 1: lock STARTER seats first (never put an elite starter on -Sub while a starter seat remains).
            // Phase 2: fill -Sub seats only from players not already used.
            var starterSlots = slots.Where(s => !ProgressionEngine.IsSubMethodology(s.Role)).ToArray();
            var subSlots = slots.Where(s => ProgressionEngine.IsSubMethodology(s.Role)).ToArray();

            var assigned = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in slots)
                assigned[s.Role] = new List<string>();

            Dictionary<string, First23SlotsStore.SlotSpec> preferMap = slots.ToDictionary(
                s => s.Role,
                s => s,
                StringComparer.OrdinalIgnoreCase);

            // Hybrid if in alt pool OR has N/T affinity on that role family (e.g. CB).
            bool IsPreferAlsoHybrid(Player original, First23SlotsStore.SlotSpec spec)
            {
                if (spec.PreferAlsoRoles is not { Length: > 0 }) return false;
                var pid = original.PlayerId;
                foreach (var alt in spec.PreferAlsoRoles)
                {
                    var altPool = pools.GetValueOrDefault(alt);
                    if (altPool != null
                        && altPool.Any(x => string.Equals(x.Original.PlayerId, pid, StringComparison.OrdinalIgnoreCase)))
                        return true;

                    var key = ProgressionEngine.AffinityKey(alt);
                    var aff = original.Affinities.GetValueOrDefault(key, "");
                    if (aff is "N" or "T")
                        return true;
                }
                return false;
            }

            double FitOf(string role, ProgressionResult r)
            {
                double fit = ProgressionEngine.First23RoleFit(r.Original, role, r, RankUsingAllSkills);
                if (!preferMap.TryGetValue(role, out var spec))
                    return fit;

                // Boost dual-role hybrids for seats that want them (DMF-Def-Sub + CB)
                if (spec.PreferAlsoRoles is { Length: > 0 }
                    && spec.PreferAlsoBoost > 0
                    && IsPreferAlsoHybrid(r.Original, spec))
                {
                    fit += spec.PreferAlsoBoost;
                }

                // Defer CB-capable (etc.) hybrids away from this seat toward DeferHybridTo seats
                // e.g. DMF-Launch penalizes CB hybrids so they stay free for DMF-Def-Sub
                if (spec.DeferHybridTo is { Length: > 0 } && spec.DeferHybridPenalty > 0)
                {
                    bool isHybridReserved = false;
                    foreach (var target in spec.DeferHybridTo)
                    {
                        if (preferMap.TryGetValue(target, out var targetSpec)
                            && targetSpec.PreferAlsoRoles is { Length: > 0 }
                            && IsPreferAlsoHybrid(r.Original, targetSpec))
                        {
                            isHybridReserved = true;
                            break;
                        }
                        // Fallback: CB affinity when defer target is DMF-Def-Sub style
                        if (target.Contains("DMF-Def", StringComparison.OrdinalIgnoreCase)
                            || target.Contains("CB", StringComparison.OrdinalIgnoreCase))
                        {
                            var key = ProgressionEngine.AffinityKey("CB");
                            var aff = r.Original.Affinities.GetValueOrDefault(key, "");
                            if (aff is "N" or "T")
                            {
                                isHybridReserved = true;
                                break;
                            }
                        }
                    }
                    if (isHybridReserved)
                        fit -= spec.DeferHybridPenalty;
                }
                return fit;
            }

            // Re-sort pools that use preferAlso / deferHybrid so FitOf actually changes pick order
            foreach (var s in slots)
            {
                bool needsResort =
                    (s.PreferAlsoRoles is { Length: > 0 } && s.PreferAlsoBoost > 0)
                    || (s.DeferHybridTo is { Length: > 0 } && s.DeferHybridPenalty > 0);
                if (!needsResort) continue;
                if (!pools.TryGetValue(s.Role, out var list) || list.Count == 0) continue;
                pools[s.Role] = list
                    .OrderByDescending(r => FitOf(s.Role, r))
                    .ThenByDescending(r => r.ScoreAfter)
                    .ThenBy(r => r.Original.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (s.PreferAlsoRoles is { Length: > 0 } && s.PreferAlsoBoost > 0)
                {
                    int hybrids = list.Count(r => IsPreferAlsoHybrid(r.Original, s));
                    Log($"First 23 pool re-sort {s.Role}: {hybrids}/{list.Count} hybrids with boost {s.PreferAlsoBoost:0.##}");
                }
                if (s.DeferHybridTo is { Length: > 0 } && s.DeferHybridPenalty > 0)
                {
                    Log($"First 23 deferHybrid: {s.Role} → [{string.Join(", ", s.DeferHybridTo)}] penalty={s.DeferHybridPenalty:0.##}");
                }
            }

            double ScoreOf(string role, string pid)
            {
                var hit = pools.GetValueOrDefault(role)?.FirstOrDefault(r => r.Original.PlayerId == pid);
                return hit == null ? 0 : FitOf(role, hit);
            }

            double NextBest(string role, HashSet<string> exclude)
            {
                var list = pools.GetValueOrDefault(role);
                if (list == null) return 0;
                foreach (var r in list)
                {
                    if (exclude.Contains(r.Original.PlayerId)) continue;
                    return FitOf(role, r);
                }
                return 0;
            }

            // Among starter roles only: max replacement gap (no -Sub in this tier).
            string PreferStarterRole(string pid, List<string> roles)
            {
                var tier = roles.Where(r => !ProgressionEngine.IsSubMethodology(r)).ToList();
                if (tier.Count == 0) tier = roles.ToList();
                string bestRole = tier[0];
                double bestGap = double.NegativeInfinity;
                foreach (var role in tier)
                {
                    double gap = ScoreOf(role, pid) - NextBest(role, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { pid });
                    if (gap > bestGap + 1e-9)
                    {
                        bestGap = gap;
                        bestRole = role;
                    }
                }
                return bestRole;
            }

            void ResolveConflicts(IEnumerable<First23SlotsStore.SlotSpec> activeSlots)
            {
                for (int iter = 0; iter < 40; iter++)
                {
                    var rolesOf = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                    foreach (var slot in activeSlots)
                    {
                        var role = slot.Role;
                        foreach (var pid in assigned[role])
                        {
                            if (!rolesOf.TryGetValue(pid, out var rl))
                                rolesOf[pid] = rl = new List<string>();
                            rl.Add(role);
                        }
                    }
                    var conflicts = rolesOf.Where(kv => kv.Value.Count > 1).Select(kv => kv.Key).ToList();
                    if (conflicts.Count == 0) break;

                    foreach (var pid in conflicts)
                    {
                        var roles = rolesOf[pid];
                        string bestRole = PreferStarterRole(pid, roles);
                        foreach (var role in roles)
                        {
                            if (role == bestRole) continue;
                            assigned[role].RemoveAll(x => x == pid);
                        }
                    }

                    var used = new HashSet<string>(
                        assigned.Values.SelectMany(v => v),
                        StringComparer.OrdinalIgnoreCase);
                    foreach (var slot in activeSlots)
                    {
                        var role = slot.Role;
                        int count = slot.Count;
                        var list = assigned[role];
                        var pool = pools.GetValueOrDefault(role, new List<ProgressionResult>());
                        foreach (var r in pool)
                        {
                            if (list.Count >= count) break;
                            var pid = r.Original.PlayerId;
                            if (used.Contains(pid)) continue;
                            if (list.Contains(pid)) continue;
                            list.Add(pid);
                            used.Add(pid);
                        }
                    }
                }
            }

            // --- Max Σ FitScore assignment (all seats) ---
            // 1) Greedy: repeatedly assign the free (player, role) with highest Fit.
            // 2) Local swaps: if swapping two assigned players raises total Fit, do it.
            // 3) Steal pass: try placing a strong unassigned candidate by displacing
            //    the lowest Fit on a full role when the net sum increases.
            // This sends multi-role #1s to the seat where the deputy is weaker
            // (same outcome as large replacement gap when sums differ).
            void AssignSeatsByMaxSumFit(
                First23SlotsStore.SlotSpec[] activeSlots,
                HashSet<string>? blockedPids,
                bool logSteps)
            {
                foreach (var s in activeSlots)
                    assigned[s.Role] = new List<string>();

                // pid -> (role, fit, name). blockedPids = already seated (e.g. starters when filling subs).
                // Also at most one card per BaseName (a player's 1st vs 2nd card) during seating —
                // avoids a post-hoc unique-name drop leaving a weaker CF-Pace while the better forward is stuck on AMF.
                var place = new Dictionary<string, (string Role, double Fit, string Name)>(StringComparer.OrdinalIgnoreCase);
                var usedBaseNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (blockedPids != null)
                {
                    foreach (var bp in blockedPids)
                    {
                        foreach (var list in pools.Values)
                        {
                            var hit = list.FirstOrDefault(x =>
                                string.Equals(x.Original.PlayerId, bp, StringComparison.OrdinalIgnoreCase));
                            if (hit != null)
                            {
                                usedBaseNames.Add(PlayerName.BaseName(hit.Original.Name));
                                break;
                            }
                        }
                    }
                }
                bool IsTaken(string pid, string? playerName = null)
                {
                    if (place.ContainsKey(pid)) return true;
                    if (blockedPids != null && blockedPids.Contains(pid)) return true;
                    if (playerName != null && usedBaseNames.Contains(PlayerName.BaseName(playerName)))
                        return true;
                    return false;
                }
                // Precompute Fit for pool members
                double FitPid(string role, string pid)
                {
                    var hit = pools.GetValueOrDefault(role)?
                        .FirstOrDefault(x => string.Equals(x.Original.PlayerId, pid, StringComparison.OrdinalIgnoreCase));
                    return hit == null ? double.NegativeInfinity : FitOf(role, hit);
                }

                // --- Phase 1: greedy by absolute Fit ---
                int totalSeats = activeSlots.Sum(s => s.Count);
                for (int step = 0; step < totalSeats + 4; step++)
                {
                    string? bestRole = null;
                    string? bestPid = null;
                    string? bestName = null;
                    double bestFit = double.NegativeInfinity;

                    foreach (var s in activeSlots)
                    {
                        if (assigned[s.Role].Count >= s.Count) continue;
                        foreach (var r in pools.GetValueOrDefault(s.Role, new List<ProgressionResult>()))
                        {
                            var pid = r.Original.PlayerId;
                            if (IsTaken(pid, r.Original.Name)) continue;
                            double fit = FitOf(s.Role, r);
                            if (fit > bestFit + 1e-9
                                || (Math.Abs(fit - bestFit) <= 1e-9
                                    && string.Compare(r.Original.Name, bestName ?? "", StringComparison.OrdinalIgnoreCase) < 0))
                            {
                                bestFit = fit;
                                bestRole = s.Role;
                                bestPid = pid;
                                bestName = r.Original.Name;
                            }
                        }
                    }

                    if (bestRole == null || bestPid == null)
                        break;

                    assigned[bestRole].Add(bestPid);
                    place[bestPid] = (bestRole, bestFit, bestName ?? bestPid);
                    usedBaseNames.Add(PlayerName.BaseName(bestName ?? bestPid));
                    if (logSteps)
                        Log($"  sum-seat {bestRole}: {bestName} Fit={bestFit:0.##}");
                }

                // --- Phase 2: pairwise role swaps while total Fit rises ---
                for (int round = 0; round < 30; round++)
                {
                    bool improved = false;
                    var pids = place.Keys.ToList();
                    for (int i = 0; i < pids.Count; i++)
                    {
                        for (int j = i + 1; j < pids.Count; j++)
                        {
                            var pidA = pids[i];
                            var pidB = pids[j];
                            var (roleA, fitA, nameA) = place[pidA];
                            var (roleB, fitB, nameB) = place[pidB];
                            if (string.Equals(roleA, roleB, StringComparison.OrdinalIgnoreCase))
                                continue;

                            // Both must be eligible on the other's role
                            double fitAonB = FitPid(roleB, pidA);
                            double fitBonA = FitPid(roleA, pidB);
                            if (double.IsNegativeInfinity(fitAonB) || double.IsNegativeInfinity(fitBonA))
                                continue;

                            double before = fitA + fitB;
                            double after = fitAonB + fitBonA;
                            if (after > before + 1e-6)
                            {
                                // Apply swap in assigned lists
                                assigned[roleA].RemoveAll(x => string.Equals(x, pidA, StringComparison.OrdinalIgnoreCase));
                                assigned[roleB].RemoveAll(x => string.Equals(x, pidB, StringComparison.OrdinalIgnoreCase));
                                assigned[roleA].Add(pidB);
                                assigned[roleB].Add(pidA);
                                place[pidA] = (roleB, fitAonB, nameA);
                                place[pidB] = (roleA, fitBonA, nameB);
                                improved = true;
                                if (logSteps)
                                {
                                    Log($"  swap: {nameA} {roleA}↔{roleB} {nameB}  ΔFit={after - before:+0.##}");
                                }
                            }
                        }
                    }
                    if (!improved) break;
                }

                // --- Phase 3: steal — unassigned high Fit displaces lowest on a role ---
                for (int round = 0; round < 20; round++)
                {
                    bool improved = false;
                    foreach (var s in activeSlots)
                    {
                        var role = s.Role;
                        var pool = pools.GetValueOrDefault(role, new List<ProgressionResult>());
                        if (assigned[role].Count == 0) continue;

                        // Lowest Fit currently on this role
                        string? lowPid = null;
                        double lowFit = double.PositiveInfinity;
                        string lowName = "";
                        foreach (var pid in assigned[role])
                        {
                            double fit = place.TryGetValue(pid, out var pl) ? pl.Fit : FitPid(role, pid);
                            if (fit < lowFit)
                            {
                                lowFit = fit;
                                lowPid = pid;
                                lowName = place.TryGetValue(pid, out var pl2) ? pl2.Name : pid;
                            }
                        }
                        if (lowPid == null) continue;

                        foreach (var r in pool)
                        {
                            var pid = r.Original.PlayerId;
                            if (IsTaken(pid, r.Original.Name)) continue;
                            double fitNew = FitOf(role, r);
                            if (fitNew <= lowFit + 1e-6) continue;

                            // Displace
                            assigned[role].RemoveAll(x => string.Equals(x, lowPid, StringComparison.OrdinalIgnoreCase));
                            if (place.TryGetValue(lowPid, out var oldPl))
                                usedBaseNames.Remove(PlayerName.BaseName(oldPl.Name));
                            place.Remove(lowPid);
                            assigned[role].Add(pid);
                            place[pid] = (role, fitNew, r.Original.Name);
                            usedBaseNames.Add(PlayerName.BaseName(r.Original.Name));
                            improved = true;
                            if (logSteps)
                            {
                                Log($"  steal {role}: {r.Original.Name} Fit={fitNew:0.##} replaces {lowName} Fit={lowFit:0.##}");
                            }
                            break;
                        }
                    }
                    if (!improved) break;
                }

                // Fill any remaining empty seats with best free (should be rare)
                var usedNow = new HashSet<string>(place.Keys, StringComparer.OrdinalIgnoreCase);
                if (blockedPids != null)
                    foreach (var bp in blockedPids) usedNow.Add(bp);
                foreach (var s in activeSlots)
                {
                    var list = assigned[s.Role];
                    foreach (var r in pools.GetValueOrDefault(s.Role, new List<ProgressionResult>())
                                 .OrderByDescending(x => FitOf(s.Role, x)))
                    {
                        if (list.Count >= s.Count) break;
                        var pid = r.Original.PlayerId;
                        if (usedNow.Contains(pid)) continue;
                        var bn = PlayerName.BaseName(r.Original.Name);
                        if (usedBaseNames.Contains(bn)) continue;
                        list.Add(pid);
                        usedNow.Add(pid);
                        place[pid] = (s.Role, FitOf(s.Role, r), r.Original.Name);
                        usedBaseNames.Add(bn);
                        if (logSteps)
                            Log($"  fill {s.Role}: {r.Original.Name} Fit={FitOf(s.Role, r):0.##}");
                    }
                }

                if (logSteps)
                {
                    double sum = place.Values.Sum(v => v.Fit);
                    Log($"First 23 max-Σ Fit total ≈ {sum:0.##} across {place.Count} seats");
                }
            }

            // Two-phase max-Σ Fit: starters first (best Fit for starter seats),
            // then subs from remaining players (avoids body-boosted stars parked on -Sub
            // while a lower-Fit player holds the start, e.g. two right backs competing for RB-Def).
            Log("First 23 starters — max Σ FitScore:");
            AssignSeatsByMaxSumFit(starterSlots, blockedPids: null, logSteps: true);
            var usedStarterIds = new HashSet<string>(
                starterSlots.SelectMany(s => assigned.GetValueOrDefault(s.Role) ?? new List<string>()),
                StringComparer.OrdinalIgnoreCase);
            Log($"First 23 starters seated: {usedStarterIds.Count}");

            Log("First 23 subs — max Σ FitScore (starters blocked):");
            AssignSeatsByMaxSumFit(subSlots, blockedPids: usedStarterIds, logSteps: true);

            // Safety: residual multi-role conflicts
            ResolveConflicts(starterSlots);
            ResolveConflicts(subSlots);

            // One card per real player name (e.g. only one of "Kofi Adeyemi" and "Kofi Adeyemi 2nd"). Keep the seat
            // with the largest replacement gap; refill vacancies from role pools.
            EnforceUniqueBaseNamesAcrossSquad(pools, assigned, slots, starterSlots);

            _settings.First23.Clear();
            int total = 0;
            var logBits = new List<string>();
            foreach (var s in slots)
            {
                var role = s.Role;
                int count = s.Count;
                var seatList = assigned.GetValueOrDefault(role, new List<string>());
                var pool = pools.GetValueOrDefault(role) ?? new List<ProgressionResult>();
                int seat = 0;
                foreach (var pid in seatList.Take(count))
                {
                    seat++;
                    var res = pool.FirstOrDefault(r => r.Original.PlayerId == pid);
                    double fit = res == null ? 0 : FitOf(role, res);
                    // Next unused candidate in pool (not on this squad seat list or after this pick)
                    double nextFit = 0;
                    var taken = new HashSet<string>(seatList.Take(seat), StringComparer.OrdinalIgnoreCase);
                    foreach (var cand in pool)
                    {
                        if (taken.Contains(cand.Original.PlayerId)) continue;
                        // still free if not used in other roles? use pool order after selected
                        if (seatList.Contains(cand.Original.PlayerId) && cand.Original.PlayerId != pid)
                            continue;
                        nextFit = FitOf(role, cand);
                        break;
                    }
                    // Better: next in pool not assigned to this role yet after this one
                    nextFit = 0;
                    bool passed = false;
                    foreach (var cand in pool)
                    {
                        if (cand.Original.PlayerId == pid) { passed = true; continue; }
                        if (!passed) continue;
                        if (seatList.Take(seat).Contains(cand.Original.PlayerId)) continue;
                        nextFit = FitOf(role, cand);
                        break;
                    }
                    double gap = fit - nextFit;
                    string reason = res == null
                        ? "Selected for role."
                        : ProgressionEngine.BuildFirst23Justification(
                            res.Original, res.Trained ?? res.Original, role, res, fit, gap);
                    if (res != null
                        && preferMap.TryGetValue(role, out var seatSpec)
                        && seatSpec.PreferAlsoRoles is { Length: > 0 }
                        && IsPreferAlsoHybrid(res.Original, seatSpec))
                    {
                        reason += $" · Hybrid +{seatSpec.PreferAlsoBoost:0.##} via [{string.Join("/", seatSpec.PreferAlsoRoles)}]";
                    }
                    _settings.First23.Add(new ShortlistEntry
                    {
                        PlayerId = pid,
                        Methodology = role,
                        FitScore = Math.Round(fit, 2),
                        FitGapToNext = Math.Round(gap, 2),
                        SelectionReason = reason
                    });
                    total++;
                }
                int got = seatList.Count;
                if (got < count)
                    logBits.Add($"{role} {got}/{count}");
            }
            StoreFirst23ForProfile(profileId);
            _settings.Save();
            InvalidateRoleRanks();
            string miss = logBits.Count > 0 ? " · short: " + string.Join(", ", logBits) : "";
            Log($"First 23 [{profileName}] built: {total} players (P0 + body fit gaps; starters first){miss}");

            if (switchView)
            {
                SelectedMethodology = "First 23";
                RefreshGrid();
            }
            else if (previousActive != profileId)
            {
                First23SlotsStore.SetActiveProfile(previousActive);
                LoadActiveFirst23IntoView();
            }
        }
        finally
        {
            if (manageBusy)
            {
                IsBusy = false;
                BusyMessage = "";
            }
        }
    }

/// <summary>Search + playstyle text filters (player-level).</summary>
    public bool MatchesSearchFilters(Player p)
    {
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var q = SearchText.Trim();
            bool hit =
                p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Nationality.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.League.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (p.Team ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Playstyle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (p.PlaystyleD ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Skills.Any(s => s.Contains(q, StringComparison.OrdinalIgnoreCase));
            if (!hit) return false;
        }
        if (!string.IsNullOrWhiteSpace(PlaystyleFilter)
            && !p.Playstyle.Contains(PlaystyleFilter, StringComparison.OrdinalIgnoreCase))
            return false;

        // Two-stage meta filter (field → exact value from CSV). Used by grid + shortlist build.
                if (!string.IsNullOrWhiteSpace(MetaFilterField)
            && MetaFilterField != MetaFilterAll
            && !string.IsNullOrWhiteSpace(MetaFilterValue)
            && MetaFilterValue != MetaFilterAll)
        {
            if (!MatchesMetaField(p, MetaFilterField, MetaFilterValue.Trim()))
                return false;
        }

        // First 23 setup filters (Nation / League / Team) — active while set
        if (!string.IsNullOrWhiteSpace(First23FilterNation)
            && First23FilterNation != "(All)"
            && !string.Equals((p.Nationality ?? "").Trim(), First23FilterNation.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.IsNullOrWhiteSpace(First23FilterLeague)
            && First23FilterLeague != "(All)"
            && !string.Equals((p.League ?? "").Trim(), First23FilterLeague.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.IsNullOrWhiteSpace(First23FilterTeam)
            && First23FilterTeam != "(All)"
            && !string.Equals((p.Team ?? "").Trim(), First23FilterTeam.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;
        if (!string.IsNullOrWhiteSpace(First23FilterPlaystyle)
            && First23FilterPlaystyle != "(All)"
            && !MatchesPlaystyleValue(p, First23FilterPlaystyle))
            return false;
        if (!string.IsNullOrWhiteSpace(ToolbarPlaystyleFilter)
            && ToolbarPlaystyleFilter != "(All)"
            && !MatchesPlaystyleValue(p, ToolbarPlaystyleFilter))
            return false;
        // Attribute rules on card values (height, body, weak foot, skills…)
        if (!MatchesCardAttributeRules(p)) return false;
        return true;
    }

    static bool MatchesPlaystyleValue(Player p, string value)
    {
        var v = (value ?? "").Trim();
        if (string.IsNullOrEmpty(v)) return true;
        return string.Equals((p.Playstyle ?? "").Trim(), v, StringComparison.OrdinalIgnoreCase)
            || string.Equals((p.PlaystyleD ?? "").Trim(), v, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Chip filters evaluated for a player under a methodology (build + soft view).</summary>
    /// <summary>
    /// Affinity inclusion chips are OR when both are on:
    /// <summary>
    /// Affinity chip check for a grid row. Dual-role Pivot stores Affinity as "CB/DMF"
    /// (e.g. N/T) which is not a single N/T token — evaluate both position columns instead.
    /// </summary>
    public bool RowPassesAffinityChips(PlayerRow r)
    {
        if (r?.Player == null) return false;
        if (ProgressionEngine.RequiresSecondPosition(r.Methodology))
            return PassesAllRolePositions(r.Player, r.Methodology);
        return PassesAffinityFilter(r.Affinity);
    }

    /// <summary>Two-position roles (e.g. DMF-Pivot): the affinity pills must pass at every position the role needs.</summary>
    bool PassesAllRolePositions(Player p, string methodology) =>
        ProgressionEngine.RolePositions(methodology).All(pos =>
            PassesAffinityFilter((p.Affinities.GetValueOrDefault(pos, "") ?? "").Trim().ToUpperInvariant()));

    /// Affinity pills each INCLUDE a group; both on = every usable card. Only Natural (N) or
    /// Trainable (T) cards can ever play a role. No affinity pill on: N always shown, T only if the
    /// legacy N+T toggle is on.
    /// </summary>
    public bool PassesAffinityFilter(string aff)
    {
        bool isN = aff == "N";
        bool isT = aff == "T";
        if (!isN && !isT) return false;

        bool includeN = FilterNaturalOnly;
        bool includeT = FilterTrainableOnly;

        if (includeN || includeT)
            return (includeN && isN) || (includeT && isT);

        // No affinity pills: keep legacy N+T toolbar behaviour
        return !isT || IncludeTrainable;
    }

    public bool MatchesChipFilters(Player p, string methodology)
    {
        // Two-position roles (e.g. DMF-Pivot: CB and DMF): N/T at both
        if (ProgressionEngine.RequiresSecondPosition(methodology))
        {
            if (!PassesAllRolePositions(p, methodology))
                return false;
        }
        else
        {
            var key = ProgressionEngine.AffinityKey(methodology);
            string aff = p.Affinities.GetValueOrDefault(key, "");
            if (!PassesAffinityFilter(aff)) return false;
        }

        bool isNew = p.Name.StartsWith("NEW", StringComparison.OrdinalIgnoreCase)
                     || (JoinedDataPresent && string.IsNullOrWhiteSpace(p.Joined));
        bool hasPts = p.ProgressionPoints > 0;

        // New / Not New: independent chips; when either is on, OR the selected cohorts.
        // Neither on → no newness filter (show both). Both on → also show both.
        if (FilterNewOnly || FilterNotNew)
        {
            bool ok = (FilterNewOnly && isNew) || (FilterNotNew && !isNew);
            if (!ok) return false;
        }
        // Pts>0 / Pts=0: include pills, OR when any selected (both = all)
        if (FilterHasPoints || FilterNoPoints)
        {
            bool ok = (FilterHasPoints && hasPts) || (FilterNoPoints && !hasPts);
            if (!ok) return false;
        }
        return true;
    }

    /// <summary>Full predicate for auto shortlist inclusion.</summary>
    public bool MatchesShortlistBuildFilters(Player p, string methodology)
    {
        if (!MatchesSearchFilters(p)) return false;
        // Affinity + New/Pts chips: New selected includes only new; unchecked excludes new
        if (!MatchesChipFilters(p, methodology)) return false;
        // Attribute rules on trained values for this role (e.g. "reaches Speed 85 as LWF")
        if (!MatchesRoleAttributeRules(p, methodology)) return false;
        return true;
    }

    private void BuildShortlistFor(string meth, bool switchToShortlist)
    {
        int depth = _settings.BuildDepth.GetValueOrDefault(meth, 4);
        IEnumerable<Player> candidates = _allPlayers.Where(p => MatchesShortlistBuildFilters(p, meth));
        // Per base name keep the card with best After for this role (not highest Overall)
        var scored = candidates
            .Select(p => GetOrAllocate(p, meth))
            .GroupBy(r => PlayerName.BaseName(r.Original.Name))
            .Select(g => g
                .OrderByDescending(r => r.ScoreAfter)
                .ThenByDescending(r => r.Original.Overall)
                .First())
            .OrderByDescending(r => r.ScoreAfter)
            .Take(depth)
            .ToList();

        foreach (var r in scored)
        {
            if (!_settings.Shortlist.Any(x => x.PlayerId == r.Original.PlayerId && x.Methodology == meth))
                _settings.Shortlist.Add(new ShortlistEntry { PlayerId = r.Original.PlayerId, Methodology = meth });
        }
        _settings.Save();
        _roleRankCache.Remove(meth + "|N");
        _roleRankCache.Remove(meth + "|T");
        EnsureRoleRanks(meth);
        Log($"Built shortlist for {meth}: top {scored.Count} (filters applied)");
        if (switchToShortlist) SelectedMethodology = "Shortlist";
        else RefreshGrid();
    }

    [RelayCommand]
    private void SetCompare()
    {
        if (SelectedRow != null)
        {
            // Press P again on the same pinned player to unpin
            if (CompareRow != null
                && CompareRow.Player.PlayerId == SelectedRow.Player.PlayerId
                && CompareRow.Methodology == SelectedRow.Methodology)
            {
                ClearCompare();
                return;
            }
            CompareRow = SelectedRow;
            Log($"Compare pinned: {SelectedRow.Player.Name}");
        }
    }

    [RelayCommand]
    private void ClearCompare()
    {
        if (CompareRow == null) return;
        Log($"Compare cleared ({CompareRow.Player.Name})");
        CompareRow = null;
    }


    [RelayCommand]
    private void ApplyFiltersToShortlist()
    {
        if (_settings.Shortlist.Count == 0)
        {
            Log("Shortlist empty — nothing to filter.");
            return;
        }
        int before = _settings.Shortlist.Count;
        var keep = new List<ShortlistEntry>();
        foreach (var entry in _settings.Shortlist)
        {
            var p = _allPlayers.FirstOrDefault(x => x.PlayerId == entry.PlayerId);
            if (p == null) continue;
            if (!MatchesSearchFilters(p)) continue;
            if (!MatchesChipFilters(p, entry.Methodology)) continue;
            keep.Add(entry);
        }
        _settings.Shortlist.Clear();
        foreach (var e in keep) _settings.Shortlist.Add(e);
        _settings.Save();
        int removed = before - _settings.Shortlist.Count;
        Log($"Applied filters to shortlist: removed {removed}, kept {_settings.Shortlist.Count}");
        if (SelectedMethodology == "Shortlist") RefreshGrid();
        else UpdateStatusCounts(Rows.Count);
    }

    partial void OnFilterShortlistSoftChanged(bool value)
    {
        if (SelectedMethodology == "Shortlist") RefreshGrid();
    }

    [RelayCommand]
    private void ToggleFilterShortlistSoft()
    {
        FilterShortlistSoft = !FilterShortlistSoft;
        Log(FilterShortlistSoft
            ? "Shortlist soft-filter ON (chips hide rows)"
            : "Shortlist soft-filter OFF (show all shortlisted)");
    }
    [RelayCommand]
    private void ClearShortlist()
    {
        _settings.Shortlist.Clear();
        _settings.Save();
        Log("Shortlist cleared.");
        if (SelectedMethodology == "Shortlist") RefreshGrid();
        else UpdateStatusCounts(Rows.Count);
    }

    [RelayCommand]
    private void CopySelected()
    {
        if (SelectedRow == null)
        {
            Log("Nothing selected to copy.");
            return;
        }
        var r = SelectedRow;
        var text =
            $"{r.Player.Name}\t{r.Methodology}\t{r.ScoreAfter:F2}\t{r.Gain:F2}\t{r.Deficit:F0}\t{r.Player.ProgressionPoints}\t{r.Player.Nationality}";
        try
        {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime
                {
                    MainWindow: { Clipboard: { } clip }
                })
            {
                _ = clip.SetTextAsync(text);
                Log($"Copied: {r.Player.Name} After={r.ScoreAfter:F1}");
            }
            else Log("Clipboard unavailable.");
        }
        catch (Exception ex)
        {
            Log($"Copy failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private void Export()
    {
        try
        {
            var folder = CreateExportFolder();
            var stamp = ExportFileStamp();
            var catHeader = CategoryLevelsHeader();
            foreach (var meth in ProgressionEngine.AllMethodologies)
            {
                var lines = new List<string>
                {
                    // Name, cats, meta/scores, Rank, then full Before/After attribute matrix last
                    $"Name,{catHeader},Role,PlayerId,FitScore,ScoreAfter,ScoreAfterAllSkills,SkillGapUplift,Gain,Deficit,PointsUsed,SkillGaps,Nationality,League,Affinity,Joined,{BodyMetricsHeader()},{BandFloorHeader()},{ScoreBreakdownHeader()},Rank,{AttributeBeforeAfterHeader()}"
                };
                EnsureRoleRanks(meth, force: true, includeTrainableOverride: true);
                var results = _allPlayers
                    .Where(pl => pl.IsNaturalOrTrainable(meth, true))
                    .Select(pl => GetOrAllocate(pl, meth))
                    .OrderByDescending(r => ProgressionEngine.First23RoleFit(r.Original, meth, r, RankUsingAllSkills))
                    .ThenByDescending(r => r.ScoreAfter)
                    .ThenBy(r => r.Original.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(r => r.Original.PlayerId, StringComparer.OrdinalIgnoreCase)
                    .Take(50);
                foreach (var r in results)
                {
                    string ck = meth + "|T";
                    if (_roleRankCache.TryGetValue(ck, out var map)
                        && map.TryGetValue(r.Original.PlayerId, out var rc))
                    {
                        r.RoleRank = rc.Rank;
                        r.RoleCount = rc.Count;
                        r.LeaderScoreAfter = rc.Leader;
                        r.GapToLeader = rc.Gap;
                    }
                    var affKey = ProgressionEngine.AffinityKey(meth);
                    var affRaw = r.Original.Affinities.GetValueOrDefault(affKey, "").Trim().ToUpperInvariant();
                    var aff = affRaw == "N" ? "N (Natural)" : affRaw == "T" ? "T (Trainable)" : (string.IsNullOrEmpty(affRaw) ? "None" : affRaw);
                    var gaps = string.Join("; ", ProgressionEngine.BuildSkillPanelItems(r.Original, meth)
                        .Where(i => !i.IsOwned).Select(i => i.Name));
                    var fit = ProgressionEngine.First23RoleFit(r.Original, meth, r, RankUsingAllSkills);
                    lines.Add(
                        $"{Escape(r.Original.Name)},{CategoryLevelsCsv(r)},{meth},{r.Original.PlayerId},{fit:F2},{r.ScoreAfter:F2},{r.ScoreAfterAllSkills:F2},{r.SkillGapUplift:F2},{r.Gain:F2},{r.Deficit:F1},{r.PointsUsed},{Escape(gaps)},{Escape(r.Original.Nationality)},{Escape(r.Original.League)},{aff},{Escape(r.Original.Joined)},{BodyMetricsCsv(r.Original)},{BandFloorCsv(r, meth)},{ScoreBreakdownCsv(r)},{r.RoleRank},{AttributeBeforeAfterCsv(r)}");
                }
                File.WriteAllLines(Path.Combine(folder, StampedName($"{meth}_ranks.csv", stamp)), lines);
            }
            WriteShortlistCsv(folder, stamp);
            WriteFirst23Csv(folder, stamp);
            Log($"Exported full ranks + shortlist + First 23 → {folder}");
        }
        catch (Exception ex)
        {
            Log($"Export error: {ex.Message}");
        }
    }

    /// <summary>When false, exports never open the written file in another app (tests / automation).</summary>
    public static bool OpenExportedReports { get; set; } = true;

    /// <summary>
    /// Defensive threat check: First 23 defenders (CB / full-back / DMF seats) against the pool's top aerial,
    /// physical and pace attackers (see <see cref="ThreatCheck"/>). Writes Exports/threat_check_*.md and opens it.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanStartBuild))]
    private async Task ExportThreatCheck()
    {
        if (_allPlayers.Count == 0) { Log("Load a CSV before the threat check."); return; }
        var seats = _settings.First23
            .Where(e => Domain.Roles.RoleRegistry.Get(e.Methodology)?.Line == "DEF")
            .ToList();
        if (seats.Count == 0)
        {
            Log("Threat check: build a First 23 first (it checks your CB, full-back and DMF seats).");
            ShowToast("Threat check needs a built First 23");
            return;
        }

        try
        {
            IsBusy = true;
            BusyMessage = "Threat check — building attacker threats…";
            var report = await Task.Run(() => BuildThreatReport(seats));
            string md = ThreatCheck.ToMarkdown(report, First23SlotsStore.GetActiveProfileName(),
                ProgressionEngine.ManagerBoost, DateTime.Now);
            var dir = CsvPlayerLoader.GetExportsDirectory();
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"threat_check_{DateTime.Now:yyyyMMdd_HHmmss}.md");
            File.WriteAllText(path, md, Encoding.UTF8);

            int lost = report.Duels.Count(d => d.Lost);
            Log($"Threat check: {report.Defenders.Count} defenders × {report.Duels.Count / Math.Max(1, report.Defenders.Count)} duels · {lost} lost → {path}");
            ShowToast($"Threat check: {lost} duels lost — opened report");
            // Open the report only for a real user session (tests set a root override and must never open windows)
            if (OpenExportedReports && CsvPlayerLoader.RootOverride == null)
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
                catch { /* report path is in the log */ }
            }
        }
        catch (Exception ex)
        {
            Log("Threat check failed: " + ex.Message);
        }
        finally
        {
            IsBusy = false;
            BusyMessage = "";
        }
    }

    ThreatCheck.Report BuildThreatReport(List<ShortlistEntry> defenderSeats)
    {
        ThreatCheck.Card ToCard(Player p, string role)
        {
            var res = GetOrAllocate(p, role);
            var t = res.Trained ?? p;
            int E(string a) => ProgressionEngine.InMatchValue(t, a, t.GetAttr(a));
            return new ThreatCheck.Card(p.Name, role, p.Height, E("jumping"), E("physical_contact"), E("acceleration"), E("speed"));
        }

        var byId = _allPlayers.ToDictionary(p => p.PlayerId, StringComparer.OrdinalIgnoreCase);
        var defenders = defenderSeats
            .Where(e => byId.ContainsKey(e.PlayerId))
            .OrderBy(e => First23SortKey(e.Methodology))
            .Select(e => ToCard(byId[e.PlayerId], e.Methodology))
            .ToList();

        // Opponent stand-ins: attacking cards in the pool (by their own position), built for an attacking role.
        // Filters are ignored — opponents aren't limited to your affinity / search settings.
        bool PosIn(Player p, params string[] pos) => pos.Contains((p.Position ?? "").Trim(), StringComparer.OrdinalIgnoreCase);
        List<ThreatCheck.Card> Top(IEnumerable<ThreatCheck.Card> cards, Func<ThreatCheck.Card, double> metric) =>
            cards.GroupBy(c => PlayerName.BaseName(c.Name))
                 .Select(g => g.OrderByDescending(metric).First())
                 .OrderByDescending(metric)
                 .Take(5)
                 .ToList();

        var aerial = Top(_allPlayers.Where(p => PosIn(p, "CF")).Select(p => ToCard(p, "CF-Trgt")), ThreatCheck.Reach);
        var physical = Top(_allPlayers.Where(p => PosIn(p, "CF", "SS")).Select(p => ToCard(p, "CF-Trgt")), c => c.PhysicalContact);
        var pace = Top(_allPlayers.Where(p => PosIn(p, "CF", "SS", "LWF", "RWF", "LMF", "RMF", "AMF"))
            .Select(p => new[] { "CF-Pace", "LWF-Cut", "RWF-Cut" }
                .Select(r => ToCard(p, r))
                .OrderByDescending(c => c.Acceleration).ThenByDescending(c => c.Speed)
                .First()),
            c => c.Acceleration * 1000 + c.Speed);

        return ThreatCheck.Evaluate(defenders, aerial, physical, pace);
    }

    [RelayCommand]
    private void ExportCurrentView()
    {
        try
        {
            var folder = CreateExportFolder();
            var stamp = ExportFileStamp();
            var rows = Rows.ToList();
            if (rows.Count == 0)
            {
                Log("Export view: no rows in current view.");
                return;
            }

            // Transpose: first column = field name, subsequent columns = one player each
            var headers = new List<string> { "Field" };
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                string baseName = row.Player.Name;
                string col = baseName;
                // Disambiguate same name / multi-role: "Name (Role)" or "Name #2"
                if (!usedNames.Add(col))
                {
                    col = $"{baseName} ({row.Methodology})";
                    if (!usedNames.Add(col))
                    {
                        int n = 2;
                        while (!usedNames.Add($"{baseName} ({row.Methodology}) #{n}"))
                            n++;
                        col = $"{baseName} ({row.Methodology}) #{n}";
                    }
                }
                headers.Add(Escape(col));
            }

            // Field rows: Role, then trainable categories (right after "name" columns), scores, Rank last
            var fieldKeys = new List<(string label, Func<PlayerRow, ProgressionResult, string> get)>
            {
                ("Role", (_, __) => _.Methodology),
            };
            foreach (var cat in ProgressionEngine.CategoryDisplayOrder)
            {
                var c = cat;
                fieldKeys.Add((c, (_, r) =>
                    (r.LevelsGained.TryGetValue(c, out var n) ? n : 0).ToString()));
            }
            fieldKeys.Add(("ScoreAfter", (row, _) => row.ScoreAfter.ToString("F2")));
            fieldKeys.Add(("Gain", (row, _) => row.Gain.ToString("F2")));
            fieldKeys.Add(("Deficit", (row, _) => row.Deficit.ToString("F0")));
            fieldKeys.Add(("Pts", (row, _) => row.Player.ProgressionPoints.ToString()));
            fieldKeys.Add(("Affinity", (row, _) => row.Affinity));
            fieldKeys.Add(("Nation", (row, _) => row.Player.Nationality));
            fieldKeys.Add(("League", (row, _) => row.Player.League));
            fieldKeys.Add(("Height", (row, _) => row.Player.Height.ToString()));
            fieldKeys.Add(("ArmLength", (row, _) => row.Player.ArmLength.ToString()));
            fieldKeys.Add(("ArmCoverage", (row, _) => row.Player.ArmCoverageRadius.ToString("F1")));
            fieldKeys.Add(("LegCoverage", (row, _) => row.Player.LegCoverageRadius.ToString("F1")));
            fieldKeys.Add(("JumpingHeight", (row, _) => row.Player.JumpingHeight.ToString("F1")));
            fieldKeys.Add(("TorsoCollision", (row, _) => row.Player.TorsoCollision.ToString("F1")));
            fieldKeys.Add(("CoGIndex", (row, _) => row.Player.CenterOfGravityIndex.ToString()));
            fieldKeys.Add(("FitScore", (row, r) =>
                ProgressionEngine.First23RoleFit(row.Player, row.Methodology, r, RankUsingAllSkills).ToString("F2")));
            fieldKeys.Add(("S_Closed", (row, r) => BandFloorPart(r, row.Methodology, 0)));
            fieldKeys.Add(("S_Total", (row, r) => BandFloorPart(r, row.Methodology, 1)));
            fieldKeys.Add(("A_Closed", (row, r) => BandFloorPart(r, row.Methodology, 2)));
            fieldKeys.Add(("A_Total", (row, r) => BandFloorPart(r, row.Methodology, 3)));
            fieldKeys.Add(("B_Closed", (row, r) => BandFloorPart(r, row.Methodology, 4)));
            fieldKeys.Add(("B_Total", (row, r) => BandFloorPart(r, row.Methodology, 5)));
            fieldKeys.Add(("FloorDiscounts", (row, r) =>
                ProgressionEngine.FormatFloorDiscounts(row.Player, row.Methodology)));
            fieldKeys.Add(("Playstyle", (row, _) => row.Player.Playstyle));
            fieldKeys.Add(("Skills", (row, _) => row.SkillsSummary));
            fieldKeys.Add(("PlayerId", (row, _) => row.Player.PlayerId));
            fieldKeys.Add(("Rank", (row, r) =>
            {
                ApplyRank(r, row.Methodology);
                return r.RoleRank > 0 ? r.RoleRank.ToString() : "";
            }));

            // Before / After attribute scores (last field rows)
            foreach (var attr in AttributeExportOrder)
            {
                var a = attr;
                fieldKeys.Add(($"{a}_Before", (row, r) =>
                    (r.Original?.GetAttr(a) ?? 0).ToString()));
                fieldKeys.Add(($"{a}_After", (row, r) =>
                    (r.Trained?.GetAttr(a) ?? r.Original?.GetAttr(a) ?? 0).ToString()));
            }

            var lines = new List<string> { string.Join(",", headers) };
            foreach (var (label, getter) in fieldKeys)
            {
                var cells = new List<string> { Escape(label) };
                foreach (var row in rows)
                {
                    var r = row.Result ?? GetOrAllocate(row.Player, row.Methodology);
                    cells.Add(Escape(getter(row, r)));
                }
                lines.Add(string.Join(",", cells));
            }

            File.WriteAllLines(Path.Combine(folder, StampedName("current_view.csv", stamp)), lines);
            Log($"Exported current view transposed ({rows.Count} players × {fieldKeys.Count} fields) → {folder}");
        }
        catch (Exception ex)
        {
            Log($"Export view error: {ex.Message}");
        }
    }

    private string CreateExportFolder()
    {
        // Default: <efp root>/Exports  (sibling of Imports)
        var exportRoot = CsvPlayerLoader.GetExportsDirectory();
        var folder = Path.Combine(exportRoot, DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>File stamp like 20260907_1956 (local time).</summary>
    private static string ExportFileStamp() => DateTime.Now.ToString("yyyyMMdd_HHmm");

    private static string StampedName(string baseName, string stamp)
    {
        // baseName e.g. "shortlist.csv" → "shortlist_20260907_1956.csv"
        var ext = Path.GetExtension(baseName);
        var name = Path.GetFileNameWithoutExtension(baseName);
        return $"{name}_{stamp}{ext}";
    }

    /// <summary>
    /// Export allocation logs for every methodology × natural/trainable player.
    /// Ignores the current grid view and all UI filters so the dump is complete.
    /// </summary>
    [RelayCommand]
    private void ExportAllocationLogs()
    {
        try
        {
            var folder = CreateExportFolder();
            var stamp = ExportFileStamp();

            // Full dump: all roles × all N/T players (not limited to filtered Rows)
            var jobs = new List<(Player Player, string Methodology)>();
            foreach (var meth in ProgressionEngine.AllMethodologies)
            {
                foreach (var pl in _allPlayers)
                {
                    if (pl == null) continue;
                    if (!pl.IsNaturalOrTrainable(meth, includeTrainable: true))
                        continue;
                    jobs.Add((pl, meth));
                }
            }

            if (jobs.Count == 0)
            {
                Log("Export allocation logs: no natural/trainable player×role pairs loaded.");
                return;
            }

            Log($"Export allocation logs: building {jobs.Count} player×role allocations (all views, filters ignored)…");

            // Precompute N+T role ranks so Rank / Gap / Leader are populated for why_compare.csv
            foreach (var meth in jobs.Select(j => j.Methodology).Distinct(StringComparer.OrdinalIgnoreCase))
                EnsureRoleRanks(meth, force: true, includeTrainableOverride: true);

            var txt = new StringBuilder();
            var csv = new List<string> { "Name,Role,PlayerId,ScoreBefore,ScoreAfter,Gain,PointsUsed,PointsLeft,LineNo,LogLine" };
            var compareRows = new List<ProgressionResult>();
            int players = 0;

            foreach (var (pl, meth) in jobs
                .OrderBy(j => j.Methodology, StringComparer.OrdinalIgnoreCase)
                .ThenBy(j => j.Player.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(j => j.Player.PlayerId, StringComparer.OrdinalIgnoreCase))
            {
                var result = GetOrAllocate(pl, meth);
                // Refresh rank fields from N+T cache (EnsureRoleRanks with includeTrainableOverride:true → key ends with I or T)
                if (!TryApplyRoleRankCache(result, meth, "I")
                    && !TryApplyRoleRankCache(result, meth, "T")
                    && !TryApplyRoleRankCache(result, meth, "N"))
                {
                    // ranks left at default if cache miss
                }
                compareRows.Add(result);
                players++;

                txt.AppendLine(new string('=', 88));
                txt.AppendLine($"Player:     {result.Original.Name}");
                txt.AppendLine($"PlayerId:   {result.Original.PlayerId}");
                txt.AppendLine($"Role:       {result.Methodology}");
                txt.AppendLine($"Score:      {result.ScoreBefore:F2} → {result.ScoreAfter:F2}  (gain {result.Gain:F2})");
                txt.AppendLine($"Points:     used {result.PointsUsed}  /  left {result.PointsRemaining}  (start {result.Original.ProgressionPoints})");
                txt.AppendLine($"Deficit:    {result.DeficitBefore:F1} → {result.Deficit:F1}");
                var bd = result.Breakdown;
                if (bd != null)
                {
                    txt.AppendLine(
                        $"Profile %:  S {bd.ProfileSPct:P0}  A {bd.ProfileAPct:P0}  B {bd.ProfileBPct:P0}  " +
                        $"weighted {bd.ProfileCompletionPct:P0}  (score +{bd.ProfileCompletionScore:F2})");
                    var (sT, aT, bT) = ProgressionEngine.GetFamilyTargets(result.Methodology);
                    txt.AppendLine($"Targets:    S≥{sT:P0} A≥{aT:P0} B≥{bT:P0}  family {ProgressionEngine.GetRoleFamily(result.Methodology)}");
                }
                if (result.LevelsGained != null && result.LevelsGained.Count > 0)
                {
                    var lv = string.Join(", ",
                        result.LevelsGained.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key)
                            .Select(kv => $"{kv.Key}:{kv.Value}"));
                    txt.AppendLine($"Levels:     {(string.IsNullOrEmpty(lv) ? "(none)" : lv)}");
                }
                {
                    var fd = ProgressionEngine.FormatFloorDiscounts(result.Original, result.Methodology);
                    txt.AppendLine($"FloorDisc:  {(string.IsNullOrEmpty(fd) ? "(none)" : fd)}");
                }
                txt.AppendLine(new string('-', 88));

                var log = result.AllocationLog ?? new List<string>();
                if (log.Count == 0)
                {
                    txt.AppendLine("(no allocation log lines)");
                    csv.Add($"{Escape(result.Original.Name)},{Escape(result.Methodology)},{Escape(result.Original.PlayerId)},{result.ScoreBefore:F2},{result.ScoreAfter:F2},{result.Gain:F2},{result.PointsUsed},{result.PointsRemaining},0,{Escape("(empty)")}");
                }
                else
                {
                    int lineNo = 0;
                    foreach (var line in log)
                    {
                        lineNo++;
                        txt.AppendLine(line);
                        csv.Add($"{Escape(result.Original.Name)},{Escape(result.Methodology)},{Escape(result.Original.PlayerId)},{result.ScoreBefore:F2},{result.ScoreAfter:F2},{result.Gain:F2},{result.PointsUsed},{result.PointsRemaining},{lineNo},{Escape(line)}");
                    }
                }
                txt.AppendLine();
            }

            var txtPath = Path.Combine(folder, StampedName("allocation_logs.txt", stamp));
            var csvPath = Path.Combine(folder, StampedName("allocation_logs.csv", stamp));
            var whyPath = Path.Combine(folder, StampedName("why_compare.csv", stamp));
            var readmePath = Path.Combine(folder, StampedName("README_for_Grok.txt", stamp));

            // Phase 7 ship QA footer
            txt.AppendLine();
            txt.AppendLine(new string('=', 88));
            txt.AppendLine("SHIP QA SUMMARY");
            txt.AppendLine(new string('-', 88));
            txt.AppendLine($"Player×role blocks exported: {players}");
            txt.AppendLine("Scope: ALL methodologies × natural/trainable players (UI view/filters ignored).");
            txt.AppendLine("Companion: why_compare.csv — one row per player×role with FitScore breakdown (Profile+Body+After×0.12), body metrics (arm/leg/CoG), ranks, floors, skills, attrs.");
            txt.AppendLine("Expect: Strict floor stages S→A→B (all S floors closed before A buys; all A before B); family % is display only.");
            txt.AppendLine("Expect: Stage lines show S/A/B floors closed counts + open counts; Open floors lists current-band gaps.");
            txt.AppendLine("Expect: Summary ✓ only when every effective floor in the band is met (not merely % ≥ family target).");
            txt.AppendLine("Expect: Shortlist roles include DMF-Def + DMF-Launch; no LB-Off/RB-Off in Build-all.");
            txt.AppendLine("Expect: FloorDisc summary + floor discount reasons section (or none) per allocate.");
            txt.AppendLine("Expect: Profile % header (S/A/B + weighted) on each player block (scoring display).");
            txt.AppendLine(new string('=', 88));

            File.WriteAllText(txtPath, txt.ToString(), Encoding.UTF8);
            File.WriteAllLines(csvPath, csv, Encoding.UTF8);
            WriteWhyCompareCsv(whyPath, compareRows);
            File.WriteAllText(readmePath,
                "eFootball Progression Planner — explainability dump\r\n"
                + "================================================\r\n\r\n"
                + "Hand this whole folder (or just why_compare.csv + the relevant allocation_logs slices) to Grok when asking\r\n"
                + "\"why was player A chosen / ranked above player B for role X?\".\r\n\r\n"
                + "Files:\r\n"
                + "  why_compare.csv       — PRIMARY: one row per player×role. Sort/filter by Role, then Rank.\r\n"
                + "                         Includes ScoreAfter, ScoreAfterAllSkills, GapToLeader, S/A/B floors, skills,\r\n"
                + "                         score breakdown, category levels, and key attr Before/After/Target.\r\n"
                + "  allocation_logs.txt   — Step-by-step point spend for every player×role.\r\n"
                + "  allocation_logs.csv   — Same log lines in spreadsheet form.\r\n\r\n"
                + "Suggested question format:\r\n"
                + "  Role: RB\r\n"
                + "  Players: Kofi Adeyemi 2nd vs Ruben Santoro\r\n"
                + "  Attach: why_compare rows + optional allocation log blocks for those two.\r\n",
                Encoding.UTF8);

            Log($"Exported allocation logs ({players} player×role blocks, all views, filters ignored) → {folder}");
            Log($"  {Path.GetFileName(txtPath)}  (readable logs)");
            Log($"  {Path.GetFileName(csvPath)}  (log lines CSV)");
            Log($"  {Path.GetFileName(whyPath)}  (why A over B — ranks/floors/skills/attrs)");
            Log($"  {Path.GetFileName(readmePath)}");
        }
        catch (Exception ex)
        {
            Log($"Export allocation logs error: {ex.Message}");
        }
    }

    private bool TryApplyRoleRankCache(ProgressionResult result, string meth, string affSuffix)
    {
        string ck = meth + "|" + affSuffix;
        if (!_roleRankCache.TryGetValue(ck, out var map))
            return false;
        if (!map.TryGetValue(result.Original.PlayerId, out var rc))
            return false;
        result.RoleRank = rc.Rank;
        result.RoleCount = rc.Count;
        result.LeaderScoreAfter = rc.Leader;
        result.GapToLeader = rc.Gap;
        return true;
    }

    /// <summary>
    /// Dense one-row-per-player×role CSV for head-to-head “why ranked higher” questions.
    /// </summary>
    private static void WriteWhyCompareCsv(string path, List<ProgressionResult> results)
    {
        // Stable key-attr columns: union of S/A/B floors across all roles (common set)
        var keyAttrs = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var meth in ProgressionEngine.AllMethodologies)
        {
            foreach (var band in new[] { "S", "A", "B" })
            {
                foreach (var attr in ProgressionEngine.GetPriorityFloors(meth, band).Keys)
                {
                    if (seen.Add(attr))
                        keyAttrs.Add(attr);
                }
            }
        }

        var headers = new List<string>
        {
            "Role", "Rank", "RoleCount", "Name", "PlayerId", "Affinity",
            "ScoreBefore", "ScoreAfter", "ScoreAfterAllSkills", "SkillGapUplift", "Gain", "GapToLeader", "LeaderScoreAfter",
            // FitScore = Fit_Profile + Fit_Body + Fit_AfterTerm (AfterTerm = ScoreUsed × 0.12)
            "FitScore", "FitScoreAllSkills",
            "Fit_Profile", "Fit_Body", "Fit_AfterTerm",
            "Fit_ProfileS", "Fit_ProfileA", "Fit_ProfileB",
            "Fit_WeightS", "Fit_WeightA", "Fit_WeightB",
            "Fit_ScoreUsed", "Fit_BodyReasons",
            "PointsPool", "PointsUsed", "PointsLeft",
            "DeficitBefore", "DeficitAfter",
            "S_Closed", "S_Total", "A_Closed", "A_Total", "B_Closed", "B_Total",
            "RequiredSkills", "SkillsOwned", "SkillsMissing", "SkillFlags",
            "FloorDiscounts",
            "Levels",
            "Nationality", "League", "Height", "ArmLength", "ArmCoverage", "LegCoverage",
            "JumpingHeight", "TorsoCollision", "CoGIndex", "LegLength",
            "Playstyle", "Joined"
        };
        headers.AddRange(ScoreBreakdownHeader().Split(','));
        foreach (var a in keyAttrs)
        {
            headers.Add($"{a}_Before");
            headers.Add($"{a}_After");
            headers.Add($"{a}_Target");
            headers.Add($"{a}_Band");
            headers.Add($"{a}_Met");
        }

        var lines = new List<string> { string.Join(",", headers) };
        string F(double x) => x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

        foreach (var r in results
            .OrderBy(x => x.Methodology, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.RoleRank <= 0 ? int.MaxValue : x.RoleRank)
            .ThenByDescending(x => x.ScoreAfter)
            .ThenBy(x => x.Original.Name, StringComparer.OrdinalIgnoreCase))
        {
            var o = r.Original;
            var t = r.Trained ?? o;
            var meth = r.Methodology;
            var affKey = ProgressionEngine.AffinityKey(meth);
            var affRaw = o.Affinities.GetValueOrDefault(affKey, "").Trim().ToUpperInvariant();
            var aff = affRaw == "N" ? "N" : affRaw == "T" ? "T" : (string.IsNullOrEmpty(affRaw) ? "None" : affRaw);

            var req = ProgressionEngine.GetRequiredSkills(meth);
            var owned = req.Where(sk => ProgressionEngine.HasSkill(o, sk)).ToArray();
            var missing = req.Where(sk => !ProgressionEngine.HasSkill(o, sk)).ToArray();
            var flags = r.SkillFlags != null && r.SkillFlags.Count > 0
                ? string.Join("; ", r.SkillFlags)
                : "";
            var levels = r.LevelsGained != null
                ? string.Join(";", ProgressionEngine.CategoryDisplayOrder
                    .Select(c => $"{c}:{(r.LevelsGained.TryGetValue(c, out var n) ? n : 0)}"))
                : "";
            var floorDisc = ProgressionEngine.FormatFloorDiscounts(o, meth) ?? "";

            var fit = ProgressionEngine.First23RoleFitBreakdown(o, meth, r, useAllSkillsScore: false);
            var fitAll = ProgressionEngine.First23RoleFitBreakdown(o, meth, r, useAllSkillsScore: true);
            static string F1(double x) => x.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
            static string F3(double x) => x.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);

            var cells = new List<string>
            {
                Escape(meth),
                r.RoleRank.ToString(),
                r.RoleCount.ToString(),
                Escape(o.Name),
                Escape(o.PlayerId),
                Escape(aff),
                F(r.ScoreBefore),
                F(r.ScoreAfter),
                F(r.ScoreAfterAllSkills),
                F(r.SkillGapUplift),
                F(r.Gain),
                F(r.GapToLeader),
                F(r.LeaderScoreAfter),
                F(fit.Total),
                F(fitAll.Total),
                F(fit.Profile),
                F(fit.Body),
                F(fit.AfterTerm),
                F3(fit.ProfileSPct),
                F3(fit.ProfileAPct),
                F3(fit.ProfileBPct),
                F3(fit.WeightS),
                F3(fit.WeightA),
                F3(fit.WeightB),
                F(fit.ScoreUsed),
                Escape(fit.BodyReasons),
                o.ProgressionPoints.ToString(),
                r.PointsUsed.ToString(),
                r.PointsRemaining.ToString(),
                F(r.DeficitBefore),
                F(r.Deficit),
                BandFloorPart(r, meth, 0),
                BandFloorPart(r, meth, 1),
                BandFloorPart(r, meth, 2),
                BandFloorPart(r, meth, 3),
                BandFloorPart(r, meth, 4),
                BandFloorPart(r, meth, 5),
                Escape(string.Join("; ", req)),
                Escape(string.Join("; ", owned)),
                Escape(string.Join("; ", missing)),
                Escape(flags),
                Escape(floorDisc),
                Escape(levels),
                Escape(o.Nationality ?? ""),
                Escape(o.League ?? ""),
                o.Height.ToString(),
                o.ArmLength.ToString(),
                F1(o.ArmCoverageRadius),
                F1(o.LegCoverageRadius),
                F1(o.JumpingHeight),
                F1(o.TorsoCollision),
                o.CenterOfGravityIndex.ToString(),
                o.LegLength.ToString(),
                Escape(o.Playstyle ?? ""),
                Escape(o.Joined ?? "")
            };
            cells.AddRange(ScoreBreakdownCsv(r).Split(','));

            foreach (var attr in keyAttrs)
            {
                int before = o.GetAttr(attr);
                int after = t.GetAttr(attr);
                string? band = ProgressionEngine.GetAttrBand(meth, attr);
                int target = 0;
                if (band != null)
                {
                    var floors = ProgressionEngine.GetEffectivePriorityFloors(o, meth, band);
                    floors.TryGetValue(attr, out target);
                }
                bool met = target <= 0 || after >= target;
                cells.Add(before.ToString());
                cells.Add(after.ToString());
                cells.Add(target.ToString());
                cells.Add(band ?? "");
                cells.Add(met ? "Y" : "N");
            }

            lines.Add(string.Join(",", cells));
        }

        File.WriteAllLines(path, lines, Encoding.UTF8);
    }



    /// <summary>Stable attribute order for export (category map order, unique).</summary>
    private static readonly string[] AttributeExportOrder =
        ProgressionEngine.Categories.Values.SelectMany(a => a).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    private static string AttributeBeforeAfterHeader()
    {
        var parts = new List<string>(AttributeExportOrder.Length * 2);
        foreach (var a in AttributeExportOrder)
        {
            parts.Add($"{a}_Before");
            parts.Add($"{a}_After");
        }
        return string.Join(",", parts);
    }

    private static string AttributeBeforeAfterCsv(ProgressionResult r)
    {
        var parts = new List<string>(AttributeExportOrder.Length * 2);
        foreach (var a in AttributeExportOrder)
        {
            int before = r.Original?.GetAttr(a) ?? 0;
            int after = r.Trained?.GetAttr(a) ?? before;
            parts.Add(before.ToString());
            parts.Add(after.ToString());
        }
        return string.Join(",", parts);
    }

    private static string CategoryLevelsHeader() =>
        string.Join(",", ProgressionEngine.CategoryDisplayOrder);

    private static string CategoryLevelsCsv(ProgressionResult r) =>
        string.Join(",", ProgressionEngine.CategoryDisplayOrder.Select(c =>
            (r.LevelsGained.TryGetValue(c, out var n) ? n : 0).ToString()));

    /// <summary>Readable affinity for role exports (N/T/None).</summary>
    private static string FormatAffinity(Player pl, string methodology)
    {
        var key = ProgressionEngine.AffinityKey(methodology);
        var raw = pl.Affinities.GetValueOrDefault(key, "").Trim().ToUpperInvariant();
        return raw == "N" ? "N (Natural)" : raw == "T" ? "T (Trainable)" : (string.IsNullOrEmpty(raw) ? "None" : raw);
    }

    /// <summary>Body / biomechanical metrics used for floor discounts and First23 fit.</summary>
    private static string BodyMetricsHeader() =>
        "Height,ArmLength,ArmCoverage,LegCoverage,JumpingHeight,TorsoCollision,CoGIndex";

    private static string BodyMetricsCsv(Player pl)
    {
        static string F1(double x) => x.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        return string.Join(",",
            pl.Height,
            pl.ArmLength,
            F1(pl.ArmCoverageRadius),
            F1(pl.LegCoverageRadius),
            F1(pl.JumpingHeight),
            F1(pl.TorsoCollision),
            pl.CenterOfGravityIndex);
    }

    /// <summary>Effective band floor closure counts (closed/total) after allocation.</summary>
    private static string BandFloorHeader() =>
        "S_Closed,S_Total,A_Closed,A_Total,B_Closed,B_Total,FloorDiscounts";

    private static string BandFloorCsv(ProgressionResult r, string methodology)
    {
        var trained = r.Trained ?? r.Original;
        var original = r.Original;
        static (int closed, int total) Count(Player p, string meth, string band)
        {
            int total = 0, open = 0;
            foreach (var (attr, floor) in ProgressionEngine.GetEffectivePriorityFloors(p, meth, band))
            {
                if (floor <= 0) continue;
                total++;
                if (p.GetAttr(attr) < floor) open++;
            }
            return (total - open, total);
        }
        var s = Count(trained, methodology, "S");
        var a = Count(trained, methodology, "A");
        var b = Count(trained, methodology, "B");
        var disc = ProgressionEngine.FormatFloorDiscounts(original, methodology);
        return $"{s.closed},{s.total},{a.closed},{a.total},{b.closed},{b.total},{Escape(disc)}";
    }

    /// <summary>Index: 0=S_closed,1=S_total,2=A_closed,3=A_total,4=B_closed,5=B_total.</summary>
    private static string BandFloorPart(ProgressionResult r, string methodology, int index)
    {
        var trained = r.Trained ?? r.Original;
        static (int closed, int total) Count(Player p, string meth, string band)
        {
            int total = 0, open = 0;
            foreach (var (attr, floor) in ProgressionEngine.GetEffectivePriorityFloors(p, meth, band))
            {
                if (floor <= 0) continue;
                total++;
                if (p.GetAttr(attr) < floor) open++;
            }
            return (total - open, total);
        }
        var s = Count(trained, methodology, "S");
        var a = Count(trained, methodology, "A");
        var b = Count(trained, methodology, "B");
        return index switch
        {
            0 => s.closed.ToString(),
            1 => s.total.ToString(),
            2 => a.closed.ToString(),
            3 => a.total.ToString(),
            4 => b.closed.ToString(),
            5 => b.total.ToString(),
            _ => ""
        };
    }

    private static string ScoreBreakdownHeader() =>
        "Base_Shooting,Base_Passing,Base_Dribbling,Base_Defending,Base_Physical,Base_GK,"
        + "Score_Base,Score_Penalties,Score_DiminishingDeduction,Score_FrameModifier,"
        + "Score_SkillBonus,Active_Skill_Count,"
        + "Synergy_Burst,Synergy_ShotLethality,Synergy_DuelResist,Synergy_Finesse,Synergy_Bulldozer,"
        + "Score_PlaystyleBonus,Score_TotalFinal,Profile_S_Pct,Profile_A_Pct,Profile_B_Pct,Profile_Completion,Profile_CompletionScore";

    private static string ScoreBreakdownCsv(ProgressionResult r)
    {
        var b = r.Breakdown ?? ProgressionEngine.ScoreDetailed(r.Trained, r.Methodology);
        string F(double x) => x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        return string.Join(",",
            F(b.BaseShooting), F(b.BasePassing), F(b.BaseDribbling),
            F(b.BaseDefending), F(b.BasePhysical), F(b.BaseGk),
            F(b.BaseWeightedScore),
            F(b.SubTargetPenalties),
            F(b.DiminishingReturnsDeduction),
            F(b.PhysicalFrameModifier),
            F(b.SkillBonus),
            b.ActiveSkillCount.ToString(),
            F(b.SynergyBurst),
            F(b.SynergyShotLethality),
            F(b.SynergyDuelResistance),
            F(b.SynergyFinesseCurler),
            F(b.SynergyBulldozer),
            F(b.PlaystyleOverrideBonus),
            F(b.TotalFinalScore),
            F(b.ProfileSPct),
            F(b.ProfileAPct),
            F(b.ProfileBPct),
            F(b.ProfileCompletionPct),
            F(b.ProfileCompletionScore));
    }

    private void WriteShortlistCsv(string folder, string stamp)
    {
        var catHeader = CategoryLevelsHeader();
        var sl = new List<string>
        {
            // Name, trainable categories, then scores/meta, global Rank last
            $"Name,{catHeader},Role,Affinity,FitScore,ScoreAfter,ScoreAfterAllSkills,SkillGapUplift,Gain,Deficit,PlayerId,SkillGaps,{BodyMetricsHeader()},{BandFloorHeader()},{ScoreBreakdownHeader()},Rank,{AttributeBeforeAfterHeader()}"
        };
        foreach (var entry in _settings.Shortlist)
        {
            var pl = _allPlayers.FirstOrDefault(x => x.PlayerId == entry.PlayerId);
            if (pl == null) continue;
            var r = GetOrAllocate(pl, entry.Methodology);
            ApplyRank(r, entry.Methodology);
            var gaps = string.Join("; ", ProgressionEngine.BuildSkillPanelItems(pl, entry.Methodology)
                .Where(i => !i.IsOwned).Select(i => i.Name));
            int rank = r.RoleRank > 0 ? r.RoleRank : 0;
            var aff = FormatAffinity(pl, entry.Methodology);
            var fit = ProgressionEngine.First23RoleFit(pl, entry.Methodology, r, RankUsingAllSkills);
            sl.Add($"{Escape(pl.Name)},{CategoryLevelsCsv(r)},{entry.Methodology},{aff},{fit:F2},{r.ScoreAfter:F2},{r.ScoreAfterAllSkills:F2},{r.SkillGapUplift:F2},{r.Gain:F2},{r.Deficit:F1},{entry.PlayerId},{Escape(gaps)},{BodyMetricsCsv(pl)},{BandFloorCsv(r, entry.Methodology)},{ScoreBreakdownCsv(r)},{rank},{AttributeBeforeAfterCsv(r)}");
        }
        File.WriteAllLines(Path.Combine(folder, StampedName("shortlist.csv", stamp)), sl);
    }

    private void WriteFirst23Csv(string folder, string stamp)
    {
        var catHeader = CategoryLevelsHeader();
        var lines = new List<string>
        {
            $"Name,{catHeader},Role,Affinity,FitScore,FitGapToNext,SelectionReason,Profile_S_Pct,Profile_A_Pct,Profile_B_Pct,Profile_Completion,Profile_Gap_S,Profile_Gap_A,Profile_Gap_B,Profile_Gap_Total,BodyBonus,ScoreAfter,Gain,Deficit,PlayerId,SkillGaps,Nationality,League,{BodyMetricsHeader()},{BandFloorHeader()},Rank,{ScoreBreakdownHeader()},{AttributeBeforeAfterHeader()}"
        };
        foreach (var entry in _settings.First23)
        {
            var pl = _allPlayers.FirstOrDefault(x => x.PlayerId == entry.PlayerId);
            if (pl == null) continue;
            var r = GetOrAllocate(pl, entry.Methodology);
            ApplyRank(r, entry.Methodology);
            double fit = entry.FitScore > 0
                ? entry.FitScore
                : ProgressionEngine.First23RoleFit(pl, entry.Methodology, r, RankUsingAllSkills);
            double gap = entry.FitGapToNext;
            string reason = entry.SelectionReason;
            if (string.IsNullOrWhiteSpace(reason))
                reason = ProgressionEngine.BuildFirst23Justification(
                    pl, r.Trained ?? pl, entry.Methodology, r, fit, gap);
            double body = ProgressionEngine.BodyFitBonus(pl, entry.Methodology);
            var bd = r.Breakdown;
            var gaps = string.Join("; ", ProgressionEngine.BuildSkillPanelItems(pl, entry.Methodology)
                .Where(i => !i.IsOwned).Select(i => i.Name));
            int rank = r.RoleRank > 0 ? r.RoleRank : 0;
            string F(double x) => x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            static int GapPct(double? f)
            {
                int pct = (int)Math.Round(Math.Clamp(f ?? 0, 0, 1) * 100.0);
                return Math.Max(0, 100 - pct);
            }
            int gS = GapPct(bd?.ProfileSPct), gA = GapPct(bd?.ProfileAPct), gB = GapPct(bd?.ProfileBPct);
            var aff = FormatAffinity(pl, entry.Methodology);
            lines.Add(
                $"{Escape(pl.Name)},{CategoryLevelsCsv(r)},{entry.Methodology},{aff},"
                + $"{F(fit)},{F(gap)},{Escape(reason)},"
                + $"{F(bd?.ProfileSPct ?? 0)},{F(bd?.ProfileAPct ?? 0)},{F(bd?.ProfileBPct ?? 0)},{F(bd?.ProfileCompletionPct ?? 0)},"
                + $"{gS},{gA},{gB},{gS + gA + gB},"
                + $"{F(body)},{r.ScoreAfter:F2},{r.Gain:F2},{r.Deficit:F1},{entry.PlayerId},{Escape(gaps)},"
                + $"{Escape(pl.Nationality)},{Escape(pl.League)},"
                + $"{BodyMetricsCsv(pl)},{BandFloorCsv(r, entry.Methodology)},"
                + $"{rank},{ScoreBreakdownCsv(r)},{AttributeBeforeAfterCsv(r)}");
        }
        File.WriteAllLines(Path.Combine(folder, StampedName("first23.csv", stamp)), lines);
        Log($"First 23 export: {_settings.First23.Count} rows with selection reasons.");
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        ThemeVariant = ThemeVariant switch
        {
            "Default" => "Dark",
            "Dark" => "Light",
            _ => "Default"
        };
        Log($"Theme: {ThemeVariant}");
    }


    [RelayCommand]
    private void StressLoadRows()
    {
        var roles = new[] { "GK", "CB", "LB", "RB", "DMF", "CMF", "AMF", "LWF", "RWF", "SS", "CF" };
        var attrsBase = new[]
        {
            "finishing", "acceleration", "speed", "dribbling", "tight_possession", "low_pass",
            "lofted_pass", "ball_control", "stamina", "def_awareness", "tackling", "physical_contact",
            "jumping", "heading", "kicking_power", "balance", "att_awareness", "aggression",
            "def_engagement", "set_piece", "curl", "gk_reflexes", "gk_reach", "gk_awareness",
            "gk_catching", "gk_parrying"
        };
        _allPlayers = new List<Player>(600);
        for (int i = 0; i < 600; i++)
        {
            var pos = roles[i % roles.Length];
            var attrs = attrsBase.ToDictionary(a => a, a => 65 + ((i + a.Length) % 25));
            _allPlayers.Add(new Player
            {
                Name = $"Stress {i:D3} {pos}",
                PlayerId = $"stress-{i}",
                Position = pos,
                Playstyle = "Box-to-Box",
                Nationality = "Testland",
                League = "Stress League",
                Height = 170 + (i % 25),
                ProgressionPoints = 10 + (i % 30),
                Affinities = new Dictionary<string, string> { [pos] = "N" },
                Attributes = attrs,
                Skills = new List<string> { "Through Passing", "Interception", "Fighting Spirit" }
            });
        }
        _cache.Clear();
            InvalidateRoleRanks();
        JoinedDataPresent = false;
        FilterNaturalOnly = false;
        FilterNewOnly = false;
        SelectedMethodology = "All";
        ShowEmptyState = false;
        RefreshGrid();
        Log($"Stress load: {_allPlayers.Count} players · {Rows.Count} rows shown");
    }

    [RelayCommand]
    private void ToggleDensity()
    {
        // Legacy cycle kept for any remaining bindings
        SetDensity(Density switch
        {
            "Comfortable" => "Dense",
            "Dense" => "Compact",
            _ => "Comfortable",
        });
    }

    [RelayCommand]
    private void SetDensity(string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode)) return;
        var m = mode.Trim();
        if (DisplayOptions.PresetValues(m) is not { } values) return;
        GridTextSize = values.Text;
        GridRowHeight = values.Row;
        Density = m;
        Log($"Display preset: {Density} (text {GridTextSize}, rows {GridRowHeight})");
    }


    private void InitColumnChoices()
    {
        ColumnChoices.Clear();
        var saved = _settings.VisibleColumns ?? new List<string>();
        var savedSet = new HashSet<string>(saved, StringComparer.OrdinalIgnoreCase);
        bool hasSaved = savedSet.Count > 0;

        // A column the saved choice has never seen (added in a later version) is shown once; every other
        // column follows the user's choice. (Until 2026-11-30 a fixed list of columns was forced back on at every
        // start, so hiding RSk, RSkW, Spark, League, AllSk or FitSk never stuck.) Settings from before
        // KnownColumns existed count every current column as known.
        var known = _settings.KnownColumns is { } k
            ? new HashSet<string>(k, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(AllGridColumns.Select(c => c.Key), StringComparer.OrdinalIgnoreCase);

        foreach (var (key, header) in AllGridColumns)
        {
            bool isVisible;
            if (!hasSaved)
                isVisible = true;
            else if (!known.Contains(key))
                isVisible = true; // added since the choice was saved → show it once
            else
                isVisible = savedSet.Contains(key);

            ColumnChoices.Add(new ColumnChoice
            {
                Key = key,
                Header = header,
                IsVisible = isVisible
            });
        }

        // Persist the merged choice and the columns it now covers
        _settings.VisibleColumns = ColumnChoices.Where(c => c.IsVisible).Select(c => c.Key).ToList();
        _settings.KnownColumns = ColumnChoices.Select(c => c.Key).ToList();
        _settings.Save();
    }


    [RelayCommand]
    private void ToggleColumnChooser()
    {
        ShowColumnChooser = !ShowColumnChooser;
        if (ShowColumnChooser) ShowHelpOverlay = false;
    }

    [RelayCommand]
    private void ApplyColumnChooser()
    {
        _settings.VisibleColumns = ColumnChoices.Where(c => c.IsVisible).Select(c => c.Key).ToList();
        _settings.KnownColumns = ColumnChoices.Select(c => c.Key).ToList();
        if (_settings.VisibleColumns.Count == 0)
        {
            // never hide everything — keep Name
            _settings.VisibleColumns = new List<string> { "Name", "Role", "After" };
            foreach (var c in ColumnChoices)
                c.IsVisible = _settings.VisibleColumns.Contains(c.Key);
        }
        _settings.Save();
        ShowColumnChooser = false;
        ColumnsChanged?.Invoke(this, EventArgs.Empty);
        Log($"Columns: {string.Join(", ", _settings.VisibleColumns)}");
    }

    [RelayCommand]
    private void CancelColumnChooser()
    {
        InitColumnChoices(); // revert
        ShowColumnChooser = false;
    }

    [RelayCommand]
    private void ResetColumns()
    {
        foreach (var c in ColumnChoices)
            c.IsVisible = true;
    }

    /// <summary>Raised when column visibility should be applied to the DataGrid.</summary>
    public event EventHandler? ColumnsChanged;

        public IReadOnlyList<string> GetVisibleColumnKeys() =>
        ColumnChoices.Where(c => c.IsVisible).Select(c => c.Key).ToList();

    /// <summary>Default pixel widths when settings has no override (matches grid XAML order).</summary>
    public static readonly Dictionary<string, double> DefaultColumnWidths = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Name"] = 148, ["Role"] = 72, ["Rank"] = 48, ["Gap"] = 52, ["Aff"] = 40,
        ["After"] = 56, ["AllSk"] = 56, ["Fit"] = 64, ["FitSk"] = 64, ["Spark"] = 72, ["Gain"] = 52, ["Def"] = 48,
        ["Pts"] = 48, ["Pos"] = 52, ["RSk"] = 48, ["RSkW"] = 56,
        ["Style"] = 110, ["Nation"] = 96, ["League"] = 120, ["Team"] = 110, ["H"] = 48
    };

    /// <summary>Bump with every change to <see cref="DefaultColumnWidths"/>, listing the old values below.</summary>
    public const int ColumnLayoutVersion = 3;

    /// <summary>Defaults before layout version 2 (Fit/FitSk clipped "100.92"; Pos was far wider than "AMF").</summary>
    static readonly Dictionary<string, double> ColumnWidthsBeforeV2 = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Fit"] = 52, ["FitSk"] = 52, ["Pos"] = 96, ["Aff"] = 48,
    };

    /// <summary>
    /// Saved widths that still equal an old default were never resized by the user (the defaults are
    /// written into settings), so drop them and let the new defaults apply. User-resized widths stay.
    /// </summary>
    void MigrateColumnWidths()
    {
        if (_settings.ColumnLayoutVersion >= ColumnLayoutVersion) return;
        // Version 3: columns fit their content, and saved widths are only the ones the user drags. Older
        // settings held every column's width (defaults were written in), so they are re-fitted once.
        if (_settings.ColumnLayoutVersion < 3) _settings.ColumnWidths?.Clear();
        else if (_settings.ColumnWidths != null)
        {
            foreach (var (key, oldDefault) in ColumnWidthsBeforeV2)
                if (_settings.ColumnWidths.TryGetValue(key, out var w) && Math.Abs(w - oldDefault) < 0.5)
                    _settings.ColumnWidths.Remove(key);
        }
        _settings.ColumnLayoutVersion = ColumnLayoutVersion;
        _settings.Save();
    }

    /// <summary>The width the user dragged this column to, or null when it fits its content.</summary>
    public double? SavedColumnWidth(string key) =>
        _settings.ColumnWidths != null && _settings.ColumnWidths.TryGetValue(key, out var w) && w >= 24 ? w : null;

    public double GetColumnWidth(string key)
    {
        if (_settings.ColumnWidths != null
            && _settings.ColumnWidths.TryGetValue(key, out var w)
            && w >= 24)
            return w;
        return DefaultColumnWidths.TryGetValue(key, out var d) ? d : 48;
    }

    public void SetColumnWidth(string key, double width)
    {
        if (string.IsNullOrEmpty(key) || width < 24) return;
        _settings.ColumnWidths ??= new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        double rounded = Math.Round(width);
        if (_settings.ColumnWidths.TryGetValue(key, out var prev) && Math.Abs(prev - rounded) < 0.5)
            return;
        _settings.ColumnWidths[key] = rounded;
        _settings.Save();
    }

    [RelayCommand]
    private void ToggleHelp()
    {
        ShowHelpOverlay = !ShowHelpOverlay;
        if (ShowHelpOverlay) ShowColumnChooser = false;
    }

    [RelayCommand]
    private void CloseHelp() => ShowHelpOverlay = false;

    public static readonly string[] MethodSortOrderList =
    {
        "GK", "GK-Sub",
        "CB", "CB-Sub",
        "LB-Def", "LB-Def-Sub",
        "RB-Def", "RB-Def-Sub",
        "LMF-Def", "LMF-Def-Sub",
        "RMF-Def", "RMF-Def-Sub",
        "DMF-Def", "DMF-Def-Sub",
        "DMF-Pivot", "DMF-Pivot-Sub",
        "DMF-Launch", "DMF-Launch-Sub",
        "DMF", "DMF-Sub",
        "LB-Off", "LB-Off-Sub", "RB-Off", "RB-Off-Sub",
        "CMF", "CMF-Sub",
        "AMF", "AMF-Sub",
        "AMF-Pass", "AMF-Pass-Sub",
        "AMF-Drib", "AMF-Drib-Sub",
        "AMF-Speed", "AMF-Speed-Sub",
        "LWF-Cut", "LWF-Cut-Sub", "RWF-Cut", "RWF-Cut-Sub",
        "LWF-Cross", "LWF-Cross-Sub", "RWF-Cross", "RWF-Cross-Sub",
        "SS", "SS-Sub",
        "CF-Pace", "CF-Pace-Sub",
        "CF-Trgt", "CF-Trgt-Sub"
    };

    /// <summary>First 23 team-sheet position order (wide mids sit after AMF, SS before CF).</summary>
    static readonly string[] First23PositionOrder =
        { "GK", "CB", "LB", "RB", "DMF", "CMF", "AMF", "LMF", "RMF", "LWF", "RWF", "SS", "CF" };

    /// <summary>
    /// First 23 sort key: position line, then starters before subs (GK, GK-Sub, CB, CB-Sub, LB, LB-Sub … CF, CF-Sub).
    /// Position comes from the role definition, so custom roles slot in with their position.
    /// </summary>
    public static int First23SortKey(string? methodology)
    {
        if (string.IsNullOrEmpty(methodology)) return 999;
        var role = Domain.Roles.RoleRegistry.Get(methodology);
        string pos = role?.Position ?? "";
        int p = Array.IndexOf(First23PositionOrder, pos);
        if (p < 0) p = First23PositionOrder.Length;
        bool sub = role?.IsSub ?? methodology.EndsWith("-Sub", StringComparison.OrdinalIgnoreCase);
        return p * 2 + (sub ? 1 : 0);
    }

    /// <summary>
    /// First 23 default order: the XI by position (GK → CF), then the bench (sub roles) in the same position order.
    /// </summary>
    public static int First23XiThenBenchKey(string? methodology)
    {
        int key = First23SortKey(methodology);
        // First23SortKey = position * 2 + (sub ? 1 : 0): move the sub bit to the front.
        return key >= 999 ? key : (key % 2) * 100 + key / 2;
    }

    public static int MethodOrderIndex(string? methodology)
    {
        if (string.IsNullOrEmpty(methodology)) return 999;
        int i = Array.IndexOf(MethodSortOrderList, methodology);
        return i >= 0 ? i : 500;
    }

    private static string Escape(string s) =>
        s.Contains(',') || s.Contains('"') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
}
