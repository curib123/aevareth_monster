# Original non-skill sound effects

`python tools/audio-sfx-production/compose_sfx.py` reproduces all 33 original
short cues and their catalog. It uses only Python's standard library. Every
material gesture, noise layer, resonant mode and envelope is synthesized
from formulas and a deterministic cue seed. No samples, ripped sounds, external
music, models or paid services are used. No third-party audio license is required.

The score/session source is the script's `SCORES` table plus synthesis functions;
the production manifest preserves resonances, gestures, duration, peak/RMS and exact
master checksums. The 48 kHz, 24-bit mono WAVs in Resources are the lossless
masters and Unity source assets. Unity PCM import is intentional for these short
clips. Existing UI and skill assets and their metadata are separate and retained.

Each cue starts and ends at zero, has an attack/release ramp, and peaks at or
below -15.3 dBFS before catalog gain. Routine controls last 80–220 ms and use
paper, cloth and damped wood; positive results use short, dry inharmonic metal.
The previous major/minor arpeggios and sustained synthetic pads were removed to
avoid conflicting with the supplied twelve-world OST. No supplied recording or
melody is used as source material for these effects. The original 33 alternatives
are preserved locally in ignored `AudioProduction/BeforeUserOST/Sfx/`.

Catalog gains vary between .40 and .60; travel steps additionally have a .75 s
cooldown. The player shares headroom across concurrent voices, briefly lowers
incidental tails under accepted results and exposes `ProtectExternalResult` for
an already-started legacy result cue. Routine navigation does not duck music.

`audit_mix.py <user-OST.zip>` reads the supplied OGG/MIDI entries in memory and
records source measurements in `mix-audit.json`; it uses the existing local
audio-production analysis environment (numpy, soundfile and mido). `test_sfx.py`
uses only the standard library. Peaks/RMS are measurements of the generated
master, not certification of imported player output or the combined game mix.
Headphones, phone speaker, imported Unity playback and device listening remain
required subjective acceptance checks. No audio quality approval is inferred
from synthesis or automated waveform checks.
