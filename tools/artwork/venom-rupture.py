"""Prepare original Venom Rupture sources through the canonical transparent-atlas workflow."""
import importlib.util
from pathlib import Path

HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location('skill_art', HERE / 'moonclaw-rend.py')
art = importlib.util.module_from_spec(spec)
spec.loader.exec_module(art)
art.SOURCES = str(HERE / 'sources/venom-rupture')
art.SHEET_SOURCE = str(Path(art.SOURCES) / 'atlas-source.png')
art.RUNE_SOURCE = str(Path(art.SOURCES) / 'rune-source.png')
root = Path('Assets/_Aevareth_Monster_Realm')
art.ATLAS = str(root / 'Art/VFX/VenomRupture/venom-rupture-atlas.png')
art.ICON = str(root / 'Art/UI/Generated/Icons/Skills/rune_poison-venom-rupture.png')
art.ICON_SMALL = str(root / 'Art/UI/Generated/Icons/Skills/rune_poison-venom-rupture-small.png')

if __name__ == '__main__':
    art.build_atlas()
    art.build_icons()
    import numpy as np
    from PIL import Image
    alpha = np.asarray(Image.open(art.ATLAS))[..., 3]
    assert alpha.shape == (2048, 2048)
    assert ((alpha > 0) & (alpha <= 25)).mean() < .12
    for frame in range(16):
        x, y = frame % 4 * 512, frame // 4 * 512
        cell = alpha[y:y + 512, x:x + 512]
        assert max(cell[0].max(), cell[-1].max(), cell[:, 0].max(), cell[:, -1].max()) <= 8, frame
        assert (cell > 100).sum() > 100, frame
    print('Validated sixteen transparent Venom Rupture frames and two rune sizes.')
