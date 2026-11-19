using CommunityToolkit.Mvvm.ComponentModel;

namespace eFootballProgressionPlanner.ViewModels;

public partial class ColumnChoice : ObservableObject
{
    public string Key { get; set; } = "";
    public string Header { get; set; } = "";

    [ObservableProperty]
    private bool _isVisible = true;
}
