#!/usr/bin/env python3
"""Static patch/reference acceptance. This is never a C# compiler or Unity test runner."""
import argparse
import json
import re
import subprocess
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ALLOWED_ORIGINALS = {
    'Assets/_Aevareth_Monster_Realm/Runtime/UI/' + name + '.cs'
    for name in ('BattleButtonMotion', 'BattleCinematicPlayer', 'BattleSkillCardView',
                 'ChoiceSelectionScreen', 'HomeScreen', 'ProgressionSequenceController')
}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--baseline', default='HEAD', help='Original local source-snapshot commit')
    args = parser.parse_args()
    errors = []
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
            if path not in ALLOWED_ORIGINALS: errors.append('Unexpected original-file change: ' + path)
    deleted = subprocess.check_output(['git', 'diff', '--name-only', '--diff-filter=D', args.baseline], cwd=ROOT, text=True).splitlines()
    if deleted: errors.append('Deleted original files: ' + ', '.join(deleted))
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
        'scope': 'Static source snapshot, new metadata/references and intended patch paths only',
        'original_files_changed': changed_originals, 'original_files_deleted': deleted,
        'metadata_guids_scanned': len(guids), 'theme_sprite_references': len(manifest['assets']),
        'theme_cue_references': len(manifest['audio']), 'csharp_syntax': syntax,
        'unity_compile_import_tests_build_device': 'not run; Unity Editor unavailable', 'errors': errors,
    }
    (ROOT / 'tools/ui-art/final_static_report.json').write_text(json.dumps(result, indent=2) + '\n')
    print(json.dumps(result, indent=2))
    raise SystemExit(bool(errors))


if __name__ == '__main__': main()
