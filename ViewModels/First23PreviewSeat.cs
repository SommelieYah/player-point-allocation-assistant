using CommunityToolkit.Mvvm.ComponentModel;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>One predicted First 23 seat for the Overview list while editing.</summary>
public partial class First23PreviewSeat : ObservableObject
{
    /// <summary>1-based index within XI or within Subs list.</summary>
    public int SeatNo { get; set; }
    public string Role { get; set; } = "";
    public string PlayerName { get; set; } = "";
    public string PlayerId { get; set; } = "";
    public double Fit { get; set; }
    public bool IsSub { get; set; }
    public string FitLabel => Fit > 0 ? Fit.ToString("0.00") : "—";
    public string SeatNoLabel => SeatNo > 0 ? $"#{SeatNo}" : "";
    public string DisplayLine => $"{SeatNoLabel} {Role}: {PlayerName}  ({FitLabel})";
}
