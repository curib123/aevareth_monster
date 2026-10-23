#!/usr/bin/env python3
"""Extract the delivered 12x10 illustration atlas into the existing 120 skill IDs.

Only crops the delivered artwork; does not regenerate or retouch the illustrations.
Run after build_reference_assets.py. The original atlas remains the reproducible source.
"""
from pathlib import Path
import hashlib
import json
from PIL import Image
from build_reference_assets import ROOT, DEST, SOURCE, sprite_meta

ELEMENTS = ['Grass', 'Water', 'Fire', 'Air', 'Electric', 'Ice', 'Light', 'Dark', 'Poison', 'Psychic']


def main():
    source = SOURCE / 'skill-atlas.png'
    image = Image.open(source).convert('RGBA')
    manifest = json.loads((ROOT / 'tools/ui-art/skill_runes_manifest.json').read_text())
    entries = []
    for row, element in enumerate(ELEMENTS):
        abilities = sorted((asset['skill'] for asset in manifest['assets'] if asset['skill']['element'] == element),
                           key=lambda skill: skill['catalogPositionWithinElement'])
        assert len(abilities) == 12, (element, len(abilities))
        for col, skill in enumerate(abilities):
            bounds = (round(col * image.width / 12), round(row * image.height / 10),
                      round((col + 1) * image.width / 12), round((row + 1) * image.height / 10))
            tile = image.crop(bounds)
            path = DEST / 'Skills' / (skill['skillId'] + '.png')
            tile.save(path, optimize=True)
            sprite_meta(path)
            entries.append({'skillId': skill['skillId'], 'displayName': skill['displayName'],
                'element': element, 'role': skill['role'], 'bounds': bounds,
                'path': path.relative_to(ROOT).as_posix(), 'size': list(tile.size),
                'sha256': hashlib.sha256(path.read_bytes()).hexdigest()})
    assert len(entries) == 120
    assert len({entry['sha256'] for entry in entries}) == 120
    (ROOT / 'tools/battle-ui/skill-artwork-manifest.json').write_text(json.dumps({
        'source': source.relative_to(ROOT).as_posix(), 'sourceSize': list(image.size),
        'sourceSha256': hashlib.sha256(source.read_bytes()).hexdigest(),
        'grid': {'columns': 12, 'rows': 10}, 'method': 'Built-in image generation with the user screenshot as a style reference; lossless grid extraction.',
        'assets': entries}, indent=2) + '\n')
    print(json.dumps({'uniquePaintedSkillIcons': len(entries), 'atlasSize': list(image.size)}))


if __name__ == '__main__':
    main()
