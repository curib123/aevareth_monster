# Music and non-skill audio delivery

## Preferred supplied OST and sound polish, 27 October 2026

This section supersedes the initial soundtrack description below. The preferred
Aevareth_OST_Unity_Game_Ready.zip recordings now fill Home, all ten world slots
and ordinary Battle. All twelve OGG payloads are byte-for-byte identical to the
supplied archive, retaining their melodies, arrangements and 36-45 second loops.
Their source loudness varied by about 4.4 LU; per-cue catalog attenuation matches
the beds to -23 LUFS without another lossy encoding. The existing importer
provides 48 kHz player output from those 44.1 kHz source recordings.

Nineteen remaining menu, special-battle, story and reserve slots use matching
arrangements derived from the supplied MIDI material. The current music library
is 31 cues / 26 loops, 22m42.087s and 22.18 MiB of OGG source. All cue IDs,
Resources keys and existing metadata/GUIDs remain intact. See the exact mapping,
source material, rights disclosures and measurements in
[the production record](ost-integration-production.md) and
[reproduction sources](../tools/ost-integration/README.md).

Different melodies now use an outgoing-then-incoming smooth handoff rather than
playing over one another. The incoming first phrase starts when it can be heard;
rapid superseded requests replace silent armed voices. Identical cues, overlays
and quick reversions preserve playheads. Catalog tempo is quarter-note BPM with
explicit meter and total transition duration; gameplay never waits for a bar.
The prologue remains eight seconds, and Continue still stops its score immediately.

All 33 non-skill effects were shortened and reshaped into restrained paper,
cloth, damped wood and soft inharmonic metal, avoiding musical arpeggios that
clash with the new beds. Navigation active-window levels are about -37 to -35
dBFS at default controls; meaningful feedback is about -32 to -28 dBFS. Travel
steps are much quieter and rate-limited. A bounded six-voice pool shares headroom
and ducks incidental tails under actual results. Existing 17 UI files remain
unchanged; playback uses calibrated .35 ordinary / .32 result gains under the
unchanged user UI preference, with a short repeated-click guard. Successful
legacy results protect both layers, and a rate-limited semantic event never
falls back to a competing raw click. Event-boundary preference refresh also
honors explicit preview hosts and legacy direct-key changes.

Original music/effect alternatives and the entire supplied archive remain in
ignored AudioProduction/ backups. The old tools/audio-production renderer now
exports only to ignored LegacyMusicCandidates, preventing accidental replacement
of the preferred active OST; its older reports are historical.

Current verification: 151/151 focused EditMode and 14/14 native checks passed,
zero failures/skips/inconclusive cases, Unity exit 0. Coverage includes exact12
payload/mapping checks, all31 imports, meter/gain metadata, bounded nonoverlapping
envelopes, rapid requests/reversion/stale loads, pause/focus/master mute, live
Home/atlas/field/settings, feedback priority/volume and existing battle save/
restart and introduction Continue flows. Tests use the isolated validation
identity and saved-scene asset preparation, not player saves or the active main
scene. The initial new assertion used an unsupported NUnit API; after its
correction, a test exposed stale cached SFX gain in explicit preview hosts.
Refreshing at admission fixed that behavior. Both rejected runs are retained.

All 4,125 protected files/metadata, including 1,278 canonical monster files,
original UI/skill audio and existing GUIDs, are unchanged. No scenes, gameplay,
world IDs, packages or save schema changed. Evidence is under
Logs/OSTRefinement/2026-10-27/. These checks establish source integrity and native
functional behavior; they do not certify human musical taste, physical-phone
listening, imported Android loop seams/mix/streaming performance or a new APK.

## Initial audio delivery (historical)

Delivered 27 October 2026 on the existing Unity/uGUI presentation architecture.
The supplied master plan was treated as a proposal; the user's explicit request
authorized implementation. Its old 47.2-second unskippable story was superseded
by the current eight-second stationary prologue with immediate Continue.

## Actual assets

The project contains 31 original sampled-instrument arrangements: 26 looping
beds, one eight-second score and four stingers, totaling 53m42.336s / 45.02 MiB
of stereo OGG source. Each of the ten saved world IDs has a distinct foreground
instrument/arrangement. The existing Grass enum/save value remains Land.
The 33 new non-skill effects are original deterministic sound designs, stored as
48 kHz/24-bit mono WAVs (about 2.8 MB). Existing 17 UI files/keys and all skill
phase sounds/prefab references are preserved.

Music is sequenced chamber music using GeneralUser GS instruments, including
nylon guitar as a lute proxy. It is not a live historical-instrument performance.
[Music production, exact files and rights](audio-music-production.md) documents
actual instruments, original editable MIDI/JSON, pinned renderer and license
caveats. Thirty-one lossless masters and 180 premaster stems remain locally in
ignored AudioProduction/; source sessions, reproducible tooling and measurements
are tracked under tools/audio-production/. New short-effect source, score tables
and provenance are in tools/audio-sfx-production/.

## Runtime and routing

AevarethUiRuntime remains the sole persistent presentation owner. Its old bounded
UI voice is joined by two crossfade music voices and six bounded non-skill SFX
voices. No additional AudioListener, scene, save schema, package or skill system
was introduced. The JSON music catalog stores resource keys; clips load lazily,
stale requests cannot replace the current request, inactive streams are released,
and identical cue requests preserve the voice/playhead. Missing cues stay silent.

The resolver reads cached actual scene/view/session state. It never creates an
AppRoot/WorldSession or writes progress. Character-first startup, actual Title,
Starter, Home, atlas and active saved fields have appropriate beds. Inspecting a
locked realm retains atlas music. Real encounters classify wild, trainer,
guardian, authored legendary, elite/Tower and Unanswered Star in that precedence.
Modal/dialogue/tutorial presentation ducks the underlying bed without restarting
it. An epilogue bed requires the actual accepted Home epilogue presentation.
Committed battle results fade combat music; existing outcome/level-up/reveal
presenters keep their sounds, preventing duplicate musical reward dispatch.

The eight-second score follows actual introduction elapsed/blocked/paused state.
Continue/completion/recovery immediately detaches its voice, including while the
incoming field stream is still loading. Music pauses across focus/background
transitions; short owned cues stop. A listener gain gate also silences legacy
one-shots and unchanged skill voices, preserving their playback timing. Only the
owning singleton captures/restores that listener level; rejected duplicates cannot
unmute it. Legacy direct mute-key writes are detected as well.

The shared Settings view has independent Music, UI and World SFX controls, with
full-row slider hit regions. Existing Muted/UiVolume keys retain their behavior;
new keys are Aevareth.Presentation.MusicVolume (default .35) and
Aevareth.Presentation.WorldSfxVolume (default .8). No second Settings surface was
added. [Current native preview](ui/medieval-audio-2026-10-27/settings.png).

## Semantic feedback and deliberate reserves

Twenty-seven new effect IDs are bound to accepted view/choice/travel, dialogue,
modal/page/tab, settings, purchase/item/rest, puzzle/discovery/quest and narrative
moments. Saved results fire only after the existing command succeeds. Activity
receipt replays do not repeat success cues; zero-quantity resupply does not play a
pickup. Accepted SFX admission suppresses an incidental generic click in either
listener order, without cutting protected original result feedback.

The authored focus, scroll-tick, node-select, coin-gain, realm-glow and floor-clear
cues remain reserves. Continuous scroll/focus spam and duplicate outcome sounds
were not added merely to exercise every file. The Codex, Tower hall, credits and
loading alternatives are also authored reserves: overlays/loading retain the
underlying bed, and no new hall/credits scene was invented. Four musical stingers
remain available in the catalog while existing outcome/unlock ownership remains
active. Optional environmental ambience beds are outside this delivery.
Exact cue IDs, resource keys, source methods and reserve status are recorded in
Logs/MedievalAudio/2026-10-27/event-hook-manifest.json.

## Verification and limits

- 145/145 focused EditMode tests passed, including all 31 imported music streams,
  33 short mono PCM effects, old 17 cue bindings, ten-world/special-encounter
  routing, voice policy, settings independence, original 120-skill phase bindings,
  commerce/onboarding contracts and semantic click suppression.
- Ten distinct native cases have passing results across the runs. Final master
  gate, real Home/settings playback and battle item/save/restart regression rerun:
  3/3 passed, zero skips/inconclusive cases, Unity exit 0. Other executed cases
  cover real atlas/locked inspection/Land entry, modal playhead preservation,
  crossfade/lifecycle/missing clips, unchanged validation saves and immediate intro
  Continue. These are functional Editor tests, not a full PlayMode suite.
- The initial native batch passed 8/9. Its existing battle restart case hit the
  unchanged 180-second test limit while a cold World Map activation took 318.59s.
  The final run performed 5.73s of read-only saved-scene asset preparation before
  tests; that same battle case passed in 35.57s without increasing timeouts or
  changing gameplay. The failed log/XML is retained. No cold-load performance
  certification is inferred from the warm functional result.
- Twenty-one native EditMode renders across seven views at 360x640, 720x1280 and
  1080x2400 passed geometry checks, including full-row volume targets. The initial
  harness failed to select a legacy test's different namespace after capture; only
  its selector was corrected. Product compilation/captures passed independently.
- Encoded-file tests report 31 cues/26 loops with no duration, finite-sample,
  clipping, inserted-silence or boundary failures. The eight-second score reproduces
  exact master and OGG checksums on two fresh renders on this pinned host.
- All 3,115 protected files, including 1,278 canonical monster files, original UI
  and skill audio/prefabs, remain unchanged. Validated new metadata retains its
  GUIDs; no production scene/prefab was rebuilt. The only expected candidate
  ProjectSettings difference is its isolated validation identity.

The production files have objective checks and native playback evidence, not
human artistic approval. Phone/earbud/headphone listening, imported player loop
seams/combined-mix clipping, Android streaming CPU/RAM/interruptions and physical
sound/touch qualification remain unverified. No new APK/release build or main
Editor post-copy compilation is claimed. The existing APK predates this audio.

Exact evidence: Logs/MedievalAudio/2026-10-27/ contains import/capture records,
verified/editmode-audio.xml, native.xml, native-final.xml, original-audio audit,
event-hook manifest, new-metadata receipt, source parity and protected hashes.
