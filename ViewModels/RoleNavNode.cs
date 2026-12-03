using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>
/// Collapsible position-nav node (Firefox-style groups).
/// Leaf: All / Shortlist / First 23 / a methodology.
/// Group: GK / DEF / MID / ATT with methodology children.
/// </summary>
public partial class RoleNavNode : ObservableObject
{
    /// <summary>Selection id written to SelectedMethodology (e.g. "Shortlist", "CB", "First 23").</summary>
    public string Id { get; set; } = "";

    /// <summary>UI label (e.g. "Shrtlst", "First23", "CF-Pace").</summary>
    public string Label { get; set; } = "";

    /// <summary>Hover text: what the view or role is (a role's plain-English summary).</summary>
    public string Tip { get; set; } = "";

    public ObservableCollection<RoleNavNode> Children { get; } = new();

    /// <summary>A role pill that can be moved to the Archived group (position-group or Pools role).</summary>
    public bool CanArchive { get; set; }

    /// <summary>A role pill inside the Archived group (can be restored).</summary>
    public bool IsArchived { get; set; }

    /// <summary>A First 23 profile pill (its context menu edits profiles).</summary>
    public bool IsFirst23Profile => Id.StartsWith("f23:", System.StringComparison.OrdinalIgnoreCase);

    public bool HasChildren => Children.Count > 0;
    public bool IsLeaf => Children.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Chevron))]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>▸ collapsed / ▾ expanded.</summary>
    public string Chevron => IsExpanded ? "▾" : "▸";
}
