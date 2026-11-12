# Sprite reference audit results — November 9, 2026

**Scope:** GitHub-only static scan of `curib123/aevareth_monster` on pull request #12.
**Workflow:** https://github.com/curib123/aevareth_monster/actions/runs/42540330152
**Status:** six synthetic scanner tests and reference scan passed. No Unity Editor or Android APK build was run.

## Inventory

- 4,119 repository image files; 706 inside Unity `Assets/`; 3,413 in production tools/art archives and references outside `Assets/`.
- 17 enabled shipping scenes.
- 400 protected monster sprite source images.
- 287 scene-or-Resources dependency-reachable sprite images.
- 8 sprite images with code-path references, protected from deletion based on the static scan.
- 4 sprite images under Resources, included as dynamic-load-capable content.
- **7 review candidates with no static serialized GUID / asset-path code reference detected.**
- No source image was deleted or modified.

## Review candidates — **not** approved for deletion

| Asset path (relative to `Assets/_Aevareth_Monster_Realm/`) | Review reason |
| --- | --- |
| `Art/UI/Battle/battle_action_items.png` | No serialized or literal-path reference detected; confirm replacement art in active battle prefab |
| `Art/UI/Battle/battle_action_prism.png` | No serialized or literal-path reference detected; verify Item Bag capture action |
| `Art/UI/Battle/battle_action_retreat.png` | No serialized or literal-path reference detected; compare with `battle_action_retreat_icon.png` |
| `Art/UI/Generated/Panels/merchant_stall_panel.png` | No serialized or literal-path reference detected; verify shop panel editor templates |
| `Art/UI/Generated/Panels/traveler_inventory_panel.png` | No serialized or literal-path reference detected; verify bag/inventory panel editor templates |
| `Art/UI/Generated/Panels/treasure_reward_panel.png` | No serialized or literal-path reference detected; verify chest/reward panel editor templates |
| `Art/VFX/Cinematic/Textures/Noise.png` | No serialized or literal-path reference detected; verify VFX Graph/Shader Graph and importer references |

The absence of a static source reference **does not prove the asset is unused in the running game or absent from a packed build**. An explicit Editor builder may generate a reference; dynamic loads may construct names. Before removal, inspect Unity AssetDatabase dependencies, authoring tools, the saved scene/prefab graph, SpriteAtlas memberships, and the Android PackedAssets build report. Some source art is intentionally retained for future redesigns.

## Important APK-size distinction

The 3,413 images under `tools/` are outside Unity's `Assets/` tree, so they do not enter the APK merely because Git tracks them. Every source image has a Git LFS pointer; Git tree byte sizes are **not** the actual PNG bytes or APK costs. Do not claim size savings from this audit.

## Reproduction

Run `python tools/artwork/audit_sprite_references.py --output Builds/SpriteAudit` from the repository root for full local CSV/JSON. GitHub Actions printed the seven review candidates and passed, but storage quota prevented uploading CSV/JSON artifacts, so the workflow currently only prints the summary and candidate paths. The scanner itself is read-only; no deletions or import changes occur.

**Next:** execute `Tools > Aevareth > Audit Unused UI Textures` in Unity and collect a detailed Android PackedAssets receipt before deciding whether to remove or move any candidate.
