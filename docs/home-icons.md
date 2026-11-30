# Home icon artwork

The Home actions use the same painted teal, deep navy and antique-gold style as `home-draw.png`. Eight transparent PNGs were generated with the built-in image tool; exact prompts, source dimensions and asset hashes are recorded in `docs/home-icon-art.json`.

## Artwork and bindings

| Home action | Canonical asset |
| --- | --- |
| Home | `Art/UI/Generated/Icons/Navigation/nav_art_home.png` |
| Adventure | `Art/UI/Generated/Icons/Navigation/nav_art_adventure.png` |
| Codex | `Art/UI/Generated/Icons/Navigation/nav_art_codex.png` |
| Inventory | `Art/UI/Generated/Icons/Navigation/header_inventory.png` |
| Shop | `Art/UI/Generated/Icons/Navigation/header_shop.png` |
| Settings | `Art/UI/Generated/Icons/Navigation/nav_art_settings.png` |
| Sleep / Wake | `Art/UI/Generated/Icons/Navigation/nav_art_sleep.png` |
| Rewards | `Art/UI/Commerce/Items/home-rewards.png` |

Paths are relative to `Assets/_Aevareth_Monster_Realm`.

The seven existing navigation PNGs replace their canonical artwork in place. Their metadata, GUIDs, sprite identifiers, pivots and Android importer settings are byte-identical to the base revision. Existing Home, Atlas, Codex, Commerce and course navigation references therefore use the new art after import. The shared Inventory icon also updates the existing Battle Items action. No action handlers, hit areas, layouts, monster art, profile portraits or saved game data change.

Coin, Crystal and the reference Draw artwork are unchanged. Home's profile displays the selected character portrait; Journal is a text panel rather than an additional icon.

The existing navigation importers use Sprite Single, max Android size 256, ASTC 5x5, compression quality 70, disabled mipmaps, disabled read access and no crunch. Legacy nested slice records remain untouched; their root single-sprite outline and physics-shape records are empty. The new Rewards icon uses the same Android policy.

Only these generated icons have exact-path Git attribute exceptions so their PNG data is self-contained in Git. Other artwork retains its existing LFS policy.

## Assign the dedicated Rewards icon

The old Home Rewards launcher reuses the Coin sprite. Its replacement has a new GUID so currency artwork remains unchanged. The existing rewards creator now selects the dedicated chest when authoring a new launcher.

For the existing Home scene, run the narrow explicit assignment below in the actual project checkout. It changes only the current `Rewards Icon` Image's sprite reference. It does not rebuild the launcher, move controls, change reward values or modify wallet/reward currency sprites. Re-running returns without saving when the intended sprite is already assigned.

Close the interactive Editor, keep the checkout clean, and use a fresh scoped test token:

```powershell
$env:AEVARETH_TEST_SESSION = 'home-icon-art-' + [guid]::NewGuid().ToString('N')
$unityEditor = 'C:\Program Files\Unity\Hub\Editor\6000.5.6f1-x86_64\Editor\Unity.exe'
$projectPath = (Get-Location).Path
& $unityEditor -batchmode -nographics -quit -projectPath $projectPath -executeMethod Aevareth.Editor.HomeIconOnlyControlsAuthoring.ApplyRewardsArtwork -logFile Logs/HomeRewardsArtwork.log
```

Use the Editor version in `ProjectSettings/ProjectVersion.txt` if it differs. Inspect the log and commit the resulting Home scene property change after native verification. The seven in-place icon replacements need ordinary asset import, not this assignment step.

## Verification

Source checks cover exact preservation of the seven existing metadata files and the reference Draw asset, valid PNG/alpha data, unique Rewards metadata, Android import policy, C# syntax and scoped diffs. The production PNGs were visually inspected for shared palette, painted shading, clear silhouettes and transparent margins.

Run the existing native fixtures `NavigationArtworkTests`, `CommerceHeaderTests`, `WayfarerNavigationArtworkTests` and `HomeQuickActionStackTests`. The new Rewards binding assertion in `NavigationArtworkTests` deliberately requires the saved dedicated sprite and confirms reward currency still uses the Coin sprite.

Capture Home at phone and tall-phone resolutions, inspect pressed/disabled states, and check the shared navigation and Battle Items usage. Confirm the Rewards badge remains legible and Sleep/Wake behavior is unchanged.

No Unity Editor is available in this implementation environment. The saved Rewards assignment, native tests, Unity import/render verification and Android device checks have not run here. Existing repository-wide UI-icon and cinematic preflight baseline mismatches are documented in `docs/home-draw-ui.md`; those validation rules and unrelated artwork are unchanged.

## Shared Home, Codex and Atlas header, 2026-11-30

Codex and Adventure Atlas show Shop and Settings beside the wallets, matching Home.
Their header inventory shortcuts and the Codex library's back icon are inactive in
the saved scenes. Home's separate inventory action and the shared monster details'
back control remain available. Header layout and navigation skip the hidden bag;
leaving Codex search returns focus to a visible library control.

`CelestialChromeBuilder.AuthorHomeStyleHeaders` is the narrow explicit batch
authoring entry. It requires a closed, clean Editor and `AEVARETH_TEST_SESSION`,
preserves the existing objects and references, and updates only the Home and World
Map scenes. No artwork or gameplay/save formats change.

Native Unity 6000.5.6f1 authoring is byte-identical on a second invocation. Twelve
camera previews cover Home, both Codex copies and Atlas at 540 × 960, 540 × 1200 and
660 × 880; all three Home frames are pixel-identical to the preceding captures.
Saved object IDs and serialized references are unchanged. These are native Editor
camera previews; Android device verification has not run for this header update.

All 15 focused EditMode checks pass across the shared header, commerce bindings,
Home action stack and current Home navigation fixtures. Five focused PlayMode
checks pass for Home Shop/Inventory access, Atlas Shop access, Codex directional
focus, filters/Escape and the World Map Codex returning to Atlas. Logs report no
compile errors or unexpected exceptions.
