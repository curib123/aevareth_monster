"""Draw the original source sprites for the regular skill additions.

Run from the repository root. Pass production IDs to render a subset, or omit
them to draw the full set. The existing pipeline-skill.py prepares Unity art.
"""
import argparse
import json
import math
from dataclasses import dataclass
from pathlib import Path

from PIL import Image, ImageColor, ImageDraw


SOURCES = Path(__file__).resolve().parent / "sources"
CELL = 320
SUPERSAMPLE = 2
GOLD = (222, 181, 113)


@dataclass(frozen=True)
class Design:
    motif: str
    composition: str
    rhythm: str
    palette: tuple
    shapes: tuple


def design(motif, composition, rhythm, colors, *shapes):
    return Design(motif, composition, rhythm, tuple(ImageColor.getrgb(c) for c in colors.split()), shapes)


# Each silhouette is drawn with its own faces and strokes in a 100-point square.
# A leading integer is the width of an open stroke. Bare coordinate pairs are facets.
DESIGNS = {
    "dragonic-scale-temper": design("Interlocked jade scale tongs", "side", "brace", "#173448 #72b7a3 #e9e891",
        "9,54 25,21 52,16 48,36 30,39 18,64", "91,46 75,79 48,84 52,64 70,61 82,36",
        "27,50 38,35 56,39 65,55 54,69 37,65", "55,28 71,17 85,30 82,47 64,43",
        "15,68 34,65 45,78 27,88", "3 34,53 46,46 55,52 46,62"),
    "mythic-storyweave": design("Folded pages opening into a thread constellation", "crown", "unfurl", "#52385d #a786d0 #ffe0a7",
        "16,65 20,33 45,40 53,61 42,73", "54,60 59,39 81,29 89,62 68,68",
        "3 22,44 37,48 43,55", "3 66,46 77,39 82,41", "5 14,71 39,80 54,67 65,74 91,67",
        "4 34,27 40,17 52,15 64,26 72,20", "53,19 57,26 53,35 49,26"),
    "wood-acorn-knock": design("A copper acorn with a split oak cap", "side", "dart", "#4c2d22 #b27d4e #f2d58d",
        "13,48 27,32 49,31 55,65 46,82 25,75", "43,31 55,18 72,19 77,34 91,37 86,53 72,62 55,65",
        "3 55,29 65,38 77,34", "3 57,47 70,54 83,45", "4 75,20 85,12 92,17",
        "3 26,50 33,60 33,70"),
    "wood-bough-lever": design("An angular lever branch with splintered heel", "hook", "sweep", "#50342d #a58958 #f4d08a",
        "9,77 17,49 46,46 69,22 90,27 81,43 57,53 31,73 20,88",
        "36,51 33,34 45,18 57,20 48,44", "3 21,60 37,61 60,41 80,34",
        "3 21,76 29,66 34,72", "54,42 63,23 70,20 66,39", "80,43 94,40 91,47"),
    "wood-sapwood-mend": design("Sap beads returning into a budding spiral", "crown", "unfurl", "#384c32 #88a95e #f0e6a9",
        "5 14,61 23,44 41,33 65,32 83,43 84,62 72,72 53,74 42,65 50,54 64,51",
        "57,16 71,13 78,23 57,31", "25,29 25,16 42,25 43,37", "68,48 75,41 82,46 74,56",
        "36,71 42,62 47,70 44,79 38,81", "3 15,75 26,76 34,72"),
    "wood-woven-bark": design("A leaning wicker lattice with alternating broad slats", "frame", "brace", "#4f3427 #ad7a57 #e3c08a",
        "12,34 24,29 62,81 50,87", "30,24 43,20 82,73 69,79", "51,17 64,14 91,53 81,63",
        "9,54 15,43 69,20 74,29", "17,73 20,61 81,39 85,48", "28,85 31,75 89,54 92,65",
        "3 25,62 40,57 47,54", "3 57,77 62,69 67,69"),
    "wood-briar-tangle": design("Opposed hooked briars cinching an asymmetric knot", "hook", "cinch", "#392c36 #a47182 #e9b790",
        "8 8,69 23,50 44,41 67,44 75,56 69,70 53,73 41,62 47,47 66,29 85,27",
        "7 14,34 34,25 45,35 49,56 66,77 88,73",
        "20,53 10,43 30,47", "57,43 53,29 72,40", "70,65 87,60 74,75", "32,32 32,17 41,27"),
    "metal-rivet-cast": design("A brass rivet with cap, collar and keyed shaft", "side", "dart", "#3e3b42 #a59a78 #fff0b6",
        "15,32 34,21 53,31 57,54 40,72 19,64", "41,42 70,31 84,38 88,62 58,70 48,55",
        "73,34 86,33 95,42 95,54 86,64 77,59", "4 24,36 34,30 43,36", "3 62,39 71,50 71,59"),
    "metal-seam-wedge": design("A wedge opening a heat-stained seam", "hook", "sweep", "#474052 #9b83a7 #f9cf83",
        "8,39 46,27 61,45 30,62 13,52", "26,68 58,54 69,67 88,67 80,82 45,86",
        "29,51 87,18 93,35 83,49 66,56", "4 46,51 64,44 82,31",
        "3 45,65 51,72 68,73", "80,54 95,51 89,61"),
    "metal-anneal-crack": design("A snapped hot metal plate and a blunt fracture line", "side", "cinch", "#542f36 #bd6559 #ffe093",
        "9,33 40,22 49,29 42,44 49,52 33,77 12,66", "51,25 86,33 93,56 77,78 45,81 59,57 50,47",
        "5 48,23 43,35 56,46 47,56 54,61 47,73", "3 66,35 80,39 83,48",
        "20,71 24,82 18,87"),
    "metal-plate-latch": design("Two cold shoulder plates linked by a gold latch", "frame", "brace", "#2d4258 #7595aa #ebd39c",
        "13,28 32,17 51,22 47,50 34,73 15,70 8,53", "87,28 68,17 49,22 53,50 66,73 85,70 92,53",
        "29,41 70,41 76,54 68,67 33,67 24,53", "5 39,50 61,50",
        "33,73 66,73 60,85 42,88", "3 19,35 30,28 39,28"),
    "metal-tempered-focus": design("Aged anvil cheek enclosing a red temper bead", "crown", "unfurl", "#4a333c #a8665e #ffdf8d",
        "8,43 26,47 43,38 68,36 91,28 87,42 74,58 55,62 45,77 27,77 33,61 17,57",
        "40,21 56,11 70,20 64,34 47,36", "4 21,52 38,55 49,49 75,47",
        "6 19,82 37,88 59,85 76,75", "62,57 74,52 76,59 64,69"),
    "glass-sliver-step": design("A long diagonal sliver between two stepped echoes", "hook", "sweep", "#293447 #80c3b7 #eefbd0",
        "12,71 39,37 57,21 65,29 51,58 32,82", "34,68 78,25 91,18 87,44 65,64 53,71",
        "49,76 74,61 83,62 74,78 55,87", "3 36,66 51,42 59,34", "3 67,59 79,46 85,33"),
    "glass-hairline-trace": design("A traveling fracture with a doubled contour", "side", "cinch", "#363047 #a6a5cd #f5dfcf",
        "12,57 37,39 70,32 92,36 74,45 58,53 44,64 39,76 18,79", "4 11,62 35,51 49,54 58,49 75,42 92,38",
        "4 40,52 43,40 51,33", "4 61,48 64,62 72,72", "28,33 36,24 45,30 36,37"),
    "glass-mirror-petals": design("Three folded petals with uneven reflective planes", "crown", "unfurl", "#343754 #939bc8 #f7d9ed",
        "15,19 33,26 49,48 45,69 25,61 15,44", "50,12 65,26 65,53 49,67 39,54 42,30",
        "85,22 91,47 76,66 57,69 53,55 64,38", "35,71 50,69 65,76 57,86 44,88",
        "3 26,34 39,51 40,59", "4 49,25 52,45 49,56", "3 79,37 66,52 63,60"),
    "glass-clear-facet": design("An open diamond with a suspended transparent corner", "frame", "brace", "#315160 #83c1cd #fbf7cb",
        "13,46 45,15 64,22 50,28 27,48 46,71 64,78 50,89", "62,22 87,42 88,55 65,78 57,69 75,50 57,33",
        "38,49 49,37 64,44 63,58 52,66", "3 27,42 21,48 36,68", "3 68,31 77,42 88,46"),
    "crystal-lattice-spear": design("A sharp crystal spear with a broken matrix", "side", "dart", "#3b2e64 #ac8ce3 #ffdefa",
        "8,51 26,35 55,37 88,18 92,33 75,57 58,74 26,67",
        "23,32 32,24 47,38 43,52 31,55", "50,65 61,53 73,57 62,76",
        "4 25,59 43,54 58,44 75,38", "3 31,33 36,44 43,50"),
    "crystal-cleavage-step": design("Pyramidal crystal splitting on a diagonal cleft", "hook", "sweep", "#38436c #7cb1d8 #f8bcdf",
        "11,65 38,21 56,25 43,47 48,56 35,79 16,82", "57,28 80,28 91,51 85,70 47,86 55,66 50,58",
        "5 22,62 38,56 46,56 52,62 73,55 87,44", "68,71 80,66 92,70 74,81"),
    "crystal-facet-alignment": design("An angled crown of four point-cut crystals", "crown", "unfurl", "#47356a #ae83cb #f8de9c",
        "10,55 12,29 27,36 38,55 32,74", "33,42 42,16 55,19 64,45 51,67",
        "62,47 72,26 85,30 92,49 79,72", "41,64 54,59 66,72 57,87 45,88", "3 27,48 50,54 77,47"),
    "crystal-geode-shell": design("Broken amethyst shell segments around an open geode", "frame", "brace", "#553462 #b087b5 #f8cfb9",
        "10,59 15,35 29,23 37,30 25,45 26,63 37,69 30,82 15,73",
        "37,22 54,14 72,23 74,35 57,28 46,39",
        "76,31 88,40 93,62 80,79 63,83 61,69 75,62 80,50 71,43",
        "33,82 45,75 57,80 58,88 45,92", "4 23,44 31,53 27,62"),
    "crystal-fracture-mark": design("An off-center split hex seal with a falling point", "hook", "cinch", "#492c5e #bb75ba #f7c5d9",
        "12,46 26,23 50,14 66,23 58,31 48,27 37,32 24,47 30,63 23,76",
        "69,25 86,42 88,60 74,81 54,87 40,80 48,69 58,73 70,64 75,52 62,37",
        "5 55,25 44,42 55,54 41,68 49,76", "48,82 58,82 56,94"),
    "tech-pulse-jammer": design("An interrupted antenna and three offset signal bars", "hook", "dart", "#334d61 #68c0c8 #e3ffc3",
        "16,66 39,57 41,38 32,31 41,19 54,27 54,48 61,62 84,70 82,83 18,82",
        "7 10,48 19,34 29,30", "7 73,25 86,32 92,44", "6 71,39 79,44 81,51",
        "6 59,18 54,37 66,36 59,51", "3 29,72 41,70 53,72 68,70"),
    "tech-servo-feint": design("A hooked servo arm hinged in three sections", "hook", "sweep", "#413c59 #a891c1 #f7ca91",
        "9,67 25,47 41,55 41,75 25,87 14,81", "29,49 61,27 72,36 66,47 43,64",
        "65,28 75,15 90,21 94,33 90,45 80,39 83,30 76,27 70,38",
        "3 40,51 52,44 66,36", "5 17,67 24,59 32,65 30,76 23,78 17,67"),
    "tech-offset-scan": design("Offset scanner brackets reading a diagonal reticle", "hook", "cinch", "#313b58 #66b3da #fbd198",
        "6 13,50 16,26 40,20 51,21", "6 89,53 85,74 60,84 45,83",
        "4 27,66 41,51 65,43 76,27", "24,74 31,56 42,57 38,65",
        "61,43 69,25 85,23 81,33", "7 44,71 33,65 35,51 52,39 63,44 65,59 53,67",
        "51,50 60,47 58,57 51,61 45,56"),
    "tech-partition-field": design("Three projected plates locking around a vacant slot", "frame", "brace", "#35485c #73bac9 #e4f3bf",
        "11,33 31,19 41,25 34,68 17,76 7,67", "62,23 79,22 91,34 88,68 71,79 58,66",
        "29,74 39,63 62,63 73,75 62,86 41,86", "3 22,34 20,56 16,62",
        "3 76,34 83,37 81,54", "5 40,29 58,29", "4 42,77 58,77"),
    "tech-clock-sync": design("Uneven timing wheel with a winding escapement", "crown", "unfurl", "#344459 #75aaa2 #f2d991",
        "12,46 19,29 33,22 39,32 29,40 27,55 37,66 49,66 54,80 34,81 19,69",
        "55,16 77,22 87,34 86,58 72,71 61,65 74,53 72,38 56,32",
        "6 49,28 47,43 54,49 68,47", "35,47 41,42 51,46 54,55 45,63 36,58",
        "5 13,48 22,49", "5 77,41 88,36", "6 47,73 52,86"),
}

LAYOUTS = {
    "frame": ((.24, .57, -.28, .43), (.76, .58, .28, .43), (.50, .32, .05, .54)),
    "side": ((.26, .57, -.49, .41), (.71, .60, .20, .44), (.53, .43, -.20, .56)),
    "crown": ((.24, .52, -.57, .40), (.66, .55, .45, .45), (.50, .31, 0, .52)),
    "hook": ((.29, .62, -.51, .40), (.69, .57, .50, .43), (.58, .38, -.22, .51)),
}


def mix(first, second, amount):
    return tuple(round(a + (b - a) * amount) for a, b in zip(first, second))


def parse(shape):
    fields = shape.split()
    width = int(fields.pop(0)) if "," not in fields[0] else 0
    points = tuple(tuple(map(int, pair.split(","))) for pair in fields)
    return width, points


def stamp(draw, design, x, y, scale, tilt=0, stretch=1, opacity=1):
    shade, material, light = design.palette
    rim = mix(shade, (12, 13, 22), .4)
    span = scale * CELL * SUPERSAMPLE
    c, s = math.cos(tilt), math.sin(tilt)
    alpha = round(255 * opacity)

    def transform(a, b):
        a, b = (a - 50) / 100 * stretch, (b - 50) / 100
        return (round(x * CELL * SUPERSAMPLE + (c * a - s * b) * span),
                round(y * CELL * SUPERSAMPLE + (s * a + c * b) * span))

    def line(points, color, width, opacity=alpha):
        draw.line(points, (*color, opacity), width=max(1, round(width)), joint="curve")

    for i, shape in enumerate(design.shapes):
        width, values = parse(shape)
        pts = [transform(*p) for p in values]
        if width:
            thick = span * width / 100
            line(pts, rim, thick + span * .023)
            line(pts, material, thick)
            line(pts, light, thick * .38)
        else:
            cx = round(sum(p[0] for p in pts) / len(pts))
            cy = round(sum(p[1] for p in pts) / len(pts))
            draw.polygon(pts, (*material, alpha))
            for j, (a, b) in enumerate(zip(pts, pts[1:] + pts[:1])):
                face = (mix(shade, material, .24), mix(material, light, .43),
                        material, mix(shade, material, .58), mix(material, light, .17))
                draw.polygon(((cx, cy), a, b), (*face[(j + i * 2) % len(face)], alpha))
            line(pts + pts[:1], rim, span * .018)
            first, second = pts[0], pts[1]
            bevel = tuple(round(v + (w - v) * .82) for v, w in zip(first, second))
            line((first, bevel), light, span * .012)


def grain(draw, design, x, y, size, rotation, opacity):
    shade, color, paper = design.palette
    r = size * CELL * SUPERSAMPLE
    cx, cy = x * CELL * SUPERSAMPLE, y * CELL * SUPERSAMPLE
    points = [(round(cx + r * math.cos(rotation + a) * depth),
               round(cy + r * math.sin(rotation + a) * depth))
              for a, depth in ((0, 1), (math.pi / 2, .48), (math.pi, .8), (-math.pi / 2, .37))]
    alpha = round(255 * opacity)
    draw.polygon(points, (*shade, alpha))
    draw.polygon((points[0], points[1], (round(cx), round(cy)), points[3]), (*color, alpha))
    draw.line((points[0], points[3]), (*paper, alpha), width=max(1, round(r / 5)))


def frame(design, phase, index):
    t = index / 3
    sized = CELL * SUPERSAMPLE
    drawing = Image.new("RGBA", (sized, sized))
    draw = ImageDraw.Draw(drawing)
    rhythm = design.rhythm
    # Preserve the normalized staging while keeping every painted edge inside its cell.
    area = .82
    def at(x, y, scale, tilt=0, stretch=1, opacity=1):
        stamp(draw, design, .5 + (x - .5) * area, .5 + (y - .5) * area,
              scale * area, tilt, stretch, opacity)

    if phase == 0:
        # Assemble two flanking silhouettes. The monster's center stays clear.
        for j, (x, y, tilt, width) in enumerate(LAYOUTS[design.composition][:2]):
            drift = (1 - t) * (.08 if j == 0 else -.08)
            at(x - drift, y + .12 * (1 - t), width * (.76 + .24 * t), tilt * (1.40 - .40 * t), opacity=.76 + .24 * t)
        if rhythm in ("unfurl", "brace") or index > 1:
            x, y, tilt, width = LAYOUTS[design.composition][2]
            at(x, y - .056 * (1 - t), width * (.68 + .26 * t), tilt, opacity=.78 + .22 * t)
    elif phase == 1 and rhythm in ("dart", "sweep"):
        # The traveling face leads right when projected from the near side.
        for j in range(2):
            tail = 1 - j
            at(.28 + .18 * j, .59 - .04 * j, .34 + .11 * j + .04 * t,
               -.33 + .10 * t, 1.24 - .22 * tail, .58 + .21 * j)
        at(.62 + .06 * t, .51 - .04 * t, .54 + .02 * t,
           -.37 + .16 * t if rhythm == "sweep" else -.14 + .06 * t, 1.36 - .07 * t)
    elif phase == 1 and rhythm == "cinch":
        at(.34 + .15 * t, .53 - .08 * t, .50, -.86 + .78 * t, 1.1)
        at(.65 + .07 * t, .60, .41, -.15 - .70 * t, 1.2, .88)
    elif phase in (1, 2) and rhythm in ("unfurl", "brace", "cinch"):
        # Status effect faces retain the same perimeter and cycle only a small turn.
        loop = math.sin(index * math.tau / 4)
        for j, (x, y, tilt, width) in enumerate(LAYOUTS[design.composition]):
            pulse = .018 * loop * (j - 1)
            at(x + pulse, y + (.068 * (1 - t) if phase == 1 else pulse), width * (.80 + .20 * t if phase == 1 else 1),
               tilt + loop * .075, opacity=1 if phase == 1 else .88 + .08 * loop)
    elif phase == 2:
        at(.49 + .03 * t, .49, .70 - .13 * t, .07 + .52 * t, 1.07, .99 - .2 * t)
        at(.69 + .09 * t, .61 + .06 * t, .34 - .085 * t, 1.26 + .35 * t, .86, .76 - .16 * t)
    else:
        for j, (x, y, tilt, width) in enumerate(LAYOUTS[design.composition][:2]):
            direction = -1 if j == 0 else 1
            at(x + direction * .09 * t, y - .12 * t, width * (.93 - .23 * t),
               tilt + direction * .38 * t, opacity=.85 - .31 * t)

    # Coherent small material edges carry the direction on lighter backgrounds.
    for j in range(5):
        angle = (j / 5 + index * .036) * math.tau
        ripple = .30 + .045 * t + .02 * (phase == 2)
        x, y = .51 + math.cos(angle) * ripple, .55 + math.sin(angle) * ripple * .61
        grain(draw, design, x, y, .029 - t * .008 if phase == 3 else .025 + .009 * (j % 2), angle, .72 - .19 * t)
    return drawing.resize((CELL, CELL), Image.Resampling.LANCZOS)


def rune(design):
    size = 1024
    drawing = Image.new("RGBA", (size, size))
    draw = ImageDraw.Draw(drawing)
    center = size / 2
    shade, material, light = design.palette
    bronze = mix(GOLD, shade, .40)
    for radius in range(458, 0, -1):
        if radius > 444:
            color = mix(bronze, shade, .35)
        elif radius > 419:
            color = mix(bronze, GOLD, math.sin((radius - 419) / 25 * math.pi))
        elif radius > 402:
            color = mix(shade, material, .45)
        else:
            color = mix(mix(shade, (15, 17, 26), .66), mix(shade, material, .41), (1 - radius / 404) * .84)
        draw.ellipse((center - radius, center - radius, center + radius, center + radius), fill=color)
    draw.arc((89, 89, 935, 935), 195, 295, fill=(244, 207, 139), width=8)
    draw.arc((87, 87, 937, 937), 24, 119, fill=(95, 68, 55), width=7)
    for i in range(8):
        angle = i * math.tau / 8 - math.pi / 2
        x = center + 430 * math.cos(angle)
        y = center + 430 * math.sin(angle)
        r = 25 if i % 2 == 0 else 15
        draw.polygon(((x, y - r), (x + r, y), (x, y + r), (x - r, y)), fill=mix(GOLD, shade, .22))
        draw.ellipse((x - r * .29, y - r * .29, x + r * .29, y + r * .29), fill=light)
    ratio = size / (CELL * SUPERSAMPLE)
    stamp(draw, design, .50 * ratio, .50 * ratio, .73 * ratio, tilt=-.04)
    return drawing


def render(skill_id, design):
    directory = SOURCES / skill_id.split("-", 1)[1]
    directory.mkdir(parents=True, exist_ok=True)
    atlas = Image.new("RGBA", (CELL * 4, CELL * 4))
    for phase in range(4):
        for i in range(4):
            cell = frame(design, phase, i)
            x0, y0, x1, y1 = cell.getbbox(alpha_only=True)
            if min(x0, y0, CELL - x1, CELL - y1) < 15:
                raise ValueError(f"{skill_id}: frame {phase * 4 + i} crosses its transparent gutter")
            atlas.paste(cell, (i * CELL, phase * CELL))
    atlas.save(directory / "atlas-source.png", optimize=True)
    rune(design).save(directory / "rune-source.png", optimize=True)
    (directory / "generation.json").write_text(json.dumps({
        "generator": "tools/artwork/author-regular-gap-art.py",
        "method": "Original faceted drawings with hand-authored contours, supersampled into RGBA sprites.",
        "motif": design.motif,
        "composition": design.composition,
        "animation": design.rhythm,
        "palette": ["#%02x%02x%02x" % color for color in design.palette],
    }, indent=2) + "\n", encoding="utf-8")
    print(f"{skill_id}: 16 source frames and source rune")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("skills", nargs="*")
    args = parser.parse_args()
    for skill_id in args.skills or DESIGNS:
        if skill_id not in DESIGNS:
            parser.error(f"Unknown regular skill {skill_id}")
        render(skill_id, DESIGNS[skill_id])


if __name__ == "__main__":
    main()
