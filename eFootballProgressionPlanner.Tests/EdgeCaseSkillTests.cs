using System;
using System.Collections.Generic;
using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

public class EdgeCaseSkillTests
{
    private readonly ProgressionEngine _engine = new();
    private readonly ITestOutputHelper _out;
    public EdgeCaseSkillTests(ITestOutputHelper output) => _out = output;

    static Player Make(Action<Player> t)
    {
        var p = new Player
        {
            Name = "Edge",
            Skills = new List<string>(),
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            StrongFoot = "Right",
            WfAccuracy = "Medium"
        };
        foreach (var m in ProgressionEngine.Categories.Values)
            foreach (var a in m) p.Attributes[a] = 80;
        t(p);
        return p;
    }

    [Fact]
    public void Gk_NoCoreSkillWarnings()
    {
        // GK distribution skills (punts/throws) are not scored or gapped, and GK has no core skills (GAME_KNOWLEDGE_VALIDATION §7.11)
        var p = Make(_ => { });
        var flags = ProgressionEngine.ScanSkillDiagnostics(p, "GK");
        _out.WriteLine(string.Join(" || ", flags));
        Assert.DoesNotContain(flags, f => f.Contains("Missing Core Skill"));
    }

    [Fact]
    public void InvertedWinger_LeftFootOnRwf_WithoutEliteWfOrOutsideCurler()
    {
        var p = Make(pl =>
        {
            pl.StrongFoot = "Left";
            pl.WfAccuracy = "Medium";
            // no Outside Curler
        });
        var flags = ProgressionEngine.ScanSkillDiagnostics(p, "RWF");
        _out.WriteLine(string.Join(" || ", flags));
        Assert.Contains(flags, f => f.Contains("Inverted winger") && f.Contains("Outside Curler"));

        // Elite WF should suppress warning
        p.WfAccuracy = "Very High";
        var flags2 = ProgressionEngine.ScanSkillDiagnostics(p, "RWF");
        Assert.DoesNotContain(flags2, f => f.Contains("Inverted winger"));
    }
}
