using System;

namespace eFootballProgressionPlanner.Models;

public sealed class SkillRecommendation
{
    public string SkillName { get; set; } = "";
    /// <summary>Core Deficit | Combo Completion | Tactical/Synergy | Owned</summary>
    public string Category { get; set; } = "";
    /// <summary>High | Medium | Optional | Ok</summary>
    public string Priority { get; set; } = "";
    public string Reason { get; set; } = "";
    public bool HasSkill { get; set; }

    public bool IsMissing => !HasSkill;
    public bool IsCore => Category == "Core Deficit";
    public bool IsCombo => Category == "Combo Completion";
    public bool IsTactical => Category == "Tactical/Synergy";
    public bool IsOwned => Category == "Owned" || HasSkill && !IsCore && !IsCombo && !IsTactical;

    /// <summary>Compact pill text.</summary>
    public string Display => HasSkill ? $"✓ {SkillName}" : SkillName;
}
