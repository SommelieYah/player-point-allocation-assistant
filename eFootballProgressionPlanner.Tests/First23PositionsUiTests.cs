using Avalonia.Headless.XUnit;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using static eFootballProgressionPlanner.Tests.First23BoxBuildUiTests;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// First 23 editor in Positions mode (step 3, the default): the boxes list the Positions screen's builds,
/// two DMF seats take one of each DMF build, the bench comes from the builds' subs, and the mode and ticks
/// are saved per profile. Temp efp root/settings.
/// </summary>
[Collection("EngineGlobals")]
[Trait("Category", "TimingUi")]
public class First23PositionsUiTests
{
    [AvaloniaFact]
    public void Positions_Mode_Picks_One_Of_Each_Build_And_Is_Saved_With_The_Profile()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_f23pos_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), Path.Combine(root, "Imports", "players.csv"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        PositionLayoutStore.PathOverride = Path.Combine(root, "positions.user.json");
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
            vm.FilterTrainableOnly = true;          // enough cards for every seat in the small fixture
            WaitIdle(vm);
            vm.EditFirst23ProfileCommand.Execute(First23SlotsStore.GetActiveProfileId());
            WaitIdle(vm);

            // On by default: the boxes list the position builds, labelled by position and build
            Assert.True(vm.AutoBestUsePositions);
            Assert.Equal(new[] { "CB", "LB-Def", "RB-Def", "DMF-Def", "DMF-Launch" }, vm.AutoBestDefRoleOptions.Select(o => o.Role));
            Assert.Equal(new[] { "CMF", "AMF-Pass", "LMF-Def", "RMF-Def" }, vm.AutoBestMidRoleOptions.Select(o => o.Role));
            Assert.Equal(new[] { "SS", "CF-Drib", "LWF-Pass", "RWF-Pass" }, vm.AutoBestAttRoleOptions.Select(o => o.Role));
            Assert.Equal("DMF-Def", vm.AutoBestDefRoleOptions.Single(o => o.Role == "DMF-Def").DisplayLabel);
            Assert.All(vm.AutoBestDefRoleOptions.Concat(vm.AutoBestMidRoleOptions).Concat(vm.AutoBestAttRoleOptions),
                o => Assert.True(o.Allowed));

            // GK, 2 CB, LB, RB, 2 DMF, AMF, LWF, RWF, CF
            vm.AutoBestMidRoleOptions.Single(o => o.Role == "CMF").Allowed = false;
            vm.AutoBestAttRoleOptions.Single(o => o.Role == "SS").Allowed = false;
            vm.AutoBestDef = 6; vm.AutoBestDmfs = 2; vm.AutoBestDefWingers = 2;
            vm.AutoBestMid = 1; vm.AutoBestMidWingers = 0;
            vm.AutoBestAtt = 3; vm.AutoBestAttWingers = 2;
            Assert.False(vm.HasAutoBestShapeIssue, vm.AutoBestShapeIssue);

            RunAsync(vm.RefreshFirst23EditorPreviewCommand.ExecuteAsync(null));
            var xi = vm.First23PreviewStarters.Select(s => s.Role).ToList();
            Assert.Equal(11, xi.Count);
            Assert.Equal(new[] { "DMF-Def", "DMF-Launch" }, xi.Where(r => r.StartsWith("DMF")).OrderBy(r => r));
            Assert.Equal(new[] { "AMF-Pass", "CB", "CB", "CF-Drib", "DMF-Def", "DMF-Launch", "GK", "LB-Def", "LWF-Pass", "RB-Def", "RWF-Pass" },
                xi.OrderBy(r => r));
            var subs = vm.First23PreviewSubs.Select(s => s.Role).ToList();
            Assert.Contains("DMF-Def-Sub", subs);
            Assert.Contains("DMF-Launch-Sub", subs);
            Assert.Single(subs, r => r == "GK-Sub");

            // Auto Best saves the mode and the ticks with the profile
            RunAsync(vm.BuildAutoBestFirst23Command.ExecuteAsync(null));
            WaitIdle(vm);
            var cfg = First23SlotsStore.GetProfileAutoBest(First23SlotsStore.GetActiveProfileId())!;
            Assert.True(cfg.UsePositions);
            Assert.Equal(new[] { "CMF", "SS" }, cfg.Positions!.NotAllowedRoles.OrderBy(r => r));

            // Switching to every role shows every role with its own ticks; switching back keeps the build ticks
            vm.AutoBestUsePositions = false;
            Assert.Contains(vm.AutoBestAttRoleOptions, o => o.Role == "LWF-Cut");
            vm.AutoBestUsePositions = true;
            Assert.False(vm.AutoBestMidRoleOptions.Single(o => o.Role == "CMF").Allowed);
        }
        finally
        {
            w?.Close();
            RoleRegistry.ClearUserRoles();
            CsvPlayerLoader.RootOverride = null;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
            PositionLayoutStore.PathOverride = null;
            ProgressionEngine.ManagerBoost = prevBoost;
            try { Directory.Delete(Path.GetDirectoryName(root)!, recursive: true); } catch { }
        }
    }
}
