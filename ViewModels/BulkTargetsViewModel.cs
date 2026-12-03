using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>One group of threshold findings: the same attribute, value and suggestion on several roles.</summary>
public sealed partial class ThresholdGroupItem : ObservableObject
{
    public required string Title { get; init; }
    public required string Message { get; init; }
    public required string RolesText { get; init; }
    public required IReadOnlyList<ThresholdFinding> Findings { get; init; }
    public required Action<ThresholdGroupItem> OnUse { get; init; }

    [RelayCommand]
    private void Use() => OnUse(this);
}

/// <summary>One saved rule in the list.</summary>
public sealed partial class TargetRuleItem : ObservableObject
{
    public required TargetRule Rule { get; init; }
    public required string Text { get; init; }
    public required string Details { get; init; }
    public required Action<TargetRuleItem> OnRemove { get; init; }
    public required Action<TargetRuleItem> OnToggle { get; init; }

    [RelayCommand]
    private void Remove() => OnRemove(this);

    [RelayCommand]
    private void Toggle() => OnToggle(this);

    public string ToggleLabel => Rule.Enabled ? "Turn off" : "Turn on";
}

/// <summary>A line of the preview: one target on one role, plus its ranking impact once computed.</summary>
public sealed partial class BulkPreviewRow : ObservableObject
{
    public required string Role { get; init; }
    public required string Change { get; init; }
    [ObservableProperty] private string _impact = "";
}

/// <summary>
/// Role editor → Change targets across roles: the threshold check (role targets just off a game threshold
/// from the sources ledger), a form for one bulk change with a preview of every target it touches and how
/// it moves the loaded squad's top 10, and the list of saved rules. Rules are saved to
/// PlannerData/target_rules.json and applied on top of the roles (<see cref="RoleRegistry.SetTargetRules"/>).
/// </summary>
public sealed partial class BulkTargetsViewModel : ObservableObject
{
    public static IReadOnlyList<Option> AttributeChoices => BodyProfileEditorViewModel.AttributeChoices;

    public static readonly IReadOnlyList<Option> MatchChoices = new[]
    {
        new Option(nameof(TargetMatch.Equals), "equal to"),
        new Option(nameof(TargetMatch.Below), "below"),
        new Option(nameof(TargetMatch.Above), "above"),
        new Option(nameof(TargetMatch.Any), "any value"),
    };

    public static readonly IReadOnlyList<Option> BandChoices = new[]
    {
        new Option("", "keep its band"), new Option("S", "move to S"), new Option("A", "move to A"), new Option("B", "move to B"),
    };

    readonly IReadOnlyList<Player> _players;
    readonly Action<string>? _onSaved;
    CancellationTokenSource? _impactCts;

    public BulkTargetsViewModel(IReadOnlyList<Player> players, Action<string>? onSaved = null)
    {
        _players = players;
        _onSaved = onSaved;
        _selectedAttribute = AttributeChoices.FirstOrDefault(o => o.Key == "acceleration") ?? AttributeChoices[0];
        _selectedMatch = MatchChoices[0];
        _selectedBand = BandChoices[0];
        Refresh();
    }

    // ---------- threshold check ----------

    public ObservableCollection<ThresholdGroupItem> ThresholdGroups { get; } = new();
    [ObservableProperty] private string _thresholdSummary = "";

    // ---------- form ----------

    [ObservableProperty] private Option _selectedAttribute;
    [ObservableProperty] private Option _selectedMatch;
    [ObservableProperty] private int _fromValue = 88;
    [ObservableProperty] private int _toValue = 90;
    [ObservableProperty] private Option _selectedBand;
    [ObservableProperty] private bool _familyDefence = true;
    [ObservableProperty] private bool _familyMid = true;
    [ObservableProperty] private bool _familyAttack = true;
    [ObservableProperty] private bool _familyGk = true;
    [ObservableProperty] private bool _includeSubs = true;
    [ObservableProperty] private string _note = "";
    /// <summary>When set (from a threshold finding), the rule names these roles instead of using the family filter.</summary>
    [ObservableProperty] private IReadOnlyList<string> _explicitRoles = Array.Empty<string>();

    public bool HasExplicitRoles => ExplicitRoles.Count > 0;
    public string ExplicitRolesText => ExplicitRoles.Count == 0 ? "" : "Only these roles: " + string.Join(", ", ExplicitRoles);
    public bool ShowFromValue => SelectedMatch.Key != nameof(TargetMatch.Any);
    partial void OnExplicitRolesChanged(IReadOnlyList<string> value)
    {
        OnPropertyChanged(nameof(HasExplicitRoles));
        OnPropertyChanged(nameof(ExplicitRolesText));
        FormChanged();
    }
    partial void OnSelectedMatchChanged(Option value) { OnPropertyChanged(nameof(ShowFromValue)); FormChanged(); }
    partial void OnSelectedAttributeChanged(Option value) => FormChanged();
    partial void OnFromValueChanged(int value) => FormChanged();
    partial void OnToValueChanged(int value) => FormChanged();
    partial void OnSelectedBandChanged(Option value) => FormChanged();
    partial void OnFamilyDefenceChanged(bool value) => FormChanged();
    partial void OnFamilyMidChanged(bool value) => FormChanged();
    partial void OnFamilyAttackChanged(bool value) => FormChanged();
    partial void OnFamilyGkChanged(bool value) => FormChanged();
    partial void OnIncludeSubsChanged(bool value) => FormChanged();

    [RelayCommand]
    private void ClearExplicitRoles() => ExplicitRoles = Array.Empty<string>();

    // ---------- preview ----------

    public ObservableCollection<BulkPreviewRow> PreviewRows { get; } = new();
    [ObservableProperty] private string _previewSummary = "";
    [ObservableProperty] private bool _canApply;
    [ObservableProperty] private bool _impactBusy;
    [ObservableProperty] private string _status = "";
    public bool CanCheckImpact => CanApply && !ImpactBusy && _players.Count > 0;
    partial void OnCanApplyChanged(bool value) => OnPropertyChanged(nameof(CanCheckImpact));
    partial void OnImpactBusyChanged(bool value) => OnPropertyChanged(nameof(CanCheckImpact));

    // ---------- saved rules ----------

    public ObservableCollection<TargetRuleItem> SavedRules { get; } = new();
    public bool HasSavedRules => SavedRules.Count > 0;

    /// <summary>The rule the form describes.</summary>
    public TargetRule BuildRule()
    {
        var families = new List<string>();
        if (FamilyDefence) families.Add(nameof(ProgressionEngine.RoleFamily.Defence));
        if (FamilyMid) families.Add(nameof(ProgressionEngine.RoleFamily.Mid));
        if (FamilyAttack) families.Add(nameof(ProgressionEngine.RoleFamily.Attack));
        if (FamilyGk) families.Add(nameof(ProgressionEngine.RoleFamily.Gk));
        return new TargetRule
        {
            Attribute = SelectedAttribute.Key,
            Match = Enum.Parse<TargetMatch>(SelectedMatch.Key),
            From = FromValue,
            To = ToValue,
            Band = string.IsNullOrEmpty(SelectedBand.Key) ? null : SelectedBand.Key,
            Families = families.Count == 4 ? Array.Empty<string>() : families.ToArray(),
            Roles = ExplicitRoles.ToArray(),
            IncludeSubs = IncludeSubs,
            Note = Note.Trim(),
        };
    }

    /// <summary>Every target the form's rule would change, on the roles as they are now (current rules applied).</summary>
    public List<TargetChange> PreviewChanges(out List<string> errors)
    {
        var rule = BuildRule();
        errors = rule.Validate();
        var changes = new List<TargetChange>();
        if (errors.Count > 0) return changes;
        if (rule.Roles.Length == 0 && !(FamilyDefence || FamilyMid || FamilyAttack || FamilyGk))
        {
            errors.Add("Tick at least one family");
            return changes;
        }
        foreach (var r in RoleRegistry.All)
            TargetRules.Apply(r, new[] { rule }, changes);
        return changes;
    }

    void FormChanged()
    {
        _impactCts?.Cancel();
        var changes = PreviewChanges(out var errors);
        PreviewRows.Clear();
        if (errors.Count > 0)
        {
            PreviewSummary = string.Join("; ", errors);
            CanApply = false;
            return;
        }
        foreach (var c in changes)
            PreviewRows.Add(new BulkPreviewRow { Role = c.Role, Change = c.Describe() });
        PreviewSummary = changes.Count == 0
            ? "No role has a target that matches."
            : $"{changes.Count} target(s) on {changes.Select(c => c.Role).Distinct().Count()} role(s) would change.";
        CanApply = changes.Count > 0;
    }

    /// <summary>Rank the loaded cards in each affected role, before and after (off the UI thread).</summary>
    [RelayCommand]
    private async Task CheckImpactAsync()
    {
        var rule = BuildRule();
        var rows = PreviewRows.ToList();
        if (rows.Count == 0 || _players.Count == 0) return;
        _impactCts?.Cancel();
        var cts = _impactCts = new CancellationTokenSource();
        ImpactBusy = true;
        Status = $"Ranking {_players.Count} cards in {rows.Select(r => r.Role).Distinct().Count()} role(s)…";
        try
        {
            var work = rows.Select(r => r.Role).Distinct()
                .Select(name => (name, after: TargetRules.Apply(RoleRegistry.Get(name)!, new[] { rule })))
                .ToList();
            var impacts = await Task.Run(() => RuleImpact.Compute(_players, work, cts.Token), cts.Token);
            if (cts.IsCancellationRequested) return;
            foreach (var row in PreviewRows)
                row.Impact = impacts.FirstOrDefault(i => i.Role == row.Role)?.Describe() ?? "";
            int withIn = impacts.Count(i => i.TopIn.Count > 0);
            Status = $"Impact on your {_players.Count} cards: {withIn} role(s) get a new name in the top {RuleImpact.Top}; "
                     + $"{impacts.Count(i => i.TopReordered > 0)} reorder their top {RuleImpact.Top}.";
        }
        catch (OperationCanceledException) { /* form changed */ }
        finally
        {
            if (ReferenceEquals(_impactCts, cts)) ImpactBusy = false;
        }
    }

    [RelayCommand]
    private void Apply()
    {
        var rule = BuildRule();
        var changes = PreviewChanges(out var errors);
        if (errors.Count > 0 || changes.Count == 0) return;
        Save(RoleRegistry.Rules.Append(rule).ToList(),
            $"Rule saved: {rule.Describe()} ({changes.Count} target(s) on {changes.Select(c => c.Role).Distinct().Count()} role(s)).");
    }

    void Save(List<TargetRule> rules, string message)
    {
        try
        {
            TargetRulesStore.Save(rules);
            Status = message;
            _onSaved?.Invoke(message);
            Refresh();
        }
        catch (Exception ex)
        {
            Status = "Not saved: " + ex.Message;
        }
    }

    /// <summary>Rebuild the threshold check, the saved-rule list and the preview from the registry.</summary>
    public void Refresh()
    {
        // Threshold check on the roles as they play (rules applied), grouped by attribute/value/suggestion
        ThresholdGroups.Clear();
        var findings = GameThresholds.CheckAll(RoleRegistry.All);
        foreach (var g in findings.GroupBy(f => (f.Attribute, f.Value, f.Suggested)).OrderBy(g => g.Key.Attribute).ThenBy(g => g.Key.Value))
        {
            var first = g.First();
            var names = g.Select(f => f.Role).Distinct().ToList();
            ThresholdGroups.Add(new ThresholdGroupItem
            {
                Title = $"{AttributeRules.DisplayName(g.Key.Attribute)} {g.Key.Value} → {g.Key.Suggested}",
                Message = first.Message,
                RolesText = $"{names.Count} role(s): {string.Join(", ", names)}",
                Findings = g.ToList(),
                OnUse = UseFinding,
            });
        }
        ThresholdSummary = findings.Count == 0
            ? "Every role target sits on or clear of the game thresholds the ledger has confirmed."
            : $"{findings.Count} target(s) on {findings.Select(f => f.Role).Distinct().Count()} role(s) sit just off a confirmed threshold. They may be deliberate; 'Use' fills the form below with a matching rule.";

        SavedRules.Clear();
        foreach (var r in RoleRegistry.Rules)
        {
            var touched = RoleRegistry.All.Count(role => RoleRegistry.RuleChangesFor(role.Name).Any(c => ReferenceEquals(c.Rule, r)));
            SavedRules.Add(new TargetRuleItem
            {
                Rule = r,
                Text = r.Describe(),
                Details = (r.Note.Length > 0 ? r.Note + " · " : "") + (r.Enabled ? $"changes {touched} role(s) now" : "turned off"),
                OnRemove = RemoveRule,
                OnToggle = ToggleRule,
            });
        }
        OnPropertyChanged(nameof(HasSavedRules));
        FormChanged();
    }

    void UseFinding(ThresholdGroupItem g)
    {
        var f = g.Findings[0];
        SelectedAttribute = AttributeChoices.First(o => o.Key == f.Attribute);
        SelectedMatch = MatchChoices[0];
        FromValue = f.Value;
        ToValue = f.Suggested;
        SelectedBand = BandChoices[0];
        Note = $"Game threshold {f.Threshold.Value} ({f.Threshold.Source})";
        ExplicitRoles = g.Findings.Select(x => x.Role).Distinct().ToList();
        Status = "Form filled from the threshold check. Check the preview, then Save rule.";
    }

    void RemoveRule(TargetRuleItem item) =>
        Save(RoleRegistry.Rules.Where(r => !ReferenceEquals(r, item.Rule)).ToList(), $"Rule removed: {item.Text}.");

    void ToggleRule(TargetRuleItem item)
    {
        var flipped = new TargetRule
        {
            Attribute = item.Rule.Attribute, Match = item.Rule.Match, From = item.Rule.From, To = item.Rule.To,
            Band = item.Rule.Band, Families = item.Rule.Families, Roles = item.Rule.Roles,
            IncludeSubs = item.Rule.IncludeSubs, Note = item.Rule.Note, Enabled = !item.Rule.Enabled,
        };
        Save(RoleRegistry.Rules.Select(r => ReferenceEquals(r, item.Rule) ? flipped : r).ToList(),
            $"Rule turned {(flipped.Enabled ? "on" : "off")}: {flipped.Describe()}.");
    }
}
