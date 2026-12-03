using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Domain.Roles;

/// <summary>One build of a position in the layout: its name and the starter role that holds it.</summary>
public sealed class LayoutBuild
{
    public string Name { get; init; } = "";
    /// <summary>Starter role name; its sub is the role whose SubOf is this name.</summary>
    public string Role { get; init; } = "";
    /// <summary>At most this many in the First 23's starting XI (null = no limit). The sub follows it on the bench.</summary>
    public int? MaxInXi { get; set; }
}

/// <summary>A position in the layout: its builds, and whether it copies its left-hand partner.</summary>
public sealed class LayoutPosition
{
    public string Position { get; init; } = "";
    public string? SameAs { get; init; }
    public List<LayoutBuild> Builds { get; init; } = new();
}

/// <summary>
/// Which roles make up each position on the Positions screen (PlannerData/positions.user.json). The roles
/// themselves stay in the role registry (built-ins plus roles.user.json); this file only records which roles
/// belong to which position, the build names and the "same both sides" ticks. Defaults to the built-in
/// positions (Data/positions.builtin.json).
/// </summary>
public sealed class PositionLayout
{
    public int Version { get; init; } = 1;
    public List<LayoutPosition> Positions { get; init; } = new();

    /// <summary>The layout of the built-in positions.</summary>
    public static PositionLayout BuiltIn() => new()
    {
        Positions = PositionSetups.BuiltIns.Select(p => new LayoutPosition
        {
            Position = p.Position,
            SameAs = p.SameAs,
            Builds = p.Builds.Select(b => new LayoutBuild { Name = b.Preset, Role = b.Preset }).ToList(),
        }).ToList(),
    };

    /// <summary>
    /// Plain-English problems (empty when fine): unknown positions or roles, roles at the wrong position,
    /// a role used twice, side copies that don't match.
    /// </summary>
    public List<string> Validate(Func<string, RoleDefinition?> role)
    {
        var errors = new List<string>();
        foreach (var g in Positions.GroupBy(p => p.Position).Where(g => g.Count() > 1))
            errors.Add($"{g.Key} is listed more than once");
        foreach (var g in Positions.SelectMany(p => p.Builds).GroupBy(b => b.Role).Where(g => g.Count() > 1))
            errors.Add($"role '{g.Key}' is used by more than one build");
        foreach (var p in Positions)
        {
            if (!RoleRegistry.KnownPositions.Contains(p.Position)) { errors.Add($"'{p.Position}' is not a position"); continue; }
            if (p.Builds.Count > PositionSetups.MaxBuilds)
                errors.Add($"{p.Position}: at most {PositionSetups.MaxBuilds} squad roles");
            foreach (var b in p.Builds.Where(b => b.MaxInXi is < 1))
                errors.Add($"{b.Role}: 'at most' must be 1 or more (leave it empty for no limit)");
            if (p.SameAs != null)
            {
                if (!PositionSetups.MirrorOf.TryGetValue(p.Position, out var left) || left != p.SameAs)
                    errors.Add($"{p.Position}: can't copy {p.SameAs}");
                else if (Positions.FirstOrDefault(x => x.Position == left) is not { SameAs: null } src)
                    errors.Add($"{p.Position}: copies {left}, which isn't set up with its own builds");
                else if (src.Builds.Count != p.Builds.Count)
                    errors.Add($"{p.Position}: copies {left}, so it needs the same number of builds ({src.Builds.Count})");
            }
            foreach (var b in p.Builds)
            {
                var r = role(b.Role);
                if (r == null) errors.Add($"{p.Position}: role '{b.Role}' doesn't exist");
                else if (r.IsSub || r.Position != p.Position) errors.Add($"{p.Position}: '{b.Role}' isn't a {p.Position} starter role");
                else if (RoleRegistry.SubVariantOf(b.Role) == null) errors.Add($"{p.Position}: '{b.Role}' has no sub role");
            }
        }
        return errors;
    }
}

/// <summary>Reads and writes the Positions layout (PlannerData/positions.user.json).</summary>
public static class PositionLayoutStore
{
    public static string DefaultPath => PathOverride ?? DataPaths.PositionsFile;

    /// <summary>Tests only: redirect the file so the real one is never touched.</summary>
    public static string? PathOverride { get; set; }

    /// <summary>Message from the last load when the file couldn't be used (null otherwise).</summary>
    public static string? LastLoadMessage { get; private set; }

    /// <summary>
    /// The saved layout, or the built-in one when there's no file. A file that can't be read, or that names
    /// roles that no longer exist, falls back to the built-in layout and says why in <see cref="LastLoadMessage"/>.
    /// </summary>
    public static PositionLayout Load(string? path = null)
    {
        path ??= DefaultPath;
        LastLoadMessage = null;
        if (!File.Exists(path)) return PositionLayout.BuiltIn();
        try
        {
            var layout = JsonSerializer.Deserialize<PositionLayout>(File.ReadAllText(path), RoleRegistry.JsonOptions)
                         ?? throw new InvalidDataException("empty file");
            var errors = layout.Validate(RoleRegistry.Get);
            if (errors.Count > 0) throw new InvalidDataException(string.Join("; ", errors));
            return layout;
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException)
        {
            LastLoadMessage = $"Positions file not used ({ex.Message}). Showing the built-in positions.";
            return PositionLayout.BuiltIn();
        }
    }

    public static void Save(PositionLayout layout, string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(layout, RoleRegistry.JsonOptions) + "\n");
        File.Move(tmp, path, overwrite: true);
    }
}

/// <summary>A position's builds as the Positions screen edits them, with the role names they save to.</summary>
public sealed class PositionEdit
{
    public string Position { get; init; } = "";
    public string? SameAs { get; init; }
    public List<BuildEdit> Builds { get; init; } = new();
}

/// <summary>One build being edited: its content and the starter/sub role names it saves to.</summary>
public sealed class BuildEdit
{
    public PositionBuild Build { get; init; } = new();
    public string StarterRole { get; init; } = "";
    public string SubRole { get; init; } = "";
}

/// <summary>Turns Positions screen edits into role overrides and a layout, and saves both.</summary>
public static class PositionsApply
{
    /// <summary>
    /// The current builds of every position in <paramref name="layout"/>, read back from the roles (as
    /// edited, before target rules). <paramref name="inexact"/> lists the roles the screen can't show fully.
    /// </summary>
    public static List<PositionEdit> Read(PositionLayout layout, out List<string> inexact)
    {
        inexact = new List<string>();
        var list = new List<PositionEdit>();
        foreach (var p in layout.Positions)
        {
            var edit = new PositionEdit { Position = p.Position, SameAs = p.SameAs };
            foreach (var b in p.Builds)
            {
                var starter = RoleRegistry.GetWithoutRules(b.Role)!;
                var sub = RoleRegistry.GetWithoutRules(RoleRegistry.SubVariantOf(b.Role)!.Name)!;
                var build = PositionSetups.FromRoles(starter, sub, b.Name, out bool exact);
                if (!exact && p.SameAs == null) inexact.Add($"{starter.Name} / {sub.Name}");
                edit.Builds.Add(new BuildEdit { Build = build, StarterRole = starter.Name, SubRole = sub.Name });
            }
            list.Add(edit);
        }
        return list;
    }

    /// <summary>
    /// The roles the edits produce (starter and sub per build; a copied position uses its partner's builds
    /// with its own role names and engine settings). Problems come back in <paramref name="errors"/>.
    /// </summary>
    public static List<RoleDefinition> Roles(IReadOnlyList<PositionEdit> edits, out List<string> errors)
    {
        RoleDefinition? Preset(string name) => RoleRegistry.GetWithoutRules(name);
        errors = new List<string>();
        var setups = edits.Select(e => new PositionSetup
        {
            Position = e.Position,
            SameAs = e.SameAs,
            Builds = e.Builds.Select(b => e.SameAs == null
                ? b.Build
                : new PositionBuild { Name = b.Build.Name, Preset = b.Build.Preset, Bench = new BenchSetup { Preset = b.Build.Bench.Preset } })
                .ToList(),
        }).ToList();
        errors.AddRange(PositionSetups.Validate(setups, Preset));
        if (errors.Count > 0) return new List<RoleDefinition>();

        var roles = new List<RoleDefinition>();
        foreach (var e in edits)
        {
            var source = e.SameAs == null ? null : edits.First(x => x.Position == e.SameAs);
            for (int i = 0; i < e.Builds.Count; i++)
            {
                var own = e.Builds[i];
                var content = source?.Builds[i].Build ?? own.Build;
                var (starter, sub) = PositionSetups.BuildRoles(content,
                    Preset(own.Build.Preset)!, Preset(own.Build.Bench.Preset)!, own.StarterRole, own.SubRole);
                roles.Add(starter);
                roles.Add(sub);
            }
        }
        return roles;
    }

    /// <summary>
    /// Save the edits: their roles replace any user versions of the same names (a role identical to its
    /// built-in is dropped from the user file), then roles.user.json and positions.user.json are written.
    /// Throws <see cref="InvalidDataException"/> with plain-English reasons when nothing could be saved.
    /// </summary>
    public static void Save(IReadOnlyList<PositionEdit> edits)
    {
        var roles = Roles(edits, out var errors);
        if (errors.Count > 0) throw new InvalidDataException(string.Join("; ", errors));

        WriteRoles(roles);

        var layout = new PositionLayout
        {
            Positions = edits.Select(e => new LayoutPosition
            {
                Position = e.Position,
                SameAs = e.SameAs,
                Builds = e.Builds.Select(b => new LayoutBuild { Name = b.Build.Name, Role = b.StarterRole }).ToList(),
            }).ToList(),
        };
        PositionLayoutStore.Save(layout);
    }

    /// <summary>
    /// Save <paramref name="roles"/> as user roles, replacing any user versions of the same names; a role
    /// identical to its built-in is dropped from the user file instead.
    /// </summary>
    public static void WriteRoles(IReadOnlyCollection<RoleDefinition> roles)
    {
        if (roles.Count == 0) return;
        var names = roles.Select(r => r.Name).ToHashSet(StringComparer.Ordinal);
        var user = RoleRegistry.UserRoles.Where(r => !names.Contains(r.Name)).ToList();
        foreach (var r in roles)
        {
            var builtIn = RoleRegistry.GetBuiltIn(r.Name);
            if (builtIn == null || RoleRegistry.Serialize(new[] { builtIn }) != RoleRegistry.Serialize(new[] { r }))
                user.Add(r);
        }
        UserRolesStore.Save(user);
    }

    /// <summary>
    /// A starter/sub role name pair for build number <paramref name="buildNumber"/> at <paramref name="position"/>
    /// ("CB Build 2", "CB Build 2-Sub"), counting up when those names are already taken.
    /// </summary>
    public static (string Starter, string Sub) NewRoleNames(string position, IEnumerable<string> taken, int buildNumber = 2)
    {
        var used = new HashSet<string>(RoleRegistry.AllNames.Concat(taken), StringComparer.OrdinalIgnoreCase);
        for (int n = buildNumber; ; n++)
        {
            string s = $"{position} Build {n}";
            if (!used.Contains(s) && !used.Contains(s + "-Sub")) return (s, s + "-Sub");
        }
    }
}

/// <summary>
/// Squad ticks and "Same as" ticks in the Roles window. The First 23 picks from each position's squad roles
/// (in priority order, see Squad.Fill); a right-hand position with "Same as" ticked copies its left-hand
/// partner's squad roles, paired by order (LB-Def ↔ RB-Def). Every change is saved to positions.user.json
/// at once. Methods return null when done, or a plain-English reason when nothing was changed.
/// </summary>
public static class Squad
{
    public static bool IsSquad(string role) =>
        PositionLayoutStore.Load().Positions.Any(p => p.Builds.Any(b => string.Equals(b.Role, role, StringComparison.Ordinal)));

    /// <summary>The left-hand position a right-hand one copies, when its "Same as" box is ticked.</summary>
    public static string? CopiedFrom(string position) =>
        PositionLayoutStore.Load().Positions.FirstOrDefault(p => p.Position == position)?.SameAs;

    /// <summary>"LB-Off" → "RB-Off" for the right-hand partner position (null when the name doesn't start with the position).</summary>
    public static string? RightNameFor(string leftRole, string leftPosition, string rightPosition) =>
        leftRole.StartsWith(leftPosition, StringComparison.Ordinal) ? rightPosition + leftRole[leftPosition.Length..]
        : $"{rightPosition}-{leftRole}";

    static bool UsableStarter(string role, string position) =>
        RoleRegistry.Get(role) is { IsSub: false } r && r.Position == position && RoleRegistry.SubVariantOf(role) != null;

    /// <summary>
    /// The right-hand partner of a left-hand squad role, made when it doesn't exist yet: a copy of the left
    /// role and its sub at the right-hand position (LB-Overlap → RB-Overlap; a name without the position in
    /// front gets it: Overlap → RB-Overlap). Null when the partner is ready, else why it can't be made.
    /// </summary>
    static string? EnsurePartner(string leftRole, string partner, string rightPosition)
    {
        if (UsableStarter(partner, rightPosition)) return null;
        if (RoleRegistry.Get(partner) != null)
            return $"{partner} exists but isn't a {rightPosition} role with a sub, so it can't pair with {leftRole}.";
        if (partner.Length > 20)
            return $"{leftRole}'s right-hand partner would be called {partner}, which is over 20 characters. Shorten {leftRole}'s name.";
        var starter = RoleRegistry.GetWithoutRules(leftRole);
        var sub = RoleRegistry.SubVariantOf(leftRole) is { } ls ? RoleRegistry.GetWithoutRules(ls.Name) : null;
        if (starter == null || sub == null) return $"{leftRole} has no sub to copy for {partner}.";
        string Mirror(string? pos) => pos == null ? "" : PositionSetups.MirrorOf.FirstOrDefault(kv => kv.Value == pos).Key ?? pos;
        var file = System.Text.Json.Nodes.JsonNode.Parse(RoleRegistry.Serialize(new[] { starter, sub }))!;
        foreach (var node in file["Roles"]!.AsArray())
        {
            var o = node!.AsObject();
            bool isSub = o["IsSub"]?.GetValue<bool>() == true;
            o["Name"] = isSub ? partner + "-Sub" : partner;
            o["Position"] = rightPosition;
            if (isSub) o["SubOf"] = partner;
            if (o["AlsoPlaysAt"]?.GetValue<string>() is { } also) o["AlsoPlaysAt"] = Mirror(also);
        }
        var made = RoleRegistry.Parse(file.ToJsonString(), "Same as");
        if (made.Any(r => RoleRegistry.Get(r.Name) != null))
            return $"{partner}-Sub already exists, so {partner} can't be made. Rename or delete it first.";
        UserRolesStore.Save(RoleRegistry.UserRoles.Concat(made));
        return null;
    }

    /// <summary>Tick or untick Squad on a starter role (1 to 3 per position; a copied side follows its partner).</summary>
    public static string? SetSquad(string role, bool on)
    {
        var def = RoleRegistry.Get(role);
        if (def == null || def.IsSub) return "Only starter roles can be in the squad; their subs go to the bench with them.";
        string pos = def.Position;
        var layout = PositionLayoutStore.Load();
        var p = layout.Positions.FirstOrDefault(x => x.Position == pos);
        if (p == null) layout.Positions.Add(p = new LayoutPosition { Position = pos });
        if (p.SameAs != null)
            return $"{pos} copies {p.SameAs} ('Same as {p.SameAs}' is ticked), so its squad is set on {p.SameAs}.";
        int at = p.Builds.FindIndex(b => b.Role == role);
        if (on == (at >= 0)) return null;
        if (on)
        {
            if (p.Builds.Count >= PositionSetups.MaxBuilds)
                return $"{pos} already has {PositionSetups.MaxBuilds} squad roles. Untick one first.";
            if (RoleRegistry.SubVariantOf(role) == null)
                return $"{role} has no sub role, and the First 23 needs one for the bench. Create {role}-Sub first.";
        }

        // A right-hand side copying this one changes with it
        var mirror = layout.Positions.FirstOrDefault(x => x.SameAs == pos);
        string? partner = null;
        if (mirror != null)
        {
            partner = RightNameFor(role, pos, mirror.Position)!;
            if (on && EnsurePartner(role, partner, mirror.Position) is { } why)
                return $"'Same as {pos}' is ticked on {mirror.Position}: {why}";
        }

        if (on)
        {
            p.Builds.Add(new LayoutBuild { Name = role, Role = role });
            mirror?.Builds.Add(new LayoutBuild { Name = partner!, Role = partner! });
        }
        else
        {
            p.Builds.RemoveAt(at);
            if (mirror != null && at < mirror.Builds.Count) mirror.Builds.RemoveAt(at);
        }
        var errors = layout.Validate(RoleRegistry.Get);
        if (errors.Count > 0) return string.Join(" ", errors);
        PositionLayoutStore.Save(layout);
        if (on && mirror != null) CopyMirror(mirror.Position);
        return null;
    }

    /// <summary>
    /// Tick or untick "Same as" on a right-hand position. Ticking pairs each left-hand squad role with its
    /// right-hand namesake (LB-Off → RB-Off), makes those the right-hand squad and copies the targets across
    /// (replacing the right-hand roles' own targets, skills, body and preferences).
    /// </summary>
    public static string? SetCopy(string rightPosition, bool on)
    {
        if (!PositionSetups.MirrorOf.TryGetValue(rightPosition, out var left))
            return $"{rightPosition} has no left-hand partner to copy.";
        var layout = PositionLayoutStore.Load();
        var right = layout.Positions.FirstOrDefault(x => x.Position == rightPosition);
        if (right == null) layout.Positions.Add(right = new LayoutPosition { Position = rightPosition });
        if ((right.SameAs != null) == on) return null;
        var rightIndex = layout.Positions.IndexOf(right);
        if (!on)
        {
            layout.Positions[rightIndex] = new LayoutPosition { Position = rightPosition, Builds = right.Builds };
            PositionLayoutStore.Save(layout);
            return null;
        }
        var src = layout.Positions.FirstOrDefault(x => x.Position == left);
        if (src == null || src.SameAs != null || src.Builds.Count == 0) return $"{left} has no squad roles to copy.";
        var pairs = new List<LayoutBuild>();
        foreach (var b in src.Builds)
        {
            var partner = RightNameFor(b.Role, left, rightPosition)!;
            if (EnsurePartner(b.Role, partner, rightPosition) is { } why)
                return why + $" Or take {b.Role} out of the {left} squad.";
            pairs.Add(new LayoutBuild { Name = partner, Role = partner, MaxInXi = b.MaxInXi });
        }
        layout.Positions[rightIndex] = new LayoutPosition { Position = rightPosition, SameAs = left, Builds = pairs };
        var errors = layout.Validate(RoleRegistry.Get);
        if (errors.Count > 0) return string.Join(" ", errors);
        PositionLayoutStore.Save(layout);
        CopyMirror(rightPosition);
        return null;
    }

    /// <summary>
    /// The squad, by position, in priority order: each role with its "at most N in the XI" limit
    /// (null = no limit). The First 23 fills a position's seats from this list (see <see cref="Fill"/>).
    /// </summary>
    public static Dictionary<string, List<(string Role, int? Max)>> Order() =>
        PositionLayoutStore.Load().Positions.ToDictionary(
            p => p.Position, p => p.Builds.Select(b => (b.Role, b.MaxInXi)).ToList(), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The roles for <paramref name="seats"/> seats at one position: down the priority list, skipping roles at
    /// their limit, round and round until every seat is filled (CB, CB-RB, then CB again when CB-RB is at most
    /// 1). Null when the limits leave fewer places than seats.
    /// </summary>
    public static List<string>? Fill(IReadOnlyList<(string Role, int? Max)> squad, int seats)
    {
        var picked = new List<string>();
        var count = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        while (picked.Count < seats)
        {
            bool any = false;
            foreach (var (role, max) in squad)
            {
                if (picked.Count == seats) break;
                if (max is { } m && count.GetValueOrDefault(role) >= m) continue;
                picked.Add(role);
                count[role] = count.GetValueOrDefault(role) + 1;
                any = true;
            }
            if (!any) return null;
        }
        return picked;
    }

    /// <summary>The squad role's place in its position's priority list (0 = first), or -1.</summary>
    public static int PriorityOf(string role)
    {
        foreach (var p in PositionLayoutStore.Load().Positions)
        {
            int i = p.Builds.FindIndex(b => b.Role == role);
            if (i >= 0) return i;
        }
        return -1;
    }

    /// <summary>The squad role's "at most N in the XI" limit (null = no limit or not in the squad).</summary>
    public static int? MaxOf(string role) =>
        PositionLayoutStore.Load().Positions.SelectMany(p => p.Builds).FirstOrDefault(b => b.Role == role)?.MaxInXi;

    /// <summary>
    /// Move a squad role earlier (<paramref name="delta"/> −1) or later (+1) in its position's priority list.
    /// A right-hand side copying this position follows; a copying side is reordered on its partner.
    /// </summary>
    public static string? Move(string role, int delta)
    {
        var layout = PositionLayoutStore.Load();
        var p = layout.Positions.FirstOrDefault(x => x.Builds.Any(b => b.Role == role));
        if (p == null) return $"{role} isn't in the squad.";
        if (p.SameAs != null) return $"{p.Position} copies {p.SameAs}: change the order on {p.SameAs}.";
        int i = p.Builds.FindIndex(b => b.Role == role), j = i + delta;
        if (j < 0 || j >= p.Builds.Count) return null;
        (p.Builds[i], p.Builds[j]) = (p.Builds[j], p.Builds[i]);
        foreach (var m in layout.Positions.Where(x => x.SameAs == p.Position && x.Builds.Count > Math.Max(i, j)))
            (m.Builds[i], m.Builds[j]) = (m.Builds[j], m.Builds[i]);
        PositionLayoutStore.Save(layout);
        return null;
    }

    /// <summary>Set a squad role's "at most N in the XI" (null = no limit). A copying right-hand side follows.</summary>
    public static string? SetMax(string role, int? max)
    {
        if (max is < 1) return "'At most' must be 1 or more; leave it empty for no limit.";
        var layout = PositionLayoutStore.Load();
        var p = layout.Positions.FirstOrDefault(x => x.Builds.Any(b => b.Role == role));
        if (p == null) return $"{role} isn't in the squad.";
        if (p.SameAs != null) return $"{p.Position} copies {p.SameAs}: set the limit on {p.SameAs}.";
        int i = p.Builds.FindIndex(b => b.Role == role);
        p.Builds[i].MaxInXi = max;
        foreach (var m in layout.Positions.Where(x => x.SameAs == p.Position && x.Builds.Count > i))
            m.Builds[i].MaxInXi = max;
        PositionLayoutStore.Save(layout);
        return null;
    }

    /// <summary>
    /// The left-hand role a right-hand role copies while "Same as" is ticked (starter or sub), or null when
    /// the role is edited on its own.
    /// </summary>
    public static string? CopySourceOf(string role)
    {
        var def = RoleRegistry.Get(role);
        if (def == null) return null;
        var starter = def.IsSub ? def.SubOf : role;
        var layout = PositionLayoutStore.Load();
        var p = layout.Positions.FirstOrDefault(x => x.Position == def.Position && x.SameAs != null);
        if (p == null || starter == null) return null;
        int i = p.Builds.FindIndex(b => b.Role == starter);
        var src = layout.Positions.FirstOrDefault(x => x.Position == p.SameAs);
        if (i < 0 || src == null || i >= src.Builds.Count) return null;
        var leftStarter = src.Builds[i].Role;
        return def.IsSub ? RoleRegistry.SubVariantOf(leftStarter)?.Name : leftStarter;
    }

    /// <summary>After a left-hand squad role is saved: copy it to any right-hand side that copies its position.</summary>
    public static void CopyMirrorsOf(string role)
    {
        var def = RoleRegistry.Get(role);
        if (def == null) return;
        foreach (var p in PositionLayoutStore.Load().Positions.Where(x => x.SameAs == def.Position))
            CopyMirror(p.Position);
    }

    /// <summary>Rewrite a copying right-hand position's squad roles (starter and sub) from its partner's.</summary>
    static void CopyMirror(string rightPosition)
    {
        var layout = PositionLayoutStore.Load();
        var right = layout.Positions.FirstOrDefault(x => x.Position == rightPosition && x.SameAs != null);
        var left = right == null ? null : layout.Positions.FirstOrDefault(x => x.Position == right.SameAs);
        if (right == null || left == null) return;
        var roles = new List<RoleDefinition>();
        for (int i = 0; i < Math.Min(left.Builds.Count, right.Builds.Count); i++)
        {
            var ls = RoleRegistry.GetWithoutRules(left.Builds[i].Role);
            var lsub = RoleRegistry.SubVariantOf(left.Builds[i].Role) is { } a ? RoleRegistry.GetWithoutRules(a.Name) : null;
            var rs = RoleRegistry.GetWithoutRules(right.Builds[i].Role);
            var rsub = RoleRegistry.SubVariantOf(right.Builds[i].Role) is { } b ? RoleRegistry.GetWithoutRules(b.Name) : null;
            if (ls == null || lsub == null || rs == null || rsub == null) continue;
            var content = PositionSetups.FromRoles(ls, lsub, ls.Name, out _);
            var (s, sub) = PositionSetups.BuildRoles(content, rs, rsub, rs.Name, rsub.Name);
            roles.Add(s);
            roles.Add(sub);
        }
        PositionsApply.WriteRoles(roles);
    }
}
