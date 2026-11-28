# Home Draw presentation

Draw uses the existing five-mode catalog, `WorldSession.TryDraw` and commerce receipts. The presentation moves its entry from the Shop to an icon in the upper-left Home content area. Draw Ticket sales remain in the Shop. The existing right-side Inventory/Rewards/Sleep stack stays in place.

## Apply the authored layout

The runtime accepts both the existing saved Shop layout and the new Home modal. The explicit migration is the activation step; there is no import, startup or Play Mode migration. Run it once in the actual project checkout, with the interactive Unity Editor closed and a fresh `AEVARETH_TEST_SESSION` token. The source-only implementation session could not execute this step or rewrite saved scenes/prefabs.

```powershell
$env:AEVARETH_TEST_SESSION = 'home-draw-author-' + [guid]::NewGuid().ToString('N')
$unityEditor = 'C:\Program Files\Unity\Hub\Editor\6000.5.6f1-x86_64\Editor\Unity.exe'
$projectPath = (Get-Location).Path
& $unityEditor -batchmode -nographics -quit -projectPath $projectPath -executeMethod Aevareth.Editor.CommerceShellBuilder.AuthorHomeDrawModal -logFile Logs/HomeDrawAuthoring.log
```

Use the installed Editor version recorded by `ProjectSettings/ProjectVersion.txt` if it differs. Inspect the log before continuing. The tool updates the existing Commerce prefab through Unity, binds both scene instances, removes the Shop Draw entry, and adds the Home icon and modal backdrop. Re-running preserves an already authored card and its Inspector tuning. Commit the resulting prefab/scene changes after the native checks pass.

## Interaction

- Home Draw opens one modal and blocks Home input. Closing restores focus to the Draw icon.
- Five mode icons retain Item, Monster, Mixed, Daily Spin and Weekly Special. Short labels identify the selected mode.
- Each reward preview shows its quantity and its chance; the Odds details keep names and each companion's share. Draw is the
  card's one ink commit action. The reveal plays anticipation, reveal and follow-through with elemental motes and layered
  cues (see [commerce presentation](commerce-ui-design-system.md)); Continue is ready as soon as the reward appears.
- Ticket/Crystal selection has a visible marker, exact price and owned balance. An insufficient selected payment never silently switches currency.
- Reward previews bind item/monster/currency assets and quantities from `DrawOdds.Preview` and `EligibleMonsters`. An item overflow preview includes the item and Coin compensation. The details state shows category probabilities and each eligible monster's share.
- Selection, details, reveal and result use one Victory-style card. Details Back returns to selection. Android Back leaves details, skips an unfinished reveal, dismisses a shown result, then closes selection on the next action.
- `TryDraw` commits payment, reward and receipt before animation. Skip/Continue only change presentation. Continue remains manual and returns to choices. The top close control dismisses the modal; an already committed reward remains owned.
- Weekly Special requires five daily gift claims in the protected week. Daily Spin does not increment that requirement. Existing gift/chest claims remain separate.

## Preservation

Catalog weights, prices, RNG sequence, receipt formats, existing monster eligibility, acquisition/initialization, item overflow and progression remain authoritative in the existing gameplay owners. Current exploration configuration is not changed. No pity, bulk pulls, paid-money purchase or new monster category is added.

The generated Home icon and provenance are in `Art/UI/Commerce/Items/home-draw.png` and `docs/home-draw-art.json`. Its importer caps Android at 256 with alpha and ASTC 5x5. Only this PNG is stored directly in Git through a file-specific `.gitattributes` exception; existing artwork keeps its LFS policy.

## Required native verification

Run focused EditMode classes `WayfarerDrawTests`, `CommerceShellTests`, `HomeDrawPresentationTests`, `HomeQuickActionStackTests` and the existing Wayfarer economy saved-data checks. `HomeDrawPresentationTests` deliberately rejects an unapplied migration. Use a fresh test-session token, closed interactive Editor and the commands in `docs/claude-unity-setup.md`.

Run PlayMode `AdventureFlowTests.SavedDrawHubQuotesFiveModesAndCommitsBeforeShowingTheReward`. Check all five draws, both paid methods, double confirmation, details, manual Continue, Back/close and Home focus. Use controlled saves to verify insufficient funds, an exhausted companion pool and item-plus-Coin overflow. Check failed saves and relaunch after a committed draw without recharging or regranting.

Capture Home, selection, details and result at 360x640, 1080x1920 and 1080x2400, plus a notched safe area. Verify controls and text do not overlap, Continue is reachable and the Home icon clears header/monster artwork. Check reduced motion/flash, pause/resume and Android Back. Profile the existing reveal on Android before making performance claims.

## Evidence status

This change was prepared with source inspection, C# syntax parsing, serialized-field contract checks, diff checks and PNG/import-metadata inspection. These are not Unity compilation, executed EditMode/PlayMode tests, rendered UI verification or Android device evidence. Saved-layout migration and those native checks remain required before merge.

The generated Draw icon passes the existing Android icon validator's `verify` function with max size 256, ASTC 5x5, compression quality 70 and crunch disabled. The repository-wide UI preflight still has a baseline mismatch: it expects 24 Commerce item icons, while the base revision already contains 31 (32 with Draw). Seven existing icon importers also use quality 50 against the checker’s quality-70 policy. The existing checker and those assets are unchanged here.

The cinematic preflight also fails on the exact base revision with its outdated finished-skill list; the [baseline CI log](https://github.com/curib123/aevareth_monster/actions/runs/44867814754/job/136735341089) reports the same failure as this branch. Sprite reference audit and monster atlas preflight passed on the implementation commit. These checks inspect assets and metadata, not native gameplay or rendered UI.
