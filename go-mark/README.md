# go-mark

Frame marker overlay for aligning two recordings of the same remote session: one made on the host
(inside the session) and one made on the client.

It draws a small marker, 320 x 128 pixels, that changes with every redraw. Both recordings capture
it, so frames with the same marker value show the same moment.

## Marker

Four rows of 16 squares (white = 1, left = highest bit), inside a white margin and a black outline:

| Row | Content |
|---|---|
| 1 | sync pattern `1010...` (sets the black/white threshold) |
| 2 | frame counter (wraps at 65536) |
| 3 | host clock in milliseconds, modulo 65536 |
| 4 | CRC-16 of rows 2 and 3 (rejects a half-updated or damaged marker) |

Large squares survive video compression and scaling far better than a QR code of the same size.

## Run

Inside the remote session:

```
go-mark.exe                       # runs until stopped
go-mark.exe --seconds 60          # stops itself after 60 seconds
go-mark.exe --stop-file C:\temp\stop.txt --max-fps 30
go-mark.exe --help
```

There is no window other than the marker. Stop it with `--seconds`, `--stop-file`, Task Manager or
`taskkill /im go-mark.exe`. `--console` opens a console window with progress; Ctrl+C then stops it.

| Option | Default | |
|---|---|---|
| `--corner` | `topright` | `topleft`, `topright`, `bottomleft`, `bottomright` |
| `--cell` | 16 | cell size in pixels, 4-64 |
| `--max-fps` | 60 | highest update rate, 1-240 |
| `--seconds` | until stopped | |
| `--stop-file` | | stop when this file appears |
| `--log` | `%TEMP%\go_mark_log.csv` | every marker drawn (frame, clock); written line by line |
| `--export` | | write one marker as a BMP and exit (works on any OS) |
| `--console` | off | show a console window |
| `--version` | | print the version and exit |

The marker redraws once per desktop composition and the counter goes up by one per redraw. At start
it prints where it is (`x`, `y`, size), which you need for reading the recordings.

## Read a recording

```
python reader/go_mark.py --read client.mp4 --at X,Y [--cell 16]
```

Reports how many frames were read, rejected, repeated, skipped, or went backwards. Without
`--read` it writes example images to `results/go-mark/` and tests how well the marker survives
H.264 compression and scaling.

## Notes

- Run it inside the session being measured, for the whole recording, in the same position and at the
  same scale on both sides. Use 100% display scaling and full-screen recordings.
- It keeps the screen changing, which costs some bandwidth and CPU. Keep it identical across
  scenarios and measure the effect once with and without it.
- Exit codes: 0 when it stopped normally (`--seconds`, `--stop-file`, Ctrl+C, or `taskkill` without
  `/f`), 1 when it could not start (for example the folder of `--log` or `--stop-file` does not exist),
  2 for a bad option. Started without a console (from a shortcut or a task), help and errors appear in
  a message box that waits for a click.
- Windows only. Not code-signed.
