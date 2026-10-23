#!/usr/bin/env python3
"""Bind original UI assets to the shared Unity ScriptableObject; never edits scenes."""
import json
import re
import uuid
from ui_paths import stable_guid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
NAMESPACE = uuid.UUID('ec66cde6-1e59-44bf-a992-2827290d5641')
PATH = 'Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/AevarethUiTheme.asset'

def guid(path):
    return stable_guid(NAMESPACE, path)

def ensure_meta(path, folder=False):
    meta = Path(str(path) + '.meta')
    if meta.exists():
        return
    rel = path.relative_to(ROOT).as_posix()
    importer = 'DefaultImporter' if folder else 'NativeFormatImporter'
    body = '  mainObjectFileID: 11400000\n' if not folder else ''
    meta.write_text('fileFormatVersion: 2\nguid: ' + guid(rel) + '\n' +
                    ('folderAsset: yes\n' if folder else '') + importer + ':\n  externalObjects: {}\n' +
                    body + '  userData:\n  assetBundleName:\n  assetBundleVariant:\n')

def build():
    manifest = json.loads((ROOT / 'tools/ui-art/manifest.json').read_text())
    script = ROOT / 'Assets/_Aevareth_Monster_Realm/Runtime/UI/Theme/AevarethUiTheme.cs.meta'
    script_guid = re.search(r'^guid: (\w+)', script.read_text(), re.M).group(1)
    target = ROOT / PATH
    target.parent.mkdir(parents=True, exist_ok=True)
    for folder in [target.parent, *target.parents]:
        if folder == ROOT / 'Assets': break
        if folder == target.parent or folder.is_relative_to(ROOT / 'Assets'):
            ensure_meta(folder, True)
    text = '''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: SCRIPT_GUID, type: 3}
  m_Name: AevarethUiTheme
  m_EditorClassIdentifier:
  _sprites:
'''.replace('SCRIPT_GUID', script_guid)
    for a in sorted(manifest['assets'], key=lambda a: a['id']):
        text += f"  - Id: {a['id']}\n    Sprite: {{fileID: 21300000, guid: {a['guid']}, type: 3}}\n"
    text += '  _cues:\n'
    for a in sorted(manifest['audio'], key=lambda a: a['id']):
        text += f"  - Id: {a['id']}\n    Clip: {{fileID: 8300000, guid: {a['guid']}, type: 3}}\n"
    for field, rgb in [('surface',(20,36,58)),('charcoal',(12,20,34)),('gold',(201,167,106)),('text',(243,236,221)),('muted',(163,178,199))]:
        text += f'  _{field}: {{r: {rgb[0]/255:.8f}, g: {rgb[1]/255:.8f}, b: {rgb[2]/255:.8f}, a: 1}}\n'
    text += ('  _pressScale: 0.97\n  _motionDuration: 0.14\n  _minTouchTarget: 88\n'
             '  _spacingUnit: 8\n  _contentPadding: 32\n  _iconSize: 56\n'
             '  _fontBody: 28\n  _fontHeading: 40\n  _fontCaption: 22\n'
             '  _transitionDuration: 0.22\n  _elements:\n')
    elements = {'land':(.61,.94,.23),'water':(.24,.78,1),'fire':(1,.42,.08),
                'air':(.64,1,.86),'electric':(1,.87,.18),'ice':(.61,.92,1),
                'light':(1,.91,.62),'dark':(.64,.43,.95),'poison':(.79,.46,1),
                'psychic':(1,.46,.79)}
    for name, rgb in elements.items():
        text += f'  - Id: {name}\n    Color: {{r: {rgb[0]}, g: {rgb[1]}, b: {rgb[2]}, a: 1}}\n'
    target.write_text(text)
    ensure_meta(target)
    print(f'Bound {len(manifest["assets"])} sprites and {len(manifest["audio"])} cues: {PATH}')

if __name__ == '__main__': build()
