"""Builds the bottom-blend strips that finish each successor world's Middle and Foreground parallax layers.

Each world's environment sheet (Art/Worlds/Platformer/<World>/<id>-environment.png, left untouched) holds Far, Middle and
Foreground strips. Middle and Foreground are cut flat along their bottom edge, so on tall phones or when the camera
drops, a hard straight line shows above empty space. For every strip whose bottom edge is opaque this writes
<id>-middle-bottom-blend.png / <id>-foreground-bottom-blend.png: the strip's own bottom rows mirrored and progressively
blurred (so the seam is invisible), then settling into the strip's low-frequency bottom colour. Middle stays opaque (it
sits behind the terrain); the original Foreground blends fade to nothing so they never cover platforms. The twelve
additional courses extend both layers, with a deeper solid foreground base below the original art. Strips that stand objects on a
transparent bottom (Dawnspire Sanctuary, Venomfen Marsh) have no cut edge and get no blend.

Run from the repository root:  python tools/artwork/build_parallax_bottom_blends.py
Select only the courses to update with --worlds <world-id> [<world-id> ...].
Each PNG gets a .meta the first time (single sprite, top-centre pivot, importer settings copied from the environment
sheet); existing .meta files are left alone so GUIDs stay stable.
"""
import argparse
import os
import re
import uuid

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Aevareth_Monster_Realm", "Art", "Worlds", "Platformer")
WORLDS = ["tideglass-coast", "emberfall-peaks", "zephyr-heights", "stormforge-reach", "frostveil-expanse",
          "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie"]
ADDITIONAL_WORLDS = ["terra-crown-badlands", "dragonspire-aerie", "mythveil-gardens", "emberfrost-rift",
                     "steelcrest-citadel", "sapphire-spires", "prismtide-lagoon", "cedarheart-grove",
                     "stormroot-wilds", "clearpane-terraces", "neonvault-sanctum", "twinfold-confluence"]
WORLDS += ADDITIONAL_WORLDS
# height: rows of blend; fade: rows over which the blend fades out (0 = stays as is); mirror: rows of real detail mirrored.
LAYERS = {
    "Middle": {"height": 256, "fade": 0, "mirror": 72, "darken": .80, "opaque": True},
    "Foreground": {"height": 128, "fade": 112, "mirror": 72, "darken": .90, "opaque": False},
}
# The blend is placed OVERLAP rows above the strip's bottom edge. Its first rows repeat the last good strip row, which also
# covers a strip's transparent final row, so no hairline shows at the seam. Keep in step with the Editor authoring tool.
OVERLAP = 2
CUT_ALPHA = .7          # mean alpha of a strip's last six rows at or above which its bottom edge is a visible cut
SIGMAS = [0, 1.5, 4, 9, 18, 36]


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def strip_rect(meta, name):
    m = re.search(r"name: " + name + r"\n\s+rect:\n\s+serializedVersion: 2\n\s+x: (\d+)\n\s+y: (\d+)\n\s+width: (\d+)\n\s+height: (\d+)", meta)
    return tuple(int(v) for v in m.groups())


def blurred_levels(premult):
    """premult: (rows, width, 4) uint8 premultiplied RGBA. Returns one gaussian-blurred copy per sigma."""
    image = Image.fromarray(premult, "RGBA")
    return [np.array(image if sigma == 0 else image.filter(ImageFilter.GaussianBlur(sigma))).astype(float) for sigma in SIGMAS]


def build(strip, spec, force=False):
    rows, width, _ = strip.shape
    alpha = strip[..., 3] / 255.0
    if not force and alpha[-6:].mean() < CUT_ALPHA:
        return None
    n, height = spec["mirror"], spec["height"]
    premult = strip.copy().astype(float)
    premult[..., :3] *= alpha[..., None]
    good = premult[-2]                                              # the last row before the (often transparent) final one
    mirror = premult[-(n + OVERLAP):-OVERLAP][::-1].astype("uint8")  # row 0 is the row just above the cut
    levels = blurred_levels(mirror)
    # Low-frequency colour of the strip's bottom edge, smoothed along the strip so no vertical streaks appear.
    base_rows = Image.fromarray(np.repeat(premult[-30:].mean(axis=0, keepdims=True), 8, axis=0).astype("uint8"), "RGBA")
    base = np.array(base_rows.filter(ImageFilter.GaussianBlur(70))).astype(float)[4]
    out = np.zeros((height, width, 4))
    last = levels[-1][n - 1]
    for k in range(height):
        j = k - OVERLAP                                              # depth below the seam
        if j < 0:
            row = good.copy()
        else:
            if j < n:
                sigma = min(SIGMAS[-1], .45 * j)
                upper = max(1, int(np.searchsorted(SIGMAS, sigma)))
                low, high = SIGMAS[upper - 1], SIGMAS[upper]
                weight = 0 if high == low else (sigma - low) / (high - low)
                row = levels[upper - 1][j] * (1 - weight) + levels[upper][j] * weight
            else:
                row = last * (1 - min(1, (j - n + 1) / 36.0)) + base * min(1, (j - n + 1) / 36.0)
            if spec["opaque"]:
                # A solid mass closes its small transparent pockets, using the colour of the pixels around them.
                fallback = levels[-1][min(j, n - 1)] if j < n else base
                fallback_rgb = fallback[:, :3] / np.maximum(fallback[:, 3:4] / 255.0, 1e-4)
                a = row[:, 3:4] / 255.0
                rgb = np.where(a > .15, row[:, :3] / np.maximum(a, 1e-4), fallback_rgb)
                closed = a + (1 - a) * smooth(j / 24.0)
                row = np.concatenate([rgb * closed, closed * 255.0], axis=1)
        row = row.copy()
        row[:, :3] *= 1 - (1 - spec["darken"]) * smooth(k / height)   # settles slightly darker with depth
        out[k] = row
    a = out[..., 3] / 255.0
    rgb = np.where(a[..., None] > 1e-4, out[..., :3] / np.maximum(a[..., None], 1e-4), 0)
    if spec["fade"]:
        a = a * (1 - smooth(np.arange(height) / float(spec["fade"])))[:, None]
    return np.dstack([np.clip(rgb, 0, 255), np.clip(a * 255, 0, 255)]).astype("uint8")


def write_meta(path, environment_meta_path):
    if os.path.exists(path + ".meta"):
        return
    head = open(environment_meta_path, encoding="utf8").read().split("  spriteSheet:")[0]
    head = re.sub(r"guid: \w+", "guid: " + uuid.uuid4().hex, head, count=1)
    head = re.sub(r"  internalIDToNameTable:.*?  externalObjects: \{\}", "  internalIDToNameTable: []\n  externalObjects: {}", head, flags=re.S)
    head = head.replace("spriteMode: 2", "spriteMode: 1").replace("alignment: 0\n  spritePivot: {x: 0.5, y: 0.5}", "alignment: 9\n  spritePivot: {x: 0.5, y: 1}")
    tail = ("  spriteSheet:\n    serializedVersion: 2\n    sprites: []\n    outline: []\n    customData: \n    physicsShape: []\n    bones: []\n"
            "    spriteID: \n    internalID: 0\n    vertices: []\n    indices: \n    edges: []\n    weights: []\n    secondaryTextures: []\n"
            "    spriteCustomMetadata:\n      entries: []\n    nameFileIdTable: {}\n  mipmapLimitGroupName: \n  pSDRemoveMatte: 0\n"
            "  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
    open(path + ".meta", "w", encoding="utf8", newline="\n").write(head + tail)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--worlds", nargs="+", choices=WORLDS, default=WORLDS)
    for world in parser.parse_args().worlds:
        folder = os.path.join(ROOT, world.replace("-", " ").title())
        sheet_path = os.path.join(folder, world + "-environment.png")
        meta_path = sheet_path + ".meta"
        sheet = Image.open(sheet_path).convert("RGBA")
        meta = open(meta_path, encoding="utf8").read()
        for layer, spec in LAYERS.items():
            # New courses need a solid foreground base all the way to their lowest camera edge.
            if world in ADDITIONAL_WORLDS and layer == "Foreground":
                spec = dict(spec, height=512, fade=0, opaque=True)
            x, y, width, height = strip_rect(meta, layer)
            top = sheet.height - (y + height)                       # Unity rects count from the bottom
            blend = build(np.array(sheet.crop((x, top, x + width, top + height))), spec, force=world in ADDITIONAL_WORLDS)
            target = os.path.join(folder, "%s-%s-bottom-blend.png" % (world, layer.lower()))
            if blend is None:
                print("skip  %-22s %-10s transparent bottom edge" % (world, layer))
                continue
            Image.fromarray(blend, "RGBA").save(target, optimize=True)
            write_meta(target, meta_path)
            print("write %-22s %-10s %dx%d" % (world, layer, blend.shape[1], blend.shape[0]))


if __name__ == "__main__":
    main()
