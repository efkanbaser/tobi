"""
Prepares the turned heads of the side rig: reads the untouched art in app/content/rig/head/source/ and writes the layers Tobi uses
to app/content/rig/head/ (half the size, that is the scale of the side rig), and two small layers for the side view:

  1. the ruff is made slimmer below the cheeks and melts into the fur of the chest (he is a long-haired tabby, not a lion);
  2. the colours of the fur are moved to those of the side head;
  3. side/neck.png: the side head without its face and ears. It lies under a turned head;
  4. side/tongue.png: the tip of his tongue, for licking (painted here).

Run it from anywhere, after rig_prepare.py: python tools/art/rig_head.py
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
RIG = os.path.join(HERE, '..', '..', 'app', 'content', 'rig')
SRC, OUT, SIDE = os.path.join(RIG, 'head', 'source'), os.path.join(RIG, 'head'), os.path.join(RIG, 'side')
LAYERS = ('ear_far', 'head', 'eyes', 'pupils', 'lids_half', 'lids_closed', 'mouth_open', 'mouth_yawn', 'ear_near')
SIZE = 1024
YY, XX = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)

# Per view: the middle line of the face below the eyes, how far to its sides the ruff keeps its shape (left, right), and between
# which heights the ruff melts away (at the middle line; higher up toward the sides).
VIEWS = {
    'front': dict(middle=512, keep=(150, 150), slim=0.42, fade=(770, 868), rise=0.42),
    'quarter': dict(middle=560, keep=(210, 110), slim=0.42, fade=(770, 868), rise=0.34),
}
SLIM_FROM, SLIM_TO = 560, 780
# The side head is cut away in front of this line (canvas pixels of the side rig).
NECK = [(1140, 0), (1158, 150), (1206, 240), (1290, 322), (1350, 396), (1384, 470), (1500, 520), (1500, 0)]
NECK_BACK = [(1090, 0), (1108, 188), (1196, 256), (1282, 330), (1340, 402), (1372, 472), (1500, 520), (1500, 0)]
MOUTH = (1410, 348)


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def load(path):
    return np.array(Image.open(path).convert('RGBA')).astype(np.float32)


def save(img, path):
    Image.fromarray(img.clip(0, 255).astype(np.uint8)).save(path)


def pre(img):
    return np.concatenate([img[..., :3] * (img[..., 3:] / 255), img[..., 3:]], -1)


def straight(img):
    return np.concatenate([np.where(img[..., 3:] > 0.5, img[..., :3] / np.maximum(img[..., 3:] / 255, 1e-3), 0), img[..., 3:]], -1)


def slim_ruff(img, view):
    """Draws the ruff in toward the middle line; the face itself is not touched."""
    p = pre(img)
    out = np.zeros_like(p)
    x = np.arange(SIZE, dtype=np.float32)
    for y in range(SIZE):
        k = view['slim'] * smooth((y - SLIM_FROM) / (SLIM_TO - SLIM_FROM))
        if k < 1e-3:
            out[y] = p[y]
            continue
        d = x - view['middle']
        left, right = view['keep']
        away = np.where(d < 0, np.maximum(-d - left, 0), np.maximum(d - right, 0))
        near = np.where(d < 0, np.minimum(-d, left), np.minimum(d, right))
        source = view['middle'] + np.sign(d) * (near + away / (1 - k))
        for c in range(4):
            out[y, :, c] = np.interp(source, x, p[y, :, c], left=0, right=0)
    return straight(out)


def melt_ruff(img, view):
    """Fades the ends of the ruff strand by strand."""
    grey = img[..., :3].mean(-1)
    soft = np.array(Image.fromarray(grey.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(7))).astype(np.float32)
    strand = np.clip((grey - soft) / 26, -1, 1)
    d = XX - view['middle']
    left, right = view['keep']
    away = np.where(d < 0, np.maximum(-d - left * 0.5, 0), np.maximum(d - right * 0.5, 0))
    a, b = view['fade']
    level = YY + view['rise'] * away - strand * 26
    img[..., 3] *= 1 - smooth((level - a) / (b - a))
    return img


def lab(rgb):
    c = rgb / 255
    c = np.where(c > 0.04045, ((c + 0.055) / 1.055) ** 2.4, c / 12.92)
    m = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]])
    f = (c @ m.T) / np.array([0.9505, 1.0, 1.089])
    f = np.where(f > 0.008856, np.cbrt(f), 7.787 * f + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def rgb(l):
    y = (l[..., 0] + 16) / 116
    f = np.stack([y + l[..., 1] / 500, y, y - l[..., 2] / 200], -1)
    c = np.where(f ** 3 > 0.008856, f ** 3, (f - 16 / 116) / 7.787) * np.array([0.9505, 1.0, 1.089])
    m = np.linalg.inv(np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]]))
    c = np.clip(c @ m.T, 0, 1)
    return np.where(c > 0.0031308, 1.055 * c ** (1 / 2.4) - 0.055, 12.92 * c) * 255


def half(img):
    p = pre(img)
    n = SIZE // 2
    q = np.stack([np.array(Image.fromarray(p[..., c]).resize((n, n), Image.LANCZOS)) for c in range(4)], -1).clip(0, 255)
    return straight(q)


def fur_of(img, box):
    x0, y0, x1, y1 = box
    part = img[y0:y1, x0:x1]
    return lab(part[part[..., 3] > 250][:, :3])


def tufts(cut, width, height):
    """Tufts of fur along the cut of the neck: looking back over his shoulder that cut is the outline of his neck."""
    s = 4
    big = Image.new('L', (520 * s, 520 * s), 0)
    draw = ImageDraw.Draw(big)
    rng = np.random.default_rng(7)
    line = np.array(cut[1:6], dtype=np.float32)
    for a, b in zip(line[:-1], line[1:]):
        along = (b - a) / np.linalg.norm(b - a)
        out = np.array([along[1], -along[0]])
        for t in np.arange(0, 1, 2.2 / np.linalg.norm(b - a)):
            lie = along * rng.uniform(0.75, 1.0) + out * rng.uniform(0.18, 0.5)
            lie /= np.linalg.norm(lie)
            across = np.array([-lie[1], lie[0]])
            length, wide = rng.uniform(16, 34), rng.uniform(2.2, 4.2)
            root = a + (b - a) * t - out * 5
            shape = [root - across * wide, root + lie * length * 0.5 - across * wide * 0.7 + out * 1.5, root + lie * length, root + lie * length * 0.5 + across * wide * 0.7 + out * 1.5, root + across * wide]
            draw.polygon([((x - 1000) * s, y * s) for x, y in shape], fill=255)
    small = big.resize((520, 520), Image.LANCZOS)
    full = Image.new('L', (width, height), 0)
    full.paste(small, (1000, 0))
    return np.array(full).astype(np.float32) / 255


def main():
    side = load(os.path.join(SIDE, 'head.png'))
    want = fur_of(side, (1170, 300, 1330, 460))
    for name, view in VIEWS.items():
        head = load(os.path.join(SRC, name + '_head.png'))
        ruff = fur_of(head, (230, 600, 430, 760))
        move = want.mean(0) - ruff.mean(0)
        gain = np.clip(want[:, 0].std() / ruff[:, 0].std(), 0.9, 1.3)
        print(f'{name}: ruff Lab {ruff.mean(0).round(1)} contrast {ruff[:, 0].std():.1f}, side {want.mean(0).round(1)} contrast {want[:, 0].std():.1f}')
        for layer in LAYERS:
            img = load(os.path.join(SRC, f'{name}_{layer}.png'))
            if layer in ('head', 'mouth_open', 'mouth_yawn'):
                # Only the ruff changes colour; the face keeps its own.
                w = smooth((YY - 560) / 160)[..., None] * (0.35 if layer != 'head' else 1)
                if layer == 'head':
                    w = np.maximum(w, 0.5 * smooth((np.abs(XX - view['middle']) - 200) / 80)[..., None])
                c = lab(img[..., :3])
                c = c * (1 - w) + (np.concatenate([(c[..., :1] - ruff[:, 0].mean()) * gain + ruff[:, 0].mean(), c[..., 1:]], -1) + move) * w
                img[..., :3] = rgb(c)
                img = slim_ruff(img, view)
                if layer == 'head':
                    img = melt_ruff(img, view)
            save(half(img), os.path.join(OUT, f'{name}_{layer}.png'))

    # Looking back over his shoulder is the three-quarter head mirrored; what was the back of his neck then lies on the side of his
    # chest. There the fur ends along the cheek, strand by strand, so that one line runs from the chest up to the ear.
    back = load(os.path.join(OUT, 'quarter_head.png'))
    n = SIZE // 2
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    grey = back[..., :3].mean(-1)
    soft = np.array(Image.fromarray(grey.clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4))).astype(np.float32)
    strand = np.clip((grey - soft) / 22, -1, 1)
    edge = np.interp(yy[:, 0], [0, 205, 250, 300, 340, 372, 400], [104, 116, 112, 112, 122, 150, 215])[:, None]
    back[..., 3] *= smooth((xx - edge + strand * 9) / 26)
    back[..., 3] *= 1 - smooth((yy - 372 - strand * 12) / 42)
    save(back, os.path.join(OUT, 'back_head.png'))

    # The neck: the side head without its face; one more, a little lower, for looking back over his shoulder.
    for name, cut in (('neck.png', NECK), ('neck_back.png', NECK_BACK)):
        mask = Image.new('L', (side.shape[1], side.shape[0]), 0)
        ImageDraw.Draw(mask).polygon(cut, fill=255)
        gone = np.array(mask.filter(ImageFilter.GaussianBlur(2))).astype(np.float32) / 255
        gone *= 1 - tufts(cut, side.shape[1], side.shape[0])
        neck = side.copy()
        neck[..., 3] *= 1 - gone
        save(neck, os.path.join(SIDE, name))

    # The tongue, at the mouth, pointing forward and down.
    s = 8
    big = Image.new('RGBA', (80 * s, 80 * s), (0, 0, 0, 0))
    draw = ImageDraw.Draw(big)
    draw.rounded_rectangle((12 * s, 28 * s, 60 * s, 52 * s), 12 * s, fill=(214, 112, 118, 255))
    draw.rounded_rectangle((14 * s, 30 * s, 58 * s, 42 * s), 6 * s, fill=(232, 142, 144, 255))
    draw.line((14 * s, 41 * s, 52 * s, 41 * s), fill=(190, 86, 96, 255), width=2 * s)
    big = big.filter(ImageFilter.GaussianBlur(1.2 * s)).rotate(-52, resample=Image.BICUBIC, center=(12 * s, 40 * s)).resize((80, 80), Image.LANCZOS)
    tongue = Image.new('RGBA', (side.shape[1], side.shape[0]), (0, 0, 0, 0))
    tongue.paste(big, (MOUTH[0] - 12, MOUTH[1] - 40))
    tongue.save(os.path.join(SIDE, 'tongue.png'))


if __name__ == '__main__':
    main()
