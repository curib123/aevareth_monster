# Aevareth original music sources

The active soundtrack is now maintained by [the supplied OST workflow](../ost-integration/README.md).
This earlier renderer exports to ignored `AudioProduction/LegacyMusicCandidates/`
and cannot overwrite the preferred recordings or active catalog. Its retained
measurements describe the earlier delivery, not the current soundtrack.


`sessions/` contains the original editable compositions in both Standard MIDI and
JSON. `compose_music.py` defines the modal phrases, harmony, orchestration,
microtiming, chamber reflections, mastering and Vorbis exports. No existing song,
MIDI demonstration, prerecorded melody or musical loop was used as source.
The five-note Lantern idea uses scale degrees 1, 2, 3, 5, 4 as requested.

The arrangements use sampled General MIDI instruments: wooden flute/recorder,
harp, nylon guitar as a lute proxy, viola/cello/strings, reed, dulcimer, occasional
organ/wordless choir, and restrained wood-block percussion. These are
sequenced chamber-score candidates, not live historical-instrument performances.
GeneralUser's advanced modulator behavior is not fully reproduced by
TinySoundFont; this is the exact renderer used for these exports, not a claim of
equivalence to FluidSynth or physical instruments.

Reproduce from the repository root with Python 3.12 and FFmpeg on PATH:

```powershell
python -m venv AudioProduction/.venv
AudioProduction/.venv/Scripts/python -m pip install -r tools/audio-production/requirements.txt
AudioProduction/.venv/Scripts/python tools/audio-production/fetch_instruments.py
AudioProduction/.venv/Scripts/python tools/audio-production/compose_music.py
```

`--source-only` exports all sessions and catalog without rendering.
`--only cue_id ...` renders selected cues. `--skip-existing` resumes a render.
`--session-json path/to/session.json` renders edited JSON notes directly and
refreshes its MIDI export without regenerating the slate/catalog. MIDI can also
be edited/performed in an ordinary DAW. Preserve edits before regenerating the
full slate, which intentionally exports the script's authored arrangements.
The scripts never invoke Unity or alter gameplay, saves, scenes, old audio or
metadata. They write only their own source/catalog/measurement/output files.

48 kHz/24-bit masters and individual premaster stems are retained locally in the
ignored `AudioProduction/masters` and `AudioProduction/stems` directories, outside
Unity Assets. The instrument bank and isolated dependencies are also ignored.
Versioned MIDI, JSON, renderer, license receipts, compressed playback assets and
measurements make the retained master/stem set reproducible without tracking
gigabytes of PCM. Keep the local production directory for direct source handoff.

Loops have exact whole-bar sample counts. Release tails fold into the beginning;
chamber reflections use circular delays. Constant mastering gain preserves the
loop relationship; no whole-song fade or limiter changes the loop endpoints.
Non-loop scores/stingers have their own ending fades. Integrated loudness and
true peak are measured from encoded OGG with FFmpeg; the mastering target is
-23 LUFS for beds, -20 for short narrative/music events, with -3 dBTP maximum.
Loop sample continuity is measured separately from musical seam perception.
All exported loops still need human and imported-player listening.
Run `verify_music.py` for the decoded-file/format/seam/loudness checks and
`verify_renderer.py` for the bounded two-render score hash comparison.

GeneralUser GS 2.0.3 was fetched from its author's official GitHub repository at
`684543d5e5efaef08d02be50dcda8d552478fa60`. The author's license expressly permits
commercial music recordings, but also discloses uncertainty about the historical
origins of some contained samples. Preserve that disclosure; do not describe
this library as independently cleared sample by sample. This production uses
rendered recordings only; the SoundFont is not shipped in Unity Assets.
See the complete license in `licenses/GeneralUser-GS-LICENSE.txt` and the author's
[GeneralUser page](https://www.schristiancollins.com/generaluser.php).

TinySoundFont and its Python wrapper are MIT licensed; retained license and
notices are in `licenses/`. The wrapper's notice also lists demonstration assets
that are bundled with that package; none of its demonstration MIDI or SoundFonts
is used in the Aevareth compositions. NumPy/SoundFile/Mido are local production
dependencies; FFmpeg is an external local encoding tool. No provider generation,
subscription, paid sound library, recording fee or external music service was used.

Reserved soundtrack-only credits and tower-hall cues do not authorize new game
states. The short story score is `score_first_journey_8s`, matching the current
eight-second maximum intro with immediate Continue. This supersedes the old
47.2-second brief only for that already changed presentation.
