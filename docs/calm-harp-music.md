# Calm harp music

Five screens share the harp-led sound of Character Creation (`bgm_character_oath`):

| Screen | Cue | Key and tempo | Form | Length |
| --- | --- | --- | --- | --- |
| Onboarding title | `bgm_title_lanterns_at_dawn` | D major, 6/8, quarter = 100 | A B A B, 32 bars | 57.6 s |
| Starter Selection | `bgm_starter_first_bond` | A major, 6/8, quarter = 104 | A B A B, 32 bars | 55.4 s |
| World Map atlas | `bgm_atlas_ten_seals` | C Mixolydian, 6/8, quarter = 108 | A B A C A, 40 bars | 66.7 s |
| Home | `bgm_home_lanternrest` | F major, 6/8, quarter = 92 | A B A C A, 40 bars | 78.3 s |
| Verdant Reach field | `bgm_world_verdant_reach` | E Dorian, 6/8, quarter = 104 | A B A C A, 40 bars | 69.2 s |

They replace the earlier adapted title, starter and atlas arrangements and the two
supplied recordings for Home and Verdant Reach. Cue ids, resource paths, `.meta` files
and GUIDs are unchanged; routing in `MusicContextResolver` is untouched. The Home
epilogue, Codex, battle and every stinger keep their own music. The other nine fields
have their own elemental loops ([elemental-world-music.md](elemental-world-music.md)).
The replaced recordings remain in Git history (the commit before this change).

## Sound

Each loop uses Character Creation's palette and mix: orchestral-harp lead, plucked harp,
quiet harp sparkle, soft strings, acoustic bass and a sparse woodwind echo (flute for
Title and Atlas, ocarina for Starter and Home, pan flute for Verdant Reach). Starter
and Home add a second harp a third below the lead in their warmest section. Every
melody is original, written as scale degrees in `tools/audio/compose-calm-harp-music.py`
and starts each bar on a chord tone. Returns of the main theme add passing tones and the
woodwind echo; dense sections add a fourth string voice. Mastering matches Character
Creation: constant gain to about -23 LUFS integrated, catalog gain 1, 48 kHz stereo
Vorbis q5, with the last notes' reverb wrapped onto the first bar so the join is seamless.

| Cue | LUFS | True peak | Seam jump / normal jump | Spectral centroid |
| --- | --- | --- | --- | --- |
| `bgm_title_lanterns_at_dawn` | -22.97 | -10.1 dBTP | 0.21 | 969 Hz |
| `bgm_starter_first_bond` | -22.95 | -9.0 dBTP | 0.35 | 839 Hz |
| `bgm_atlas_ten_seals` | -22.97 | -9.5 dBTP | 0.20 | 892 Hz |
| `bgm_home_lanternrest` | -22.96 | -9.5 dBTP | 0.05 | 854 Hz |
| `bgm_world_verdant_reach` | -22.97 | -10.0 dBTP | 0.11 | 938 Hz |
| `bgm_character_oath` (reference) | -22.95 | -11.0 dBTP | 0.08 | 1095 Hz |

The seam column is the largest sample difference between the loop's last and first
frames divided by the track's own 99.9th-percentile adjacent-sample jump (below 1 means
the join is smoother than ordinary playback). Full figures are in
`tools/audio/calm-harp-sessions/measurements.json`. These are electrical measurements;
they do not replace listening, and no phone-speaker, earbud or Android device audition
has been done.

## Reproduce

Editable sessions (JSON and Standard MIDI) are in `tools/audio/calm-harp-sessions/`. The
renderer needs Python 3.12 with `numpy`, `soundfile`, `mido==1.3.3` and
`tinysoundfont==0.3.7`, FFmpeg on PATH and the pinned GeneralUser GS bank
(`mrbumpy409/GeneralUser-GS` commit `684543d5e5efaef08d02be50dcda8d552478fa60`, SHA-256
`9575028c7a1f589f5770fccc8cff2734566af40cd26ed836944e9a5152688cfe`, place it at
`AudioProduction/GeneralUser-GS/GeneralUser-GS.sf2` and keep its author's license beside
it). The bank is never shipped in Unity; only the rendered OGGs are.

```powershell
python tools/audio/compose-calm-harp-music.py              # render to AudioProduction/CalmHarp
python tools/audio/compose-calm-harp-music.py --install    # copy OGGs, patch only these five catalog entries
```

Rendering is deterministic, so unchanged scores reproduce byte-identical OGGs (pinned by
`CalmHarpMusicTests`). Edit a melody or chord list, render, listen, then install and update
the pinned hashes. Installing leaves `.meta` files alone, so importer settings and GUIDs stay.
