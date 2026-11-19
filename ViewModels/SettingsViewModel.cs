using System;
using System.Collections.Generic;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.ViewModels;

/// <summary>
/// Gear → Settings…: edits a copy of the app settings; Save writes them through
/// <see cref="MainViewModel.SaveSettings"/>. Settings that can change while running apply immediately;
/// the data folder and startup defaults apply the next time the app starts.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    const string LastUsed = "Last used";

    readonly MainViewModel _main;
    readonly string? _originalDataFolder;

    public SettingsViewModel(MainViewModel main)
    {
        _main = main;
        var s = main.CurrentSettings;
        _originalDataFolder = s.DataFolder;

        _dataFolder = s.DataFolder ?? "";
        _autoLoadNewestCsv = s.AutoLoadNewestCsv;
        var types = CsvPlayerLoader.NormalizeFileTypes(s.ImportFileTypes);
        _importCsv = types.Contains(".csv");
        _importXls = types.Contains(".xls");
        _importXlsx = types.Contains(".xlsx");
        _importOds = types.Contains(".ods");

        _startupView = s.StartupView switch
        {
            "Shortlist" => "Shortlist",
            "All" => "All",
            "First23" => "First 23",
            _ => LastUsed,
        };
        _startupManagerBoost = s.StartupManagerBoost is int b ? Math.Clamp(b, 0, 10).ToString() : LastUsed;
        _startupScoringModel = s.StartupScoringModel is "Curve" or "Legacy" ? s.StartupScoringModel : LastUsed;

        _logRetentionDays = Math.Clamp(s.LogRetentionDays, 1, 365);

    }

    // ---- Data folder ----

    /// <summary>Chosen efp folder; empty = automatic.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DataFolderStatus), nameof(DataFolderChanged),
        nameof(DataFolderIsImports), nameof(DataFolderImportsParent))]
    private string _dataFolder;

    /// <summary>Parent folder to use when the chosen folder is itself an Imports folder.</summary>
    public string? DataFolderImportsParent => CsvPlayerLoader.ImportsFolderParent(DataFolder);
    public bool DataFolderIsImports => DataFolderImportsParent != null;

    [RelayCommand]
    private void UseImportsParent()
    {
        if (DataFolderImportsParent is { } parent) DataFolder = parent;
    }

    [ObservableProperty] private bool _autoLoadNewestCsv;

    // Player file types: the newest file of the ticked types in Imports is loaded
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DataFolderStatus), nameof(HasImportType), nameof(NoImportType))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _importCsv;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DataFolderStatus), nameof(HasImportType), nameof(NoImportType))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _importXls;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DataFolderStatus), nameof(HasImportType), nameof(NoImportType))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _importXlsx;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DataFolderStatus), nameof(HasImportType), nameof(NoImportType))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _importOds;

    /// <summary>The ticked types as ".ext" values, in display order.</summary>
    public IReadOnlyList<string> SelectedImportTypes =>
        new[] { (ImportCsv, ".csv"), (ImportXls, ".xls"), (ImportXlsx, ".xlsx"), (ImportOds, ".ods") }
            .Where(t => t.Item1).Select(t => t.Item2).ToList();

    /// <summary>At least one file type must stay ticked (Save is disabled otherwise).</summary>
    public bool HasImportType => SelectedImportTypes.Count > 0;
    public bool NoImportType => !HasImportType;

    string ImportTypesLabel => string.Join("/", SelectedImportTypes.Select(t => t.TrimStart('.').ToUpperInvariant()));

    int CountPlayerFiles(string root)
    {
        var imports = Path.Combine(root, "Imports");
        return Directory.Exists(imports) && HasImportType
            ? CsvPlayerLoader.EnumeratePlayerFiles(imports, SelectedImportTypes).Count()
            : 0;
    }

    /// <summary>Folder holding the planner's own files (&lt;efp&gt;/PlannerData).</summary>
    public string StorageDir => DataPaths.StorageDir;

    /// <summary>The settings.json being used.</summary>
    public string SettingsFile => AppSettings.SettingsPath;

    /// <summary>Writes settings.json if it doesn't exist yet (so "Open settings file" has something to open).</summary>
    public void EnsureSettingsFileExists()
    {
        if (!File.Exists(SettingsFile)) _main.CurrentSettings.Save();
    }

    /// <summary>Where Imports/Exports/Settings are read from right now.</summary>
    public string CurrentRoot => CsvPlayerLoader.ResolveEfpRoot();

    /// <summary>What the automatic search finds (used when the box is empty).</summary>
    public string AutomaticRoot => CsvPlayerLoader.AutoResolveEfpRoot();

    public string DataFolderStatus
    {
        get
        {
            string count(string root) => HasImportType
                ? $"{CountPlayerFiles(root)} {ImportTypesLabel} file(s) in Imports"
                : "no file types ticked";
            if (string.IsNullOrWhiteSpace(DataFolder))
                return $"Automatic: {AutomaticRoot} ({count(AutomaticRoot)})";
            if (!Directory.Exists(DataFolder))
                return "Folder not found — the automatic location will be used.";
            if (DataFolderIsImports)
                return "That's the Imports folder itself. Choose the folder that contains it (the app will use the parent automatically).";
            var imports = Path.Combine(DataFolder, "Imports");
            return Directory.Exists(imports)
                ? $"OK — {count(DataFolder)}."
                : "No Imports folder here yet — it will be created.";
        }
    }

    /// <summary>True when Save will change the data folder (shown as a restart note).</summary>
    public bool DataFolderChanged =>
        !string.Equals(NormalizedDataFolder ?? "", _originalDataFolder ?? "", StringComparison.OrdinalIgnoreCase);

    string? NormalizedDataFolder => string.IsNullOrWhiteSpace(DataFolder) ? null : DataFolder.Trim();

    [RelayCommand]
    private void UseAutomaticFolder() => DataFolder = "";

    /// <summary>What PlannerData holds, for the Data folder section.</summary>
    public string StorageContents
    {
        get
        {
            return "settings.json, roles.user.json, logs";
        }
    }

    // ---- Startup defaults ----

    public IReadOnlyList<string> StartupViewOptions { get; } = new[] { LastUsed, "Shortlist", "All", "First 23" };
    public IReadOnlyList<string> StartupManagerBoostOptions { get; } =
        new[] { LastUsed, "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10" };
    public IReadOnlyList<string> StartupScoringModelOptions { get; } = new[] { LastUsed, "Curve", "Legacy" };

    [ObservableProperty] private string _startupView;
    [ObservableProperty] private string _startupManagerBoost;
    [ObservableProperty] private string? _startupScoringModel;

    // ---- Logs ----

    [ObservableProperty] private decimal? _logRetentionDays;

    public string LogsFolder => CrashLog.LogDirectory;

    // ---- Save / Cancel ----

    [ObservableProperty] private string _statusText = "";

    /// <summary>Raised when the window should close (after Save or Cancel).</summary>
    public event EventHandler? CloseRequested;

    bool CanSave()
    {
        return HasImportType;
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        // Never store an Imports folder as the data folder: use the folder that contains it
        if (DataFolderImportsParent is { } importsParent) DataFolder = importsParent;
        bool folderChanged = DataFolderChanged;
        var folder = NormalizedDataFolder;
        int days = (int)Math.Clamp(LogRetentionDays ?? 14, 1, 365);
        _main.SaveSettings(s =>
        {
            s.DataFolder = folder;
            s.AutoLoadNewestCsv = AutoLoadNewestCsv;
            s.ImportFileTypes = SelectedImportTypes.ToList();
            s.StartupView = StartupView switch
            {
                "Shortlist" => "Shortlist",
                "All" => "All",
                "First 23" => "First23",
                _ => "LastUsed",
            };
            s.StartupManagerBoost = int.TryParse(StartupManagerBoost, out var b) ? b : null;
            s.StartupScoringModel = StartupScoringModel is "Curve" or "Legacy" ? StartupScoringModel : null;
            s.LogRetentionDays = days;
        });
        UiLog.DeleteOldLogs(CrashLog.LogDirectory, days);
        if (folderChanged)
        {
            // The pointer decides where settings.json lives next start; bring settings + roles along
            DataPaths.WritePointer(folder);
            var newRoot = folder != null && Directory.Exists(folder) ? folder : CsvPlayerLoader.AutoResolveEfpRoot();
            bool copied = DataPaths.CopySettingsTo(newRoot);
            _main.Log("Data folder changed — it takes effect the next time you start the app." +
                      (copied ? $" Settings and custom roles copied to {Path.Combine(newRoot, DataPaths.FolderName)}." : ""));
        }
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, EventArgs.Empty);
}
