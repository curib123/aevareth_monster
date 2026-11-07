# Small UI icon compression on Android

## Targeted changes (197 icons)

| Small UI asset group | Count | Android max size | Android format |
| --- | ---: | ---: | --- |
| Skill rune circles | 120 | 256 | ASTC 6×6 |
| Navigation and header icons | 20 | 256 | ASTC 5×5 |
| State indicators | 13 | 128 | ASTC 6×6 |
| Stat indicators | 5 | 256 | ASTC 6×6 |
| Item icons | 4 | 256 | ASTC 5×5 |
| Monster-category badges | 4 | 256 | ASTC 5×5 |
| Shop item/prism icons | 16 | 256 | ASTC 5×5 |
| Element symbols | 10 | 256 | ASTC 5×5 |
| Selected battle action/effectiveness icons | 5 | 128–256 | ASTC 5×5/6×6 |
| **Total** | **197** | | |

Changes are **Android importer overrides only**. Source PNG bytes, asset GUIDs,
sprite IDs/slicing, sprite borders, screen layouts, prefab/scene references,
quality levels on non-Android platforms, resources, and game logic are unchanged.
The original Unity importer already had mipmaps disabled and Read/Write off for
the selected assets; those settings remain unchanged.

For Android the optimized images are capped at 128 or 256 pixels **if the
source is larger**. This does not enlarge smaller source images. ASTC textures
use 16-byte blocks: 5×5 at about 5.12 bits per pixel; 6×6 at about 3.56
bits per pixel. The trade-off is reduced fine detail at some scales. The
importer's compression quality value 70 affects encoder effort/quality, not
the ASTC block size.

## Verify locally before merge

1. Open the PR branch in Unity 6000.5.6f1 and allow the existing assets to
   reimport. Do not delete/recreate any assets or change serialized GUIDs.
2. In Game view, inspect the skill grid, inventory/shop, elemental symbols,
   navigation headers and battle indicators at representative Android portrait
   screen sizes. Look for blurry lettering, color banding and damaged alpha
   edges; revert a particular icon to 512/ASTC 5×5 if it truly renders large.
3. Run EditMode and PlayMode tests, and make a non-development ARM64 Android APK
   with the existing project build entry point.
4. Compare the actual signed/debug APK bytes to a baseline built using the
   **same** options and Unity version. The benefit depends on how many icons
   Unity includes, actual source dimensions, atlas packing and ZIP compression.
   No APK size reduction has been measured by this GitHub-only change.
5. Continue testing the VFX/audio and battle/atlas screens. Keep other PRs
   (e.g. the separate monster-atlas compression PR) independent until measured.

The GitHub Actions preflight validates exactly 197 serialized import settings,
PNG paths, GUID uniqueness and sprite metadata. It **does not** run Unity,
pack textures, build an APK or establish visual fidelity. Screens, portraits,
monster stage art, large UI panels and exploration backgrounds were excluded.
