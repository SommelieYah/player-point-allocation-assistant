using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>
/// Role (methodology) editor: edit built-ins (saved as overrides) or create custom roles.
/// Every change re-validates and re-runs a live allocation preview (saved role vs draft) for a chosen card.
/// Saving writes roles.user.json and applies it to <see cref="RoleRegistry"/> (the main window then recalculates).
/// </summary>
public partial class RoleEditorViewModel : ObservableObject, IDisposable
{
    readonly IReadOnlyList<Player> _players;
    readonly Action<string>? _log;
    readonly DispatcherTimer _debounce;
    readonly ProgressionEngine _engine = new();
    string _baselineJson = "";
    string? _originalName;          // name of the role being edited in the registry (null = new, unsaved)
    bool _loading;                  // suppress change tracking while populating the draft
    string? _previewKey;

    // ---------- option lists ----------
    public IReadOnlyList<string> AttributeOptions { get; } = ProgressionEngine.CategoryDisplayOrder
        .SelectMany(c => ProgressionEngine.Categories[c])
        .Where(a => a != "stamina")
        .Distinct()
        .ToList();
    public IReadOnlyList<string> PositionOptions { get; } = RoleRegistry.KnownPositions;
    public IReadOnlyList<ProgressionEngine.RoleFamily> FamilyOptions { get; } =
        Enum.GetValues<ProgressionEngine.RoleFamily>();
    /// <summary>Built-in + user body cut profile names (refreshed when body profiles change).</summary>
    public IReadOnlyList<string> BodyCutOptions => BodyProfileRegistry.CutNames;
    /// <summary>Built-in + user body fit profile names.</summary>
    public IReadOnlyList<string> BodyFitOptions => BodyProfileRegistry.FitNames;
    public ObservableCollection<string> SubOfOptions { get; } = new();
    public IReadOnlyList<string> KnownSkills { get; }
    public IReadOnlyList<PreviewPlayerItem> PreviewPlayers { get; }

    // ---------- role list ----------
    public ObservableCollection<RoleListItem> Roles { get; } = new();
    [ObservableProperty] private string _roleFilter = "";
    [ObservableProperty] private RoleListItem? _selectedRole;

    // ---------- draft ----------
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _notes = "";
    /// <summary>One plain-English line shown when hovering the role in the main window.</summary>
    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private string _position = "CF";
    [ObservableProperty] private ProgressionEngine.RoleFamily _family = ProgressionEngine.RoleFamily.Attack;
    [ObservableProperty] private bool _isSub;
    [ObservableProperty] private string? _subOf;
    [ObservableProperty] private bool _inShortlist = true;
    /// <summary>Another position the card must also be able to play ("(none)" = only the role's position).</summary>
    [ObservableProperty] private string _alsoPlaysAt = AlsoPlaysAtNone;
    public const string AlsoPlaysAtNone = "(none)";
    public IReadOnlyList<string> AlsoPlaysAtOptions { get; } = new[] { AlsoPlaysAtNone }.Concat(RoleRegistry.KnownPositions).ToList();
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(BodyCutDescription))]
    private string _bodyCutProfile = BodyProfileRegistry.NoneName;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(BodyFitDescription))]
    private string _bodyFitProfile = BodyProfileRegistry.NoneName;

    public string BodyCutDescription =>
        BodyProfileRegistry.GetCut(BodyCutProfile)?.Description ?? $"\"{BodyCutProfile}\" doesn't exist — no body cuts apply.";
    public string BodyFitDescription =>
        BodyProfileRegistry.GetFit(BodyFitProfile)?.Description ?? $"\"{BodyFitProfile}\" doesn't exist — no body fit bonus.";

    /// <summary>Body profiles section (shared by all roles).</summary>
    public BodyProfileEditorViewModel BodyProfiles { get; private set; } = null!;

    void OnBodyProfilesSaved()
    {
        foreach (var p in new[] { nameof(BodyCutOptions), nameof(BodyFitOptions), nameof(BodyCutDescription), nameof(BodyFitDescription) })
            OnPropertyChanged(p);
        _debounce?.Stop();
        Recheck();
    }
    [ObservableProperty] private bool _warnWithoutSlideTackle;
    /// <summary>Preferred player playing styles, comma-separated (Fit bonus on a match).</summary>
    [ObservableProperty] private string _preferredPlaystylesText = "";
    /// <summary>Wide role prefers an inverted card (natural-side cards lose weak-foot points in the score).</summary>
    [ObservableProperty] private bool _preferInvertedFoot;
    /// <summary>First-touch role: the card's weak-foot first touch (Ball Control) counts in the score.</summary>
    [ObservableProperty] private bool _scoreWeakFootTouch;
    [ObservableProperty] private bool _scoreWeakFootPass;
    [ObservableProperty] private double _stageS;
    [ObservableProperty] private double _stageA;
    [ObservableProperty] private double _stageB;
    [ObservableProperty] private double _completionS;
    [ObservableProperty] private double _completionA;
    [ObservableProperty] private double _completionB;
    [ObservableProperty] private double _abA;
    [ObservableProperty] private double _abB;

    public ObservableCollection<FloorRow> FloorsS { get; } = new();
    public ObservableCollection<FloorRow> FloorsA { get; } = new();
    public ObservableCollection<FloorRow> FloorsB { get; } = new();
    public ObservableCollection<TextRow> RequiredSkills { get; } = new();
    public ObservableCollection<TextRow> CoreSkills { get; } = new();
    /// <summary>Ordered forced targets (trained first, before normal planning). Empty = normal planning.</summary>
    public ObservableCollection<ForcedTargetEditRow> ForcedTargets { get; } = new();
    public ObservableCollection<SkillRuleToggle> SkillRules { get; } = new();
    public ObservableCollection<AttrToggle> ResidualSinks { get; } = new();
    /// <summary>Scored, not trained (<see cref="RoleDefinition.RatedStats"/>).</summary>
    public ObservableCollection<AttrToggle> RatedStats { get; } = new();
    [ObservableProperty] private string _newRequiredSkill = "";
    [ObservableProperty] private string _newCoreSkill = "";

    // ---------- state ----------
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private bool _isNameEditable = true;
    [ObservableProperty] private string _originText = "";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private bool _showUnsavedBanner;
    [ObservableProperty] private string _unsavedBannerText = "";
    [ObservableProperty] private bool _advancedExpanded;
    public ObservableCollection<string> Errors { get; } = new();
    public ObservableCollection<string> Warnings { get; } = new();
    /// <summary>Targets of this role (rules applied) that sit just off a game threshold (Data/thresholds.builtin.json).</summary>
    public ObservableCollection<string> ThresholdNotes { get; } = new();
    public bool HasErrors => Errors.Count > 0;
    public bool HasWarnings => Warnings.Count > 0;
    public bool HasThresholdNotes => ThresholdNotes.Count > 0;
    /// <summary>Bulk rules that change this role's targets (they apply on top of what you edit here).</summary>
    [ObservableProperty] private string _ruleNote = "";
    public bool HasRuleNote => RuleNote.Length > 0;
    partial void OnRuleNoteChanged(string value) => OnPropertyChanged(nameof(HasRuleNote));

    /// <summary>Role editor → Change targets across roles (bulk rules + threshold check).</summary>
    public BulkTargetsViewModel BulkTargets { get; private set; } = null!;
    public bool CanSave => IsDirty && !HasErrors;
    public string DeleteResetLabel => _originalName == null ? "Discard new"
        : RoleRegistry.OriginOf(_originalName) switch
        {
            RoleOrigin.Modified => "Reset to built-in",
            RoleOrigin.Custom => "Delete role",
            _ => "Reset to built-in"
        };
    public bool CanDeleteReset => _originalName == null
        || RoleRegistry.OriginOf(_originalName) != RoleOrigin.BuiltIn;

    RoleListItem? _pendingSelection;
    bool _closeAfterResolve;

    /// <summary>Raised when the window should close (after the user resolved unsaved changes).</summary>
    public event EventHandler? CloseRequested;

    // ---------- preview ----------
    [ObservableProperty] private PreviewPlayerItem? _previewPlayer;
    [ObservableProperty] private int _previewPoints = 60;
    [ObservableProperty] private string _previewHeader = "Pick a card to preview";
    public ObservableCollection<PreviewCompareRow> PreviewSummary { get; } = new();
    public ObservableCollection<PreviewCompareRow> PreviewLevels { get; } = new();
    public ObservableCollection<PreviewFloorRow> PreviewFloors { get; } = new();

    public RoleEditorViewModel(IReadOnlyList<Player> players, string? initialRole = null, Action<string>? log = null,
        string? showAs = null, Action<string>? showAsChanged = null)
    {
        _players = players;
        _log = log;
        _showAs = ShowAsOptions.Contains(showAs) ? showAs! : ShowAsOptions[0];
        _showAsChanged = showAsChanged;

        PreviewPlayers = players
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new PreviewPlayerItem
            {
                Player = p,
                Display = $"{p.Name} · {p.Position}" + (p.ProgressionPoints > 0 ? $" · {p.ProgressionPoints} pts" : "")
            })
            .ToList();

        KnownSkills = players.SelectMany(p => p.Skills)
            .Concat(RoleRegistry.All.SelectMany(r => r.RequiredSkills.Concat(r.CoreSkills)))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var (id, desc) in SkillRuleCatalog.Descriptions)
        {
            var t = new SkillRuleToggle { Id = id, Description = desc };
            t.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(SkillRuleToggle.IsOn)) Touch(); };
            SkillRules.Add(t);
        }
        foreach (var a in AttributeOptions)
        {
            var t = new AttrToggle { Attr = a };
            t.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AttrToggle.IsOn)) Touch(); };
            ResidualSinks.Add(t);
            var rated = new AttrToggle { Attr = a };
            rated.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AttrToggle.IsOn)) Touch(); };
            RatedStats.Add(rated);
        }
        foreach (var c in new[] { FloorsS, FloorsA, FloorsB })
            c.CollectionChanged += (_, _) => Touch();
        RequiredSkills.CollectionChanged += (_, _) => Touch();
        CoreSkills.CollectionChanged += (_, _) => Touch();
        ForcedTargets.CollectionChanged += (_, _) => Touch();
        Errors.CollectionChanged += (_, _) => { OnPropertyChanged(nameof(HasErrors)); OnPropertyChanged(nameof(CanSave)); };
        Warnings.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasWarnings));
        ThresholdNotes.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasThresholdNotes));

        BodyProfiles = new BodyProfileEditorViewModel(OnBodyProfilesSaved);
        BulkTargets = new BulkTargetsViewModel(players, OnTargetRulesSaved);

        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Recheck(); };

        var first = RoleRegistry.Get(initialRole) ?? RoleRegistry.All.FirstOrDefault();
        if (first != null)
        {
            _openPositions.Add(first.Position);
            if (first.IsSub && first.SubOf != null) _openSubs.Add(first.SubOf);
        }
        RebuildRoleList();
        var start = Roles.FirstOrDefault(r => !r.IsHeader && r.Name == first?.Name) ?? Roles.FirstOrDefault(r => !r.IsHeader);
        if (start != null)
        {
            SetSelectedRoleSilently(start);
            LoadRole(start.Name);
        }

        // Default preview card: first with progression points
        PreviewPlayer = PreviewPlayers.FirstOrDefault(p => p.Player.ProgressionPoints > 0) ?? PreviewPlayers.FirstOrDefault();
    }

    // ================= Show targets as =================

    /// <summary>How targets are shown: plain-language abilities with levels, or attribute names with numbers.</summary>
    public IReadOnlyList<string> ShowAsOptions { get; } = new[] { "Plain words", "Attributes" };
    readonly Action<string>? _showAsChanged;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlainWords), nameof(IsAttributes))]
    private string _showAs;

    public bool IsPlainWords => ShowAs == "Plain words";
    public bool IsAttributes => !IsPlainWords;
    partial void OnShowAsChanged(string value) => _showAsChanged?.Invoke(value);
    partial void OnIsDirtyChanged(bool value) => OnPropertyChanged(nameof(CanCreateSub));

    // ================= Squad, "Same as", Copy from starter =================

    /// <summary>The open role is a sub whose starter exists: offer "Copy from starter".</summary>
    public bool CanCopyFromStarter => IsSub && !string.IsNullOrEmpty(SubOf) && RoleRegistry.Exists(SubOf);

    /// <summary>
    /// Fill this sub's targets, skills, body and preferences from its starter, as a starting point for how it
    /// should play off the bench. Super-Sub stays first in the skills when the sub already had it.
    /// </summary>
    [RelayCommand]
    private void CopyFromStarter()
    {
        if (!CanCopyFromStarter) return;
        var st = RoleRegistry.GetWithoutRules(SubOf) ?? RoleRegistry.Get(SubOf)!;
        bool superSub = RequiredSkills.Any(r => string.Equals(r.Text.Trim(), "Super-Sub", StringComparison.OrdinalIgnoreCase));
        FillFloors(FloorsS, "S", st.Floors.S);
        FillFloors(FloorsA, "A", st.Floors.A);
        FillFloors(FloorsB, "B", st.Floors.B);
        var skills = st.RequiredSkills.Where(x => x != "Super-Sub").ToList();
        if (superSub) skills = new[] { "Super-Sub" }.Concat(skills.Take(PositionSetups.MaxSkills - 1)).ToList();
        FillText(RequiredSkills, skills);
        BodyCutProfile = st.BodyCutProfile;
        BodyFitProfile = st.BodyFitProfile;
        PreferredPlaystylesText = string.Join(", ", st.PreferredPlaystyles);
        PreferInvertedFoot = st.PreferInvertedFoot;
        ScoreWeakFootTouch = st.ScoreWeakFootTouch;
        ScoreWeakFootPass = st.ScoreWeakFootPass;
        var rated = new HashSet<string>(st.RatedStats, StringComparer.Ordinal);
        foreach (var t in RatedStats) t.IsOn = rated.Contains(t.Attr);
        StatusText = $"Copied from {st.Name}. Change what this sub should do differently, then Save.";
        Touch();
    }

    /// <summary>A right-hand role (RB / RMF / RWF): offer "Same as" its left-hand partner.</summary>
    public bool HasCopyChoice => PositionSetups.MirrorOf.ContainsKey(Position);
    public string CopyLabel => PositionSetups.MirrorOf.TryGetValue(Position, out var l) ? $"Same as {l}" : "";
    public string CopyTip => PositionSetups.MirrorOf.TryGetValue(Position, out var l)
        ? $"Ticked: the {Position} squad roles copy the {l} squad roles (paired by name, e.g. {l}-Def → {Position}-Def), starter and sub. Edit them on {l}."
        : "";

    /// <summary>The open role's position copies its left-hand partner (read from positions.user.json).</summary>
    public bool CopiesPartner
    {
        get => HasCopyChoice && Squad.CopiedFrom(Position) != null;
        set
        {
            if (value == CopiesPartner) return;
            if (value)
            {
                // Ticking replaces the right-hand roles' targets: ask first
                PendingCopyText = $"Ticking 'Same as {PositionSetups.MirrorOf[Position]}' replaces the targets, skills, body and preferences " +
                                  $"of the {Position} squad roles (and their subs) with copies of the {PositionSetups.MirrorOf[Position]} ones.";
                OnPropertyChanged(nameof(CopiesPartner));
                return;
            }
            ApplyCopy(false);
        }
    }

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasPendingCopy))] private string _pendingCopyText = "";
    public bool HasPendingCopy => PendingCopyText.Length > 0;

    [RelayCommand] private void ConfirmCopy() => ApplyCopy(true);
    [RelayCommand] private void CancelCopy() => PendingCopyText = "";

    void ApplyCopy(bool on)
    {
        PendingCopyText = "";
        string? error;
        try { error = Squad.SetCopy(Position, on); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) { error = ex.Message; }
        if (error != null) { StatusText = error; OnPropertyChanged(nameof(CopiesPartner)); return; }
        _log?.Invoke(on ? $"{Position} now copies {PositionSetups.MirrorOf[Position]}." : $"{Position} no longer copies {PositionSetups.MirrorOf[Position]}.");
        var keep = _originalName;
        AfterRegistryWrite(keep);
        StatusText = on ? $"{Position} now copies {PositionSetups.MirrorOf[Position]}." : $"{Position} can now be edited on its own.";
    }

    // ---- Squad priority and "at most N in the XI" for the open role ----

    /// <summary>The open role is in the squad (a starter ticked Squad).</summary>
    public bool IsSquadRole => !IsSub && _originalName != null && Squad.PriorityOf(_originalName) >= 0;

    /// <summary>Its position copies the left-hand side, so order and limits are set there.</summary>
    public bool SquadSettingsLocked => IsSquadRole && Squad.CopiedFrom(Position) != null;
    public bool SquadSettingsEditable => IsSquadRole && !SquadSettingsLocked;

    /// <summary>e.g. "1st of 2 CB squad roles: the First 23 fills CB seats in this order."</summary>
    public string SquadPriorityText
    {
        get
        {
            if (!IsSquadRole) return "";
            int i = Squad.PriorityOf(_originalName!);
            int n = Squad.Order().TryGetValue(Position, out var l) ? l.Count : 1;
            string text = $"{Ordinal(i + 1)} of {n} {Position} squad role{(n == 1 ? "" : "s")}: the First 23 fills {Position} seats in this order.";
            return SquadSettingsLocked ? text + $" Set on {Squad.CopiedFrom(Position)} ('{CopyLabel}' is ticked)." : text;
        }
    }

    static string Ordinal(int n) => n switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => n + "th" };

    /// <summary>"At most N in the XI" for the open squad role; null = no limit.</summary>
    public decimal? SquadMax
    {
        get => IsSquadRole && Squad.MaxOf(_originalName!) is { } m ? m : null;
        set
        {
            if (!IsSquadRole) return;
            int? max = value is { } v && v >= 1 ? (int)v : null;
            string? error;
            try { error = Squad.SetMax(_originalName!, max); }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) { error = ex.Message; }
            StatusText = error ?? (max == null ? $"{_originalName}: no limit in the XI." : $"{_originalName}: at most {max} in the XI.");
            RefreshSquadSettings();
        }
    }

    [RelayCommand] private void MoveSquadEarlier() => MoveSquad(-1);
    [RelayCommand] private void MoveSquadLater() => MoveSquad(+1);

    void MoveSquad(int delta)
    {
        if (!IsSquadRole) return;
        string? error;
        try { error = Squad.Move(_originalName!, delta); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) { error = ex.Message; }
        if (error != null) { StatusText = error; return; }
        RefreshSquadTicks();
        RefreshSquadSettings();
    }

    void RefreshSquadSettings()
    {
        OnPropertyChanged(nameof(IsSquadRole));
        OnPropertyChanged(nameof(SquadSettingsLocked));
        OnPropertyChanged(nameof(SquadSettingsEditable));
        OnPropertyChanged(nameof(SquadPriorityText));
        OnPropertyChanged(nameof(SquadMax));
    }

    /// <summary>Squad tick changed in the list: update positions.user.json, or put the tick back and say why.</summary>
    void OnSquadTicked(RoleListItem item, bool on)
    {
        string? error;
        try { error = Squad.SetSquad(item.Name, on); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) { error = ex.Message; }
        if (error != null)
        {
            item.SetSquadSilently(!on);
            StatusText = error;
            return;
        }
        _log?.Invoke($"{item.Name} {(on ? "added to" : "taken out of")} the {RoleRegistry.Get(item.Name)?.Position} squad.");
        StatusText = on ? $"{item.Name} is in the squad: the First 23 can pick it." : $"{item.Name} is out of the squad.";
        RefreshSquadTicks();
        RefreshSquadSettings();
    }

    void RefreshSquadTicks()
    {
        var layout = PositionLayoutStore.Load();
        var squad = layout.Positions.SelectMany(p => p.Builds).Select(b => b.Role).ToHashSet(StringComparer.Ordinal);
        var copied = layout.Positions.Where(p => p.SameAs != null).Select(p => p.Position).ToHashSet();
        var rank = layout.Positions.Where(p => p.Builds.Count > 1)
            .SelectMany(p => p.Builds.Select((b, i) => (b.Role, i)))
            .ToDictionary(x => x.Role, x => x.i + 1, StringComparer.Ordinal);
        foreach (var r in Roles.Where(r => !r.IsHeader))
        {
            r.SetSquadSilently(squad.Contains(r.Name));
            r.SquadLocked = copied.Contains(RoleRegistry.Get(r.Name)?.Position ?? "");
            r.SquadRank = rank.TryGetValue(r.Name, out var k) ? k.ToString() : "";
        }
        var all = RoleRegistry.All;
        foreach (var h in Roles.Where(r => r.IsHeader))
        {
            var starters = all.Where(r => !r.IsSub && r.Position == h.HeaderPosition).ToList();
            h.Summary = $"{starters.Count(r => squad.Contains(r.Name))} of {starters.Count} in squad";
        }
    }

    // ================= role list =================

    // Folding: positions and starters' subs open in the list (the filter box shows every match)
    readonly HashSet<string> _openPositions = new(StringComparer.Ordinal);
    readonly HashSet<string> _openSubs = new(StringComparer.Ordinal);

    /// <summary>Roles grouped by position (GK → CF), each starter followed by its subs.</summary>
    static List<RoleDefinition> OrderedRoles()
    {
        var all = RoleRegistry.All.ToList();
        var placed = new HashSet<string>(StringComparer.Ordinal);
        var ordered = new List<RoleDefinition>();
        foreach (var pos in RoleRegistry.KnownPositions)
        {
            foreach (var r in all.Where(r => r.Position == pos && !r.IsSub))
            {
                if (placed.Add(r.Name)) ordered.Add(r);
                foreach (var sub in all.Where(x => x.IsSub && x.SubOf == r.Name))
                    if (placed.Add(sub.Name)) ordered.Add(sub);
            }
            foreach (var r in all.Where(r => r.Position == pos && placed.Add(r.Name)))
                ordered.Add(r);   // subs whose starter is elsewhere or missing
        }
        ordered.AddRange(all.Where(r => placed.Add(r.Name)));
        return ordered;
    }

    void RebuildRoleList()
    {
        var filter = RoleFilter?.Trim() ?? "";
        bool filtering = filter.Length > 0;
        Roles.Clear();
        var ordered = OrderedRoles();
        var squad = PositionLayoutStore.Load().Positions.SelectMany(p => p.Builds).Select(b => b.Role).ToHashSet(StringComparer.Ordinal);
        foreach (var group in ordered.GroupBy(r => r.Position))
        {
            var rows = group.Where(r => !filtering || r.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
            if (rows.Count == 0) continue;
            bool open = filtering || _openPositions.Contains(group.Key);
            int starters = group.Count(r => !r.IsSub), ticked = group.Count(r => !r.IsSub && squad.Contains(r.Name));
            Roles.Add(new RoleListItem
            {
                IsHeader = true, HeaderPosition = group.Key, IsOpen = open,
                Summary = $"{ticked} of {starters} in squad",
            });
            if (!open) continue;
            foreach (var r in rows)
            {
                bool subsOpen = filtering || (!r.IsSub && _openSubs.Contains(r.Name));
                if (r.IsSub && !filtering && r.SubOf != null && RoleRegistry.Exists(r.SubOf) && !_openSubs.Contains(r.SubOf))
                    continue;   // folded under its starter
                var item = new RoleListItem
                {
                    Name = r.Name, Line = r.Line, Origin = RoleRegistry.OriginOf(r.Name), IsSub = r.IsSub,
                    CanSquad = !r.IsSub && RoleRegistry.SubVariantOf(r.Name) != null,
                    HasSubs = !r.IsSub && ordered.Any(x => x.IsSub && x.SubOf == r.Name),
                    SubsOpen = subsOpen,
                };
                item.SquadTicked = OnSquadTicked;
                Roles.Add(item);
            }
        }
        RefreshSquadTicks();
        SubOfOptions.Clear();
        foreach (var r in RoleRegistry.All.Where(r => !r.IsSub))
            SubOfOptions.Add(r.Name);
    }

    /// <summary>Unfold the role's position (and, for a sub, its starter) so it shows in the list.</summary>
    public void RevealRole(string? name)
    {
        if (name == null || RoleRegistry.Get(name) is not { } r) return;
        bool changed = _openPositions.Add(r.Position);
        if (r.IsSub && r.SubOf != null) changed |= _openSubs.Add(r.SubOf);
        if (!changed && Roles.Any(x => x.Name == name)) return;
        RebuildRoleList();
        SetSelectedRoleSilently(Roles.FirstOrDefault(x => !x.IsHeader && x.Name == _originalName));
    }

    /// <summary>Fold or unfold a position in the list.</summary>
    [RelayCommand]
    private void ToggleGroup(RoleListItem? header)
    {
        if (header?.HeaderPosition is not { } pos) return;
        if (!_openPositions.Remove(pos)) _openPositions.Add(pos);
        RebuildRoleList();
        SetSelectedRoleSilently(Roles.FirstOrDefault(x => !x.IsHeader && x.Name == _originalName));
    }

    /// <summary>Show or hide a starter's subs in the list.</summary>
    [RelayCommand]
    private void ToggleSubs(RoleListItem? starter)
    {
        if (starter == null || starter.IsHeader || starter.IsSub) return;
        if (!_openSubs.Remove(starter.Name)) _openSubs.Add(starter.Name);
        RebuildRoleList();
        SetSelectedRoleSilently(Roles.FirstOrDefault(x => !x.IsHeader && x.Name == _originalName));
    }

    partial void OnRoleFilterChanged(string value)
    {
        var keep = SelectedRole?.Name;
        RebuildRoleList();
        SetSelectedRoleSilently(Roles.FirstOrDefault(r => !r.IsHeader && r.Name == keep));
    }

    /// <summary>
    /// Changes the selection and refreshes the UI without running <see cref="OnSelectedRoleChanged"/>
    /// (no unsaved-changes prompt, no reload). Used when the code itself moves the selection,
    /// e.g. after rebuilding the list, saving, discarding or creating a role.
    /// </summary>
    void SetSelectedRoleSilently(RoleListItem? item)
    {
#pragma warning disable MVVMTK0034 // deliberate: bypass the generated setter's change handler
        _selectedRole = item;
#pragma warning restore MVVMTK0034
        OnPropertyChanged(nameof(SelectedRole));
    }

    partial void OnSelectedRoleChanged(RoleListItem? oldValue, RoleListItem? newValue)
    {
        if (newValue is { IsHeader: true })
        {
            // A position heading folds or unfolds; the open role stays selected
            Dispatcher.UIThread.Post(() => ToggleGroup(newValue));
            return;
        }
        if (newValue == null || newValue.Name == _originalName && !string.IsNullOrEmpty(_originalName)) return;
        if (IsDirty)
        {
            // Keep the current draft; ask what to do with it first
            _pendingSelection = newValue;
            UnsavedBannerText = $"Unsaved changes to '{Name}'. Save or discard them before switching role.";
            ShowUnsavedBanner = true;
            Dispatcher.UIThread.Post(() =>
            {
                SetSelectedRoleSilently(Roles.FirstOrDefault(r => r.Name == _originalName));
            });
            return;
        }
        LoadRole(newValue.Name);
    }

    // ================= draft <-> definition =================

    void LoadRole(string name)
    {
        // Edit the role as defined before bulk target rules, so saving never freezes a rule into the copy.
        var def = RoleRegistry.GetWithoutRules(name) ?? RoleRegistry.Get(name);
        if (def == null) return;
        var ruled = RoleRegistry.RuleChangesFor(name);
        RuleNote = ruled.Count == 0 ? ""
            : "Bulk rules change this role's targets: " + string.Join("; ", ruled.Select(c => c.Describe()))
              + ". They apply on top of the values below (see 'Change targets across roles').";
        _originalName = name;
        LoadDraft(def);
        IsNameEditable = !RoleRegistry.IsBuiltInName(name);
        var origin = RoleRegistry.OriginOf(name);
        OriginText = origin switch
        {
            RoleOrigin.Modified => "Built-in role — modified by you. 'Reset to built-in' restores the shipped version.",
            RoleOrigin.Custom => "Custom role.",
            _ => "Built-in role. Saving changes stores an override; the shipped version is kept."
        };
        OnPropertyChanged(nameof(DeleteResetLabel));
        OnPropertyChanged(nameof(CanDeleteReset));
        OnPropertyChanged(nameof(CanCopyFromStarter));
        OnPropertyChanged(nameof(CanCreateSub));
        OnPropertyChanged(nameof(HasCopyChoice));
        OnPropertyChanged(nameof(CopyLabel));
        OnPropertyChanged(nameof(CopyTip));
        OnPropertyChanged(nameof(CopiesPartner));
        RefreshSquadSettings();
        PendingCopyText = "";
    }

    void LoadDraft(RoleDefinition d)
    {
        _loading = true;
        try
        {
            Name = d.Name;
            Summary = d.Summary;
            Notes = d.Notes;
            Position = d.Position;
            Family = d.Family;
            IsSub = d.IsSub;
            SubOf = d.SubOf;
            InShortlist = d.InShortlist;
            AlsoPlaysAt = d.SecondPosition ?? AlsoPlaysAtNone;
            BodyCutProfile = d.BodyCutProfile;
            BodyFitProfile = d.BodyFitProfile;
            WarnWithoutSlideTackle = d.WarnWithoutSlideTackle;
            PreferredPlaystylesText = string.Join(", ", d.PreferredPlaystyles);
            PreferInvertedFoot = d.PreferInvertedFoot;
            ScoreWeakFootTouch = d.ScoreWeakFootTouch;
            ScoreWeakFootPass = d.ScoreWeakFootPass;
            StageS = d.StageTargets.S; StageA = d.StageTargets.A; StageB = d.StageTargets.B;
            CompletionS = d.CompletionWeights.S; CompletionA = d.CompletionWeights.A; CompletionB = d.CompletionWeights.B;
            AbA = d.AbWeights.A; AbB = d.AbWeights.B;

            FillFloors(FloorsS, "S", d.Floors.S);
            FillFloors(FloorsA, "A", d.Floors.A);
            FillFloors(FloorsB, "B", d.Floors.B);
            FillText(RequiredSkills, d.RequiredSkills);
            FillText(CoreSkills, d.CoreSkills);
            ForcedTargets.Clear();
            foreach (var t in d.ForcedTargets ?? Array.Empty<ForcedTarget>())
                ForcedTargets.Add(NewForcedRow(t.Attribute, t.Target));
            var rules = new HashSet<string>(d.SkillRules, StringComparer.Ordinal);
            foreach (var t in SkillRules) t.IsOn = rules.Contains(t.Id);
            var sinks = new HashSet<string>(d.ResidualSinks, StringComparer.Ordinal);
            foreach (var t in ResidualSinks) t.IsOn = sinks.Contains(t.Attr);
            _sinkOrder = d.ResidualSinks.ToList();
            var ratedSet = new HashSet<string>(d.RatedStats, StringComparer.Ordinal);
            foreach (var t in RatedStats) t.IsOn = ratedSet.Contains(t.Attr);
        }
        finally
        {
            _loading = false;
        }
        _baselineJson = RoleRegistry.Serialize(new[] { ToDefinition() });
        IsDirty = false;
        ShowUnsavedBanner = false;
        StatusText = "";
        Recheck();
    }

    List<string> _sinkOrder = new();

    void FillFloors(ObservableCollection<FloorRow> target, string band, Dictionary<string, int> floors)
    {
        target.Clear();
        foreach (var (attr, value) in floors)
            target.Add(NewFloorRow(band, attr, value));
    }

    FloorRow NewFloorRow(string band, string attr, int value)
    {
        var row = new FloorRow
        {
            Band = band, Attr = attr, Value = value, Remove = r => BandList(r.Band).Remove(r),
            AbilityOptions = PlainWords.AbilitiesFor(Position),
        };
        row.PropertyChanged += (_, _) => Touch();
        return row;
    }

    void FillText(ObservableCollection<TextRow> target, IEnumerable<string> items)
    {
        target.Clear();
        foreach (var s in items) target.Add(NewTextRow(target, s));
    }

    TextRow NewTextRow(ObservableCollection<TextRow> owner, string text)
    {
        var row = new TextRow { Text = text, Remove = r => owner.Remove(r) };
        row.PropertyChanged += (_, _) => Touch();
        return row;
    }

    ForcedTargetEditRow NewForcedRow(string attr, int value)
    {
        var row = new ForcedTargetEditRow
        {
            Attr = attr,
            Value = value,
            Remove = r => ForcedTargets.Remove(r),
            Move = (r, d) =>
            {
                int i = ForcedTargets.IndexOf(r), j = i + d;
                if (i >= 0 && j >= 0 && j < ForcedTargets.Count) ForcedTargets.Move(i, j);
            },
        };
        row.PropertyChanged += (_, _) => Touch();
        return row;
    }

    [RelayCommand]
    private void AddForcedTarget()
    {
        var used = ForcedTargets.Select(r => r.Attr).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var attr = new[] { "speed", "acceleration", "physical_contact" }.Concat(AttributeOptions).First(a => !used.Contains(a));
        ForcedTargets.Add(NewForcedRow(attr, 90));
    }

    ObservableCollection<FloorRow> BandList(string band) => band switch { "S" => FloorsS, "A" => FloorsA, _ => FloorsB };

    /// <summary>Build a definition from the draft (later duplicate attributes in a band win).</summary>
    RoleDefinition ToDefinition(string? nameOverride = null)
    {
        static Dictionary<string, int> Band(IEnumerable<FloorRow> rows)
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var r in rows)
                if (!string.IsNullOrWhiteSpace(r.Attr)) d[r.Attr] = r.Value;
            return d;
        }
        // Keep existing sink order for unchanged sinks, append newly ticked ones in display order
        var on = ResidualSinks.Where(t => t.IsOn).Select(t => t.Attr).ToHashSet(StringComparer.Ordinal);
        var sinks = _sinkOrder.Where(on.Contains).Concat(AttributeOptions.Where(a => on.Contains(a) && !_sinkOrder.Contains(a))).ToArray();

        return new RoleDefinition
        {
            Name = (nameOverride ?? Name ?? "").Trim(),
            Summary = (Summary ?? "").Trim(),
            Notes = Notes ?? "",
            Position = Position ?? "",
            Family = Family,
            IsSub = IsSub,
            SubOf = IsSub && !string.IsNullOrWhiteSpace(SubOf) ? SubOf : null,
            InShortlist = InShortlist,
            AlsoPlaysAt = AlsoPlaysAt == AlsoPlaysAtNone || AlsoPlaysAt == Position ? null : AlsoPlaysAt,
            Floors = new RoleBands { S = Band(FloorsS), A = Band(FloorsA), B = Band(FloorsB) },
            RequiredSkills = RequiredSkills.Select(r => r.Text.Trim()).Where(s => s.Length > 0).ToArray(),
            SkillRules = SkillRules.Where(t => t.IsOn).Select(t => t.Id).ToArray(),
            BodyCutProfile = BodyCutProfile,
            BodyFitProfile = BodyFitProfile,
            CoreSkills = CoreSkills.Select(r => r.Text.Trim()).Where(s => s.Length > 0).ToArray(),
            WarnWithoutSlideTackle = WarnWithoutSlideTackle,
            PreferredPlaystyles = (PreferredPlaystylesText ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            PreferInvertedFoot = PreferInvertedFoot,
            ScoreWeakFootTouch = ScoreWeakFootTouch,
            ScoreWeakFootPass = ScoreWeakFootPass,
            ResidualSinks = sinks,
            RatedStats = RatedStats.Where(t => t.IsOn).Select(t => t.Attr).ToArray(),
            StageTargets = new BandTriple { S = StageS, A = StageA, B = StageB },
            CompletionWeights = new BandTriple { S = CompletionS, A = CompletionA, B = CompletionB },
            AbWeights = new AbPair { A = AbA, B = AbB },
            ForcedTargets = ForcedTargets.Count == 0
                ? null
                : ForcedTarget.Normalize(ForcedTargets.Select(r => new ForcedTarget(r.Attr, r.Value)),
                    ProgressionEngine.IsTrainableAttribute) is { Length: > 0 } ft ? ft : null,
        };
    }

    // ================= change tracking / checks / preview =================

    void Touch()
    {
        if (_loading) return;
        StatusText = "";
        IsDirty = RoleRegistry.Serialize(new[] { ToDefinition() }) != _baselineJson;
        OnPropertyChanged(nameof(CanSave));
        _debounce.Stop();
        _debounce.Start();
    }

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        switch (e.PropertyName)
        {
            case nameof(Name): case nameof(Summary): case nameof(Notes): case nameof(Position): case nameof(Family):
            case nameof(IsSub): case nameof(SubOf): case nameof(InShortlist): case nameof(AlsoPlaysAt):
            case nameof(BodyCutProfile): case nameof(BodyFitProfile): case nameof(WarnWithoutSlideTackle):
            case nameof(PreferredPlaystylesText): case nameof(PreferInvertedFoot): case nameof(ScoreWeakFootTouch): case nameof(ScoreWeakFootPass):
            case nameof(StageS): case nameof(StageA): case nameof(StageB):
            case nameof(CompletionS): case nameof(CompletionA): case nameof(CompletionB):
            case nameof(AbA): case nameof(AbB):
                Touch();
                break;
            case nameof(PreviewPlayer):
                if (PreviewPlayer != null)
                    PreviewPoints = PreviewPlayer.Player.ProgressionPoints > 0 ? PreviewPlayer.Player.ProgressionPoints : 60;
                RunPreview();
                break;
            case nameof(PreviewPoints):
                RunPreview();
                break;
            case nameof(IsDirty):
                OnPropertyChanged(nameof(CanSave));
                break;
        }
    }

    /// <summary>Run validation, lint and preview now instead of after the debounce (tests / explicit refresh).</summary>
    public void RecheckNow()
    {
        _debounce.Stop();
        Recheck();
    }

    /// <summary>Validate + lint + preview the current draft.</summary>
    void Recheck()
    {
        var def = ToDefinition();
        Errors.Clear();
        foreach (var e in DraftErrors(def)) Errors.Add(e);
        Warnings.Clear();
        foreach (var w in RoleLint.Warnings(def)) Warnings.Add(w);
        ThresholdNotes.Clear();
        if (RoleRegistry.ValidateRole(def).Count == 0)
            foreach (var f in GameThresholds.Check(RoleRegistry.ApplyRules(def)))
                ThresholdNotes.Add($"Band {f.Band}: {f.Message}");

        // Rule status hints
        var floored = new HashSet<string>(def.Floors.S.Keys.Concat(def.Floors.A.Keys).Concat(def.Floors.B.Keys), StringComparer.Ordinal);
        foreach (var t in SkillRules)
        {
            var targets = SkillRuleCatalog.Targets[t.Id];
            t.Status = targets.Any(x => floored.Contains(x.Attr)) ? "" : "no floor — can't fire";
        }
        RunPreview();
    }

    List<string> DraftErrors(RoleDefinition def)
    {
        var errors = RoleRegistry.ValidateRole(def);
        foreach (var band in new[] { ("S", FloorsS), ("A", FloorsA), ("B", FloorsB) })
        {
            var dupes = band.Item2.Where(r => !string.IsNullOrWhiteSpace(r.Attr)).GroupBy(r => r.Attr).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (dupes.Count > 0) errors.Add($"Band {band.Item1} lists {string.Join(", ", dupes)} more than once.");
            if (band.Item2.Any(r => string.IsNullOrWhiteSpace(r.Attr))) errors.Add($"Band {band.Item1} has a row with no attribute.");
        }
        // Name must be unique among other roles
        if (!string.IsNullOrWhiteSpace(def.Name)
            && !string.Equals(def.Name, _originalName, StringComparison.Ordinal)
            && RoleRegistry.All.Any(r => string.Equals(r.Name, def.Name, StringComparison.OrdinalIgnoreCase)))
            errors.Add($"Another role is already called '{def.Name}'.");
        if (!string.IsNullOrEmpty(def.SubOf) && !RoleRegistry.Exists(def.SubOf))
            errors.Add($"Sub of '{def.SubOf}' is not a role.");
        if (string.Equals(def.SubOf, def.Name, StringComparison.Ordinal))
            errors.Add("A role can't be a sub of itself.");
        if (_originalName == null && !def.IsSub && _newSubTemplate != null && def.Name.Length > 20)
            errors.Add($"Keep the name to 20 characters or fewer, so its sub ({def.Name}-Sub) fits the 24-character limit.");
        if (_originalName != null && Squad.CopySourceOf(_originalName) is { } src)
            errors.Add($"{_originalName} copies {src} ('{CopyLabel}' is ticked). Edit {src}, or untick '{CopyLabel}' to edit this role on its own.");
        return errors;
    }

    void RunPreview()
    {
        PreviewSummary.Clear();
        PreviewLevels.Clear();
        PreviewFloors.Clear();
        var item = PreviewPlayer;
        if (item == null) { PreviewHeader = _players.Count == 0 ? "Load a CSV in the main window to preview cards." : "Pick a card to preview"; return; }

        var def = ToDefinition(nameOverride: Name);
        if (RoleRegistry.ValidateRole(def).Count > 0)
        {
            PreviewHeader = "Fix the errors to see the preview.";
            return;
        }
        if (_previewKey != null) RoleRegistry.RemovePreview(_previewKey);
        _previewKey = RoleRegistry.RegisterPreview(RoleRegistry.ApplyRules(def));   // as it will play: rules on top

        var p = item.Player;
        int pts = Math.Max(0, PreviewPoints);
        try
        {
            var draft = _engine.Allocate(p, _previewKey, pts);
            ProgressionResult? saved = _originalName != null && RoleRegistry.Exists(_originalName)
                ? _engine.Allocate(p, _originalName, pts)
                : null;
            PreviewHeader = $"{p.Name} · {pts} pts · " + (saved == null ? "new role (no saved version)" : $"saved '{_originalName}' vs draft");

            string F(double v) => v.ToString("0.00");
            string Pct(double v) => (v * 100).ToString("0") + "%";
            void Row(string label, Func<ProgressionResult, string> f) =>
                PreviewSummary.Add(new PreviewCompareRow { Label = label, Saved = saved == null ? "—" : f(saved), Draft = f(draft) });

            var fitDraft = ProgressionEngine.First23RoleFitBreakdown(p, _previewKey, draft);
            var fitSaved = saved == null ? default : ProgressionEngine.First23RoleFitBreakdown(p, _originalName!, saved);
            Row("After", r => F(r.ScoreAfter));
            Row("AllSk", r => F(r.ScoreAfterAllSkills));
            PreviewSummary.Add(new PreviewCompareRow { Label = "Fit", Saved = saved == null ? "—" : F(fitSaved.Total), Draft = F(fitDraft.Total) });
            Row("S complete", r => Pct(r.Breakdown?.ProfileSPct ?? 0));
            Row("A complete", r => Pct(r.Breakdown?.ProfileAPct ?? 0));
            Row("B complete", r => Pct(r.Breakdown?.ProfileBPct ?? 0));
            Row("Points used", r => $"{r.PointsUsed} / {r.PointsUsed + r.PointsRemaining}");

            foreach (var cat in ProgressionEngine.CategoryDisplayOrder)
            {
                int d = draft.LevelsGained.GetValueOrDefault(cat);
                int s = saved?.LevelsGained.GetValueOrDefault(cat) ?? 0;
                if (d == 0 && s == 0) continue;
                PreviewLevels.Add(new PreviewCompareRow { Label = cat, Saved = saved == null ? "—" : s.ToString(), Draft = d.ToString() });
            }

            // One row per attribute: the engine uses the highest floor across bands
            var eff = ProgressionEngine.GetEffectiveP0Floors(p, _previewKey);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var band in new[] { "S", "A", "B" })
            {
                foreach (var attr in def.Floors.ForBand(band)!.Keys)
                {
                    if (!seen.Add(attr)) continue;
                    var bands = new[] { "S", "A", "B" }.Where(b => def.Floors.ForBand(b)!.ContainsKey(attr)).ToList();
                    int baseFloor = bands.Max(b => def.Floors.ForBand(b)![attr]);
                    int ef = eff.GetValueOrDefault(attr, baseFloor);
                    int before = ProgressionEngine.InMatchValue(p, attr, p.GetAttr(attr));
                    int after = ProgressionEngine.InMatchValue(draft.Trained, attr, draft.Trained.GetAttr(attr));
                    PreviewFloors.Add(new PreviewFloorRow
                    {
                        Attr = attr,
                        Band = string.Join("+", bands),
                        BaseFloor = baseFloor,
                        EffectiveFloor = ef,
                        Before = before,
                        After = after,
                        Met = after >= ef,
                        Note = ProgressionEngine.DescribeAttrFloorDiscount(p, _previewKey, attr) ?? ""
                    });
                }
            }
        }
        catch (Exception ex)
        {
            PreviewHeader = $"Preview failed: {ex.Message}";
        }
    }

    // ================= commands: floors / skills =================

    [RelayCommand] private void AddFloorS() => FloorsS.Add(NewFloorRow("S", FirstUnusedAttr(), 85));
    [RelayCommand] private void AddFloorA() => FloorsA.Add(NewFloorRow("A", FirstUnusedAttr(), 85));
    [RelayCommand] private void AddFloorB() => FloorsB.Add(NewFloorRow("B", FirstUnusedAttr(), 85));

    string FirstUnusedAttr()
    {
        var used = FloorsS.Concat(FloorsA).Concat(FloorsB).Select(r => r.Attr).ToHashSet();
        return AttributeOptions.FirstOrDefault(a => !used.Contains(a)) ?? AttributeOptions[0];
    }

    [RelayCommand]
    private void AddRequiredSkill()
    {
        var s = NewRequiredSkill?.Trim();
        if (string.IsNullOrEmpty(s) || RequiredSkills.Any(r => string.Equals(r.Text, s, StringComparison.OrdinalIgnoreCase))) return;
        RequiredSkills.Add(NewTextRow(RequiredSkills, s));
        NewRequiredSkill = "";
    }

    [RelayCommand]
    private void AddCoreSkill()
    {
        var s = NewCoreSkill?.Trim();
        if (string.IsNullOrEmpty(s) || CoreSkills.Any(r => string.Equals(r.Text, s, StringComparison.OrdinalIgnoreCase))) return;
        CoreSkills.Add(NewTextRow(CoreSkills, s));
        NewCoreSkill = "";
    }

    // ================= commands: role lifecycle =================

    /// <summary>Start a new custom role as a copy of the current draft.</summary>
    [RelayCommand]
    private void NewFromCurrent()
    {
        if (IsDirty)
        {
            UnsavedBannerText = $"Unsaved changes to '{Name}'. Save or discard them before creating a copy.";
            ShowUnsavedBanner = true;
            return;
        }
        var basis = ToDefinition();
        string baseName = basis.Name.Length > 0 ? basis.Name : "Role";
        string name = UniqueName(baseName.Length > 15 ? baseName[..15] : baseName);
        // A copied starter gets its own sub too (saved with it), so it can go in the squad straight away
        _newSubTemplate = !basis.IsSub && _originalName != null && RoleRegistry.SubVariantOf(_originalName) is { } sub
            ? RoleRegistry.GetWithoutRules(sub.Name) ?? sub
            : null;
        _originalName = null;
        LoadDraft(new RoleDefinitionCopy(basis, name).Value);
        _baselineJson = ""; // brand new → dirty until saved
        IsDirty = true;
        IsNameEditable = true;
        OriginText = _newSubTemplate != null
            ? $"New custom role (copy of {basis.Name}). Save adds it and its sub, {name}-Sub (a copy of {_newSubTemplate.Name})."
            : $"New custom role (copy of {basis.Name}). Save to add it.";
        SetSelectedRoleSilently(null);
        OnPropertyChanged(nameof(DeleteResetLabel));
        OnPropertyChanged(nameof(CanDeleteReset));
    }

    static string UniqueName(string baseName)
    {
        for (int i = 2; i < 100; i++)
        {
            var n = $"{baseName} {i}";
            if (!RoleRegistry.All.Any(r => string.Equals(r.Name, n, StringComparison.OrdinalIgnoreCase))) return n;
        }
        return baseName + " " + Guid.NewGuid().ToString("N")[..4];
    }

    [RelayCommand]
    private void Save()
    {
        Recheck();
        if (HasErrors) { StatusText = "Fix the errors before saving."; return; }
        var def = ToDefinition();
        var user = RoleRegistry.UserRoles.ToList();

        bool renamed = _originalName != null && !string.Equals(_originalName, def.Name, StringComparison.Ordinal);
        if (_originalName != null)
            user.RemoveAll(r => string.Equals(r.Name, _originalName, StringComparison.Ordinal));

        // An override identical to the shipped built-in is pointless — drop it instead
        var builtIn = RoleRegistry.GetBuiltIn(def.Name);
        bool sameAsBuiltIn = builtIn != null
            && RoleRegistry.Serialize(new[] { builtIn }) == RoleRegistry.Serialize(new[] { def });
        if (!sameAsBuiltIn)
            user.Add(def);

        // A brand-new starter copied from a role with a sub: add its sub too
        RoleDefinition? newSub = null;
        if (_originalName == null && !def.IsSub && _newSubTemplate != null && !RoleRegistry.Exists(def.Name + "-Sub"))
        {
            newSub = SubFor(def, _newSubTemplate);
            user.Add(newSub);
        }

        if (renamed)
        {
            // Keep sub links pointing at the renamed starter
            for (int i = 0; i < user.Count; i++)
            {
                if (string.Equals(user[i].SubOf, _originalName, StringComparison.Ordinal))
                    user[i] = new RoleDefinitionCopy(user[i], user[i].Name) { SubOfOverride = def.Name }.Value;
            }
        }

        try
        {
            UserRolesStore.Save(user);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            StatusText = "Not saved: " + ex.Message;
            return;
        }

        var savedName = def.Name;
        try { Squad.CopyMirrorsOf(savedName); }   // a right-hand side ticked "Same as" follows this role
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        { _log?.Invoke($"Copying {savedName} to the right-hand side failed: {ex.Message}"); }
        _log?.Invoke(renamed
            ? $"Role '{_originalName}' renamed to '{savedName}' and saved."
            : $"Role '{savedName}' saved{(sameAsBuiltIn ? " (matches built-in — override removed)" : "")}.");
        _newSubTemplate = null;
        AfterRegistryWrite(savedName);
        StatusText = renamed ? $"Saved. Shortlists/First 23 entries for '{_originalName}' won't carry over to the new name."
            : newSub != null ? $"Saved {savedName} and its sub {newSub.Name}. Tick Squad on {savedName} to let the First 23 pick it."
            : "Saved.";
        ResolvePending();
    }

    /// <summary>A brand-new copied starter: the sub saved with it (null otherwise).</summary>
    RoleDefinition? _newSubTemplate;

    /// <summary>
    /// The sub for <paramref name="starter"/>: <paramref name="template"/>'s targets and settings (the copied
    /// role's own sub), named "starter-Sub", at the starter's position and with its second position.
    /// </summary>
    static RoleDefinition SubFor(RoleDefinition starter, RoleDefinition template) =>
        new RoleDefinitionCopy(template, starter.Name + "-Sub")
        {
            SubOfOverride = starter.Name,
            PositionOverride = starter.Position,
            AlsoPlaysAtOverride = starter.AlsoPlaysAt,
            MakeSub = true,
        }.Value;

    /// <summary>The open role is a saved starter without a sub, so it can't be in the squad yet.</summary>
    public bool CanCreateSub => !IsSub && _originalName != null && !IsDirty && RoleRegistry.SubVariantOf(_originalName) == null;

    /// <summary>
    /// Create the open starter's sub (a copy of it, named "name-Sub"), so it can be ticked Squad and the
    /// First 23 has a bench version. The new sub opens, ready to change for late in a game.
    /// </summary>
    [RelayCommand]
    private void CreateSub()
    {
        if (!CanCreateSub) return;
        var starter = RoleRegistry.GetWithoutRules(_originalName!)!;
        string subName = starter.Name + "-Sub";
        if (RoleRegistry.Exists(subName)) { StatusText = $"There's already a role called {subName}: set its 'Sub of' to {starter.Name}."; return; }
        if (subName.Length > 24) { StatusText = $"{subName} is too long for a role name (24 characters). Rename {starter.Name} to 20 characters or fewer first."; return; }
        var sub = SubFor(starter, starter);
        try { UserRolesStore.Save(RoleRegistry.UserRoles.Append(sub).ToList()); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        { StatusText = "Not created: " + ex.Message; return; }
        _log?.Invoke($"Sub role '{subName}' created for '{starter.Name}'.");
        AfterRegistryWrite(subName);
        StatusText = $"Created {subName}, a copy of {starter.Name} for the bench. Change how it should play late in a game, then tick Squad on {starter.Name}.";
    }

    [RelayCommand]
    private void Revert()
    {
        if (_originalName != null) LoadRole(_originalName);
        else if (SelectedRole != null) LoadRole(SelectedRole.Name);
        else if (Roles.FirstOrDefault(r => !r.IsHeader) is { } first) { SetSelectedRoleSilently(first); LoadRole(first.Name); }
        StatusText = "Changes discarded.";
        ResolvePending();
    }

    [RelayCommand]
    private void DeleteOrReset()
    {
        if (_originalName == null) { Revert(); return; }
        var origin = RoleRegistry.OriginOf(_originalName);
        if (origin == RoleOrigin.BuiltIn) return;

        bool custom = origin == RoleOrigin.Custom;
        // A custom starter in the squad leaves it first (a position may be left with none)
        if (custom && Squad.IsSquad(_originalName))
        {
            string? why;
            try { why = Squad.SetSquad(_originalName, false); }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) { why = ex.Message; }
            if (why != null) { StatusText = $"Not deleted: {why}"; return; }
        }
        // A custom starter's custom subs go with it (a sub without its starter can't be used)
        var deletedSubs = custom
            ? RoleRegistry.UserRoles.Where(r => r.IsSub && string.Equals(r.SubOf, _originalName, StringComparison.Ordinal)
                                                && RoleRegistry.OriginOf(r.Name) == RoleOrigin.Custom)
                .Select(r => r.Name).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        var user = RoleRegistry.UserRoles
            .Where(r => !string.Equals(r.Name, _originalName, StringComparison.Ordinal) && !deletedSubs.Contains(r.Name))
            .Select(r => string.Equals(r.SubOf, _originalName, StringComparison.Ordinal) && custom
                ? new RoleDefinitionCopy(r, r.Name) { SubOfOverride = null, ClearSubOf = true }.Value
                : r)
            .ToList();
        try
        {
            UserRolesStore.Save(user);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            StatusText = "Not changed: " + ex.Message;
            return;
        }
        var name = _originalName;
        string also = deletedSubs.Count == 0 ? "" : $" and its sub {string.Join(", ", deletedSubs)}";
        _log?.Invoke(custom ? $"Custom role '{name}'{also} deleted." : $"Role '{name}' reset to built-in.");
        AfterRegistryWrite(custom ? RoleRegistry.AllNames.FirstOrDefault() : name);
        StatusText = custom ? $"Deleted '{name}'{also}." : $"'{name}' reset to the built-in version.";
    }

    /// <summary>Bulk rules changed: refresh the list (origins) and reload the open role's rule note.</summary>
    void OnTargetRulesSaved(string message)
    {
        _log?.Invoke(message);
        if (IsDirty) { Recheck(); return; }          // keep unsaved edits; the note refreshes on next load
        AfterRegistryWrite(_originalName);
    }

    void AfterRegistryWrite(string? selectName)
    {
        if (selectName != null && RoleRegistry.Get(selectName) is { } shown)
        {
            _openPositions.Add(shown.Position);
            if (shown.IsSub && shown.SubOf != null) _openSubs.Add(shown.SubOf);
        }
        RebuildRoleList();
        var item = Roles.FirstOrDefault(r => !r.IsHeader && r.Name == selectName) ?? Roles.FirstOrDefault(r => !r.IsHeader);
        SetSelectedRoleSilently(item);
        if (item != null) LoadRole(item.Name);
    }

    [RelayCommand]
    private void DiscardAndContinue()
    {
        IsDirty = false;
        if (_pendingSelection != null || _closeAfterResolve)
        {
            ShowUnsavedBanner = false;
            ResolvePending(discarded: true);
        }
        else Revert();
    }

    void ResolvePending(bool discarded = false)
    {
        ShowUnsavedBanner = false;
        if (_closeAfterResolve)
        {
            _closeAfterResolve = false;
            CloseRequested?.Invoke(this, EventArgs.Empty);
            return;
        }
        if (_pendingSelection != null)
        {
            var next = Roles.FirstOrDefault(r => r.Name == _pendingSelection.Name);
            _pendingSelection = null;
            if (next != null)
            {
                SetSelectedRoleSilently(next);
                LoadRole(next.Name);
            }
        }
        else if (discarded && _originalName != null)
        {
            LoadRole(_originalName);
        }
    }

    /// <summary>Window is closing: returns false (and shows the banner) when there are unsaved changes.</summary>
    public bool TryClose()
    {
        if (!IsDirty) return true;
        _closeAfterResolve = true;
        UnsavedBannerText = $"Unsaved changes to '{Name}'. Save or discard them to close.";
        ShowUnsavedBanner = true;
        return false;
    }

    public void Dispose()
    {
        _debounce.Stop();
        if (_previewKey != null) RoleRegistry.RemovePreview(_previewKey);
    }
}

/// <summary>Copy a role with a new name (and optionally a different SubOf).</summary>
sealed class RoleDefinitionCopy
{
    readonly RoleDefinition _src;
    readonly string _name;
    public string? SubOfOverride { get; init; }
    public bool ClearSubOf { get; init; }
    public string? PositionOverride { get; init; }
    public string? AlsoPlaysAtOverride { get; init; }
    /// <summary>Make the copy a sub role (its SubOf from <see cref="SubOfOverride"/>).</summary>
    public bool MakeSub { get; init; }

    public RoleDefinitionCopy(RoleDefinition src, string name)
    {
        _src = src;
        _name = name;
    }

    public RoleDefinition Value => new()
    {
        Name = _name,
        Summary = _src.Summary,
        Notes = _src.Notes,
        Position = PositionOverride ?? _src.Position,
        Family = _src.Family,
        IsSub = MakeSub || _src.IsSub,
        SubOf = ClearSubOf ? null : SubOfOverride ?? _src.SubOf,
        InShortlist = _src.InShortlist,
        RequiresDualCbDmfAffinity = _src.RequiresDualCbDmfAffinity,
        AlsoPlaysAt = MakeSub ? AlsoPlaysAtOverride : _src.AlsoPlaysAt,
        Floors = new RoleBands
        {
            S = new Dictionary<string, int>(_src.Floors.S),
            A = new Dictionary<string, int>(_src.Floors.A),
            B = new Dictionary<string, int>(_src.Floors.B)
        },
        RequiredSkills = (string[])_src.RequiredSkills.Clone(),
        SkillRules = (string[])_src.SkillRules.Clone(),
        BodyCutProfile = _src.BodyCutProfile,
        BodyFitProfile = _src.BodyFitProfile,
        CoreSkills = (string[])_src.CoreSkills.Clone(),
        WarnWithoutSlideTackle = _src.WarnWithoutSlideTackle,
        PreferredPlaystyles = (string[])_src.PreferredPlaystyles.Clone(),
        PreferInvertedFoot = _src.PreferInvertedFoot,
        ScoreWeakFootTouch = _src.ScoreWeakFootTouch,
        ScoreWeakFootPass = _src.ScoreWeakFootPass,
        ResidualSinks = (string[])_src.ResidualSinks.Clone(),
        RatedStats = (string[])_src.RatedStats.Clone(),
        StageTargets = new BandTriple { S = _src.StageTargets.S, A = _src.StageTargets.A, B = _src.StageTargets.B },
        CompletionWeights = new BandTriple { S = _src.CompletionWeights.S, A = _src.CompletionWeights.A, B = _src.CompletionWeights.B },
        AbWeights = new AbPair { A = _src.AbWeights.A, B = _src.AbWeights.B },
        ForcedTargets = _src.ForcedTargets?.Select(t => t.Clone()).ToArray(),
    };
}
