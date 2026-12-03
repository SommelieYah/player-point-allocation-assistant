using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using eFootballProgressionPlanner.Domain.Roles;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Bulk target rules (Role editor → Change targets across roles), saved to PlannerData/target_rules.json
/// and applied by <see cref="RoleRegistry.SetTargetRules"/> on top of built-in and user roles.
/// </summary>
public static class TargetRulesStore
{
    public static string DefaultPath => PathOverride ?? DataPaths.TargetRulesFile;

    /// <summary>Tests redirect the file here.</summary>
    public static string? PathOverride { get; set; }

    public static string? LastLoadMessage { get; private set; }

    sealed class RuleFile
    {
        public int Version { get; init; } = 1;
        public List<TargetRule> Rules { get; init; } = new();
    }

    public static IReadOnlyList<TargetRule> Parse(string json)
    {
        RuleFile? file;
        try { file = JsonSerializer.Deserialize<RuleFile>(json, RoleRegistry.JsonOptions); }
        catch (JsonException ex) { throw new InvalidDataException($"target rules: invalid JSON — {ex.Message}", ex); }
        return file?.Rules ?? new List<TargetRule>();
    }

    public static string Serialize(IEnumerable<TargetRule> rules) =>
        JsonSerializer.Serialize(new RuleFile { Rules = rules.ToList() }, RoleRegistry.JsonOptions) + "\n";

    /// <summary>Load the rules file into the registry (no file = no rules). A bad file is moved aside.</summary>
    public static void LoadIntoRegistry(string? path = null)
    {
        path ??= DefaultPath;
        LastLoadMessage = null;
        if (!File.Exists(path))
        {
            RoleRegistry.ClearTargetRules();
            return;
        }
        try
        {
            var rules = Parse(File.ReadAllText(path));
            RoleRegistry.SetTargetRules(rules);
            if (rules.Count > 0) LastLoadMessage = $"Target rules loaded: {rules.Count(r => r.Enabled)} active of {rules.Count}.";
        }
        catch (Exception ex)
        {
            string moved = "";
            try
            {
                var bad = path + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Move(path, bad);
                moved = $" Moved to {Path.GetFileName(bad)}.";
            }
            catch { /* leave in place */ }
            RoleRegistry.ClearTargetRules();
            LastLoadMessage = $"Target rules NOT loaded ({ex.Message}).{moved} Using roles without rules.";
        }
    }

    /// <summary>Validate, apply to the registry, then write (nothing is written when invalid).</summary>
    public static void Save(IEnumerable<TargetRule> rules, string? path = null)
    {
        path ??= DefaultPath;
        var list = rules.ToList();
        RoleRegistry.SetTargetRules(list);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, Serialize(list));
        File.Move(tmp, path, overwrite: true);
    }
}
