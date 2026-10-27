"""Reproducible original Aevareth non-skill Foley/instrument synthesis; Python stdlib only.

No samples, external models, melodies or third-party audio. Assets are 48 kHz,
24-bit mono PCM masters, directly usable for Unity's short-cue PCM import.
"""
from pathlib import Path
import hashlib
import json
import math
import random
import struct
import uuid
import wave

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / 'Assets/_Aevareth_Monster_Realm'
OUT = ASSETS / 'Resources/Aevareth/Audio/Sfx'
CATALOG = OUT.parent / 'NonSkillSfxCatalog.json'
RATE = 48000
# ID, length, gesture, notes (Hz), priority, repeat gate (s), UI bus.
SCORES = [
    ('sfx_ui_focus', .12, 'wood', [360], 0, .18, True),
    ('sfx_ui_tab_switch', .20, 'pluck', [392, 523.25], 0, .15, True),
    ('sfx_ui_scroll_tick', .10, 'wood', [270], 0, .30, True),
    ('sfx_ui_toggle_on', .22, 'wood', [440, 660], 0, .12, True),
    ('sfx_ui_toggle_off', .22, 'wood', [440, 294], 0, .12, True),
    ('sfx_ui_slider_release', .19, 'pluck', [392], 0, .15, True),
    ('sfx_ui_modal_open', .30, 'cloth', [330, 440], 0, .20, True),
    ('sfx_ui_modal_close', .28, 'cloth', [330, 247], 0, .20, True),
    ('sfx_ui_page_turn', .33, 'paper', [310], 0, .20, True),
    ('sfx_ui_long_confirm', .60, 'pluck', [294, 392, 587], 1, .45, True),
    ('sfx_world_step_soft', .17, 'step', [130], 0, .45, False),
    ('sfx_world_node_select', .25, 'wood', [392, 494], 0, .18, False),
    ('sfx_world_route_confirm', .50, 'pluck', [294, 440, 587], 1, .35, False),
    ('sfx_world_blocked_path', .30, 'wood', [165, 147], 1, .50, False),
    ('sfx_world_treasure_open', 1.05, 'treasure', [262, 392, 523, 659], 2, .90, False),
    ('sfx_world_portal', 1.20, 'ether', [196, 294, 440], 1, 1.00, False),
    ('sfx_world_npc_dialogue_open', .42, 'pluck', [330, 440], 1, .40, False),
    ('sfx_world_dialogue_advance', .16, 'paper', [380], 0, .15, False),
    ('sfx_world_puzzle_success', .85, 'bell', [294, 370, 440, 587], 2, .75, False),
    ('sfx_world_puzzle_incorrect', .38, 'wood', [220, 196], 1, .55, False),
    ('sfx_codex_discovery', .95, 'bell', [330, 494, 659], 2, .75, True),
    ('sfx_monster_card_select', .25, 'cloth', [294, 392], 0, .20, True),
    ('sfx_inventory_pickup', .42, 'pluck', [440, 587], 1, .35, False),
    ('sfx_inventory_use', .52, 'bell', [392, 523], 1, .40, False),
    ('sfx_coin_gain', .45, 'coin', [880, 1175, 1320], 1, .45, False),
    ('sfx_quest_claim', 1.10, 'pluck', [262, 330, 392, 523], 2, .90, False),
    ('sfx_shop_buy_reject', .29, 'wood', [196, 175], 1, .50, True),
    ('sfx_rest_camp', 1.50, 'bell', [262, 330, 392], 2, 1.20, False),
    ('sfx_intro_lantern_ignite', .90, 'ignite', [196, 392], 1, 1.00, False),
    ('sfx_realm_seal_glow', 1.45, 'ether', [294, 440, 587], 2, 1.20, False),
    ('sfx_story_choice_commit', .70, 'pluck', [330, 392, 494], 2, .65, False),
    ('sfx_postgame_floor_clear', 1.35, 'bell', [294, 440, 587, 740], 2, 1.10, False),
    ('sfx_epilogue_resolution', 1.80, 'ether', [262, 330, 392, 523], 2, 1.50, False),
]


def guid(path):
    return uuid.uuid5(uuid.NAMESPACE_URL, 'aevareth-original-sfx-v1/' + path.relative_to(ROOT).as_posix()).hex


def meta(path, body):
    target = Path(str(path) + '.meta')
    if not target.exists():
        target.write_text('fileFormatVersion: 2\nguid: ' + guid(path) + '\n' + body, encoding='utf-8')


def render(cue_id, duration, gesture, notes):
    seed = int(hashlib.sha256(cue_id.encode()).hexdigest()[:16], 16)
    rng = random.Random(seed)
    count = round(duration * RATE)
    samples = [0.0] * count
    # Deterministic, separately summed synthesis layers; exact score saved in manifest.
    note_span = duration * (.46 if gesture in ('bell', 'ether') else .60)
    for j, hz in enumerate(notes):
        onset = j * note_span / max(1, len(notes))
        available = duration - onset
        smooth_noise = 0.0
        for i in range(round(onset * RATE), count):
            t = max(0.0, i / RATE - onset)
            u = min(1.0, t / available)
            edge = min(1.0, t / .007) * min(1.0, (available - t) / .035)
            smooth_noise = .82 * smooth_noise + .18 * rng.uniform(-1, 1)
            decay = math.exp(-t * (18 if gesture in ('wood', 'step') else 7 if gesture in ('pluck', 'coin') else 4))
            phase = 2 * math.pi * hz * t
            if gesture == 'wood':
                v = (math.sin(phase) + .38 * math.sin(phase * 1.58) + .11 * smooth_noise) * decay
            elif gesture == 'step':
                v = (.42 * math.sin(phase) + smooth_noise * 1.7) * decay
            elif gesture in ('paper', 'cloth'):
                v = (smooth_noise * (1.5 if gesture == 'paper' else 1.0) + .12 * math.sin(phase)) * math.sin(math.pi * u) ** 1.4
            elif gesture == 'ether':
                v = (math.sin(phase) + .28 * math.sin(phase * 2 + .4 * math.sin(9 * t))) * math.sin(math.pi * u) ** 1.2 * .65
            elif gesture == 'ignite':
                v = (smooth_noise * 1.2 * math.exp(-t * 8) + .4 * math.sin(phase + 8 * math.exp(-t * 5)) * math.exp(-t * 4))
            elif gesture in ('bell', 'coin', 'treasure'):
                v = (math.sin(phase) + .24 * math.sin(phase * 2.003) * math.exp(-t * 7) + .08 * math.sin(phase * 3.97) * math.exp(-t * 12)) * decay
                if gesture == 'treasure': v += smooth_noise * .30 * math.exp(-t * 14)
            else:
                v = (math.sin(phase) + .30 * math.sin(phase * 2) + .12 * math.sin(phase * 3)) * decay
            samples[i] += v * edge
    # Keep short cues well below full scale; combined voices retain headroom.
    peak = max(abs(x) for x in samples) or 1
    target = .20 if gesture in ('paper', 'cloth', 'step') else .27
    samples = [x * target / peak for x in samples]
    samples[0] = samples[-1] = 0.0
    return samples


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    manifest, catalog = [], []
    for cue_id, duration, gesture, notes, priority, cooldown, ui in SCORES:
        samples = render(cue_id, duration, gesture, notes)
        path = OUT / (cue_id + '.wav')
        data = bytearray()
        for sample in samples:
            data.extend(struct.pack('<i', round(sample * 8388607))[:3])
        with wave.open(str(path), 'wb') as output:
            output.setnchannels(1)
            output.setsampwidth(3)
            output.setframerate(RATE)
            output.writeframes(data)
        meta(path, '''AudioImporter:
  externalObjects: {}
  serializedVersion: 7
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 48000
    compressionFormat: 0
    quality: 1
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {}
  forceToMono: 1
  normalize: 0
  ambisonic: 0
  loadInBackground: 0
  preloadAudioData: 1
  3D: 0
  userData: Original deterministic synthesis v1; no external samples; subjective device audition pending
  assetBundleName:
  assetBundleVariant:
''')
        catalog.append(dict(id=cue_id, resource='Aevareth/Audio/Sfx/' + cue_id,
                            ui=ui, priority=priority, gain=.75, cooldown=cooldown))
        manifest.append(dict(id=cue_id, duration_seconds=len(samples)/RATE, gesture=gesture,
                             notes_hz=notes, peak_dbfs=20*math.log10(max(abs(x) for x in samples)),
                             rms_dbfs=20*math.log10(math.sqrt(sum(x*x for x in samples)/len(samples))),
                             sha256=hashlib.sha256(path.read_bytes()).hexdigest(),
                             license='Original procedural composition; no third-party source material',
                             source='tools/audio-sfx-production/compose_sfx.py',
                             subjective_audition='pending'))
    CATALOG.write_text(json.dumps(dict(cues=catalog), indent=2)+'\n', encoding='utf-8')
    meta(CATALOG, 'TextScriptImporter:\n  externalObjects: {}\n  userData: Original non-skill cue map\n  assetBundleName:\n  assetBundleVariant:\n')
    (Path(__file__).parent / 'production-manifest.json').write_text(json.dumps(dict(
        version=1, sample_rate=RATE, bit_depth=24, channels=1, cues=manifest), indent=2)+'\n', encoding='utf-8')
    print(f'Created {len(manifest)} original cues; {sum((OUT/(row[0]+".wav")).stat().st_size for row in SCORES):,} PCM bytes.')


if __name__ == '__main__':
    main()
