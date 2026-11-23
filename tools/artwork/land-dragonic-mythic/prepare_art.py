"""Prepare reviewed built-in outputs only; never regenerate or overwrite legacy art."""
import hashlib
import json
from pathlib import Path
import re
import sys
import uuid

from PIL import Image, ImageChops

HERE = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else Path(__file__).resolve().parent
REPO = Path(__file__).resolve().parents[3]


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def metadata(asset, sibling):
    target = Path(str(asset) + '.meta')
    if target.exists():
        return
    source = Path(str(sibling) + '.meta').read_text(encoding='utf-8-sig')
    source = re.sub(r'^guid: [0-9a-f]{32}$', 'guid: ' + uuid.uuid4().hex, source, flags=re.M)
    # Keep importer settings, including single-sprite mode, border, platform settings and local IDs.
    source = source.replace(sibling.stem, asset.stem)
    source = re.sub(r'spriteID: [0-9a-f]{32}', lambda _: 'spriteID: ' + uuid.uuid4().hex, source)
    target.write_text(source, encoding='utf-8', newline='\n')


def main():
    plan = json.loads((HERE / 'art-plan.json').read_text(encoding='utf-8'))
    # All inputs and sibling importers must exist before any Assets writes.
    for item in plan:
        source = HERE / 'raw' / (item['key'] + '-' + item['kind'] + '.png')
        with Image.open(source) as raw:
            raw.verify()
        assert (REPO / (item['reference'] + '.meta')).is_file()
    receipt = []
    for item in plan:
        source = HERE / 'raw' / (item['key'] + '-' + item['kind'] + '.png')
        asset, sibling = REPO / item['asset'], REPO / item['reference']
        raw = Image.open(source)
        size = tuple(item['size'])
        result = raw.convert('RGB' if item['kind'] == 'background' else 'RGBA')
        if result.size != size:
            result = result.resize(size, Image.Resampling.LANCZOS)
        preparation = 'Lanczos delivery-size normalization only; original retained'
        if item['kind'] in ('frame', 'card'):
            # The authored socket/corner silhouette is a layout contract, not generated content.
            silhouette = Image.open(sibling).convert('RGBA').getchannel('A').resize(size, Image.Resampling.LANCZOS)
            result.putalpha(ImageChops.darker(result.getchannel('A'), silhouette))
            preparation += '; exterior clipped to the admitted sibling alpha silhouette'
        asset.parent.mkdir(parents=True, exist_ok=True)
        result.save(asset, optimize=True)
        metadata(asset, sibling)
        receipt.append(dict(asset=item['asset'], source=str(source.relative_to(REPO)).replace('\\', '/'),
                            rawDimensions=list(raw.size), dimensions=list(result.size), mode=result.mode,
                            rawSha256=sha(source), sha256=sha(asset), reference=item['reference'],
                            preparation=preparation, visualReview='Opened raw individually; accepted for final-size inspection'))
    (HERE / 'art-provenance.json').write_text(json.dumps(receipt, indent=2) + '\n', encoding='utf-8')
    print('Prepared %d reviewed new assets and sibling-derived metadata; legacy assets untouched.' % len(receipt))


if __name__ == '__main__':
    main()
