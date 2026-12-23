"""Prepares his old drawings for the keyboard: Tobi facing you, a few whole drawings that simply follow one another (no pictures in between).

    python3 tools/art/rig_front.py        (needs numpy, Pillow and opencv)

Reads app/content/rig/front/source/, writes app/content/rig/front/front_*.png and front.json. All pictures but the arm share one canvas:
the middle of his body at GROUND, PER_SIZE pixels are one cat size. The drawings get the colour of the rig's coat; those he types in have
no front legs, because the arms are pictures of their own. The same kind of drawings are used when he turns around.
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
    'stand1': (203, 240, 1.66), 'stand2': (198, 240, 1.66), 'stand3': (190, 240, 1.66),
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


HEADS = os.path.join(DIR, '..', 'head')
HEAD_SCALE = 0.448       # his head from the side view, at the size of the front drawings
# drawing: which head, mirrored, the middle between the eyes, how narrow the body gets, and where the old head is taken away (soft polygon)
NEW_HEADS = {
    'sit': ('front', False, (280, 111), 0.84, [(150, 0), (410, 0), (410, 150), (150, 150)]),
    'up': ('front', False, (280, 111), 0.84, [(150, 0), (410, 0), (410, 150), (150, 150)]),
    'down': ('front', False, (280, 134), 0.84, [(150, 0), (410, 0), (410, 224), (388, 224), (366, 212), (352, 190), (334, 172), (224, 172), (208, 200), (188, 250), (150, 250)]),
    'left': ('quarter', True, (269, 112), 0.84, [(150, 0), (410, 0), (410, 140), (300, 160), (262, 162), (232, 176), (210, 200), (192, 235), (180, 290), (150, 290)]),
    'right': ('quarter', False, (291, 112), 0.84, [(410, 0), (150, 0), (150, 140), (260, 160), (298, 160), (330, 170), (350, 188), (366, 214), (385, 224), (410, 224)]),
    'turn1': ('quarter', False, (350, 112), 1.0, [(200, 0), (450, 0), (450, 232), (386, 232), (380, 200), (368, 176), (350, 160), (260, 145), (200, 150)]),
    'turn2': ('quarter', False, (316, 111), 0.9, [(180, 0), (450, 0), (450, 260), (378, 260), (364, 205), (346, 178), (318, 162), (240, 158), (216, 172), (180, 200)]),
    'stand1': ('quarter', False, (428, 150), 1.0, [(345, 60), (520, 60), (520, 232), (446, 232), (430, 205), (400, 170), (345, 134)]),
    'stand2': ('quarter', False, (394, 150), 1.0, [(318, 60), (520, 60), (520, 290), (437, 290), (432, 250), (420, 215), (400, 185), (370, 160), (318, 134)]),
    'stand3': ('front', False, (362, 147), 1.0, [(280, 60), (470, 60), (470, 270), (430, 270), (424, 230), (412, 190), (380, 160), (300, 150), (285, 138)]),
}


LYING_EYES = (280, 237)    # lying behind the keyboard
CROUCH = 0.78              # on the way down: how high he still is


def head_of_now(which, mirrored, at, looks_down=False):
    """His head as the side view has it, looking at the viewer or halfway: the same cat, whatever his body does."""
    with open(os.path.join(HEADS, 'head.json'), encoding='utf-8') as f:
        spots = json.load(f)[which]
    middle = [(spots['eyeNear'][i] + spots['eyeFar'][i]) / 2 for i in (0, 1)]
    sx, sy = HEAD_SCALE * (-1 if mirrored else 1), HEAD_SCALE * (0.95 if looks_down else 1)
    out = np.zeros((H, W, 4), np.float32)      # premultiplied
    for part in ('ear_far', 'head', 'eyes', 'pupils') + (('lids_half',) if looks_down else ()) + ('ear_near',):
        a = np.array(Image.open(os.path.join(HEADS, f'{which}_{part}.png')).convert('RGBA')).astype(np.float32)
        a[..., :3] *= a[..., 3:] / 255
        low = 5 if looks_down and part == 'pupils' else 0
        m = np.array([[sx, 0, at[0] - middle[0] * sx], [0, sy, at[1] - middle[1] * sy + low * sy]], np.float32)
        a = cv2.warpAffine(cv2.GaussianBlur(a, (0, 0), 0.8), m, (W, H), flags=cv2.INTER_AREA)
        out = a + out * (1 - a[..., 3:] / 255)
    return out


def fur_cut(away):
    """A cut that ends in tufts of fur, not in a straight or a blurred edge."""
    rng = np.random.default_rng(5)
    def noise(size):
        n = cv2.GaussianBlur(rng.standard_normal((H, W)).astype(np.float32), (0, 0), size)
        return n / n.std()
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    m = cv2.GaussianBlur(np.asarray(mask((H, W), away, 0), np.float32), (0, 0), 1.1)
    return cv2.remap(m, xx + noise(2.2) * 1.5, yy + noise(2.2) * 2.5 + noise(6) * 2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)


def new_head(v, name):
    which, mirrored, at, narrow, away = NEW_HEADS[name]
    a = v.astype(np.float32).copy()
    # The long white whiskers of the old head lie over his chest.
    clean = cv2.morphologyEx(np.clip(a[..., :3], 0, 255).astype(np.uint8), cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5))).astype(np.float32)
    thin = smooth(((a[..., :3] - clean).mean(-1) - 26) / 18)
    yy = np.mgrid[0:H, 0:W][0]
    thin *= smooth((yy - at[1]) / 20) * (1 - smooth((yy - at[1] - 125) / 25))
    a[..., :3] = a[..., :3] * (1 - thin[..., None]) + cv2.GaussianBlur(clean, (0, 0), 1.2) * thin[..., None]
    a[..., :3] *= a[..., 3:] / 255
    a *= (1 - fur_cut(away))[..., None]
    a = cv2.warpAffine(a, np.array([[narrow, 0, GROUND[0] * (1 - narrow)], [0, 1, 0]], np.float32), (W, H), flags=cv2.INTER_CUBIC)
    head = head_of_now(which, mirrored, at, name == 'down')
    return over(head, a)


def over(head, a):
    """The head on a body (both premultiplied), and back to plain colours."""
    out = head + a * (1 - head[..., 3:] / 255)
    al = np.clip(out[..., 3:], 0, 255)
    out[..., :3] = np.where(al > 1, out[..., :3] / np.maximum(al, 1) * 255, 0)
    out[..., 3] = al[..., 0]
    return out


def lying():
    """Lying behind the keyboard: the drawn body without its head (that stood far too high on it), his head low between the shoulders."""
    a = np.array(Image.open(os.path.join(DIR, 'source', 'lie.png')).convert('RGBA')).astype(np.float32)
    a[..., :3] *= a[..., 3:] / 255
    a = cv2.resize(a, (W, H), interpolation=cv2.INTER_AREA)
    a *= (1 - blur(mask((H, W), [(190, 100), (370, 100), (370, 240), (345, 252), (330, 280), (230, 280), (215, 252), (190, 240)], 0), 1.5))[..., None]
    return over(head_of_now('front', False, LYING_EYES), a)


def crouching(v):
    """Halfway down: the sitting body lower, the head as big as ever."""
    a = v.astype(np.float32).copy()
    a[..., :3] *= a[..., 3:] / 255
    a *= (1 - blur(mask((H, W), [(150, 0), (410, 0), (410, 150), (150, 150)], 0), 3))[..., None]
    m = np.array([[0.9, 0, GROUND[0] * 0.1], [0, CROUCH, GROUND[1] * (1 - CROUCH)]], np.float32)
    a = cv2.warpAffine(a, m, (W, H), flags=cv2.INTER_AREA)
    return over(head_of_now('front', False, (280, GROUND[1] - (GROUND[1] - 111) * CROUCH)), a)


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
    views = {n: put(load(n), n) for n in ('up', 'left', 'right', 'down', 'half', 'closed', 'low', 'mid', 'turn1', 'turn2', 'stand1', 'stand2', 'stand3')}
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
    views['mid'], views['low'] = crouching(views['sit']), lying()
    for name in NEW_HEADS:
        views[name] = new_head(views[name], name)

    for old in os.listdir(DIR):
        if old.startswith('front_') and old.endswith('.png'):
            os.remove(os.path.join(DIR, old))
    # Which drawings follow one another on each way. sit is up with his front legs.
    ways = {'turn': ['turn1', 'turn2', 'sit'], 'settle': ['up'], 'crouch': ['sit', 'mid', 'low'], 'keys': ['up', 'down'], 'left': ['up', 'left'], 'right': ['up', 'right']}
    # Turning around, up to the drawing from the front; the way on is the same in the mirror.
    turns = {'stand': ['stand1', 'stand2', 'stand3'], 'sit': ['turn1', 'turn2', 'sit']}
    for name in sorted({n for way in list(ways.values()) + list(turns.values()) for n in way}):
        save(views[name], name)

    # Crouching: his face and ruff once more, to lie over the upper ends of the arms.
    ruff = views['low'].copy()
    ruff[..., 3] *= 1 - smooth((np.sqrt(((xx - 280) / 74) ** 2 + ((yy - 238) / 66) ** 2) - 0.86 + ragged((H, W), 41, 5, 8) * 0.16) / 0.16)
    save(ruff, 'ruff')

    # The eyelids of the same head, on their place over 'up'.
    for name in ('half', 'closed'):
        lids = np.array(Image.open(os.path.join(HEADS, f'front_lids_{name}.png')).convert('RGBA')).astype(np.float32)
        lids[..., :3] *= lids[..., 3:] / 255
        at = NEW_HEADS['up'][2]
        lids = cv2.warpAffine(cv2.GaussianBlur(lids, (0, 0), 0.8), np.array([[HEAD_SCALE, 0, at[0] - 256.25 * HEAD_SCALE], [0, HEAD_SCALE, at[1] - 254.25 * HEAD_SCALE]], np.float32), (W, H), flags=cv2.INTER_AREA)
        al = lids[..., 3:]
        lids[..., :3] = np.where(al > 1, lids[..., :3] / np.maximum(al, 1) * 255, 0)
        save(lids, name)

    arm = coat(load('arm'), ref_mean, ref_dev, *tones(load('arm'), (95, 190, 180, 320)), 0.5)
    ay, _ = np.mgrid[0:arm.shape[0], 0:arm.shape[1]].astype(np.float32)
    arm[..., 3] *= mask(arm.shape, ARM, 1.1) * smooth((ay - 150 + ragged(arm.shape, 5, 4) * 30) / 62)
    save(arm, 'arm')

    data = {
        '_about': 'Made by tools/art/rig_front.py. Points are pixels of the pictures; perSize pixels are one cat size.',
        'perSize': PER_SIZE, 'ground': list(GROUND), 'size': [W, H], 'armSize': [arm.shape[1], arm.shape[0]],
        'arm': [list(SHOULDER), list(PAW)], 'armScale': 1.045,
        'shoulders': [[245, 232], [315, 232]], 'lowShoulders': [[226, 272], [334, 272]],
        'eyes': [[259.5, 111], [300.5, 111]], 'lowEyes': [[259.5, 237], [300.5, 237]],
        'clips': ways, 'turns': turns,
    }
    with open(os.path.join(DIR, 'front.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(data, f, indent=2)
        f.write('\n')


if __name__ == '__main__':
    main()
