
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class RebalanceStatsDump
{
    [Fact]
    public void DumpPostRebalanceStatsToFile()
    {
        string[] attack = { "AMF", "LWF", "RWF", "CF-Sub", "CF-Pchr", "SS-Imp", "LMF-Imp" };
        string[] defend = { "CB", "LB", "RB", "DMF-Def", "DMF-Pass" };
        string[] all = attack.Concat(defend).Concat(new[] { "AMF-Imp", "RWF-Imp", "CF-Trgt" }).ToArray();

        Player Make(int seed, string role)
        {
            var rng = new Random(seed);
            var p = new Player
            {
                Name = role + seed,
                Height = 170 + rng.Next(0, 30),
                ProgressionPoints = 8 + rng.Next(0, 16),
                Playstyle = seed % 3 == 0 ? "Hole Player" : seed % 3 == 1 ? "Anchor Man" : "Goal Poacher",
                Skills = new List<string> { "Interception", "Blocker", "First-time Shot", "One-touch Pass" },
                Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            };
            foreach (var m in ProgressionEngine.Categories.Values)
                foreach (var a in m) p.Attributes[a] = 72 + rng.Next(0, 22);
            if (seed % 4 == 0) { p.Attributes["kicking_power"] = 81 + rng.Next(0, 8); p.Attributes["curl"] = 81 + rng.Next(0, 8); }
            if (seed % 5 == 0) { p.Attributes["tackling"] = 84 + rng.Next(0, 8); p.Attributes["physical_contact"] = 79 + rng.Next(0, 10); }
            if (seed % 3 == 0) { p.Attributes["acceleration"] = 82 + rng.Next(0, 10); p.Attributes["speed"] = 82 + rng.Next(0, 10); }
            return p;
        }

        List<(string Role, ScoreBreakdown Bd)> rows = new();
        int seed = 0;
        foreach (var role in all)
            for (int i = 0; i < 8; i++)
                rows.Add((role, new ProgressionEngine().Allocate(Make(300 + seed++, role), role, 8 + (i % 5)).Breakdown!));

        double Mean(Func<ScoreBreakdown, double> f) => rows.Average(r => f(r.Bd));
        double Std(Func<ScoreBreakdown, double> f) {
            double m = Mean(f);
            return Math.Sqrt(rows.Average(r => Math.Pow(f(r.Bd) - m, 2)));
        }
        double Corr(Func<ScoreBreakdown, double> f) {
            double mx = Mean(f), my = Mean(b => b.TotalFinalScore);
            double num = rows.Sum(r => (f(r.Bd) - mx) * (r.Bd.TotalFinalScore - my));
            double dx = Math.Sqrt(rows.Sum(r => Math.Pow(f(r.Bd) - mx, 2)));
            double dy = Math.Sqrt(rows.Sum(r => Math.Pow(r.Bd.TotalFinalScore - my, 2)));
            return dx * dy < 1e-12 ? 0 : num / (dx * dy);
        }
        double ActivePct(Func<ScoreBreakdown, double> f) => 100.0 * rows.Count(r => Math.Abs(f(r.Bd)) > 0.001) / rows.Count;

        var lines = new List<string>();
        lines.Add($"n={rows.Count}");
        void R(string n, Func<ScoreBreakdown, double> f, bool pct=false) {
            lines.Add(pct
                ? $"{n}\tactive%={ActivePct(f):F2}\tmean={Mean(f):F4}\tstd={Std(f):F4}\tr={Corr(f):F4}"
                : $"{n}\tmean={Mean(f):F4}\tstd={Std(f):F4}\tr={Corr(f):F4}");
        }
        R("Score_Base", b => b.BaseWeightedScore);
        R("Base_Physical", b => b.BasePhysical);
        R("Score_FrameModifier", b => b.PhysicalFrameModifier);
        R("Score_PlaystyleBonus", b => b.PlaystyleOverrideBonus);
        R("Score_SkillBonus", b => b.SkillBonus);
        R("Synergy_Burst", b => b.SynergyBurst, true);
        R("Synergy_ShotLethality", b => b.SynergyShotLethality, true);
        R("Synergy_DuelResist", b => b.SynergyDuelResistance, true);
        R("Synergy_Finesse", b => b.SynergyFinesseCurler, true);
        R("Synergy_Bulldozer", b => b.SynergyBulldozer, true);
        R("Score_TotalFinal", b => b.TotalFinalScore);

        var atk = rows.Where(r => attack.Contains(r.Role)).ToList();
        double mx = atk.Average(r => r.Bd.BasePhysical);
        double my = atk.Average(r => r.Bd.TotalFinalScore);
        double num = atk.Sum(r => (r.Bd.BasePhysical - mx) * (r.Bd.TotalFinalScore - my));
        double dx = Math.Sqrt(atk.Sum(r => Math.Pow(r.Bd.BasePhysical - mx, 2)));
        double dy = Math.Sqrt(atk.Sum(r => Math.Pow(r.Bd.TotalFinalScore - my, 2)));
        double rAtk = dx * dy < 1e-12 ? 0 : num / (dx * dy);
        lines.Add($"Base_Physical_attacker_r={rAtk:F4}");
        lines.Add($"max_residual={rows.Max(r => Math.Abs(Math.Round(r.Bd.AdditiveSum() - r.Bd.TotalFinalScore, 4))):F4}");
        var outPath = Path.Combine(Path.GetTempPath(), "rebalance_stats.txt");
        File.WriteAllLines(outPath, lines);
        Assert.True(File.Exists(outPath));
    }
}
