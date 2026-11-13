# Skill SFX

The selected design is option 1: crisp anime. All twelve production skills use their
existing five cast cues (charge, release, impact, block, recovery). Grove Focus,
Root Aegis and Thornbind also retain their existing hit/expiry cues: 66 WAVs total.

## Sound and ownership

`tools/audio/<skill>.py` owns each skill's arrangement and named animation frames.
`tools/audio/anime_sfx/crisp.py` supplies short material attacks, bodies and tails:

| Skills | Material character |
| --- | --- |
| Leaf Dart / Seed Lance | Leaf flicks and fine twig hits / denser seed-pod punctures |
| Grove Focus / Root Aegis / Thornbind | Soft canopy taps / interlocking bark clacks / sharp vine snaps |
| Pressure Needle | Narrow rushing water and a fuller wet pressure slap |
| Lightning Dash / Lightning Strike | Fast sparse arcs / heavier electrical crack and thunder body |
| Skyfang Blitz | Wind rushes, pressure kicks and brief burst accents |
| Moonclaw Rend / Nightraven Volley | Close fibre rips and a final slam / fluttering wings and short pecks |
| Orbitfall Breaker | Focused pressure knocks and weightier smash accents |

Charge beds use broad, low-resonance air. Impacts have a clear transient with a
short midrange body; blocks are filtered and lighter. Recovery and status expiry
are brief material gestures. The score omits the previous sustained FM whines,
musical pads, creature imitations and long shifted reverb tails.

The existing `SkillScore` / `Cue` toolkit remains the timing and mastering owner:
saved-prefab phase markers, sprite-track frames, the normal 65 ms impact hold,
pre-hit dips, dynamic de-harshing and a -3.2 dBFS sample-peak ceiling. Support
casts have no hold. Post-contact combo accents remain baked for normal play;
critical hits shift those accents 35 ms early, and reduced motion shifts them
65 ms late, because the existing runtime hold differs.

The existing player owns its three voices, authored pitch of 1, phase gains,
music ducking, mute and cancellation. This revision changes audio data and offline
tools, with no gameplay, animation, mixer or prefab changes. All clip GUIDs and
import settings are retained: 48 kHz mono 16-bit PCM, Decompress On Load, no
preload. No runtime synthesis, recordings or packages were added.

## Rendering and checking

1. Edit a canonical arrangement or its shared material palette.
2. Run `python tools/audio/render-skill-sfx.py` (or `python tools/audio/<skill>.py` for one
   skill). It overwrites the existing GUID-resolved WAVs and merges the rendered skills into
   `Tests/Fixtures/skill-sfx-sync.json`; entries for skills that were not rendered stay untouched.
3. Run `python -m unittest tools.audio.test_anime_sfx` for DSP, catalog coverage,
   deterministic rendering, charge tone prominence, impact body and tail decay.
4. In separate closed batch Editors with a fresh `AEVARETH_TEST_SESSION`, run
   EditMode `AnimeSkillSfxTests`, `SkillSoundPolishTests`, `NativeSkillAudioTests`,
   `LightningDashAudioTests`, `BattleSoundMixTests`, then PlayMode
   `SkillSfxPlaybackTests`.

The fixture contains 129 verified transients. EditMode checks the imported samples,
saved clip bindings, beat timing, phase windows, endpoints, headroom and uniqueness.
PlayMode casts all twelve skills and checks phase starts, block selection, music
ducking, quiet cast-end handoffs, interruption and clean recasting. Its isolated
audio scene owns an AudioListener.

These are signal and integration checks. Perceived quality on headphones and
Android speakers, device performance and Android build behavior require a
listening/device test; automated checks do not establish those results.

## Optional combo impact

A skill whose confirmed result can differ may author a sixth cue, `_comboImpactCue` on its
presentation prefab (`BattleSkillPresentation.ConfigureComboImpactCue`). At the contact marker
the player plays it in place of the normal impact when the battle result reports a combo
(`ImpactResult.Combo`, from `BattleState.LastPlayerCombo` or `LastEnemyCombo`) and the hit was
not blocked; a blocked hit always uses the block cue. It uses the existing impact voice, mixer
level, contact trigger, hold and window, so no AudioSource is added and a cancelled cast silences
it like any other cue. Older skills have no combo cue and keep their normal impact. The score
tool treats `combo-impact` as an optional phase with the impact's clock and loudness target, and
requires it to carry the impact's contact beat. Venom Rupture is the first user: its combo cue is
the normal impact plus one short pressure pop just after the puncture, mastered about 1 LU above
the normal impact so a confirmed Poison finisher is never the quieter hit.
