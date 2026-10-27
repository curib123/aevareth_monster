"""Format, identity and waveform safety checks on exported source masters."""
from pathlib import Path
import hashlib
import json
import math
import unittest
import wave

ROOT = Path(__file__).resolve().parents[2]
ASSET = ROOT / 'Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Audio'


class OriginalSfxTests(unittest.TestCase):
    def test_navigation_and_step_stay_short_quiet_and_rate_limited(self):
        cues = json.loads((ASSET / 'NonSkillSfxCatalog.json').read_text())['cues']
        manifest = json.loads((Path(__file__).parent / 'production-manifest.json').read_text())['cues']
        indexed = {row['id']: row for row in manifest}
        peaks = []
        for cue in cues:
            row = indexed[cue['id']]
            self.assertLessEqual(cue['gain'], .60)
            self.assertEqual(1, len(row['resonances_hz']), 'One gesture rather than a tonal arpeggio')
            peaks.append(10**(row['peak_dbfs']/20)*cue['gain'])
            if cue['id'].startswith('sfx_ui_') and cue['priority']==0:
                self.assertLessEqual(row['duration_seconds'], .25)
                self.assertLessEqual(cue['gain'], .50)
        step = next(row for row in cues if row['id']=='sfx_world_step_soft')
        self.assertGreaterEqual(step['cooldown'], .75)
        self.assertLessEqual(step['gain'], .40)
        self.assertLessEqual(indexed[step['id']]['duration_seconds'], .16)
        # Conservative fully aligned six-cue peak with the runtime's active-voice headroom.
        self.assertLess(sum(sorted(peaks, reverse=True)[:6])/math.sqrt(6), .25)

    def test_catalog_and_master_manifest_reconcile(self):
        catalog = json.loads((ASSET / 'NonSkillSfxCatalog.json').read_text())['cues']
        manifest = json.loads((Path(__file__).parent / 'production-manifest.json').read_text())['cues']
        self.assertEqual(33, len(catalog))
        self.assertEqual(33, len({cue['id'] for cue in catalog}))
        self.assertEqual({cue['id'] for cue in catalog}, {cue['id'] for cue in manifest})
        for cue in manifest:
            with self.subTest(cue=cue['id']):
                path = ASSET / 'Sfx' / (cue['id'] + '.wav')
                self.assertEqual(cue['sha256'], hashlib.sha256(path.read_bytes()).hexdigest())
                self.assertTrue(Path(str(path) + '.meta').exists())

    def test_short_mono_pcm_no_clipping_or_truncated_edges(self):
        files = list((ASSET / 'Sfx').glob('*.wav'))
        self.assertEqual(33, len(files))
        for path in files:
            with self.subTest(cue=path.stem), wave.open(str(path)) as audio:
                self.assertEqual(48000, audio.getframerate())
                self.assertEqual(3, audio.getsampwidth())
                self.assertEqual(1, audio.getnchannels())
                self.assertLessEqual(audio.getnframes() / 48000, 2)
                raw = audio.readframes(audio.getnframes())
                samples = [int.from_bytes(raw[i:i+3], 'little', signed=True) / 8388607 for i in range(0, len(raw), 3)]
                self.assertEqual(0, samples[0])
                self.assertEqual(0, samples[-1])
                self.assertLess(max(abs(v) for v in samples), .28)
                self.assertGreater(math.sqrt(sum(v*v for v in samples)/len(samples)), .005)
                self.assertLess(max(abs(samples[i]-samples[i-1]) for i in range(1,len(samples))), .15)


if __name__ == '__main__':
    unittest.main(verbosity=2)
