"""Procedural art for the Air skill Skyfang Blitz (original artwork, no external sources).

Writes the 2048x2048 4x4 transparent animation atlas (16 frames of 512x512) and the two
circular skill runes. Run from the repository root:  python tools/artwork/skyfang-blitz.py

The atlas layout, cell size and anchor points are part of the saved prefab contract
(Editor/Skills/SkyfangBlitzAuthoring.cs): keep them when restyling.
  0-3   wind spirals in underfoot, then lifts the monster
  4-5   the tornado forms; 6-9 it spins (seamless 4-frame loop) and hides the monster
  10    the funnel unravels as the monster bursts out
  11-12 fanged dive-kick wrapped in a drilling slipstream (head at cell (358, 320))
  13-14 sonic boom centred at cell (256, 266); 15 the boom dissipates into drifting wind

The look follows the reference sheets in Art/VFX: hot white cores, mint-jade bodies, deep teal
shadows, additive bloom, airy linework rather than heavy fills, and a dissipating last frame.
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter, grey_dilation, zoom

ROOT = os.path.join("Assets", "_Aevareth_Monster_Realm")
ATLAS = os.path.join(ROOT, "Art", "VFX", "SkyfangBlitz", "skyfang-blitz-atlas.png")
ICON = os.path.join(ROOT, "Art", "UI", "Generated", "Icons", "Skills", "rune_air-skyfang-blitz.png")
ICON_SMALL = os.path.join(ROOT, "Art", "UI", "Generated", "Icons", "Skills", "rune_air-skyfang-blitz-small.png")

CELL = 512
SS = 2
S = CELL * SS
TAU = 2 * math.pi

# Air palette: mint and jade around the theme's Air colour (0.64, 1, 0.86), so the skill never
# reads as Water's saturated blue (Pressure Needle).
WHITE = np.array([1.00, 1.00, 1.00], np.float32)
ICE = np.array([0.90, 1.00, 0.96], np.float32)
MINT = np.array([0.64, 1.00, 0.86], np.float32)
CYAN = np.array([0.50, 0.96, 0.82], np.float32)
TEAL = np.array([0.14, 0.62, 0.56], np.float32)
DEEP = np.array([0.04, 0.27, 0.30], np.float32)
NIGHT = np.array([0.02, 0.11, 0.13], np.float32)
SLATE = np.array([0.33, 0.47, 0.46], np.float32)


def P(v):
    return v * SS


def mix(a, b, t):
    return a + (b - a) * t


# --- paint engine -----------------------------------------------------------------------

class Canvas:
    """Premultiplied paint layer plus an additive light layer; finished with bloom."""

    def __init__(self, size=S):
        self.n = size
        self.p = np.zeros((size, size, 3), np.float32)
        self.a = np.zeros((size, size), np.float32)
        self.l = np.zeros((size, size, 3), np.float32)

    def _sl(self, box):
        x0, y0, x1, y1 = box
        return slice(y0, y1), slice(x0, x1)

    def over(self, box, alpha, rgb):
        sl = self._sl(box)
        m = np.clip(alpha, 0, 1)[..., None]
        self.p[sl] = self.p[sl] * (1 - m) + rgb * m
        self.a[sl] = self.a[sl] * (1 - m[..., 0]) + m[..., 0]

    def add(self, box, alpha, rgb):
        sl = self._sl(box)
        self.l[sl] += np.clip(alpha, 0, None)[..., None] * rgb

    def finish(self, bloom=1.0, out=CELL):
        light = self.l + self.p * .35
        glow = gaussian_filter(light, (P(10), P(10), 0)) * .85 + gaussian_filter(light, (P(3), P(3), 0)) * .55
        prem = self.p + self.l + glow * bloom
        lum = prem.max(axis=2)
        alpha = np.clip(np.maximum(self.a, lum * 1.05), 0, 1)
        rgb = np.where(alpha[..., None] > 1e-4, prem / np.maximum(alpha[..., None], 1e-4), 0)
        rgb = np.clip(rgb, 0, 1)
        # Treat faint glow as transparency so the sheet sits cleanly on any arena.
        alpha = np.where(alpha < .012, 0, alpha)
        # Fade the outer 3% of the cell so wisps and bloom never end in a hard clip.
        edge = np.clip(np.minimum(np.arange(self.n), np.arange(self.n)[::-1]) / (self.n * .03), 0, 1)
        alpha = alpha * np.minimum.outer(edge, edge)
        img = np.dstack([rgb * alpha[..., None], alpha])
        f = self.n // out
        img = img.reshape(out, f, out, f, 4).mean(axis=(1, 3))
        a = img[..., 3:4]
        rgb = np.where(a > 1e-4, img[..., :3] / np.maximum(a, 1e-4), 0)
        return Image.fromarray((np.dstack([np.clip(rgb, 0, 1), a]) * 255 + .5).astype(np.uint8), "RGBA")


def _box(points, pad, n):
    xs = [x for x, _ in points]
    ys = [y for _, y in points]
    x0 = max(0, int(min(xs) - pad))
    y0 = max(0, int(min(ys) - pad))
    x1 = min(n, int(max(xs) + pad) + 1)
    y1 = min(n, int(max(ys) + pad) + 1)
    return x0, y0, x1, y1


def ribbon(c, pts, widths, alphas, colors, mode="over", soft=.7):
    """Tapered stroke with per-point width, alpha and colour, interpolated per pixel."""
    pts = [(float(x), float(y)) for x, y in pts]
    n = len(pts)
    if n < 2:
        return
    left, right = [], []
    for i, (x, y) in enumerate(pts):
        ax, ay = pts[max(0, i - 1)]
        bx, by = pts[min(n - 1, i + 1)]
        dx, dy = bx - ax, by - ay
        d = math.hypot(dx, dy) or 1
        nx, ny = -dy / d, dx / d
        w = max(0.0, widths[i]) * .5
        left.append((x + nx * w, y + ny * w))
        right.append((x - nx * w, y - ny * w))
    box = _box(left + right, P(4) + soft * 4, c.n)
    x0, y0, x1, y1 = box
    if x1 <= x0 or y1 <= y0:
        return
    mask = Image.new("L", (x1 - x0, y1 - y0), 0)
    tmap = Image.new("L", (x1 - x0, y1 - y0), 0)
    dm, dt = ImageDraw.Draw(mask), ImageDraw.Draw(tmap)
    for i in range(n - 1):
        quad = [(p[0] - x0, p[1] - y0) for p in (left[i], left[i + 1], right[i + 1], right[i])]
        dm.polygon(quad, fill=255)
        dt.polygon(quad, fill=int(round(255 * (i + .5) / (n - 1))))
    m = np.asarray(mask, np.float32) / 255
    t = grey_dilation(np.asarray(tmap, np.float32) / 255, size=5)
    if soft:
        m = gaussian_filter(m, soft * SS)
    idx = t * (n - 1)
    grid = np.arange(n)
    a = np.interp(idx, grid, np.asarray(alphas, np.float32)) * m
    cols = np.asarray(colors, np.float32)
    col = np.dstack([np.interp(idx, grid, cols[:, k]) for k in range(3)]).astype(np.float32)
    (c.over if mode == "over" else c.add)(box, a, col)


def layered(c, pts, width, alpha, body=CYAN, edge=DEEP, core=WHITE, profile=None, glow=.9):
    """The house brush: shadowed edge, coloured body, white-hot additive core. width is in canvas px."""
    n = len(pts)
    prof = profile if profile is not None else [max(0.0, math.sin(math.pi * (i / (n - 1)) ** .7)) for i in range(n)]
    al = [alpha * min(1, v * 1.4) for v in prof]
    ribbon(c, pts, [width * v * 1.3 for v in prof], [a * .55 for a in al], np.tile(edge, (n, 1)), soft=1.4)
    ribbon(c, pts, [width * v for v in prof], al, np.tile(body, (n, 1)), soft=.9)
    ribbon(c, pts, [width * v * .42 for v in prof], [a * glow for a in al], np.tile(core, (n, 1)), "add", soft=.6)


def comet_profile(n, head=.18):
    """Thin tail growing to a rounded head at the end of the stroke."""
    out = []
    for i in range(n):
        u = i / (n - 1)
        out.append((u ** 1.3) * max(0.0, 1 - max(0.0, (u - (1 - head)) / head) ** 2) ** .5)
    return out


def blob(c, cx, cy, rx, ry, alpha, rgb, mode="add", power=2.0):
    """Soft radial light or haze."""
    box = (max(0, int(cx - rx * 1.05)), max(0, int(cy - ry * 1.05)),
           min(c.n, int(cx + rx * 1.05) + 1), min(c.n, int(cy + ry * 1.05) + 1))
    x0, y0, x1, y1 = box
    if x1 <= x0 or y1 <= y0:
        return
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    d = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
    a = np.clip(1 - d, 0, 1) ** power * alpha
    (c.over if mode == "over" else c.add)(box, a, rgb)


def fbm(h, w, seed, octaves=4, base=6):
    rng = np.random.default_rng(seed)
    out = np.zeros((h, w), np.float32)
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        k = base * 2 ** o
        g = rng.random((k + 3, k + 3)).astype(np.float32)
        up = zoom(g, ((h + 8) / k, (w + 8) / k), order=3)[:h, :w]
        out += up * amp
        tot += amp
        amp *= .5
    out /= tot
    return (out - out.min()) / (np.ptp(out) + 1e-6)


def ellipse_pts(cx, cy, rx, ry, a0, a1, steps=40, climb=0.0):
    pts = []
    for i in range(steps):
        a = math.radians(a0 + (a1 - a0) * i / (steps - 1))
        pts.append((cx + rx * math.cos(a), cy + ry * math.sin(a) - climb * i / (steps - 1)))
    return pts


def front_weight(a_deg):
    """1 at the front of a ground-plane ellipse (screen-down), dim behind."""
    return .28 + .72 * (math.sin(math.radians(a_deg)) * .5 + .5)


# --- tornado ------------------------------------------------------------------------------

def tornado(c, phase, grow=1.0, unravel=0.0, fade=1.0):
    cx = P(256)
    top = P(256 - 200 * grow)
    tip = P(256 + 214 * grow)
    rtop = P(128 * (.6 + .4 * grow))

    def radius(u):
        return rtop * ((1 - u) ** 1.05) * (1 + unravel * .3) + P(9)

    def centre(u):
        return cx + P(16) * math.sin(u * 3.2 + phase * TAU) * (.35 + u * .65)

    omega = phase * math.pi            # half-turn per loop: the band pattern repeats every 180 degrees
    bands = 30

    # Back bands, dim, behind the body.
    for k in range(bands):
        u = (k + .5) / bands
        r, y, x = radius(u), top + (tip - top) * u, centre(u)
        a0 = (k * 67 + math.degrees(omega)) % 180 + 180
        pts = ellipse_pts(x, y, r, r * .27, a0, a0 + 120, 26, climb=P(6))
        layered(c, pts, P(6 - 3 * u), .35 * fade, body=TEAL, edge=NIGHT, core=CYAN, glow=.35)

    # Volumetric body: dense in the middle where it must hide the monster.
    x0, x1 = max(0, int(cx - rtop * 1.8)), min(c.n, int(cx + rtop * 1.8))
    y0, y1 = max(0, int(top - P(30))), min(c.n, int(tip + P(8)))
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    u = np.clip((yy - top) / (tip - top), 0, 1)
    rr = rtop * (1 - u) ** 1.05 * (1 + unravel * .3) + P(9)
    cc = cx + P(16) * np.sin(u * 3.2 + phase * TAU) * (.35 + u * .65)
    dx = (xx - cc) / rr
    theta = np.arcsin(np.clip(dx, -1, 1))
    swirl = (np.sin(2 * (theta + omega) + u * 14) * .5 + np.sin(4 * (theta + omega) - u * 23) * .3 +
             np.sin(6 * (theta + omega) + u * 31) * .2) * .5 + .5
    bandlines = np.clip(np.sin(2 * (theta + omega) + u * 26), 0, 1) ** 10
    edge = np.clip(1 - np.abs(dx) ** 3.2, 0, 1)
    ends = np.clip((yy - top) / P(26), 0, 1) * np.clip((tip - yy) / P(40), 0, 1)
    density = edge ** .55 * ends * (.86 + .14 * swirl) * fade * (1 - unravel * .62)
    shade = np.clip(.35 + .45 * swirl + .35 * np.abs(dx) ** 2 - .25 * u, 0, 1)
    col = DEEP + (TEAL - DEEP) * shade[..., None]
    col = col + (CYAN - col) * np.clip((np.abs(dx) - .62) * 1.8, 0, 1)[..., None]
    col = col + (ICE - col) * (np.clip(.18 - u, 0, .18) / .18 * .5)[..., None]
    box = (x0, y0, x1, y1)
    c.over(box, density * .5, col)
    c.add(box, bandlines * edge * ends * .55 * fade, CYAN)
    c.add(box, np.clip((np.abs(dx) - .78) * 2.6, 0, 1) * edge * ends * .55 * fade, ICE)

    # Front bands: bright ribbons, comet-headed in the spin direction.
    for k in range(bands + 6):
        u = (k + .3) / (bands + 6)
        r, y, x = radius(u), top + (tip - top) * u, centre(u)
        a0 = (k * 53 + math.degrees(omega)) % 180
        span = 95 + (k * 37 % 50)
        n = 28
        pts, al = [], []
        for i in range(n):
            a = a0 + span * i / (n - 1)
            rad = r * (1 + unravel * (i / (n - 1)) * .4)
            pts.append((x + rad * math.cos(math.radians(a)), y + rad * .27 * math.sin(math.radians(a)) - P(7) * i / (n - 1)))
            al.append(front_weight(a))
        prof = comet_profile(n, .22)
        w = P(12 - 7 * u) * (1 - unravel * .35)
        aa = [fade * .95 * a * min(1, v * 1.6) for a, v in zip(al, prof)]
        ribbon(c, pts, [w * v * 1.3 for v in prof], [v * .5 for v in aa], np.tile(DEEP, (n, 1)), soft=1.3)
        ribbon(c, pts, [w * v for v in prof], aa, np.vstack([mix(TEAL, CYAN, i / (n - 1)) for i in range(n)]), soft=.8)
        ribbon(c, pts, [w * v * .4 for v in prof], [v * .95 for v in aa], np.tile(WHITE, (n, 1)), "add", soft=.5)

    # Frayed lip at the top: wisps fling outward tangentially.
    for k in range(9):
        a0 = (k * 40 + math.degrees(omega) * 2) % 360
        r0 = radius(0) * .95
        n = 18
        pts = []
        for i in range(n):
            t = i / (n - 1)
            a = math.radians(a0 + 70 * t)
            rad = r0 * (1 + .3 * t + unravel * .15 * t)
            pts.append((centre(0) + rad * math.cos(a), top + rad * .27 * math.sin(a) - P(26) * t * t))
        layered(c, pts, P(9), .8 * fade * front_weight(a0 + 35), body=CYAN, edge=DEEP,
                core=ICE, profile=comet_profile(n, .3)[::-1])
    blob(c, centre(0), top, radius(0) * 1.05, radius(0) * .3, .38 * fade, ICE)

    # Orbiting debris: slate flecks with lit edges.
    rng = np.random.default_rng(11)
    for d in range(24):
        uu = rng.uniform(.06, .9)
        a = (rng.uniform(0, 180) + math.degrees(omega)) % 180 + int(rng.integers(0, 2)) * 180
        r = radius(uu) * rng.uniform(1.05, 1.4) * (1 + unravel * .35)
        y = top + (tip - top) * uu
        pts = ellipse_pts(centre(uu), y, r, r * .27, a, a + rng.uniform(10, 22), 6)
        fw = front_weight(a)
        shape = [0, .8, 1, 1, .7, 0]
        ribbon(c, pts, [P(5) * s for s in shape], [fade * fw] * 6, np.tile(SLATE * .7, (6, 1)), soft=.5)
        ribbon(c, pts, [P(2) * s for s in shape], [fade * fw * .9] * 6, np.tile(ICE, (6, 1)), "add", soft=.4)

    # Ground skirt where the tip touches down.
    blob(c, centre(1), tip, P(60) * grow, P(16) * grow, .5 * fade, CYAN)
    for k in range(5):
        a0 = (k * 72 + math.degrees(omega) * 2) % 360
        pts = ellipse_pts(centre(1), tip - P(2), P(48 + 10 * k) * grow, P(12 + 2 * k) * grow, a0, a0 + 100, 18)
        layered(c, pts, P(3), .55 * fade * front_weight(a0 + 50), body=CYAN, edge=DEEP, core=ICE,
                profile=comet_profile(18, .25))


# --- frames -------------------------------------------------------------------------------

def gather(i):
    c = Canvas()
    k = i / 3
    cx, cy = P(256), P(318)
    # Inward-spiralling crescents on the ground plane.
    for arm in range(10):
        a0 = arm * 36 + k * 140
        r0, r1 = P(225 - 70 * k), P(70 - 30 * k)
        n = 30
        pts = []
        for j in range(n):
            t = j / (n - 1)
            a = math.radians(a0 + 150 * t)
            r = r0 + (r1 - r0) * (t ** .8)
            pts.append((cx + r * math.cos(a), cy + r * .3 * math.sin(a) - P(30) * k * t))
        layered(c, pts, P(4 + 6 * k), (.55 + .45 * k) * front_weight(a0 + 120),
                body=CYAN, edge=DEEP, core=ICE, profile=comet_profile(n, .2))
    blob(c, cx, cy, P(150 - 40 * k), P(40 - 8 * k), .25 + .25 * k, TEAL, "over", 1.5)
    blob(c, cx, cy, P(90 - 30 * k), P(24 - 6 * k), .35 + .4 * k, ICE)
    if i >= 2:
        # The lift: a rising whirl column and long speed streaks.
        lift = (i - 1) / 2
        for s in range(7):
            x = cx + P(-70 + 23 * s) + P(6) * math.sin(s * 2.1)
            ybot = cy - P(10)
            ytop = ybot - P(120 + 140 * lift) * (.75 + .25 * math.sin(s * 1.7) ** 2)
            pts = [(x + P(5) * math.sin(t * 5 + s), ybot + (ytop - ybot) * t) for t in np.linspace(0, 1, 16)]
            layered(c, pts, P(3.2), .85 * lift, body=CYAN, edge=TEAL, core=WHITE, profile=comet_profile(16, .15))
        for ring in range(3):
            y = cy - P(40 + 60 * ring) * lift
            r = P(70 - 14 * ring)
            a0 = ring * 70 + k * 200
            pts = ellipse_pts(cx, y, r, r * .3, a0, a0 + 230, 30)
            layered(c, pts, P(5), .75 * lift, body=MINT, edge=TEAL, core=WHITE, profile=comet_profile(30, .2))
    rng = np.random.default_rng(3 + i)
    for _ in range(14):
        a = rng.uniform(0, TAU)
        r = P(rng.uniform(40, 220 - 60 * k))
        blob(c, cx + r * math.cos(a), cy + r * .3 * math.sin(a) - P(rng.uniform(0, 60)) * k, P(3.2), P(3.2), .9, ICE)
    return c


def funnel_frame(phase, grow=1.0, unravel=0.0, fade=1.0):
    c = Canvas()
    tornado(c, phase, grow, unravel, fade)
    if unravel:
        # The monster bursts out: a bright core flash and wisps peeling outward.
        blob(c, P(256), P(250), P(120), P(150), .55, ICE)
        for k in range(12):
            a0 = k * 30
            pts = []
            for j in range(22):
                t = j / 21
                a = math.radians(a0 + 80 * t)
                r = P(40 + 110 * t)
                pts.append((P(256) + r * math.cos(a), P(250) + r * .55 * math.sin(a)))
            layered(c, pts, P(7), .85, body=CYAN, edge=DEEP, core=WHITE, profile=comet_profile(22, .25))
    return c


HEAD = (358, 320)          # fang tip in cell pixels; the prefab offsets the track by it
DIVE = math.radians(32)    # down-right in the cell; the prefab rotates the track to the real path


def dive(i):
    c = Canvas()
    hx, hy = P(HEAD[0]), P(HEAD[1])
    dx, dy = math.cos(DIVE), math.sin(DIVE)
    nx, ny = -dy, dx
    L = P(400 if i == 12 else 330)

    def at(t, side=0.0):          # t=0 head, t=1 tail end; side across the stream
        return hx - dx * L * t + nx * side, hy - dy * L * t + ny * side

    # Slipstream cone: soft volume widening behind the head.
    pts = [at(t, P(8) + P(78) * t ** .8) for t in np.linspace(0, 1, 20)] + \
          [at(t, -(P(8) + P(78) * t ** .8)) for t in np.linspace(1, 0, 20)]
    box = _box(pts, P(12), c.n)
    m = Image.new("L", (box[2] - box[0], box[3] - box[1]), 0)
    ImageDraw.Draw(m).polygon([(x - box[0], y - box[1]) for x, y in pts], fill=255)
    m = gaussian_filter(np.asarray(m, np.float32) / 255, P(6))
    yy, xx = np.mgrid[box[1]:box[3], box[0]:box[2]].astype(np.float32)
    along = np.clip(((hx - xx) * dx + (hy - yy) * dy) / L, 0, 1)
    across = ((xx - hx) * nx + (yy - hy) * ny) / (P(8) + P(78) * along ** .8)
    streak = gaussian_filter(fbm(box[3] - box[1], box[2] - box[0], 40 + i, 3, 5), P(2))
    dens = m * (1 - along) ** 1.4 * (.6 + .4 * streak)
    col = DEEP + (CYAN - DEEP) * np.clip(1 - along * 1.2 + (1 - np.abs(across)) * .3, 0, 1)[..., None]
    c.over(box, dens * .85, col)
    c.add(box, dens * np.clip(1 - np.abs(across), 0, 1) ** 2 * .6, ICE)

    # Drilling spiral ribbons wrapping the slipstream.
    for strand in range(3):
        n = 60
        pts, al = [], []
        for j in range(n):
            t = j / (n - 1)
            ph = TAU * (1.5 * t) + strand * TAU / 3 + i * .9
            w = P(10) + P(64) * t ** .8
            pts.append(at(t, w * math.sin(ph)))
            al.append((.3 + .7 * (math.cos(ph) * .5 + .5)) * (1 - t) ** .7)
        prof = [min(1, (1 - j / (n - 1)) * 1.4) * min(1, j / 4 + .2) for j in range(n)]
        ribbon(c, pts, [P(6) * v for v in prof], [a * .45 for a in al], np.tile(DEEP, (n, 1)), soft=1.2)
        ribbon(c, pts, [P(4) * v for v in prof], al, np.vstack([mix(ICE, CYAN, j / (n - 1)) for j in range(n)]), soft=.7)
        ribbon(c, pts, [P(1.6) * v for v in prof], al, np.tile(WHITE, (n, 1)), "add", soft=.5)

    # Speed lines and a faint Mach cone.
    rng = np.random.default_rng(70 + i)
    for _ in range(16):
        side = P(rng.uniform(-120, 120))
        t0 = rng.uniform(.05, .5)
        t1 = t0 + rng.uniform(.25, .6)
        pts = [at(t, side * (.4 + .6 * t)) for t in np.linspace(t0, t1, 10)]
        layered(c, pts, P(2.2), .55, body=ICE, edge=TEAL, core=WHITE, profile=comet_profile(10, .1)[::-1])
    for s in (-1, 1):
        pts = [at(t, s * (P(4) + P(150) * t)) for t in np.linspace(0, .75, 18)]
        layered(c, pts, P(2.5), .5, body=ICE, edge=TEAL, core=WHITE, profile=list(np.linspace(1, 0, 18)))

    # The fang: twin talon crescents and a hot core at the head.
    for s in (-1, 1):
        n = 22
        pts = []
        for j in range(n):
            t = j / (n - 1)
            back = P(160) * (1 - t)
            curl = s * (P(36) * math.sin(math.pi * t * .9) + P(5))
            pts.append((hx - dx * back + nx * curl + dx * P(10) * t, hy - dy * back + ny * curl + dy * P(10) * t))
        layered(c, pts, P(24), 1.0, body=CYAN, edge=DEEP, core=WHITE, profile=comet_profile(n, .06), glow=.55)
    # A narrow fang point leads the talons.
    tip = [(hx - dx * P(60) * (1 - t) + dx * P(26) * t, hy - dy * P(60) * (1 - t) + dy * P(26) * t) for t in np.linspace(0, 1, 14)]
    layered(c, tip, P(30), 1.0, body=ICE, edge=DEEP, core=WHITE, glow=.5, profile=[math.sin(math.pi * min(.999, .15 + .85 * t)) ** .5 * (1 - t) ** .4 for t in np.linspace(0, 1, 14)])
    blob(c, hx, hy, P(22), P(22), .4, WHITE)
    blob(c, hx, hy, P(100), P(70), .25, CYAN)
    return c


BOOM = (256, 266)


def boom(i):
    c = Canvas()
    cx, cy = P(BOOM[0]), P(BOOM[1])
    k = (i - 13) / 2
    fade = 1 - k * .55
    # Dust shockwave hugging the ground.
    blob(c, cx, cy + P(30), P(150 + 80 * k), P(46 + 26 * k), .55 * fade, SLATE * .8, "over", 1.2)
    for ring, (r0, grow, w) in enumerate(((60, 150, 13), (40, 110, 8), (90, 135, 5))):
        R = P(r0 + grow * k)
        rf = fade * (1 - ring * .2)
        pts = ellipse_pts(cx, cy + P(16), R, R * .4, 0, 360, 72)
        n = len(pts)
        prof = [.75 + .25 * math.sin(math.radians(360 * j / (n - 1)) * 3 + ring) for j in range(n)]
        layered(c, pts, P(w) * (1.15 - k * .4), rf, body=CYAN if k == 0 else ICE, edge=DEEP, core=WHITE, profile=prof, glow=.45 + .45 * k)
    # Upright pressure dome for the boom itself.
    dome = P(70 + 120 * k)
    pts = ellipse_pts(cx, cy, dome, dome * .82, 180, 360, 48)
    layered(c, pts, P(9) * (1 - k * .5), .55 * fade, body=CYAN, edge=TEAL, core=WHITE,
            profile=[max(0.0, math.sin(math.pi * j / 47)) ** .6 for j in range(48)])
    # Radial wind crescents curling outward.
    for s in range(14):
        a0 = s * 360 / 14 + 8 * math.sin(s * 3)
        pts = []
        for j in range(20):
            t = j / 19
            a = math.radians(a0 + 28 * t)
            r = P(45 + 50 * k) + P(90 + 55 * k) * t
            pts.append((cx + r * math.cos(a), cy + r * .62 * math.sin(a)))
        layered(c, pts, P(9) * (1 - k * .45), .95 * fade, body=CYAN, edge=DEEP, core=WHITE,
                profile=comet_profile(20, .2)[::-1])
    # Spikes and the white-hot flash.
    for s in range(10):
        a = math.radians(s * 36 + 10)
        r0, r1 = P(30 + 40 * k), P(110 + 90 * k) * (.75 + .25 * math.sin(s * 2.3) ** 2)
        pts = [(cx + math.cos(a) * (r0 + (r1 - r0) * t), cy + math.sin(a) * (r0 + (r1 - r0) * t) * .7)
               for t in np.linspace(0, 1, 12)]
        layered(c, pts, P(5) * (1 - k * .6), .9 * fade, body=ICE, edge=TEAL, core=WHITE,
                profile=[(1 - t) ** .8 for t in np.linspace(0, 1, 12)])
    blob(c, cx, cy, P(60 * (1 - k * .5)), P(48 * (1 - k * .5)), .55 * (1 - k * .8), WHITE)
    blob(c, cx, cy, P(200), P(140), .3 * fade, CYAN)
    rng = np.random.default_rng(99 + i)
    for _ in range(26):
        a = rng.uniform(0, TAU)
        r = P(rng.uniform(80, 200) * (.6 + k))
        blob(c, cx + r * math.cos(a), cy + r * .6 * math.sin(a), P(3), P(3), .9 * fade, ICE)
    return c


def dissipate():
    """Last frame, like every reference sheet: the boom breaks into drifting, fading wind."""
    c = Canvas()
    cx, cy = P(BOOM[0]), P(BOOM[1])
    rng = np.random.default_rng(151)
    for s in range(16):
        a0 = s * 360 / 16 + rng.uniform(-9, 9)
        r0 = P(rng.uniform(120, 190))
        n = 14
        pts = []
        for j in range(n):
            t = j / (n - 1)
            a = math.radians(a0 + 24 * t)
            r = r0 + P(46) * t
            pts.append((cx + r * math.cos(a), cy + r * .6 * math.sin(a) - P(18) * t))
        layered(c, pts, P(rng.uniform(4, 7)), rng.uniform(.35, .6), body=CYAN, edge=DEEP, core=ICE,
                profile=comet_profile(n, .25)[::-1], glow=.6)
    for s in range(5):
        a0 = rng.uniform(0, 360)
        pts = ellipse_pts(cx, cy + P(16), P(205), P(82), a0, a0 + rng.uniform(25, 45), 14)
        layered(c, pts, P(3), .3, body=ICE, edge=TEAL, core=WHITE, glow=.5)
    for _ in range(30):
        a = rng.uniform(0, TAU)
        r = P(rng.uniform(70, 215))
        blob(c, cx + r * math.cos(a), cy + r * .6 * math.sin(a) - P(rng.uniform(0, 30)), P(2.6), P(2.6), .6, ICE)
    return c


def build_canvases():
    frames = [gather(i) for i in range(4)]
    frames.append(funnel_frame(-.25, grow=.55, fade=.85))
    frames.append(funnel_frame(-.125, grow=.8, fade=.95))
    for ph in (0, .25, .5, .75):            # 4-frame seamless half-turn loop
        frames.append(funnel_frame(ph))
    frames.append(funnel_frame(.9, grow=.86, unravel=1.0, fade=.8))
    frames.append(dive(11))
    frames.append(dive(12))
    frames.append(boom(13))
    frames.append(boom(15))                  # the expanded boom
    frames.append(dissipate())
    return frames


# --- rune icons ---------------------------------------------------------------------------

def make_icon(frames, size=512):
    s = size * 2
    yy, xx = np.mgrid[0:s, 0:s].astype(np.float32)
    c = s / 2
    r = np.hypot(xx - c, yy - c) / (s / 2)
    ang = np.arctan2(yy - c, xx - c)
    img = np.zeros((s, s, 4), np.float32)
    # Bevelled gold ring lit from the upper left.
    ring = (r > .865) & (r < .95)
    t = np.clip((r - .865) / .085, 0, 1)
    bevel = np.clip(np.sin(t * math.pi), 0, 1) ** .6
    light = .55 + .45 * np.cos(ang + 2.4)
    gold = np.dstack([.55 + .45 * bevel * light, .38 + .42 * bevel * light, .12 + .28 * bevel * light])
    img[ring, :3] = gold[ring]
    img[ring, 3] = 1
    edge = ((r >= .85) & (r <= .865)) | ((r >= .95) & (r <= .962))
    img[edge] = [.35, .22, .06, 1]
    # Disc: deep night sky with drifting wind haze.
    disc = r < .85
    haze = fbm(s, s, 5, 4, 4)
    base = NIGHT + (DEEP - NIGHT) * np.clip(1 - r * .9, 0, 1)[..., None] + (TEAL * .35) * (haze ** 2)[..., None]
    img[disc, :3] = base[disc]
    img[disc, 3] = 1
    # Scene: the tornado behind, the fanged dive slashing across, a sonic burst at the strike.
    comp = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    comp.alpha_composite(frames[7].resize((380, 380), Image.LANCZOS), (-30, 10))
    comp.alpha_composite(frames[13].resize((300, 300), Image.LANCZOS), (215, 240))
    # The fang streaks out of the funnel and its head lands on the boom.
    comp.alpha_composite(frames[12].resize((420, 420), Image.LANCZOS), (70, 112))
    comp = comp.resize((int(s * .9), int(s * .9)), Image.LANCZOS)
    art = np.zeros((s, s, 4), np.float32)
    o = int(s * .05)
    art[o:o + comp.size[1], o:o + comp.size[0]] = np.asarray(comp, np.float32) / 255
    a = art[..., 3:4] * disc[..., None]
    img[..., :3] = img[..., :3] * (1 - a) + art[..., :3] * a
    # Inner rim shadow for depth.
    rim = np.clip((r - .74) / .11, 0, 1) * disc
    img[..., :3] *= (1 - rim * .45)[..., None]
    out = Image.fromarray((np.clip(img, 0, 1) * 255 + .5).astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(out)
    for ax, ay, horiz in ((c, s * .03, False), (c, s * .97, False), (s * .03, c, True), (s * .97, c, True)):
        L, W = s * .055, s * .032
        pts = [(ax - L, ay), (ax, ay - W), (ax + L, ay), (ax, ay + W)] if horiz else \
              [(ax, ay - L), (ax + W, ay), (ax, ay + L), (ax - W, ay)]
        d.polygon(pts, fill=(250, 214, 120, 255), outline=(110, 72, 20, 255))
        hi = [(ax + (x - ax) * .45 - W * .25, ay + (y - ay) * .45 - W * .25) for x, y in pts]
        d.polygon(hi, fill=(255, 246, 205, 255))
    return out.resize((size, size), Image.LANCZOS)


def main():
    for path in (ATLAS, ICON, ICON_SMALL):
        os.makedirs(os.path.dirname(path), exist_ok=True)
    frames = [f.finish() for f in build_canvases()]
    sheet = Image.new("RGBA", (CELL * 4, CELL * 4), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        sheet.paste(f, ((i % 4) * CELL, (i // 4) * CELL))
    sheet.save(ATLAS, optimize=True)
    icon = make_icon(frames, 512)
    icon.save(ICON, optimize=True)
    icon.resize((256, 256), Image.LANCZOS).save(ICON_SMALL, optimize=True)
    print("wrote", ATLAS, ICON, ICON_SMALL)


if __name__ == "__main__":
    sys.exit(main())
