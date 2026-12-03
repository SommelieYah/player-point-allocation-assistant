using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Headless.XUnit;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Card boosters from the import file: +BonusPerAttribute (1) in-match per attribute, added after the
/// manager boost and the 99 cap; allocation trains boosted attributes less; scoring uses boosted values.
/// </summary>
[Collection("EngineGlobals")] // ManagerBoost and loader settings are static
public class BoosterTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_boost_" + Guid.NewGuid().ToString("N"));
    readonly int _prevBoost = ProgressionEngine.ManagerBoost;

    public BoosterTests()
    {
        Directory.CreateDirectory(_dir);
        ProgressionEngine.ManagerBoost = 3;
    }

    public void Dispose()
    {
        ProgressionEngine.ManagerBoost = _prevBoost;
        try { Directory.Delete(_dir, true); } catch { }
    }

    [Fact]
    public void Bonus_Is_One_Per_Attribute()
    {
        Assert.Equal(1, BoosterService.BonusPerAttribute);
        var regista = BoosterService.Find("Regista")!;
        Assert.Equal(new[] { "tight_possession", "low_pass", "def_awareness", "tackling" }, regista.Attributes);
    }

    [Theory]
    [InlineData("Regista", new[] { "Regista" })]
    [InlineData("regista", new[] { "Regista" })]
    [InlineData("  Aerial Block ", new[] { "Aerial Block" })]
    [InlineData("aerialblock", new[] { "Aerial Block" })]
    [InlineData("Ball-carrying", new[] { "Ball-carrying" })]
    [InlineData("ball carrying", new[] { "Ball-carrying" })]
    [InlineData("Regista, Duelling", new[] { "Regista", "Duelling" })]
    [InlineData("Regista; Duelling / Strength + Shutdown", new[] { "Regista", "Duelling", "Strength", "Shutdown" })]
    [InlineData("Regista & Duelling", new[] { "Regista", "Duelling" })]
    [InlineData("Regista, regista", new[] { "Regista" })]
    [InlineData("", new string[0])]
    public void ParseNames_Matches_Loosely(string cell, string[] expected) =>
        Assert.Equal(expected, BoosterService.ParseNames(cell));

    [Fact]
    public void ParseNames_Reports_Unknown()
    {
        var unknown = new List<string>();
        var names = BoosterService.ParseNames("Regista, Wizardry", unknown);
        Assert.Equal(new[] { "Regista" }, names);
        Assert.Equal(new[] { "Wizardry" }, unknown);
    }

    [Theory]
    [InlineData(80, 0, 80)]   // below 83: no manager boost
    [InlineData(80, 1, 81)]   // booster still adds below 83
    [InlineData(83, 0, 86)]   // 83 + mgr 3
    [InlineData(83, 1, 87)]
    [InlineData(96, 0, 99)]   // capped at 99
    [InlineData(96, 1, 100)]  // booster after the cap
    [InlineData(99, 1, 100)]
    public void InMatchValue_Applies_Booster_After_Cap(int trained, int boosters, int expected)
    {
        var p = new Player { Boosters = boosters > 0 ? new() { "Regista" } : new() };
        Assert.Equal(expected, ProgressionEngine.InMatchValue(p, "tackling", trained));
        Assert.Equal(ProgressionEngine.TrainedToEffective(trained), ProgressionEngine.InMatchValue(p, "speed", trained));
    }

    [Fact]
    public void Two_Boosters_On_Same_Attribute_Stack()
    {
        var p = new Player { Boosters = new() { "Regista", "Duelling" } }; // both include tackling
        Assert.Equal(2, BoosterService.BonusFor(p, "tackling"));
        Assert.Equal(1, BoosterService.BonusFor(p, "speed"));            // Duelling only
    }

    [Fact]
    public void TrainedTarget_Is_Reduced_By_Booster()
    {
        var plain = new Player();
        var boosted = new Player { Boosters = new() { "Regista" } };
        Assert.Equal(87, ProgressionEngine.TrainedTargetFor(plain, "tackling", 90));   // 90 − mgr 3
        Assert.Equal(86, ProgressionEngine.TrainedTargetFor(boosted, "tackling", 90)); // 90 − 1 − 3
        Assert.Equal(87, ProgressionEngine.TrainedTargetFor(boosted, "speed", 90));    // not boosted
        Assert.Equal(83, ProgressionEngine.TrainedTargetFor(boosted, "tackling", 86)); // 85 eff → cheapest 83
        Assert.Equal(78, ProgressionEngine.TrainedTargetFor(boosted, "tackling", 79)); // below the threshold
    }

    static Player Fixture(string name, out List<Player> all)
    {
        all = new CsvPlayerLoader().Load(Path.Combine(FixturesDir(), "players_invented.csv"));
        return all.First(p => p.Name.Contains(name));
    }

    [Fact]
    public void Allocation_Trains_Boosted_Attributes_Less_And_Scores_Them_In_Match()
    {
        var cb = new CsvPlayerLoader().Load(Path.Combine(FixturesDir(), "players_invented.csv"))
            .First(p => ProgressionEngine.GetAllocationFloors(p, "CB").ContainsKey("tackling") && p.ProgressionPoints > 0);
        var withBooster = cb.Clone();
        withBooster.Boosters.Add("Regista");

        var plainFloors = ProgressionEngine.GetAllocationFloors(cb, "CB");
        var boostedFloors = ProgressionEngine.GetAllocationFloors(withBooster, "CB");
        Assert.Equal(plainFloors["tackling"] - 1, boostedFloors["tackling"]);
        Assert.Equal(plainFloors["def_awareness"] - 1, boostedFloors["def_awareness"]);
        Assert.Equal(plainFloors.GetValueOrDefault("heading"), boostedFloors.GetValueOrDefault("heading"));

        var a = new ProgressionEngine().Allocate(cb, "CB");
        var b = new ProgressionEngine().Allocate(withBooster, "CB");
        Assert.True(b.FinalAttributes["tackling"] <= a.FinalAttributes["tackling"]);
        Assert.Equal(cb.GetAttr("tackling"), withBooster.GetAttr("tackling")); // base value untouched
        Assert.Contains(b.AllocationLog, l => l.StartsWith("--- Booster: Regista (+1 tight_possession, low_pass, def_awareness, tackling"));
        Assert.Contains(b.AllocationLog, l => l.Contains("booster −1"));
        Assert.DoesNotContain(a.AllocationLog, l => l.Contains("Booster") || l.Contains("booster"));
    }

    [Fact]
    public void Score_Uses_Boosted_In_Match_Values()
    {
        var p = Fixture("", out _);
        var boosted = p.Clone();
        boosted.Boosters.Add("Regista");
        Assert.True(ProgressionEngine.Score(boosted, "CB") > ProgressionEngine.Score(p, "CB"));
        Assert.Equal(ProgressionEngine.Score(p, "CB"), ProgressionEngine.Score(p.Clone(), "CB"));
    }

    [Fact]
    public void No_Booster_Means_No_Change()
    {
        var p = Fixture("", out _);
        var a = new ProgressionEngine().Allocate(p, "DMF");
        var b = new ProgressionEngine().Allocate(p.Clone(), "DMF");
        Assert.Equal(a.AllocationLog, b.AllocationLog);
        Assert.Equal(a.ScoreAfter, b.ScoreAfter);
        Assert.Empty(p.Boosters); // the first card has no booster
    }

    // ---------- import ----------

    static List<string[]> TableWithBoosters()
    {
        var rows = PlayerFileImportTests.SampleTable();
        int own = Array.IndexOf(rows[0], "booster");   // drop the squad's own booster column first
        if (own >= 0) rows = rows.Select(r => r.Where((_, i) => i != own).ToArray()).ToList();
        rows[0] = rows[0].Concat(new[] { "booster", "booster_2" }).ToArray();
        for (int r = 1; r < rows.Count; r++)
            rows[r] = rows[r].Concat(r switch
            {
                1 => new[] { "Regista", "" },
                2 => new[] { "regista / aerial block", "Duelling" },
                3 => new[] { "Wizardry", "" },
                _ => new[] { "", "" },
            }).ToArray();
        return rows;
    }

    static void AssertBoosters(List<Player> players)
    {
        Assert.Equal(new[] { "Regista" }, players[0].Boosters);
        // Only the single "booster" column is read; a stray booster_2 column is ignored
        Assert.Equal(new[] { "Regista", "Aerial Block" }, players[1].Boosters);
        Assert.Empty(players[2].Boosters);
        Assert.Empty(players[3].Boosters);
    }

    [Fact]
    public void Csv_Booster_Columns_Load_And_Unknown_Names_Warn()
    {
        var path = Path.Combine(_dir, "p.csv");
        File.WriteAllLines(path, TableWithBoosters().Select(r => string.Join(",", r.Select(c => c.Contains(',') ? $"\"{c}\"" : c))));
        var loader = new CsvPlayerLoader();
        var players = loader.Load(path);
        AssertBoosters(players);
        var w = Assert.Single(loader.Warnings);
        Assert.Contains("Wizardry", w);
        Assert.Contains(players[2].Name, w);
        // base attributes untouched
        var plain = new CsvPlayerLoader().Load(Path.Combine(FixturesDir(), "players_invented.csv"));
        Assert.Equal(plain[0].GetAttr("tackling"), players[0].GetAttr("tackling"));
    }

    [Fact]
    public void Xlsx_And_Ods_Carry_Boosters()
    {
        var xlsx = Path.Combine(_dir, "p.xlsx");
        var ods = Path.Combine(_dir, "p.ods");
        PlayerFileImportTests.WriteXlsx(xlsx, TableWithBoosters());
        PlayerFileImportTests.WriteOds(ods, TableWithBoosters());
        AssertBoosters(new CsvPlayerLoader().Load(xlsx));
        AssertBoosters(new CsvPlayerLoader().Load(ods));
    }

    [Fact]
    public void Clone_And_Describe()
    {
        var p = new Player { Boosters = new() { "Regista" } };
        Assert.Equal(new[] { "Regista" }, p.Clone().Boosters);
        Assert.Equal("Regista (+1 Tight Possession · Low Pass · Defensive Awareness · Tackling)", BoosterService.Describe(p));
        Assert.Equal("", BoosterService.Describe(new Player()));
    }

    // ---------- booster ranking (re-planned) ----------

    /// <summary>
    /// An invented right back who can be trained to CB, with points to spend and no booster. For him the
    /// cheap estimate prefers Stealing but re-planning ranks Defending first (it covers CB floors).
    /// </summary>
    static Player TestCb() =>
        new CsvPlayerLoader().Load(Path.Combine(FixturesDir(), "players_invented.csv")).First(p => p.Name == "Dario Okafor");

    [Fact]
    public void Replanning_Ranks_Floor_Booster_Above_One_The_Cheap_Estimate_Prefers()
    {
        BoosterService.ClearCache();
        var p = TestCb(); // can play CB, points to spend; Defending covers CB floors (def awareness, tackling, acceleration, jumping)
        var defending = BoosterService.Find("Defending")!;
        var stealing = BoosterService.Find("Stealing")!;

        // Cheap estimate: booster added to the no-booster build without re-allocating
        var none = new ProgressionEngine().Allocate(p, "CB");
        var trained = none.Trained.Clone();
        double cheapDef = BoosterService.EvaluateBoostedFit(trained, p, "CB", new[] { defending }, false).Fit;
        double cheapSteal = BoosterService.EvaluateBoostedFit(trained, p, "CB", new[] { stealing }, false).Fit;
        Assert.True(cheapSteal >= cheapDef, $"cheap estimate should misorder: Stealing {cheapSteal} vs Defending {cheapDef}");

        // Re-planned: freed training goes elsewhere, so the floor booster wins clearly
        var ranked = BoosterService.RankFor(p, "CB", take: 40);
        var def = ranked.First(x => x.Name == "Defending");
        var steal = ranked.First(x => x.Name == "Stealing");
        Assert.True(def.Score > steal.Score, $"re-planned: Defending {def.Score} vs Stealing {steal.Score}");
        Assert.True(def.Rank < steal.Rank);
        Assert.True(def.Replanned);
        Assert.True(def.PointsFreed > 0, "Defending should free training points on a CB");
        Assert.Equal(
            Math.Round(BoosterService.Replan(p, "CB", new[] { "Defending" }, false).Fit -
                       BoosterService.Replan(p, "CB", Array.Empty<string>(), false).Fit, 2),
            def.FitDelta);
        Assert.Equal(
            BoosterService.FloorCost(p, "CB", Array.Empty<string>()) - BoosterService.FloorCost(p, "CB", new[] { "Defending" }),
            def.PointsFreed);
    }

    [Fact]
    public void Cache_Reuses_Results_And_Invalidates_On_Manager_Boost_Change()
    {
        BoosterService.ClearCache();
        var p = TestCb();
        var first = BoosterService.RankFor(p, "CB");
        int runs = BoosterService.AllocationsRun;
        var again = BoosterService.RankFor(p, "CB");
        Assert.Equal(runs, BoosterService.AllocationsRun); // all cached
        Assert.Equal(first.Select(x => (x.Name, x.Score)), again.Select(x => (x.Name, x.Score)));

        ProgressionEngine.ManagerBoost = 0;
        var noBoost = BoosterService.RankFor(p, "CB");
        Assert.True(BoosterService.AllocationsRun > runs, "a manager boost change must re-plan");
        Assert.NotEqual(first.Select(x => x.Score), noBoost.Select(x => x.Score));

        ProgressionEngine.ManagerBoost = 3;
        int before = BoosterService.AllocationsRun;
        BoosterService.RankFor(p, "CB");
        Assert.Equal(before, BoosterService.AllocationsRun); // boost 3 results still cached
        BoosterService.ClearCache();
        BoosterService.RankFor(p, "CB");
        Assert.True(BoosterService.AllocationsRun > before);
    }

    [Fact]
    public void Pairs_Top_Ten_Are_Replanned_And_Reordered()
    {
        BoosterService.ClearCache();
        var p = TestCb();
        var pairs = BoosterService.RankPairsFor(p, "CB", take: 30);
        var replanned = pairs.Take(BoosterService.PairsReplanned).ToList();
        Assert.All(replanned, x => Assert.True(x.Replanned));
        Assert.All(pairs.Skip(BoosterService.PairsReplanned), x => Assert.False(x.Replanned));
        Assert.Equal(replanned.Select(x => x.Score).OrderByDescending(x => x), replanned.Select(x => x.Score));
        Assert.Equal(Enumerable.Range(1, pairs.Count), pairs.Select(x => x.Rank));
        var top = replanned[0];
        var names = top.Name.Split(" + ");
        Assert.Equal(BoosterService.Replan(p, "CB", names, false).Fit, top.Score);
        Assert.StartsWith("Estimate (not re-planned)", pairs[BoosterService.PairsReplanned].Detail);
    }

    [Fact]
    public void Current_Booster_Is_Ranked_As_A_Replacement_Candidate()
    {
        BoosterService.ClearCache();
        var p = TestCb();
        p.Boosters.Add("Regista");
        var ranked = BoosterService.RankFor(p, "CB", take: 40);
        var cur = Assert.Single(ranked, x => x.IsCurrent);
        Assert.Equal("Regista (current)", cur.Name);
        // Gains are vs NO booster (the card's own booster is replaced, not stacked)
        var noneFit = BoosterService.Replan(p, "CB", Array.Empty<string>(), false).Fit;
        Assert.Equal(Math.Round(cur.Score - noneFit, 2), cur.FitDelta);
        Assert.DoesNotContain(ranked, x => x.Name == "Regista");
    }

    [AvaloniaFact]
    public void Boosters_Tab_Fills_In_After_Background_Replan()
    {
        BoosterService.ClearCache();
        var root = Path.Combine(_dir, "efp2");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        var csv = Path.Combine(root, "Imports", "players.csv");
        File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), csv);
        var prevRoot = CsvPlayerLoader.RootOverride;
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        try
        {
            var vm = new MainViewModel(new NullFilePickerService());
            vm.LoadFromPath(csv);
            var p = TestCb();
            vm.SelectedRow = new PlayerRow { Player = p, Methodology = "CB", Result = new ProgressionEngine().Allocate(p, "CB") };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while ((vm.BoosterRankingsBusy || !vm.HasBoosterRankings) && sw.Elapsed < TimeSpan.FromSeconds(30))
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                System.Threading.Thread.Sleep(20);
            }
            Assert.False(vm.BoosterRankingsBusy);
            Assert.True(vm.HasBoosterRankings);
            Assert.All(vm.BoosterRankings, x => Assert.True(x.Replanned));
            Assert.True(vm.HasBoosterPairRankings);
            // Top replanned booster for this CB. Was "Defending" until CB acceleration moved 88 → 90
            // (2026-11-29): the replan now ranks Aerial Block +1.10 Fit vs Defending +0.83.
            Assert.Equal("Aerial Block", vm.BoosterRankings[0].Name);
            vm.DetachFromRoleRegistry();
        }
        finally
        {
            CsvPlayerLoader.RootOverride = prevRoot;
            AppSettings.PathOverride = null;
        }
    }

    // ---------- Overview ----------

    [AvaloniaFact]
    public void Overview_Shows_Booster_Line()
    {
        var root = Path.Combine(_dir, "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        var csv = Path.Combine(root, "Imports", "players.csv");
        File.WriteAllLines(csv, TableWithBoosters().Select(r => string.Join(",", r.Select(c => c.Contains(',') ? $"\"{c}\"" : c))));
        var prevRoot = CsvPlayerLoader.RootOverride;
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        try
        {
            var vm = new MainViewModel(new NullFilePickerService());
            vm.LoadFromPath(csv);
            var p = new CsvPlayerLoader().Load(csv)[0];
            vm.SelectedRow = new PlayerRow { Player = p, Methodology = "CB", Result = new ProgressionEngine().Allocate(p, "CB") };
            Assert.True(vm.HasSelectedBooster);
            Assert.Equal("Booster: Regista (+1 Tight Possession · Low Pass · Defensive Awareness · Tackling)", vm.SelectedBoosterText);
            Assert.Contains(vm.SelectedRow.KeyStatItems, k => k.Label == "tackling" && k.ValueText.Contains("+1 booster"));
            vm.DetachFromRoleRegistry();
        }
        finally
        {
            CsvPlayerLoader.RootOverride = prevRoot;
            AppSettings.PathOverride = null;
        }
    }

    static string FixturesDir([System.Runtime.CompilerServices.CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
