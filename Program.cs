using System;
using Avalonia;
using eFootballProgressionPlanner.Services;

namespace eFootballProgressionPlanner;

class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Log + show any crash instead of the window silently disappearing (WinExe has no console).
        CrashLog.Install();
        // Where settings/roles/logs live (<efp>/PlannerData) + first-run copy from the old folders
        DataPaths.Bootstrap();
        try
        {
            var app = BuildAvaloniaApp();
            // UI warnings/errors (e.g. broken bindings) → logs\ui_yyyyMMdd.log instead of Trace
            Avalonia.Logging.Logger.Sink = new UiLog(keepDays: AppSettings.PeekLogRetentionDays());
            return app.StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            // Startup failures and exceptions escaping the UI thread end up here.
            CrashLog.Report(ex, "The app crashed", fatal: true);
            return 1;
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
