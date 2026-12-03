using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Position menu (left rail): ↑/↓ move between pills and open roles, ←/→ collapse/expand groups, Tab jumps
/// to the player list (↑/↓ move between players without popping up the card) and Shift+Tab jumps back.
/// Right-click → Move to Archived / Restore moves roles into an "Archived" group at the bottom.
/// </summary>
[Collection("EngineGlobals")]
public class RoleNavKeyboardUiTests
{
    [AvaloniaFact]
    public void Arrow_Keys_Move_Through_The_Position_Menu_And_Collapse_Groups()
    {
        RunWithSamples((w, vm) =>
        {
            Button Pill(string id) => NavButtons(w).Single(b => ((RoleNavNode)b.DataContext!).Id == id);
            RoleNavNode Node(string id) => vm.RoleNavGroups.Single(n => n.Id == id);

            Pill("All").Focus(NavigationMethod.Tab);
            Pump(100);
            Press(w, Key.Down, PhysicalKey.ArrowDown);              // All → Shrtlst (opens it)
            Pump(300);
            Assert.Equal("Shortlist", vm.SelectedMethodology);
            Assert.Equal("Shortlist", FocusedNode(w)?.Id);

            Press(w, Key.Down, PhysicalKey.ArrowDown);              // → First23 group header (focus only)
            Press(w, Key.Down, PhysicalKey.ArrowDown);              // → GK group header
            Pump(200);
            Assert.Equal("nav:GK", FocusedNode(w)?.Id);
            Assert.Equal("Shortlist", vm.SelectedMethodology);      // a group header doesn't change the view

            Press(w, Key.Right, PhysicalKey.ArrowRight);            // expand GK
            Pump(200);
            Assert.True(Node("nav:GK").IsExpanded);
            Press(w, Key.Down, PhysicalKey.ArrowDown);              // → GK role, opens it
            Pump(400);
            Assert.Equal("GK", vm.SelectedMethodology);
            Assert.Equal("GK", FocusedNode(w)?.Id);

            Press(w, Key.Left, PhysicalKey.ArrowLeft);              // from a role: collapse its group
            Pump(300);
            Assert.False(Node("nav:GK").IsExpanded);
            Assert.Equal("nav:GK", FocusedNode(w)?.Id);
            Assert.Equal("GK", vm.SelectedMethodology);

            Press(w, Key.Up, PhysicalKey.ArrowUp);                  // back up to the First23 header
            Pump(200);
            Assert.Equal("nav:First23", FocusedNode(w)?.Id);
        });
    }

    [AvaloniaFact]
    public void Tab_Moves_Arrow_Keys_To_The_Player_List_And_Shift_Tab_Back()
    {
        RunWithSamples((w, vm) =>
        {
            var pill = NavButtons(w).Single(b => ((RoleNavNode)b.DataContext!).Id == "All");
            pill.Focus(NavigationMethod.Tab);
            vm.SelectNavItemCommand.Execute("All");
            Pump(300);

            Press(w, Key.Tab, PhysicalKey.Tab);
            Pump(200);
            var grid = w.GetVisualDescendants().OfType<DataGrid>().First(g => g.Name == "PlayerGrid");
            Assert.True(IsWithin(w.FocusManager?.GetFocusedElement() as Visual, grid), "Tab from the menu should focus the player list");

            Press(w, Key.Down, PhysicalKey.ArrowDown);
            Press(w, Key.Down, PhysicalKey.ArrowDown);
            Pump(500);
            Assert.NotNull(vm.SelectedRow);
            var picked = vm.SelectedRow;
            Press(w, Key.Down, PhysicalKey.ArrowDown);
            Pump(400);
            Assert.NotSame(picked, vm.SelectedRow);

            Press(w, Key.Tab, PhysicalKey.Tab, RawInputModifiers.Shift);
            Pump(300);
            Assert.Equal("All", FocusedNode(w)?.Id);               // back on the menu's selected pill

        });
    }

    [AvaloniaFact]
    public void Archived_Roles_Move_To_The_Bottom_Group_And_Back()
    {
        RunWithSamples((w, vm) =>
        {
            RoleNavNode? Group(string id) => vm.RoleNavGroups.SingleOrDefault(n => n.Id == id);
            Assert.Null(Group("nav:Archived"));                     // no group until something is archived

            vm.ArchiveRoleCommand.Execute("CB");
            vm.ArchiveRoleCommand.Execute("pool:AMF");              // from the Pools group too
            Pump(200);
            var archived = Group("nav:Archived")!;
            Assert.Same(vm.RoleNavGroups.Last(), archived);         // at the bottom
            Assert.Equal(new[] { "CB", "AMF" }.OrderBy(x => x), archived.Children.Select(c => c.Id).OrderBy(x => x));
            Assert.All(archived.Children, c => Assert.True(c.IsArchived));
            Assert.DoesNotContain(Group("nav:DEF")!.Children, c => c.Id == "CB");
            Assert.DoesNotContain(Group("nav:Pools")!.Children, c => c.Id is "pool:CB" or "pool:AMF");
            Assert.Contains("CB", vm.ArchivedRoles);

            // Saved: a fresh load of the settings file keeps the list
            Assert.Contains("CB", AppSettings.Load().ArchivedRoles);

            // First 23 editor, every-role mode: every starter role except GK is listed once; archived ones
            // sit in an "Archived" section at the bottom of their box
            vm.AutoBestUsePositions = false;
            var options = vm.AutoBestDefRoleOptions.Concat(vm.AutoBestMidRoleOptions).Concat(vm.AutoBestAttRoleOptions).ToList();
            var starters = RoleRegistry.All.Where(r => !r.IsSub && r.Position != "GK").Select(r => r.Name);
            Assert.Equal(starters.OrderBy(x => x), options.Select(o => o.Role).OrderBy(x => x));
            Assert.Contains(vm.AutoBestAttRoleOptions, o => o.Role == "CF-Touch");
            Assert.Contains(vm.AutoBestDefRoleOptions, o => o.Role == "LB-Off");
            var cb = vm.AutoBestDefRoleOptions.Last();
            Assert.Equal("CB", cb.Role);
            Assert.Equal("Archived", cb.Header);
            Assert.Equal("Archived", vm.AutoBestMidRoleOptions.Last().Header);   // AMF
            Assert.Equal("AMF", vm.AutoBestMidRoleOptions.Last().Role);

            // An archived role still opens from the Archived group
            vm.SelectNavItemCommand.Execute("CB");
            Pump(300);
            Assert.Equal("CB", vm.SelectedMethodology);
            Assert.True(archived.Children.Single(c => c.Id == "CB").IsSelected);

            vm.RestoreRoleCommand.Execute("CB");
            vm.RestoreRoleCommand.Execute("AMF");
            Pump(200);
            Assert.Null(Group("nav:Archived"));
            Assert.Contains(Group("nav:DEF")!.Children, c => c.Id == "CB");
            Assert.Equal("CB", vm.AutoBestDefRoleOptions.First().Role);          // back at the top of DEF
            Assert.Equal("Centre-backs", vm.AutoBestDefRoleOptions.First().Header);
            Assert.Contains(Group("nav:Pools")!.Children, c => c.Id == "pool:AMF");
            Assert.Empty(AppSettings.Load().ArchivedRoles);
        });
    }

    // ---------- helpers ----------

    static List<Button> NavButtons(Window w) =>
        w.GetVisualDescendants().OfType<ItemsControl>().First(i => i.Name == "RoleNavList")
            .GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible && b.DataContext is RoleNavNode)
            .ToList();

    static RoleNavNode? FocusedNode(Window w) =>
        (w.FocusManager?.GetFocusedElement() as Visual)?.FindAncestorOfType<Button>(includeSelf: true)?.DataContext as RoleNavNode;

    static bool IsWithin(Visual? v, Visual ancestor)
    {
        for (; v != null; v = v.GetVisualParent())
            if (ReferenceEquals(v, ancestor)) return true;
        return false;
    }

    static void Press(Window w, Key key, PhysicalKey physical, RawInputModifiers mods = RawInputModifiers.None)
    {
        w.KeyPress(key, mods, physical, null);
        w.KeyRelease(key, mods, physical, null);
        Pump(20);
    }

    static void RunWithSamples(Action<MainWindow, MainViewModel> body)
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_nav_" + Guid.NewGuid().ToString("N"), "efp");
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
            Pump(800);
            vm.TrySamplePlayersCommand.Execute(null);
            var sw = Stopwatch.StartNew();
            Pump(500);
            while (vm.IsBusy && sw.Elapsed < TimeSpan.FromMinutes(3)) Pump(50);
            Pump(500);
            Assert.NotEmpty(vm.Rows);
            body(w, vm);
        }
        finally
        {
            w?.Close();
            CsvPlayerLoader.RootOverride = null;
            AppSettings.PathOverride = null;
            UserRolesStore.PathOverride = null;
            try { Directory.Delete(Path.GetDirectoryName(root)!, recursive: true); } catch { }
        }
    }

    static void Pump(int ms)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); }
    }
}
