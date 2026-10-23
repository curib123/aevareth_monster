# UI QA test report

This change has **static acceptance only**. Unity import/compilation, EditMode and PlayMode execution, player builds, actual game screenshots, device input, audio listening and profiling were not available in this environment. No historical project test receipt is evidence for this change.

## Baseline and environment

- Selected repository: `curib123/aevareth_monster`, remote parent commit `8ec2521052e9ca6c947d4b77eced21724713ca2e`, parent tree `b685c96f95825938268855417fcc07e65d9143bf`.
- The complete remote tree was inventoried. The local working snapshot contains all first-party C# source and project documentation/configuration plus the scene/prefab YAML needed for integration. The 490 fetched original source/YAML files matched their remote Git blob hashes before editing. Original LFS artwork was not replaced by pointers or regenerated.
- Repository declares Unity `6000.5.6f1`, URP `17.6`, uGUI `2.5`, Input System `1.20`, Test Framework `1.7`.
- This workspace has Python, Pillow, NumPy and Inkscape. No Unity Editor, usable Unity MCP connection, native C# compiler or Android build toolchain was available.

## Checks performed

| Check | Result and evidence | Limits |
| --- | --- | --- |
| Original asset generation | 89 transparent PNG sprites and 89 SVG sources, 17 mono PCM WAVs. `tools/ui-art/validation_report.json` records passing dimensions, source/output hashes, alpha, border/import metadata, GUID uniqueness, PCM decoding and amplitude/fade checks. | Metadata is authored, not Unity-imported. Audio has not been auditioned. |
| Regeneration | `tools/ui-art/reproducibility_report.json`: 303 owned generated files reproduced byte for byte in the recorded Inkscape environment; all 91 PNGs including contact sheets verify. | Other rasterizer versions may differ; GUIDs and source geometry remain deterministic. |
| Prefab serialization | `python tools/ui-art/build_ui_prefabs.py --validate-only` passes for 12 prefabs. Static graph inspection found 250 serialized objects, 10 disabled/unbound Buttons and 26 nonblocking Text labels; local references and external GUIDs resolve. | Native deserialization, fonts, scripts and actual layout need Unity acceptance. |
| Shared theme | All 89 sprite and 17 audio IDs/references resolve; serialized palette/spacing/typography/motion/element tokens are authored. | Runtime Resources loading not exercised. |
| C# syntax | `tools/ui-art/final_static_report.json` records a passing tree-sitter parse of the final 205 C# source files in the snapshot. | Syntax only: no type checking, Unity API verification, compilation or execution. |
| Preservation boundaries | Final static report allows only six existing presentation source files to change; no original asset, scene, gameplay/Core/Adventure, data, package or project-setting deletion/change is included. | This proves patch scope, not behavioral regression freedom. Remote publication must retain the original base tree. |
| Formatting | `git diff --check` passes for the delivered patch. | Does not check code behavior. |
| Visual asset review | Both final PNG contact sheets were opened and inspected. Borders, panel interiors, glyph silhouettes, elemental colors and custom vector logo are coherent and legible at asset-review size. | These are asset sheets, **not Unity-rendered screenshots**, and do not establish in-game mobile readability. |
| Independent source review | Reviewed runtime installation, settings/input ownership, prefab references and preservation guards. Fixed two P1 skin regressions and the render-target safe-area issue; see below. | Review does not substitute for native tests. |

Static commands, from the repository root:

```bash
python tools/ui-art/generate_ui_assets.py --validate-only
python tools/ui-art/build_ui_prefabs.py --validate-only
python tools/ui-art/validate_ui_integration.py --baseline <original-local-snapshot-commit>
git diff --check <original-local-snapshot-commit>
```

The optional syntax scan in `validate_ui_integration.py` needs `tree-sitter` and `tree-sitter-c-sharp`. Its JSON states explicitly when they are absent; a skipped parse must not be described as passing. The local original snapshot commit is `539ff8f1e220b689669889dc91177cb6c225b7c1`; that synthetic snapshot is not used as the remote commit parent. On a complete checkout, use the incoming remote parent as the baseline instead.

## Review fixes and authored native tests

1. **Icon-only Back controls:** generic button skinning would have removed the only visible meaning from `FieldReturnToMapButton`, `DialogueBackButton` and `CollectionGameBackButton`. They now use the explicit new `nav_back` glyph with preserved aspect; unrelated icon-only faces remain intact.
2. **Pre-Start exploration template:** `FieldStop_Template` receives its `FieldNodeView` only later. A name guard now protects the authored template before runtime cloning so markers and the current-location halo retain their original sprites and motion.
3. **Camera render targets:** new safe-area calculation handles a screenshot camera's target dimensions independently of the physical host screen. A native camera/render-texture fixture covers both target orientations.
4. **Accepted click feedback:** a domain listener may disable its button before cosmetic listeners execute. Feedback now preserves that accepted click without invoking or re-enabling a command.
5. **Current UI audio volume:** settings can update the bounded UI voice immediately, without idle polling. Muting or zero volume stops it.

Authored test files, **not executed here**:

| Test file | Coverage |
| --- | --- |
| `Tests/EditMode/AevarethUiSkinTests.cs` | Real committed theme/sprite lookup; disabled command/navigation preservation; original art preservation; icon-only Back glyphs; pre-Start field template protection; legacy Land/Grass element key. |
| `Tests/EditMode/AevarethUiComponentTests.cs` | Theme defaults/lookups; clamped values; safe-area geometry including camera render targets; balanced button listeners; one UI voice; preference compatibility; modal focus ownership; Home settings idempotence, background guard and cleanup. |
| `Tests/PlayMode/AevarethUiFeedbackTests.cs` | Native Submit executes a command once through repeated feedback lifecycles; display animation uses unscaled time and finishes safely on disable. |

Paths above are relative to `Assets/_Aevareth_Monster_Realm/`. Test fixtures restore presentation PlayerPrefs. Run in the project's isolated validation identity, never against actual player saves.

## Required native acceptance

Restore original LFS content in a separate Unity `6000.5.6f1` validation checkout. Preserve the main project's active scene and use the `CodexValidation/AevarethExplorationValidated` identity or another disposable save identity per `UnityProjectContext.md`.

1. Import and compile first. Run `Aevareth/UI/Validate UI Assets`, or batch `-executeMethod Aevareth.Editor.AevarethUiAssetBuilder.ValidateUiAssets`. Fix any missing script, GUID, native font or sprite-file-ID discrepancy before visual review.
2. Run fresh EditMode and PlayMode suites. Existing documentation recommends `--burst-disable-compilation` in isolated batch runs. Save XML and full logs outside Assets; do not report historical counts.
3. Exercise native startup/selection; Home/settings/help/farm/collection/training/Codex; legal and locked exploration; guarded dialogue and Skip; four battle skills, uses, capture/retreat; failed-save recovery; committed progression and return navigation. Verify exactly one command per input and correct top-modal ownership on Cancel.
4. Render the actual scenes at 540×960, 1080×1920, a tall phone, tablet and wide host with safe-area cutouts. Check text clipping, selected/disabled contrast, small targets, portrait visibility, sliced edges and no input through overlays. Confirm the intended portrait-device sizes; existing small battle utility targets have not been enlarged by this patch.
5. Use the explicit atlas menu and inspect the packed result. It includes only the new sprite manifest. The new source PNGs total approximately 20.16 MB as uncompressed RGBA before packing/compression; actual player memory and draw calls require profiling. The PNG and WAV files together are approximately 1.28 MB on disk.
6. Audition the UI cues with the existing combat/progression mix; check mute, UI volume and rapid navigation. UI volume does not claim to control an absent music bus. Reduced UI flashes suppresses supported UI celebration flashes and cinematic hit tint; existing authored skill particles are retained.
7. Build the currently configured player target. Android portrait/device acceptance additionally requires the platform module, SDK/toolchain and a device; none was exercised here.

## Failed, blocked and unverified work

The first-party source/art checks have no outstanding static failures. Direct Git transport could not authenticate in this environment; publication uses the connected GitHub API with the remote base tree. Native tests and builds were **not run**, rather than passed or failed. No actual game screenshot, SpriteAtlas packing receipt, device profile or audible-mix acceptance is supplied. Inventory/shop and other unsupported domain actions remain inert framework assets; no fabricated transactions or rewards were introduced.
