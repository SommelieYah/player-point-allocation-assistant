using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

public class SkillPanelPhase456Tests
{
    private readonly ITestOutputHelper _out;
    public SkillPanelPhase456Tests(ITestOutputHelper output) => _out = output;

    static Player Make(Action<Player> t)
    {
        var p = new Player
        {
            Name = "P456",
            Skills = new List<string>(),
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            StrongFoot = "Right",
            WfAccuracy = "Medium"
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 85;
        t(p);
        return p;
    }

    static PlayerRow Row(Player p, string meth) => new()
    {
        Player = p,
        Methodology = meth,
        Result = new ProgressionEngine().Allocate(p, meth, 0)
    };

    [Fact]
    public void Phase5_CbMissingInterception_BlockerOwned()
    {
        var p = Make(pl => pl.Skills.Add("Blocker"));
        var items = ProgressionEngine.BuildSkillPanelItems(p, "CB");
        var inter = items.First(i => i.Name == "Interception");
        var block = items.First(i => i.Name == "Blocker");
        Assert.True(inter.IsMissingCore);
        Assert.False(inter.IsTop3Owned);
        Assert.True(block.IsOwned);
        // Blocker is a CB required skill (roles.builtin.json), so it shows as RequiredOwned
        Assert.True(block.IsRequiredOwned);
        // mutually exclusive flags
        Assert.False(inter.IsOwned && inter.IsMissingCore);
        Assert.False(block.IsMissingCore);
        _out.WriteLine($"Interception kind={inter.Kind} Blocker kind={block.Kind} rank={block.Rank}");
    }

    [Fact]
    public void Phase5_ComboFlipFlap_Amber()
    {
        var p = Make(pl =>
        {
            pl.Skills.Add("Double Touch");
            pl.Skills.Add("Sole Control");
            pl.Skills.Add("Interception");
            pl.Skills.Add("Blocker");
        });
        var items = ProgressionEngine.BuildSkillPanelItems(p, "CB");
        Assert.Contains(items, i => i.Name == "Flip Flap" && i.IsMissingCombo);
    }

    [Fact]
    public void Phase5_EliteCb_NoMissing_Badge()
    {
        var p = Make(pl =>
        {
            pl.Skills.Add("Interception");
            pl.Skills.Add("Blocker");
            pl.Skills.Add("Sliding Tackle");
            pl.Skills.Add("Slide Tackle");
            pl.Skills.Add("Aerial Superiority"); // CB required skills (roles.builtin.json)
            pl.Skills.Add("Man Marking");
        });
        var row = Row(p, "CB");
        Assert.False(row.HasMissingSkillRecommendations);
        // Panel also lists ranked tactical gaps by design; only core/combo gaps count as "missing"
        Assert.DoesNotContain(row.SkillPanelItems, i => i.IsMissingCore || i.IsMissingCombo);
        Assert.Equal("0 tokens", row.SkillRecommendationBadge);
    }

    [Fact]
    public void Phase5_Flags_MutuallyExclusive()
    {
        var p = Make(pl =>
        {
            pl.Skills.Add("Double Touch");
            pl.Skills.Add("Sole Control");
            pl.StrongFoot = "Left";
            pl.WfAccuracy = "Low";
        });
        foreach (var i in ProgressionEngine.BuildSkillPanelItems(p, "RWF"))
        {
            int flags = (i.IsMissingCore ? 1 : 0) + (i.IsMissingCombo ? 1 : 0)
                + (i.IsMissingTactical ? 1 : 0) + (i.IsOwned ? 1 : 0);
            Assert.Equal(1, flags);
            if (i.IsOwned)
            {
                int own = (i.IsTop3Owned ? 1 : 0) + (i.IsRelevantOwned ? 1 : 0) + (i.IsOtherOwned ? 1 : 0);
                Assert.Equal(1, own);
            }
        }
    }

    [Fact]
    public void Phase5_RoleSwitch_RefreshesPanel_PropertyChanged()
    {
        var p = Make(pl => pl.Skills.Add("One-touch Pass"));
        var vm = new MainViewModel(new NullFilePickerService());
        var changed = new List<string>();
        vm.PropertyChanged += (_, e) => { if (e.PropertyName != null) changed.Add(e.PropertyName); };

        vm.SelectedRow = Row(p, "CMF");
        Assert.Contains(nameof(MainViewModel.SelectedSkillPanelItems), changed);
        changed.Clear();
        vm.SelectedRow = Row(p, "CB");
        Assert.Contains(nameof(MainViewModel.SelectedSkillPanelItems), changed);
        Assert.Contains(vm.SelectedSkillPanelItems, i => i.Name == "Interception" && i.IsMissingCore);
    }

    [Fact]
    public void Phase6_FilterGapsAndOwnedCap()
    {
        var skills = new List<string> { "Blocker" };
        // pad many owned skills
        for (int i = 0; i < 20; i++)
            skills.Add($"SkillPad{i}");
        var p = Make(pl => pl.Skills.AddRange(skills));
        var vm = new MainViewModel(new NullFilePickerService());
        vm.SelectedRow = Row(p, "CB");
        vm.SkillPanelFilter = "All";
        var all = vm.SelectedSkillPanelItems.ToList();
        Assert.Contains(all, i => i.IsMissingCore); // Interception gap
        // owned capped: gaps + <=12 owned + maybe +N more
        int ownedShown = all.Count(i => i.IsOwned && !i.Name.StartsWith("+"));
        Assert.True(ownedShown <= 12);
        Assert.Contains(all, i => i.Name.StartsWith("+"));

        vm.SkillPanelFilter = "Gaps";
        Assert.All(vm.SelectedSkillPanelItems, i => Assert.False(i.IsOwned));

        vm.SkillPanelFilter = "Owned";
        Assert.All(vm.SelectedSkillPanelItems.Where(i => !i.Name.StartsWith("+")), i => Assert.True(i.IsOwned));
    }

    [Fact]
    public void Phase6_SkillGapsCsv_SemicolonSeparated()
    {
        var p = Make(pl => pl.Skills.Add("Blocker"));
        var row = Row(p, "CB");
        _out.WriteLine(row.SkillGapsCsv);
        Assert.Contains("Interception", row.SkillGapsCsv);
        Assert.DoesNotContain("Blocker", row.SkillGapsCsv);
    }
}
