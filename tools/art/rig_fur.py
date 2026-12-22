"""Grows long fur on the rig layers (used by rig_prepare.py): tufts and single hairs along the outline, and loose tufts on the
coat, in the colours of the fur they grow from and in the direction it lies. All places are canvas pixels of the finished layers."""
import numpy as np

H, W = 1024, 2048
AMOUNT = 1.0        # length of all fur; 0 = none
RNG = np.random.default_rng(12)

# Where the fur is long: layer -> [(x, y, reach x, reach y, length)]; between the places the lengths blend, elsewhere REST applies.
LONG = {
    'head': [(1330, 420, 90, 90, 24), (1290, 540, 110, 70, 26), (1130, 270, 70, 60, 30), (1190, 200, 60, 50, 22)],
    'body': [(820, 660, 330, 60, 64), (1130, 640, 130, 60, 34), (500, 520, 60, 110, 40), (800, 310, 420, 50, 15), (1280, 600, 90, 70, 22)],
    'tail': [(560, 230, 300, 300, 54)],
    'near_hind_thigh': [(500, 560, 80, 90, 52), (560, 640, 60, 50, 46), (770, 630, 60, 60, 22)],
    'far_hind_thigh': [(480, 600, 60, 90, 32)],
    'near_front_upper': [(1040, 640, 60, 70, 34), (1270, 590, 70, 60, 16)],
    'near_hind_foot': [(590, 720, 50, 40, 12)],
    'near_front_lower': [(1080, 730, 40, 50, 14)],
}
REST = {'head': 0, 'body': 14, 'tail': 42, 'near_hind_thigh': 7, 'far_hind_thigh': 6, 'near_front_upper': 8, 'far_front_upper': 5,
        'near_hind_foot': 4, 'near_front_lower': 4, 'far_hind_foot': 4, 'far_front_lower': 4}
# Loose tufts on the coat itself: how many per 1000 square pixels, and their length compared with the outline there.
COAT = {'head': 0.3, 'body': 0.35, 'tail': 0.35, 'near_hind_thigh': 0.4, 'near_front_upper': 0.25, 'far_hind_thigh': 0.2}


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def length_at(name, x, y):
    top, total = np.zeros_like(x), np.zeros_like(x)
    for cx, cy, rx, ry, length in LONG.get(name, ()):
        w = np.exp(-1.2 * (((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2))
        top += w * length
        total += w
    rest = 0.35
    out = (top + rest * REST.get(name, 0)) / (total + rest)
    if name == 'head':
        # No long hair on the face: right of a line from behind the ear to the throat.
        out *= smooth((1262 + np.clip(y - 200, 0, None) * 0.62 - x) / 40 + 0.5)
    if name.endswith(('foot', 'lower')):
        out *= smooth((835 - y) / 40)
    if name.endswith(('thigh', 'upper')):
        out *= smooth((775 - y) / 40)
    return out * AMOUNT


def lie(name, x, y):
    """Unit vectors: the direction the fur lies."""
    if name == 'head':
        dx, dy = x - 1320, y - 235
        n = np.hypot(dx, dy) + 1e-3
        fx, fy = dx / n - 0.25, dy / n + 0.55
    elif name == 'tail':
        dx, dy = x - 640, y - 262
        n = np.hypot(dx, dy) + 1e-3
        fx, fy = -dy / n, dx / n
    elif name == 'body':
        t = smooth((y - 315) / 330)
        fx, fy = -1 + 0.65 * t, 0.12 + 0.9 * t
    elif 'hind' in name:
        fx, fy = np.full_like(x, -0.5), np.full_like(x, 0.86)
    else:
        fx, fy = np.full_like(x, -0.25), np.full_like(x, 0.97)
    n = np.hypot(fx, fy)
    return fx / n, fy / n


def blur(a, r):
    for axis in (0, 1):
        pad = [(r + 1, r) if k == axis else (0, 0) for k in range(a.ndim)]
        c = np.cumsum(np.pad(a, pad, mode='edge'), axis=axis, dtype=np.float64)
        hi, lo = [slice(None)] * a.ndim, [slice(None)] * a.ndim
        hi[axis], lo[axis] = slice(2 * r + 1, None), slice(None, -2 * r - 1)
        a = ((c[tuple(hi)] - c[tuple(lo)]) / (2 * r + 1)).astype(np.float32)
    return a


def paint(img, root, mid, tip, wide, colour, strength, grow):
    """Draws tapered hairs (quadratic curves root - mid - tip) over a layer. grow: share of the length over which a hair fades in."""
    if len(root) == 0:
        return
    long = np.hypot(*(tip - root).T)
    steps = int(np.ceil(long.max() / 0.8))
    t = np.linspace(0, 1, steps)[None, :]
    # Short hairs need fewer samples: the rest are dropped.
    keep = np.arange(steps)[None, :] % np.maximum(1, (steps * 0.8 / np.maximum(long, 1)).astype(int))[:, None] == 0
    px = (1 - t) ** 2 * root[:, :1] + 2 * t * (1 - t) * mid[:, :1] + t * t * tip[:, :1]
    py = (1 - t) ** 2 * root[:, 1:] + 2 * t * (1 - t) * mid[:, 1:] + t * t * tip[:, 1:]
    width = wide[:, None] * (1 - 0.75 * t)
    alpha = strength[:, None] * smooth(t / np.maximum(grow[:, None], 1e-3)) * (1 - 0.55 * t ** 2)
    light = 0.9 + 0.22 * t
    n = len(root)
    who = np.broadcast_to(np.arange(n)[:, None], keep.shape)[keep]
    px, py, width, alpha, light = px[keep], py[keep], width[keep], alpha[keep], np.broadcast_to(light, keep.shape)[keep]
    cover = np.zeros(H * W, np.float32)
    weight = np.zeros(H * W, np.float32)
    mix = np.zeros((3, H * W), np.float32)
    ix, iy = np.round(px).astype(int), np.round(py).astype(int)
    for oy in range(-2, 3):
        for ox in range(-2, 3):
            x, y = ix + ox, iy + oy
            d2 = (x - px) ** 2 + (y - py) ** 2
            a = alpha * np.exp(-d2 / np.maximum(0.28, (width * 0.55) ** 2))
            ok = (a > 0.01) & (x >= 0) & (x < W) & (y >= 0) & (y < H)
            at = y[ok] * W + x[ok]
            np.maximum.at(cover, at, a[ok].astype(np.float32))
            weight += np.bincount(at, a[ok], H * W).astype(np.float32)
            for c in range(3):
                mix[c] += np.bincount(at, a[ok] * colour[who[ok], c] * light[ok], H * W).astype(np.float32)
    a = np.clip(cover, 0, 1).reshape(H, W, 1)
    rgb = (mix / np.maximum(weight, 1e-6)).T.reshape(H, W, 3)
    under = img[..., 3:] / 255
    out = a + under * (1 - a)
    img[..., :3] = np.where(out > 1e-4, (rgb * a + img[..., :3] * under * (1 - a)) / np.maximum(out, 1e-4), img[..., :3]).clip(0, 255)
    img[..., 3:] = out * 255


def tufts(img, look, solid, bx, by, dx, dy, length, count_base, strength, spread, grow, bow=None):
    """Tufts: hairs that start side by side and meet near one tip. bx, by: roots; dx, dy: direction; bow: the way they stand up
    first before they lie down (x, y), so they swing instead of sticking out."""
    n = len(bx)
    if n == 0:
        return
    per = count_base
    who = np.repeat(np.arange(n), per)
    side = RNG.normal(0, 1, len(who)) * spread[who]
    back = RNG.uniform(2, 9, len(who)) + length[who] * 0.12
    root = np.stack([bx[who] - dy[who] * side - dx[who] * back, by[who] + dx[who] * side - dy[who] * back], -1)
    reach = length * RNG.uniform(0.6, 1.2, n)
    each = reach[who] * RNG.uniform(0.55, 1.08, len(who))
    drift = RNG.normal(0, 0.1, len(who)) * reach[who]
    tip = np.stack([bx[who] + dx[who] * each - dy[who] * (drift + side * 0.35), by[who] + dy[who] * each + dx[who] * (drift + side * 0.35)], -1)
    mid = (root + tip) / 2
    if bow is not None:
        mid += np.stack([bow[0][who], bow[1][who]], -1) * (each * RNG.uniform(0.12, 0.3, len(who)))[:, None]
    # Colour: the fur a little inside the outline.
    sx = np.clip(np.round(root[:, 0] - dx[who] * 6).astype(int), 0, W - 1)
    sy = np.clip(np.round(root[:, 1] - dy[who] * 6).astype(int), 0, H - 1)
    good = solid[sy, sx]
    shade = RNG.normal(1.0, 0.1, len(who))[:, None] * RNG.normal(1.0, 0.07, n)[who][:, None]
    colour = np.clip(look[sy, sx] * shade, 0, 255)
    paint(img, root[good], mid[good], tip[good], RNG.uniform(1.5, 2.9, len(who))[good], colour[good],
          (strength * RNG.uniform(0.6, 1.0, len(who)))[good], np.full(len(who), grow)[good])


def grow(name, img, covered):
    """Adds the fur to one layer. covered: where another layer already continues the coat (no outline there)."""
    if name not in REST or AMOUNT <= 0:
        return
    a = img[..., 3] / 255
    solid = a > 0.85
    look = blur(img[..., :3] * a[..., None], 2) / np.maximum(blur(a[..., None], 2), 1e-3)
    soft = blur(a, 5)
    gy, gx = np.gradient(soft)
    inside = a >= 0.5
    edge = inside & ~(np.roll(inside, 1, 0) & np.roll(inside, -1, 0) & np.roll(inside, 1, 1) & np.roll(inside, -1, 1))
    y, x = np.nonzero(edge)
    n = np.hypot(gx[y, x], gy[y, x]) + 1e-6
    nx, ny = -gx[y, x] / n, -gy[y, x] / n
    ox, oy = np.clip(np.round(x + nx * 9).astype(int), 0, W - 1), np.clip(np.round(y + ny * 9).astype(int), 0, H - 1)
    long = length_at(name, x.astype(float), y.astype(float))
    ok = ~covered[oy, ox] & (long > 3)
    x, y, nx, ny, long = x[ok].astype(float), y[ok].astype(float), nx[ok], ny[ok], long[ok]
    fx, fy = lie(name, x, y)

    # Loose tufts on the coat first, below the outline.
    if name in COAT:
        ys, xs = np.nonzero(solid)
        picked = RNG.choice(len(ys), int(len(ys) / 1000 * COAT[name] * 8), replace=False)
        cx, cy = xs[picked].astype(float), ys[picked].astype(float)
        cl = length_at(name, cx, cy)
        good = cl > 14
        cx, cy, cl = cx[good], cy[good], np.minimum(cl[good], 48) * 0.95
        dx, dy = lie(name, cx, cy)
        turn = RNG.normal(0, 0.16, len(cx))
        dx, dy = dx * np.cos(turn) - dy * np.sin(turn), dx * np.sin(turn) + dy * np.cos(turn)
        tufts(img, look, solid, cx, cy, dx, dy, cl, 9, 0.5, np.full(len(cx), 4.0), 0.45)

    def along(normal, wild):
        turn = RNG.normal(0, wild, len(x))
        # Hair that would lie flat into the body stands up a little more.
        into = np.clip(-(fx * nx + fy * ny), 0, 1)
        dx, dy = fx * 0.9 + nx * (normal + into), fy * 0.9 + ny * (normal + into)
        m = np.hypot(dx, dy) + 1e-6
        dx, dy = dx / m, dy / m
        return dx * np.cos(turn) - dy * np.sin(turn), dx * np.sin(turn) + dy * np.cos(turn)

    # Short soft hairs everywhere, tufts, then a few long single hairs.
    for share, normal, wild, size, per, strength, spread in (
            (0.85, 0.75, 0.32, 0.45, 2, 0.7, 2.2), (0.13, 0.42, 0.17, 1.05, 15, 0.9, 6.0), (0.05, 0.5, 0.25, 1.3, 2, 0.5, 2.0)):
        pick = RNG.random(len(x)) < share * np.clip(22 / np.maximum(long, 1), 0.7, 1.6)
        dx, dy = along(normal, wild)
        tufts(img, look, solid, x[pick], y[pick], dx[pick], dy[pick], long[pick] * size, per, strength,
              np.full(int(pick.sum()), spread) * np.clip(long[pick] / 30, 0.5, 1.4), 0.2, (nx[pick], ny[pick]))
