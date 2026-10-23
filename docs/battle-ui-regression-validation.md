# Battle HUD continuation — capture focus and visual acceptance

Branch: `codex/aevareth-battle-navigation-regressions`. Based on main `5151ea7` (Android 1.0.1 Home hub).

## Scope

- Keep the existing battle art, painted grounds, four equipped skill cards, capture/retreat actions, and user saves unchanged.
- Make Capture accessible by controller/keyboard when either of the lower skill cards becomes exhausted.
- Return selection to Capture after an unsuccessful capture instead of jumping to the first available skill.
- Do not automatically merge this branch or rebuild scenes on import.

## Automated verification in Unity 6000.5.6f1

1. Open a separate checkout or disposable validation project. Import, allow compilation to finish, and check the Console for C# errors and missing script references.
2. Run EditMode `Aevareth.Tests.EditMode.InlineBattleLayoutTests`, `PortraitResponsiveLayoutTests`, and `MonsterGroundingTests` in Test Runner.
3. Run the PlayMode battle, input/navigation, cinematic, feedback and skill-use tests.
4. Execute the full EditMode/PlayMode suites with the existing project tooling before merging.
5. Rebuild Android ARM64 IL2CPP and check APK signing, manifest, loading, and runtime logs. Use `docs/android-release.md` for the project's build workflow.

## Interactive acceptance matrix

Test with keyboard and controller, and independently with touch:

- On Grass/Land, Water, Fire, Air, Electric, Ice, Light, Dark, Poison and Psychic battle backgrounds, verify the silhouettes, attack lunges, recoil, elemental VFX, hit feedback and shadows never clip into the status panels, controls or screen edges.
- Test safe-area portrait configurations corresponding to 320×568, 390×844, 412×915, 768×1024, 1080×1920 and 1080×2400. Check the enemy and player HP headers remain legible and do not overlap fighters.
- Exhaust the third skill; from the first skill press Down. Focus must land on Capture (or Retreat when Capture is disabled for trainer encounters). From Retreat, press Left to visit Capture when available.
- Trigger a failed capture; focus must remain on Capture after its animation and turn resolution. A successful capture opens the result view, not the battle controls.
- Confirm that touch selection works regardless of controller focus and that action controls remain disabled during cinematic resolution.
- Validate save/reload, experience, evolution, capture limits and all 120 distinct rune references are unchanged.

## Validation status

The connected GitHub repository can be inspected and updated, but this execution environment has no local Unity Editor, C# compiler or Android build/device runtime. **The code has not been compiled or device-tested here.** The above tests and acceptance checks remain required before merge or release.
