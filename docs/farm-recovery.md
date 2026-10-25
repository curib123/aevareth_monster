# Farm recovery update, October 22, 2026

Current implementation: [ten-realm adventure](realm-adventure.md), [balance and Prisms](realm-balance-and-prisms.md), and [verification](realm-adventure-verification.md) supersede older capture, EXP, layout and navigation details in this recorded snapshot.

The farm now exposes depleted move uses before entering battle. Recovery buttons show how many owned companions need healing or move refills, including travellers outside paddocks. Habitat plaques, resident details and the assignment list show remaining/maximum learned move uses. These totals include known unequipped and cross-element skills; unknown future records remain preserved.

The free spring reports the affected companion count and actual restored HP/use totals only after the save succeeds. Failed writes retain the depleted values and offer the same recovery action for retry. Repeated recovery reports that companions are fully recovered. Existing free recovery, story flags, coins, save schema and battle rules are unchanged.

[Run the updated preview](../Builds/Windows/2026-10-22-farm-recovery-v1/Aevareth.exe) or [extract the complete ZIP](../Builds/Windows/Aevareth-Windows-Farm-Recovery-2026-10-22.zip). It retains the existing preview save identity, `CodexPreview/AevarethTenRealms`. Validation used the separate `CodexValidation/AevarethExplorationValidated` identity.

## Validation

**609/609 EditMode and 86/86 standalone Windows gameplay tests passed**, with zero failures and skips. Coverage adds read-only recovery totals, full-HP companions with depleted moves, unequipped/cross-element skills, future records, over-capacity spent records, native recovery/repeat/retry actions and long resident-label fitting. The full existing startup, exploration, capture, combat and persistence suite also passed in the Windows test player.

Native Windows captures show [the evolved farm resident](../Logs/FarmRecovery/2026-10-22/Previews/farm-evolved-resident.png), [57/60 uses before recovery](../Logs/FarmRecovery/2026-10-22/Previews/resident-before-recovery.png) and [60/60 uses after recovery](../Logs/FarmRecovery/2026-10-22/Previews/resident-after-recovery.png). The Bramblekin label fits without changing the authored plaque layout. These are landscape test-player captures.

Six validated source/test files were applied with backups. All 1,416 protected files remain unchanged, including 1,278 canonical monster files and 126 Data files. No scenes, content definitions, packages or save rules changed. Main Unity compilation reports zero C# errors. Review found no blocking correctness issue; its modal-button count omission was corrected and its plaque-layout concern was checked in Unity and in native captures.

Evidence and hashes are under `Logs/FarmRecovery/2026-10-22/`, including `final-edit-results.xml`, `final-windows-results.xml`, `applied-farm.json`, `visual-review.json`, build/package receipts and `delivery-verification.json`. The updated non-development Windows x86_64 Mono package contains all seven game scenes. Gameplay validation ran in the separately identified test player; the release package is verified on disk.

The existing Editor Burst DLL-load error 4551 and bundled inference-shader warnings remain recorded limitations; validation/build commands disable Burst compilation. Physical devices, Direct3D 12, subjective audio audition and performance benchmarks remain untested. See [Windows preview details](windows-preview.md).
