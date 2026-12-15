# go-tint

sRGB colour test pattern overlay for checking how colours survive a remote display protocol.

It draws a small, fixed pattern of colours with known sRGB values, 320 x 128 pixels (the same size
as go-mark). A recording of the client screen can then be compared with the values that were drawn.

## Pattern

36 patches, 12 across and 3 down, inside a one-cell mid-grey border. Drawn in sRGB, 8-bit, full range.

| Patches | Content |
|---|---|
| 1-24 | X-Rite ColorChecker Classic 24, as the commonly published sRGB values |
| 25-30 | red, green, blue, cyan, magenta, yellow at full strength (stress chroma detail) |
| 31-36 | grey steps 0, 16, 64, 128, 235, 255 (show a limited/full range mismatch or clipping) |

For testing a display pipeline the exact chart values matter less than the drawn values, which are
what the reader compares against.

## Run

Inside the remote session:

```
go-tint.exe                       # bottom right corner, runs until stopped
go-tint.exe --seconds 60
go-tint.exe --flip 2              # swap between two pictures every 2 seconds
go-tint.exe --help
```

There is no window other than the pattern. Stop it with `--seconds`, `--stop-file`, Task Manager or
`taskkill /im go-tint.exe`. `--console` opens a console window; Ctrl+C then stops it.

| Option | Default | |
|---|---|---|
| `--corner` | `bottomright` | `topleft`, `topright`, `bottomleft`, `bottomright` |
| `--cell` | 16 | cell size in pixels, even, 4-64 (the pattern is 20 x 8 cells) |
| `--margin` | 0 | distance from the screen edge |
| `--flip` | static | swap between two pictures every N seconds, to see how colour settles after a change |
| `--seconds` | until stopped | |
| `--stop-file` | | stop when this file appears |
| `--log` | `%TEMP%\go_tint_log.csv` | start time and every swap |
| `--export`, `--export-flipped` | | write the pattern as a BMP and exit (works on any OS) |
| `--console` | off | show a console window |
| `--version` | | print the version and exit |

## Read a recording

```
python reader/go_tint.py --read client.mp4 [--at X,Y] [--cell 16]
```

Reports the colour difference (CIEDE2000) against the drawn values, overall and per group, the
worst patches, whether the grey steps are crushed or lifted, and, when `--flip` was used, the error by
time since each swap. Below about 1 the difference is not visible; 2-3 is noticeable side by side;
above 5 is clearly a different colour. The pattern is assumed in the bottom right corner unless
`--at` is given. Without `--read` it writes example images to `results/go-tint/` and runs a self-test.

## Notes

- It covers 2% of a 1080p screen. If that affects the workload, use a smaller `--cell`.
- In the bottom right it covers the taskbar clock; use `--margin` or another `--corner` if needed.
- Use 100% display scaling. If the session uses HDR or automatic colour management, the colours may
  already differ before the remote display protocol is involved.
- It has no frame counter, so it measures colour against the drawn values, not against a host recording.
- Exit codes: 0 when it stopped normally (`--seconds`, `--stop-file`, Ctrl+C, or `taskkill` without
  `/f`), 1 when it could not start (for example the folder of `--log` or `--stop-file` does not exist),
  2 for a bad option. Started without a console (from a shortcut or a task), help and errors appear in
  a message box that waits for a click.
- Windows only. Not code-signed.
