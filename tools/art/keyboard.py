"""Draws the keyboard Tobi types on: an AULA F75 (75%, 80 keys and a knob), black and yellow, lying on the desk in front of him.

    python3 tools/art/keyboard.py         (needs pycairo)

Writes app/content/keyboard/board.png (all keys up), board_down.png (all keys pressed and lit; the app shows single keys of it)
and keyboard.json (where every key is, with its scan code). Both pictures have the same size. Every key stays inside its own cell, also
pressed, so a cell can be exchanged by itself.
Other colours: change CAPS, YELLOW (the keys with yellow caps) and the colours below, and run it again.
"""
import json
import math
import os

import cairo

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'app', 'content', 'keyboard')

U = 64                      # pixels per key unit
FLAT = 0.62                 # how much of the depth is seen from up front
EDGE = 0.34                 # rim of the case, in units
FRONT = 0.42                # height of the front of the case, in units
GAP = 0.22                  # between the top row and the numbers, in units (before FLAT)

CASE, CASE_LIGHT, CASE_FRONT, WELL = '#26272b', '#3b3d43', '#17181b', '#0c0d0f'
CAPS = {'black': ('#3a3c43', '#2b2d33', '#1b1c20', '#f6c81e'), 'yellow': ('#ffd83a', '#f3bd12', '#b98808', '#1d1d1f')}
LIT = {'black': ('#6a5a1e', '#4a3f18', '#2a240f', '#ffe681'), 'yellow': ('#fff3a8', '#ffdf4a', '#d8a413', '#1d1d1f')}
GLOW = (1.0, 0.80, 0.16)
YELLOW = {'esc', 'enter', 'space', 'up', 'left', 'down', 'right'}


def keys():
    """name, legend, x, row, width, scan code (0xE000 + code: the extended ones)"""
    out = []

    def row(r, x, items):
        for name, legend, width, scan in items:
            out.append((name, legend, x, r, width, scan))
            x += width

    row(0, 0, [('esc', 'Esc', 1, 0x01)])
    row(0, 1.25, [(f'f{i + 1}', f'F{i + 1}', 1, 0x3B + i) for i in range(4)])
    row(0, 5.5, [(f'f{i + 1}', f'F{i + 1}', 1, 0x3B + i) for i in range(4, 8)])
    row(0, 9.75, [('f9', 'F9', 1, 0x43), ('f10', 'F10', 1, 0x44), ('f11', 'F11', 1, 0x57), ('f12', 'F12', 1, 0x58)])
    row(1, 0, [('grave', '~', 1, 0x29)] + [(c, c, 1, 0x02 + i) for i, c in enumerate('1234567890')]
        + [('minus', '-', 1, 0x0C), ('equal', '=', 1, 0x0D), ('back', '\u2190', 2, 0x0E), ('del', 'Del', 1, 0xE053)])
    row(2, 0, [('tab', 'Tab', 1.5, 0x0F)] + [(c.lower(), c, 1, 0x10 + i) for i, c in enumerate('QWERTYUIOP')]
        + [('open', '[', 1, 0x1A), ('close', ']', 1, 0x1B), ('backslash', '\\', 1.5, 0x2B), ('pgup', 'PgUp', 1, 0xE049)])
    row(3, 0, [('caps', 'Caps', 1.75, 0x3A)] + [(c.lower(), c, 1, 0x1E + i) for i, c in enumerate('ASDFGHJKL')]
        + [('semicolon', ';', 1, 0x27), ('quote', "'", 1, 0x28), ('enter', 'Enter', 2.25, 0x1C), ('pgdn', 'PgDn', 1, 0xE051)])
    row(4, 0, [('lshift', 'Shift', 2.25, 0x2A)] + [(c.lower(), c, 1, 0x2C + i) for i, c in enumerate('ZXCVBNM')]
        + [('comma', ',', 1, 0x33), ('dot', '.', 1, 0x34), ('slash', '/', 1, 0x35), ('rshift', 'Shift', 1.75, 0x36), ('up', '\u2191', 1, 0xE048), ('end', 'End', 1, 0xE04F)])
    row(5, 0, [('lctrl', 'Ctrl', 1.25, 0x1D), ('win', 'Win', 1.25, 0xE05B), ('lalt', 'Alt', 1.25, 0x38), ('space', '', 6.25, 0x39), ('fn', 'Fn', 1.25, 0), ('rctrl', 'Ctrl', 1.25, 0xE01D)])
    row(5, 13, [('left', '\u2190', 1, 0xE04B), ('down', '\u2193', 1, 0xE050), ('right', '\u2192', 1, 0xE04D)])
    return out


# Keys other keyboards have: they press the nearest thing here.
ALSO = {0x56: 'lshift', 0xE038: 'fn', 0xE05C: 'fn', 0xE05D: 'rctrl', 0xE047: 'end', 0xE052: 'del', 0xE037: 'f12', 0xE01C: 'enter', 0xE035: 'slash', 0x4A: 'minus', 0x4E: 'equal',
        0x37: '8', 0x53: 'dot', 0x52: '0', 0x4F: '1', 0x50: '2', 0x51: '3', 0x4B: '4', 0x4C: '5', 0x4D: '6', 0x47: '7', 0x48: '8', 0x49: '9'}

WIDTH = round((16 + 2 * EDGE) * U)
DEPTH = (6 + GAP + 2 * EDGE) * FLAT
HEIGHT = round((DEPTH + FRONT) * U)


def colour(c, text, a=1.0):
    r, g, b = (int(text[i:i + 2], 16) / 255 for i in (1, 3, 5))
    c.set_source_rgba(r, g, b, a)


def fade(c, x, y, h, top, bottom):
    g = cairo.LinearGradient(0, y, 0, y + h)
    for at, text in ((0, top), (1, bottom)):
        g.add_color_stop_rgb(at, *(int(text[i:i + 2], 16) / 255 for i in (1, 3, 5)))
    c.set_source(g)


def rounded(c, x, y, w, h, r):
    r = min(r, w / 2, h / 2)
    c.new_sub_path()
    c.arc(x + w - r, y + r, r, -math.pi / 2, 0)
    c.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    c.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
    c.arc(x + r, y + r, r, math.pi, 1.5 * math.pi)
    c.close_path()


def cell(x, r, w):
    top = (EDGE + r + (GAP if r else 0)) * FLAT
    return (EDGE + x) * U, top * U, w * U, FLAT * U


def write(c, text, x, y, w, h):
    if not text:
        return
    c.select_font_face('Inter', cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_BOLD)
    size = h * (0.86 if len(text) == 1 else 0.6)
    c.save()
    c.translate(x + w / 2, y + h / 2)
    c.scale(1, 0.86)
    c.set_font_size(size)
    e = c.text_extents(text)
    c.move_to(-e.width / 2 - e.x_bearing, -e.height / 2 - e.y_bearing)
    c.show_text(text)
    c.restore()


def cap(c, name, legend, x, y, w, h, down):
    tone = 'yellow' if name in YELLOW else 'black'
    light, dark, front, ink = (LIT if down else CAPS)[tone]
    m = 1.6
    if down:
        # The light of the switch around the pressed cap.
        c.set_source_rgba(*GLOW, 0.95)
        rounded(c, x + 0.4, y + 0.4, w - 0.8, h - 0.8, 7)
        c.fill()
    sink = 0.17 * h if down else 0.0
    face = 0.70 * h
    # Front and sides of the cap, then its top.
    colour(c, front)
    rounded(c, x + m, y + m + sink, w - 2 * m, h - 2 * m - sink, 6)
    c.fill()
    inset = 4.2
    fade(c, x, y + m + sink, face, light, dark)
    rounded(c, x + m + inset, y + m + sink + 0.5, w - 2 * (m + inset), face - 1.5, 6)
    c.fill()
    c.set_source_rgba(1, 1, 1, 0.16 if tone == 'black' else 0.45)
    c.set_line_width(1.2)
    c.move_to(x + m + inset + 6, y + m + sink + 1.4)
    c.line_to(x + w - m - inset - 6, y + m + sink + 1.4)
    c.stroke()
    colour(c, ink)
    write(c, legend, x, y + m + sink + 0.5, w, face - 1.5)


def board(down):
    surface = cairo.ImageSurface(cairo.FORMAT_ARGB32, WIDTH, HEIGHT)
    c = cairo.Context(surface)
    d = DEPTH * U
    colour(c, CASE_FRONT)
    rounded(c, 0, d * 0.5, WIDTH, HEIGHT - d * 0.5, 17)
    c.fill()
    # A thin yellow line along the front, where the two halves of the case meet.
    colour(c, '#f3bd12')
    c.rectangle(18, d + FRONT * U * 0.46, WIDTH - 36, 2.6)
    c.fill()
    fade(c, 0, 0, d, CASE_LIGHT, CASE)
    rounded(c, 0, 0, WIDTH, d + 5, 17)
    c.fill()
    colour(c, WELL)
    x0, y0, _, _ = cell(0, 0, 1)
    _, y5, _, h5 = cell(0, 5, 1)
    rounded(c, x0 - 4, y0 - 3, 14 * U - 0.25 * U + 8, FLAT * U + 6, 9)
    c.fill()
    _, y1, _, _ = cell(0, 1, 1)
    rounded(c, x0 - 4, y1 - 3, 16 * U + 8, y5 + h5 - y1 + 6, 9)
    c.fill()
    for name, legend, x, r, w, _ in keys():
        cap(c, name, legend, *cell(x, r, w), down)
    # The knob, top right: a low cylinder.
    kx, ky, _, kh = cell(14.35, 0, 1.3)
    cx, rx, ry = kx + 0.72 * U, 0.56 * U, 0.56 * U * FLAT
    base, top = ky + kh * 0.62, ky + kh * 0.36
    # Black, with grey edges.
    colour(c, '#5d6068')
    for cy in (base,):
        c.save(); c.translate(cx, cy); c.scale(rx, ry); c.arc(0, 0, 1, 0, 2 * math.pi); c.restore(); c.fill()
    c.rectangle(cx - rx, top, 2 * rx, base - top)
    c.fill()
    fade(c, 0, top - ry, 2 * ry, '#b4b7be', '#7d8088')
    c.save(); c.translate(cx, top); c.scale(rx, ry); c.arc(0, 0, 1, 0, 2 * math.pi); c.restore(); c.fill()
    fade(c, 0, top - ry, 2 * ry, '#303238', '#131417')
    c.save(); c.translate(cx, top); c.scale(rx * 0.86, ry * 0.86); c.arc(0, 0, 1, 0, 2 * math.pi); c.restore(); c.fill()
    colour(c, '#b4b7be')
    c.set_line_width(3)
    c.move_to(cx, top - ry * 0.7)
    c.line_to(cx, top - ry * 0.25)
    c.stroke()
    return surface


def main():
    os.makedirs(OUT, exist_ok=True)
    board(False).write_to_png(os.path.join(OUT, 'board.png'))
    board(True).write_to_png(os.path.join(OUT, 'board_down.png'))
    lines = []
    for name, _, x, r, w, scan in keys():
        cx, cy, cw, ch = cell(x, r, w)
        scans = ([scan] if scan else []) + [k for k, v in ALSO.items() if v == name]
        lines.append('    ' + json.dumps({'key': name, 'row': r, 'at': [round(cx, 1), round(cy, 1), round(cw, 1), round(ch, 1)], 'scan': scans}))
    head = '  "_about": "Made by tools/art/keyboard.py. at: x, y, width, height of the key in board.png; scan: the scan codes of the physical key (57344 = 0xE000 is added to the extended ones).",\n'
    with open(os.path.join(OUT, 'keyboard.json'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('{\n' + head + f'  "size": [{WIDTH}, {HEIGHT}],\n  "keys": [\n' + ',\n'.join(lines) + '\n  ]\n}\n')
    assert len(keys()) == 80


if __name__ == '__main__':
    main()
