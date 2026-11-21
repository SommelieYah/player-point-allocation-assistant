using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using eFootballProgressionPlanner.Domain.Roles;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.Services;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Accessibility guards (see Docs/DEVELOPERS.md → Accessibility):
/// - screen readers: every visible control a user can act on has a real spoken name (not empty and not
///   a type name such as "Avalonia.Controls.StackPanel"), in the main window, Settings and the Role editor;
/// - keyboard: Tab reaches the search box, the table and the Overview's controls, and the arrow keys
///   select rows in the table;
/// - contrast: theme text colours reach WCAG AA (4.5:1) on every background, and no text is dimmed
///   below the opacity that still passes.
/// </summary>
[Collection("EngineGlobals")]
public class AccessibilityTests
{
    // ---------- screen readers ----------

    [AvaloniaFact]
    public void Every_Control_Has_A_Spoken_Name()
    {
        RunWithSamples((w, vm) =>
        {
            var problems = new List<string>();
            problems.AddRange(Unnamed(w, "main window"));
            vm.SelectedRow = vm.Rows.First();
            Pump(800);
            problems.AddRange(Unnamed(w, "main window, row selected"));

            var settings = new SettingsWindow(new SettingsViewModel(vm)) { Width = 760, Height = 900 };
            settings.Show();
            Pump(500);
            problems.AddRange(Unnamed(settings, "Settings"));
            settings.Close();

            var editor = new RoleEditorWindow(new RoleEditorViewModel(vm.Rows.Select(r => r.Player).Distinct().ToList(), "CB"))
                { Width = 1440, Height = 1000 };
            editor.Show();
            Pump(1500);
            problems.AddRange(Unnamed(editor, "Role editor"));
            editor.Close();

            Assert.True(problems.Count == 0, "Controls a screen reader can't name:\n" + string.Join("\n", problems.Distinct()));
        });
    }

    static IEnumerable<string> Unnamed(Window win, string where)
    {
        foreach (var c in win.GetVisualDescendants().OfType<Control>())
        {
            if (!c.IsEffectivelyVisible || c is RepeatButton) continue;   // scroll-bar parts are announced by the scroll bar
            if (c is not (Button or ToggleButton or TextBox or ComboBox or CheckBox or NumericUpDown or AutoCompleteBox or Slider or TabItem))
                continue;
            var name = ControlAutomationPeer.CreatePeerForElement(c).GetName();
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Avalonia.", StringComparison.Ordinal))
                yield return $"  {where}: {c.GetType().Name} {(string.IsNullOrEmpty(c.Name) ? "" : "#" + c.Name)} " +
                             $"(tooltip: {ToolTip.GetTip(c) ?? "-"}) → \"{name}\"";
        }
    }

    // ---------- keyboard ----------

    [AvaloniaFact]
    public void Keyboard_Reaches_Search_Table_And_Overview_And_Arrows_Select_Rows()
    {
        RunWithSamples((w, vm) =>
        {
            var grid = w.GetVisualDescendants().OfType<DataGrid>().First(g => g.Name == "PlayerGrid");
            grid.Focus();
            Pump(100);
            Press(w, Key.Down, PhysicalKey.ArrowDown);
            Press(w, Key.Down, PhysicalKey.ArrowDown);
            Pump(400);
            Assert.NotNull(vm.SelectedRow);

            var reached = new List<string>();
            for (int i = 0; i < 150; i++)
            {
                Press(w, Key.Tab, PhysicalKey.Tab);
                Pump(10);
                if (w.FocusManager?.GetFocusedElement() is Control f)
                    reached.Add(ControlAutomationPeer.CreatePeerForElement(f).GetName() + "|" + f.Name);
            }
            Assert.Contains(reached, r => r.EndsWith("|SearchBox"));
            Assert.Contains(reached, r => r.EndsWith("|PlayerGrid"));
            Assert.Contains(reached, r => r.StartsWith("Calculate|"));               // Overview: training plan
            Assert.Contains(reached, r => r.StartsWith("One level more of "));       // Overview: level buttons
        });
    }

    static void Press(Window w, Key key, PhysicalKey physical)
    {
        w.KeyPress(key, RawInputModifiers.None, physical, null);
        w.KeyRelease(key, RawInputModifiers.None, physical, null);
    }

    // ---------- contrast ----------

    [Fact]
    public void Theme_Text_Colours_Reach_WCAG_AA_On_Every_Background()
    {
        var theme = File.ReadAllText(Path.Combine(ProjectDir(), "Themes", "AppTheme.axaml"));
        string Color(string key) => Regex.Match(theme, $"<Color x:Key=\"{Regex.Escape(key)}\">(#[0-9A-Fa-f]{{6}})</Color>").Groups[1].Value;
        var backgrounds = new[] { Color("BackgroundPrimary"), Color("BackgroundSecondary"), Color("BackgroundTertiary"), "#232736" /* row hover */, "#1F2230" /* tooltip */ };
        foreach (var text in new[] { "TextPrimary", "TextMuted", "TextFaint", "Color.Accent", "Color.Info", "Color.DiagRed", "Color.DiagGreen" })
            foreach (var bg in backgrounds)
            {
                double ratio = Contrast(Color(text), bg);
                Assert.True(ratio >= 4.5, $"{text} on {bg}: {ratio:F2}:1 (needs 4.5)");
            }
    }

    [Fact]
    public void No_Text_Is_Dimmed_Below_A_Readable_Opacity()
    {
        // TextPrimary at 55% opacity on the panel colour is 5.0:1; 50% drops to 4.3:1
        foreach (var file in new[] { "MainWindow.axaml", "SettingsWindow.axaml", "RoleEditorWindow.axaml" })
        {
            var xaml = File.ReadAllText(Path.Combine(ProjectDir(), file));
            foreach (Match m in Regex.Matches(xaml, @"<TextBlock\b[^<>]*?\bOpacity=""(0?\.\d+)"""))
            {
                double op = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                Assert.True(op >= 0.55, $"{file}: a TextBlock with Opacity {op} (min 0.55)");
            }
        }
    }

    static double Contrast(string a, string b)
    {
        static double Lum(string hex)
        {
            double Ch(int i)
            {
                double v = int.Parse(hex.Substring(1 + i * 2, 2), NumberStyles.HexNumber) / 255.0;
                return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Ch(0) + 0.7152 * Ch(1) + 0.0722 * Ch(2);
        }
        double la = Lum(a), lb = Lum(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    // ---------- helpers ----------

    static void RunWithSamples(Action<MainWindow, MainViewModel> body)
    {
        var root = Path.Combine(Path.GetTempPath(), "efp_a11y_" + Guid.NewGuid().ToString("N"), "efp");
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
        }
    }

    static void Pump(int ms)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); }
    }

    static string ProjectDir([CallerFilePath] string thisFile = "") =>
        Path.GetDirectoryName(Path.GetDirectoryName(thisFile)!)!;
}
