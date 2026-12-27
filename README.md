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

## Download a release

Each release has five assets with fixed names:

| Asset | |
|---|---|
| `go-mark.exe`, `go-tint.exe` | the overlays (Windows); the version is stamped into them (`go-mark.exe --version`, or the file's properties in Explorer) |
| `go_mark.py`, `go_tint.py` | the Python readers of the same commit (`decode()` / `render()` of the marker, the colour pattern reader), so a recording is decoded with the reader that matches the overlay that drew it. They need `numpy` and `opencv-python-headless` (`go_tint.py` also `scikit-image`), see `requirements.txt` |
| `SHA256SUMS.txt` | `sha256sum` format, one `<sha256>  <file>` line per asset above (LF line endings) |

```
gh release download --repo GO-EUC/go-euc-tools --pattern '*.exe' --pattern '*.py' --pattern SHA256SUMS.txt
sha256sum -c SHA256SUMS.txt
```

A consumer that needs only some assets downloads those plus `SHA256SUMS.txt` and checks just those lines
(`sha256sum -c --ignore-missing SHA256SUMS.txt`).

Without a tag this downloads the latest release; add the tag (`gh release download v26.12.1 ...`) to
pin a version, which is what automation such as a benchmark framework should do.

The executables are not code-signed, so Windows SmartScreen or antivirus may warn about them.

### Downloading from another repository's workflow

This repository is private, so the `GITHUB_TOKEN` of a workflow in another repository cannot read
its releases. Give that workflow a token with read-only access to this repository's contents: a
fine-grained personal access token or a GitHub App installation token, with **Contents: Read-only**
on `GO-EUC/go-euc-tools` only. Store it in the consuming repository as the secret
`GO_EUC_TOOLS_TOKEN`:

```yaml
- name: Download go-euc-tools
  env:
    GH_TOKEN: ${{ secrets.GO_EUC_TOOLS_TOKEN }}
  run: |
    gh release download v26.12.1 --repo GO-EUC/go-euc-tools --dir tools \
      --pattern '*.exe' --pattern SHA256SUMS.txt
    (cd tools && sha256sum -c --ignore-missing SHA256SUMS.txt)
```

Since the readers are assets too, a plain `sha256sum -c` of only the executables reports the missing
`.py` files: use `--ignore-missing` (and check that the files you need were checked), or download them as well.

The alternative is for the maintainers to make this repository (and so its releases) public, after
which no token is needed.

### Releases are automatic

Every push to `main` that changes a tool (or the build/release workflows) runs the *release*
workflow: it builds both tools, stamps the version into them and publishes a GitHub Release. There
is no manual tagging. The version is `YY.M.<run number>`: the UTC year and month of the run, then
the run number of the *release* workflow, which only goes up. For example `26.12.42`, tag
`v26.12.42`. The month has no leading zero (`26.3.17`, not `26.03.17`), because .NET versions and
SemVer do not allow one.

To publish a release of the current `main` without a change, run the *release* workflow by hand.
Re-running a failed run reuses its version and replaces the assets.

## Download the latest build

Every push to `main` also builds both tools and publishes them as one artifact,
`go-euc-tools-win-x64` (the same five files, unversioned), kept for 90 days.

- In the browser: **Actions** > the latest *build* run > **Artifacts**.
- With the GitHub CLI: `gh run download --repo GO-EUC/go-euc-tools -n go-euc-tools-win-x64`

## Build from source

Needs the .NET SDK (10). Each tool builds to a single self-contained executable:

```
dotnet publish go-mark/src/GoMark.csproj -c Release -r win-x64 -o artifacts
dotnet publish go-tint/src/GoTint.csproj -c Release -r win-x64 -o artifacts
```

The overlays only run on Windows, but `--help` and `--export` work anywhere, so the project also
builds and its image output can be checked on macOS or Linux.

## Readers and tests

Each tool has a Python reader in `reader/` that checks a recording against what the overlay draws. The
readers are also release assets (see above).

```
pip install -r requirements.txt
python tests/check_render_sync.py     # the executables and the readers must draw the same image
```

## Adding a tool

Create a folder named after the tool with its own solution, add it to the publish step in
`.github/workflows/build.yml` (and the version check there, the readers step if it has a reader, and
the asset lists in `.github/workflows/release.yml`), and add a row to the table above.
