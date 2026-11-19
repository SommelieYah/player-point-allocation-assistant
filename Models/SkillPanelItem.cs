namespace eFootballProgressionPlanner.Models;

/// <summary>Unified Skills panel row: recommendation gap or owned skill.</summary>
public sealed class SkillPanelItem
{
    public string Name { get; set; } = "";
    /// <summary>MissingCore | MissingCombo | MissingTactical | RequiredOwned | Owned</summary>
    public string Kind { get; set; } = "Owned";
    public int Rank { get; set; }
    public string Reason { get; set; } = "";
    public string Tooltip =>
        string.IsNullOrEmpty(Reason)
            ? (Rank > 0 ? $"{Name} · rank {Rank}" : Name)
            : Reason;

    public bool IsMissingCore => Kind == "MissingCore";
    public bool IsMissingCombo => Kind == "MissingCombo";
    public bool IsMissingTactical => Kind == "MissingTactical";
    /// <summary>Matrix required skill the player already has (green highlight).</summary>
    public bool IsRequiredOwned => Kind == "RequiredOwned";
    public bool IsOwned => Kind is "Owned" or "RequiredOwned";
    public bool IsTop3Owned => Kind == "Owned" && Rank is >= 1 and <= 3;
    public bool IsRelevantOwned => Kind == "Owned" && Rank > 3;
    public bool IsOtherOwned => Kind == "Owned" && Rank <= 0;

    public string Display => IsOwned ? Name : Name;
}
