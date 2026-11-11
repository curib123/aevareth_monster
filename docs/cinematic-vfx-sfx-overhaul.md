# Prism, sleep and skill audio polish, 2026-11-11

## What changed
- **Audio** (all original, procedural: `tools/audio/prism-summon-sleep.py`, `tools/audio/lightning-dash.py`; mono 16-bit 48 kHz, peak at or below -3 dBFS, RMS about -17 to -24 dBFS):
  26 new world cues in `NonSkillSfxCatalog.json` (41 to 67), played through the existing six-voice `NonSkillSfxPlayer`.
  Prism: throw, open, absorb, close, land, three rising shakes, success, failure and ten element release layers (`PrismCues`).
  Summon: materialize and complete. Sleep: start, recovery pulse, fully recovered, wake. Before this, the five `ui_prism_*` cues had no clip
  and the summon had no audio. Lightning Dash now has its own five-phase cues instead of the generic `Grass-*` clips
  (`Tools/Aevareth/Skills/Author Lightning Dash Original Audio`).
- **Capture** (`BattleScreen.AnimateCapture`): sounds fire at the phase boundaries (throw 0, open 0.55 s, absorb 0.83 s, close 1.53 s, land and two decaying
  bounces at 1.78 s, a shake per beat, result at the reveal). The fall now accelerates, and the shakes share the suspense time left after the landing (total length unchanged).
  The success cue plays at the reveal; the result panel plays it only if the animation did not. Outcome, probabilities and item use are untouched.
- **Summon** (`BattlePrismDeployment`): throw, open plus the element layer, materialize and complete from the real phase boundaries (reduced motion: materialize and complete only).
- **Energy motes** (`PrismMotes`, authored into the Battle scene with `Tools/Aevareth/Battle/Author Prism Motes`): a thrown-Prism trail, an opening burst, absorption into the Prism,
  a success glow or a failed-capture release stream, and convergence for the summon. 64-particle budget, skipped for reduced motion, halved for reduced flash.
- **Sleep and recovery** (`SleepPresentation`, used by `MonsterRestCard` and the Home hero): falling asleep and waking ease over 0.55 s, the front and back artwork swap at the midpoint
  inside a fade, the Zzz and glow follow the blend, recovery pulses are rate-limited (6 s), full recovery has its own glow and chime, and waking plays its own cue.
  A view meeting a monster for the first time snaps with no sound. HP, the sleeping flag and recovery timing are still read from `WorldSession`.

## Verification (Unity 6000.5.6f1, batch Editor)
- New and updated EditMode tests pass: `PrismAndSleepAudioTests`, `SleepPresentationTests`, `LightningDashAudioTests`, `PrismMotesTests`, `NonSkillSfxTests`.
- Full EditMode run: 2,697 tests, 228 failed; the pre-task branch fails 227. The one new failure (a pinned catalog count) is fixed in `GameAudioImportTests`. Compare lists by name.
- Existing PlayMode tests pass with the changes: Prism deployment, interrupted, failed and successful capture, and the Home sleep toggle (updated to wait for the eased transition).
  `HomeRestCardsPreserveInjuriesAndSelectionAcrossReload` and `FailedAutomaticRecoveryKeepsInjuryVisibleAndCanBeRetried` fail identically before this work.
- The capture test now asserts that motes are emitted and stay within budget.

## Not verified
- The audio is signal-validated (levels, length, uniqueness, tension and element variety); nobody has listened to it, on a phone speaker or otherwise.
- The motes emit, but they are not clearly visible in the batch camera captures, so their look is unconfirmed. The Prism icon itself is also absent from those captures, as it was before this work.
- Android performance and a device run were not tested for this change.
- The remaining skills (Leaf Dart, Grove Focus, Root Aegis, Thornbind, Seed Lance, Pressure Needle) keep their existing cues, which are quieter than the newer skills' (about 7 dB lower impact RMS).
