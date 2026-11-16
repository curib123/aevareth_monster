"""Slice the supplied 6x4 charge sheet without repainting it; retain its exact source beside the generated rune.

The source contains numbered corners, grid borders and low-alpha neutral matte residue. Only these are removed.
Each 296x222 source cell is padded to 320 square pixels; artwork is never stretched or regenerated.
"""
import importlib.util
from pathlib import Path

import numpy as np
from PIL import Image

SOURCE = Path(__file__).parent / 'sources' / 'abyssal-orb'
ROOT = Path('Assets/_Aevareth_Monster_Realm')
ATLAS = ROOT / 'Art/VFX/AbyssalOrb/abyssal-orb-charge.png'
ICONS = ROOT / 'Art/UI/Generated/Icons/Skills'
CELL = 320


def build():
    spec = importlib.util.spec_from_file_location('orbitfall_art', Path(__file__).with_name('orbitfall-breaker.py'))
    helpers = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(helpers)
    sheet = Image.open(SOURCE / 'charge-source.png').convert('RGBA')
    atlas = Image.new('RGBA', (CELL * 6, CELL * 4))
    for index in range(24):
        col, row = index % 6, index // 6
        x0, x1 = round(col * sheet.width / 6), round((col + 1) * sheet.width / 6)
        y0, y1 = round(row * sheet.height / 4), round((row + 1) * sheet.height / 4)
        frame = np.array(sheet.crop((x0, y0, x1, y1)))
        rgb = frame[:, :, :3].astype(np.int16)
        alpha = frame[:, :, 3].astype(np.float32) / 255
        alpha *= helpers.smooth(alpha, .025, .12)
        # Remove the neutral frame-number/matte pixels; violet and the opaque black orb core are preserved.
        neutral = (rgb.max(2) - rgb.min(2) < 22) & (rgb.max(2) > 45)
        alpha[neutral] = 0
        alpha[:4] = 0; alpha[-4:] = 0; alpha[:, :5] = 0; alpha[:, -5:] = 0
        alpha[:38, :54] = 0
        frame[:, :, :3] = np.rint(helpers.bleed(rgb / 255, alpha, .35) * 255).astype(np.uint8)
        frame[:, :, 3] = np.rint(alpha * 255).astype(np.uint8)
        assert np.count_nonzero(frame[:, :, 3] > 100) > 1000, index
        atlas.paste(Image.fromarray(frame), (col * CELL + (CELL - frame.shape[1]) // 2,
                                           row * CELL + (CELL - frame.shape[0]) // 2))
    ATLAS.parent.mkdir(parents=True, exist_ok=True)
    atlas.save(ATLAS, optimize=True)
    rune = np.asarray(Image.open(SOURCE / 'rune-source.png').convert('RGBA')).astype(np.float32) / 255
    for size, suffix in ((512, ''), (256, '-small')):
        rgb, alpha = helpers.resize_premultiplied(rune[:, :, :3], rune[:, :, 3], size)
        rgb = helpers.bleed(rgb, alpha, .6)
        path = ICONS / ('rune_dark-abyssal-orb' + suffix + '.png')
        Image.fromarray(np.rint(np.dstack((rgb, alpha)) * 255).astype(np.uint8)).save(path, optimize=True)
        assert np.count_nonzero(alpha == 0) > size * size * .1
    assert atlas.size == (1920, 1280)
    print('Validated 24 supplied frames, transparent cell margins, and 512/256 transparent runes.')


if __name__ == '__main__':
    build()
