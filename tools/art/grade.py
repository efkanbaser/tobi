"""One Tobi look (Phase 7): colour-grades every sprite sheet to one shared look.

The untouched originals live in app/content/tobi/source/ (Godot ignores that folder). This script reads them, measures
the cat's colours in CIELAB (only the cat's own pixels: opaque, and not the white background of white-matte sheets),
moves each sheet's lightness, contrast and colour cast toward one shared target, and writes the graded sheets to
app/content/tobi/, which the app loads. Every number is in tools/art/grade.json, so the grade can be tuned and redone
at any time without touching the originals.

Usage (from the repo root):  python3 tools/art/grade.py            grade all sheets
                             python3 tools/art/grade.py --report   only print the measurements
Needs: python3 with numpy and Pillow.
"""
import json, os, sys
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TOBI = os.path.join(ROOT, 'app', 'content', 'tobi')
SOURCE = os.path.join(TOBI, 'source')
CONFIG = os.path.join(ROOT, 'tools', 'art', 'grade.json')

# ---------------------------------------------------------------- sRGB <-> CIELAB (D65), vectorised

M = np.array([[0.4124564, 0.3575761, 0.1804375], [0.2126729, 0.7151522, 0.0721750], [0.0193339, 0.1191920, 0.9503041]])
MI = np.linalg.inv(M)
WHITE = np.array([0.95047, 1.0, 1.08883])

def to_lab(rgb8):
    c = rgb8.astype(np.float64) / 255.0
    c = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    xyz = c @ M.T / WHITE
    f = np.where(xyz > (6 / 29) ** 3, np.cbrt(xyz), xyz / (3 * (6 / 29) ** 2) + 4 / 29)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)

def to_rgb8(lab):
    fy = (lab[..., 0] + 16) / 116
    f = np.stack([fy + lab[..., 1] / 500, fy, fy - lab[..., 2] / 200], -1)
    xyz = np.where(f > 6 / 29, f ** 3, 3 * (6 / 29) ** 2 * (f - 4 / 29)) * WHITE
    c = xyz @ MI.T
    c = np.clip(c, 0, 1)
    c = np.where(c <= 0.0031308, 12.92 * c, 1.055 * c ** (1 / 2.4) - 0.055)
    return np.clip(np.round(c * 255), 0, 255).astype(np.uint8)

# ---------------------------------------------------------------- measuring

def coverage(px):
    """White-matte sheets: how much of each pixel is the cat, exactly as the app computes it (Content.cs):
    fully the cat at a darkest channel of 177 or less, fully background at 242 or more."""
    lo = px[..., :3].min(-1).astype(np.float64)
    return np.clip((242.0 - lo) / 65.0, 0.0, 1.0)

def unmatte(px):
    """The cat's own colour under a white-matte pixel (the inverse of compositing it over white, as Content.cs does)."""
    cov = coverage(px)[..., None]
    c = px[..., :3].astype(np.float64)
    true = np.where(cov > 0, 255.0 - (255.0 - c) / np.maximum(cov, 1e-6), c)
    return np.clip(true, 0, 255), cov

def cat_weight(px, white_matte):
    """How much each pixel is the cat (0..1): its opacity, and for white-matte sheets also its matte coverage."""
    w = px[..., 3].astype(np.float64) / 255.0
    if white_matte:
        w = w * coverage(px)
    return w

def lab_of(px, white_matte):
    """CIELAB of the cat's own colours (white-matte sheets are un-matted first)."""
    if white_matte:
        return to_lab(np.round(unmatte(px)[0]).astype(np.uint8))
    return to_lab(px[..., :3])

def measure(lab, weight):
    m = weight > 0.8
    L, a, b = lab[..., 0][m], lab[..., 1][m], lab[..., 2][m]
    return {'L': float(L.mean()), 'Lstd': float(L.std()), 'a': float(a.mean()), 'b': float(b.mean()),
            'C': float(np.hypot(a, b).mean()), 'pixels': int(m.sum())}

# ---------------------------------------------------------------- grading

def box_blur(a, r):
    """Box blur of a 2D array with radius r (separable, via cumulative sums)."""
    if r < 1: return a
    k = 2 * r + 1
    p = np.pad(a, r, mode='edge')
    c = np.cumsum(p, axis=0); c = np.vstack([np.zeros((1, c.shape[1])), c])
    a = (c[k:] - c[:-k]) / k
    c = np.cumsum(a, axis=1); c = np.hstack([np.zeros((c.shape[0], 1)), c])
    return (c[:, k:] - c[:, :-k]) / k

def soft_blur(a, r):
    """Close to a gaussian: three box blurs."""
    for _ in range(3): a = box_blur(a, r)
    return a

def grade(px, white_matte, src, target, opt):
    if white_matte:
        colour, cov = unmatte(px)
        lab = to_lab(np.round(colour).astype(np.uint8))
    else:
        lab = to_lab(px[..., :3])
    k = opt.get('strength', 1.0)
    contrast = 1.0 + (target['Lstd'] / max(src['Lstd'], 1e-6) - 1.0) * opt.get('contrastStrength', 0.7) * k
    L = (lab[..., 0] - src['L']) * contrast + src['L'] + (target['L'] - src['L']) * k + opt.get('lightness', 0.0)
    # Optional fur detail ("sharpen"): unsharp mask on lightness, so soft, airbrushed fur gets the crisp strands and
    # tabby stripes of the other sheets back. sharpenRadius in pixels of the sheet.
    amount = opt.get('sharpen', 0.0)
    if amount > 0:
        radius = int(opt.get('sharpenRadius', 2))
        L = L + amount * (L - soft_blur(L, radius))
    chroma = 1.0 + (target['C'] / max(src['C'], 1e-6) - 1.0) * k
    chroma *= opt.get('saturation', 1.0)
    # Hue cast: move the mean a/b toward the target's, after scaling the chroma around neutral.
    a = lab[..., 1] * chroma + (target['a'] - src['a'] * chroma) * k * opt.get('castStrength', 0.8)
    b = lab[..., 2] * chroma + (target['b'] - src['b'] * chroma) * k * opt.get('castStrength', 0.8)
    graded = to_rgb8(np.stack([L, a, b], -1)).astype(np.float64)
    out = px.copy()
    if white_matte:
        # Put the graded cat colour back over white with the same coverage, so the app's matte gives the same edges.
        out[..., :3] = np.clip(np.round(255.0 - (255.0 - graded) * cov), 0, 255).astype(np.uint8)
        keep = coverage(px) <= 0
        out[keep, :3] = px[keep, :3]
    else:
        # Transparent pixels keep their exact colour (nothing visible changes outside the cat).
        w = (px[..., 3] > 0)[..., None]
        out[..., :3] = np.where(w, graded, px[..., :3]).astype(np.uint8)
    return out

def main():
    cfg = json.load(open(CONFIG, encoding='utf-8'))
    report_only = '--report' in sys.argv
    target = cfg['target']
    rows = []
    for name, opt in cfg['sheets'].items():
        src_path = os.path.join(SOURCE, name)
        if not os.path.exists(src_path):
            print('missing original:', src_path); continue
        px = np.array(Image.open(src_path).convert('RGBA'))
        wm = bool(opt.get('whiteMatte', False))
        before = measure(lab_of(px, wm), cat_weight(px, wm))
        if report_only or opt.get('skip'):
            if opt.get('skip') and not report_only:
                Image.fromarray(px, 'RGBA').save(os.path.join(TOBI, name), compress_level=6)   # used as it is
            rows.append((name, before, None)); continue
        out = grade(px, wm, before, target, opt)
        after = measure(lab_of(out, wm), cat_weight(out, wm))
        Image.fromarray(out, 'RGBA').save(os.path.join(TOBI, name), compress_level=6)
        rows.append((name, before, after))
    print(f"target            L={target['L']:5.1f} Lstd={target['Lstd']:4.1f} a={target['a']:4.1f} b={target['b']:5.1f} C={target['C']:5.1f}")
    for name, b, a in rows:
        line = f"{name:15} before L={b['L']:5.1f} Lstd={b['Lstd']:4.1f} a={b['a']:4.1f} b={b['b']:5.1f} C={b['C']:5.1f}"
        if a: line += f"   after L={a['L']:5.1f} Lstd={a['Lstd']:4.1f} a={a['a']:4.1f} b={a['b']:5.1f} C={a['C']:5.1f}"
        print(line)

if __name__ == '__main__':
    main()
