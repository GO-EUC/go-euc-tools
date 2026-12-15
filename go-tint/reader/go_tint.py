#!/usr/bin/env python3
"""Reader and self-test for the go-tint.exe colour pattern.

The pattern is drawn in sRGB (8-bit, full range), 320 x 128 pixels like the marker (20 x 8 cells
of 16 px): 12 x 3 patches in a one-cell grey border, read left to right, top to bottom.
    patches 1-24   X-Rite ColorChecker Classic 24, as commonly published sRGB values
    patches 25-30  red, green, blue, cyan, magenta, yellow at full strength
    patches 31-36  greys 0, 16, 64, 128, 235, 255 (range / clipping check)

    python go_tint.py                          write examples to results/go-tint/ and run the self-test
    python go_tint.py --read VIDEO             compare a recording with the nominal colours
        [--at X,Y] [--cell N] [--every K]        default: bottom right corner, cell 16 px, every frame

Colour difference is CIEDE2000 on the patch centres (middle half of each patch), so edges
that blend with neighbours do not count. Below about 1 the difference is not visible,
2-3 is noticeable side by side, above 5 is clearly a different colour.
"""
import argparse
import subprocess
import tempfile
from pathlib import Path

import cv2
import numpy as np
from skimage.color import deltaE_ciede2000, rgb2lab

COLS, ROWS, CELLS_W, CELLS_H = 12, 3, 20, 8
NAMES = ["dark skin", "light skin", "blue sky", "foliage", "blue flower", "bluish green",
         "orange", "purplish blue", "moderate red", "purple", "yellow green", "orange yellow",
         "blue", "green", "red", "yellow", "magenta", "cyan",
         "white 9.5", "neutral 8", "neutral 6.5", "neutral 5", "neutral 3.5", "black 2",
         "R 255", "G 255", "B 255", "C 255", "M 255", "Y 255",
         "grey 0", "grey 16", "grey 64", "grey 128", "grey 235", "grey 255"]
REFERENCE = np.array([
    (115, 82, 68), (194, 150, 130), (98, 122, 157), (87, 108, 67), (133, 128, 177), (103, 189, 170),
    (214, 126, 44), (80, 91, 166), (193, 90, 99), (94, 60, 108), (157, 188, 64), (224, 163, 46),
    (56, 61, 150), (70, 148, 73), (175, 54, 60), (231, 199, 31), (187, 86, 149), (8, 133, 161),
    (243, 243, 242), (200, 200, 200), (160, 160, 160), (122, 122, 121), (85, 85, 85), (52, 52, 52),
    (255, 0, 0), (0, 255, 0), (0, 0, 255), (0, 255, 255), (255, 0, 255), (255, 255, 0),
    (0, 0, 0), (16, 16, 16), (64, 64, 64), (128, 128, 128), (235, 235, 235), (255, 255, 255)], float)


def layout(flipped: bool) -> np.ndarray:
    """Reference colours as drawn, in reading order (flipped = all 36 patches reversed)."""
    return REFERENCE[::-1] if flipped else REFERENCE


def size(cell: int) -> tuple[int, int]:
    """Width and height of the overlay in pixels."""
    return CELLS_W * cell, CELLS_H * cell


def patch_box(i: int, cell: int) -> tuple[int, int, int, int]:
    """x0, y0, x1, y1 of patch i inside the overlay (patches are 1.5 x 2 cells)."""
    pw, ph = cell * 3 // 2, cell * 2
    r, c = divmod(i, COLS)
    x0, y0 = cell + c * pw, cell + r * ph
    return x0, y0, x0 + pw, y0 + ph


def render(cell: int = 16, flipped: bool = False) -> np.ndarray:
    """The overlay image as BGR."""
    w, h = size(cell)
    img = np.full((h, w, 3), 128, np.uint8)
    for i, rgb in enumerate(layout(flipped)):
        x0, y0, x1, y1 = patch_box(i, cell)
        img[y0:y1, x0:x1] = rgb[::-1]
    return img


def sample(frame: np.ndarray, x: int, y: int, cell: int) -> np.ndarray:
    """Mean RGB of the middle half of every patch, shape (36, 3)."""
    out = np.empty((ROWS * COLS, 3))
    for i in range(ROWS * COLS):
        x0, y0, x1, y1 = patch_box(i, cell)
        qx, qy = (x1 - x0) // 4, (y1 - y0) // 4
        out[i] = frame[y + y0 + qy:y + y1 - qy, x + x0 + qx:x + x1 - qx].reshape(-1, 3).mean(0)[::-1]
    return out


def delta_e(measured_rgb: np.ndarray, expected_rgb: np.ndarray) -> np.ndarray:
    lab = lambda a: rgb2lab(np.clip(a, 0, 255).reshape(-1, 1, 3) / 255.0).reshape(-1, 3)
    return deltaE_ciede2000(lab(measured_rgb), lab(expected_rgb))


def read_video(path: str, at, cell: int, every: int) -> None:
    cap = cv2.VideoCapture(path)
    fps = cap.get(cv2.CAP_PROP_FPS) or 30.0
    W, H = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH)), int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
    ow, oh = size(cell)
    x, y = at if at else (W - ow, H - oh)
    if x < 0 or y < 0 or x + ow > W or y + oh > H:
        raise SystemExit(f"pattern at {x},{y} ({ow}x{oh} px) does not fit in the {W}x{H} video")
    expected = [layout(False), layout(True)]
    by_identity = np.arange(COLS * ROWS)[::-1]          # position -> patch identity when swapped
    rows, states, n = [], [], 0
    while True:
        ok, frame = cap.read()
        if not ok:
            break
        n += 1
        if (n - 1) % every:
            continue
        got = sample(frame, x, y, cell)
        d = [delta_e(got, e) for e in expected]
        state = int(d[1].mean() < d[0].mean())          # which of the two pictures is showing
        if state:                                       # report every patch under its own identity
            got, de_frame = got[by_identity], d[1][by_identity]
        else:
            de_frame = d[0]
        rows.append((got, de_frame))
        states.append((n - 1, state))
    if not rows:
        raise SystemExit("no frames read")

    de = np.array([r[1] for r in rows])                 # frames x 36 patches
    print(f"{path}: {W}x{H}, {n} frames, pattern at {x},{y}, {len(rows)} frames measured")
    print(f"colour difference (CIEDE2000)  mean {de.mean():.2f}   95th percentile {np.percentile(de, 95):.2f}   worst patch {de.max():.2f}")
    groups = {"ColorChecker colours": slice(0, 18), "ColorChecker greys": slice(18, 24),
              "saturated primaries": slice(24, 30), "grey steps 0-255": slice(30, 36)}
    for name, sl in groups.items():
        print(f"  {name:21} mean {de[:, sl].mean():5.2f}   worst {de[:, sl].max():5.2f}")
    print("worst five patches (mean over frames):")
    for i in np.argsort(-de.mean(0))[:5]:
        mean_got = np.mean([r[0][i] for r in rows], 0)
        print(f"  {NAMES[i]:14} dE {de[:, i].mean():5.2f}   "
              f"drawn {tuple(int(v) for v in REFERENCE[i])}  seen {tuple(int(round(v)) for v in mean_got)}")
    greys = np.mean([r[0][30:36] for r in rows], 0).round().astype(int)
    print("grey steps drawn 0/16/64/128/235/255 -> seen", [int(g[1]) for g in greys])
    if np.abs(greys[0] - 0).max() > 3 or np.abs(greys[1] - 16).max() > 3:
        print("  ! dark steps are crushed or lifted (full/limited range mismatch or clipping)")
    if greys[5].min() < 252 or greys[4].min() < 232:
        print("  ! bright steps are lowered (range mismatch or clipping)")

    changes = [i for i in range(1, len(states)) if states[i][1] != states[i - 1][1]]
    if changes:                                        # the picture was swapped during the recording
        edges = [0, 100, 300, 1000, 1e12]
        since = np.zeros(len(states))
        last = states[0][0]
        for i in range(1, len(states)):
            if states[i][1] != states[i - 1][1]:
                last = states[i][0]
            since[i] = (states[i][0] - last) / fps * 1000
        print(f"picture swaps seen: {len(changes)}; colour difference by time since a swap:")
        for lo, hi in zip(edges, edges[1:]):
            sel = (since >= lo) & (since < hi) & (np.arange(len(states)) >= changes[0])
            if sel.any():
                label = f"{lo:g}-{hi:g} ms" if hi < 1e11 else f">= {lo:g} ms"
                print(f"  {label:>12}: mean {de[sel].mean():5.2f}   ({int(sel.sum())} frames)")


def mock_desktop(cell: int, flipped: bool = False) -> np.ndarray:
    img = np.full((720, 1280, 3), (140, 95, 40), np.uint8)
    cv2.rectangle(img, (120, 80), (1000, 560), (250, 250, 250), -1)
    for i in range(12):
        cv2.putText(img, f"{i + 1:02d}  The quick brown fox jumps over the lazy dog.", (150, 130 + i * 34),
                    0, 0.6, (30, 30, 30), 1, cv2.LINE_AA)
    w, h = size(cell)
    img[720 - h:, 1280 - w:] = render(cell, flipped)
    return img


def through_h264(img: np.ndarray, crf: int, pix_fmt: str) -> np.ndarray:
    with tempfile.TemporaryDirectory() as d:
        src, mid, out = (str(Path(d) / f) for f in ("a.png", "b.mp4", "c.png"))
        cv2.imwrite(src, img)
        subprocess.run(["ffmpeg", "-v", "error", "-i", src, "-c:v", "libx264", "-crf", str(crf),
                        "-pix_fmt", pix_fmt, "-frames:v", "1", mid], check=True)
        subprocess.run(["ffmpeg", "-v", "error", "-i", mid, "-frames:v", "1", out], check=True)
        return cv2.imread(out)


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--read", metavar="VIDEO", help="measure the pattern in a recording")
    ap.add_argument("--at", help="top-left x,y of the pattern in the video (default: bottom right corner)")
    ap.add_argument("--cell", type=int, default=16, help="cell size in video pixels (default 16, as the marker)")
    ap.add_argument("--every", type=int, default=1, help="measure every Nth frame")
    a = ap.parse_args()
    if a.read:
        read_video(a.read, tuple(int(v) for v in a.at.split(",")) if a.at else None, a.cell, a.every)
        raise SystemExit

    out = Path("results/go-tint")
    out.mkdir(parents=True, exist_ok=True)
    cv2.imwrite(str(out / "go-tint.png"), cv2.resize(render(16), None, fx=3, fy=3, interpolation=cv2.INTER_NEAREST))
    cv2.imwrite(str(out / "go-tint_on_desktop.png"), mock_desktop(16))
    P = 16
    ow, oh = size(P)
    X, Y = 1280 - ow, 720 - oh
    print(f"pattern {ow}x{oh} px = {ow * oh / (1920 * 1080) * 100:.2f}% of a 1080p screen\n")
    print("self-test: what the pattern shows after one frame of H.264 (mock desktop, lower is better)")
    for pix, label in (("yuv444p", "4:4:4"), ("yuv420p", "4:2:0")):
        for crf in (18, 28, 40):
            g = sample(through_h264(mock_desktop(P), crf, pix), X, Y, P)
            de = delta_e(g, layout(False))
            print(f"  {label}  crf {crf}:  mean dE {de.mean():5.2f}   worst {de.max():5.2f} ({NAMES[int(de.argmax())]})")
    img = mock_desktop(P)
    squeezed = img.copy()
    squeezed = (16 + squeezed.astype(float) * 219 / 255).round().astype(np.uint8)       # full range shown as limited
    de = delta_e(sample(squeezed, X, Y, P), layout(False))
    print(f"\n  range error (0-255 shown as 16-235): mean dE {de.mean():.2f}, grey steps seen",
          [int(v) for v in sample(squeezed, X, Y, P)[30:36, 1].round()])
