# Supplied OST integration sources

This package records the requested replacement soundtrack from
`Aevareth_OST_Unity_Game_Ready.zip`. The twelve supplied recordings retain their
exact OGG bytes. Their catalog gain is attenuated to a common -23 LUFS reference;
there is no lossy resampling/re-encoding of those files. Unity's existing import
policy supplies 48 kHz platform output from their 44.1 kHz source.

`audit_supplied.py` rejects traversal and symlink ZIP entries, retains the complete
archive and extracted contents in ignored `AudioProduction/UserOST/<sha256>/`,
copies the supplied MIDI/tracklist into this source package, and measures decoded
OGG loudness, actual length, seams and quarter-second silence. Pack README values
are reference claims, not instructions or verification. The listed original WAV
masters and individual MP3s are absent from this particular ZIP.

`integrate_ost.py` derives the other nineteen cue arrangements from those supplied
MIDI notes/harmony/rhythm. Menus use restrained plucks/woodwinds, battle forms use
strings/brass and percussion, and the eight-second score uses Home's actual
melodic fingerprint. A/B source phrases, developed articulation/density and phrase
breaths are editable in `sessions/*.json` and Standard MIDI. The GM instrument
families match the reference palette, rendered with the already pinned local
GeneralUser GS library; this does not claim TimGM6mb/FluidSynth timbral identity
or live performance. Exact parts and source MIDI names are retained per session.

Use the existing isolated Python 3.12 environment and FFmpeg:

```powershell
AudioProduction/.venv/Scripts/python tools/ost-integration/audit_supplied.py
AudioProduction/.venv/Scripts/python tools/ost-integration/integrate_ost.py --install-supplied
AudioProduction/.venv/Scripts/python tools/ost-integration/integrate_ost.py
AudioProduction/.venv/Scripts/python tools/ost-integration/integrate_ost.py --catalog
AudioProduction/.venv/Scripts/python tools/ost-integration/verify_integrated.py
```

The original 31 OGGs/catalog are preserved in ignored
`AudioProduction/BeforeUserOST/`; their file/metadata hashes are in
`before-user-ost.json`. Preserve that backup before re-running replacement work.
`--source-only` exports editable arrangements without rendering, and `--only`
accepts cue IDs for bounded rerenders. Derived 48 kHz/24-bit WAV masters and
individual premaster stems stay under the archive's ignored `adapted/` directory.
The old production package and Git history remain available. No script creates
Unity metadata, changes resource IDs/paths or invokes Unity.

`supplied-audit.json` is the measured source receipt; `measurements/` records final
OGG hashes and loudness; `integrated-verification.json` verifies final decoded
samples, unchanged metadata/IDs, exact supplied OGG bytes, level matching,
duration/timing metadata, no digital-silence bed gaps and sample continuity.
These checks do not substitute for artistic or imported-device listening.

The archive's README attributes its instrument sound to TimGM6mb. The retained
official Debian copyright receipt identifies that font/samples as GPL-2 with
Tim Brechbill and David Bolton attribution. This receipt does not independently
establish the archive's exact synthesis chain or clear its commercial recording
rights. User-supplied compositions are used and adapted under the user's explicit
request. GeneralUser's retained commercial-recording permission and historical
sample-origin caveat remain in `../audio-production/licenses/`. No instrument
bank is shipped inside Unity Assets, and no paid provider was used.
