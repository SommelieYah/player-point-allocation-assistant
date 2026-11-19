using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>One editable First 23 seat row with live Fit preview.</summary>
public partial class First23SlotEditRow : ObservableObject
{
    public string Role { get; set; } = "";

    [ObservableProperty]
    private int _count;

    /// <summary>Assigned player names for this role (preview).</summary>
    [ObservableProperty]
    private string _previewPlayers = "—";

    /// <summary>Per-seat Fit values, e.g. "112.3 · 110.1".</summary>
    [ObservableProperty]
    private string _previewFits = "";

    [ObservableProperty]
    private double _roleFitTotal;

    /// <summary>First assigned player id (for overview selection).</summary>
    public string? FirstPlayerId { get; set; }

    public string Family { get; set; } = "";

    /// <summary>Raised when the user edits seat count (live preview).</summary>
    public Action? CountChanged { get; set; }

    partial void OnCountChanged(int value) => CountChanged?.Invoke();
}
