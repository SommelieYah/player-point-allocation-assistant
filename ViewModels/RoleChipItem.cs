using CommunityToolkit.Mvvm.ComponentModel;

namespace eFootballProgressionPlanner.ViewModels;

public partial class RoleChipItem : ObservableObject
{
    public string Name { get; set; } = "";

    /// <summary>DEF | MID | FWD | GK</summary>
    public string Family { get; set; } = "MID";

    [ObservableProperty]
    private bool _isSelected;
}
