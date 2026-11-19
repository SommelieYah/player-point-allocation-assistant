using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using eFootballProgressionPlanner.Domain.Roles;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Per card + role forced-target overrides (Overview → Forced targets → Customise for this card).
/// Stored next to manual_levels.json in the data folder's Settings/forced_targets.json.
/// An override replaces the role's list (an empty override means "no forced targets for this card").
/// Manual level locks for the same card + role take precedence (the engine skips forced targets then).
/// </summary>
public static class ForcedTargetStore
{
    static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Tests only: use this file instead of Settings/forced_targets.json.</summary>
    public static string? PathOverride { get; set; }

    /// <summary>Set when the file couldn't be read (it was moved aside); null otherwise.</summary>
    public static string? LastLoadMessage { get; private set; }

    public static string StorePath => PathOverride ??
        Path.Combine(CsvPlayerLoader.GetSettingsDirectory(), "forced_targets.json");

    static Dictionary<string, ForcedTarget[]>? _cache;
    static string? _cachePath;

    static string Key(string playerId, string methodology) => $"{playerId}||{methodology}";

    /// <summary>This card's override for the role, or null when it uses the role's targets.</summary>
    public static ForcedTarget[]? TryGet(string? playerId, string? methodology)
    {
        if (string.IsNullOrWhiteSpace(playerId) || string.IsNullOrWhiteSpace(methodology)) return null;
        return Load().TryGetValue(Key(playerId, methodology), out var list)
            ? list.Select(t => t.Clone()).ToArray()
            : null;
    }

    public static bool HasOverride(string? playerId, string? methodology) => TryGet(playerId, methodology) != null;

    /// <summary>The list the planner uses for this card + role: the card's override, else the role's.</summary>
    public static IReadOnlyList<ForcedTarget> Effective(string? playerId, string methodology) =>
        (IReadOnlyList<ForcedTarget>?)TryGet(playerId, methodology) ?? ProgressionEngine.GetRoleForcedTargets(methodology);

    /// <summary>Compact text, e.g. "speed 92 → acceleration 90" (empty when none).</summary>
    public static string Describe(IEnumerable<ForcedTarget> list) =>
        string.Join(" → ", list.Select(t => $"{t.Attribute} {t.Target}"));

    /// <summary>Saves an override (may be empty = no forced targets for this card in this role).</summary>
    public static void Save(string playerId, string methodology, IEnumerable<ForcedTarget> targets)
    {
        var all = Load();
        all[Key(playerId, methodology)] = ForcedTarget.Normalize(targets, ProgressionEngine.IsTrainableAttribute);
        Persist(all);
    }

    /// <summary>Removes the override (the card goes back to the role's targets).</summary>
    public static void Remove(string playerId, string methodology)
    {
        var all = Load();
        if (all.Remove(Key(playerId, methodology))) Persist(all);
    }

    /// <summary>Reads the file now (startup) so a broken file is reported; returns the load message.</summary>
    public static string? Preload()
    {
        try { Load(); } catch { /* reported via LastLoadMessage */ }
        return LastLoadMessage;
    }

    /// <summary>Tests: forget the in-memory copy.</summary>
    public static void ClearCache() { _cache = null; _cachePath = null; LastLoadMessage = null; }

    static Dictionary<string, ForcedTarget[]> Load()
    {
        var path = StorePath;
        if (_cache != null && _cachePath == path) return _cache;
        var map = new Dictionary<string, ForcedTarget[]>(StringComparer.OrdinalIgnoreCase);
        LastLoadMessage = null;
        try
        {
            if (File.Exists(path))
            {
                var dto = JsonSerializer.Deserialize<StoreFile>(File.ReadAllText(path), JsonOpts);
                foreach (var e in dto?.Entries ?? new())
                {
                    if (string.IsNullOrWhiteSpace(e.PlayerId) || string.IsNullOrWhiteSpace(e.Methodology)) continue;
                    map[Key(e.PlayerId, e.Methodology)] =
                        ForcedTarget.Normalize(e.Targets, ProgressionEngine.IsTrainableAttribute);
                }
            }
        }
        catch (Exception ex)
        {
            // Never overwrite a file we couldn't read: move it aside and start empty
            string moved = "";
            try
            {
                var bad = path + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Move(path, bad);
                moved = $" Saved a copy as {Path.GetFileName(bad)}.";
            }
            catch { /* leave in place */ }
            LastLoadMessage = $"forced_targets.json couldn't be read ({ex.Message}).{moved} Card forced targets were reset.";
            map.Clear();
        }
        _cache = map;
        _cachePath = path;
        return map;
    }

    static void Persist(Dictionary<string, ForcedTarget[]> map)
    {
        var dto = new StoreFile
        {
            Entries = map.Select(kv =>
            {
                var parts = kv.Key.Split(new[] { "||" }, 2, StringSplitOptions.None);
                return new StoreEntry
                {
                    PlayerId = parts[0],
                    Methodology = parts.Length > 1 ? parts[1] : "",
                    Targets = kv.Value.ToList(),
                };
            }).OrderBy(e => e.Methodology, StringComparer.Ordinal).ThenBy(e => e.PlayerId, StringComparer.Ordinal).ToList()
        };
        var path = StorePath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(dto, JsonOpts) + "\n");
        File.Move(tmp, path, overwrite: true);
        _cache = map;
        _cachePath = path;
    }

    sealed class StoreFile
    {
        public int Version { get; set; } = 1;
        public List<StoreEntry> Entries { get; set; } = new();
    }

    sealed class StoreEntry
    {
        public string PlayerId { get; set; } = "";
        public string Methodology { get; set; } = "";
        public List<ForcedTarget> Targets { get; set; } = new();
    }
}
