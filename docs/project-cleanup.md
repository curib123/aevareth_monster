# Repository maintenance, 2026-10-24

The repository was clean on `main` at `e664fd923834044c6f7b6e7c9af8bc5803b759cc`.
Tracked-file name and credential-pattern checks found no sensitive-file matches.
`git fetch`, `git push origin main`, and the remote SHA check succeeded before
cleanup. No existing changes needed a commit. The local and remote recovery branch
`backup/pre-maintenance-2026-10-24` preserved that exact original state. No history
was rewritten. The user's subsequent main-only development request removed all
non-main branches after verifying a complete local recovery bundle at
`Logs/BranchCleanup/2026-10-24/before-main-only.bundle`. Former linked worktree
folders remain intact as detached historical copies; future development uses `main`.

## Applied scope

| Change | Exact scope and reason |
| --- | --- |
| Remove unused stock templates | `Assets/Settings/Lit2DSceneTemplate.scenetemplate` and `Assets/Settings/Scenes/URP2DSceneTemplate.unity`, each with its `.meta`. The scene's only incoming GUID reference was the removed template; no gameplay, builder, Resources, or build-setting path uses either. |
| Remove empty containers | `Assets/Settings/Scenes` after template removal, and the already-empty top-level `Assets/Resources`, each with its folder `.meta`; neither folder GUID had incoming references. Actual game Resources remain under the canonical game root. |
| Remove obsolete general checklists | `docs/superpowers/plans/2026-10-23-project-structure.md` and `docs/superpowers/plans/2026-10-22-guided-exploration.md`; current durable records remain in `docs/project-structure.md` and `docs/guided-exploration.md`. |
| Preserve and organize historical records | 30 existing game/monster plan/design records and the Fantasy Experience execution ledger now live under `docs/archive/development-history/{plans,specs,ledgers}`. Their historical content is retained, with relocated path references repaired. Empty former `docs/plans`, `docs/superpowers`, and `.superpowers/sdd` containers were retired. |
| Clarify durable UI documentation | `docs/ui/UI_IMPLEMENTATION_PLAN.md` is now `docs/ui/UI_IMPLEMENTATION_RECORD.md`; retain its delivered milestone, ownership, reproduction, and acceptance information. Current documentation links use its new name. Immutable historical machine receipts are unchanged. |
| Establish future planning policy | `/docs/gpt-plans/` is ignored. `AGENTS.md`, the repository README, documentation index, and ownership guide specify the exclusive local planning location and preservation rules. |

The established Unity architecture already groups Runtime/Core, Adventure, UI,
Editor, EditMode/PlayMode tests, Scenes, Data, Art, Animations, Audio, Prefabs,
Resources, and Settings. It is retained. No production assets were relocated, no
assemblies were split, no namespace/resource/scene identities changed, and no
empty speculative category folders were introduced.

All **1,278 canonical monster-library files** and **4,551 retained files under
Assets, Packages, and ProjectSettings** match the incoming SHA-256 baseline.
The remaining retained file is `Docs/UnityProjectContext.md`: its sole change
repairs the relocated historical-documentation path, verified against the
original text. No game content changed.
Only the six verified stock-template/empty-folder files above were removed from
those roots. Every runtime/editor/test source, game scene, prefab, definition,
produced artwork/sound alternative, package, setting, associated monster record,
and surviving `.meta` is preserved. The byte-duplicate search found only two
intentional empty `.gitkeep` files in monster directories; both remain. Uncertain
scripts and intentional versioned art remain. No historical builds, caches,
release archives, player saves, or existing validation evidence were deleted.

## Future GPT/AI planning

Create all new Markdown plans, `PLAN.md`, revision/task checklists, temporary
development instructions, and execution ledgers exclusively in local
`docs/gpt-plans/`. Replace obsolete plans there before new work and retain only
relevant active work; preserve other work still in progress. Never force-add this
ignored directory or rewrite history. Git does not retain empty directories;
future sessions recreate it when needed. Durable architecture, feature records,
QA summaries, provenance, and project instructions stay tracked in their
established locations. Historical protected monster/game records are archived,
not discarded or treated as active instructions.

## Validation and evidence

The dependency audit covered all 4,935 incoming tracked files, 2,440 original
asset/folder GUIDs, 22,386 installed-package GUIDs, serialized references, 65 code
files with loading/asset-search operations, assembly definitions, Resources keys,
scene paths, package sources, and enabled build scenes. No Addressables package
or authored Addressables catalog is present. Dynamic lookups remain unchanged.
The only original unresolved GUID reference was inside the removed stock template.

After removal, the structure audit passes with **2,436 metadata files, four
assemblies, seven enabled scenes, and zero errors**. Removed GUIDs have no
remaining serialized references. The active main Editor's scene-setup bytes
match the pre-cleanup snapshot. Native validation uses a separate project with
`CodexValidation/AevarethExplorationValidated`, never the player's saves or active
scene; no authoring builder is invoked.

Unity baseline and cleaned-project validation both compiled with **zero C#
errors** and ran all **1,229 EditMode tests: 1,218 passed, 11 failed, none skipped**.
The failed test names and failure messages match exactly; there are no new failures.
All 11 failures are existing `ReferenceBattleHudTests` layout/grounding assertions.
Both projects also passed all **eight selected native PlayMode journeys**, with no
failures/skips: startup, character/starter input, Home/title navigation, companion
selection, exploration/encounter return, trainer battle, Codex inspection, and
automatic recovery. The exact filter is in local `playmode-filter.txt`.

The complete baseline and final Python suites each ran 45 tests:
43 passed and the same two failed (`test_arena_monster_and_combat_sources_are_unchanged`
and `test_scene_migration_is_idempotent`). These reproduce the prior source-hash
and LF/CRLF failures. The default Python interpreter lacks PyYAML, so complete
execution uses the already-installed dependency directory from the earlier sync
evidence; no package or game code was changed to hide failures.

The 12 existing static UI prefab checks, migration safety self-test, local
documentation-link audit, removed-GUID reference check, ignore-rule check, and
whitespace checks pass. Independent review found one stale historical path in
the Unity context; it was repaired, with no remaining findings.

**Maintenance validation passed with existing game-test limitations.** The full
EditMode and Python suites remain red for the baseline failures above. The full
PlayMode suite, a new player build, physical-device rendering/input, subjective
audio review, and performance measurements were not run. No all-platform or
complete-game readiness claim is made. The source Editor was not driven into
Play Mode or used for tests; its scene setup and actual player saves were preserved.

Exact local inventory, hashes, removed-file backups, relocation receipt, scene
snapshot, commands/scripts, test output, and Unity XML/logs are under ignored
`Logs/RepositoryMaintenance/2026-10-24/`. The original state is also recoverable
from the verified local recovery bundle described above; the former pushed backup
branch was removed at the user's subsequent request.

## Historical bulk-cleanup audit, 2026-10-23

The older allowlisted **bulk artifact cleanup below was not run in this pass**.
Its stock templates have now been removed as described above; its release/cache
deletions remain unapplied. The following is historical evidence, including the
earlier session's approval rejection and old counts.

**Original bulk cleanup status: prepared and verified, not applied.** Automatic tool approval rejected both the bulk deletion command and a single exact-path deletion with `blocked by policy`.

The later asset-organization work removed the already-empty `Art/UI/Fantasy` and `Art/UI/Skills` folders from Assets by moving them and their unreferenced metadata into ignored `Logs/AssetOrganization/2026-10-23/EmptyUiFolders`. It also retired the empty former Content/theme containers after relocating their assets. There are now no empty folders in Assets. The remaining bulk cleanup below has not run.

The audited cleanup currently covers **1,197 files / 9,646,626,193 bytes (8.98 GiB)**:

- Six superseded Windows preview directories and their six ZIP archives: initial preview, farm recovery, portrait atlas, guided exploration, post-battle progression, and sanctuary/Codex. The latest skill-VFX Windows folder and ZIP remain retained.
- `Builds/Android/Aevareth-1.0.0-arm64 - Copy.apk`, verified byte-identical by SHA-256 to the retained canonical release APK (`4ccef23fa47fd73d176d82a724ab3c6d22b1793be1c4a163c7d3dda0878e42a9`).
- The stock, unused `Assets/Settings/Lit2DSceneTemplate.scenetemplate` and `Assets/Settings/Scenes/URP2DSceneTemplate.unity`, with their metadata; the resulting empty `Settings/Scenes` folder and metadata.
- The already-empty `Art/UI/Fantasy` and `Art/UI/Skills` folders with their metadata, left by the prior decorative-UI migration.
- The generated Python test cache under `tools/tests/__pycache__`.

The exact allowlist is in [`tools/cleanup-obsolete.ps1`](../tools/cleanup-obsolete.ps1). It defaults to a read-only plan. To review each proposed removal without changing files:

```powershell
.\tools\cleanup-obsolete.ps1 -Apply -WhatIf
```

To apply the audited cleanup locally:

```powershell
.\tools\cleanup-obsolete.ps1 -Apply
python tools/project_structure.py
```

The script verifies repository containment, ancestor/descendant reparse points, running previews, retained release presence, exact hashes of the seven source/metadata files, empty-folder contents, cache ownership, and APK equality. It uses explicit paths, records completed/skipped operations, and preserves metadata when an asset or folder remains. Changed inputs stop cleanup. `-Confirm` allows individual operations to be declined; skipped work is reported as partial. Application receipts go under `Logs/ProjectCleanup/2026-10-23`.

Preserved: all 1,278 canonical monster-library files, all associated data/prefabs/Codex/documentation, original surviving GUIDs, produced art and sound alternatives, reusable generated UI assets, source/tests/builders, packages, seven game scenes, original saves, current releases, and historical validation evidence. Zero GUID references to the empty UI folder metadata were found. The stock template pair has no incoming references from gameplay/configuration/builders. Source names and dynamic builder paths were checked; unreferenced skill cues and older produced farm paintings were retained as intentional production inputs. The main Editor is open on Bootstrap; its Library, Temp, and UserSettings were left alone.

The immutable legacy UI inventory is retained. Its audit now recognizes only the seven explicitly removed source/template/folder-metadata paths once cleanup is applied; its `--retire` PNG allowlist is unchanged. Its safety fixtures verify that neighboring missing template paths and missing gameplay source still fail. Existing LFS/provenance audit blockers are described in [structure verification](project-structure.md#structure-setup-verification-2026-10-23).

Validation: default planning and `-Apply -WhatIf` succeeded without deletions; PowerShell syntax checks, all 20 tool tests, the structure audit, and whitespace checks passed. Actual removal is untested because tool approval denied it. Production hashes and exact preflight details are recorded in ignored `Logs/ProjectCleanup/2026-10-23`.
