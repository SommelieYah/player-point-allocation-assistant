using System;
using System.Collections.Generic;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;
using Xunit.Abstractions;

namespace eFootballProgressionPlanner.Tests;

public class ScoreCalibrationTests
{
    private readonly ITestOutputHelper _out;
    public ScoreCalibrationTests(ITestOutputHelper output) => _out = output;

    static Player Make(string name, int height, Action<Player>? tweak = null)
    {
        var p = new Player
        {
            Name = name,
            PlayerId = name,
            Height = height,
            ProgressionPoints = 0,
            Overall = 90,
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        };
        foreach (var members in ProgressionEngine.Categories.Values)
            foreach (var a in members)
                p.Attributes[a] = 75;
        tweak?.Invoke(p);
        return p;
    }

    [Fact]
    public void Score_IsHeightIndependent_ForCb()
    {
        // interception is a skill — no numeric attr exists to scale
        var shorty = Make("Short CB", 170, pl =>
        {
            pl.Attributes["tackling"] = 88;
            pl.Attributes["def_awareness"] = 88;
            pl.Attributes["def_engagement"] = 85;
            pl.Attributes["jumping"] = 80;
            pl.Attributes["physical_contact"] = 88;
        });
        var tall = Make("Tall CB", 190, pl =>
        {
            pl.Attributes["tackling"] = 88;
            pl.Attributes["def_awareness"] = 88;
            pl.Attributes["def_engagement"] = 85;
            pl.Attributes["jumping"] = 80;
            pl.Attributes["physical_contact"] = 88;
        });
        double sShort = ProgressionEngine.Score(shorty, "CB");
        double sTall = ProgressionEngine.Score(tall, "CB");
        // Height scaling was removed from After (PROGRESSION_RULES_REFERENCE §11); height only affects the Fit body bonus
        Assert.Equal(sShort, sTall);
    }

}
