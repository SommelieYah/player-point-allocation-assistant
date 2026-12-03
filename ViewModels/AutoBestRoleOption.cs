using CommunityToolkit.Mvvm.ComponentModel;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>Allow/exclude a methodology from Auto Best; Force XI; Use as sub-bench fill pad.</summary>
public partial class AutoBestRoleOption : ObservableObject
{
    public AutoBestRoleOption(string role, bool allowed = true, bool forceInXi = false, bool? useAsFill = null)
    {
        Role = role;
        _allowed = allowed;
        _forceInXi = forceInXi;
        if (forceInXi) _allowed = true;
        // Default fill: CF builds (starter or -Sub parent) selected
        _useAsFill = useAsFill ?? role.StartsWith("CF", StringComparison.OrdinalIgnoreCase);
    }

    public string Role { get; }

    /// <summary>Text shown for the row: the role name, or "DMF · Screen" for a position build.</summary>
    public string Label { get; init; } = "";
    public string DisplayLabel => Label.Length > 0 ? Label : Role;

    /// <summary>Sub-heading shown above this row when it starts a group ("Full-backs", "Wing", "Archived"…).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHeader))]
    private string _header = "";

    public bool HasHeader => Header.Length > 0;

    [ObservableProperty] private bool _allowed;
    [ObservableProperty] private bool _forceInXi;
    /// <summary>When checked, this role (as -Sub) may be used to pad the 12-sub bench.</summary>
    [ObservableProperty] private bool _useAsFill;

    /// <summary>This row's ticks cause a box conflict (highlighted red in the First 23 editor).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IssueTip))]
    private bool _isIssueCulprit;

    /// <summary>Ticking Allow on this row would fix a box conflict (highlighted amber).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IssueTip))]
    private bool _isIssueFix;

    /// <summary>Row tooltip while the boxes conflict; null (no tooltip) otherwise.</summary>
    public string? IssueTip => IsIssueCulprit
        ? "This tick is part of the problem in the red note: change it to fix the boxes"
        : IsIssueFix ? "Tick Allow here to fix the problem in the red note" : null;

    partial void OnForceInXiChanged(bool value)
    {
        if (value && !Allowed)
            Allowed = true;
    }
}
