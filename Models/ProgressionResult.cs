using System.Collections.Generic;

namespace eFootballProgressionPlanner.Models;

public class ProgressionResult
{
    /// <summary>A shallow copy (the shared test store hands each window its own, see MainViewModel.SharedAllocations).</summary>
    public ProgressionResult Copy() => (ProgressionResult)MemberwiseClone();

    public Player Original { get; set; } = null!;
    public Player Trained { get; set; } = null!;
    public string Methodology { get; set; } = "";
    public double ScoreBefore { get; set; }
    public double ScoreAfter { get; set; }
    /// <summary>
    /// Same trained attributes as ScoreAfter, but skill term assumes every
    /// position-required skill is owned (no missing-skill penalty).
    /// Does not re-run allocation or floor discounts.
    /// </summary>
    public double ScoreAfterAllSkills { get; set; }
    /// <summary>ScoreAfterAllSkills − ScoreAfter (uplift from filling skill gaps).</summary>
    public double SkillGapUplift => ScoreAfterAllSkills - ScoreAfter;
    public double Gain => ScoreAfter - ScoreBefore;
    public double GainPerPoint { get; set; }
    public int PointsUsed { get; set; }
    public int PointsRemaining { get; set; }
    /// <summary>Points still unspent after the S→A→B floor stage (before residual/polish).</summary>
    public int PointsAfterProfile { get; set; }

    /// <summary>"role" or "card" when forced attribute targets shaped this plan; null otherwise.</summary>
    public string? ForcedTargetsSource { get; set; }
    public bool UsedForcedTargets => ForcedTargetsSource != null;
    public double Deficit { get; set; } // remaining P0 shortfall after training
    public double DeficitBefore { get; set; }
    public Dictionary<string, int> LevelsGained { get; set; } = new();
    public Dictionary<string, int> FinalAttributes { get; set; } = new();
    public List<string> AllocationLog { get; set; } = new();
    public bool IsSubBuild { get; set; }
    public int StaminaSoftCap { get; set; } = 99;

    /// <summary>Skill combo notices and missing core-skill warnings.</summary>
    public List<string> SkillFlags { get; set; } = new();

    /// <summary>Component breakdown of ScoreAfter / S_final.</summary>
    public ScoreBreakdown? Breakdown { get; set; }

    /// <summary>1-based rank within this methodology by ScoreAfter (full pool).</summary>
    public int RoleRank { get; set; }

    /// <summary>How many players were ranked for this methodology.</summary>
    public int RoleCount { get; set; }

    /// <summary>ScoreAfter of rank-1 in this methodology (full pool).</summary>
    public double LeaderScoreAfter { get; set; }

    /// <summary>ScoreAfter − leader (0 for #1; negative when behind).</summary>
    public double GapToLeader { get; set; }
}

