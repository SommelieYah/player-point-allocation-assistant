using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Domain.Roles;

/// <summary>
/// A plain-language ability ("Reads the play") that a position can be asked to be good at. It trains one
/// attribute; <see cref="Skills"/> are the related skills the planner can look for.
/// </summary>
public sealed class Ability
{
    public string Id { get; init; } = "";
    public string Label { get; init; } = "";
    /// <summary>Attribute key the ability trains (e.g. "def_awareness").</summary>
    public string Attribute { get; init; } = "";
    /// <summary>Squad lines that offer the ability (GK / DEF / MID / ATT).</summary>
    public string[] Lines { get; init; } = Array.Empty<string>();
    public string[] Skills { get; init; } = Array.Empty<string>();
}

/// <summary>Name for a target value: the highest level whose <see cref="Min"/> the value reaches.</summary>
public sealed class AbilityLevel
{
    public string Name { get; init; } = "";
    public int Min { get; init; }
}

/// <summary>The abilities and level names from the embedded Data/abilities.builtin.json.</summary>
public static class AbilityCatalog
{
    public const string ResourceName = "eFootballProgressionPlanner.Data.abilities.builtin.json";

    public sealed class AbilityFile
    {
        public int Version { get; init; } = 1;
        public List<AbilityLevel> Levels { get; init; } = new();
        public List<Ability> Abilities { get; init; } = new();
    }

    static AbilityFile? _file;
    static AbilityFile File => _file ??= Parse(ReadEmbedded(ResourceName));

    public static IReadOnlyList<Ability> All => File.Abilities;
    public static IReadOnlyList<AbilityLevel> Levels => File.Levels;

    public static Ability? Get(string? id) =>
        id == null ? null : File.Abilities.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.Ordinal));

    public static Ability? ForAttribute(string attribute) =>
        File.Abilities.FirstOrDefault(a => string.Equals(a.Attribute, attribute, StringComparison.Ordinal));

    /// <summary>Level name for a target value, e.g. 95 → "Elite", 89 → "Strong".</summary>
    public static string LevelName(int value) =>
        File.Levels.Where(l => value >= l.Min).OrderByDescending(l => l.Min).FirstOrDefault()?.Name ?? "";

    /// <summary>Parse and validate an abilities document. Throws <see cref="InvalidDataException"/> on bad data.</summary>
    public static AbilityFile Parse(string json)
    {
        AbilityFile? file;
        try { file = JsonSerializer.Deserialize<AbilityFile>(json, RoleRegistry.JsonOptions); }
        catch (JsonException ex) { throw new InvalidDataException($"abilities: invalid JSON — {ex.Message}", ex); }
        if (file == null || file.Abilities.Count == 0) throw new InvalidDataException("abilities: none defined.");

        var known = new HashSet<string>(ProgressionEngine.Categories.Values.SelectMany(a => a), StringComparer.Ordinal);
        var lines = new[] { "GK", "DEF", "MID", "ATT" };
        var errors = new List<string>();
        foreach (var g in file.Abilities.GroupBy(a => a.Id).Where(g => g.Count() > 1))
            errors.Add($"ability id '{g.Key}' is used more than once");
        foreach (var a in file.Abilities)
        {
            if (string.IsNullOrWhiteSpace(a.Id) || string.IsNullOrWhiteSpace(a.Label))
                errors.Add($"ability '{a.Id}' needs an Id and a Label");
            if (!known.Contains(a.Attribute) || a.Attribute == "stamina")
                errors.Add($"ability '{a.Id}': '{a.Attribute}' is not a trainable target attribute");
            if (a.Lines.Length == 0 || a.Lines.Any(l => !lines.Contains(l)))
                errors.Add($"ability '{a.Id}': Lines must be some of GK, DEF, MID, ATT");
        }
        if (file.Levels.Count == 0 || file.Levels.Min(l => l.Min) > 1)
            errors.Add("levels must cover every value from 1 up");
        if (errors.Count > 0) throw new InvalidDataException("abilities: " + string.Join("; ", errors));
        return file;
    }

    internal static string ReadEmbedded(string resource)
    {
        var asm = typeof(AbilityCatalog).Assembly;
        using var s = asm.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException($"embedded resource '{resource}' not found");
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }
}

/// <summary>One pick in a rank: an ability and its target value (in-match).</summary>
public sealed class AbilityPick
{
    public string Ability { get; init; } = "";
    public int Value { get; init; }
}

/// <summary>Body settings of a build: the Fit bonus profile and the target allowance (cut) profile.</summary>
public sealed class BodySetup
{
    public string Bonus { get; init; } = BodyProfileRegistry.NoneName;
    public string Allowance { get; init; } = BodyProfileRegistry.NoneName;
}

/// <summary>
/// The bench (sub) version of a build. By default it matches the starter; <see cref="Changes"/> set new
/// values on picks the starter already has, <see cref="Ranks"/> replaces the picks entirely, and
/// <see cref="PreferSuperSub"/> puts Super-Sub first in the skills and keeps four.
/// </summary>
public sealed class BenchSetup
{
    public string Preset { get; init; } = "";
    public bool PreferSuperSub { get; init; }
    public Dictionary<string, int>? Changes { get; init; }
    public List<List<AbilityPick>>? Ranks { get; init; }
    /// <summary>The sub's skills when they differ from the starter's in a way <see cref="PreferSuperSub"/> doesn't cover.</summary>
    public string[]? Skills { get; init; }
}

/// <summary>
/// One build of a position: ranked picks (1st, 2nd, 3rd → S, A, B targets), the skills it looks for,
/// body settings and scoring preferences. <see cref="Preset"/> names the role whose engine settings
/// (band weights, spare-point sinks, skill rules, core skills) the build uses.
/// </summary>
public sealed class PositionBuild
{
    public string Name { get; init; } = "";
    public string Preset { get; init; } = "";
    public List<List<AbilityPick>> Ranks { get; init; } = new();
    public string[] Skills { get; init; } = Array.Empty<string>();
    public BodySetup Body { get; init; } = new();
    public string[] PreferredPlaystyles { get; init; } = Array.Empty<string>();
    /// <summary>Abilities scored but never trained (the role's RatedStats).</summary>
    public string[] AlsoRated { get; init; } = Array.Empty<string>();
    public bool RateWeakFootPass { get; init; }
    public bool RateWeakFootTouch { get; init; }
    public bool PreferInvertedFoot { get; init; }
    public BenchSetup Bench { get; init; } = new();
}

/// <summary>A position (GK, CB, LB …) and its builds. <see cref="SameAs"/> copies another position's builds.</summary>
public sealed class PositionSetup
{
    public string Position { get; init; } = "";
    /// <summary>Left-hand position whose builds this one copies (the "same both sides" tick), or null.</summary>
    public string? SameAs { get; init; }
    public List<PositionBuild> Builds { get; init; } = new();
}

/// <summary>A role generated from a position build: the starter and its bench version.</summary>
public sealed record GeneratedBuild(string Position, int BuildIndex, string BuildName, RoleDefinition Starter, RoleDefinition Sub);

/// <summary>
/// The Positions setup from the embedded Data/positions.builtin.json: what each position should be good
/// at, in plain-language abilities. <see cref="Generate"/> turns each build into a starter and sub role.
/// The built-in builds echo today's built-in roles exactly (PositionSetupTests); the engine still reads
/// Data/roles.builtin.json. See Docs/DEVELOPERS.md → Positions.
/// </summary>
public static class PositionSetups
{
    public const string ResourceName = "eFootballProgressionPlanner.Data.positions.builtin.json";
    public const int MaxRanks = 3;
    public const int MaxBuilds = 3;
    public const int MaxSkills = 4;

    /// <summary>Right-hand positions and the left-hand position they can copy.</summary>
    public static readonly IReadOnlyDictionary<string, string> MirrorOf = new Dictionary<string, string>
    {
        ["RB"] = "LB", ["RMF"] = "LMF", ["RWF"] = "LWF",
    };

    sealed class PositionFile
    {
        public int Version { get; init; } = 1;
        public List<PositionSetup> Positions { get; init; } = new();
    }

    static IReadOnlyList<PositionSetup>? _builtIns;

    public static IReadOnlyList<PositionSetup> BuiltIns =>
        _builtIns ??= Parse(AbilityCatalog.ReadEmbedded(ResourceName), RoleRegistry.GetBuiltIn);

    /// <summary>Parse and validate a positions document against <paramref name="preset"/> lookups.</summary>
    public static IReadOnlyList<PositionSetup> Parse(string json, Func<string, RoleDefinition?> preset)
    {
        PositionFile? file;
        try { file = JsonSerializer.Deserialize<PositionFile>(json, RoleRegistry.JsonOptions); }
        catch (JsonException ex) { throw new InvalidDataException($"positions: invalid JSON — {ex.Message}", ex); }
        if (file == null || file.Positions.Count == 0) throw new InvalidDataException("positions: none defined.");
        var errors = Validate(file.Positions, preset);
        if (errors.Count > 0) throw new InvalidDataException("positions: " + string.Join("; ", errors));
        return file.Positions;
    }

    /// <summary>Plain-English problems with a positions setup (empty when valid).</summary>
    public static List<string> Validate(IReadOnlyList<PositionSetup> positions, Func<string, RoleDefinition?> preset)
    {
        var errors = new List<string>();
        foreach (var g in positions.GroupBy(p => p.Position).Where(g => g.Count() > 1))
            errors.Add($"{g.Key} is set up more than once");

        foreach (var p in positions)
        {
            if (!RoleRegistry.KnownPositions.Contains(p.Position))
            {
                errors.Add($"'{p.Position}' is not a position");
                continue;
            }
            string line = RoleDefinition.LineOf(p.Position);
            if (p.Builds.Count == 0 || p.Builds.Count > MaxBuilds)
                errors.Add($"{p.Position}: needs 1 to {MaxBuilds} builds");

            PositionSetup? source = null;
            if (p.SameAs != null)
            {
                if (!MirrorOf.TryGetValue(p.Position, out var left) || left != p.SameAs)
                    errors.Add($"{p.Position}: can only copy {(MirrorOf.TryGetValue(p.Position, out var l) ? l : "nothing")}");
                source = positions.FirstOrDefault(x => x.Position == p.SameAs && x.SameAs == null);
                if (source == null)
                    errors.Add($"{p.Position}: copies {p.SameAs}, which isn't set up with its own builds");
                else if (source.Builds.Count != p.Builds.Count)
                    errors.Add($"{p.Position}: copies {p.SameAs}, so it needs the same number of builds ({source.Builds.Count})");
            }

            for (int i = 0; i < p.Builds.Count; i++)
            {
                var b = p.Builds[i];
                string where = $"{p.Position} build {i + 1}";
                var starter = preset(b.Preset);
                if (starter == null) errors.Add($"{where}: preset '{b.Preset}' doesn't exist");
                else if (starter.IsSub || starter.Position != p.Position)
                    errors.Add($"{where}: preset '{b.Preset}' isn't a {p.Position} starter role");
                var sub = preset(b.Bench.Preset);
                if (sub == null) errors.Add($"{where}: bench preset '{b.Bench.Preset}' doesn't exist");
                else if (!sub.IsSub || sub.SubOf != b.Preset)
                    errors.Add($"{where}: bench preset '{b.Bench.Preset}' isn't the sub of '{b.Preset}'");

                // A copied build takes its picks from the source build; its own picks must be empty.
                var content = source != null && i < source.Builds.Count ? source.Builds[i] : b;
                if (source != null && b.Ranks.Count > 0)
                    errors.Add($"{where}: copies {p.SameAs}, so it can't have its own picks");
                if (source == null)
                    errors.AddRange(CheckRanks(where, b.Ranks, line));
                if (b.Bench.Ranks != null)
                    errors.AddRange(CheckRanks(where + " bench", b.Bench.Ranks, line));
                if (b.Bench.Changes != null && source == null)
                {
                    var picked = b.Ranks.SelectMany(r => r).Select(x => x.Ability).ToHashSet(StringComparer.Ordinal);
                    foreach (var (ability, value) in b.Bench.Changes)
                    {
                        if (!picked.Contains(ability))
                            errors.Add($"{where} bench: '{ability}' isn't one of the starter's picks");
                        if (value < 1 || value > 99)
                            errors.Add($"{where} bench: {ability} {value} is outside 1–99");
                    }
                }
                if (!BodyProfileRegistry.FitNames.Contains(content.Body.Bonus, StringComparer.OrdinalIgnoreCase))
                    errors.Add($"{where}: body bonus '{content.Body.Bonus}' isn't a body profile");
                if (!BodyProfileRegistry.CutNames.Contains(content.Body.Allowance, StringComparer.OrdinalIgnoreCase))
                    errors.Add($"{where}: body allowance '{content.Body.Allowance}' isn't a body profile");
                if (content.Skills.Length > MaxSkills)
                    errors.Add($"{where}: at most {MaxSkills} skills");
                foreach (var a in content.AlsoRated.Where(a => AbilityCatalog.Get(a) == null))
                    errors.Add($"{where}: unknown ability '{a}' in AlsoRated");
            }
        }
        return errors;
    }

    static IEnumerable<string> CheckRanks(string where, List<List<AbilityPick>> ranks, string line)
    {
        if (ranks.Count == 0 || ranks.Count > MaxRanks)
            yield return $"{where}: needs 1 to {MaxRanks} ranks";
        if (ranks.Count > 0 && ranks[0].Count == 0)
            yield return $"{where}: the 1st rank needs at least one pick";
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pick in ranks.SelectMany(r => r))
        {
            var a = AbilityCatalog.Get(pick.Ability);
            if (a == null) { yield return $"{where}: unknown ability '{pick.Ability}'"; continue; }
            if (!a.Lines.Contains(line)) yield return $"{where}: '{a.Label}' isn't offered for {line}";
            if (!seen.Add(a.Attribute)) yield return $"{where}: '{a.Label}' is picked more than once";
            if (pick.Value < 1 || pick.Value > 99) yield return $"{where}: {a.Label} {pick.Value} is outside 1–99";
        }
    }

    /// <summary>
    /// Starter and sub roles for every build. A copied position (<see cref="PositionSetup.SameAs"/>) uses the
    /// source position's picks, skills, body and preferences with its own presets.
    /// </summary>
    public static IReadOnlyList<GeneratedBuild> Generate(IReadOnlyList<PositionSetup> positions, Func<string, RoleDefinition?> preset)
    {
        var list = new List<GeneratedBuild>();
        foreach (var p in positions)
        {
            var source = p.SameAs == null ? null : positions.First(x => x.Position == p.SameAs);
            for (int i = 0; i < p.Builds.Count; i++)
            {
                var own = p.Builds[i];
                var content = source?.Builds[i] ?? own;
                var sp = preset(own.Preset)!;
                var bp = preset(own.Bench.Preset)!;
                var (starter, sub) = BuildRoles(content, sp, bp, sp.Name, bp.Name);
                list.Add(new GeneratedBuild(p.Position, i, content.Name, starter, sub));
            }
        }
        return list;
    }

    /// <summary>
    /// The starter and sub roles for one build: <paramref name="starterPreset"/> and <paramref name="subPreset"/>
    /// supply the engine settings, the build supplies targets, skills, body and preferences, and the roles are
    /// named <paramref name="starterName"/> and <paramref name="subName"/> (the sub's SubOf is the starter).
    /// </summary>
    public static (RoleDefinition Starter, RoleDefinition Sub) BuildRoles(
        PositionBuild content, RoleDefinition starterPreset, RoleDefinition subPreset, string starterName, string subName)
    {
        var starter = Make(starterPreset, starterName, null, Floors(content.Ranks), content.Skills, content);
        var bench = content.Bench;
        RoleBands subFloors = bench.Ranks != null ? Floors(bench.Ranks) : Floors(content.Ranks, bench.Changes);
        var subSkills = bench.Skills
            ?? (bench.PreferSuperSub
                ? new[] { "Super-Sub" }.Concat(content.Skills.Where(s => s != "Super-Sub").Take(MaxSkills - 1)).ToArray()
                : content.Skills);
        var sub = Make(subPreset, subName, starterName, subFloors, subSkills, content);
        return (starter, sub);
    }

    /// <summary>
    /// Read a starter role and its sub back as a build (the reverse of <see cref="BuildRoles"/>). Targets become
    /// picks in the same order; a sub with the same targets in the same places becomes "same as starter" plus
    /// changes, otherwise it gets its own picks. <paramref name="exact"/> is false when generating the build
    /// again wouldn't give back exactly these two roles (e.g. a sub with its own body profile): saving from the
    /// Positions screen would then replace what it can't show.
    /// </summary>
    public static PositionBuild FromRoles(RoleDefinition starter, RoleDefinition sub, string name, out bool exact)
    {
        List<List<AbilityPick>> Ranks(RoleBands f) => new[] { f.S, f.A, f.B }
            .Select(band => band
                .Where(kv => AbilityCatalog.ForAttribute(kv.Key) != null)
                .Select(kv => new AbilityPick { Ability = AbilityCatalog.ForAttribute(kv.Key)!.Id, Value = kv.Value })
                .ToList())
            .ToList();

        var ranks = Ranks(starter.Floors);
        bool sameShape = new[] { "S", "A", "B" }.All(b =>
            starter.Floors.ForBand(b)!.Keys.SequenceEqual(sub.Floors.ForBand(b)!.Keys));
        Dictionary<string, int>? changes = null;
        List<List<AbilityPick>>? benchRanks = null;
        if (sameShape)
        {
            var ch = new[] { "S", "A", "B" }
                .SelectMany(b => sub.Floors.ForBand(b)!.Where(kv => starter.Floors.ForBand(b)![kv.Key] != kv.Value))
                .Where(kv => AbilityCatalog.ForAttribute(kv.Key) != null)
                .ToDictionary(kv => AbilityCatalog.ForAttribute(kv.Key)!.Id, kv => kv.Value);
            if (ch.Count > 0) changes = ch;
        }
        else benchRanks = Ranks(sub.Floors);

        var superSub = new[] { "Super-Sub" }
            .Concat(starter.RequiredSkills.Where(s => s != "Super-Sub").Take(MaxSkills - 1)).ToArray();
        bool preferSuperSub = sub.RequiredSkills.SequenceEqual(superSub) && !starter.RequiredSkills.SequenceEqual(superSub);
        string[]? benchSkills = preferSuperSub || sub.RequiredSkills.SequenceEqual(starter.RequiredSkills)
            ? null
            : (string[])sub.RequiredSkills.Clone();

        var build = new PositionBuild
        {
            Name = name,
            Preset = starter.Name,
            Ranks = ranks,
            Skills = (string[])starter.RequiredSkills.Clone(),
            Body = new BodySetup { Bonus = starter.BodyFitProfile, Allowance = starter.BodyCutProfile },
            PreferredPlaystyles = (string[])starter.PreferredPlaystyles.Clone(),
            AlsoRated = starter.RatedStats.Select(a => AbilityCatalog.ForAttribute(a)?.Id).OfType<string>().ToArray(),
            RateWeakFootPass = starter.ScoreWeakFootPass,
            RateWeakFootTouch = starter.ScoreWeakFootTouch,
            PreferInvertedFoot = starter.PreferInvertedFoot,
            Bench = new BenchSetup
            {
                Preset = sub.Name,
                PreferSuperSub = preferSuperSub,
                Changes = changes,
                Ranks = benchRanks,
                Skills = benchSkills,
            },
        };
        var (s2, b2) = BuildRoles(build, starter, sub, starter.Name, sub.Name);
        exact = RoleRegistry.Serialize(new[] { s2, b2 }) == RoleRegistry.Serialize(new[] { starter, sub });
        return build;
    }

    /// <summary>Generated roles for the built-in positions.</summary>
    public static IReadOnlyList<GeneratedBuild> GenerateBuiltIns() => Generate(BuiltIns, RoleRegistry.GetBuiltIn);

    /// <summary>Skills a build looks for that aren't related to any of its picked abilities ("Also wants").</summary>
    public static string[] AlsoWants(PositionBuild build)
    {
        var related = build.Ranks.SelectMany(r => r)
            .SelectMany(p => AbilityCatalog.Get(p.Ability)?.Skills ?? Array.Empty<string>())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return build.Skills.Where(s => !related.Contains(s)).ToArray();
    }

    static RoleBands Floors(List<List<AbilityPick>> ranks, Dictionary<string, int>? changes = null)
    {
        Dictionary<string, int> Band(int i)
        {
            var d = new Dictionary<string, int>();
            if (i >= ranks.Count) return d;
            foreach (var pick in ranks[i])
            {
                int v = changes != null && changes.TryGetValue(pick.Ability, out var c) ? c : pick.Value;
                d[AbilityCatalog.Get(pick.Ability)!.Attribute] = v;
            }
            return d;
        }
        return new RoleBands { S = Band(0), A = Band(1), B = Band(2) };
    }

    /// <summary>The preset role with the build's targets, skills, body and preferences.</summary>
    static RoleDefinition Make(RoleDefinition p, string name, string? subOf, RoleBands floors, string[] skills, PositionBuild b) => new()
    {
        Name = name,
        Summary = p.Summary,
        Notes = p.Notes,
        Position = p.Position,
        Family = p.Family,
        IsSub = p.IsSub,
        SubOf = p.IsSub ? subOf : p.SubOf,
        InShortlist = p.InShortlist,
        RequiresDualCbDmfAffinity = p.RequiresDualCbDmfAffinity,
        AlsoPlaysAt = p.AlsoPlaysAt,
        Floors = floors,
        RequiredSkills = (string[])skills.Clone(),
        SkillRules = (string[])p.SkillRules.Clone(),
        BodyCutProfile = b.Body.Allowance,
        BodyFitProfile = b.Body.Bonus,
        CoreSkills = (string[])p.CoreSkills.Clone(),
        WarnWithoutSlideTackle = p.WarnWithoutSlideTackle,
        PreferredPlaystyles = (string[])b.PreferredPlaystyles.Clone(),
        PreferInvertedFoot = b.PreferInvertedFoot,
        ScoreWeakFootTouch = b.RateWeakFootTouch,
        ScoreWeakFootPass = b.RateWeakFootPass,
        ResidualSinks = (string[])p.ResidualSinks.Clone(),
        RatedStats = b.AlsoRated.Select(a => AbilityCatalog.Get(a)!.Attribute).ToArray(),
        StageTargets = new BandTriple { S = p.StageTargets.S, A = p.StageTargets.A, B = p.StageTargets.B },
        CompletionWeights = new BandTriple { S = p.CompletionWeights.S, A = p.CompletionWeights.A, B = p.CompletionWeights.B },
        AbWeights = new AbPair { A = p.AbWeights.A, B = p.AbWeights.B },
        ForcedTargets = p.ForcedTargets?.Select(t => t.Clone()).ToArray(),
    };
}
