# Original music production, 2026-10-27

This is the historical first soundtrack delivery. The active supplied-OST replacement
and matching arrangements are documented in [the current production record](ost-integration-production.md).
Original source sessions, measurements and local masters remain preserved.

The soundtrack candidate contains **31 actual OGG recordings**: 26 looping beds,
the current **eight-second** first-journey score and four event stingers. Total
duration is **53 minutes 42.336 seconds**, occupying **47,209,417 bytes
(45.02 MiB)** before Unity platform import. This is a measured source-file size,
not an APK-size or phone-performance claim. Credits and tower-hall cues remain
soundtrack-only reservations unless an existing presentation explicitly uses them.
No new game state is implied by their presence.

The compositions were authored for Aevareth as original scale-degree melodies,
modal harmony, independent A/B sentences, developed returns, bass movement and
broken-chord accompaniment. Melodic breaths leave room for text. The requested
five-note Lantern Motif appears in related forms across the slate. These are
sampled-instrument sequences with modest chamber reflections, **not live
performances** or an independently recorded historical-instrument orchestra.
No song, demonstration MIDI, prerecorded musical loop, other game's melody or
paid generative audio was used as source. External audio-provider spend was zero.

| Realm cue | Foreground sample | Tonal center / mode | Length |
|---|---|---|---:|
| Verdant Reach | Flute | D Dorian | 123.077 s |
| Tideglass Coast | Oboe | D Mixolydian | 133.333 s |
| Emberfall Peaks | English horn | E minor | 122.553 s |
| Zephyr Heights | Recorder | G Lydian | 117.073 s |
| Stormforge Reach | Dulcimer | B Dorian | 120.000 s |
| Frostveil Expanse | Vibraphone | F minor | 123.871 s |
| Dawnspire Sanctuary | Wordless concert choir | C Lydian | 129.730 s |
| Umbral Hollow | Cello | A minor | 116.364 s |
| Venomfen Marsh | Pan flute | C Dorian | 133.333 s |
| Astral Reverie | Music box | E Lydian | 137.143 s |

Harp, nylon guitar as a lute proxy, strings, bass and restrained wood percussion
support the foreground parts. The exact General MIDI preset names and numbers
are preserved in the instrument provenance receipt; the part called
`frame_drum` in the session uses a soft wood-block sample. These substitutions
are explicit production choices, not claims of live lute/frame-drum recordings.

The author of **GeneralUser GS 2.0.3**, S. Christian Collins, permits private and
commercial musical recordings. His license also discloses historical uncertainty
about the origin of some contained samples. That disclosure is retained in full;
this delivery does not assert independent sample-by-sample clearance. The pinned
official bank is used locally to render recordings and is absent from Unity
Assets. See the [author's page](https://www.schristiancollins.com/generaluser.php),
[official repository](https://github.com/mrbumpy409/GeneralUser-GS) and
[retained license](../tools/audio-production/licenses/GeneralUser-GS-LICENSE.txt).
TinySoundFont and its Python wrapper use MIT licenses, with retained notices.
TinySoundFont does not reproduce every advanced GeneralUser modulator behavior;
these exports document the actual renderer rather than promising another engine's
sound or live-instrument fidelity.

All **31 editable JSON sessions and 31 Standard MIDI files**, the renderer,
dependency versions, pinned-bank downloader and license receipts are retained in
[tools/audio-production](../tools/audio-production/README.md). JSON can be edited
and rendered directly with `--session-json`; MIDI can be edited in a DAW.
The ignored local `AudioProduction/` directory retains **31 lossless stereo
48 kHz/24-bit WAV masters and 180 separate premaster WAV stems** totaling
**6,804,677,276 bytes**. The sources and deterministic renderer reproduce these
large files without committing gigabytes of PCM. Keep the local masters/stems for
direct production handoff. Exact loop sample endpoints, bar counts, tempo,
tonic/mode and track gains are in each JSON session.

Fresh [file/acoustic verification](../tools/audio-production/music-verification.json)
reports **31 assets, 26 loops and zero failures**. Checks decode the final OGG
files and verify exact expected duration at 48 kHz, stereo format, finite samples,
no clipping, no inserted digital-silence windows, sample-boundary continuity,
retained source/stem files and 24-bit master formats. All ten realm foreground
presets differ. Loop boundary jumps are at most **0.157 times** their own normal
99.9th-percentile adjacent-sample jumps. This measures electrical continuity,
not whether a listener finds a musical transition convincing.

FFmpeg measured the encoded files against -23 LUFS for beds and -20 LUFS for
short music events, each within 0.35 LU. The highest measured true peak is
**-6.23 dBTP**, below the -3 dBTP ceiling. Constant mastering gain preserves
loop endpoints and avoids a whole-song fade or limiter pumping. Release tails
fold into the start and chamber reflections wrap circularly. OGG container
serials use FFmpeg's bitexact mode; container normalization was verified to leave
every decoded sample unchanged. A separate
[eight-second reproducibility fixture](../tools/audio-production/renderer-verification.json)
rendered twice and produced identical master and OGG SHA256 hashes on this host.
Cross-platform/version bit identity is not certified.

Playback files are under
`Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Audio/Music/`; stable IDs and
Resources keys are in `Resources/Aevareth/Audio/MusicCatalog.json`. The story cue
is `score_first_journey_8s`, replacing the obsolete 47.2-second proposal for the
already refreshed intro with immediate Continue.

Human artistic acceptance and listening on headphones, earbuds and phone speaker
remain pending. Source checks do not certify imported Unity/player loop seams,
Android streaming CPU/memory, clipping while mixed with live game audio or
physical-device interruption behavior. Native/runtime receipts belong with the
audio integration evidence. This production task did not invoke Unity or alter
old UI/skill audio, original GUIDs, monster content, gameplay, saves or scenes.
