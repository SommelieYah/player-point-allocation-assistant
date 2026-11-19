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

/// <summary>Overview header (name, role, After) stays visible when the scorecard is scrolled. Temp efp root.</summary>
[Collection("EngineGlobals")]
public class OverviewPinnedHeaderUiTests
{
    [AvaloniaFact]
    public void Header_Stays_Visible_When_Scrolled()
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_ov_" + Guid.NewGuid().ToString("N"), "efp");
        Directory.CreateDirectory(Path.Combine(root, "Imports"));
        File.Copy(Path.Combine(FixturesDir(), "players_invented.csv"), Path.Combine(root, "Imports", "players.csv"));
        CsvPlayerLoader.RootOverride = root;
        AppSettings.PathOverride = Path.Combine(root, "settings.json");
        UserRolesStore.PathOverride = Path.Combine(root, "roles.user.json");
        RoleRegistry.ClearUserRoles();
        int prevBoost = ProgressionEngine.ManagerBoost;

        MainWindow? w = null;
        try
        {
            w = new MainWindow { Width = 1750, Height = 700 };
            w.Show();
            var vm = (MainViewModel)w.DataContext!;
            WaitIdle(vm);
            vm.SelectNavItemCommand.Execute("CB");
            WaitIdle(vm);
            Assert.NotEmpty(vm.Rows);
            vm.SelectedRow = vm.Rows[0];
            WaitIdle(vm);

            var header = w.GetVisualDescendants().OfType<Border>().First(b => b.Name == "OverviewPinnedHeader");
            Assert.True(header.IsVisible);
            // Not inside the Overview scroll area
            Assert.DoesNotContain(header.GetVisualAncestors(), a => a is ScrollViewer);

            // Scroll the Overview content to the bottom: header keeps its on-screen position
            var before = header.TranslatePoint(new Point(0, 0), w)!.Value;
            var scroller = header.GetVisualParent()!.GetVisualChildren().OfType<ScrollViewer>().First();
            scroller.Offset = new Vector(0, scroller.Extent.Height);
            Pump();
            Assert.True(scroller.Offset.Y > 0, "overview should have content to scroll");
            var after = header.TranslatePoint(new Point(0, 0), w)!.Value;
            Assert.Equal(before.Y, after.Y, 1);

            var frame = w.CaptureRenderedFrame();
            if (frame != null)
            {
                var dir = Path.Combine(Path.GetTempPath(), "efp_f23_snaps");
                Directory.CreateDirectory(dir);
                frame.Save(Path.Combine(dir, "overview_pinned_header.png"));
            }
        }
        finally
        {
            w?.Close();
            RoleRegistry.ClearUserRoles();
            CsvPlayerLoader.RootOverride = null;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
            ProgressionEngine.ManagerBoost = prevBoost;
            try { Directory.Delete(Path.GetDirectoryName(root)!, recursive: true); } catch { }
        }
    }

    static void Pump()
    {
        for (int i = 0; i < 4; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    static void WaitIdle(MainViewModel vm)
    {
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
        while (vm.IsBusy && sw.Elapsed < TimeSpan.FromMinutes(3))
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(25);
        }
        Pump();
        Assert.False(vm.IsBusy);
    }

    static string FixturesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "Fixtures");
}
