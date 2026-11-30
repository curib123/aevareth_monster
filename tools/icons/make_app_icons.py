"""Builds the Android launcher icons for GodMon from one source illustration.

    python -I tools/icons/make_app_icons.py <source.png> <output folder> [--preview <png>] [--center X,Y --crop N]

The source is a full-bleed square illustration with no transparency. Android shows an adaptive icon through a mask (circle,
squircle...) that reveals only the central two thirds of the 108 dp layer, so the artwork is re-framed on the creature instead of
simply shrunk: a square crop around the character is padded with a blurred reflection of the art where it runs past the source, and
that becomes the adaptive background layer. The foreground layer is fully transparent. Round and legacy icons use the same framing,
masked to a circle and to a rounded square. Every size is resampled from the source with Lanczos.
"""
import argparse
import os
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

ADAPTIVE = (432, 324, 216, 162, 108, 81)  # xxxhdpi .. ldpi layer sizes
LAUNCHER = (192, 144, 96, 72, 48, 36)  # legacy and round launcher sizes
# Framing chosen on the 1254 px source (circle, squircle and 48 px previews): the face, crown and wings fill the visible two thirds.
DEFAULT_CENTER = (540, 540)
DEFAULT_CROP = 1330


def framed_square(source: Image.Image, center, crop: int) -> Image.Image:
    """Returns a crop x crop square around center; area outside the source is a blurred reflection of it."""
    width, height = source.size
    cx, cy = center
    left, top = int(round(cx - crop / 2)), int(round(cy - crop / 2))
    # Reflection padding, enlarged so any crop fits, then softened so the borrowed area never reads as a mirror image.
    pad = max(0, -left, -top, left + crop - width, top + crop - height) + 8
    array = np.asarray(source.convert("RGB"))
    padded = np.pad(array, ((pad, pad), (pad, pad), (0, 0)), mode="reflect")
    canvas = Image.fromarray(padded)
    blurred = canvas.filter(ImageFilter.GaussianBlur(radius=max(6, crop // 60)))
    # Keep the sharp source where it exists and the blurred reflection elsewhere, with a short feather at the seam.
    mask = Image.new("L", canvas.size, 0)
    ImageDraw.Draw(mask).rectangle((pad, pad, pad + width - 1, pad + height - 1), fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(radius=max(4, crop // 90)))
    composite = Image.composite(canvas, blurred, mask)
    return composite.crop((left + pad, top + pad, left + pad + crop, top + pad + crop))


def circle_mask(size: int, supersample: int = 4) -> Image.Image:
    big = Image.new("L", (size * supersample, size * supersample), 0)
    ImageDraw.Draw(big).ellipse((0, 0, size * supersample - 1, size * supersample - 1), fill=255)
    return big.resize((size, size), Image.LANCZOS)


def rounded_mask(size: int, radius_fraction: float = .22, supersample: int = 4) -> Image.Image:
    big = Image.new("L", (size * supersample, size * supersample), 0)
    radius = int(size * supersample * radius_fraction)
    ImageDraw.Draw(big).rounded_rectangle((0, 0, size * supersample - 1, size * supersample - 1), radius=radius, fill=255)
    return big.resize((size, size), Image.LANCZOS)


def launcher_face(framed: Image.Image, size: int, visible_fraction: float) -> Image.Image:
    """The part of the framed square an adaptive mask reveals (the central visible_fraction), resampled to size."""
    side = framed.size[0]
    margin = int(round(side * (1 - visible_fraction) / 2))
    return framed.crop((margin, margin, side - margin, side - margin)).resize((size, size), Image.LANCZOS)


def build(source_path: str, output: str, center, crop: int, preview: str = None) -> None:
    source = Image.open(source_path).convert("RGB")
    framed = framed_square(source, center, crop)
    os.makedirs(output, exist_ok=True)
    visible = 72 / 108
    for size in ADAPTIVE:
        framed.resize((size, size), Image.LANCZOS).save(os.path.join(output, f"app-icon-adaptive-background-{size}.png"), optimize=True)
        Image.new("RGBA", (size, size), (0, 0, 0, 0)).save(os.path.join(output, f"app-icon-adaptive-foreground-{size}.png"), optimize=True)
    for size in LAUNCHER:
        face = launcher_face(framed, size, visible)
        rgba = face.convert("RGBA")
        round_icon = rgba.copy()
        round_icon.putalpha(circle_mask(size))
        round_icon.save(os.path.join(output, f"app-icon-round-{size}.png"), optimize=True)
        legacy = rgba.copy()
        legacy.putalpha(rounded_mask(size))
        legacy.save(os.path.join(output, f"app-icon-legacy-{size}.png"), optimize=True)
    # One 512 px store/default icon: the same rounded square.
    store = launcher_face(framed, 512, visible).convert("RGBA")
    store.putalpha(rounded_mask(512))
    store.save(os.path.join(output, "app-icon-default-512.png"), optimize=True)
    if preview:
        sheet = Image.new("RGB", (4 * 300, 300), (24, 26, 34))
        face = launcher_face(framed, 256, visible).convert("RGBA")
        shapes = [("circle", circle_mask(256)), ("squircle", rounded_mask(256, .30)), ("rounded", rounded_mask(256, .18))]
        for index, (_, mask) in enumerate(shapes):
            tile = face.copy(); tile.putalpha(mask)
            sheet.paste(tile, (index * 300 + 22, 22), tile)
        small = launcher_face(framed, 48, visible).convert("RGBA"); small.putalpha(circle_mask(48))
        sheet.paste(small, (3 * 300 + 30, 40), small)
        small96 = launcher_face(framed, 96, visible).convert("RGBA"); small96.putalpha(rounded_mask(96, .3))
        sheet.paste(small96, (3 * 300 + 30, 120), small96)
        sheet.save(preview)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("source")
    parser.add_argument("output")
    parser.add_argument("--preview")
    parser.add_argument("--center", default="%d,%d" % DEFAULT_CENTER)
    parser.add_argument("--crop", type=int, default=DEFAULT_CROP)
    args = parser.parse_args()
    cx, cy = (int(value) for value in args.center.split(","))
    build(args.source, args.output, (cx, cy), args.crop, args.preview)
    print("icons written to", args.output)
