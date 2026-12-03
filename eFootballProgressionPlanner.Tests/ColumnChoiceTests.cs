using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Headless.XUnit;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// The column chooser's choice survives a restart. Until 2026-11-30 a fixed list of columns (RSk, RSkW, Spark,
/// League, AllSk, FitSk) was forced back on at every start, so hiding them never stuck. Now only a column
/// added since the choice was saved (missing from KnownColumns) is shown once.
/// </summary>
[Collection("EngineGlobals")]
public class ColumnChoiceTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), "efp_cols_" + Guid.NewGuid().ToString("N"));
    readonly string? _prevRoot = CsvPlayerLoader.RootOverride;
    string SettingsFile => Path.Combine(_root, "settings.json");

    public ColumnChoiceTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Imports"));
        CsvPlayerLoader.RootOverride = _root;
        AppSettings.PathOverride = SettingsFile;
    }

    public void Dispose()
    {
        CsvPlayerLoader.RootOverride = _prevRoot;
        AppSettings.PathOverride = null;
        try { Directory.Delete(_root, recursive: true); } catch { /* temp */ }
    }

    MainViewModel Start()
    {
        var vm = new MainViewModel(new NullFilePickerService());
        vm.DetachFromRoleRegistry();
        return vm;
    }

    bool Visible(MainViewModel vm, string key) => vm.ColumnChoices.First(c => c.Key == key).IsVisible;

    [AvaloniaFact]
    public void Hiding_A_Formerly_Forced_Column_Survives_A_Restart()
    {
        var vm = Start();
        foreach (var key in new[] { "League", "Spark", "FitSk" })
            vm.ColumnChoices.First(c => c.Key == key).IsVisible = false;
        vm.ApplyColumnChooserCommand.Execute(null);

        var again = Start();
        Assert.False(Visible(again, "League"));
        Assert.False(Visible(again, "Spark"));
        Assert.False(Visible(again, "FitSk"));
        Assert.True(Visible(again, "Name"));
    }

    [AvaloniaFact]
    public void Settings_From_Before_KnownColumns_Are_Respected()
    {
        // An old settings file: a saved choice without League/AllSk and no KnownColumns
        Start().ApplyColumnChooserCommand.Execute(null);                 // writes a valid settings file
        var json = JsonNode.Parse(File.ReadAllText(SettingsFile))!.AsObject();
        json.Remove("KnownColumns");
        json["VisibleColumns"] = new JsonArray("Name", "Role", "Rank", "After", "Fit");
        File.WriteAllText(SettingsFile, json.ToJsonString());

        var vm = Start();
        Assert.False(Visible(vm, "League"));
        Assert.False(Visible(vm, "AllSk"));
        Assert.True(Visible(vm, "Fit"));
    }

    [AvaloniaFact]
    public void A_Column_Added_Since_The_Choice_Was_Saved_Is_Shown_Once()
    {
        Start().ApplyColumnChooserCommand.Execute(null);
        var json = JsonNode.Parse(File.ReadAllText(SettingsFile))!.AsObject();
        // Saved by a version that didn't have the Team column yet, with it hidden by default
        var known = json["KnownColumns"]!.AsArray().Select(n => n!.GetValue<string>()).Where(k => k != "Team").ToArray();
        json["KnownColumns"] = new JsonArray(known.Select(k => (JsonNode)JsonValue.Create(k)!).ToArray());
        json["VisibleColumns"] = new JsonArray("Name", "Role", "After");
        File.WriteAllText(SettingsFile, json.ToJsonString());

        var vm = Start();
        Assert.True(Visible(vm, "Team"));           // new → shown once
        Assert.False(Visible(vm, "League"));        // known and hidden → stays hidden

        vm.ColumnChoices.First(c => c.Key == "Team").IsVisible = false;
        vm.ApplyColumnChooserCommand.Execute(null);
        Assert.False(Visible(Start(), "Team"));     // and once the user hides it, it stays hidden
    }
}
