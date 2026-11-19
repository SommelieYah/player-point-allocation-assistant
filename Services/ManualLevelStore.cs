using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Permanent manual category-level pins per player + methodology.
/// Stored under efp/Settings/manual_levels.json (sibling of Imports/Exports).
/// </summary>
public static class ManualLevelStore
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static string StorePath =>
        Path.Combine(CsvPlayerLoader.GetSettingsDirectory(), "manual_levels.json");

    public static Dictionary<string, int>? TryGet(string playerId, string methodology)
    {
        var all = Load();
        var key = Key(playerId, methodology);
        if (all.TryGetValue(key, out var levels) && levels.Count > 0)
            return new Dictionary<string, int>(levels, StringComparer.OrdinalIgnoreCase);
        return null;
    }

    public static void Save(string playerId, string methodology, IReadOnlyDictionary<string, int> levels)
    {
        var all = Load();
        var key = Key(playerId, methodology);
        all[key] = levels
            .Where(kv => kv.Value > 0)
            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        if (all[key].Count == 0)
            all.Remove(key);
        Persist(all);
    }

    public static void Remove(string playerId, string methodology)
    {
        var all = Load();
        if (all.Remove(Key(playerId, methodology)))
            Persist(all);
    }

    private static string Key(string playerId, string methodology) =>
        $"{playerId}||{methodology}";

    private static Dictionary<string, Dictionary<string, int>> Load()
    {
        try
        {
            var path = StorePath;
            if (!File.Exists(path))
                return new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
            var json = File.ReadAllText(path);
            var dto = JsonSerializer.Deserialize<StoreFile>(json, JsonOpts);
            var map = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
            if (dto?.Entries == null) return map;
            foreach (var e in dto.Entries)
            {
                if (string.IsNullOrWhiteSpace(e.PlayerId) || string.IsNullOrWhiteSpace(e.Methodology))
                    continue;
                map[Key(e.PlayerId, e.Methodology)] = e.Levels ?? new Dictionary<string, int>();
            }
            return map;
        }
        catch
        {
            return new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static void Persist(Dictionary<string, Dictionary<string, int>> map)
    {
        var dto = new StoreFile
        {
            Entries = map.Select(kv =>
            {
                var parts = kv.Key.Split(new[] { "||" }, 2, StringSplitOptions.None);
                return new StoreEntry
                {
                    PlayerId = parts.Length > 0 ? parts[0] : kv.Key,
                    Methodology = parts.Length > 1 ? parts[1] : "",
                    Levels = kv.Value,
                    UpdatedUtc = DateTime.UtcNow.ToString("o")
                };
            }).OrderBy(e => e.Methodology).ThenBy(e => e.PlayerId).ToList()
        };
        var path = StorePath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(dto, JsonOpts));
    }

    private sealed class StoreFile
    {
        public List<StoreEntry> Entries { get; set; } = new();
    }

    private sealed class StoreEntry
    {
        public string PlayerId { get; set; } = "";
        public string Methodology { get; set; } = "";
        public Dictionary<string, int>? Levels { get; set; }
        public string? UpdatedUtc { get; set; }
    }
}
