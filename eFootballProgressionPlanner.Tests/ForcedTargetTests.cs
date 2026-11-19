using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Forced attribute targets ("points dump"): before normal planning, train the category holding an
/// attribute until its in-match value reaches the target (or as close as caps/points allow), in list
/// order. Opt-in: role definitions (ForcedTargets) or a per card + role override (ForcedTargetStore).
/// Manual level locks win. Without targets the plan is unchanged (RoleSnapshotTests guards built-ins).
/// Uses a temp forced_targets.json / roles.user.json; never the real Settings or PlannerData.
/// </summary>
[Collection("EngineGlobals")] // ManagerBoost, RoleRegistry and the stores are static
public class ForcedTargetTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_forced_" + Guid.NewGuid().ToString("N"));
    readonly int _prevBoost = ProgressionEngine.ManagerBoost;
    readonly CultureInfo _prevCulture = CultureInfo.CurrentCulture;
    static List<Player>? _players;

    public ForcedTargetTests()
    {
        Directory.CreateDirectory(_dir);
        ForcedTargetStore.PathOverride = Path.Combine(_dir, "forced_targets.json");
        ForcedTargetStore.ClearCache();
        UserRolesStore.PathOverride = Path.Combine(_dir, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        BoosterService.ClearCache();
        ProgressionEngine.ManagerBoost = 0;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    }

    public void Dispose()
    {
        RoleRegistry.ClearUserRoles();
        UserRolesStore.PathOverride = null;
        ForcedTargetStore.PathOverride = null;
        ForcedTargetStore.ClearCache();
        BoosterService.ClearCache();
        ProgressionEngine.ManagerBoost = _prevBoost;
        CultureInfo.CurrentCulture = _prevCulture;
        try { Directory.Delete(_dir, true); } catch { }
    }

    static List<Player> Players => _players ??=
        new CsvPlayerLoader().Load(Path.Combine(FixturesDir(), "players_invented.csv")).ToList();

    /// <summary>A fixture card with room to grow: plenty of points, no booster, mid-range LBS / Dexterity.</summary>
    static Player Card() => Players.First(p =>
        p.ProgressionPoints >= 50 && p.Boosters.Count == 0 &&
        p.GetAttr("speed") is >= 65 and <= 80 && p.GetAttr("kicking_power") <= 90 &&
        p.GetAttr("acceleration") is >= 65 and <= 80 &&
        ProgressionEngine.Categories["LBS"].All(a => p.GetAttr(a) < 90) &&
        ProgressionEngine.Categories["Dexterity"].All(a => p.GetAttr(a) < 90)).Clone();

    static ForcedTarget[] T(params (string a, int t)[] list) => list.Select(x => new ForcedTarget(x.a, x.t)).ToArray();

    static string ForcedLog(ProgressionResult r) => string.Join("\n",
        r.AllocationLog.SkipWhile(l => !l.StartsWith("--- Forced", StringComparison.Ordinal))
            .TakeWhile((l, i) => i == 0 || !l.StartsWith("---", StringComparison.Ordinal)));

    static int InMatch(Player p, ProgressionResult r, string attr) =>
        ProgressionEngine.InMatchValue(p, attr, r.FinalAttributes[attr]);

    // ---------- opt-in: nothing changes without targets ----------

    [Theory]
    [InlineData("CMF")]
    [InlineData("CB")]
    [InlineData("CF-Pace")]
    public void No_Targets_Gives_The_Same_Plan(string role)
    {
        var p = Card();
        var e = new ProgressionEngine();
        var plain = e.Allocate(p, role);
        var empty = e.Allocate(p, role, forcedTargets: Array.Empty<ForcedTarget>());
        Assert.Null(plain.ForcedTargetsSource);
        Assert.False(empty.UsedForcedTargets);
        Assert.Equal(plain.AllocationLog, empty.AllocationLog);
        Assert.Equal(plain.FinalAttributes.OrderBy(kv => kv.Key), empty.FinalAttributes.OrderBy(kv => kv.Key));
        Assert.Equal(plain.ScoreAfter, empty.ScoreAfter);
        Assert.DoesNotContain(plain.AllocationLog, l => l.Contains("Forced targets"));
    }

    [Fact]
    public void Built_In_Roles_Have_No_Forced_Targets()
    {
        foreach (var r in RoleRegistry.BuiltIns)
        {
            Assert.Null(r.ForcedTargets);
            Assert.Empty(ProgressionEngine.GetRoleForcedTargets(r.Name));
        }
        // Built-ins serialise without the property (roles.builtin.json / user files unchanged)
        Assert.DoesNotContain("ForcedTargets", RoleRegistry.Serialize(RoleRegistry.BuiltIns));
    }

    // ---------- reaching a target ----------

    [Fact]
    public void Single_Target_Is_Reached_First()
    {
        var p = Card();
        int start = p.GetAttr("speed");
        var r = new ProgressionEngine().Allocate(p, "CMF", forcedTargets: T(("speed", start + 8)));
        Assert.Equal("card", r.ForcedTargetsSource);
        Assert.True(r.UsedForcedTargets);
        Assert.True(InMatch(p, r, "speed") >= start + 8, $"speed {InMatch(p, r, "speed")} < {start + 8}");
        var log = ForcedLog(r);
        Assert.Contains("--- Forced targets (card) ---", log);
        Assert.Contains($"speed: {start} → {start + 8} in-match (LBS +8", log);
        // Forced spending happens before the profile stages
        int forcedAt = r.AllocationLog.FindIndex(l => l.StartsWith("--- Forced", StringComparison.Ordinal));
        int profileAt = r.AllocationLog.FindIndex(l => l.StartsWith("--- Profile", StringComparison.Ordinal));
        Assert.True(forcedAt >= 0 && (profileAt < 0 || forcedAt < profileAt));
        // Leftover points still go to the normal plan
        Assert.Equal(p.ProgressionPoints, r.PointsUsed + r.PointsRemaining);
    }

    [Fact]
    public void Target_Already_Met_Spends_Nothing()
    {
        var p = Card();
        int start = p.GetAttr("speed");
        var plain = new ProgressionEngine().Allocate(p, "CMF");
        var r = new ProgressionEngine().Allocate(p, "CMF", forcedTargets: T(("speed", start)));
        Assert.Contains($"speed: already {start} in-match (target {start})", ForcedLog(r));
        Assert.Equal(plain.FinalAttributes.OrderBy(kv => kv.Key), r.FinalAttributes.OrderBy(kv => kv.Key));
    }

    [Fact]
    public void Target_Above_99_Without_A_Booster_Stops_At_99()
    {
        var p = Card();
        int start = p.GetAttr("speed");
        var r = new ProgressionEngine().Allocate(p, "CMF", pointsOverride: 200, forcedTargets: T(("speed", 100)));
        Assert.Contains($"speed: {start} → 99 in-match (target 100: highest possible in-match is 99; LBS +{99 - start}", ForcedLog(r));
        Assert.Equal(99, r.FinalAttributes["speed"]);
    }

    [Fact]
    public void Target_Blocked_By_A_Capped_Category_Member_Gets_As_Close_As_Possible()
    {
        var p = Card();
        int start = p.GetAttr("speed");
        // Kicking power (also LBS) is 3 below the hard cap: LBS can only be bought 3 more times
        p.SetAttr("kicking_power", ProgressionEngine.HardCap - 3);
        var r = new ProgressionEngine().Allocate(p, "CMF", pointsOverride: 200, forcedTargets: T(("speed", 99)));
        var log = ForcedLog(r);
        Assert.Contains($"speed: {start} → {start + 3} in-match (target 99: stopped: LBS has an attribute at HardCap; LBS +3", log);
        Assert.Equal(ProgressionEngine.HardCap, r.FinalAttributes["kicking_power"]);
        Assert.Equal(start + 3, r.FinalAttributes["speed"]);
    }

    [Fact]
    public void Unreachable_Target_Stops_When_Points_Run_Out()
    {
        var p = Card();
        int start = p.GetAttr("speed");
        var r = new ProgressionEngine().Allocate(p, "CMF", pointsOverride: 5, forcedTargets: T(("speed", 95)));
        var log = ForcedLog(r);
        Assert.Contains("(target 95: ran out of points", log);
        Assert.True(r.FinalAttributes["speed"] > start);
        Assert.True(r.PointsRemaining < 2); // next level costs more than what's left
    }

    // ---------- several targets, in order ----------

    [Fact]
    public void Targets_Are_Trained_In_Order()
    {
        var p = Card();
        var e = new ProgressionEngine();
        var speedFirst = e.Allocate(p, "CMF", pointsOverride: 20, forcedTargets: T(("speed", 99), ("acceleration", 99)));
        var accelFirst = e.Allocate(p, "CMF", pointsOverride: 20, forcedTargets: T(("acceleration", 99), ("speed", 99)));
        Assert.True(speedFirst.FinalAttributes["speed"] > accelFirst.FinalAttributes["speed"]);
        Assert.True(accelFirst.FinalAttributes["acceleration"] > speedFirst.FinalAttributes["acceleration"]);
        var log = ForcedLog(speedFirst);
        Assert.True(log.IndexOf("  speed:", StringComparison.Ordinal) < log.IndexOf("  acceleration:", StringComparison.Ordinal));
    }

    [Fact]
    public void A_Later_Target_In_The_Same_Category_Counts_What_Earlier_Ones_Bought()
    {
        var p = Card();
        int s = p.GetAttr("speed"), kp = p.GetAttr("kicking_power");
        // Speed +6 buys LBS +6, which also lifts kicking power by 6: a kick target of +4 is already met
        var r = new ProgressionEngine().Allocate(p, "CMF", forcedTargets: T(("speed", s + 6), ("kicking_power", kp + 4)));
        var log = ForcedLog(r);
        Assert.Contains($"speed: {s} → {s + 6} in-match (LBS +6", log);
        Assert.Contains($"kicking_power: already {kp + 6} in-match (target {kp + 4})", log);
    }

    // ---------- targets are in-match values ----------

    [Fact]
    public void Target_Counts_Manager_Boost_And_Booster()
    {
        ProgressionEngine.ManagerBoost = 3;
        var p = Players.First(x => x.ProgressionPoints >= 40 && x.Boosters.Count == 0 &&
            x.GetAttr("tackling") is >= 70 and <= 82 &&
            ProgressionEngine.Categories["Defending"].All(a => x.GetAttr(a) < 88)).Clone();
        p.Boosters = new() { "Regista" }; // tackling +1 in matches
        var r = new ProgressionEngine().Allocate(p, "CMF", forcedTargets: T(("tackling", 90)));
        int start = p.GetAttr("tackling");
        // Forced stops at 86 trained: + 3 manager boost (86 ≥ 83) + 1 booster = 90 in matches
        // (the normal plan may raise Defending further afterwards)
        Assert.Contains($"tackling: {start + 1} → 90 in-match (Defending +{86 - start},", ForcedLog(r));
        Assert.True(r.FinalAttributes["tackling"] >= 86);
        Assert.True(InMatch(p, r, "tackling") >= 90);
    }

    // ---------- role list vs card override ----------

    static void SetRoleTargets(string role, params (string a, int t)[] targets)
    {
        var json = JsonNode.Parse(RoleRegistry.Serialize(new[] { RoleRegistry.GetBuiltIn(role)! }))!;
        var arr = new JsonArray();
        foreach (var (a, t) in targets) arr.Add(new JsonObject { ["Attribute"] = a, ["Target"] = t });
        json["Roles"]![0]!["ForcedTargets"] = arr;
        var def = RoleRegistry.Parse(json.ToJsonString(), "test").Single();
        RoleRegistry.SetUserRoles(new[] { def });
    }

    [Fact]
    public void Role_Targets_Apply_To_Every_Card_And_A_Card_Override_Replaces_Them()
    {
        var p = Card();
        int s = p.GetAttr("speed"), a = p.GetAttr("acceleration");
        SetRoleTargets("CMF", ("speed", s + 5));
        Assert.Equal("speed", Assert.Single(ProgressionEngine.GetRoleForcedTargets("CMF")).Attribute);

        var e = new ProgressionEngine();
        var byRole = e.Allocate(p, "CMF");
        Assert.Equal("role", byRole.ForcedTargetsSource);
        Assert.Contains("--- Forced targets (role) ---", byRole.AllocationLog);
        Assert.True(byRole.FinalAttributes["speed"] >= s + 5);

        // Card override replaces the role's list
        ForcedTargetStore.Save(p.PlayerId, "CMF", T(("acceleration", a + 5)));
        var ov = ForcedTargetStore.TryGet(p.PlayerId, "CMF");
        Assert.Equal("acceleration", Assert.Single(ov!).Attribute);
        Assert.Equal("acceleration", Assert.Single(ForcedTargetStore.Effective(p.PlayerId, "CMF")).Attribute);
        var byCard = e.Allocate(p, "CMF", forcedTargets: ov);
        Assert.Equal("card", byCard.ForcedTargetsSource);
        Assert.DoesNotContain(byCard.AllocationLog, l => l.StartsWith("  speed:"));
        Assert.Contains(byCard.AllocationLog, l => l.StartsWith("  acceleration:"));

        // Empty override = no forced targets for this card, even though the role has some
        ForcedTargetStore.Save(p.PlayerId, "CMF", Array.Empty<ForcedTarget>());
        Assert.Empty(ForcedTargetStore.TryGet(p.PlayerId, "CMF")!);
        Assert.Empty(ForcedTargetStore.Effective(p.PlayerId, "CMF"));
        var none = e.Allocate(p, "CMF", forcedTargets: ForcedTargetStore.TryGet(p.PlayerId, "CMF"));
        Assert.False(none.UsedForcedTargets);
        RoleRegistry.ClearUserRoles();
        Assert.Equal(e.Allocate(p, "CMF").AllocationLog, none.AllocationLog);
        SetRoleTargets("CMF", ("speed", s + 5));

        // Remove the override: back to the role's list; other roles/cards untouched
        ForcedTargetStore.Remove(p.PlayerId, "CMF");
        Assert.Null(ForcedTargetStore.TryGet(p.PlayerId, "CMF"));
        Assert.Equal("speed", Assert.Single(ForcedTargetStore.Effective(p.PlayerId, "CMF")).Attribute);
        Assert.Empty(ForcedTargetStore.Effective(p.PlayerId, "CB"));
    }

    [Fact]
    public void Manual_Level_Locks_Win_Over_Forced_Targets()
    {
        var p = Card();
        var locks = new Dictionary<string, int> { ["Passing"] = 3 };
        var e = new ProgressionEngine();
        var lockedOnly = e.Allocate(p, "CMF", lockedLevels: locks);
        var both = e.Allocate(p, "CMF", lockedLevels: locks, forcedTargets: T(("speed", 95)));
        Assert.Null(both.ForcedTargetsSource);
        Assert.Contains("--- Forced targets (card) skipped: manual level locks are set for this card ---", both.AllocationLog);
        Assert.Equal(lockedOnly.FinalAttributes.OrderBy(kv => kv.Key), both.FinalAttributes.OrderBy(kv => kv.Key));
    }

    // ---------- store ----------

    [Fact]
    public void Store_Persists_And_Normalises()
    {
        ForcedTargetStore.Save("123", "CMF", T(("Speed", 92), ("speed", 80), ("height", 99), ("acceleration", 120), ("stamina", 10)));
        ForcedTargetStore.Save("123", "CB", T(("tackling", 90)));
        ForcedTargetStore.ClearCache(); // read back from disk
        var list = ForcedTargetStore.TryGet("123", "CMF")!;
        Assert.Equal(new[] { "speed 92", "acceleration 100", "stamina 40" }, list.Select(t => t.ToString()));
        Assert.Equal("speed 92 → acceleration 100 → stamina 40", ForcedTargetStore.Describe(list));
        Assert.Equal("tackling 90", Assert.Single(ForcedTargetStore.TryGet("123", "CB")!).ToString());
        Assert.Null(ForcedTargetStore.TryGet("456", "CMF"));
        Assert.Null(ForcedTargetStore.TryGet(null, "CMF"));

        var json = File.ReadAllText(ForcedTargetStore.PathOverride!);
        Assert.Contains("\"version\": 1", json);
        Assert.Contains("\"playerId\": \"123\"", json);
        Assert.False(File.Exists(ForcedTargetStore.PathOverride + ".tmp"));

        // Returned lists are copies
        list[0].Target = 50;
        Assert.Equal(92, ForcedTargetStore.TryGet("123", "CMF")![0].Target);

        ForcedTargetStore.Remove("123", "CMF");
        ForcedTargetStore.ClearCache();
        Assert.Null(ForcedTargetStore.TryGet("123", "CMF"));
        Assert.NotNull(ForcedTargetStore.TryGet("123", "CB"));
    }

    [Fact]
    public void Store_Reads_Hand_Edited_Files_Leniently()
    {
        File.WriteAllText(ForcedTargetStore.PathOverride!, """
            // edited by hand
            { "Entries": [ { "PlayerId": "9", "Methodology": "CMF",
                "Targets": [ { "attribute": "SPEED", "target": 91 }, ], }, ], }
            """);
        Assert.Null(ForcedTargetStore.Preload());
        Assert.Equal("speed 91", Assert.Single(ForcedTargetStore.TryGet("9", "CMF")!).ToString());
    }

    [Fact]
    public void Broken_Store_File_Is_Moved_Aside_And_Reported()
    {
        File.WriteAllText(ForcedTargetStore.PathOverride!, "{ this is not json");
        var msg = ForcedTargetStore.Preload();
        Assert.NotNull(msg);
        Assert.Contains("forced_targets.json couldn't be read", msg);
        Assert.Contains(".bad-", msg);
        Assert.False(File.Exists(ForcedTargetStore.PathOverride));
        var bad = Assert.Single(Directory.GetFiles(_dir, "forced_targets.json.bad-*"));
        Assert.Equal("{ this is not json", File.ReadAllText(bad));
        Assert.Null(ForcedTargetStore.TryGet("1", "CMF"));

        // Saving afterwards writes a fresh file and keeps the bad copy
        ForcedTargetStore.Save("1", "CMF", T(("speed", 90)));
        Assert.True(File.Exists(ForcedTargetStore.PathOverride));
        Assert.True(File.Exists(bad));
    }

    // ---------- lint, recommender ----------

    [Fact]
    public void Role_Lint_Warns_About_Odd_Targets()
    {
        SetRoleTargets("CMF", ("speed", 100), ("acceleration", 99));
        var w = RoleLint.Warnings(RoleRegistry.Get("CMF")!);
        Assert.Contains(w, x => x.Contains("speed") && x.Contains("booster"));
        Assert.DoesNotContain(w, x => x.Contains("acceleration"));
    }

    [Fact]
    public void Booster_Recommender_Replans_With_The_Cards_Targets()
    {
        var p = Card();
        var plain = BoosterService.Replan(p, "CMF", Array.Empty<string>(), useAllSk: false);
        Assert.False(plain.Result.UsedForcedTargets);

        ForcedTargetStore.Save(p.PlayerId, "CMF", T(("speed", p.GetAttr("speed") + 10)));
        var forced = BoosterService.Replan(p, "CMF", Array.Empty<string>(), useAllSk: false);
        Assert.Equal("card", forced.Result.ForcedTargetsSource); // cache key includes the targets
        Assert.True(forced.Result.FinalAttributes["speed"] >= p.GetAttr("speed") + 10);
    }

    static string FixturesDir([CallerFilePath] string callerFile = "") =>
        Path.Combine(Path.GetDirectoryName(callerFile)!, "Fixtures");
}
