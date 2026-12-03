using Avalonia.Headless.XUnit;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using static eFootballProgressionPlanner.Tests.First23BoxBuildUiTests;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// First 23 bench rules (editor, saved per profile): for a rule's roles, the near-top cards with the
/// highest total of its stats (in-match, trained) go to the bench or the First XI first.
/// </summary>
[Collection("EngineGlobals")]
public class First23BenchRulesUiTests
{
    [AvaloniaFact]
    public void Bench_Rules_Send_The_Highest_Totals_To_The_Bench_Or_The_First_Xi_And_Are_Saved()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_bench_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        var csv = Path.Combine(root, "Imports", "players.csv");
        File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), csv);
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        int prevBoost = ProgressionEngine.ManagerBoost;

        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1750, Height = 900 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            WaitIdle(vm);
            vm.FilterNaturalOnly = true;
            vm.FilterTrainableOnly = true;
            WaitIdle(vm);
            vm.EditFirst23ProfileCommand.Execute(First23SlotsStore.GetActiveProfileId());
            WaitIdle(vm);

            // New profiles start with the original rule
            var fast = Assert.Single(vm.BenchRules);
            Assert.Equal("Fast subs", fast.Name);
            Assert.Equal(new[] { "speed", "acceleration" }, fast.Stats);
            Assert.Contains("CF-Pace", fast.Roles);
            Assert.Equal(0, fast.BestToIndex);

            // Boxes (every-role mode): 4 at the back, one AMF, CF-Pace with two Cut wingers (CF-Pace and its sub are seated)
            vm.AutoBestUsePositions = false;
            var allow = new HashSet<string>(new[] { "CB", "LB-Def", "RB-Def", "AMF", "AMF-Speed", "CF-Pace", "LWF-Cut", "RWF-Cut" },
                StringComparer.OrdinalIgnoreCase);
            foreach (var o in vm.AutoBestDefRoleOptions.Concat(vm.AutoBestMidRoleOptions).Concat(vm.AutoBestAttRoleOptions))
            {
                o.Allowed = allow.Contains(o.Role);
                o.ForceInXi = o.Role is "CF-Pace" or "LWF-Cut" or "RWF-Cut";
            }
            vm.AutoBestDef = 4; vm.AutoBestDmfs = 0; vm.AutoBestDefWingers = 2;
            vm.AutoBestMid = 3; vm.AutoBestMidWingers = 0;
            vm.AutoBestAtt = 3; vm.AutoBestAttWingers = 2;
            Assert.False(vm.HasAutoBestShapeIssue, vm.AutoBestShapeIssue);

            // One rule: CF-Pace by Speed + Acceleration
            vm.BenchRules.Clear();
            var rule = new BenchRuleViewModel { Name = "Pace" };
            rule.Roles.Add("CF-Pace");
            rule.Stats.Add("speed");
            rule.Stats.Add("acceleration");
            vm.BenchRules.Add(rule);

            var cards = new CsvPlayerLoader().Load(csv).ToDictionary(p => p.PlayerId, StringComparer.OrdinalIgnoreCase);
            int Total(string playerId)
            {
                var r = new ProgressionEngine().Allocate(cards[playerId], "CF-Pace");
                return new[] { "speed", "acceleration" }.Sum(a => ProgressionEngine.InMatchValue(r.Trained, a, r.Trained.GetAttr(a)));
            }
            // Only cards within the rule's Fit window (3.0) of the best seated card are reordered;
            // cards further down keep the seat the squad builder gave them
            (int Xi, int Bench, string TopId) Seats()
            {
                var xi = vm.First23PreviewStarters.Where(s => s.Role == "CF-Pace").ToList();
                var bench = vm.First23PreviewSubs.Where(s => s.Role == "CF-Pace-Sub").ToList();
                Assert.NotEmpty(xi);
                Assert.NotEmpty(bench);
                double top = xi.Concat(bench).Max(s => s.Fit);
                bool In(First23PreviewSeat s) => s.Fit >= top - 3.0;
                var inXi = xi.Where(In).ToList();
                var inBench = bench.Where(In).ToList();
                Assert.NotEmpty(inXi);
                Assert.NotEmpty(inBench);
                var all = inXi.Concat(inBench).OrderByDescending(s => Total(s.PlayerId)).ToList();
                return (inXi.Max(s => Total(s.PlayerId)), inBench.Max(s => Total(s.PlayerId)), all[0].PlayerId);
            }
            string Dump() => string.Join("; ", vm.First23PreviewStarters.Concat(vm.First23PreviewSubs)
                .Where(x => x.Role.StartsWith("CF-Pace"))
                .Select(x => $"{x.Role} {x.PlayerName} total={Total(x.PlayerId)} fit={x.Fit:0.00}"));

            RunAsync(vm.RefreshFirst23EditorPreviewCommand.ExecuteAsync(null));
            var toBench = Seats();
            Assert.True(toBench.Bench >= toBench.Xi, $"bench {toBench.Bench} vs XI {toBench.Xi} :: {Dump()}");
            Assert.Contains(vm.First23PreviewSubs, s => s.PlayerId == toBench.TopId);

            // Same rule, highest totals to the First XI
            rule.BestToIndex = 1;
            RunAsync(vm.RefreshFirst23EditorPreviewCommand.ExecuteAsync(null));
            var toXi = Seats();
            Assert.True(toXi.Xi >= toXi.Bench, $"XI {toXi.Xi} vs bench {toXi.Bench} :: {Dump()}");
            Assert.Contains(vm.First23PreviewStarters, s => s.PlayerId == toXi.TopId);

            // Saved with the profile
            RunAsync(vm.BuildAutoBestFirst23Command.ExecuteAsync(null));
            WaitIdle(vm);
            var saved = First23SlotsStore.GetProfileAutoBest(First23SlotsStore.GetActiveProfileId())!.BenchRules!;
            var s0 = Assert.Single(saved);
            Assert.Equal("Pace", s0.Name);
            Assert.Equal("Starter", s0.BestTo);
            Assert.Equal(new[] { "CF-Pace" }, s0.Roles);
            Assert.Equal(new[] { "speed", "acceleration" }, s0.Stats);

            // Reset brings back the default
            vm.ResetBenchRulesCommand.Execute(null);
            Assert.Equal("Fast subs", Assert.Single(vm.BenchRules).Name);
        }
        finally
        {
            w?.Close();
            RoleRegistry.ClearUserRoles();
            CsvPlayerLoader.RootOverride = null;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
            ProgressionEngine.ManagerBoost = prevBoost;
            try { Directory.Delete(Path.GetDirectoryName(root)!, recursive: true); } catch { }
        }
    }
}
