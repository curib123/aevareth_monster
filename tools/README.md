# Repository tooling

Run the commands below from the repository root. Tool source stays outside `Assets` so Unity does not import reports, Python dependencies, or build orchestration.

## Project structure

Python 3.10 or newer is sufficient; no third-party packages or Unity installation are required.

```powershell
python tools/project_structure.py
python tools/project_structure.py --json
python -m unittest discover -s tools/tests -v
```

The read-only audit checks required folders, asset and directory metadata, GUID uniqueness, the four existing assembly contracts, local package paths, and the seven enabled scenes with their metadata identities. It returns exit code 1 for validation errors. Use `--root 'C:/path/to/copy'` to inspect a separate project. Tests create disposable filesystem fixtures; they do not run Unity or use player saves.

## UI production

See the [UI tool README](ui-art/README.md) for dependencies, source ownership, deterministic exports, manifests, and generation commands. [UI documentation](../docs/README.md#ui-system) lives under `docs/ui`; `build_ui_manifest.py` writes its index there.

```powershell
python tools/ui-art/migrate_legacy_ui.py --self-test
python tools/ui-art/migrate_legacy_ui.py --summary
python tools/ui-art/build_ui_prefabs.py --validate-only
```

These are static checks. Generation, migration `--apply`/`--retire`, and scene-surface authoring are separate explicit operations; read their ownership and preservation contracts before using them. Keep the immutable migration inventory and historical receipts intact.

The legacy migration audit currently reports pre-existing LFS/provenance inventory mismatches. See [the structure setup verification record](../docs/project-structure.md#structure-setup-verification-2026-10-23) for the exact scope. This does not affect the new structure audit or change the migration's refusal rules.

## Android packaging

`build-android.ps1` invokes the existing explicit editor build entry point in a closed isolated validation copy. It requires the configured validation identity, uses the retained signing identity outside the repository, and restores that copy's project settings after Unity exits. Use fresh output/evidence paths. Follow [Android release reproduction](../docs/android-release.md#reproduce) for the full command and toolchain.

Other Unity builders and native tests are documented in the [project context](../Assets/_Aevareth_Monster_Realm/Docs/UnityProjectContext.md) and [feature records](../docs/README.md). Keep local artifacts in `Builds` and evidence/backups in `Logs`; both are ignored by Git.

## Audited obsolete-file cleanup

`cleanup-obsolete.ps1` has an explicit, guarded list of obsolete previews, one identical APK copy, an unused stock scene template, empty retired-UI folders, and the Python test cache. It defaults to a read-only plan. Review [the cleanup audit](../docs/project-cleanup.md) for preservation rules, verification, and the current unapplied status.

```powershell
.\tools\cleanup-obsolete.ps1
.\tools\cleanup-obsolete.ps1 -Apply -WhatIf
```

The `-Apply` switch performs deletion when run locally. Tool approval blocked deletion in this session; no cleanup was applied automatically.
