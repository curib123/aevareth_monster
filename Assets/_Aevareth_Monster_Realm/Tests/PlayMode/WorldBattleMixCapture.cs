#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Aevareth.Tests.PlayMode
{
    // A passive tap on the production AudioListener. The mixer thread only writes to the
    // preallocated buffer; file encoding runs on the test thread after the cast.
    internal sealed class WorldBattleMixCapture : MonoBehaviour
    {
        private float[] _stereo;
        private int _sampleRate, _frames, _recording;
        private double _firstDspTime;

        public void Begin()
        {
            _sampleRate = AudioSettings.outputSampleRate;
            _stereo = new float[_sampleRate * 12 * 2];
            Volatile.Write(ref _recording, 1);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (Volatile.Read(ref _recording) == 0 || channels < 1) return;
            int start = Volatile.Read(ref _frames);
            int count = Math.Min(data.Length / channels, _stereo.Length / 2 - start);
            if (start == 0) _firstDspTime = AudioSettings.dspTime;
            for (int i = 0; i < count; i++)
            {
                int source = i * channels;
                _stereo[(start + i) * 2] = data[source];
                _stereo[(start + i) * 2 + 1] = data[source + (channels > 1 ? 1 : 0)];
            }
            Volatile.Write(ref _frames, start + count);
        }

        public void Save(string directory)
        {
            Volatile.Write(ref _recording, 0);
            int count = Volatile.Read(ref _frames) * 2;
            float peak = 0;
            using (var writer = new BinaryWriter(File.Create(Path.Combine(directory, "mixer.wav"))))
            {
                void Tag(string text) => writer.Write(Encoding.ASCII.GetBytes(text));
                Tag("RIFF"); writer.Write(36 + count * 2); Tag("WAVE");
                Tag("fmt "); writer.Write(16); writer.Write((short)1); writer.Write((short)2);
                writer.Write(_sampleRate); writer.Write(_sampleRate * 4); writer.Write((short)4); writer.Write((short)16);
                Tag("data"); writer.Write(count * 2);
                for (int i = 0; i < count; i++)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(_stereo[i]));
                    writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(_stereo[i], -1f, 1f) * 32767));
                }
            }
            File.WriteAllLines(Path.Combine(directory, "mixer.tsv"), new[] { "firstDspTime\tframes\tsampleRate\tpeak",
                string.Format(CultureInfo.InvariantCulture, "{0:F5}\t{1}\t{2}\t{3:F7}", _firstDspTime, count / 2, _sampleRate, peak) });
        }
    }
}
#endif
