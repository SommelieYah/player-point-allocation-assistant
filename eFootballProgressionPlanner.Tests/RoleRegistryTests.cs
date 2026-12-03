using System.IO;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Built-in role data loads, validates, and drives the engine's role lookups.</summary>
public class RoleRegistryTests
{
    [Fact]
    public void BuiltIns_Load_And_Validate()
    {
        Assert.Equal(84, RoleRegistry.All.Count);   // 56 + LWF/RWF-Inside (+Subs) 2026-11-07 + five Touch roles (+Subs) 2026-11-25 + LWF/RWF-Drib (+Subs) 2026-11-26 + CMF/LMF/RMF/LWF/RWF-Pass (+Subs) 2026-11-29
        Assert.Empty(RoleRegistry.Validate(RoleRegistry.All));
        Assert.Equal(RoleRegistry.AllNames, ProgressionEngine.AllMethodologies);
    }

    [Fact]
    public void Every_BuiltIn_Role_Has_A_Plain_English_Summary()
    {
        foreach (var r in RoleRegistry.BuiltIns)
        {
            Assert.False(string.IsNullOrWhiteSpace(r.Summary), $"{r.Name} has no summary");
            Assert.True(r.Summary.Length <= 220, $"{r.Name} summary is too long for a tooltip");
            Assert.DoesNotContain("P0", r.Summary);    // engine jargon stays in Notes
        }
        Assert.StartsWith("CF-Pace: Striker who runs in behind", ViewModels.MainViewModel.RoleTip("CF-Pace"));
        Assert.Equal("NoSuchRole", ViewModels.MainViewModel.RoleTip("NoSuchRole"));
    }

    [Fact]
    public void Every_SkillRule_In_Catalog_Is_Used_By_Some_Role()
    {
        foreach (var id in SkillRuleCatalog.Descriptions.Keys)
            Assert.Contains(RoleRegistry.All, r => r.HasSkillRule(id));
    }

    [Fact]
    public void Gates_Come_From_Role_Data()
    {
        var drib = RoleRegistry.Get("CF-Drib")!;
        var bal = RoleRegistry.Get("CF-Bal")!;
        // Verified behaviour (Docs/PROGRESSION_RULES_REFERENCE.md §5)
        Assert.True(drib.HasSkillRule(SkillRuleCatalog.MomentumDribbling));
        Assert.False(bal.HasSkillRule(SkillRuleCatalog.MomentumDribbling));
        Assert.Equal("CentreBack", RoleRegistry.Get("CB")!.BodyCutProfile);
        Assert.Equal("CentreBackFrame", RoleRegistry.Get("LMF-Def")!.BodyFitProfile);
        Assert.Equal("Dribbler", drib.BodyFitProfile);
        Assert.True(ProgressionEngine.IsGoalkeeperMethodology("GK-Sub"));
        Assert.False(ProgressionEngine.IsGoalkeeperMethodology("CB"));
    }

    [Fact]
    public void Parse_Accepts_A_Custom_Role()
    {
        const string json = """
        {
          "Version": 2,
          "Roles": [
            {
              "Name": "CF-Poacher",
              "Position": "CF",
              "Family": "Attack",
              "Floors": { "S": { "finishing": 92, "att_awareness": 92 }, "A": { "acceleration": 90 }, "B": {} },
              "SkillRules": [ "LongRangeShooting", "PhenomenalFinishing", "Gamesmanship" ],
              "BodyCutProfile": "None",
              "BodyFitProfile": "PaceAttacker"
            }
          ]
        }
        """;
        var roles = RoleRegistry.Parse(json, "test");
        var r = Assert.Single(roles);
        Assert.True(r.IsAttacking);
        Assert.True(r.HasSkillRule(SkillRuleCatalog.PhenomenalFinishing));
        Assert.Empty(RoleRegistry.Validate(roles));   // a retired rule ID (Gamesmanship) still loads
        Assert.Equal("PaceAttacker", r.BodyFitProfile);
    }

    [Theory]
    [InlineData("\"S\": { \"finesse\": 90 }", "unknown attribute")]
    [InlineData("\"S\": { \"finishing\": 120 }", "outside 1–99")]
    [InlineData("\"S\": { \"stamina\": 80 }", "stamina cannot be a floor")]
    public void Parse_Rejects_Bad_Floors(string sBand, string expected)
    {
        var json = $$"""
        { "Roles": [ { "Name": "X", "Position": "CF", "Family": "Attack",
          "Floors": { {{sBand}}, "A": {}, "B": {} } } ] }
        """;
        var ex = Assert.Throws<InvalidDataException>(() => RoleRegistry.Parse(json, "test"));
        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Parse_Rejects_Unknown_SkillRule()
    {
        const string json = """
        { "Roles": [ { "Name": "X", "Position": "CF", "Family": "Attack",
          "Floors": { "S": {}, "A": {}, "B": {} }, "SkillRules": [ "NotARule" ] } ] }
        """;
        var ex = Assert.Throws<InvalidDataException>(() => RoleRegistry.Parse(json, "test"));
        Assert.Contains("unknown skill rule 'NotARule'", ex.Message);
    }
}
