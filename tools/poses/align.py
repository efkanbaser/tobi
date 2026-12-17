"""Finds the scale and center that make a new frame cover an existing pose (best overlap of the visible shapes).

Usage (repo root):  python3 tools/poses/align.py
Each row compares one new frame with the reference frame it should line up with on screen.
The feet line is fixed (both are anchored at their base); only the scale and the horizontal center are searched.
Needs Pillow and numpy.
"""
import json
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import measure  # noqa: E402

W, H = 600, 400          # canvas in 160-px-Tobi units; the feet line is at y = 330, x = 300 is the pose center


def mask_on_canvas(alpha, rect, scale, center, base):
    x0, y0, x1, y1 = rect
    cell = (alpha[y0:y1, x0:x1] > measure.LIMIT).astype(np.uint8) * 255
    img = Image.fromarray(cell)
    img = img.resize((max(1, round(img.width * scale)), max(1, round(img.height * scale))), Image.BILINEAR)
    canvas = np.zeros((H, W), bool)
    ox = int(round(300 - center * scale))
    oy = int(round(330 - base * scale))
    arr = np.array(img) > 127
    ys0, xs0 = max(0, oy), max(0, ox)
    ys1, xs1 = min(H, oy + arr.shape[0]), min(W, ox + arr.shape[1])
    if ys1 > ys0 and xs1 > xs0:
        canvas[ys0:ys1, xs0:xs1] = arr[ys0 - oy:ys1 - oy, xs0 - ox:xs1 - ox]
    return canvas


def best_fit(data, ref, new, scales, centers):
    sheets = data["sheets"]
    cache = {}

    def load(sid):
        if sid not in cache:
            cache[sid] = (measure.sheet_alpha(sheets[sid]), measure.cell_rects(sheets[sid]))
        return cache[sid]

    ra, rr = load(ref["sheet"])
    ref_mask = mask_on_canvas(ra, rr[ref["cell"]], ref["scale"], ref["center"], ref["base"])
    na, nr = load(new["sheet"])
    best = (0, None, None)
    for s in scales:
        for c in centers:
            m = mask_on_canvas(na, nr[new["cell"]], s, c, new["base"])
            iou = (m & ref_mask).sum() / max(1, (m | ref_mask).sum())
            if iou > best[0]:
                best = (iou, s, c)
    return best


def main():
    data = json.load(open(os.path.join(measure.FOLDER, "tobi.json"), encoding="utf-8-sig"))
    sit = dict(sheet="main", cell=0, scale=0.45, center=220, base=351)
    gait0 = dict(sheet="gait", cell=0, scale=0.65, center=192, base=239)
    gait8 = dict(sheet="gait", cell=8, scale=0.65, center=192, base=239)
    jobs = [
        ("look 2 vs sit", sit, dict(sheet="look", cell=2, base=330), np.arange(0.49, 0.58, 0.005), range(150, 230, 2)),
        ("twitch 0 vs sit", sit, dict(sheet="twitch", cell=0, base=330), np.arange(0.49, 0.58, 0.005), range(150, 230, 2)),
        ("standSit 8 vs sit", sit, dict(sheet="standSit", cell=8, base=240), np.arange(0.60, 0.80, 0.01), range(150, 230, 2)),
        ("standSit 7 vs gait 0", gait0, dict(sheet="standSit", cell=7, base=240), np.arange(0.60, 0.76, 0.005), range(150, 230, 2)),
        ("turn 0 vs gait 0", gait0, dict(sheet="turn", cell=0, base=240), np.arange(0.60, 0.76, 0.005), range(130, 230, 2)),
        ("stretch 0 vs gait 0", gait0, dict(sheet="stretchBig", cell=0, base=240), np.arange(0.60, 0.76, 0.005), range(130, 230, 2)),
        ("hunt 0 vs gait 0", gait0, dict(sheet="hunt", cell=0, base=240), np.arange(0.60, 0.76, 0.005), range(130, 230, 2)),
    ]
    for name, ref, new, scales, centers in jobs:
        iou, s, c = best_fit(data, ref, new, scales, centers)
        print("%-24s IoU %.3f  scale %.3f  center %d" % (name, iou, s, c))


if __name__ == "__main__":
    main()
