# Post-battle monster progression

Current implementation: [ten-realm adventure](realm-adventure.md), [balance and Prisms](realm-balance-and-prisms.md), and [verification](realm-adventure-verification.md) supersede older capture, EXP, layout and navigation details in this recorded snapshot.

Victory now opens an integrated portrait progression panel: floating earned EXP,
an animated bar across every level boundary, per-level stats/manual point notices,
newly learned skills, and dedicated elemental evolutions through every actual
produced form. Continue advances each evolution; Skip, Escape/controller Cancel,
and Return to Map safely finish presentation. Sound and reduced-motion settings
are shared with battle and world unlocks. The reusable prefab is
`Prefabs/UI/PostBattleProgression.prefab`.

`WorldSession` keeps its existing atomic reward transaction and publishes immutable
`MonsterProgressionRecord` receipts only after saving successfully. The presenter
cannot award, allocate, learn or save. Reopening, interruption and rapid repeated
actions cannot duplicate rewards. Failed saves remain retryable. Manual stat points
stay unallocated. Existing skill identities/equipment, injury, capture initialization,
level cap 100, actual stages at 10/20/40/80 and save schema 10 remain intact.

Current battles have one active companion and no party switching. Only that existing
eligible victorious participant receives EXP; reserves and captured opponents do
not. The reusable controller accepts multiple eligible receipts, processes each
level/evolution sequentially, and shows a compact participant ribbon. Native tests
exercise two queued participants and three evolutions without awarding preview EXP.
Names and HP/OFF/DEF/critical stats come from existing definitions/rules; there is
no invented SPD stat or per-stage species name. Stage 5 says Essence only for
monsters with a produced fifth form. All ten elements have distinct bounded native
effects and reuse the existing skill release audio.

Verified in isolated Unity 6000.5.6f1: **860/860 EditMode and 107/107 standalone
Windows gameplay tests passed**, zero failures/skips, exit 0. Tests include ordinary
gains, all produced stages, excess EXP, cap, manual points, exact saved skill
differences, failed-write/retry eligibility, saved native victory/evolution,
Continue/Skip, duplicate resolution, owner disable/reopen, restored keyboard focus,
multi-record queues and return to exploration. The independent review's floating
EXP origin defect was reproduced and corrected; the reauthored prefab retains
its intended placement. 33 authoring captures cover ten elements and tall, tablet
and wide hosts. Native captures verify earned EXP, transformation and completion.

The guarded application changed 29 source/test/scene/prefab/metadata files. All
1,278 canonical monster production files, other Data/audio/art, original GUIDs,
world IDs and save settings are preserved. The main Editor remains on Bootstrap;
builders/tests ran in `CodexValidation/AevarethExplorationValidated`, without actual
player saves. No commit, push, merge, package update or publication was performed.

[Run the Windows preview](../Builds/Windows/2026-10-23-post-battle-progression-v1/Aevareth.exe)
or [extract the complete ZIP](../Builds/Windows/Aevareth-Monster-Progression-2026-10-23.zip).
The seven-scene non-development Windows x86_64 Mono build succeeded with zero
errors; package verification checks PE architecture, runtime feature types, excluded
test assemblies, file hashes and ZIP CRCs. Existing 485 shader warnings remain.
See [preview details](windows-preview.md) and
`Logs/PostBattleProgression/2026-10-23/` for exact logs, receipts and backups.

Native screenshots: [earned EXP](../Logs/PostBattleProgression/2026-10-23/NativeCaptures/progression-experience-native.png),
[transforming](../Logs/PostBattleProgression/2026-10-23/NativeCaptures/progression-transform-native.png),
[evolved](../Logs/PostBattleProgression/2026-10-23/NativeCaptures/progression-evolved-native.png).
Physical touch devices, subjective audio listening, performance benchmarks, main
Editor post-copy compilation and a separate launch of the non-development release
were not performed. Runtime behavior was exercised in the standalone test player.
