# Aevareth original UI asset sources

This directory reproduces the UI kit within the existing game asset folders:

- `Assets/_Aevareth_Monster_Realm/Art/UI/Generated`: textures, icons, SVG sources, and contact sheets.
- `Assets/_Aevareth_Monster_Realm/Audio/UI`: interface sound cues.
- `Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components`: reusable component templates.
- `Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI`: runtime theme.

It owns the generated decorative UI and the 120 replacement skill runes.
The explicit migration tool applies exact Sprite references and retires old
decorative UI only; monster, character, map/environment art and battle audio remain unchanged.

The artwork consists entirely of original procedural vector geometry. The logo
uses custom vector letterforms rather than a font. The cues use analytic tone
synthesis; no recorded samples or external artwork are incorporated. No external
art license is asserted or required by this source record.

## Regeneration

Requirements: Python 3.10 or later, NumPy, Pillow, and the Inkscape command line. The base-kit renderer also supports CairoSVG,
but the utility and per-skill subcatalogs use Inkscape. The committed render was produced with Inkscape. The only system
font access is for labels in the four non-production contact sheets; no font file
is copied into the project and no sprite uses font rendering.

```bash
python tools/ui-art/generate_ui_assets.py --renderer inkscape
python tools/ui-art/generate_ui_assets.py --validate-only
```

After changing the manifest or reusable component contract, the shared integration
sources can be regenerated explicitly from the repository root:

```bash
python tools/ui-art/build_ui_theme.py
python tools/ui-art/build_ui_prefabs.py
python tools/ui-art/build_ui_prefabs.py --validate-only
python tools/ui-art/build_ui_manifest.py
python tools/ui-art/validate_ui_integration.py --baseline <incoming-commit>
```

The integration scripts author only the new theme/prefab assets and documentation;
they do not regenerate scenes or change gameplay data. The optional syntax scan
requires `tree-sitter` and `tree-sitter-c-sharp` and explicitly reports if skipped.
It does not compile C# or run Unity tests. See [the UI QA report](../../docs/ui/UI_QA_TEST_REPORT.md) for native
acceptance and the original snapshot/remote baseline distinction.

Run from the repository root or any directory. The generator locates the root
from its own path. Existing generated files are replaced only if the current
manifest identifies them as owned by this generator. An unrelated existing
asset is a hard error. The artwork/cue generator creates metadata only within
its owned `Art/UI/Generated` and `Audio/UI` trees; metadata for existing parent
folders remains unchanged. No automatic Unity builder or editor
callback is installed.

Files are staged outside `Assets` and replaced atomically, so an editor or a
reviewer does not observe partially written PNG, WAV, SVG, or metadata bytes.

The committed renderer environment is Python 3.12.14, NumPy 2.3.5, Pillow
12.3.0 and Inkscape 1.2.2. These versions are recorded in the manifest. Preserve
that renderer and its version when exact raster bytes matter; SVG source
geometry and stable GUIDs remain deterministic with either supported renderer.

## Manifest and Unity references

`manifest.json` is the complete asset index and includes source and output
SHA-256 values, explicit provenance, source dimensions, usage notes, and stable
Unity GUIDs. The `assets` list contains all PNG sprites. The `audio` list contains
all cues and their synthesis recipes. `nineSliceBorders` is an object with
`left`, `bottom`, `right`, and `top` pixel counts, corresponding to Unity's
`spriteBorder.x/y/z/w`. Zero borders denote fixed-aspect artwork.

GUIDs are deterministic UUID5 values using namespace
`6ef9a55b-d321-4a36-9a17-858eac0d69ad` and the original repository-relative asset
identity. `ui_paths.py` maps the current Art, Audio, Prefabs, and Resources paths
to their original `Assets/_Aevareth/Content/UI` identity only for GUID generation,
so regeneration preserves all existing references. Current manifests and builders
use the current asset-type locations. Single Sprite references use file ID `21300000`; audio references use
`8300000`. A source asset rename therefore requires a deliberate metadata
migration rather than simply renaming and regenerating it.

Sprites are transparent RGBA PNGs with single-Sprite, Full Rect, 100 PPU,
sRGB, bilinear, clamp, no mipmaps, alpha transparency, and uncompressed default
import settings. They are ready for an explicit import review, not evidence that
Unity has imported or accepted them. No SpriteAtlas or runtime resources lookup
is installed by this generator.

## Visual use

- Base palette: charcoal `#0C1422`, midnight `#14243A`, antique gold `#C9A76A`,
  ivory `#F2E6C9`.
- Use the seven core panel sprites and the additional inset, toast, and footer
  sprites as sliced Images. Maintain enough content padding to clear the frame.
- Primary button labels use charcoal; the other button variants use ivory.
  Selected, hover, pressed, and disabled surfaces are available as separate
  sprites. Selection must also be expressed through focus/navigation behavior.
- Progress fill and shield sprites are white so gameplay presenters can tint
  them. Retain the authoritative gameplay value and semantic color handling.
- The ten skill frames contain a dark center, element edge accent, and gold
  corner detailing. Use the per-skill replacement rune; retain live labels, cooldowns, finite
  uses, and commands over these backgrounds.
- Element medallions have different symbols as well as different colors.
  Runtime labels remain required where the element name matters.
- Rarity frames, shop/bag icons, and item icons are visual vocabulary. They do
  not add inventory, rarity, purchases, or other gameplay rules.
- Ornaments and branding are fixed-aspect artwork, with clear space for live
  UI text. They must not be stretched through nine-slicing.

## Audio use

Seventeen short mono cues are 44.1 kHz signed 16-bit PCM WAVs, synthesized with
distinct tone recipes, bounded amplitude, and short fades. Peak amplitude is
at most 0.68. The manifest records duration, peak, RMS, waveform recipes and
import GUIDs. Use the shared UI mixer and existing user mute preferences.
Avoid playing confirm and click together for the same action. Do not trigger a
reward/capture/purchase sound until its authoritative operation succeeds.

## Review evidence and limits

`validation_report.json` records static file validation. The four sheets in
`previews/` show the delivered PNGs against a UI-review background and are
explicitly marked as asset contact sheets, not Unity screenshots.

Static checks verify PNG shape, transparency, nonempty content, uniqueness,
source XML, file hashes, required importer settings, generated GUID uniqueness,
audio PCM format, non-silence, unclipped amplitude, and zero endpoints. They do
not verify Unity import, SpriteAtlas packing, scene use, actual nine-slice
rendering, in-game readability, controller focus, touch behavior, subjective
audio quality, mix balance, or performance. Those remain separate integration
and device-review tasks.

## Applied migration and source ownership

The complete catalog has 211 PNG/SVG pairs and 17 cues. The main generator invokes
`generate_ui_utilities.py` and `generate_skill_runes.py`, then merges their catalogs
through `merge_ui_manifests.py`. Each subgenerator owns its own fragment/exports.
The main theme builder consumes the merged catalog. Preserve stable paths/GUIDs.

`apply_ui_scene_surfaces.py --apply` changes only admitted Image appearance in
existing scenes. `migrate_legacy_ui.py --apply` changes exact external Sprite pairs;
`--retire` requires a complete reference scan with zero old references before
removing the explicit 127 PNG/meta pairs. Read [the migration report](../../docs/ui/UI_MIGRATION_REPORT.md) first.
Scene builders now require generated exports and apply the shared theme before
saving, so rebuilding cannot regenerate retired artwork. Always run builders in
an isolated Unity validation project, with original LFS content restored.

UI design, inventory, implementation and QA documents live under `docs/ui`.
`build_ui_manifest.py` writes `docs/ui/UI_ASSET_MANIFEST.md`; it does not recreate
root-level UI documents. See the [documentation index](../../docs/README.md).
