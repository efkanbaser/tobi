"""Prepares the layered side-view Tobi for the rig (Rig/, content/rig/side).

The painted layers come from an image agent and live untouched in app/content/rig/side/source/ (Godot ignores it).
They stack to a perfect standing cat, but parts of one limb are painted on another layer, which shows as soon as he moves.
This script writes cleaned layers to app/content/rig/side/:
  1. the tip of the tail, which was cut into the body layer, goes back to the tail;
  2. leftovers of the legs are cut from the body, and leftovers of the body from the legs (soft, furry edges);
  3. the smeared patch under the neck ruff is filled with real fur;
  4. the painted face and neck are longer than Tobi's: they are shortened (muzzle most), the chin gets fuller (reshape);
  5. the painted cat is longer than Tobi: SHORTEN pixels are taken out of the middle of the body, along the seam where the
     fur on both sides matches best, and everything in front of it moves back (the joints of source/rig.json too);
     then the chest under the chin is drawn in a little (CHEST) and the body ends well inside the ruff of the head layer;
  6. long fur grows along the outline and on the coat (rig_fur.py);
  7. all layers get one colour grade, measured on the whole cat, to the shared look of tools/art/grade.json.
Shapes are in canvas pixels (2048 x 1024). Run from the repo root: python3 tools/art/rig_prepare.py
Needs numpy and Pillow.
"""
import json, os, re, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
from grade import to_lab, to_rgb8, measure  # noqa: E402
import rig_fur  # noqa: E402

OUT = os.path.join(ROOT, 'app', 'content', 'rig', 'side')
SRC = os.path.join(OUT, 'source')
W, H = 2048, 1024
YY, XX = np.mgrid[0:H, 0:W].astype(np.float32)
NOISE = np.random.default_rng(4)

SHORTEN = 145          # canvas pixels
# Width of the art along x (canvas pixels of source/): 1 = as painted. Withers, neck, ear and cheek, eye, muzzle.
FACE_X = [1225, 1275, 1430, 1470, 1590, 1625, 1705, 1740]
FACE_WIDTH = [1.0, 0.72, 0.74, 0.80, 0.80, 0.70, 0.68, 1.0]
FACE_FADE = (490, 670)      # fully above, not at all below: the legs keep their shape
CHIN = (292, 350, 430)      # the chin grows by CHIN_MORE from the first height to the second; back to nothing at the third
CHIN_MORE = 0.2
SEAM_FROM, SEAM_TO, SEAM_WIDTH = 790, 1010, 110
# The front of the chest goes back by CHEST pixels between these heights (canvas pixels of the finished layers).
CHEST, CHEST_X, CHEST_Y = 30, (1170, 1330), (372, 500, 560, 690)
# The front end of the body, hidden under the ruff of the head layer: it must not show when the head goes down.
THROAT = [(1130, 100), (1165, 290), (1205, 380), (1235, 450), (1262, 520), (1290, 580), (1330, 612), (1700, 612), (1700, 100)]
FRONT = ('far_front_upper', 'far_front_lower', 'near_front_upper', 'near_front_lower', 'head', 'far_ear', 'eye_closed')

# The back of the rump and thigh, from the root of the tail to the knee pit.
RUMP = [(452, 440), (466, 486), (486, 530), (514, 572), (552, 616), (584, 648), (612, 672), (622, 690)]

LAYERS = ['far_hind_thigh', 'far_hind_foot', 'far_front_upper', 'far_front_lower', 'tail', 'body', 'near_hind_thigh',
          'near_hind_foot', 'near_front_upper', 'near_front_lower', 'head', 'far_ear', 'eye_closed']


def load(name):
    return np.array(Image.open(os.path.join(SRC, name + '.png')).convert('RGBA')).astype(np.float32)


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def fur(img):
    """Small bright/dark strands of the layer itself, as a jitter for cut edges, so that a cut looks like fur (about -1..1)."""
    g = img[..., :3].mean(-1)
    k = 9
    pad = np.pad(g, k // 2, mode='edge')
    c = np.cumsum(np.cumsum(pad, 0), 1)
    c = np.pad(c, ((1, 0), (1, 0)))
    mean = (c[k:, k:] - c[:-k, k:] - c[k:, :-k] + c[:-k, :-k]) / (k * k)
    return np.clip((g - mean) / 22.0, -1, 1)


def chain(points):
    """Distance outside a chain of tapered capsules [(x, y, radius), ...]: negative inside."""
    best = np.full((H, W), 1e9, np.float32)
    for (ax, ay, ar), (bx, by, br) in zip(points, points[1:]):
        vx, vy = bx - ax, by - ay
        t = np.clip(((XX - ax) * vx + (YY - ay) * vy) / (vx * vx + vy * vy), 0, 1)
        d = np.hypot(XX - ax - t * vx, YY - ay - t * vy) - (ar + (br - ar) * t)
        best = np.minimum(best, d)
    return best


def polygon(points):
    """Signed distance to a polygon: negative inside."""
    inside = np.zeros((H, W), bool)
    dist = np.full((H, W), 1e9, np.float32)
    n = len(points)
    for i in range(n):
        (ax, ay), (bx, by) = points[i], points[(i + 1) % n]
        vx, vy = bx - ax, by - ay
        t = np.clip(((XX - ax) * vx + (YY - ay) * vy) / (vx * vx + vy * vy), 0, 1)
        dist = np.minimum(dist, np.hypot(XX - ax - t * vx, YY - ay - t * vy))
        if ay != by:
            cross = (YY >= min(ay, by)) & (YY < max(ay, by)) & (XX < ax + (YY - ay) * vx / vy)
            inside ^= cross
    return np.where(inside, -dist, dist)


def keep(img, sdf, feather):
    """Keeps what is inside the shape; the edge fades over feather px and follows the strands."""
    d = sdf + fur(img) * feather * 0.3
    img[..., 3] *= smooth(-d / feather)


def cut(img, sdf, feather):
    keep(img, -sdf, feather)


def fade_top(img, y0, y1, front=None):
    """Fades a layer in from y0 to y1 (the fur of the body shows through at the top); from x = front on it starts lower and lower."""
    lower = 0 if front is None else 0.75 * np.clip(XX - front, 0, None)
    img[..., 3] *= smooth((YY - lower + fur(img) * 8 - y0) / (y1 - y0))


def refill(img, where, dx, dy):
    """Paints over a bad spot (where: 0..1) with the fur dx, dy pixels away."""
    donor = np.roll(np.roll(img, -dx, axis=1), -dy, axis=0)
    w = (np.clip(where, 0, 1) * ((donor[..., 3] > 200) & (img[..., 3] > 4)))[..., None]
    img[..., :3] = img[..., :3] * (1 - w) + donor[..., :3] * w


def fade_bottom(img, y0, y1):
    """Ends an upper leg just below the ankle (it does not bend with the paw)."""
    img[..., 3] *= 1 - smooth((YY + fur(img) * 6 - y0) / (y1 - y0))


def firm(img, y0, y1):
    """Below y0..y1 a soft airbrushed edge becomes a furry one (it is only hidden while he stands still)."""
    a = img[..., 3] / 255
    crisp = smooth((a + fur(img) * 0.14 - 0.42) / 0.36)
    k = smooth((YY - y0) / (y1 - y0))
    img[..., 3] = 255 * (a * (1 - k) + crisp * k)


COLUMNS = np.arange(W, dtype=np.float64)
ROWS = np.arange(H, dtype=np.float64)
CUT_BEFORE = np.concatenate([[0], np.cumsum(1 - np.interp(COLUMNS, FACE_X, FACE_WIDTH))[:-1]])


def face_share(y):
    return 1 - smooth((y - FACE_FADE[0]) / (FACE_FADE[1] - FACE_FADE[0]))


def chin_share(x):
    return smooth((x - 1540) / 70)


def chin_shift(y):
    a, b, c = CHIN
    return CHIN_MORE * np.where(y < b, np.clip(y - a, 0, None), (b - a) * (1 - smooth((y - b) / (c - b))))


def reshape_point(x, y):
    y2 = y + float(chin_share(x)) * float(chin_shift(np.float64(y)))
    return x - float(face_share(np.float64(y2))) * float(np.interp(x, COLUMNS, CUT_BEFORE)), y2


def sample(a, at):
    """Cubic sampling of a (n, m, 4) along its second axis at positions at (n, m)."""
    i = np.floor(at).astype(int)
    t = (at - i)[..., None].astype(np.float32)
    rows = np.arange(a.shape[0])[:, None]
    p = [a[rows, np.clip(i + k, 0, a.shape[1] - 1)] for k in (-1, 0, 1, 2)]
    return p[1] + 0.5 * t * (p[2] - p[0] + t * (2 * p[0] - 5 * p[1] + 4 * p[2] - p[3] + t * (3 * (p[1] - p[2]) + p[3] - p[0])))


def reshape(img):
    """Shorter neck, face and muzzle, fuller chin: the same change for every layer, so they still fit together."""
    if not (img[:, FACE_X[0]:, 3] > 0).any():
        return img
    a = np.concatenate([img[..., :3] * (img[..., 3:] / 255), img[..., 3:]], -1)
    # The chin, column by column; then the width, row by row.
    from_y = np.stack([np.interp(ROWS, ROWS + chin_share(x) * chin_shift(ROWS), ROWS) for x in COLUMNS])
    a = sample(a.transpose(1, 0, 2), from_y).transpose(1, 0, 2)
    from_x = np.stack([np.interp(COLUMNS, COLUMNS - face_share(y) * CUT_BEFORE, COLUMNS) for y in ROWS])
    a = np.clip(sample(a, from_x), 0, 255)
    return np.concatenate([np.where(a[..., 3:] > 0.5, a[..., :3] / np.maximum(a[..., 3:] / 255, 1e-3), 0), a[..., 3:]], -1).clip(0, 255).astype(np.float32)


def shorten(body):
    """Takes SHORTEN columns out of the body along the least visible seam."""
    def blur(a, r=3):
        for axis in (0, 1):
            a = sum(np.roll(a, k, axis) for k in range(-r, r + 1)) / (2 * r + 1)
        return a
    look = blur(body[..., :3] * (body[..., 3:] / 255))
    alpha = body[..., 3]
    best = None
    for start in range(SEAM_FROM, SEAM_TO - SEAM_WIDTH, 6):
        left, right = look[:, start:start + SEAM_WIDTH], look[:, start + SHORTEN:start + SHORTEN + SEAM_WIDTH]
        cost = ((left - right) ** 2).sum(-1) + 40 * np.abs(alpha[:, start:start + SEAM_WIDTH] - alpha[:, start + SHORTEN:start + SHORTEN + SEAM_WIDTH])
        total = cost.copy()
        for y in range(1, H):
            up = total[y - 1]
            total[y] += np.minimum(up, np.minimum(np.r_[1e18, up[:-1]], np.r_[up[1:], 1e18]))
        end = int(total[-1].argmin())
        if best is None or total[-1, end] < best[0]:
            best = (total[-1, end], start, end, total)
    _, start, x, total = best
    seam = np.zeros(H, np.float32)
    for y in range(H - 1, -1, -1):
        seam[y] = start + x
        if y:
            lo, hi = max(0, x - 1), min(SEAM_WIDTH, x + 2)
            x = lo + int(total[y - 1, lo:hi].argmin())
    moved = np.zeros_like(body)
    moved[:, :W - SHORTEN] = body[:, SHORTEN:]
    w = smooth((XX - seam[:, None] + fur(body) * 5) / 14 + 0.5)[..., None]
    a0, a1 = body[..., 3:] * (1 - w), moved[..., 3:] * w
    out = np.concatenate([(body[..., :3] * a0 + moved[..., :3] * a1) / np.maximum(a0 + a1, 1e-6), a0 + a1], -1)
    print('seam at', start, 'to', start + SEAM_WIDTH)
    return out


def slim_chest(img):
    """Draws the front of the chest in, the same for every layer in front."""
    a, b, c, d = CHEST_Y
    by_row = CHEST * smooth((ROWS - a) / (b - a)) * (1 - smooth((ROWS - c) / (d - c)))
    by_column = smooth((COLUMNS - CHEST_X[0]) / (CHEST_X[1] - CHEST_X[0]))
    pre = np.concatenate([img[..., :3] * (img[..., 3:] / 255), img[..., 3:]], -1)
    from_x = np.stack([np.interp(COLUMNS, COLUMNS - s * by_column, COLUMNS) for s in by_row])
    out = np.clip(sample(pre, from_x), 0, 255)
    return np.concatenate([np.where(out[..., 3:] > 0.5, out[..., :3] / np.maximum(out[..., 3:] / 255, 1e-3), 0), out[..., 3:]], -1).clip(0, 255).astype(np.float32)


def shift_joints():
    """rig.json for the reshaped and shortened cat, from source/rig.json."""
    with open(os.path.join(SRC, 'rig.json'), encoding='utf-8') as f:
        lines = f.read().split('\n')
    out = []
    for line in lines:
        m = re.match(r'^(\s*"(\w+)": \[)(\d+), (\d+)(\].*)$', line)
        if m and m.group(2) != 'canvas':
            x, y = reshape_point(int(m.group(3)), int(m.group(4)))
            if x > SEAM_TO:
                x -= SHORTEN
            line = f'{m.group(1)}{round(x)}, {round(y)}{m.group(5)}'
        out.append(line)
    with open(os.path.join(OUT, 'rig.json'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(out))


def main():
    cfg = json.load(open(os.path.join(HERE, 'grade.json'), encoding='utf-8'))
    L = {n: load(n) for n in LAYERS}

    # 1. The tail tip.
    tip = (YY < 216) & (XX > 660) & (XX < 830)
    body, tail = L['body'], L['tail']
    piece = np.where(tip[..., None], body, 0)
    a0, a1 = tail[..., 3:] / 255, piece[..., 3:] / 255
    alpha = np.clip(a0 + a1, 0, 1)
    tail[..., :3] = np.where(alpha > 0, (tail[..., :3] * a0 + piece[..., :3] * a1) / np.maximum(a0 + a1, 1e-6), tail[..., :3])
    tail[..., 3:] = alpha * 255
    body[tip] = 0

    # 3. Real fur over the smeared patch at the neck of the body (it shows when the head goes down).
    patch = smooth((-polygon([(1262, 225), (1500, 215), (1500, 300), (1440, 352), (1262, 372)])) / 26 + 0.5)
    donor = np.roll(np.roll(body, 112, axis=1), -128, axis=0)
    ok = (donor[..., 3] > 250) & (body[..., 3] > 8)
    w = (patch * ok)[..., None]
    body[..., :3] = body[..., :3] * (1 - w) + donor[..., :3] * w

    # The hem of the belly fur is painted across the far front leg, which shows as white tufts when the leg moves.
    for dx in (-60, 0):
        refill(L['far_front_upper'], smooth((YY - 566) / 20) * (1 - smooth((YY - 640) / 20)), dx, 84)
        refill(L['far_front_lower'], smooth((YY - 630) / 16) * (1 - smooth((YY - 690) / 16)), dx, 66)

    # 2. Leftovers.
    cut(body, polygon([(1180, 60), (1620, 60), (1620, 500), (1540, 450), (1470, 392), (1390, 344), (1310, 300), (1250, 268), (1180, 240)]), 18)   # neck under the head
    cut(L['head'], polygon([(1519, 70), (1620, 70), (1620, 196), (1582, 172), (1560, 160), (1546, 148), (1537, 126)]), 5)   # the far ear, which is a layer of its own
    cut(body, polygon([(380, 200), (640, 200), (640, 306), (590, 322), (540, 336), (506, 356), (478, 392), (452, 440), (380, 440)]), 44)   # tail fur on the back; softly, so the tail grows out of the rump
    cut(body, polygon(RUMP + [(622, 760), (380, 760), (380, 440)]), 14)   # far hind leg
    cut(body, polygon([(560, 652), (700, 660), (850, 648), (850, 760), (560, 760)]), 16)                 # near thigh
    cut(body, polygon([(1060, 652), (1210, 660), (1400, 654), (1400, 760), (1060, 760)]), 16)            # front legs
    keep(L['far_hind_thigh'], chain([(560, 520, 98), (552, 640, 88), (500, 752, 70), (505, 830, 66)]), 16)
    keep(L['far_hind_foot'], chain([(492, 730, 60), (500, 800, 74), (545, 880, 110), (590, 880, 110)]), 14)
    keep(L['far_front_upper'], chain([(1146, 572, 60), (1141, 690, 70), (1128, 800, 70)]), 16)
    keep(L['far_front_lower'], chain([(1141, 690, 66), (1124, 830, 72), (1140, 880, 110), (1180, 880, 110)]), 14)
    cut(L['near_hind_thigh'], polygon(RUMP[:-1] + [(590, 740), (380, 740), (380, 440)]), 12)
    firm(L['near_hind_thigh'], 520, 610)
    fade_top(L['near_hind_thigh'], 438, 570, 700)
    keep(L['near_hind_foot'], chain([(700, 740, 82), (706, 790, 84), (790, 870, 130), (830, 880, 120)]), 14)
    fade_top(L['near_front_upper'], 420, 590, 1340)
    firm(L['near_front_upper'], 540, 620)
    cut(L['near_front_upper'], polygon([(1100, 380), (1206, 380), (1196, 540), (1184, 630), (1170, 740), (1100, 740)]), 30)
    keep(L['near_front_upper'], chain([(1330, 520, 170), (1312, 640, 142), (1306, 700, 116), (1328, 800, 90)]), 22)
    keep(L['near_front_lower'], chain([(1303, 694, 112), (1318, 790, 100), (1372, 880, 130), (1410, 880, 120)]), 14)
    fade_top(L['near_front_lower'], 612, 690)

    # The forearm of the upper layer is too short for that: it gets the forearm of the lower one, which lies exactly there.
    # Only a core of it, so that nothing sticks out in front of a folded paw.
    for upper, lower, core in (('near_front_upper', 'near_front_lower', [(1296, 700, 74), (1310, 780, 50), (1316, 800, 42)]),
                               ('far_front_upper', 'far_front_lower', [(1106, 700, 60), (1106, 780, 46), (1108, 800, 40)])):
        fade_bottom(L[upper], 742, 782)
        a0, a1 = L[upper][..., 3:] / 255, L[lower][..., 3:] / 255 * smooth(-chain(core) / 12)[..., None]
        out = a1 + a0 * (1 - a1)
        L[upper][..., :3] = np.where(out > 1e-4, (L[lower][..., :3] * a1 + L[upper][..., :3] * a0 * (1 - a1)) / np.maximum(out, 1e-4), 0)
        L[upper][..., 3:] = out * 255
    for n, y0, y1 in (('near_hind_thigh', 764, 790), ('far_hind_thigh', 746, 772)):
        fade_bottom(L[n], y0, y1)

    # 4. The face and the neck.
    for n in LAYERS:
        L[n] = reshape(L[n])

    # 5. A shorter body.
    L['body'] = shorten(L['body'])
    for n in FRONT:
        layer = np.zeros_like(L[n])
        layer[:, :W - SHORTEN] = L[n][:, SHORTEN:]
        L[n] = layer
    for n in ('body', 'head', 'near_front_upper'):
        L[n] = slim_chest(L[n])
    cut(L['body'], polygon(THROAT), 22)
    refill(L['body'], smooth(1.6 - 1.6 * np.hypot((XX - 1050) / 62, (YY - 626) / 44)), 84, -6)
    # The front of the leg is only the leg, without the fur of the chest: that would come along when the leg reaches forward.
    for n in ('near_front_upper', 'near_front_lower'):
        cut(L[n], polygon([(1150, 440), (1196, 540), (1212, 600), (1228, 660), (1238, 712), (1420, 712), (1420, 440)]), 26)
    shift_joints()

    # 6. Long fur. Where two layers of the coat meet there is no outline: a leg on the body, the two halves of a leg, the ruff.
    before = {n: L[n].copy() for n in LAYERS}
    def cover(*names):
        return np.max([before[n][..., 3] for n in names], 0) > 128
    meets = {
        'head': ('body', 'near_front_upper'), 'body': ('tail', 'head'), 'tail': ('body',),
        'near_hind_thigh': ('body', 'near_hind_foot'), 'near_hind_foot': ('near_hind_thigh',),
        'near_front_upper': ('body', 'near_front_lower', 'head'), 'near_front_lower': ('near_front_upper',),
        'far_hind_thigh': ('body', 'far_hind_foot', 'near_hind_thigh'), 'far_hind_foot': ('far_hind_thigh',),
        'far_front_upper': ('body', 'far_front_lower'), 'far_front_lower': ('far_front_upper',),
    }
    for n, others in meets.items():
        rig_fur.grow(n, L[n], cover(*others))

    # 7. One grade for all layers.
    def over(bottom, top):
        a = top[..., 3:] / 255
        return np.concatenate([bottom[..., :3] * (1 - a) + top[..., :3] * a, np.maximum(bottom[..., 3:], top[..., 3:])], -1)
    whole = np.zeros((H, W, 4), np.float32)
    for n in LAYERS[:-1]:
        whole = over(whole, L[n])
    opt = cfg.get('rig', {})
    target = cfg['target']
    lab = to_lab(np.clip(np.round(whole[..., :3]), 0, 255).astype(np.uint8))
    src = measure(lab, whole[..., 3] / 255.0)
    k = opt.get('strength', 1.0)
    contrast = 1 + (target['Lstd'] / src['Lstd'] - 1) * opt.get('contrastStrength', 0.7) * k
    chroma = (1 + (target['C'] / src['C'] - 1) * k) * opt.get('saturation', 1.0)
    for n in LAYERS:
        img = L[n]
        q = to_lab(np.clip(np.round(img[..., :3]), 0, 255).astype(np.uint8))
        q[..., 0] = (q[..., 0] - src['L']) * contrast + src['L'] + (target['L'] - src['L']) * k + opt.get('lightness', 0)
        q[..., 1] = q[..., 1] * chroma + (target['a'] - src['a'] * chroma) * k * opt.get('castStrength', 0.8)
        q[..., 2] = q[..., 2] * chroma + (target['b'] - src['b'] * chroma) * k * opt.get('castStrength', 0.8)
        rgb = to_rgb8(q)
        out = np.dstack([rgb, np.clip(np.round(img[..., 3]), 0, 255).astype(np.uint8)])
        out[out[..., 3] == 0] = 0
        Image.fromarray(out, 'RGBA').save(os.path.join(OUT, n + '.png'), compress_level=6)
    print('whole cat before:', {a: round(b, 1) for a, b in src.items()}, ' target:', target)


if __name__ == '__main__':
    main()
