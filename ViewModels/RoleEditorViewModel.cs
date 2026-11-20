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
    [ObservableProperty] private bool _requiresDualCbDmfAffinity;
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
    /// <summary>Wide role prefers an inverted card (Fit bonus).</summary>
    [ObservableProperty] private bool _preferInvertedFoot;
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
    public bool HasErrors => Errors.Count > 0;
    public bool HasWarnings => Warnings.Count > 0;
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

    public RoleEditorViewModel(IReadOnlyList<Player> players, string? initialRole = null, Action<string>? log = null)
    {
        _players = players;
        _log = log;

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
        }
        foreach (var c in new[] { FloorsS, FloorsA, FloorsB })
            c.CollectionChanged += (_, _) => Touch();
        RequiredSkills.CollectionChanged += (_, _) => Touch();
        CoreSkills.CollectionChanged += (_, _) => Touch();
        ForcedTargets.CollectionChanged += (_, _) => Touch();
        Errors.CollectionChanged += (_, _) => { OnPropertyChanged(nameof(HasErrors)); OnPropertyChanged(nameof(CanSave)); };
        Warnings.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasWarnings));

        BodyProfiles = new BodyProfileEditorViewModel(OnBodyProfilesSaved);

        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _debounce.Tick += (_, _) => { _debounce.Stop(); Recheck(); };

        RebuildRoleList();
        var start = Roles.FirstOrDefault(r => r.Name == initialRole) ?? Roles.FirstOrDefault();
        if (start != null)
        {
            SetSelectedRoleSilently(start);
            LoadRole(start.Name);
        }

        // Default preview card: first with progression points
        PreviewPlayer = PreviewPlayers.FirstOrDefault(p => p.Player.ProgressionPoints > 0) ?? PreviewPlayers.FirstOrDefault();
    }

    // ================= role list =================

    void RebuildRoleList()
    {
        var filter = RoleFilter?.Trim() ?? "";
        Roles.Clear();
        foreach (var r in RoleRegistry.All)
        {
            if (filter.Length > 0 && !r.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            Roles.Add(new RoleListItem { Name = r.Name, Line = r.Line, Origin = RoleRegistry.OriginOf(r.Name), IsSub = r.IsSub });
        }
        SubOfOptions.Clear();
        foreach (var r in RoleRegistry.All.Where(r => !r.IsSub))
            SubOfOptions.Add(r.Name);
    }

    partial void OnRoleFilterChanged(string value)
    {
        var keep = SelectedRole?.Name;
        RebuildRoleList();
        SetSelectedRoleSilently(Roles.FirstOrDefault(r => r.Name == keep));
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
        var def = RoleRegistry.Get(name);
        if (def == null) return;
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
            RequiresDualCbDmfAffinity = d.RequiresDualCbDmfAffinity;
            BodyCutProfile = d.BodyCutProfile;
            BodyFitProfile = d.BodyFitProfile;
            WarnWithoutSlideTackle = d.WarnWithoutSlideTackle;
            PreferredPlaystylesText = string.Join(", ", d.PreferredPlaystyles);
            PreferInvertedFoot = d.PreferInvertedFoot;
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
        var row = new FloorRow { Band = band, Attr = attr, Value = value, Remove = r => BandList(r.Band).Remove(r) };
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
            RequiresDualCbDmfAffinity = RequiresDualCbDmfAffinity,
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
            ResidualSinks = sinks,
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
            case nameof(IsSub): case nameof(SubOf): case nameof(InShortlist): case nameof(RequiresDualCbDmfAffinity):
            case nameof(BodyCutProfile): case nameof(BodyFitProfile): case nameof(WarnWithoutSlideTackle):
            case nameof(PreferredPlaystylesText): case nameof(PreferInvertedFoot):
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
        _previewKey = RoleRegistry.RegisterPreview(def);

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
        string name = UniqueName(baseName.Length > 19 ? baseName[..19] : baseName);
        _originalName = null;
        LoadDraft(new RoleDefinitionCopy(basis, name).Value);
        _baselineJson = ""; // brand new → dirty until saved
        IsDirty = true;
        IsNameEditable = true;
        OriginText = $"New custom role (copy of {basis.Name}). Save to add it.";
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
        _log?.Invoke(renamed
            ? $"Role '{_originalName}' renamed to '{savedName}' and saved."
            : $"Role '{savedName}' saved{(sameAsBuiltIn ? " (matches built-in — override removed)" : "")}.");
        AfterRegistryWrite(savedName);
        StatusText = renamed ? $"Saved. Shortlists/First 23 entries for '{_originalName}' won't carry over to the new name." : "Saved.";
        ResolvePending();
    }

    [RelayCommand]
    private void Revert()
    {
        if (_originalName != null) LoadRole(_originalName);
        else if (SelectedRole != null) LoadRole(SelectedRole.Name);
        else if (Roles.FirstOrDefault() is { } first) { SetSelectedRoleSilently(first); LoadRole(first.Name); }
        StatusText = "Changes discarded.";
        ResolvePending();
    }

    [RelayCommand]
    private void DeleteOrReset()
    {
        if (_originalName == null) { Revert(); return; }
        var origin = RoleRegistry.OriginOf(_originalName);
        if (origin == RoleOrigin.BuiltIn) return;

        var user = RoleRegistry.UserRoles
            .Where(r => !string.Equals(r.Name, _originalName, StringComparison.Ordinal))
            .Select(r => string.Equals(r.SubOf, _originalName, StringComparison.Ordinal) && origin == RoleOrigin.Custom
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
        _log?.Invoke(origin == RoleOrigin.Custom ? $"Custom role '{name}' deleted." : $"Role '{name}' reset to built-in.");
        AfterRegistryWrite(origin == RoleOrigin.Custom ? RoleRegistry.AllNames.FirstOrDefault() : name);
        StatusText = origin == RoleOrigin.Custom ? $"Deleted '{name}'." : $"'{name}' reset to the built-in version.";
    }

    void AfterRegistryWrite(string? selectName)
    {
        RebuildRoleList();
        var item = Roles.FirstOrDefault(r => r.Name == selectName) ?? Roles.FirstOrDefault();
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
        Position = _src.Position,
        Family = _src.Family,
        IsSub = _src.IsSub,
        SubOf = ClearSubOf ? null : SubOfOverride ?? _src.SubOf,
        InShortlist = _src.InShortlist,
        RequiresDualCbDmfAffinity = _src.RequiresDualCbDmfAffinity,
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
        ResidualSinks = (string[])_src.ResidualSinks.Clone(),
        StageTargets = new BandTriple { S = _src.StageTargets.S, A = _src.StageTargets.A, B = _src.StageTargets.B },
        CompletionWeights = new BandTriple { S = _src.CompletionWeights.S, A = _src.CompletionWeights.A, B = _src.CompletionWeights.B },
        AbWeights = new AbPair { A = _src.AbWeights.A, B = _src.AbWeights.B },
        ForcedTargets = _src.ForcedTargets?.Select(t => t.Clone()).ToArray(),
    };
}
