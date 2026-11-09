# Android runtime optimization: cached monster silhouette data

Date: 2026-11-09
Branch: `opt/android-runtime-sprite-lookups-20261109`

## Scope

This is a deliberately conservative CPU/managed-allocation optimization pass for the
Unity 6.5 Android portrait battle UI. It does **not** modify imported art, textures,
audio clips, Unity scenes/prefabs, serialization identifiers, save data, skill rules,
or enemy/player positioning.

## Implemented

1. **`BattleStageLayout.VisibleRect`**: replace repeated linear searches through
   the authored sprite/visible-bounds arrays with one lazily built
   `Dictionary<Sprite, Rect>` index. The first **valid** rectangle wins (same
   behavior as the previous scan). The index is invalidated by
   `ConfigureSpriteBounds` and by Inspector edits via `OnValidate`.
   Legacy null-sprite searches still use the original scan behavior.
   This helps the per-frame grounding and hover/shadow helpers that query
   bounds for the active monster sprites.
2. **`MonsterStageSizing.VisibleBounds` and `GroundContact`**: replace repeat
   per-sprite scans through `SpriteAdjustments` with two lazy dictionaries,
   one for each type of override. Each respects the first valid matching
   override even if malformed/duplicated legacy data contains earlier
   non-overriding entries. `InvalidateCache`, `OnEnable` and
   `OnValidate` invalidate them.
3. **`SkillStatusController.HudSummary`**: collect up to two existing
   status labels and an overflow count without allocating a temporary
   `List<string>`. Text output and order remain unchanged.

## Regression coverage added

- `MonsterStageAdjustmentTests`: first-valid legacy override semantics,
  ground-contact lookup, and cache rebuild after authoring changes.
- `InlineBattleLayoutTests`: battle bounds lookup, first valid duplicate,
  and cache rebuild on `ConfigureSpriteBounds`.
- Existing UI/status/evolution regression tests remain unchanged.

## Evidence and limitations

Source-level complexity changes from an O(N) array scan per bounds request to
amortized O(1) dictionary lookup after O(N) initialization. This is an
algorithmic improvement, not a measured frame-time or FPS result. The lookup
dictionaries add a small amount of managed memory.

The prior **four monster atlases** already have an Android ASTC 5x5 compression
pass, and small UI icons already have Android compression overrides:
see `docs/android-apk-size.md` and `docs/android-small-ui-icons.md`.
The existing Android music import sampled from the repo is already
streamed and Vorbis-compressed. This pass does **not** change any of those
quality-sensitive asset settings.

**Not verified in this GitHub-only pass:** native Unity compilation,
EditMode/PlayMode results, Android device FPS, peak memory, APK byte size,
and visual comparison. No APK has been built here. Do not claim APK size
savings from runtime-only code changes.

## Unity verification gate (before merge)

1. Open this branch with Unity 6000.5.6f1 and run the EditMode tests listed
   above, plus the existing `MonsterStageSizingTests`,
   `MonsterStageUiSizingTests`, and `SkillStatusPresentationTests`.
2. Run PlayMode tests; inspect Battle, Home, Codex and World Map with early
   and evolved monster forms, both fighter sides, shields, buffs, and debuffs.
3. Use the Unity Profiler on Android for CPU allocations and battle-frame time
   at the same resolution/quality and hardware, comparing against `main`.
4. For APK size, use the already existing scoped Android playtest build
   receipts, then run:
   `python tools/artwork/compare_android_build_receipts.py before.json after.json`.
   The code-only changes here are not expected to materially shrink the APK.
5. Merge only after these validation gates pass, or keep the branch separate
   until local testing is possible.
