using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class SkillPanelItemsTests
{
    static Player Make(Action<Player> t)
    {
        var p = new Player
        {
            Name = "Panel",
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

    [Fact]
    public void Panel_MissingCore_Before_Owned()
    {
        var p = Make(pl =>
        {
            pl.Skills.Add("Blocker");
            pl.Skills.Add("Fighting Spirit");
        });
        var items = ProgressionEngine.BuildSkillPanelItems(p, "CB");
        Assert.Contains(items, i => i.Name == "Interception" && i.IsMissingCore);
        Assert.Contains(items, i => i.Name == "Blocker" && i.IsOwned);
        int iMiss = items.ToList().FindIndex(i => i.IsMissingCore);
        int iOwn = items.ToList().FindIndex(i => i.IsOwned);
        Assert.True(iMiss < iOwn);
    }

    [Fact]
    public void Panel_OwnedWins_OverRecommendationCollision()
    {
        var p = Make(pl =>
        {
            pl.Skills.Add("Interception");
            pl.Skills.Add("Blocker");
        });
        var items = ProgressionEngine.BuildSkillPanelItems(p, "CB");
        Assert.DoesNotContain(items, i => i.Name == "Interception" && i.IsMissingCore);
        Assert.Contains(items, i => i.Name == "Interception" && i.IsOwned);
    }

    [Fact]
    public void Panel_ComboAndTactical_Kinds()
    {
        var p = Make(pl =>
        {
            pl.Skills.Add("Double Touch");
            pl.Skills.Add("Sole Control");
            pl.StrongFoot = "Left";
            pl.WfAccuracy = "Low";
        });
        var cb = ProgressionEngine.BuildSkillPanelItems(p, "CB");
        Assert.Contains(cb, i => i.Name == "Flip Flap" && i.IsMissingCombo);

        var rwf = ProgressionEngine.BuildSkillPanelItems(p, "RWF");
        Assert.Contains(rwf, i => i.Name == "Outside Curler" && i.IsMissingTactical);
    }

    [Fact]
    public void PlayerRow_SkillPanelItems_Bound()
    {
        var p = Make(pl => pl.Skills.Add("Blocker"));
        var row = new PlayerRow { Player = p, Methodology = "CB" };
        Assert.NotEmpty(row.SkillPanelItems);
        Assert.True(row.HasMissingSkillRecommendations);
    }
}
