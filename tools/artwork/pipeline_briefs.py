"""Write the Codex CLI image briefs (atlas-brief.txt, rune-brief.txt) for pipeline skills from their frame-by-frame direction.

    python -I tools/artwork/pipeline_briefs.py ice-glacier-needle [more ids]

Each brief asks the Codex CLI built-in image tool for one transparent PNG saved in the working directory. The 16-frame row
contract follows docs/skill-production-pipeline.md; the per-frame direction below is the skill's own choreography.
"""
import json
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SPECS = REPO / 'Assets/_Aevareth_Monster_Realm/Data/Adventure/Skills/Pipeline/skill-production-specs.json'
PALETTE = {
    'Land': 'moss green, bark brown, amber sap and stone grey', 'Air': 'pale sky cyan, white wind ribbons and silver edges',
    'Electric': 'electric yellow, white-hot cores and indigo outlines', 'Fire': 'ember orange, crimson cores, golden sparks and soot',
    'Ice': 'glacier blue, white frost, cyan facets and deep navy outlines', 'Water': 'ocean blue, foam white, teal currents and deep navy outlines',
    'Dark': 'violet shadow, ink black, lilac edges and faint crimson', 'Light': 'warm gold, ivory radiance and soft rose edges',
    'Poison': 'acid lime, plum-violet, emerald droplets and ivory highlights', 'Psychic': 'magenta, violet rings, pearl white and prismatic edges',
}

# Per skill: four rows of four frame descriptions, and the rune's centre motif.
DIRECTION = {
    'ice-glacier-needle': ([
        'frame 1 a faint ring of cold vapour wisps; frame 2 the vapour condenses into a small pale crystal seed; frame 3 a short icicle needle grows from the seed, pointing RIGHT; frame 4 a long slender glacier-blue icicle needle fully grown, pointing RIGHT, with a few frost motes around it',
        'the same long icicle needle flying perfectly straight to the RIGHT, a thin white frost line trailing to the LEFT; each frame varies the frost trail length and a tiny glint along the needle; compact and centred',
        'frame 9 the needle tip pierces the centre with a sharp small white-blue impact star; frame 10 the needle shatters into angular crystal shards bursting outward to the right; frame 11 a brittle frost bloom of jagged ice crystals with shards flying; frame 12 the frost bloom cracking apart, fewer shards',
        'frame 13 scattered angular crystal fragments; frame 14 smaller melting fragments with tiny water droplets and large gaps; frame 15 a few droplets and two tiny glints; frame 16 almost empty: three faint frost motes'],
        'one long slender glacier-blue icicle needle angled from lower left to upper right, a thin white frost line behind it and a small star of shattering frost at its tip'),
    'light-sunpierce-ray': ([
        'frame 1 a small warm gold point of light; frame 2 two thin concentric lensing rings around the point; frame 3 three rings tightening around a brighter core; frame 4 a bright compact core inside tightly focused rings, a short beam stub pointing RIGHT',
        'a needle-thin straight golden-ivory ray heading RIGHT with a crisp bright tip and a soft rose edge, short lens rings along its length; each frame varies the ring positions and the tip glint; no huge bloom',
        'frame 9 the ray tip strikes the centre and opens a small sharp four-pointed star flare; frame 10 the star flare at full size with fine radial light needles; frame 11 the star folding inward with a thin pin-through line continuing right; frame 12 a fading smaller star',
        'frame 13 the star breaks into drifting motes of light; frame 14 fewer motes with large gaps; frame 15 three soft motes; frame 16 almost empty: two faint glints'],
        'a single needle-thin golden ray piercing through two concentric lens rings and ending in a small four-pointed star flare'),
    'water-tidal-hammerfin': ([
        'frame 1 a low curl of foam around an open centre; frame 2 a small wave rising beneath the open centre; frame 3 a taller curling wave with spray, open centre above it for the caster; frame 4 a full surfable wave crest under the open centre, leaning RIGHT',
        'a surfing wave crest and spray streaming LEFT behind an open centre, moving RIGHT; not a detached projectile; each frame varies the curl and spray; compact diagonal momentum',
        'frame 9 a heavy tail-shaped slam of water striking the centre from above with a sharp splash core; frame 10 a wide crown splash bursting outward and right; frame 11 the splash falling with big droplets; frame 12 droplets and foam settling',
        'frame 13 a receding wave sliding LEFT back home with a few droplets flowing left; frame 14 smaller receding foam; frame 15 thin foam ripples and two droplets; frame 16 almost empty: three faint droplets'],
        'a curling ocean wave with a powerful fin-shaped tail slamming down into a crown of white spray'),
    'air-swiftwing-rush': ([
        'frame 1 a faint swirl of thin air ribbons around an open centre; frame 2 the ribbons tighten low to the ground; frame 3 pressure lines compress around the open centre; frame 4 crisp wind blades poised, leaning RIGHT',
        'two passes of motion: frames 5-6 a low horizontal sweep of silver-cyan speed streaks and two faint translucent afterimage outlines of motion (abstract streaks, not a creature) heading RIGHT; frames 7-8 a rising diagonal streak curving upward to the RIGHT',
        'frame 9 a sharp crossed slash of wind at the centre; frame 10 a second rising slash arc with a burst of pressure; frame 11 wind ribbons and leaf-like air shards scattering right and up; frame 12 thinning ribbons',
        'frame 13 a spiralling return trail curling LEFT and down; frame 14 a thinner spiral; frame 15 two short curls; frame 16 almost empty: three faint wisps'],
        'two crossed silver-cyan wind blades, one low and one rising, with a curling speed spiral behind them'),
    'psychic-foresight-palm': ([
        'frame 1 a faint magenta ring; frame 2 a thin violet reticle ring with four small marks appearing slightly to the RIGHT; frame 3 a brighter double ring marking a future spot; frame 4 a clear glowing foresight reticle with pearl highlights, offset RIGHT of centre',
        'a smooth gliding trail of violet distortion ripples flowing RIGHT behind an open centre, no footsteps, a faint reticle ahead; not a detached projectile; each frame varies the ripple spacing',
        'frame 9 an open-palm-shaped burst of psychic force at the centre inside the reticle; frame 10 the reticle snapping shut with a ring of prismatic force; frame 11 the force ring expanding with violet shards; frame 12 a thinner expanding ring',
        'frame 13 the force ring fading into soft violet ripples; frame 14 faint ripples with large gaps; frame 15 two thin arcs; frame 16 almost empty: three pearl motes'],
        'an open-palm sigil of violet force striking the centre of a glowing foresight reticle ring'),
}


def brief(skill, kind):
    spec = SPECS_BY_ID[skill]
    rows, motif = DIRECTION[skill]
    palette = PALETTE[spec['element']]
    name = spec['name'].upper()
    if kind == 'atlas':
        lines = [f'Row {i + 1}, frames {i * 4 + 1}-{i * 4 + 4} "{spec["tracks"][i]}": {rows[i]}.' for i in range(4)]
        return ('Use your built-in image generation tool to create ONE image, then save it as a PNG file named atlas-source.png in the '
                'current working directory. Do not write code, do not edit other files, do not draw it yourself programmatically.\n\n'
                f'Image brief. Use case: stylized-concept. Asset type: production 16-frame VFX animation sprite atlas for a 2D anime-fantasy '
                f'monster RPG, {spec["category"].upper()} {spec["element"]} skill "{name}". Square image, REAL TRANSPARENT alpha background. '
                'EXACTLY 4 columns x 4 rows of 16 equal square cells, read left to right, top to bottom. No grid lines, borders, text, letters, '
                'numbers or labels. Every effect is centred in its own cell with at least 15% fully transparent margin; NO pixel crosses a cell '
                f'edge. Original hand-painted crisp game illustration with bold dark contours, palette {palette}; clean readable silhouettes, '
                'minimal glow, no blur haze. These are effects only: never draw a monster, creature, character, hand, face, weapon, scenery or '
                'ground.\n\n' + '\n\n'.join(lines) + '\n\nSame rendering style, scale and palette in all 16 frames. Exact transparency '
                'everywhere outside the painted effects: no background colour, haze, fog, vignette or checkerboard pattern.\n')
    return ('Use your built-in image generation tool to create ONE image, then save it as a PNG file named rune-source.png in the current '
            'working directory. Do not write code, do not edit other files, do not draw it yourself programmatically.\n\n'
            f'Image brief. Use case: stylized-concept. Asset type: original circular skill rune icon for a polished anime-fantasy 2D monster '
            f'RPG, "{name}", a {spec["element"]} {spec["category"].lower()} skill. Square image with genuine transparent alpha outside one '
            'perfectly round disk; transparent corners; circle diameter about 82% of the canvas. A narrow ornate aged-gold rim surrounds solid '
            f'enamel in {palette}. Centre motif: {motif}. Rich hand-painted fantasy game illustration, crisp contours, a clean silhouette that '
            'reads at 64 pixels, controlled glow. No creature, face, character, text, numbers, letters, watermark, square panel, scenery or '
            'checkerboard. Opaque enamel within the rune, exact transparency beyond its rim.\n')


SPECS_BY_ID = {s['productionId']: s for s in json.loads(SPECS.read_text(encoding='utf-8'))['skills']}

if __name__ == '__main__':
    for skill in sys.argv[1:]:
        folder = REPO / SPECS_BY_ID[skill]['artSource']
        for kind in ('atlas', 'rune'):
            (folder / (kind + '-brief.txt')).write_text(brief(skill, kind), encoding='utf-8', newline='\n')
        print('Wrote briefs for', skill)
