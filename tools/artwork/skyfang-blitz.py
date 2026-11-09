"""Procedural art for the Air skill Skyfang Blitz (original artwork, no external sources).

Writes the 2048x2048 4x4 transparent animation atlas (16 frames of 512x512) and the two
circular skill runes. Run from the repository root:  python tools/artwork/skyfang-blitz.py

Frames: 0-3 wind gathers and leaps, 4-9 the tornado forms and spins (it hides the monster),
10 the funnel bursts open, 11-12 the fanged dive-kick trail, 13-15 the sonic boom.
"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join("Assets", "_Aevareth_Monster_Realm")
ATLAS = os.path.join(ROOT, "Art", "VFX", "SkyfangBlitz", "skyfang-blitz-atlas.png")
ICON = os.path.join(ROOT, "Art", "UI", "Generated", "Icons", "Skills", "rune_air-skyfang-blitz.png")
ICON_SMALL = os.path.join(ROOT, "Art", "UI", "Generated", "Icons", "Skills", "rune_air-skyfang-blitz-small.png")

CELL = 512
SS = 2                       # supersampling
S = CELL * SS
WHITE = (255, 255, 255)
ICE = (190, 245, 255)
CYAN = (90, 215, 245)
TEAL = (30, 150, 200)
DEEP = (12, 80, 140)


def layer():
    return Image.new("RGBA", (S, S), (0, 0, 0, 0))


def poly(img, pts, color, alpha):
    ImageDraw.Draw(img).polygon(pts, fill=color + (int(max(0, min(255, alpha))),))


def stroke(img, pts, widths, color, alpha):
    """Tapered stroke along a centre line; widths is a per-point list."""
    left, right = [], []
    for i, (x, y) in enumerate(pts):
        a = pts[max(0, i - 1)]
        b = pts[min(len(pts) - 1, i + 1)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        n = math.hypot(dx, dy) or 1
        nx, ny = -dy / n, dx / n
        w = widths[i] * SS / 2
        left.append((x + nx * w, y + ny * w))
        right.append((x - nx * w, y - ny * w))
    poly(img, left + right[::-1], color, alpha)


def triple(img, pts, widths, alpha=235):
    """Deep edge, cyan body, white hot core - the shared look of every wind stroke."""
    stroke(img, pts, [w * 1.0 for w in widths], DEEP, alpha * .55)
    stroke(img, pts, [w * .72 for w in widths], CYAN, alpha)
    stroke(img, pts, [w * .32 for w in widths], WHITE, alpha)


def taper(n, peak=1.0, head=.15, tail=.55):
    out = []
    for i in range(n):
        u = i / (n - 1)
        out.append(peak * (min(1, u / head) ** .8) * (1 - max(0, (u - (1 - tail)) / tail) ** 1.4 if tail else 1))
    return out


def arc(cx, cy, rx, ry, a0, a1, steps=28, sway=0.0, tilt=0.0):
    pts = []
    for i in range(steps):
        a = math.radians(a0 + (a1 - a0) * i / (steps - 1))
        x, y = rx * math.cos(a), ry * math.sin(a)
        c, s = math.cos(tilt), math.sin(tilt)
        pts.append((cx + sway * SS + x * c - y * s, cy + x * s + y * c))
    return pts


def finish(img):
    """Soft bloom under the crisp strokes, like the other authored VFX."""
    bloom = img.filter(ImageFilter.GaussianBlur(9 * SS))
    bloom.putalpha(bloom.getchannel("A").point(lambda v: min(255, int(v * 1.1))))
    wide = img.filter(ImageFilter.GaussianBlur(3 * SS))
    out = Image.alpha_composite(bloom, wide)
    out = Image.alpha_composite(out, img)
    return out.resize((CELL, CELL), Image.LANCZOS)


def p(v):
    return v * SS


# --- frames ---------------------------------------------------------------------------

def gather(i):
    """Wind spirals inward at the monster's feet, then streaks upward as it leaps."""
    img = layer()
    cx, cy = p(256), p(300)
    k = i / 3
    for ring in range(3):
        r = p(190 - ring * 42 - k * 40)
        for arm in range(3):
            a0 = arm * 120 + k * 150 + ring * 30
            pts = arc(cx, cy, r, r * .3, a0, a0 + 110, tilt=0)
            triple(img, pts, [w * (6 - ring) * (.5 + k) for w in taper(len(pts), 1, .2, .5)], 200)
    if i >= 2:
        rnd = random.Random(40 + i)
        for _ in range(8):
            x = p(256 + rnd.uniform(-130, 130))
            y0 = p(rnd.uniform(160, 330))
            L = p(rnd.uniform(60, 130) * (i - 1))
            pts = [(x + math.sin(t * 3) * p(5), y0 - L * t) for t in [j / 11 for j in range(12)]]
            triple(img, pts, [w * 7 for w in taper(12, 1, .3, .8)], 190)
    return img


def funnel(phase, grow=1.0, burst=0.0, alpha=1.0):
    """The tornado that hides the monster: opaque body, spinning rings, orbiting debris."""
    img = layer()
    cx = p(256)
    top, bot = p(256 - 205 * grow), p(256 + 215 * grow)
    rtop = p(168 * (.55 + .45 * grow)) * (1 + burst * .35)

    def radius(u):
        return rtop * ((1 - u) ** .85) + p(20)

    def center(u):
        return cx + math.sin(u * 5.5 + phase * 2 * math.pi) * p(10) * (1 - u * .4)

    n = 40
    left = [(center(j / (n - 1)) - radius(j / (n - 1)), top + (bot - top) * j / (n - 1)) for j in range(n)]
    right = [(center(j / (n - 1)) + radius(j / (n - 1)), top + (bot - top) * j / (n - 1)) for j in range(n)]
    body = layer()
    poly(body, left + right[::-1], DEEP, 250 * alpha * (1 - burst * .6))
    poly(body, [(x + (cx - x) * .28, y) for x, y in left] + [(x - (x - cx) * .28, y) for x, y in right][::-1],
         TEAL, 235 * alpha * (1 - burst * .6))
    img = Image.alpha_composite(img, body.filter(ImageFilter.GaussianBlur(p(5))))
    rings = 17
    for k in range(rings):
        u = k / (rings - 1)
        r = radius(u)
        y = top + (bot - top) * u
        ry = max(p(6), r * .26)
        a0 = (phase * 360 * 2 + k * 53) % 360
        for seg in range(2):
            s0 = a0 + seg * 180
            pts = arc(center(u), y, r, ry, s0, s0 + 118, 20)
            w = [(10 - 6 * u) * z * alpha for z in taper(20, 1, .25, .45)]
            triple(img, pts, w, 230 * alpha)
    rnd = random.Random(7)
    for d in range(18):
        u = rnd.uniform(.05, .95)
        a = (phase * 720 + d * 41) % 360
        r = radius(u) * rnd.uniform(1.0, 1.25)
        y = top + (bot - top) * u
        pts = arc(center(u), y, r, r * .26, a, a + 38, 8)
        triple(img, pts, [w * 5 for w in taper(8, 1, .3, .6)], 210 * alpha)
    # bright cap where the spiral opens at the top
    cap = arc(center(0), top, rtop * 1.08, rtop * .3, 0, 360, 48)
    stroke(img, cap, [p(0) + 5.5] * len(cap), ICE, 205 * alpha)
    return img


def dive_trail(i):
    """A fanged diagonal comet: two curved blades trailing the diving monster."""
    img = layer()
    cx, cy = p(256), p(256)
    ang = math.radians(32)           # travels down-right
    dx, dy = math.cos(ang), math.sin(ang)
    nx, ny = -dy, dx
    reach = (330 if i == 11 else 380) * SS
    for blade, off in enumerate((-34, 0, 34)):
        pts = []
        steps = 26
        for j in range(steps):
            t = j / (steps - 1)
            back = reach * (1 - t) * (1.0 - abs(off) / 140)
            sweep = math.sin(t * math.pi) * off * .55 * SS
            x = cx + dx * (t * reach * .2 - back * .9 + reach * .22) + nx * (off * SS + sweep * (1 - t))
            y = cy + dy * (t * reach * .2 - back * .9 + reach * .22) + ny * (off * SS + sweep * (1 - t))
            pts.append((x, y))
        w = [(16 if blade == 1 else 9) * z for z in taper(steps, 1, .08, .9)][::-1]
        triple(img, pts, w, 235)
    # glowing fang head
    hx, hy = cx + dx * 120 * SS, cy + dy * 120 * SS
    head = []
    for a, r in ((0, 70), (140, 26), (180, 14), (220, 26)):
        head.append((hx + (math.cos(ang + math.radians(a)) * r) * SS, hy + (math.sin(ang + math.radians(a)) * r) * SS))
    poly(img, head, ICE, 240)
    poly(img, [(hx + (x - hx) * .5, hy + (y - hy) * .5) for x, y in head], WHITE, 255)
    rnd = random.Random(90 + i)
    for _ in range(10):
        t = rnd.uniform(.05, .85)
        x = cx + dx * (t * 280 - 190) * SS + nx * rnd.uniform(-70, 70) * SS
        y = cy + dy * (t * 280 - 190) * SS + ny * rnd.uniform(-70, 70) * SS
        pts = [(x - dx * j * 5 * SS, y - dy * j * 5 * SS) for j in range(9)]
        triple(img, pts, [w * 4 for w in taper(9, 1, .2, .8)], 190)
    return img


def boom(i):
    """Sonic boom: a hot flash, expanding shock rings and a radial crack of air."""
    img = layer()
    cx, cy = p(256), p(266)
    k = (i - 13) / 2
    for ring, (base, thick) in enumerate(((70, 18), (46, 11))):
        R = p(base + 150 * k * (1 + ring * .35)) if ring == 0 else p(base + 125 * k)
        fade = 1 - k * .6
        pts = arc(cx, cy, R, R * .62, 0, 360, 64)
        stroke(img, pts, [thick * fade * (1.2 - k * .5)] * len(pts), DEEP, 150 * fade)
        stroke(img, pts, [thick * .62 * fade] * len(pts), ICE, 235 * fade)
        stroke(img, pts, [thick * .22 * fade] * len(pts), WHITE, 255 * fade)
    rnd = random.Random(33)
    for s in range(22):
        a = math.radians(s * 360 / 22 + rnd.uniform(-5, 5))
        r0 = p(60 + 105 * k)
        r1 = p(150 + 190 * k * rnd.uniform(.8, 1.1))
        pts = [(cx + math.cos(a) * (r0 + (r1 - r0) * t), cy + math.sin(a) * (r0 + (r1 - r0) * t) * .66)
               for t in [j / 9 for j in range(10)]]
        triple(img, pts, [w * (11 if s % 2 else 7) * (1 - k * .55) for w in taper(10, 1, .12, .85)][::-1], 230 * (1 - k * .5))
    flash = p(95 * (1 - k * .75))
    star = []
    for s in range(16):
        r = flash * (1.0 if s % 2 == 0 else .38)
        a = math.radians(s * 22.5)
        star.append((cx + math.cos(a) * r, cy + math.sin(a) * r * .8))
    poly(img, star, ICE, 255 * (1 - k * .5))
    poly(img, [(cx + (x - cx) * .55, cy + (y - cy) * .55) for x, y in star], WHITE, 255 * (1 - k * .4))
    return img


def build_frames():
    frames = []
    for i in range(4):
        frames.append(gather(i))
    frames.append(funnel(.0, grow=.5, alpha=.9))
    frames.append(funnel(.2, grow=.8))
    for n, ph in enumerate((.4, .6, .8, 1.0)):
        frames.append(funnel(ph, grow=1.0))
    frames.append(funnel(.3, grow=1.0, burst=1.0, alpha=.75))
    frames.append(dive_trail(11))
    frames.append(dive_trail(12))
    for i in (13, 14, 15):
        frames.append(boom(i))
    return frames


# --- rune icons -----------------------------------------------------------------------

def make_icon(size=512):
    s = size * 2
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = s // 2
    # gold ring with four diamond studs, like the other runes
    for r, col in ((s * .47, (150, 105, 35)), (s * .455, (240, 195, 90)), (s * .43, (190, 140, 50))):
        d.ellipse((c - r, c - r, c + r, c + r), fill=col + (255,))
    disc = s * .41
    d.ellipse((c - disc, c - disc, c + disc, c + disc), fill=(8, 40, 66, 255))
    # The same funnel as the animation, a rising swirl, and one bold white fang slash.
    cell = finish(funnel(.35, grow=1.0))
    sl = layer()
    slash = [(p(110) + t * p(300), p(120) + t * p(270) + math.sin(t * 3) * p(14)) for t in [k / 24 for k in range(25)]]
    triple(sl, slash, [w * 34 for w in taper(25, 1, .1, .7)], 255)
    cell = Image.alpha_composite(cell, finish(sl))
    dia = int(disc * 2.05)
    cell = cell.resize((dia, dia), Image.LANCZOS)
    art = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    art.paste(cell, (c - dia // 2, c - dia // 2 + int(s * .01)), cell)
    mask = Image.new("L", (s, s), 0)
    ImageDraw.Draw(mask).ellipse((c - disc, c - disc, c + disc, c + disc), fill=255)
    clipped = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    clipped.paste(art, (0, 0), mask)
    img = Image.alpha_composite(img, clipped)
    d = ImageDraw.Draw(img)
    for ax, ay in ((c, s * .045), (c, s * .955), (s * .045, c), (s * .955, c)):
        L = s * .05
        d.polygon([(ax, ay - L), (ax + L * .55, ay), (ax, ay + L), (ax - L * .55, ay)] if ax == c else
                  [(ax - L, ay), (ax, ay - L * .55), (ax + L, ay), (ax, ay + L * .55)],
                  fill=(250, 215, 120, 255), outline=(150, 105, 35, 255))
    return img.resize((size, size), Image.LANCZOS)


def main():
    for path in (ATLAS, ICON, ICON_SMALL):
        os.makedirs(os.path.dirname(path), exist_ok=True)
    frames = build_frames()
    sheet = Image.new("RGBA", (CELL * 4, CELL * 4), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        f = finish(f)
        sheet.paste(f, ((i % 4) * CELL, (i // 4) * CELL))
    sheet.save(ATLAS, optimize=True)
    icon = make_icon(512)
    icon.save(ICON, optimize=True)
    icon.resize((256, 256), Image.LANCZOS).save(ICON_SMALL, optimize=True)
    print("wrote", ATLAS, ICON, ICON_SMALL)


if __name__ == "__main__":
    sys.exit(main())
