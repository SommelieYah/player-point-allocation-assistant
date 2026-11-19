namespace eFootballProgressionPlanner.ViewModels;

/// <summary>One row or section header in the player Allocation detail list.</summary>
public sealed class AllocationDetailItem
{
    public string Label { get; init; } = "";
    public string Value { get; init; } = "";
    public bool IsHeader { get; init; }
    public bool IsRow => !IsHeader;
}
