"""Original material Foley for ten authored Legendary refuges and elemental chests.

Generate with `python tools/audio/elemental-discoveries.py`; verify the shipped
PCM payloads with `--check`. No recordings, downloaded samples, skill scores or
complete existing SFX sequences are used. This score combines the project's
deterministic physical Foley/DSP primitives with new timing, partials and seeds.

The authored motion starts reaction at tap, emphasizes the eyes after .55 s,
then starts the separate reveal at .83 s. Idle cues are sparse and additionally
attenuated by the presenter; all cues use the existing world audio preference.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import uuid
import wave

import numpy as np
from scipy.signal import resample_poly

from anime_sfx import dsp, foley


ROOT = Path(__file__).resolve().parents[2]
DESTINATION = ROOT / "Assets/_Aevareth_Monster_Realm/Art/Audio/ElementalDiscoveries"
RATE = 22050
WORLDS = (
    ("verdant-reach", "leaf rustle and soft wooden branch", 293.665),
    ("tideglass-coast", "shell clack, bubbles and water", 349.228),
    ("emberfall-peaks", "volcanic rubble and soft embers", 174.614),
    ("zephyr-heights", "fluttering air and airy pressure", 440.000),
    ("stormforge-reach", "electrical crackle and crystal hum", 246.942),
    ("frostveil-expanse", "frosted crystal and brittle tinkles", 587.330),
    ("dawnspire-sanctuary", "warm shrine chime and radiant overtones", 523.251),
    ("umbral-hollow", "breathy shadow and low resonances", 164.814),
    ("venomfen-marsh", "mushroom pops and soft spore fizz", 261.626),
    ("astral-reverie", "floating rune and harmonic resonance", 391.995),
)
DURATIONS = {"idle": .42, "reaction": .82, "reveal": .48}


def normalise_layer(signal):
    return signal / max(float(np.max(np.abs(signal))), 1e-9)


def material(index, n, seed, envelope, phase):
    """Every world has a different physical source, not a pitched shared score."""
    t = dsp.times(n)
    rate = envelope * (160 if phase == "idle" else 520)
    if index == 0:
        return (.72 * foley.leaves(n, rate, seed, bright=.73) +
                .17 * foley.creak(n, 20 + 15 * envelope, seed + 1,
                                  formants=(290, 680, 1340), roughness=.4)) * envelope
    if index == 1:
        shell = foley.modal(n, .018, 710, ((1, 1, 1), (1.71, .32, .5), (3.08, .11, .3)),
                            .1, seed, strike=.16)
        return .55 * shell + .44 * foley.bubbles(n, rate * .15, seed + 1,
                                                r_min=1.3, r_max=4.2) * envelope
    if index == 2:
        rubble = foley.gravel(n, rate, seed)
        ember = foley.fizz(n, rate * .65, seed + 1, lo=1100, hi=5100)
        return (.7 * rubble + .25 * ember) * envelope
    if index == 3:
        wind = dsp.bp(dsp.noise(n, seed, "pink"), 850, .65)
        flutter = .65 + .35 * np.sin(dsp.TAU * (8 * t + 9 * t * t))
        return normalise_layer(wind) * flutter * envelope
    if index == 4:
        sparks = foley.crackle(n, rate * 1.7, seed, lo=900, hi=5700, cluster=3, ring_q=5)
        hum = dsp.sine(125 + 20 * envelope, n) + .3 * dsp.sine(375, n)
        return (.68 * sparks + .11 * hum) * envelope
    if index == 5:
        ice = foley.glass(n, .018, 1020, seed, decay=.13, gain=.55)
        ice += foley.glass(n, .13, 1450, seed + 2, decay=.09, gain=.22)
        frost = foley.fizz(n, rate * .35, seed + 4, lo=2100, hi=6200)
        return ice + frost * envelope * .12
    if index == 6:
        return (foley.metal(n, .012, 780, seed, decay=.21, gain=.5) +
                dsp.sine(390, n) * envelope * .14 + dsp.sine(1170, n) * envelope * .045)
    if index == 7:
        breath = normalise_layer(dsp.bp(dsp.noise(n, seed, "brown"), 470, .65))
        undertone = dsp.sine(165 + 11 * np.sin(t * 2), n) * .17
        return (breath * (.65 + .14 * np.sin(t * 85)) + undertone) * envelope
    if index == 8:
        pops = foley.bubbles(n, rate * .12, seed, r_min=3.2, r_max=8.5, rise=.22)
        spores = foley.fizz(n, rate * .8, seed + 3, lo=600, hi=3400)
        return .73 * pops * envelope + .2 * spores * envelope
    rune = dsp.fm(392 + 12 * np.sin(t * 3), 1.5, .35 + envelope, n)
    harmonics = dsp.sine(588, n) * .17 + dsp.sine(784, n) * .09
    return (rune * .55 + harmonics) * envelope


def render(index, phase):
    duration = DURATIONS[phase]
    n = dsp.samples(duration)
    seed = 171100 + index * 100 + ("idle", "reaction", "reveal").index(phase) * 17
    t = dsp.times(n)
    fundamental = WORLDS[index][2]
    if phase == "idle":
        envelope = dsp.swell(n, .006, .09, .41, power=.8)
        signal = material(index, n, seed, envelope, phase)
    elif phase == "reaction":
        # Material trembles accelerate before the .55 s eye-emphasis beat.
        pulses = .26 + .74 * np.sin(dsp.TAU * (7 * t + 8 * t * t)) ** 2
        envelope = dsp.swell(n, .005, .24, .61, power=.8) * pulses
        signal = material(index, n, seed, envelope, phase)
        eye_envelope = dsp.swell(n, .38, .61, .815, power=1.6)
        frequencies = fundamental * (1 + .12 * np.clip((t - .38) / .3, 0, 1))
        eyes = dsp.sine(frequencies, n) * .25 + dsp.sine(frequencies * 2, n) * .07
        # A quiet harmonic undertone supports the material rather than replacing it.
        signal += eyes * eye_envelope * (.32 if index in (2, 4, 7) else .52)
    else:
        envelope = dsp.swell(n, 0, .035, .475, power=.55)
        signal = material(index, n, seed, envelope, phase) * .55
        if index == 0:
            signal += foley.leaves(n, envelope * 1400, seed + 9, bright=.85) * envelope * .8
            signal += foley.wood(n, .012, 430, seed + 10, decay=.065, gain=.18)
        elif index == 1:
            signal += foley.splash(n, .008, seed + 9, size=.45, droplets=7, spread=.16) * .36
        elif index == 2:
            signal += foley.stone_crack(n, .009, seed + 9, size=.6) * .55
            signal += foley.fizz(n, envelope * 1200, seed + 10, lo=900, hi=4300) * envelope * .22
        elif index == 3:
            signal += foley.whoosh(n, .002, .07, .46, seed + 9, f_lo=370, f_hi=1950,
                                    q=.7, flutter=.33, flutter_rate=17) * .8
        elif index == 4:
            signal += foley.crackle(n, envelope * 1600, seed + 9, lo=680, hi=4600,
                                    cluster=5, ring_q=4) * envelope * .7
            signal += dsp.sine(350 + t * 1700, n) * dsp.ad(n, .006, .065) * .13
        elif index == 5:
            for k, frequency in enumerate((1170, 1760, 2090)):
                signal += foley.glass(n, .006 + k * .043, frequency, seed + k + 9,
                                      decay=.12 - k * .02, gain=.2)
        elif index == 6:
            signal += dsp.partials([fundamental * ratio for ratio in (1, 2, 3, 4.01)],
                                   [.5, .2, .12, .04], [.26, .16, .11, .07], n,
                                   at=.009, seed=seed + 9)
        elif index == 7:
            signal += foley.whoosh(n, .001, .085, .47, seed + 9, f_lo=180, f_hi=870,
                                    q=.6, flutter=.18, flutter_rate=11, color="brown") * .6
            signal += dsp.sine(180 - t * 60, n) * envelope * .14
        elif index == 8:
            for k, radius in enumerate((5.7, 3.8, 2.5, 4.7)):
                signal += foley.bubble(n, .01 + k * .07, radius, gain=.45, rise=.3)
        else:
            signal += (dsp.sine(fundamental * (1 + .5 * t), n) * .4 +
                       dsp.sine(fundamental * (1.5 - .25 * t), n) * .22) * envelope
    signal = dsp.lp(dsp.hp(signal, 80), 7100)
    # Softly round rare Foley spikes before normalising; leave ample mix headroom.
    signal = np.tanh(normalise_layer(signal) * 1.6)
    signal = dsp.fade(signal, fade_in=.005, fade_out=.035)
    signal = resample_poly(signal, 147, 320)
    target_rms = -19.0 if phase == "idle" else -17.5
    active = np.abs(signal) > np.max(np.abs(signal)) * .04
    rms = np.sqrt(np.mean(signal[active] ** 2))
    signal *= 10 ** (target_rms / 20) / max(rms, 1e-12)
    ceiling = 10 ** (-3.2 / 20)
    signal *= min(1, ceiling / max(float(np.max(np.abs(signal))), 1e-9))
    signal[0] = signal[-1] = 0
    assert np.all(np.isfinite(signal))
    return np.round(signal * 32767).astype("<i2"), seed


def metadata(path, importer="AudioImporter"):
    meta = Path(str(path) + ".meta")
    if meta.exists():
        return
    guid = uuid.uuid5(uuid.NAMESPACE_URL, "aevareth/" + path.relative_to(ROOT).as_posix()).hex
    header = f"fileFormatVersion: 2\nguid: {guid}\n"
    if importer == "AudioImporter":
        body = """AudioImporter:
  externalObjects: {}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 22050
    compressionFormat: 1
    quality: 0.75
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {}
  forceToMono: 1
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData: Original deterministic material Foley; tools/audio/elemental-discoveries.py
  assetBundleName: 
  assetBundleVariant: 
"""
    else:
        header += "folderAsset: yes\n" if path.is_dir() else ""
        body = f"{importer}:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
    meta.write_text(header + body, encoding="utf-8")


def inspect(path):
    with wave.open(str(path), "rb") as source:
        assert source.getnchannels() == 1 and source.getsampwidth() == 2
        assert source.getframerate() == RATE and source.getcomptype() == "NONE"
        signal = np.frombuffer(source.readframes(source.getnframes()), dtype="<i2").astype(float) / 32768
    assert len(signal) > RATE * .3 and signal[0] == signal[-1] == 0
    peak = float(np.max(np.abs(signal)))
    active = np.abs(signal) > peak * .04
    peak_db = float(20 * np.log10(max(peak, 1e-12)))
    rms_db = float(20 * np.log10(np.sqrt(np.mean(signal[active] ** 2))))
    assert peak_db <= -3, (path.name, peak_db)
    assert -20.1 <= rms_db <= -16, (path.name, rms_db)
    return {"file": path.name, "seconds": round(len(signal) / RATE, 4),
            "peak_dbfs": round(peak_db, 2), "active_rms_dbfs": round(rms_db, 2),
            "sha256": hashlib.sha256(path.read_bytes()).hexdigest()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Check existing assets without writing them.")
    args = parser.parse_args()
    if not args.check:
        DESTINATION.mkdir(parents=True, exist_ok=True)
        metadata(DESTINATION, "DefaultImporter")
    metrics = []
    for index, (world, source, _) in enumerate(WORLDS):
        for phase in DURATIONS:
            path = DESTINATION / f"{world}-{phase}.wav"
            if not args.check:
                pcm, seed = render(index, phase)
                with wave.open(str(path), "wb") as target:
                    target.setnchannels(1); target.setsampwidth(2); target.setframerate(RATE)
                    target.writeframes(pcm.tobytes())
                metadata(path)
            metric = inspect(path)
            metric.update(world=world, phase=phase, source=source)
            metrics.append(metric)
            print(f"{path.stem:36s} {metric['seconds']:.2f}s  peak {metric['peak_dbfs']:6.2f}  active RMS {metric['active_rms_dbfs']:6.2f}")
    assert len(metrics) == 30 and len({row["sha256"] for row in metrics}) == 30
    if not args.check:
        record = DESTINATION / "provenance.json"
        record.write_text(json.dumps({"generator": "tools/audio/elemental-discoveries.py",
            "provenance": "Original deterministic procedural Foley and synthesis; no recordings, third-party samples or complete skill scores reused.",
            "format": "22050 Hz, mono, PCM signed 16-bit; Unity importer preserves gain and compresses short cues",
            "timing": {"idle": "sparse .42 s material tremble, runtime gain .3",
                       "reaction": "shake begins at tap; eye swell .38-.815 s",
                       "reveal": "separate .48 s cue starts at authored .83 s reveal beat"},
            "assets": metrics}, indent=2) + "\n", encoding="utf-8")
        metadata(record, "TextScriptImporter")
    print("Verified 30 unique original cues: mono 16-bit, finite PCM, faded edges, peak <= -3 dBFS, active RMS -20 to -16 dBFS.")


if __name__ == "__main__":
    main()
