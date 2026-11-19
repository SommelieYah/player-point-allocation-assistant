using System.Linq;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using Xunit;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// SoftCap 95: profile and residual stop at 95; polish may continue up to HardCap 99.
/// freed points close other floors, then residual prefers physical_contact.
/// </summary>
/// <remarks>
/// Mutates the static ProgressionEngine.ManagerBoost, so it runs in the non-parallel
/// "EngineGlobals" collection and restores the previous value after each test —
/// otherwise other tests' results depend on run order.
/// </remarks>
[Collection("EngineGlobals")]
public class SoftCap95Tests : System.IDisposable
{
    readonly int _prevBoost;

    public SoftCap95Tests()
    {
        _prevBoost = ProgressionEngine.ManagerBoost;
        // Isolate: SoftCap 95 semantics assume no manager boost
        ProgressionEngine.ManagerBoost = 0;
    }

    public void Dispose() => ProgressionEngine.ManagerBoost = _prevBoost;

    [Fact]
    public void SoftCap_Is_95_WithoutManagerBoost()
    {
        ProgressionEngine.ManagerBoost = 0;
        Assert.Equal(95, ProgressionEngine.SoftCap);
        ProgressionEngine.ManagerBoost = 3;
        Assert.Equal(92, ProgressionEngine.SoftCap); // 95 − 3
        ProgressionEngine.ManagerBoost = 0;
    }

    [Fact]
    public void EffectiveToTrained_RespectsBoostThreshold()
    {
        ProgressionEngine.ManagerBoost = 3;
        Assert.Equal(80, ProgressionEngine.EffectiveToTrained(80));
        Assert.Equal(83, ProgressionEngine.EffectiveToTrained(85)); // cannot land 83–85 effective
        Assert.Equal(87, ProgressionEngine.EffectiveToTrained(90));
        Assert.Equal(93, ProgressionEngine.EffectiveToTrained(96));
        Assert.Equal(90, ProgressionEngine.TrainedToEffective(87));
        ProgressionEngine.ManagerBoost = 0;
    }

    [Fact]
    public void Allocate_DoesNotPush_Attrs_Past_HardCap()
    {
        ProgressionEngine.ManagerBoost = 0;
        var engine = new ProgressionEngine();
        var p = new Player
        {
            Name = "Sane",
            PlayerId = "sane",
            Position = "LWF",
            ProgressionPoints = 60,
            Height = 183
        };
        foreach (var a in new[]
                 {
                     "ball_control", "dribbling", "tight_possession", "acceleration", "speed",
                     "finishing", "att_awareness", "balance", "stamina", "kicking_power", "curl"
                 })
            p.SetAttr(a, 88);
        p.SetAttr("ball_control", 92);
        p.SetAttr("dribbling", 93);
        p.SetAttr("tight_possession", 86);

        var r = engine.Allocate(p, "LWF-Cut");
        foreach (var kv in r.Trained.Attributes)
        {
            if (kv.Key == "stamina") continue;
            // Profile and residual stop at SoftCap; polish may continue to HardCap (PROGRESSION_RULES_REFERENCE §10)
            Assert.True(kv.Value <= ProgressionEngine.HardCap,
                $"{kv.Key}={kv.Value} exceeded HardCap {ProgressionEngine.HardCap}");
        }
    }

    [Fact]
    public void ResidualPrefer_LeadsWith_PhysicalContact_ForOutfield()
    {
        // CB leads with Jump since the Long Ball Counter deep-block tuning (2026-11-07); PC follows
        var attrs = ProgressionEngine.GetResidualPreferAttrs("CB");
        Assert.Equal("jumping", attrs[0]);
        Assert.Equal("physical_contact", attrs[1]);
        attrs = ProgressionEngine.GetResidualPreferAttrs("LWF-Cut");
        Assert.Equal("physical_contact", attrs[0]);
    }
}
