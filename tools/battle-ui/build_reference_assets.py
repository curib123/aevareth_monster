#!/usr/bin/env python3
"""Build scalable, battle-only reference frames from their editable SVG sources."""
from pathlib import Path
import json
import shutil
import subprocess
import uuid

ROOT = Path(__file__).resolve().parents[2]
DEST = ROOT / 'Assets/_Aevareth_Monster_Realm/Resources/Aevareth/BattleHud'
SOURCE = Path(__file__).resolve().parent / 'sources'
NAMESPACE = uuid.UUID('52b11c33-bb35-4cd6-aecd-f07e297d9baa')


def guid(path):
    return uuid.uuid5(NAMESPACE, str(path.relative_to(ROOT))).hex


def folder(path):
    path.mkdir(parents=True, exist_ok=True)
    if path.is_relative_to(ROOT / 'Assets') and not path.with_suffix('.meta').exists():
        path.with_suffix('.meta').write_text('fileFormatVersion: 2\nguid: ' + guid(path) +
            '\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')


def sprite_meta(path, border=(0, 0, 0, 0)):
    # Use the project's Unity importer schema; retain the canonical single-sprite file ID.
    template = ROOT / 'Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Skills/rune_grass-leaf-dart.png.meta'
    import re
    text = template.read_text()
    text = re.sub(r'^guid: \w+', 'guid: ' + guid(path), text, flags=re.M)
    text = re.sub(r'spriteBorder: \{[^}]+\}', 'spriteBorder: {x: %s, y: %s, z: %s, w: %s}' % border, text)
    text = re.sub(r'spriteID: \w+', 'spriteID: ' + uuid.uuid5(NAMESPACE, path.stem).hex, text)
    text = re.sub(r'  maxTextureSize: \d+', '  maxTextureSize: 512', text)
    text = re.sub(r'  alphaIsTransparency: \d+', '  alphaIsTransparency: 1', text)
    path.with_suffix(path.suffix + '.meta').write_text(text)


def svg(width, height, body, defs=''):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}"><defs>{defs}</defs>{body}</svg>'


GOLD = '<linearGradient id="gold" x2="0" y2="1"><stop stop-color="#fff4b1"/><stop offset=".4" stop-color="#c89343"/><stop offset=".7" stop-color="#fff0ac"/><stop offset="1" stop-color="#af7632"/></linearGradient>'


def card(color, dark):
    defs = f'<linearGradient id="face" x2="0" y2="1"><stop stop-color="{dark}"/><stop offset="1" stop-color="#020c08"/></linearGradient><linearGradient id="rim" x2=".8" y2="1"><stop stop-color="#f4e3aa"/><stop offset=".28" stop-color="{color}"/><stop offset="1" stop-color="{color}"/></linearGradient>'
    shape = 'M23 5 H233 L251 23 V233 L233 251 H23 L5 233 V23 Z'
    return svg(256, 256, f'<path d="{shape}" fill="#06170e" stroke="#10291e" stroke-width="8"/><path d="{shape}" fill="url(#face)" stroke="url(#rim)" stroke-width="3"/><path d="M24 9 H232 L247 24 V232 L232 247 H24 L9 232 V24Z" fill="none" stroke="{color}" opacity=".35"/>', defs)


def action(blue):
    top, bottom = ('#235587', '#061e43') if blue else ('#8a2632', '#3a0612')
    defs = GOLD + f'<linearGradient id="face" x2="0" y2="1"><stop stop-color="{top}"/><stop offset="1" stop-color="{bottom}"/></linearGradient>'
    shape = 'M31 6 H481 Q481 17 499 19 V125 Q481 127 481 138 H31 Q31 127 13 125 V19 Q31 17 31 6Z'
    return svg(512, 144, f'<path d="{shape}" fill="url(#face)" stroke="#17202a" stroke-width="11"/><path d="{shape}" fill="url(#face)" stroke="url(#gold)" stroke-width="4"/><path d="M36 12 H476 Q480 24 493 25 V119 Q480 120 476 132 H36 Q32 120 19 119 V25 Q32 24 36 12Z" fill="none" stroke="#bdd1e7" opacity=".55" stroke-width="1.5"/>', defs)


def main():
    folder(DEST)
    folder(DEST / 'Skills')
    SOURCE.mkdir(parents=True, exist_ok=True)
    frames = {
        'hp_track': (svg(720, 52, '<path d="M31 6 H689 Q700 6 705 17 L715 26 L705 35 Q700 46 689 46 H31 Q20 46 15 35 L5 26 L15 17 Q20 6 31 6Z" fill="#071424" stroke="#111c29" stroke-width="9"/><path d="M31 6 H689 Q700 6 705 17 L715 26 L705 35 Q700 46 689 46 H31 Q20 46 15 35 L5 26 L15 17 Q20 6 31 6Z" fill="#0c1a2c" stroke="url(#gold)" stroke-width="3"/><path d="M31 11 H689 Q699 11 699 26 Q699 41 689 41 H31 Q21 41 21 26 Q21 11 31 11Z" fill="#102032" stroke="#c9d8e1" stroke-width="2"/><path d="M15 17 L20 26 L15 35 L10 26Z M705 17 L710 26 L705 35 L700 26Z" fill="#fff0a0"/>', GOLD), (30, 15, 30, 15)),
        'hp_fill': (svg(64, 32, '<rect x="0" y="0" width="64" height="32" rx="13" fill="url(#green)"/><path d="M12 3 H61" stroke="#d4ffe1" stroke-width="2" opacity=".8"/>', '<linearGradient id="green" x2="0" y2="1"><stop stop-color="#90ffb1"/><stop offset=".3" stop-color="#35f589"/><stop offset=".7" stop-color="#13cc69"/><stop offset="1" stop-color="#079544"/></linearGradient>'), (14, 8, 14, 8)),
        'button_capture': (action(True), (40, 35, 40, 35)),
        'button_retreat': (action(False), (40, 35, 40, 35)),
        'icon_capture': (svg(80, 80, '<circle cx="40" cy="40" r="30" fill="#87bbeb"/><path d="M10 40 H70" stroke="#143e69" stroke-width="7"/><circle cx="40" cy="40" r="10" fill="#87bbeb" stroke="#143e69" stroke-width="6"/>'), (0, 0, 0, 0)),
        'icon_retreat': (svg(80, 80, '<g fill="none" stroke="#f47b79" stroke-width="9" stroke-linecap="round" stroke-linejoin="round"><path d="M40 27 L30 46 L44 56 L34 71 M30 46 L17 64 M37 35 L53 43 L65 31 M36 34 L24 30 L14 43"/></g><circle cx="48" cy="15" r="9" fill="#f47b79"/>'), (0, 0, 0, 0)),
    }
    colors = {'land': ('#63be79', '#062716'), 'water': ('#5ac5dc', '#062d3b'),
        'fire': ('#e79062', '#371309'), 'air': ('#97e5d9', '#102e32'),
        'electric': ('#e4cd63', '#322b0b'), 'ice': ('#a1dcff', '#0a2b41'),
        'light': ('#e8d9a2', '#352c13'), 'dark': ('#ad8dd2', '#1d0c32'),
        'poison': ('#b5d964', '#182c0b'), 'psychic': ('#d58de6', '#2d0d37'),
        'focus': ('#d5ae66', '#39210e'), 'cleanse': ('#5cc3d0', '#032c32')}
    for name, (color, dark) in colors.items():
        frames['card_' + name] = (card(color, dark), (20, 20, 20, 20))
    for name, (source, border) in frames.items():
        src = SOURCE / (name + '.svg'); src.write_text(source)
        dst = DEST / (name + '.png')
        subprocess.run(['inkscape', str(src), '--export-filename=' + str(dst)], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        sprite_meta(dst, border)
    font = Path('/usr/share/fonts/truetype/dejavu/DejaVuSerif.ttf')
    if font.exists():
        dst = DEST / 'BattleSerif.ttf'; shutil.copyfile(font, dst)
        dst.with_suffix('.ttf.meta').write_text('fileFormatVersion: 2\nguid: ' + guid(dst) + '\nTrueTypeFontImporter:\n  externalObjects: {}\n  serializedVersion: 4\n  fontSize: 36\n  forceTextureCase: -2\n  characterSpacing: 0\n  characterPadding: 1\n  includeFontData: 1\n  fontNames:\n  - DejaVu Serif\n  fallbackFontReferences: []\n  customCharacters: \n  fontRenderingMode: 0\n  ascentCalculationMode: 1\n  useLegacyBoundsCalculation: 0\n  shouldRoundAdvanceValue: 1\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
        license_file = Path('/usr/share/doc/fonts-dejavu-core/copyright')
        if license_file.exists():
            (ROOT / 'docs/ui/DejaVu-Fonts-LICENSE.txt').write_text(license_file.read_text())
    print(json.dumps({'referenceFrames': len(frames), 'serifFont': font.exists()}))


if __name__ == '__main__':
    main()
