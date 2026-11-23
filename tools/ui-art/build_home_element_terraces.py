"""Builds the Home screen's element terrace variants: one clean full-screen panel per element.

Each variant keeps Art/UI/Sigil/gilded-terrace.png's 941x1672 size and glyph circle position. The
scenery is the matching existing Art/UI/Commerce/ElementBackgrounds painting, scaled so it reaches
the top edge unblurred and its glyph circle lands where the hero stands. The lower panel is the
terrace's own parchment grain and vines, recoloured to a light tint of the element so the whole
screen reads as one panel while the dark ink text on it stays legible.
Run from Assets/_Aevareth_Monster_Realm/Art/UI:  python <repo>/tools/ui-art/build_home_element_terraces.py
Output: Home/ElementTerraces/terrace-<element>.png in MapElement order (the .meta files are authored once).
"""
import argparse
import os
import numpy as np
from PIL import Image

W, H = 941, 1672
SCALE, ELEMENT_CIRCLE_Y, TERRACE_CIRCLE_Y = .9, 809, 731   # element art is 1536x1024
FADE = 110                                                  # scenery floor melts into the lower panel over this many rows
# MapElement order -> (source painting, light panel tint, foliage/line accent). Tints stay light for the dark ink UI text.
ELEMENTS = [
    ("land",     "01-land",     (246, 240, 214), (96, 120, 70)),
    ("water",    "02-water",    (230, 244, 246), (40, 112, 132)),
    ("fire",     "03-fire",     (251, 234, 214), (160, 72, 40)),
    ("air",      "04-air",      (234, 244, 251), (92, 128, 172)),
    ("electric", "05-electric", (238, 236, 252), (84, 76, 160)),
    ("ice",      "06-ice",      (234, 244, 252), (76, 120, 172)),
    ("light",    "07-light",    (252, 245, 214), (172, 130, 48)),
    ("dark",     "08-dark",     (234, 228, 244), (78, 62, 116)),
    ("poison",   "09-poison",   (239, 238, 226), (108, 70, 124)),
    ("psychic",  "10-psychic",  (249, 235, 243), (142, 80, 132)),
    ("terra", "11-terra", (249, 239, 220), (139, 94, 50)),
    ("dragonic", "12-dragonic", (234, 244, 231), (57, 110, 84)),
    ("mythic", "13-mythic", (250, 237, 242), (139, 96, 125)),
    ("metal", "14-metal", (238, 241, 245), (88, 98, 112)),
    ("crystal", "15-crystal", (234, 238, 252), (60, 76, 150)),
    ("wood", "16-wood", (248, 236, 222), (120, 70, 44)),
    ("glass", "17-glass", (230, 246, 243), (40, 120, 112)),
    ("hybrid", "18-hybrid", (250, 234, 236), (140, 50, 70)),
    ("tech", "19-tech", (240, 232, 250), (100, 56, 150)),
]

terrace = np.array(Image.open("Sigil/gilded-terrace.png").convert("RGB")).astype(float)
luma = (terrace * [.299, .587, .114]).sum(axis=2)
grain = np.clip(luma / np.percentile(luma[1200:], 50), 0, 1.08)[..., None]   # parchment texture, 1.0 = typical paper

def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)

def panel(tint, accent):
    """Recolours the terrace's parchment and vines: grain keeps the paper texture, darker linework takes the accent."""
    ink = smooth((luma - 105) / 105)[..., None]
    return np.array(accent) * (1 - ink) + np.array(tint) * grain * ink

def build(source, tint, accent):
    art = Image.open(f"Commerce/ElementBackgrounds/{source}.png").convert("RGB")
    ew, eh = round(art.width * SCALE), round(art.height * SCALE)
    art = np.array(art.resize((ew, eh), Image.LANCZOS)).astype(float)
    oy, ox = max(0, round(TERRACE_CIRCLE_Y - ELEMENT_CIRCLE_Y * SCALE)), (ew - W) // 2
    out = panel(tint, accent)
    scenery = art[:H - oy, ox:ox + W]
    if oy > 0:                       # keeps the top edge crisp: repeat the first painted row instead of blurring a mirror
        out[:oy] = scenery[0]
    out[oy:oy + scenery.shape[0]] = scenery
    bottom = oy + eh
    down = smooth((np.arange(H) - (bottom - FADE)) / FADE)[:, None, None]
    lower = panel(tint, accent)
    result = out * (1 - down) + lower * down
    result[bottom:] = lower[bottom:]
    return Image.fromarray(result.clip(0, 255).astype("uint8"))

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--keys", nargs="+", choices=[e[0] for e in ELEMENTS], help="Prepare only these keys; existing outputs stay untouched.")
    args = parser.parse_args()
    os.makedirs("Home/ElementTerraces", exist_ok=True)
    for element, source, tint, accent in ELEMENTS:
        if args.keys and element not in args.keys:
            continue
        build(source, tint, accent).save(f"Home/ElementTerraces/terrace-{element}.png", optimize=True)
