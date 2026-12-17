"""Measures the cells of Tobi's image sheets (Phase 4) and prints the data for tobi.json.

Usage (from the repo root):  python3 tools/poses/measure.py [sheet ...]
For every non-empty cell (alpha > 100 after the sheet's alphaThreshold/alphaRange cleanup, like Content.cs):
  bbox   = left, top, right, bottom (inclusive pixel positions inside the cell)
  base   = lowest visible row (the feet line); this is the "base" value in tobi.json
  center = x-middle of the ground-contact paws (visible pixels within CONTACT rows above base); the "center" value
  px_h   = height of the bbox in pixels; units_h = height at the pose scale (160 px Tobi)
Needs Pillow and numpy.
"""
import json
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
FOLDER = os.path.join(ROOT, "app", "content", "tobi")
CONTACT = 6      # rows above the lowest row that count as ground contact
LIMIT = 100      # alpha level that counts as visible


def cell_rects(sheet):
    out = []
    for r in range(len(sheet["rows"]) - 1):
        cols = sheet["columns"][min(r, len(sheet["columns"]) - 1)]
        for c in range(len(cols) - 1):
            out.append((cols[c], sheet["rows"][r], cols[c + 1], sheet["rows"][r + 1]))
    return out


def sheet_alpha(sheet):
    im = np.array(Image.open(os.path.join(FOLDER, sheet["file"])).convert("RGBA")).astype(int)
    a = im[..., 3].copy()
    if sheet.get("whiteMatte"):
        dark = im[..., :3].min(axis=2)
        a = np.minimum(a, np.clip((242 - dark) * 255 // 65, 0, 255))
    t = sheet.get("alphaThreshold", 0)
    rng = max(1, sheet.get("alphaRange", 255))
    return np.clip((a - t) * 255 // rng, 0, 255)


def measure_cell(alpha, rect):
    x0, y0, x1, y1 = rect
    mask = alpha[y0:y1, x0:x1] > LIMIT
    ys, xs = np.where(mask)
    if len(xs) == 0:
        return None
    base = int(ys.max())
    low = xs[ys >= base - CONTACT]
    return {
        "bbox": (int(xs.min()), int(ys.min()), int(xs.max()), base),
        "base": base,
        "center": int(round((low.min() + low.max()) / 2)),
        "w": int(xs.max() - xs.min() + 1),
        "h": int(base - ys.min() + 1),
        "area": int(mask.sum()),
    }


def main():
    data = json.load(open(os.path.join(FOLDER, "tobi.json"), encoding="utf-8-sig"))
    wanted = sys.argv[1:] or list(data["sheets"].keys())
    for sid in wanted:
        sheet = data["sheets"][sid]
        alpha = sheet_alpha(sheet)
        print("== sheet", sid, sheet["file"])
        for n, rect in enumerate(cell_rects(sheet)):
            m = measure_cell(alpha, rect)
            if m is None:
                continue
            print("cell %2d  bbox %-22s base %3d  center %3d  w %3d  h %3d" % (n, m["bbox"], m["base"], m["center"], m["w"], m["h"]))


if __name__ == "__main__":
    main()
