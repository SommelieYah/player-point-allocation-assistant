using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace eFootballProgressionPlanner.Services;

public class AppSettings
{
    public string? LastCsvPath { get; set; }
    public string ActiveMethodology { get; set; } = "Shortlist";
    public bool IncludeTrainable { get; set; } = true;
    public string SearchText { get; set; } = "";
    public string PlaystyleFilter { get; set; } = "";
    public Dictionary<string, int> BuildDepth { get; set; } = new();
    public List<ShortlistEntry> Shortlist { get; set; } = new();
    public List<ShortlistEntry> First23 { get; set; } = new();
    /// <summary>Per First23 profile id → last built squad seats (independent builds).</summary>
    public Dictionary<string, List<ShortlistEntry>> First23ByProfile { get; set; } = new();

    public bool FilterNaturalOnly { get; set; } = true;
    /// <summary>Retired pill (meant Trainable); read once on startup and folded into FilterTrainableOnly.</summary>
    public bool FilterNotNatural { get; set; }
    public bool FilterTrainableOnly { get; set; }
    /// <summary>Retired pill (meant Natural); read once on startup and folded into FilterNaturalOnly.</summary>
    public bool FilterNotTrainable { get; set; }
    public bool FilterNewOnly { get; set; }
    public bool FilterNotNew { get; set; }
    public bool FilterHasPoints { get; set; }
    /// <summary>Roles moved to the position menu's "Archived" group (hidden from their GK/DEF/MID/ATT group and Pools).</summary>
    public List<string> ArchivedRoles { get; set; } = new();
    public bool FilterNoPoints { get; set; }
    public string? LastSortColumn { get; set; }
    public bool LastSortAscending { get; set; }
    public string ThemeVariant { get; set; } = "Default";
    /// <summary>Roles window: show targets as "Plain words" (abilities and levels) or "Attributes" (names and numbers).</summary>
    public string RolesShowAs { get; set; } = "Plain words";
    /// <summary>The Display preset these numbers make ("Compact", "Comfortable", "Dense" or "Custom").</summary>
    public string Density { get; set; } = "Compact";
    /// <summary>Grid text size in px (Settings → Display…); 0 in settings saved before it existed = from Density.</summary>
    public double GridTextSize { get; set; }
    /// <summary>Grid row height in px; 0 = from Density.</summary>
    public double GridRowHeight { get; set; }
    /// <summary>Grid font: "Inter" or "System".</summary>
    public string GridFont { get; set; } = "Inter";
    /// <summary>First 23 editor: rules/help panel expanded. Default collapsed.</summary>
    public bool First23RulesExpanded { get; set; } = false;
    /// <summary>Manager attr boost when trained ≥ 83 (0 = off). Default 3.</summary>
    public int ManagerBoost { get; set; } = 3;
    /// <summary>Scoring model: "Curve" (default) or "Legacy".</summary>
    public string ScoringModel { get; set; } = "Curve";
    /// <summary>
    /// True once the user picks a scoring model in the toolbar. Settings saved before Curve became
    /// the default still say "Legacy" without this flag, so they move to Curve.
    /// </summary>
    public bool ScoringModelChosen { get; set; }
    public List<string> VisibleColumns { get; set; } = new()
    {
        "Name", "Role", "Rank", "Gap", "Aff", "After", "Fit", "Spark", "Gain", "Def", "Pts", "Pos",
        "RSk", "RSkW", "Style", "Nation", "League", "H"
    };

    /// <summary>
    /// Every grid column that existed when <see cref="VisibleColumns"/> was last saved. A column missing
    /// from this list was added in a later version, so it is shown once; every other column follows
    /// <see cref="VisibleColumns"/> exactly. Null in settings saved before 2026-11-30: then all current columns
    /// count as known.
    /// </summary>
    public List<string>? KnownColumns { get; set; }

    /// <summary>
    /// Widths of the columns the user dragged (keys match grid: Name, Role, Rank, Gap, Aff, …). Every other
    /// column fits its content. Kept until Settings → Display… → Reset column widths.
    /// </summary>
    public Dictionary<string, double> ColumnWidths { get; set; } = new();
    /// <summary>
    /// Version of the default column widths last applied. When the defaults change, saved widths that
    /// still equal the old defaults (never resized by the user) are dropped so the new defaults apply.
    /// </summary>
    public int ColumnLayoutVersion { get; set; }

    // ---- Settings window (gear → Settings…). Defaults keep the original behaviour. ----

    /// <summary>efp data folder (holds Imports/Exports/Settings). Null = find it automatically. Applied at startup.</summary>
    public string? DataFolder { get; set; }
    /// <summary>Load the newest player file in Imports when the app starts.</summary>
    public bool AutoLoadNewestCsv { get; set; } = true;
    /// <summary>
    /// Player file types considered for "newest file in Imports" (".csv", ".xls", ".xlsx", ".ods").
    /// Missing/empty in older settings files = all types.
    /// </summary>
    public List<string> ImportFileTypes { get; set; } = new() { ".csv", ".xls", ".xlsx", ".ods" };

    /// <summary>
    /// Filters ▾ → Attribute rules (all must pass), e.g. {"Field":"speed","Op":">=","Value":85}
    /// or {"Field":"skill:Double Touch","Op":"has"}. Unknown fields are dropped on load.
    /// </summary>
    public List<AttributeRule> AttributeRules { get; set; } = new();

    /// <summary>Settings for a brand-new install.</summary>
    public static AppSettings CreateNewInstallDefaults()
    {
        var s = new AppSettings
        {
        };
        foreach (var m in ProgressionEngine.AllMethodologies)
            s.BuildDepth[m] = m == "GK" ? 2 : 4;
        return s;
    }

    /// <summary>View on startup: LastUsed, Shortlist, All or First23.</summary>
    public string StartupView { get; set; } = "LastUsed";
    /// <summary>Manager boost on startup (null = last used).</summary>
    public int? StartupManagerBoost { get; set; }
    /// <summary>Scoring model on startup: Curve or Legacy (null = last used).</summary>
    public string? StartupScoringModel { get; set; }

    /// <summary>Days to keep crash_*/ui_* logs.</summary>
    public int LogRetentionDays { get; set; } = 14;

    /// <summary>
    /// Reads only LogRetentionDays, without the rest of Load (which touches the engine), for use
    /// at process start before the UI exists. Falls back to 14 on any problem.
    /// </summary>
    public static int PeekLogRetentionDays()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return 14;
            using var doc = JsonDocument.Parse(File.ReadAllText(SettingsPath),
                new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            foreach (var p in doc.RootElement.EnumerateObject())
                if (p.Name.Equals(nameof(LogRetentionDays), StringComparison.OrdinalIgnoreCase) && p.Value.TryGetInt32(out var d))
                    return Math.Clamp(d, 1, 365);
        }
        catch { }
        return 14;
    }

    /// <summary>
    /// settings.json location: &lt;efp root&gt;/PlannerData/settings.json (see <see cref="DataPaths"/>),
    /// or the old %APPDATA% folder when PlannerData can't be written.
    /// </summary>
    public static string SettingsPath => PathOverride ?? DataPaths.SettingsFile;

    /// <summary>Tests only: redirect settings.json so the user's real settings are never touched.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public static string? PathOverride { get; set; }

    /// <summary>
    /// Set when the last <see cref="Load"/> had a problem the user should hear about (unreadable file,
    /// values corrected). Null when it loaded cleanly.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public static string? LastLoadNotice { get; private set; }

    /// <summary>
    /// Set when settings.json exists but couldn't be read at all (e.g. locked); saving is then skipped
    /// for the session so the user's file is never replaced by defaults.
    /// </summary>
    static bool _saveBlocked;

    /// <summary>Lenient reading for hand-edited files: trailing commas, // comments, any name casing.</summary>
    static readonly JsonSerializerOptions ReadOptions = new()
    {
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        PropertyNameCaseInsensitive = true,
    };

    static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        LastLoadNotice = null;
        _saveBlocked = false;
        var path = SettingsPath;
        string? json = null;
        try
        {
            if (File.Exists(path)) json = File.ReadAllText(path);
        }
        catch (Exception ex)
        {
            _saveBlocked = true;
            LastLoadNotice = $"settings.json couldn't be opened ({ex.Message}). Using defaults for now; " +
                             "your file is left untouched and won't be saved over this session.";
        }

        if (json != null)
        {
            try
            {
                var s = JsonSerializer.Deserialize<AppSettings>(json, ReadOptions);
                if (s != null)
                {
                    if (s.BuildDepth.Count == 0)
                    {
                        foreach (var m in ProgressionEngine.AllMethodologies)
                            s.BuildDepth[m] = m == "GK" ? 2 : 4;
                    }
                    foreach (var m in ProgressionEngine.ShortlistMethodologies)
                    {
                        if (!s.BuildDepth.ContainsKey(m))
                            s.BuildDepth[m] = m == "GK" ? 2 : 4;
                    }
                    // Case-insensitive width map for manual JSON edits
                    if (s.ColumnWidths != null && s.ColumnWidths.Count > 0)
                    {
                        var norm = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                        foreach (var kv in s.ColumnWidths)
                            if (kv.Value >= 24) norm[kv.Key] = kv.Value;
                        s.ColumnWidths = norm;
                    }
                    else
                        s.ColumnWidths = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                    var fixes = s.Sanitize();
                    if (fixes.Count > 0)
                        LastLoadNotice = "settings.json had values out of range; corrected: " + string.Join(", ", fixes) + ".";
                    return s;
                }
            }
            catch (Exception ex)
            {
                // Keep the user's broken file before anything can save over it
                var backup = BackupBroken(path, json);
                var where = ex is JsonException je && je.LineNumber is long ln ? $"line {ln + 1}: " : "";
                LastLoadNotice = $"settings.json couldn't be read ({where}{FirstLine(ex.Message)}). " +
                                 (backup != null
                                     ? $"Saved a copy as {Path.GetFileName(backup)} and started with default settings."
                                     : "Started with default settings; your file is left untouched this session.");
                if (backup == null) _saveBlocked = true;
            }
        }

        // Unreadable or missing file: new-install defaults
        return CreateNewInstallDefaults();
    }

    /// <summary>
    /// Writes settings.json (indented, stable property order, trailing newline) only when the content
    /// changed, so it doesn't show up as modified in git after every session.
    /// </summary>
    public void Save()
    {
        if (_saveBlocked) return;
        try
        {
            DataPaths.WriteIfChanged(SettingsPath, ToJson());
        }
        catch { }
    }

    /// <summary>The exact text <see cref="Save"/> writes.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, WriteOptions).Replace("\r\n", "\n") + "\n";

    /// <summary>Clamps hand-edited values into their valid ranges; returns what was changed.</summary>
    public List<string> Sanitize()
    {
        var fixes = new List<string>();
        int Clamp(string name, int v, int lo, int hi)
        {
            var c = Math.Clamp(v, lo, hi);
            if (c != v) fixes.Add($"{name} {v}→{c}");
            return c;
        }
        LogRetentionDays = Clamp(nameof(LogRetentionDays), LogRetentionDays, 1, 365);
        ManagerBoost = Clamp(nameof(ManagerBoost), ManagerBoost, 0, 10);
        if (StartupManagerBoost is int sb) StartupManagerBoost = Clamp(nameof(StartupManagerBoost), sb, 0, 10);

        // Unknown types are dropped; none left (or none given) = all types
        var types = CsvPlayerLoader.NormalizeFileTypes(ImportFileTypes);
        var given = (ImportFileTypes ?? new List<string>()).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
        if (given.Count > 0 && given.Count(t => types.Contains("." + t.Trim().TrimStart('.', '*').ToLowerInvariant())) < given.Count)
            fixes.Add("ImportFileTypes (unknown types ignored)");
        ImportFileTypes = types.ToList();

        var rules = global::eFootballProgressionPlanner.Services.AttributeRules.Normalize(AttributeRules);
        if (rules.Count < (AttributeRules?.Count ?? 0))
            fixes.Add("AttributeRules (unknown fields ignored)");
        AttributeRules = rules;

        BuildDepth ??= new();
        Shortlist ??= new();
        First23 ??= new();
        First23ByProfile ??= new();
        VisibleColumns ??= new();
        ShortlistEntriesRemoveNulls();
        return fixes;
    }

    void ShortlistEntriesRemoveNulls()
    {
        Shortlist.RemoveAll(e => e == null);
        First23.RemoveAll(e => e == null);
    }

    static string? BackupBroken(string path, string content)
    {
        try
        {
            var dir = Path.GetDirectoryName(path)!;
            var name = Path.GetFileNameWithoutExtension(path);
            var backup = Path.Combine(dir, $"{name}.broken-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            for (int i = 2; File.Exists(backup); i++)
                backup = Path.Combine(dir, $"{name}.broken-{DateTime.Now:yyyyMMdd-HHmmss}-{i}.json");
            File.WriteAllText(backup, content);
            return backup;
        }
        catch
        {
            return null;
        }
    }

    static string FirstLine(string s)
    {
        var i = s.IndexOfAny(new[] { '\r', '\n' });
        var line = i < 0 ? s : s[..i];
        return line.Length > 160 ? line[..160] + "…" : line;
    }
}

public class ShortlistEntry
{
    public string PlayerId { get; set; } = "";
    public string Methodology { get; set; } = "";
    /// <summary>First23RoleFit at selection time.</summary>
    public double FitScore { get; set; }
    /// <summary>FitScore − next available candidate (same role).</summary>
    public double FitGapToNext { get; set; }
    /// <summary>Human-readable why this card won the seat.</summary>
    public string SelectionReason { get; set; } = "";
}
