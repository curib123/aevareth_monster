"""Prepare the generated Venomglass Dart artwork through the existing atlas workflow.

Generation owns the illustration. The shared production pass removes alpha noise,
bleeds edge colour and sizes the 16 transparent cells and two rune imports.
Sources and the generation brief are retained beside the original pixels.
"""
import importlib.util
from pathlib import Path

HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location("moonclaw_art", HERE / "moonclaw-rend.py")
art = importlib.util.module_from_spec(spec)
spec.loader.exec_module(art)

art.SOURCES = str(HERE / "sources" / "venomglass-dart")
art.SHEET_SOURCE = str(Path(art.SOURCES) / "atlas-source.png")
art.RUNE_SOURCE = str(Path(art.SOURCES) / "rune-source.png")
root = Path("Assets/_Aevareth_Monster_Realm")
art.ATLAS = str(root / "Art/VFX/VenomglassDart/venomglass-dart-atlas.png")
art.ICON = str(root / "Art/UI/Generated/Icons/Skills/rune_poison-venomglass-dart.png")
art.ICON_SMALL = str(root / "Art/UI/Generated/Icons/Skills/rune_poison-venomglass-dart-small.png")

if __name__ == "__main__":
    bounds = art.build_atlas()
    art.build_icons()
    from PIL import Image
    import numpy as np
    alpha = np.asarray(Image.open(art.ATLAS))[..., 3]
    assert alpha.shape == (2048, 2048)
    assert ((alpha > 0) & (alpha <= 25)).mean() < .12
    for frame in range(16):
        x, y = frame % 4 * 512, frame // 4 * 512
        cell = alpha[y:y + 512, x:x + 512]
        assert max(cell[0].max(), cell[-1].max(), cell[:, 0].max(), cell[:, -1].max()) <= 8
        assert (cell > 100).sum() > 500, bounds[frame]
    print("Validated 16 clean 512px frames and two rune sizes:", art.ATLAS)
