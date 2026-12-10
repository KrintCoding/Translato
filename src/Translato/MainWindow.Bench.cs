#if TESTBUILD
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Translato;

public sealed partial class MainWindow
{
    private static readonly string[] BenchTags = ["translation", "appearance", "ocr", "hotkeys", "settings", "home"];

    private async void StartBench()
    {
        if (Environment.GetEnvironmentVariable("TRANSLATO_BENCH") is not { Length: > 0 } path) return;
        int rounds = int.TryParse(Environment.GetEnvironmentVariable("TRANSLATO_BENCH_ROUNDS"), out var r) ? r : 6;
        var rows = new List<string> { "round,page,navigate_ms,loaded_ms,first_frame_ms,max_stall_ms,working_set_mb" };
        var started = new TaskCompletionSource();
        EventHandler<object>? first = null;
        first = (_, _) => { CompositionTarget.Rendering -= first; started.TrySetResult(); };
        CompositionTarget.Rendering += first;
        await started.Task;
        rows.Add(FormattableString.Invariant($"0,startup,0,0,{(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds:0.0},0,0"));
        await Task.Delay(3000);
        for (int round = 1; round <= rounds; round++)
            foreach (var tag in BenchTags)
            {
                var m = await Measure(tag);
                rows.Add($"{round},{tag},{m},{Environment.WorkingSet / 1048576}");
                await Task.Delay(500);
            }
        File.WriteAllLines(path, rows);
        App.Current.Quit();
    }

    private async Task<string> Measure(string tag)
    {
        double loaded = -1, frame = -1, stall = 0, last = 0;
        var sw = Stopwatch.StartNew();
        double Now() => sw.Elapsed.TotalMilliseconds;
        EventHandler<object> tick = (_, _) =>
        {
            double t = Now();
            if (loaded >= 0 && frame < 0) frame = t;
            stall = Math.Max(stall, t - last);
            last = t;
        };
        CompositionTarget.Rendering += tick;
        Microsoft.UI.Xaml.Navigation.NavigatedEventHandler navigated = (_, e) =>
        {
            if (e.Content is not FrameworkElement page) return;
            RoutedEventHandler? onLoaded = null;
            onLoaded = (_, _) => { page.Loaded -= onLoaded; loaded = Now(); };
            page.Loaded += onLoaded;
        };
        NavFrame.Navigated += navigated;
        sw.Restart();
        Navigate(tag);
        double call = Now();
        while (Now() < 700) await Task.Delay(15);
        CompositionTarget.Rendering -= tick;
        NavFrame.Navigated -= navigated;
        return FormattableString.Invariant($"{call:0.0},{loaded:0.0},{frame:0.0},{stall:0.0}");
    }
}
#endif
