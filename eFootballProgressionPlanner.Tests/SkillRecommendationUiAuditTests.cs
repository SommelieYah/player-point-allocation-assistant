using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

/// <summary>UI/ViewModel audit for unified Skills panel (post Phase 4–6).</summary>
public class SkillRecommendationUiAuditTests
{
    private readonly ITestOutputHelper _out;
    public SkillRecommendationUiAuditTests(ITestOutputHelper output) => _out = output;

    static Player Make(string name, Action<Player> t)
    {
        var p = new Player
        {
            Name = name,
            Skills = new List<string>(),
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            StrongFoot = "Right",
            WfAccuracy = "Medium",
            ProgressionPoints = 0
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 88;
        t(p);
        return p;
    }

    static PlayerRow Row(Player p, string methodology)
    {
        return new PlayerRow
        {
            Player = p,
            Methodology = methodology,
            Result = new ProgressionEngine().Allocate(p, methodology, 0)
        };
    }

    [Fact]
    public void Test1_ViewModel_MapsCoreAndCombo_OnPanel()
    {
        var both = Make("Both", pl =>
        {
            pl.Skills.Add("Blocker");
            pl.Skills.Add("Double Touch");
            pl.Skills.Add("Sole Control");
        });
        var row = Row(both, "CB");
        var recs = row.SkillPanelItems.ToList();
        _out.WriteLine(string.Join(" | ", recs.Select(r => $"{r.Name}/{r.Kind}")));
        Assert.Contains(recs, r => r.Name == "Interception" && r.IsMissingCore);
        Assert.Contains(recs, r => r.Name == "Flip Flap" && r.IsMissingCombo);
        Assert.True(row.HasMissingSkillRecommendations);
    }

    [Fact]
    public void Test2_EmptyState_AllCorePresent()
    {
        var elite = Make("EliteCB", pl =>
        {
            pl.Skills.Add("Interception");
            pl.Skills.Add("Blocker");
            pl.Skills.Add("Sliding Tackle");
            pl.Skills.Add("Slide Tackle");
            pl.Skills.Add("Aerial Superiority"); // CB required skills: the badge counts them too
            pl.Skills.Add("Man Marking");
        });
        var row = Row(elite, "CB");
        Assert.False(row.HasMissingSkillRecommendations);
        Assert.Equal("0 tokens", row.SkillRecommendationBadge); // shown in the green "no tokens needed" pill
        var vm = new MainViewModel(new NullFilePickerService());
        vm.SelectedRow = row;
        Assert.True(vm.SelectedShowAllSkillsOk);
        Assert.False(vm.SelectedHasMissingSkillRecommendations);
    }

    [Fact]
    public void Test3_DynamicRefresh_UsesSkillPanelItems()
    {
        var mid = Make("Mid", pl => pl.Skills.Add("One-touch Pass"));
        var vm = new MainViewModel(new NullFilePickerService());
        var changed = new List<string>();
        vm.PropertyChanged += (_, e) => { if (e.PropertyName != null) changed.Add(e.PropertyName); };
        vm.SelectedRow = Row(mid, "CMF");
        Assert.Contains(nameof(MainViewModel.SelectedSkillPanelItems), changed);
        changed.Clear();
        vm.SelectedRow = Row(mid, "CB");
        Assert.Contains(nameof(MainViewModel.SelectedSkillPanelItems), changed);
        Assert.Contains(vm.SelectedSkillPanelItems, r => r.Name == "Interception");
    }

    [Fact]
    public void Test4_PriorityFlags_OnPanelItems()
    {
        var p = Make("AllTypes", pl =>
        {
            pl.Skills.Add("Double Touch");
            pl.Skills.Add("Sole Control");
            pl.StrongFoot = "Left";
            pl.WfAccuracy = "Low";
        });
        var core = ProgressionEngine.BuildSkillPanelItems(p, "CB").First(r => r.IsMissingCore);
        var combo = ProgressionEngine.BuildSkillPanelItems(p, "CB").First(r => r.IsMissingCombo);
        var tac = ProgressionEngine.BuildSkillPanelItems(p, "RWF").First(r => r.IsMissingTactical);
        Assert.True(core.IsMissingCore);
        Assert.True(combo.IsMissingCombo);
        Assert.True(tac.IsMissingTactical);
    }
}
