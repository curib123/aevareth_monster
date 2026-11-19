# Elemental discoveries and treasure

The ten canonical Legendary refuges and forty existing treasure locations use
deliberate nearby taps. Their world, location, monster and quest IDs still
identify the authored refuges, and reward tables and saved completion flags
remain authoritative.

| World | Hidden Legendary object | Treasure identity |
| --- | --- | --- |
| Verdant Reach | Leafy forest bush | Oak, leaves, flowers and emeralds |
| Tideglass Coast | Pearlescent seashell | Coral shell and sea glass |
| Emberfall Peaks | Cracked volcanic rock | Obsidian, copper and lava seams |
| Zephyr Heights | Swirling whirlwind | Cloudstone, feathers and silver |
| Stormforge Reach | Electrified crystal | Forged cobalt and lightning |
| Frostveil Expanse | Frozen crystal | Faceted ice and snowflakes |
| Dawnspire Sanctuary | Radiant shrine | Ivory marble and sunburst gold |
| Umbral Hollow | Moving shadow | Ebony, amethyst and crescent silver |
| Venomfen Marsh | Poisonous mushroom | Swampwood, roots and glowing fungi |
| Astral Reverie | Floating rune stone | Indigo crystal and constellations |

## Authored owners and input

The saved Verdant Reach scene owns its complete course overrides. The nine
successor course prefabs own theirs; their existing scenes instantiate them.
Each existing StoryPoint binds its artwork, range, chest or Legendary reveal.
The saved gesture surface references those five tap targets per world. Short
press/release on the same object is required; holds, movement drags and other
HUD controls retain their existing behavior. Collider entry/stay cannot activate
either discovery type. The default interaction distance is exposed in the
Inspector and is checked again by the StoryPoint before the authoritative call.

`PlatformerDiscoveryMotion` animates only saved references. It never builds a
runtime hierarchy. Inspector fields own art, concealed eyes, glow, particle
systems, original audio, volume and per-world timing/motion. Ambient eyes fade
in and blink during occasional stronger trembling. A valid tap sequences strong
shaking, eye emphasis and an elemental burst before the existing encounter or
reward notice. One owner latch blocks repeated taps and movement during that
short sequence. Cancel, disable and focus/pause interruption restore transforms,
stop effects and release that latch. Reduced motion, reduced flash, mute and
world-SFX volume use the existing preference system.

Legendary discovery uses the existing WorldSession transaction, then defers
encounter presentation until reveal completes. Cancellation closes the pending
encounter and leaves an eligible refuge open for another attempt.
Chest rewards use the existing atomic transaction before the animation. A save
failure stays closed; interruption after a successful save restores the opened
appearance. Rebinding a saved course cannot award the reward again.

## Legendary capture and retries

Use the matching elemental Prism on a living Legendary at or below
`max(1, ceil(maximum HP / 100))` HP. The battle header displays the exact
threshold and changes when the opponent is in range. The item bag lists the
required Prism, shows the odds and current HP, and explains blocked attempts.

Defeat closes the refuge for the rest of the current visit. Walking away,
returning from Battle, or reloading in the same course preserves that cooldown.
Leaving through the Atlas, Home, or travel to another world ends the visit.
Discovery stays recorded, earlier defeats can be retried, and the
first-victory rewards can be earned only once. A successful capture claims the
refuge permanently, including after releasing the companion.

## Assets and explicit tools

Original hiding-object sprites and metadata were recovered from Git commit
`cf76f00e` into `Art/Worlds/Platformer/Adventure/`; unrelated terrain/character
work was not restored. `Art/Worlds/Platformer/Discoveries/` contains ten new
three-state chest atlases and the shared eye/mote atlas. Built-in ImageGen
produced the PNGs; [art provenance and prompts](elemental-discovery-art.json)
records their generation. Existing produced monster art remains unchanged.

`Art/Audio/ElementalDiscoveries/` contains thirty original idle, reaction and
reveal cues. `python tools/audio/elemental-discoveries.py --check` verifies their
deterministic hashes, mono 16-bit PCM, faded edges, levels and unique content.
The generator uses original material synthesis, without recordings or copied
complete skill sound sequences. The clips total less than one megabyte.

With the interactive Editor closed, run
`Aevareth.Editor.PlatformerWorldSceneAuthoring.AuthorElementalDiscoveries`
in a clean batch Editor with a fresh `AEVARETH_TEST_SESSION`. This narrow,
guarded, idempotent operation extends the existing owners; it does not invoke
world rebuilds or modify maps. The Animator controllers and closed/opening/open
clips are saved under `Animations/PlatformerDiscoveries/`. Source alpha bounds
set physical ground contact and natural scaling; import rectangles preserve
soft glow edges. Original GUIDs and existing sprite IDs remain stable.

The companion explicit operation
`Aevareth.Editor.PlatformerWorldSceneAuthoring.AlignDiscoveryPaintedTreads`
aligns Tideglass and Stormforge presentation with their painted walking treads,
conceals the original Forest/Umbral eye glints beneath the animated pair, and
fits all fifty interaction triggers to the visible closed-object silhouette.
The named `Painted Tread Presentation` socket exposes those adjustments in the
Inspector. Terrain collision surfaces, checkpoints and course roots stay fixed.
Existing Refuge Clue text is retained with its renderer disabled; location
titles remain visible. Reruns preserve the authored presentation tuning.

`Aevareth.Editor.ElementalDiscoveryPreview.Capture` produces sixty contextual
and detail PNGs under `Logs/ElementalDiscoveries/Previews/`. These are native
EditMode camera samples of the saved presentation, not live gameplay evidence.
The PlayMode interaction tests can separately write live camera samples using
`AEVARETH_DISCOVERY_CAPTURE_DIR`. Test documents and preferences use explicit
test sessions; production player saves are unchanged.

## Validation

Verified on 2026-11-17 in Unity 6000.5.6f1 directly in this checkout, using
closed batch Editors and fresh scoped `AEVARETH_TEST_SESSION` tokens.

| Evidence | Result |
| --- | --- |
| Relevant native EditMode cases | 138 distinct cases have passing latest results |
| Native PlayMode cases | 12 passed; zero failures or skips |
| Saved discovery bindings | Ten Legendary refuges and forty chests across all ten worlds |
| Live interaction/persistence loop | All forty chest claims and reloads; all ten Legendary reactions and terminal outcomes |
| Real scene transitions | Native pointer, reveal, existing dialogue, saved Battle scene, retreat and exact course return in all ten worlds |
| Presentation | Sixty live camera frames plus sixty refreshed EditMode state samples at 540x960 |
| Original serialized objects | All 74,441 original object IDs retained; none removed |
| Existing supported ground | All fifty contacts resolve: thirteen flat and thirty-seven elevated |
| Metadata/audio checks | No malformed or duplicate GUIDs; all thirty original cues pass level/format/hash checks |

The main EditMode result contains 137 passing cases and the earlier Guardian
fixture's obsolete direct-flag assertion. That fixture now checks the canonical
pre-Guardian dependency chain and passes its separate native follow-up. Together
the main and follow-up XML provide passing latest results for all 138 distinct
cases. The save-version fixtures were aligned with the already established
version 15; production save formats and story gates did not change.

Raw XML, Editor logs and the reconciled `validation-summary.json` are local in
`Logs/ElementalDiscoveries/`. `playmode-final.xml` includes the real all-world
scene-transition test. `editmode-final.xml` and `editmode-story-contract.xml`
contain the EditMode evidence. Preview state images explicitly sample authored
presentation beats; live captures and the runtime tests separately verify
animation progression. Some live idle captures precede the first parallax
update, so backdrop review uses later live frames and the refreshed previews.

Original transform positions, rotations and scales are unchanged. Only intended
presentation bindings, children, interaction hitboxes and obsolete clue-renderer
visibility changed. Original monster artwork, definitions, terrain collision,
player controls, camera, checkpoints, parallax, maps, IDs and gameplay rules
remain intact. No player save was read or modified by validation.

These are native Windows Editor, EditMode, PlayMode and camera-render results.
Android APK packaging, physical device performance and speaker audition were
not tested. The Android texture imports and particle limits are configured, but
they are not device-performance measurements. These runs disabled Burst JIT
compilation because Windows Application Control blocked generated JIT DLLs
(error 4551); production project settings were not changed.

### Capture and revisit verification, 2026-11-19

The capture and retry update was tested in Unity 6000.5.6f1 on Windows using
closed batch Editors and fresh `AEVARETH_TEST_SESSION` tokens. The latest
results passed for all 241 distinct EditMode and 35 distinct PlayMode cases.

| Check | Observed result |
| --- | --- |
| First discovery in each world | Ten fresh routes earned earlier world access through regular combat and portal commands. On each target course, the native motor walked from the authored arrival to the required story stops and local ruins, followed by a real ruins battle, entry to the refuge, and its authored tap and reveal. Verdant's route was walkable, and the other nine used 24–57 jumps. The measured courses used no teleports, checkpoint moves, or granted quest flags. |
| Live refuge presentation | All ten courses passed native pointer input, concealment, glowing eyes, shaking, elemental reveal, encounter dialogue, Battle entry, retreat, and return to the battle-entry position. The scene-transition fixture used legacy saved progress to isolate this presentation. The interaction fixture also checked all 40 treasure rewards. |
| Defeat and re-entry | All ten encounters closed for the current visit, including after reload. The next visit allowed a second reveal, with no duplicate coins or companion XP. A separate live Battle and Atlas test verified the victory-card retry notice, return to the same course, and re-entry through the Atlas. |
| Prism capture | Live Battle controls rejected above-limit HP and the wrong Prism without spending stock or turns. The Legendary broke out of a matching Prism at 3/201 HP in one controlled fight and was captured at 2/201 HP in another. The capture claim survived reload. All ten current Legendary stat definitions have maximum HP below 100, so their authored fights display a 1 HP target. |
| Portrait captures | The tests wrote 60 live discovery/treasure PNGs and four 540×960 Battle UI previews covering above-range HP, wrong Prism feedback, the defeat hint, and a successful capture. |

The scoped receipts and PNGs are in `Logs/LegendaryEncounters-20261119-212229/`.
`editmode.xml` has 196 passes and one inconclusive test that needed a camera.
The graphics-enabled `editmode-final.xml` passed all 126 cases, including that
camera check and the saved discovery bindings.

`playmode.xml` contains the initial 32/35 results. The three failures were a
victory notice cleared by the result panel, a drawer test that attempted to
reopen through its disabled launcher, and an assertion requiring a jump on
Verdant's walkable route. `playmode-recheck.xml` contains the 13/13 rerun
covering those cases, all ten physically measured routes, and the native
successful capture. These are Windows Editor results.
