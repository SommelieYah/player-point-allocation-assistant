using System.Diagnostics;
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
/// First run with no player file: the Welcome panel shows, "Create my player file" copies the
/// template into Imports as My players.xlsx (then My players (2).xlsx), Reload loads it and the
/// panel hides; Getting started opens from the panel. "Try it with sample players" loads the invented
/// squad with a banner, never as the user's own file.
/// </summary>
[Collection("EngineGlobals")]
public class WelcomeUiTests
{
    [AvaloniaFact]
    public void Welcome_Creates_Player_File_From_Template_And_Reload_Loads_It()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_welcome_" + Guid.NewGuid().ToString("N"), "efp");
        var imports = Path.Combine(root, "Imports");
        Directory.CreateDirectory(imports);
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1600, Height = 900 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            var opened = new List<string>();
            vm.OpenPathAsync = p => { opened.Add(p); return Task.CompletedTask; };   // no real app launch
            Pump(800);

            Assert.False(vm.HasPlayers);
            Assert.True(vm.ShowWelcome);
            Assert.False(vm.ShowFilteredEmpty);
            var panel = w.GetVisualDescendants().OfType<Border>().First(b => b.Name == "WelcomePanel");
            Assert.True(panel.IsEffectivelyVisible);
            Snap(w, "welcome_panel");

            // Reload with nothing there: friendly note, still on Welcome
            vm.ReloadPlayerFileCommand.Execute(null);
            Assert.Contains("No player file found", vm.WelcomeNote);
            Assert.True(vm.ShowWelcome);

            // Create from template → Imports/My players.xlsx, opened with the default app
            Run(vm.CreatePlayerFileFromTemplateCommand.ExecuteAsync(null));
            var mine = Path.Combine(imports, "My players.xlsx");
            Assert.True(File.Exists(mine));
            Assert.Equal(File.ReadAllBytes(MainViewModel.TemplatePath), File.ReadAllBytes(mine));
            Assert.Equal(new[] { mine }, opened);
            Assert.Contains("My players.xlsx", vm.WelcomeNote);
            Assert.Contains("Reload", vm.WelcomeNote);
            Snap(w, "welcome_after_create");

            // A second click never overwrites: next free name
            Run(vm.CreatePlayerFileFromTemplateCommand.ExecuteAsync(null));
            Assert.True(File.Exists(Path.Combine(imports, "My players (2).xlsx")));
            File.Delete(Path.Combine(imports, "My players (2).xlsx"));

            // Open Imports folder goes through the same opener
            Run(vm.OpenImportsFolderCommand.ExecuteAsync(null));
            Assert.Equal(Path.GetFullPath(imports), Path.GetFullPath(opened.Last()));

            // Getting started opens from the panel and closes again
            vm.ToggleGettingStartedCommand.Execute(null);
            Pump(1200);                                      // let the fade-in finish before the screenshot
            Assert.True(vm.ShowGettingStarted);
            Snap(w, "getting_started");
            vm.CloseGettingStartedCommand.Execute(null);
            Assert.False(vm.ShowGettingStarted);

            // Reload loads the new file (the sample cards) → Welcome hides
            vm.ReloadPlayerFileCommand.Execute(null);
            WaitIdle(vm);
            Assert.True(vm.HasPlayers);
            Assert.False(vm.ShowWelcome);
            Assert.Equal("", vm.WelcomeNote);
            Assert.False(panel.IsEffectivelyVisible);
            Assert.Contains(vm.Rows, r => r.Player.Name.StartsWith("Sample "));
        }
        finally
        {
            w?.Close();
            CsvPlayerLoader.RootOverride = null;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
        }
    }

    [AvaloniaFact]
    public void Sample_Players_Load_With_A_Banner_Are_Not_Remembered_And_Close_Back_To_Welcome()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_welcome_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1600, Height = 900 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            vm.OpenPathAsync = _ => Task.CompletedTask;
            Pump(800);
            Assert.True(vm.ShowWelcome);
            var sampleButton = w.GetVisualDescendants().OfType<Button>().First(b => b.Name == "WelcomeSampleButton");
            Assert.True(sampleButton.IsEffectivelyVisible);

            // Try it: the invented squad loads, the banner shows, Welcome hides
            sampleButton.Command!.Execute(null);
            WaitIdle(vm);
            Assert.True(vm.HasPlayers);
            Assert.True(vm.IsSampleData);
            Assert.False(vm.ShowWelcome);
            Assert.NotEmpty(vm.Rows);
            var banner = w.GetVisualDescendants().OfType<Border>().First(b => b.Name == "SampleBanner");
            Pump(200);
            Assert.True(banner.IsEffectivelyVisible);
            Snap(w, "sample_players");

            // Never remembered as the user's own file, and nothing was copied into Imports
            Assert.Null(AppSettings.Load().LastCsvPath);
            Assert.Empty(Directory.GetFiles(Path.Combine(root, "Imports")));

            // Close samples → back to Welcome
            vm.LeaveSamplePlayersCommand.Execute(null);
            Pump(200);
            Assert.False(vm.IsSampleData);
            Assert.False(vm.HasPlayers);
            Assert.True(vm.ShowWelcome);
            Assert.False(banner.IsEffectivelyVisible);

            // "Create my player file" from the banner also leaves the samples first
            sampleButton.Command!.Execute(null);
            WaitIdle(vm);
            Assert.True(vm.IsSampleData);
            Run(vm.CreatePlayerFileFromTemplateCommand.ExecuteAsync(null));
            Assert.False(vm.IsSampleData);
            Assert.True(vm.ShowWelcome);
            Assert.Contains("My players.xlsx", vm.WelcomeNote);
        }
        finally
        {
            w?.Close();
            CsvPlayerLoader.RootOverride = null;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
        }
    }

    [Fact]
    public void Shipped_Sample_Players_Are_The_Invented_Test_Squad()
    {
        // Both come from Tools/make_test_squad.py; regenerate together if they differ
        var shipped = File.ReadAllText(MainViewModel.SamplePlayersPath).Replace("\r\n", "\n");
        var fixture = File.ReadAllText(Path.Combine(FixturesDir(), "players_invented.csv")).Replace("\r\n", "\n");
        Assert.Equal(fixture, shipped);
        Assert.Equal(177, new CsvPlayerLoader().Load(MainViewModel.SamplePlayersPath).Count);
    }

    static string FixturesDir([System.Runtime.CompilerServices.CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");

    static void Run(Task t)
    {
        var sw = Stopwatch.StartNew();
        while (!t.IsCompleted && sw.Elapsed < TimeSpan.FromSeconds(30)) Pump(20);
        Assert.True(t.IsCompletedSuccessfully);
    }

    static void WaitIdle(MainViewModel vm)
    {
        var sw = Stopwatch.StartNew();
        Pump(300);
        while (vm.IsBusy && sw.Elapsed < TimeSpan.FromMinutes(3)) Pump(25);
        Pump(300);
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
        Directory.CreateDirectory("/tmp/efp_onboard_snaps");
        frame.Save(Path.Combine("/tmp/efp_onboard_snaps", name + ".png"));
    }
}
