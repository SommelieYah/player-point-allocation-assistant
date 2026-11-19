using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>One line of the Overview "Forced targets" list.</summary>
public sealed class ForcedTargetRow
{
    public string Attribute { get; init; } = "";
    public int Target { get; init; }
    public int Index { get; init; }
    public string Label => $"{Index + 1}. {AttributeRules.DisplayName(Attribute)} {Target}";
}

/// <summary>Overview → Forced targets for the selected card in its current role.</summary>
public partial class MainViewModel
{
    /// <summary>Effective forced targets for the selected card + role (card override, else role's).</summary>
    public ObservableCollection<ForcedTargetRow> SelectedForcedTargets { get; } = new();

    /// <summary>Trainable attributes for the add box (training-category order).</summary>
    public IReadOnlyList<string> ForcedAttributeOptions { get; } = ProgressionEngine.CategoryDisplayOrder
        .SelectMany(c => ProgressionEngine.Categories[c])
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    [ObservableProperty] private string _newForcedAttribute = "speed";
    [ObservableProperty] private decimal? _newForcedValue = 90;

    public bool SelectedForcedIsCustom =>
        SelectedRow?.Player != null && ForcedTargetStore.HasOverride(SelectedRow.Player.PlayerId, SelectedRow.Methodology);
    public bool SelectedForcedIsRole => SelectedRow != null && !SelectedForcedIsCustom;
    public bool HasSelectedForcedTargets => SelectedForcedTargets.Count > 0;

    /// <summary>Where the list comes from and whether it shaped the plan.</summary>
    public string SelectedForcedSourceText
    {
        get
        {
            var row = SelectedRow;
            if (row?.Player == null) return "";
            bool locked = ManualLevelStore.TryGet(row.Player.PlayerId, row.Methodology) != null;
            string src = SelectedForcedIsCustom
                ? (SelectedForcedTargets.Count == 0 ? "Customised for this card: none (normal planning)" : "Customised for this card")
                : (SelectedForcedTargets.Count == 0 ? $"None for {row.Methodology}: normal planning" : $"From role {row.Methodology}");
            if (locked && SelectedForcedTargets.Count > 0) src += " · skipped: manual level pins are set";
            return src;
        }
    }

    void RebuildSelectedForcedTargets()
    {
        SelectedForcedTargets.Clear();
        var row = SelectedRow;
        if (row?.Player != null && !string.IsNullOrEmpty(row.Methodology))
        {
            var list = ForcedTargetStore.Effective(row.Player.PlayerId, row.Methodology);
            for (int i = 0; i < list.Count; i++)
                SelectedForcedTargets.Add(new ForcedTargetRow { Attribute = list[i].Attribute, Target = list[i].Target, Index = i });
        }
        OnPropertyChanged(nameof(SelectedForcedIsCustom));
        OnPropertyChanged(nameof(SelectedForcedIsRole));
        OnPropertyChanged(nameof(HasSelectedForcedTargets));
        OnPropertyChanged(nameof(SelectedForcedSourceText));
    }

    /// <summary>Start a card-specific list (copy of the role's).</summary>
    [RelayCommand]
    private void CustomiseForcedTargets()
    {
        var row = SelectedRow;
        if (row?.Player == null) return;
        SaveForcedTargets(row, ProgressionEngine.GetRoleForcedTargets(row.Methodology));
    }

    /// <summary>Drop the card's list: back to the role's targets.</summary>
    [RelayCommand]
    private void UseRoleForcedTargets()
    {
        var row = SelectedRow;
        if (row?.Player == null) return;
        ForcedTargetStore.Remove(row.Player.PlayerId, row.Methodology);
        ApplyForcedTargetChange(row, "uses the role's forced targets again");
    }

    [RelayCommand]
    private void AddForcedTarget()
    {
        var row = SelectedRow;
        if (row?.Player == null || NewForcedValue is not { } v) return;
        var attr = (NewForcedAttribute ?? "").Trim().ToLowerInvariant();
        if (!ProgressionEngine.IsTrainableAttribute(attr)) { Log($"Forced target: '{NewForcedAttribute}' isn't a trainable attribute."); return; }
        var list = CurrentForcedList(row).Where(t => !string.Equals(t.Attribute, attr, StringComparison.OrdinalIgnoreCase)).ToList();
        list.Add(new ForcedTarget(attr, (int)Math.Clamp(v, ForcedTarget.MinTarget, ForcedTarget.MaxTarget)));
        SaveForcedTargets(row, list);
    }

    [RelayCommand]
    private void RemoveForcedTarget(ForcedTargetRow? item)
    {
        var row = SelectedRow;
        if (row?.Player == null || item == null) return;
        var list = CurrentForcedList(row);
        if (item.Index < 0 || item.Index >= list.Count) return;
        list.RemoveAt(item.Index);
        SaveForcedTargets(row, list);
    }

    [RelayCommand]
    private void MoveForcedTargetUp(ForcedTargetRow? item) => MoveForcedTarget(item, -1);

    [RelayCommand]
    private void MoveForcedTargetDown(ForcedTargetRow? item) => MoveForcedTarget(item, +1);

    void MoveForcedTarget(ForcedTargetRow? item, int delta)
    {
        var row = SelectedRow;
        if (row?.Player == null || item == null) return;
        var list = CurrentForcedList(row);
        int j = item.Index + delta;
        if (item.Index < 0 || item.Index >= list.Count || j < 0 || j >= list.Count) return;
        (list[item.Index], list[j]) = (list[j], list[item.Index]);
        SaveForcedTargets(row, list);
    }

    static List<ForcedTarget> CurrentForcedList(PlayerRow row) =>
        ForcedTargetStore.Effective(row.Player.PlayerId, row.Methodology).Select(t => t.Clone()).ToList();

    void SaveForcedTargets(PlayerRow row, IEnumerable<ForcedTarget> list)
    {
        ForcedTargetStore.Save(row.Player.PlayerId, row.Methodology, list);
        ApplyForcedTargetChange(row, "forced targets saved for this card");
    }

    /// <summary>Re-plan the card (all its cached roles), refresh ranks/grid and keep it selected.</summary>
    void ApplyForcedTargetChange(PlayerRow row, string what)
    {
        var pid = row.Player.PlayerId;
        foreach (var k in _cache.Keys.Where(k => k.Item1 == pid).ToList())
            _cache.TryRemove(k, out _);
        var result = GetOrAllocate(row.Player, row.Methodology);
        row.Result = result;
        ApplyRank(result, row.Methodology);

        OnPropertyChanged(nameof(SelectedRow));
        RebuildSelectedCategoryLevels();
        OnSelectedRowChanged(row);
        InvalidateRoleRanks();
        RefreshGrid();
        SelectedRow = Rows.FirstOrDefault(r => r.Player.PlayerId == pid && r.Methodology == row.Methodology) ?? row;
        RebuildSelectedForcedTargets();
        var desc = ForcedTargetStore.Describe(ForcedTargetStore.Effective(pid, row.Methodology));
        Log($"{row.Player.Name} ({row.Methodology}) {what}: {(desc.Length == 0 ? "none" : desc)} → After {result.ScoreAfter:F1}.");
    }
}
