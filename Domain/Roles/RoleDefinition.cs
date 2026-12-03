using System.Collections.Generic;
using System.Text.Json.Serialization;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Domain.Roles;

/// <summary>
/// Data definition of one methodology (role). Built-ins ship in Data/roles.builtin.json
/// and are served by <see cref="RoleRegistry"/>; ProgressionEngine reads role data from here.
/// </summary>
/// <remarks>
/// Not yet covered (still name-gated in ProgressionEngine): skill/body floor-cut gates,
/// body-fit bonus, playstyle multipliers. See Docs/PROGRESSION_RULES_REFERENCE.md §11.
/// </remarks>
public sealed class RoleDefinition
{
    /// <summary>Methodology key shown in UI/exports, e.g. "CF-Drib-Sub".</summary>
    public string Name { get; init; } = "";

    /// <summary>
    /// One plain-English line saying what the role is for, shown when hovering the role in the main
    /// window. No effect on the engine.
    /// </summary>
    public string Summary { get; init; } = "";

    /// <summary>Design rationale (shown to users; no effect on the engine).</summary>
    public string Notes { get; init; } = "";

    /// <summary>CSV affinity column (N/T) used for this role, e.g. "CF".</summary>
    public string Position { get; init; } = "";

    /// <summary>Defence / Mid / Attack / Gk. Attack roles never buy Defending.</summary>
    public ProgressionEngine.RoleFamily Family { get; init; }

    /// <summary>Impact-sub build: Super-Sub lowers every floor by 3.</summary>
    public bool IsSub { get; init; }

    /// <summary>
    /// For sub roles: the starter role this is the bench variant of (e.g. "CF-Drib" for "CF-Drib-Sub").
    /// Squad building should use this instead of appending "-Sub" to names.
    /// </summary>
    public string? SubOf { get; init; }

    /// <summary>Included in "Build all shortlists".</summary>
    public bool InShortlist { get; init; } = true;

    /// <summary>
    /// A second position the card must also be able to play (Natural or Trainable there as well as at
    /// <see cref="Position"/>), e.g. CB for a DMF who drops into the back line, or CMF for an AMF who
    /// drops deeper. Null = only <see cref="Position"/>.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AlsoPlaysAt { get; init; }

    /// <summary>
    /// Old form of <see cref="AlsoPlaysAt"/> (before 30 Nov 2026): true meant "usable at both CB and DMF".
    /// Still read from older role files; never written.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RequiresDualCbDmfAffinity { get; init; }

    /// <summary>The second position the card must also play, from <see cref="AlsoPlaysAt"/> or the old CB+DMF flag.</summary>
    [JsonIgnore]
    public string? SecondPosition =>
        !string.IsNullOrEmpty(AlsoPlaysAt) && AlsoPlaysAt != Position ? AlsoPlaysAt
        : RequiresDualCbDmfAffinity ? (Position == "CB" ? "DMF" : "CB")
        : null;

    /// <summary>S / A / B priority floors (in-match targets). Order is preserved and matters for weights.</summary>
    public RoleBands Floors { get; init; } = new();

    public string[] RequiredSkills { get; init; } = System.Array.Empty<string>();

    /// <summary>
    /// Role-gated skill floor-cut rules this role accepts (IDs from <see cref="SkillRuleCatalog"/>).
    /// Ungated rules apply to every role and are not listed.
    /// </summary>
    public string[] SkillRules { get; init; } = System.Array.Empty<string>();

    /// <summary>
    /// Name of the body cut profile (Data/body_profiles.builtin.json or a user profile) whose rules lower
    /// floors for cards with the right physique; also drives the First 23 justification body notes.
    /// </summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(CutProfileNameConverter))]
    public string BodyCutProfile { get; init; } = BodyProfileRegistry.NoneName;

    /// <summary>Name of the body fit profile used for the First 23 Fit body bonus.</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(FitProfileNameConverter))]
    public string BodyFitProfile { get; init; } = BodyProfileRegistry.NoneName;

    /// <summary>
    /// Player playing styles this role prefers (matched against the card's primary or defensive style,
    /// e.g. "Defensive Full-back"). A match adds a First 23 Fit bonus.
    /// </summary>
    public string[] PreferredPlaystyles { get; init; } = System.Array.Empty<string>();

    /// <summary>
    /// Wide role that wants an inverted card (right-footed on the left, left-footed on the right),
    /// e.g. cut-inside shooters curling across goal. A card on its natural side has weak-foot points
    /// taken off its scored Finishing and Curl (<c>ProgressionEngine.WeakFootPenalty</c>).
    /// </summary>
    public bool PreferInvertedFoot { get; init; }

    /// <summary>
    /// First-touch role: the card's weak-foot first touch counts in the score. Ball Control loses weak-foot
    /// points on every weak-foot touch (<c>ProgressionEngine.WeakFootTouchPenalty</c>), so a card that traps
    /// badly on one side ranks lower. Scoring only.
    /// </summary>
    public bool ScoreWeakFootTouch { get; init; }

    /// <summary>
    /// Passing role: the card's weak-foot passing counts in the score. Low Pass loses weak-foot points on
    /// every weak-foot pass (<c>ProgressionEngine.WeakFootPassPenalty</c>), so a two-footed passer ranks
    /// higher. Scoring only.
    /// </summary>
    public bool ScoreWeakFootPass { get; init; }

    /// <summary>
    /// Scored, not trained: attributes that count in the score at the A-band weight, point for point
    /// (no target, no shortfall penalty), but that the planner never buys a category for. For stats a
    /// card mostly brings with it, e.g. Physical Contact on a dribbler: training it through Aerial costs
    /// many points for little, but a card that already has it should rank higher. An attribute that is
    /// also an S/A/B floor counts at that band instead. Scoring only.
    /// </summary>
    public string[] RatedStats { get; init; } = System.Array.Empty<string>();

    /// <summary>Skills flagged "Missing Core Skill" in the allocation diagnostics.</summary>
    public string[] CoreSkills { get; init; } = System.Array.Empty<string>();

    /// <summary>Diagnostics notice when the card lacks Slide/Sliding Tackle.</summary>
    public bool WarnWithoutSlideTackle { get; init; }

    HashSet<string>? _skillRuleSet;

    /// <summary>True when this role accepts the given role-gated skill rule.</summary>
    public bool HasSkillRule(string ruleId) =>
        (_skillRuleSet ??= new HashSet<string>(SkillRules, System.StringComparer.Ordinal)).Contains(ruleId);

    /// <summary>Squad line from <see cref="Position"/>: GK / DEF / MID / ATT.</summary>
    [JsonIgnore]
    public string Line => LineOf(Position);

    /// <summary>Pitch side from <see cref="Position"/>: L / R / C.</summary>
    [JsonIgnore]
    public string Side => Position switch
    {
        "LB" or "LMF" or "LWF" => "L",
        "RB" or "RMF" or "RWF" => "R",
        _ => "C"
    };

    /// <summary>Squad line for an affinity position (GK / DEF / MID / ATT).</summary>
    public static string LineOf(string? position) => position switch
    {
        "GK" => "GK",
        "CB" or "LB" or "RB" or "DMF" => "DEF",
        "CMF" or "AMF" or "LMF" or "RMF" => "MID",
        "SS" or "LWF" or "RWF" or "CF" => "ATT",
        _ => "MID"
    };

    /// <summary>
    /// Optional ordered forced attribute targets (in-match), trained before normal planning.
    /// Null/empty = normal planning (all built-in roles ship with none).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ForcedTarget[]? ForcedTargets { get; init; }

    /// <summary>Spare-point sinks for residual polish; also get the 7% residual score weight.</summary>
    public string[] ResidualSinks { get; init; } = System.Array.Empty<string>();

    /// <summary>Display stage targets (log/UI only; stages are strict floor closure).</summary>
    public BandTriple StageTargets { get; init; } = new();

    /// <summary>Weights of S/A/B completion in the completion term and Fit.</summary>
    public BandTriple CompletionWeights { get; init; } = new();

    public AbPair AbWeights { get; init; } = new();

    [JsonIgnore]
    public bool IsAttacking => Family == ProgressionEngine.RoleFamily.Attack;

    /// <summary>GK roles buy only GK categories and keep GK attributes in their weights.</summary>
    [JsonIgnore]
    public bool IsGoalkeeper => Family == ProgressionEngine.RoleFamily.Gk;
}

public sealed class RoleBands
{
    public Dictionary<string, int> S { get; init; } = new();
    public Dictionary<string, int> A { get; init; } = new();
    public Dictionary<string, int> B { get; init; } = new();

    public Dictionary<string, int>? ForBand(string band) => band switch
    {
        "S" => S,
        "A" => A,
        "B" => B,
        _ => null
    };
}

public sealed class BandTriple
{
    public double S { get; init; }
    public double A { get; init; }
    public double B { get; init; }
}

public sealed class AbPair
{
    public double A { get; init; }
    public double B { get; init; }
}
