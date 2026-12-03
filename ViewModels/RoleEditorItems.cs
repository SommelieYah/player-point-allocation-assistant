using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using eFootballProgressionPlanner.Domain.Roles;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>Row in the role editor's role list.</summary>
public sealed partial class RoleListItem : ObservableObject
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

    /// <summary>A position heading row (GK, CB …): clicking it folds or unfolds the position.</summary>
    public bool IsHeader { get; init; }
    public bool IsRole => !IsHeader;
    public string? HeaderPosition { get; init; }
    public bool IsOpen { get; init; }
    public string FoldGlyph => IsOpen ? "▾" : "▸";
    /// <summary>Heading summary, e.g. "2 of 4 in squad".</summary>
    [ObservableProperty] private string _summary = "";

    /// <summary>A starter with subs: a ▸ shows or hides them.</summary>
    public bool HasSubs { get; init; }
    public bool SubsOpen { get; init; }
    public string SubsGlyph => SubsOpen ? "▾" : "▸";
    public string SubsTip => SubsOpen ? "Hide this role's sub" : "Show this role's sub";

    /// <summary>Starter role with a sub: it can be ticked Squad.</summary>
    public bool CanSquad { get; init; }

    /// <summary>A starter role: its Squad box shows (greyed out until it has a sub).</summary>
    public bool IsStarter => !IsSub && !IsHeader;

    /// <summary>
    /// Squad: the First 23 may pick this role at its position (one of each squad role before repeating one).
    /// Ticking calls <see cref="SquadTicked"/>, which saves the change or puts the tick back.
    /// </summary>
    [ObservableProperty] private bool _isSquad;

    /// <summary>The position copies its left-hand partner, so its squad is set there.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SquadEnabled), nameof(SquadTip))]
    private bool _squadLocked;

    public bool SquadEnabled => CanSquad && !SquadLocked;
    public string SquadTip => !CanSquad
        ? "Needs a sub role before it can be in the squad (the First 23 puts subs on the bench): open it and click Create sub"
        : SquadLocked
        ? "This side copies its left-hand partner ('Same as' is ticked): set the squad there"
        : "Squad: the First 23 picks from the ticked roles at each position, in the order shown (number beside the box)";

    public Action<RoleListItem, bool>? SquadTicked { get; set; }

    /// <summary>The squad role's place in its position's priority order ("1", "2" …), when the position has several.</summary>
    [ObservableProperty] private string _squadRank = "";
    bool _quiet;

    partial void OnIsSquadChanged(bool value)
    {
        if (!_quiet) SquadTicked?.Invoke(this, value);
    }

    /// <summary>Set the tick without reporting it (loading, or putting a refused change back).</summary>
    public void SetSquadSilently(bool value)
    {
        _quiet = true;
        IsSquad = value;
        _quiet = false;
    }
}

/// <summary>A level choice in the plain-words view: a name and the typical target it sets.</summary>
public sealed record LevelOption(string Name, int Value)
{
    /// <summary>Typical value for each level name (the number box can set anything 1–99).</summary>
    public static readonly IReadOnlyList<LevelOption> All = new[]
    {
        new LevelOption("Elite", 95), new LevelOption("Very strong", 90), new LevelOption("Strong", 88),
        new LevelOption("Good", 85), new LevelOption("Fair", 80),
    };

    public override string ToString() => Name;
}

/// <summary>
/// One editable target (attribute ≥ value) inside a band. The Attributes view edits <see cref="Attr"/> and
/// <see cref="Value"/>; the Plain words view edits the same row as an <see cref="Ability"/> and a
/// <see cref="Level"/>, so both views always show the same targets.
/// </summary>
public partial class FloorRow : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Ability), nameof(AttributesText), nameof(SkillsText), nameof(HasSkills))]
    private string _attr = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Level), nameof(LevelName))]
    private int _value = 85;

    public string Band { get; init; } = "S";
    public Action<FloorRow>? Remove { get; init; }

    /// <summary>Abilities offered in the Plain words view (those for the role's squad line).</summary>
    public IReadOnlyList<Ability> AbilityOptions { get; init; } = AbilityCatalog.All;

    /// <summary>The plain-words ability for this target (each ability trains one attribute).</summary>
    public Ability? Ability
    {
        get => AbilityCatalog.ForAttribute(Attr);
        set { if (value != null && value.Attribute != Attr) Attr = value.Attribute; }
    }

    public IReadOnlyList<LevelOption> Levels => LevelOption.All;
    public string LevelName => AbilityCatalog.LevelName(Value);

    /// <summary>The level the value falls in; choosing one sets its typical value unless the value is already in it.</summary>
    public LevelOption? Level
    {
        get => LevelOption.All.FirstOrDefault(l => l.Name == LevelName);
        set { if (value != null && value.Name != LevelName) Value = value.Value; }
    }

    /// <summary>
    /// The attribute this target trains and the others its training category raises with it, e.g.
    /// "Attributes: Ball Control (Dribbling training also raises Dribbling, Tight Possession)".
    /// </summary>
    public string AttributesText => PlainWords.AttributesText(Attr);

    public string SkillsText => Ability is { Skills.Length: > 0 } a ? "Skills: " + string.Join(", ", a.Skills) : "";
    public bool HasSkills => Ability is { Skills.Length: > 0 };

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void RemoveRow() => Remove?.Invoke(this);
}

/// <summary>Plain-words text shared by the Roles window views.</summary>
public static class PlainWords
{
    /// <summary>"Attributes: X (Category training also raises Y, Z)" for an attribute key.</summary>
    public static string AttributesText(string attr)
    {
        var (category, members) = Services.ProgressionEngine.Categories.FirstOrDefault(kv => kv.Value.Contains(attr));
        string text = "Attributes: " + Services.AttributeRules.DisplayName(attr);
        var others = (members ?? Array.Empty<string>()).Where(a => a != attr).Select(Services.AttributeRules.DisplayName).ToList();
        if (others.Count == 0) return text;
        string name = category == "LBS" ? "Lower Body Strength" : category;
        return $"{text} ({name} training also raises {string.Join(", ", others)})";
    }

    /// <summary>Abilities offered for a role at <paramref name="position"/> (GK abilities for keepers, the rest otherwise).</summary>
    public static IReadOnlyList<Ability> AbilitiesFor(string? position)
    {
        var line = RoleDefinition.LineOf(position);
        return AbilityCatalog.All.Where(a => a.Lines.Contains(line)).ToList();
    }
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
