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

    [ObservableProperty] private bool _allowed;
    [ObservableProperty] private bool _forceInXi;
    /// <summary>When checked, this role (as -Sub) may be used to pad the 12-sub bench.</summary>
    [ObservableProperty] private bool _useAsFill;

    partial void OnForceInXiChanged(bool value)
    {
        if (value && !Allowed)
            Allowed = true;
    }
}
