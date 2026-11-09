# Sprite dependency audit (GitHub source only)

Use this read-only source audit to identify **review candidates**, never a
deletion list. The project retains all original monster art, saved sprite
GUIDs/local IDs, 80 families, stages, reference sources and Editor-first Hybrid
assets.

Run from the repository root:

```sh
python tools/artwork/test_audit_sprite_references.py
python tools/artwork/audit_sprite_references.py --output Builds/SpriteAudit
```

Results: CSV and JSON in `Builds/SpriteAudit/` (outside Unity's `Assets/`).
The pull-request workflow prints results in its job logs. The repository's
GitHub Actions artifact quota was exceeded on 2026-11-09, so it does not
currently upload the CSV/JSON. Run the audit locally to retain those files.

## Categories

- `scene_dependency`: GUID-reachable from one of the **enabled build scenes**
  or a Resources/StreamingAssets root. This is a conservative source graph.
- `resource_always_included`: belongs to a Resources directory and may be
  loaded with a runtime-generated key. Lack of scene reference means nothing.
- `streaming_asset`: shipped independently via StreamingAssets.
- `protected_monster_art`: original 80-family form sprites; retention required.
- `editor_or_reference_source`: source artwork needed for rebuilding scenes
  or for visual comparisons. Never delete merely because not scene-reachable.
- `code_path_reference`: C#/tooling text directly mentions the asset path;
  editor-authored and dynamically loaded artwork is intentionally protected.
- `addressable_or_bundle`: bundle/Addressables metadata; verify separately.
- `serialized_but_not_scene_reachable`: GUID-referenced from some asset but
  not from our traced build roots; may be a template or Editor pipeline source.
- `review_no_static_reference`: no **detected** serialized GUID or full path
  code reference; inspect it before making any decision.

## Limits

GitHub Actions checks serialized Unity GUID references and source-code path
strings. It does **not** run Unity's AssetDatabase, determine all runtime
Resources.Load keys, link managed code, resolve every subasset local ID, inspect
Android's PackedAssets output, or observe assets created by Editor builders.
Asset bundles, custom loaders, indirect filename construction and some
Addressables links may be missed. Some assets reachable by a scene can also
be unused at runtime but included in the APK.

Use the existing Unity Editor's `Tools > Aevareth > Audit Unused UI Textures`
and `AssetDatabase.GetDependencies` / actual Android build report for a
stronger local follow-up. For a prospective removal, first verify all source
references, runtime loads, current scene/prefab/atlas usages, imported sprite
slices, and legacy save compatibility, then make a separate reviewed change.

The 3,413 sprite-related image files outside `Assets/` as of 2026-11-09 are
artwork/production materials, not automatically part of a Unity player build.
They must not be counted as direct APK size savings.

**No files are deleted or import settings altered by this audit.**
