"""Prepare the Falling Star story artwork for Unity (offline production script, never gameplay code).

The raw PNGs were generated through the Codex CLI image tool from the briefs in tools/artwork/falling-star/prompts/.
This script keeps each raw file untouched under tools/artwork/falling-star/source/, then writes the import-ready sprite:
  * trims the transparent margin to the visible bounds (plus a small pad) so a bottom-center pivot sits exactly on the ground,
  * snaps near-opaque alpha (>= 240, a generation quirk) to fully opaque while keeping soft edges,
  * records the hashes, sizes and the intended world size in manifest.json.

Run from the project root with Python 3.10+ and Pillow:
    python tools/artwork/falling_star_art.py <folder containing the raw PNGs>
"""
import hashlib
import json
import os
import shutil
import sys

from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
SOURCE = os.path.join(ROOT, 'tools', 'artwork', 'falling-star', 'source')
OUTPUT = os.path.join(ROOT, 'Assets', '_Aevareth_Monster_Realm', 'Art', 'Worlds', 'Platformer', 'Star')
MANIFEST = os.path.join(ROOT, 'tools', 'artwork', 'falling-star', 'manifest.json')
PAD = 6

# name -> (intended visible height in world units, pivot). World units: the shared chibi is about 1.9 units tall.
SPRITES = {
    'quest-marker': (0.55, 'center'),
    'star-shard-dark': (1.75, 'bottom'),
    'star-shard-calm': (1.75, 'bottom'),
    'star-blight-vines': (2.6, 'bottom'),
    'star-blight-patch': (0.26, 'bottom'),
    'ice-cocoon': (2.2, 'bottom'),
    'star-core-dark': (3.4, 'bottom'),
    'star-core-bright': (3.4, 'bottom'),
}


def sha(path):
    with open(path, 'rb') as handle:
        return hashlib.sha256(handle.read()).hexdigest()


def prepare(name, raw_path):
    image = Image.open(raw_path).convert('RGBA')
    alpha = image.getchannel('A')
    box = alpha.point(lambda v: 255 if v > 8 else 0).getbbox()
    if not box:
        raise SystemExit(name + ': the image is fully transparent')
    left, top, right, bottom = box
    box = (max(0, left - PAD), max(0, top - PAD), min(image.width, right + PAD), min(image.height, bottom + PAD))
    cropped = image.crop(box)
    a = cropped.getchannel('A').point(lambda v: 255 if v >= 240 else v)
    cropped.putalpha(a)
    height_units = SPRITES[name][0]
    visible_height = bottom - top
    ppu = round(visible_height / height_units)
    out = os.path.join(OUTPUT, name + '.png')
    cropped.save(out, optimize=True)
    return {
        'name': name, 'rawSha256': sha(raw_path), 'size': [cropped.width, cropped.height], 'pivot': SPRITES[name][1],
        'pixelsPerUnit': ppu, 'visibleHeightUnits': height_units, 'file': os.path.relpath(out, ROOT).replace('\\', '/'),
    }


def main():
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    folder = sys.argv[1]
    os.makedirs(SOURCE, exist_ok=True)
    os.makedirs(OUTPUT, exist_ok=True)
    entries = []
    for name in SPRITES:
        raw = os.path.join(folder, name + '.png')
        if not os.path.exists(raw):
            print('skipped (not generated yet):', name)
            continue
        kept = os.path.join(SOURCE, name + '.png')
        if not os.path.exists(kept):
            shutil.copyfile(raw, kept)
        entries.append(prepare(name, kept))
        print('prepared', name, entries[-1]['size'], 'ppu', entries[-1]['pixelsPerUnit'])
    with open(MANIFEST, 'w', encoding='utf-8') as handle:
        json.dump({'generator': 'Codex CLI image tool (built-in image_gen), prompts in tools/artwork/falling-star/prompts', 'sprites': entries}, handle, indent=2)


if __name__ == '__main__':
    main()
