using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Defensive threat check: your First 23 defenders against the strongest attackers in the pool, in three
/// duels with stated rules (Docs/SOURCES_LEDGER.md):
/// <list type="bullet">
/// <item>Aerial: header reach = height + 0.74 cm per Jump point (eF2027 code read). Higher reach wins.</item>
/// <item>Physical: Physical Contact is a head-to-head comparison; within 9 of the attacker avoids the heavy
/// reaction ("90 is enough against a 99", eF2027 code read).</item>
/// <item>Pace: Acceleration compared on the game's 60/90 value curve; more than <see cref="PaceGapGameValue"/>
/// behind is counted as losing the race (judgement threshold).</item>
/// </list>
/// All values are in-match (manager boost applied by the caller).
/// </summary>
public static class ThreatCheck
{
    public const double JumpCmPerPoint = 0.74;
    public const int PhysicalHeavyReactionGap = 9;
    /// <summary>Judgement: ≈ 3 raw Acceleration points below 90 (or ≈ 7 above it, where points are worth ~40%).</summary>
    public const double PaceGapGameValue = 5.0;

    public sealed record Card(string Name, string Role, int Height, int Jump, int PhysicalContact, int Acceleration, int Speed);

    public enum Kind { Aerial, Physical, Pace }

    public sealed record Duel(Kind Kind, Card Defender, Card Attacker, double Margin, string Detail)
    {
        public bool Lost => Margin < 0;
    }

    public static double Reach(Card c) => c.Height + JumpCmPerPoint * c.Jump;

    public static Duel Aerial(Card d, Card a)
    {
        double m = Reach(d) - Reach(a);
        return new Duel(Kind.Aerial, d, a, m,
            $"reach {Reach(d):0.0} vs {Reach(a):0.0} cm ({d.Height} cm + Jump {d.Jump} vs {a.Height} cm + Jump {a.Jump})");
    }

    public static Duel Physical(Card d, Card a)
    {
        double m = d.PhysicalContact - (a.PhysicalContact - PhysicalHeavyReactionGap);
        return new Duel(Kind.Physical, d, a, m, $"PC {d.PhysicalContact} vs {a.PhysicalContact} (needs ≥ {a.PhysicalContact - PhysicalHeavyReactionGap})");
    }

    public static Duel Pace(Card d, Card a)
    {
        double gap = ProgressionEngine.GameValue("acceleration", a.Acceleration) - ProgressionEngine.GameValue("acceleration", d.Acceleration);
        double m = PaceGapGameValue - gap;
        return new Duel(Kind.Pace, d, a, m, $"Accel {d.Acceleration} vs {a.Acceleration}, Speed {d.Speed} vs {a.Speed}");
    }

    public sealed record Report(
        IReadOnlyList<Card> Defenders,
        IReadOnlyList<Card> AerialThreats,
        IReadOnlyList<Card> PhysicalThreats,
        IReadOnlyList<Card> PaceThreats,
        IReadOnlyList<Duel> Duels);

    public static Report Evaluate(IReadOnlyList<Card> defenders, IReadOnlyList<Card> aerial,
        IReadOnlyList<Card> physical, IReadOnlyList<Card> pace)
    {
        var duels = new List<Duel>();
        foreach (var d in defenders)
        {
            duels.AddRange(aerial.Select(a => Aerial(d, a)));
            duels.AddRange(physical.Select(a => Physical(d, a)));
            duels.AddRange(pace.Select(a => Pace(d, a)));
        }
        return new Report(defenders, aerial, physical, pace, duels);
    }

    public static string ToMarkdown(Report r, string squadName, int managerBoost, DateTime when)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("# Defensive threat check");
        sb.AppendLine();
        sb.AppendLine($"Squad: **{squadName}** · {when.ToString("yyyy-MM-dd HH:mm", inv)} · in-match values (manager boost +{managerBoost})");
        sb.AppendLine();
        sb.AppendLine("Your First 23 defenders (CB, full-backs, DMF) against the strongest attackers in your pool, each built for an attacking role.");
        sb.AppendLine("Long Ball Counter's weak match-ups (Possession Game, Out Wide) attack a deep block with crosses, lobs and runners, so these duels are the ones that matter.");
        sb.AppendLine();
        sb.AppendLine("| Duel | Rule | Basis |");
        sb.AppendLine("|---|---|---|");
        sb.AppendLine($"| Aerial | header reach = height + {JumpCmPerPoint.ToString(inv)} cm × Jump; higher reach wins | eF2027 code read |");
        sb.AppendLine($"| Physical | lose if the attacker's PC is more than {PhysicalHeavyReactionGap} above yours (heavy reaction) | eF2027 code read |");
        sb.AppendLine($"| Pace | lose if more than {PaceGapGameValue.ToString(inv)} behind in Acceleration on the 60/90 value curve | **judgement threshold** |");
        sb.AppendLine();

        string WL(IEnumerable<Duel> ds)
        {
            var list = ds.ToList();
            int lost = list.Count(x => x.Lost);
            string worst = lost == 0 ? "" : " · worst vs " + list.OrderBy(x => x.Margin).First().Attacker.Name;
            return $"{list.Count - lost}–{lost}{worst}";
        }

        sb.AppendLine("## Summary (won–lost)");
        sb.AppendLine();
        sb.AppendLine("| Defender | Role | H / Jump / reach | Aerial | PC | Physical | Accel | Pace |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var d in r.Defenders)
        {
            var mine = r.Duels.Where(x => ReferenceEquals(x.Defender, d)).ToList();
            sb.AppendLine($"| {d.Name} | {d.Role} | {d.Height} / {d.Jump} / {Reach(d):0.0} | " +
                          $"{WL(mine.Where(x => x.Kind == Kind.Aerial))} | {d.PhysicalContact} | {WL(mine.Where(x => x.Kind == Kind.Physical))} | " +
                          $"{d.Acceleration} | {WL(mine.Where(x => x.Kind == Kind.Pace))} |");
        }
        sb.AppendLine();

        var lostDuels = r.Duels.Where(x => x.Lost).OrderBy(x => x.Margin).Take(15).ToList();
        sb.AppendLine("## Biggest lost duels");
        sb.AppendLine();
        if (lostDuels.Count == 0)
            sb.AppendLine("None: every defender wins or holds every duel checked.");
        else
        {
            sb.AppendLine("| Duel | Defender | Attacker | Short by | Detail |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var x in lostDuels)
            {
                string unit = x.Kind switch { Kind.Aerial => " cm", Kind.Physical => " PC", _ => " (game value)" };
                sb.AppendLine($"| {x.Kind} | {x.Defender.Name} ({x.Defender.Role}) | {x.Attacker.Name} ({x.Attacker.Role}) | {(-x.Margin).ToString("0.0", inv)}{unit} | {x.Detail} |");
            }
        }
        sb.AppendLine();

        void Threats(string title, IReadOnlyList<Card> cards, Func<Card, string> metric)
        {
            sb.AppendLine($"### {title}");
            foreach (var c in cards) sb.AppendLine($"- {c.Name} ({c.Role}): {metric(c)}");
            sb.AppendLine();
        }
        sb.AppendLine("## Threats used (from your pool)");
        sb.AppendLine();
        Threats("Aerial", r.AerialThreats, c => $"{c.Height} cm, Jump {c.Jump} → reach {Reach(c):0.0} cm");
        Threats("Physical", r.PhysicalThreats, c => $"PC {c.PhysicalContact}");
        Threats("Pace", r.PaceThreats, c => $"Accel {c.Acceleration}, Speed {c.Speed}");

        sb.AppendLine("## Fixes the planner can make");
        sb.AppendLine("- Aerial: Jump is CB's first spare-point sink; height is fixed, so a short CB facing tall targets is a selection issue (Fit already favours taller CBs). Aerial Superiority (+5 PC in aerial duels) and Aerial Fort (+4 PC and Jump in your own box) help.");
        sb.AppendLine("- Physical: a CB at PC 90+ avoids the heavy reaction against anyone up to 99.");
        sb.AppendLine("- Pace: deep-block CBs don't need to win races; full-backs and the DMF facing wingers do. Acceleration is in their A tier.");
        return sb.ToString();
    }
}
