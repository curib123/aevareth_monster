# UI QA test report

Source/assets are implemented and statically checked. **Unity import, C# compilation/type checking, EditMode/PlayMode execution, native rendering, builds and device acceptance were not run.** No current Unity Editor, C# compiler, Android toolchain or connected Unity instance was available; `tools/ui-art/native_validation_availability.json` records the executable probes.

## Scope and baseline

This continuation applies the generated kit, retires explicitly mapped decorative UI, and replaces fixed portrait letterboxing with safe-area reflow. Its remote parent is `fdabafb8c2c7f6685daea53c1eb603a3158af810` on `codex/aevareth-ui-system`. The complete remote tree and all 2,546 required source/metadata/serialized reference files were available for the migration scan. Original LFS art binaries were not downloaded or replaced with pointers.

The local repository is a source snapshot. Commit `989ed60` adds the unchanged remote reference files to the previous local snapshot for audit purposes; it is **not** the parent used for remote publication. Publication must use the real remote base tree, keeping omitted production files intact.

## Executed checks

| Check | Result | Evidence and limits |
| --- | --- | --- |
| Sprite/audio integrity | Passed: 211 unique PNG/SVG pairs; 17 WAVs | `validation_report.json`: RGBA/dimensions/alpha, source/output hashes, slice borders, metadata, unique GUIDs; PCM format/amplitude/fades. Unity import and listening pending. |
| Full asset regeneration | Passed: 668 asset/source/meta hashes identical after fresh regeneration | `complete_reproducibility_report.json`; recorded Inkscape environment. No raster screenshot claim. |
| Individual skill-rune coverage | Passed: exactly 120 IDs, distinct exports, fresh-render reproduction | `skill_runes_validation.json`, `skill_runes_reproducibility.json`; both contact sheets visually inspected as asset sheets. |
| Prefab static graph | Passed: all 12 generated prefab templates | Exporter validates local/external references, deterministic IDs and inert command defaults. Native deserialization pending. |
| Authored scene surfaces | Applied: 67 Image surfaces across the eight serialized scene files | `scene_surface_report.json`; idempotent; every non-Image document stays byte-identical. Builders apply the complete runtime skin before saving. |
| Exact legacy reference migration | Applied: 901 remaining references in 128 files | `migration_apply_report.json`; exact GUID/fileID replacements, preserving other bytes. Includes scenes, skill prefabs, progression prefab and rune catalog. |
| Retirement audit | Passed: zero remaining legacy refs, unknown IDs or stale generation paths | `migration_final_audit.json`; all 2,546 required files covered. Explicit retirement is 127 PNGs plus 127 metas; only metas were materialized locally, so remote deletion uses the complete 254-path allowlist. |
| Migration safety self-tests | Passed | Exact pair/identity preservation, invalid-ID/type rejection, raw source rejection, idempotence, BOM/CRLF, path containment, incomplete-snapshot refusal, stale-builder refusal and modified-old-file protection. |
| Preservation / integration | Passed | `final_static_report.json`: duplicate metadata and theme-reference checks; inherited prefab/catalog changes are exact Sprite substitutions; scene differences are Image appearance only; gameplay/Core/Adventure and protected art are outside the allowed patch. |
| C# syntax | Passed: 208 source files | Tree-sitter parse only; no Unity APIs/types were compiled. |
| Python / formatting | Passed | UI generator/migration scripts compile as Python; `git diff --check` clean. |
| Independent source review | Material findings fixed; no remaining material finding in final review | Footer settings overlap, selection text overlap, Codex art/text overlap, battle builder layout ordering, training rune prefix and primary-button contrast addressed. Final battle review preserves original ground/UV coordinates, reserves native effect/zoom/strike bounds, and projects readable cinematic feedback into the content layer. Native behavior remains unverified. |

Machine-readable files above are under `tools/ui-art/`.

## Authored native regression coverage (not executed)

`PortraitResponsiveLayoutTests.cs` covers short/tall phones, 4:3/tablet portraits, fractional canvas sizes, asymmetric cutouts, invalid-safe-area fallback, wide hosts, root pivots, modal bounds, combat bands, unchanged painted ground points, cinematic feedback pop/rise bounds, centered arena zoom, atlas coverage, farm settings rows, Codex art/text separation and selection at minimum logical height 1760.

`AevarethUiBindingTests.cs` covers branding aspect/idempotence, generated input surfaces, collection/training state, protected portrait preservation, committed-result ornaments, safe-area settings, primary contrast policy and unknown icon glyph preservation. The existing Home settings/footer test now asserts separated fixed-coordinate rows. Earlier skin, component and PlayMode feedback tests are retained.

These are authored tests, not passing Unity-test receipts. All fixtures must run under an isolated validation identity and must not use player saves.

## Required Unity/device acceptance

1. Restore original LFS content in an isolated Unity 6000.5.6f1 checkout. Import/compile and run `Aevareth/UI/Validate UI Assets` before running scene builders.
2. Run fresh EditMode and PlayMode suites, saving logs/XML outside Assets. Confirm correct domain commands, once-only transactions, failed-save retry, modal ownership, Back/Cancel and exact capture/progression authority.
3. Render actual startup/selection, Home/farm, exploration/atlas/dialogue, collection/training, Codex, battle/progression and settings at 320×568, 360×640, 390×844, 412×915, 768×1024, 1024×1366 and 1080×2400, including asymmetric cutouts. Check text wrapping, icon placement, native masks, focus and the two combatants. Test resizing between sizes and during/after battle presentation.
4. Check physical tap sizes and navigation on real small-screen devices; source/reference-unit dimensions alone do not prove accessibility. Verify no input behind overlays and no content under cutouts.
5. Build/inspect the explicit new-kit SpriteAtlas and profile draw calls, overdraw and memory. All 120 rune sprites are included in the theme, so measure their resident memory. No packed atlas or performance acceptance is claimed here.
6. Audition shared UI cues with retained combat/progression SFX. Check mute, volume, reduced motion and reduced UI flashes. Unbound cue files remain reusable vocabulary, not fabricated events.
7. Build the configured player target and install on portrait Android/device targets. Fullscreen and safe-area source/settings are implemented; all-device visual acceptance remains pending.

No static failures remain in the recorded final receipts. Native tests/builds are unavailable rather than passed or failed. No actual Unity-rendered screenshot or device run is supplied.
