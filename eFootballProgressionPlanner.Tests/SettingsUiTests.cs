using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// The Settings window, driven in the real main window. Temp efp root + settings: no network,
/// user settings untouched.
/// </summary>
[Collection("EngineGlobals")]
public class SettingsUiTests
{

    [AvaloniaFact]
    public void Settings_Window_Edits_And_Saves()
    {
        RunWithWindow((w, vm, root) =>
        {
            var main = typeof(MainWindow).GetMethod("OnOpenSettings",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
            main.Invoke(w, new object?[] { null, new Avalonia.Interactivity.RoutedEventArgs() });
            Pump(300);
            var sw = w.OpenSettingsWindow;
            Assert.NotNull(sw);
            var svm = (SettingsViewModel)sw!.DataContext!;
            Assert.Equal(root, svm.CurrentRoot);
            Snap(sw, "settings_window");

            var other = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(root)!, "other_efp")).FullName;
            svm.DataFolder = other;
            Assert.True(svm.DataFolderChanged);
            svm.StartupView = "First 23";
            svm.StartupManagerBoost = "0";
            svm.StartupScoringModel = "Legacy";
            svm.LogRetentionDays = 30;
            Pump(100);
            Snap(sw, "settings_window_edited");
            svm.SaveCommand.Execute(null);
            Pump(200);
            Assert.Null(w.OpenSettingsWindow); // closed on save

            // Persisted
            var saved = AppSettings.Load();
            Assert.Equal(other, saved.DataFolder);
            Assert.Equal("First23", saved.StartupView);
            Assert.Equal(0, saved.StartupManagerBoost);
            Assert.Equal("Legacy", saved.StartupScoringModel);
            Assert.Equal(30, saved.LogRetentionDays);
        });
    }

    // ---- helpers ----

    static void RunWithWindow(Action<MainWindow, MainViewModel, string> body)
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_setui_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), Path.Combine(root, "Imports", "players.csv"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        int prevBoost = ProgressionEngine.ManagerBoost;
        var prevScoring = ProgressionEngine.Scoring;

        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1400, Height = 800 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            WaitFor(() => !vm.IsBusy, TimeSpan.FromMinutes(3));
            vm.SearchText = "Santoro";   // several invented cards share this surname
            // Wait for the search itself (the unfiltered list also has 2+ rows)
            WaitFor(() => !vm.IsBusy && vm.Rows.Count >= 2 && vm.Rows.All(r => r.Player.Name.Contains("Santoro"))
                          && GridRowCount(w) >= 2, TimeSpan.FromMinutes(1));
            // ...and for any follow-up refresh of the grid to finish (rows stay the same objects)
            var settle = Stopwatch.StartNew();
            while (settle.Elapsed < TimeSpan.FromSeconds(20))
            {
                var before = vm.Rows.FirstOrDefault();
                Pump(700);
                if (before != null && ReferenceEquals(before, vm.Rows.FirstOrDefault()) && !vm.IsBusy) break;
            }
            Assert.True(GridRowCount(w) >= 2, "grid rows did not appear");
            body(w, vm, root);
        }
        finally
        {
            w?.OpenSettingsWindow?.Close();
            w?.Close();
            CsvPlayerLoader.RootOverride = null;
            CsvPlayerLoader.DataFolder = TestDataFolder.Path;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
            ProgressionEngine.ManagerBoost = prevBoost;
            ProgressionEngine.Scoring = prevScoring;
        }
    }

    static int GridRowCount(Window w) => w.GetVisualDescendants().OfType<DataGridRow>()
        .Count(r => r.DataContext is PlayerRow && r.IsEffectivelyVisible);

    static Point Center(Control c, Window w) =>
        c.TranslatePoint(new Point(c.Bounds.Width - 4, c.Bounds.Height / 2), w)!.Value;

    static void WaitFor(Func<bool> cond, TimeSpan? timeout = null)
    {
        var limit = timeout ?? TimeSpan.FromSeconds(10);
        var sw = Stopwatch.StartNew();
        while (!cond() && sw.Elapsed < limit) Pump(20);
    }

    static void Pump(int ms)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(10); }
    }

    static void Snap(Window w, string name)
    {
        var frame = w.CaptureRenderedFrame();
        if (frame == null) return;
        var dir = Path.Combine(Path.GetTempPath(), "efp_settings_snaps");
        Directory.CreateDirectory(dir);
        frame.Save(Path.Combine(dir, name + ".png"));
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
