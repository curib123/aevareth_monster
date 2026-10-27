# Original non-skill sound effects

`python tools/audio-sfx-production/compose_sfx.py` reproduces all 33 original
short cues and their catalog. It uses only Python's standard library. Every
instrument, noise layer, note contour, envelope and arrangement is synthesized
from formulas and a deterministic cue seed. No samples, ripped sounds, external
music, models or paid services are used. No third-party audio license is required.

The score/session source is the script's `SCORES` table plus synthesis functions;
the production manifest preserves notes, gestures, duration, peak/RMS and exact
master checksums. The 48 kHz, 24-bit mono WAVs in Resources are the lossless
masters and Unity source assets. Unity PCM import is intentional for these short
clips. Existing UI and skill assets and their metadata are separate and retained.

Each cue starts and ends at zero, has an attack/release ramp, and peaks at or
below -11 dBFS before catalog gain. Peaks/RMS are measurements of the generated
master, not certification of imported player output or the combined game mix.
Headphones, phone speaker, imported Unity playback and device listening remain
required subjective acceptance checks. No audio quality approval is inferred
from synthesis or automated waveform checks.
