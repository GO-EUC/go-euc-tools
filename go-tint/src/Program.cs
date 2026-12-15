using System.Diagnostics;
using GoTint;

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
    ConsoleHost.Print($"go-tint {Options.Version}", isError: false);
    return 0;
}
if (options.ShowConsole) ConsoleHost.Open();

try
{
    return Run(options);
}
catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
{
    ConsoleHost.Print($"go-tint could not start: {e.Message}", isError: true);
    return 1;
}

static int Run(Options options)
{
    var pattern = new Pattern(options.Cell);
    if (options.ExportPath is not null || options.ExportFlippedPath is not null)
    {
        if (options.ExportPath is not null) { pattern.Draw(false); pattern.SaveBmp(options.ExportPath); }
        if (options.ExportFlippedPath is not null) { pattern.Draw(true); pattern.SaveBmp(options.ExportFlippedPath); }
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

    using var log = new StreamWriter(options.LogPath) { AutoFlush = true };   // opened first, so a bad path fails early
    log.WriteLine("utc_ms,state");
    pattern.Draw(false);
    using var overlay = new Overlay(pattern.Width, pattern.Height, pattern.Pixels, options.Corner, options.Margin);
    overlay.Present();
    log.WriteLine($"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()},0");
    Console.WriteLine($"colour pattern x={overlay.X} y={overlay.Y} size={pattern.Width}x{pattern.Height}, " +
                      $"cell {pattern.Cell}px, screen {overlay.ScreenWidth}x{overlay.ScreenHeight}");
    Console.WriteLine("running; stop with Ctrl+C" +
                      (options.StopFile is null ? "" : $" or by creating {options.StopFile}"));

    var clock = Stopwatch.StartNew();
    double nextFlip = options.Flip > 0 ? options.Flip * 1000.0 : double.MaxValue, lastHousekeeping = 0;
    bool flipped = false;
    int swaps = 0;
    while (!stop && !overlay.CloseRequested && (options.Seconds == 0 || clock.Elapsed.TotalSeconds < options.Seconds))
    {
        Thread.Sleep(10);
        Overlay.PumpMessages();
        double now = clock.Elapsed.TotalMilliseconds;
        if (now >= nextFlip)
        {
            flipped = !flipped;
            pattern.Draw(flipped);
            overlay.Present();
            swaps++;
            log.WriteLine($"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()},{(flipped ? 1 : 0)}");
            nextFlip += options.Flip * 1000.0;
        }
        if (now - lastHousekeeping > 500)
        {
            overlay.KeepOnTop();
            if (options.StopFile is not null && File.Exists(options.StopFile)) stop = true;
            lastHousekeeping = now;
        }
    }

    Console.WriteLine($"ran {clock.Elapsed.TotalSeconds:F1}s, {swaps} picture swaps; log: {options.LogPath}");
    return 0;
}
