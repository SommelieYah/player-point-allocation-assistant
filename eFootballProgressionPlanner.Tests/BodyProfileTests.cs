using System;
using System.Collections.Generic;
using System.Globalization;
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

/// <summary>
/// Body profiles are data (Data/body_profiles.builtin.json + PlannerData/body_profiles.user.json).
/// The built-ins must behave exactly like the old hard-coded rules; user profiles can be added,
/// edited, overridden, reset and deleted, and roles refer to them by name.
/// </summary>
[Collection("EngineGlobals")] // BodyProfileRegistry / RoleRegistry are static
public class BodyProfileTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "efp_body_" + Guid.NewGuid().ToString("N"));
    readonly CultureInfo _prevCulture = CultureInfo.CurrentCulture;

    public BodyProfileTests()
    {
        Directory.CreateDirectory(_dir);
        BodyProfilesStore.PathOverride = Path.Combine(_dir, "body_profiles.user.json");
        UserRolesStore.PathOverride = Path.Combine(_dir, "roles.user.json");
        BodyProfileRegistry.ClearUserProfiles();
        RoleRegistry.ClearUserRoles();
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    }

    public void Dispose()
    {
        BodyProfileRegistry.ClearUserProfiles();
        RoleRegistry.ClearUserRoles();
        BodyProfilesStore.PathOverride = null;
        UserRolesStore.PathOverride = null;
        CultureInfo.CurrentCulture = _prevCulture;
        try { Directory.Delete(_dir, true); } catch { }
    }

    static string RoleWithCut(string profile) => RoleRegistry.All.First(r => r.BodyCutProfile == profile).Name;
    // Skips first-touch roles: their Fit reasons also carry the weak-foot first-touch note
    static string RoleWithFit(string profile) =>
        RoleRegistry.All.First(r => r.BodyFitProfile == profile && !r.ScoreWeakFootTouch).Name;

    static readonly Dictionary<string, int> AllFloors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gk_reach"] = 90, ["jumping"] = 90, ["tackling"] = 90, ["physical_contact"] = 90,
        ["tight_possession"] = 90, ["heading"] = 90,
    };

    static string Cuts(Player p, string role) =>
        string.Join(" | ", ProgressionEngine.ComputeBodyMetricCuts(p, role, AllFloors)
            .OrderBy(kv => kv.Key)
            .Select(kv => $"{kv.Key} -{kv.Value.Cut} min{kv.Value.MinFloor}: {kv.Value.Reason}"));

    // ---------- built-ins = the old hard-coded rules (values from the code before the refactor) ----------

    [Theory]
    [InlineData("Goalkeeper", "gk_reach", 3, 87)]
    [InlineData("CentreBack", "jumping", 5, 80)]
    [InlineData("CentreBack", "tackling", 3, 85)]
    [InlineData("CentreBack", "physical_contact", 3, 80)]
    [InlineData("DefensiveLine", "physical_contact", 4, 80)]
    [InlineData("DefensiveLine", "tackling", 2, 85)]
    [InlineData("TargetForward", "tight_possession", 4, 80)]
    [InlineData("TargetForward", "heading", 2, 84)]
    public void Builtin_Cut_Rules_Match_Old_Values(string profile, string attr, int cut, int min)
    {
        var rule = BodyProfileRegistry.GetCut(profile)!.Cuts.Single(r => r.Attribute == attr);
        Assert.Equal(cut, rule.Cut);
        Assert.Equal(min, rule.Min);
    }

    [Fact]
    public void Builtin_Cuts_Produce_The_Old_Results_And_Log_Text()
    {
        var cbFrame = new Player { JumpingHeight = 270, LegCoverageRadius = 183, TorsoCollision = 53 };
        Assert.Equal(
            "jumping -5 min80: jumping_height 270≥265 → −5, min 80 | " +
            "physical_contact -3 min80: torso_collision 53≥52.5 → −3, min 80 | " +
            "tackling -3 min85: leg_coverage 183≥182 → −3, min 85",
            Cuts(cbFrame, RoleWithCut("CentreBack")));
        Assert.Equal("", Cuts(new Player { JumpingHeight = 264, LegCoverageRadius = 181, TorsoCollision = 52 }, RoleWithCut("CentreBack")));

        Assert.Equal("gk_reach -3 min87: arm_coverage 165≥170 or arm_length 9≥9 → −3, min 87",
            Cuts(new Player { ArmCoverageRadius = 165, ArmLength = 9 }, RoleWithCut("Goalkeeper")));
        Assert.Equal("", Cuts(new Player { ArmCoverageRadius = 169, ArmLength = 8 }, RoleWithCut("Goalkeeper")));

        Assert.Equal(
            "physical_contact -4 min80: torso_collision 52.5≥52.5 → −4, min 80 | tackling -2 min85: leg_coverage 182≥182 → −2, min 85",
            Cuts(new Player { TorsoCollision = 52.5, LegCoverageRadius = 182 }, RoleWithCut("DefensiveLine")));
        Assert.Equal(
            "heading -2 min84: jumping_height 265≥265 → −2, min 84 | tight_possession -4 min80: torso_collision 53≥52.5 → −4, min 80",
            Cuts(new Player { TorsoCollision = 53, JumpingHeight = 265 }, RoleWithCut("TargetForward")));
        Assert.Equal("", Cuts(new Player { TorsoCollision = 60, JumpingHeight = 300 }, RoleWithCut("None")));
    }

    [Fact]
    public void Builtin_Fit_Produces_The_Old_Bonus_And_Reasons()
    {
        var p = new Player { JumpingHeight = 260, LegCoverageRadius = 183, TorsoCollision = 53, Height = 190 };
        Assert.Equal((10.0, "jumpH 260≥258 (+2); leg_cov 183≥182 (+4); torso 53≥52.5 (+3); height 190≥188 (+1)"),
            ProgressionEngine.BodyFitBonusDetailed(p, RoleWithFit("CentreBackFrame")));

        var gk = new Player { ArmCoverageRadius = 171, ArmLength = 9, Height = 189, LegLength = 7 };
        Assert.Equal((7.0, "arm_cov 171≥170 (+5); arm_len 9≥9 (+2)"), ProgressionEngine.BodyFitBonusDetailed(gk, RoleWithFit("Goalkeeper")));

        var dl = new Player { TorsoCollision = 52, LegCoverageRadius = 179 };
        Assert.Equal(1.0, ProgressionEngine.BodyFitBonusDetailed(dl, RoleWithFit("DefensiveLine")).Bonus);

        var tf = new Player { TorsoCollision = 53, JumpingHeight = 265, Height = 187 };
        Assert.Equal((8.0, "torso 53≥52.5 (+5); jumpH 265≥265 (+3)"), ProgressionEngine.BodyFitBonusDetailed(tf, RoleWithFit("TargetForward")));

        var dribblerRole = RoleWithFit("Dribbler");
        Assert.Equal((3.0, "height 172≤173 (smooth on the ball) (+3)"),
            ProgressionEngine.BodyFitBonusDetailed(new Player { Height = 172 }, dribblerRole)); // no body columns needed
        var tallMomentum = new Player { Height = 175, Skills = { "Momentum Dribbling" } };
        Assert.Equal((3.0, "height 175 174–176 (+1.5); Momentum Dribbling offsets height ≥174 (+1.5)"),
            ProgressionEngine.BodyFitBonusDetailed(tallMomentum, dribblerRole));
        Assert.Equal(0.0, ProgressionEngine.BodyFitBonusDetailed(new Player { Height = 180 }, dribblerRole).Bonus);
        Assert.Equal(0.0, ProgressionEngine.BodyFitBonusDetailed(new Player { Height = 0 }, dribblerRole).Bonus);

        var pace = new Player { Height = 170, LegLength = 3, TorsoCollision = 45, LegLengthBasedHeight = 166 };
        var (paceBonus, paceWhy) = ProgressionEngine.BodyFitBonusDetailed(pace, RoleWithFit("PaceAttacker"));
        Assert.Equal(ProgressionEngine.PaceAttackerFrameBonus(pace), paceBonus);
        Assert.StartsWith("pace_frame ", paceWhy);

        Assert.Equal((0.0, "no body metrics"), ProgressionEngine.BodyFitBonusDetailed(new Player { Height = 195 }, RoleWithFit("CentreBackFrame")));
    }

    [Fact]
    public void Every_Builtin_Role_Profile_Exists_And_Lists_Are_Ordered()
    {
        foreach (var r in RoleRegistry.All)
        {
            Assert.NotNull(BodyProfileRegistry.GetCut(r.BodyCutProfile));
            Assert.NotNull(BodyProfileRegistry.GetFit(r.BodyFitProfile));
        }
        Assert.Equal(new[] { "None", "Goalkeeper", "CentreBack", "DefensiveLine", "TargetForward" }, BodyProfileRegistry.CutNames);
        Assert.Equal(new[] { "None", "Goalkeeper", "CentreBackFrame", "DefensiveLine", "TargetForward", "PaceAttacker", "Dribbler" },
            BodyProfileRegistry.FitNames);
    }

    // ---------- user profiles ----------

    static Player CbCard(double torso) => new()
    {
        Name = "Test CB", PlayerId = "1", Position = "CB", ProgressionPoints = 0,
        TorsoCollision = torso, JumpingHeight = 250, LegCoverageRadius = 170, Height = 186,
        Affinities = new() { ["CB"] = "N" },
    };

    [Fact]
    public void User_Profile_Add_Edit_Delete_Persists_And_Changes_Floors()
    {
        var file = new BodyProfileFile
        {
            CutProfiles =
            {
                new BodyCutProfileDef
                {
                    Name = "Heavy Torso",
                    Cuts = { new BodyCutRule { Attribute = "physical_contact", Cut = 6, Min = 75,
                             When = { new BodyCondition { Metric = "torso_collision", Op = ">=", Value = 50 } } } },
                },
            },
        };
        BodyProfilesStore.Save(file);
        Assert.True(File.Exists(BodyProfilesStore.PathOverride));
        Assert.Contains("Heavy Torso", BodyProfileRegistry.CutNames);

        // A custom role using it gets the cut
        var cb = RoleRegistry.Get("CB")!;
        var custom = WithProfiles(cb, "CB-Heavy", cut: "Heavy Torso");
        UserRolesStore.Save(new[] { custom });
        var floorsBase = ProgressionEngine.GetP0Floors("CB-Heavy");
        Assert.True(floorsBase.ContainsKey("physical_contact"));
        var eff = ProgressionEngine.GetEffectiveP0Floors(CbCard(51), "CB-Heavy");
        Assert.Equal(Math.Max(75, floorsBase["physical_contact"] - 6), eff["physical_contact"]);

        // Reload from disk
        BodyProfileRegistry.ClearUserProfiles();
        BodyProfilesStore.LoadIntoRegistry();
        Assert.Equal(6, BodyProfileRegistry.GetCut("Heavy Torso")!.Cuts[0].Cut);

        // Edit: threshold above this card → no cut
        file.CutProfiles[0].Cuts[0].When[0].Value = 55;
        BodyProfilesStore.Save(file);
        Assert.Equal(floorsBase["physical_contact"], ProgressionEngine.GetEffectiveP0Floors(CbCard(51), "CB-Heavy")["physical_contact"]);

        // Delete: role keeps the name, lint warns, no cut and no crash
        BodyProfilesStore.Save(new BodyProfileFile());
        Assert.False(File.Exists(BodyProfilesStore.PathOverride));
        Assert.Null(BodyProfileRegistry.GetCut("Heavy Torso"));
        Assert.Contains(RoleLint.Warnings(RoleRegistry.Get("CB-Heavy")!), w => w.Contains("\"Heavy Torso\" doesn't exist"));
        Assert.Empty(ProgressionEngine.ComputeBodyMetricCuts(CbCard(60), "CB-Heavy", ProgressionEngine.GetP0Floors("CB-Heavy")));
        new ProgressionEngine().Allocate(CbCard(60), "CB-Heavy"); // doesn't throw
    }

    static RoleDefinition WithProfiles(RoleDefinition r, string name, string? cut = null, string? fit = null)
    {
        var node = System.Text.Json.JsonSerializer.SerializeToNode(r, RoleRegistry.JsonOptions)!.AsObject();
        node["Name"] = name;
        if (cut != null) node["BodyCutProfile"] = cut;
        if (fit != null) node["BodyFitProfile"] = fit;
        return System.Text.Json.JsonSerializer.Deserialize<RoleDefinition>(node, RoleRegistry.JsonOptions)!;
    }

    [Fact]
    public void Override_And_Reset_Builtin()
    {
        var role = RoleWithCut("CentreBack");
        var card = new Player { JumpingHeight = 270, LegCoverageRadius = 170, TorsoCollision = 40 };
        Assert.Contains("jumping -5", Cuts(card, role));

        var edited = BodyProfileRegistry.GetCut("CentreBack")!.Clone();
        edited.Cuts.Single(r => r.Attribute == "jumping").Cut = 8;
        BodyProfilesStore.Save(new BodyProfileFile { CutProfiles = { edited } });
        Assert.True(BodyProfileRegistry.IsOverriddenCut("CentreBack"));
        Assert.Contains("jumping -8", Cuts(card, role));

        BodyProfilesStore.Save(new BodyProfileFile()); // reset
        Assert.False(BodyProfileRegistry.IsOverriddenCut("CentreBack"));
        Assert.Contains("jumping -5", Cuts(card, role));
    }

    [Fact]
    public void Old_Role_Json_With_Enum_Names_Or_Numbers_Loads()
    {
        var json = """
        { "Version": 2, "Roles": [
          { "Name": "Old-CB", "Position": "CB", "Family": "Defence", "BodyCutProfile": "CentreBack", "BodyFitProfile": 2,
            "Floors": { "S": { "def_awareness": 90 } } } ] }
        """;
        var roles = RoleRegistry.Parse(json, "test", allowEmpty: true);
        Assert.Equal("CentreBack", roles[0].BodyCutProfile);
        Assert.Equal("CentreBackFrame", roles[0].BodyFitProfile);
        var round = RoleRegistry.Parse(RoleRegistry.Serialize(roles), "round trip", allowEmpty: true);
        Assert.Equal("CentreBack", round[0].BodyCutProfile);
    }

    [Fact]
    public void Unknown_Profile_Name_Lints_And_Acts_As_None()
    {
        var r = WithProfiles(RoleRegistry.Get("CB")!, "CB-X", cut: "Does Not Exist", fit: "Nope");
        var w = RoleLint.Warnings(r);
        Assert.Contains(w, x => x.Contains("Body cut profile \"Does Not Exist\" doesn't exist"));
        Assert.Contains(w, x => x.Contains("Body fit profile \"Nope\" doesn't exist"));
        UserRolesStore.Save(new[] { r });
        Assert.Empty(ProgressionEngine.ComputeBodyMetricCuts(CbCard(60), "CB-X", ProgressionEngine.GetP0Floors("CB-X")));
        Assert.Equal(0.0, ProgressionEngine.BodyFitBonusDetailed(new Player { TorsoCollision = 60, JumpingHeight = 300 }, "CB-X").Bonus);
    }

    [Fact]
    public void Broken_File_Is_Moved_Aside_And_Builtins_Used()
    {
        File.WriteAllText(BodyProfilesStore.PathOverride!, "{ \"CutProfiles\": [ { \"Name\": \"X\", ");
        BodyProfilesStore.LoadIntoRegistry();
        Assert.Contains("NOT loaded", BodyProfilesStore.LastLoadMessage);
        Assert.False(File.Exists(BodyProfilesStore.PathOverride));
        Assert.Single(Directory.GetFiles(_dir, "body_profiles.user.json.bad-*"));
        Assert.Equal(5, BodyProfileRegistry.CutNames.Count);

        // Lenient: comments + trailing commas are fine; invalid data is rejected with a clear message
        File.WriteAllText(BodyProfilesStore.PathOverride!, """
        { // my profiles
          "FitProfiles": [ { "Name": "Tall", "Rules": [ { "Tiers": [ { "Points": 2,
            "When": [ { "Metric": "height", "Op": ">=", "Value": 190 }, ] } ] } ] }, ],
        }
        """);
        BodyProfilesStore.LoadIntoRegistry();
        Assert.NotNull(BodyProfileRegistry.GetFit("Tall"));
        Assert.Throws<InvalidDataException>(() => BodyProfileRegistry.Parse(
            """{ "CutProfiles": [ { "Name": "Bad", "Cuts": [ { "Attribute": "tackling", "Cut": 2, "Min": 80, "When": [ { "Metric": "wingspan", "Op": ">=", "Value": 1 } ] } ] } ] }""",
            "test"));
    }

    // ---------- editor ----------

    [AvaloniaFact]
    public void Editor_Creates_Edits_Assigns_Renames_And_Deletes_A_Profile()
    {
        var players = new CsvPlayerLoader().Load(Path.Combine(FixturesDir(), "players_invented.csv"));
        var vm = new RoleEditorViewModel(players, "CB");
        var window = new RoleEditorWindow(vm) { Width = 1440, Height = 900 };
        try
        {
            window.Show();
            var bp = vm.BodyProfiles;
            Assert.Equal(BodyProfileEditorViewModel.CutKind, bp.SelectedKind);

            // Built-in is read-only until customised
            bp.SelectedProfileName = "CentreBack";
            Assert.False(bp.IsEditable);
            Assert.True(bp.CanCustomise);
            Assert.Equal(3, bp.CutRows.Count);
            Assert.Contains("CB", bp.UsedBy);

            // Duplicate, edit and save
            bp.NewName = "My CB";
            bp.DuplicateCommand.Execute(null);
            Assert.Equal("My CB", bp.SelectedProfileName);
            Assert.True(bp.IsEditable);
            Assert.Contains("My CB", vm.BodyCutOptions);
            bp.CutRows[0].Cut = 7;
            Assert.True(bp.IsDirty);
            bp.SaveCommand.Execute(null);
            Assert.Equal(7, BodyProfileRegistry.GetCut("My CB")!.Cuts[0].Cut);

            // Assign to the role being edited and save the role
            vm.BodyCutProfile = "My CB";
            Assert.Equal(BodyProfileRegistry.GetCut("My CB")!.Description ?? "", vm.BodyCutDescription);
            vm.SaveCommand.Execute(null);
            Assert.Equal("My CB", RoleRegistry.Get("CB")!.BodyCutProfile);

            // Rename updates roles that use it
            bp.NewName = "My CB 2";
            bp.RenameCommand.Execute(null);
            Assert.Equal("My CB 2", RoleRegistry.Get("CB")!.BodyCutProfile);
            Assert.Null(BodyProfileRegistry.GetCut("My CB"));

            // Delete warns first because a role uses it, then deletes on the second click
            bp.DeleteCommand.Execute(null);
            Assert.Contains("Click Delete again", bp.Message);
            Assert.NotNull(BodyProfileRegistry.GetCut("My CB 2"));
            bp.DeleteCommand.Execute(null);
            Assert.Null(BodyProfileRegistry.GetCut("My CB 2"));

            // Fit kind: customise + reset a built-in
            bp.SelectedKind = BodyProfileEditorViewModel.FitKind;
            bp.SelectedProfileName = "Dribbler";
            Assert.False(bp.NeedsBodyMetrics);
            Assert.Equal(3, bp.FitRows.Count);
            bp.CustomiseCommand.Execute(null);
            Assert.True(BodyProfileRegistry.IsOverriddenFit("Dribbler"));
            // Customising without edits keeps behaviour identical
            Assert.Equal((3.0, "height 172≤173 (smooth on the ball) (+3)"),
                ProgressionEngine.BodyFitBonusDetailed(new Player { Height = 172 }, RoleWithFit("Dribbler")));
            bp.ResetCommand.Execute(null);
            Assert.False(BodyProfileRegistry.IsOverriddenFit("Dribbler"));
        }
        finally
        {
            window.Close();
        }
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
