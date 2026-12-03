using System.Text.Json.Nodes;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Every registered role, custom ones included, ranks skills with its position's table. Before, the table
/// was found by role name, so custom roles and built-ins missing from the name list (LMF-Drib, CF-Drib…)
/// had no table: their skills counted for nothing in the all-skills scores.
/// </summary>
[Collection("EngineGlobals")]
public sealed class SkillTablesByPositionTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_skt_" + Guid.NewGuid().ToString("N"));

    public SkillTablesByPositionTests()
    {
        Directory.CreateDirectory(_dir);
        UserRolesStore.PathOverride = Path.Combine(_dir, "roles.user.json");
        RoleRegistry.ClearUserRoles();
    }

    public void Dispose()
    {
        RoleRegistry.ClearUserRoles();
        UserRolesStore.PathOverride = null;
        try { Directory.Delete(_dir, true); } catch { /* temp */ }
    }

    [Fact]
    public void Every_Registered_Role_Has_Its_Positions_Skill_Table()
    {
        foreach (var role in RoleRegistry.All)
            Assert.True(SkillRankService.MaxSkillScore(role.Name) > 0, $"{role.Name} has no skill table");
    }

    [Fact]
    public void A_Custom_Role_Scores_Skills_Like_Its_Position()
    {
        var file = JsonNode.Parse(RoleRegistry.Serialize(new[] { RoleRegistry.Get("CB")! }))!;
        file["Roles"]![0]!["Name"] = "CB-Stopper";
        UserRolesStore.Save(RoleRegistry.UserRoles.Concat(RoleRegistry.Parse(file.ToJsonString(), "test")));

        var skills = SkillRankService.PreferredSkillsRanked["CB"].Select(alts => alts[0]).Take(3).ToList();
        var card = new Models.Player { Name = "Test card", PlayerId = "t1", Skills = skills };
        Assert.Equal(SkillRankService.CountRelevant(card, "CB"), SkillRankService.CountRelevant(card, "CB-Stopper"));
        Assert.True(SkillRankService.CountRelevant(card, "CB-Stopper") > 0);
        Assert.Equal(SkillRankService.SkillScore(card, "CB"), SkillRankService.SkillScore(card, "CB-Stopper"));
    }
}
