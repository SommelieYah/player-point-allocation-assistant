using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Where the app keeps the user's own files. Everything lives next to Imports, in
/// <c>&lt;efp root&gt;/PlannerData/</c>:
/// <code>
/// PlannerData/settings.json     preferences, shortlist, First 23 picks (tracked in git)
/// PlannerData/roles.user.json   custom roles / role overrides (tracked in git)
/// PlannerData/body_profiles.user.json  custom / edited body profiles (tracked in git)
/// PlannerData/target_rules.json bulk target rules from the Role editor (tracked in git)
/// PlannerData/logs/             crash_* and ui_* logs (git-ignored)
/// </code>
/// The efp root is the data folder chosen in Settings, else the automatic search
/// (<see cref="CsvPlayerLoader.ResolveEfpRoot"/>). Because that choice must be known before
/// settings.json can be found, it is kept in a tiny pointer file
/// <c>%APPDATA%\eFootballProgressionPlanner\location.json</c> (<c>{ "DataFolder": … }</c>).
/// If PlannerData can't be created or written, the old per-user folders are used instead
/// (%APPDATA% for settings/roles, %LOCALAPPDATA% for the rest).
/// </summary>
public static class DataPaths
{
    public const string FolderName = "PlannerData";
    const string AppFolder = "eFootballProgressionPlanner";

    /// <summary>Tests only: replaces %APPDATA%\eFootballProgressionPlanner (pointer file, old settings/roles).</summary>
    public static string? LegacyRoamingDirOverride { get; set; }
    /// <summary>Tests only: replaces %LOCALAPPDATA%\eFootballProgressionPlanner (old logs etc.).</summary>
    public static string? LegacyLocalDirOverride { get; set; }

    /// <summary>True once <see cref="Bootstrap"/> ran (the app's startup; tests normally don't).</summary>
    public static bool BootstrapRan { get; private set; }

    /// <summary>Messages from startup (migration done, fallbacks used) for the app log.</summary>
    public static List<string> StartupNotes { get; } = new();

    static readonly JsonSerializerOptions LenientJson = new()
    {
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    public static string LegacyRoamingDir => LegacyRoamingDirOverride ?? Path.Combine(
        SpecialFolder(Environment.SpecialFolder.ApplicationData), AppFolder);

    public static string LegacyLocalDir => LegacyLocalDirOverride ?? Path.Combine(
        SpecialFolder(Environment.SpecialFolder.LocalApplicationData), AppFolder);

    public static string LocationFile => Path.Combine(LegacyRoamingDir, "location.json");

    // ---- Resolved locations ----

    /// <summary>&lt;efp root&gt;/PlannerData, or null when it can't be created/written (fallbacks apply).</summary>
    public static string? PlannerDataDir
    {
        get
        {
            try
            {
                var dir = Path.Combine(CsvPlayerLoader.ResolveEfpRoot(), FolderName);
                return IsWritable(dir) ? dir : null;
            }
            catch
            {
                return null;
            }
        }
    }

    public static string SettingsFile => Path.Combine(PlannerDataDir ?? LegacyRoamingDir, "settings.json");
    public static string RolesFile => Path.Combine(PlannerDataDir ?? LegacyRoamingDir, "roles.user.json");
    public static string BodyProfilesFile => Path.Combine(PlannerDataDir ?? LegacyRoamingDir, "body_profiles.user.json");
    public static string TargetRulesFile => Path.Combine(PlannerDataDir ?? LegacyRoamingDir, "target_rules.json");
    public static string PositionsFile => Path.Combine(PlannerDataDir ?? LegacyRoamingDir, "positions.user.json");
    public static string LogsDir => Path.Combine(PlannerDataDir ?? LegacyLocalDir, "logs");

    /// <summary>Folder shown in Settings as "Stored in".</summary>
    public static string StorageDir => PlannerDataDir ?? LegacyRoamingDir;

    // ---- Pointer file ----

    /// <summary>
    /// Data folder from location.json; for installs from before the pointer existed, the DataFolder
    /// field of the old %APPDATA% settings.json. Null = automatic.
    /// </summary>
    public static string? ReadPointerDataFolder()
    {
        if (TryReadDataFolder(LocationFile, out var fromPointer)) return fromPointer;
        TryReadDataFolder(Path.Combine(LegacyRoamingDir, "settings.json"), out var fromOld);
        return fromOld;
    }

    /// <summary>Writes location.json (null/blank = automatic). Never throws.</summary>
    public static bool WritePointer(string? dataFolder)
    {
        try
        {
            Directory.CreateDirectory(LegacyRoamingDir);
            var value = string.IsNullOrWhiteSpace(dataFolder) ? null : dataFolder.Trim();
            var json = JsonSerializer.Serialize(new Pointer { DataFolder = value }, LenientJson) + "\n";
            WriteIfChanged(LocationFile, json);
            return true;
        }
        catch
        {
            return false;
        }
    }

    static bool TryReadDataFolder(string file, out string? dataFolder)
    {
        dataFolder = null;
        try
        {
            if (!File.Exists(file)) return false;
            using var doc = JsonDocument.Parse(File.ReadAllText(file),
                new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (!p.Name.Equals("DataFolder", StringComparison.OrdinalIgnoreCase)) continue;
                dataFolder = p.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(p.Value.GetString())
                    ? p.Value.GetString()!.Trim()
                    : null;
                return true;
            }
            return true; // valid file without the field = automatic
        }
        catch
        {
            return false;
        }
    }

    sealed class Pointer
    {
        public string? DataFolder { get; set; }
    }

    // ---- Startup ----

    /// <summary>
    /// App startup: apply the pointer's data folder, then copy files from the old per-user folders
    /// into PlannerData the first time. Never throws.
    /// </summary>
    public static void Bootstrap()
    {
        BootstrapRan = true;
        try
        {
            var folder = ReadPointerDataFolder();
            if (!string.IsNullOrWhiteSpace(folder))
                CsvPlayerLoader.DataFolder = folder;
            if (!File.Exists(LocationFile))
                WritePointer(folder); // old installs: create the pointer once
            var msg = MigrateFromLegacy();
            if (msg != null) StartupNotes.Add(msg);
            if (PlannerDataDir == null)
                StartupNotes.Add($"Couldn't write to {FolderName} next to Imports; using {LegacyRoamingDir} instead.");
        }
        catch (Exception ex)
        {
            StartupNotes.Add($"Storage setup problem ({ex.Message}); using the default locations.");
        }
    }

    /// <summary>
    /// First run after the move: when PlannerData has no settings.json but the old %APPDATA% one exists,
    /// copy settings.json and roles.user.json, and copy the old folders' files (skipping files already there).
    /// Originals are left in place as a backup. Returns a summary, or null when nothing was copied.
    /// </summary>
    public static string? MigrateFromLegacy()
    {
        var dir = PlannerDataDir;
        if (dir == null) return null;
        var oldSettings = Path.Combine(LegacyRoamingDir, "settings.json");
        if (File.Exists(Path.Combine(dir, "settings.json")) || !File.Exists(oldSettings)) return null;

        var copied = new List<string>();
        if (CopyIfMissing(oldSettings, Path.Combine(dir, "settings.json"))) copied.Add("settings");
        if (CopyIfMissing(Path.Combine(LegacyRoamingDir, "roles.user.json"), Path.Combine(dir, "roles.user.json")))
            copied.Add("custom roles");
        int logs = CopyFolder(Path.Combine(LegacyLocalDir, "logs"), Path.Combine(dir, "logs"));
        if (logs > 0) copied.Add($"{logs} log file(s)");
        return copied.Count == 0
            ? null
            : $"Moved storage to {dir}: copied {string.Join(", ", copied)} (originals kept in the old folders as a backup).";
    }

    /// <summary>
    /// After changing the data folder: copy settings.json / roles.user.json into the new root's
    /// PlannerData so they come along (files already there are kept). Returns true if anything was copied.
    /// </summary>
    public static bool CopySettingsTo(string newRoot)
    {
        try
        {
            var from = PlannerDataDir ?? LegacyRoamingDir;
            var to = Path.Combine(newRoot, FolderName);
            if (!IsWritable(to)) return false;
            bool a = CopyIfMissing(Path.Combine(from, "settings.json"), Path.Combine(to, "settings.json"));
            bool b = CopyIfMissing(Path.Combine(from, "roles.user.json"), Path.Combine(to, "roles.user.json"));
            bool c = CopyIfMissing(Path.Combine(from, "body_profiles.user.json"), Path.Combine(to, "body_profiles.user.json"));
            bool d = CopyIfMissing(Path.Combine(from, "target_rules.json"), Path.Combine(to, "target_rules.json"));
            return a || b || c || d;
        }
        catch
        {
            return false;
        }
    }

    // ---- Helpers ----

    /// <summary>Writes <paramref name="text"/> only when it differs from the file (keeps git quiet); atomic replace.</summary>
    public static bool WriteIfChanged(string path, string text)
    {
        if (File.Exists(path) && File.ReadAllText(path) == text) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text, new System.Text.UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
        return true;
    }

    static readonly ConcurrentDictionary<string, bool> WritableCache = new(StringComparer.Ordinal);

    /// <summary>Can we create and write files in <paramref name="dir"/>? Cached per folder once true.</summary>
    public static bool IsWritable(string dir)
    {
        if (WritableCache.TryGetValue(dir, out var ok) && ok && Directory.Exists(dir)) return true;
        try
        {
            Directory.CreateDirectory(dir);
            var probe = Path.Combine(dir, ".write-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe, "");
            File.Delete(probe);
            WritableCache[dir] = true;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Tests only: forget cached writability checks.</summary>
    public static void ResetCache() => WritableCache.Clear();

    static bool CopyIfMissing(string from, string to)
    {
        try
        {
            if (!File.Exists(from) || File.Exists(to)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(from, to);
            return true;
        }
        catch
        {
            return false;
        }
    }

    static int CopyFolder(string from, string to)
    {
        int n = 0;
        try
        {
            if (!Directory.Exists(from)) return 0;
            foreach (var f in Directory.EnumerateFiles(from))
                if (CopyIfMissing(f, Path.Combine(to, Path.GetFileName(f)))) n++;
        }
        catch
        {
            // best effort
        }
        return n;
    }

    static string SpecialFolder(Environment.SpecialFolder f)
    {
        var p = Environment.GetFolderPath(f, Environment.SpecialFolderOption.DoNotVerify);
        return string.IsNullOrEmpty(p) ? Path.GetTempPath() : p;
    }
}
