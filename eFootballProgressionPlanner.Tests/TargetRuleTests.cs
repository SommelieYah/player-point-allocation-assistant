using System.Runtime.CompilerServices;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Bulk target rules (Role editor → Change targets across roles): rule semantics, the registry layer they
/// live in, the rules file, the threshold check, the ranking impact preview and the editor panel.
/// Every test resets the global registry and uses temp files only.
/// </summary>
[Collection("EngineGlobals")]
public class TargetRuleTests : IDisposable
{
    readonly string _rulesFile = Path.Combine(Path.GetTempPath(), $"efp_rules_{Guid.NewGuid():N}.json");
    readonly string _rolesFile = Path.Combine(Path.GetTempPath(), $"efp_roles_{Guid.NewGuid():N}.json");

    public TargetRuleTests()
    {
        TargetRulesStore.PathOverride = _rulesFile;
        UserRolesStore.PathOverride = _rolesFile;
        RoleRegistry.ClearTargetRules();
        RoleRegistry.ClearUserRoles();
    }

    public void Dispose()
    {
        RoleRegistry.ClearTargetRules();
        RoleRegistry.ClearUserRoles();
        TargetRulesStore.PathOverride = null;
        UserRolesStore.PathOverride = null;
        foreach (var f in new[] { _rulesFile, _rolesFile })
            if (File.Exists(f)) File.Delete(f);
    }

    static RoleDefinition Role(string name, string band, string attr, int value, ProgressionEngine.RoleFamily family = ProgressionEngine.RoleFamily.Defence, bool sub = false)
    {
        var floors = new RoleBands();
        floors.ForBand(band)![attr] = value;
        floors.S["def_awareness"] = 90;
        return new RoleDefinition { Name = name, Position = "CB", Family = family, IsSub = sub, Floors = floors };
    }

    static TargetRule Rule(string attr, TargetMatch match, int from, int to, string? band = null, string[]? families = null,
        string[]? roles = null, bool subs = true, bool enabled = true) =>
        new() { Attribute = attr, Match = match, From = from, To = to, Band = band, Families = families ?? Array.Empty<string>(),
                Roles = roles ?? Array.Empty<string>(), IncludeSubs = subs, Enabled = enabled };

    // ---------- rule semantics ----------

    [Theory]
    [InlineData(TargetMatch.Equals, 88, 88, true)]
    [InlineData(TargetMatch.Equals, 88, 87, false)]
    [InlineData(TargetMatch.Below, 90, 88, true)]
    [InlineData(TargetMatch.Below, 90, 90, false)]
    [InlineData(TargetMatch.Above, 90, 93, true)]
    [InlineData(TargetMatch.Above, 90, 90, false)]
    [InlineData(TargetMatch.Any, 0, 70, true)]
    public void Match_Decides_Which_Targets_Change(TargetMatch match, int from, int current, bool changes)
    {
        var r = Role("R1", "A", "acceleration", current);
        var after = TargetRules.Apply(r, new[] { Rule("acceleration", match, from, 91) });
        Assert.Equal(changes ? 91 : current, after.Floors.A["acceleration"]);
        Assert.Equal(changes, !ReferenceEquals(r, after));
    }

    [Fact]
    public void Rule_Can_Move_A_Target_To_Another_Band_And_Never_Adds_One()
    {
        var r = Role("R1", "B", "acceleration", 88);
        var moved = TargetRules.Apply(r, new[] { Rule("acceleration", TargetMatch.Equals, 88, 90, band: "A") });
        Assert.False(moved.Floors.B.ContainsKey("acceleration"));
        Assert.Equal(90, moved.Floors.A["acceleration"]);
        // The role has no speed target: an "any" rule leaves it alone
        Assert.Same(r, TargetRules.Apply(r, new[] { Rule("speed", TargetMatch.Any, 0, 90) }));
        // Everything except the floors is copied
        Assert.Equal(r.Name, moved.Name);
        Assert.Equal(r.Family, moved.Family);
        Assert.Equal(90, moved.Floors.S["def_awareness"]);
    }

    [Fact]
    public void Scope_Families_Starters_Explicit_Roles_And_Off()
    {
        var def = Role("Def", "A", "acceleration", 88);
        var att = Role("Att", "A", "acceleration", 88, ProgressionEngine.RoleFamily.Attack);
        var sub = Role("Def-Sub", "A", "acceleration", 88, sub: true);
        var familyRule = Rule("acceleration", TargetMatch.Equals, 88, 90, families: new[] { "Defence" }, subs: false);
        Assert.Equal(90, TargetRules.Apply(def, new[] { familyRule }).Floors.A["acceleration"]);
        Assert.Equal(88, TargetRules.Apply(att, new[] { familyRule }).Floors.A["acceleration"]);
        Assert.Equal(88, TargetRules.Apply(sub, new[] { familyRule }).Floors.A["acceleration"]);
        var named = Rule("acceleration", TargetMatch.Equals, 88, 90, roles: new[] { "Att" }, families: new[] { "Defence" });
        Assert.Equal(90, TargetRules.Apply(att, new[] { named }).Floors.A["acceleration"]);   // names win over families
        Assert.Equal(88, TargetRules.Apply(def, new[] { named }).Floors.A["acceleration"]);
        var off = Rule("acceleration", TargetMatch.Equals, 88, 90, enabled: false);
        Assert.Same(def, TargetRules.Apply(def, new[] { off }));
    }

    [Fact]
    public void Later_Rules_See_Earlier_Results()
    {
        var r = Role("R1", "A", "speed", 86);
        var changes = new List<TargetChange>();
        var after = TargetRules.Apply(r, new[]
        {
            Rule("speed", TargetMatch.Equals, 86, 88),
            Rule("speed", TargetMatch.Equals, 88, 90),
        }, changes);
        Assert.Equal(90, after.Floors.A["speed"]);
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void Invalid_Rules_Are_Rejected()
    {
        Assert.NotEmpty(Rule("not_a_stat", TargetMatch.Equals, 88, 90).Validate());
        Assert.NotEmpty(Rule("stamina", TargetMatch.Equals, 88, 90).Validate());
        Assert.NotEmpty(Rule("speed", TargetMatch.Equals, 88, 100).Validate());
        Assert.NotEmpty(Rule("speed", TargetMatch.Equals, 88, 90, band: "Z").Validate());
        Assert.Empty(Rule("speed", TargetMatch.Any, 0, 90).Validate());   // From ignored for Any
        var before = RoleRegistry.Rules.Count;
        Assert.Throws<InvalidDataException>(() => RoleRegistry.SetTargetRules(new[] { Rule("speed", TargetMatch.Equals, 88, 100) }));
        Assert.Equal(before, RoleRegistry.Rules.Count);
    }

    // ---------- registry layer ----------

    [Fact]
    public void Registry_Applies_Rules_On_Top_And_Keeps_The_Unruled_Roles()
    {
        int builtIn = RoleRegistry.Get("CB")!.Floors.A["heading"];
        RoleRegistry.SetTargetRules(new[] { Rule("heading", TargetMatch.Equals, builtIn, 91, roles: new[] { "CB" }) });
        Assert.Equal(91, RoleRegistry.Get("CB")!.Floors.A["heading"]);
        Assert.Equal(91, ProgressionEngine.GetPriorityFloors("CB", "A")["heading"]);       // the engine sees the rule
        Assert.Equal(builtIn, RoleRegistry.GetWithoutRules("CB")!.Floors.A["heading"]);   // the editor's copy doesn't
        Assert.Equal(builtIn, RoleRegistry.Get("CB-Sub")!.Floors.A["heading"]);           // named roles only
        var change = Assert.Single(RoleRegistry.RuleChangesFor("CB"));
        Assert.Equal((builtIn, 91), (change.FromValue, change.ToValue));
        Assert.Equal(RoleOrigin.BuiltIn, RoleRegistry.OriginOf("CB"));                     // rules don't make a role "modified"
        RoleRegistry.ClearTargetRules();
        Assert.Equal(builtIn, RoleRegistry.Get("CB")!.Floors.A["heading"]);
    }

    [Fact]
    public void Rules_Apply_To_User_Overrides_And_Survive_Saving_Them()
    {
        RoleRegistry.SetTargetRules(new[] { Rule("heading", TargetMatch.Equals, 85, 89, roles: new[] { "CB" }) });
        var cb = RoleRegistry.GetWithoutRules("CB")!;
        var floors = new RoleBands { S = new(cb.Floors.S), A = new(cb.Floors.A), B = new(cb.Floors.B) };
        floors.A["heading"] = 85;
        UserRolesStore.Save(new[] { TargetRules.WithFloors(cb, floors) });
        Assert.Equal(85, RoleRegistry.GetWithoutRules("CB")!.Floors.A["heading"]);   // the user's value is kept as saved
        Assert.Equal(89, RoleRegistry.Get("CB")!.Floors.A["heading"]);              // and the rule still applies on top
        Assert.Single(RoleRegistry.Rules);                                          // saving roles kept the rules
    }

    // ---------- rules file ----------

    [Fact]
    public void Store_Saves_And_Loads_Rules()
    {
        var rule = Rule("speed", TargetMatch.Equals, 88, 90, families: new[] { "Attack", "Mid" }, subs: false);
        TargetRulesStore.Save(new[] { rule });
        Assert.True(File.Exists(_rulesFile));
        RoleRegistry.ClearTargetRules();
        TargetRulesStore.LoadIntoRegistry();
        var loaded = Assert.Single(RoleRegistry.Rules);
        Assert.Equal(("speed", TargetMatch.Equals, 88, 90, false), (loaded.Attribute, loaded.Match, loaded.From, loaded.To, loaded.IncludeSubs));
        Assert.Equal(new[] { "Attack", "Mid" }, loaded.Families);
        Assert.Contains("1 active", TargetRulesStore.LastLoadMessage);
    }

    [Fact]
    public void Store_Moves_A_Broken_File_Aside()
    {
        File.WriteAllText(_rulesFile, "{ not json");
        TargetRulesStore.LoadIntoRegistry();
        Assert.Empty(RoleRegistry.Rules);
        Assert.Contains("NOT loaded", TargetRulesStore.LastLoadMessage);
        Assert.False(File.Exists(_rulesFile));
        foreach (var bad in Directory.GetFiles(Path.GetDirectoryName(_rulesFile)!, Path.GetFileName(_rulesFile) + ".bad-*"))
            File.Delete(bad);
    }

    // ---------- threshold check ----------

    [Fact]
    public void Thresholds_Load_From_The_Embedded_File()
    {
        Assert.Contains(GameThresholds.All, t => t.Attribute == "acceleration" && t.Value == 90 && t.Kind == ThresholdKind.Breakpoint);
        Assert.All(GameThresholds.All, t => Assert.False(string.IsNullOrWhiteSpace(t.Source)));
    }

    [Theory]
    [InlineData("acceleration", 88, 90)]     // just short of a breakpoint
    [InlineData("acceleration", 93, 90)]     // past a breakpoint
    [InlineData("heading", 87, 89)]          // just short of a step
    [InlineData("balance", 94, 95)]          // nearest of two steps
    [InlineData("balance", 88, 89)]
    public void Check_Flags_Targets_Just_Off_A_Threshold(string attr, int value, int suggested)
    {
        var f = Assert.Single(GameThresholds.Check(Role("R1", "A", attr, value)));
        Assert.Equal((attr, value, suggested), (f.Attribute, f.Value, f.Suggested));
        Assert.Contains(f.Threshold.Source, f.Message);
    }

    [Theory]
    [InlineData("acceleration", 90)]
    [InlineData("acceleration", 85)]         // outside the window
    [InlineData("heading", 92)]              // above a step is fine
    [InlineData("tight_possession", 88)]     // no threshold
    public void Check_Leaves_Other_Targets_Alone(string attr, int value) =>
        Assert.Empty(GameThresholds.Check(Role("R1", "A", attr, value)));

    [Fact]
    public void Built_In_Roles_Have_No_Acceleration_Findings() =>
        Assert.DoesNotContain(GameThresholds.CheckAll(RoleRegistry.All), f => f.Attribute == "acceleration");

    // ---------- ranking impact ----------

    [Fact]
    public void Impact_Is_Zero_For_A_No_Op_And_Ranks_Every_Card()
    {
        var players = Fixture().Take(25).ToList();
        var cb = RoleRegistry.Get("CB")!;
        var same = Assert.Single(RuleImpact.Compute(players, new[] { ("CB", cb) }));
        Assert.Equal((0, 0, 0, 25), (same.TopIn.Count, same.TopReordered, same.PositionsChanged, same.Players));
        Assert.Equal(25, RuleImpact.Rank(players, "CB").Distinct().Count());
        // A big change moves the ranking
        var floors = new RoleBands { S = new(cb.Floors.S), A = new(cb.Floors.A), B = new(cb.Floors.B) };
        floors.S["speed"] = 99; floors.B.Remove("speed");
        var moved = Assert.Single(RuleImpact.Compute(players, new[] { ("CB", TargetRules.WithFloors(cb, floors)) }));
        Assert.True(moved.PositionsChanged > 0, moved.Describe());
    }

    // ---------- editor panel ----------

    [AvaloniaFact]
    public void Panel_Previews_Saves_Toggles_And_Removes_A_Rule()
    {
        var vm = new BulkTargetsViewModel(Fixture().Take(20).ToList());
        vm.SelectedAttribute = BulkTargetsViewModel.AttributeChoices.First(o => o.Key == "heading");
        vm.FromValue = 89;
        vm.ToValue = 90;
        vm.FamilyMid = vm.FamilyAttack = vm.FamilyGk = false;
        vm.IncludeSubs = false;
        Assert.True(vm.CanApply, vm.PreviewSummary);
        Assert.Contains(vm.PreviewRows, r => r.Role == "CB");
        Assert.DoesNotContain(vm.PreviewRows, r => r.Role.EndsWith("-Sub") || r.Role.StartsWith("CF"));

        vm.ApplyCommand.Execute(null);
        Assert.Equal(90, RoleRegistry.Get("CB")!.Floors.A["heading"]);
        var saved = Assert.Single(vm.SavedRules);
        Assert.True(File.Exists(_rulesFile));
        Assert.False(vm.CanApply);                                  // nothing left to change: the rule already applies

        saved.ToggleCommand.Execute(null);
        Assert.Equal(89, RoleRegistry.Get("CB")!.Floors.A["heading"]);
        Assert.False(RoleRegistry.Rules[0].Enabled);
        vm.SavedRules[0].RemoveCommand.Execute(null);
        Assert.Empty(RoleRegistry.Rules);
        Assert.Empty(vm.SavedRules);

        vm.FamilyDefence = false;                                   // no family ticked: an error, not "all roles"
        Assert.False(vm.CanApply);
        Assert.Contains("family", vm.PreviewSummary);
    }

    [AvaloniaFact]
    public void Threshold_Finding_Fills_The_Form_And_Its_Rule_Clears_It()
    {
        var vm = new BulkTargetsViewModel(Array.Empty<Player>());
        var speed = vm.ThresholdGroups.FirstOrDefault(g => g.Findings[0].Attribute == "speed" && g.Findings[0].Value == 88);
        Assert.NotNull(speed);
        speed!.UseCommand.Execute(null);
        Assert.Equal(("speed", 88, 90), (vm.SelectedAttribute.Key, vm.FromValue, vm.ToValue));
        Assert.True(vm.HasExplicitRoles);
        Assert.Equal(speed.Findings.Select(f => f.Role).Distinct().Count(), vm.PreviewRows.Count);
        Assert.False(vm.CanCheckImpact);                            // no cards loaded
        vm.ApplyCommand.Execute(null);
        Assert.DoesNotContain(vm.ThresholdGroups, g => g.Findings[0].Attribute == "speed" && g.Findings[0].Value == 88);
    }

    [AvaloniaFact]
    public void Editor_Shows_The_Rule_But_Edits_And_Saves_The_Unruled_Role()
    {
        int builtIn = RoleRegistry.Get("CB")!.Floors.A["heading"];
        RoleRegistry.SetTargetRules(new[] { Rule("heading", TargetMatch.Equals, builtIn, 91, roles: new[] { "CB" }) });
        var vm = new RoleEditorViewModel(Fixture().Take(5).ToList(), "CB");
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(vm.FloorsA, r => r.Attr == "heading" && r.Value == builtIn);
        Assert.True(vm.HasRuleNote);
        Assert.Contains("91", vm.RuleNote);

        // Save an unrelated edit: the override keeps the built-in heading, the rule still applies on top
        vm.FloorsA.First(r => r.Attr == "physical_contact").Value = 86;
        vm.RecheckNow();
        vm.SaveCommand.Execute(null);
        Assert.Equal(builtIn, RoleRegistry.GetWithoutRules("CB")!.Floors.A["heading"]);
        Assert.Equal(91, RoleRegistry.Get("CB")!.Floors.A["heading"]);
        Assert.Equal(86, RoleRegistry.Get("CB")!.Floors.A["physical_contact"]);
    }

    static IReadOnlyList<Player> Fixture() =>
        new CsvPlayerLoader().Load(Path.Combine(FixturesDir(), "players_invented.csv"));

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
