"""Prints the "poses" entries for the Phase 4 sheets (paste them into app/content/tobi/tobi.json).

Usage (repo root):  python3 tools/poses/make_poses.py
The scale of each pose was chosen so the cat has the same on-screen size as the existing poses (see align.py):
front-view sitting frames match pose "sit" (tobi.png cell 0, scale 0.45); side-view standing frames match the walk rig (gait.png, 0.65).
Per frame, "center" is the x position inside the cell that lands on the ground point and "base" is the feet line.
The sheets were drawn with every cell centered on its bounding box, so side view frames use center 192 (like gait.png);
look.png and twitch.png use the center that lays their body over the old "sit" pose.
"shadows" = the width of each frame's visible body at pose scale (160 px Tobi), never below the 117 of a sitting cat.
Needs Pillow and numpy.
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import measure  # noqa: E402

SIDE_BASE, FRONT_BASE = 240, 330

# name: (sheet, first cell, count, scale list, center list, base, fixed shadow or None)
POSES = [
    ("standUp",    "standSit",   0, 8,  [0.685], [192], SIDE_BASE, None),
    ("turnSide",   "standSit",   8, 4,  [0.74, 0.722, 0.704, 0.685], [208, 203, 197, 192], SIDE_BASE, None),
    ("turnAround", "turn",       0, 6,  [0.69], [192], SIDE_BASE, None),
    ("bigStretch", "stretchBig", 0, 10, [0.68], [192], SIDE_BASE, None),
    ("sleepCurl",  "sleepSheet", 0, 4,  [0.48], [192], FRONT_BASE, None),
    ("sleepBelly", "sleepSheet", 4, 4,  [0.55], [192], FRONT_BASE, None),
    ("sleepLoaf",  "sleepSheet", 8, 4,  [0.42], [192], FRONT_BASE, None),
    ("look",       "look",       0, 8,  [0.535], [208], FRONT_BASE, 117),
    ("twitch",     "twitch",     0, 8,  [0.51], [214], FRONT_BASE, 117),
    ("hunt",       "hunt",       0, 12, [0.67], [192], SIDE_BASE, None),
]


def at(values, i):
    return values[min(i, len(values) - 1)]


def main():
    data = json.load(open(os.path.join(measure.FOLDER, "tobi.json"), encoding="utf-8-sig"))
    out = []
    for name, sheet, first, count, scales, centers, base, fixed in POSES:
        s = data["sheets"][sheet]
        alpha = measure.sheet_alpha(s)
        rects = measure.cell_rects(s)
        shadows = []
        for i in range(count):
            m = measure.measure_cell(alpha, rects[first + i])
            if m is None:
                raise SystemExit("cell %d of %s is empty" % (first + i, sheet))
            width = m["w"] * at(scales, i)
            shadows.append(fixed if fixed else int(min(190, max(117, round(width)))))
        frames = list(range(first, first + count))
        line = '    "%s": { "sheet": "%s", "frames": %s,\n' % (name, sheet, json.dumps(frames))
        line += '        "center": %s, "base": [%d], "scale": %s,\n' % (json.dumps(centers), base, json.dumps(scales))
        line += '        "shadow": %d, "shadows": %s }' % (max(shadows), json.dumps(shadows))
        out.append(line)
    print(",\n".join(out))


if __name__ == "__main__":
    main()
