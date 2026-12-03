using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using eFootballProgressionPlanner.Models;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Window tests share allocations (MainViewModel.SharedAllocations): every test opens a main window that
/// plans the same invented squad, and re-planning it took ~6 s per window. Results are keyed by every input,
/// so a test that changes a role, the boost or the scoring model gets fresh ones.
/// </summary>
static class SharedAllocationsSetup
{
    [ModuleInitializer]
    internal static void Enable() => MainViewModel.SharedAllocations = new ConcurrentDictionary<string, ProgressionResult>();
}
