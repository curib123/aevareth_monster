# Supplied OST integration, 2026-10-27

The preferred soundtrack now uses the user's twelve recordings from
`Aevareth_OST_Unity_Game_Ready.zip` for Home, all ten elemental fields and ordinary
wild battles. **Every supplied OGG is byte-identical to the archive.** Their
melodies, performances, sound choices and loop lengths are preserved. Catalog
attenuation matches their perceived level to the rest of the soundtrack without
another lossy encode. Nineteen matching MIDI-derived arrangements fill the other
existing cue slots, including the active menus, special battles, accepted
epilogue and eight-second introduction. Reserved cues do not create new scenes or
replace the existing result/unlock sound owners.

The final source library contains **31 cues / 26 loops**, totaling
**22 minutes 42.087 seconds** and **23,256,047 OGG bytes (22.18 MiB)** before Unity
platform import. Existing Resources filenames, cue IDs and **all 31 OGG metadata
files/GUIDs** are preserved. This supersedes the earlier soundtrack selection;
the earlier compositions, production source and verification remain preserved
historical material, not measurements of these replacements.

The original 31 OGGs and catalog were backed up before replacement in ignored
`AudioProduction/BeforeUserOST/`. Their SHA256 hashes and metadata hashes are in
[the preservation receipt](../tools/ost-integration/before-user-ost.json).
The supplied ZIP has SHA256
`277f194b158eff938d5022942a11da295a97e355e40b75c1c1ba1a3ffad1e2ae`;
the complete ZIP, sampler and every extracted file remain in the corresponding
ignored `AudioProduction/UserOST/<sha256>/` directory. Extraction rejected unsafe
paths/symlinks and was confined to that directory. Supplied README/tracklist text
was treated as source reference. This ZIP has twelve OGGs, twelve MIDI files,
README, tracklist and sampler; the WAV masters/individual MP3 files mentioned in
its README are **absent**, so no supplied lossless-master claim is made.

The [decoded source audit](../tools/ost-integration/supplied-audit.json) measured
44.1 kHz stereo loops of **36.226–45.000 seconds**, with original integrated
loudness from **-20.42 to -16.05 LUFS**. Battle's original true peak is -3.02 dBTP.
No inserted quarter-second digital-silence windows or whole-track ending fades
were detected. Actual decoded boundary sample jumps are nonzero, contrary to the
tracklist's zero-seam values, but are only **1.6–8.9%** of each track's own normal
99.9th-percentile adjacent-sample jumps. There was no measured defect requiring
replacement of the supplied arrangements or periodic MIDI reconstruction.

Each supplied recording therefore remains untouched and receives a per-cue gain
of approximately **0.449–0.743**, bringing its reference bed to -23 LUFS before the
user's Music Volume control. The existing Unity importer resamples platform
output to 48 kHz; the supplied source files retain their original 44.1 kHz.
The catalog records actual decoded duration, quarter-note BPM and meter. A 6/8
cue has `beatsPerBar: 6`, `beatUnit: 8`; its bar lasts three quarter-note beats.
Menu/world transitions specify 1.35 seconds, battle transitions 0.65 seconds and
the short score/events 0.30 seconds total. The intro uses 0.12 seconds out plus
0.18 seconds in; immediate Continue still stops its score without extending the
presentation. Runtime interprets transition metadata as total outgoing-plus-incoming
time and clamps it to 0.30–2.00 seconds. A pre-existing bed hands off through the
runtime's outgoing-then-incoming policy rather than an obligatory bar wait.
Runtime transition behavior and imported
playback are verified separately from this production record.

| Existing cue placement | Supplied MIDI used for the matching arrangement |
|---|---|
| Title | Home, welcoming woodwind/plucked arrangement |
| Character Creation | Water, intimate harp-led arrangement |
| Starter Selection | Nature, tender woodwind/harp arrangement |
| Atlas | Air, moving woodwind/strings arrangement |
| Trainer battle | Battle, tactical strings and lighter plucks |
| Guardian battle | Fire, horn/strings emphasis |
| Legendary battle | Psychic, mallet/choral colors |
| Tower battle | Battle, faster pulse and horn accents |
| Unanswered Star | Battle, restrained opening into choir/strings/percussion |
| Accepted Home epilogue | Home, choral return |
| Eight-second introduction | Home's actual melodic fingerprint and a short resolution |
| Codex/loading/credits | Lighter Home-derived arrangements |
| Reserved tower hall | Quiet Battle-derived plucked arrangement |
| Four reserved event stingers | Battle, Light and Dark fragments |

The longer new forms retain distinct supplied A/B phrases, developed
articulation/density, phrase breaths and returns. Active new looping beds last
approximately **51–85 seconds**; the short loading/reserved beds are smaller.
They use the supplied note/harmony/rhythmic language rather than the earlier
slow chamber melodies. These are adaptations of user-supplied MIDI, not an
assertion that nineteen unrelated compositions were written from scratch.
The corresponding **19 editable JSON sessions and 19 Standard MIDI files** are
retained alongside the twelve original MIDI files in
[tools/ost-integration](../tools/ost-integration/README.md). Derived
**48 kHz/24-bit WAV masters and 134 premaster stems** remain locally under the
archive's ignored `adapted/` directory, totaling **2,148,578,268 bytes**.

The matching arrangements use the already pinned GeneralUser GS bank and
TinySoundFont renderer, with GM families matching the supplied palette. This
does not claim exact TimGM6mb/FluidSynth timbre or live performances. GeneralUser's
commercial-recording permission and historical sample-origin caveat remain in
the [retained license](../tools/audio-production/licenses/GeneralUser-GS-LICENSE.txt).
The supplied README attributes its recordings to TimGM6mb; the
[official Debian copyright receipt](https://metadata.ftp-master.debian.org/changelogs/main/t/timgm6mb-soundfont/timgm6mb-soundfont_1.3-5_copyright)
identifies that bank/samples as GPL-2, with Tim Brechbill and David Bolton
attribution. A copy is retained with the supplied source metadata. This evidence
does not independently establish the archive's exact synthesis chain or clear
its commercial recording rights. The user's supplied compositions are used and
adapted under their explicit request. No paid provider or instrument purchase was
used, and no SoundFont bank is shipped inside Unity Assets.

Fresh [final verification](../tools/ost-integration/integrated-verification.json)
reports **zero failures**: twelve exact supplied OGG payloads, all 31 original
metadata hashes, unchanged IDs/Resources keys, actual durations, stereo source
formats, finite unclipped samples, no digital-silence bed gaps, retained editable
source/masters/stems and consistent catalog-adjusted levels. Looping beds are
within 0.35 LU of -23 LUFS; short music events target -21 LUFS. The highest
catalog-adjusted true peak is **-8.33 dBTP**. The largest loop boundary jump is
0.235 times its normal 99.9th-percentile adjacent-sample jump. This is electrical
continuity evidence, not a claim of human-perceived seam transparency.

Human artistic/listening acceptance, phone-speaker/earbud quality and physical
Android streaming/interruption behavior remain unclaimed. Native runtime and
imported-player receipts belong to the integration evidence. This production
work did not invoke Unity, commit, change metadata, edit old UI/skill audio,
modify monster assets/data or touch gameplay/saves/scenes.
