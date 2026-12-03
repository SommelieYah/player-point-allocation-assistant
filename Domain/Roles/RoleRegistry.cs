using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Domain.Roles;

/// <summary>Where the effective definition of a role comes from.</summary>
public enum RoleOrigin
{
    /// <summary>Shipped built-in, unchanged.</summary>
    BuiltIn,
    /// <summary>Built-in name, replaced by a user override.</summary>
    Modified,
    /// <summary>User-created role (not a built-in name).</summary>
    Custom,
}

/// <summary>
/// Source of truth for methodology (role) definitions.
/// Built-ins come from the embedded Data/roles.builtin.json. User roles (overrides of built-ins,
/// plus custom roles) are merged on top via <see cref="SetUserRoles"/>: an override replaces the
/// built-in in place, custom roles are appended. Target rules (<see cref="SetTargetRules"/>, bulk
/// changes such as "acceleration 88 → 90 on Defence roles") are applied last, on the merged set, so
/// they survive changes to the built-ins. Lookups are by name (ordinal).
/// </summary>
public static class RoleRegistry
{
    public const string BuiltInResourceName = "eFootballProgressionPlanner.Data.roles.builtin.json";

    /// <summary>Prefix of temporary editor preview keys (never shown in role lists).</summary>
    public const string PreviewPrefix = "\u0001preview:";

    static readonly object Gate = new();
    static IReadOnlyList<RoleDefinition>? _builtIns;
    static volatile Store? _current;
    static readonly ConcurrentDictionary<string, RoleDefinition> Previews = new(StringComparer.Ordinal);

    /// <summary>Raised after the effective role set changes (user roles saved/loaded). Not on the UI thread necessarily.</summary>
    public static event EventHandler? Changed;

    static Store Current
    {
        get
        {
            var s = _current;
            if (s != null) return s;
            lock (Gate)
            {
                _current ??= new Store(BuiltIns, Array.Empty<RoleDefinition>(), Array.Empty<TargetRule>());
                return _current;
            }
        }
    }

    /// <summary>Shipped built-in roles (never modified by user data).</summary>
    public static IReadOnlyList<RoleDefinition> BuiltIns
    {
        get
        {
            if (_builtIns != null) return _builtIns;
            lock (Gate)
            {
                _builtIns ??= Parse(ReadBuiltInJson(), "built-in roles");
                return _builtIns;
            }
        }
    }

    /// <summary>User overrides + custom roles currently applied.</summary>
    public static IReadOnlyList<RoleDefinition> UserRoles => Current.User;

    /// <summary>Target rules currently applied (in order).</summary>
    public static IReadOnlyList<TargetRule> Rules => Current.Rules;

    /// <summary>
    /// A role as defined before target rules (built-in or user override). The role editor edits this,
    /// so saving a role never freezes a rule's values into the user's copy.
    /// </summary>
    public static RoleDefinition? GetWithoutRules(string? name) =>
        name != null && Current.Unruled.TryGetValue(name, out var d) ? d : null;

    /// <summary>The targets the current rules change on <paramref name="name"/> (empty when none).</summary>
    public static IReadOnlyList<TargetChange> RuleChangesFor(string? name) =>
        name != null && Current.Changes.TryGetValue(name, out var c) ? c : Array.Empty<TargetChange>();

    /// <summary><paramref name="draft"/> with the current target rules applied (for editor previews).</summary>
    public static RoleDefinition ApplyRules(RoleDefinition draft) => TargetRules.Apply(draft, Current.Rules);

    /// <summary>Effective roles in display order (built-ins with overrides applied, then custom roles).</summary>
    public static IReadOnlyList<RoleDefinition> All => Current.List;

    public static bool TryGet(string? name, out RoleDefinition definition)
    {
        if (name != null)
        {
            if (name.StartsWith(PreviewPrefix, StringComparison.Ordinal))
            {
                if (Previews.TryGetValue(name, out var p))
                {
                    definition = p;
                    return true;
                }
            }
            else if (Current.ByName.TryGetValue(name, out var d))
            {
                definition = d;
                return true;
            }
        }
        definition = null!;
        return false;
    }

    public static RoleDefinition? Get(string? name) => TryGet(name, out var d) ? d : null;

    public static bool Exists(string? name) => name != null
        && !name.StartsWith(PreviewPrefix, StringComparison.Ordinal)
        && Current.ByName.ContainsKey(name);

    /// <summary>All role names in display order (cached; do not mutate).</summary>
    public static string[] AllNames => Current.AllNames;

    /// <summary>Role names included in "Build all shortlists" (cached; do not mutate).</summary>
    public static string[] ShortlistNames => Current.ShortlistNames;

    public static bool IsBuiltInName(string? name) =>
        name != null && BuiltIns.Any(b => string.Equals(b.Name, name, StringComparison.Ordinal));

    public static RoleDefinition? GetBuiltIn(string? name) =>
        name == null ? null : BuiltIns.FirstOrDefault(b => string.Equals(b.Name, name, StringComparison.Ordinal));

    public static RoleOrigin OriginOf(string name)
    {
        bool user = Current.User.Any(u => string.Equals(u.Name, name, StringComparison.Ordinal));
        if (!user) return RoleOrigin.BuiltIn;
        return IsBuiltInName(name) ? RoleOrigin.Modified : RoleOrigin.Custom;
    }

    // ---------- Squad helpers (for First 23 / auto-best; replace "+ '-Sub'" name tricks) ----------

    /// <summary>Sub variant whose <see cref="RoleDefinition.SubOf"/> is <paramref name="starter"/>, if any.</summary>
    public static RoleDefinition? SubVariantOf(string starter) =>
        Current.List.FirstOrDefault(r => r.IsSub && string.Equals(r.SubOf, starter, StringComparison.Ordinal));

    /// <summary>Starter role a sub belongs to (its <see cref="RoleDefinition.SubOf"/>), if any.</summary>
    public static RoleDefinition? StarterOf(string sub) =>
        Get(sub) is { IsSub: true, SubOf: { Length: > 0 } s } ? Get(s) : null;

    // ---------- Changing the user layer ----------

    /// <summary>
    /// Replace the user layer (overrides + custom roles). Validates the merged set; throws
    /// <see cref="InvalidDataException"/> and leaves the current set unchanged when invalid.
    /// </summary>
    public static void SetUserRoles(IEnumerable<RoleDefinition> userRoles)
    {
        var list = userRoles.ToList();
        var store = new Store(BuiltIns, list, Current.Rules);
        var errors = Validate(store.List);
        if (errors.Count > 0)
            throw new InvalidDataException("user roles: " + string.Join("; ", errors));
        lock (Gate) _current = store;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Drop all user roles (built-ins only).</summary>
    public static void ClearUserRoles() => SetUserRoles(Array.Empty<RoleDefinition>());

    /// <summary>
    /// Replace the target rules. Invalid rules throw <see cref="InvalidDataException"/> and leave the
    /// current set unchanged; so does a rule set that would make a role invalid.
    /// </summary>
    public static void SetTargetRules(IEnumerable<TargetRule> rules)
    {
        var list = rules.ToList();
        var errors = list.SelectMany((r, i) => r.Validate().Select(e => $"rule {i + 1}: {e}")).ToList();
        if (errors.Count > 0)
            throw new InvalidDataException("target rules: " + string.Join("; ", errors));
        var store = new Store(BuiltIns, Current.User, list);
        errors = Validate(store.List);
        if (errors.Count > 0)
            throw new InvalidDataException("target rules: " + string.Join("; ", errors));
        lock (Gate) _current = store;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Drop all target rules.</summary>
    public static void ClearTargetRules() => SetTargetRules(Array.Empty<TargetRule>());

    /// <summary>Tell listeners that something roles depend on changed (e.g. body profiles).</summary>
    public static void RaiseChanged() => Changed?.Invoke(null, EventArgs.Empty);

    // ---------- Editor preview ----------

    /// <summary>
    /// Register a draft role under a private key for preview allocation/scoring. Pass the key as the
    /// methodology to engine calls; it never appears in role lists. Call <see cref="RemovePreview"/> when done.
    /// </summary>
    public static string RegisterPreview(RoleDefinition draft)
    {
        var key = PreviewPrefix + Guid.NewGuid().ToString("N");
        Previews[key] = draft;
        return key;
    }

    public static void RemovePreview(string key) => Previews.TryRemove(key, out _);

    // ---------- Parse / serialize / validate ----------

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    sealed class RoleFile
    {
        public int Version { get; init; } = 2;
        public List<RoleDefinition> Roles { get; init; } = new();
    }

    /// <summary>Parse and validate a roles JSON document. Throws <see cref="InvalidDataException"/> on bad data.</summary>
    public static IReadOnlyList<RoleDefinition> Parse(string json, string sourceLabel, bool allowEmpty = false)
    {
        RoleFile? file;
        try
        {
            file = JsonSerializer.Deserialize<RoleFile>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{sourceLabel}: invalid JSON — {ex.Message}", ex);
        }
        if (file?.Roles == null || (!allowEmpty && file.Roles.Count == 0))
            throw new InvalidDataException($"{sourceLabel}: no roles defined.");

        var errors = new List<string>();
        foreach (var r in file.Roles)
            errors.AddRange(ValidateRole(r));
        if (errors.Count > 0)
            throw new InvalidDataException($"{sourceLabel}: " + string.Join("; ", errors));
        return file.Roles;
    }

    /// <summary>Serialize a role list in the same format as Data/roles.builtin.json.</summary>
    public static string Serialize(IEnumerable<RoleDefinition> roles) =>
        JsonSerializer.Serialize(new RoleFile { Version = 2, Roles = roles.ToList() }, JsonOptions) + "\n";

    /// <summary>Positions that map to CSV affinity columns.</summary>
    public static readonly string[] KnownPositions =
        { "GK", "CB", "LB", "RB", "DMF", "CMF", "LMF", "RMF", "AMF", "LWF", "RWF", "SS", "CF" };

    /// <summary>Names used by the UI for views/nav, so roles cannot use them.</summary>
    static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase) { "All", "Shortlist", "First 23", "First23" };

    static readonly Regex NamePattern = new(@"^[A-Za-z0-9][A-Za-z0-9 _\-+.]{0,23}$", RegexOptions.CultureInvariant);

    /// <summary>Validation errors for one role in isolation (empty when valid).</summary>
    public static List<string> ValidateRole(RoleDefinition r)
    {
        var errors = new List<string>();
        var known = new HashSet<string>(ProgressionEngine.Categories.Values.SelectMany(a => a), StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(r.Name))
        {
            errors.Add("role with empty Name");
            return errors;
        }
        if (!NamePattern.IsMatch(r.Name))
            errors.Add($"{r.Name}: name must be 1–24 characters of letters, digits, space, - _ + . and start with a letter or digit");
        if (ReservedNames.Contains(r.Name))
            errors.Add($"{r.Name}: name is reserved by the app");
        if (string.IsNullOrWhiteSpace(r.Position))
            errors.Add($"{r.Name}: empty Position");
        else if (!KnownPositions.Contains(r.Position))
            errors.Add($"{r.Name}: unknown Position '{r.Position}' (use one of {string.Join(", ", KnownPositions)})");

        foreach (var band in new[] { "S", "A", "B" })
        {
            var floors = r.Floors.ForBand(band)!;
            foreach (var (attr, floor) in floors)
            {
                if (!known.Contains(attr))
                    errors.Add($"{r.Name}: unknown attribute '{attr}' in band {band}");
                if (floor < 1 || floor > 99)
                    errors.Add($"{r.Name}: {attr} floor {floor} outside 1–99");
                if (string.Equals(attr, "stamina", StringComparison.Ordinal))
                    errors.Add($"{r.Name}: stamina cannot be a floor");
            }
        }
        foreach (var sink in r.ResidualSinks)
        {
            if (!known.Contains(sink))
                errors.Add($"{r.Name}: unknown residual sink '{sink}'");
        }
        foreach (var rated in r.RatedStats)
        {
            if (!known.Contains(rated))
                errors.Add($"{r.Name}: unknown scored-not-trained attribute '{rated}'");
            if (string.Equals(rated, "stamina", StringComparison.Ordinal))
                errors.Add($"{r.Name}: stamina cannot be scored");
        }
        foreach (var rule in r.SkillRules)
        {
            if (!SkillRuleCatalog.IsKnown(rule) && !SkillRuleCatalog.Retired.Contains(rule))
                errors.Add($"{r.Name}: unknown skill rule '{rule}'");
        }
        if (!string.IsNullOrEmpty(r.SubOf) && !r.IsSub)
            errors.Add($"{r.Name}: SubOf is set but IsSub is false");
        return errors;
    }

    /// <summary>Validation errors for a complete role set (per-role rules + names unique + SubOf targets exist).</summary>
    public static List<string> Validate(IEnumerable<RoleDefinition> roles)
    {
        var list = roles.ToList();
        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in list)
        {
            errors.AddRange(ValidateRole(r));
            if (!string.IsNullOrWhiteSpace(r.Name) && !seen.Add(r.Name))
                errors.Add($"{r.Name}: duplicate name");
        }
        var names = new HashSet<string>(list.Select(r => r.Name), StringComparer.Ordinal);
        foreach (var r in list)
        {
            if (!string.IsNullOrEmpty(r.SubOf) && !names.Contains(r.SubOf))
                errors.Add($"{r.Name}: SubOf '{r.SubOf}' is not a role");
        }
        return errors;
    }

    static string ReadBuiltInJson()
    {
        var asm = typeof(RoleRegistry).Assembly;
        using var stream = asm.GetManifestResourceStream(BuiltInResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{BuiltInResourceName}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    sealed class Store
    {
        public readonly IReadOnlyList<RoleDefinition> List;
        public readonly IReadOnlyList<RoleDefinition> User;
        public readonly IReadOnlyList<TargetRule> Rules;
        public readonly Dictionary<string, RoleDefinition> ByName;
        public readonly Dictionary<string, RoleDefinition> Unruled;
        public readonly Dictionary<string, List<TargetChange>> Changes;
        public readonly string[] AllNames;
        public readonly string[] ShortlistNames;

        public Store(IReadOnlyList<RoleDefinition> builtIns, IReadOnlyList<RoleDefinition> user, IReadOnlyList<TargetRule> rules)
        {
            User = user;
            Rules = rules;
            var userByName = new Dictionary<string, RoleDefinition>(StringComparer.Ordinal);
            foreach (var u in user) userByName[u.Name] = u;
            var builtInNames = new HashSet<string>(builtIns.Select(b => b.Name), StringComparer.Ordinal);

            var merged = new List<RoleDefinition>(builtIns.Count + user.Count);
            foreach (var b in builtIns)
                merged.Add(userByName.TryGetValue(b.Name, out var o) ? o : b);
            foreach (var u in user)
                if (!builtInNames.Contains(u.Name)) merged.Add(u);

            Unruled = new Dictionary<string, RoleDefinition>(StringComparer.Ordinal);
            foreach (var r in merged) Unruled[r.Name] = r;
            Changes = new Dictionary<string, List<TargetChange>>(StringComparer.Ordinal);
            if (rules.Count > 0)
            {
                for (int i = 0; i < merged.Count; i++)
                {
                    var changes = new List<TargetChange>();
                    merged[i] = TargetRules.Apply(merged[i], rules, changes);
                    if (changes.Count > 0) Changes[merged[i].Name] = changes;
                }
            }

            List = merged;
            ByName = new Dictionary<string, RoleDefinition>(StringComparer.Ordinal);
            foreach (var r in merged) ByName[r.Name] = r;
            AllNames = merged.Select(r => r.Name).ToArray();
            ShortlistNames = merged.Where(r => r.InShortlist).Select(r => r.Name).ToArray();
        }
    }
}
