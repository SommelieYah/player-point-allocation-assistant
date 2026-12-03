using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// The test-only shared allocation store (MainViewModel.SharedAllocations) must never hand out a stale
/// result: it matches a fresh allocation, and changing the boost, the scoring model or the role gives a new one.
/// </summary>
[Collection("EngineGlobals")]
public sealed class SharedAllocationsTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_share_" + Guid.NewGuid().ToString("N"));
    readonly int _boost = ProgressionEngine.ManagerBoost;
    readonly ScoringModel _scoring = ProgressionEngine.Scoring;

    public SharedAllocationsTests()
    {
        Directory.CreateDirectory(_dir);
        UserRolesStore.PathOverride = Path.Combine(_dir, "roles.user.json");
        RoleRegistry.ClearUserRoles();
    }

    public void Dispose()
    {
        ProgressionEngine.ManagerBoost = _boost;
        ProgressionEngine.Scoring = _scoring;
        RoleRegistry.ClearUserRoles();
        UserRolesStore.PathOverride = null;
        try { Directory.Delete(_dir, true); } catch { /* temp */ }
    }

    static string Json(ProgressionResult r) => JsonSerializer.Serialize(WithoutOriginal(r));
    static object WithoutOriginal(ProgressionResult r) => new
    {
        r.ScoreBefore, r.ScoreAfter, r.ScoreAfterAllSkills, r.PointsUsed, r.PointsRemaining, r.Deficit, r.LevelsGained,
        r.FinalAttributes, Log = string.Join("\n", r.AllocationLog),
    };

    [Fact]
    public void Shared_Results_Match_Fresh_Ones_And_Follow_Every_Input()
    {
        var player = new CsvPlayerLoader().Load(Path.Combine(FixturesDir(), "players_invented.csv"))[3];
        var shared = new ConcurrentDictionary<string, ProgressionResult>();
        var engine = new ProgressionEngine();
        string Fresh(string role) => Json(new ProgressionEngine().Allocate(player, role));
        string Shared(string role) => Json(MainViewModel.AllocateShared(shared, engine, player, role));

        Assert.Equal(Fresh("CB"), Shared("CB"));
        Assert.Equal(Fresh("CB"), Shared("CB"));                       // served from the store
        Assert.Single(shared);

        // Each window gets its own copy: a rank written on one doesn't reach the next
        var a = MainViewModel.AllocateShared(shared, engine, player, "CB");
        a.RoleRank = 7;
        Assert.Equal(0, MainViewModel.AllocateShared(shared, engine, player, "CB").RoleRank);

        ProgressionEngine.ManagerBoost = 0;
        Assert.Equal(Fresh("CB"), Shared("CB"));
        ProgressionEngine.Scoring = ProgressionEngine.Scoring == ScoringModel.Curve ? ScoringModel.Legacy : ScoringModel.Curve;
        Assert.Equal(Fresh("CB"), Shared("CB"));
        Assert.Equal(3, shared.Count);

        // A role override (raise CB's top target) is a different role
        var file = JsonNode.Parse(RoleRegistry.Serialize(new[] { RoleRegistry.Get("CB")! }))!;
        var floors = file["Roles"]![0]!["Floors"]!["S"]!.AsObject();
        var first = floors.First().Key;
        floors[first] = 99;
        UserRolesStore.Save(RoleRegistry.Parse(file.ToJsonString(), "test"));
        Assert.Equal(Fresh("CB"), Shared("CB"));
        Assert.Equal(4, shared.Count);
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") => Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
