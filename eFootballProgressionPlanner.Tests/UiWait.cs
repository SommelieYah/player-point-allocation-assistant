using System.Diagnostics;
using Avalonia.Threading;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner.Tests;

/// <summary>
/// Waits for the main window to finish what it's doing: no build running, none queued, and no filter-change
/// rebuild waiting out its delay (<see cref="MainViewModel.HasPendingWork"/>), steady for a few dispatcher
/// rounds so work posted by the last job has started too. Replaces fixed pauses (the old 1.5 s settle).
/// </summary>
internal static class UiWait
{
    public static void Idle(MainViewModel vm, TimeSpan? timeout = null)
    {
        var limit = timeout ?? TimeSpan.FromMinutes(3);
        var sw = Stopwatch.StartNew();
        int quiet = 0;
        while (sw.Elapsed < limit)
        {
            Dispatcher.UIThread.RunJobs();
            if (vm.HasPendingWork)
            {
                quiet = 0;
                Thread.Sleep(10);
                continue;
            }
            if (++quiet >= 4) break;
            Thread.Sleep(5);
        }
        Dispatcher.UIThread.RunJobs();
        Assert.False(vm.HasPendingWork, $"main window still busy after {limit}");
    }
}
