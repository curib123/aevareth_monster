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
    'fire-flarecaster-salvo': ([
        'frame 1 a faint ring of heat shimmer; frame 2 a small ember core inside the shimmer; frame 3 three small fireballs forming in a staggered arc; frame 4 three bright fireballs hovering in a staggered rising arc',
        'three fireballs in a fountain arc: frames 5-6 rising in staggered heights with short flame tails trailing down-LEFT; frames 7-8 hanging at the apex then tipping over to descend to the RIGHT; compact and centred',
        'frame 9 the first fireball lands with a small ember splash; frame 10 the second lands with a bigger burst; frame 11 the third lands, three overlapping ember bursts with heat streaks; frame 12 the bursts collapsing into glowing embers',
        'frame 13 loose embers floating upward; frame 14 fewer rising embers with large gaps; frame 15 three faint embers and a wisp of soot; frame 16 almost empty: two tiny sparks'],
        'three fireballs arcing in a fountain over a single burst of embers'),
    'light-radiant-lance-charge': ([
        'frame 1 a soft gold glow ring around an open centre; frame 2 brighter radiant petals around the open centre; frame 3 light lines converging into a lance shape forming around the open centre, pointing RIGHT; frame 4 a solid ivory-gold lance of light forming, pointing RIGHT',
        'a long lance of pure light streaking RIGHT with a crisp tip and a gold streak trailing LEFT, not a thrown spear: the charging caster made of light; each frame varies the streak length and tip glint',
        'frame 9 the lance tip punching through a cracking pane of light with a sharp star; frame 10 the pane shattering into angular light shards bursting right; frame 11 shards scattering with a radiant ring; frame 12 thinning shards and ring',
        'frame 13 an expanding ring of light dust; frame 14 a fainter ring with large gaps; frame 15 a few motes of light dust; frame 16 almost empty: three faint gold motes'],
        'a radiant lance of light piercing through a shattering pane of light'),
    'electric-chainspark-lash': ([
        'frame 1 one small crackling yellow mote; frame 2 two motes; frame 3 three motes in a triangle with tiny static; frame 4 three bright motes linked by thin branching sparks',
        'a jagged spark relaying from mote to mote and lashing RIGHT: frames 5-6 the spark jumps between the three motes; frames 7-8 a branching whip of lightning extends RIGHT from the lead mote; compact',
        'frame 9 the first branching arc strike at the centre with a small white-hot flash; frame 10 a second arc striking slightly higher; frame 11 a third arc and branching sparks scattering right; frame 12 fading sparks',
        'frame 13 the three motes popping into small sparks; frame 14 two fading pops; frame 15 a few static flecks; frame 16 almost empty: two faint sparks'],
        'three glowing motes in a triangle joined by a branching lightning whip'),
    'dark-gloomshard-spread': ([
        'frame 1 a pool of violet shadow; frame 2 the shadow splitting into two tendrils; frame 3 three shadow tendrils curling up; frame 4 three sharp shadow shards rising from the pool',
        'three ink-black violet-edged shards: frames 5-6 fanning wide outward; frames 7-8 curving back inward and converging toward the RIGHT; each with a short lilac trail',
        'frame 9 the first shard strikes the centre with a dark burst; frame 10 the second strikes with lilac fragments; frame 11 the third strikes and a ring of shadow fragments bursts; frame 12 fading fragments',
        'frame 13 dark flecks sinking downward; frame 14 fewer flecks with large gaps; frame 15 two faint flecks and a lilac wisp; frame 16 almost empty: three tiny violet motes'],
        'three violet-edged shadow shards fanning out and converging on one point'),
    'poison-toxic-spore-rain': ([
        'frame 1 two small spore puffs; frame 2 a cluster of pale green spores rising; frame 3 a drifting spore cloud with plum specks; frame 4 a fuller spore cloud drifting RIGHT',
        'a compact toxic spore cloud drifting along an arc to the RIGHT, small spores trailing LEFT; frames 7-8 the cloud gathering and darkening, ready to burst',
        'frame 9 the cloud pops in a soft green burst with falling droplets; frame 10 a second pop with acid rain streaks; frame 11 a third pop and toxic droplets raining down; frame 12 thinning rain',
        'frame 13 spores settling downward; frame 14 a few spores and droplets; frame 15 two faint spores; frame 16 almost empty: three tiny lime motes'],
        'a toxic spore cloud raining acid-green droplets'),
    'air-featherfan-flurry': ([
        'frame 1 two silver feathers lifting; frame 2 a fan of three feathers; frame 3 four feathers spreading in a fan; frame 4 four razor feathers poised in a wide fan pointing RIGHT',
        'four razor feathers on boomerang arcs: frames 5-6 curving outward from the fan; frames 7-8 bending back inward toward the RIGHT, each with a thin cyan wind trail',
        'frame 9 the first feather strikes on the left with a small wind cut; frame 10 the second strikes centre-left; frame 11 the third and fourth strike left to right with crossing wind cuts; frame 12 fading cuts',
        'frame 13 the feathers unspinning into one curling wind ribbon; frame 14 a thinner ribbon; frame 15 a faint curl; frame 16 almost empty: two drifting wisps'],
        'four razor feathers fanning out on curving boomerang arcs'),
    'water-riptide-lance': ([
        'frame 1 a small swirl of water; frame 2 a whirlpool spinning; frame 3 the whirlpool stretching upward into a spiral; frame 4 a spiralling spear of water forming, pointing RIGHT',
        'a corkscrew spear of water drilling RIGHT with a spiral of droplets trailing LEFT; each frame varies the spiral phase; compact',
        'frame 9 the spear tip drilling into the centre with a tight splash; frame 10 a spiral burst of water; frame 11 a ring of droplets bursting outward; frame 12 droplets falling',
        'frame 13 droplet rain falling; frame 14 fewer droplets; frame 15 two droplets and a small ripple; frame 16 almost empty: three faint droplets'],
        'a spiralling corkscrew spear of water drilling forward'),
    'grass-thornspire-barrage': ([
        'frame 1 a small green seed pod; frame 2 two swelling pods; frame 3 three swelling seed pods with sprouting thorns; frame 4 three sharp thorn spikes ready in a fan, pointing RIGHT',
        'three bark-brown thorn spikes flying in a widening fan to the RIGHT (upper, middle, lower), each with a short leaf trail; each frame varies the spread',
        'frame 9 the first spike strikes with a burst of leaves; frame 10 the second strikes; frame 11 the third strikes and three thorn stalks stick up; frame 12 the stalks swaying',
        'frame 13 the stalks crumbling into dry leaves and soil; frame 14 drifting leaves; frame 15 two leaves and soil specks; frame 16 almost empty: three tiny leaves'],
        'three thorn spikes flying in a widening fan from a seed pod'),
    'dark-wraithstep-slash': ([
        'frame 1 a thin violet outline glow around an open centre; frame 2 darkening smoke edges around the open centre; frame 3 a puff of black smoke swallowing the centre; frame 4 a dense smoke puff with lilac wisps',
        'a low streak of shadow smoke sliding RIGHT along the ground, ink black with violet edges, wisps trailing LEFT; not a projectile; each frame varies the streak length',
        'frame 9 two crescent claw slashes of shadow crossing at the centre; frame 10 the slashes flaring with lilac edges; frame 11 shadow fragments scattering right; frame 12 fading crescents',
        'frame 13 smoke curling and drifting LEFT; frame 14 thinner smoke; frame 15 a faint wisp; frame 16 almost empty: two violet motes'],
        'two crossing crescent claw slashes emerging from a puff of shadow smoke'),
    'psychic-mindwave-ripple': ([
        'frame 1 a small magenta ring; frame 2 a brighter ring with a pearl core; frame 3 two concentric rings; frame 4 a glowing ring of thought ready to expand to the RIGHT',
        'three concentric thought rings expanding and travelling RIGHT, each a thin violet ellipse with prismatic edges, slight distortion between them',
        'frame 9 the first ring strikes the centre with a soft violet pulse; frame 10 the second ring pulse; frame 11 the third ring pulse and prismatic shards; frame 12 fading pulses',
        'frame 13 a smoothing distortion ripple; frame 14 fainter ripples; frame 15 a thin arc; frame 16 almost empty: two pearl motes'],
        'three concentric violet thought rings rippling outward from a pearl core'),
    'grass-rootbind-crush': ([
        'frame 1 a few pebbles and dust specks trembling on a thin crack line; frame 2 the crack widening with small dust puffs; frame 3 the ground bulging into a low mound with root tips; frame 4 a churning earth mound with roots poking out, open space above it, leaning RIGHT',
        'a racing ridge of churned earth and stones moving RIGHT along the ground, dust trailing LEFT, root tips flicking from the ridge; not a projectile; each frame varies the dust and stones',
        'frame 9 the ground erupting upward at the centre in a burst of soil and stones; frame 10 thick roots whipping up and coiling around an open centre; frame 11 roots tightening with flying dirt clods; frame 12 roots loosening and soil falling',
        'frame 13 the ridge sinking and running LEFT back home with dust; frame 14 a smaller ridge; frame 15 a dust ring and two pebbles; frame 16 almost empty: three faint dust specks'],
        'a ridge of cracked earth bursting upward into thick coiling roots'),
    'air-emberwake-gale': ([
        'frame 1 a small swirl of pale wind; frame 2 a spinning funnel of wind; frame 3 a tight cyclone with a few orange ember flecks caught in it; frame 4 a compact roaring cyclone leaning RIGHT',
        'a tight spinning cyclone travelling RIGHT, cyan-white wind bands with a few ember flecks, a short wind trail to the LEFT; each frame varies the spin bands',
        'frame 9 the cyclone swallowing the centre with a sharp gust burst; frame 10 a bright updraft column erupting upward with swirling wind and embers; frame 11 the updraft at full height; frame 12 the updraft thinning',
        'frame 13 the updraft dispersing into curling wind ribbons; frame 14 thinner ribbons; frame 15 two faint curls and an ember; frame 16 almost empty: two wisps'],
        'a tight cyclone erupting into a bright updraft that lifts a few embers'),
    'electric-tidecall-arc': ([
        'frame 1 a few tiny water droplets rising; frame 2 droplets lifting with a faint yellow static between them; frame 3 droplets gathering into a glowing charged sphere of water; frame 4 a bright charged water orb crackling with yellow sparks, ready to arc RIGHT',
        'a bright arcing bolt of electrified water curving RIGHT in a smooth tide arc, yellow lightning wrapped around a blue water stream; each frame varies the arc curve and sparks',
        'frame 9 the arc snapping onto the centre with a single sharp discharge flash; frame 10 a branching discharge with splashing charged droplets; frame 11 sparks and droplets bursting outward; frame 12 fading sparks',
        'frame 13 static droplets falling with tiny sparks; frame 14 fewer droplets; frame 15 two droplets and a spark; frame 16 almost empty: three faint sparks'],
        'a bolt of electrified water arcing in a tide-shaped curve into a sharp discharge'),
    'electric-voltstride-knee': ([
        'frame 1 a small yellow spark ring on the ground; frame 2 a spinning coil of electricity around an open centre at ground level; frame 3 a brighter coil with branching sparks; frame 4 a fully spun-up electric coil crackling, leaning RIGHT',
        'a zigzag path of bright lightning footsteps and stroboscopic speed streaks heading RIGHT along the ground; not a projectile; each frame shows the zigzag further along',
        'frame 9 a rising knee-strike burst of lightning at the centre, a bright white-yellow core; frame 10 branching arcs discharging outward and up; frame 11 sparks scattering right; frame 12 fading arcs',
        'frame 13 arcs running along the ground back LEFT; frame 14 thinner ground arcs; frame 15 two faint sparks; frame 16 almost empty: two static flecks'],
        'a lightning zigzag path ending in a rising burst of discharge'),
    'fire-pyreclaw-swipe': ([
        'frame 1 two small flame tips around an open centre; frame 2 three curved claw-shaped flames; frame 3 blazing claw flames arching; frame 4 bright igniting claw flames poised, leaning RIGHT',
        'a low streak of flame ribbons dashing RIGHT close to the ground, three claw-shaped flame tips leading, embers trailing LEFT; not a projectile',
        'frame 9 a first diagonal claw rake of flame across the centre; frame 10 a second rake crossing it to form a burning X, brighter; frame 11 the X glowing as a scorch with embers; frame 12 the scorch cooling to dark ember lines',
        'frame 13 the scorch cooling to ash with a few embers; frame 14 ash flakes drifting; frame 15 two flakes and an ember; frame 16 almost empty: three faint embers'],
        'three flaming claw marks crossing into a burning X'),
    'poison-nettle-lash': ([
        'frame 1 a curled green tendril tip; frame 2 two stinging nettle tendrils uncoiling with tiny barbs; frame 3 three tendrils unfurling with venom beads; frame 4 three lashing nettle tendrils poised, leaning RIGHT',
        'a low hunched sprint trail: green nettle tendrils streaming LEFT behind an open centre moving RIGHT, small venom droplets; not a projectile; each frame varies the tendril sway',
        'frame 9 the first whipping tendril lash across the centre with a venom speck; frame 10 a second crossing lash; frame 11 a third lash with a small acid splash; frame 12 venom flecks scattering',
        'frame 13 venom flecks sizzling with tiny plum smoke; frame 14 fewer flecks; frame 15 two flecks; frame 16 almost empty: three faint lime motes'],
        'three barbed stinging nettle tendrils whipping across a drop of venom'),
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
