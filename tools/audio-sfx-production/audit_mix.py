"""Read-only waveform/MIDI measurements against a user-supplied OST ZIP.

Run with AudioProduction/.venv/Scripts/python.exe (numpy/soundfile/mido).
This script measures samples, not human perception or imported device output.
"""
from pathlib import Path
import argparse
import hashlib
import io
import json
import zipfile
import mido
import numpy as np
import soundfile as sf

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / 'Assets/_Aevareth_Monster_Realm'


def measure(data, rate):
    x = np.mean(data, axis=1) if data.ndim > 1 else data
    spectrum = np.abs(np.fft.rfft(x))**2
    bins = np.fft.rfftfreq(len(x), 1/rate)
    energy = x*x
    rms = np.sqrt(np.mean(data*data))
    peak = np.max(np.abs(data))
    cumulative = np.cumsum(energy)
    window = min(len(x), max(1, round(rate*.05)))
    padded = np.concatenate(([0.0], cumulative))
    active_rms = np.sqrt(np.max((padded[window:]-padded[:-window])/window))
    return dict(duration_seconds=round(len(x)/rate, 5), rms_dbfs=round(float(20*np.log10(max(rms, 1e-12))), 3),
                peak_dbfs=round(float(20*np.log10(max(peak, 1e-12))), 3),
                spectral_centroid_hz=round(float(np.sum(spectrum*bins)/max(np.sum(spectrum), 1e-12)), 2),
                energy_80_seconds=round(int(np.searchsorted(cumulative, cumulative[-1]*.8))/rate, 4),
                active_50ms_rms_dbfs=round(float(20*np.log10(max(active_rms, 1e-12))), 3),
                edge_delta=float(max(np.max(np.abs(data[0])), np.max(np.abs(data[-1])))))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('zip', type=Path)
    args = parser.parse_args()
    catalog = json.loads((ASSETS/'Resources/Aevareth/Audio/NonSkillSfxCatalog.json').read_text())['cues']
    rows, legacy, supplied = [], [], []
    for cue in catalog:
        path = ASSETS/'Resources'/ (cue['resource']+'.wav')
        data, rate = sf.read(path)
        row = dict(id=cue['id'], **measure(data, rate))
        row['catalog_gain'] = cue['gain']
        row['default_bus_gain'] = 1 if cue['ui'] else .8
        row['default_effective_peak_dbfs'] = round(row['peak_dbfs']+20*np.log10(cue['gain']*row['default_bus_gain']), 3)
        row['default_effective_active_50ms_rms_dbfs'] = round(row['active_50ms_rms_dbfs']+20*np.log10(cue['gain']*row['default_bus_gain']), 3)
        before = ROOT/'AudioProduction/BeforeUserOST/Sfx'/path.name
        if before.exists():
            old, sr = sf.read(before)
            row['before_v1'] = measure(old, sr)
        rows.append(row)
    for path in sorted((ASSETS/'Audio/UI').glob('*.wav')):
        data, rate = sf.read(path)
        legacy.append(dict(id=path.stem, sha256=hashlib.sha256(path.read_bytes()).hexdigest(), **measure(data, rate)))
    with zipfile.ZipFile(args.zip) as archive:
        for name in sorted(n for n in archive.namelist() if n.startswith('Unity_OGG/') and n.endswith('.ogg')):
            data, rate = sf.read(io.BytesIO(archive.read(name)))
            cue_id = Path(name).stem
            midi = mido.MidiFile(file=io.BytesIO(archive.read('MIDI_Editable/'+cue_id+'.mid')))
            pcs = {}
            for track in midi.tracks:
                for msg in track:
                    if msg.type=='note_on' and msg.velocity and msg.channel!=9:
                        pcs[msg.note%12] = pcs.get(msg.note%12, 0)+msg.velocity
            supplied.append(dict(id=cue_id, **measure(data, rate),
                                 weighted_pitch_classes=sorted(pcs.items(), key=lambda pair:-pair[1])))
    report = dict(version=2, source_zip_sha256=hashlib.sha256(args.zip.read_bytes()).hexdigest(),
                  scope='Source-waveform measurements only; no subjective listening or device certification',
                  supplied_ost=supplied, untouched_legacy_ui=legacy, revised_non_skill_sfx=rows,
                  design='Dry unpitched materials/short inharmonic metal; no tonal arpeggios; lower travel footprint',
                  runtime='Six voices; 1/sqrt(active) headroom; priority2 ducks lower voices to .28; result cooldown gates',
                  recommendation='Legacy UI artistic gain around .35 ordinary/.45 result; no routine navigation music duck')
    output = Path(__file__).parent/'mix-audit.json'
    output.write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')
    print(f'Measured {len(rows)} new cues, {len(legacy)} untouched UI cues, {len(supplied)} supplied OST tracks.')


if __name__ == '__main__':
    main()
