using System.Globalization;
using System.Reflection;

namespace GoTint;

public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight }

public sealed record Options
{
    public Corner Corner { get; init; } = Corner.BottomRight;
    public int Cell { get; init; } = 16;
    public int Margin { get; init; }
    public int Flip { get; init; }                  // 0 = static picture
    public int Seconds { get; init; }               // 0 = run until stopped
    public string? StopFile { get; init; }
    public string LogPath { get; init; } = Path.Combine(Path.GetTempPath(), "go_tint_log.csv");
    public string? ExportPath { get; init; }
    public string? ExportFlippedPath { get; init; }
    public bool ShowConsole { get; init; }
    public bool ShowVersion { get; init; }

    /// <summary>The version stamped in at build time (-p:Version=...; 1.0.0 locally), plus the commit.</summary>
    public static string Version =>
        typeof(Options).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    public const string Help = """
        go-tint: sRGB colour test pattern overlay for checking colour through RDP.
        Run it INSIDE the remote session. It is the same size as go-mark.exe (320 x 128
        pixels) and sits in the bottom right corner, so the two can run next to each other.

          --corner topleft|topright|bottomleft|bottomright   (default bottomright)
          --cell N          cell size in pixels, even, 4-64    (default 16, as go-mark)
                            the pattern is 20 x 8 cells
          --margin N        distance from the screen edge      (default 0)
          --flip N          swap between two pictures every N seconds, 1-3600
                            (default: static). Shows how colour settles after a change.
          --seconds N       stop after N seconds               (default: run until stopped)
          --stop-file PATH  stop when this file appears
          --log PATH        CSV of start and every swap        (default %TEMP%\go_tint_log.csv)
          --export PATH     write the pattern as BMP and exit
          --export-flipped PATH   write the swapped picture as BMP and exit
          --console         open a console window showing progress (default: no window)
          --version         print the version and exit

        Without --console nothing is shown but the pattern. Stop it with --seconds,
        --stop-file, Task Manager, or `taskkill /im go-tint.exe`. With --console,
        Ctrl+C also stops it.
        """;

    /// <summary>Returns null when help was asked for.</summary>
    public static Options? Parse(string[] args)
    {
        var o = new Options();
        for (int i = 0; i < args.Length; i++)
        {
            string name = args[i];
            if (name is "-h" or "--help" or "/?") return null;
            if (name == "--console") { o = o with { ShowConsole = true }; continue; }
            if (name == "--version") { o = o with { ShowVersion = true }; continue; }
            if (i + 1 >= args.Length) throw new ArgumentException($"{name} needs a value");
            string v = args[++i];
            o = name switch
            {
                "--corner" => o with { Corner = Named(v) },
                "--cell" => o with { Cell = EvenWhole(name, v, 4, 64) },
                "--margin" => o with { Margin = Whole(name, v, 0, 500) },
                "--flip" => o with { Flip = Whole(name, v, 1, 3600) },
                "--seconds" => o with { Seconds = Whole(name, v, 0, 86_400) },
                "--stop-file" => o with { StopFile = v },
                "--log" => o with { LogPath = v },
                "--export" => o with { ExportPath = v },
                "--export-flipped" => o with { ExportFlippedPath = v },
                _ => throw new ArgumentException($"unknown option {name}"),
            };
        }
        return o;
    }

    private static Corner Named(string v) => v.ToLowerInvariant() switch
    {
        "topleft" => Corner.TopLeft,
        "topright" => Corner.TopRight,
        "bottomleft" => Corner.BottomLeft,
        "bottomright" => Corner.BottomRight,
        _ => throw new ArgumentException($"unknown corner {v}"),
    };

    private static int EvenWhole(string name, string v, int min, int max) =>
        Whole(name, v, min, max) is var n && n % 2 == 0 ? n : throw new ArgumentException($"{name} must be even");

    private static int Whole(string name, string v, int min, int max) =>
        int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= min && n <= max
            ? n : throw new ArgumentException($"{name} must be a whole number from {min} to {max}");
}
