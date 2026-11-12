# Calm harp music

Home, the onboarding title, Starter Selection, the Atlas and all ten elemental fields share
the harp-led sound of Character Creation (`bgm_character_oath`). Character Creation itself,
Codex, the Home epilogue, battles, credits, loading and the stingers keep their own music.

| Screen | Cue | Key and tempo | Form | Length | Woodwind echo |
| --- | --- | --- | --- | --- | --- |
| Onboarding title | `bgm_title_lanterns_at_dawn` | D major, quarter = 100 | A B A B, 32 bars | 57.6 s | flute |
| Starter Selection | `bgm_starter_first_bond` | A major, 104 | A B A B, 32 bars | 55.4 s | ocarina |
| World Map atlas | `bgm_atlas_ten_seals` | C Mixolydian, 108 | A B A C A, 40 bars | 66.7 s | flute |
| Home | `bgm_home_lanternrest` | F major, 92 | A B A C A, 40 bars | 78.3 s | ocarina |
| Verdant Reach | `bgm_world_verdant_reach` | E Dorian, 104 | A B A C A, 40 bars | 69.2 s | pan flute |
| Tideglass Coast | `bgm_world_tideglass_coast` | G Mixolydian, 88 | A B A B, 32 bars | 65.5 s | recorder |
| Emberfall Peaks | `bgm_world_emberfall_peaks` | A minor, 100 | A B A C A, 40 bars | 72.0 s | bassoon, an octave down |
| Zephyr Heights | `bgm_world_zephyr_heights` | C Lydian, 100 | A B A C A, 40 bars | 72.0 s | flute |
| Stormforge Reach | `bgm_world_stormforge_reach` | D Dorian, 112 | A B A C A, 40 bars | 64.3 s | clarinet, an octave down |
| Frostveil Expanse | `bgm_world_frostveil_expanse` | F-sharp minor, 80 | A B A B, 32 bars, sparse | 72.0 s | ocarina |
| Dawnspire Sanctuary | `bgm_world_dawnspire_sanctuary` | B-flat Lydian, 88 | A B A C A, 40 bars | 81.8 s | flute |
| Umbral Hollow | `bgm_world_umbral_hollow` | B minor, 76 | A B A B, 32 bars, sparse | 75.8 s | English horn, an octave down |
| Venomfen Marsh | `bgm_world_venomfen_marsh` | G Dorian, 96 | A B A C A, 40 bars | 75.0 s | oboe, in unison |
| Astral Reverie | `bgm_world_astral_reverie` | E-flat Lydian, 76 | A B A B, 32 bars | 75.8 s | celesta |

All are 6/8. They replaced the adapted title, starter and atlas arrangements and the
supplied recordings for Home and all ten elemental fields. Cue ids, resource paths, `.meta` files and GUIDs are unchanged;
routing in `MusicContextResolver` is untouched. The supplied wild-battle recording is the
only supplied OST file still in use. The replaced recordings remain in Git history.

Each world keeps the mode and featured woodwind from its brief in
`tools/audio/world-music-briefs.json` where the shared harp sound allows (the brief's meter
and 240-second length do not apply). Frostveil and Umbral are marked sparse: the harp
sparkle and plucked rhythm thin out so the glacial and dark worlds leave more air.

## Sound

Each loop uses Character Creation's palette and mix: orchestral-harp lead, plucked harp,
quiet harp sparkle, soft strings, acoustic bass and a sparse woodwind echo. Starter, Home,
Dawnspire and Astral add a second harp a third below the lead in their warmest section.
Every melody is original, written as scale degrees in
`tools/audio/compose-calm-harp-music.py`, and every bar opens on a chord tone. Returns of the
main theme add passing tones and the woodwind echo; dense sections add a fourth string voice.
Mastering matches Character Creation: constant gain to about -23 LUFS integrated, catalog gain
1, 48 kHz stereo Vorbis q5, with the last notes' reverb wrapped onto the first bar so the join
is seamless.

Measured loudness is -22.95 to -22.97 LUFS for every cue (Character Creation: -22.95) with
true peaks from -7.8 to -10.3 dBTP. The seam figure is the largest sample difference between
the loop's last and first frames divided by the track's own 99.9th-percentile adjacent-sample
jump; every cue is between 0.05 and 0.35, so the join is smoother than ordinary playback.
Spectral centroids are 803 to 969 Hz against 1095 Hz for Character Creation. Full figures,
including each cue's OGG hash, are in `tools/audio/calm-harp-sessions/measurements.json`.
These are electrical measurements; they do not replace listening, and no phone-speaker,
earbud or Android device audition has been done.

## Reproduce

Editable sessions (JSON and Standard MIDI) are in `tools/audio/calm-harp-sessions/`. The
renderer needs Python 3.12 with `numpy`, `soundfile`, `mido==1.3.3` and
`tinysoundfont==0.3.7`, FFmpeg on PATH and the pinned GeneralUser GS bank
(`mrbumpy409/GeneralUser-GS` commit `684543d5e5efaef08d02be50dcda8d552478fa60`, SHA-256
`9575028c7a1f589f5770fccc8cff2734566af40cd26ed836944e9a5152688cfe`, place it at
`AudioProduction/GeneralUser-GS/GeneralUser-GS.sf2` and keep its author's license beside
it). The bank is never shipped in Unity; only the rendered OGGs are.

```powershell
python tools/audio/compose-calm-harp-music.py              # render every cue to AudioProduction/CalmHarp
python tools/audio/compose-calm-harp-music.py --only bgm_home_lanternrest
python tools/audio/compose-calm-harp-music.py --install    # copy OGGs, patch only these 14 catalog entries
```

Rendering is deterministic, so unchanged scores reproduce byte-identical OGGs (pinned by
`CalmHarpMusicTests`). Edit a melody or chord list, render, listen, then install and update
the pinned hashes. Installing leaves `.meta` files alone, so importer settings and GUIDs stay.
