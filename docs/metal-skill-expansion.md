# Metal skill expansion

## Ferric Salvo

| Field | Specification |
| --- | --- |
| Stable ID | `metal-ferric-salvo` |
| Classification | Metal, Ranged, Offensive, Projectile, active opponent |
| Rules | 114% total offence in three resolved hits. Eight uses. Twenty percent of each hit's damage bypasses shields. One critical roll per cast. |
| Role | Limited ranged pressure through a guard. Rivet Cast covers sustained fighting with 24 uses, and Seam Wedge pierces defence without requiring a shield. Anneal Crack can set up subsequent casts through Sunder under its existing rules. |
| Counterplay | The shield absorbs the shieldable portion of each hit and may reflect. Metal resistance, a switch to a healthier target, or a long fight lowers the value of the spent charge. |
| Unlock | Nominal level 35. The authored unlock is level 50 for Anvilio, Bronziko, Coggo, Rivilo and Rivetty, their first available milestone at or above level 35. These are the five active Metal Wild families. Iron Redoubt is retired. |

Three small slotted steel wedges rise from a pair of bronze jaws near the caster's cast socket. Charcoal faces preserve their silhouettes on light backgrounds. Narrow ivory highlights and brass wear lines separate the rotating wedges on dark backgrounds. The caster braces at its original anchor. Three independently timed flights travel down shallow offset paths and converge at the opponent's visible hit socket. Each flight begins slowly, accelerates and straightens into contact. Launch orientation mirrors across the two battle sides. Keep the wedges in their existing battle sort layer and the foreground monster readable.

Use a 16-frame transparent source atlas for charge, flight and short trailing recovery. Three confirmed strike markers fire native chipped-metal fragments and a low spark fan. A shield contact uses the existing block particle and audio routing. Keep the cast below two seconds before hit-stop, limit the simultaneous authored flights to three, and avoid a persistent effect, full-screen flash or arena motion. Reduced motion and flashes use the existing cast policy and retain three readable contact cues. Restore the authored idle, facing, pose and shadow after completion or interruption.

The five original cue masters use a hollow steel rattle for charge, three release clicks, short separated metallic transients at confirmed contact, damped impacts on block, and a low settling tick on recovery. Travel uses a thin brass scrape inside the release cue. Per-strike impact and block clips follow the same saved markers and end silently. This is a transient attack, so it has no activation loop or expiration cue.

Ferric Salvo is in the regular playable roster with its saved prefab, rune and five original cue masters. The three impact and three block clips bind to individual strikes. The catalogue adds these bindings to the existing battle presentation and card owners.

The preparation pass validated the saved prefab and bound audio. Initial camera inspection found the illustrated-contact cleanup hiding the last two wedge tracks at the first hit. The corrected prefab keeps each flight until its own strike marker and restores caster recovery. The pre-admission batch passed all 46 EditMode cases, including the intact-shield and independent-flight tests.

Two graphics-enabled PlayMode cases passed in Steelcrest Citadel. Both directions showed the intended charging monster and restored the actors' positions after the cast. One still from the earlier Editor preview had shown a transient sprite before the preview settled. In the live player-side fixture, the target stayed at 330 HP before contact and fell to 322, 314 and 306 on the three strike markers. Uses fell once from eight to seven at the first contact. The recorded stereo mix peaked at 0.271 on a full-scale amplitude of 1. The saved-timeline cue render peaked at −3.2 dBFS across the five masters. `Logs/SkillSystem20261204/ferric-play.xml`, `ferric-live/`, `ferric-preview-corrected/` and `ferric-saved-audio.json` contain the native and audio evidence.

## Artwork provenance

ImageGen produced two original transparent raster sources. The canonical art tool preflight validated all 16 cells and generated the two rune sizes. [Source atlas](../tools/artwork/sources/ferric-salvo/atlas-source.png) · [Source rune](../tools/artwork/sources/ferric-salvo/rune-source.png) · [Frame contract](../tools/artwork/sources/ferric-salvo/source.json)

**Atlas prompt**

> Create an original transparent 4-by-4 VFX sprite atlas for the fantasy monster RPG skill Ferric Salvo. Sixteen clean isolated effects, exactly 4 columns and 4 rows, perfectly aligned invisible square grid, at least 15% transparent padding inside each cell. No cell boundaries. Pixel-clean hand-painted 2D anime game effect, cool charcoal steel with silver bevel and a little old bronze edge, tiny ivory highlights, limited sparks. Row 1, across frames: a pair of low bronze forked jaws and a slotted steel wedge slowly rise and lock, each sprite centered. Row 2: one same pointed slotted metal wedge, moving to the right, in 4 roll-angle variations, a short fine tail. Row 3: 4 compact distinct steel-brass chip bursts at the same center, for reference. Row 4: 4 progressively spreading falling chips and bronze dust trails, with low density. Strong central simple shape and natural hard metal silhouette. Only the individual effects, no monster, weapon handle, ground, lettering, frame, labels, border, haze or checkerboard. True alpha around each cell.

**Rune prompt**

> Create a single original round game skill icon on a perfectly square transparent canvas. Use a narrow beveled old-gold and bronze rim with discreet engraved small ticks, aged bright bevel, slate-blue charcoal enamel interior. Inset motif: three slotted beveled steel wedges in a compact rising diagonal, each pointing right, silver bright edge and a fine copper highlight. Readable on a small button, crisp anime fantasy polished game art, strong silhouettes, controlled detail. The round disk fills about 82 percent of the square. No text, numbers, lettering, backdrop, glow, square container or other icons. True transparent alpha outside the disk.
