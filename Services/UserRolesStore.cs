using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using eFootballProgressionPlanner.Domain.Roles;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Persists user role overrides and custom roles to roles.user.json beside settings.json
/// (&lt;efp root&gt;/PlannerData, see <see cref="DataPaths"/>). Same format as Data/roles.builtin.json.
/// A role whose name matches a built-in overrides it; any other name is a custom role.
/// </summary>
public static class UserRolesStore
{
    public static string DefaultPath => PathOverride ?? DataPaths.RolesFile;

    /// <summary>Tests only: redirect the user roles file so the real one is never touched.</summary>
    public static string? PathOverride { get; set; }

    /// <summary>Message from the last load (null when it loaded cleanly or no file existed).</summary>
    public static string? LastLoadMessage { get; private set; }

    /// <summary>
    /// Load the user file into <see cref="RoleRegistry"/>. A missing file means built-ins only.
    /// A bad file is moved aside (roles.user.json.bad-yyyyMMdd-HHmmss) and built-ins are used,
    /// so a broken edit can never stop the app from starting.
    /// </summary>
    public static void LoadIntoRegistry(string? path = null)
    {
        path ??= DefaultPath;
        LastLoadMessage = null;
        if (!File.Exists(path))
        {
            RoleRegistry.ClearUserRoles();
            return;
        }
        try
        {
            var roles = RoleRegistry.Parse(File.ReadAllText(path), Path.GetFileName(path), allowEmpty: true);
            RoleRegistry.SetUserRoles(roles);
            int overrides = roles.Count(r => RoleRegistry.IsBuiltInName(r.Name));
            LastLoadMessage = $"User roles loaded: {overrides} modified built-in(s), {roles.Count - overrides} custom.";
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
            RoleRegistry.ClearUserRoles();
            LastLoadMessage = $"User roles NOT loaded ({ex.Message}).{moved} Using built-in roles.";
        }
    }

    /// <summary>
    /// Validate, apply to the registry, then write the file. Throws <see cref="InvalidDataException"/>
    /// (nothing applied or written) when the merged role set is invalid.
    /// </summary>
    public static void Save(IEnumerable<RoleDefinition> userRoles, string? path = null)
    {
        path ??= DefaultPath;
        var list = userRoles.ToList();
        RoleRegistry.SetUserRoles(list); // validates; throws before anything is written
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, RoleRegistry.Serialize(list));
        File.Move(tmp, path, overwrite: true);
    }
}
