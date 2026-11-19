using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace eFootballProgressionPlanner.Services;

public sealed class AvaloniaFilePickerService : IFilePickerService
{
    private readonly Window _window;

    public AvaloniaFilePickerService(Window window)
    {
        _window = window;
    }

    public async Task<string?> PickCsvAsync()
    {
        var imports = CsvPlayerLoader.GetImportsDirectory();
        IStorageFolder? start = null;
        try
        {
            start = await _window.StorageProvider.TryGetFolderFromPathAsync(imports);
        }
        catch
        {
            // ignore — picker still works without a start folder
        }

        var files = await _window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Load eFootball player file",
            AllowMultiple = false,
            SuggestedStartLocation = start,
            FileTypeFilter = new List<FilePickerFileType>
            {
                new("Player data (*.csv;*.xls;*.xlsx;*.ods)") { Patterns = new[] { "*.csv", "*.xls", "*.xlsx", "*.ods" } },
                new("All files") { Patterns = new[] { "*.*" } }
            }
        });

        var file = files?.FirstOrDefault();
        if (file == null) return null;

        // Prefer local path when available
        return file.TryGetLocalPath() ?? file.Path.LocalPath;
    }
}

/// <summary>No-op picker for unit tests / headless runs.</summary>
public sealed class NullFilePickerService : IFilePickerService
{
    public Task<string?> PickCsvAsync() => Task.FromResult<string?>(null);
}
