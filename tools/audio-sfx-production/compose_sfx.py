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
# ID, length, material gesture, inharmonic resonances (Hz), priority, cooldown, UI bus, gain.
# These are dry tactile gestures, not melodies. No action plays a musical arpeggio.
SCORES = [
    ('sfx_ui_focus', .09, 'cloth', [430], 0, .24, True, .45),
    ('sfx_ui_tab_switch', .16, 'paper', [510], 0, .20, True, .50),
    ('sfx_ui_scroll_tick', .08, 'wood', [460], 0, .35, True, .42),
    ('sfx_ui_toggle_on', .12, 'wood', [620], 0, .18, True, .48),
    ('sfx_ui_toggle_off', .13, 'wood', [470], 0, .18, True, .48),
    ('sfx_ui_slider_release', .12, 'cloth', [530], 0, .20, True, .50),
    ('sfx_ui_modal_open', .20, 'cloth', [410], 0, .25, True, .48),
    ('sfx_ui_modal_close', .18, 'cloth', [370], 0, .25, True, .46),
    ('sfx_ui_page_turn', .22, 'paper', [560], 0, .24, True, .50),
    ('sfx_ui_long_confirm', .38, 'metal', [740], 1, .55, True, .58),
    ('sfx_world_step_soft', .14, 'step', [230], 0, .75, False, .40),
    ('sfx_world_node_select', .15, 'wood', [540], 0, .24, False, .50),
    ('sfx_world_route_confirm', .25, 'cloth', [450], 1, .45, False, .54),
    ('sfx_world_blocked_path', .18, 'wood', [380], 1, .60, False, .46),
    ('sfx_world_treasure_open', .58, 'treasure', [820], 2, 1.00, False, .60),
    ('sfx_world_portal', .70, 'ether', [640], 1, 1.10, False, .50),
    ('sfx_world_npc_dialogue_open', .22, 'paper', [490], 1, .45, False, .50),
    ('sfx_world_dialogue_advance', .10, 'paper', [590], 0, .20, False, .42),
    ('sfx_world_puzzle_success', .46, 'metal', [920], 2, .85, False, .58),
    ('sfx_world_puzzle_incorrect', .20, 'wood', [350], 1, .65, False, .45),
    ('sfx_codex_discovery', .52, 'metal', [1060], 2, .90, True, .56),
    ('sfx_monster_card_select', .16, 'cloth', [460], 0, .25, True, .50),
    ('sfx_inventory_pickup', .24, 'cloth', [570], 1, .45, False, .52),
    ('sfx_inventory_use', .38, 'metal', [680], 1, .55, False, .54),
    ('sfx_coin_gain', .26, 'coin', [1080], 1, .55, False, .48),
    ('sfx_quest_claim', .54, 'metal', [850], 2, 1.00, False, .60),
    ('sfx_shop_buy_reject', .18, 'wood', [320], 1, .60, True, .46),
    ('sfx_rest_camp', .74, 'ether', [580], 2, 1.30, False, .52),
    ('sfx_intro_lantern_ignite', .38, 'ignite', [510], 1, 1.10, False, .52),
    ('sfx_realm_seal_glow', .78, 'ether', [760], 2, 1.30, False, .55),
    ('sfx_story_choice_commit', .40, 'metal', [790], 2, .80, False, .56),
    ('sfx_postgame_floor_clear', .62, 'metal', [980], 2, 1.20, False, .58),
    ('sfx_epilogue_resolution', .90, 'ether', [690], 2, 1.60, False, .55),
]
PEAKS = dict(wood=.13, cloth=.105, paper=.10, step=.075, metal=.17,
             coin=.14, treasure=.17, ether=.155, ignite=.125)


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
    hz = notes[0]
    soft = low = 0.0
    # One unpitched/tactile action. Inharmonic modes decay quickly; no melody or long pad.
    cutoff = 1250 if gesture in ('cloth', 'step') else 2100 if gesture in ('paper', 'ignite') else 2900
    alpha = 1 - math.exp(-2 * math.pi * cutoff / RATE)
    for i in range(count):
        t = i / RATE
        u = t / duration
        soft += alpha * (rng.uniform(-1, 1) - soft)
        low += .018 * (soft - low)
        noise = soft - low
        attack = min(1.0, t / (.016 if gesture in ('paper', 'ether') else .009))
        release = min(1.0, (duration - t) / .045)
        phase = 2 * math.pi * hz * t
        if gesture == 'wood':
            modes = .18 * math.sin(phase + .7 * math.exp(-t*40)) + .10 * math.sin(phase*1.73)
            v = (noise*.85 + modes) * math.exp(-t*36)
        elif gesture == 'step':
            v = noise * math.sin(math.pi*u)**1.3 * math.exp(-t*12)
        elif gesture in ('paper', 'cloth'):
            envelope = math.sin(math.pi*u)**(1.7 if gesture == 'paper' else 2.2)
            v = noise * envelope * (1+.13*math.sin(t*91))
        elif gesture == 'ether':
            # Diffuse breath with faint, damped, inharmonic metal; no sustained chord.
            modes = .07*math.sin(phase)*math.exp(-t*9) + .035*math.sin(phase*2.76)*math.exp(-t*15)
            v = noise*math.sin(math.pi*u)**1.6*.7 + modes
        elif gesture == 'ignite':
            v = noise * (1-math.exp(-t*45)) * math.exp(-t*10)
        else:
            modes = (.48*math.sin(phase)*math.exp(-t*13) +
                     .22*math.sin(phase*2.76)*math.exp(-t*25) +
                     .07*math.sin(phase*4.07)*math.exp(-t*38))
            v = modes + noise*.28*math.exp(-t*(15 if gesture == 'coin' else 11))
            if gesture == 'treasure': v += noise*.55*math.sin(math.pi*u)**2
        samples[i] = v*attack*release
    # Remove DC before a gentle boundary fade. Per-material levels are intentionally unequal.
    mean = sum(samples)/len(samples)
    samples = [(v-mean)*min(1, i/(RATE*.006), (count-1-i)/(RATE*.025)) for i,v in enumerate(samples)]
    peak = max(abs(x) for x in samples) or 1
    samples = [x * PEAKS[gesture] / peak for x in samples]
    samples[0] = samples[-1] = 0.0
    return samples


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    manifest, catalog = [], []
    for cue_id, duration, gesture, notes, priority, cooldown, ui, gain in SCORES:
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
                            ui=ui, priority=priority, gain=gain, cooldown=cooldown))
        manifest.append(dict(id=cue_id, duration_seconds=len(samples)/RATE, gesture=gesture,
                             resonances_hz=notes, gain=gain, cooldown=cooldown, peak_dbfs=20*math.log10(max(abs(x) for x in samples)),
                             rms_dbfs=20*math.log10(math.sqrt(sum(x*x for x in samples)/len(samples))),
                             sha256=hashlib.sha256(path.read_bytes()).hexdigest(),
                             license='Original procedural composition; no third-party source material',
                             source='tools/audio-sfx-production/compose_sfx.py',
                             subjective_audition='pending'))
    CATALOG.write_text(json.dumps(dict(cues=catalog), indent=2)+'\n', encoding='utf-8')
    meta(CATALOG, 'TextScriptImporter:\n  externalObjects: {}\n  userData: Original non-skill cue map\n  assetBundleName:\n  assetBundleVariant:\n')
    (Path(__file__).parent / 'production-manifest.json').write_text(json.dumps(dict(
        version=2, direction="dry tactile materials; no musical arpeggios", sample_rate=RATE, bit_depth=24, channels=1, cues=manifest), indent=2)+'\n', encoding='utf-8')
    print(f'Created {len(manifest)} original cues; {sum((OUT/(row[0]+".wav")).stat().st_size for row in SCORES):,} PCM bytes.')


if __name__ == '__main__':
    main()
