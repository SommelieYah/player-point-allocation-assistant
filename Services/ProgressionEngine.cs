using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;

namespace eFootballProgressionPlanner.Services;

/// <summary>Which After/AllSk scoring formula the engine uses (see ProgressionEngine.Scoring).</summary>
public enum ScoringModel
{
    /// <summary>Band budgets + band curves with a step at each floor (shipped behaviour).</summary>
    Legacy,
    /// <summary>Prototype: per-attribute tier weights + the game's 60/90 curve, smooth under-floor penalty.</summary>
    Curve,
}

/// <summary>
/// Core progression engine implementing exact category → attribute map,
/// tier costs, P0 floors, cascade, and soft-caps from the greenfield spec.
/// </summary>
public class ProgressionEngine
{
    /// <summary>
    /// Percent format for log text: "90%" on every machine. The default "P0" follows the
    /// PC's locale ("90%" in en-GB, "90 %" elsewhere), which changed log text between machines.
    /// </summary>
    static readonly NumberFormatInfo PctFormat = new()
    {
        PercentPositivePattern = 1, // n%
        PercentNegativePattern = 1, // -n%
    };

    static string Pct(double v) => v.ToString("P0", PctFormat);

    /// <summary>Base soft spend ceiling without manager boost (effective in-match ~95).</summary>
    public const int SoftCapBase = 95;
    /// <summary>Base hard game max without manager boost.</summary>
    public const int HardCapBase = 99;

    /// <summary>
    /// Manager boost: +N on every attribute that has reached <see cref="BoostThreshold"/> (fixed 83).
    /// Default 3 → trained 83 displays 86 in-match. 0 disables.
    /// </summary>
    public static int ManagerBoost { get; set; } = 3;

    /// <summary>
    /// Scoring model. <see cref="ScoringModel.Legacy"/>: band budgets (S 55 / A 30 / B 12 split per band)
    /// and band curves with a step at each floor. <see cref="ScoringModel.Curve"/> (prototype): fixed
    /// per-attribute tier weights and the game's 60/90 value curve with a smooth under-floor penalty
    /// (Docs/SOURCES_LEDGER.md S1). Global like <see cref="ManagerBoost"/>.
    /// </summary>
    public static ScoringModel Scoring { get; set; } = ScoringModel.Curve;

    /// <summary>Fixed threshold where manager boost begins (Konami rule).</summary>
    public const int BoostThreshold = 83;

    /// <summary>Trained soft spend ceiling (SoftCapBase − ManagerBoost when boost &gt; 0).</summary>
    public static int SoftCap =>
        ManagerBoost > 0 ? Math.Max(BoostThreshold, SoftCapBase - ManagerBoost) : SoftCapBase;

    /// <summary>Trained hard max (HardCapBase − ManagerBoost when boost &gt; 0).</summary>
    public static int HardCap =>
        ManagerBoost > 0 ? Math.Max(BoostThreshold, HardCapBase - ManagerBoost) : HardCapBase;

    /// <summary>Convert in-match (effective) target → minimum trained level under current ManagerBoost.</summary>
    public static int EffectiveToTrained(int effectiveTarget)
    {
        int t = Math.Clamp(effectiveTarget, 1, 99);
        int b = ManagerBoost;
        if (b <= 0) return t;
        if (t < BoostThreshold) return t;
        // Effective 83..82+b cannot be hit exactly — cheapest is trained 83 → effective 83+b
        if (t < BoostThreshold + b)
            return BoostThreshold;
        return Math.Clamp(Math.Max(BoostThreshold, t - b), 1, 99);
    }

    /// <summary>Trained card value → in-match value with current ManagerBoost.</summary>
    public static int TrainedToEffective(int trained)
    {
        int v = Math.Clamp(trained, 1, 99);
        if (ManagerBoost <= 0) return v;
        if (v >= BoostThreshold) return Math.Min(99, v + ManagerBoost);
        return v;
    }

    /// <summary>
    /// In-match value of an attribute: manager boost applies to the trained value (≥ 83) and is capped
    /// at 99; card boosters are then added on top, unscaled (Docs/SOURCES_LEDGER.md S11), so 99 + a
    /// booster can read 100.
    /// </summary>
    public static int InMatchValue(Player? player, string attr, int trained) =>
        TrainedToEffective(trained) + BoosterService.BonusFor(player, attr);

    /// <summary>
    /// Trained level needed for an in-match <paramref name="effectiveTarget"/> on this player:
    /// card boosters cover part of it, the manager boost the rest (see <see cref="InMatchValue"/>).
    /// </summary>
    public static int TrainedTargetFor(Player? player, string attr, int effectiveTarget)
    {
        int bonus = BoosterService.BonusFor(player, attr);
        if (bonus <= 0) return EffectiveToTrained(effectiveTarget);
        return EffectiveToTrained(Math.Max(1, effectiveTarget - bonus));
    }

    /// <summary>Effective (body/skill) floors converted to trained targets for allocation (manager boost, card boosters).</summary>
    public static Dictionary<string, int> GetAllocationFloors(Player player, string methodology)
    {
        var floors = new Dictionary<string, int>(GetEffectiveP0Floors(player, methodology));
        bool boosters = player?.Boosters is { Count: > 0 };
        if (ManagerBoost <= 0 && !boosters) return floors;
        foreach (var key in floors.Keys.ToList())
            floors[key] = TrainedTargetFor(player, key, floors[key]);
        return floors;
    }

    // Display / export order (always show these, even at 0 levels)
    public static readonly string[] CategoryDisplayOrder =
    {
        "Shooting", "Passing", "Dribbling", "Dexterity", "LBS",
        "Aerial", "Defending", "GK1", "GK2", "GK3"
    };

    // Category → member attributes
    public static readonly Dictionary<string, string[]> Categories = new()
    {
        ["Shooting"] = new[] { "finishing", "set_piece", "curl" },
        ["Passing"] = new[] { "low_pass", "lofted_pass" },
        ["Dribbling"] = new[] { "ball_control", "dribbling", "tight_possession" },
        ["Dexterity"] = new[] { "acceleration", "balance", "att_awareness" },
        ["LBS"] = new[] { "speed", "kicking_power", "stamina" },
        ["Aerial"] = new[] { "heading", "physical_contact", "jumping" },
        ["Defending"] = new[] { "tackling", "aggression", "def_awareness", "def_engagement" },
        ["GK1"] = new[] { "gk_awareness", "jumping" },
        ["GK2"] = new[] { "gk_parrying", "gk_reach" },
        ["GK3"] = new[] { "gk_catching", "gk_reflexes" },
    };

    /// <summary>
    /// Threshold-matrix methodologies in display order (sides always separate).
    /// Data: <see cref="RoleRegistry"/> (Data/roles.builtin.json). Cached array — do not mutate.
    /// </summary>
    public static string[] AllMethodologies => RoleRegistry.AllNames;

    /// <summary>
    /// First-23 squad slots: role → seats. Unique player per card; multi-role conflicts
    /// resolved by largest replacement gap (score − next best available).
    /// </summary>
    public static readonly (string Role, int Count)[] First23Slots =
    {
        ("GK", 1),
        ("GK-Sub", 1),
        ("CB", 2),
        ("CB-Sub", 1),
        ("LB-Def", 1),
        ("LB-Def-Sub", 1),
        ("RB-Def", 1),
        ("RB-Def-Sub", 1),
        // DMF-Def-Sub first among DMF seats (CB+DMF Natural hybrid pivot)
        ("DMF-Def-Sub", 1),
        ("DMF-Def", 1),
        ("DMF-Launch", 1),
        ("CMF-Sub", 1),
        ("AMF", 1),
        ("AMF-Sub", 1),
        ("LWF-Cut", 1),
        ("LWF-Cut-Sub", 1),
        ("RWF-Cut", 1),
        ("RWF-Cut-Sub", 1),
        ("LWF-Cross-Sub", 1),
        ("CF-Pace", 1),
        ("CF-Pace-Sub", 1),
        ("CF-Trgt-Sub", 1),
    };

    /// <summary>
    /// Build-all shortlist roles (defensive FB only; no plain DMF / offensive FB).
    /// Data: <see cref="RoleRegistry"/> (InShortlist). Cached array — do not mutate.
    /// </summary>
    public static string[] ShortlistMethodologies => RoleRegistry.ShortlistNames;

    public static bool IsSubMethodology(string m) =>
        RoleRegistry.TryGet(m, out var role)
            ? role.IsSub
            : m.EndsWith("-Sub", StringComparison.Ordinal);

    /// <summary>Stamina is Priority C / skip — never soft-cap block Speed/KP via LBS.</summary>
    public static int GetStaminaSoftCap(string methodology) => 99;

    /// <summary>True if CSV affinity for a position key is Natural or Trainable.</summary>
    public static bool HasUsableAffinity(Player player, string positionKey)
    {
        if (player?.Affinities == null || string.IsNullOrEmpty(positionKey)) return false;
        if (!player.Affinities.TryGetValue(positionKey, out var aff) || string.IsNullOrWhiteSpace(aff))
            return false;
        aff = aff.Trim().ToUpperInvariant();
        return aff is "N" or "T";
    }

    /// <summary>
    /// The role needs the card at a second position too (its "also usable at" position, e.g. CB for
    /// DMF-Pivot), so it can be registered in either position in-match. See <see cref="RolePositions"/>.
    /// </summary>
    public static bool RequiresSecondPosition(string methodology) =>
        RoleRegistry.TryGet(methodology, out var role) && role.SecondPosition != null;

    /// <summary>
    /// The positions a card must be able to play for this role, in pitch order: the role's position, plus
    /// its "also usable at" position when it has one (e.g. CB and DMF for DMF-Pivot).
    /// </summary>
    public static string[] RolePositions(string methodology)
    {
        if (!RoleRegistry.TryGet(methodology, out var role)) return new[] { methodology };
        var second = role.SecondPosition;
        if (second == null) return new[] { role.Position };
        return new[] { role.Position, second }
            .OrderBy(p => Array.IndexOf(RoleRegistry.KnownPositions, p))
            .ToArray();
    }

    /// <summary>The card can play every position the role needs (Natural or Trainable at each).</summary>
    public static bool MeetsRolePositions(Player player, string methodology) =>
        RolePositions(methodology).All(p => HasUsableAffinity(player, p));

    /// <summary>Map methodology → CSV affinity column (N/T).</summary>
    public static string AffinityKey(string methodology) =>
        RoleRegistry.TryGet(methodology, out var role) ? role.Position : methodology;

    /// <summary>Attacking roles: residual pts → ball retention; never prioritise Defending.</summary>
    public static bool IsAttackingMethodology(string m) =>
        RoleRegistry.TryGet(m, out var role) && role.IsAttacking;

    public enum RoleFamily { Defence, Mid, Attack, Gk }

    public static RoleFamily GetRoleFamily(string methodology) =>
        RoleRegistry.TryGet(methodology, out var role) ? role.Family : RoleFamily.Defence;

    /// <summary>GK family: buys only GK categories; GK attributes stay in its weights.</summary>
    public static bool IsGoalkeeperMethodology(string methodology) =>
        GetRoleFamily(methodology) == RoleFamily.Gk;

    /// <summary>Display stage targets (log/UI only). Data: <see cref="RoleRegistry"/>.</summary>
    public static (double S, double A, double B) GetFamilyTargets(string methodology)
    {
        if (RoleRegistry.TryGet(methodology, out var role))
            return (role.StageTargets.S, role.StageTargets.A, role.StageTargets.B);
        return (0.95, 0.80, 0.55);
    }

    public static (double A, double B) GetConcurrentAbWeights(string methodology)
    {
        if (RoleRegistry.TryGet(methodology, out var role))
            return (role.AbWeights.A, role.AbWeights.B);
        return (2.0, 1.0);
    }

    static readonly string[] DefendingAttrs =
        { "tackling", "aggression", "def_awareness", "def_engagement" };


    /// <summary>
    /// P0 floors: attribute → minimum. Combined terms use special keys.
    /// </summary>
    /// <summary>
    /// Priority S + A floors from the threshold matrix (stamina never included).
    /// Used for deficit, scoring targets, and Phase S/A spend.
    /// </summary>
    public static Dictionary<string, int> GetP0Floors(string methodology)
    {
        // S ∪ A ∪ B so body/skill discounts apply to B-only attrs (PC, TP, heading, …)
        var merged = new Dictionary<string, int>();
        foreach (var band in new[] { "S", "A", "B" })
        {
            foreach (var (k, v) in GetPriorityFloors(methodology, band))
            {
                if (!merged.ContainsKey(k) || v > merged[k])
                    merged[k] = v;
            }
        }
        return merged;
    }

    /// <summary>
    /// Priority band floors: S (core), A (key), B (secondary) as in-match targets. Never includes stamina.
    /// Data: Data/roles.builtin.json via <see cref="RoleRegistry"/> (design notes per role live there).
    /// Returns a fresh copy; empty for unknown roles or bands.
    /// </summary>
    public static Dictionary<string, int> GetPriorityFloors(string methodology, string band)
    {
        if (RoleRegistry.TryGet(methodology, out var role) && role.Floors.ForBand(band) is { } floors)
            return new Dictionary<string, int>(floors);
        return new Dictionary<string, int>();
    }

    /// <summary>Required skills for the role (owned vs missing UI colours). Data: <see cref="RoleRegistry"/>.</summary>
    public static string[] GetRequiredSkills(string methodology) =>
        RoleRegistry.TryGet(methodology, out var role)
            ? (string[])role.RequiredSkills.Clone()
            : Array.Empty<string>();

    /// <summary>Per-attribute floor cut candidate (body or skill). Phase A: max(body, skill) wins.</summary>
    public readonly struct FloorCut
    {
        public int Cut { get; init; }
        public int MinFloor { get; init; }
        public string Source { get; init; }
        public string Reason { get; init; }
        public FloorCut(int cut, int minFloor, string source, string reason)
        {
            Cut = cut;
            MinFloor = minFloor;
            Source = source;
            Reason = reason;
        }
    }

    public static Dictionary<string, int> GetEffectiveP0Floors(Player player, string methodology)
    {
        var floors = new Dictionary<string, int>(GetP0Floors(methodology));
        if (floors.Count == 0) return floors;

        // 1) Super-Sub (sub roles): +1 to 25 stats (all but stamina) from the second half (eF2027 code
        //    reads, Docs/SOURCES_LEDGER.md K1), so every floor drops by 1.
        if (IsSubMethodology(methodology) && HasSkill(player, "Super-Sub"))
            ApplySuperSub(floors);

        // 2) Body + skill cuts; per attr take larger cut only (no double-dip)
        var bodyCuts = ComputeBodyMetricCuts(player, methodology, floors);
        var skillCuts = ComputeSkillCuts(player, methodology, floors);
        foreach (var attr in floors.Keys.ToList())
        {
            bodyCuts.TryGetValue(attr, out var body);
            skillCuts.TryGetValue(attr, out var skill);
            int bCut = body.Cut;
            int sCut = skill.Cut;
            if (bCut <= 0 && sCut <= 0) continue;

            FloorCut win;
            if (bCut > sCut) win = body;
            else if (sCut > bCut) win = skill;
            else
            {
                // equal cut: prefer higher min floor (tighter clamp) then body
                win = body.MinFloor >= skill.MinFloor ? body : skill;
            }

            int before = floors[attr];
            floors[attr] = Math.Max(win.MinFloor, before - win.Cut);
        }

        return floors;
    }

    /// <summary>Super-Sub's flat in-match bonus on every stat except stamina (eF2027: +1 to 25 stats).</summary>
    public const int SuperSubFlat = 1;

    /// <summary>
    /// Lowest base value whose in-match value reaches <paramref name="target"/> after a percentage
    /// stat-boost skill. The game rounds boosted stats UP (e.g. 82 × 1.2 = 98.4 → 99), so the base
    /// only needs value × boost &gt; target − 1. Example: Super-Sub 1.05 → target 90 needs 85, 95 needs 90.
    /// </summary>
    public static int BaseForBoostedTarget(int target, double boost)
    {
        if (target <= 1 || boost <= 1) return target;
        int x = (int)Math.Floor((target - 1) / boost) + 1;
        return Math.Clamp(x, 1, target);
    }

    static void ApplySuperSub(Dictionary<string, int> floors)
    {
        foreach (var attr in floors.Keys.ToList())
        {
            if (string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase)) continue;
            if (floors[attr] > SuperSubFlat)
                floors[attr] -= SuperSubFlat;
        }
    }

    /// <summary>
    /// Skill-only floor cuts. Role-gated rules apply only when the role lists the rule ID in
    /// <see cref="RoleDefinition.SkillRules"/> (see <see cref="SkillRuleCatalog"/>); ungated rules
    /// apply to every role. Any cut needs an existing floor on that attribute.
    /// </summary>
    public static Dictionary<string, FloorCut> ComputeSkillCuts(
        Player player, string? methodology, IReadOnlyDictionary<string, int> floors)
    {
        var cuts = new Dictionary<string, FloorCut>(StringComparer.OrdinalIgnoreCase);
        if (player == null || floors == null || floors.Count == 0) return cuts;
        string m = methodology ?? "";
        var role = RoleRegistry.Get(m);

        bool Rule(string id) => role != null && role.HasSkillRule(id);

        void Add(string attr, int cut, int minFloor, string reason)
        {
            if (!floors.ContainsKey(attr) || cut <= 0) return;
            if (cuts.TryGetValue(attr, out var prev) && prev.Cut >= cut) return;
            cuts[attr] = new FloorCut(cut, minFloor, "skill", reason);
        }

        // --- Pinpoint Crossing (+10% passing on crosses). Crossing roles: NO relief — their Lofted 90
        //     target is the value that makes Pinpoint crosses 99 (tested). Others: −4, min 80. ---
        if (HasSkill(player, "Pinpoint Crossing") && floors.ContainsKey("lofted_pass")
            && !Rule(SkillRuleCatalog.PinpointCrossingCross))
            Add("lofted_pass", 4, 80, "Pinpoint Crossing −4, min 80");

        // Through Passing: no relief in any role (SOURCES_LEDGER K12, 2026-11-29). eF2027 gives +5 aim on
        // through balls only; the old "×1.2 → 99" basis is gone. Weighted Pass: backspin kick, no bonus.

        // Outside Curler: no relief (K19): outside-foot motion and kick timing, no Curl stat.

        // Fighting Spirit: no relief (tested: less shot/pass error near opponents; no stamina effect)

        // Aerial Superiority: no relief (eF2027: +5 on its side of the aerial PC comparison; no higher jump).

        // No relief from animation-only skills (tested): Sole Control (no dribbling/first-touch gain),
        // Double Touch + Flip Flap + Sole Control (ball-roll animation), Cut Behind & Turn.

        // --- One-Touch Pass → TP −2 on CMF / DMF-Launch only ---
        if (Rule(SkillRuleCatalog.OneTouchPass) && HasSkill(player, "One-Touch Pass"))
            Add("tight_possession", 2, 82, "One-Touch Pass TP −2 (CMF/DMF-Launch), min 82");

        // --- Blocker → aggression −3 CB / DMF-Def ---
        if (Rule(SkillRuleCatalog.Blocker)
            && HasSkill(player, "Blocker"))
            Add("aggression", 3, 85, "Blocker −3 aggression, min 85");

        // Interception: no relief (tested: reads passing lanes; no tackling/stat effect)

        // First-time Shot: no relief (eF2027: softens fast-ball penalties; no Finishing or BC bonus).

        // --- Long-range Shooting: finishing −3, min 75 (K14, 2026-11-29). eF2027: +5 Finishing on instep
        //     shots from outside the box only; the old ≤85 pull came from the eF2025 "+10%". Long-range
        //     Curler gives ball speed, not Finishing (K28), so it no longer triggers this. ---
        if (Rule(SkillRuleCatalog.LongRangeShooting)
            && (HasSkill(player, "Long-Range Shooting") || HasSkill(player, "Long Range Shooting")))
            Add("finishing", 3, 75, "Long-range Shooting −3, min 75");

        // ========== Phase B2 — secondary mechanical overrides ==========

        // Gamesmanship: no relief (eF2027: wider trip distance on tackles; no stat change).

        // Edged Crossing: lofted cap ≤85 + curl −3 (rare Showtime cross)
        if (HasSkill(player, "Edged Crossing") && floors.ContainsKey("lofted_pass"))
        {
            int cur = floors["lofted_pass"];
            int desired = Math.Min(cur, 85);
            desired = Math.Max(80, desired);
            int cut = Math.Max(0, cur - desired);
            if (cut < 3 && cur > 85) cut = cur - 85;
            if (cut > 0)
                Add("lofted_pass", cut, 80, "Edged Crossing lofted cap ≤85");
            Add("curl", 3, 78, "Edged Crossing curl −3, min 78");
        }

        // Low Screamer: kicking_power −4 (min 78) on shot roles
        if (Rule(SkillRuleCatalog.LowScreamer)
            && HasSkill(player, "Low Screamer"))
            Add("kicking_power", 4, 78, "Low Screamer KP −4, min 78");

        // Phenomenal Pass: no relief (eF2027: +6 passing on awkward-body passes only; no Balance effect).
        // Visionary Pass gives none: it only helps the pass receiver (tested).

        // Track Back: def_engagement −5 on forwards only (press AI override)
        if (Rule(SkillRuleCatalog.TrackBack) && HasSkill(player, "Track Back"))
            Add("def_engagement", 5, 50, "Track Back DE −5 (forward press AI), min 50");

        // Willpower: +1 Finishing and Kicking Power per footed shot, up to +8 (tested) → finishing −3, min 80.
        // Attacking Surge: no relief (no tested effect).
        if (HasSkill(player, "Willpower"))
            Add("finishing", 3, 80, "Willpower Finishing −3 (ramps +1/shot up to +8), min 80");

        // ========== Phase B3 — finishing / aerial / tackle radius overrides ==========

        // Phenomenal Finishing: finishing relief (eF2027: +7 aim on awkward shots; amount under review).
        // No Balance effect, so no balance relief.
        if (Rule(SkillRuleCatalog.PhenomenalFinishing) && HasSkill(player, "Phenomenal Finishing"))
        {
            if (floors.ContainsKey("finishing"))
            {
                int cur = floors["finishing"];
                int desired = Math.Min(cur - 3, 85);
                desired = Math.Max(83, desired);
                int cut = Math.Max(3, cur - desired);
                Add("finishing", cut, 83, "Phenomenal Finishing finish cap ≤85, min 83");
            }
        }

        // Acrobatic Finishing: no relief (animation only).
        // Bullet Header: no relief — Heading 89 unlocks the arching-header animation (tested);
        // the skill's error reduction under pressure comes on top of that.

        // Aerial Fort: no relief (K8, 2026-11-29). eF2027: +4 Physical Contact and +4 Jump on high balls in
        // his own box; the old Heading/DA cut targeted attributes the skill doesn't touch.

        // Long-reach Tackle: tackling −3 (max with Interception/body)
        if (Rule(SkillRuleCatalog.LongReachTackle) && HasSkill(player, "Long-reach Tackle"))
            Add("tackling", 3, 78, "Long-reach Tackle −3, min 78");

        // Dipping Shot / Knuckle Shot: KP −4
        if (Rule(SkillRuleCatalog.DippingKnuckleShot)
            && (HasSkill(player, "Dipping Shot") || HasSkill(player, "Knuckle Shot")))
            Add("kicking_power", 4, 80, "Dipping/Knuckle Shot KP −4, min 80");

        // Rising Shot: no relief (tested: it lowers scoring chance — ball often rises over the bar).

        // Low Lofted Pass: no relief (eF2027: flatter trajectory on long lofted passes; no stat change).

        // Acrobatic Clearance: balance for tall CB
        if (Rule(SkillRuleCatalog.AcrobaticClearance) && HasSkill(player, "Acrobatic Clearance"))
            Add("balance", 3, 75, "Acrobatic Clearance Balance −3, min 75");

        // --- Showtime / high-impact skill floors ---

        // Blitz Curler: no relief (tested: changes the curl-shot trajectory only, no stat change).

        // Momentum Dribbling: Dribbling + Speed
        if (HasSkill(player, "Momentum Dribbling") && Rule(SkillRuleCatalog.MomentumDribbling))
        {
            Add("dribbling", 4, 82, "Momentum Dribbling Dribbling −4, min 82");
            Add("speed", 3, 85, "Momentum Dribbling Speed −3, min 85");
        }

        // Game-changing Pass: Low + Lofted
        if (HasSkill(player, "Game-changing Pass") && Rule(SkillRuleCatalog.GameChangingPass))
        {
            Add("low_pass", 6, 82, "Game-changing Pass Low Pass −6, min 82");
            Add("lofted_pass", 6, 82, "Game-changing Pass Lofted −6, min 82");
        }

        // Fortress: softer DA/tackling for anchors
        if (HasSkill(player, "Fortress") && Rule(SkillRuleCatalog.Fortress))
        {
            Add("def_awareness", 4, 88, "Fortress DA toward ≤88, min 88");
            Add("tackling", 4, 88, "Fortress Tackling toward ≤88, min 88");
        }

        // Acceleration Burst: no relief (tested: adds sharp-touch animations driven by dribbling, not acceleration).

        // Man Marking: no relief (tested: AI marking reaction; no stat change).

        return cuts;
    }

    /// <summary>Body-metric cuts only (no mutation). Used for max(body, skill).</summary>
    public static Dictionary<string, FloorCut> ComputeBodyMetricCuts(
        Player player, string? methodology, IReadOnlyDictionary<string, int> floors)
    {
        var cuts = new Dictionary<string, FloorCut>(StringComparer.OrdinalIgnoreCase);
        if (player == null || floors == null || floors.Count == 0) return cuts;

        bool hasBody = player.ArmCoverageRadius > 0 || player.LegCoverageRadius > 0
            || player.JumpingHeight > 0 || player.TorsoCollision > 0
            || player.LegLength > 0;
        if (!hasBody) return cuts;

        // Rules come from the role's body cut profile (Data/body_profiles.builtin.json + user profiles)
        var profile = BodyProfileRegistry.GetCut(RoleRegistry.Get(methodology)?.BodyCutProfile);
        if (profile == null) return cuts;

        foreach (var rule in profile.Cuts)
        {
            if (!floors.ContainsKey(rule.Attribute) || rule.Cut <= 0) continue;
            if (!BodyProfileRegistry.MatchesAll(player, rule.When, rule.Match, HasSkill)) continue;
            if (cuts.TryGetValue(rule.Attribute, out var prev) && prev.Cut >= rule.Cut) continue;
            cuts[rule.Attribute] = new FloorCut(rule.Cut, rule.Min, "body", BodyProfileRegistry.CutReason(player, rule));
        }
        return cuts;
    }


    /// <summary>
    /// Role-aware P0 floor discounts from body dimensions (arm/leg coverage, jumping height, torso collision, CoG).
    /// High physical advantage → lower attribute investment required; points freed for other thresholds.
    /// </summary>
    /// <summary>
    /// First-23 ranking key: weighted P0 profile completion + body-metric fit + light After tie-break.
    /// Higher = better candidate for that role when filling squad gaps.
    /// </summary>
    /// <summary>
    /// Compact justification: P0 attributes at/over floor (trained) + body metrics that scored the body bonus.
    /// Suitable for Overview UI and First 23 CSV export analysis.
    /// </summary>
    public static string BuildFirst23Justification(
        Player original, Player trained, string methodology, ProgressionResult result,
        double fitScore = 0, double gapToNext = 0)
    {
        var parts = new List<string>();
        var floors = GetEffectiveP0Floors(original, methodology);

        void CollectBand(string bandName)
        {
            var bandFloors = GetPriorityFloors(methodology, bandName);
            if (bandFloors.Count == 0) return;
            var hits = new List<string>();
            foreach (var (a, floorBase) in bandFloors)
            {
                if (string.IsNullOrEmpty(a) || a.StartsWith("combined:", StringComparison.Ordinal)) continue;
                int floor = floors.TryGetValue(a, out var ef) ? ef : floorBase;
                if (floor <= 0) continue;
                int v = trained.GetAttr(a);
                if (v >= floor)
                    hits.Add($"{PrettyAttr(a)} {v}≥{floor}");
            }
            if (hits.Count > 0)
                parts.Add($"{bandName}: {string.Join(", ", hits)}");
        }

        CollectBand("S");
        CollectBand("A");

        // Body metrics that actually contributed
        var bodyBits = new List<string>();
        var bodyProfile = RoleRegistry.Get(methodology)?.BodyCutProfile ?? BodyProfileRegistry.NoneName;
        if (bodyProfile == "Goalkeeper")
        {
            if (original.ArmCoverageRadius >= 170)
                bodyBits.Add($"arm coverage {original.ArmCoverageRadius:0.#}");
            if (original.ArmLength >= 9)
                bodyBits.Add($"arm length {original.ArmLength}");
            if (original.Height >= 190)
                bodyBits.Add($"height {original.Height}cm");
        }
        else if (bodyProfile == "CentreBack")
        {
            if (original.JumpingHeight >= 258)
                bodyBits.Add($"jump reach {original.JumpingHeight:0.#}");
            if (original.LegCoverageRadius >= 178)
                bodyBits.Add($"leg coverage {original.LegCoverageRadius:0.#}");
            if (original.TorsoCollision >= 52.5)
                bodyBits.Add($"torso {original.TorsoCollision:0.#}");
        }
        else if (bodyProfile == "DefensiveLine")
        {
            if (original.TorsoCollision >= 52.5)
                bodyBits.Add($"torso {original.TorsoCollision:0.#}");
            if (original.LegCoverageRadius >= 178)
                bodyBits.Add($"leg coverage {original.LegCoverageRadius:0.#}");
        }
        else if (bodyProfile == "TargetForward")
        {
            if (original.TorsoCollision >= 52.5)
                bodyBits.Add($"torso {original.TorsoCollision:0.#}");
            if (original.JumpingHeight >= 265)
                bodyBits.Add($"jump reach {original.JumpingHeight:0.#}");
        }
        else if (BodyProfileRegistry.GetCut(bodyProfile) is { Cuts.Count: > 0 } userCut)
        {
            // User profile: name the body metrics whose cut conditions this card meets
            foreach (var c in userCut.Cuts.SelectMany(r => r.When).Where(c => !c.IsSkill))
            {
                if (BodyProfileRegistry.Matches(original, c, HasSkill))
                {
                    var bit = $"{BodyMetrics.FriendlyName(c.Metric).ToLowerInvariant()} {BodyProfileRegistry.Value(original, c):0.#}";
                    if (!bodyBits.Contains(bit)) bodyBits.Add(bit);
                }
            }
        }
        else if (original.CenterOfGravityIndex >= 2 || (original.LegLength > 0 && original.LegLength <= 5))
        {
            bodyBits.Add($"low CoG (legs {original.LegLength})");
        }

        if (bodyBits.Count > 0)
            parts.Add("Body: " + string.Join(", ", bodyBits));

        double s = result.Breakdown?.ProfileSPct ?? 0;
        double a = result.Breakdown?.ProfileAPct ?? 0;
        double b = result.Breakdown?.ProfileBPct ?? 0;
        int gapS = Math.Max(0, 100 - (int)Math.Round(Math.Clamp(s, 0, 1) * 100.0));
        int gapA = Math.Max(0, 100 - (int)Math.Round(Math.Clamp(a, 0, 1) * 100.0));
        int gapB = Math.Max(0, 100 - (int)Math.Round(Math.Clamp(b, 0, 1) * 100.0));
        int gapSum = gapS + gapA + gapB;
        parts.Insert(0, $"Profile S{Pct(s)}/A{Pct(a)}/B{Pct(b)}");
        parts.Insert(1, $"gaps S−{gapS} A−{gapA} B−{gapB} (Σ−{gapSum})");

        var disc = FormatFloorDiscounts(original, methodology ?? "");
        if (!string.IsNullOrEmpty(disc))
        {
            // Keep justification readable — first 2 discount reasons
            var bits = disc.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries);
            string shortDisc = bits.Length <= 2 ? disc : string.Join("; ", bits.Take(2)) + $" (+{bits.Length - 2} more)";
            parts.Add("Floors: " + shortDisc);
        }

        if (fitScore > 0)
            parts.Add($"Fit {fitScore:0.0}" + (gapToNext > 0.05 ? $" (+{gapToNext:0.0} vs next)" : ""));

        if (parts.Count == 0)
            return "Selected on relative role fit.";
        return string.Join(" · ", parts);
    }

    static string PrettyAttr(string key) => key switch
    {
        "att_awareness" => "Att Aware",
        "def_awareness" => "Def Aware",
        "def_engagement" => "Def Eng",
        "ball_control" => "Ball Ctrl",
        "tight_possession" => "Tight Poss",
        "physical_contact" => "Phys Cont",
        "kicking_power" => "Kick Pwr",
        "lofted_pass" => "Lofted",
        "low_pass" => "Low Pass",
        "gk_awareness" => "GK Aware",
        "gk_reflexes" => "Reflexes",
        "gk_reach" => "Reach",
        "gk_catching" => "Catching",
        "gk_parrying" => "Parrying",
        _ => key.Replace('_', ' ')
    };

        public static double First23RoleFit(
        Player original,
        string methodology,
        ProgressionResult result,
        bool useAllSkillsScore = false)
    {
        return First23RoleFitBreakdown(original, methodology, result, useAllSkillsScore).Total;
    }

    /// <summary>Full FitScore decomposition for exports / why-compare.</summary>
    public readonly record struct FitBreakdown(
        double Profile,
        double Body,
        double AfterTerm,
        double Total,
        double ProfileSPct,
        double ProfileAPct,
        double ProfileBPct,
        double WeightS,
        double WeightA,
        double WeightB,
        double ScoreUsed,
        string BodyReasons);

    public static FitBreakdown First23RoleFitBreakdown(
        Player original,
        string methodology,
        ProgressionResult result,
        bool useAllSkillsScore = false)
    {
        double s = result.Breakdown?.ProfileSPct ?? 0;
        double a = result.Breakdown?.ProfileAPct ?? 0;
        double b = result.Breakdown?.ProfileBPct ?? 0;
        var (wS, wA, wB) = GetProfileCompletionWeights(methodology);
        double wSum = wS + wA + wB;
        if (wSum < 1e-9) wSum = 1;
        double profile = 100.0 * (s * wS + a * wA + b * wB) / wSum;

        var (body, bodyReasons) = BodyFitBonusDetailed(original, methodology);
        double score = useAllSkillsScore
            ? (result.ScoreAfterAllSkills > 0 ? result.ScoreAfterAllSkills : result.ScoreAfter)
            : result.ScoreAfter;

        if (Scoring == ScoringModel.Curve)
        {
            // Curve model: After already prices missed floors smoothly and includes the completion term,
            // so Fit = After + half the body bonus. (Legacy: capped completion ties most good cards at
            // 100, leaving body and 0.12·After to decide.)
            double bodyC = body * CurveBodyFitScale;
            return new FitBreakdown(
                0, bodyC, score, score + bodyC,
                s, a, b, wS, wA, wB, score, bodyReasons);
        }

        double after = score * 0.12;
        return new FitBreakdown(
            profile, body, after, profile + body + after,
            s, a, b, wS, wA, wB, score, bodyReasons);
    }

    /// <summary>0–15ish bonus when physical dimensions match role needs.</summary>
    public static double BodyFitBonus(Player p, string methodology)
        => BodyFitBonusDetailed(p, methodology).Bonus;

    /// <summary>Fit bonus when the card's playing style (primary or defensive) is one the role prefers.</summary>
    public const double PreferredPlaystyleFitBonus = 2.0;

    /// <summary>
    /// Body Fit terms (physical frame) plus the role's card preferences (playing style, inverted foot),
    /// with human-readable reasons for why-compare exports.
    /// </summary>
    public static (double Bonus, string Reasons) BodyFitBonusDetailed(Player p, string methodology)
    {
        if (p == null) return (0, "");
        var (frame, frameWhy) = BodyFrameBonusDetailed(p, methodology);
        var role = RoleRegistry.Get(methodology);
        if (role == null) return (frame, frameWhy);

        double bonus = frame;
        var reasons = new List<string>();
        if (frame != 0 && !string.IsNullOrEmpty(frameWhy)) reasons.Add(frameWhy);

        if (role.PreferredPlaystyles.Length > 0)
        {
            var hit = role.PreferredPlaystyles.FirstOrDefault(s =>
                string.Equals((p.Playstyle ?? "").Trim(), s, StringComparison.OrdinalIgnoreCase)
                || string.Equals((p.PlaystyleD ?? "").Trim(), s, StringComparison.OrdinalIgnoreCase));
            if (hit != null)
            {
                bonus += PreferredPlaystyleFitBonus;
                reasons.Add($"{hit} playstyle (+{PreferredPlaystyleFitBonus:0.##})");
            }
        }

        // Inverted-foot preference: no Fit bonus since 2026-11-21. A card on its natural side loses
        // weak-foot points on its scored Finishing/Curl instead (WeakFootPenalty); note it here so
        // the why-compare export shows it.
        string footNote = WeakFootNote(p, methodology);
        if (footNote.Length > 0) reasons.Add(footNote);

        if (reasons.Count == 0) return (bonus, frameWhy);
        return (bonus, string.Join("; ", reasons));
    }

    /// <summary>Physical-frame part of the body Fit bonus (by the role's BodyFitProfile).</summary>
    static (double Bonus, string Reasons) BodyFrameBonusDetailed(Player p, string methodology)
    {
        // Rules come from the role's body fit profile (Data/body_profiles.builtin.json + user profiles)
        var fit = BodyProfileRegistry.GetFit(RoleRegistry.Get(methodology)?.BodyFitProfile)
                  ?? BodyProfileRegistry.GetFit(BodyProfileRegistry.NoneName)!;
        var reasons = new List<string>();
        double bonus = 0;
        bool hasBody = p.ArmCoverageRadius > 0 || p.LegCoverageRadius > 0
            || p.JumpingHeight > 0 || p.TorsoCollision > 0 || p.LegLength > 0;
        // e.g. Dribbler only needs Height (a base CSV column), not the body-metric columns
        if (!hasBody && fit.NeedsBodyMetrics) return (0, "no body metrics");

        foreach (var rule in fit.Rules)
        {
            if (rule.Special == "PaceAttackerFrame")
            {
                double pace = PaceAttackerFrameBonus(p);
                if (pace > 0)
                {
                    bonus += pace;
                    reasons.Add($"pace_frame {pace:0.##} (leg={p.LegLength} h={p.Height} CoG={p.CenterOfGravityIndex} torso={p.TorsoCollision:0.#})");
                }
                continue;
            }
            var tier = rule.Tiers.FirstOrDefault(t => BodyProfileRegistry.MatchesAll(p, t.When, t.Match, HasSkill));
            if (tier == null || tier.Points == 0) continue;
            bonus += tier.Points;
            reasons.Add($"{BodyProfileRegistry.TierReason(p, tier)} ({tier.Points:+0.##})");
        }
        return (bonus, string.Join("; ", reasons));
    }

    public static double PaceAttackerFrameBonus(Player p)
    {
        if (p == null) return 0;
        double bonus = 0;

        // Leg-to-height ratio when both present (lower = shorter relative legs).
        // Dataset LegLength is a small integer scale (~3–9), not cm.
        double legScore = 0;
        if (p.LegLength > 0 && p.Height > 0)
        {
            // Normalize: very short legs (leg 3 @ 170) ≈ 0.018; average (6 @ 182) ≈ 0.033
            double ratio = p.LegLength / (double)p.Height;
            if (ratio <= 0.020) legScore = 2.0;       // elite short-leg
            else if (ratio <= 0.028) legScore = 1.5;  // strong (many 5–6 @ ~180)
            else if (ratio <= 0.035) legScore = 0.75; // soft (LegLength ≤ 6 on tall frames)
        }
        else if (p.LegLength > 0)
        {
            // No height: tier by absolute LegLength (softened gate to ≤ 6)
            if (p.LegLength <= 4) legScore = 2.0;
            else if (p.LegLength <= 5) legScore = 1.5;
            else if (p.LegLength <= 6) legScore = 1.0;
        }

        // CoG index as complementary signal (do not fully stack with max legScore)
        double cogScore = 0;
        if (p.CenterOfGravityIndex >= 2) cogScore = 1.5;
        else if (p.CenterOfGravityIndex >= 1) cogScore = 0.75;
        else if (p.CenterOfGravityIndex >= 0 && p.LegLength <= 0) cogScore = 0.5;

        // Take the better primary frame signal, add a small slice of the other
        bonus += Math.Max(legScore, cogScore);
        if (legScore > 0 && cogScore > 0)
            bonus += 0.25 * Math.Min(legScore, cogScore);

        // Leaner torso: small only
        if (p.TorsoCollision > 0 && p.TorsoCollision < 50)
            bonus += 0.5;

        // Hard cap so pace body never rivals CB-style frame totals
        if (bonus > 3.0) bonus = 3.0;
        return bonus;
    }


    /// <summary>
    /// Human-readable reasons for base→effective floor changes (skill + body), for allocation logs.
    /// </summary>

    /// <summary>Single-attribute base→effective note for pill tooltips (null if no discount).</summary>
    public static string? DescribeAttrFloorDiscount(Player player, string? methodology, string attr)
    {
        if (player == null || string.IsNullOrEmpty(attr)) return null;
        methodology ??= "";
        var baseAll = GetP0Floors(methodology);
        if (!baseAll.TryGetValue(attr, out int bas) || bas <= 0) return null;
        var effAll = GetEffectiveP0Floors(player, methodology);
        if (!effAll.TryGetValue(attr, out int eff)) return null;
        if (bas == eff) return null;
        var reasons = DescribeFloorDiscountReasons(player, methodology, baseAll, effAll);
        var hit = reasons.FirstOrDefault(r => r.StartsWith(attr + ":", StringComparison.OrdinalIgnoreCase));
        // Pill tooltip: structured "attr: base→eff (source)" when available
        return hit ?? $"{attr}: {bas}→{eff} (body/skill discount)";
    }


    /// <summary>Semicolon-separated base→eff reasons for CSV (empty if none).</summary>
    public static string FormatFloorDiscounts(Player player, string? methodology)
    {
        if (player == null) return "";
        methodology ??= "";
        var baseAll = GetP0Floors(methodology);
        var effAll = GetEffectiveP0Floors(player, methodology);
        var reasons = DescribeFloorDiscountReasons(player, methodology, baseAll, effAll);
        return reasons.Count == 0 ? "" : string.Join("; ", reasons);
    }

    public static List<string> DescribeFloorDiscountReasons(
        Player player, string methodology,
        Dictionary<string, int> baseFloors,
        Dictionary<string, int> effFloors)
    {
        var reasons = new List<string>();
        if (player == null || effFloors == null || baseFloors == null) return reasons;

        // Post–Super-Sub map for max(body, skill) messaging (Super-Sub is role-level, before max)
        var postSub = new Dictionary<string, int>(baseFloors);
        bool superSub = IsSubMethodology(methodology) && HasSkill(player, "Super-Sub");
        if (superSub)
        {
            ApplySuperSub(postSub);
            reasons.Add("Super-Sub: +1 to every stat except stamina in-match → all floors −1 (applied before body/skill max)");
        }

        var bodyCuts = ComputeBodyMetricCuts(player, methodology, postSub);
        var skillCuts = ComputeSkillCuts(player, methodology, postSub);

        foreach (var attr in effFloors.Keys.OrderBy(a => a, StringComparer.OrdinalIgnoreCase))
        {
            int bas = baseFloors.GetValueOrDefault(attr, effFloors[attr]);
            int eff = effFloors[attr];
            if (bas == eff) continue;

            bodyCuts.TryGetValue(attr, out var body);
            skillCuts.TryGetValue(attr, out var skill);
            bool hasBody = body.Cut > 0;
            bool hasSkill = skill.Cut > 0;

            if (hasBody && hasSkill)
            {
                if (body.Cut > skill.Cut)
                    reasons.Add($"{attr}: {bas}→{eff} ({body.Reason}; skill {skill.Reason} ignored — body ≥ skill)");
                else if (skill.Cut > body.Cut)
                    reasons.Add($"{attr}: {bas}→{eff} ({skill.Reason}; body {body.Reason} ignored — skill ≥ body)");
                else
                    reasons.Add($"{attr}: {bas}→{eff} (max body/skill cut {body.Cut}: {body.Reason})");
            }
            else if (hasBody)
                reasons.Add($"{attr}: {bas}→{eff} ({body.Reason})");
            else if (hasSkill)
                reasons.Add($"{attr}: {bas}→{eff} ({skill.Reason})");
            else if (IsSubMethodology(methodology) && HasSkill(player, "Super-Sub"))
                reasons.Add($"{attr}: {bas}→{eff} (Super-Sub +1 in-match)");
            else
                reasons.Add($"{attr}: {bas}→{eff} (discount applied)");
        }

        return reasons;
    }

    /// <summary>Why profile S→A→B loop stopped while points remain.</summary>
    private string DiagnoseProfileStop(
        Player player,
        string methodology,
        int pointsLeft,
        Dictionary<string, int> levels,
        int staminaCap,
        Player baseline,
        HashSet<string>? pinnedCategories)
    {
        bool isGk = IsGoalkeeperMethodology(methodology);
        bool isAttack = IsAttackingMethodology(methodology);
        int minUsefulCost = int.MaxValue;
        bool anyGap = false;
        bool allCapped = true;
        int unpinnedCats = 0;

        foreach (var cat in Categories.Keys)
        {
            if (!isGk && cat is "GK1" or "GK2" or "GK3") continue;
            if (isGk && cat == "Defending") continue;
            if (isAttack && cat == "Defending") continue;
            if (pinnedCategories != null && pinnedCategories.Contains(cat)) continue;
            unpinnedCats++;

            int cost = CostToBuyNextLevel(levels.GetValueOrDefault(cat, 0));
            bool underCap = Categories[cat].Any(a => a != "stamina" && player.GetAttr(a) < SoftCap);
            if (underCap) allCapped = false;

            double closed = CategoryProfileGapClosed(player, methodology, cat, baseline);
            if (closed > 1e-12) anyGap = true;

            if (underCap && cost > 0 && cost < minUsefulCost)
                minUsefulCost = cost;
        }

        if (pinnedCategories is { Count: > 0 } && unpinnedCats == 0)
            return "all remaining categories are manual pins";
        if (allCapped)
            return $"all relevant attrs at SoftCap {SoftCap}";
        if (minUsefulCost != int.MaxValue && minUsefulCost > pointsLeft)
            return $"next useful buy costs {minUsefulCost} > {pointsLeft} pts left (tier cost)";
        if (!anyGap)
            return "no buyable S/A/B gap left (floors met on effective targets or unbuyable)";
        return "blocked by SoftCap, tier cost, or role filters";
    }

    public static void ApplyBodyMetricFloorDiscounts(Player player, string methodology, Dictionary<string, int> floors)
    {
        if (floors == null || floors.Count == 0) return;
        var cuts = ComputeBodyMetricCuts(player, methodology, floors);
        foreach (var (attr, cut) in cuts)
        {
            if (!floors.ContainsKey(attr)) continue;
            floors[attr] = Math.Max(cut.MinFloor, floors[attr] - cut.Cut);
        }
    }

    /// <summary>Skill diagnostic scanner — combo readiness + core skill gaps.</summary>
    public static List<string> ScanSkillDiagnostics(Player player, string methodology)
    {
        var flags = new List<string>();
        var key = AffinityKey(methodology);
        var role = RoleRegistry.Get(methodology);

        // Special Double Touch (Ball Roll): Double Touch, Sole Control, Flip Flap
        var sdt = new[] { "Double Touch", "Sole Control", "Flip Flap" };
        var owned = sdt.Where(s => HasSkill(player, s)).ToList();
        if (owned.Count == 2)
        {
            var missing = sdt.First(s => !HasSkill(player, s));
            flags.Add($"Notice: 1 Skill Away from Special Double Touch (Missing: {missing})");
        }

        // Core skills by role family (no GK punt/throw — not scored or gapped)
        if (key != "GK")
        {
            // Per-role core skills (registry); unregistered names fall back to the affinity position
            string[]? core = role != null
                ? role.CoreSkills
                : key switch
                {
                    "CB" or "LB" or "RB" or "DMF" => new[] { "Interception", "Blocker" },
                    "AMF" or "CMF" => new[] { "One-touch Pass" },
                    "CF" or "SS" => new[] { "First-time Shot" },
                    _ => null
                };
            if (core != null)
            {
                foreach (var sk in core)
                {
                    if (!HasSkill(player, sk))
                        flags.Add($"Warning: Missing Core Skill ({sk}) — Recommend Skill Token");
                }
            }
        }

        // Inverted winger: opposite strong foot + weak weak-foot / no Outside Curler
        bool inverted = IsInvertedWide(key, player);
        if (inverted)
        {
            bool eliteWf = IsEliteWeakFootAccuracy(player.WfAccuracy);
            bool hasOutside = HasSkill(player, "Outside Curler");
            if (!eliteWf && !hasOutside)
            {
                flags.Add(
                    "Warning: Inverted winger lacks elite Weak Foot Accuracy or Outside Curler — crossing and passing trajectories will be compromised.");
            }
        }

        if (IsEliteWeakFootAccuracy(player.WfAccuracy)
            && IsLowWeakFootUsage(player.WfUsage)
            && !HasSkill(player, "Outside Curler"))
        {
            flags.Add("Notice: High Weak Foot Accuracy but low Usage — player will force strong foot passes under pressure. Recommend Outside Curler.");
        }

        if (role is { WarnWithoutSlideTackle: true }
            && !HasSkill(player, "Slide Tackle")
            && !HasSkill(player, "Sliding Tackle"))
        {
            flags.Add("Notice: Lacks Slide Tackle — high tackling stats may still result in loose ball deflections or fouls.");
        }

        return flags;
    }

    /// <summary>Wide role (by affinity position) played on the side opposite the strong foot.</summary>
    static bool IsInvertedWide(string positionKey, Player player) =>
        (positionKey is "RWF" or "RMF" && IsLeftFoot(player.StrongFoot))
        || (positionKey is "LWF" or "LMF" && IsRightFoot(player.StrongFoot));

    /// <summary>
    /// Structured skill training recommendations for the Player Panel.
    /// </summary>
    public static List<SkillRecommendation> BuildSkillRecommendations(Player player, string methodology)
    {
        var list = new List<SkillRecommendation>();
        var key = AffinityKey(methodology);

        // Combo: Special Double Touch
        var sdt = new[] { "Double Touch", "Sole Control", "Flip Flap" };
        var ownedSdt = sdt.Where(s => HasSkill(player, s)).ToList();
        if (ownedSdt.Count == 2)
        {
            var missing = sdt.First(s => !HasSkill(player, s));
            list.Add(new SkillRecommendation
            {
                SkillName = missing,
                Category = "Combo Completion",
                Priority = "Medium",
                Reason = "Completes Special Double Touch combo",
                HasSkill = false
            });
        }
        foreach (var sk in ownedSdt)
        {
            list.Add(new SkillRecommendation
            {
                SkillName = sk,
                Category = "Owned",
                Priority = "Ok",
                Reason = "Owned skill",
                HasSkill = true
            });
        }

        // Core skills (GK distribution skills intentionally omitted)
        if (key != "GK")
        {
            var coreReasons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Interception"] = "Missing core defensive mechanic",
                ["Blocker"] = "Missing core defensive mechanic",
                ["One-touch Pass"] = "Missing core midfield combination play",
                ["First-time Shot"] = "Missing core finishing mechanic for striker"
            };
            string[]? core = key switch
            {
                "CB" or "LB" or "RB" or "DMF" => new[] { "Interception", "Blocker" },
                "AMF" or "AMF-Pass" or "AMF-Drib" or "AMF-Speed" or "CMF" => new[] { "One-touch Pass" },
                "CF" or "SS" => new[] { "First-time Shot" },
                _ => null
            };
            if (core != null)
            {
                foreach (var sk in core)
                {
                    bool has = HasSkill(player, sk);
                    list.Add(new SkillRecommendation
                    {
                        SkillName = sk,
                        Category = has ? "Owned" : "Core Deficit",
                        Priority = has ? "Ok" : "High",
                        Reason = has ? "Owned skill" : coreReasons.GetValueOrDefault(sk, $"Missing core skill for {key}"),
                        HasSkill = has
                    });
                }
            }
        }

        // Inverted winger tactical (only if missing)
        bool inverted = IsInvertedWide(key, player);
        if (inverted)
        {
            bool eliteWf = IsEliteWeakFootAccuracy(player.WfAccuracy);
            bool hasOutside = HasSkill(player, "Outside Curler");
            if (!eliteWf)
            {
                list.Add(new SkillRecommendation
                {
                    SkillName = "Outside Curler",
                    Category = hasOutside ? "Owned" : "Tactical/Synergy",
                    Priority = hasOutside ? "Ok" : "Optional",
                    Reason = hasOutside
                        ? "Owned skill"
                        : "Improves inverted-wing crossing and passing trajectories",
                    HasSkill = hasOutside
                });
            }
        }

        // Weak Foot Usage vs Accuracy mismatch
        if (IsEliteWeakFootAccuracy(player.WfAccuracy)
            && IsLowWeakFootUsage(player.WfUsage)
            && !HasSkill(player, "Outside Curler"))
        {
            list.Add(new SkillRecommendation
            {
                SkillName = "Outside Curler",
                Category = "Tactical/Synergy",
                Priority = "Optional",
                Reason = "Notice: High Weak Foot Accuracy but low Usage — player will force strong foot passes under pressure. Recommend Outside Curler.",
                HasSkill = false
            });
        }

        // Slide Tackle notice (role flag)
        if (RoleRegistry.Get(methodology) is { WarnWithoutSlideTackle: true }
            && !HasSkill(player, "Slide Tackle")
            && !HasSkill(player, "Sliding Tackle"))
        {
            list.Add(new SkillRecommendation
            {
                SkillName = "Slide Tackle",
                Category = "Combo Completion",
                Priority = "Medium",
                Reason = "Notice: Lacks Slide Tackle — high tackling stats may still result in loose ball deflections or fouls.",
                HasSkill = false
            });
        }

        // Dedupe by skill name (prefer missing/core over owned if both somehow present)
        var deduped = list
            .GroupBy(r => r.SkillName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderBy(r => r.HasSkill ? 1 : 0).First())
            .OrderBy(r => r.HasSkill ? 1 : 0) // missing first
            .ThenBy(r => r.IsCore ? 0 : r.IsCombo ? 1 : r.IsTactical ? 2 : 3)
            .ThenBy(r => r.SkillName)
            .ToList();
        return deduped;
    }

    /// <summary>
    /// Unified Skills panel: missing recommendations first, then owned skills with rank.
    /// Owned wins on name collision with a recommendation.
    /// </summary>
    public static List<SkillPanelItem> BuildSkillPanelItems(Player player, string methodology)
    {
        var byName = new Dictionary<string, SkillPanelItem>(StringComparer.OrdinalIgnoreCase);

        void Upsert(SkillPanelItem item)
        {
            if (byName.TryGetValue(item.Name, out var existing))
            {
                // Prefer RequiredOwned / Owned over missing; prefer RequiredOwned over plain Owned
                if (existing.Kind == "RequiredOwned") return;
                if (item.Kind == "RequiredOwned") { byName[item.Name] = item; return; }
                if (existing.IsOwned && item.IsOwned) return;
                if (existing.IsOwned) return;
                if (item.IsOwned) { byName[item.Name] = item; return; }
                return;
            }
            byName[item.Name] = item;
        }

        // 1) Matrix required skills: green if owned, red MissingCore if not
        foreach (var req in GetRequiredSkills(methodology))
        {
            bool has = HasSkill(player, req);
            int rank = SkillRankService.GetSkillRank(req, methodology);
            Upsert(new SkillPanelItem
            {
                Name = req,
                Kind = has ? "RequiredOwned" : "MissingCore",
                Rank = rank,
                Reason = has
                    ? "Required skill for this role — owned"
                    : "Required skill for this role — missing (skill token recommended)"
            });
        }

        // 2) Full ranked / scoreable skill list for the role (even when not owned)
        foreach (var (rank, label, alts) in SkillRankService.GetRankedSkillGroups(methodology))
        {
            bool has = false;
            string display = label;
            foreach (var alt in alts)
            {
                if (HasSkill(player, alt))
                {
                    has = true;
                    display = alt; // show the owned alternate name
                    break;
                }
            }
            if (has)
            {
                Upsert(new SkillPanelItem
                {
                    Name = display,
                    Kind = "Owned",
                    Rank = rank,
                    Reason = $"Role-ranked skill #{rank} — owned"
                });
            }
            else
            {
                // Not owned: show as ranked gap (not core-red unless also required)
                Upsert(new SkillPanelItem
                {
                    Name = label,
                    Kind = "MissingTactical",
                    Rank = rank,
                    Reason = $"Role-ranked skill #{rank} — not owned (scoreable / Fit relevant)"
                });
            }
        }

        // 3) Diagnostic recommendations (combo / inverted / etc.)
        foreach (var rec in BuildSkillRecommendations(player, methodology))
        {
            if (rec.HasSkill) continue;
            string kind = rec.IsCore ? "MissingCore"
                : rec.IsCombo ? "MissingCombo"
                : "MissingTactical";
            Upsert(new SkillPanelItem
            {
                Name = rec.SkillName,
                Kind = kind,
                Rank = SkillRankService.GetSkillRank(rec.SkillName, methodology),
                Reason = rec.Reason
            });
        }

        // 4) Any other owned skills on the card (unranked for this role)
        foreach (var sk in player.Skills ?? new List<string>())
        {
            if (string.IsNullOrWhiteSpace(sk)) continue;
            int rank = SkillRankService.GetSkillRank(sk, methodology);
            Upsert(new SkillPanelItem
            {
                Name = sk,
                Kind = "Owned",
                Rank = rank,
                Reason = rank > 0 ? $"Owned · role rank {rank}" : "Owned skill (not role-ranked)"
            });
        }

        return byName.Values
            .OrderBy(i => i.IsMissingCore || i.IsMissingCombo || i.IsMissingTactical ? 0 : 1)
            .ThenBy(i => i.IsRequiredOwned ? 0 : 1)
            .ThenBy(i => i.IsMissingCore ? 0 : i.IsMissingCombo ? 1 : i.IsMissingTactical ? 2 : 3)
            .ThenBy(i => i.IsTop3Owned ? 0 : i.IsRelevantOwned ? 1 : 2)
            .ThenBy(i => i.Rank == 0 ? 999 : i.Rank)
            .ThenBy(i => i.Name)
            .ToList();
    }

    static bool IsLeftFoot(string? foot)
    {
        var f = (foot ?? "").Trim().ToLowerInvariant();
        return f.StartsWith("l") || f.Contains("left");
    }

    static bool IsRightFoot(string? foot)
    {
        var f = (foot ?? "").Trim().ToLowerInvariant();
        return f.StartsWith("r") || f.Contains("right");
    }

    /// <summary>
    /// Points a weak-foot kick loses at Weak Foot Accuracy levels 1–4 (Low, Medium, High, Very High),
    /// per scored kicking stat. eFootball Explained, Weak Foot Accuracy page (build 11.1.1): most shots
    /// lose 15 / 11 / 7 / 3, curl 24 / 17 / 10 / 3 (SOURCES_LEDGER S15).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int[]> WeakFootKickLoss =
        new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["finishing"] = new[] { 15, 11, 7, 3 },
            ["curl"] = new[] { 24, 17, 10, 3 },
        };

    /// <summary>
    /// Judgement: share of an inside forward's shots and curls taken on the weak foot when he plays on
    /// his natural side (cutting in moves the ball onto the weak foot about half the time).
    /// </summary>
    public const double WeakFootKickShare = 0.5;

    /// <summary>Level assumed when the card's Weak Foot Accuracy is blank (High is the most common value).</summary>
    public const int WeakFootUnknownLevel = 3;

    /// <summary>Weak Foot Accuracy as level 1–4 (Low / Medium / High / Very High or 1–4), or null if blank or unknown.</summary>
    public static int? WeakFootAccuracyLevel(string? wf)
    {
        var w = (wf ?? "").Trim().ToLowerInvariant().Replace(" ", "").Replace("-", "");
        return w switch
        {
            "low" or "1" => 1,
            "medium" or "2" => 2,
            "high" or "3" => 3,
            "veryhigh" or "vh" or "4" => 4,
            _ => null
        };
    }

    /// <summary>
    /// For a role that prefers inverted cards: true when the card plays on its natural side (strong foot
    /// on the role's side), false when inverted, null when the role has no preference or the foot is blank.
    /// </summary>
    public static bool? IsNaturalSide(Player p, string methodology)
    {
        var role = RoleRegistry.Get(methodology);
        if (role is not { PreferInvertedFoot: true } || role.Side == "C") return null;
        bool left = IsLeftFoot(p.StrongFoot), right = IsRightFoot(p.StrongFoot);
        if (left == right) return null;
        return role.Side == "L" ? left : right;
    }

    /// <summary>
    /// In-match points taken off a scored stat for the weak foot: kicking stats (Finishing, Curl) for a card
    /// on its natural side in a role that prefers inverted cards (<see cref="WeakFootKickShare"/> × the kick
    /// loss), plus Ball Control in a first-touch role (<see cref="WeakFootTouchPenalty"/>).
    /// Scoring only; allocation and floors are unchanged.
    /// </summary>
    public static double WeakFootPenalty(Player p, string methodology, string attr)
    {
        double touch = string.Equals(attr, "ball_control", StringComparison.OrdinalIgnoreCase)
            ? WeakFootTouchPenalty(p, methodology) : 0;
        if (string.Equals(attr, "low_pass", StringComparison.OrdinalIgnoreCase))
            touch += WeakFootPassPenalty(p, methodology);
        if (!WeakFootKickLoss.TryGetValue(attr, out var loss)) return touch;
        if (IsNaturalSide(p, methodology) != true) return touch;
        int level = WeakFootAccuracyLevel(p.WfAccuracy) ?? WeakFootUnknownLevel;
        return touch + WeakFootKickShare * loss[level - 1];
    }

    /// <summary>
    /// Ball Control points a weak-foot first touch loses at Weak Foot Accuracy levels 1–4 (Low … Very High).
    /// eFootball Explained, Ball Control and Weak Foot Accuracy pages (build 11.1.1): 20 / 13 / 6 / 0.
    /// </summary>
    public static readonly int[] WeakFootTouchLoss = { 20, 13, 6, 0 };

    /// <summary>
    /// Judgement: share of first touches taken on the weaker foot (the ball arrives on either side about as
    /// often; same share as <see cref="WeakFootKickShare"/>).
    /// </summary>
    public const double WeakFootTouchShare = 0.5;

    /// <summary>
    /// In a role with <c>ScoreWeakFootTouch</c>: <see cref="WeakFootTouchShare"/> × the weak-foot first-touch
    /// loss at the card's Weak Foot Accuracy (blank = <see cref="WeakFootUnknownLevel"/>), taken off the
    /// in-match Ball Control before scoring.
    /// </summary>
    public static double WeakFootTouchPenalty(Player p, string methodology)
    {
        if (RoleRegistry.Get(methodology) is not { ScoreWeakFootTouch: true }) return 0;
        int level = WeakFootAccuracyLevel(p.WfAccuracy) ?? WeakFootUnknownLevel;
        return WeakFootTouchShare * WeakFootTouchLoss[level - 1];
    }

    /// <summary>
    /// Low Pass points a weak-foot pass loses at Weak Foot Accuracy levels 1–4 (Low … Very High).
    /// eFootball Explained, Weak Foot Accuracy page (build 11.1.1): most passes −15 / −11 / −7 / −3.
    /// </summary>
    public static readonly int[] WeakFootPassLoss = { 15, 11, 7, 3 };

    /// <summary>
    /// Judgement: share of a passer's ground passes played with the weaker foot (same share as
    /// <see cref="WeakFootKickShare"/>). Low Pass only: how often the weak foot is allowed for lofted kicks
    /// is Weak Foot Usage, so Lofted Pass isn't charged twice.
    /// </summary>
    public const double WeakFootPassShare = 0.5;

    /// <summary>
    /// In a role with <c>ScoreWeakFootPass</c>: <see cref="WeakFootPassShare"/> × the weak-foot pass loss at
    /// the card's Weak Foot Accuracy (blank = <see cref="WeakFootUnknownLevel"/>), taken off the in-match
    /// Low Pass before scoring. Scoring only.
    /// </summary>
    public static double WeakFootPassPenalty(Player p, string methodology)
    {
        if (RoleRegistry.Get(methodology) is not { ScoreWeakFootPass: true }) return 0;
        int level = WeakFootAccuracyLevel(p.WfAccuracy) ?? WeakFootUnknownLevel;
        return WeakFootPassShare * WeakFootPassLoss[level - 1];
    }

    /// <summary>Why-compare text for the inverted-foot preference (empty when the role has none).</summary>
    static string WeakFootNote(Player p, string methodology)
    {
        if (RoleRegistry.Get(methodology) is { ScoreWeakFootPass: true })
        {
            int? lv = WeakFootAccuracyLevel(p.WfAccuracy);
            string[] nm = { "Low", "Medium", "High", "Very High" };
            string w = lv is int l2 ? $"weak foot {nm[l2 - 1]}" : $"weak foot unknown, assumed {nm[WeakFootUnknownLevel - 1]}";
            return $"passing, {w}: low pass −{WeakFootPassPenalty(p, methodology):0.#} (in After)";
        }
        if (RoleRegistry.Get(methodology) is { ScoreWeakFootTouch: true })
        {
            int? lv = WeakFootAccuracyLevel(p.WfAccuracy);
            string[] nm = { "Low", "Medium", "High", "Very High" };
            string w = lv is int l2 ? $"weak foot {nm[l2 - 1]}" : $"weak foot unknown, assumed {nm[WeakFootUnknownLevel - 1]}";
            return $"first touch, {w}: ball control −{WeakFootTouchPenalty(p, methodology):0.#} (in After)";
        }
        var natural = IsNaturalSide(p, methodology);
        if (natural == null) return "";
        string side = RoleRegistry.Get(methodology)!.Side == "L" ? "left" : "right";
        if (natural == false) return $"inverted ({p.StrongFoot}-footed on the {side}): no weak-foot penalty";
        int? level = WeakFootAccuracyLevel(p.WfAccuracy);
        string[] names = { "Low", "Medium", "High", "Very High" };
        string wf = level is int l ? $"weak foot {names[l - 1]}" : $"weak foot unknown, assumed {names[WeakFootUnknownLevel - 1]}";
        return $"natural side ({p.StrongFoot}-footed on the {side}), {wf}: finishing −{WeakFootPenalty(p, methodology, "finishing"):0.#}, curl −{WeakFootPenalty(p, methodology, "curl"):0.#} (in After)";
    }

    /// <summary>Elite WF accuracy = High or Very High (case-insensitive).</summary>
    static bool IsEliteWeakFootAccuracy(string? wf)
    {
        var w = (wf ?? "").Trim().ToLowerInvariant().Replace(" ", "");
        return w is "high" or "veryhigh" or "vh" or "a" or "5" or "4";
    }

    /// <summary>Low WF usage = Rare / Very Rare / low numeric tiers.</summary>
    static bool IsLowWeakFootUsage(string? usage)
    {
        var u = (usage ?? "").Trim().ToLowerInvariant().Replace(" ", "");
        return u is "rare" or "veryrare" or "low" or "verylow" or "1" or "2" or "e" or "d";
    }

    public static int GetCombinedFloor(string methodology)
    {
        return methodology switch
        {
            "DMFv2" => 165, // physical_contact + balance
            "CF" => 170,
            _ => 0
        };
    }

    /// <summary>
    /// Scoring weights (~sum 100). Higher weight for role-identity / high-floor attrs.
    /// </summary>
    /// <summary>
    /// Auto-weights from threshold matrix bands (Option B).
    /// Share of score mass: S≈55%, A≈30%, B≈12%, residual≈3%. Stamina never weighted.
    /// </summary>
    public static Dictionary<string, double> GetWeights(string methodology)
    {
        if (Scoring == ScoringModel.Curve) return GetCurveWeights(methodology);
        var weights = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        void AddBand(string band, double share)
        {
            var floors = GetPriorityFloors(methodology, band);
            if (floors.Count == 0) return;
            // Equal split within band; if attr appears in multiple bands, higher band already added more mass
            double per = share / floors.Count;
            foreach (var attr in floors.Keys)
            {
                if (string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase))
                    continue;
                weights[attr] = weights.GetValueOrDefault(attr, 0) + per;
            }
        }

        AddBand("S", 55.0);
        AddBand("A", 30.0);
        AddBand("B", 12.0);

        // Residual polish attrs (7% mass — role-family identity after S/A/B); scored-not-trained
        // stats share it in the legacy model
        string[] residual = GetResidualPreferAttrs(methodology).Concat(GetRatedStats(methodology)).ToArray();
        var residualOnly = residual
            .Where(a => !string.Equals(a, "stamina", StringComparison.OrdinalIgnoreCase))
            .Where(a => !weights.ContainsKey(a))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (residualOnly.Length > 0)
        {
            double per = 7.0 / residualOnly.Length;
            foreach (var attr in residualOnly)
                weights[attr] = weights.GetValueOrDefault(attr, 0) + per;
        }

        // Non-GK roles: never weight GK attrs if they leaked in
        bool isGk = IsGoalkeeperMethodology(methodology);
        if (!isGk)
        {
            foreach (var gk in new[] { "gk_awareness", "gk_reflexes", "gk_reach", "gk_catching", "gk_parrying" })
                weights.Remove(gk);
        }

        return weights;
    }

    /// <summary>Curve model: weight per attribute by its highest tier, independent of how many share it.</summary>
    public static readonly IReadOnlyDictionary<string, double> CurveTierWeight = new Dictionary<string, double>
    {
        ["S"] = 4.5, ["A"] = 2.5, ["B"] = 1.0, ["R"] = 0.6,
    };

    /// <summary>
    /// Curve-model weights: each attribute counts once at its highest tier (S 4.5, A 2.5, B 1, residual
    /// sink 0.6), normalised to sum 100 so allocation heuristics see the same scale as legacy weights.
    /// </summary>
    static Dictionary<string, double> GetCurveWeights(string methodology)
    {
        var raw = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var band in new[] { "S", "A", "B" })
            foreach (var attr in GetPriorityFloors(methodology, band).Keys)
                if (!raw.ContainsKey(attr) && !string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase))
                    raw[attr] = CurveTierWeight[band];
        foreach (var attr in GetRatedStats(methodology))
            if (!raw.ContainsKey(attr) && !string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase))
                raw[attr] = CurveTierWeight["A"];
        foreach (var attr in GetResidualPreferAttrs(methodology))
            if (!raw.ContainsKey(attr) && !string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase))
                raw[attr] = CurveTierWeight["R"];
        if (!IsGoalkeeperMethodology(methodology))
            foreach (var gk in new[] { "gk_awareness", "gk_reflexes", "gk_reach", "gk_catching", "gk_parrying" })
                raw.Remove(gk);
        double sum = raw.Values.Sum();
        if (sum <= 0) return raw;
        return raw.ToDictionary(kv => kv.Key, kv => kv.Value * 100.0 / sum, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Stats on the game's shared value curve (eF2027 code reads, SOURCES_LEDGER S1): little below 60,
    /// full value 60–89, about 40% per point from 90. Other stats are treated as linear.
    /// </summary>
    public static readonly HashSet<string> CurveAttrs = new(StringComparer.OrdinalIgnoreCase)
    {
        "speed", "acceleration", "dribbling", "tight_possession", "finishing", "low_pass", "lofted_pass", "heading",
    };

    /// <summary>
    /// In-game value of a stat on a 0–~96 scale that equals the stat at 90: for curve stats
    /// u = 0.4v below 60, +1 per point 60–90, +0.4 per point above 90, rescaled so u(90) = 90.
    /// Linear stats return v.
    /// </summary>
    public static double GameValue(string attr, double v)
    {
        if (!CurveAttrs.Contains(attr)) return v;
        double u = v <= 60 ? 0.4 * v
                 : v <= 90 ? 24 + (v - 60)
                 : 54 + 0.4 * (v - 90);
        return u * 90.0 / 54.0;
    }

    /// <summary>Curve model: penalty per unit of game value missing below the floor, by tier.</summary>
    public static double CurveUnderPenalty(string? band) => band switch
    {
        "S" => 1.0, "A" => 0.6, "B" => 0.3, _ => 0.0
    };

    /// <summary>Curve model: body Fit bonus is added at half strength on the After scale.</summary>
    public const double CurveBodyFitScale = 0.5;

    /// <summary>Curve model: share of game value kept above the floor (completeness first).</summary>
    public const double CurveOverKeep = 0.5;

    /// <summary>
    /// Curve model: share kept above the floor for an S-band stat on the shared 60/90 curve. Those
    /// stats already lose 60% per point above 90 (<see cref="GameValue"/>), so halving again
    /// double-discounted a role's core stats; 0.75 keeps most of that edge (2026-11-21).
    /// </summary>
    public const double CurveOverKeepCoreCurve = 0.75;

    /// <summary>Share of game value kept above the floor for this attribute and band.</summary>
    public static double CurveOverKeepFor(string attr, string? band) =>
        band == "S" && CurveAttrs.Contains(attr) ? CurveOverKeepCoreCurve : CurveOverKeep;

    /// <summary>
    /// Curve-model effective value: game value of the stat, minus a smooth tier penalty for the part of
    /// the floor not reached, with gains past the floor kept at <see cref="CurveOverKeepFor"/>. Continuous:
    /// one point under a floor costs about one point (S), never a step.
    /// </summary>
    public static double CurveAttrValue(string attr, double v, int target, string? band)
    {
        if (band == RatedBand) return GameValue(attr, v);
        if (target <= 0) target = 80;
        double u = GameValue(attr, v), ut = GameValue(attr, target);
        if (v >= target) return ut + (u - ut) * CurveOverKeepFor(attr, band);
        return u - CurveUnderPenalty(band) * (ut - u);
    }

    /// <summary>
    /// Pseudo-band for a role's scored-not-trained stats (<see cref="RoleDefinition.RatedStats"/>) that
    /// aren't floors: the Curve model counts their game value point for point, with no target.
    /// </summary>
    public const string RatedBand = "Rated";

    /// <summary>Role's scored-not-trained attributes (empty for unregistered names).</summary>
    public static string[] GetRatedStats(string methodology) =>
        RoleRegistry.TryGet(methodology, out var role) ? role.RatedStats : Array.Empty<string>();

    /// <summary>True when attr is a scored-not-trained stat of the role and not one of its floors.</summary>
    public static bool IsRatedOnly(string methodology, string attr) =>
        GetAttrBand(methodology, attr) == null
        && GetRatedStats(methodology).Contains(attr, StringComparer.OrdinalIgnoreCase);

    /// <summary>Highest priority band containing attr, or null if residual-only.</summary>
    public static string? GetAttrBand(string methodology, string attr)
    {
        if (GetPriorityFloors(methodology, "S").ContainsKey(attr)) return "S";
        if (GetPriorityFloors(methodology, "A").ContainsKey(attr)) return "A";
        if (GetPriorityFloors(methodology, "B").ContainsKey(attr)) return "B";
        return null;
    }

    /// <summary>Target T for attr: S floor else A else B else 80 baseline for residual.</summary>
    public static int GetAttrTarget(string methodology, string attr)
    {
        var s = GetPriorityFloors(methodology, "S");
        if (s.TryGetValue(attr, out int ts)) return ts;
        var a = GetPriorityFloors(methodology, "A");
        if (a.TryGetValue(attr, out int ta)) return ta;
        var b = GetPriorityFloors(methodology, "B");
        if (b.TryGetValue(attr, out int tb)) return tb;
        return 80;
    }

    /// <summary>
    /// Priority-band floors with body/skill discounts applied (same effective targets used in allocation).
    /// </summary>
    public static Dictionary<string, int> GetEffectivePriorityFloors(Player player, string methodology, string band)
    {
        var bandFloors = GetPriorityFloors(methodology, band);
        if (bandFloors.Count == 0 || player == null) return bandFloors;
        // Allocation floors = effective (body/skill) then manager-boost → trained targets
        var allocAll = GetAllocationFloors(player, methodology);
        var result = new Dictionary<string, int>(bandFloors);
        foreach (var key in result.Keys.ToList())
        {
            if (allocAll.TryGetValue(key, out var ef))
                result[key] = ef;
            else
                result[key] = TrainedTargetFor(player, key, result[key]);
        }
        return result;
    }

    /// <summary>Effective P0 target for one attribute (body/skill discounts), else base GetAttrTarget.</summary>
    public static int GetEffectiveAttrTarget(Player player, string methodology, string attr)
    {
        if (player != null)
        {
            var eff = GetEffectiveP0Floors(player, methodology);
            if (eff.TryGetValue(attr, out var t) && t > 0)
                return t;
        }
        return GetAttrTarget(methodology, attr);
    }

    /// <summary>Over-target rate by band — very flat past mechanical caps (prefer completeness).</summary>
    public static double OverTargetRateForBand(string? band) => band switch
    {
        "S" => 0.08,  // almost no reward past S locks
        "A" => 0.15,
        "B" => 0.22,
        _ => 0.12 // residual
    };

    /// <summary>
    /// Effective attribute value: rank by closeness to mechanical profile.
    /// Under-target is band-harsh (S worst); over-cap is heavily muted.
    /// </summary>
    public static double EffectiveAttrValue(double v, int target, string? band)
    {
        if (target <= 0) target = 80;
        if (v < target)
        {
            double ratio = Math.Clamp(v / (double)target, 0, 1);
            // Harsher incomplete curves for higher-priority bands
            // S at 70% ≈ 0.79×v equivalent vs old ~0.955×v — strong push to finish floors
            (double baseMul, double ratioMul) = band switch
            {
                "S" => (0.62, 0.22),
                "A" => (0.72, 0.20),
                "B" => (0.80, 0.16),
                _ => (0.85, 0.15)
            };
            return v * (baseMul + ratioMul * ratio);
        }
        double r = OverTargetRateForBand(band);
        return target + (v - target) * r;
    }

    /// <summary>Family ranking weights for profile completion (S/A/B).</summary>
    public static (double S, double A, double B) GetProfileCompletionWeights(string methodology)
    {
        // Spec Phase 5: 0.50·S + 0.30·A + 0.20·B (Mid 0.32/0.18; DMF-Launch 0.45/0.30/0.25) — per role in the registry
        if (RoleRegistry.TryGet(methodology, out var role))
            return (role.CompletionWeights.S, role.CompletionWeights.A, role.CompletionWeights.B);
        return (0.50, 0.30, 0.20);
    }

    /// <summary>
    /// Per-band closeness to floors (0–1). Prefer baseline-aware BandCompletionPct when
    /// <paramref name="baseline"/> is provided; otherwise attr/target ratios with mild curve.
    /// </summary>
    public static (double S, double A, double B, double Weighted) ComputeProfileCompletionPct(
        Player p, string methodology, Player? baseline = null)
    {
        var (wS, wA, wB) = GetProfileCompletionWeights(methodology);
        // Always use absolute closeness for score/UI so 0-pt cards don't show 0% S/A
        double s = BandAbsoluteCompletionPct(p, methodology, "S");
        double a = BandAbsoluteCompletionPct(p, methodology, "A");
        double b = BandAbsoluteCompletionPct(p, methodology, "B");
        double wSum = wS + wA + wB;
        double weighted = wSum <= 1e-9 ? 0 : (wS * s + wA * a + wB * b) / wSum;
        return (s, a, b, weighted);
    }

    /// <summary>
    /// 0–5 point bonus from weighted S/A/B profile completion (feeds SkillBonus / ranking).
    /// </summary>
    public static double ComputeProfileCompletionTerm(Player p, string methodology, Player? baseline = null)
    {
        var (_, _, _, weighted) = ComputeProfileCompletionPct(p, methodology, baseline);
        return weighted * 5.0;
    }

    /// <summary>Required-skill term: +0.4 owned, −0.6 missing, clamped to ±2.0.</summary>
    public static double ComputeRequiredSkillTerm(Player p, string methodology)
    {
        var req = GetRequiredSkills(methodology);
        if (req.Length == 0) return 0;
        int owned = 0, missing = 0;
        foreach (var sk in req)
        {
            if (HasSkill(p, sk)) owned++;
            else missing++;
        }
        double term = owned * 0.4 - missing * 0.6;
        return Math.Clamp(term, -2.0, 2.0);
    }

    /// <summary>
    /// Skill term if every required skill for the role is owned (+0.4 each, no missing penalty).
    /// </summary>
    public static double ComputeRequiredSkillTermAllOwned(string methodology)
    {
        var req = GetRequiredSkills(methodology);
        if (req.Length == 0) return 0;
        return Math.Clamp(req.Length * 0.4, -2.0, 2.0);
    }

    /// <summary>
    /// ScoreAfter with the same trained card, but skill term as if all required skills are owned.
    /// </summary>
    public static double ScoreWithAllRequiredSkills(
        Player trained,
        string methodology,
        Player? original = null,
        IReadOnlyDictionary<string, int>? levelsGained = null)
    {
        var bd = ScoreDetailed(trained, methodology, original, levelsGained);
        double actual = ComputeRequiredSkillTerm(original ?? trained, methodology);
        double ideal = ComputeRequiredSkillTermAllOwned(methodology);
        return Math.Round(bd.TotalFinalScore - actual + ideal, 2);
    }

    public static int CostToBuyNextLevel(int levelsGained) =>
        1 + (levelsGained / 4); // floor division

    /// <summary>
    /// Compute total P0 deficit for a player under a methodology.
    /// </summary>
    public static double ComputeDeficit(Player p, string methodology)
    {
        double def = 0;
        var floors = GetEffectiveP0Floors(p, methodology);
        foreach (var (attr, floor) in floors)
        {
            def += Math.Max(0, floor - p.GetAttr(attr));
        }
        var combined = GetCombinedFloor(methodology);
        if (combined > 0)
        {
            int sum = p.GetAttr("physical_contact") + p.GetAttr("balance");
            def += Math.Max(0, combined - sum);
        }
        return def;
    }

    /// <summary>
    /// Score attributes with methodology weights. Optional height bias for CB/FB.
    /// </summary>
    /// <summary>
    /// Soft multiplier for points above the P0 target. Meeting the target counts fully;
    /// each point over target is worth OverTargetWeight of a normal point (diminishing surplus).
    /// </summary>
    /// <summary>Legacy Phase B polish multiplier (Score uses tiered OverTargetWeightFor).</summary>
    public const double OverTargetWeight = 0.40;

    /// <summary>
    /// Tiered over-target multiplier for After score:
    /// Primary P0 (≥90) 0.60 · Secondary P0 (80–89) 0.30 · Non-P0 / fluff 0.10.
    /// </summary>
    public static double OverTargetWeightFor(int? p0Floor)
    {
        if (p0Floor is null) return 0.10;
        if (p0Floor.Value >= 90) return 0.60;
        return 0.30;
    }

    public static bool HasSkill(Player p, string name)
    {
        var n = name.Replace(" ", "").Replace("-", "").ToLowerInvariant();
        foreach (var sk in p.Skills)
        {
            var s = sk.Replace(" ", "").Replace("-", "").ToLowerInvariant();
            if (s == n || s.Contains(n) || n.Contains(s))
                return true;
        }
        return false;
    }

    static string NormalizePlaystyle(string? ps) =>
        (ps ?? "").Trim().ToLowerInvariant().Replace(" ", "").Replace("-", "");

    /// <summary>
    /// Playstyle bumps on matrix-weighted attrs only (no synthetic attrs).
    /// Factors stay modest so a missed S floor still dominates ranking.
    /// Applies primary <see cref="Player.Playstyle"/> and secondary <see cref="Player.PlaystyleD"/>
    /// independently so either column can trigger the same rules.
    /// </summary>
    static Dictionary<string, double> ApplyPlaystyleWeightOverrides(Dictionary<string, double> weights, Player p)
    {
        ApplyOnePlaystyleWeightOverrides(weights, p.Playstyle);
        ApplyOnePlaystyleWeightOverrides(weights, p.PlaystyleD);
        return weights;
    }

    /// <summary>Apply known playstyle rule set for a single style string (in-place).</summary>
    static void ApplyOnePlaystyleWeightOverrides(Dictionary<string, double> weights, string? playstyle)
    {
        var ps = NormalizePlaystyle(playstyle);
        if (string.IsNullOrEmpty(ps)) return;

        void Boost(string attr, double factor)
        {
            // Matrix-only: never inject attrs the role does not already weight
            if (weights.TryGetValue(attr, out var w) && w > 0)
                weights[attr] = w * factor;
        }

        if (ps.Contains("holeplayer") || ps == "hole")
        {
            Boost("att_awareness", 1.20);
            Boost("acceleration", 1.15);
            Boost("finishing", 1.15);
        }
        else if (ps.Contains("creativeplaymaker") || ps.Contains("creative"))
        {
            Boost("low_pass", 1.20);
            Boost("lofted_pass", 1.15);
            Boost("tight_possession", 1.15);
        }
        else if (ps.Contains("goalpoacher") || ps.Contains("poacher") || ps.Contains("foxinthebox"))
        {
            Boost("finishing", 1.20);
            Boost("att_awareness", 1.20);
        }
        else if (ps.Contains("anchorman") || ps.Contains("anchor"))
        {
            Boost("def_awareness", 1.20);
            Boost("tackling", 1.20);
            Boost("def_engagement", 1.10);
        }
        else if (ps.Contains("buildup") || ps.Contains("orchestrator") || ps.Contains("deeplying"))
        {
            Boost("low_pass", 1.15);
            Boost("lofted_pass", 1.15);
            Boost("ball_control", 1.10);
        }
        else if (ps.Contains("prolificwinger") || ps.Contains("roamingflank") || ps.Contains("winger"))
        {
            Boost("acceleration", 1.15);
            Boost("speed", 1.10);
            Boost("ball_control", 1.10);
            Boost("finishing", 1.10);
        }
        else if (ps.Contains("defensivefullback") || ps.Contains("fullbackfinish") || ps.Contains("fullback"))
        {
            Boost("def_awareness", 1.15);
            Boost("tackling", 1.10);
            Boost("speed", 1.10);
        }
        else if (ps.Contains("targetman") || ps.Contains("target"))
        {
            Boost("heading", 1.15);
            Boost("physical_contact", 1.15);
            Boost("att_awareness", 1.10);
        }
    }

    /// <summary>
    /// S_base under Option B matrix scoring (no skill term). Matches ScoreDetailed without SkillBonus.
    /// </summary>
    public static double ComputeScoreBase(Player p, string methodology)
    {
        var bd = ScoreDetailed(p, methodology);
        return bd.BaseWeightedScore;
    }

    static string? CategoryForAttribute(string attr)
    {
        foreach (var (cat, members) in Categories)
            if (members.Any(m => m.Equals(attr, StringComparison.OrdinalIgnoreCase)))
                return cat;
        return null;
    }

    public static ScoreBreakdown ScoreDetailed(Player p, string methodology) =>
        ScoreDetailed(p, methodology, original: null, levelsGained: null);

    /// <summary>
    /// Matrix-aligned score (Option B):
    /// auto S/A/B weights, under-target penalty, muted over-cap, required-skill term (±2).
    /// Breakdown is additive: Base (effective) + SkillBonus = TotalFinal.
    /// </summary>
    public static ScoreBreakdown ScoreDetailed(
        Player p,
        string methodology,
        Player? original,
        IReadOnlyDictionary<string, int>? levelsGained)
    {
        var bd = new ScoreBreakdown();
        var weights = GetWeights(methodology);
        if (weights.Count == 0)
        {
            bd.TotalFinalScore = 0;
            return bd;
        }

        // (2) Playstyle bumps on matrix attrs only
        weights = ApplyPlaystyleWeightOverrides(
            new Dictionary<string, double>(weights, StringComparer.OrdinalIgnoreCase), p);

        double totalW = weights.Values.Where(w => w > 0).Sum();
        if (totalW <= 0)
        {
            bd.TotalFinalScore = 0;
            return bd;
        }

        static double R2(double x) => Math.Round(x, 2);

        static string CatOf(string attr)
        {
            if (attr.StartsWith("gk_", StringComparison.OrdinalIgnoreCase)) return "GK";
            return attr switch
            {
                "finishing" or "set_piece" or "curl" or "kicking_power" => "Shooting",
                "low_pass" or "lofted_pass" => "Passing",
                "ball_control" or "dribbling" or "tight_possession" => "Dribbling",
                "tackling" or "aggression" or "def_awareness" or "def_engagement" => "Defending",
                _ => "Physical"
            };
        }

        var catEff = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        double effSum = 0;
        double linearSum = 0;
        double pen = 0;
        double dim = 0;

        foreach (var (attr, w) in weights)
        {
            if (w <= 0) continue;
            if (string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase))
                continue;

            // Score in-match values: manager boost (capped at 99) then card boosters on top, less any
            // weak-foot loss for an inside forward on his natural side
            double v = InMatchValue(p, attr, p.GetAttr(attr)) - WeakFootPenalty(p, methodology, attr);
            string? band = GetAttrBand(methodology, attr);
            if (band == null && Scoring == ScoringModel.Curve && IsRatedOnly(methodology, attr))
                band = RatedBand;
            int t = GetAttrTarget(methodology, attr); // table targets = effective in-match
            double frac = w / totalW;
            double lin = v * frac;
            double eff = (Scoring == ScoringModel.Curve
                ? CurveAttrValue(attr, v, t, band)
                : EffectiveAttrValue(v, t, band)) * frac;
            linearSum += lin;
            effSum += eff;
            if (eff < lin - 1e-12)
            {
                if (v < t) pen += lin - eff;
                else dim += lin - eff;
            }

            string cat = CatOf(attr);
            catEff[cat] = catEff.GetValueOrDefault(cat, 0) + eff;
        }

        bd.BaseShooting = R2(catEff.GetValueOrDefault("Shooting"));
        bd.BasePassing = R2(catEff.GetValueOrDefault("Passing"));
        bd.BaseDribbling = R2(catEff.GetValueOrDefault("Dribbling"));
        bd.BaseDefending = R2(catEff.GetValueOrDefault("Defending"));
        bd.BasePhysical = R2(catEff.GetValueOrDefault("Physical"));
        bd.BaseGk = R2(catEff.GetValueOrDefault("GK"));

        // Base = effective weighted sum (already includes under/over curves)
        bd.BaseWeightedScore = R2(effSum);
        // Diagnostic columns: how much was lost vs raw linear (informational; not subtracted again)
        bd.SubTargetPenalties = R2(-pen);
        bd.DiminishingReturnsDeduction = R2(-dim);
        bd.PhysicalFrameModifier = 0;
        bd.PlaystyleOverrideBonus = 0;
        bd.SynergyBurst = 0;
        bd.SynergyShotLethality = 0;
        bd.SynergyDuelResistance = 0;
        bd.SynergyFinesseCurler = 0;
        bd.SynergyBulldozer = 0;

        double skillTerm = ComputeRequiredSkillTerm(p, methodology);
        // Use pre-train baseline when available so S%/A%/B% match allocation log
        var (sPct, aPct, bPct, wPct) = ComputeProfileCompletionPct(p, methodology, original);
        double completionTerm = wPct * 5.0;
        bd.ProfileSPct = R2(sPct);
        bd.ProfileAPct = R2(aPct);
        bd.ProfileBPct = R2(bPct);
        bd.ProfileCompletionPct = R2(wPct);
        bd.ProfileCompletionScore = R2(completionTerm);
        // SkillBonus column carries skills + profile-completion (completeness of S/A/B)
        bd.SkillBonus = R2(skillTerm + completionTerm);
        bd.ActiveSkillCount = GetRequiredSkills(methodology).Count(sk => HasSkill(p, sk));

        // TotalFinal = effective base + skills + completion (Penalties/Dim are diagnostics only)
        bd.TotalFinalScore = R2(effSum + skillTerm + completionTerm);

        return bd;
    }

    public static double Score(Player p, string methodology) =>
        ScoreDetailed(p, methodology).TotalFinalScore;





    /// <summary>
    /// Training points needed to close every effective S/A/B floor the card can reach (floor stage
    /// only, unlimited budget). Used to show how many points a booster frees.
    /// </summary>
    public int PointsToCloseFloors(Player source, string methodology)
    {
        const int Budget = 999;
        var r = Allocate(source, methodology, Budget, lockedLevels: null, stopAfterFloors: true);
        return Budget - r.PointsAfterProfile;
    }

    public ProgressionResult Allocate(
        Player source,
        string methodology,
        int? pointsOverride = null,
        IReadOnlyDictionary<string, int>? lockedLevels = null,
        bool stopAfterFloors = false,
        IReadOnlyList<ForcedTarget>? forcedTargets = null)
    {
        var player = source.Clone();
        int points = pointsOverride ?? player.ProgressionPoints;
        int pointsStart = points;
        var levels = Categories.Keys.ToDictionary(k => k, _ => 0);
        var log = new List<string>();
        bool isSub = IsSubMethodology(methodology);
        int staminaCap = GetStaminaSoftCap(methodology);

        // Effective P0 (body/skill) then manager-boost → trained floors for allocation
        var baseFloors = GetP0Floors(methodology);
        var effFloors = GetEffectiveP0Floors(source, methodology);
        var allocFloors = GetAllocationFloors(source, methodology);
        log.Add($"--- Manager boost: {ManagerBoost} (threshold {BoostThreshold}; SoftCap trained={SoftCap}, HardCap trained={HardCap}) ---");
        if (source.Boosters is { Count: > 0 })
        {
            foreach (var name in source.Boosters)
            {
                var def = BoosterService.Find(name);
                log.Add(def == null
                    ? $"--- Booster: {name} (unknown, ignored) ---"
                    : $"--- Booster: {def.Name} (+{BoosterService.BonusPerAttribute} {string.Join(", ", def.Attributes)}; added in-match after the 99 cap) ---");
            }
        }
        log.Add("--- Effective P0 Floors (pre-Phase A) ---");
        foreach (var (attr, floor) in allocFloors.OrderBy(kv => kv.Key))
        {
            int bas = baseFloors.GetValueOrDefault(attr, floor);
            int eff = effFloors.GetValueOrDefault(attr, floor);
            string note = bas != eff ? $" (base {bas}→eff {eff})" : "";
            int boost = BoosterService.BonusFor(source, attr);
            if (eff != floor && (ManagerBoost > 0 || boost > 0))
            {
                var why = new List<string>();
                if (ManagerBoost > 0) why.Add($"mgr −{ManagerBoost}");
                if (boost > 0) why.Add($"booster −{boost}");
                note += $" → trained {floor} ({string.Join(", ", why)})";
            }
            log.Add($"  T[{attr}]={floor}{note}");
        }
        var discReasons = DescribeFloorDiscountReasons(source, methodology, baseFloors, effFloors);
        log.Add("--- Floor discount reasons ---");
        if (discReasons.Count == 0)
            log.Add("  (none — base floors unchanged)");
        else
        {
            foreach (var r in discReasons)
                log.Add($"  {r}");
        }

        var baseline = source.Clone();

        // Forced targets (opt-in): this card's override when given, else the role's list. Trained first,
        // before everything else; manual level locks take precedence (the user pinned exact levels).
        string? forcedSource = null;
        var forced = forcedTargets != null
            ? NormalizeForcedTargets(forcedTargets)
            : GetRoleForcedTargets(methodology);
        if (forced.Count > 0)
        {
            string src = forcedTargets != null ? "card" : "role";
            if (lockedLevels != null && lockedLevels.Count > 0)
                log.Add($"--- Forced targets ({src}) skipped: manual level locks are set for this card ---");
            else
            {
                ApplyForcedTargets(player, source, forced, src, ref points, levels, log, staminaCap);
                forcedSource = src;
            }
        }

        // Manual locks: apply user levels first; pin those cats so free pts go to other unmet gaps
        HashSet<string>? pinned = null;
        if (lockedLevels != null && lockedLevels.Count > 0)
        {
            log.Add("--- Manual category locks (exact pins; remaining pts → other categories only) ---");
            ApplyLockedLevels(player, lockedLevels, ref points, levels, log, staminaCap);
            // Pin every key the UI sent (including 0) so reduced/zero cats are never re-bought
            pinned = new HashSet<string>(lockedLevels.Keys, StringComparer.OrdinalIgnoreCase);
        }

        // Strict S→A→B floor closure profile yield, then residual/polish
        AllocateTowardProfile(player, methodology, ref points, levels, log, staminaCap, baseline, pinned);
        int pointsAfterProfile = points;
        if (stopAfterFloors)
            return new ProgressionResult
            {
                Original = source,
                Trained = player,
                Methodology = methodology,
                PointsUsed = pointsStart - points,
                PointsRemaining = points,
                PointsAfterProfile = pointsAfterProfile,
                LevelsGained = new Dictionary<string, int>(levels),
                FinalAttributes = new Dictionary<string, int>(player.Attributes),
                AllocationLog = log,
                ForcedTargetsSource = forcedSource,
            };
        if (points > 0)
        {
            log.Add("  (profile left points — residual will only close open effective floors)");
            AllocateResidual(player, methodology, ref points, levels, log, staminaCap, baseline, pinned);
        }
        AppendAllocationSummary(player, baseline, methodology, points, levels, log);

        var afterBd = ScoreDetailed(player, methodology, source, levels);
        var beforeBd = ScoreDetailed(source, methodology, original: null, levelsGained: null);
        double skillActual = ComputeRequiredSkillTerm(source, methodology);
        double skillAllOwned = ComputeRequiredSkillTermAllOwned(methodology);
        double scoreAllSkills = Math.Round(afterBd.TotalFinalScore - skillActual + skillAllOwned, 2);

        var result = new ProgressionResult
        {
            Original = source,
            Trained = player,
            Methodology = methodology,
            ScoreBefore = beforeBd.TotalFinalScore,
            ScoreAfter = afterBd.TotalFinalScore,
            ScoreAfterAllSkills = scoreAllSkills,
            Breakdown = afterBd,
            PointsUsed = pointsStart - points,
            PointsRemaining = points,
            PointsAfterProfile = pointsAfterProfile,
            DeficitBefore = ComputeDeficit(source, methodology),
            Deficit = ComputeDeficit(player, methodology),
            LevelsGained = new Dictionary<string, int>(levels),
            FinalAttributes = new Dictionary<string, int>(player.Attributes),
            AllocationLog = log,
            IsSubBuild = isSub,
            StaminaSoftCap = staminaCap,
            ForcedTargetsSource = forcedSource,
            SkillFlags = ScanSkillDiagnostics(source, methodology)
        };
        foreach (var flag in result.SkillFlags)
            log.Add(flag);
        result.AllocationLog = log;
        result.GainPerPoint = result.PointsUsed > 0
            ? Math.Round(result.Gain / result.PointsUsed, 4)
            : 0;
        return result;
    }


        /// <summary>Whether one more level of category is legal under soft/hard/stamina rules.</summary>
    private bool CanBuyCategoryLevel(Player player, string category, int staminaCap, bool p0Only)
    {
        if (!Categories.ContainsKey(category)) return false;
        bool allUnderSoft = true;
        bool anyBelowHard = false;
        bool raisesStamina = false;
        foreach (var attr in Categories[category])
        {
            int v = player.GetAttr(attr);
            if (v >= SoftCap) allUnderSoft = false;
            if (v < SoftCap) anyBelowHard = true; // SoftCap is spend ceiling (no 96+)
            if (attr == "stamina") raisesStamina = true;
        }
        if (!anyBelowHard) return false;
        if (p0Only)
        {
            if (!Categories[category].Any(a => player.GetAttr(a) < SoftCap)) return false;
        }
        else if (!allUnderSoft) return false;

        if (raisesStamina || category == "LBS")
        {
            if (player.GetAttr("stamina") + 1 > staminaCap) return false;
        }
        return true;
    }

    /// <summary>
    /// Profile phase: allow +1 if any credit-band member still has unmet floor under SoftCap.
    /// </summary>
    private bool CanBuyForProfileGap(Player player, string methodology, string category, int staminaCap, Player baseline)
    {
        if (!Categories.TryGetValue(category, out var members)) return false;
        var credit = GetCreditBands(player, baseline, methodology);
        if (credit.Count == 0) return false;

        bool raisesStamina = false;
        bool anyGap = false;
        foreach (var attr in members)
        {
            if (attr == "stamina") { raisesStamina = true; continue; }
            string? band = GetAttrBand(methodology, attr);
            if (band == null || !credit.Contains(band)) continue;
            int floor = GetEffectiveAttrTarget(player, methodology, attr);
            if (floor <= 0) continue;
            int v = player.GetAttr(attr);
            if (v < floor && v < SoftCap)
                anyGap = true;
        }
        if (!anyGap) return false;
        if (raisesStamina || category == "LBS")
        {
            if (player.GetAttr("stamina") + 1 > staminaCap) return false;
        }
        return true;
    }

    /// <summary>Allocation yield weight by matrix band.</summary>
    public static double BandYieldWeight(string? band) => band switch
    {
        "S" => 1.00,
        "A" => 0.55,
        "B" => 0.30,
        _ => 0.0
    };

    /// <summary>Sum of unmet points vs *effective* floors for a band (0 if none).</summary>
    public static int BandGapRemaining(Player player, string methodology, string band)
    {
        int sum = 0;
        foreach (var (attr, floor) in GetEffectivePriorityFloors(player, methodology, band))
            sum += Math.Max(0, floor - player.GetAttr(attr));
        return sum;
    }

    /// <summary>
    /// Completion fraction for a band vs baseline snapshot (pre-allocate), using body/skill-adjusted floors.
    /// Hitting a lowered effective P0 counts as full completion for that attribute.
    /// </summary>
    public static double BandCompletionPct(Player current, Player baseline, string methodology, string band)
    {
        var floors = GetEffectivePriorityFloors(current, methodology, band);
        if (floors.Count == 0) return 1.0;
        double baseGap = 0, curGap = 0;
        foreach (var (attr, floor) in floors)
        {
            baseGap += Math.Max(0, floor - baseline.GetAttr(attr));
            curGap += Math.Max(0, floor - current.GetAttr(attr));
        }
        if (baseGap <= 0) return 1.0;
        return Math.Clamp(1.0 - curGap / baseGap, 0.0, 1.0);
    }

    /// <summary>
    /// Absolute closeness to *effective* floors (mean min(1,v/floor)).
    /// When body metrics lower P0, meeting the reduced target yields 100% on that attr.
    /// </summary>
    public static double BandAbsoluteCompletionPct(Player player, string methodology, string band)
    {
        var floors = GetEffectivePriorityFloors(player, methodology, band);
        if (floors.Count == 0) return 1.0;
        double sum = 0;
        foreach (var (attr, floor) in floors)
        {
            if (floor <= 0) { sum += 1; continue; }
            sum += Math.Clamp(player.GetAttr(attr) / (double)floor, 0, 1);
        }
        return sum / floors.Count;
    }

    /// <summary>
    /// True if any category can still raise an unmet floor attr in <paramref name="band"/>
    /// under HardCap (ignores point budget).
    /// </summary>
    public static bool HasBuyableBandGap(Player player, string methodology, string band)
    {
        foreach (var (cat, members) in Categories)
        {
            if (!IsGoalkeeperMethodology(methodology) && cat is "GK1" or "GK2" or "GK3")
                continue;
            if (IsAttackingMethodology(methodology) && cat == "Defending")
                continue;
            foreach (var attr in members)
            {
                if (string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (GetAttrBand(methodology, attr) != band) continue;
                int floor = GetEffectiveAttrTarget(player, methodology, attr);
                if (floor <= 0) continue;
                int v = player.GetAttr(attr);
                if (v < floor && v < SoftCap)
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Profile stage (strict band closure — Phase 1–3):
    /// Stay in S until every effective S floor is met, or no buyable S gap remains (HardCap/role).
    /// Then stay in A until every effective A floor is met or unbuyable.
    /// Then B (and residual after the profile loop).
    /// Family % targets (GetFamilyTargets) are display/scoring only — they do NOT advance stages.
    /// </summary>
    public static string GetProfileStage(Player player, Player baseline, string methodology)
    {
        _ = baseline; // stage is absolute vs effective floors, not baseline %

        // Strict S: any buyable unmet S floor keeps us in S
        if (BandGapRemaining(player, methodology, "S") > 0 && HasBuyableBandGap(player, methodology, "S"))
            return "S";

        // Strict A: only after S is closed or unbuyable
        if (BandGapRemaining(player, methodology, "A") > 0 && HasBuyableBandGap(player, methodology, "A"))
            return "A";

        // B while any buyable B floor remains; else idle B (residual handles polish)
        if (BandGapRemaining(player, methodology, "B") > 0 && HasBuyableBandGap(player, methodology, "B"))
            return "B";

        // Unbuyable leftovers: report the first band that still has a gap (diagnostics)
        if (BandGapRemaining(player, methodology, "S") > 0) return "S";
        if (BandGapRemaining(player, methodology, "A") > 0) return "A";
        return "B";
    }

    /// <summary>Count of effective floor attrs still under target in a band.</summary>
    public static int OpenFloorCount(Player player, string methodology, string band)
    {
        int n = 0;
        foreach (var (attr, floor) in GetEffectivePriorityFloors(player, methodology, band))
        {
            if (floor > 0 && player.GetAttr(attr) < floor)
                n++;
        }
        return n;
    }

    /// <summary>
    /// Formerly boosted A-helpers late in S. Disabled for strict band closure (Phase 3):
    /// within-stage yield uses only current-band floors + finish bias on largest gap.
    /// </summary>
    public static double StageSCategoryBias(Player player, string methodology, string category)
    {
        _ = player; _ = methodology; _ = category;
        return 1.0;
    }

    /// <summary>
    /// Credit bands for current profile stage only (strict: S, or A, or B — never mixed).
    /// </summary>
    public static HashSet<string> GetCreditBands(Player player, Player baseline, string methodology)
    {
        // Phase 3: yield credit only for the active strict stage band.
        // Do not mix S+A or A+B in the same buy decision.
        string stage = GetProfileStage(player, baseline, methodology);
        var bands = new HashSet<string>(StringComparer.Ordinal);
        if (stage == "S")
        {
            if (BandGapRemaining(player, methodology, "S") > 0)
                bands.Add("S");
            return bands;
        }
        if (stage == "A")
        {
            if (BandGapRemaining(player, methodology, "A") > 0)
                bands.Add("A");
            return bands;
        }
        // Stage B
        if (BandGapRemaining(player, methodology, "B") > 0)
            bands.Add("B");
        return bands;
    }

    /// <summary>Diagnostic primary band label (stage-aligned).</summary>
    public static string? GetActiveProfileBand(Player player, string methodology)
    {
        // Without baseline, approximate with absolute gaps
        var baseline = player;
        string stage = GetProfileStage(player, baseline, methodology);
        return stage switch
        {
            "S" when BandGapRemaining(player, methodology, "S") > 0 => "S",
            "A" when BandGapRemaining(player, methodology, "A") > 0 => "A",
            "B" when BandGapRemaining(player, methodology, "B") > 0 => "B",
            _ => BandGapRemaining(player, methodology, "S") > 0 ? "S"
                : BandGapRemaining(player, methodology, "A") > 0 ? "A"
                : BandGapRemaining(player, methodology, "B") > 0 ? "B"
                : null
        };
    }

    /// <summary>Sum of unmet floor points for attrs raised by this category (tie-break).</summary>
    public static int CategoryRawUnmetSum(Player player, string methodology, string category)
    {
        if (!Categories.TryGetValue(category, out var members)) return 0;
        int sum = 0;
        foreach (var attr in members)
        {
            if (string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase))
                continue;
            int floor = GetEffectiveAttrTarget(player, methodology, attr);
            if (floor <= 0) continue;
            sum += Math.Max(0, floor - player.GetAttr(attr));
        }
        return sum;
    }

    /// <summary>
    /// Stage-gated gap closed. P2 late-S bias retained. No absolute-S yield cutoff.
    /// </summary>
    /// <summary>
    /// Within-stage floor-finish bias: prefer categories that attack the largest remaining
    /// effective floor gaps on credit bands (finish floors, do not spread evenly).
    /// </summary>
    public static double CategoryProfileGapClosed(Player player, string methodology, string category, Player? baseline = null)
    {
        if (!Categories.TryGetValue(category, out var members)) return 0;
        baseline ??= player;
        string stage = GetProfileStage(player, baseline, methodology);
        var credit = GetCreditBands(player, baseline, methodology);
        if (credit.Count == 0) return 0;

        // Global max unmet on credit bands (for finish bias)
        int maxUnmetCredit = 0;
        foreach (var band in credit)
        {
            foreach (var (attr, floor) in GetEffectivePriorityFloors(player, methodology, band))
            {
                if (floor <= 0) continue;
                int u = Math.Max(0, floor - player.GetAttr(attr));
                if (u > maxUnmetCredit) maxUnmetCredit = u;
            }
        }

        double closed = 0;
        int catMaxUnmet = 0;
        int floorsTouched = 0;
        foreach (var attr in members)
        {
            if (string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase))
                continue;
            string? band = GetAttrBand(methodology, attr);
            if (band == null || !credit.Contains(band)) continue;
            // Only real S/A/B priority floors — never residual default-80 targets
            var bandFloors = GetEffectivePriorityFloors(player, methodology, band);
            if (!bandFloors.TryGetValue(attr, out int floor) || floor <= 0) continue;
            int v = player.GetAttr(attr);
            int unmet = Math.Max(0, floor - v);
            if (unmet <= 0) continue;
            floorsTouched++;
            if (unmet > catMaxUnmet) catMaxUnmet = unmet;

            // Near-finish urgency + deep-gap finish bias
            double urgency = unmet <= 2 ? 1.55 : unmet <= 4 ? 1.30 : 1.0;
            double bandW = BandYieldWeight(band);
            if (stage == "S" && band == "S") bandW *= 1.35;
            if (stage == "A" && band == "A") bandW *= 1.40;
            if (stage == "B" && band == "B") bandW *= 1.20;

            // Prefer closing the largest remaining gaps (finish one floor over spreading)
            double finishBias = 1.0;
            if (maxUnmetCredit > 0 && (stage is "S" or "A"))
                finishBias = 1.0 + 0.85 * (unmet / (double)maxUnmetCredit);

            closed += bandW * Math.Min(1, unmet) * urgency * finishBias;
        }
        if (closed <= 1e-12) return 0;

        // Extra boost when this cat uniquely attacks the single largest gap
        if (maxUnmetCredit > 0 && catMaxUnmet >= maxUnmetCredit && (stage is "S" or "A"))
            closed *= 1.25;

        if (stage == "S")
            closed *= StageSCategoryBias(player, methodology, category);
        return closed;
    }

    /// <summary>
    /// Spend points to reach at least the requested levels per category (SoftCap-safe).
    /// Further profile/residual allocation may add more levels on top.
    /// </summary>
    /// <summary>True when the attribute belongs to at least one training category.</summary>
    public static bool IsTrainableAttribute(string? attr) =>
        !string.IsNullOrWhiteSpace(attr)
        && Categories.Values.Any(m => m.Contains(attr.Trim(), StringComparer.OrdinalIgnoreCase));

    static IReadOnlyList<ForcedTarget> NormalizeForcedTargets(IEnumerable<ForcedTarget>? list) =>
        ForcedTarget.Normalize(list, IsTrainableAttribute);

    /// <summary>The role's forced targets (normalized; empty for every built-in role).</summary>
    public static IReadOnlyList<ForcedTarget> GetRoleForcedTargets(string methodology) =>
        RoleRegistry.TryGet(methodology, out var role) && role.ForcedTargets is { Length: > 0 } list
            ? NormalizeForcedTargets(list)
            : Array.Empty<ForcedTarget>();

    /// <summary>
    /// Forced targets: in order, buy levels in the cheapest category containing each attribute until its
    /// in-match value (manager boost + boosters) reaches the target, or caps/points stop it. Levels raise
    /// members up to HardCap (the user asked for this attribute explicitly), and count for later targets
    /// and for the normal pipeline that runs afterwards (costs continue from these levels).
    /// </summary>
    private void ApplyForcedTargets(
        Player player,
        Player source,
        IReadOnlyList<ForcedTarget> forced,
        string sourceLabel,
        ref int points,
        Dictionary<string, int> levels,
        List<string> log,
        int staminaCap)
    {
        log.Add($"--- Forced targets ({sourceLabel}) ---");
        foreach (var ft in forced)
        {
            var attr = ft.Attribute;
            var cats = CategoryDisplayOrder
                .Where(c => Categories.TryGetValue(c, out var m) && m.Contains(attr, StringComparer.OrdinalIgnoreCase))
                .ToList();
            int startTrained = player.GetAttr(attr);
            int startIn = InMatchValue(source, attr, startTrained);
            if (cats.Count == 0)
            {
                log.Add($"  {attr}: not trainable — skipped");
                continue;
            }
            if (startIn >= ft.Target)
            {
                log.Add($"  {attr}: already {startIn} in-match (target {ft.Target})");
                continue;
            }
            int trainedTarget = Math.Min(99, TrainedTargetFor(source, attr, ft.Target));
            var bought = new Dictionary<string, int>(StringComparer.Ordinal);
            int spent = 0;
            string? stop = null;
            while (player.GetAttr(attr) < trainedTarget)
            {
                if (player.GetAttr(attr) >= HardCap) { stop = "stopped at HardCap"; break; }
                string? best = null;
                int bestCost = int.MaxValue;
                string? blocked = null;
                foreach (var cat in cats)
                {
                    var members = Categories[cat];
                    if (members.Any(a => !string.Equals(a, "stamina", StringComparison.OrdinalIgnoreCase)
                                         && player.GetAttr(a) >= HardCap))
                    {
                        blocked = $"{cat} has an attribute at HardCap";
                        continue;
                    }
                    bool raisesStamina = cat == "LBS" || members.Contains("stamina");
                    if (raisesStamina && player.GetAttr("stamina") + 1 > staminaCap)
                    {
                        blocked = "stamina cap";
                        continue;
                    }
                    int cost = CostToBuyNextLevel(levels.GetValueOrDefault(cat, 0));
                    if (cost < bestCost) { best = cat; bestCost = cost; }
                }
                if (best == null) { stop = $"stopped: {blocked ?? "cap"}"; break; }
                if (bestCost > points) { stop = "ran out of points"; break; }
                foreach (var a in Categories[best])
                {
                    int cur = player.GetAttr(a);
                    if (cur < HardCap) player.SetAttr(a, cur + 1);
                }
                points -= bestCost;
                levels[best] = levels.GetValueOrDefault(best, 0) + 1;
                bought[best] = bought.GetValueOrDefault(best, 0) + 1;
                spent += bestCost;
            }
            int endIn = InMatchValue(source, attr, player.GetAttr(attr));
            if (stop == null && endIn < ft.Target) stop = $"highest possible in-match is {endIn}";
            string buys = bought.Count == 0
                ? "no levels bought"
                : string.Join(", ", bought.Select(kv => $"{kv.Key} +{kv.Value}")) + $", {spent} pts";
            log.Add(stop == null
                ? $"  {attr}: {startIn} → {endIn} in-match ({buys}; pts left={points})"
                : $"  {attr}: {startIn} → {endIn} in-match (target {ft.Target}: {stop}; {buys}; pts left={points})");
        }
    }

    private void ApplyLockedLevels(
        Player player,
        IReadOnlyDictionary<string, int> lockedLevels,
        ref int points,
        Dictionary<string, int> levels,
        List<string> log,
        int staminaCap)
    {
        foreach (var cat in CategoryDisplayOrder)
        {
            if (!lockedLevels.TryGetValue(cat, out int want) || want <= 0) continue;
            if (!Categories.ContainsKey(cat)) continue;
            while (levels.GetValueOrDefault(cat, 0) < want)
            {
                if (!CanBuyCategoryLevel(player, cat, staminaCap, p0Only: true))
                {
                    log.Add($"  {cat}: lock stopped at {levels.GetValueOrDefault(cat, 0)}/{want} (cap/gate)");
                    break;
                }
                int cost = CostToBuyNextLevel(levels.GetValueOrDefault(cat, 0));
                if (cost > points)
                {
                    log.Add($"  {cat}: lock stopped at {levels.GetValueOrDefault(cat, 0)}/{want} (pts)");
                    break;
                }
                foreach (var attr in Categories[cat])
                {
                    int cur = player.GetAttr(attr);
                    if (cur < SoftCap)
                        player.SetAttr(attr, cur + 1);
                }
                points -= cost;
                levels[cat] = levels.GetValueOrDefault(cat, 0) + 1;
            }
            if (levels.GetValueOrDefault(cat, 0) > 0)
                log.Add($"  {cat} locked → {levels[cat]} (pts left={points})");
        }
    }

    private void AllocateTowardProfile(
        Player player,
        string methodology,
        ref int points,
        Dictionary<string, int> levels,
        List<string> log,
        int staminaCap,
        Player baseline,
        HashSet<string>? pinnedCategories = null)
    {
        var (sT, aT, bT) = GetFamilyTargets(methodology);
        log.Add($"--- Profile gap yield (stages S≥{Pct(sT)} → A≥{Pct(aT)} → B≥{Pct(bT)}) ---");
        string prevStage = "";
        foreach (var band in new[] { "S", "A", "B" })
        {
            var floors = GetEffectivePriorityFloors(player, methodology, band);
            if (floors.Count == 0) continue;
            log.Add($"  Band {band}: " + string.Join(", ", floors.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}≥{kv.Value}")));
        }

        bool isGk = IsGoalkeeperMethodology(methodology);
        bool isAttack = IsAttackingMethodology(methodology);
        const int maxIter = 500;
        int iter = 0;

        while (points > 0 && iter++ < maxIter)
        {
            string stageNow = GetProfileStage(player, baseline, methodology);
            if (stageNow != prevStage)
            {
                double sAbs = BandAbsoluteCompletionPct(player, methodology, "S");
                double aAbs = BandAbsoluteCompletionPct(player, methodology, "A");
                double bAbs = BandAbsoluteCompletionPct(player, methodology, "B");
                double sP = BandCompletionPct(player, baseline, methodology, "S");
                double aP = BandCompletionPct(player, baseline, methodology, "A");
                int sOpen = OpenFloorCount(player, methodology, "S");
                int aOpen = OpenFloorCount(player, methodology, "A");
                int bOpen = OpenFloorCount(player, methodology, "B");
                int sTot = GetEffectivePriorityFloors(player, methodology, "S").Count;
                int aTot = GetEffectivePriorityFloors(player, methodology, "A").Count;
                int bTot = GetEffectivePriorityFloors(player, methodology, "B").Count;
                log.Add(
                    $"  Stage → {stageNow} (strict) | " +
                    $"S {sTot - sOpen}/{sTot} closed, A {aTot - aOpen}/{aTot} closed, B {bTot - bOpen}/{bTot} closed | " +
                    $"open S={sOpen} A={aOpen} B={bOpen}" +
                    $" | abs S={Pct(sAbs)} A={Pct(aAbs)} B={Pct(bAbs)} | prog S={Pct(sP)} A={Pct(aP)} (display % only)");
                // Open effective floors on credit bands (diagnosis)
                var openDiag = new List<string>();
                foreach (var band in GetCreditBands(player, baseline, methodology).OrderBy(b => b))
                {
                    foreach (var (attr, floor) in GetEffectivePriorityFloors(player, methodology, band).OrderBy(kv => kv.Key))
                    {
                        int v = player.GetAttr(attr);
                        if (v < floor)
                            openDiag.Add($"{attr}={v}<{floor}[{band}]");
                    }
                }
                if (openDiag.Count > 0)
                    log.Add("  Open floors: " + string.Join("; ", openDiag));
                prevStage = stageNow;
            }

            string? best = null;
            double bestYield = 0;
            int bestCost = int.MaxValue;
            int bestRaw = 0;
            double bestClosed = 0;

            foreach (var cat in Categories.Keys.OrderBy(c => c))
            {
                if (!isGk && cat is "GK1" or "GK2" or "GK3") continue;
                if (isAttack && cat == "Defending") continue;
                // Hard pin: user-set category levels are exact — never buy more even if a floor stays unmet
                if (pinnedCategories != null && pinnedCategories.Contains(cat)) continue;

                int cost = CostToBuyNextLevel(levels[cat]);
                if (cost > points || cost <= 0) continue;
                // p0Only=true: allow buy while any member under SoftCap
                if (!CanBuyForProfileGap(player, methodology, cat, staminaCap, baseline)) continue;

                double closed = CategoryProfileGapClosed(player, methodology, cat, baseline);
                if (closed <= 1e-12) continue;

                double yield = closed / cost;
                int raw = CategoryRawUnmetSum(player, methodology, cat);

                bool better = yield > bestYield + 1e-12
                    || (Math.Abs(yield - bestYield) < 1e-12 && raw > bestRaw)
                    || (Math.Abs(yield - bestYield) < 1e-12 && raw == bestRaw && cost < bestCost)
                    || (Math.Abs(yield - bestYield) < 1e-12 && raw == bestRaw && cost == bestCost &&
                        (best == null || string.CompareOrdinal(cat, best) < 0));

                if (better)
                {
                    bestYield = yield;
                    bestCost = cost;
                    bestRaw = raw;
                    bestClosed = closed;
                    best = cat;
                }
            }

            if (best == null) break;

            int buyCost = CostToBuyNextLevel(levels[best]);
            foreach (var attr in Categories[best])
            {
                int cur = player.GetAttr(attr);
                if (cur < SoftCap)
                    player.SetAttr(attr, cur + 1);
            }
            points -= buyCost;
            levels[best]++;
            // Annotate which priority floors this buy moves (diagnosis)
            var moved = new List<string>();
            foreach (var attr in Categories[best])
            {
                if (attr == "stamina") continue;
                string? band = GetAttrBand(methodology, attr);
                if (band is not ("S" or "A" or "B")) continue;
                var bf = GetEffectivePriorityFloors(player, methodology, band);
                // player already incremented — show post value
                if (!bf.TryGetValue(attr, out int fl) || fl <= 0) continue;
                int v = player.GetAttr(attr);
                if (v - 1 < fl) // was under floor before this +1
                    moved.Add($"{attr}={v}/{fl}[{band}]");
            }
            string movedNote = moved.Count > 0 ? $", floors [{string.Join(", ", moved)}]" : "";
            log.Add($"  {best} +1 (yield {bestYield:F3}, closed {bestClosed:F2}, cost {buyCost}, levels={levels[best]}, pts left={points}{movedNote})");
        }

        if (points > 0)
        {
            string why = DiagnoseProfileStop(player, methodology, points, levels, staminaCap, baseline, pinnedCategories);
            log.Add($"  Profile phase stopped with {points} pts ({why}).");
        }
    }

    /// <summary>
    /// Role residual "sink" attributes for spare points after S/A/B (attackers â†’ ball retention,
    /// defenders â†’ counters/duels); they also get the 7% residual score weight.
    /// Data: <see cref="RoleRegistry"/>. Stamina is never the reason to buy a category.
    /// </summary>
    public static string[] GetResidualPreferAttrs(string methodology)
    {
        if (RoleRegistry.TryGet(methodology, out var role))
            return (string[])role.ResidualSinks.Clone();
        // Unregistered (legacy) names: generic possession + mobility sinks
        return new[]
        {
            "physical_contact",
            "ball_control", "tight_possession", "dribbling", "balance",
            "acceleration", "speed", "low_pass"
        };
    }


    /// <summary>End-of-build summary: band completion + stranded points explanation.</summary>
    private void AppendAllocationSummary(
        Player player,
        Player baseline,
        string methodology,
        int pointsLeft,
        Dictionary<string, int> levels,
        List<string> log)
    {
        log.Add("--- Allocation summary ---");
        var (sT, aT, bT) = GetFamilyTargets(methodology);
        log.Add($"  Family targets (display/score only): S≥{Pct(sT)} A≥{Pct(aT)} B≥{Pct(bT)} ({GetRoleFamily(methodology)})");
        log.Add("  Stage gate: strict floor closure (S all closed → A all closed → B), not family %.");
        foreach (var band in new[] { "S", "A", "B" })
        {
            var baseBand = GetPriorityFloors(methodology, band);
            var floors = GetEffectivePriorityFloors(player, methodology, band);
            if (floors.Count == 0) continue;
            int met = 0;
            var missing = new List<string>();
            var metEff = new List<string>();
            foreach (var (attr, floor) in floors.OrderBy(kv => kv.Key))
            {
                int v = player.GetAttr(attr);
                int bas = baseBand.GetValueOrDefault(attr, floor);
                string effNote = bas != floor ? $" (eff; base {bas})" : "";
                if (v >= floor)
                {
                    met++;
                    if (bas != floor)
                        metEff.Add($"{attr}={v}≥{floor}{effNote}");
                }
                else
                    missing.Add($"{attr}={v}<{floor}{effNote}");
            }
            double pct = BandAbsoluteCompletionPct(player, methodology, band);
            double tgt = band switch { "S" => sT, "A" => aT, _ => bT };
            // Phase 5: ✓ only when every effective floor is met (strict), not when % ≥ family target
            bool floorsComplete = missing.Count == 0;
            string miss;
            if (floorsComplete)
                miss = metEff.Count > 0
                    ? "complete · " + string.Join("; ", metEff)
                    : "complete";
            else
                miss = string.Join("; ", missing);
            string hit = floorsComplete ? "✓" : "·";
            string pctNote = floorsComplete
                ? $"{Pct(pct)}"
                : $"{Pct(pct)} (family display target {Pct(tgt)})";
            log.Add($"  Band {band}: {met}/{floors.Count} floors — {pctNote} {hit} — {miss}");
        }

        var spent = levels.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key)
            .Select(kv => $"{kv.Key}:{kv.Value}");
        log.Add($"  Levels: {string.Join(", ", spent)}");
        log.Add($"  Points left: {pointsLeft}");

        if (pointsLeft > 0)
        {
            int minCost = int.MaxValue;
            string? cheapest = null;
            foreach (var cat in Categories.Keys)
            {
                int c = CostToBuyNextLevel(levels.GetValueOrDefault(cat, 0));
                if (c > pointsLeft) continue;
                // Only count categories that could still move something under SoftCap
                bool useful = Categories[cat].Any(a =>
                    a != "stamina" && player.GetAttr(a) < SoftCap);
                if (!useful) continue;
                if (c < minCost) { minCost = c; cheapest = cat; }
            }
            if (minCost == int.MaxValue || pointsLeft < minCost)
                log.Add($"  Stranded: {pointsLeft} pt(s) — next useful buy costs {(minCost == int.MaxValue ? "n/a" : minCost.ToString())} ({cheapest ?? "none"}) under tier/caps.");
            else
                log.Add($"  Stranded: {pointsLeft} pt(s) — role filters or caps blocked remaining spends.");
        }
        else
            log.Add("  Stranded: none (full spend).");
    }

    /// <summary>
    /// Phase 4 residual (after strict S→A→B profile loop):
    /// 1) Floor-close only: categories that still raise an unmet effective S/A/B floor under SoftCap.
    ///    Band priority S (3) &gt; A (2) &gt; B (1) — finish earlier-band leftovers before pure B.
    /// 2) If no affordable floor-close remains → residual polish (AllocateResidualPolish).
    /// 3) GK never buys outfield categories.
    /// </summary>
    private void AllocateResidual(
        Player player,
        string methodology,
        ref int points,
        Dictionary<string, int> levels,
        List<string> log,
        int staminaCap,
        Player baseline,
        HashSet<string>? pinnedCategories = null)
    {
        bool isGk = IsGoalkeeperMethodology(methodology);
        bool isAttack = IsAttackingMethodology(methodology);

        // Snapshot open effective floors for audit
        var openFloors = new List<string>();
        foreach (var band in new[] { "S", "A", "B" })
        {
            foreach (var (attr, floor) in GetEffectivePriorityFloors(player, methodology, band).OrderBy(kv => kv.Key))
            {
                int v = player.GetAttr(attr);
                if (v < floor && v < SoftCap)
                    openFloors.Add($"{attr}={v}<{floor}[{band}]");
            }
        }

        log.Add("--- Residual (strict: open effective floors only) ---");
        if (openFloors.Count == 0)
            log.Add("  Open floors: none — floor-close residual idle; polish may still spend under SoftCap.");
        else
            log.Add("  Open floors: " + string.Join("; ", openFloors));

        const int maxIter = 500;
        int iter = 0;
        int buys = 0;
        while (points > 0 && iter++ < maxIter)
        {
            string? best = null;
            double bestScore = double.MinValue;
            int bestCost = int.MaxValue;
            double bestClose = 0;
            // Prefer residual buys that close S/A floors over pure-B when both are affordable
            int bestBandPri = 0; // 3=S, 2=A, 1=B
            string bestAttrs = "";
            bool bestPinOverride = false;

            foreach (var cat in Categories.Keys.OrderBy(c => c))
            {
                if (!isGk && cat is "GK1" or "GK2" or "GK3") continue;
                if (isGk && cat is "Defending" or "Dribbling" or "Shooting" or "Passing" or "Dexterity") continue;
                if (isAttack && cat == "Defending") continue;
                bool isPinned = pinnedCategories != null && pinnedCategories.Contains(cat);

                int cost = CostToBuyNextLevel(levels.GetValueOrDefault(cat, 0));
                if (cost > points || cost <= 0) continue;

                if (cat == "LBS")
                {
                    int spd = player.GetAttr("speed");
                    int kp = player.GetAttr("kicking_power");
                    if (spd >= SoftCap && kp >= SoftCap) continue;
                }

                bool raisesStamina = cat == "LBS" || Categories[cat].Contains("stamina");
                if (raisesStamina && player.GetAttr("stamina") + 1 > staminaCap)
                    continue;

                // Only real S/A/B priority floors (never residual default-80 targets)
                double floorClose = 0;
                int bandPri = 0;
                var closedNames = new List<string>();
                foreach (var attr in Categories[cat])
                {
                    if (string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase)) continue;
                    string? band = GetAttrBand(methodology, attr);
                    if (band is not ("S" or "A" or "B")) continue;
                    var bandFloors = GetEffectivePriorityFloors(player, methodology, band);
                    if (!bandFloors.TryGetValue(attr, out int floor) || floor <= 0) continue;
                    int v = player.GetAttr(attr);
                    if (v >= floor || v >= SoftCap) continue;
                    int pri = band switch { "S" => 3, "A" => 2, "B" => 1, _ => 0 };
                    if (pri > bandPri) bandPri = pri;
                    double bandW = band switch { "S" => 1.5, "A" => 1.35, "B" => 1.0, _ => 0.5 };
                    int unmet = floor - v;
                    double urg = unmet <= 2 ? 1.55 : unmet <= 4 ? 1.30 : 1.0;
                    floorClose += bandW * Math.Min(1, unmet) * urg;
                    closedNames.Add($"{attr}({v}→{Math.Min(SoftCap, v + 1)}/{floor})[{band}]");
                }

                if (floorClose <= 1e-12) continue; // does not close any real priority floor
                // Pin allowed only as override when it still closes open floors

                // GK: category must touch a GK matrix attr with an open floor (extra safety)
                if (isGk)
                {
                    bool touchesGk = Categories[cat].Any(a =>
                    {
                        if (a is not ("gk_awareness" or "gk_reflexes" or "gk_reach"
                            or "gk_catching" or "gk_parrying" or "jumping"))
                            return false;
                        string? band = GetAttrBand(methodology, a);
                        if (band is not ("S" or "A" or "B")) return false;
                        var bf = GetEffectivePriorityFloors(player, methodology, band);
                        if (!bf.TryGetValue(a, out int fl) || fl <= 0) return false;
                        int v = player.GetAttr(a);
                        return v < fl && v < SoftCap;
                    });
                    if (!touchesGk) continue;
                }

                double score = floorClose / cost;
                if (isPinned) score *= 0.92; // prefer unpinned when comparable
                // Band priority first: affordable A (or S) floor-close beats pure-B even at worse yield/cost
                bool better = bandPri > bestBandPri
                    || (bandPri == bestBandPri && score > bestScore + 1e-9)
                    || (bandPri == bestBandPri && Math.Abs(score - bestScore) < 1e-9 && floorClose > bestClose)
                    || (bandPri == bestBandPri && Math.Abs(score - bestScore) < 1e-9 && Math.Abs(floorClose - bestClose) < 1e-12 && cost < bestCost)
                    || (bandPri == bestBandPri && Math.Abs(score - bestScore) < 1e-9 && Math.Abs(floorClose - bestClose) < 1e-12 && cost == bestCost
                        && (best == null || string.CompareOrdinal(cat, best) < 0));

                if (better)
                {
                    bestScore = score;
                    bestCost = cost;
                    bestClose = floorClose;
                    bestBandPri = bandPri;
                    best = cat;
                    bestPinOverride = isPinned;
                    bestAttrs = string.Join(",", closedNames) + (isPinned ? " [pin-override]" : "");
                }
            }

            if (best == null)
            {
                // Explain strand: open floors vs next costs + pin blocks
                if (openFloors.Count > 0)
                {
                    int minCost = int.MaxValue;
                    string? minCat = null;
                    var pinBlocked = new List<string>();
                    var costNotes = new List<string>();
                    foreach (var cat in Categories.Keys.OrderBy(c => c))
                    {
                        if (!isGk && cat is "GK1" or "GK2" or "GK3") continue;
                        if (isGk && cat is "Defending" or "Dribbling" or "Shooting" or "Passing" or "Dexterity") continue;
                        if (isAttack && cat == "Defending") continue;

                        bool closes = false;
                        foreach (var attr in Categories[cat])
                        {
                            if (string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase)) continue;
                            string? band = GetAttrBand(methodology, attr);
                            if (band is not ("S" or "A" or "B")) continue;
                            var bf = GetEffectivePriorityFloors(player, methodology, band);
                            if (!bf.TryGetValue(attr, out int fl) || fl <= 0) continue;
                            int v = player.GetAttr(attr);
                            if (v < fl && v < SoftCap) { closes = true; break; }
                        }
                        if (!closes) continue;

                        int cost = CostToBuyNextLevel(levels.GetValueOrDefault(cat, 0));
                        bool pinned = pinnedCategories != null && pinnedCategories.Contains(cat);
                        if (pinned)
                            pinBlocked.Add($"{cat}(lvl={levels.GetValueOrDefault(cat, 0)}, nextCost={cost})");
                        costNotes.Add($"{cat}:cost={cost}{(pinned ? "/PINNED" : "")}");
                        if (cost > 0 && cost < minCost)
                        {
                            minCost = cost;
                            minCat = cat + (pinned ? " [pinned]" : "");
                        }
                    }
                    if (pinBlocked.Count > 0)
                        log.Add($"  Pin-blocked floor paths: {string.Join("; ", pinBlocked.Take(8))}");
                    if (costNotes.Count > 0)
                        log.Add($"  Floor-close candidates: {string.Join("; ", costNotes.Take(8))}");
                    if (minCat != null && minCost > points)
                        log.Add($"  Residual strand: {points} pt(s) left; next floor-closing buy is {minCat} cost {minCost} (open: {string.Join("; ", openFloors.Take(6))}) — polish restricted to open-floor categories only (no pure overshoot).");
                    else
                        log.Add($"  Residual strand: {points} pt(s) left; no affordable floor-closing category (open: {string.Join("; ", openFloors.Take(6))}) — polish restricted to open-floor categories only (no pure overshoot).");
                }
                else
                    log.Add($"  Residual strand: {points} pt(s) left; no open effective floors.");
                break;
            }

            int buyCost = CostToBuyNextLevel(levels.GetValueOrDefault(best, 0));
            foreach (var attr in Categories[best])
            {
                int cur = player.GetAttr(attr);
                if (cur < SoftCap)
                    player.SetAttr(attr, cur + 1);
            }
            points -= buyCost;
            levels[best] = levels.GetValueOrDefault(best, 0) + 1;
            buys++;
            string pinNote = bestPinOverride ? " [pin-override]" : "";
            log.Add($"  {best} +1 (floor-close {bestClose:F2}, bandPri={bestBandPri}, [{bestAttrs}], cost {buyCost}, levels={levels[best]}, pts left={points}){pinNote}");

            // Refresh open-floor snapshot for next iter diagnostics
            openFloors.Clear();
            foreach (var band in new[] { "S", "A", "B" })
            {
                foreach (var (attr, floor) in GetEffectivePriorityFloors(player, methodology, band).OrderBy(kv => kv.Key))
                {
                    int v = player.GetAttr(attr);
                    if (v < floor && v < SoftCap)
                        openFloors.Add($"{attr}={v}<{floor}[{band}]");
                }
            }
        }

        if (buys == 0 && points > 0 && !log.Any(l => l.Contains("Residual strand", StringComparison.Ordinal)))
            log.Add($"  Residual strand: {points} pt(s) left; no floor-closing buys executed.");

        // Post-floor polish: spend leftovers on real S/A/B priority attrs under SoftCap
        // (even past floor). GK restricted to GK matrix only.
        if (points > 0)
            AllocateResidualPolish(player, methodology, ref points, levels, log, staminaCap, pinnedCategories);
    }

    /// <summary>
    /// Phase 4 polish: if any effective S/A/B floor is still open, only categories that
    /// advance those floors may buy (a poacher's last 1 point stranded when the next cost &gt; budget).
    /// When all floors are met, balanced overshoot toward HardCap 99 (typical for goalkeepers).
    /// </summary>
    private void AllocateResidualPolish(
        Player player,
        string methodology,
        ref int points,
        Dictionary<string, int> levels,
        List<string> log,
        int staminaCap,
        HashSet<string>? pinnedCategories)
    {
        bool isGk = IsGoalkeeperMethodology(methodology);
        bool isAttack = IsAttackingMethodology(methodology);
        int polishCap = HardCap; // trained max under manager boost; category stalls at HardCap

        static bool IsGkMatrixAttr(string a) =>
            a is "gk_awareness" or "gk_reflexes" or "gk_reach"
                or "gk_catching" or "gk_parrying" or "jumping";

        // All priority floors for this role
        var priorityAttrs = new List<(string attr, int floor, string band)>();
        foreach (var band in new[] { "S", "A", "B" })
        {
            foreach (var (attr, floor) in GetEffectivePriorityFloors(player, methodology, band))
            {
                if (floor <= 0) continue;
                if (string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase)) continue;
                if (isGk && !IsGkMatrixAttr(attr)) continue;
                priorityAttrs.Add((attr, floor, band));
            }
        }

        // Position-family spare sinks (GetResidualPreferAttrs) for 1–2 pt leftovers
        var preferSet = new HashSet<string>(GetResidualPreferAttrs(methodology), StringComparer.OrdinalIgnoreCase);
        var family = GetRoleFamily(methodology);

        bool HasPolishRoom(string attr)
        {
            if (string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase)) return false;
            if (isGk && !IsGkMatrixAttr(attr)) return false;
            int v = player.GetAttr(attr);
            if (v >= polishCap) return false;
            // Priority P0 attrs always eligible; prefer-list attrs are family sinks
            if (priorityAttrs.Any(p => p.attr == attr)) return true;
            if (preferSet.Contains(attr)) return true;
            return false;
        }

        // Category is blocked if any non-stamina member is already at HardCap (game rule)
        bool CategoryBlockedByHardCap(string cat)
        {
            if (!Categories.TryGetValue(cat, out var members)) return true;
            return members.Any(a =>
                !string.Equals(a, "stamina", StringComparison.OrdinalIgnoreCase)
                && player.GetAttr(a) >= HardCap);
        }

        // Median overshoot among priority attrs (for balanced lift)
        double MedianOvershoot()
        {
            var overs = new List<int>();
            foreach (var (attr, floor, _) in priorityAttrs)
            {
                int v = player.GetAttr(attr);
                overs.Add(Math.Max(0, v - floor));
            }
            if (overs.Count == 0) return 0;
            overs.Sort();
            int mid = overs.Count / 2;
            return overs.Count % 2 == 1
                ? overs[mid]
                : (overs[mid - 1] + overs[mid]) / 2.0;
        }

        double PolishScore(string cat, out string attrsNote, out int lagHits)
        {
            attrsNote = "";
            lagHits = 0;
            if (!Categories.TryGetValue(cat, out var members)) return 0;
            double med = MedianOvershoot();
            double score = 0;
            var notes = new List<string>();
            foreach (var attr in members)
            {
                if (!HasPolishRoom(attr)) continue;
                int v = player.GetAttr(attr);
                bool isPref = preferSet.Contains(attr);
                var pEntry = priorityAttrs.FirstOrDefault(p => p.attr == attr);
                bool isPrio = pEntry.attr != null;
                int floor = isPrio ? pEntry.floor : SoftCap; // prefer-only: reference SoftCap
                string band = isPrio ? pEntry.band : "pref";
                int over = v - floor;
                double bandW = band switch { "S" => 1.4, "A" => 1.2, "B" => 1.0, "pref" => 0.9, _ => 0.5 };
                if (isPref) bandW *= 1.35; // family sink bias for spare pts

                if (isPrio && v < floor)
                {
                    lagHits += 3;
                    score += bandW * 3.0 * Math.Min(1, floor - v);
                    notes.Add($"{attr}={v}/{floor}[{band}]");
                }
                else if (isPrio && over < med - 0.25)
                {
                    lagHits += 2;
                    score += bandW * 2.0 * (med - over + 0.5);
                    notes.Add($"{attr}={v}(+{over}<med{med:F0})[{band}]");
                }
                else if (isPref)
                {
                    lagHits += 1;
                    score += bandW * 1.1;
                    notes.Add($"{attr}={v}<{polishCap}[{family}-sink]");
                }
                else
                {
                    score += bandW * 0.25;
                    notes.Add($"{attr}={v}(+{over})[{band}]");
                }
            }
            attrsNote = string.Join(",", notes);
            return score;
        }

        bool floorsComplete = priorityAttrs.Count > 0 && priorityAttrs.All(p => player.GetAttr(p.attr) >= p.floor);
        bool anyOpenFloor = priorityAttrs.Any(p => player.GetAttr(p.attr) < p.floor);
        // Relax pins when floors are complete (overshoot) OR still open (don't strand pinned builds)
        bool ignorePins = floorsComplete || anyOpenFloor;

        bool anyRoom = Categories.Keys.Any(cat =>
        {
            if (!isGk && cat is "GK1" or "GK2" or "GK3") return false;
            if (isGk && cat is "Defending" or "Dribbling" or "Shooting" or "Passing" or "Dexterity") return false;
            if (isAttack && cat == "Defending") return false;
            if (!ignorePins && pinnedCategories != null && pinnedCategories.Contains(cat)) return false;
            if (CategoryBlockedByHardCap(cat)) return false;
            return Categories[cat].Any(HasPolishRoom);
        });

        if (!anyRoom)
        {
            if (points > 0)
            {
                var blocked = new List<string>();
                if (pinnedCategories is { Count: > 0 })
                    blocked.Add("pins=[" + string.Join(",", pinnedCategories) + "]");
                foreach (var cat in Categories.Keys.OrderBy(c => c).Take(12))
                {
                    if (CategoryBlockedByHardCap(cat))
                        blocked.Add($"{cat}:HardCap");
                }
                log.Add($"  Residual polish: no HardCap room on priority/prefer attrs — strand {points} pt(s). Reasons: {string.Join("; ", blocked.Take(8))}");
            }
            return;
        }

        log.Add("--- Residual polish (balanced overshoot ≤99) ---");
        log.Add($"  Polish budget: {points} pt(s); even lifts above P0 (median overshoot target); HardCap={HardCap}.");
        log.Add($"  Family={family}; sinks=[{string.Join(", ", preferSet.Take(8))}]");
        if (ignorePins && pinnedCategories is { Count: > 0 })
            log.Add(floorsComplete
                ? "  Pins relaxed for polish (all priority floors already met)."
                : "  Pins relaxed for polish (open floors remain — avoid stranding pinned builds).");
        // While any S/A/B floor is still open, do not spend polish on unrelated overshoot/sinks
        if (anyOpenFloor)
            log.Add("  Open floors remain — polish restricted to categories that advance open floors (no pure overshoot / no family sinks).");

        bool CategoryTouchesOpenFloor(string cat)
        {
            foreach (var attr in Categories[cat])
            {
                if (string.Equals(attr, "stamina", StringComparison.OrdinalIgnoreCase)) continue;
                var hit = priorityAttrs.FirstOrDefault(p => p.attr == attr);
                if (hit.attr == null) continue;
                if (player.GetAttr(attr) < hit.floor) return true;
            }
            return false;
        }

        const int maxIter = 400;
        int iter = 0;
        int polishBuys = 0;
        while (points > 0 && iter++ < maxIter)
        {
            string? best = null;
            double bestScore = double.MinValue;
            int bestCost = int.MaxValue;
            int bestLag = -1;
            string bestNote = "";

            foreach (var cat in Categories.Keys.OrderBy(c => c))
            {
                if (!isGk && cat is "GK1" or "GK2" or "GK3") continue;
                if (isGk && cat is "Defending" or "Dribbling" or "Shooting" or "Passing" or "Dexterity") continue;
                if (isAttack && cat == "Defending") continue;
                if (!ignorePins && pinnedCategories != null && pinnedCategories.Contains(cat)) continue;
                if (CategoryBlockedByHardCap(cat)) continue;

                int cost = CostToBuyNextLevel(levels.GetValueOrDefault(cat, 0));
                if (cost > points || cost <= 0) continue;

                // Prefer advancing incomplete A/B (and S) over pure overshoot elsewhere
                if (anyOpenFloor && !CategoryTouchesOpenFloor(cat))
                    continue;

                if (cat == "LBS")
                {
                    int spd = player.GetAttr("speed");
                    int kp = player.GetAttr("kicking_power");
                    if (spd >= polishCap && kp >= polishCap) continue;
                }

                bool raisesStamina = cat == "LBS" || Categories[cat].Contains("stamina");
                if (raisesStamina && player.GetAttr("stamina") + 1 > staminaCap)
                    continue;

                if (!Categories[cat].Any(HasPolishRoom)) continue;

                if (isGk)
                {
                    bool touchesGk = Categories[cat].Any(a => IsGkMatrixAttr(a) && HasPolishRoom(a));
                    if (!touchesGk) continue;
                }

                double score = PolishScore(cat, out string note, out int lagHits);
                if (score <= 1e-12) continue;

                // Prefer lagging attrs, then score, then cheaper
                bool better =
                    lagHits > bestLag
                    || (lagHits == bestLag && score > bestScore + 1e-12)
                    || (lagHits == bestLag && Math.Abs(score - bestScore) < 1e-12 && cost < bestCost);

                if (better)
                {
                    best = cat;
                    bestScore = score;
                    bestCost = cost;
                    bestLag = lagHits;
                    bestNote = note;
                }
            }

            if (best == null)
            {
                log.Add(anyOpenFloor
                    ? $"  Residual polish stop: {points} pt(s) left; open floors remain but next floor-touching buy unaffordable (no pure overshoot)."
                    : $"  Residual polish stop: {points} pt(s) left; next buy unaffordable or HardCap/tier.");
                break;
            }

            int buyCost = CostToBuyNextLevel(levels.GetValueOrDefault(best, 0));
            foreach (var attr in Categories[best])
            {
                int cur = player.GetAttr(attr);
                if (cur < polishCap)
                    player.SetAttr(attr, cur + 1);
            }
            points -= buyCost;
            levels[best] = levels.GetValueOrDefault(best, 0) + 1;
            polishBuys++;
            log.Add($"  {best} +1 (polish {bestScore:F2}, [{bestNote}], cost {buyCost}, levels={levels[best]}, pts left={points})");
        }

        if (polishBuys == 0 && points > 0)
            log.Add($"  Residual polish: 0 buys; {points} pt(s) stranded.");
        else if (points > 0)
            log.Add($"  Residual polish done: {polishBuys} buy(s); {points} pt(s) still left (HardCap / tier).");
    }

}
