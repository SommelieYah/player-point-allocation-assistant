using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

public class SkillRecommendationTests
{
    static Player Make(Action<Player> t)
    {
        var p = new Player
        {
            Name = "Rec",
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
    public void Build_MapsCoreDeficit_ForCB()
    {
        var p = Make(pl => pl.Skills.Add("Blocker"));
        var recs = ProgressionEngine.BuildSkillRecommendations(p, "CB");
        Assert.Contains(recs, r => r.SkillName == "Interception" && r.IsCore && r.Priority == "High");
    }

    [Fact]
    public void Build_MapsComboCompletion_NearDoubleTouch()
    {
        var p = Make(pl =>
        {
            pl.Skills.Add("Double Touch");
            pl.Skills.Add("Sole Control");
        });
        var recs = ProgressionEngine.BuildSkillRecommendations(p, "LWF");
        Assert.Contains(recs, r => r.SkillName == "Flip Flap" && r.IsCombo && r.Priority == "Medium");
    }

    [Fact]
    public void Build_MapsTactical_InvertedWinger()
    {
        var p = Make(pl =>
        {
            pl.StrongFoot = "Left";
            pl.WfAccuracy = "Low";
        });
        var recs = ProgressionEngine.BuildSkillRecommendations(p, "RWF");
        Assert.Contains(recs, r => r.SkillName == "Outside Curler" && r.IsTactical);
    }

    [Fact]
    public void PlayerRow_ExposesRecommendations_AndEmptyOk()
    {
        var missing = Make(_ => { });
        var row = new PlayerRow
        {
            Player = missing,
            Methodology = "CB",
            Result = new ProgressionEngine().Allocate(missing, "CB", 0)
        };
        Assert.True(row.HasSkillRecommendations);
        Assert.Contains(row.SkillRecommendations, r => r.IsCore);

        var complete = Make(pl =>
        {
            pl.Skills.Add("Interception");
            pl.Skills.Add("Blocker");
            pl.Skills.Add("Sliding Tackle"); // CB warns without a slide tackle (WarnWithoutSlideTackle)
            pl.Skills.Add("Aerial Superiority"); // CB required skills: the badge counts them too
            pl.Skills.Add("Man Marking");
        });
        var row2 = new PlayerRow { Player = complete, Methodology = "CB" };
        Assert.True(row2.SkillRecommendations.All(r => r.HasSkill) || !row2.HasMissingSkillRecommendations);
        Assert.False(row2.HasMissingSkillRecommendations);
        Assert.Equal("0 tokens", row2.SkillRecommendationBadge); // shown in the green "no tokens needed" pill
    }
}
