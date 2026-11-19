using System.Collections.Generic;

namespace eFootballProgressionPlanner.Models;

/// <summary>
/// Additive score breakdown. Base_* categories sum to Score_Base.
/// Score_Penalties and Score_DiminishingDeduction are diagnostics (negative): they show how much
/// was lost vs a raw linear score and are ALREADY inside Score_Base, so they are not added again.
/// Active_Skill_Count is informational too.
/// Excel: =Score_Base+Score_FrameModifier+Score_SkillBonus+Score_Synergy*+Score_PlaystyleBonus
/// (equals Score_TotalFinal to within rounding; skip Base_*, Penalties, Diminishing, Active_Skill_Count)
/// </summary>
public sealed class ScoreBreakdown
{
    public double BaseShooting { get; set; }
    public double BasePassing { get; set; }
    public double BaseDribbling { get; set; }
    public double BaseDefending { get; set; }
    public double BasePhysical { get; set; }
    public double BaseGk { get; set; }

    /// <summary>Score_Base = sum of Base_* categories.</summary>
    public double BaseWeightedScore { get; set; }

    public double SubTargetPenalties { get; set; }
    public double DiminishingReturnsDeduction { get; set; }
    public double PhysicalFrameModifier { get; set; }
    public double SkillBonus { get; set; }
    /// <summary>Band completion fractions (0–1) used for profile-completion ranking.</summary>
    public double ProfileSPct { get; set; }
    public double ProfileAPct { get; set; }
    public double ProfileBPct { get; set; }
    /// <summary>Weighted 0.50·S + 0.30·A + 0.20·B (family-tunable).</summary>
    public double ProfileCompletionPct { get; set; }
    /// <summary>Point contribution of profile completion (folded into SkillBonus).</summary>
    public double ProfileCompletionScore { get; set; }
    /// <summary>Count of skills that contributed to SkillBonus (not part of Excel SUM).</summary>
    public int ActiveSkillCount { get; set; }

    public double SynergyBurst { get; set; }
    public double SynergyShotLethality { get; set; }
    public double SynergyDuelResistance { get; set; }
    public double SynergyFinesseCurler { get; set; }
    public double SynergyBulldozer { get; set; }
    public double PlaystyleOverrideBonus { get; set; }
    public double TotalFinalScore { get; set; }

    /// <summary>Attrs that took full raw penalty (0 progression invested).</summary>
    public List<string> NppdUnallocatedAttrs { get; set; } = new();
    /// <summary>Attrs whose NPPD penalty was capped by the 40% AGC ceiling.</summary>
    public List<string> NppdAgcCappedAttrs { get; set; } = new();

    public double SynergyTotal =>
        SynergyBurst + SynergyShotLethality + SynergyDuelResistance
        + SynergyFinesseCurler + SynergyBulldozer;

    public double BaseCategorySum =>
        BaseShooting + BasePassing + BaseDribbling + BaseDefending + BasePhysical + BaseGk;

    /// <summary>
    /// Additive identity using Score_Base (not Base_* to avoid double-count):
    /// Score_Base + Frame + SkillBonus + Synergies + Playstyle ≈ TotalFinalScore (each term is
    /// rounded to 2 dp, so allow ~0.01). Penalties/Dim are diagnostics already inside Score_Base.
    /// </summary>
    public double AdditiveSum() =>
        BaseWeightedScore
        + PhysicalFrameModifier
        + SkillBonus
        + SynergyTotal
        + PlaystyleOverrideBonus;

}
