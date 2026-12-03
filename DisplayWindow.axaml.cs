using Avalonia.Controls;
using Avalonia.Interactivity;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner;

/// <summary>Settings → Display…: edits the main window's display settings live (DataContext = MainViewModel).</summary>
public partial class DisplayWindow : Window
{
    public DisplayWindow()
    {
        InitializeComponent();
    }

    public DisplayWindow(MainViewModel vm) : this()
    {
        DataContext = vm;
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
