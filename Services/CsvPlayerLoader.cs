using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using eFootballProgressionPlanner.Models;

namespace eFootballProgressionPlanner.Services;

public class CsvPlayerLoader
{
    private static readonly string[] AffinityCols =
        { "GK", "CB", "LB", "RB", "DMF", "CMF", "LMF", "RMF", "AMF", "LWF", "RWF", "SS", "CF" };

    private static readonly string[] AttrCols =
    {
        "att_awareness", "ball_control", "dribbling", "tight_possession",
        "low_pass", "lofted_pass", "finishing", "heading", "set_piece", "curl",
        "def_awareness", "def_engagement", "tackling", "aggression",
        "gk_awareness", "gk_catching", "gk_parrying", "gk_reflexes", "gk_reach",
        "speed", "acceleration", "kicking_power", "jumping", "physical_contact",
        "balance", "stamina"
    };

    /// <summary>
    /// Resolve the efp repository root by walking up from the app base directory
    /// until a folder named "efp" is found (see <see cref="AutoResolveEfpRoot"/> for the other rules).
    /// </summary>
    /// <summary>Tests only: use this folder as the efp root (Imports/Exports/Settings) instead of searching.</summary>
    public static string? RootOverride { get; set; }

    /// <summary>
    /// User-chosen efp data folder (Settings window). Used when it exists; otherwise the automatic
    /// search runs and <see cref="DataFolderNote"/> explains why. Tests' RootOverride wins over it.
    /// </summary>
    public static string? DataFolder { get; set; }

    /// <summary>Set when DataFolder is configured but missing (for the log / settings window).</summary>
    public static string? DataFolderNote { get; private set; }

    public static string ResolveEfpRoot(string? startDir = null)
    {
        if (RootOverride != null && startDir == null) return RootOverride;
        DataFolderNote = null;
        if (startDir == null && !string.IsNullOrWhiteSpace(DataFolder))
        {
            if (Directory.Exists(DataFolder))
            {
                var full = Path.GetFullPath(DataFolder);
                // Choosing the Imports folder itself would scatter Settings/Exports inside it: use its parent
                if (ImportsFolderParent(full) is { } parent)
                {
                    DataFolderNote = $"Data folder '{full}' is an Imports folder; using its parent '{parent}'.";
                    return parent;
                }
                return full;
            }
            DataFolderNote = $"Data folder '{DataFolder}' not found; using the automatic location.";
        }
        return AutoResolveEfpRoot(startDir);
    }

    /// <summary>Marker file shipped in the release zip next to the exe (see Docs/DEVELOPERS.md → Releasing).</summary>
    public const string PortableMarkerName = "portable.txt";

    /// <summary>The folder itself when it contains the portable marker; otherwise null.</summary>
    public static string? PortableRootFor(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return null;
        try
        {
            var full = Path.GetFullPath(folder);
            return File.Exists(Path.Combine(full, PortableMarkerName))
                ? full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>True when the running app is a released portable build.</summary>
    public static bool IsPortableBuild => PortableRootFor(AppContext.BaseDirectory) != null;

    /// <summary>
    /// If <paramref name="folder"/> is an Imports folder (named "Imports" with no Imports folder of its
    /// own), returns its parent — the real data folder. Otherwise null.
    /// </summary>
    public static string? ImportsFolderParent(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return null;
        try
        {
            var dir = new DirectoryInfo(Path.GetFullPath(folder.Trim().TrimEnd('\\', '/')));
            if (!string.Equals(dir.Name, "Imports", StringComparison.OrdinalIgnoreCase)) return null;
            if (Directory.Exists(Path.Combine(dir.FullName, "Imports"))) return null;
            return dir.Parent?.FullName;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>The solution file at the top of a source checkout.</summary>
    public const string SolutionFileName = "eFootballProgressionPlanner.sln";

    /// <summary>
    /// Automatic search: the released build's own folder (portable marker), else the nearest ancestor
    /// named "efp", else the nearest ancestor holding the solution file (a source checkout), else the
    /// folder above the project.
    /// </summary>
    public static string AutoResolveEfpRoot(string? startDir = null)
    {
        // Released (portable) build: the zip ships a marker next to the exe, and the data folder is
        // the exe's own folder (Imports/Exports/Settings/PlannerData beside it). Source/dev layouts
        // never contain the marker, so they resolve exactly as before.
        if (PortableRootFor(startDir ?? AppContext.BaseDirectory) is { } portable)
            return portable;
        var dir = new DirectoryInfo(startDir ?? AppContext.BaseDirectory);
        while (dir != null)
        {
            if (string.Equals(dir.Name, "efp", StringComparison.OrdinalIgnoreCase))
                return Path.GetFullPath(dir.FullName);
            dir = dir.Parent;
        }

        // Source checkout of the project on its own (e.g. a clone of the public repository): the folder
        // holding the solution file, so Imports/Exports/Settings/PlannerData sit inside the checkout.
        dir = new DirectoryInfo(startDir ?? AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, SolutionFileName)))
                return Path.GetFullPath(dir.FullName);
            dir = dir.Parent;
        }

        // Last resort: current directory's nearest ancestor named efp already failed —
        // use parent of project (3 levels up from bin) as workspace root.
        return Path.GetFullPath(Path.Combine(
            startDir ?? AppContext.BaseDirectory, "..", "..", "..", ".."));
    }

    /// <summary>
    /// Default Imports directory under the efp root. Creates the folder if missing.
    /// </summary>
    public static string GetImportsDirectory(string? startDir = null)
    {
        var root = ResolveEfpRoot(startDir);
        var imports = Path.GetFullPath(Path.Combine(root, "Imports"));
        Directory.CreateDirectory(imports);
        return imports;
    }

    /// <summary>
    /// Default Exports directory under the efp root. Creates the folder if missing.
    /// </summary>
    public static string GetExportsDirectory(string? startDir = null)
    {
        var root = ResolveEfpRoot(startDir);
        var exports = Path.GetFullPath(Path.Combine(root, "Exports"));
        Directory.CreateDirectory(exports);
        return exports;
    }

    /// <summary>
    /// Default Settings directory under the efp root (sibling of Imports/Exports). Creates if missing.
    /// </summary>
    public static string GetSettingsDirectory(string? startDir = null)
    {
        var root = ResolveEfpRoot(startDir);
        var settings = Path.GetFullPath(Path.Combine(root, "Settings"));
        Directory.CreateDirectory(settings);
        return settings;
    }

    /// <summary>Legacy alias — returns ensured Imports path (never null).</summary>
    public static string? FindImportsFolder(string? startDir = null) => GetImportsDirectory(startDir);

    /// <summary>Player file types the app can import, in display order.</summary>
    public static readonly IReadOnlyList<string> SupportedExtensions = new[] { ".csv", ".xls", ".xlsx", ".ods" };

    /// <summary>
    /// Types considered when picking the newest file in Imports (Settings → Data folder).
    /// Defaults to every supported type.
    /// </summary>
    public static IReadOnlyList<string> ImportFileTypes { get; set; } = SupportedExtensions;

    /// <summary>
    /// Lower-case ".ext" list of supported types from a settings value; unknown entries are dropped and
    /// an empty/missing list means "all types" (so old settings files keep working).
    /// </summary>
    public static IReadOnlyList<string> NormalizeFileTypes(IEnumerable<string>? types)
    {
        var wanted = (types ?? Array.Empty<string>())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => "." + t.Trim().TrimStart('.', '*').ToLowerInvariant())
            .ToHashSet();
        var list = SupportedExtensions.Where(wanted.Contains).ToList();
        return list.Count > 0 ? list : SupportedExtensions;
    }

    public static bool IsSupportedPlayerFile(string path) =>
        SupportedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    /// <summary>Excel's "~$name.xlsx" owner files and LibreOffice's ".~lock.name.ods#" lock files.</summary>
    public static bool IsTempOrLockFile(string path)
    {
        var name = Path.GetFileName(path);
        return name.StartsWith("~$", StringComparison.Ordinal)
            || (name.StartsWith(".~lock.", StringComparison.Ordinal) && name.EndsWith('#'));
    }

    /// <summary>File-name prefix of the shipped blank template (Templates/Player template.xlsx/.csv).</summary>
    public const string TemplateFilePrefix = "Player template";

    /// <summary>
    /// True for a copy of the shipped template ("Player template….xlsx/.csv"), which only holds sample
    /// rows: it is never picked as the newest player file.
    /// </summary>
    public static bool IsTemplateFile(string path) =>
        Path.GetFileName(path).StartsWith(TemplateFilePrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Player files of the given types in a folder, ignoring lock/temp files and template copies.</summary>
    public static IEnumerable<string> EnumeratePlayerFiles(string importsDir, IEnumerable<string>? types = null)
    {
        if (!Directory.Exists(importsDir)) return Array.Empty<string>();
        var exts = NormalizeFileTypes(types ?? ImportFileTypes).ToHashSet();
        return Directory.EnumerateFiles(importsDir)
            .Where(f => exts.Contains(Path.GetExtension(f).ToLowerInvariant())
                        && !IsTempOrLockFile(f) && !IsTemplateFile(f));
    }

    /// <summary>
    /// Newest player file (by last write time) among the given types — default the types ticked in
    /// Settings (<see cref="ImportFileTypes"/>).
    /// </summary>
    public static string? FindNewestPlayerFile(string? importsDir = null, IEnumerable<string>? types = null)
    {
        importsDir ??= GetImportsDirectory();
        if (importsDir == null || !Directory.Exists(importsDir))
            return null;
        return EnumeratePlayerFiles(importsDir, types)
            .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
            .FirstOrDefault();
    }

    /// <summary>Newest .csv only (kept for existing callers).</summary>
    public static string? FindNewestCsv(string? importsDir = null) =>
        FindNewestPlayerFile(importsDir, new[] { ".csv" });

    /// <summary>
    /// Loads players from a .csv, .xls, .xlsx or .ods file. Spreadsheets are read from their first
    /// sheet and passed through the same column mapping as CSV. Unreadable files throw an
    /// <see cref="IOException"/> / <see cref="InvalidDataException"/> with a message for the user.
    /// </summary>
    /// <summary>The single import column holding the card's booster name.</summary>
    public static readonly string[] BoosterColumns = { "booster" };

    /// <summary>
    /// Warnings from the last <see cref="Load"/> (e.g. unknown booster names), one line per issue,
    /// empty when there were none.
    /// </summary>
    public List<string> Warnings { get; } = new();

    public List<Player> Load(string path)
    {
        var name = Path.GetFileName(path);
        Warnings.Clear();
        try
        {
            if (SpreadsheetReader.IsSpreadsheet(path))
            {
                var rows = SpreadsheetReader.ReadFirstSheet(path);
                using var text = new StringReader(ToCsv(rows));
                return LoadFrom(text);
            }
            // Shared read / temp-copy so last-saved CSV can load while Excel still has it open
            using var reader = OpenCsvReader(path);
            return LoadFrom(reader);
        }
        catch (FileNotFoundException)
        {
            throw new FileNotFoundException($"{name} wasn't found.", path);
        }
        catch (IOException ex)
        {
            throw new IOException(
                $"Couldn't read {name}: it may be open and locked in Excel or LibreOffice. Close it there and reload. ({ex.Message})", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new IOException($"Couldn't read {name}: access was denied. ({ex.Message})", ex);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            var kind = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
            throw new InvalidDataException(
                $"Couldn't read {name} as a {kind} file: it may be damaged or a different format. ({ex.Message})", ex);
        }
    }

    /// <summary>Rows of fields → CSV text (all fields quoted as needed) for the shared mapping path.</summary>
    static string ToCsv(List<string[]> rows)
    {
        using var sw = new StringWriter(CultureInfo.InvariantCulture);
        using (var w = new CsvWriter(sw, new CsvConfiguration(CultureInfo.InvariantCulture)))
        {
            foreach (var row in rows)
            {
                foreach (var field in row) w.WriteField(field);
                w.NextRecord();
            }
        }
        return sw.ToString();
    }

    /// <summary>Maps CSV text (header row + records) to players. Shared by every file type.</summary>
    List<Player> LoadFrom(TextReader reader)
    {
        var players = new List<Player>();
        var unknownBoosters = new List<string>();
        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            MissingFieldFound = null,
            HeaderValidated = null,
            BadDataFound = null,
            PrepareHeaderForMatch = args => args.Header.Trim().ToLowerInvariant()
        };

        using var csv = new CsvReader(reader, config);
        csv.Read();
        csv.ReadHeader();
        var headers = csv.HeaderRecord ?? Array.Empty<string>();
        var headerMap = headers
            .Select((h, i) => (h: h.Trim(), i))
            .ToDictionary(x => x.h.ToLowerInvariant(), x => x.i, StringComparer.OrdinalIgnoreCase);

        while (csv.Read())
        {
            try
            {
                var p = new Player();
                p.Name = GetStr(csv, headerMap, "name");
                if (string.IsNullOrWhiteSpace(p.Name)) continue;

                p.PlayerId = GetStr(csv, headerMap, "player_id");
                p.Position = GetStr(csv, headerMap, "position");
                p.Playstyle = GetStr(csv, headerMap, "playstyle");
                p.PlaystyleD = GetStr(csv, headerMap, "playstyle_d");
                p.Nationality = GetStr(csv, headerMap, "nationality");
                p.League = GetStr(csv, headerMap, "league");
                p.Team = GetStr(csv, headerMap, "team");
                p.Height = GetInt(csv, headerMap, "height");
                p.Weight = GetInt(csv, headerMap, "weight");
                p.Age = GetInt(csv, headerMap, "age");
                p.ProgressionPoints = GetInt(csv, headerMap, "progression_points");
                p.Overall = GetDouble(csv, headerMap, "overall");
                p.StrongFoot = GetStr(csv, headerMap, "strong_foot");
                p.CardType = GetStr(csv, headerMap, "card_type");
                p.Collection = GetStr(csv, headerMap, "collection");
                p.Joined = GetStr(csv, headerMap, "joined"); // may be absent
                p.Order = GetInt(csv, headerMap, "order");
                p.WfUsage = GetStr(csv, headerMap, "wf_usage");
                p.WfAccuracy = GetStr(csv, headerMap, "wf_accuracy");
                p.Form = GetStr(csv, headerMap, "form");
                p.InjuryResistance = GetStr(csv, headerMap, "injury_resistance");

                // Body dimensions (optional columns — default 0 if absent)
                p.ArmLength = GetInt(csv, headerMap, "arm_length");
                p.ShoulderWidth = GetInt(csv, headerMap, "shoulder_width");
                p.NeckLength = GetInt(csv, headerMap, "neck_length");
                p.ChestMeasurement = GetInt(csv, headerMap, "chest_measurement");
                p.NeckSize = GetInt(csv, headerMap, "neck_size");
                p.ShoulderHeight = GetInt(csv, headerMap, "shoulder_height");
                p.LegLength = GetInt(csv, headerMap, "leg_length");
                p.ThighSize = GetInt(csv, headerMap, "thigh_size");
                p.WaistSize = GetInt(csv, headerMap, "waist_size");
                p.ArmSize = GetInt(csv, headerMap, "arm_size");
                p.CalfSize = GetInt(csv, headerMap, "calf_size");
                p.LegCoverageRadius = GetDouble(csv, headerMap, "leg_coverage_radius");
                p.ArmCoverageRadius = GetDouble(csv, headerMap, "arm_coverage_radius");
                p.JumpingHeight = GetDouble(csv, headerMap, "jumping_height");
                p.TorsoCollision = GetDouble(csv, headerMap, "torso_collision");
                p.LegLengthBasedHeight = GetInt(csv, headerMap, "leg_length_based_height");

                foreach (var col in AffinityCols)
                {
                    var v = GetStr(csv, headerMap, col);
                    if (!string.IsNullOrWhiteSpace(v))
                        p.Affinities[col] = v.Trim().ToUpperInvariant();
                }

                foreach (var col in AttrCols)
                {
                    p.Attributes[col] = GetInt(csv, headerMap, col, 40);
                }
                // Free Kick / Penalty may exist but not used in categories
                if (headerMap.ContainsKey("free kick"))
                    p.Attributes["set_piece"] = Math.Max(p.Attributes.GetValueOrDefault("set_piece", 40),
                        GetInt(csv, headerMap, "free kick", 40));

                // Skills
                for (int i = 1; i <= 10; i++)
                {
                    var s = GetStr(csv, headerMap, $"skill_{i}");
                    if (!string.IsNullOrWhiteSpace(s)) p.Skills.Add(s.Trim());
                }
                for (int i = 1; i <= 5; i++)
                {
                    var s = GetStr(csv, headerMap, $"add_skill_{i}");
                    if (!string.IsNullOrWhiteSpace(s)) p.Skills.Add(s.Trim());
                }

                // Card boosters (optional): +BonusPerAttribute in-match; base attributes stay as in the file
                foreach (var col in BoosterColumns)
                {
                    if (!headerMap.ContainsKey(col)) continue;
                    var unknown = new List<string>();
                    foreach (var b in BoosterService.ParseNames(GetStr(csv, headerMap, col), unknown))
                        if (!p.Boosters.Contains(b)) p.Boosters.Add(b);
                    foreach (var u in unknown)
                        unknownBoosters.Add($"{p.Name}: '{u}'");
                }

                players.Add(p);
            }
            catch
            {
                // skip malformed rows
            }
        }
        if (unknownBoosters.Count > 0)
            Warnings.Add($"Unknown booster name(s) ignored ({unknownBoosters.Count}): " +
                         string.Join(", ", unknownBoosters.Take(12)) + (unknownBoosters.Count > 12 ? ", …" : "") +
                         ". Use names from info/boosters.csv, e.g. Regista, Aerial Block.");
        return players;
    }

    /// <summary>
    /// Open CSV for reading while another process may have the file open.
    /// Tries FileShare.ReadWrite on the live path; on lock failure copies last-saved
    /// bytes to a DeleteOnClose temp file and reads that. Unsaved editor buffers are never visible.
    /// </summary>
    private static StreamReader OpenCsvReader(string csvPath)
    {
        try
        {
            var fs = new FileStream(
                csvPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            return new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        }
        catch (IOException)
        {
            var tmp = Path.Combine(Path.GetTempPath(), "efpp_import_" + Guid.NewGuid().ToString("N") + ".csv");
            using (var src = new FileStream(csvPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var dst = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                src.CopyTo(dst);

            var fs = new FileStream(
                tmp,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                4096,
                FileOptions.DeleteOnClose);
            return new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        }
    }

    private static string GetStr(CsvReader csv, Dictionary<string, int> map, string col)
    {
        if (!map.TryGetValue(col.ToLowerInvariant(), out int idx)) return "";
        try { return csv.GetField(idx)?.Trim() ?? ""; }
        catch { return ""; }
    }

    private static int GetInt(CsvReader csv, Dictionary<string, int> map, string col, int def = 0)
    {
        var s = GetStr(csv, map, col);
        if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
            return v;
        if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out double d))
            return (int)Math.Round(d);
        return def;
    }

    private static double GetDouble(CsvReader csv, Dictionary<string, int> map, string col)
    {
        var s = GetStr(csv, map, col);
        if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out double v))
            return v;
        return 0;
    }
}
