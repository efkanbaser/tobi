"""Prepares his old drawings for the keyboard: Tobi facing you, a few whole drawings that simply follow one another (no pictures in between).

    python3 tools/art/rig_front.py        (needs numpy, Pillow and opencv)

Reads app/content/rig/front/source/, writes app/content/rig/front/front_*.png and front.json. All pictures but the arm share one canvas:
the middle of his body at GROUND, PER_SIZE pixels are one cat size. The drawings get the colour of the rig's coat; those he types in have
no front legs, because the arms are pictures of their own.
"""
import json
import os

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
DIR = os.path.join(HERE, '..', '..', 'app', 'content', 'rig', 'front')
W, H, GROUND, PER_SIZE = 560, 470, (280, 380), 360
# name: x of the middle and y of the ground in the source picture, scale
PLACES = {
    'up': (192, 330, 1.131), 'left': (192, 330, 1.131), 'right': (192, 330, 1.131), 'down': (192, 329, 1.131),
    'half': (192, 330, 1.131), 'closed': (193, 330, 1.131), 'low': (192, 329, 1.02), 'mid': (192, 329, 1.072), 'chest': (218, 320, 1.045),
    'turn2': (211, 240, 1.545), 'turn1': (202.2, 240, 1.51),
}
FLANK = [(147, 0), (147, 104), (144, 128), (141, 150), (139, 168), (136, 180), (128, 192), (0, 196), (0, 0)]
LEG = [(236, 190), (252, 178), (282, 176), (297, 196), (294, 232), (292, 330), (232, 330), (232, 232)]
ARM = [(138, 150), (137, 185), (135, 212), (132, 240), (126, 262), (117, 284), (103, 300), (89, 312), (87, 324), (96, 331), (118, 331), (131, 322), (140, 300), (152, 276), (163, 248), (172, 222), (178, 196), (176, 165), (166, 150)]
SHOULDER, PAW = (157, 170), (107, 330)


def load(name):
    return np.array(Image.open(os.path.join(DIR, 'source', name + '.png')).convert('RGBA')).astype(np.float32)


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def picture(a):
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))


def blur(m, r):
    return np.array(picture(m * 255).filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255


def mask(shape, points, r):
    m = Image.new('L', (shape[1] * 4, shape[0] * 4), 0)
    ImageDraw.Draw(m).polygon([(x * 4, y * 4) for x, y in points], fill=255)
    m = np.array(m.resize((shape[1], shape[0]), Image.LANCZOS)).astype(np.float32) / 255
    return blur(m, r) if r else m


def ragged(shape, seed, wide, high=5):
    rng = np.random.default_rng(seed)
    n = Image.fromarray((rng.random((shape[0] // high + 1, shape[1] // wide + 1)) * 255).astype(np.uint8))
    return np.array(n.resize((shape[1], shape[0]), Image.BICUBIC)).astype(np.float32) / 255 - 0.5


def put(a, name):
    """On the common canvas (premultiplied while scaling, so that no dark or light rim appears)."""
    x, y, s = PLACES[name]
    a = a.copy()
    a[..., :3] *= a[..., 3:] / 255
    box = (x - GROUND[0] / s, y - GROUND[1] / s, x + (W - GROUND[0]) / s, y + (H - GROUND[1]) / s)
    out = np.stack([np.array(Image.fromarray(a[..., c]).transform((W, H), Image.EXTENT, box, Image.BICUBIC)) for c in range(4)], -1)
    al = np.clip(out[..., 3:], 0, 255)
    out[..., :3] = np.where(al > 1, out[..., :3] / np.maximum(al, 1) * 255, 0)
    out[..., 3] = al[..., 0]
    # The old drawings are a little soft, and softer still when they are enlarged.
    soft = np.array(picture(out[..., :3]).filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32)
    out[..., :3] += (out[..., :3] - soft) * 0.55
    out[..., 3] = 255 * smooth((out[..., 3] / 255 - 0.25) / 0.6)
    return out


def save(a, name):
    picture(a).save(os.path.join(DIR, 'front_' + name + '.png'))


# The coat of the side rig (LAB): mean and spread.
COAT = np.array([100.4, 133.9, 141.8], np.float32), np.array([28.7, 1.7, 3.5], np.float32)


def coat(a, ref_mean, ref_dev, mean, dev, share):
    """The colour and the contrast of the coat of the rig."""
    out = a.copy()
    lab = cv2.cvtColor(np.clip(a[..., :3], 0, 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    new = (lab - mean) / dev * ref_dev + ref_mean
    lab = lab + (new - lab) * share
    out[..., :3] = cv2.cvtColor(np.clip(lab, 0, 255).astype(np.uint8), cv2.COLOR_LAB2RGB)
    return out


def tones(a, region):
    x0, y0, x1, y1 = region
    part = a[y0:y1, x0:x1]
    lab = cv2.cvtColor(np.clip(part[..., :3], 0, 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    p = lab[part[..., 3] > 230]
    return p.mean(0), p.std(0)


def main():
    # The chest without front legs: one leg is cut off, the place of the other one is filled with the other side.
    chest = load('chest')
    h, w = chest.shape[:2]
    other = np.zeros_like(chest)
    for x in range(w):
        m = 2 * 218 - x
        if 0 <= m < w:
            other[:, x] = chest[:, m]
    leg = mask(chest.shape, LEG, 5) * smooth((other[..., 3] - 200) / 40)
    chest[..., :3] = chest[..., :3] * (1 - leg[..., None]) + other[..., :3] * leg[..., None]
    keep = 1 - mask(chest.shape, FLANK, 0)
    chest[..., 3] *= smooth((blur(keep, 2.2) - 0.5) * 2.2 + 0.5 + ragged(chest.shape, 3, 3) * 0.7)
    chest = put(chest, 'chest')

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    views = {n: put(load(n), n) for n in ('up', 'left', 'right', 'down', 'half', 'closed', 'low', 'mid', 'turn1', 'turn2')}
    views['sit'] = views['up'].copy()
    up = views['up']
    # Where the front legs are in the drawings: there the clean chest comes in, tuft by tuft. The outline stays that of the drawing.
    legs = mask((H, W), [(230, 214), (246, 196), (280, 188), (314, 196), (330, 214), (336, 262), (330, 300), (330, 400), (230, 400), (230, 300), (224, 262)], 7)
    legs = smooth((legs - 0.5) * 1.6 + 0.5 + ragged((H, W), 21, 5, 9) * 0.5) * (chest[..., 3] > 200)
    tone = np.array([np.mean(up[250:290, 200:220, c]) / max(1, np.mean(chest[250:290, 200:220, c])) for c in range(3)])
    print('tone', tone.round(2))
    for name in ('up', 'left', 'right', 'down'):
        v = views[name]
        v[..., :3] = v[..., :3] * (1 - legs[..., None]) + chest[..., :3] * tone * legs[..., None]
    # One coat for all of them.
    ref_mean, ref_dev = COAT
    for name, v in views.items():
        mean, dev = tones(v, (150, 200, 420, 320))
        views[name] = coat(v, ref_mean, np.minimum(ref_dev, dev * 1.5), mean, dev, 0.9)

    for old in os.listdir(DIR):
        if old.startswith('front_') and old.endswith('.png'):
            os.remove(os.path.join(DIR, old))
    # Which drawings follow one another on each way. sit is up with his front legs.
    ways = {'turn': ['turn1', 'turn2', 'sit'], 'settle': ['up'], 'crouch': ['sit', 'mid', 'low'], 'keys': ['up', 'down'], 'left': ['up', 'left'], 'right': ['up', 'right']}
    for name in sorted({n for way in ways.values() for n in way}):
        save(views[name], name)

    # Crouching: his face and ruff once more, to lie over the upper ends of the arms.
    ruff = views['low'].copy()
    ruff[..., 3] *= 1 - smooth((np.sqrt(((xx - 299) / 104) ** 2 + ((yy - 214) / 72) ** 2) - 0.86 + ragged((H, W), 41, 5, 8) * 0.16) / 0.16)
    save(ruff, 'ruff')

    # The eyelids: only the eyes of the sleepy drawings, on their place.
    eyes = np.zeros((H, W), np.float32)
    for ex in (255.5, 304.5):
        eyes = np.maximum(eyes, smooth((1.25 - np.sqrt(((xx - ex) / 19) ** 2 + ((yy - 124) / 14) ** 2)) / 0.35))
    for name in ('half', 'closed'):
        v = views[name].copy()
        v[..., 3] *= eyes
        save(v, name)

    arm = coat(load('arm'), ref_mean, ref_dev, *tones(load('arm'), (95, 190, 180, 320)), 0.5)
    ay, _ = np.mgrid[0:arm.shape[0], 0:arm.shape[1]].astype(np.float32)
    arm[..., 3] *= mask(arm.shape, ARM, 1.1) * smooth((ay - 150 + ragged(arm.shape, 5, 4) * 30) / 62)
    save(arm, 'arm')

    data = {
        '_about': 'Made by tools/art/rig_front.py. Points are pixels of the pictures; perSize pixels are one cat size.',
        'perSize': PER_SIZE, 'ground': list(GROUND), 'size': [W, H], 'armSize': [arm.shape[1], arm.shape[0]],
        'arm': [list(SHOULDER), list(PAW)], 'armScale': 1.045,
        'shoulders': [[238, 232], [322, 232]], 'lowShoulders': [[238, 258], [358, 258]],
        'eyes': [[255.5, 124], [304.5, 124]], 'lowEyes': [[273, 224], [326, 224]],
        'clips': ways,
    }
    with open(os.path.join(DIR, 'front.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(data, f, indent=2)
        f.write('\n')


if __name__ == '__main__':
    main()
