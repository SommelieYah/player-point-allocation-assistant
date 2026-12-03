using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner.Domain.Roles;

/// <summary>Which existing targets a <see cref="TargetRule"/> changes.</summary>
public enum TargetMatch
{
    /// <summary>Targets equal to <see cref="TargetRule.From"/>.</summary>
    Equals,
    /// <summary>Targets below <see cref="TargetRule.From"/>.</summary>
    Below,
    /// <summary>Targets above <see cref="TargetRule.From"/>.</summary>
    Above,
    /// <summary>Every target on the attribute.</summary>
    Any,
}

/// <summary>
/// A bulk change to role targets ("acceleration 88 → 90 on Defence roles"), kept as a rule and applied
/// on top of the built-in roles and the user's overrides every time the role set is built
/// (<see cref="RoleRegistry"/>). Unlike editing roles one by one, a rule doesn't freeze copies of the
/// roles it touches, so later changes to the built-in roles still come through. A rule only changes
/// targets a role already has; it never adds one.
/// </summary>
public sealed class TargetRule
{
    /// <summary>Attribute key (e.g. "acceleration").</summary>
    public string Attribute { get; init; } = "";

    public TargetMatch Match { get; init; } = TargetMatch.Equals;

    /// <summary>Value compared with the current target (ignored for <see cref="TargetMatch.Any"/>).</summary>
    public int From { get; init; }

    /// <summary>New target value (1–99).</summary>
    public int To { get; init; }

    /// <summary>Move the target to this band ("S", "A", "B"); null or empty keeps its band.</summary>
    public string? Band { get; init; }

    /// <summary>Only these role families (e.g. "Defence"); empty = every family.</summary>
    public string[] Families { get; init; } = Array.Empty<string>();

    /// <summary>Only these roles, by name; empty = every role that passes the other filters.</summary>
    public string[] Roles { get; init; } = Array.Empty<string>();

    /// <summary>Include sub roles (false = starters only).</summary>
    public bool IncludeSubs { get; init; } = true;

    /// <summary>Why: free text shown in the editor (e.g. "eF2027 breakpoint, ledger S2").</summary>
    public string Note { get; init; } = "";

    public bool Enabled { get; init; } = true;

    /// <summary>Plain-English one-liner for lists.</summary>
    public string Describe()
    {
        string attr = AttributeRules.DisplayName(Attribute);
        string what = Match switch
        {
            TargetMatch.Equals => $"{attr} {From} → {To}",
            TargetMatch.Below => $"{attr} below {From} → {To}",
            TargetMatch.Above => $"{attr} above {From} → {To}",
            _ => $"{attr} (any) → {To}",
        };
        if (!string.IsNullOrEmpty(Band)) what += $", band {Band}";
        string scope = Roles.Length > 0
            ? (Roles.Length <= 4 ? string.Join(", ", Roles) : $"{Roles.Length} roles")
            : (Families.Length > 0 ? string.Join("/", Families) + " roles" : "all roles");
        if (Roles.Length == 0 && !IncludeSubs) scope += " (starters only)";
        return $"{what} · {scope}" + (Enabled ? "" : " · off");
    }

    /// <summary>Does this rule look at <paramref name="role"/> at all (scope only, not the value test)?</summary>
    public bool Covers(RoleDefinition role)
    {
        if (!Enabled) return false;
        if (Roles.Length > 0)
            return Roles.Contains(role.Name, StringComparer.Ordinal);
        if (!IncludeSubs && role.IsSub) return false;
        if (Families.Length > 0 && !Families.Contains(role.Family.ToString(), StringComparer.OrdinalIgnoreCase))
            return false;
        return true;
    }

    /// <summary>Does the current target value qualify?</summary>
    public bool Matches(int current) => Match switch
    {
        TargetMatch.Equals => current == From,
        TargetMatch.Below => current < From,
        TargetMatch.Above => current > From,
        _ => true,
    };

    /// <summary>Errors that make the rule unusable (empty when valid).</summary>
    public List<string> Validate()
    {
        var errors = new List<string>();
        var known = ProgressionEngine.Categories.Values.SelectMany(a => a).ToHashSet(StringComparer.Ordinal);
        if (!known.Contains(Attribute)) errors.Add($"unknown attribute '{Attribute}'");
        if (string.Equals(Attribute, "stamina", StringComparison.Ordinal)) errors.Add("stamina cannot be a target");
        if (To < 1 || To > 99) errors.Add($"new value {To} outside 1–99");
        if (Match != TargetMatch.Any && (From < 1 || From > 99)) errors.Add($"compare value {From} outside 1–99");
        if (!string.IsNullOrEmpty(Band) && Band is not ("S" or "A" or "B")) errors.Add($"unknown band '{Band}'");
        return errors;
    }
}

/// <summary>One target a rule changed on one role.</summary>
public sealed record TargetChange(string Role, string Attribute, string FromBand, int FromValue, string ToBand, int ToValue, TargetRule Rule)
{
    public string Describe() =>
        $"{AttributeRules.DisplayName(Attribute)} {FromValue} → {ToValue}" + (FromBand != ToBand ? $" ({FromBand} → {ToBand})" : $" ({ToBand})");
}

/// <summary>Applies <see cref="TargetRule"/>s to role definitions.</summary>
public static class TargetRules
{
    static readonly string[] Bands = { "S", "A", "B" };

    /// <summary>
    /// <paramref name="role"/> with every enabled rule applied in order (a later rule sees the earlier
    /// rules' results). Returns the same instance when nothing changes.
    /// </summary>
    public static RoleDefinition Apply(RoleDefinition role, IReadOnlyList<TargetRule> rules, List<TargetChange>? changes = null)
    {
        if (rules.Count == 0 || !rules.Any(r => r.Covers(role))) return role;

        // Work on copies of the three band maps; only clone the role if something actually changes.
        var bands = Bands.ToDictionary(b => b, b => new Dictionary<string, int>(role.Floors.ForBand(b)!, StringComparer.Ordinal));
        bool changed = false;
        foreach (var rule in rules)
        {
            if (!rule.Covers(role) || rule.Validate().Count > 0) continue;
            string? fromBand = Bands.FirstOrDefault(b => bands[b].ContainsKey(rule.Attribute));
            if (fromBand == null) continue;                       // rules never add a target
            int current = bands[fromBand][rule.Attribute];
            if (!rule.Matches(current)) continue;
            string toBand = string.IsNullOrEmpty(rule.Band) ? fromBand : rule.Band!;
            if (current == rule.To && toBand == fromBand) continue;
            bands[fromBand].Remove(rule.Attribute);
            bands[toBand][rule.Attribute] = rule.To;
            changed = true;
            changes?.Add(new TargetChange(role.Name, rule.Attribute, fromBand, current, toBand, rule.To, rule));
        }
        if (!changed) return role;
        return WithFloors(role, new RoleBands { S = bands["S"], A = bands["A"], B = bands["B"] });
    }

    /// <summary>A copy of <paramref name="role"/> with different floors (everything else identical).</summary>
    public static RoleDefinition WithFloors(RoleDefinition role, RoleBands floors)
    {
        // RoleDefinition is init-only; a JSON round trip copies every property, including ones added later.
        var json = JsonSerializer.Serialize(role, RoleRegistry.JsonOptions);
        var dict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json, RoleRegistry.JsonOptions)!;
        dict["Floors"] = JsonSerializer.SerializeToElement(floors, RoleRegistry.JsonOptions);
        return JsonSerializer.Deserialize<RoleDefinition>(JsonSerializer.Serialize(dict, RoleRegistry.JsonOptions), RoleRegistry.JsonOptions)!;
    }
}
