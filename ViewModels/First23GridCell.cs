using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>One cell in the 5×5 First 23 formation editor.</summary>
public partial class First23GridCell : ObservableObject
{
    public int Row { get; set; }
    public int Col { get; set; }

    [ObservableProperty] private bool _isActive = true;

    [ObservableProperty] private string _position = "";
    [ObservableProperty] private bool _include;
    [ObservableProperty] private bool _includeSub;
    [ObservableProperty] private string _subPosition = "";

    /// <summary>Raised when any seat-relevant field changes (live preview).</summary>
    public Action? Changed { get; set; }

    partial void OnPositionChanged(string value) => Changed?.Invoke();
    partial void OnIncludeChanged(bool value) => Changed?.Invoke();
    partial void OnIncludeSubChanged(bool value) => Changed?.Invoke();
    partial void OnSubPositionChanged(string value) => Changed?.Invoke();
    partial void OnIsActiveChanged(bool value) => Changed?.Invoke();

    public string CellLabel => IsActive ? (string.IsNullOrEmpty(Position) ? "—" : Position) : "";
}
