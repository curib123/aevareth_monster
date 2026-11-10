"""Cuts the painted Aevareth logo out of the title artwork as a feathered cloud medallion.

The title artwork (Art/UI/Sigil/gilded-title-source.png, left untouched) paints the crystal emblem and wordmark on cream
cloud. Over the changing world scenes that cloud must travel with it, so this crops the logo region, fades the scenery
around it into flat cream, and feathers the edge with an elliptical alpha. Output: Art/UI/Onboarding/aevareth-title-logo.png
Run from Assets/_Aevareth_Monster_Realm/Art/UI:  python <repo>/tools/ui-art/extract_title_logo.py
"""
import numpy as np
from PIL import Image

BOX = (92, 66, 852, 548)        # logo region of the 941x1672 title art
CREAM = np.array([253.0, 246.0, 224.0])
PATCHES = [(0, 0, 205, 150), (595, 0, 760, 170), (0, 150, 70, 270)]   # crop coordinates

def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)

crop = Image.open("Sigil/gilded-title-source.png").convert("RGB").crop(BOX)
w, h = crop.size
yy, xx = np.mgrid[0:h, 0:w]
# A rounded rectangle (superellipse) keeps the full width of the wordmark solid and feathers only the rim.
radius = (np.abs((xx - w / 2) / (w / 2)) ** 4 + np.abs((yy - h / 2) / (h / 2)) ** 4) ** .25
pixels = np.array(crop).astype(float)
mix = smooth((radius - .72) / .2)[..., None]          # scenery fragments near the rim melt into plain cream
pixels = pixels * (1 - mix) + CREAM * mix
# Small feathered cream patches remove the leaf and floating-island fragments left in the top corners.
for x0, y0, x1, y1 in PATCHES:
    inside = smooth((np.minimum(xx - x0, x1 - xx) + 1) / 28) * smooth((np.minimum(yy - y0, y1 - yy) + 1) / 28)
    pixels = pixels * (1 - inside[..., None]) + CREAM * inside[..., None]
alpha = smooth((1.0 - radius) / .2)
Image.fromarray(np.dstack([pixels, alpha * 255]).astype("uint8"), "RGBA").save("Onboarding/aevareth-title-logo.png", optimize=True)
