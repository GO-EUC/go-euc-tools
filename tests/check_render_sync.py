"""Checks that each tool's executable and its Python reader agree.

Builds both tools, exports the image each one draws, and compares it pixel for pixel with
what the Python reader expects. If someone changes the overlay or the reader and not the
other, this fails.

    python tests/check_render_sync.py
"""
import subprocess
import sys
import tempfile
from pathlib import Path

import cv2
import numpy as np

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "go-mark" / "reader"))
sys.path.insert(0, str(ROOT / "go-tint" / "reader"))
import go_mark   # noqa: E402
import go_tint   # noqa: E402


def export(project: str, *args: str) -> None:
    subprocess.run(["dotnet", "run", "--project", str(ROOT / project), "-c", "Release", "--",
                    *args], check=True, stdout=subprocess.DEVNULL)


def same(name: str, bmp: Path, expected: np.ndarray) -> bool:
    got = cv2.imread(str(bmp))
    ok = got is not None and got.shape == expected.shape and np.array_equal(got, expected)
    print(f"{'ok  ' if ok else 'FAIL'} {name}: {got.shape[1]}x{got.shape[0]}" if got is not None else f"FAIL {name}: unreadable")
    return ok


def main() -> int:
    ok = True
    with tempfile.TemporaryDirectory() as d:
        d = Path(d)
        export("go-mark/src/GoMark.csproj", "--export", str(d / "mark.bmp"))
        got = cv2.imread(str(d / "mark.bmp"), cv2.IMREAD_GRAYSCALE)
        ok &= same("go-mark image equals the reader's image", d / "mark.bmp", cv2.cvtColor(go_mark.render(1234, 45678), cv2.COLOR_GRAY2BGR))
        ok &= go_mark.decode(got, 0, 0) == (1234, 45678)
        print(f"{'ok  ' if ok else 'FAIL'} go-mark reader decodes the exported marker")

        export("go-mark/src/GoMark.csproj", "--export", str(d / "mark24.bmp"), "--cell", "24")
        got24 = cv2.imread(str(d / "mark24.bmp"), cv2.IMREAD_GRAYSCALE)
        good = go_mark.decode(got24, 0, 0, 24) == (1234, 45678)
        print(f"{'ok  ' if good else 'FAIL'} go-mark reader decodes a cell-24 marker")
        ok &= good

        for cell in (16, 24, 6):
            for flipped in (False, True):
                out = d / f"tint_{cell}_{int(flipped)}.bmp"
                export("go-tint/src/GoTint.csproj", "--cell", str(cell),
                       "--export-flipped" if flipped else "--export", str(out))
                ok &= same(f"go-tint cell {cell} {'flipped' if flipped else 'normal'} equals the reader's image",
                           out, go_tint.render(cell, flipped))

        w, h = go_tint.size(16)
        ok &= (w, h) == (320, 128)
        print(f"{'ok  ' if (w, h) == (320, 128) else 'FAIL'} go-tint is the same size as go-mark (320x128)")
    print("all in sync" if ok else "OUT OF SYNC")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
