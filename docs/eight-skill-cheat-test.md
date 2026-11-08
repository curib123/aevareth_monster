# Eight authored skill cheat test (Unity Editor only)

The project has **eight** author-polished skill presentations across two elements:
`grass-leaf-dart`, `grass-vine-lash`, `grass-grove-focus`,
`grass-root-aegis`, `grass-thornbind`, `grass-verdant-surge`,
`grass-seed-lance`, and `water-pressure-needle`.

The combat limit remains **four equipped skills per monster**. The cheat
uses real authored skill progressions rather than allowing a monster to equip
unknown skills:

| Companion | Four skill slots |
| --- | --- |
| Leafkit (Nature) | Leaf Dart; Vine Lash; Grove Focus; Root Aegis |
| Barkskip (Nature) | Thornbind; Verdant Surge; Seed Lance; Leaf Dart (repeat) |
| Aquafin (Water) | Pressure Needle; Bubble Shot; Purifying Tide; Leeching Current |

All three start at **level 100**, with full skill uses, and the temporary test
save contains **100,000 coins**. All seven Nature skills are covered by two
different companions, with a repeated Leaf Dart filling Barkskip's fourth
slot; Pressure Needle is on the Water companion.

## Quick, non-playable card/layout inspection

1. Pull `main` and open the project in Unity.
2. Go to **Tools > Aevareth > Testing > Monster Size Cheat Preview**.
3. In **Eight Completed Skill Showcase**, select one of the three preset
   battle buttons. The game view shows the battle HUD with that companion's
   actual four skill definitions. This is a *scene preview*, not a playable
   fight; it does not cast VFX or consume skills. The fixture is disposable
   and stored in `Temp/AevarethCheatSizing`.
4. Choose **Close cheat preview and restore scenes** when finished.

## Playable cheat save, isolated from normal progress (Windows)

1. Close Unity Editor **and Unity Hub**.
2. In PowerShell, set an opt-in user environment variable:

   ```powershell
   [Environment]::SetEnvironmentVariable("AEVARETH_TEST_SESSION", "skill_showcase", "User")
   ```

3. Restart Unity Hub and the project, then run **Tools > Aevareth > Testing >
   Install Eight Skill Cheat Data (Test Session Only)**.
4. Open the normal game and press Play. Your isolated starter is Leafkit.
   The equipped party includes Leafkit, Barkskip, and Aquafin. Start an
   encounter and switch between them to test their **real equipped skills**
   and battle visuals.
5. Skill authoring assets are validated before installation. If a presentation
   is missing its authored sequence, the installation stops and reports the
   missing skill IDs rather than advertising the move as complete.

The installer only writes into `Temp/AevarethTests/skill_showcase/` using
`JourneySavePaths`. It backs up any previous files there before replacement;
it never overwrites the production player's save or profile.

When finished, close the Editor and Hub, remove the user environment variable
and restart your normal session:

```powershell
[Environment]::SetEnvironmentVariable("AEVARETH_TEST_SESSION", $null, "User")
```

**Important:** These are editor-only cheat/test data helpers, not release APK
cheats. Native Unity compilation, actual authored VFX playback, and Android
performance still need verification inside Unity.
