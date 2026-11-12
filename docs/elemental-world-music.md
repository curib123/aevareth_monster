# Elemental world music

The nine elemental worlds after Verdant Reach each play their own calm loop while the
player explores their platformer course. Unlike the five screens that share Character
Creation's harp sound ([calm-harp-music.md](calm-harp-music.md)), every world here takes
its mode, meter, tempo, featured instruments and accompaniment gesture from its story
brief ([world-music-briefs.json](../tools/audio/world-music-briefs.json)) and its
element, so the nine do not sound like one piece in nine keys.

Cue ids, resource paths, `.meta` files and GUIDs are unchanged, and `MusicContextResolver`
routes each saved world id exactly as before. The retired supplied recordings remain in Git
history (the commit before this change). Verdant Reach, Home, Title, Starter Selection and
the Atlas keep the calm harp loops; Codex, battle, epilogue, credits and every stinger keep
their own music.

## What each world plays

Every loop is original, written as scale degrees in
`tools/audio/compose-elemental-world-music.py`. Each sticks to the brief's tonic and mode.
Tideglass, Stormforge, Dawnspire and Umbral keep the brief's tempo; Emberfall (76, brief
84) and Zephyr (84, brief 90) are slightly slower so that they stay calm.

| World | Element, keeper | Key, meter, tempo | What you hear and why |
| --- | --- | --- | --- |
| Tideglass Coast | Water, Mira the Tide Keeper | G Mixolydian, 6/8, quarter = 66 | A harp theme over a rocking four-note tide figure; pearl vibraphone glints; a low recorder echo and cello pedal. The wreck-memory section hands the theme between the harp and a bowed violin voice. Soft surf swells underneath. |
| Emberfall Peaks | Fire, Kael the Hearth Keeper | A Aeolian, 3/4, quarter = 76 | A sarabande for cello and bassoon in dialogue (two bars each), warmed by a natural horn in the middle and the final return, with a muted timpani on every fourth bar there. Sparse pizzicato embers and a plucked dulcimer. The quiet middle is the cello alone, "protecting the coal". |
| Zephyr Heights | Air, Sora the Bell Keeper | C Lydian, 3/4, quarter = 84 | An alto flute and a high viola pass one rising theme across the stereo field, a light harp keeps the steps, a pan-flute organ holds the air and two soft bells answer each other. Wide, bright room and a gentle wind bed. |
| Stormforge Reach | Electric, Iona the Circuit Keeper | E Dorian, 5/4 (3+2), quarter = 75 | Cello and bass clarinet play separated gestures that join into one theme with a horn and strings, then thin out again. Muted dulcimer, plucked strings, vibraphone sparks and distant rain. |
| Frostveil Expanse | Ice, Eira the Aurora Keeper | F-sharp Aeolian, 4/4, quarter = 60 | Near-motionless alto flute phrases, a low viola, slow strings that bloom like an aurora, rare harp harmonics and music-box notes in a long, cold hall with snow-soft wind. |
| Dawnspire Sanctuary | Light, Avel the Garden Keeper | F Lydian, 4/4, quarter = 66 | A warm harp states the theme alone, lyrical violins and a low horn widen it, a celesta and harp spring runs through the quiet middle and voices open the return. |
| Umbral Hollow | Dark, Nyra the Vigil Keeper | B Aeolian, 3/2, quarter = 90 (half = 45) | A stately 3/2 where an English horn speaks a short name and a bass viol answers; a low organ, soft voices, a candle-like harp and a low bell at the start of each opening phrase keep the watch. Dark but welcoming. |
| Venomfen Marsh | Poison, Tavi the Fen Apothecary | G Dorian, 7/8 (3+2+2), quarter = 70 | A curious oboe over a plucked viol in an uneven but unhurried meter, a low cello, and marimba drops measured out like doses in the interlude. Wetland air; no swamp effects. |
| Astral Reverie | Psychic, Selene the Dream Keeper | E-flat Lydian, 4/4, quarter = 60 | A viola and a harp hand one theme back and forth in fragments, a celesta answers, the voices join in the last section and the loop ends on an open dominant chord, leaving room for another voice. |

Shared principles, from the briefs: no vocals, no battle crescendos, no constant ostinato,
no sub-bass drone, bright bells and glints only rarely, ambience as a quiet filtered-noise
bed rather than recognisable events. Returns of the main theme add passing tones. Sections
differ in orchestration, never in loudness by more than a few LU.

## Sound and mix

- **Palette:** General MIDI instruments rendered with GeneralUser GS: harp, cello, viola,
  violin, flute, oboe, English horn, bassoon, clarinet, horn, dulcimer, vibraphone, marimba,
  celesta, music box, glockenspiel, organ, voices, timpani, pizzicato and slow strings.
- **Balance by measurement:** each voice is rendered alone and set a stated number of dB
  under its world's lead (`rel` in the score; sparse glints and echoes are set by peak), so
  accompaniment never disappears and never competes with the melody.
- **Space:** every world has its own synthetic room (reverberation time, damping and
  pre-delay), applied as a circular convolution so the tail wraps onto the first bar and
  the loop has no audible join. Dark and cold worlds use long, damped rooms; Venomfen and
  Emberfall are small and close.
- **Brightness:** harsh voices (high viola, dulcimer, violin, glockenspiel) get a gentle
  low-pass so no world is much brighter than Character Creation.
- **Ambience:** a quiet filtered-noise bed (surf, hearth air, wind, rain, snow wind,
  fountain air, cathedral air, wetland air, observatory air) swells a whole number of times per
  loop, so it loops without a seam and no single event recurs.
- **Mastering:** constant gain to about -23 LUFS integrated like Character Creation, catalog
  gain 1, 48 kHz stereo Vorbis q5 (Unity re-imports them with the existing streaming
  importer settings).

| Cue | Meter, tempo | Form | Length | LUFS | True peak (dBTP) | Range (LU) | Seam jump | Centroid | Notes per second |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `bgm_world_tideglass_coast` | 6/8, quarter = 66 | A B A2 C A3, 40 bars | 109.1 s | -22.96 | -8.7 | 5.5 | 0.13 | 1276 Hz | 4.01 |
| `bgm_world_emberfall_peaks` | 3/4, quarter = 76 | A B A2 C A3, 40 bars | 94.7 s | -22.97 | -10.5 | 4.0 | 0.03 | 1177 Hz | 3.97 |
| `bgm_world_zephyr_heights` | 3/4, quarter = 84 | A B A2 C A3, 40 bars | 85.7 s | -22.96 | -9.6 | 6.4 | 0.05 | 1898 Hz | 2.85 |
| `bgm_world_stormforge_reach` | 5/4, quarter = 75 | A B C, 24 bars | 96.0 s | -22.96 | -11.2 | 5.2 | 0.04 | 1574 Hz | 1.88 |
| `bgm_world_frostveil_expanse` | 4/4, quarter = 60 | A B A2, 24 bars | 96.0 s | -22.96 | -8.3 | 6.0 | 0.31 | 1318 Hz | 1.12 |
| `bgm_world_dawnspire_sanctuary` | 4/4, quarter = 66 | A B C A2, 32 bars | 116.4 s | -22.97 | -8.9 | 5.5 | 0.16 | 1714 Hz | 3.56 |
| `bgm_world_umbral_hollow` | 3/2, quarter = 90 | A B A2, 24 bars | 96.0 s | -22.98 | -10.5 | 5.3 | 0.04 | 1301 Hz | 2.17 |
| `bgm_world_venomfen_marsh` | 7/8, quarter = 70 | A B C A2, 32 bars | 96.0 s | -22.96 | -13.8 | 3.9 | 0.12 | 1340 Hz | 2.35 |
| `bgm_world_astral_reverie` | 4/4, quarter = 60 | A B A2, 24 bars | 96.0 s | -22.96 | -10.4 | 5.8 | 0.16 | 1735 Hz | 1.64 |
| `bgm_character_oath` (reference) | 6/8, quarter = 96 | | 60.0 s | -22.95 | | 4.9 | 0.08 | 1095 Hz | |

Seam jump is the largest sample difference between the loop's last and first frames divided
by the track's own 99.9th-percentile adjacent-sample jump (below 1 means the join is
smoother than ordinary playback). Full figures, including per-voice levels, are in
`tools/audio/elemental-world-sessions/measurements.json`.

## Verification and its limits

Verified: the rendering is deterministic (a second render gives byte-identical files), every
melody bar opens on a chord tone and every written melody note is a chord tone (`--check`;
returns of the theme add passing tones), levels, true peaks, seams and band energy are
measured as above, and the native EditMode tests pin
the nine recordings, the catalog metadata, the routing and the distinctness of the nine feels
(`ElementalWorldMusicTests`).

Not verified: nobody has listened to these loops. Melodic quality, instrument balance,
long-session comfort, and playback on a phone speaker, earbuds or an Android device are
unchecked; only the electrical measurements above exist. Listen to each world in the game
and adjust the score (a melody, a voice's `rel`, a room or a bed) if anything is off.

## Reproduce

Editable sessions (JSON and Standard MIDI, with each world's element and keeper) are in
`tools/audio/elemental-world-sessions/`. The renderer needs Python 3.12 with `numpy`,
`soundfile`, `mido==1.3.3` and `tinysoundfont==0.3.7`, FFmpeg on PATH and the pinned
GeneralUser GS bank (see [calm-harp-music.md](calm-harp-music.md); place it at
`AudioProduction/GeneralUser-GS/GeneralUser-GS.sf2` or pass `--soundfont`). The bank is never
shipped in Unity; only the rendered OGGs are.

```powershell
python tools/audio/compose-elemental-world-music.py --check               # chord tones and ranges
python tools/audio/compose-elemental-world-music.py --work-dir <folder>   # render the nine loops
python tools/audio/compose-elemental-world-music.py --work-dir <folder> --install   # copy OGGs, patch the nine catalog entries
```

Edit a melody, chord list, voice or room in the script, render, listen, then install and
update the pinned hashes in `ElementalWorldMusicTests`. Installing leaves `.meta` files
alone, so importer settings and GUIDs stay.
