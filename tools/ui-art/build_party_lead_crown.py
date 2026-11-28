"""Draws the Codex battle-party lead crown: a gilded three-point crown with a teal gem.

The icon is a single 256x256 transparent sprite. It is drawn at 4x and reduced, so edges stay clean at
phone sizes. The Codex tints it (gold for the lead, a pale ghost for a companion that may take the lead).
Run from the repository root:  python tools/ui-art/build_party_lead_crown.py
Output: Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Party/party_lead_crown.png (the .meta is authored once).
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SIZE, SCALE = 256, 4
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Aevareth_Monster_Realm", "Art", "UI",
                   "Generated", "Icons", "Party", "party_lead_crown.png")
OUTLINE = (92, 58, 14)
GOLD_TOP, GOLD_BOTTOM = np.array((255, 232, 150)), np.array((205, 144, 40))
TEAL = (38, 166, 160)


def unit(x, y):
    return x * SIZE * SCALE, y * SIZE * SCALE


def crown_mask():
    side = SIZE * SCALE
    mask = Image.new("L", (side, side), 0)
    draw = ImageDraw.Draw(mask)
    body = [(.14, .70), (.14, .30), (.32, .52), (.50, .20), (.68, .52), (.86, .30), (.86, .70)]
    draw.polygon([unit(*p) for p in body], fill=255)
    draw.rounded_rectangle([*unit(.14, .66), *unit(.86, .84)], radius=.03 * side, fill=255)
    for cx, cy, r in ((.14, .27, .058), (.50, .17, .068), (.86, .27, .058)):
        draw.ellipse([*unit(cx - r, cy - r), *unit(cx + r, cy + r)], fill=255)
    return mask


def main():
    side = SIZE * SCALE
    mask = crown_mask()
    # Dilated silhouette minus the face gives an even dark outline.
    edge = mask.filter(ImageFilter.MaxFilter(2 * 4 * SCALE + 1))
    rows = np.linspace(0, 1, side)[:, None]
    gradient = (GOLD_TOP * (1 - rows) + GOLD_BOTTOM * rows).astype(np.uint8)
    face = np.broadcast_to(gradient[:, None, :], (side, side, 3))
    canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    shadow = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    shadow.putalpha(edge.filter(ImageFilter.GaussianBlur(3 * SCALE)).point(lambda v: int(v * .28)))
    canvas.alpha_composite(shadow.transform(shadow.size, Image.AFFINE, (1, 0, 0, 0, 1, -3 * SCALE)))
    canvas.paste(Image.new("RGBA", (side, side), OUTLINE + (255,)), (0, 0), edge)
    canvas.paste(Image.fromarray(np.ascontiguousarray(face), "RGB").convert("RGBA"), (0, 0), mask)
    draw = ImageDraw.Draw(canvas)
    # Band seam, centre gem and two pearls give the crown its jewelled band.
    draw.line([*unit(.14, .70), *unit(.86, .70)], fill=OUTLINE + (255,), width=int(.012 * side))
    for cx, r, color in ((.50, .046, TEAL), (.30, .026, (255, 244, 200)), (.70, .026, (255, 244, 200))):
        draw.ellipse([*unit(cx - r, .77 - r), *unit(cx + r, .77 + r)], fill=color + (255,), outline=OUTLINE + (255,),
                     width=int(.008 * side))
    out = canvas.resize((SIZE, SIZE), Image.LANCZOS)
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    out.save(OUT)
    print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
