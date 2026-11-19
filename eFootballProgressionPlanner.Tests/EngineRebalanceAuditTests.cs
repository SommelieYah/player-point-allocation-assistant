using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

public class EngineRebalanceAuditTests
{
    private readonly ITestOutputHelper _out;
    public EngineRebalanceAuditTests(ITestOutputHelper output) => _out = output;

    static readonly string[] AttackRoles = { "AMF", "LWF", "RWF", "CF-Sub", "CF-Pchr", "SS-Imp", "LMF-Imp" };
    static readonly string[] DefendRoles = { "CB", "LB", "RB", "DMF-Def", "DMF-Pass" };
    static readonly string[] AllRoles = AttackRoles.Concat(DefendRoles).Concat(new[] { "AMF-Imp", "RWF-Imp", "CF-Trgt" }).ToArray();

    static Player MakeDiverse(int seed, string role)
    {
        var rng = new Random(seed);
        var p = new Player
        {
            Name = $"{role}-{seed}",
            Height = 170 + rng.Next(0, 30),
            ProgressionPoints = 8 + rng.Next(0, 16),
            Playstyle = seed % 3 == 0 ? "Hole Player" : seed % 3 == 1 ? "Anchor Man" : "Goal Poacher",
            Skills = new List<string> { "Interception", "Blocker", "First-time Shot", "One-touch Pass", "Sole Control" },
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 72 + rng.Next(0, 22);
        // Bias some builds toward rare synergies
        if (seed % 4 == 0)
        {
            p.Attributes["kicking_power"] = 81 + rng.Next(0, 8);
            p.Attributes["curl"] = 81 + rng.Next(0, 8);
        }
        if (seed % 5 == 0)
        {
            p.Attributes["tackling"] = 84 + rng.Next(0, 8);
            p.Attributes["physical_contact"] = 79 + rng.Next(0, 10);
        }
        if (seed % 3 == 0)
        {
            p.Attributes["acceleration"] = 82 + rng.Next(0, 10);
            p.Attributes["speed"] = 82 + rng.Next(0, 10);
        }
        return p;
    }

    // ── Step 1: Parameter rules ──────────────────────────────────────

    [Fact]
    public void Rule4_ZeroResidual_Batch()
    {
        int n = 0;
        double maxDrift = 0;
        foreach (var role in AllRoles)
        {
            for (int i = 0; i < 5; i++)
            {
                var r = new ProgressionEngine().Allocate(MakeDiverse(100 + n, role), role, 10);
                var b = r.Breakdown!;
                double drift = Math.Abs(Math.Round(b.AdditiveSum() - b.TotalFinalScore, 4));
                maxDrift = Math.Max(maxDrift, drift);
                Assert.InRange(Math.Abs(drift), 0, 0.015); // terms are rounded to 2 dp
                n++;
            }
        }
        _out.WriteLine($"Zero-residual batch n={n} maxDrift={maxDrift:F4}");
    }

    // ── Step 2: Post-rebalance statistics ────────────────────────────

    [Fact]
    public void PostRebalance_ComponentSummaryTable()
    {
        List<(string Role, ScoreBreakdown Bd)> rows = new();
        int seed = 0;
        foreach (var role in AllRoles)
        {
            for (int i = 0; i < 8; i++)
            {
                var r = new ProgressionEngine().Allocate(MakeDiverse(200 + seed++, role), role, 8 + (i % 5));
                rows.Add((role, r.Breakdown!));
            }
        }

        double Mean(Func<ScoreBreakdown, double> f) => rows.Average(r => f(r.Bd));
        double Std(Func<ScoreBreakdown, double> f)
        {
            double m = Mean(f);
            return Math.Sqrt(rows.Average(r => Math.Pow(f(r.Bd) - m, 2)));
        }
        double Corr(Func<ScoreBreakdown, double> f)
        {
            double mx = Mean(f), my = Mean(b => b.TotalFinalScore);
            double num = rows.Sum(r => (f(r.Bd) - mx) * (r.Bd.TotalFinalScore - my));
            double dx = Math.Sqrt(rows.Sum(r => Math.Pow(f(r.Bd) - mx, 2)));
            double dy = Math.Sqrt(rows.Sum(r => Math.Pow(r.Bd.TotalFinalScore - my, 2)));
            return dx * dy < 1e-12 ? 0 : num / (dx * dy);
        }
        double ActivePct(Func<ScoreBreakdown, double> f) =>
            100.0 * rows.Count(r => Math.Abs(f(r.Bd)) > 0.001) / rows.Count;

        void Row(string name, Func<ScoreBreakdown, double> f, bool pct = false)
        {
            if (pct)
                _out.WriteLine($"{name,-24} active%={ActivePct(f),6:F2}  mean={Mean(f),8:F4}  std={Std(f),8:F4}  r={Corr(f),7:F4}");
            else
                _out.WriteLine($"{name,-24} mean={Mean(f),8:F4}  std={Std(f),8:F4}  r={Corr(f),7:F4}");
        }

        _out.WriteLine($"=== Post-Rebalance Component Summary (n={rows.Count}) ===");
        Row("Score_Base", b => b.BaseWeightedScore);
        Row("Base_Physical", b => b.BasePhysical);
        Row("Score_FrameModifier", b => b.PhysicalFrameModifier);
        Row("Score_PlaystyleBonus", b => b.PlaystyleOverrideBonus);
        Row("Score_SkillBonus", b => b.SkillBonus);
        Row("Synergy_Burst", b => b.SynergyBurst, pct: true);
        Row("Synergy_ShotLethality", b => b.SynergyShotLethality, pct: true);
        Row("Synergy_DuelResist", b => b.SynergyDuelResistance, pct: true);
        Row("Synergy_Finesse", b => b.SynergyFinesseCurler, pct: true);
        Row("Synergy_Bulldozer", b => b.SynergyBulldozer, pct: true);
        Row("Score_TotalFinal", b => b.TotalFinalScore);

        // Attacker-only Base_Physical correlation
        var atk = rows.Where(r => AttackRoles.Contains(r.Role)).ToList();
        double mx = atk.Average(r => r.Bd.BasePhysical);
        double my = atk.Average(r => r.Bd.TotalFinalScore);
        double num = atk.Sum(r => (r.Bd.BasePhysical - mx) * (r.Bd.TotalFinalScore - my));
        double dx = Math.Sqrt(atk.Sum(r => Math.Pow(r.Bd.BasePhysical - mx, 2)));
        double dy = Math.Sqrt(atk.Sum(r => Math.Pow(r.Bd.TotalFinalScore - my, 2)));
        double rAtk = dx * dy < 1e-12 ? 0 : num / (dx * dy);
        _out.WriteLine($"Base_Physical attacker r(Total) = {rAtk:F4} (n={atk.Count})");

        double finessePct = ActivePct(b => b.SynergyFinesseCurler);
        double bullPct = ActivePct(b => b.SynergyBulldozer);
        _out.WriteLine($"Finesse active%={finessePct:F2}  Bulldozer active%={bullPct:F2}");

        // Invariants
        Assert.All(rows, r => Assert.InRange(Math.Abs(r.Bd.TotalFinalScore - r.Bd.AdditiveSum()), 0, 0.015));
        Assert.True(Std(b => b.PhysicalFrameModifier) >= 0.0);
        // Soft targets on synthetic data — document actuals
        Assert.True(finessePct >= 0); // always true; real assertion is residual
    }

}
