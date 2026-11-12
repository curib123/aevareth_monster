# Anime-style skill sound redesign, 2026-11-13

All twelve production skills have a new, original sound score: 60 cast cues (charge, release,
impact, block and recovery for each skill) and the six persistent-status cues of Grove Focus, Root Aegis
and Thornbind. The cues were redesigned against the saved animations. Gameplay, animation, artwork,
camera, prefab hierarchy, asset GUIDs and save data are unchanged. The only runtime change is that
skill cues now play at their authored pitch (see "Runtime").

The quality reference was the glassy, magical, energetic feel of *That Time I Got Reincarnated as a
Slime*. It was used as a direction only: no anime audio was sampled, copied or recreated.

## How the sounds are made

Everything is rendered offline by `tools/audio/render-skill-sfx.py` from the per-skill designs in
`tools/audio/<skill>.py` (for example `moonclaw-rend.py`) and the shared toolkit in `tools/audio/anime_sfx/`.
Rendering is deterministic: the same sources produce byte-identical files.

* **Foley (`foley.py`).** No recordings ship with the project and none were licensed for this
  work, so each physical source is a published physical model, then pitched, stretched, filtered and
  layered like a recording:
  * paper, leaves, soil and gravel: Poisson micro-fracture grains;
  * bubbling, dripping and splashing water: Minnaert bubbles with van den Doel's rising chirp;
  * glass, metal, wood and seed pods: modal resonators;
  * bark, vine and rubber tension: stick-slip creaks;
  * air: whooshes and cloth or wing flaps whose band follows speed;
  * electrical crackle and fizz;
  * pitch-dropping thumps for physical weight.
* **Synthesis (`dsp.py`, `elements.py`).** Band-limited oscillators, two-operator FM, ring and
  amplitude modulation, a Hilbert single-sideband frequency shifter, and swept zero-delay-feedback filters
  (low-pass, band-pass, notch). Kilohearts Phase Plant and Xfer Serum are not available here; these
  are the open equivalents.
* **Reverb before frequency shifting.** `dsp.shimmer_space` sends a layer through a synthetic room,
  then a frequency shifter, then a filter, in parallel with the dry signal. This gives the moving
  crystalline reflections (Leaf Dart's glints, Grove Focus's blessing) and the sinking dark tails
  (Moonclaw Rend's slam, the Orbitfall smash). Before a downward shift, content that would fold
  through 0 Hz is removed with a 4th-order high-pass.
* **Three layers, one sound.** Every major event is built with `Cue.hit(attack, body, tail)`:
  * the transient;
  * the material body (processed Foley plus synthesis);
  * the space.

  The three layers are summed on a short bus with gentle glue compression. One room per skill is fed
  from the body and tail only, never from the transient, so the layers fuse instead of sounding like
  three files. Strong strikes inside continuous material get a 28 ms pre-impact dip.
* **Mastering (`score.py`).**
  * A 45 Hz high-pass. Phone speakers cannot reproduce sub-bass, so weight comes from 90–250 Hz
    and its harmonics.
  * Dynamic de-harshing around 4 kHz and a gentle air shelf.
  * Loudness targets per phase, measured with BS.1770 K-weighting. Hits are judged over 150 ms, so a
    short strike is not judged quieter than a long flurry.
  * A transparent look-ahead limiter at −3.2 dBFS sample peak, leaving headroom for three overlapping
    voices.
  * Silent first and last samples.

  `Cue.trim` scales an impact to its visible size, read from the camera shake. Leaf Dart (shake 3.5)
  and Thornbind (1.5) are lighter; Lightning Strike (14), Skyfang Blitz (16), Moonclaw Rend's slam (18)
  and the Orbitfall smash (16) are heavier.

## Synchronisation

`BattleCinematicPlayer` starts each cue on the frame that reaches its phase marker:
* the charge at the start of the cast;
* the release at the release marker;
* the impact or block cue at contact;
* the recovery cue at the recovery marker.

When the cast ends, it stops every voice. Within a phase, the presentation clock runs in real time,
so beats can be baked into a cue at the real-time offsets of their frames:

* `anime_sfx/unity_yaml.py` reads the saved prefab: its phase markers, its sprite tracks (start, frame rate
  and frame count), particle tracks and actor curves. Each design asks for frames by name, for example
  `cue.frame('Claw rends', 4)`, so the prefab stays the single timing authority.
* After an attack connects, the presentation clock holds for `BattleCinematicPlayer.ImpactHoldSeconds`
  (0.065 s; 0.10 s on a critical hit; none for buffs, shields or with reduced motion). Beats after
  contact include that hold. On a critical hit they therefore sound 35 ms before their frame, and with
  reduced motion 65 ms after it. Both are inside the usual audio–video detection limits (about 45 ms
  early and 125 ms late).
* Each cue lasts exactly the time it can play:
  * the charge until the release marker;
  * the release until contact;
  * the impact or block cue until the cast ends (without the hold);
  * the recovery cue until the cast ends.

  Impact, block and recovery cues have decayed to below −40 dBFS before the cast stops them, so
  nothing audible is ever cut. Charge and release hand over to the next phase's transient.
* The beats and their normalized cast times are written to `Tests/Fixtures/skill-sfx-sync.json`.
  `AnimeSkillSfxTests` re-derives each offset from the live prefab and the cast player's hold
  constant, then looks for the transient in the imported clip. A prefab retimed without re-rendering
  fails that test.

DSP-scheduled playback (`AudioSource.PlayScheduled`) was considered and not used. The cast clock
clamps each marker to the frame that shows it, and the cue starts on that same frame. Scheduling to
the theoretical marker time would separate the sound from the frame it belongs to.

## Runtime

* `BattleSoundMix` no longer changes playback pitch: it was 0.90–1.08, by role, element and
  phase. That offset existed to tell apart skills that shared generic clips. On the new cues it would
  stretch baked beats by up to 10% and detune the tonal layers. All five phase gains (multiplied by 1.3, about +2.3 dB, so skills sit above the battle music; before that: charge 0.36,
  release 0.54, impact 0.67, block 0.46, recovery 0.24, with the support, behaviour and critical
  adjustments) are unchanged.
* `BattleCinematicPlayer.ImpactHoldSeconds` and `CriticalImpactHoldSeconds` name the existing hold
  values; behaviour is unchanged.
* Battle music sits lower than the sounds:
  * the Battle scene plays its music at 0.45 of the player's music volume (about -7 dB), via
    `MusicContextResolver.BattleMusicLevel`;
  * a damaging hit also dips it to 0.55 (−5.2 dB), or 0.45 on a critical hit, ramping in over 40 ms,
    holding 160 ms and returning over 400 ms;
  * blocked hits, buffs and shields do not duck.

  The duck multiplies the music level in the director's existing per-frame volume path, and the
  context ducks (menus, loading) still apply.
* Import settings for all 66 live cues come from one explicit tool, `Tools/Aevareth/Skills/Apply Skill
  Cue Import Settings` (`SkillCueImportAuthoring`):
  * 48 kHz mono 16-bit PCM;
  * Decompress On Load;
  * Preload Audio Data off, because the player loads a cast's five cues just before its clock starts;
  * Force To Mono off, so Unity never rescales them.

  PCM was chosen over Vorbis so that the first cast of a skill does not stall the main thread while it
  decodes, and so that transients stay sample-exact. This is Unity's recommendation for short,
  frequently played effects. The 66 cues total about 7 MB of PCM in the build; at most one cast's
  cues (about 0.5 MB) are resident at a time.

## Element identities

Production skills exist in six elements. Fire, Ice, Light and Poison have no production skills, so
their identities from the brief have nothing to apply to yet; the toolkit's models (fizz, glass,
bubbles, thump) are ready for them.

| Element | Identity in this score | Skills |
| --- | --- | --- |
| Land / Nature | Leaf and paper crackle, seed-pod and wood modes, bark creaks, gravel, hollow-log resonance, A-major plucks for blessings | Leaf Dart, Grove Focus, Root Aegis, Thornbind, Seed Lance |
| Water | Minnaert bubbles, wandering flow bands, pressurised jets, splashes with droplets, upward-shifted wet reflections | Pressure Needle |
| Electric | FM capacitor whines, clustered crackle, ring-modulated snaps and buzz, downward FM zaps, thunder bodies | Lightning Dash, Lightning Strike |
| Air | Speed-following whooshes, spinning funnel bands, whistling wind blades, N-wave pressure bursts | Skyfang Blitz |
| Dark | Hollow notch-swept drones, reverse-reverb inhales, growls and a howl through formants, down-shifted inharmonic shards and tails | Moonclaw Rend, Nightraven Volley |
| Psychic | Ring-modulated gravity drones, evolving frequency shifts, telekinetic pulses, warped Doppler-like sweeps | Orbitfall Breaker |

## Per-skill audit (before → after)

*Before* is the shipped cue played the way the player played it: at the old pitch, so 44.1 kHz
cues were also time-stretched. *After* is the new cue. "Frames hit" counts the visual beats the new
score marks for that skill, and how many had a clear transient within 8 ms of their frame.

| Skill | Before | After |
| --- | --- | --- |
| Leaf Dart (Land, Ranged) | Impact −21.3 LUFS (150 ms); charge ran 0.07 s into the release; frames hit 5/9 | Three leaf flicks on the gathering frames and a glassy "shing" when the leaf is sharpened; a fluttering whistle that climbs, crests and accelerates down the authored progress curve; a crisp paper-and-twig thwack with chips on the star frames; four leaf chips on the falling-chip frames. Impact −16.2; frames hit 9/9 |
| Lightning Dash (Electric, Direct) | Impact −12.7; charge and release ran into the next phase; frames hit 4/8 | FM capacitor whine with sparks on the four charge frames and a crouch tick; a thunder-crack launch and a ring-modulated zap rushing with the dash; a thunderburst with discharge on the burst and residual-spark frames; static fizzing out. No return whoosh, because the monster visibly holds its contact pose until the cast ends. Impact −15.6; frames hit 8/8 |
| Grove Focus (Land, Buff) | Activation −18.0; frames hit 4/11 | Breathy A-major pad, seed-pod taps rising A–C#–E–A on the canopy frames, three harp plucks falling on the blessing frames, then a seed pop and a rising A-add9 bloom shifted upward (empowering). The crown plucks when an empowered hit is spent and falls when it ends. Activation −15.7; frames hit 11/11 |
| Root Aegis (Land, Shield) | Seal −20.3; frames hit 4/12 | Root grind and rising creak; a wooden clack on each of the eight bark-plate frames; a planted wooden lock with a warm amber bell under a moving notch and deep root resonance. A knock and ring when the shield absorbs a hit; three bark cracks when it ends. Seal −15.6; frames hit 12/12 |
| Thornbind (Land, Debuff) | Impact −21.1; charge ran 0.08 s over; frames hit 5/13 | A sinking minor-second dread, thorny scrapes on the four briar frames, four vine lashes on the clasp frames, then the knot cinching (snap, prick, squeezing creak and a falling, notch-swept dyad for the weakening) and tightening again on its second frame. Impact −16.1 (a light hit); frames hit 13/13 |
| Seed Lance (Land, Ranged) | Impact −20.8; frames hit 5/11 | Four seed clicks locking in a rising line over a bow-draw creak; a bowstring twang and a second thrum on the two launch frames; a thin whistle that accelerates to the target; a hard puncture whose glass ring rises as it pierces; husks patter on the three remnant frames. Impact −15.8; frames hit 11/11 |
| Pressure Needle (Water, Ranged) | Impact −18.0; frames hit 3/4 | 2.4 s condensation: a lift whoosh; swirling flow surging with the 4-frame loop (every 0.444 s); bubbles growing denser and higher; a squeeze as the needle forms; a climbing pressure whistle. Then a jet, the needle whistle, a precision splash with droplets on the splash frames, and drips as the monster descends. Impact −15.8; frames hit 4/4 |
| Lightning Strike (Electric, Ranged) | Impact −10.1; recovery cut by the cast end at −28 dBFS; frames hit 3/9 | Rumble and hum rising, with a discharge on each of the six storm frames; a sizzling bolt with a zap per descent frame, inhaling (reversed thunder) into contact with the camera-shake ramp; a thunderclap (crack, pitch-dropping boom, thunder roll through reverb and a downward shift). Impact −13.7, the heaviest ranged hit; frames hit 9/9 |
| Skyfang Blitz (Air, Direct) | Impact −9.3; release ran 0.64 s past contact; recovery cut at −30 dBFS; frames hit 3/11 | Gusts and puffs on the wind frames, push-off, leap, the tornado forming, a reverse swish as the monster vanishes and the funnel spinning; the funnel bursts, the monster reappears and a falling dive whistle leads into a kick with an N-wave sonic boom and pressure rings on the boom frames; wind wisps. Impact −13.5; frames hit 11/11 |
| Moonclaw Rend (Dark, Direct) | Impact −10.9; rends placed at 0.00/0.09/0.21/0.30 s without the hold (about 65 ms before their frames); charge and release overlapped by 0.39 s and 0.29 s; frames hit 6/15 | Hollow drone, smoke inhaling as the monster dissolves, four heartbeat pulses on the wolf frames and a howl; a snarling pounce shaped by the leap arc, paws landing; rends at the recoil keys 0.53, 0.565, 0.61 and the slam at 0.645 (heard at 0, 0.156, 0.273 and 0.364 s); smoke dissolving; the shadow darting home and the monster reforming. Impact −13.7; frames hit 15/15 |
| Orbitfall Breaker (Psychic, Direct) | Impact −10.1; impact and recovery cut by the cast end; charge and release overlapped; frames hit 3/13 | Ring-modulated, upward-shifting gravity drone with a ping per ring frame; a warp and whoosh bending to the top of the arc and down; spiral strike, crescent sweep (0.635), an inhale as the monster rises, and the gravity smash (0.72) with a space-bending tail; falling pings as the rings collapse, the curved return and the reform. Impact −14.7; frames hit 13/13 |
| Nightraven Volley (Dark, Ranged) | Impact −11.3; charge and release overlapped by 0.49 s and 0.31 s; frames hit 2/11 | Eclipse drone with whispers and dark glassy ticks on the sigil frames, the first wing burst on the breakout frame (0.28); wing beats swelling along the arc with two caws; three starbursts on frames 1–3 (beak peck, down-shifted dark starlight, feathers), a last flare, and smoke drifting. Impact −14.8; frames hit 11/11 |

Across all 66 cues:

| Measure | Before | After |
| --- | --- | --- |
| Impact loudness spread across the 12 skills | 12.0 dB (−21.3 to −9.3) | 2.6 dB (−16.2 to −13.5), scaled by visible size |
| Charge / release / recovery loudness spread | 16.5 / 10.7 / 18.4 dB | 0.2 / 0.7 / 0.5 dB |
| Cues the cast end stopped while still audible | 4 | 0 |
| Charge or release cues still sounding into the next phase | 13 | 0 (each ends on its handover) |
| Visual frames with a transient on them (of 127) | 47 | 127, within 2 ms |
| Playback pitch | 0.90–1.08 (stretching and detuning) | 1.00 |
| Sample rate | 44.1 kHz (one skill at 48 kHz) | 48 kHz |

## Validation

* `python -m unittest discover -s tools/audio -p test_anime_sfx.py` covers:
  * K-weighting calibration;
  * the frequency shifter and its fold guard;
  * swept-filter stability and the limiter;
  * the onset measure;
  * prefab timing and the hold-aware clock;
  * that the score covers exactly the catalog in `BattleSkill.cs`;
  * that a fresh render is byte-identical to the shipped clips.
* The render itself fails if any cue exceeds its window or ceiling, has not decayed before the cast
  stops it, or misses a beat (less than 4 dB of rise, or more than 8 ms off its frame).
* EditMode `AnimeSkillSfxTests`: import policy, windows, silent edges and headroom, decayed tails,
  authored pitch, distinct cues, and every baked beat re-derived from the prefabs and found in the
  imported clips. `SkillSoundPolishTests` checks the shipped WAV bytes.
* PlayMode `SkillSfxPlaybackTests` casts all twelve skills through the real cast player with the real
  prefabs and cues, and checks that:
  * each cue starts on its own voice, once, on its marker frame;
  * the cast end stops nothing audible;
  * a blocked strike plays the block cue;
  * interruption silences every voice at once, and a recast starts clean;
  * damaging hits duck the music on their contact frame, while blocked hits and support casts do
    not.

  The old `tools/audio/skill_cue_polish.py` and `test_skill_impact_audio.py` were retired: every
  generator that used them has been rewritten.
* Full suites (Unity 6000.5.6f1, closed batch Editors with test sessions), compared by test name with
  the previous main:
  * **EditMode:** 2,906 tests. No new failures; `SkillSoundPolishTests`, which failed before, now
    passes; all 7 new tests pass.
  * **PlayMode:** 466 tests. All 3 new tests pass. The one new failure,
    `NativeVfxAudioUsesThreeReusableIndependentVoicesAndMuteStopsThem`, expected the release voice
    to play at a different pitch from the charge voice. It now expects the authored pitch, still
    checks that the voices are independent, and passes.

  Every other failure also fails on main, including six cinematic-player PlayMode tests about
  opponent stillness, monster overlap and recoil framing, and one that loads a missing
  `fire-ember-shot` clip.

## Not verified

* Nobody has listened to these cues, on headphones or on a phone speaker. Everything above is signal,
  timing and integration evidence, not a perceived-quality rating. The "9/10" goal from the brief is
  unassessed.
* No Android build was made, and nothing was run on the device, for this change.
* The Foley layers are physical models, not recordings. Real licensed ASMR or Foley recordings could
  replace any model inside the same three-layer events.
* The beats are tuned to normal play. On critical hits and with reduced motion, post-contact beats
  shift by the hold difference (see "Synchronisation").
* Lightning Dash and Skyfang Blitz freeze the monster at its contact pose and snap it home when the cast
  ends; that is the existing animation, so their recovery has no return sound.

## Changing a sound

1. Edit `tools/audio/<skill>.py`.
2. Run `python tools/audio/render-skill-sfx.py` (all skills, in place; it also refreshes the sync
   fixture). Use `--preview DIR` for WAVs and spectrograms with the beats marked.
3. Run `Tools/Aevareth/Skills/Apply Skill Cue Import Settings` in a closed batch Editor with an
   `AEVARETH_TEST_SESSION`; it is idempotent.
4. Run the Python tests, `AnimeSkillSfxTests` and `SkillSfxPlaybackTests`.

If a prefab is retimed, re-render: the sync test will say which beat moved.
