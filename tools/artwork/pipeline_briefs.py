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
    'Grass': 'moss green, bark brown, amber sap and stone grey', 'Air': 'pale sky cyan, white wind ribbons and silver edges',
    'Electric': 'electric yellow, white-hot cores and indigo outlines', 'Fire': 'ember orange, crimson cores, golden sparks and soot',
    'Ice': 'glacier blue, white frost, cyan facets and deep navy outlines', 'Water': 'ocean blue, foam white, teal currents and deep navy outlines',
    'Dark': 'violet shadow, ink black, lilac edges and faint crimson', 'Light': 'warm gold, ivory radiance and soft rose edges',
    'Poison': 'acid lime, plum-violet, emerald droplets and ivory highlights', 'Psychic': 'magenta, violet rings, pearl white and prismatic edges',
    'Land': 'ochre, umber stratified stone and ivory mineral seams',
    'Dragonic': 'jade scales, bronze edges and restrained crimson claws',
    'Mythic': 'opal, rose pink and teal woven constellation threads',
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
    'grass-quakeroot-ring': ([
        'frame 1 thin cracks opening in a low flat ring of dark soil around an open centre; frame 2 tiny root tips poking up through the cracks all around the ring; frame 3 the ring of root tips thickens with amber sap glints and lifted pebbles; frame 4 a tight ring of curled root tips poised around the open centre, small dust puffs on its RIGHT side',
        'a low, flat, open ellipse of racing root tips and soil spray seen at a shallow angle, sweeping to the RIGHT; the centre of the ring stays empty; each frame the ellipse is wider with stone chips flicking up at its leading edge; never a single projectile',
        'frame 9 a wide open ring of roots surrounding an empty centre, starting to close inward; frame 10 the ring snaps tight and every root lifts at once, curling upward like a cage around the empty centre; frame 11 one bound burst: the roots clench with a single amber sap flash and bark and stone fragments scattering outward, mostly to the RIGHT; frame 12 the clenched root cage loosening, fragments falling',
        'frame 13 the roots sinking back down into a broken ring of root stubs; frame 14 shorter stubs and soil crumbs; frame 15 a faint dotted ring of crumbs and two small leaves; frame 16 almost empty: three faint soil crumbs'],
        'a ring of curled root tips closing inward around a small amber sap star'),
    'air-skyspiral-cyclone': ([
        'frame 1 two thin silver-cyan wind ribbons curling low around an open centre; frame 2 four ribbons circling closer to the ground; frame 3 the ribbons tighten into a low swirl with a few air-feather wisps; frame 4 a compact spinning swirl of ribbons around the open centre, starting to lift on its RIGHT side',
        'a spiral of wind ribbons travelling to the RIGHT and rising, its coils widening each frame like an opening corkscrew funnel; the middle of the spiral stays empty; small air feathers shed from its edges; never a single projectile',
        'frame 9 a tall open cyclone of ribbons surrounding an empty centre on all sides; frame 10 the cyclone tightens hard around the empty centre, ribbons pressed close; frame 11 one buffeting burst: the ribbons snap tight with a single pale pressure ring and wind blades scattering outward, mostly to the RIGHT; frame 12 the loosening funnel with ribbons peeling away',
        'frame 13 the ribbons unspinning into loose curls; frame 14 drifting feather-shaped wisps of air; frame 15 two thin curls and a feather wisp; frame 16 almost empty: three faint wisps'],
        'a widening silver-cyan spiral of wind ribbons that tightens into a point at its top'),
    'electric-stormveil-surge': ([
        'frame 1 a few faint static sparks rising from an open centre; frame 2 sparks lifting into a thin rippling veil overhead; frame 3 the veil widening into a short hanging curtain of yellow current threads with indigo outlines; frame 4 a bright rippling curtain of current hovering above the open centre, leaning RIGHT',
        'a broad flat sheet of current advancing to the RIGHT low over the ground, its leading edge a bright zigzag line and its threads trailing back LEFT; each frame the sheet is longer and its threads flicker differently; never a single bolt',
        'frame 9 a hanging curtain of current threads arched over and around an empty centre; frame 10 the curtain drops down on all sides of the empty centre; frame 11 one strike: every thread hits the centre at once with a single white-hot crackle and short forked sparks scattering outward, mostly to the RIGHT; frame 12 fading threads and stray sparks',
        'frame 13 the curtain fizzling upward into static droplets; frame 14 fewer rising droplets with large gaps; frame 15 two tiny forks and a droplet; frame 16 almost empty: three faint sparks'],
        'a hanging curtain of zigzag current threads falling over a white-hot spark'),
    'fire-cinderstorm-nova': ([
        'frame 1 a faint ring of heat shimmer and two embers lifting around an open centre; frame 2 more embers rising in a loose ring; frame 3 a swelling ring of heat shimmer with orange embers and crimson sparks; frame 4 a bright full ring of embers circling the open centre, flaring on its RIGHT side',
        'a halo of embers expanding as a growing flat ring travelling to the RIGHT, its rim dense with orange embers and golden sparks, the inside empty; each frame the ring is larger with soot specks trailing behind',
        'frame 9 a large open ring of embers surrounding an empty centre; frame 10 the ring folds inward on all sides toward the empty centre; frame 11 one inward detonation: a single compact crimson-gold nova flare at the centre with embers bursting outward, mostly to the RIGHT; frame 12 the flare collapsing into glowing embers and soot',
        'frame 13 cinders floating and slowly sinking; frame 14 fewer cinders going dark with large gaps; frame 15 two dim cinders and a wisp of soot; frame 16 almost empty: three faint sparks'],
        'a ring of embers folding inward into a bright crimson-gold nova star'),
    'ice-whiteout-basin': ([
        'frame 1 a thin low curl of cold mist around an open centre; frame 2 the mist gathering in a low ring with tiny frost motes; frame 3 a swirling ring of white mist and small snowflakes; frame 4 a dense low ring of frost mist around the open centre, drifting RIGHT',
        'a shallow bowl of swirling snow travelling to the RIGHT and rising at its rim, glacier-blue edges and white flurries, the inside of the bowl empty; each frame the bowl is wider and its walls higher',
        'frame 9 tall walls of swirling snow surrounding an empty centre like a bowl; frame 10 the snow walls collapse inward on all sides toward the empty centre; frame 11 one crystalline burst: the snow freezes at the centre into a single star of angular ice crystals with shards flying outward, mostly to the RIGHT; frame 12 the crystal star cracking, shards falling',
        'frame 13 snow melting into drifting crystal dust; frame 14 fewer glittering motes with large gaps; frame 15 two droplets and a glint; frame 16 almost empty: three faint frost motes'],
        'a bowl of swirling snow folding shut into a star of ice crystals'),
    'water-tidebloom-surge': ([
        'frame 1 a small shallow pool of water around an open centre; frame 2 the pool rippling outward; frame 3 water welling up at the pool rim in small foam crests; frame 4 a low circular wall of rising water around the open centre, spilling RIGHT',
        'a ring of tide rolling to the RIGHT and rising as it goes, teal currents and white foam on its crest, the middle of the ring empty; each frame the ring is taller and wider with spray flicking from its leading edge',
        'frame 9 a tall ring of water surrounding an empty centre; frame 10 the water curls upward and inward like opening petals around the empty centre; frame 11 one soaking burst: the petals of water bloom shut at the centre with a single splash core and droplets scattering outward, mostly to the RIGHT; frame 12 the closed water bloom collapsing into falling spray',
        'frame 13 spray raining down into a shrinking pool; frame 14 a small pool with a few droplets; frame 15 thin ripples and two droplets; frame 16 almost empty: three faint droplets'],
        'petals of ocean water blooming shut like a flower around a white splash'),
    'dark-eclipse-shroud': ([
        'frame 1 a thin violet edge of dimmed light around an open centre; frame 2 the edge darkening into a soft ink-black ring; frame 3 shadow wisps rising from the ring with lilac edges; frame 4 a dark crescent of shadow forming over the open centre, leaning RIGHT',
        'a low dome of shadow spreading to the RIGHT and swallowing the ground, ink-black with violet and lilac edges and a faint crimson rim, hollow inside; each frame the dome is wider with wisps peeling from its edge',
        'frame 9 a hollow dome of shadow arching over and around an empty centre; frame 10 the dome closing over the empty centre like an eclipse with only a thin lilac ring of light left; frame 11 one dark burst: the dome pinches shut into a single violet-black flare at the centre with shadow shards scattering outward, mostly to the RIGHT; frame 12 shadow shards drifting apart',
        'frame 13 the shadow lifting like violet smoke; frame 14 thinner smoke with large gaps; frame 15 two faint wisps; frame 16 almost empty: three faint lilac motes'],
        'a black eclipse disk with a thin lilac corona closing over a violet star'),
    'light-dawnbreak-halo': ([
        'frame 1 a soft warm gold glow point above an open centre; frame 2 the glow widening into a thin ivory ring; frame 3 a gentle dawn halo ring with soft rose edges; frame 4 a bright golden halo ring hovering above the open centre, angled RIGHT',
        'a ring of golden light expanding as it travels to the RIGHT, growing brighter, ivory radiance on its rim and short light rays pointing outward, the inside empty; each frame the halo is larger',
        'frame 9 a large golden halo surrounding an empty centre; frame 10 the halo contracts tight around the empty centre with a shattering ring of crystalline light flakes like a broken shield; frame 11 one flash: a single compact four-pointed gold star at the centre with light needles scattering outward, mostly to the RIGHT; frame 12 the star fading with a few drifting flakes',
        'frame 13 the glow breaking into drifting motes of light; frame 14 fewer motes with large gaps; frame 15 two soft motes; frame 16 almost empty: three faint glints'],
        'a golden halo ring clamping shut on a four-pointed dawn star'),
    'poison-miasma-bloom': ([
        'frame 1 two small plum-violet spore sacs around an open centre; frame 2 the sacs swelling with acid-lime spots; frame 3 the sacs puffing out small lime spore clouds; frame 4 a loose low cloud of acid-lime miasma with spores around the open centre, drifting RIGHT',
        'a green miasma cloud drifting to the RIGHT and spreading wider each frame, acid lime with plum shadows and floating spores, its middle thinner and open; never a single projectile',
        'frame 9 the miasma cloud wrapping around an empty centre on all sides; frame 10 the cloud blooms into a ring of toxic plum-and-lime flowers opening around the empty centre; frame 11 one burst: the flowers snap shut at the centre with a single emerald venom splash and spores scattering outward, mostly to the RIGHT; frame 12 wilting flowers and drifting spores',
        'frame 13 the cloud thinning into wisps of green vapour; frame 14 thin wisps with large gaps; frame 15 two spores and a wisp; frame 16 almost empty: three faint lime motes'],
        'a toxic plum-and-lime flower blooming from a swirl of green miasma'),
    'psychic-mindquake-dome': ([
        'frame 1 one faint magenta ring rippling around an open centre; frame 2 two concentric violet rings; frame 3 three rings rippling outward with pearl highlights; frame 4 three bright concentric thought rings around the open centre, the outer one bulging RIGHT',
        'a dome of concentric magenta and violet light rings arching to the RIGHT, hollow inside, prismatic edges; each frame the dome is wider with one more ring',
        'frame 9 the dome of rings arched over and around an empty centre; frame 10 the rings fold down and compress tightly around the empty centre; frame 11 one concussive burst: a single pearl-white shock ring at the centre with violet shards scattering outward, mostly to the RIGHT; frame 12 a fading thin shock ring and shards',
        'frame 13 the rings smoothing out into soft ripples; frame 14 faint ripples with large gaps; frame 15 two thin arcs; frame 16 almost empty: three pearl motes'],
        'concentric violet thought rings folding into a dome over a pearl shock star'),
    # Multi-Hit skills: row 3 draws exactly one readable strike beat per gameplay hit (the spec's hits).
    'grass-rootfist-barrage': ([
        'frame 1 a few bark-hard root tendrils curling around an open centre; frame 2 two tight coils of bark-hard roots wrapped around empty space on either side of the open centre; frame 3 the two root coils thickening with amber sap glints; frame 4 two heavy bark-and-root coils raised beside the open centre, small dust puffs bouncing below, leaning RIGHT',
        'a bounding arc of churned soil, leaves and small stones streaming LEFT behind an open centre that moves RIGHT in low hops, root tips flicking from the trail; not a projectile; each frame varies the hop arc and the dust',
        'frame 9 the first strike: a compact burst of roots and bark chips hitting the LEFT side of the centre; frame 10 the second strike: a matching root burst on the RIGHT side of the centre; frame 11 the third strike: an overhead root burst slamming DOWN onto the centre with stone fragments; frame 12 bark chips, leaves and soil scattering outward, mostly to the RIGHT',
        'frame 13 root fibres flaking away and drifting LEFT; frame 14 fewer flakes with large gaps; frame 15 two leaves and soil specks; frame 16 almost empty: three faint dust specks'],
        'three bark-wrapped root bursts striking in a left, right and overhead rhythm'),
    'electric-voltpunch-chain': ([
        'frame 1 a few small yellow sparks crackling around an open centre; frame 2 thin arcs of current circling the open centre; frame 3 two white-hot spark balls forming on either side of the open centre; frame 4 two bright crackling white-yellow cores with indigo outlines beside the open centre, sparks leaning RIGHT',
        'a zigzag strobe trail: three faint lightning-streak afterimages in a sharp zigzag heading RIGHT behind an open centre, abstract streaks, not a creature; not a projectile; each frame shifts the zigzag',
        'frame 9 the first punch impact: a compact white-hot starburst of electricity left of the centre; frame 10 the second impact at the centre, a jagged spark jumping to it from the first; frame 11 the third impact right of the centre, a branching spark chain linking all three bursts; frame 12 the spark chain breaking into sparks scattering to the RIGHT',
        'frame 13 residual sparks bleeding off and drifting LEFT; frame 14 fewer sparks; frame 15 two small static flecks; frame 16 almost empty: two faint sparks'],
        'three crackling impact stars linked in a chain by one jagged lightning spark'),
    'fire-emberfist-flurry': ([
        'frame 1 small embers swirling around an open centre; frame 2 two small flames igniting on either side of the open centre; frame 3 the two flames growing with crimson cores; frame 4 two compact roaring flame cores held low beside the open centre, heat streaks leaning RIGHT',
        'a low streak of flame and heat shimmer streaming LEFT behind an open centre moving RIGHT along the depth lane; not a projectile; each frame varies the flame tongues and sparks',
        'frame 9 the first punch impact: a small ember burst at the centre; frame 10 the second impact: a larger ember burst slightly higher; frame 11 the third impact: a still larger fire burst; frame 12 the fourth impact: the biggest bright flame burst shooting UPWARD like an uppercut, with golden sparks',
        'frame 13 grey ash flakes and embers drifting down and LEFT; frame 14 fewer ash flakes; frame 15 two embers and a wisp of soot; frame 16 almost empty: three tiny sparks'],
        'four flame bursts growing from small to large, the last one blazing upward'),
    'water-torrent-combo': ([
        'frame 1 a small swirl of water around an open centre; frame 2 two ribbons of water coiling around the open centre; frame 3 the coils thickening with foam; frame 4 a full coil of water spiralling around the open centre, spray leaning LEFT as it rocks back',
        'a low surfing wave crest with spray streaming LEFT behind an open centre moving RIGHT; not a projectile; each frame varies the curl and the spray',
        'frame 9 the first strike: a heavy tail-shaped slam of water hitting the centre from above with a sharp splash core; frame 10 a crown splash bursting outward and right; frame 11 the second strike: a curved crescent slash of water sweeping back across the centre on the rebound; frame 12 droplets and foam scattering',
        'frame 13 a receding wave sliding LEFT back home with droplets; frame 14 smaller receding foam; frame 15 thin ripples and two droplets; frame 16 almost empty: three faint droplets'],
        'a heavy water slam and a rebounding crescent splash crossing in an X of spray'),
    'dark-nightclaw-triple': ([
        'frame 1 a thin violet outline glow around an open centre; frame 2 the glow darkening into ink-black shadow edges; frame 3 three long curved shadow streaks stretching out from the open centre; frame 4 three sharp violet-edged shadow claw crescents poised beside the open centre, leaning RIGHT',
        'a low streak of shadow smoke sliding RIGHT and curving slightly upward along a flanking path, ink black with violet edges, wisps trailing LEFT; not a projectile; each frame varies the streak',
        'frame 9 the first diagonal shadow claw slash across the centre from upper left to lower right with a violet streak; frame 10 the second diagonal slash from upper right to lower left; frame 11 the third horizontal slash closing a triangle of three violet streaks; frame 12 the slash triangle flaring and breaking into shadow fragments to the RIGHT',
        'frame 13 shadow smoke curling and drifting LEFT; frame 14 thinner smoke; frame 15 a faint wisp; frame 16 almost empty: two violet motes'],
        'three violet shadow claw slashes forming a sharp triangle'),
    'psychic-echo-palm-series': ([
        'frame 1 a faint magenta ring around an open centre; frame 2 two faint translucent violet echo rings offset to the LEFT of the open centre; frame 3 a pearl glow gathering at the right edge of the open centre; frame 4 a bright pearl-and-magenta open-palm force sigil beside the open centre with two echo rings behind it',
        'a smooth gliding trail of two translucent violet afterimage ripples flowing LEFT behind an open centre moving RIGHT, no footsteps; not a projectile; each frame varies the ripple spacing',
        'frame 9 the first strike: an open-palm-shaped burst of violet psychic force at the centre; frame 10 the burst fading into a thin ring while a fainter echo of the palm shape appears at the same spot; frame 11 the second strike: the echo palm burst lands with a ringing force wave of two concentric prismatic rings; frame 12 the rings expanding with violet shards',
        'frame 13 the force rings fading into soft violet ripples; frame 14 faint ripples with large gaps; frame 15 two thin arcs; frame 16 almost empty: three pearl motes'],
        'an open-palm force sigil and its fainter echo striking one point inside ringing circles'),
    'air-gale-talon-volley': ([
        'frame 1 a faint swirl of air ribbons; frame 2 one curved talon-shaped wind blade forming; frame 3 three curved wind blades; frame 4 four silver-cyan talon-shaped wind blades stacked in a small fan, points aimed RIGHT',
        'four curved talon-shaped wind blades flying RIGHT in a staggered line on slightly different arcs, each with a thin cyan wind trail to the LEFT; each frame varies the spacing as the leading blade pulls ahead; compact and centred',
        'frame 9 the first blade strikes low with a small crescent wind cut; frame 10 the second strikes a little higher; frame 11 the third strikes higher still; frame 12 the fourth strikes highest with a burst of wind ribbons and small silver wind shards scattering right',
        'frame 13 the wind unspinning into one curling ribbon with drifting wind shards; frame 14 a thinner ribbon; frame 15 a faint curl; frame 16 almost empty: two drifting wisps'],
        'four curved silver wind talons rising in a staggered arc'),
    'ice-hailstep-volley': ([
        'frame 1 a faint ring of cold vapour; frame 2 two small hailstone seeds condensing; frame 3 three hailstones forming in a small arc with frost motes; frame 4 three round faceted glacier-blue hailstones hovering in a rising arc',
        'three hailstones heading RIGHT one after another at staggered heights, each with a short white frost trail; frames 5-6 rising, frames 7-8 tipping over the apex to drop to the RIGHT; compact and centred',
        'frame 9 the first hailstone drops onto the centre and cracks into a small star of frost; frame 10 the second drops slightly right with a bigger crack of ice shards; frame 11 the third drops with a frost burst and angular crystal shards scattering; frame 12 cracked ice shards falling',
        'frame 13 scattered angular frost fragments; frame 14 smaller melting fragments with water droplets and large gaps; frame 15 a few droplets and two glints; frame 16 almost empty: three faint frost motes'],
        'three faceted hailstones dropping in a staggered arc onto a frost crack'),
    'light-prism-lance-salvo': ([
        'frame 1 a soft gold glint; frame 2 two thin prismatic light lances forming in a fan; frame 3 three lances; frame 4 four slender ivory-gold prism lances with rose edges in a fan, points aimed RIGHT',
        'four slender prism lances of light flying RIGHT along four slightly different parallel lines, staggered so one leads, each with a thin gold streak to the LEFT; each frame varies the stagger; compact and centred',
        'frame 9 the first lance tip pierces the centre with a thin four-pointed flare; frame 10 the second pierces slightly above with a second flare; frame 11 the third pierces slightly below with a third flare; frame 12 the fourth pierces with the brightest flare and fine radial light needles',
        'frame 13 the flares breaking into soft drifting motes of light; frame 14 fewer motes with large gaps; frame 15 three soft motes; frame 16 almost empty: two faint glints'],
        'a fan of four slender prism lances of light converging on one point'),
    'poison-venomthorn-spray': ([
        'frame 1 a small bubble of green venom; frame 2 two swelling plum-violet thorn sacs; frame 3 three swelling sacs with sharp thorn tips poking out; frame 4 three sharp acid-lime venom thorns ready in a loose fan, pointing RIGHT',
        'three sharp venom thorns flying RIGHT in a loose staggered fan, each trailing a short drip of lime venom to the LEFT; each frame varies the stagger; compact and centred',
        'frame 9 the first thorn strikes the centre with a small acid splash and a venom drip; frame 10 the second strikes slightly above with a second splash; frame 11 the third strikes slightly below with a third splash and dripping venom; frame 12 three venom drips sizzling with tiny plum smoke',
        'frame 13 venom drips hissing with small smoke puffs; frame 14 fewer drips; frame 15 two drips; frame 16 almost empty: three tiny lime motes'],
        'three venom thorns in a loose fan, each dripping acid-lime venom'),
    # Locked native skill directions; effects only, no literal body parts.
    'terra-scree-skip': (['frame 1 three ochre grains gather around an open centre; frame 2 grains compress into one flat blunt chip; frame 3 the chip broadens sideways with '
     'an ivory seam; frame 4 one small oval scree coin tilts edge-on, aimed RIGHT',
     'frame 5 one flat scree coin flies RIGHT slightly upward with three small grains trailing LEFT; frame 6 the coin tilts down; frame 7 it tips up '
     'once more without touching anything; frame 8 it levels edge-on and continues RIGHT, compact and centred',
     'frame 9 one blunt coin edge compresses at the centre into a narrow ivory notch; frame 10 the coin buckles into flat ochre flakes scattered RIGHT; '
     'frame 11 smaller flat flakes tumble down and right; frame 12 only separated flakes remain, no new flash',
     'frame 13 ochre grit drops below centre; frame 14 fewer grains with large gaps; frame 15 two flat dust flecks; frame 16 almost empty with one umber '
     'grain'],
        'one blunt oval scree coin in profile with an ivory seam, flattening into three short horizontal ochre flakes'),
    'terra-silt-burden': (['frame 1 two ochre silt grains beside an open centre; frame 2 a tiny square block forms above left; frame 3 a second lower block forms right; frame '
     '4 three staggered blunt blocks gather with ivory seams and empty centre',
     'frame 5 two broken right-angle brackets appear above an empty centre; frame 6 their lower segments sag DOWN; frame 7 a third short plumb block '
     'settles between brackets without closing the centre; frame 8 the ivory seams separate into a visibly weighted uneven arrangement',
     'frame 9 two staggered ochre right-angle brackets held around a large empty centre; frame 10 the lower corners sink a little; frame 11 return '
     'halfway; frame 12 return exactly to frame 9 shape and placement for a seamless four-frame loop',
     'frame 13 one bracket edge sheds a small ivory chip as a hit reaction; frame 14 the chip falls with bracket still readable; frame 15 both brackets '
     'crumble into separate silt grains; frame 16 almost empty, two falling grains'],
        'two uneven broken ochre right-angle brackets hanging from three tiny silt blocks, an open gap between their lowered corners'),
    'terra-fault-shoulder': (['frame 1 a short slanted ochre facet left of an open centre; frame 2 a second parallel facet appears lower left; frame 3 ivory seams brighten along '
     'both blunt edges; frame 4 both facets tilt back like a braced offset wedge, leaving centre empty',
     'frame 5 two oblique stone streaks trail LEFT of an open moving centre; frame 6 streaks lengthen low behind centre; frame 7 the lower streak '
     'narrows; frame 8 both streaks bunch forward beside centre heading RIGHT, an attached body wake not a projectile',
     'frame 9 one oblique blunt seam compresses at lower centre with a short ivory notch; frame 10 two flat chips buckle UP and RIGHT; frame 11 three '
     'small angular chips scatter diagonally; frame 12 the notch opens and thins without a second strike',
     'frame 13 two slanted ochre wakes shorten toward LEFT; frame 14 wakes crumble into separated grit; frame 15 one low fleck; frame 16 almost empty '
     'with two dust grains'],
        'two parallel oblique ochre fault facets meeting one short ivory compression notch at their lower right end'),
    'terra-strata-lock': (['frame 1 one short ochre bar above an open centre; frame 2 second wider bar rises below it; frame 3 third short bar appears offset right; frame 4 '
     'three horizontal lintels lift into a loose stepped awning with fully open lower centre',
     'frame 5 upper lintel slides LEFT; frame 6 lower lintel slides RIGHT; frame 7 ivory mineral keys touch at their offset ends; frame 8 a compact '
     'three-tier stone awning locks above the empty centre, never a disk or wall',
     'frame 9 three ochre lintels with ivory joining seams, large empty region below; frame 10 centre seam brightens slightly; frame 11 brightness '
     'eases; frame 12 identical to frame 9, no moving chips or broken edges in loop',
     'frame 13 front lintel dents with one ivory contact chip; frame 14 dent relaxes and chip falls; frame 15 lintels slide apart into three short bars; '
     'frame 16 bars dissolve into sparse ochre dust'],
        'three offset horizontal stone lintels interlocked by two ivory mineral keys into a stepped open-bottom awning'),
    'terra-closing-escarpment': (['frame 1 two ochre grains flank an empty centre; frame 2 each grain grows one short step; frame 3 three-step seeds face inward; frame 4 twin '
     'compact ivory-veined stepped seeds are held apart, oriented RIGHT',
     'frame 5 twin stepped seeds travel RIGHT together with sparse dust trailing LEFT; frame 6 seeds reach centre and separate outward; frame 7 two '
     'detached concave terrace panels unfold LEFT and RIGHT around the empty centre; frame 8 their stepped edges angle inward, wide transparent gaps '
     'above and below',
     'frame 9 two blunt stepped edges converge at central height into one ivory horizontal crush seam, one contact only; frame 10 the seam splits into '
     'flat flakes scattering outward; frame 11 panels delaminate downward; frame 12 separated rectangular fragments expose most of centre',
     'frame 13 a few thin ochre flakes fall outward; frame 14 fewer flakes and no remaining panels; frame 15 two umber grains; frame 16 almost empty '
     'with one ivory speck'],
        'two inward-facing ochre stair-step panels meeting at one short horizontal ivory seam, with open space above and below'),
    'terra-mesa-overturn': (['frame 1 a short ochre trapezoid behind an empty centre; frame 2 two smaller offset facets tuck beneath it; frame 3 ivory seams align into an '
     'angled stack; frame 4 stack tips backward as if torque-loaded, empty centre preserved',
     'frame 5 three blunt trapezoid streaks trail LEFT of moving open centre; frame 6 streaks rise in first bound arc; frame 7 a second lower arc tips '
     'the top facet downward; frame 8 inverted blunt cap leans DOWN and RIGHT beside moving centre, attached to caster action not detached projectile',
     'frame 9 inverted broad trapezoid cap meets centre at its lower corner with a thick ivory compression edge; frame 10 cap splits diagonally and '
     'throws flat ochre chunks RIGHT; frame 11 broken facets peel away from centre; frame 12 widely separated chunks fall, no second flash',
     'frame 13 inverted cap outline unwinds LEFT into three short marks; frame 14 marks crumble; frame 15 two soft dust flecks; frame 16 almost empty '
     'with one ochre grain'],
        'one inverted ochre trapezoid with a diagonal ivory fracture and three offset short torque facets behind it'),
    'dragonic-scale-piston': (['frame 1 a short jade curved strip appears beside an empty centre; frame 2 a second curved strip nests inside it; frame 3 three broad hollow '
     'sleeves overlap with bronze lips; frame 4 sleeves align into one blunt compact packet pointed RIGHT',
     'frame 5 one three-sleeve jade packet flies RIGHT with a short bronze wake LEFT; frame 6 front sleeve slides slightly forward; frame 7 rear sleeve '
     'catches up; frame 8 packet shortens while still flying RIGHT, no detached duplicate packets',
     'frame 9 front sleeve compresses into rear sleeves at centre into one thick bronze-edged oval notch; frame 10 compressed packet splits into three '
     'curved jade chips scattering RIGHT; frame 11 chips turn edge-on; frame 12 only separate curved fragments remain',
     'frame 13 three small open C-shaped jade cuffs fall; frame 14 fewer curved chips with large gaps; frame 15 one bronze lip fleck; frame 16 almost '
     'empty, one jade speck'],
        'three nested blunt jade sleeves with bronze lips telescoping into a thick short oval notch'),
    'dragonic-crest-forfeit': (['frame 1 one short bronze-tipped jade bar gathers left of empty centre; frame 2 a second taller bar appears; frame 3 third short bar appears right; '
     'frame 4 three uneven upright bars lift as one open-bottom crest silhouette, no ring',
     'frame 5 three upright jade prongs appear above empty centre; frame 6 middle prong gains a bronze notch; frame 7 middle prong drops below the other '
     'two; frame 8 only two unequal prongs remain linked by one low bar, a clear empty notch at top',
     'frame 9 two unequal jade prongs joined by a low bronze bar, open middle notch; frame 10 tips lean outward slightly; frame 11 tips ease inward; '
     'frame 12 exactly matches frame 9 for seamless loop',
     'frame 13 one prong releases a tiny bronze chip for hit reaction; frame 14 chip drops and prong remains; frame 15 low bar separates and prongs '
     'flake; frame 16 almost empty with two jade flecks'],
        'an incomplete three-prong jade crest with its middle prong missing and one bronze chip falling through the notch'),
    'dragonic-keel-drive': (['frame 1 one blunt jade V-fold below empty centre; frame 2 bronze rim thickens at fold base; frame 3 second shallow V nests behind first; frame 4 '
     'both folds lean back to LEFT with large open centre',
     'frame 5 two shallow jade V-wakes stream LEFT below moving empty centre; frame 6 wakes narrow into a low trough; frame 7 near rim rises slightly; '
     'frame 8 trough tips RIGHT beside moving centre, attached to body glide, never a bullet or literal ship',
     'frame 9 one deep blunt V-notch compresses at lower centre with a short bronze seam; frame 10 two rounded jade chips eject LEFT and RIGHT; frame 11 '
     'small bronze edge pieces drop; frame 12 notch relaxes into two short open folds without new contact',
     'frame 13 low V-fold wake shortens LEFT toward returning open centre; frame 14 both folds close to tiny marks; frame 15 one bronze fleck; frame 16 '
     'almost empty with one jade chip'],
        'a deep blunt jade V-fold with a bronze keel seam and two short low parallel wake marks behind it'),
    'dragonic-overlap-coat': (['frame 1 two jade lamella tabs gather above empty centre; frame 2 two more rise offset below; frame 3 six rounded tabs form two loose vertical '
     'strips; frame 4 strips tilt diagonally with bronze edges and open lower centre',
     'frame 5 left strip overlaps its three tabs downward; frame 6 right strip overlaps upward; frame 7 strips meet in a staggered herringbone seam; '
     'frame 8 compact diagonal jade canopy is complete above centre with no enclosure or hex grid',
     'frame 9 six overlapping jade tabs in a narrow herringbone canopy; frame 10 bronze seam brightens softly without tabs moving; frame 11 seam dims; '
     'frame 12 exactly matches frame 9 for seamless loop',
     'frame 13 front tab flexes inward on one absorption with a small bronze edge tick; frame 14 tab relaxes without falling apart; frame 15 tabs slide '
     'diagonally away; frame 16 tabs dissolve to three small jade flecks'],
        'six rounded jade lamella tabs overlapping into two diagonal strips joined by one bronze herringbone seam'),
    'dragonic-crown-vise': (['frame 1 one small jade corner tab forms beside empty centre; frame 2 second appears opposite; frame 3 four rounded right-angle tabs gather; frame '
     '4 four bronze-edged tabs pack loosely around a transparent core pointed RIGHT',
     'frame 5 one four-tab open packet flies RIGHT with sparse bronze grains LEFT; frame 6 tabs spread outward around empty centre; frame 7 upper and '
     'lower corner pairs separate vertically; frame 8 four detached corner plates face diagonally inward with body-sized transparent gaps',
     'frame 9 four inner tips latch simultaneously at centre into one small blunt bronze square notch; frame 10 four jade plates kick outward; frame 11 '
     'plates fold away from centre; frame 12 detached brackets shed small rounded chips, no repeated flashes',
     'frame 13 four tiny open jade brackets drift outward; frame 14 only two brackets remain; frame 15 two bronze grains; frame 16 almost empty with one '
     'jade fleck'],
        'four rounded jade corner plates facing inward to one small bronze square latch, wide open gaps between plates'),
    'dragonic-regal-piledive': (['frame 1 one small jade square with bronze seam above empty centre; frame 2 two tapered squares stack obliquely; frame 3 three blunt scale blocks '
     'compress behind open centre; frame 4 stack narrows upward like a short stepped spine, no head or tail',
     'frame 5 a short jade stepped wake rises behind moving empty centre; frame 6 wake tips steeply DOWN and RIGHT; frame 7 bronze seams align along '
     'descending wake; frame 8 narrow blunt stepped pillar follows right edge of moving centre toward contact, attached body motion not detached '
     'projectile',
     'frame 9 narrow jade pillar presses DOWN at centre with one thick bronze seam at its base; frame 10 base buckles and small jade plates eject '
     'sideways; frame 11 bronze seam splits into short chips; frame 12 pillar opens into separate falling pieces, no second hit',
     'frame 13 two tapered jade wake marks lift LEFT behind returning centre; frame 14 marks shorten into scale flecks; frame 15 one bronze chip; frame '
     '16 almost empty with two faint jade grains'],
        'a narrow blunt jade stepped pillar with three bronze seams and a single buckled seam at its base'),
    'mythic-weft-shuttle': (['frame 1 one short rose thread and one teal thread gather beside empty centre; frame 2 threads cross twice; frame 3 threads outline a hollow blunt '
     'lozenge; frame 4 one compact hollow woven lozenge with pearl corners faces RIGHT, no needle tip',
     'frame 5 one hollow lozenge flies RIGHT slightly upward, a short rose tail LEFT; frame 6 it levels along a shallow step with teal tail visible; '
     'frame 7 it glides slightly downward around a smooth corner; frame 8 it levels RIGHT with hollow centre still clear, no duplicates',
     'frame 9 leading weave edge compresses at centre into one small off-axis rose-teal knot; frame 10 two short loose thread tails flick RIGHT from '
     'knot; frame 11 knot opens into three short threads; frame 12 threads separate without flash or ring',
     'frame 13 three short rose and teal threads fall in gentle hooks; frame 14 two shorter threads; frame 15 one pearl fleck; frame 16 almost empty '
     'with one teal thread tip'],
        'one hollow blunt rose-and-teal woven lozenge tied at its right corner into a small offset pearl knot'),
    'mythic-loosened-legend': (['frame 1 two short rose stitched segments gather beside open centre; frame 2 two teal segments join their tips; frame 3 four pearl stitch dots '
     'appear at crossing; frame 4 two loose downward chevrons hover with a single cross-thread between them and large empty centre',
     'frame 5 two disconnected rose-teal chevrons appear above empty centre; frame 6 a cross-thread loosens downward; frame 7 one pearl stitch slips off '
     'cross-thread; frame 8 cross-thread is gone leaving two open drooping chevrons, no closed loop or text',
     'frame 9 two open downward chevrons with three pearl stitch dots and empty centre; frame 10 teal tip droops slightly; frame 11 it rises halfway; '
     'frame 12 exactly matches frame 9 for seamless four-frame loop',
     'frame 13 one pearl stitch tugs outward at a chevron tip for hit reaction; frame 14 stitch rests with two short trailing threads; frame 15 both '
     'chevrons unravel into separate short fibres; frame 16 almost empty with one pearl dot'],
        'two disconnected downward rose-and-teal chevrons with one loose pearl stitch dropping through their open centre'),
    'mythic-foldstep-press': (['frame 1 one small rose folded corner behind an empty centre; frame 2 a teal plane folds behind it; frame 3 pearl crease lines cross at lower '
     'corner; frame 4 two blunt folded planes brace back LEFT leaving an open triangular void',
     'frame 5 two short accordion folds trail LEFT behind moving empty centre; frame 6 fold angles narrow while centre advances RIGHT; frame 7 rear fold '
     'compresses; frame 8 front fold tilts RIGHT beside centre, attached to caster not a projectile or page',
     'frame 9 one blunt rose-teal box corner flattens inward at lower centre with an open triangular void; frame 10 pearl crease snaps into two short '
     'fibre tails RIGHT; frame 11 planes peel apart softly; frame 12 crease remains faint without another strike',
     'frame 13 folded wake opens toward LEFT behind returning centre; frame 14 planes shrink into three short fibres; frame 15 one pearl fleck; frame 16 '
     'almost empty with a rose thread tip'],
        'a blunt rose-and-teal folded box corner pressing inward around one empty triangular void with a short pearl crease'),
    'mythic-selvedge-shelter': (['frame 1 one rose strip lifts above empty centre; frame 2 a teal strip crosses it; frame 3 second rose and teal strips form a loose shallow arch; '
     'frame 4 four loose woven strips hover above centre with open sides and bottom',
     'frame 5 strips interlace at two corner stitches; frame 6 upper seam closes into a shallow woven arch; frame 7 one pearl thread slips outward '
     'through both corners then separates into two flecks; frame 8 the rose-teal arch remains above a fully open lower centre, no disk or sphere',
     'frame 9 a shallow rose-teal woven arch with two pearl corner stitches; frame 10 weave widens minimally; frame 11 width eases inward; frame 12 '
     'exactly matches frame 9, no particles emitted for seamless loop',
     'frame 13 one corner stitch stretches and arch bows on absorption; frame 14 stitch rebounds with one pearl fleck; frame 15 two strips unlace and '
     'part; frame 16 only three short loose thread ends remain'],
        'two rose strips interlaced with two teal strips into a shallow open-bottom arch, locked by two pearl corner stitches'),
    'mythic-fable-accordion': (['frame 1 two rose and teal short threads gather beside empty centre; frame 2 threads fold into a small blunt pleat; frame 3 three folds pack '
     'together; frame 4 one compact hollow pleat seed points RIGHT with pearl seams',
     'frame 5 one pleat seed flies RIGHT with a short teal thread LEFT; frame 6 it opens above and below empty centre into two parallel folded bands; '
     'frame 7 pleated bands lengthen around centre with sides open; frame 8 band ends tilt inward, no enclosing disk or ring',
     'frame 9 upper and lower pleats fold inward simultaneously into one flat pearl zigzag seam across centre; frame 10 seam opens and short rose '
     'threads scatter LEFT and RIGHT; frame 11 pleats unlace into thin teal fibres; frame 12 one fine return thread trails LEFT, no second contact',
     'frame 13 a fine teal thread retreats LEFT with one pearl stitch; frame 14 shorter return thread and two separated rose fibres; frame 15 one pearl '
     'fleck; frame 16 almost empty with one teal tip'],
        'two parallel rose-and-teal pleated bands folding toward one flat pearl zigzag seam with one fine thread returning left'),
    'mythic-lastfold-descent': (['frame 1 one small rose folded facet behind upper empty centre; frame 2 teal second facet joins; frame 3 third facet opens a broad tilted fan; '
     'frame 4 one pearl diagonal crease draws taut across fan, open centre preserved',
     'frame 5 broad folded fan trails LEFT behind ascending moving centre; frame 6 fan opens at top of arc; frame 7 fan tips DOWN and RIGHT behind '
     'descending centre; frame 8 three blunt folds gather beside leading body, not a wing, creature, weapon or detached bullet',
     'frame 9 one broad oblique folded fan closes along a single pearl diagonal seam at centre; frame 10 seam parts into two large soft rose-teal planes '
     'drifting RIGHT; frame 11 planes unravel at outer edges into short fibres; frame 12 widely separated fibres remain, no repeated fold strike',
     'frame 13 three short folded threads unfurl toward LEFT behind returning centre; frame 14 only loose rose and teal fibres; frame 15 two pearl '
     'stitch dots; frame 16 almost empty with one thread tip'],
        'a broad tilted rose-and-teal folded fan closed along one long pearl diagonal crease, three blunt folds trailing behind'),
}


def brief(skill, kind, spec=None):
    if spec is None:
        spec = {s["productionId"]: s for s in json.loads(SPECS.read_text(encoding="utf-8"))["skills"]}[skill]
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
