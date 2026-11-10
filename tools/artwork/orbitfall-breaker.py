"""Atlas and rune for the Psychic direct skill Orbitfall Breaker, built from the supplied artwork.

Sources (kept in tools/artwork/sources/orbitfall-breaker):
  orbitfall-sheet-source.png  4096x4096 transparent, 4x4 frames of 1024px: gravity rings, rush trail, three strikes, reformation
  orbitfall-rune-source.png   1024x1024 circular rune

Writes the 2048x2048 4x4 transparent animation atlas (16 frames of 512x512) and the two circular runes.
Run from the repository root:  python tools/artwork/orbitfall-breaker.py

The sheet is cleaned, never repainted: the supplied neon rings, trails and strikes are the pixels in the game.
  * the faint alpha noise floor is removed (the neon glow itself is kept);
  * opaque colour is bled outward so filtering and ASTC compression never show a dark or pink fringe;
  * every frame is confined inside its own cell, so no grid remnants or neighbouring-frame bleed remain.

Frame contract (Editor/Skills/OrbitfallBreakerAuthoring.cs; keep it when restyling):
  0-3    gravitational rings gather around the monster
  4-7    the rush: a lens ring and a long speed trail (extends behind the travelling monster)
  8      spiral strike   9-10  crescent sweep (two frames)   11  gravity smash (a flat vortex on the ground)
  12-13  the rings collapse around the reforming monster      14-15  the trail fades
"""
import json
import os

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt

ROOT = os.path.join("Assets", "_Aevareth_Monster_Realm")
SOURCES = os.path.join("tools", "artwork", "sources", "orbitfall-breaker")
SHEET_SOURCE = os.path.join(SOURCES, "orbitfall-sheet-source.png")
RUNE_SOURCE = os.path.join(SOURCES, "orbitfall-rune-source.png")
ATLAS = os.path.join(ROOT, "Art", "VFX", "OrbitfallBreaker", "orbitfall-breaker-atlas.png")
ICON = os.path.join(ROOT, "Art", "UI", "Generated", "Icons", "Skills", "rune_psychic-orbitfall-breaker.png")
ICON_SMALL = os.path.join(ROOT, "Art", "UI", "Generated", "Icons", "Skills", "rune_psychic-orbitfall-breaker-small.png")
CELL = 512
SHEET = CELL * 4


def smooth(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def bleed(rgb, alpha, solid=.5):
    """Replace the colour of every faint pixel with the nearest solid one."""
    idx = distance_transform_edt(~(alpha > solid), return_distances=False, return_indices=True)
    nearest = rgb[idx[0], idx[1]]
    w = smooth(alpha, solid - .15, solid + .35)[..., None]
    return rgb * w + nearest * (1 - w)


def resize_premultiplied(rgb, alpha, size):
    pre = np.dstack([rgb * alpha[..., None], alpha])
    layers = [np.asarray(Image.fromarray(pre[..., i]).resize((size, size), Image.LANCZOS)) for i in range(4)]
    pre = np.clip(np.dstack(layers), 0, 1)
    out_alpha = pre[..., 3]
    return np.clip(pre[..., :3] / np.maximum(out_alpha[..., None], 1e-4), 0, 1), out_alpha


def build_atlas():
    a = np.asarray(Image.open(SHEET_SOURCE).convert("RGBA")).astype(np.float32) / 255
    rgb, alpha = a[..., :3], a[..., 3] * smooth(a[..., 3], .012, .05)
    rgb = bleed(rgb, alpha, .35)
    rgb, alpha = resize_premultiplied(rgb, alpha, SHEET)
    margin = 6
    along = np.arange(SHEET, dtype=np.float32) % CELL
    fx = smooth(along, 0, margin) * (1 - smooth(along, CELL - margin, CELL))
    alpha = alpha * fx[None, :] * fx[:, None]
    rgb = bleed(rgb, alpha, .35)
    os.makedirs(os.path.dirname(ATLAS), exist_ok=True)
    Image.fromarray((np.dstack([rgb, alpha]) * 255 + .5).astype("uint8"), "RGBA").save(ATLAS, optimize=True)
    bounds = []
    for i in range(16):
        x, y = i % 4 * CELL, i // 4 * CELL
        ys, xs = np.where(alpha[y:y + CELL, x:x + CELL] > .1)
        bounds.append({"frame": i, "x0": int(xs.min()), "y0": int(ys.min()), "x1": int(xs.max()), "y1": int(ys.max())} if len(xs) else {"frame": i})
    with open(os.path.join(SOURCES, "frame-bounds.json"), "w") as handle:
        json.dump(bounds, handle, indent=1)
    return bounds


def build_icons():
    a = np.asarray(Image.open(RUNE_SOURCE).convert("RGBA")).astype(np.float32) / 255
    rgb, alpha = bleed(a[..., :3], a[..., 3], .6), a[..., 3]
    for path, size in ((ICON, 512), (ICON_SMALL, 256)):
        r, al = resize_premultiplied(rgb, alpha, size)
        r = bleed(r, al, .6)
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
