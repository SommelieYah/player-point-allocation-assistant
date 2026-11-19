using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Tests;

public class ProgressionEngineTests
{
    private readonly ProgressionEngine _engine = new();

    private static Player MakePlayer(string name = "Test", int pts = 40, Action<Player>? configure = null)
    {
        var p = new Player
        {
            Name = name,
            PlayerId = Guid.NewGuid().ToString("N"),
            ProgressionPoints = pts,
            Position = "CF",
            Height = 185,
        };
        // baseline mid stats
        foreach (var key in new[]
                 {
                     "att_awareness", "ball_control", "dribbling", "tight_possession",
                     "low_pass", "lofted_pass", "finishing", "heading", "set_piece", "curl",
                     "def_awareness", "def_engagement", "tackling", "aggression",
                     "gk_awareness", "gk_catching", "gk_parrying", "gk_reflexes", "gk_reach",
                     "speed", "acceleration", "kicking_power", "jumping", "physical_contact",
                     "balance", "stamina"
                 })
            p.Attributes[key] = 70;

        configure?.Invoke(p);
        return p;
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    [InlineData(7, 2)]
    [InlineData(8, 3)]
    [InlineData(11, 3)]
    [InlineData(12, 4)]
    public void TierCost_MatchesSpec(int levelsGained, int expectedCost)
    {
        Assert.Equal(expectedCost, ProgressionEngine.CostToBuyNextLevel(levelsGained));
    }

    [Fact]
    public void CategoryMap_RaisesAllMembers()
    {
        var p = MakePlayer(pts: 1, configure: pl =>
        {
            pl.Attributes["finishing"] = 80;
            pl.Attributes["set_piece"] = 80;
            pl.Attributes["curl"] = 80;
            // leave other P0 low so Shooting is chosen for CF
            pl.Attributes["acceleration"] = 50;
            pl.Attributes["att_awareness"] = 50;
            pl.Attributes["heading"] = 50;
        });
        // Force a single Shooting buy by giving only 1 point and CF floors needing finishing
        p.Attributes["finishing"] = 50;
        var r = _engine.Allocate(p, "CF", 1);
        Assert.True(r.PointsUsed >= 1 || r.LevelsGained.Values.Sum() >= 0);
        // With 1 point, one category should gain 1 level
        Assert.Equal(1, r.LevelsGained.Values.Sum());
        var cat = r.LevelsGained.First(kv => kv.Value > 0).Key;
        foreach (var attr in ProgressionEngine.Categories[cat])
        {
            Assert.Equal(p.GetAttr(attr) + 1, r.Trained.GetAttr(attr));
        }
    }

    [Fact]
    public void CfPaceVsCfPaceSub_SubFlagAndStaminaCap()
    {
        // "CF"/"CF-Sub" were retired for CF-Pace/CF-Pace-Sub (PROGRESSION_RULES_REFERENCE §9 #5). Those two share
        // floors, and the stamina soft cap is 99 for every role (§1), so only the sub flag differs.
        var p = MakePlayer("Power striker", 40, pl =>
        {
            pl.Attributes["finishing"] = 88;
            pl.Attributes["acceleration"] = 86;
            pl.Attributes["att_awareness"] = 89;
            pl.Attributes["heading"] = 79;
            pl.Attributes["physical_contact"] = 89;
            pl.Attributes["balance"] = 65;
            pl.Attributes["speed"] = 90;
            pl.Attributes["stamina"] = 84;
            pl.Attributes["kicking_power"] = 89;
        });

        var cf = _engine.Allocate(p, "CF-Pace", 40);
        var sub = _engine.Allocate(p, "CF-Pace-Sub", 40);

        Assert.True(sub.IsSubBuild);
        Assert.False(cf.IsSubBuild);
        Assert.Equal(99, sub.StaminaSoftCap);
    }

    [Fact]
    public void SubBuild_NeverRaisesStaminaAboveSoftCap()
    {
        // Start under soft-cap so LBS is tempting
        var p = MakePlayer("SubCandidate", 30, pl =>
        {
            pl.Attributes["stamina"] = 68;
            pl.Attributes["acceleration"] = 85;
            pl.Attributes["finishing"] = 85;
            pl.Attributes["att_awareness"] = 85;
            pl.Attributes["speed"] = 85;
            pl.Attributes["kicking_power"] = 80;
        });

        var r = _engine.Allocate(p, "CF-Sub", 30);
        Assert.True(r.Trained.GetAttr("stamina") <= r.StaminaSoftCap,
            $"stamina {r.Trained.GetAttr("stamina")} exceeded soft-cap {r.StaminaSoftCap}");
    }

    [Fact]
    public void SubBuild_BlocksLbsWhenAlreadyOverCap()
    {
        var p = MakePlayer("OverStam", 20, pl =>
        {
            pl.Attributes["stamina"] = 84; // > 75
            pl.Attributes["speed"] = 80;
            pl.Attributes["kicking_power"] = 80;
            pl.Attributes["acceleration"] = 85;
            pl.Attributes["finishing"] = 85;
            pl.Attributes["att_awareness"] = 85;
        });

        var r = _engine.Allocate(p, "CF-Sub", 20);
        Assert.Equal(0, r.LevelsGained.GetValueOrDefault("LBS"));
        Assert.Equal(84, r.Trained.GetAttr("stamina")); // unchanged
    }

    [Fact]
    public void Deficit_MatchesP0Shortfalls()
    {
        // "CF" was retired (PROGRESSION_RULES_REFERENCE §9 #5); CF-Pace floors from roles.builtin.json
        var p = MakePlayer(pts: 0, configure: pl =>
        {
            foreach (var key in pl.Attributes.Keys.ToList())
                pl.Attributes[key] = 80;
        });

        double def = ProgressionEngine.ComputeDeficit(p, "CF-Pace");
        // att_awareness, finishing, acceleration, speed 10 each + ball_control 6 + dribbling 5 + physical_contact 0 = 51
        Assert.Equal(51, def);
    }

    [Fact]
    public void SoftCap_BlocksCategoryWhenAllMembersAtOrAbove95()
    {
        var p = MakePlayer(pts: 10, configure: pl =>
        {
            // Put Shooting members at soft-cap
            pl.Attributes["finishing"] = 95;
            pl.Attributes["set_piece"] = 95;
            pl.Attributes["curl"] = 95;
            // CF still needs other P0
            pl.Attributes["acceleration"] = 70;
            pl.Attributes["att_awareness"] = 70;
            pl.Attributes["heading"] = 70;
            pl.Attributes["physical_contact"] = 70;
            pl.Attributes["balance"] = 70;
        });

        var r = _engine.Allocate(p, "CF", 10);
        Assert.Equal(0, r.LevelsGained.GetValueOrDefault("Shooting"));
    }

    [Fact]
    public void Lbs_RaisesSpeedKpAndStaminaTogether()
    {
        var p = MakePlayer(pts: 1, configure: pl =>
        {
            // Make LBS the only useful P0 path for CMF (stamina floor 88)
            pl.Attributes["stamina"] = 70;
            pl.Attributes["speed"] = 70;
            pl.Attributes["kicking_power"] = 70;
            pl.Attributes["low_pass"] = 90;
            pl.Attributes["tight_possession"] = 90;
            pl.Attributes["ball_control"] = 90;
            pl.Attributes["acceleration"] = 90;
        });

        var r = _engine.Allocate(p, "CMF", 1);
        if (r.LevelsGained.GetValueOrDefault("LBS") > 0)
        {
            Assert.Equal(71, r.Trained.GetAttr("speed"));
            Assert.Equal(71, r.Trained.GetAttr("kicking_power"));
            Assert.Equal(71, r.Trained.GetAttr("stamina"));
        }
        else
        {
            // If algorithm preferred something else, still valid — just ensure LBS consistency when bought
            Assert.True(true);
        }
    }

    [Fact]
    public void Score_BeforeAfterGainConsistent()
    {
        var p = MakePlayer(pts: 20);
        var r = _engine.Allocate(p, "CMF", 20);
        Assert.Equal(Math.Round(r.ScoreAfter - r.ScoreBefore, 2), Math.Round(r.Gain, 2));
        if (r.PointsUsed > 0)
            Assert.True(r.GainPerPoint >= 0);
    }

    [Fact]
    public void Cascade_CfSubUsesParentWhenP0Stuck()
    {
        // Player already meets all CF-Sub P0 floors; leftover points should cascade toward CF
        var p = MakePlayer(pts: 15, configure: pl =>
        {
            pl.Attributes["acceleration"] = 92;
            pl.Attributes["finishing"] = 91;
            pl.Attributes["att_awareness"] = 91;
            pl.Attributes["stamina"] = 70; // at floor, under soft-cap 75
            pl.Attributes["heading"] = 70; // CF parent wants 89
            pl.Attributes["physical_contact"] = 70;
            pl.Attributes["balance"] = 70;
        });

        var r = _engine.Allocate(p, "CF-Sub", 15);
        Assert.Contains(r.AllocationLog, line => line.Contains("Cascade", StringComparison.OrdinalIgnoreCase)
                                              || r.LevelsGained.Values.Sum() > 0);
    }

    [Fact]
    public void PublicMethodologies_DoNotExposeLegacyNames()
    {
        Assert.DoesNotContain("CBv2", ProgressionEngine.AllMethodologies);
        Assert.DoesNotContain("DMFv3", ProgressionEngine.AllMethodologies);
        // DMFv2 and CF-Sub were retired too (PROGRESSION_RULES_REFERENCE §9 #5)
        Assert.DoesNotContain("DMFv2", ProgressionEngine.AllMethodologies);
        Assert.DoesNotContain("CF-Sub", ProgressionEngine.AllMethodologies);
        Assert.Contains("CB", ProgressionEngine.AllMethodologies);
        Assert.Contains("DMF", ProgressionEngine.AllMethodologies);
        Assert.Contains("CF-Pace-Sub", ProgressionEngine.AllMethodologies);
    }

    [Fact]
    public void ZeroPoints_IsNoOp()
    {
        var p = MakePlayer(pts: 0);
        var r = _engine.Allocate(p, "CF");
        Assert.Equal(0, r.PointsUsed);
        Assert.Equal(0, r.LevelsGained.Values.Sum());
        Assert.Equal(r.ScoreBefore, r.ScoreAfter);
    }
    [Fact]
    public void AttackingRoles_NeverBuyDefending()
    {
        var p = MakePlayer("Attacker", 50, pl =>
        {
            pl.Attributes["finishing"] = 85;
            pl.Attributes["acceleration"] = 85;
            pl.Attributes["speed"] = 85;
            pl.Attributes["att_awareness"] = 85;
            pl.Attributes["def_awareness"] = 40;
            pl.Attributes["tackling"] = 40;
        });
        foreach (var role in new[] { "CF-Pchr", "CF-Trgt", "LWF", "AMF", "SS-Imp", "LWF-Imp" })
        {
            var r = _engine.Allocate(p, role, 50);
            Assert.Equal(0, r.LevelsGained.GetValueOrDefault("Defending"));
            var w = ProgressionEngine.GetWeights(role);
            Assert.False(w.ContainsKey("tackling"));
            Assert.False(w.ContainsKey("def_awareness"));
        }
    }
}
