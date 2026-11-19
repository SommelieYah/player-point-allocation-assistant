using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using eFootballProgressionPlanner.Domain.Roles;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>Row in the role editor's role list.</summary>
public sealed class RoleListItem
{
    public string Name { get; init; } = "";
    public string Line { get; init; } = "";
    public RoleOrigin Origin { get; init; }
    public bool IsSub { get; init; }
    public string OriginLabel => Origin switch
    {
        RoleOrigin.Modified => "modified",
        RoleOrigin.Custom => "custom",
        _ => ""
    };
    public bool ShowOrigin => Origin != RoleOrigin.BuiltIn;
}

/// <summary>One editable floor (attribute ≥ value) inside a band.</summary>
public partial class FloorRow : ObservableObject
{
    [ObservableProperty] private string _attr = "";
    [ObservableProperty] private int _value = 85;

    public string Band { get; init; } = "S";
    public Action<FloorRow>? Remove { get; init; }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void RemoveRow() => Remove?.Invoke(this);
}

/// <summary>Editable forced target (attribute + in-match value), ordered.</summary>
public partial class ForcedTargetEditRow : ObservableObject
{
    [ObservableProperty] private string _attr = "speed";
    [ObservableProperty] private int _value = 90;

    public Action<ForcedTargetEditRow, int>? Move { get; init; }
    public Action<ForcedTargetEditRow>? Remove { get; init; }

    [CommunityToolkit.Mvvm.Input.RelayCommand] private void MoveUp() => Move?.Invoke(this, -1);
    [CommunityToolkit.Mvvm.Input.RelayCommand] private void MoveDown() => Move?.Invoke(this, +1);
    [CommunityToolkit.Mvvm.Input.RelayCommand] private void RemoveRow() => Remove?.Invoke(this);
}

/// <summary>Editable string entry (required skill / core skill).</summary>
public partial class TextRow : ObservableObject
{
    [ObservableProperty] private string _text = "";
    public Action<TextRow>? Remove { get; init; }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void RemoveRow() => Remove?.Invoke(this);
}

/// <summary>Role-gated skill rule toggle.</summary>
public partial class SkillRuleToggle : ObservableObject
{
    public string Id { get; init; } = "";
    public string Description { get; init; } = "";
    [ObservableProperty] private bool _isOn;
    /// <summary>"no floor" when none of the rule's attributes has a floor on the draft.</summary>
    [ObservableProperty] private string _status = "";
}

/// <summary>Attribute toggle (residual sinks).</summary>
public partial class AttrToggle : ObservableObject
{
    public string Attr { get; init; } = "";
    [ObservableProperty] private bool _isOn;
}

/// <summary>Preview: one compared value (saved role vs draft).</summary>
public sealed class PreviewCompareRow
{
    public string Label { get; init; } = "";
    public string Saved { get; init; } = "";
    public string Draft { get; init; } = "";
    public bool Changed => Saved != Draft;
}

/// <summary>Preview: one draft floor with the card's result.</summary>
public sealed class PreviewFloorRow
{
    public string Attr { get; init; } = "";
    public string Band { get; init; } = "";
    public int BaseFloor { get; init; }
    public int EffectiveFloor { get; init; }
    public int Before { get; init; }
    public int After { get; init; }
    public bool Met { get; init; }
    public string Note { get; init; } = "";
    public string FloorText => EffectiveFloor == BaseFloor ? $"{BaseFloor}" : $"{BaseFloor}→{EffectiveFloor}";
    public string ValueText => Before == After ? $"{After}" : $"{Before}→{After}";
    public string MetText => Met ? "✓" : "✗";
}

/// <summary>Player choice for the preview picker.</summary>
public sealed class PreviewPlayerItem
{
    public Models.Player Player { get; init; } = null!;
    public string Display { get; init; } = "";
    public override string ToString() => Display;
}
