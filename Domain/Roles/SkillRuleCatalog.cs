using System.Collections.Generic;

namespace eFootballProgressionPlanner.Domain.Roles;

/// <summary>
/// Role-gated skill floor-cut rules. A role lists the IDs it accepts in
/// <see cref="RoleDefinition.SkillRules"/>; ProgressionEngine.ComputeSkillCuts applies a rule
/// only when the card owns the skill <b>and</b> the role lists the rule <b>and</b> the role has a
/// floor on the attribute being cut.
/// </summary>
/// <remarks>
/// Rules follow skill effects in Docs/GAME_KNOWLEDGE_VALIDATION.md and Docs/SOURCES_LEDGER.md (eF2027).
/// Animation-only, situational and receiver-only skills give no relief (Sole Control, ball-roll triad,
/// Acrobatic Finishing, Cut Behind &amp; Turn, Acceleration Burst, Blitz Curler, Visionary Pass,
/// Phenomenal Pass, Interception, Man Marking, Aerial Superiority, Fighting Spirit, Rising Shot,
/// Bullet Header, Attacking Surge, Gamesmanship, First-time Shot, Weighted Pass, Low Lofted Pass).
/// Ungated rules apply to every role (still only where a floor exists): Pinpoint Crossing
/// (−4, min 80, except crossing roles), Through Passing, Outside Curler, Edged Crossing, Willpower.
/// Super-Sub (sub roles) lowers every floor except stamina by 1 (its flat +1).
/// </remarks>
public static class SkillRuleCatalog
{
    public const string PinpointCrossingCross = "PinpointCrossingCross";
    public const string OneTouchPass = "OneTouchPass";
    public const string Blocker = "Blocker";
    public const string LongRangeShooting = "LongRangeShooting";
    public const string LowScreamer = "LowScreamer";
    public const string TrackBack = "TrackBack";
    public const string PhenomenalFinishing = "PhenomenalFinishing";
    public const string AerialFort = "AerialFort";
    public const string LongReachTackle = "LongReachTackle";
    public const string DippingKnuckleShot = "DippingKnuckleShot";
    public const string AcrobaticClearance = "AcrobaticClearance";
    public const string MomentumDribbling = "MomentumDribbling";
    public const string GameChangingPass = "GameChangingPass";
    public const string Fortress = "Fortress";

    /// <summary>Rule ID → human description (for the role editor and validation).</summary>
    public static IReadOnlyDictionary<string, string> Descriptions { get; } = new Dictionary<string, string>
    {
        [PinpointCrossingCross] = "Crossing role: Pinpoint Crossing gives NO lofted_pass relief here (Lofted 90 is the value that makes Pinpoint crosses 99). Unticked roles get −4, min 80.",
        [OneTouchPass] = "One-Touch Pass: tight_possession −2, min 82",
        [Blocker] = "Blocker: aggression −3, min 85",
        [LongRangeShooting] = "Long-Range Shooting / Long Range Curler: finishing pulled to ≤85 (at least −3), min 75",
        [LowScreamer] = "Low Screamer: kicking_power −4, min 78",
        [TrackBack] = "Track Back: def_engagement −5, min 50",
        [PhenomenalFinishing] = "Phenomenal Finishing: finishing pulled to ≤85 (at least −3), min 83",
        [AerialFort] = "Aerial Fort: heading −3 (min 80), def_awareness −3 (min 85)",
        [LongReachTackle] = "Long-reach Tackle: tackling −3, min 78",
        [DippingKnuckleShot] = "Dipping Shot / Knuckle Shot: kicking_power −4, min 80",
        [AcrobaticClearance] = "Acrobatic Clearance: balance −3, min 75",
        [MomentumDribbling] = "Momentum Dribbling: dribbling −4 (min 82), speed −3 (min 85)",
        [GameChangingPass] = "Game-changing Pass: low_pass −6, lofted_pass −6 (min 82)",
        [Fortress] = "Fortress: def_awareness −4, tackling −4 (min 88)",
    };

    public static bool IsKnown(string id) => Descriptions.ContainsKey(id);

    /// <summary>
    /// Rule IDs removed after game-knowledge reviews. Saved user role files may still list them;
    /// validation accepts them and the engine ignores them (no rule reads them any more).
    /// </summary>
    public static IReadOnlySet<string> Retired { get; } = new HashSet<string>(System.StringComparer.Ordinal)
    {
        // 2026-11-06 (GAME_KNOWLEDGE_VALIDATION §7)
        "SoleControl", "SpecialDoubleTouch", "Interception", "AcrobaticFinishing", "BulletHeader",
        "RisingShot", "BlitzCurler", "AccelerationBurst", "ManMarking",
        // 2026-11-06 (SOURCES_LEDGER, eF2027 skill effects)
        "AerialSuperiority", "FirstTimeShotBallControl", "FirstTimeShotFinishing", "Gamesmanship", "PlaymakerPass",
    };

    /// <summary>
    /// Attributes each role-gated rule cuts, with the minimum it can't go below
    /// (mirrors ProgressionEngine.ComputeSkillCuts; used by <see cref="RoleLint"/>).
    /// PinpointCrossingCross means "no cut", so it has no targets.
    /// </summary>
    public static IReadOnlyDictionary<string, (string Attr, int Min)[]> Targets { get; } =
        new Dictionary<string, (string, int)[]>
        {
            [PinpointCrossingCross] = System.Array.Empty<(string, int)>(),
            [OneTouchPass] = new[] { ("tight_possession", 82) },
            [Blocker] = new[] { ("aggression", 85) },
            [LongRangeShooting] = new[] { ("finishing", 75) },
            [LowScreamer] = new[] { ("kicking_power", 78) },
            [TrackBack] = new[] { ("def_engagement", 50) },
            [PhenomenalFinishing] = new[] { ("finishing", 83) },
            [AerialFort] = new[] { ("heading", 80), ("def_awareness", 85) },
            [LongReachTackle] = new[] { ("tackling", 78) },
            [DippingKnuckleShot] = new[] { ("kicking_power", 80) },
            [AcrobaticClearance] = new[] { ("balance", 75) },
            [MomentumDribbling] = new[] { ("dribbling", 82), ("speed", 85) },
            [GameChangingPass] = new[] { ("low_pass", 82), ("lofted_pass", 82) },
            [Fortress] = new[] { ("def_awareness", 88), ("tackling", 88) },
        };

    /// <summary>Ungated rules (apply to every role with the floor): skill label → (attribute, minimum).</summary>
    public static IReadOnlyList<(string Skill, string Attr, int Min)> UngatedTargets { get; } = new[]
    {
        ("Pinpoint Crossing", "lofted_pass", 80),
        ("Through Passing", "low_pass", 80),
        ("Outside Curler", "curl", 78),
        ("Edged Crossing", "lofted_pass", 80),
        ("Edged Crossing", "curl", 78),
        ("Willpower", "finishing", 80),
    };

}
