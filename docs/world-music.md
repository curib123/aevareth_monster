# World exploration music

[The composition briefs](../tools/audio/world-music-briefs.json) translate the ten
saved world stories into original medieval fantasy anime RPG exploration music.
They describe production intentions; key, mode, tempo, orchestration, duration,
loop quality and listening comfort have not been verified in replacement audio.

Verdant Reach's field music is now a calm harp loop that shares Character Creation's
sound ([details](calm-harp-music.md)), not the brief below. The other nine worlds each
play their own calm elemental loop in their brief's tonic, mode and meter, with the
brief's featured instruments and an element-specific accompaniment
([details](elemental-world-music.md)). Those loops are 85 to 116 seconds rather than the
briefs' 240, and Emberfall and Zephyr are slightly slower than their briefed tempos.

All briefs target 240-second instrumental pieces. A natural chamber-orchestra
palette connects the worlds, while each has a distinct featured voice and
coherent theme. Development uses related answers, orchestration and expressive
rests. Avoid constant ostinatos, busy percussion, unrelated melodic fragments,
harsh high registers, heavy electronic effects and battle-style crescendos.
Optional ambience remains quiet; separate environmental layers avoid conspicuous
sound events recurring with every musical loop.

| World | Story and emotional direction | Planned mode, meter and pulse | Featured voice |
| --- | --- | --- | --- |
| Verdant Reach | Living roots, small creatures and shared shelter; curiosity becomes reassurance | D Dorian, 4/4, quarter = 72 | Alto recorder, lute and warm viola |
| Tideglass Coast | Submerged memory, safe harbor and sea answering forest | G Mixolydian, 6/8, dotted quarter = 44 | Harp, bowed psaltery and low recorder |
| Emberfall Peaks | Protecting the living coal and warming every refuge | A Aeolian, 3/4, quarter = 84 | Bassoon, cello and restrained natural horn |
| Zephyr Heights | Shared anchors and answered bells; open, unhurried hope | C Lydian, 3/4, quarter = 90 | Alto flute, light harp and viola harmonics |
| Stormforge Reach | Homes, tram and forge reconnect through community repair | E Dorian, 5/4, quarter = 75 | Rounded cello, bass clarinet and muted dulcimer |
| Frostveil Expanse | Glacial distance gives way to a sheltered, open door | F-sharp Aeolian, 4/4, quarter = 60 | Bowed psaltery and soft alto flute |
| Dawnspire Sanctuary | Welcome, shared water and a garden without exclusion | F Lydian, 4/4, quarter = 64 | Warm harp, lyrical strings and lute |
| Umbral Hollow | Erased names restored; compassionate remembrance in welcoming darkness | B Aeolian, 3/2, half = 45 | English horn, bass viol and quiet pipe organ |
| Venomfen Marsh | Evidence replaces blame; measured preparation restores healing balance | G Dorian, 7/8 grouped 3+2+2, quarter = 70 | Warm oboe, plucked viol and low cello |
| Astral Reverie | Imperfect voices answer one another and leave room for another light | E-flat Lydian, 4/4, quarter = 60 | Warm viola, harp, soft celesta and string harmonics |

## Production and verification

The existing `MusicCatalog.json` Resources keys and world cue IDs remain the
source of playback bindings. Preserve those identities, their `.meta` files and
the existing audio owner when integrating reviewed recordings. Use Git history
for previous revisions rather than duplicate archived production copies.

1. Read the common direction together with the selected world record. Compose
   one original score whose phrases support that world's narrative arc.
2. Review the complete recording and repeated joins by listening. Check melodic
   coherence, appropriate instrumentation, contrast, fatigue, dialogue/SFX space
   and harmonic continuity. Technical signal measurements cannot certify these.
3. Measure the actual exported recording and catalog gain. Resolve audible joins,
   silence, clipping or level mismatches before updating the canonical asset.
4. Re-run the offline audit after any audio or gain change. Validate playback,
   transitions, saved cue bindings and looping in Unity separately; Android build
   and device evidence are separate from offline signal analysis.

The read-only audit requires installed `numpy` and `imageio_ffmpeg`; SciPy is not
required. FFmpeg decodes each actual catalog resource at its native sample rate
and channel count into in-memory float PCM. No audio or Unity assets are edited.

```powershell
python -m unittest discover -s tools/audio -p test_audit_world_music.py -v
python tools/audio/audit-world-music.py --output Logs/WorldMusic/current-catalog-audit.json
```

The JSON report records source SHA-256, duration, channels, sample rate, sample
peak, RMS and gain-adjusted RMS, leading/trailing silence at -60 dBFS, first/last
one-second RMS, stereo correlation and the last-to-first sample jump relative
to the interior 99.9th-percentile absolute sample delta. FFmpeg's EBU R128 meter
also reports integrated LUFS, loudness range and true peak. Adjusted levels apply
only the catalog gain clamped to [0,1], excluding user volume, ducking and fades.
A small boundary ratio alone does not prove a musically or audibly seamless loop.
The script refuses report output inside `Assets`.

## Current status

The nine elemental fields now play original loops generated from these briefs
([elemental-world-music.md](elemental-world-music.md)) and Verdant Reach plays its calm harp
loop. Their measurements and limits are in those documents; they have not been auditioned.
The paragraphs below describe the earlier supplied recordings that those loops replaced.

The ten briefs are production input. The requested generation attempt did not
start, so no replacement score was produced and the existing recordings remain
active. No listening-quality, planned-key/tempo or professional-composition pass
is claimed.

The earlier ten catalog recordings decoded successfully and have ten distinct
SHA-256 hashes. They are stereo at 44,100 Hz, lasting approximately 36.226 to
45.000 seconds. Their measured gain-adjusted integrated levels range from
-23.08 to -22.81 LUFS. These are measurements of the existing recordings, not the
240-second composition targets. Four known-signal/decoder checks pass. The
ignored JSON report contains per-recording measurements and must be refreshed
when sources or catalog gains change.

The unchanged recordings also passed 26 focused native EditMode audio checks:
19 routing, three import, two Editor-first audio and two supplied-OST cases in
`Logs/WorldArtUpgrade/final-campaign-presentation.xml`. These verify existing
bindings and imports, not new compositions. Offline measurement and these
scoped checks do not certify a player build, Android device performance,
listening quality or long-session comfort.
