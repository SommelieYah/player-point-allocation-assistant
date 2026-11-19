using System;
using System.IO;
using eFootballProgressionPlanner.Domain.Roles;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Persists user body profiles (new ones and edited copies of built-ins) to body_profiles.user.json
/// beside roles.user.json in &lt;efp root&gt;/PlannerData. Same format as Data/body_profiles.builtin.json;
/// a profile with a built-in's name overrides it.
/// </summary>
public static class BodyProfilesStore
{
    public static string DefaultPath => PathOverride ?? DataPaths.BodyProfilesFile;

    /// <summary>Tests only: redirect the file so the real one is never touched.</summary>
    public static string? PathOverride { get; set; }

    /// <summary>Message from the last load (null when it loaded cleanly or no file existed).</summary>
    public static string? LastLoadMessage { get; private set; }

    /// <summary>
    /// Load the user file into <see cref="BodyProfileRegistry"/>. Missing file = built-ins only. A bad file
    /// is moved aside (body_profiles.user.json.bad-yyyyMMdd-HHmmss) and built-ins are used, so a broken
    /// hand edit never stops the app starting. Comments and trailing commas are allowed.
    /// </summary>
    public static void LoadIntoRegistry(string? path = null)
    {
        path ??= DefaultPath;
        LastLoadMessage = null;
        if (!File.Exists(path))
        {
            BodyProfileRegistry.ClearUserProfiles();
            return;
        }
        try
        {
            var file = BodyProfileRegistry.Parse(File.ReadAllText(path), Path.GetFileName(path));
            BodyProfileRegistry.SetUserProfiles(file);
            LastLoadMessage = $"Body profiles loaded: {file.CutProfiles.Count} cut, {file.FitProfiles.Count} fit (custom or edited).";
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
            BodyProfileRegistry.ClearUserProfiles();
            LastLoadMessage = $"Body profiles NOT loaded ({ex.Message}).{moved} Using built-in body profiles.";
        }
    }

    /// <summary>Validate, apply to the registry, then write the file (nothing written when invalid).</summary>
    public static void Save(BodyProfileFile user, string? path = null)
    {
        path ??= DefaultPath;
        BodyProfileRegistry.SetUserProfiles(user); // validates; throws before anything is written
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (user.CutProfiles.Count == 0 && user.FitProfiles.Count == 0)
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }
        DataPaths.WriteIfChanged(path, BodyProfileRegistry.Serialize(user));
    }
}
