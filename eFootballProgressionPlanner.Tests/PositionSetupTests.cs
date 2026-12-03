using eFootballProgressionPlanner.Domain.Roles;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Positions setup (Data/positions.builtin.json + Data/abilities.builtin.json): plain-language ranked
/// picks per position. Step 1 of the Positions work: the built-in builds must echo today's roles exactly.
/// </summary>
public class PositionSetupTests
{
    static string Json(RoleDefinition r) => RoleRegistry.Serialize(new[] { r });

    [Fact]
    public void Every_Build_Echoes_Its_Built_In_Role_Exactly()
    {
        var generated = PositionSetups.GenerateBuiltIns();
        Assert.NotEmpty(generated);
        foreach (var g in generated)
        {
            foreach (var role in new[] { g.Starter, g.Sub })
            {
                var builtIn = RoleRegistry.GetBuiltIn(role.Name);
                Assert.NotNull(builtIn);
                Assert.Equal(Json(builtIn!), Json(role));
            }
        }
    }

    [Fact]
    public void Covers_The_Agreed_Positions_And_Builds()
    {
        var builds = PositionSetups.GenerateBuiltIns()
            .Select(g => $"{g.Position}:{g.Starter.Name}/{g.Sub.Name}")
            .ToArray();
        Assert.Equal(new[]
        {
            "GK:GK/GK-Sub", "CB:CB/CB-Sub", "LB:LB-Def/LB-Def-Sub", "RB:RB-Def/RB-Def-Sub",
            "DMF:DMF-Def/DMF-Def-Sub", "DMF:DMF-Launch/DMF-Launch-Sub",
            "LMF:LMF-Def/LMF-Def-Sub", "RMF:RMF-Def/RMF-Def-Sub", "CMF:CMF/CMF-Sub",
            "AMF:AMF-Pass/AMF-Pass-Sub", "SS:SS/SS-Sub", "LWF:LWF-Pass/LWF-Pass-Sub",
            "RWF:RWF-Pass/RWF-Pass-Sub", "CF:CF-Drib/CF-Drib-Sub",
        }, builds);
    }

    [Fact]
    public void Same_Both_Sides_Copies_The_Left_Hand_Picks()
    {
        var all = PositionSetups.GenerateBuiltIns();
        foreach (var (right, left) in PositionSetups.MirrorOf)
        {
            var r = all.Single(g => g.Position == right).Starter;
            var l = all.Single(g => g.Position == left).Starter;
            Assert.Equal(l.Floors.S, r.Floors.S);
            Assert.Equal(l.Floors.A, r.Floors.A);
            Assert.Equal(l.Floors.B, r.Floors.B);
            Assert.Equal(l.RequiredSkills, r.RequiredSkills);
            Assert.Equal(right, r.Position);
        }
    }

    [Theory]
    [InlineData(95, "Elite")]
    [InlineData(92, "Very strong")]
    [InlineData(90, "Very strong")]
    [InlineData(89, "Strong")]
    [InlineData(88, "Strong")]
    [InlineData(85, "Good")]
    [InlineData(82, "Fair")]
    public void Levels_Name_Target_Values(int value, string level) =>
        Assert.Equal(level, AbilityCatalog.LevelName(value));

    [Fact]
    public void Every_Target_Attribute_Has_One_Ability()
    {
        var targets = RoleRegistry.BuiltIns.SelectMany(r => r.Floors.S.Keys.Concat(r.Floors.A.Keys).Concat(r.Floors.B.Keys)).Distinct();
        foreach (var attr in targets)
            Assert.Single(AbilityCatalog.All, a => a.Attribute == attr);
    }

    [Fact]
    public void Also_Wants_Lists_Skills_Not_Tied_To_A_Pick()
    {
        PositionBuild Build(string pos) => PositionSetups.BuiltIns.Single(p => p.Position == pos).Builds[0];
        Assert.Equal(new[] { "One-touch Pass" }, PositionSetups.AlsoWants(Build("LB")));
        Assert.Equal(new[] { "Outside Curler" }, PositionSetups.AlsoWants(Build("CMF")));
        Assert.Empty(PositionSetups.AlsoWants(Build("CF")));
    }

    // ---- validation ----

    static List<string> Errors(string positionsJson) =>
        PositionSetups.Validate(
            System.Text.Json.JsonSerializer.Deserialize<List<PositionSetup>>(positionsJson, RoleRegistry.JsonOptions)!,
            RoleRegistry.GetBuiltIn);

    const string Ok = """
        [{ "Position": "CB", "Builds": [{ "Preset": "CB", "Bench": { "Preset": "CB-Sub" },
           "Ranks": [[{ "Ability": "reads_play", "Value": 95 }]] }] }]
        """;

    [Fact]
    public void A_Valid_Setup_Has_No_Errors() => Assert.Empty(Errors(Ok));

    [Theory]
    [InlineData("\"reads_play\"", "\"no_such_ability\"", "unknown ability 'no_such_ability'")]
    [InlineData("\"reads_play\"", "\"positions_to_save\"", "isn't offered for DEF")]
    [InlineData("\"Preset\": \"CB\"", "\"Preset\": \"CF-Drib\"", "isn't a CB starter role")]
    [InlineData("\"Preset\": \"CB-Sub\"", "\"Preset\": \"GK-Sub\"", "isn't the sub of 'CB'")]
    [InlineData("\"Value\": 95", "\"Value\": 120", "outside 1–99")]
    public void Validation_Explains_Bad_Picks(string from, string to, string expected)
    {
        var errors = Errors(Ok.Replace(from, to));
        Assert.Contains(errors, e => e.Contains(expected));
    }

    [Fact]
    public void Validation_Rejects_A_Pick_Twice_And_Bench_Changes_On_Unpicked_Abilities()
    {
        var twice = Ok.Replace("""{ "Ability": "reads_play", "Value": 95 }""",
            """{ "Ability": "reads_play", "Value": 95 }, { "Ability": "reads_play", "Value": 90 }""");
        Assert.Contains(Errors(twice), e => e.Contains("picked more than once"));

        var change = Ok.Replace("""{ "Preset": "CB-Sub" }""", """{ "Preset": "CB-Sub", "Changes": { "wins_headers": 90 } }""");
        Assert.Contains(Errors(change), e => e.Contains("isn't one of the starter's picks"));
    }

    [Fact]
    public void Validation_Only_Lets_A_Right_Hand_Position_Copy_Its_Left_Hand_Partner()
    {
        const string json = """
            [{ "Position": "LB", "Builds": [{ "Preset": "LB-Def", "Bench": { "Preset": "LB-Def-Sub" },
                 "Ranks": [[{ "Ability": "reads_play", "Value": 90 }]] }] },
             { "Position": "RB", "SameAs": "LMF", "Builds": [{ "Preset": "RB-Def", "Bench": { "Preset": "RB-Def-Sub" } }] }]
            """;
        Assert.Contains(Errors(json), e => e.Contains("RB: can only copy LB"));
        Assert.Empty(Errors(json.Replace("\"SameAs\": \"LMF\"", "\"SameAs\": \"LB\"")));
    }
}
