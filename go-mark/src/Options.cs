using System.Globalization;
using System.Reflection;

namespace GoMark;

public enum Corner { TopLeft, TopRight, BottomLeft, BottomRight }

public sealed record Options
{
    public Corner Corner { get; init; } = Corner.TopRight;
    public int Cell { get; init; } = 16;
    public int MaxFps { get; init; } = 60;
    public double Seconds { get; init; }            // 0 = run until stopped
    public string? StopFile { get; init; }
    public string LogPath { get; init; } = Path.Combine(Path.GetTempPath(), "go_mark_log.csv");
    public string? ExportPath { get; init; }
    public bool ShowConsole { get; init; }
    public bool ShowVersion { get; init; }

    /// <summary>The version stamped in at build time (-p:Version=...; 1.0.0 locally), plus the commit.</summary>
    public static string Version =>
        typeof(Options).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    public const string Help = """
        go-mark: frame marker overlay for aligning RDP host and client recordings.
        Run it INSIDE the remote session.

          --corner topleft|topright|bottomleft|bottomright   (default topright)
          --cell N          cell size in pixels, 4-64          (default 16)
          --max-fps N       highest update rate, 1-240         (default 60)
          --seconds N       stop after N seconds               (default: run until stopped)
          --stop-file PATH  stop when this file appears
          --log PATH        CSV of every marker drawn          (default %TEMP%\go_mark_log.csv)
          --export PATH     write one marker (frame 1234, clock 45678) as BMP and exit
          --console         open a console window showing progress (default: no window)
          --version         print the version and exit

        Without --console nothing is shown but the marker. Stop it with --seconds,
        --stop-file, Task Manager, or `taskkill /im go-mark.exe`. With --console,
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
                "--cell" => o with { Cell = Whole(name, v, 4, 64) },
                "--max-fps" => o with { MaxFps = Whole(name, v, 1, 240) },
                "--seconds" => o with { Seconds = Whole(name, v, 0, 86_400) },
                "--stop-file" => o with { StopFile = v },
                "--log" => o with { LogPath = v },
                "--export" => o with { ExportPath = v },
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

    private static int Whole(string name, string v, int min, int max) =>
        int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= min && n <= max
            ? n : throw new ArgumentException($"{name} must be a whole number from {min} to {max}");
}
