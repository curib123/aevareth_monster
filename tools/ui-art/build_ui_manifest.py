#!/usr/bin/env python3
"""Render the human asset index from the original-art manifest, without touching Assets."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def usage(identifier):
    if identifier.startswith('rune_'):
        return 'Exact existing skill: rune catalog, battle skill presentation prefab and skill UI'
    if identifier.startswith('element_'):
        return 'Existing collection/training/Codex/field-state labels; theme'
    if identifier.startswith('frame_'):
        return 'Collection/training/Codex selection, lock and equipped state; reusable frames'
    if identifier.startswith('stat_'):
        return 'Read-only training/stat labels'
    if identifier in ('brand_logo', 'brand_emblem'):
        return 'Live onboarding and map branding'
    if identifier == 'readability_gradient':
        return 'Existing screen readability overlays, same alpha/orientation semantics'
    if identifier == 'state_node':
        return 'Existing tintable circular map markers and masks'
    if identifier.startswith('ornament_'):
        return 'Committed battle/progression results; no reward authority'
    if identifier.startswith('skill_frame_'):
        return 'Live battle skill cards; element chosen by existing move state'
    return {
        'panel': 'Battle HUD; Home; collection/training; map HUD; Codex; panel prefab',
        'modal': 'Battle results; collection/training; farm assignment; settings; modal prefab',
        'tooltip': 'Battle message/intent; map journey caption; tooltip prefab',
        'dialogue': 'Existing map story modal',
        'card': 'Character/starter choice; Codex cards; reusable cards',
        'title': 'Region header; dialogue speaker; selected training move; title templates',
        'footer': 'Home farm navigation',
        'button_primary': 'Begin/confirm/explore/return; settings Close; primary prefab',
        'button_secondary': 'Existing labeled action buttons; settings; reusable controls',
        'button_selected': 'Existing Active Tab; reusable selected controls',
        'button_disabled': 'Reusable template state',
        'button_hover': 'Reusable template state',
        'button_pressed': 'Reusable template state',
        'progress_track': 'Existing HP/EXP/discovery bars and scrollbars; settings slider; bar prefab',
        'progress_fill': 'Existing HP/EXP/discovery bars; settings slider; bar prefab',
        'nav_home': 'Map Home navigation',
        'nav_map': 'Map Atlas navigation',
        'nav_team': 'Map Companions navigation',
        'nav_journal': 'Map journal navigation',
        'nav_back': 'Field/map dialogue/collection icon-only Back controls',
        'state_arrow': 'Map Explore navigation',
    }.get(identifier, 'Reusable theme/template vocabulary; no new domain command bound')


def animation(identifier):
    if identifier.startswith('button_'):
        return 'Native state tint/swap; optional cosmetic press/selection scale; reduced motion supported'
    if identifier.startswith('progress_'):
        return 'Presenter supplies normalized value; existing timing retained'
    if identifier.startswith('skill_frame_'):
        return 'Existing battle card motion retained; no transaction callbacks'
    if identifier.startswith('ornament_'):
        return 'Presented only after committed battle/progression state; existing sequence timing retained'
    if identifier in ('state_loading', 'state_save'):
        return 'Unbound; host must supply real loading/save state'
    return 'Static; host may use cosmetic fade; no animation is required by the asset'


def build():
    data = json.loads((ROOT / 'tools/ui-art/manifest.json').read_text())
    lines = [
        '# UI asset manifest', '',
        'This index describes the delivered files, not Unity import or visual acceptance. '
        'The machine-readable source is `tools/ui-art/manifest.json`, including SHA-256 hashes, '
        'stable GUIDs, exact nine-slice borders and audio synthesis recipes.', '',
        '**Status key:** PC = original production candidate, with completed source/export and static checks; '
        'Unity import, native rendering and final production acceptance remain pending. '
        'RF = reusable functional presentation framework with inert/unbound gameplay controls. '
        'No generated asset is a temporary stock-art placeholder.', '',
        '**Provenance P1:** original procedural SVG geometry authored for this repository; no external '
        'artwork or font files used. **P2:** original analytic PCM synthesis, with no recorded samples. '
        'These are provenance statements, not a newly invented legal license. Existing repository licensing '
        'continues to apply. Contact-sheet labels use an installed system font only in review output. '
        'Native UI retains existing authored fonts; no font is redistributed.', '',
        '**Import I1:** stable `.meta` authored; single Sprite, full rect, 100 PPU, RGBA, sRGB, clamp, '
        'bilinear, alpha transparency, no mipmaps/readability. Unity import pending. '
        '**Import I2:** AudioImporter metadata authored; mono PCM source; Unity import pending. '
        '**Tests T1:** PNG/SVG integrity, dimensions, transparency, metadata, source/output hashes and '
        'deterministic regeneration passed. **T2:** WAV decoding, mono/16-bit/44.1 kHz, non-silence, '
        'amplitude/fade checks and deterministic regeneration passed; listening/mix review pending. '
        'Neither test status is a Unity test result.', '',
        '## Original sprite exports', '',
        '| Name | Category | Unity path | Editable source | Format | Resolution | Status | Screen use / integration | Animation | Import | Provenance | Tests |',
        '| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |',
    ]
    for a in data['assets']:
        d = a['dimensions']
        values = [a['id'], a['category'], f"`{a['path']}`", f"`{a['source']}`", 'PNG / SVG',
                  f"{d['width']}×{d['height']}", 'PC', usage(a['id']), animation(a['id']), 'I1', 'P1', 'T1']
        lines.append('| ' + ' | '.join(values) + ' |')
    lines += ['', '## Original audio exports', '',
              'Click/cancel feedback and settings opening are connected through the shared UI voice. '
              'Training confirmations and committed battle outcomes also use semantic cues. Other cues remain reusable; '
              'no purchase or quest-claim command is invented. Existing battle/progression SFX are retained.', '',
              '| Name | Category | Unity path | Source | Format / resolution | Status | Use | Animation / trigger | Import | Provenance | Tests |',
              '| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |']
    for a in data['audio']:
        values = [a['id'], 'Audio', f"`{a['path']}`", '`tools/ui-art/generate_ui_assets.py` + manifest recipe',
                  'WAV / mono 44.1 kHz / 16-bit', 'PC',
                  'Bound to existing accepted UI action or committed battle result' if a['id'] in ('ui_click', 'ui_cancel', 'ui_open', 'ui_confirm', 'ui_skill', 'ui_victory', 'ui_defeat', 'ui_capture_success') else 'Reusable cue; not newly bound to a domain event',
                  'Shared bounded voice; mute/UI volume; only accepted actions', 'I2', 'P2', 'T2']
        lines.append('| ' + ' | '.join(values) + ' |')
    lines += ['', '## Reusable native Unity assets', '',
              'Templates contain no new gameplay logic. Empty portrait containers intentionally await admitted '
              'existing art from the host. Buttons begin disabled with no persistent callbacks; hosts supply '
              'authoritative state and listeners. Modal/transition CanvasGroups begin hidden and nonblocking.', '',
              '| Name | Category | Unity path | Source | Format / size | Status / usage | Animation | Import / tests | Provenance |',
              '| --- | --- | --- | --- | --- | --- | --- | --- | --- |']
    for p in sorted((ROOT / 'Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components').glob('*.prefab')):
        values = [p.stem, 'Prefabs', f'`{p.relative_to(ROOT).as_posix()}`', '`tools/ui-art/build_ui_prefabs.py`',
                  'Unity YAML / responsive RectTransform', 'RF / host-bound reusable uGUI template',
                  'Shared feedback/progress/modal components as applicable; transition is a host-driven CanvasGroup',
                  'Native import pending; YAML graph/reference checks passed', 'Original authored prefab + P1 sprites; existing Unity UI/font resources']
        lines.append('| ' + ' | '.join(values) + ' |')
    lines += ['| AevarethUiTheme | Theme | `Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/AevarethUiTheme.asset` | '
              f'`tools/ui-art/build_ui_theme.py` | ScriptableObject YAML / {len(data["assets"])} sprites, 17 cues | RF / shared runtime theme | '
              'Central motion tokens | Native import pending; serialized references checked | Original configuration |', '',
              '## Retained and unavailable categories', '',
              'Protected creature, character, world/arena/environment art and fonts remain unchanged. Exactly 127 '
              'superseded decorative UI PNGs and metadata are retired after Sprite-reference migration; see UI_MIGRATION_REPORT.md. '
              'See `UI_ASSET_INVENTORY.md` for the incoming tree inventory and absent domain systems. '
              'New elemental symbols include Poison/Psychic as required by the actual ten-element game. '
              'Land resolves from the existing Grass enum without data migration.', '',
              'No external AI image service was used: precise source geometry and audio were generated locally. '
              'Unity Editor, player build tools and actual device/rendering access were unavailable. '
              'The explicit `Aevareth/UI/Build UI Sprite Atlas` menu is implemented; no packed atlas is claimed. '
              'There are no new monster, character, map/environment images, third-party fonts, materials or shaders.', '',
              'The two files in `tools/ui-art/previews/` are asset contact sheets, not game screenshots. '
              'The exact final acceptance gaps are recorded in `UI_QA_TEST_REPORT.md` and `UI_IMPLEMENTATION_STATUS.md`.', '']
    documentation = ROOT / 'docs/ui'
    documentation.mkdir(parents=True, exist_ok=True)
    (documentation / 'UI_ASSET_MANIFEST.md').write_text('\n'.join(lines), encoding='utf-8')
    print(f"Indexed {len(data['assets'])} sprites, {len(data['audio'])} cues and 12 prefab templates.")


if __name__ == '__main__':
    build()
