"""Atlas and rune for the Dark ranged skill Nightraven Volley, built from the supplied artwork.

Sources (kept in tools/artwork/sources/nightraven-volley):
  raven-sheet-source.png  1254x1254, 4x4 frames: an eclipse sigil, three ravens bursting out of it, starburst impacts, drifting smoke
  raven-rune-source.png   1254x1254 circular rune

Writes the 2048x2048 4x4 transparent animation atlas (16 frames of 512x512) and the two circular runes.
Run from the repository root:  python tools/artwork/nightraven-volley.py

The sheet has the same faults as the Moonclaw Rend sheet (near-invisible alpha noise over half the pixels and a pale lilac
haze), so it reuses that script's cleanup: the supplied pixels are kept, the noise and haze are removed, colour is bled
outward, and every frame is confined to its own 512px cell.

Frame contract (Editor/Skills/NightravenVolleyAuthoring.cs; keep it when restyling):
  0-3    a shadow vortex winds up around an eclipse sigil
  4-7    the sigil shrinks as the ravens break out of it (7 is the clean flock with its smoke trail)
  8-10   the ravens strike, each with a starburst   11  the smoke bursts   12-15  the smoke drifts away and thins
"""
import importlib.util
import json
import os

import numpy as np
from PIL import Image

_spec = importlib.util.spec_from_file_location("moonclaw_rend_art", os.path.join("tools", "artwork", "moonclaw-rend.py"))
art = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(art)

ROOT = os.path.join("Assets", "_Aevareth_Monster_Realm")
SOURCES = os.path.join("tools", "artwork", "sources", "nightraven-volley")
SHEET_SOURCE = os.path.join(SOURCES, "raven-sheet-source.png")
RUNE_SOURCE = os.path.join(SOURCES, "raven-rune-source.png")
ATLAS = os.path.join(ROOT, "Art", "VFX", "NightravenVolley", "nightraven-volley-atlas.png")
ICON = os.path.join(ROOT, "Art", "UI", "Generated", "Icons", "Skills", "rune_dark-nightraven-volley.png")
ICON_SMALL = os.path.join(ROOT, "Art", "UI", "Generated", "Icons", "Skills", "rune_dark-nightraven-volley-small.png")
CELL, SHEET = art.CELL, art.SHEET


def build_atlas():
    rgb, alpha = art.clean(SHEET_SOURCE)
    rgb, alpha = art.resize_premultiplied(rgb, alpha, SHEET)
    margin = 6
    along = np.arange(SHEET, dtype=np.float32) % CELL
    fx = art.smooth(along, 0, margin) * (1 - art.smooth(along, CELL - margin, CELL))
    alpha = alpha * fx[None, :] * fx[:, None]
    rgb = art.bleed(rgb, alpha)
    os.makedirs(os.path.dirname(ATLAS), exist_ok=True)
    Image.fromarray((np.dstack([rgb, alpha]) * 255 + .5).astype("uint8"), "RGBA").save(ATLAS, optimize=True)
    bounds = []
    for i in range(16):
        x, y = i % 4 * CELL, i // 4 * CELL
        ys, xs = np.where(alpha[y:y + CELL, x:x + CELL] > .25)
        bounds.append({"frame": i, "x0": int(xs.min()), "y0": int(ys.min()), "x1": int(xs.max()), "y1": int(ys.max())} if len(xs) else {"frame": i})
    with open(os.path.join(SOURCES, "frame-bounds.json"), "w") as handle:
        json.dump(bounds, handle, indent=1)
    return bounds


def build_icons():
    a = np.asarray(Image.open(RUNE_SOURCE).convert("RGBA")).astype(np.float32) / 255
    rgb, alpha = art.bleed(a[..., :3], a[..., 3], .6), a[..., 3]
    for path, size in ((ICON, 512), (ICON_SMALL, 256)):
        r, al = art.resize_premultiplied(rgb, alpha, size)
        r = art.bleed(r, al, .6)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        Image.fromarray((np.dstack([r, al]) * 255 + .5).astype("uint8"), "RGBA").save(path, optimize=True)


if __name__ == "__main__":
    for source in (SHEET_SOURCE, RUNE_SOURCE):
        if not os.path.exists(source):
            raise SystemExit("Run from the repository root; missing " + source)
    for b in build_atlas():
        print(b)
    build_icons()
    print("wrote", ATLAS, ICON, ICON_SMALL)
