using System.Threading.Tasks;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Abstraction for platform file dialogs so the ViewModel stays testable.
/// </summary>
public interface IFilePickerService
{
    /// <summary>Open a CSV file picker. Returns full path or null if cancelled.</summary>
    Task<string?> PickCsvAsync();
}
