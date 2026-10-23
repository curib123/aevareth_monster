#!/usr/bin/env python3
"""Original, distinct SVG rune artwork for all 120 immutable battle skills.

No gameplay rules are edited. The catalog is read from the existing C# source;
the hand-composed geometric glyphs below are the editable authoring source.
Run `python tools/ui-art/generate_skill_runes.py`, `--validate-only`, or
`--repro-check`. The last command renders to a temporary directory and verifies
all source, PNG and importer bytes without modifying delivered assets.
"""
from __future__ import annotations

import argparse
import hashlib
import io
import json
import math
import re
import shutil
import subprocess
import sys
import tempfile
from collections import Counter
from pathlib import Path
from xml.etree import ElementTree

from PIL import Image, ImageDraw, ImageFont, __version__ as PILLOW_VERSION

import generate_ui_assets as kit

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
DEST = ROOT / "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Skills"
SOURCES = HERE / "sources/Icons/Skills"
MANIFEST = HERE / "skill_runes_manifest.json"
REPORT = HERE / "skill_runes_validation.json"
REPRO_REPORT = HERE / "skill_runes_reproducibility.json"
CATALOG = ROOT / "Assets/_Aevareth_Monster_Realm/Runtime/Adventure/BattleSkill.cs"
VARIANTS = CATALOG.with_name("BattleSkills.Variants.cs")
ELEMENT_SOURCE = CATALOG.with_name("Elements.cs")
SIZE = 256
ACCENT = "url(#accent)"
PALE = "url(#pale)"
INK = kit.INK
IVORY = kit.IVORY
GOLD = kit.GOLD
ROLES = ("Ranged", "Direct", "Buff", "Shield", "Debuff", "Ultimate")
BEHAVIORS = ("Piercing", "Drain", "Stance", "Cleanse", "Sunder", "Shatter")
PREVIEWS = [HERE / "previews/skill_runes_land_to_electric.png",
            HERE / "previews/skill_runes_ice_to_psychic.png"]
PROVENANCE = {
    "origin": "Original geometric artwork authored for this repository; no external artwork or traced legacy pixels",
    "authoringMethod": "Hand-composed per-ability SVG glyphs with shared original medallion, elemental palette and role crests",
    "thirdPartyArtwork": False,
    "fontFilesUsed": False,
    "license": "Existing repository licensing applies; this provenance record does not introduce a separate license",
    "status": "File-level and reproducibility checks only; Unity import and in-game review pending",
}


def p(d: str, fill: str = ACCENT, stroke: str | None = None, width: float = 2.5) -> str:
    return kit.path(d, fill, stroke, width)


def l(d: str, stroke: str = IVORY, width: float = 4) -> str:
    return p(d, "none", stroke, width)


def c(x: float, y: float, r: float, fill: str = ACCENT,
      stroke: str | None = None, width: float = 2.5) -> str:
    return kit.circle(x, y, r, fill, stroke, width)


def g(body: str, transform: str) -> str:
    return f'<g transform="{transform}">{body}</g>'


def at(body: str, x: float = 0, y: float = 0, scale: float = 1,
       rotation: float = 0) -> str:
    return g(body, f"translate({x} {y}) rotate({rotation}) scale({scale})")


def star(x: float, y: float, r: float = 15, fill: str = PALE) -> str:
    return p(f"M{x} {y-r} L{x+r*.24} {y-r*.24} L{x+r} {y} L{x+r*.24} {y+r*.24} L{x} {y+r} L{x-r*.24} {y+r*.24} L{x-r} {y} L{x-r*.24} {y-r*.24}Z", fill)


def leaf(x=0, y=0, scale=1, angle=0) -> str:
    return at(p("M0 -24 C25 -25 29 6 0 27 C-22 9 -21 -11 0 -24Z") + l("M0 -14 V18 M0 4 L10 -3 M0 11 L-9 3", INK, 2.8), x, y, scale, angle)


def drop(x=0, y=0, scale=1, angle=0) -> str:
    return at(p("M0 -27 C-9 -12 -21 -2 -21 12 A21 21 0 0 0 21 12 C21 -2 9 -12 0 -27Z") + l("M-12 8 Q-14 20 -4 23", IVORY, 3), x, y, scale, angle)


def flame(x=0, y=0, scale=1, angle=0) -> str:
    return at(p("M2 -32 C-2 -15 -22 -12 -17 3 C-26 -3 -28 11 -23 21 C-16 38 12 39 23 23 C32 10 19 0 17 -10 C10 6 1 -2 2 -32Z") + p("M0 2 C-4 12 -12 15 -8 24 C-2 35 15 26 11 18 C8 23 4 14 0 2Z", PALE), x, y, scale, angle)


def bolt(x=0, y=0, scale=1, angle=0) -> str:
    return at(p("M2 -31 L-25 7 H-5 L-11 35 L26 -7 H5 L14 -31Z") + l("M2 -20 L-15 2", IVORY, 2.5), x, y, scale, angle)


def crystal(x=0, y=0, scale=1, angle=0) -> str:
    return at(p("M0 -34 L16 -10 L11 27 L0 35 L-13 22 L-17 -8Z") + l("M0 -26 V29 M-13 -8 L0 1 L13 -10 M-10 20 L0 10 L10 22", IVORY, 2.4), x, y, scale, angle)


def crescent(x=0, y=0, scale=1, angle=0) -> str:
    return at(p("M16 -27 C-18 -35 -34 -9 -25 14 C-17 35 9 38 29 20 C-2 25 -18 -9 16 -27Z") + l("M-12 -20 C-27 -3 -20 17 -6 23", IVORY, 2.5), x, y, scale, angle)


def eye(x=0, y=0, scale=1, angle=0) -> str:
    return at(p("M-34 0 Q0 -35 34 0 Q0 35 -34 0Z", "none", ACCENT, 5) + c(0,0,13,PALE) + c(0,0,6,INK), x, y, scale, angle)


def mushroom(x=0, y=0, scale=1, angle=0) -> str:
    return at(p("M-29 0 C-23 -41 24 -41 29 0 Q0 11 -29 0Z") + p("M-8 5 L-13 29 Q0 36 13 29 L8 5Z", PALE) + c(-13,-10,4,INK)+c(7,-18,5,INK)+c(18,-5,3,INK), x,y,scale,angle)


def arrow(x=0,y=0,scale=1,angle=0) -> str:
    return at(p("M0 -39 L16 -12 L5 -17 V29 L-5 35 V-17 L-16 -12Z",PALE),x,y,scale,angle)


def shield(x=0,y=0,scale=1,angle=0, split=False) -> str:
    body = p("M-33 -28 Q0 -18 33 -28 L28 12 Q21 31 0 40 Q-21 31 -28 12Z", "url(#skillShield)", ACCENT, 4)
    body += l("M-25 -18 L-21 8 Q-17 23 0 31 Q17 23 21 8 L25 -18",GOLD,1.5)
    if split:
        body += l("M5 -27 L-7 -5 L9 3 L-5 21 L2 36",INK,9) + l("M5 -27 L-7 -5 L9 3 L-5 21 L2 36",IVORY,2)
    return at(body,x,y,scale,angle)


def claw(x=0,y=0,scale=1,angle=0) -> str:
    return at(p("M-31 28 Q-27 -16 -6 -32 Q-15 0 -12 15Z M-7 33 Q0 -12 21 -29 Q10 9 10 24Z M19 34 Q25 6 41 -5 Q35 17 31 28Z") + l("M-22 16 L-13 -7 M3 21 L11 -4",IVORY,2.7),x,y,scale,angle)


def fang(x=0,y=0,scale=1,angle=0) -> str:
    return at(p("M-29 -26 Q0 -7 29 -26 L23 -6 L10 -12 Q11 14 -9 35 Q-7 8 -19 -7 L-28 -1Z") + l("M-12 -8 Q0 4 -3 17",IVORY,3),x,y,scale,angle)


def palm(x=0,y=0,scale=1,angle=0) -> str:
    return at(p("M-24 30 L-28 9 L-35 -3 Q-37 -13 -29 -11 L-18 0 L-18 -25 Q-17 -33 -12 -27 L-8 -9 L-7 -33 Q-5 -40 0 -32 L2 -10 L7 -30 Q12 -36 15 -28 L14 -7 L21 -22 Q27 -27 30 -20 L21 8 L15 30Z") + eye(0,8,.4),x,y,scale,angle)


def sweep(x=0,y=0,scale=1,angle=0) -> str:
    return at(p("M-42 26 Q-17 -31 43 -32 Q15 -17 -12 12 Q8 7 33 12 Q-4 18 -42 26Z")+l("M-26 18 Q-5 -9 23 -22",IVORY,2.4),x,y,scale,angle)


def wind(x=0,y=0,scale=1,angle=0) -> str:
    return at(l("M-36 -13 H17 Q36 -13 32 -28 Q27 -39 16 -31 M-41 1 H35 M-29 15 H12 Q31 15 27 29 Q22 38 14 31",ACCENT,5),x,y,scale,angle)


def wave(x=0,y=0,scale=1,angle=0) -> str:
    return at(p("M-43 25 C-24 22 -35 -18 -6 -27 C21 -36 39 -7 17 5 C24 -16 5 -19 2 -4 C-2 13 21 15 42 11 Q29 34 0 28 Q-20 19 -43 25Z") + l("M-27 6 C-23 -18 -9 -29 6 -22",IVORY,3),x,y,scale,angle)


def ring(x=64,y=64,r=35,color=ACCENT,width=4) -> str:
    return c(x,y,r,"none",color,width)


def roots(x=64,y=55,scale=1,angle=0) -> str:
    return at(l("M0 -23 V13 M0 0 L-18 -12 M0 5 L19 -10 M0 13 L-23 26 L-31 42 M-18 23 L-37 22 M0 13 L4 34 L-7 45 M3 30 L18 42 M0 13 L25 24 L35 39 M24 24 L40 20",ACCENT,5),x,y,scale,angle)


def crown(x=64,y=65,scale=1) -> str:
    return at(p("M-34 -20 L-17 -7 L0 -32 L17 -7 L34 -20 L26 22 H-26Z",PALE)+l("M-23 29 H23",ACCENT,4)+kit.diamond(0,1,7,INK),x,y,scale)


def cleanse_mark(x=64,y=64,scale=1) -> str:
    return at(star(0,0,19)+l("M-32 13 A34 34 0 0 1 20 -28 M23 28 A35 35 0 0 0 33 -11",IVORY,3)+p("M13 -29 L24 -34 L25 -21Z",PALE),x,y,scale)


def cracks(x=64,y=65,scale=1) -> str:
    return at(l("M-23 -29 L-4 -11 L-12 4 L7 12 L-1 32 M-12 4 L-32 11 M7 12 L28 -1",IVORY,4),x,y,scale)


def spiral(x=64,y=64,scale=1) -> str:
    return at(l("M38 -8 C51 30 4 51 -25 29 C-53 6 -30 -33 -1 -29 C25 -27 30 5 10 12 C-7 20 -17 3 -6 -5",ACCENT,9),x,y,scale)


def orbit(x=64,y=64,scale=1,angle=0) -> str:
    return at('<ellipse cx="0" cy="0" rx="42" ry="17" fill="none" stroke="'+IVORY+'" stroke-width="3"/>',x,y,scale,angle)


def break_pieces() -> str:
    return p("M18 22 L33 18 L27 37Z M99 22 L111 36 L94 33Z M17 91 L32 90 L26 108Z M96 91 L112 89 L108 106Z",PALE)


def glyphs() -> dict[str, list[tuple[str, str]]]:
    """Index order is six original skills, then their six named variants.

    Each entry describes and constructs a different central silhouette. Shared
    primitives form an original icon vocabulary; compositions are name/behavior
    driven rather than random seeds or a repeated element icon.
    """
    return {
      "grass": [
        ("Veined leaf dart and fletched trail", leaf(72,52,1.1,40)+arrow(57,70,.7,42)+l("M25 91 L37 79 M27 69 L35 61",GOLD,3)),
        ("Sweeping vine lash with three thorns",l("M24 98 C18 42 94 97 96 42 C98 19 74 14 66 35",ACCENT,11)+p("M23 77 L8 63 L28 63Z M54 73 L52 92 L67 77Z M90 56 L110 49 L95 39Z",PALE)),
        ("Three-leaf growth focus inside an open sight",leaf(64,56,.83)+leaf(39,77,.65,-55)+leaf(89,77,.65,55)+l("M64 84 V103 M31 36 V24 H43 M85 24 H97 V36 M31 92 V104 H43 M85 104 H97 V92",GOLD,3)),
        ("Root-emblazoned broad aegis",shield(64,61,1.14)+roots(64,55,.62)+leaf(64,37,.38)),
        ("Interlocked thorn binding",ring(64,64,32,ACCENT,7)+p("M34 43 L19 30 L39 31Z M91 45 L109 34 L99 56Z M86 91 L94 110 L75 98Z M32 81 L13 85 L29 67Z",PALE)+l("M43 64 H85 M64 43 V85",ACCENT,5)),
        ("Ascending tree surge and expanding earth arcs",roots(64,67,1.12)+leaf(64,31,.67)+leaf(37,48,.57,-52)+leaf(91,48,.57,52)+l("M13 86 Q17 103 33 109 M115 86 Q111 103 95 109",IVORY,4)),
        ("Seed-tipped piercing lance",arrow(67,62,1.35,25)+leaf(70,44,.59,25)+p("M26 97 L37 82 L44 96 L34 110Z",ACCENT)+l("M28 65 L36 48 M89 91 L96 74",GOLD,3)),
        ("Bramble jaws returning a healing droplet",fang(59,58,1.1,-20)+p("M24 28 L13 11 L34 18Z M91 27 L109 17 L104 38Z",PALE)+drop(89,89,.45)+l("M33 99 Q55 116 78 102",ACCENT,4)+p("M72 98 L86 98 L79 111Z",ACCENT)),
        ("Stone bastion with leaf and upward guard seal",p("M24 94 L28 45 L45 30 L58 41 L77 21 L101 46 L105 94Z")+l("M29 70 H101 M56 42 L49 70 L57 94 M78 41 L79 69",INK,3)+leaf(72,67,.55)+l("M21 105 H107",IVORY,4)),
        ("Cleansing grove canopy around a purifying star",p("M64 18 L24 59 H43 L15 86 H113 L85 59 H104Z")+p("M55 85 H73 V108 H55Z",PALE)+cleanse_mark(64,64,.71)),
        ("Roots splitting an armored seal",shield(64,58,.93,split=True)+roots(64,59,1.12)+p("M13 99 L27 92 L25 108Z M103 95 L116 101 L103 111Z",PALE)),
        ("Worldroot rupture with cracked earth and branching impact",roots(64,48,1.33)+p("M12 96 L39 89 L57 105 L75 90 L116 98 L107 109 L78 105 L60 118 L34 103 L20 109Z")+star(64,58,18)+break_pieces()),
      ],
      "water": [
        ("Large projectile bubble with satellite bubbles",c(75,48,25,ACCENT)+l("M61 44 Q62 30 75 30",IVORY,4)+c(38,78,12,ACCENT)+c(26,103,6,PALE)+l("M49 99 L62 86",GOLD,3)),
        ("Crescent water blade and spray",sweep(64,65,1.13,8)+drop(94,82,.45,35)+c(31,37,4,PALE)+c(22,51,3,PALE)),
        ("Upward tide focus crest",wave(64,72,.95)+arrow(64,42,.57)+l("M26 105 Q44 96 61 105 Q78 113 101 102",IVORY,3)+c(99,28,4,PALE)),
        ("Three-tier wall of flowing water",p("M23 30 Q43 19 64 30 Q85 41 105 30 V98 Q84 110 64 98 Q42 87 23 98Z")+l("M33 48 Q49 38 65 48 Q81 58 95 48 M33 68 Q49 58 65 68 Q81 78 95 68 M33 88 Q49 78 65 88 Q81 98 95 88",IVORY,3)),
        ("Dragging undertow hook below a broken surface",l("M17 38 Q33 27 49 38 Q65 49 81 38 Q97 27 112 38",ACCENT,6)+p("M80 50 C108 94 57 118 35 85 L20 93 L29 63 L59 68 L44 77 C59 95 83 78 80 50Z")),
        ("Towering tidal breaker with triple spray",wave(64,65,1.23)+drop(27,23,.29,-26)+drop(56,13,.24)+drop(90,24,.31,25)+l("M22 109 Q41 99 63 109 Q85 117 109 106",IVORY,3)),
        ("Narrow pressure jet through target rings",orbit(70,45,.8,-26)+arrow(65,65,1.3,23)+l("M25 88 L34 65 M30 108 L38 92",ACCENT,5)+drop(97,91,.3)),
        ("Siphoning current returning a vital droplet",wave(63,48,.85,-30)+drop(59,91,.64)+l("M22 77 C8 46 34 15 64 18",IVORY,3)+p("M54 13 L70 19 L57 27Z",PALE)),
        ("Deepwater guard with a pearl in abyss arches",p("M20 96 V48 Q64 -1 108 48 V96 L91 106 H37Z",ACCENT)+p("M34 92 V52 Q64 21 94 52 V92Z",INK)+c(64,69,21,PALE)+l("M48 104 H80 M45 45 Q64 29 83 45",GOLD,3)),
        ("Purifying tide inside a protective crescent",wave(64,79,.97)+cleanse_mark(66,39,.76)+l("M22 55 Q10 82 34 105 M107 55 Q119 82 95 105",IVORY,3)),
        ("Eroding rain piercing cracked armor",shield(67,77,.72,split=True)+drop(25,32,.35,17)+drop(56,20,.39,17)+drop(91,22,.33,17)+l("M28 64 L22 80 M56 43 L49 59 M93 47 L87 62",ACCENT,4)),
        ("Abyssal rupture splitting a great wave",wave(43,62,.86,-18)+g(wave(43,62,.86,-18),"translate(128 0) scale(-1 1)")+l("M66 14 L54 43 L70 58 L56 80 L66 114",IVORY,5)+break_pieces()),
      ],
      "fire": [
        ("Burning ember projectile and sparks",flame(77,49,.93,42)+p("M52 73 L24 98 L37 72Z M61 86 L43 110 L48 85Z",PALE)+c(23,66,4,ACCENT)),
        ("Three burning claw cuts",claw(60,68,1.1,-8)+flame(92,35,.43,20)+flame(27,27,.3,-10)),
        ("Kindled hearth flame on a rising pedestal",flame(64,54,1.09)+p("M26 94 H102 L94 104 H34Z",PALE)+l("M40 112 H88 M24 45 L15 35 M104 45 L113 35",ACCENT,3)),
        ("Flame ward shield and inset living flame",shield(64,64,1.15)+flame(64,59,.61)+l("M21 39 Q10 63 22 82 M107 39 Q119 63 106 82",GOLD,3)),
        ("Scorched descending brand",p("M27 31 L43 18 L53 41 L70 24 L81 49 L104 38 L98 81 L80 103 L45 106 L25 84Z")+p("M42 52 L58 60 L54 80 L73 71 L83 87 L66 95 L43 85Z",INK)+l("M31 112 H91",IVORY,3)),
        ("Sweeping inferno wall with three flames",p("M13 99 Q30 76 47 90 Q65 104 83 88 Q100 74 116 91 L107 110 H21Z")+flame(35,65,.61,-15)+flame(68,51,.92)+flame(99,61,.61,17)+l("M29 109 H99",IVORY,3)),
        ("Cinder-edged lance with ember fins",arrow(66,62,1.34,28)+flame(80,35,.5,28)+p("M24 82 L44 68 L36 96Z M59 100 L75 81 L76 104Z",ACCENT)),
        ("Phoenix beak fang with returning vital ember",fang(59,54,1.1,-15)+p("M18 47 L11 25 L33 32 L47 44Z M81 42 L112 24 L101 53 L85 58Z",ACCENT)+flame(79,94,.44)+l("M22 95 Q40 115 63 106",IVORY,3)),
        ("Furnace aperture with focusing diamond",p("M25 105 V45 L43 21 H85 L104 45 V105Z")+p("M38 92 V48 L49 35 H79 L91 48 V92Z",INK)+flame(64,62,.6)+l("M18 111 H111",IVORY,3)+star(64,20,10)),
        ("Renewing flame emerging from ash dish",p("M19 86 Q64 116 109 86 L94 108 H34Z",ACCENT)+flame(64,49,.88)+cleanse_mark(65,60,.64)+c(28,69,3,PALE)+c(101,69,3,PALE)),
        ("Molten armor dripping through a fissure",shield(64,58,.97,split=True)+p("M31 58 L44 65 L48 92 Q45 108 39 96Z M88 53 L98 48 L94 93 Q86 110 83 94Z")+drop(68,103,.27)),
        ("Caldera mountain split by a fiery eruption",p("M12 108 L42 48 L56 60 L70 48 L116 108Z")+p("M57 62 L75 74 L62 86 L77 108 H52 L59 90 L48 77Z",INK)+flame(65,31,.78)+l("M31 31 L17 19 M99 28 L112 13",IVORY,4)+break_pieces()),
      ],
      "air": [
        ("Feathered gale dart with air trails",arrow(68,62,1.12,47)+p("M24 51 Q30 14 66 29 L44 52Z")+l("M21 96 L41 77 M35 111 L51 95",ACCENT,4)),
        ("Sweeping airborne talon",claw(62,64,1.08,18)+wind(81,23,.37)+l("M15 87 Q22 107 43 111",IVORY,3)),
        ("Uplifting twin tailwinds",wind(62,71,1.05)+arrow(61,28,.45)+p("M34 96 L44 113 L54 96Z",PALE)+l("M100 18 V34",GOLD,3)),
        ("Draped veil of wind around a hollow ward",p("M27 29 Q64 7 101 29 L92 102 Q64 117 36 102Z","none",ACCENT,5)+wind(65,65,.78)+l("M19 38 L12 90 M109 38 L116 90",GOLD,3)),
        ("Constricting vacuum rings and downward pull",orbit(64,41,1)+orbit(64,65,.8)+orbit(64,88,.58)+p("M57 30 H71 V78 H84 L64 108 L44 78 H57Z",ACCENT)),
        ("Great spiral tempest with flying crescents",spiral(64,65,1.08)+p("M18 24 L40 20 L24 40Z M96 20 L116 33 L94 37Z M95 105 L113 88 L113 111Z",PALE)),
        ("Fine vacuum needle crossing an air lens",arrow(65,65,1.35,33)+orbit(67,57,.85,-57)+l("M15 90 L28 72 M31 112 L44 94",ACCENT,4)),
        ("Curved siphon talons and returning airflow",claw(64,52,.88,-8)+l("M24 94 C36 118 98 113 106 80",ACCENT,6)+p("M96 83 L109 70 L113 89Z",ACCENT)+star(62,97,9)),
        ("Cloud rampart raised above a focus peak",p("M21 71 C1 54 19 29 37 36 C42 7 83 8 90 37 C114 26 131 65 108 76 H21Z")+p("M64 40 L81 66 H72 V105 H56 V66 H47Z",PALE)+l("M34 97 H45 M83 97 H94",GOLD,3)),
        ("Parted clouds reveal a cleansing sun",p("M15 78 Q6 53 28 51 Q30 29 49 38 L45 78Z M83 78 L79 38 Q98 29 100 51 Q122 53 113 78Z")+star(64,46,21)+l("M36 91 Q64 111 92 91",IVORY,4)),
        ("Shearing crosswinds cutting armor",shield(64,65,.76,split=True)+sweep(61,62,1.15,-18)+l("M17 108 L35 91 M100 28 L113 15",IVORY,3)),
        ("Heavens divide into opposing sky blades",sweep(41,61,.9,-10)+g(sweep(41,61,.9,-10),"translate(128 128) scale(-1 -1)")+p("M61 8 L48 50 L67 59 L54 118 L82 67 L65 54 L77 8Z",PALE)),
      ],
      "electric": [
        ("Forked spark projectile",bolt(72,51,1.15,20)+l("M32 71 L15 85 L28 88 L14 105 M93 89 L107 96",GOLD,3)),
        ("Charged claw cuts and connecting arc",claw(59,68,1.06,-5)+l("M22 31 L39 18 L56 28 L72 11 L94 23 L110 14",IVORY,4)+bolt(100,74,.4)),
        ("Overcharged capacitor with rising lightning",p("M35 24 H93 V105 H35Z","none",ACCENT,5)+l("M48 14 H80 M23 40 H11 M105 40 H117 M23 87 H11 M105 87 H117",GOLD,3)+bolt(64,65,.89)),
        ("Static hexagonal barrier with angular field",p("M64 14 L106 38 V89 L64 114 L22 89 V38Z","url(#skillShield)",ACCENT,4)+l("M33 44 L49 35 L64 45 L80 35 L95 44 M33 86 L49 95 L64 85 L80 95 L95 86",GOLD,3)+bolt(64,64,.63)),
        ("Draining voltage cell with downward charge",p("M28 31 H91 V101 H28Z","none",ACCENT,5)+p("M43 18 H76 V30 H43Z",PALE)+bolt(65,66,.72,180)+l("M101 44 H115 M101 64 H110 M101 84 H115",GOLD,3)),
        ("Storm lance splitting a thundercloud",p("M17 49 Q7 28 29 25 Q39 3 61 22 Q83 7 94 28 Q115 22 117 49Z")+arrow(62,71,1.19,14)+bolt(31,80,.4,12)+bolt(97,82,.4,12)),
        ("Electric needle with two orbiting arcs",arrow(64,64,1.34,30)+l("M24 52 Q24 22 57 20 L50 30 M101 72 Q104 105 73 109 L82 98",ACCENT,5)+bolt(91,31,.35,25)),
        ("Battery jaws with replenishing charge",fang(65,46,.98)+p("M43 78 H85 V107 H43Z","none",ACCENT,4)+l("M55 71 H73 M64 85 V101 M56 93 H72",IVORY,3)+p("M20 76 L31 82 L21 91Z M107 76 L97 82 L107 91Z",ACCENT)),
        ("Circuit-braced guard plate",shield(64,62,1.02)+l("M64 32 V56 L46 70 V89 M64 56 L83 69 V88",IVORY,3)+c(64,31,5,PALE)+c(46,89,5,PALE)+c(83,89,5,PALE)+l("M16 46 V81 M112 46 V81",ACCENT,3)),
        ("Grounding rod dispersing charge into safe ward",bolt(64,38,.65)+l("M64 67 V90 M38 91 H90 M45 102 H83 M54 112 H74",IVORY,5)+p("M28 39 L19 65 L34 59 L25 82Z M102 39 L111 65 L96 59 L105 82Z",ACCENT)),
        ("Corrosive ion orbit opening broken armor",shield(64,63,.82,split=True)+orbit(64,62,1.18,-23)+c(19,75,6,PALE)+c(107,43,6,PALE)+p("M34 17 L41 28 L29 29Z M90 108 L99 96 L104 110Z",ACCENT)),
        ("Thunderbreak double bolt with shattered barrier",p("M47 7 L15 66 H46 L27 115 L75 51 H47 L68 7Z")+p("M88 23 L59 79 H85 L76 117 L118 63 H92 L108 23Z",PALE)+break_pieces()),
      ],
      "ice": [
        ("Flying frost shard with two ice chips",crystal(70,52,1.14,35)+crystal(27,84,.39,35)+crystal(54,103,.25,35)),
        ("Forked glacier fangs",fang(64,57,1.18)+crystal(30,81,.45,-20)+crystal(98,80,.45,20)+l("M46 109 H81",IVORY,3)),
        ("Rime armored guard with ice crown",shield(64,67,.99)+crystal(64,44,.52)+crystal(37,29,.4,-28)+crystal(91,29,.4,28)+l("M45 77 L64 94 L83 77",IVORY,4)),
        ("Large faceted ice shield",p("M64 13 L103 36 L100 83 L64 115 L28 83 L25 36Z")+l("M64 14 V114 M26 36 L64 52 L102 36 M28 83 L64 67 L100 83 M64 52 V67",IVORY,3)+p("M64 16 L102 38 L65 51Z",PALE)),
        ("Snapped icy branch with spreading fracture",l("M24 32 L53 59 L41 74 L65 82 L82 108 M53 59 L85 31 M65 82 L104 66",ACCENT,9)+l("M35 26 L29 43 L12 40 M88 20 L85 44 L107 44 M82 97 L104 99",IVORY,3)),
        ("Fan of destructive frost spires",crystal(64,55,1.27)+crystal(30,77,.78,-27)+crystal(99,76,.78,27)+p("M14 111 L42 99 L64 111 L87 98 L116 111Z",PALE)),
        ("Long permafrost lance and glacial fletching",arrow(65,63,1.37,20)+crystal(76,32,.63,20)+p("M31 87 L44 76 L44 103 L28 110Z M67 103 L80 81 L87 97 L73 114Z",ACCENT)),
        ("Cold siphon fang gathering frozen lifeblood",fang(59,47,.94,-12)+crystal(89,88,.66,20)+l("M21 69 Q11 101 45 110 L62 106",ACCENT,5)+p("M51 99 L68 104 L56 115Z",PALE)),
        ("Suspended focusing crystal and mirrored sight",crystal(64,63,1.19)+l("M24 36 L14 25 V50 M104 36 L114 25 V50 M24 91 L14 103 V79 M104 91 L114 103 V79",IVORY,3)+orbit(64,65,.9)),
        ("Thawing ward with melting crystal and cleansing light",shield(64,64,.96)+crystal(52,56,.65,-13)+drop(82,83,.42)+star(88,35,18)+c(51,101,3,PALE)),
        ("Brittle armor split into frost plates",shield(64,61,1.03,split=True)+crystal(22,95,.38,-35)+crystal(106,93,.38,35)+l("M25 23 L36 35 M92 29 L104 17",IVORY,3)),
        ("Glacial rupture splitting crystal peaks",crystal(41,60,1.09,-21)+crystal(91,60,1.09,21)+l("M65 13 L55 44 L69 60 L56 83 L65 117",IVORY,5)+break_pieces()),
      ],
      "light": [
        ("Radiant spear of light with parallel beams",star(86,40,25)+p("M69 46 L14 104 L28 109 L78 54Z",PALE)+l("M38 43 L17 64 M83 89 L62 110",ACCENT,4)),
        ("Dawn strike blade above sunrise",sweep(64,58,1.1,-15)+p("M31 101 A33 33 0 0 1 97 101Z",ACCENT)+l("M18 109 H110",IVORY,4)),
        ("Beacon lantern with rising focus rays",p("M43 41 H85 L92 94 H36Z","none",ACCENT,4)+p("M37 34 L64 17 L91 34Z",PALE)+star(64,66,19)+l("M30 105 H98 M64 5 V11 M22 27 L31 34 M106 27 L97 34",GOLD,3)),
        ("Halo shield with radiant central diamond",shield(64,68,1)+orbit(64,30,.85)+star(64,66,26)+l("M18 71 H9 M110 71 H119",GOLD,3)),
        ("Dazzling flash with interrupted vision",star(64,63,43)+p("M29 63 Q64 42 99 63 Q64 87 29 63Z",INK)+l("M29 63 Q64 42 99 63 M38 91 L25 108 M90 91 L103 108",IVORY,3)),
        ("Solar chorus of three resonating stars",star(64,48,33)+star(26,80,19)+star(102,80,19)+l("M40 82 Q64 110 88 82 M28 105 Q64 128 100 105",ACCENT,4)+c(24,29,4,PALE)+c(104,29,4,PALE)),
        ("Prismatic piercing needle in a faceted lens",p("M64 14 L98 41 L92 86 L64 108 L34 86 L29 41Z","none",ACCENT,3)+arrow(64,63,1.34,28)+l("M30 42 L64 58 L97 42 M64 58 L35 86",GOLD,2)),
        ("Renewing dawn blade gathering a vital spark",sweep(58,51,.95,-8)+star(81,90,22)+l("M21 70 Q6 107 47 115 L58 109",ACCENT,4)+p("M47 104 L65 105 L56 119Z",PALE)),
        ("Sunward defensive disk and rising shield",c(64,50,29,ACCENT)+l("M64 8 V15 M31 22 L24 16 M97 22 L104 16 M21 51 H10 M107 51 H118",PALE,4)+shield(64,77,.73)+star(64,73,15)),
        ("Purifying double halo and cleansing star",orbit(64,40,1)+orbit(64,83,1)+cleanse_mark(64,62,1)+l("M22 38 Q12 61 23 86 M106 38 Q116 61 105 86",ACCENT,3)),
        ("Revealing ray uncovers cracked armor",shield(72,76,.75,split=True)+star(33,29,23)+p("M42 37 L103 89 L85 102 L34 46Z",PALE)+l("M18 54 L10 64 M56 18 L66 10",ACCENT,3)),
        ("Daybreak judgment sun splitting a sealed gate",p("M24 113 V67 L49 44 V113Z M79 44 L104 67 V113Z")+star(64,38,31)+l("M64 59 L54 77 L70 86 L59 117",IVORY,5)+p("M8 82 L17 68 L19 90Z M111 68 L122 82 L109 92Z",PALE)),
      ],
      "dark": [
        ("Dark sphere with offset crescent rim",c(71,53,31,INK,ACCENT,4)+crescent(69,54,.86,-15)+c(26,91,7,ACCENT)+c(43,105,4,PALE)+l("M21 66 L35 59",GOLD,3)),
        ("Night slash cutting under a waning moon",sweep(63,69,1.15,-10)+crescent(91,32,.48,15)+star(25,27,7)),
        ("Umbral focus eye within a horned crescent",crescent(61,60,1.31,-37)+eye(68,62,.63)+l("M31 106 L44 96 M94 99 L104 110",GOLD,3)),
        ("Night mantle with pointed hood and stars",p("M64 16 Q92 31 100 61 L112 106 L81 96 L64 111 L47 96 L16 106 L28 61Q36 31 64 16Z")+p("M64 35 Q40 48 45 76 Q64 92 83 76 Q88 48 64 35Z",INK)+crescent(64,58,.49)+star(29,84,7)+star(100,83,7)),
        ("Dread brand enclosed by a broken hex",p("M64 13 L105 36 V84 L91 98 M37 99 L23 84 V36 L49 21","none",ACCENT,5)+eye(64,59,.86)+p("M54 85 H74 L64 113Z",PALE)),
        ("Collapsing eclipse with converging orbital shards",c(64,64,32,INK,ACCENT,5)+crescent(66,62,.89,-25)+p("M8 48 L34 47 L21 63Z M87 10 L82 35 L102 27Z M111 91 L87 88 L98 111Z M30 107 L48 88 L48 114Z",PALE)+orbit(64,64,1.1,-38)),
        ("Shadow needle tipped with a crescent blade",arrow(66,62,1.34,25)+crescent(79,35,.58,28)+l("M20 78 L32 68 M27 104 L44 88",ACCENT,4)),
        ("Night feast fangs drawing a vital star",fang(64,44,1.08)+crescent(91,91,.48)+star(48,93,15)+l("M20 75 Q15 105 40 112",ACCENT,4)+p("M34 104 L51 112 L34 120Z",PALE)),
        ("Veiled guard with an obscured eye",shield(64,65,1.07)+eye(64,57,.71)+p("M30 72 Q64 60 98 72 L92 89 Q64 77 36 89Z",ACCENT)+l("M40 100 L64 111 L88 100",GOLD,3)),
        ("Void cleansing star in open crescent protection",crescent(57,62,1.25,-20)+cleanse_mark(70,62,.78)+star(103,24,8)+star(101,105,6)),
        ("Hollow armor pierced by an empty star",shield(64,63,1.09)+star(64,61,28,INK)+l("M64 19 L56 32 M70 90 L60 110",IVORY,4)+p("M21 87 L14 102 L31 100Z M106 31 L115 23 L114 40Z",ACCENT)),
        ("Oblivion rupture fractures an eclipse",c(64,64,40,INK,ACCENT,6)+crescent(62,61,1.05,12)+l("M72 9 L54 45 L74 57 L52 86 L60 120",INK,11)+l("M72 9 L54 45 L74 57 L52 86 L60 120",IVORY,3)+break_pieces()),
      ],
      "poison": [
        ("Venom dart with a suspended toxin drop",arrow(65,63,1.14,39)+drop(79,40,.59,39)+c(31,85,5,ACCENT)+c(19,101,3,PALE)),
        ("Toxic fangs dripping poison",fang(63,48,1.22)+drop(45,99,.32)+drop(85,90,.42)+c(24,67,4,PALE)),
        ("Fungal guard canopy with protective stalks",mushroom(64,49,1.03)+mushroom(27,86,.49,-14)+mushroom(99,86,.49,14)+l("M43 111 H85",IVORY,3)),
        ("Spore-filled shield and orbiting spores",shield(64,65,1.1)+c(53,51,8,ACCENT)+c(77,63,11,ACCENT)+c(54,83,6,PALE)+c(16,35,5,ACCENT)+c(111,94,5,ACCENT)),
        ("Virulent five-petal toxin bloom",leaf(64,33,.58)+leaf(38,55,.57,-68)+leaf(47,87,.57,-145)+leaf(83,87,.57,145)+leaf(91,55,.57,68)+c(64,63,13,PALE)+c(64,63,6,INK)+l("M64 96 V116",ACCENT,4)),
        ("Bursting miasma cloud with toxic nucleus",p("M23 91 C3 82 8 61 23 57 C9 35 32 17 48 29 C56 5 86 12 89 32 C111 22 127 47 109 63 C130 82 109 108 91 100 C72 118 44 114 37 100Z")+drop(64,62,.83)+c(39,49,5,INK)+c(91,79,4,INK)),
        ("Caustic syringe needle and toxin reservoir",arrow(66,64,1.38,31)+p("M38 65 L66 19 L87 32 L59 78Z",ACCENT)+l("M46 58 L57 65 M52 47 L63 54",INK,3)+drop(96,92,.35)),
        ("Parasitic hooked fang reclaiming toxin",fang(58,45,1.03,-12)+p("M87 68 C117 70 119 111 87 114 C67 115 57 100 64 86 C70 74 85 79 83 90 C72 83 74 100 87 99 C104 95 99 80 87 68Z")+drop(27,89,.35)),
        ("Venom focus flask above a tripod seal",p("M50 18 H78 V45 L98 78 Q105 94 88 98 H40 Q23 94 30 78 L50 45Z",ACCENT)+p("M45 67 Q60 59 74 68 Q83 73 89 68 L96 84 Q98 90 87 91 H41 Q31 90 35 81Z",INK)+star(64,64,12)+l("M41 109 H87 M64 99 V116",IVORY,3)),
        ("Antidote vial inside a cleansing ward",shield(64,64,1.04)+p("M55 34 H73 V52 L82 69 V88 H46 V69 L55 52Z",ACCENT)+l("M52 29 H76",IVORY,4)+star(64,72,15)),
        ("Corrosive bloom opening fractured armor",shield(64,77,.73,split=True)+leaf(64,29,.5)+leaf(37,43,.48,-62)+leaf(92,43,.48,62)+drop(64,46,.38)+c(24,77,4,ACCENT)+c(105,87,4,PALE)),
        ("Plague rupture with an exploded spore core",c(64,64,29,ACCENT)+drop(64,63,.7)+l("M39 38 L22 21 M89 39 L107 21 M39 89 L21 107 M90 89 L109 108 M29 64 H9 M99 64 H119",PALE,4)+c(20,19,8,ACCENT)+c(109,19,6,ACCENT)+c(19,109,6,ACCENT)+c(110,110,8,ACCENT)+l("M67 29 L56 56 L73 73 L60 100",INK,5)),
      ],
      "psychic": [
        ("Mind bolt emerging from a focused eye",eye(76,43,.82)+p("M59 61 L25 84 H46 L20 112 L75 75 H52Z",ACCENT)+star(103,89,8)),
        ("Astral palm with an inward seeing sigil",palm(63,64,1.13)+orbit(64,70,1.1,-29)+star(20,25,8)+star(109,104,7)),
        ("Clairvoyant eye above a three-star arc",eye(64,49,1.17)+l("M24 93 Q64 117 104 93",ACCENT,4)+star(64,94,13)+star(29,94,7)+star(99,94,7)+l("M64 12 V22",IVORY,3)),
        ("Psychic shield with nested mind triangles",shield(64,63,1.08)+p("M64 35 L87 79 H41Z","none",ACCENT,3)+eye(64,62,.5)+l("M18 41 L10 64 L18 86 M110 41 L118 64 L110 86",GOLD,3)),
        ("Fractured mind eye across a jagged fault",eye(64,62,1.2)+l("M68 11 L54 42 L73 54 L52 84 L66 117",INK,10)+l("M68 11 L54 42 L73 54 L52 84 L66 117",IVORY,3)+star(22,27,7)+star(106,104,7)),
        ("Astral singularity with converging orbital stars",c(64,64,20,INK,ACCENT,6)+orbit(64,64,1.11,27)+orbit(64,64,1.11,-48)+orbit(64,64,1.11,92)+star(33,23,12)+star(107,74,10)+star(40,108,9)),
        ("Thought needle through a psychic eye lens",arrow(64,62,1.36,28)+eye(69,47,.83,-28)+l("M21 81 L30 69 M37 108 L47 96",ACCENT,4)),
        ("Essence palm collecting a returning astral star",palm(60,53,.95)+star(86,94,18)+l("M19 79 C11 102 31 118 56 112",ACCENT,4)+p("M46 105 L64 109 L51 122Z",PALE)),
        ("Mindguard temple surrounding an inner eye",p("M21 51 L64 17 L107 51Z",PALE)+p("M26 57 H40 V96 H26Z M88 57 H102 V96 H88Z",ACCENT)+l("M17 106 H111",IVORY,4)+eye(64,68,.55)+star(64,92,8)),
        ("Lucid ward with clear eye and purifying stars",shield(64,65,1.03)+eye(64,61,.69)+star(64,25,15)+star(33,101,8)+star(97,101,8)+l("M19 53 Q8 67 19 83 M109 53 Q120 67 109 83",ACCENT,3)),
        ("Fractured armor held within psychic brackets",shield(64,62,.91,split=True)+l("M31 25 H18 V104 H31 M97 25 H110 V104 H97",ACCENT,4)+star(64,112,8)),
        ("Reality break splits a warped astral portal",p("M31 22 L103 30 L96 105 L22 97Z","none",ACCENT,5)+p("M42 37 L87 44 L82 88 L37 82Z","none",IVORY,2.5)+l("M73 7 L54 43 L76 60 L49 91 L59 122",INK,12)+l("M73 7 L54 43 L76 60 L49 91 L59 122",IVORY,4)+break_pieces()),
      ],
    }


def parse_catalog() -> list[dict]:
    originals = CATALOG.read_text(encoding="utf-8")
    variants = VARIANTS.read_text(encoding="utf-8")
    element_source = ELEMENT_SOURCE.read_text(encoding="utf-8")
    elements = re.findall(r"MapElement\.(\w+)", element_source.split("});",1)[0])
    if len(elements) != 10 or len(set(elements)) != 10:
        raise ValueError("Expected ten distinct elements in the immutable catalog")
    def rows(text):
        block = text.split("string[][] names =",1)[1].split("};",1)[0]
        return [re.findall(r'"([^"]+)"', row) for row in re.findall(r"new\[\]\s*\{([^}]+)\}", block)]
    base_names, variant_names = rows(originals), rows(variants)
    if len(base_names) != 10 or len(variant_names) != 10 or any(len(r) != 6 for r in base_names+variant_names):
        raise ValueError("Expected six base and six variant names for each of ten elements")
    # Fail closed if catalog semantics change rather than silently mislabel art.
    for required in (
        "SkillRole Role => UnlockLevel >= 40 ? SkillRole.Ultimate : (SkillRole)Kind",
        "i == 1 ? SkillKind.Direct : i == 2 ? SkillKind.Buff : i == 3 ? SkillKind.Shield : i == 4 ? SkillKind.Debuff : SkillKind.Ranged",
        "i == 4 ? 10 : i == 5 ? 40 : 1",
    ):
        if required not in originals:
            raise ValueError("BattleSkill role/kind semantics changed; review this generator before regenerating")
    if "SkillKind kind = skills[i].Kind" not in variants or "(SkillBehavior)(i + 1)" not in variants:
        raise ValueError("Variant role/behavior semantics changed; review artwork mapping")
    behavior_enum = re.search(r"enum SkillBehavior\s*\{([^}]+)\}", originals).group(1)
    if tuple(x.strip() for x in behavior_enum.split(',')) != ("Standard",)+BEHAVIORS:
        raise ValueError("Behavior enum changed")
    results=[]
    for ei, element in enumerate(elements):
        for variant, names in ((False, base_names[ei]), (True, variant_names[ei])):
            for ri, name in enumerate(names):
                status = ("Empower", "Focus", "Guard")[ei%3] if ri == 2 else "Poison" if ri == 4 and element == "Poison" else "Weaken" if ri == 4 else "None"
                if variant:
                    status = ("Guard" if status == "Focus" else "Focus") if ri == 2 else "Sunder" if ri == 4 else "None"
                results.append({"skillId": element.lower()+"-"+name.lower().replace(" ","-"),
                    "displayName":name,"element":element,"elementDisplayName":"Land" if element=="Grass" else element,
                    "role":ROLES[ri],"kind":"Ranged" if ri==5 else ROLES[ri],
                    "behavior":BEHAVIORS[ri] if variant else "Standard","status":status,
                    "variant":variant,"catalogPositionWithinElement":ri+(6 if variant else 0),
                    "unlockLevel":(20 if variant else 10) if ri==4 else (80 if variant else 40) if ri==5 else 1})
    if len(results) != 120 or len({s["skillId"] for s in results}) != 120:
        raise ValueError("Expected 120 unique skill identifiers")
    return results


def role_crest(role: str) -> str:
    marks = {
      "Ranged": arrow(0,0,.27,36),
      "Direct": p("M-9 7 L-1 -7 L3 -1 L7 -10 L11 -7 L3 9Z",PALE),
      "Buff": p("M0 -12 L11 0 H4 V10 H-4 V0 H-11Z",PALE),
      "Shield": shield(0,-2,.27),
      "Debuff": p("M-10 -7 L0 -11 L10 -7 L7 6 L0 11 L-7 6Z","none",IVORY,2)+l("M3 -9 L-3 -1 L3 2 L-2 10",IVORY,2),
      "Ultimate": star(0,0,12)+c(0,0,3,INK),
    }
    return at(c(0,0,17,INK,GOLD,1.6)+marks[role],128,221)


def source_for(skill: dict, art: tuple[str,str]) -> str:
    key=skill["element"].lower()
    element_key="land" if key=="grass" else key
    color, element_glyph=kit.ELEMENTS[element_key]
    # The structural medallion matches the original UI kit. Its subdued edge
    # gives the per-ability glyph most of the contrast and visual area.
    body = c(128,131,117,"#020813") + c(128,128,117,"url(#navy)",GOLD,2.5)
    body += c(128,128,109,"none",color,1.2)+c(128,128,102,INK)
    body += l("M39 81 A102 102 0 0 1 90 35 M166 35 A102 102 0 0 1 217 81",GOLD,1.4)
    body += l("M38 175 A103 103 0 0 0 99 224 M157 224 A103 103 0 0 0 218 175",GOLD,1.4)
    body += kit.diamond(14,128,4,IVORY)+kit.diamond(242,128,4,IVORY)
    body += at(art[1],43.52,44,1.32)
    body += c(128,29,17,INK,GOLD,1.2)
    body += at(element_glyph,112,12,.25)
    body += role_crest(skill["role"])
    # Two chevrons distinguish tactical variants without replacing their own
    # named glyph or the six role symbols with a generic ordinal code.
    if skill["variant"]:
        body += l("M97 226 L103 221 L97 216 M159 226 L153 221 L159 216",color,2)
    title=f'{skill["displayName"]} — {skill["elementDisplayName"]} {skill["role"]}; {skill["behavior"]}'
    doc=kit.svg(SIZE,SIZE,'<title>'+title+'</title><desc>'+art[0]+'</desc>'+body,color)
    return doc.replace('</defs>', '<linearGradient id="skillShield" x1="0" y1="0" x2="0" y2="1"><stop stop-color="#2C4056"/><stop offset="1" stop-color="#0C1422"/></linearGradient></defs>')


def render(source: Path, dest: Path, renderer: str) -> bytes:
    if renderer == "inkscape":
        subprocess.run(["inkscape",str(source),"--export-type=png",f"--export-filename={dest}",
                        f"--export-width={SIZE}",f"--export-height={SIZE}"],check=True,stdout=subprocess.DEVNULL,stderr=subprocess.PIPE)
    else:
        import cairosvg
        cairosvg.svg2png(url=str(source),write_to=str(dest),output_width=SIZE,output_height=SIZE)
    with Image.open(dest) as im:
        data=io.BytesIO();im.convert("RGBA").save(data,format="PNG",optimize=True)
        return data.getvalue()


def safe_write(path: Path, content: str | bytes, owned: set[Path]) -> None:
    if path.exists() and path not in owned:
        raise RuntimeError(f"Refusing to replace unowned file: {path}")
    path.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=HERE,prefix=".rune-write-",delete=False) as temp:
        temp.write(content.encode("utf-8") if isinstance(content,str) else content)
        staged=Path(temp.name)
    staged.replace(path);owned.add(path)


def folder_meta(owned: set[Path]) -> None:
    meta=Path(str(DEST)+".meta")
    if not meta.exists():
        safe_write(meta,f"fileFormatVersion: 2\nguid: {kit.guid(DEST)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n",owned)


def preview_font(size: int):
    font=Path("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf")
    return ImageFont.truetype(str(font),size) if font.exists() else ImageFont.load_default()


def previews(assets: list[dict],owned: set[Path]) -> None:
    cw,ch=178,210
    for page,out in enumerate(PREVIEWS):
        sheet=Image.new("RGB",(12*cw+56,5*ch+157),INK)
        draw=ImageDraw.Draw(sheet)
        draw.text((28,20),"AEVARETH  /  ORIGINAL SKILL RUNES",font=preview_font(25),fill=IVORY)
        draw.text((28,57),"120 distinct ability glyphs · Six role crests · Transparent PNG + editable SVG · Asset review, not a Unity screenshot",font=preview_font(15),fill="#ACB6C6")
        for col in range(12):
            label=("BASE / " if col<6 else "TACTIC / ")+ROLES[col%6].upper()
            draw.text((28+col*cw,96),label,font=preview_font(12),fill=GOLD)
        for i,a in enumerate(assets[page*60:(page+1)*60]):
            x=28+(i%12)*cw;y=126+(i//12)*ch
            draw.rounded_rectangle((x,y,x+cw-10,y+ch-11),radius=9,fill="#18243A",outline="#394459",width=1)
            with Image.open(ROOT/a["path"]) as im:
                thumb=im.convert("RGBA");thumb.thumbnail((153,153),Image.Resampling.LANCZOS)
                sheet.paste(thumb,(x+7,y+6),thumb)
            label=a["skill"]["displayName"]
            font=preview_font(12)
            if draw.textlength(label,font=font)>cw-20:
                words=label.split();cut=max(1,len(words)//2)
                lines=[" ".join(words[:cut])," ".join(words[cut:])]
            else:lines=[label]
            for li,line in enumerate(lines):
                draw.text((x+8,y+159+li*14),line,font=font,fill=IVORY)
            if len(lines)==1:
                draw.text((x+8,y+176),a["skill"]["elementDisplayName"]+" · "+a["skill"]["behavior"],font=preview_font(10),fill="#ACB6C6")
        data=io.BytesIO();sheet.save(data,format="PNG",optimize=True);safe_write(out,data.getvalue(),owned)


def validate(data: dict) -> dict:
    issues=[]; hashes=set(); guids=set(); masks=set()
    expected={s["skillId"]:s for s in parse_catalog()}
    all_art=glyphs()
    for a in data.get("assets",[]):
        sid=a.get("skill",{}).get("skillId");name=a.get("id")
        if sid not in expected or a.get("skill") != expected[sid]:
            issues.append(f"{name}: unknown or stale catalog semantics");continue
        skill=expected[sid];png=ROOT/a["path"];src=ROOT/a["source"];meta=Path(str(png)+".meta")
        if not png.exists() or not src.exists() or not meta.exists():
            issues.append(f"{name}: missing PNG, SVG or importer");continue
        if a["path"]!=kit.relative(DEST/f"rune_{sid}.png") or a["source"]!=kit.relative(SOURCES/f"rune_{sid}.svg"):
            issues.append(f"{name}: incorrect output or source path")
        if kit.digest(png)!=a["sha256"] or kit.digest(src)!=a["sourceSha256"] or kit.digest(meta)!=a["metaSha256"]:
            issues.append(f"{name}: hash mismatch")
        ElementTree.parse(src)
        authored=source_for(skill,all_art[skill["element"].lower()][skill["catalogPositionWithinElement"]])
        if authored != src.read_text(encoding="utf-8"):
            issues.append(f"{name}: source differs from generator")
        with Image.open(png) as im:
            if im.mode!="RGBA" or im.size!=(SIZE,SIZE):issues.append(f"{name}: expected 256×256 RGBA")
            alpha=im.getchannel("A");bounds=alpha.getbbox()
            if alpha.getextrema()!=(0,255) or not bounds or min(bounds[:2])<5 or max(bounds[2:])>251:
                issues.append(f"{name}: missing visible content or transparent gutter")
            # Central grayscale glyph hash catches reuse even if color, rim or
            # element badges changed. This is a uniqueness check, not a claim
            # of perceptual accessibility or native UI readability.
            center=im.crop((43,45,213,197)).convert("L")
            mask=hashlib.sha256(center.tobytes()).hexdigest()
            if mask in masks:issues.append(f"{name}: repeated central grayscale glyph")
            masks.add(mask)
        if a["sha256"] in hashes:issues.append(f"{name}: duplicate PNG")
        hashes.add(a["sha256"])
        expected_meta=kit.texture_meta(png,dict.fromkeys(("left","bottom","right","top"),0))
        if meta.read_text()!=expected_meta:issues.append(f"{name}: importer differs from expected single Sprite settings")
        if a["guid"]!=kit.guid(png) or a["guid"] in guids:issues.append(f"{name}: invalid or duplicate stable GUID")
        if a.get("spriteFileId")!=21300000:issues.append(f"{name}: wrong single Sprite fileID")
        guids.add(a["guid"])
    skill_ids=[a.get("skill",{}).get("skillId") for a in data.get("assets",[])]
    if len(skill_ids)!=120 or set(skill_ids)!=set(expected):issues.append("Catalog coverage must be exactly 120 distinct skill IDs")
    extras=sorted(p.name for p in DEST.glob("*.png") if p.name not in {f"rune_{s}.png" for s in expected})
    if extras:issues.append("Unexpected PNGs in dedicated skill folder: "+", ".join(extras))
    for source in data.get("catalogSources",[]):
        if kit.digest(ROOT/source["path"])!=source["sha256"]:issues.append("Catalog source changed: "+source["path"])
    for preview in data.get("previews",[]):
        with Image.open(ROOT/preview) as im:im.verify()
    return {"schemaVersion":1,"result":"passed" if not issues else "failed","spriteCount":len(skill_ids),
        "editableSvgCount":len(skill_ids),"uniquePngHashes":len(hashes),"uniqueCentralGrayscaleGlyphs":len(masks),
        "uniqueSpriteGuids":len(guids),"roleCounts":dict(Counter(a["skill"]["role"] for a in data.get("assets",[]))),
        "checks":["Exact 120-skill C# catalog coverage, IDs, kinds, roles, behaviors and statuses",
                  "256×256 decoded RGBA PNGs, visible alpha and transparent gutter",
                  "Parsed editable SVGs match freshly reconstructed per-ability source",
                  "PNG, SVG and importer SHA-256; unique PNG and central grayscale hashes",
                  "Stable UUID5 GUIDs, single Sprite fileID 21300000, sRGB, clamp, alpha, no mipmaps",
                  "Contact-sheet decoding and canonical C# input digests"],
        "problems":issues,"notValidated":["Unity Editor import, SpriteAtlas packing or native rendering",
                 "In-game display size, contrast, localization or final artistic acceptance"]}


def ownership() -> set[Path]:
    owned=set()
    if MANIFEST.exists():
        old=json.loads(MANIFEST.read_text())
        if old.get("generator")!=kit.relative(Path(__file__)):
            raise RuntimeError("Existing skill manifest is not owned by this generator")
        owned.update((MANIFEST,REPORT,REPRO_REPORT,*PREVIEWS))
        for a in old.get("assets",[]):
            owned.update((ROOT/a["path"],ROOT/a["source"],Path(str(ROOT/a["path"])+".meta")))
    return owned


def repro_check(data: dict,renderer: str) -> dict:
    issues=[];art=glyphs();skills={s["skillId"]:s for s in parse_catalog()}
    with tempfile.TemporaryDirectory(prefix="aevareth-rune-repro-") as temp:
        folder=Path(temp)
        for a in data["assets"]:
            skill=skills[a["skill"]["skillId"]]
            doc=source_for(skill,art[skill["element"].lower()][skill["catalogPositionWithinElement"]])
            src=folder/(a["id"]+".svg");out=folder/(a["id"]+".png");src.write_text(doc)
            png=render(src,out,renderer)
            if hashlib.sha256(png).hexdigest()!=a["sha256"]:issues.append(a["id"]+": PNG regeneration differs")
            if hashlib.sha256(doc.encode()).hexdigest()!=a["sourceSha256"]:issues.append(a["id"]+": SVG regeneration differs")
            meta=kit.texture_meta(ROOT/a["path"],a["nineSliceBorders"])
            if hashlib.sha256(meta.encode()).hexdigest()!=a["metaSha256"]:issues.append(a["id"]+": importer regeneration differs")
    return {"schemaVersion":1,"result":"passed" if not issues else "failed","renderer":renderer,
            "spriteCount":len(data["assets"]),"checks":["Fresh temporary SVG source, PNG render and importer bytes match all 120 delivered SHA-256 values"],
            "problems":issues,"scope":"File reproducibility only; no Unity import or runtime test"}


def main() -> None:
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--validate-only",action="store_true")
    parser.add_argument("--repro-check",action="store_true")
    parser.add_argument("--renderer",choices=("inkscape","cairosvg"),default="inkscape")
    args=parser.parse_args();owned=ownership()
    if args.validate_only:
        report=validate(json.loads(MANIFEST.read_text()));print(json.dumps(report,indent=2));raise SystemExit(bool(report["problems"]))
    if args.renderer=="inkscape" and not shutil.which("inkscape"):
        raise RuntimeError("Inkscape is required for the selected renderer")
    if args.repro_check:
        report=repro_check(json.loads(MANIFEST.read_text()),args.renderer)
        safe_write(REPRO_REPORT,json.dumps(report,indent=2)+"\n",owned)
        print(json.dumps(report,indent=2));raise SystemExit(bool(report["problems"]))
    catalog=parse_catalog();art=glyphs();assets=[]
    if set(art)!={s["element"].lower() for s in catalog} or any(len(v)!=12 for v in art.values()):
        raise ValueError("Exactly twelve original art compositions per element are required")
    if args.renderer=="inkscape":
        version=subprocess.run(["inkscape","--version"],check=True,capture_output=True,text=True).stdout.strip()
    else:
        import cairosvg
        version=cairosvg.__version__
    with tempfile.TemporaryDirectory(prefix="aevareth-skill-runes-") as temp:
        temp=Path(temp)
        for skill in catalog:
            identifier="rune_"+skill["skillId"]
            src=SOURCES/(identifier+".svg");out=DEST/(identifier+".png");meta=Path(str(out)+".meta")
            artwork=art[skill["element"].lower()][skill["catalogPositionWithinElement"]]
            safe_write(src,source_for(skill,artwork),owned)
            safe_write(out,render(src,temp/(identifier+".png"),args.renderer),owned)
            borders=dict.fromkeys(("left","bottom","right","top"),0)
            safe_write(meta,kit.texture_meta(out,borders),owned)
            assets.append({"id":identifier,"path":kit.relative(out),"source":kit.relative(src),
                "dimensions":{"width":SIZE,"height":SIZE},"category":"Icons/Skills","nineSliceBorders":borders,
                "guid":kit.guid(out),"spriteFileId":21300000,"sha256":kit.digest(out),"sourceSha256":kit.digest(src),
                "metaSha256":kit.digest(meta),"skill":skill,"glyphDescription":artwork[0],"provenance":PROVENANCE,
                "usage":"Exact existing skill rune replacement. Use as a white-tinted uGUI Image; preserve aspect. Bottom crest denotes skill role; top sigil denotes element."})
    folder_meta(owned);previews(assets,owned)
    data={"schemaVersion":1,"name":"Aevareth Original Skill Runes","generator":kit.relative(Path(__file__)),
          "renderer":args.renderer,"generationEnvironment":{"python":sys.version.split()[0],"pillow":PILLOW_VERSION,"renderer":version},
          "guidNamespace":str(kit.NAMESPACE),"catalogSources":[{"path":kit.relative(p),"sha256":kit.digest(p)} for p in (CATALOG,VARIANTS,ELEMENT_SOURCE)],
          "roleCrests":{"Ranged":"arrow","Direct":"claw","Buff":"upward crest","Shield":"shield","Debuff":"fractured seal","Ultimate":"four-point star"},
          "importStatus":"Pending Unity Editor import and in-game review","provenance":PROVENANCE,"assets":assets,"audio":[],
          "previews":[kit.relative(p) for p in PREVIEWS]}
    safe_write(MANIFEST,json.dumps(data,indent=2)+"\n",owned)
    report=validate(data);safe_write(REPORT,json.dumps(report,indent=2)+"\n",owned)
    print(json.dumps({"manifest":kit.relative(MANIFEST),**report},indent=2));raise SystemExit(bool(report["problems"]))


if __name__=="__main__":main()
