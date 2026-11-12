# Battle music

The six battle cues play original melodic loops: a singable lead over a light, rhythmic bed that
keeps moving without turning harsh. They replace the earlier supplied recordings, which remain in
Git history (the commit before this change). Cue ids, resource paths, `.meta` files, GUIDs and the
battle handoff (`transitionSeconds` 0.65) are unchanged, and `MusicContextResolver.BattleCue` routes
each battle exactly as before. The three battle stingers, the Concord Tower hall music and every other
cue keep their own music.

| Cue | Plays for | Key, meter, tempo | What you hear |
| --- | --- | --- | --- |
| `bgm_battle_wild` | wild encounters | D Dorian, 4/4, quarter = 132 | A bright flute theme over pizzicato and acoustic bass with a soft kit; violins and marimba join for the lift; a hush of tremolo strings in the break. |
| `bgm_battle_trainer` | trainer battles | E Aeolian, 4/4, quarter = 138 | A confident violin theme over spiccato strings and a snare-backbeat kit, a horn a chord-tone below in the lift, a stripped bridge. |
| `bgm_battle_guardian` | ancient guardian fights | G Aeolian, 4/4, quarter = 120 | A heavy but lyrical horn theme over a low cello ostinato, contrabass, timpani and taiko; cello, violins and choir widen it; a tremolo break. |
| `bgm_battle_legendary` | legendary encounters | D Lydian, 6/8, quarter = 100 | A rolling 6/8 harp bed under a violin theme, a choir and horn in the lift, a celesta shimmer and taiko on the beat. |
| `bgm_battle_concord_tower` | Concord Tower floors and elite fights | C Dorian, 4/4, quarter = 144 | An oboe theme over a marimba climb in a 3+3+2 rhythm, staccato strings and a tight kit, rising to a violin harmony. |
| `bgm_battle_unanswered_star` | the final Superboss fight | D Aeolian, 4/4, quarter = 126 | The longest loop: a violin theme, a hushed "star" section (choir, tremolo strings, celesta) and a full climax with horn, strings, timpani and taiko. |

Every loop returns to its opening after a passing-tone return of the theme, so they repeat without a
fanfare or a fade. Each follows the same arc: statement, lift (harmony voice, strings, fuller
percussion), return, break (pulse drops, tremolo strings), final lift. Nothing uses vocals, harsh brass
stabs, sirens or cymbal washes.

## Sound and mix

- **Palette:** General MIDI instruments rendered with GeneralUser GS (flute, oboe, violin, horn, cello, harp,
  marimba, celesta, choir, strings, timpani, taiko) plus its drum kit (kick, side stick, toms,
  shaker, tambourine, hats). Bright voices and the kit are softened with a low-pass so no high
  ticks stand out.
- **Balance by measurement:** each voice is rendered alone and set a stated number of dB under the lead
  (see the engine notes in [elemental-world-music.md](elemental-world-music.md)).
- **Room:** a tight synthetic room (about 1.5 to 2.6 s) wrapped circularly onto the first bar, so the
  loop joins without a seam.
- **Mastering:** constant gain to about -23 LUFS integrated, the same effective level as every other
  music cue (the old wild-battle file was louder and relied on a 0.47 catalog gain; it now plays at
  gain 1), 48 kHz stereo Vorbis q5.

| Cue | Meter, tempo | Form | Length | LUFS | True peak (dBTP) | Range (LU) | Seam jump | Centroid | Size (KB) |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `bgm_battle_wild` | 4/4, quarter = 132 | A B A2 C A3, 40 bars | 72.7 s | -22.98 | -10.3 | 5.1 | 0.19 | 1188 Hz | 1094 |
| `bgm_battle_trainer` | 4/4, quarter = 138 | A B A2 C A3, 40 bars | 69.6 s | -22.99 | -10.8 | 2.1 | 0.02 | 1711 Hz | 1092 |
| `bgm_battle_guardian` | 4/4, quarter = 120 | A B A2 C A3, 40 bars | 80.0 s | -23.00 | -11.3 | 2.6 | 0.15 | 1166 Hz | 1172 |
| `bgm_battle_legendary` | 6/8, quarter = 100 | A B A2 C A3, 40 bars | 72.0 s | -22.99 | -10.4 | 1.7 | 0.20 | 1716 Hz | 1159 |
| `bgm_battle_concord_tower` | 4/4, quarter = 144 | A B A2 C A3, 40 bars | 66.7 s | -22.99 | -11.9 | 3.8 | 0.13 | 1278 Hz | 1000 |
| `bgm_battle_unanswered_star` | 4/4, quarter = 126 | A B A2 C D A3, 48 bars | 91.4 s | -23.01 | -11.3 | 2.2 | 0.21 | 1631 Hz | 1452 |

Seam jump is the largest sample difference between the loop's last and first frames divided by the
track's own 99.9th-percentile adjacent-sample jump (below 1 means the join is smoother than ordinary
playback). Full figures, including per-voice levels, are in
`tools/audio/battle-music-sessions/measurements.json`.

## Verification and its limits

Verified: rendering is deterministic (a second render of the wild cue gave a byte-identical file), every
written melody note is a chord tone and every bar opens on one (`--check`; returns of the theme add passing
tones), levels, true peaks, seams and band energy are measured as above, and native EditMode tests pin the
six recordings, their meters, tempo and length bounds, level, handoff and distinct feels
(`BattleMusicTests`).

Not verified: nobody has listened to these loops. Melodic quality, how the kit and bass feel against the
action, long-session comfort and playback on a phone speaker, earbuds or an Android device are unchecked, and
the battle stingers were not retuned to the new keys. Listen in a few fights and adjust the score (a melody, a
voice's `rel`, the kit, the room) if anything is off.

## Reproduce

Editable sessions (JSON and Standard MIDI, drums on channel 10) are in `tools/audio/battle-music-sessions/`.
The composer is `tools/audio/compose-battle-music.py`; it shares its engine with
`tools/audio/compose-elemental-world-music.py`. The renderer needs Python 3.12 with `numpy`, `soundfile`,
`mido==1.3.3` and `tinysoundfont==0.3.7`, FFmpeg on PATH and the pinned GeneralUser GS bank (see
[calm-harp-music.md](calm-harp-music.md); place it at `AudioProduction/GeneralUser-GS/GeneralUser-GS.sf2` or
pass `--soundfont`). The bank is never shipped in Unity; only the rendered OGGs are.

```powershell
python tools/audio/compose-battle-music.py --check                       # chord tones and ranges
python tools/audio/compose-battle-music.py --work-dir <folder>           # render the six loops
python tools/audio/compose-battle-music.py --work-dir <folder> --install # copy OGGs, patch the six catalog entries
```

Edit a melody, chord list, voice or the kit in the script, render, listen, then install and update the
pinned hashes in `BattleMusicTests`. Installing leaves `.meta` files alone, so importer settings and GUIDs
stay.
