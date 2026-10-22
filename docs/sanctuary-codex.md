# Lanternroot sanctuary and Monster Codex

Home now uses a new warm, lantern-lit sanctuary painting, shared teal/brass and
parchment styling, a compact quest/party header, quieter resident field tags,
prominent free recovery and a clear navigation dock. MY FARM recenters the native
two-axis view. Three paddocks, assignment/withdrawal, free global HP/move recovery,
Companions/training, adventurer editing, Explore and Title keep their existing
services and saved state. Portrait framing is retained on tall, tablet and wide hosts.
The original V4 painting is retained; [V5 art provenance](art/lanternroot-sanctuary-v5.md)
records the new sibling asset.

MONSTER CODEX opens a dedicated full-screen Home view. It includes all **50 families
and 225 produced forms**, a discovery progress bar, search, ten elemental filters,
discovered/owned/unknown filters and a paged grid reusing nine cards. Starter and
captured species count as owned/discovered; native seen records reveal wild entries.
Unknown species keep solid silhouettes and concealed names. Search cannot leak
undiscovered names or IDs.

Discovered detail pages show real front/back sprites, actual stage thresholds,
untrained reference stats, passives, elemental relationships, real habitat maps
and native skill reference information. Owned companions also show their actual
known skill assignment. Stage 5 says Essence only for a produced fifth form.
Stage previews never evolve, train, discover or award a creature; they are clearly
labeled reference level/stat views. No save schema or progression authority changed.

Mouse, touch, keyboard and controller remain supported. Back from details restores
the same page/card; Back to Farm restores exact farm pan/focus. Filter Cancel closes
only its popup, search Escape ends editing before parent navigation, and external
disable/reopen releases Home safely. Long notes advance one visible page with overlap, then return to the top.
Background farm controls are paused during
modals and restored with their prior interactability. Shared reduced motion disables
the journal fade and portrait breathing. Existing farm ambience remains bounded.

Performance changes are specific: the journal reuses nine cards, bakes sprite alpha
bounds during authoring, caches bounds lookup and changes text/layout on interactions.
An existing legacy HomeLayout path forced a canvas update on every unchanged farm
frame; its regression reproduced four forced updates in four calls and now observes
zero. Normal resize-aware layout remains in SanctuaryScreen. No FPS, memory or
frame-time benchmark is claimed.

Validation in isolated Unity 6000.5.6f1: **868/868 EditMode**, **16/16 focused Editor
UI/farm**, and **116/116 standalone Windows gameplay tests**, zero failures/skips
in final runs. Coverage includes all families/forms, discovery privacy, query/filter
combinations, paging/card reuse, native popup selection/Cancel, end-edit ordering,
directional focus containment, exact pan restoration, external disable/reopen,
save immutability and existing assignment/recovery/withdrawal/failed-write flows. The complete
Windows run also caught a same-frame Companions-close input handoff; a dedicated
regression reproduces it and farm input now restores synchronously.
Independent review found two P2 input issues; both were reproduced before correction
and verified afterward. Fifteen authored captures cover Home and Codex across four
host sizes, plus details, Essence, skills and empty state. Native captures exercise
the actual screen. An initial Editor batch screenshot run was stopped because
WaitForEndOfFrame did not advance; standalone player captures replace that attempt.

The guarded application copied 30 source/test/Home scene/art/metadata files with
backups. All **1,278 canonical monster files**, original GUIDs, Data/audio, world IDs,
schema 10 and seven build scenes are preserved. The existing intentional legacy
Monster Codex scene remains byte-identical; the new field journal is a Home view.
Actual player saves and the main Editor's Bootstrap scene were not used for tests.

[Run the updated Windows preview](../Builds/Windows/2026-10-23-sanctuary-codex-v1/Aevareth.exe)
or [extract its complete ZIP](../Builds/Windows/Aevareth-Sanctuary-Codex-2026-10-23.zip).
The non-development seven-scene Windows x86_64 Mono build succeeded with zero
errors and the existing 485 shader warnings. Package checks cover PE architecture,
runtime feature/fix code, excluded test assemblies, file hashes and ZIP CRCs.
See [preview details](windows-preview.md) and `Logs/SanctuaryCodex/2026-10-23/`.

Physical touch devices, subjective audio listening, performance benchmarks, main
Editor post-copy compilation and a separate release-package launch were not run.
Runtime behavior was exercised in the standalone test player. No commit, push,
merge, package update or publication was performed.
