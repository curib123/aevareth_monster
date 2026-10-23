# Obsolete-file cleanup audit, 2026-10-23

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
