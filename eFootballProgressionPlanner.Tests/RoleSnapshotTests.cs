using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Runs on its own: ProgressionEngine.ManagerBoost is static and other tests change it.
/// </summary>
[CollectionDefinition("EngineGlobals", DisableParallelization = true)]
public class EngineGlobalsCollection { }

/// <summary>
/// Golden-master guard for role behaviour. Every card in Fixtures/players_invented.csv (an invented
/// squad, see Tools/make_test_squad.py) is allocated and scored under every methodology; the output
/// must match Fixtures/role_snapshot.golden.txt exactly.
///
/// Intended for behaviour-preserving refactors (e.g. moving role tables into a registry).
/// When a behaviour change is deliberate, regenerate:
///   set UPDATE_ROLE_SNAPSHOT=1, run this test, review the golden diff, commit it.
/// </summary>
[Collection("EngineGlobals")]
public class RoleSnapshotTests
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Fact]
    public void AllRoles_AllFixturePlayers_MatchGolden() =>
        CheckGolden("players_invented.csv", "role_snapshot.golden.txt");

    static void CheckGolden(string fixture, string golden)
    {
        var dir = FixturesDir();
        var players = new CsvPlayerLoader().Load(Path.Combine(dir, fixture));
        Assert.True(players.Count > 100, $"fixture should load >100 players, got {players.Count}");

        int prevBoost = ProgressionEngine.ManagerBoost;
        var prevScoring = ProgressionEngine.Scoring;
        var prevCulture = CultureInfo.CurrentCulture;
        string actual;
        try
        {
            CultureInfo.CurrentCulture = Inv;                  // same snapshot whatever the PC's locale
            ProgressionEngine.Scoring = ScoringModel.Curve;    // golden covers the shipped (default) model
            actual = BuildSnapshot(players);
        }
        finally
        {
            ProgressionEngine.ManagerBoost = prevBoost;
            ProgressionEngine.Scoring = prevScoring;
            CultureInfo.CurrentCulture = prevCulture;
        }

        // Compare with "\n" line endings everywhere: Windows writes "\r\n" (AppendLine) and git may
        // check the golden file out with either ending depending on the machine's settings.
        actual = actual.Replace("\r\n", "\n");
        var goldenPath = Path.Combine(dir, golden);
        if (Environment.GetEnvironmentVariable("UPDATE_ROLE_SNAPSHOT") == "1" || !File.Exists(goldenPath))
        {
            File.WriteAllText(goldenPath, actual);
            return;
        }

        var expected = File.ReadAllText(goldenPath).Replace("\r\n", "\n");
        if (expected == actual) return;

        var e = expected.Split('\n');
        var a = actual.Split('\n');
        var diffs = new List<string>();
        for (int i = 0; i < Math.Max(e.Length, a.Length) && diffs.Count < 8; i++)
        {
            var el = i < e.Length ? e[i] : "<missing>";
            var al = i < a.Length ? a[i] : "<missing>";
            if (el != al) diffs.Add($"line {i + 1}\n  expected: {el}\n  actual:   {al}");
        }
        Assert.Fail($"Role snapshot differs ({e.Length} vs {a.Length} lines). First differences:\n" + string.Join("\n", diffs));
    }

    static string BuildSnapshot(List<Player> players)
    {
        var sb = new StringBuilder();
        var roles = ProgressionEngine.AllMethodologies;

        // --- Role lists ---
        sb.Append("LIST|All|").AppendLine(string.Join(",", ProgressionEngine.AllMethodologies));
        sb.Append("LIST|Shortlist|").AppendLine(string.Join(",", ProgressionEngine.ShortlistMethodologies));
        sb.Append("LIST|First23|").AppendLine(string.Join(",", ProgressionEngine.First23Slots.Select(s => $"{s.Role}:{s.Count}")));

        // --- Static role definition outputs ---
        foreach (var m in roles)
        {
            var (fs, fa, fb) = ProgressionEngine.GetFamilyTargets(m);
            var (cs, ca, cb) = ProgressionEngine.GetProfileCompletionWeights(m);
            var (aa, ab) = ProgressionEngine.GetConcurrentAbWeights(m);
            sb.Append("ROLE|").Append(m)
              .Append("|S=").Append(Fmt(ProgressionEngine.GetPriorityFloors(m, "S")))
              .Append("|A=").Append(Fmt(ProgressionEngine.GetPriorityFloors(m, "A")))
              .Append("|B=").Append(Fmt(ProgressionEngine.GetPriorityFloors(m, "B")))
              .Append("|P0=").Append(Fmt(ProgressionEngine.GetP0Floors(m)))
              .Append("|req=").Append(string.Join(",", ProgressionEngine.GetRequiredSkills(m)))
              .Append("|fam=").Append(ProgressionEngine.GetRoleFamily(m))
              .Append("|atk=").Append(ProgressionEngine.IsAttackingMethodology(m))
              .Append("|sub=").Append(ProgressionEngine.IsSubMethodology(m))
              .Append("|aff=").Append(ProgressionEngine.AffinityKey(m))
              .Append("|dual=").Append(ProgressionEngine.RequiresSecondPosition(m))
              .Append("|sinks=").Append(string.Join(",", ProgressionEngine.GetResidualPreferAttrs(m)))
              .Append("|famT=").Append(D(fs)).Append(',').Append(D(fa)).Append(',').Append(D(fb))
              .Append("|compW=").Append(D(cs)).Append(',').Append(D(ca)).Append(',').Append(D(cb))
              .Append("|abW=").Append(D(aa)).Append(',').Append(D(ab))
              .Append("|stam=").Append(ProgressionEngine.GetStaminaSoftCap(m))
              .Append("|comb=").Append(ProgressionEngine.GetCombinedFloor(m))
              .Append("|w=").Append(string.Join(",", ProgressionEngine.GetWeights(m).Select(kv => $"{kv.Key}:{D(kv.Value)}")))
              .AppendLine();
        }

        // --- Per player × role allocation + scoring ---
        // Cards are planned independently, so each pass runs them in parallel and the text is joined back in
        // card order: the output is exactly what the one-card-at-a-time loop wrote. ManagerBoost is global,
        // so every pass uses one boost: [0] boost 3 for every card, [1] boost 0 for every 10th card,
        // [2] the manual-lock path at boost 3 for every 25th card. Card 0 runs alone first, so the
        // lazily loaded data (body profiles, card forced targets) is loaded before any parallel work.
        var parts = new string?[players.Count, 3];
        void Pass(int slot, int boost, Func<int, bool> include, Action<StringBuilder, ProgressionEngine, int, Player> plan)
        {
            ProgressionEngine.ManagerBoost = boost;
            void One(int pi, ProgressionEngine engine)
            {
                if (!include(pi)) return;
                var prev = CultureInfo.CurrentCulture;
                CultureInfo.CurrentCulture = Inv;              // same number formatting on every worker thread
                try
                {
                    var part = new StringBuilder();
                    plan(part, engine, pi, players[pi]);
                    parts[pi, slot] = part.ToString();
                }
                finally { CultureInfo.CurrentCulture = prev; }
            }
            One(0, new ProgressionEngine());
            Parallel.For(1, players.Count, () => new ProgressionEngine(),
                (pi, _, engine) => { One(pi, engine); return engine; }, _ => { });
        }

        void Plan(StringBuilder part, ProgressionEngine engine, int pi, Player p, int boost)
        {
            int pts = p.ProgressionPoints > 0 ? p.ProgressionPoints : 60;
            foreach (var m in roles)
            {
                var r = engine.Allocate(p, m, pts);
                AppendResult(part, pi, p, m, boost, pts, "", r);
            }
        }

        Pass(0, 3, _ => true, (part, engine, pi, p) => Plan(part, engine, pi, p, 3));
        Pass(1, 0, pi => pi % 10 == 0, (part, engine, pi, p) => Plan(part, engine, pi, p, 0));
        // Manual lock path on a sample of players
        Pass(2, 3, pi => pi % 25 == 0, (part, engine, pi, p) =>
        {
            var locks = new Dictionary<string, int> { ["Shooting"] = 2, ["Defending"] = 0 };
            foreach (var m in roles)
            {
                var r = engine.Allocate(p, m, 60, locks);
                AppendResult(part, pi, p, m, 3, 60, "lock", r);
            }
        });

        for (int pi = 0; pi < players.Count; pi++)
            for (int slot = 0; slot < 3; slot++)
                sb.Append(parts[pi, slot]);
        return sb.ToString().Replace("\r\n", "\n");
    }

    static void AppendResult(StringBuilder sb, int pi, Player p, string m, int boost, int pts, string tag, ProgressionResult r)
    {
        var fit = ProgressionEngine.First23RoleFitBreakdown(p, m, r);
        var fitSk = ProgressionEngine.First23RoleFitBreakdown(p, m, r, useAllSkillsScore: true);
        sb.Append(pi).Append('|').Append(p.Name).Append('|').Append(m)
          .Append("|b").Append(boost).Append("|pts").Append(pts).Append(tag.Length > 0 ? "|" + tag : "")
          .Append("|lv=").Append(string.Join(",", r.LevelsGained.Where(kv => kv.Value != 0).Select(kv => $"{kv.Key}:{kv.Value}")))
          .Append("|used=").Append(r.PointsUsed).Append("|rem=").Append(r.PointsRemaining)
          .Append("|before=").Append(D(r.ScoreBefore)).Append("|after=").Append(D(r.ScoreAfter))
          .Append("|allsk=").Append(D(r.ScoreAfterAllSkills))
          .Append("|def=").Append(D(r.DeficitBefore)).Append("→").Append(D(r.Deficit))
          .Append("|eff=").Append(Fmt(ProgressionEngine.GetEffectiveP0Floors(p, m)))
          .Append("|alloc=").Append(Fmt(ProgressionEngine.GetAllocationFloors(p, m)))
          .Append("|fit=").Append(D(fit.Total)).Append(',').Append(D(fitSk.Total))
          .Append("|body=").Append(D(fit.Body))
          .Append("|log#").Append(Hash(string.Join("\n", r.AllocationLog)))
          .Append("|bd#").Append(Hash(JsonSerializer.Serialize(r.Breakdown)))
          .Append("|recs#").Append(Hash(JsonSerializer.Serialize(ProgressionEngine.BuildSkillRecommendations(p, m))))
          .Append("|panel#").Append(Hash(JsonSerializer.Serialize(ProgressionEngine.BuildSkillPanelItems(p, m))))
          .AppendLine();
    }

    static string Fmt(IReadOnlyDictionary<string, int> d) =>
        string.Join(",", d.Select(kv => $"{kv.Key}:{kv.Value}"));

    static string D(double v) => v.ToString("R", Inv);

    static string Hash(string s) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..12];

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
