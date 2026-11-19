using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

/// <summary>Verification audit for diagnostics (weak-foot mismatch, slide tackle).</summary>
public class AdvancedMechanicsAuditTests
{
    private readonly ProgressionEngine _engine = new();
    private readonly ITestOutputHelper _out;
    public AdvancedMechanicsAuditTests(ITestOutputHelper output) => _out = output;

    static Player Make(Action<Player> t)
    {
        var p = new Player
        {
            Name = "Audit",
            Height = 180,
            Skills = new List<string>(),
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            StrongFoot = "Right",
            WfAccuracy = "Medium",
            WfUsage = "Occasionally"
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 88;
        t(p);
        return p;
    }

    [Fact]
    public void Test4_Diagnostics_WfMismatch_And_SlideTackle()
    {
        var wf = Make(pl =>
        {
            pl.WfAccuracy = "High"; // ≥3
            pl.WfUsage = "Rare";    // ≤2
            pl.Skills.Add("One-touch Pass");
            pl.Skills.Add("One Touch Pass");
        });
        var recsWf = ProgressionEngine.BuildSkillRecommendations(wf, "CMF");
        _out.WriteLine("WF: " + string.Join(" || ", recsWf.Select(r => $"{r.Category}/{r.SkillName}: {r.Reason}")));
        Assert.Contains(recsWf, r =>
            r.IsTactical
            && r.SkillName == "Outside Curler"
            && r.Reason.Contains("High Weak Foot Accuracy")
            && r.Reason.Contains("Outside Curler"));

        var cb = Make(pl =>
        {
            pl.Skills.Add("Interception");
            pl.Skills.Add("Blocker");
            // no Slide Tackle
            pl.Attributes["tackling"] = 90;
            pl.Attributes["def_awareness"] = 90;
        });
        var recsCb = ProgressionEngine.BuildSkillRecommendations(cb, "CB");
        _out.WriteLine("CB: " + string.Join(" || ", recsCb.Select(r => $"{r.Category}/{r.SkillName}: {r.Reason}")));
        Assert.Contains(recsCb, r =>
            r.IsCombo
            && r.SkillName == "Slide Tackle"
            && r.Reason.Contains("Slide Tackle"));
    }
}
