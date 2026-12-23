"""Writes the rig layers as raw RGBA pixels for RigView (it has no PNG reader)."""
import os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
RIG = os.path.join(HERE, '..', '..', 'app', 'content', 'rig')
OUT = os.path.join(HERE, 'bin', 'art')
os.makedirs(OUT, exist_ok=True)
for folder in ('side', 'head', 'front', '../keyboard'):
    for name in sorted(os.listdir(os.path.join(RIG, folder))):
        if name.endswith('.png'):
            np.array(Image.open(os.path.join(RIG, folder, name)).convert('RGBA')).tofile(os.path.join(OUT, name[:-4] + '.rgba'))
print('layers written to', os.path.normpath(OUT))
