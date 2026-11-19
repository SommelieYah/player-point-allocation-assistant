using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.Input;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>A key with a friendly label for combo boxes.</summary>
public sealed record Option(string Key, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// Role editor → Body profiles: view built-ins, customise / duplicate / create / rename / delete user
/// profiles, edit their rules in plain language, and save to body_profiles.user.json (applies live).
/// </summary>
public partial class BodyProfileEditorViewModel : ObservableObject
{
    public const string CutKind = "Floor cuts";
    public const string FitKind = "First 23 body fit";

    public IReadOnlyList<string> Kinds { get; } = new[] { CutKind, FitKind };

    public static readonly IReadOnlyList<Option> AttributeChoices =
        ProgressionEngine.CategoryDisplayOrder
            .SelectMany(c => ProgressionEngine.Categories[c])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(a => new Option(a, AttributeRules.DisplayName(a)))
            .ToList();

    public static readonly IReadOnlyList<Option> MetricChoices =
        BodyMetrics.All.Select(m => new Option(m.Key, m.Friendly)).ToList();

    public static readonly IReadOnlyList<Option> OpChoices =
        new[] { new Option(">=", "at least"), new Option("<=", "at most") };

    public static readonly IReadOnlyList<Option> JoinChoices =
        new[] { new Option("", "—"), new Option("all", "and"), new Option("any", "or") };

    readonly Action? _onSaved;

    public BodyProfileEditorViewModel(Action? onSaved = null)
    {
        _onSaved = onSaved;
        _selectedKind = CutKind;
        RefreshNames(BodyProfileRegistry.BuiltIn.CutProfiles.FirstOrDefault()?.Name);
    }

    // ---------- selection ----------

    [ObservableProperty] private string _selectedKind;
    [ObservableProperty] private IReadOnlyList<string> _profileNames = Array.Empty<string>();
    [ObservableProperty] private string? _selectedProfileName;

    public bool IsCut => SelectedKind == CutKind;
    public bool IsFit => !IsCut;

    partial void OnSelectedKindChanged(string value)
    {
        OnPropertyChanged(nameof(IsCut));
        OnPropertyChanged(nameof(IsFit));
        RefreshNames(null);
    }

    partial void OnSelectedProfileNameChanged(string? value) => LoadDraft();

    void RefreshNames(string? select)
    {
        var names = (IsCut ? BodyProfileRegistry.CutNames : BodyProfileRegistry.FitNames)
            .Where(n => !n.Equals(BodyProfileRegistry.NoneName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        ProfileNames = names;
        var pick = names.FirstOrDefault(n => n.Equals(select ?? SelectedProfileName ?? "", StringComparison.OrdinalIgnoreCase))
                   ?? names.FirstOrDefault();
        if (pick == SelectedProfileName) LoadDraft();
        else SelectedProfileName = pick;
    }

    // ---------- status of the selected profile ----------

    bool IsBuiltIn => SelectedProfileName != null
        && (IsCut ? BodyProfileRegistry.IsBuiltInCut(SelectedProfileName) : BodyProfileRegistry.IsBuiltInFit(SelectedProfileName));
    bool IsOverridden => SelectedProfileName != null
        && (IsCut ? BodyProfileRegistry.IsOverriddenCut(SelectedProfileName) : BodyProfileRegistry.IsOverriddenFit(SelectedProfileName));
    bool IsUserOnly => SelectedProfileName != null && !IsBuiltIn;

    /// <summary>Built-in profiles are read-only until customised; user and customised ones are editable.</summary>
    public bool IsEditable => SelectedProfileName != null && (IsUserOnly || IsOverridden) && !IsAdvancedOnly;
    public bool CanCustomise => IsBuiltIn && !IsOverridden;
    public bool CanReset => IsOverridden;
    public bool CanRenameOrDelete => IsUserOnly;

    public string ProfileStatus =>
        SelectedProfileName == null ? ""
        : IsAdvancedOnly ? "Uses conditions this editor can't show — edit body_profiles.user.json by hand."
        : IsOverridden ? "Built-in, customised by you (Reset to go back to the original)."
        : IsBuiltIn ? "Built-in (read-only). Customise it, or Duplicate it under a new name."
        : "Your profile.";

    /// <summary>Roles currently using the selected profile.</summary>
    public string UsedBy
    {
        get
        {
            if (SelectedProfileName == null) return "";
            var roles = RoleRegistry.All
                .Where(r => string.Equals(IsCut ? r.BodyCutProfile : r.BodyFitProfile, SelectedProfileName, StringComparison.OrdinalIgnoreCase))
                .Select(r => r.Name).ToList();
            return roles.Count == 0 ? "Not used by any role." : "Used by: " + string.Join(", ", roles);
        }
    }

    [ObservableProperty] private string _message = "";
    [ObservableProperty] private string _newName = "";
    [ObservableProperty] private bool _isDirty;

    // ---------- draft ----------

    [ObservableProperty] private string _description = "";
    [ObservableProperty] private bool _needsBodyMetrics = true;
    [ObservableProperty] private bool _includePaceFormula;
    [ObservableProperty] private bool _isAdvancedOnly;

    public ObservableCollection<CutRowVm> CutRows { get; } = new();
    public ObservableCollection<FitRowVm> FitRows { get; } = new();

    bool _loading;

    partial void OnDescriptionChanged(string value) => Touch();
    partial void OnNeedsBodyMetricsChanged(bool value) => Touch();
    partial void OnIncludePaceFormulaChanged(bool value) => Touch();

    void Touch()
    {
        if (!_loading) IsDirty = true;
    }

    void LoadDraft()
    {
        _loading = true;
        try
        {
            CutRows.Clear();
            FitRows.Clear();
            Description = "";
            NeedsBodyMetrics = true;
            IncludePaceFormula = false;
            IsAdvancedOnly = false;
            if (SelectedProfileName != null)
            {
                if (IsCut && BodyProfileRegistry.GetCut(SelectedProfileName) is { } c)
                {
                    Description = c.Description ?? "";
                    foreach (var r in c.Cuts)
                    {
                        var row = CutRowVm.From(r);
                        if (row == null) { IsAdvancedOnly = true; continue; }
                        Hook(row);
                        CutRows.Add(row);
                    }
                }
                else if (IsFit && BodyProfileRegistry.GetFit(SelectedProfileName) is { } f)
                {
                    Description = f.Description ?? "";
                    NeedsBodyMetrics = f.NeedsBodyMetrics;
                    int group = 0;
                    foreach (var rule in f.Rules)
                    {
                        if (rule.Special == "PaceAttackerFrame") { IncludePaceFormula = true; continue; }
                        group++;
                        foreach (var t in rule.Tiers)
                        {
                            var row = FitRowVm.From(t, group);
                            if (row == null) { IsAdvancedOnly = true; continue; }
                            Hook(row);
                            FitRows.Add(row);
                        }
                    }
                }
            }
            IsDirty = false;
            Message = "";
        }
        finally
        {
            _loading = false;
        }
        foreach (var p in new[] { nameof(IsEditable), nameof(CanCustomise), nameof(CanReset), nameof(CanRenameOrDelete),
                                  nameof(ProfileStatus), nameof(UsedBy) })
            OnPropertyChanged(p);
        _pendingDelete = false;
    }

    void Hook(ObservableObject row) => row.PropertyChanged += (_, _) => Touch();

    // ---------- draft → definitions ----------

    BodyCutProfileDef BuildCut(string name) => new()
    {
        Name = name,
        Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
        Cuts = CutRows.Select(r => r.ToRule()).ToList(),
    };

    BodyFitProfileDef BuildFit(string name)
    {
        var rules = FitRows
            .GroupBy(r => (int)(r.Group ?? 1))
            .OrderBy(g => g.Key)
            .Select(g => new BodyFitRule { Tiers = g.Select(r => r.ToTier()).ToList() })
            .ToList();
        if (IncludePaceFormula) rules.Add(new BodyFitRule { Special = "PaceAttackerFrame" });
        return new BodyFitProfileDef
        {
            Name = name,
            Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
            NeedsBodyMetrics = NeedsBodyMetrics,
            Rules = rules,
        };
    }

    static BodyProfileFile CopyUser()
    {
        var u = BodyProfileRegistry.User;
        return new BodyProfileFile
        {
            CutProfiles = u.CutProfiles.Select(p => p.Clone()).ToList(),
            FitProfiles = u.FitProfiles.Select(p => p.Clone()).ToList(),
        };
    }

    /// <summary>Write <paramref name="file"/>; on success reselect <paramref name="select"/>.</summary>
    bool Persist(BodyProfileFile file, string? select, string okMessage)
    {
        try
        {
            BodyProfilesStore.Save(file);
        }
        catch (InvalidDataException ex)
        {
            Message = ex.Message;
            return false;
        }
        _onSaved?.Invoke();
        RefreshNames(select);
        Message = okMessage;
        return true;
    }

    static void Upsert<T>(List<T> list, T item, Func<T, string> name)
    {
        var i = list.FindIndex(x => name(x).Equals(name(item), StringComparison.OrdinalIgnoreCase));
        if (i >= 0) list[i] = item; else list.Add(item);
    }

    bool NameTaken(string name) =>
        (IsCut ? BodyProfileRegistry.CutNames : BodyProfileRegistry.FitNames)
            .Contains(name, StringComparer.OrdinalIgnoreCase);

    string? ValidNewName()
    {
        var n = (NewName ?? "").Trim();
        if (n.Length == 0) { Message = "Type a name for the profile first."; return null; }
        if (NameTaken(n)) { Message = $"A profile called \"{n}\" already exists."; return null; }
        return n;
    }

    // ---------- commands ----------

    [RelayCommand]
    private void Save()
    {
        if (!IsEditable || SelectedProfileName == null) return;
        var file = CopyUser();
        if (IsCut) Upsert(file.CutProfiles, BuildCut(SelectedProfileName), p => p.Name);
        else Upsert(file.FitProfiles, BuildFit(SelectedProfileName), p => p.Name);
        Persist(file, SelectedProfileName, $"Saved \"{SelectedProfileName}\". Rankings recalculate with it.");
    }

    [RelayCommand]
    private void Discard() => LoadDraft();

    /// <summary>Edit a built-in in place: saves an override with the same name.</summary>
    [RelayCommand]
    private void Customise()
    {
        if (!CanCustomise || SelectedProfileName == null) return;
        var file = CopyUser();
        if (IsCut) file.CutProfiles.Add(BodyProfileRegistry.GetCut(SelectedProfileName)!.Clone());
        else file.FitProfiles.Add(BodyProfileRegistry.GetFit(SelectedProfileName)!.Clone());
        Persist(file, SelectedProfileName, $"\"{SelectedProfileName}\" is now editable (your copy overrides the built-in).");
    }

    [RelayCommand]
    private void Duplicate()
    {
        if (SelectedProfileName == null || ValidNewName() is not { } name) return;
        var file = CopyUser();
        if (IsCut) file.CutProfiles.Add(BuildCut(name));
        else file.FitProfiles.Add(BuildFit(name));
        if (Persist(file, name, $"Created \"{name}\" as a copy of \"{SelectedProfileName}\"."))
            NewName = "";
    }

    [RelayCommand]
    private void New()
    {
        if (ValidNewName() is not { } name) return;
        var file = CopyUser();
        if (IsCut)
            file.CutProfiles.Add(new BodyCutProfileDef
            {
                Name = name,
                Cuts = { new BodyCutRule { Attribute = "physical_contact", Cut = 2, Min = 80,
                         When = { new BodyCondition { Metric = "torso_collision", Op = ">=", Value = 52.5 } } } },
            });
        else
            file.FitProfiles.Add(new BodyFitProfileDef
            {
                Name = name,
                Rules = { new BodyFitRule { Tiers = { new BodyFitTier { Points = 2,
                         When = { new BodyCondition { Metric = "height", Op = ">=", Value = 185 } } } } } },
            });
        if (Persist(file, name, $"Created \"{name}\". Edit its rules, then Save.")) NewName = "";
    }

    [RelayCommand]
    private void Rename()
    {
        if (!CanRenameOrDelete || SelectedProfileName == null || ValidNewName() is not { } name) return;
        var old = SelectedProfileName;
        var file = CopyUser();
        if (IsCut) file.CutProfiles.Single(p => p.Name.Equals(old, StringComparison.OrdinalIgnoreCase)).Name = name;
        else file.FitProfiles.Single(p => p.Name.Equals(old, StringComparison.OrdinalIgnoreCase)).Name = name;
        if (!Persist(file, name, $"Renamed \"{old}\" to \"{name}\".")) return;
        NewName = "";
        RenameInRoles(old, name);
    }

    /// <summary>Point roles that used the old name at the new one (saved via the user roles file).</summary>
    void RenameInRoles(string oldName, string newName)
    {
        var changed = RoleRegistry.All
            .Where(r => string.Equals(IsCut ? r.BodyCutProfile : r.BodyFitProfile, oldName, StringComparison.OrdinalIgnoreCase))
            .Select(r => WithProfile(r, IsCut ? nameof(RoleDefinition.BodyCutProfile) : nameof(RoleDefinition.BodyFitProfile), newName))
            .ToList();
        if (changed.Count == 0) return;
        var user = RoleRegistry.UserRoles.ToList();
        foreach (var r in changed)
        {
            var i = user.FindIndex(u => u.Name.Equals(r.Name, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) user[i] = r; else user.Add(r);
        }
        try
        {
            UserRolesStore.Save(user);
            _onSaved?.Invoke();
            Message += $" Updated {changed.Count} role(s) that used it.";
        }
        catch (InvalidDataException ex)
        {
            Message += $" Roles still refer to \"{oldName}\": {ex.Message}";
        }
    }

    /// <summary>Copy of a role with one body profile name changed (roles are immutable).</summary>
    static RoleDefinition WithProfile(RoleDefinition r, string property, string value)
    {
        var node = System.Text.Json.JsonSerializer.SerializeToNode(r, RoleRegistry.JsonOptions)!.AsObject();
        node[property] = value;
        return node.Deserialize<RoleDefinition>(RoleRegistry.JsonOptions)!;
    }

    bool _pendingDelete;

    /// <summary>Delete a user profile. If roles use it, the first click warns and lists them; click again to confirm.</summary>
    [RelayCommand]
    private void Delete()
    {
        if (!CanRenameOrDelete || SelectedProfileName == null) return;
        var name = SelectedProfileName;
        bool used = !UsedBy.StartsWith("Not used", StringComparison.Ordinal);
        if (used && !_pendingDelete)
        {
            _pendingDelete = true;
            Message = $"{UsedBy}. Those roles will get no body {(IsCut ? "cuts" : "fit bonus")} until you pick another profile. Click Delete again to confirm.";
            return;
        }
        var file = CopyUser();
        if (IsCut) file.CutProfiles.RemoveAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        else file.FitProfiles.RemoveAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        Persist(file, null, $"Deleted \"{name}\".");
    }

    /// <summary>Remove the user's override of a built-in profile.</summary>
    [RelayCommand]
    private void Reset()
    {
        if (!CanReset || SelectedProfileName == null) return;
        var name = SelectedProfileName;
        var file = CopyUser();
        if (IsCut) file.CutProfiles.RemoveAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        else file.FitProfiles.RemoveAll(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        Persist(file, name, $"\"{name}\" is back to the built-in version.");
    }

    [RelayCommand]
    private void AddRow()
    {
        if (!IsEditable) return;
        if (IsCut)
        {
            var r = new CutRowVm
            {
                Attribute = AttributeChoices.First(a => a.Key == "physical_contact"),
                Cut = 2, Min = 80,
                Metric1 = MetricChoices.First(m => m.Key == "torso_collision"), Op1 = OpChoices[0], Value1 = 52.5m,
            };
            Hook(r);
            CutRows.Add(r);
        }
        else
        {
            int g = FitRows.Count == 0 ? 1 : (int)(FitRows.Max(x => x.Group ?? 1) + 1);
            var r = new FitRowVm
            {
                Group = g, Points = 2,
                Metric = MetricChoices.First(m => m.Key == "height"), Op = OpChoices[0], Value = 185,
            };
            Hook(r);
            FitRows.Add(r);
        }
        Touch();
    }

    [RelayCommand]
    private void RemoveCutRow(CutRowVm? row)
    {
        if (row != null && IsEditable && CutRows.Remove(row)) Touch();
    }

    [RelayCommand]
    private void RemoveFitRow(FitRowVm? row)
    {
        if (row != null && IsEditable && FitRows.Remove(row)) Touch();
    }

    internal static Option Find(IReadOnlyList<Option> list, string? key) =>
        list.FirstOrDefault(o => o.Key.Equals(key ?? "", StringComparison.OrdinalIgnoreCase)) ?? list[0];
}

/// <summary>One floor-cut rule: "lower Attribute by Cut (min Min) when Metric1 … [and/or Metric2 …]".</summary>
public partial class CutRowVm : ObservableObject
{
    [ObservableProperty] private Option _attribute = BodyProfileEditorViewModel.AttributeChoices[0];
    [ObservableProperty] private decimal? _cut = 2;
    [ObservableProperty] private decimal? _min = 80;
    [ObservableProperty] private Option _metric1 = BodyProfileEditorViewModel.MetricChoices[0];
    [ObservableProperty] private Option _op1 = BodyProfileEditorViewModel.OpChoices[0];
    [ObservableProperty] private decimal? _value1;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasSecond))] private Option _join = BodyProfileEditorViewModel.JoinChoices[0];
    [ObservableProperty] private Option _metric2 = BodyProfileEditorViewModel.MetricChoices[0];
    [ObservableProperty] private Option _op2 = BodyProfileEditorViewModel.OpChoices[0];
    [ObservableProperty] private decimal? _value2;

    public bool HasSecond => Join.Key != "";

    /// <summary>Editor row for a rule, or null when the rule can't be shown (skills / 3+ conditions).</summary>
    public static CutRowVm? From(BodyCutRule r)
    {
        if (r.When.Count is < 1 or > 2 || r.When.Any(c => c.IsSkill)) return null;
        var row = new CutRowVm
        {
            Attribute = BodyProfileEditorViewModel.Find(BodyProfileEditorViewModel.AttributeChoices, r.Attribute),
            Cut = r.Cut,
            Min = r.Min,
            Metric1 = BodyProfileEditorViewModel.Find(BodyProfileEditorViewModel.MetricChoices, r.When[0].Metric),
            Op1 = BodyProfileEditorViewModel.Find(BodyProfileEditorViewModel.OpChoices, r.When[0].Op),
            Value1 = (decimal)r.When[0].Value,
        };
        if (r.When.Count == 2)
        {
            row.Join = BodyProfileEditorViewModel.Find(BodyProfileEditorViewModel.JoinChoices,
                string.Equals(r.Match, "any", StringComparison.OrdinalIgnoreCase) ? "any" : "all");
            row.Metric2 = BodyProfileEditorViewModel.Find(BodyProfileEditorViewModel.MetricChoices, r.When[1].Metric);
            row.Op2 = BodyProfileEditorViewModel.Find(BodyProfileEditorViewModel.OpChoices, r.When[1].Op);
            row.Value2 = (decimal)r.When[1].Value;
        }
        return row;
    }

    public BodyCutRule ToRule()
    {
        var rule = new BodyCutRule
        {
            Attribute = Attribute.Key,
            Cut = (int)(Cut ?? 0),
            Min = (int)(Min ?? 0),
            Match = HasSecond && Join.Key == "any" ? "any" : "all",
            When = { new BodyCondition { Metric = Metric1.Key, Op = Op1.Key, Value = (double)(Value1 ?? 0) } },
        };
        if (HasSecond)
            rule.When.Add(new BodyCondition { Metric = Metric2.Key, Op = Op2.Key, Value = (double)(Value2 ?? 0) });
        return rule;
    }
}

/// <summary>
/// One fit bonus line: "+Points when Metric at least/at most Value [and has Skill]". Lines with the same
/// Group are alternatives: the first that matches counts (e.g. +5 at ≥265, else +2 at ≥258).
/// </summary>
public partial class FitRowVm : ObservableObject
{
    [ObservableProperty] private decimal? _group = 1;
    [ObservableProperty] private decimal? _points = 2;
    [ObservableProperty] private Option _metric = BodyProfileEditorViewModel.MetricChoices[0];
    [ObservableProperty] private Option _op = BodyProfileEditorViewModel.OpChoices[0];
    [ObservableProperty] private decimal? _value;
    [ObservableProperty] private string _skill = "";
    [ObservableProperty] private string _text = "";

    public static FitRowVm? From(BodyFitTier t, int group)
    {
        var metrics = t.When.Where(c => !c.IsSkill).ToList();
        var skills = t.When.Where(c => c.IsSkill).ToList();
        if (metrics.Count != 1 || skills.Count > 1 || string.Equals(t.Match, "any", StringComparison.OrdinalIgnoreCase))
            return null;
        return new FitRowVm
        {
            Group = group,
            Points = (decimal)t.Points,
            Metric = BodyProfileEditorViewModel.Find(BodyProfileEditorViewModel.MetricChoices, metrics[0].Metric),
            Op = BodyProfileEditorViewModel.Find(BodyProfileEditorViewModel.OpChoices, metrics[0].Op),
            Value = (decimal)metrics[0].Value,
            Skill = skills.FirstOrDefault()?.Skill ?? "",
            Text = t.Text ?? "",
        };
    }

    public BodyFitTier ToTier()
    {
        var tier = new BodyFitTier
        {
            Points = (double)(Points ?? 0),
            When = { new BodyCondition { Metric = Metric.Key, Op = Op.Key, Value = (double)(Value ?? 0) } },
            Text = string.IsNullOrWhiteSpace(Text) ? null : Text,
        };
        if (!string.IsNullOrWhiteSpace(Skill))
            tier.When.Add(new BodyCondition { Op = "has skill", Skill = Skill.Trim() });
        return tier;
    }
}
