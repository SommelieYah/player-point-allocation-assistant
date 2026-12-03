using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>
/// One bench rule in the First 23 editor (see <see cref="First23SlotsStore.BenchRuleDto"/>): for its roles,
/// the near-top cards with the highest total of its stats go to the bench or the First XI first.
/// </summary>
public partial class BenchRuleViewModel : ObservableObject
{
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private bool _enabled = true;

    /// <summary>0 = Bench (subs get the highest totals), 1 = First XI.</summary>
    [ObservableProperty] private int _bestToIndex;

    /// <summary>Only cards within this much Fit of the best card in the role are compared.</summary>
    [ObservableProperty] private decimal _fitWindow = 3.0m;

    public ObservableCollection<string> Roles { get; } = new();
    public ObservableCollection<string> Stats { get; } = new();

    /// <summary>Picked in the "Add role" box; added with <see cref="AddRoleCommand"/>.</summary>
    [ObservableProperty] private string? _roleToAdd;

    /// <summary>Picked in the "Add stat" box; added with <see cref="AddStatCommand"/>.</summary>
    [ObservableProperty] private string? _statToAdd;

    /// <summary>Raised when anything in the rule changes (the editor previews again).</summary>
    public event EventHandler? Changed;

    public BenchRuleViewModel()
    {
        Roles.CollectionChanged += (_, _) => { OnPropertyChanged(nameof(Summary)); Changed?.Invoke(this, EventArgs.Empty); };
        Stats.CollectionChanged += (_, _) => { OnPropertyChanged(nameof(Summary)); Changed?.Invoke(this, EventArgs.Empty); };
    }

    partial void OnNameChanged(string value) => Changed?.Invoke(this, EventArgs.Empty);
    partial void OnEnabledChanged(bool value) => Changed?.Invoke(this, EventArgs.Empty);
    partial void OnFitWindowChanged(decimal value) => Changed?.Invoke(this, EventArgs.Empty);
    partial void OnBestToIndexChanged(int value)
    {
        OnPropertyChanged(nameof(Summary));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>One line in plain words, e.g. "Highest Speed + Acceleration → bench".</summary>
    public string Summary =>
        Stats.Count == 0 || Roles.Count == 0
            ? "Pick at least one role and one stat."
            : $"Highest {string.Join(" + ", Stats.Select(StatLabel))} → {(BestToIndex == 1 ? "First XI" : "bench")}";

    /// <summary>"att_awareness" → "Offensive Awareness", "speed" → "Speed".</summary>
    public static string StatLabel(string attr) => attr switch
    {
        "att_awareness" => "Offensive Awareness",
        "def_awareness" => "Defensive Awareness",
        "def_engagement" => "Defensive Engagement",
        "physical_contact" => "Physical Contact",
        "gk_awareness" => "GK Awareness",
        "gk_catching" => "GK Catching",
        "gk_parrying" => "GK Parrying",
        "gk_reflexes" => "GK Reflexes",
        "gk_reach" => "GK Reach",
        _ => string.Join(" ", attr.Split('_').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..])),
    };

    /// <summary>For the editor's stat chips and pickers: attribute key → readable name.</summary>
    public static Avalonia.Data.Converters.FuncValueConverter<string?, string> StatLabelConverter { get; } =
        new(s => s == null ? "" : StatLabel(s));

    [RelayCommand]
    private void AddRole()
    {
        var r = RoleToAdd;
        if (!string.IsNullOrWhiteSpace(r) && !Roles.Contains(r, StringComparer.OrdinalIgnoreCase)) Roles.Add(r);
        RoleToAdd = null;
    }

    [RelayCommand]
    private void RemoveRole(string? role)
    {
        if (role != null) Roles.Remove(role);
    }

    [RelayCommand]
    private void AddStat()
    {
        var s = StatToAdd;
        if (!string.IsNullOrWhiteSpace(s) && !Stats.Contains(s, StringComparer.OrdinalIgnoreCase)) Stats.Add(s);
        StatToAdd = null;
    }

    [RelayCommand]
    private void RemoveStat(string? stat)
    {
        if (stat != null) Stats.Remove(stat);
    }

    public static BenchRuleViewModel FromDto(First23SlotsStore.BenchRuleDto d)
    {
        var vm = new BenchRuleViewModel
        {
            Name = d.Name ?? "",
            Enabled = d.Enabled,
            BestToIndex = string.Equals(d.BestTo, "Starter", StringComparison.OrdinalIgnoreCase) ? 1 : 0,
            FitWindow = (decimal)Math.Clamp(d.FitWindow, 0, 50),
        };
        foreach (var r in d.Roles ?? new()) vm.Roles.Add(r);
        foreach (var s in d.Stats ?? new()) vm.Stats.Add(s);
        return vm;
    }

    public First23SlotsStore.BenchRuleDto ToDto() => new()
    {
        Name = Name ?? "",
        Enabled = Enabled,
        Roles = Roles.ToList(),
        Stats = Stats.ToList(),
        BestTo = BestToIndex == 1 ? "Starter" : "Sub",
        FitWindow = (double)FitWindow,
    };
}
