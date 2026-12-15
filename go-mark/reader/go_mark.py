#!/usr/bin/env python3
"""Example screen marker for aligning remote and client recordings.

4 rows x 16 cells of black/white squares (white = 1, left = highest bit):
    row 0  sync pattern 1010... (finds the threshold, shows it is a marker)
    row 1  frame counter
    row 2  host clock in ms, modulo 65536
    row 3  CRC-16 of rows 1 and 2 (rejects half-updated or damaged markers)
with a white margin and a black outline around them.

Run it to write examples to results/go-mark/ and test compression robustness.
With --live it shows a changing marker in a window (q quits). That window is a
preview: it is not forced to stay on top and is not synced to screen refresh.
"""
import argparse
import binascii
import subprocess
import tempfile
import time
from pathlib import Path

import cv2
import numpy as np

COLS, ROWS, SYNC = 16, 4, 0xAAAA


def crc(frame: int, ms: int) -> int:
    return binascii.crc_hqx(frame.to_bytes(2, "big") + ms.to_bytes(2, "big"), 0xFFFF)


def render(frame: int, ms: int, cell: int = 16) -> np.ndarray:
    frame, ms = frame & 0xFFFF, ms & 0xFFFF
    words = [SYNC, frame, ms, crc(frame, ms)]
    bits = np.array([[(w >> (COLS - 1 - i)) & 1 for i in range(COLS)] for w in words], np.uint8)
    data = np.kron(bits * 255, np.ones((cell, cell), np.uint8))
    img = cv2.copyMakeBorder(data, cell, cell, cell, cell, cv2.BORDER_CONSTANT, value=255)
    return cv2.copyMakeBorder(img, cell, cell, cell, cell, cv2.BORDER_CONSTANT, value=0)


def decode(screen: np.ndarray, x: int, y: int, cell: float = 16):
    """Read the marker whose top-left corner is at (x, y). Returns (frame, ms) or None."""
    gray = screen if screen.ndim == 2 else cv2.cvtColor(screen, cv2.COLOR_BGR2GRAY)
    values = np.zeros((ROWS, COLS))
    for r in range(ROWS):
        for c in range(COLS):
            cx, cy = x + (c + 2.5) * cell, y + (r + 2.5) * cell
            q = cell / 4                                   # sample the middle of the cell
            values[r, c] = gray[int(cy - q):int(cy + q), int(cx - q):int(cx + q)].mean()
    threshold = (values[0, 0::2].mean() + values[0, 1::2].mean()) / 2
    words = [int("".join("1" if v > threshold else "0" for v in row), 2) for row in values]
    sync, frame, ms, check = words
    return (frame, ms) if sync == SYNC and check == crc(frame, ms) else None


def read_video(path: str, x: int, y: int, cell: float) -> None:
    """Report how well the marker reads in a recording."""
    cap = cv2.VideoCapture(path)
    seen, total, rejected = [], 0, 0
    while True:
        ok, img = cap.read()
        if not ok:
            break
        total += 1
        got = decode(img, x, y, cell)
        if got is None:
            rejected += 1
        else:
            seen.append(got[0])
    if not seen:
        print(f"{total} frames, marker not readable in any; check --at and --cell")
        return
    steps = [(b - a) & 0xFFFF for a, b in zip(seen, seen[1:])]     # handles wraparound
    print(f"{total} frames: {len(seen)} read, {rejected} rejected")
    print(f"marker {seen[0]} to {seen[-1]}: {sum(s > 0 for s in steps) + 1} different values, "
          f"{sum(s == 0 for s in steps)} repeated frames, "
          f"{sum(s - 1 for s in steps if 0 < s < 0x8000)} values never captured, "
          f"{sum(s >= 0x8000 for s in steps)} went backwards")


def mock_desktop(marker: np.ndarray, x: int, y: int) -> np.ndarray:
    img = np.full((720, 1280, 3), (140, 95, 40), np.uint8)
    cv2.rectangle(img, (120, 80), (1000, 660), (250, 250, 250), -1)
    cv2.rectangle(img, (120, 80), (1000, 120), (225, 225, 225), -1)
    cv2.putText(img, "Quarterly notes - text editor", (140, 108), 0, 0.7, (40, 40, 40), 1, cv2.LINE_AA)
    for i in range(16):
        cv2.putText(img, f"{i + 1:02d}  The quick brown fox jumps over the lazy dog 0123456789.",
                    (150, 165 + i * 30), 0, 0.6, (30, 30, 30), 1, cv2.LINE_AA)
    h, w = marker.shape
    img[y:y + h, x:x + w] = marker[..., None]
    return img


def h264(img: np.ndarray, crf: int, scale: float = 1.0) -> np.ndarray:
    """Round-trip one image through H.264 4:2:0 (and optionally a resize)."""
    with tempfile.TemporaryDirectory() as d:
        src, mid, out = (str(Path(d) / n) for n in ("a.png", "b.mp4", "c.png"))
        cv2.imwrite(src, img)
        w, h = (int(img.shape[1] * scale) // 2 * 2, int(img.shape[0] * scale) // 2 * 2)
        subprocess.run(["ffmpeg", "-v", "error", "-i", src, "-vf", f"scale={w}:{h}", "-c:v", "libx264",
                        "-crf", str(crf), "-pix_fmt", "yuv420p", "-frames:v", "1", mid], check=True)
        subprocess.run(["ffmpeg", "-v", "error", "-i", mid, "-frames:v", "1", out], check=True)
        return cv2.imread(out)


def live(seconds: float, fps: float) -> None:
    """Show the marker with a running frame counter and millisecond clock."""
    name = "rdp marker (q quits)"
    cv2.namedWindow(name, cv2.WINDOW_AUTOSIZE)
    cv2.moveWindow(name, 100, 100)
    start = time.monotonic()
    shown = bad = 0
    while (elapsed := time.monotonic() - start) < seconds:
        frame, ms = int(elapsed * fps), int(time.time() * 1000) & 0xFFFF
        img = render(frame, ms)
        bad += decode(img, 0, 0) != (frame & 0xFFFF, ms)     # self-check of the image
        cv2.imshow(name, img)
        shown += 1
        wait = max(1, int((shown / fps - (time.monotonic() - start)) * 1000))
        if cv2.waitKey(wait) & 0xFF == ord("q"):
            break
    took = time.monotonic() - start
    cv2.destroyAllWindows()
    cv2.waitKey(1)
    print(f"drew {shown} markers in {took:.1f}s ({shown / took:.1f} per second), "
          f"{bad} failed the self-check")


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--live", action="store_true", help="show the marker on screen")
    ap.add_argument("--seconds", type=float, default=30)
    ap.add_argument("--fps", type=float, default=30)
    ap.add_argument("--read", metavar="VIDEO", help="check the marker in a recording")
    ap.add_argument("--at", default="0,0", help="marker top-left x,y in the video, for --read")
    ap.add_argument("--cell", type=float, default=16, help="cell size in video pixels, for --read")
    args = ap.parse_args()
    if args.read:
        read_video(args.read, *(int(v) for v in args.at.split(",")), args.cell)
        raise SystemExit
    if args.live:
        live(args.seconds, args.fps)
        raise SystemExit
    out = Path("results/go-mark")
    out.mkdir(parents=True, exist_ok=True)
    X, Y, FRAME, MS = 940, 16, 1234, 45678
    marker = render(FRAME, MS)
    desktop = mock_desktop(marker, X, Y)
    cv2.imwrite(str(out / "marker.png"), cv2.resize(marker, None, fx=2, fy=2, interpolation=cv2.INTER_NEAREST))
    cv2.imwrite(str(out / "marker_on_desktop.png"), desktop)
    print(f"marker {marker.shape[1]}x{marker.shape[0]} px")
    for scale in (1.0, 0.75, 0.5):
        for crf in (23, 40, 51):
            got = decode(h264(desktop, crf, scale), X * scale, Y * scale, 16 * scale)
            print(f"scale {scale:4}  H.264 crf {crf}:  {'read correctly' if got == (FRAME, MS) else got}")
    # A half-updated marker (top of one frame, bottom of the next) must be rejected.
    torn = marker.copy()
    torn[16 * 4:] = render(FRAME + 1, MS + 16)[16 * 4:]
    print("torn marker:", decode(mock_desktop(torn, X, Y), X, Y))
