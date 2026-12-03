using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Configurable First 23 role seats. Supports multiple named profiles under
/// efp/Settings/first23_profiles.json. Legacy first23_slots.json is migrated
/// into a "Default" profile on first load.
/// </summary>
public static class First23SlotsStore
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static string LegacyStorePath =>
        Path.Combine(CsvPlayerLoader.GetSettingsDirectory(), "first23_slots.json");

    private static string ProfilesPath =>
        Path.Combine(CsvPlayerLoader.GetSettingsDirectory(), "first23_profiles.json");

    public sealed class SlotDto
    {
        public string Role { get; set; } = "";
        public int Count { get; set; } = 1;
        public List<string>? PreferAlsoRoles { get; set; }
        public double PreferAlsoBoost { get; set; } = 12;
        public List<string>? DeferHybridTo { get; set; }
        public double DeferHybridPenalty { get; set; }
    }

    /// <summary>Legacy single-profile file shape.</summary>
    public sealed class StoreFile
    {
        public string? Comment { get; set; }
        public List<SlotDto> Slots { get; set; } = new();
    }

    /// <summary>Exact 5×5 formation cell so dropdowns stay pinned to boxes.</summary>
    public sealed class FormationCellDto
    {
        public int Row { get; set; }
        public int Col { get; set; }
        public bool IsActive { get; set; } = true;
        public string Position { get; set; } = "";
        public bool Include { get; set; }
        public bool IncludeSub { get; set; }
        public string SubPosition { get; set; } = "";
    }

    /// <summary>Persisted Auto Best steppers + Allow/Force XI pins for a First23 profile.</summary>
    public sealed class AutoBestConfigDto
    {
        public int Def { get; set; } = 5;
        public int Mid { get; set; } = 2;
        public int Att { get; set; } = 3;
        public int Dmfs { get; set; } = 1;
        public int DefWingers { get; set; } = 0;
        public int MidWingers { get; set; } = 0;
        public int AttWingers { get; set; } = 2;
        public bool UseAllSkills { get; set; }
        /// <summary>Roles with Allow checked.</summary>
        public List<string> AllowedRoles { get; set; } = new();
        /// <summary>Roles with Force XI checked.</summary>
        public List<string> ForcedXiRoles { get; set; } = new();
        /// <summary>Roles marked for sub-bench fill/pad (default CF*).</summary>
        public List<string> FillRoles { get; set; } = new();
        /// <summary>
        /// Bench rules, applied in order after the squad is picked. Null = never saved: the profile uses
        /// <see cref="DefaultBenchRules"/> (the original fast-subs rule).
        /// </summary>
        public List<BenchRuleDto>? BenchRules { get; set; }
        /// <summary>
        /// Pick the XI from the Positions screen's builds (one of each build per position; extra seats take
        /// whichever build fits best) instead of from every role. Null = never saved: on.
        /// </summary>
        public bool? UsePositions { get; set; }
        /// <summary>Allow / XI / Fill ticks for the position builds (positions mode). Null = never saved.</summary>
        public PositionPicksDto? Positions { get; set; }
    }

    /// <summary>
    /// First 23 editor ticks on the position builds. Allow is stored as the builds left out, so a build added
    /// later on the Positions screen starts allowed. A null Fill list = never saved (CF builds pad the bench).
    /// </summary>
    public sealed class PositionPicksDto
    {
        /// <summary>Builds with Allow unticked.</summary>
        public List<string> NotAllowedRoles { get; set; } = new();
        public List<string> ForcedXiRoles { get; set; } = new();
        public List<string>? FillRoles { get; set; }

        public PositionPicksDto Copy() => new()
        {
            NotAllowedRoles = NotAllowedRoles.ToList(),
            ForcedXiRoles = ForcedXiRoles.ToList(),
            FillRoles = FillRoles?.ToList(),
        };
    }

    /// <summary>
    /// A bench rule: for each of <see cref="Roles"/>, among the cards within <see cref="FitWindow"/> of the
    /// best Fit, the ones with the highest total of <see cref="Stats"/> (in-match, from the role's trained
    /// build) take the bench seats (<see cref="BestTo"/> "Sub") or the starting seats ("Starter") first.
    /// Squad selection only: builds and scores are untouched.
    /// </summary>
    public sealed class BenchRuleDto
    {
        public string Name { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public List<string> Roles { get; set; } = new();
        public List<string> Stats { get; set; } = new();
        /// <summary>"Sub" (bench gets the highest totals) or "Starter" (First XI gets them).</summary>
        public string BestTo { get; set; } = "Sub";
        public double FitWindow { get; set; } = 3.0;

        public BenchRuleDto Copy() => new()
        {
            Name = Name, Enabled = Enabled, Roles = Roles.ToList(), Stats = Stats.ToList(),
            BestTo = BestTo, FitWindow = FitWindow,
        };
    }

    /// <summary>
    /// The original rule (2026-11-08): for CF-Pace and the Cut / Inside wingers, the fastest near-top cards
    /// (Speed + Acceleration, within 3 Fit) take the bench seat and the next fastest start.
    /// </summary>
    public static List<BenchRuleDto> DefaultBenchRules() => new()
    {
        new BenchRuleDto
        {
            Name = FastSubsName,
            Roles = OriginalFastSubsRoles.Concat(FastSubsBuildRoles()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Stats = new() { "speed", "acceleration" },
            BestTo = "Sub",
            FitWindow = 3.0,
        },
    };

    const string FastSubsName = "Fast subs";

    /// <summary>The roles the Fast subs rule shipped with, before Positions.</summary>
    static readonly string[] OriginalFastSubsRoles = { "CF-Pace", "LWF-Cut", "RWF-Cut", "LWF-Inside", "RWF-Inside" };

    /// <summary>The Positions builds at CF, LWF and RWF: the quick attackers the Fast subs rule is for.</summary>
    static IEnumerable<string> FastSubsBuildRoles() =>
        Domain.Roles.PositionLayoutStore.Load().Positions
            .Where(p => p.Position is "CF" or "LWF" or "RWF")
            .SelectMany(p => p.Builds)
            .Select(b => b.Role);

    /// <summary>
    /// A Fast subs rule saved as shipped (the five original roles, not edited since) also covers the
    /// Positions builds at CF, LWF and RWF. Returns true when roles were added; an edited rule is left alone.
    /// </summary>
    public static bool AddBuildsToOriginalFastSubs(BenchRuleDto rule)
    {
        if (!string.Equals(rule.Name, FastSubsName, StringComparison.Ordinal)
            || !rule.Roles.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(OriginalFastSubsRoles))
            return false;
        var add = FastSubsBuildRoles().Where(r => !rule.Roles.Contains(r, StringComparer.OrdinalIgnoreCase)).Distinct().ToList();
        rule.Roles.AddRange(add);
        return add.Count > 0;
    }

    public sealed class ProfileDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Comment { get; set; }
        public List<SlotDto> Slots { get; set; } = new();
        /// <summary>Optional exact formation layout (row/col → position/sub). Preferred over remapping counts.</summary>
        public List<FormationCellDto>? Formation { get; set; }
        public AutoBestConfigDto? AutoBest { get; set; }
    }

    public sealed class ProfilesFile
    {
        public string ActiveProfileId { get; set; } = "default";
        public List<ProfileDto> Profiles { get; set; } = new();
    }

    public readonly record struct SlotSpec(
        string Role,
        int Count,
        string[] PreferAlsoRoles,
        double PreferAlsoBoost,
        string[] DeferHybridTo,
        double DeferHybridPenalty);

    public static readonly Dictionary<string, (string[] Also, double Boost)> DefaultPreferAlso =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["DMF-Def-Sub"] = (new[] { "CB", "CB-Sub" }, 12.0),
            ["DMF-Pivot"] = (new[] { "CB", "CB-Sub" }, 12.0),
            ["DMF-Pivot-Sub"] = (new[] { "CB", "CB-Sub" }, 12.0),
        };

    public static readonly Dictionary<string, (string[] DeferTo, double Penalty)> DefaultDeferHybrid =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["DMF-Launch"] = (new[] { "DMF-Def-Sub" }, 30.0),
            ["DMF-Launch-Sub"] = (new[] { "DMF-Def-Sub" }, 20.0),
        };

    private static string ReadStoreTextShared(string path)
    {
        try
        {
            using var fs = new FileStream(
                path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs);
            return sr.ReadToEnd();
        }
        catch (IOException)
        {
            string tmp = Path.Combine(
                Path.GetTempPath(),
                "efp_first23_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                using (var src = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var dst = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    src.CopyTo(dst);
                return File.ReadAllText(tmp);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* ignore */ }
            }
        }
    }

    private static void WriteStoreTextShared(string path, string contents)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        using var fs = new FileStream(
            path, FileMode.Create, FileAccess.Write,
            FileShare.ReadWrite | FileShare.Delete);
        using var sw = new StreamWriter(fs);
        sw.Write(contents);
    }

    static List<SlotDto> BuildDefaultSlotDtos((string Role, int Count)[] defaults) =>
        defaults.Select(d =>
        {
            var s = new SlotDto { Role = d.Role, Count = d.Count };
            if (DefaultPreferAlso.TryGetValue(d.Role, out var pref))
            {
                s.PreferAlsoRoles = pref.Also.ToList();
                s.PreferAlsoBoost = pref.Boost;
            }
            if (DefaultDeferHybrid.TryGetValue(d.Role, out var def))
            {
                s.DeferHybridTo = def.DeferTo.ToList();
                s.DeferHybridPenalty = def.Penalty;
            }
            return s;
        }).ToList();

    /// <summary>Load multi-profile store; migrate legacy single file if needed.</summary>
    public static ProfilesFile LoadProfilesFile()
    {
        try
        {
            if (File.Exists(ProfilesPath))
            {
                var json = ReadStoreTextShared(ProfilesPath);
                var pf = JsonSerializer.Deserialize<ProfilesFile>(json, JsonOpts);
                if (pf?.Profiles is { Count: > 0 })
                {
                    if (string.IsNullOrWhiteSpace(pf.ActiveProfileId)
                        || pf.Profiles.All(p => !string.Equals(p.Id, pf.ActiveProfileId, StringComparison.OrdinalIgnoreCase)))
                        pf.ActiveProfileId = pf.Profiles[0].Id;
                    return pf;
                }
            }
        }
        catch { /* fall through to migrate/create */ }

        // Migrate legacy first23_slots.json → Default profile
        List<SlotDto> slots;
        string? comment = null;
        try
        {
            if (File.Exists(LegacyStorePath))
            {
                var legacy = JsonSerializer.Deserialize<StoreFile>(ReadStoreTextShared(LegacyStorePath), JsonOpts);
                if (legacy?.Slots is { Count: > 0 })
                {
                    slots = legacy.Slots;
                    comment = legacy.Comment;
                }
                else
                    slots = BuildDefaultSlotDtos(ProgressionEngine.First23Slots);
            }
            else
                slots = BuildDefaultSlotDtos(ProgressionEngine.First23Slots);
        }
        catch
        {
            slots = BuildDefaultSlotDtos(ProgressionEngine.First23Slots);
        }

        var created = new ProfilesFile
        {
            ActiveProfileId = "default",
            Profiles =
            {
                new ProfileDto
                {
                    Id = "default",
                    Name = "Default",
                    Comment = comment ??
                        "First 23 squad seats. role = methodology; count = seats (0 = skip). Edit, then Build First 23.",
                    Slots = slots
                }
            }
        };
        SaveProfilesFile(created);
        return created;
    }

    public static void SaveProfilesFile(ProfilesFile file)
    {
        try
        {
            WriteStoreTextShared(ProfilesPath, JsonSerializer.Serialize(file, JsonOpts));
            // Mirror active profile slots to legacy path for external editors that still use it
            var active = file.Profiles.FirstOrDefault(p =>
                string.Equals(p.Id, file.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
                ?? file.Profiles.FirstOrDefault();
            if (active != null)
            {
                var legacy = new StoreFile { Comment = active.Comment, Slots = active.Slots };
                WriteStoreTextShared(LegacyStorePath, JsonSerializer.Serialize(legacy, JsonOpts));
            }
        }
        catch { /* ignore */ }
    }

    public static IReadOnlyList<(string Id, string Name)> ListProfiles()
    {
        var pf = LoadProfilesFile();
        return pf.Profiles
            .Where(p => !string.IsNullOrWhiteSpace(p.Id))
            .Select(p => (p.Id, string.IsNullOrWhiteSpace(p.Name) ? p.Id : p.Name))
            .ToList();
    }

    public static string GetActiveProfileId()
    {
        var pf = LoadProfilesFile();
        return pf.ActiveProfileId;
    }

    public static string GetActiveProfileName()
    {
        var pf = LoadProfilesFile();
        var p = pf.Profiles.FirstOrDefault(x =>
            string.Equals(x.Id, pf.ActiveProfileId, StringComparison.OrdinalIgnoreCase));
        return p?.Name ?? pf.ActiveProfileId;
    }

    public static bool SetActiveProfile(string profileId)
    {
        var pf = LoadProfilesFile();
        if (!pf.Profiles.Any(p => string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase)))
            return false;
        pf.ActiveProfileId = profileId;
        SaveProfilesFile(pf);
        return true;
    }

    /// <summary>Copy active profile slots into a new named profile and activate it. Returns display name or null.</summary>
    public static string? CreateProfileCopy(string name)
    {
        var pf = LoadProfilesFile();
        var active = pf.Profiles.FirstOrDefault(p =>
            string.Equals(p.Id, pf.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
            ?? pf.Profiles.FirstOrDefault();
        if (active == null) return null;

        var id = "p_" + Guid.NewGuid().ToString("N")[..8];
        var display = string.IsNullOrWhiteSpace(name) ? id : name.Trim();
        var copy = new ProfileDto
        {
            Id = id,
            Name = display,
            Comment = active.Comment,
            Slots = active.Slots.Select(s => new SlotDto
            {
                Role = s.Role,
                Count = s.Count,
                PreferAlsoRoles = s.PreferAlsoRoles?.ToList(),
                PreferAlsoBoost = s.PreferAlsoBoost,
                DeferHybridTo = s.DeferHybridTo?.ToList(),
                DeferHybridPenalty = s.DeferHybridPenalty
            }).ToList(),
            Formation = active.Formation?.Select(c => new FormationCellDto
            {
                Row = c.Row,
                Col = c.Col,
                IsActive = c.IsActive,
                Position = c.Position,
                Include = c.Include,
                IncludeSub = c.IncludeSub,
                SubPosition = c.SubPosition,
            }).ToList(),
            AutoBest = active.AutoBest == null ? null : new AutoBestConfigDto
            {
                Def = active.AutoBest.Def,
                Mid = active.AutoBest.Mid,
                Att = active.AutoBest.Att,
                Dmfs = active.AutoBest.Dmfs,
                DefWingers = active.AutoBest.DefWingers,
                MidWingers = active.AutoBest.MidWingers,
                AttWingers = active.AutoBest.AttWingers,
                UseAllSkills = active.AutoBest.UseAllSkills,
                AllowedRoles = active.AutoBest.AllowedRoles?.ToList() ?? new List<string>(),
                ForcedXiRoles = active.AutoBest.ForcedXiRoles?.ToList() ?? new List<string>(),
                FillRoles = active.AutoBest.FillRoles?.ToList() ?? new List<string>(),
                BenchRules = active.AutoBest.BenchRules?.Select(r => r.Copy()).ToList(),
                UsePositions = active.AutoBest.UsePositions,
                Positions = active.AutoBest.Positions?.Copy(),
            },
        };
        pf.Profiles.Add(copy);
        pf.ActiveProfileId = id;
        SaveProfilesFile(pf);
        return display;
    }

    /// <summary>Raw slot DTOs for a profile (includes count 0). Empty if missing.</summary>
    public static List<SlotDto> GetProfileSlotDtos(string profileId)
    {
        var pf = LoadProfilesFile();
        var p = pf.Profiles.FirstOrDefault(x =>
            string.Equals(x.Id, profileId, StringComparison.OrdinalIgnoreCase));
        if (p?.Slots == null) return new List<SlotDto>();
        return p.Slots.Select(s => new SlotDto
        {
            Role = s.Role,
            Count = s.Count,
            PreferAlsoRoles = s.PreferAlsoRoles?.ToList(),
            PreferAlsoBoost = s.PreferAlsoBoost,
            DeferHybridTo = s.DeferHybridTo?.ToList(),
            DeferHybridPenalty = s.DeferHybridPenalty
        }).ToList();
    }

    /// <summary>Replace slots for a profile and optionally rename it.</summary>
    public static bool SaveProfileSlots(string profileId, string? newName, List<SlotDto> slots, out string? error,
        List<FormationCellDto>? formation = null, AutoBestConfigDto? autoBest = null)
    {
        error = null;
        var pf = LoadProfilesFile();
        var p = pf.Profiles.FirstOrDefault(x =>
            string.Equals(x.Id, profileId, StringComparison.OrdinalIgnoreCase));
        if (p == null)
        {
            error = "Profile not found.";
            return false;
        }
        if (!string.IsNullOrWhiteSpace(newName))
            p.Name = newName.Trim();
        p.Slots = slots ?? new List<SlotDto>();
        if (formation != null)
            p.Formation = formation;
        if (autoBest != null)
            p.AutoBest = autoBest;
        pf.ActiveProfileId = p.Id;
        SaveProfilesFile(pf);
        return true;
    }

    public static AutoBestConfigDto? GetProfileAutoBest(string profileId)
    {
        var pf = LoadProfilesFile();
        var p = pf.Profiles.FirstOrDefault(x =>
            string.Equals(x.Id, profileId, StringComparison.OrdinalIgnoreCase));
        return p?.AutoBest;
    }

    public static bool SaveProfileAutoBest(string profileId, AutoBestConfigDto config, out string? error)
    {
        error = null;
        var pf = LoadProfilesFile();
        var p = pf.Profiles.FirstOrDefault(x =>
            string.Equals(x.Id, profileId, StringComparison.OrdinalIgnoreCase));
        if (p == null)
        {
            error = "Profile not found.";
            return false;
        }
        p.AutoBest = config;
        SaveProfilesFile(pf);
        return true;
    }

    public static List<FormationCellDto>? GetProfileFormation(string profileId)
    {
        var pf = LoadProfilesFile();
        var p = pf.Profiles.FirstOrDefault(x =>
            string.Equals(x.Id, profileId, StringComparison.OrdinalIgnoreCase));
        return p?.Formation;
    }

    /// <summary>Update formation layout without touching seat counts (Auto Best 11+12 must not be wiped by grid).</summary>
    public static bool SaveProfileFormationOnly(string profileId, List<FormationCellDto>? formation, out string? error)
    {
        error = null;
        var pf = LoadProfilesFile();
        var p = pf.Profiles.FirstOrDefault(x =>
            string.Equals(x.Id, profileId, StringComparison.OrdinalIgnoreCase));
        if (p == null)
        {
            error = "Profile not found.";
            return false;
        }
        if (formation != null)
            p.Formation = formation;
        SaveProfilesFile(pf);
        return true;
    }

    /// <summary>Ensure every shortlist methodology appears in the slot list (count 0 if absent).</summary>
    public static List<SlotDto> ExpandToAllMethodologies(IEnumerable<SlotDto>? existing)
    {
        var map = new Dictionary<string, SlotDto>(StringComparer.OrdinalIgnoreCase);
        if (existing != null)
        {
            foreach (var s in existing)
            {
                if (string.IsNullOrWhiteSpace(s.Role)) continue;
                map[s.Role.Trim()] = s;
            }
        }
        var list = new List<SlotDto>();
        foreach (var role in ProgressionEngine.AllMethodologies)
        {
            if (map.TryGetValue(role, out var s))
            {
                list.Add(s);
            }
            else
            {
                var dto = new SlotDto { Role = role, Count = 0 };
                if (DefaultPreferAlso.TryGetValue(role, out var pref))
                {
                    dto.PreferAlsoRoles = pref.Also.ToList();
                    dto.PreferAlsoBoost = pref.Boost;
                }
                if (DefaultDeferHybrid.TryGetValue(role, out var def))
                {
                    dto.DeferHybridTo = def.DeferTo.ToList();
                    dto.DeferHybridPenalty = def.Penalty;
                }
                list.Add(dto);
            }
        }
        return list;
    }

    public static bool DeleteActiveProfile(out string? error)
    {
        error = null;
        var pf = LoadProfilesFile();
        if (pf.Profiles.Count <= 1)
        {
            error = "Cannot delete the last First 23 profile.";
            return false;
        }
        var idx = pf.Profiles.FindIndex(p =>
            string.Equals(p.Id, pf.ActiveProfileId, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
        {
            error = "Active profile not found.";
            return false;
        }
        pf.Profiles.RemoveAt(idx);
        pf.ActiveProfileId = pf.Profiles[0].Id;
        SaveProfilesFile(pf);
        return true;
    }

    public static SlotSpec[] GetSlots()
    {
        var defaults = ProgressionEngine.First23Slots;
        try
        {
            var pf = LoadProfilesFile();
            var active = pf.Profiles.FirstOrDefault(p =>
                string.Equals(p.Id, pf.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
                ?? pf.Profiles.FirstOrDefault();
            if (active?.Slots == null || active.Slots.Count == 0)
                return ToSpecs(defaults);

            return ParseSlots(active.Slots, defaults);
        }
        catch
        {
            return ToSpecs(defaults);
        }
    }

    static SlotSpec[] ParseSlots(List<SlotDto> slotDtos, (string Role, int Count)[] defaults)
    {
        var known = new HashSet<string>(ProgressionEngine.AllMethodologies, StringComparer.OrdinalIgnoreCase);
        var list = new List<SlotSpec>();
        foreach (var s in slotDtos)
        {
            if (string.IsNullOrWhiteSpace(s.Role)) continue;
            var role = s.Role.Trim();
            if (!known.Contains(role)) continue;
            int count = Math.Clamp(s.Count, 0, 8);
            if (count == 0) continue;

            var also = (s.PreferAlsoRoles ?? new List<string>())
                .Where(r => !string.IsNullOrWhiteSpace(r) && known.Contains(r.Trim()))
                .Select(r => r.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            double boost = s.PreferAlsoBoost > 0 ? s.PreferAlsoBoost : 12;
            if (also.Length == 0 && DefaultPreferAlso.TryGetValue(role, out var prefDef))
            {
                also = prefDef.Also;
                if (s.PreferAlsoBoost <= 0) boost = prefDef.Boost;
            }

            var deferTo = (s.DeferHybridTo ?? new List<string>())
                .Where(r => !string.IsNullOrWhiteSpace(r) && known.Contains(r.Trim()))
                .Select(r => r.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            double deferPen = s.DeferHybridPenalty > 0 ? s.DeferHybridPenalty : 0;
            if (deferTo.Length == 0 && DefaultDeferHybrid.TryGetValue(role, out var defDef))
            {
                deferTo = defDef.DeferTo;
                if (s.DeferHybridPenalty <= 0) deferPen = defDef.Penalty;
            }

            list.Add(new SlotSpec(role, count, also, boost, deferTo, deferPen));
        }

        return list.Count == 0 ? ToSpecs(defaults) : list.ToArray();
    }

    public static Dictionary<string, int> GetRoleCounts()
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var pf = LoadProfilesFile();
            var active = pf.Profiles.FirstOrDefault(p =>
                string.Equals(p.Id, pf.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
                ?? pf.Profiles.FirstOrDefault();
            if (active?.Slots == null) return map;
            var known = new HashSet<string>(ProgressionEngine.AllMethodologies, StringComparer.OrdinalIgnoreCase);
            foreach (var s in active.Slots)
            {
                if (string.IsNullOrWhiteSpace(s.Role)) continue;
                var role = s.Role.Trim();
                if (!known.Contains(role)) continue;
                map[role] = Math.Clamp(s.Count, 0, 12);
            }
        }
        catch { }
        return map;
    }

    public static string GetStorePath() => ProfilesPath;

    static SlotSpec[] ToSpecs((string Role, int Count)[] defaults) =>
        defaults.Select(d =>
        {
            string[] also = Array.Empty<string>();
            double boost = 0;
            if (DefaultPreferAlso.TryGetValue(d.Role, out var pref))
            {
                also = pref.Also;
                boost = pref.Boost;
            }
            string[] defer = Array.Empty<string>();
            double pen = 0;
            if (DefaultDeferHybrid.TryGetValue(d.Role, out var def))
            {
                defer = def.DeferTo;
                pen = def.Penalty;
            }
            return new SlotSpec(d.Role, d.Count, also, boost, defer, pen);
        }).ToArray();
}
