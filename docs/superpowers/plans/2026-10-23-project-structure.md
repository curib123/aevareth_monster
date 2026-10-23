# Unity project structure implementation plan

**Goal:** Make the existing Unity project easy to navigate and verify without changing production inputs.

**Architecture:** Keep the established runtime/editor/test assemblies and both intentional content roots. Put UI documentation together under `docs/ui`, give the repository and tools clear entry points, and provide a read-only structure audit using Python's standard library.

**Constraints:** Preserve every existing file under `Assets`, `Packages`, and `ProjectSettings` byte for byte, including the incoming Android build-script edit. Keep the canonical monster library, original GUIDs, ten elements, save compatibility, build-scene order, and asset paths. Do not launch Unity, author scenes, or read player saves.

## Tasks

- [x] Record SHA-256 hashes of all production inputs in ignored local evidence.
- [x] Add negative-fixture tests for metadata, assembly boundaries, startup scenes, local package availability, and malformed configuration; observe failure before implementing the audit.
- [x] Implement `tools/project_structure.py` with a read-only CLI and no dependencies.
- [x] Move seven root UI documents to `docs/ui`, retain their names, repair relative links, and update their generator's destination.
- [x] Add root, documentation, and tooling entry points plus the ownership/boundary guide.
- [x] Run the audit, its full tests, existing read-only UI validation, local-link verification, and `git diff --check`.
- [x] Compare every production-input hash against the incoming workspace baseline and inspect the final changes.

## Review focus

Metadata checks include directories and both content roots. Editor and test boundaries must not silently become player assemblies. Enabled scenes must retain order and metadata identities while the legacy Codex stays outside the enabled list. A document rebuild must write into the new location. Historical evidence and the immutable UI migration inventory remain unchanged.

## Execution notes

The user confirmed Unity project structure as the requested scope. This is repository organization and validation tooling; there are no gameplay or asset changes. Existing paths are intentionally retained because builders, generated GUIDs, and migration inventories depend on them. Validation runs on disposable filesystem fixtures, not the active Unity project or player saves.

Final review: the reviewer reproduced a nested-assembly bypass; discovery now rejects unexpected owned asmdef/asmref files, reports actual counts, and checks PlayMode editor dependencies. All 20 tool tests pass. The existing migration fixture had a Windows LF/CRLF hash mismatch, corrected by writing exact fixture bytes; migration rules remain unchanged. Actual legacy audit blockers were traced to pre-existing hydrated-LFS/provenance inventory comparisons and are documented in `docs/project-structure.md`. All 4,204 production-input hashes match the incoming baseline, including 1,278 monster files. No Unity execution, asset migration, save access, staging, commit or push occurred.
