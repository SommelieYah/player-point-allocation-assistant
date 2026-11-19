using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia.Headless.XUnit;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Filters ▾ → attribute rules: evaluation, persistence and filtering of grids and builds.</summary>
[Collection("EngineGlobals")] // sets AppSettings.PathOverride (static); must not race the VM tests
public class AttributeRuleTests
{
    static Player Card(int speed = 80, int height = 180) => new()
    {
        Name = "Test",
        PlayerId = "1",
        Height = height,
        Weight = 75,
        Age = 27,
        LegCoverageRadius = 166,
        WfUsage = "Occasionally",
        WfAccuracy = "High",
        Form = "Unwavering",
        InjuryResistance = "Medium",
        Attributes = new Dictionary<string, int> { ["speed"] = speed, ["finishing"] = 70 },
        Skills = new List<string> { "Double Touch", " Interception " },
    };

    static ProgressionResult Trained(int speed) =>
        new() { FinalAttributes = new Dictionary<string, int> { ["speed"] = speed, ["finishing"] = 70 } };

    static AttributeRule R(string field, string op, double value = 0) => new() { Field = field, Op = op, Value = value };

    [Fact]
    public void Attribute_Uses_Trained_Value_When_Given_Else_Card()
    {
        var p = Card(speed: 80);
        var rule = R("speed", ">=", 85);
        Assert.False(AttributeRules.Passes(rule, p, null));            // card 80
        Assert.True(AttributeRules.Passes(rule, p, Trained(86)));      // trained for role A
        Assert.False(AttributeRules.Passes(rule, p, Trained(84)));     // trained for role B
        Assert.True(AttributeRules.Passes(R("speed", "<=", 84), p, Trained(84)));
        Assert.True(AttributeRules.IsRoleDependent(rule));
    }

    [Fact]
    public void Card_Fields_Ignore_Training()
    {
        var p = Card(height: 185);
        Assert.True(AttributeRules.Passes(R("height", ">=", 185), p, Trained(99)));
        Assert.False(AttributeRules.Passes(R("height", ">=", 186), p, Trained(99)));
        Assert.True(AttributeRules.Passes(R("leg_coverage_radius", ">=", 165.5), p, null));
        Assert.True(AttributeRules.Passes(R("age", "<=", 27), p, null));
        Assert.False(AttributeRules.IsRoleDependent(R("height", ">=", 1)));
    }

    [Fact]
    public void Blank_Value_Fails_The_Rule()
    {
        var p = new Player { Attributes = new() };
        Assert.False(AttributeRules.Passes(R("height", "<=", 300), p, null));
        Assert.False(AttributeRules.Passes(R("speed", "<=", 99), p, null));
        Assert.False(AttributeRules.Passes(R("form", ">=", 1), p, null));
    }

    [Fact]
    public void Has_Skill_Is_Case_And_Space_Insensitive()
    {
        var p = Card();
        Assert.True(AttributeRules.Passes(R("skill:double touch", "has"), p, null));
        Assert.True(AttributeRules.Passes(R("skill:Interception", "has"), p, null));
        Assert.False(AttributeRules.Passes(R("skill:Blocker", "has"), p, null));
        Assert.Equal("Has Double Touch", R("skill:Double Touch", "has").Label);
    }

    [Theory]
    [InlineData("wf_usage", "Almost Never", 1)]
    [InlineData("wf_usage", "Regularly", 4)]
    [InlineData("wf_accuracy", "Very High", 4)]
    [InlineData("form", "Inconsistent", 1)]
    [InlineData("form", "unwavering", 3)]
    [InlineData("injury_resistance", "High", 3)]
    [InlineData("injury_resistance", "", 0)]
    public void Ordinal_Scales_Map_To_1_Based_Numbers(string field, string text, int expected)
    {
        var p = new Player { WfUsage = text, WfAccuracy = text, Form = text, InjuryResistance = text };
        Assert.Equal(expected == 0 ? null : expected, AttributeRules.ValueOf(field, p, null));
    }

    [Fact]
    public void Ordinal_Rule_And_Label()
    {
        var p = Card(); // Occasionally = 3, Unwavering = 3
        Assert.True(AttributeRules.Passes(R("wf_usage", ">=", 3), p, null));
        Assert.False(AttributeRules.Passes(R("wf_usage", ">=", 4), p, null));
        Assert.True(AttributeRules.Passes(R("form", ">=", 3), p, null));
        Assert.Equal("Weak foot usage ≥ 3 (Occasionally)", R("wf_usage", ">=", 3).Label);
        Assert.Equal("Speed ≥ 85", R("speed", ">=", 85).Label);
        Assert.Equal("Height (cm) ≤ 185", R("height", "<=", 185).Label);
    }

    [Fact]
    public void All_Rules_Must_Pass()
    {
        var p = Card(speed: 80, height: 190);
        var rules = new[] { R("speed", ">=", 85), R("height", ">=", 185) };
        Assert.True(AttributeRules.PassesAll(rules, p, Trained(86)));
        Assert.False(AttributeRules.PassesAll(rules, p, Trained(84)));
        Assert.True(AttributeRules.PassesAll(Array.Empty<AttributeRule>(), p, null));
    }

    [Fact]
    public void Normalize_Drops_Unknown_Fields_And_Bad_Ops()
    {
        var rules = AttributeRules.Normalize(new[]
        {
            R("speed", "≥", 85), R("nonsense", ">=", 1), R("height", "!=", 1),
            R("skill:Blocker", ">="), R("finishing", "≤", 90), R("skill:", "has"),
        });
        Assert.Equal(new[] { "speed >= 85", "skill:Blocker has 0", "finishing <= 90" },
            rules.Select(r => $"{r.Field} {r.Op} {r.Value}"));
    }

    [Fact]
    public void Fields_Include_Groups_And_Skills_From_Data()
    {
        var fields = AttributeRules.FieldsFor(new[] { Card(), new Player { Skills = new() { "Blocker", "double touch" } } });
        Assert.Contains(fields, f => f.Key == "def_awareness" && f.Display == "Defensive Awareness" && f.Group == "Attributes");
        Assert.Contains(fields, f => f.Key == "height" && f.Group == "Other");
        Assert.Contains(fields, f => f.Key == "jumping_height" && f.Group == "Body");
        Assert.Contains(fields, f => f.Key == "wf_usage" && f.Tooltip.Contains("1 = Almost Never"));
        var skills = fields.Where(f => f.IsSkill).Select(f => f.Display).ToList();
        Assert.Equal(new[] { "Blocker", "Double Touch", "Interception" }, skills); // distinct, case-insensitive, sorted
    }

    [Fact]
    public void Settings_RoundTrip_OldJson_And_Unknown_Fields()
    {
        var dir = Path.Combine(Path.GetTempPath(), "efp_rules_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var prev = AppSettings.PathOverride;
        AppSettings.PathOverride = Path.Combine(dir, "settings.json");
        try
        {
            File.WriteAllText(AppSettings.PathOverride, "{ \"ManagerBoost\": 3 }");
            Assert.Empty(AppSettings.Load().AttributeRules); // old settings: no rules

            new AppSettings { AttributeRules = { R("speed", ">=", 85), R("skill:Blocker", "has") } }.Save();
            var loaded = AppSettings.Load();
            Assert.Equal(new[] { "speed >= 85", "skill:Blocker has 0" },
                loaded.AttributeRules.Select(r => $"{r.Field} {r.Op} {r.Value}"));

            File.WriteAllText(AppSettings.PathOverride,
                "{ \"AttributeRules\": [ {\"Field\":\"bogus\",\"Op\":\">=\",\"Value\":1}, {\"field\":\"height\",\"op\":\"<=\",\"value\":185} ] }");
            var hand = AppSettings.Load();
            Assert.Equal(new[] { "height <= 185" }, hand.AttributeRules.Select(r => $"{r.Field} {r.Op} {r.Value}"));
        }
        finally
        {
            AppSettings.PathOverride = prev;
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}

/// <summary>Rules through the view model: role grids, card rules, shortlist build.</summary>
[Collection("EngineGlobals")]
public class AttributeRuleViewModelTests
{
    sealed class Env : IDisposable
    {
        public readonly string Root;
        public readonly MainViewModel Vm;
        public Env()
        {
            Root = Path.Combine(Path.GetTempPath(), "efp_rulesvm_" + Guid.NewGuid().ToString("N"), "efp");
            Directory.CreateDirectory(Path.Combine(Root, "Imports"));
            var csv = Path.Combine(Root, "Imports", "players.csv");
            File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), csv);
            CsvPlayerLoader.RootOverride = Root;
            AppSettings.PathOverride = Path.Combine(Root, "settings.json");
            UserRolesStore.PathOverride = Path.Combine(Root, "roles.user.json");
            RoleRegistry.ClearUserRoles();
            Vm = new MainViewModel(new NullFilePickerService());
            Vm.LoadFromPath(csv);
            Vm.FilterNaturalOnly = false;
            Vm.FilterTrainableOnly = false;
        }

        public void Dispose()
        {
            Vm.DetachFromRoleRegistry();
            CsvPlayerLoader.RootOverride = null;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
            try { Directory.Delete(Path.GetDirectoryName(Root)!, true); } catch { }
        }
    }

    static string FixturesDir([CallerFilePath] string f = "") => Path.Combine(Path.GetDirectoryName(f)!, "Fixtures");

    static int Speed(PlayerRow r) => r.Result!.FinalAttributes["speed"];

    List<PlayerRow> RowsFor(MainViewModel vm, string role)
    {
        vm.SelectedMethodology = role;
        vm.RefreshCommand.Execute(null);
        return vm.Rows.ToList();
    }

    [AvaloniaFact]
    public void Role_Grid_Uses_Trained_Value_And_A_Player_Can_Pass_In_One_Role_Only()
    {
        using var env = new Env();
        var vm = env.Vm;
        // Find a player whose trained speed differs between two roles
        var roles = new[] { "CB", "LB-Def", "LB-Off", "DMF-Def", "CMF", "AMF-Speed", "LWF-Cut", "CF-Pace", "CF-Trgt" };
        var byRole = roles.ToDictionary(r => r, r => RowsFor(vm, r).ToDictionary(x => x.Player.PlayerId, x => x));
        var found = (from a in roles
                     from b in roles
                     where string.CompareOrdinal(a, b) < 0
                     from id in byRole[a].Keys.Intersect(byRole[b].Keys)
                     let sa = Speed(byRole[a][id])
                     let sb = Speed(byRole[b][id])
                     where sa != sb
                     select (Id: id, High: sa > sb ? a : b, Low: sa > sb ? b : a, Hi: Math.Max(sa, sb))).First();
        var pair = (A: byRole[found.High][found.Id], B: byRole[found.Low][found.Id]);
        var hi = found.Hi;
        var highRole = found.High;
        var lowRole = found.Low;

        vm.SetAttributeRules(new[] { new AttributeRule { Field = "speed", Op = ">=", Value = hi } });
        Assert.True(vm.MatchesRoleAttributeRules(pair.A.Player, highRole));
        Assert.False(vm.MatchesRoleAttributeRules(pair.A.Player, lowRole));

        var filtered = RowsFor(vm, highRole);
        Assert.Contains(filtered, r => r.Player.PlayerId == pair.A.Player.PlayerId);
        Assert.All(filtered, r => Assert.True(Speed(r) >= hi));
        Assert.DoesNotContain(RowsFor(vm, lowRole), r => r.Player.PlayerId == pair.A.Player.PlayerId);
        Assert.Equal("Filters (1) ▾", vm.FiltersButtonLabel);
    }

    [AvaloniaFact]
    public void Card_Rules_And_Skill_Rules_Filter_All_Views()
    {
        using var env = new Env();
        var vm = env.Vm;
        var before = RowsFor(vm, "All").Count;
        vm.SetAttributeRules(new[] { new AttributeRule { Field = "height", Op = ">=", Value = 190 } });
        var tall = RowsFor(vm, "All");
        Assert.NotEmpty(tall);
        Assert.True(tall.Count < before);
        Assert.All(tall, r => Assert.True(r.Player.Height >= 190));

        var skill = vm.AttributeRuleFields.First(f => f.IsSkill).Display;
        vm.SetAttributeRules(new[] { new AttributeRule { Field = AttributeRules.SkillPrefix + skill, Op = "has" } });
        Assert.All(RowsFor(vm, "All"), r => Assert.Contains(r.Player.Skills, s => string.Equals(s.Trim(), skill, StringComparison.OrdinalIgnoreCase)));

        vm.SetAttributeRules(new[] { new AttributeRule { Field = "height", Op = ">=", Value = 999 } });
        Assert.Empty(RowsFor(vm, "All"));
        Assert.Contains("Attribute rules active", vm.EmptyStateText);
    }

    [AvaloniaFact]
    public void Add_Remove_Clear_Persist_To_Settings()
    {
        using var env = new Env();
        var vm = env.Vm;
        vm.NewRuleField = vm.AttributeRuleFields.First(f => f.Key == "speed");
        vm.NewRuleValueText = "abc";
        Assert.False(vm.AddAttributeRuleCommand.CanExecute(null));
        vm.NewRuleOp = "≤";
        vm.NewRuleValueText = "90";
        Assert.True(vm.AddAttributeRuleCommand.CanExecute(null));
        vm.AddAttributeRuleCommand.Execute(null);
        vm.NewRuleField = vm.AttributeRuleFields.First(f => f.IsSkill);
        Assert.False(vm.NewRuleNeedsValue);
        Assert.True(vm.AddAttributeRuleCommand.CanExecute(null));
        vm.AddAttributeRuleCommand.Execute(null);

        Assert.Equal(2, vm.ActiveAttributeRules.Count);
        Assert.Equal("Speed ≤ 90", vm.ActiveAttributeRules[0].Label);
        Assert.Equal(2, AppSettings.Load().AttributeRules.Count);

        vm.RemoveAttributeRuleCommand.Execute(vm.ActiveAttributeRules[0]);
        Assert.Single(AppSettings.Load().AttributeRules);
        vm.ClearAttributeRulesCommand.Execute(null);
        Assert.Empty(AppSettings.Load().AttributeRules);
        Assert.Equal("Filters ▾", vm.FiltersButtonLabel);
    }

    [AvaloniaFact]
    public void Shortlist_Build_Respects_Rules_For_The_Built_Role()
    {
        using var env = new Env();
        var vm = env.Vm;
        var cb = RowsFor(vm, "CB");
        var threshold = cb.Select(Speed).OrderByDescending(s => s).Skip(cb.Count / 3).First();
        vm.SetAttributeRules(new[] { new AttributeRule { Field = "speed", Op = ">=", Value = threshold } });

        vm.SelectedMethodology = "CB";
        vm.BuildShortlistCommand.Execute(null);
        var built = vm.CurrentSettings.Shortlist.Where(e => e.Methodology == "CB").ToList();
        Assert.NotEmpty(built);
        var lookup = cb.ToDictionary(r => r.Player.PlayerId, r => r);
        Assert.All(built, e => Assert.True(Speed(lookup[e.PlayerId]) >= threshold,
            $"{e.PlayerId} speed {Speed(lookup[e.PlayerId])} < {threshold}"));
    }
}
