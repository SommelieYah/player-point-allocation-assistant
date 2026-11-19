using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner;

/// <summary>Gear → Settings…; folder picking and "Open folder" need the window (TopLevel), so they live here.</summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
    }

    public SettingsWindow(SettingsViewModel vm) : this()
    {
        DataContext = vm;
        vm.CloseRequested += (_, _) => Close();
    }

    SettingsViewModel? Vm => DataContext as SettingsViewModel;

    private async void OnBrowseDataFolder(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        try
        {
            IStorageFolder? start = null;
            var current = string.IsNullOrWhiteSpace(vm.DataFolder) ? vm.CurrentRoot : vm.DataFolder;
            if (Directory.Exists(current))
                start = await StorageProvider.TryGetFolderFromPathAsync(current);
            var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Choose your efp data folder (contains Imports)",
                AllowMultiple = false,
                SuggestedStartLocation = start,
            });
            var path = picked.FirstOrDefault()?.TryGetLocalPath();
            if (!string.IsNullOrEmpty(path))
                vm.DataFolder = path;
        }
        catch
        {
            // picker unavailable (e.g. headless): leave the box as is
        }
    }

    private void OnOpenDataFolder(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        var path = !string.IsNullOrWhiteSpace(vm.DataFolder) && Directory.Exists(vm.DataFolder)
            ? vm.DataFolder
            : vm.CurrentRoot;
        _ = OpenFolderAsync(path);
    }

    private async void OnOpenSettingsFile(object? sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        try
        {
            vm.EnsureSettingsFileExists();
            await Launcher.LaunchFileInfoAsync(new FileInfo(vm.SettingsFile));
        }
        catch
        {
            // nothing to open with on this platform
        }
    }

    private void OnOpenLogsFolder(object? sender, RoutedEventArgs e)
    {
        if (Vm is { } vm) _ = OpenFolderAsync(vm.LogsFolder);
    }

    async Task OpenFolderAsync(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
        }
        catch
        {
            // nothing to open with on this platform
        }
    }
}
