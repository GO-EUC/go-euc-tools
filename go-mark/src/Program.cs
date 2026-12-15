using System.Diagnostics;
using GoMark;

Options? options = null;
string? problem = null;
try { options = Options.Parse(args); }
catch (ArgumentException e) { problem = e.Message; }
if (options is null)
{
    ConsoleHost.Print(problem is null ? Options.Help : $"{problem}\n\n{Options.Help}", problem is not null);
    return problem is null ? 0 : 2;
}
if (options.ShowVersion)
{
    ConsoleHost.Print($"go-mark {Options.Version}", isError: false);
    return 0;
}
if (options.ShowConsole) ConsoleHost.Open();

try
{
    return Run(options);
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
{
    ConsoleHost.Print($"go-mark could not start: {e.Message}", isError: true);
    return 1;
}

static int Run(Options options)
{
    var marker = new Marker(options.Cell);
    if (options.ExportPath is not null)
    {
        marker.Draw(1234, 45678);
        marker.SaveBmp(options.ExportPath);
        return 0;
    }
    if (!OperatingSystem.IsWindows())
    {
        Console.Error.WriteLine("The overlay only runs on Windows (--export and --help work anywhere).");
        return 1;
    }

    var stop = false;
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop = true; };
    if (options.StopFile is not null) File.Delete(options.StopFile);

    using var log = new StreamWriter(options.LogPath) { AutoFlush = true };   // opened first, so a bad path fails early; flushed per line so a kill loses nothing
    log.WriteLine("frame,clock_ms");
    using var overlay = new Overlay(marker, options.Corner);
    Console.WriteLine($"marker x={overlay.X} y={overlay.Y} size={marker.Width}x{marker.Height}, " +
                      $"screen {overlay.ScreenWidth}x{overlay.ScreenHeight}");
    Console.WriteLine("running; stop with Ctrl+C" +
                      (options.StopFile is null ? "" : $" or by creating {options.StopFile}"));

    var clock = Stopwatch.StartNew();
    double interval = 1000.0 / options.MaxFps, due = 0, lastHousekeeping = 0;
    int frames = 0;
    while (!stop && !overlay.CloseRequested && (options.Seconds == 0 || clock.Elapsed.TotalSeconds < options.Seconds))
    {
        do Overlay.WaitForComposition();
        while (clock.Elapsed.TotalMilliseconds < due - 2);
        double now = clock.Elapsed.TotalMilliseconds;
        due = Math.Max(due + interval, now);

        frames++;
        int ms = (int)(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() & 0xFFFF);
        marker.Draw(frames, ms);
        overlay.Present();
        log.WriteLine($"{frames},{ms}");

        if (now - lastHousekeeping > 500)
        {
            overlay.KeepOnTop();
            if (options.StopFile is not null && File.Exists(options.StopFile)) stop = true;
            lastHousekeeping = now;
        }
    }

    double took = clock.Elapsed.TotalSeconds;
    Console.WriteLine($"drew {frames} markers in {took:F1}s ({frames / Math.Max(took, 0.001):F1} per second); " +
                      $"log: {options.LogPath}");
    return 0;
}
