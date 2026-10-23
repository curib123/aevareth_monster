#!/usr/bin/env python3
"""Static patch/reference acceptance. This is never a C# compiler or Unity test runner."""
import argparse
import json
import re
import subprocess
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PRESENTATION_PREFIXES = (
    'Assets/_Aevareth/Content/UI/',
    'Assets/_Aevareth_Monster_Realm/Runtime/UI/',
    'Assets/_Aevareth_Monster_Realm/Editor/',
    'Assets/_Aevareth_Monster_Realm/Tests/',
    'tools/ui-art/',
)


def check_serialized_change(path, baseline, plan, errors):
    before = subprocess.check_output(['git', 'show', f'{baseline}:{path}'], cwd=ROOT).decode()
    after = (ROOT / path).read_bytes().decode()
    # All inherited skill-presentation/catalog edits must be exact Sprite remaps.
    for asset in plan['retireAssets']:
        for replacement in asset['spriteReplacements']:
            old = '{fileID: ' + str(replacement['oldFileId']) + ', guid: ' + asset['oldGuid'] + ', type: 3}'
            new = '{fileID: ' + str(replacement['newFileId']) + ', guid: ' + replacement['newGuid'] + ', type: 3}'
            after = after.replace(new, old)
    if path.endswith('.unity'):
        # The authored skin may only change image appearance, never scene bindings,
        # transforms, masks, event listeners, navigation or gameplay components.
        split = re.compile(r'(?=^--- !u!\d+ &-?\d+.*$)', re.M)
        old_parts, new_parts = split.split(before), split.split(after)
        if len(old_parts) != len(new_parts):
            errors.append('Scene object count changed: ' + path); return
        fields = re.compile(r'(?m)^  (?:m_Sprite|m_Color|m_Type|m_PixelsPerUnitMultiplier|m_Enabled): .*?\r?\n')
        for old, new in zip(old_parts, new_parts):
            if old == new: continue
            if 'guid: fe87c0e1cc204ed48ad3b37840f39efc' not in old or fields.sub('', old) != fields.sub('', new):
                errors.append('Unexpected serialized scene behavior/geometry change: ' + path); return
    elif before != after:
        errors.append('Non-sprite change in inherited catalog/prefab: ' + path)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--baseline', default='HEAD', help='Original local source-snapshot commit')
    args = parser.parse_args()
    errors = []
    plan = json.loads((ROOT / 'tools/ui-art/legacy_ui_map.json').read_text())
    retired = set(plan['deletionAllowlist'])
    manifest = json.loads((ROOT / 'tools/ui-art/manifest.json').read_text())
    guids = defaultdict(list)
    for meta in (ROOT / 'Assets').rglob('*.meta'):
        match = re.search(r'^guid: ([0-9a-f]{32})$', meta.read_text(), re.M)
        if match: guids[match.group(1)].append(meta.relative_to(ROOT).as_posix())
    for guid, paths in guids.items():
        if len(paths) > 1: errors.append(f'Duplicate GUID {guid}: {paths}')
    generated_roots = [ROOT / 'Assets/_Aevareth', ROOT / 'Assets/_Aevareth_Monster_Realm/Runtime/UI/Theme']
    for parent in generated_roots:
        for path in [parent, *parent.rglob('*')]:
            if path.name.startswith('.') or path.suffix == '.meta': continue
            if not Path(str(path) + '.meta').exists(): errors.append('Missing metadata: ' + str(path.relative_to(ROOT)))
    tracked_changes = subprocess.check_output(['git', 'diff', '--name-only', args.baseline], cwd=ROOT, text=True).splitlines()
    changed_originals = []
    for path in tracked_changes:
        exists = subprocess.run(['git', 'cat-file', '-e', f'{args.baseline}:{path}'], cwd=ROOT,
                                stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode == 0
        if exists:
            changed_originals.append(path)
            if path in retired:
                if (ROOT / path).exists(): errors.append('Retired asset still present: ' + path)
            elif path.startswith(PRESENTATION_PREFIXES) or path.startswith('UI_'):
                pass
            elif path.startswith('Assets/_Aevareth_Monster_Realm/Scenes/') or path.startswith('Assets/_Aevareth_Monster_Realm/Prefabs/Skills/') or path in ('Assets/_Aevareth_Monster_Realm/Resources/Aevareth/SkillRunes.asset', 'Assets/_Aevareth_Monster_Realm/Prefabs/UI/PostBattleProgression.prefab'):
                check_serialized_change(path, args.baseline, plan, errors)
            elif path == 'ProjectSettings/ProjectSettings.asset':
                before = subprocess.check_output(['git', 'show', f'{args.baseline}:{path}'], cwd=ROOT, text=True)
                after = (ROOT / path).read_text()
                allowed = re.compile(r'(?m)^  (?:resizableWindow|fullscreenMode|defaultScreenOrientation|allowedAutorotateToPortrait|allowedAutorotateToPortraitUpsideDown|allowedAutorotateToLandscapeRight|allowedAutorotateToLandscapeLeft|androidStartInFullscreen|useSwappy): .*\n')
                if allowed.sub('', before) != allowed.sub('', after): errors.append('Non-display project setting changed')
            else: errors.append('Unexpected original-file change: ' + path)
    deleted = subprocess.check_output(['git', 'diff', '--name-only', '--diff-filter=D', args.baseline], cwd=ROOT, text=True).splitlines()
    unexpected_deletions = set(deleted) - retired
    if unexpected_deletions: errors.append('Unexpected deleted files: ' + ', '.join(sorted(unexpected_deletions)))
    theme = ROOT / 'Assets/_Aevareth/Content/UI/Theme/Resources/Aevareth/UI/AevarethUiTheme.asset'
    theme_text = theme.read_text()
    for entry in [*manifest['assets'], *manifest['audio']]:
        if f"- Id: {entry['id']}\n" not in theme_text or entry['guid'] not in theme_text:
            errors.append('Missing theme entry/reference: ' + entry['id'])
    for path in [theme, *(ROOT / 'Assets/_Aevareth/Content/UI/Prefabs').glob('*.prefab')]:
        for guid in re.findall(r'guid: ([0-9a-f]{32})', path.read_text()):
            # Built-in Unity/uGUI GUIDs are resolved by the prefab exporter's independent checks.
            if guid.startswith('0000000000000000'): continue
            if guid in guids: continue
            original_yaml = (ROOT / 'Assets/_Aevareth_Monster_Realm/Scenes').rglob('*.unity')
            if not any(guid in p.read_text() for p in original_yaml):
                errors.append(f'Unresolved external GUID {guid} in {path.relative_to(ROOT)}')
    syntax = {'status': 'not run', 'reason': 'tree-sitter Python modules unavailable; this optional check is syntax only'}
    try:
        from tree_sitter import Language, Parser
        import tree_sitter_c_sharp
        syntax_parser = Parser(Language(tree_sitter_c_sharp.language()))
        files = list((ROOT / 'Assets').rglob('*.cs'))
        syntax_errors = [p.relative_to(ROOT).as_posix() for p in files if syntax_parser.parse(p.read_bytes()).root_node.has_error]
        errors.extend('C# syntax tree has error: ' + p for p in syntax_errors)
        syntax = {'status': 'failed' if syntax_errors else 'passed', 'files': len(files),
                  'compiler': False, 'api_type_checking': False}
    except ImportError:
        pass
    result = {
        'status': 'failed' if errors else 'passed', 'baseline': args.baseline,
        'scope': 'Full reference snapshot; presentation changes, exact inherited Sprite remaps and explicit legacy UI retirement only',
        'remote_retirement_allowlist_count': len(retired),
        'original_files_changed': changed_originals, 'original_files_deleted': deleted,
        'metadata_guids_scanned': len(guids), 'theme_sprite_references': len(manifest['assets']),
        'theme_cue_references': len(manifest['audio']), 'csharp_syntax': syntax,
        'unity_compile_import_tests_build_device': 'not run; Unity Editor unavailable', 'errors': errors,
    }
    (ROOT / 'tools/ui-art/final_static_report.json').write_text(json.dumps(result, indent=2) + '\n')
    print(json.dumps(result, indent=2))
    raise SystemExit(bool(errors))


if __name__ == '__main__': main()
