# go-euc-tools

Small tools built by GO-EUC for end-user-computing research. Each tool lives in its own folder
with its own solution.

| Tool | What it does |
|---|---|
| [go-mark](go-mark/) | Frame marker overlay. Puts a counter and a clock on screen so a recording made inside a remote session and a recording made on the client can be lined up frame by frame. |
| [go-tint](go-tint/) | sRGB colour test pattern overlay. Puts a small ColorChecker-based pattern on screen to measure how colours survive a remote display protocol. |

Both overlays are Windows programs. Run them **inside** the session being measured. They are the
same size (320 x 128 pixels), so go-mark sits in the top right corner and go-tint in the bottom
right and they can run side by side.

## Download the latest build

Every push to `main` builds both tools for Windows x64 and publishes them as one artifact,
`go-euc-tools-win-x64` (go-mark.exe, go-tint.exe and SHA256SUMS.txt).

- In the browser: **Actions** > the latest *build* run > **Artifacts**.
- With the GitHub CLI: `gh run download --repo GO-EUC/go-euc-tools -n go-euc-tools-win-x64`

Artifacts are kept for 90 days. The executables are not code-signed, so Windows SmartScreen or
antivirus may warn about them.

## Build from source

Needs the .NET SDK (10). Each tool builds to a single self-contained executable:

```
dotnet publish go-mark/src/GoMark.csproj -c Release -r win-x64 -o artifacts
dotnet publish go-tint/src/GoTint.csproj -c Release -r win-x64 -o artifacts
```

The overlays only run on Windows, but `--help` and `--export` work anywhere, so the project also
builds and its image output can be checked on macOS or Linux.

## Readers and tests

Each tool has a Python reader in `reader/` that checks a recording against what the overlay draws.

```
pip install -r requirements.txt
python tests/check_render_sync.py     # the executables and the readers must draw the same image
```

## Adding a tool

Create a folder named after the tool with its own solution, add a publish step and the executable
to `.github/workflows/build.yml`, and add a row to the table above.
