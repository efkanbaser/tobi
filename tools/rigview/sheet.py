"""Contact sheet of a raw film: sheet.py in.rgb width height columns every first count out.jpg scale"""
import sys
import numpy as np
from PIL import Image

raw, w, h, columns, every, first, count = sys.argv[1], *map(int, sys.argv[2:8])
out, scale = sys.argv[8], float(sys.argv[9])
film = np.memmap(raw, np.uint8, 'r').reshape(-1, h, w, 3)
picked = [first + i * every for i in range(count) if first + i * every < len(film)]
tw, th = int(w * scale), int(h * scale)
sheet = Image.new('RGB', (tw * columns, th * ((len(picked) + columns - 1) // columns)), 'white')
for k, i in enumerate(picked):
    sheet.paste(Image.fromarray(film[i]).resize((tw, th), Image.LANCZOS), ((k % columns) * tw, (k // columns) * th))
sheet.save(out, quality=90)
