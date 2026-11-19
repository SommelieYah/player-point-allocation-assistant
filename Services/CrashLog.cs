using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Writes unhandled exceptions to a log file and tells the user, so a crash (especially at
/// startup, where a WinExe has no console) never just makes the app disappear.
/// Logs go to &lt;efp root&gt;/PlannerData/logs, falling back to %LOCALAPPDATA%\eFootballProgressionPlanner\logs
/// when the efp data folder can't be resolved or written (which may be what failed).
/// </summary>
public static class CrashLog
{
    /// <summary>Tests only: write logs here instead of PlannerData/logs.</summary>
    public static string? DirectoryOverride { get; set; }

    /// <summary>Tests only: suppress the message box.</summary>
    public static bool ShowDialogs { get; set; } = true;

    /// <summary>
    /// &lt;efp root&gt;/PlannerData/logs (see <see cref="DataPaths"/>); if that can't be resolved
    /// (e.g. a crash very early in startup), the old %LOCALAPPDATA% logs folder.
    /// </summary>
    public static string LogDirectory
    {
        get
        {
            if (DirectoryOverride != null) return DirectoryOverride;
            try
            {
                return DataPaths.LogsDir;
            }
            catch
            {
                return Path.Combine(AppDataRoot(), "eFootballProgressionPlanner", "logs");
            }
        }
    }

    static string AppDataRoot()
    {
        // DoNotVerify: return the path even if the folder doesn't exist yet (we create it).
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.DoNotVerify);
        return string.IsNullOrEmpty(root) ? Path.GetTempPath() : root;
    }

    static int _installed;

    /// <summary>Hooks process-wide handlers. Call once, first thing in Main.</summary>
    public static void Install()
    {
        if (System.Threading.Interlocked.Exchange(ref _installed, 1) == 1) return;

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                Report(ex, "Unhandled exception", fatal: e.IsTerminating);
        };

        // Fire-and-forget tasks that fault: log only (the app keeps running).
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Write(e.Exception, "Unobserved task exception");
            e.SetObserved();
        };
    }

    /// <summary>Logs the exception and, when <paramref name="fatal"/>, tells the user where the log is.</summary>
    public static string? Report(Exception ex, string context, bool fatal)
    {
        var path = Write(ex, context);
        if (fatal && ShowDialogs)
        {
            var where = path != null ? $"\n\nDetails were saved to:\n{path}" : "";
            ShowMessage("eFootball Progression Planner has stopped",
                $"{context}: {ex.GetType().Name}: {ex.Message}{where}");
        }
        return path;
    }

    /// <summary>Writes a crash file and returns its path (null if even that failed).</summary>
    public static string? Write(Exception ex, string context)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            var path = Path.Combine(LogDirectory, $"crash_{DateTime.Now:yyyyMMdd_HHmmss_fff}.txt");
            File.WriteAllText(path, Format(ex, context), new UTF8Encoding(false));
            return path;
        }
        catch
        {
            return null; // never throw from the crash handler
        }
    }

    public static string Format(Exception ex, string context)
    {
        var asm = Assembly.GetEntryAssembly() ?? typeof(CrashLog).Assembly;
        var sb = new StringBuilder();
        sb.AppendLine($"{context} — {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"App:       {asm.GetName().Name} {AppInfo.Version}{(CsvPlayerLoader.IsPortableBuild ? " (release)" : " (dev)")}");
        sb.AppendLine($"Runtime:   {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"OS:        {RuntimeInformation.OSDescription}");
        sb.AppendLine($"BaseDir:   {AppContext.BaseDirectory}");
        sb.AppendLine($"WorkDir:   {Environment.CurrentDirectory}");
        sb.AppendLine();
        sb.AppendLine(ex.ToString()); // includes inner exceptions and stack traces
        return sb.ToString();
    }

    static void ShowMessage(string title, string text)
    {
        try
        {
            // Native box: works even if Avalonia never started or has already failed.
            if (OperatingSystem.IsWindows())
                MessageBoxW(IntPtr.Zero, text, title, 0x10 /* MB_ICONERROR */);
            else
                Console.Error.WriteLine($"{title}\n{text}");
        }
        catch
        {
            // ignore: the log file is the record
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
}
